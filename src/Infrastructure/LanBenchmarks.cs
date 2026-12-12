using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public static class LanBenchmarks
{
    private const int HeaderSize = 41;
    private const long SessionBudget = 512L*1048576;
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("WTKLAN1!");
    public static bool PrivateAddress(IPAddress address)
    {
        if (IPAddress.IsLoopback(address)) return true;
        byte[] b = address.GetAddressBytes();
        return b.Length == 4 && (b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and <= 31 || b[0] == 169 && b[1] == 254);
    }
    public static string[] LocalAddresses() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
        .Select(n => n.Address).Where(a => a.AddressFamily == AddressFamily.InterNetwork && PrivateAddress(a))
        .Select(a => a.ToString()).Append("127.0.0.1").Distinct().OrderBy(a => a == "127.0.0.1").ToArray();
    public static string NewKey() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    private static byte[] KeyBytes(string key)
    {
        byte[] value;
        try { value = Convert.FromHexString(key.Trim()); }
        catch (FormatException) { throw new ArgumentException("The LAN session code must contain 32 hexadecimal characters."); }
        if (value.Length != 16) throw new ArgumentException("Invalid LAN session code.");
        return SHA256.HashData(value);
    }

    public static async Task ServeAsync(IPAddress address,int port,string key,CancellationToken token,
        Action<int>? listening = null)
    {
        if (!PrivateAddress(address) || port is < 0 or > 65535) throw new ArgumentException("Choose a local/private IPv4 address and a valid port.");
        byte[] secret = KeyBytes(key);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        lifetime.CancelAfter(TimeSpan.FromMinutes(10));
        var listener = new TcpListener(address,port);
        listener.Start(2);
        try
        {
            listening?.Invoke(((IPEndPoint)listener.LocalEndpoint).Port);
            long budget = SessionBudget;
            while (budget > 0)
            {
                using var client = await listener.AcceptTcpClientAsync(lifetime.Token).ConfigureAwait(false);
                client.NoDelay = true;
                using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                requestTimeout.CancelAfter(TimeSpan.FromSeconds(4));
                try
                {
                    var stream = client.GetStream(); var header = new byte[HeaderSize];
                    await stream.ReadExactlyAsync(header,requestTimeout.Token).ConfigureAwait(false);
                    if (!header.AsSpan(0,8).SequenceEqual(Magic) ||
                        !CryptographicOperations.FixedTimeEquals(header.AsSpan(9,32),secret)) continue;
                    // Fixed payload lengths are selected by an authenticated client in a second frame.
                    byte operation = header[8];
                    if (operation == (byte)'P') { await stream.WriteAsync(new byte[]{6},requestTimeout.Token); continue; }
                    if (operation != (byte)'D' && operation != (byte)'U') continue;
                    var lengthBytes = new byte[4]; await stream.ReadExactlyAsync(lengthBytes,requestTimeout.Token);
                    int length = BinaryPrimitives.ReadInt32BigEndian(lengthBytes);
                    if (length is < 1048576 or > 64*1048576 || length > budget) continue;
                    requestTimeout.CancelAfter(TimeSpan.FromSeconds(60));
                    budget -= length;
                    var buffer = RandomNumberGenerator.GetBytes(65536);
                    int remaining = length;
                    while (remaining > 0)
                    {
                        int count = Math.Min(remaining,buffer.Length);
                        if (operation == (byte)'D') await stream.WriteAsync(buffer.AsMemory(0,count),requestTimeout.Token);
                        else await stream.ReadExactlyAsync(buffer.AsMemory(0,count),requestTimeout.Token);
                        remaining -= count;
                    }
                    if (operation == (byte)'U') await stream.WriteAsync(new byte[]{6},requestTimeout.Token);
                }
                catch (Exception error) when (error is IOException or SocketException || error is OperationCanceledException && !lifetime.IsCancellationRequested)
                { /* A failed/unauthorized peer cannot stop the remaining bounded session. */ }
            }
        }
        finally { listener.Stop(); }
    }

    public static async Task<PerformanceRun> RunAsync(string host,int port,string key,int payloadMiB,
        CancellationToken token,IProgress<PerformanceProgress>? progress = null)
    {
        if (!IPAddress.TryParse(host,out var address) || !PrivateAddress(address) || port is < 1024 or > 65535 || payloadMiB is not (4 or 16 or 64))
            throw new ArgumentException("Enter a private/loopback IPv4 address, port 1024–65535 and a supported payload size.");
        byte[] secret = KeyBytes(key);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        var ct = timeout.Token;
        var started = DateTimeOffset.UtcNow; var watch = Stopwatch.StartNew();
        var latency = new List<double>(); var points = new List<PerformancePoint>();
        for (int i = 0; i < 6; i++)
        {
            var clock = Stopwatch.StartNew(); using var peer = await Connect((byte)'P');
            var ack = new byte[1]; await peer.GetStream().ReadExactlyAsync(ack,ct);
            if (ack[0] != 6) throw new InvalidDataException("Invalid LAN acknowledgment.");
            if (i > 0) latency.Add(clock.Elapsed.TotalMilliseconds);
            progress?.Report(new("tcp-latency",(i+1)*20d/6));
        }
        double download = await Transfer(false,20), upload = await Transfer(true,60);
        token.ThrowIfCancellationRequested();
        var ordered = latency.Order().ToArray();
        return new($"lan-tcp-v1/bytes{payloadMiB*1048576}/single-stream/latency5","LAN",$"{address}:{port}",started,watch.Elapsed.TotalSeconds,
            [new("download",download,"Mbit/s"),new("upload",upload,"Mbit/s"),new("tcp-latency",ordered[ordered.Length/2],"ms",false),
             new("tcp-jitter",latency.Zip(latency.Skip(1),(a,b) => Math.Abs(b-a)).Average(),"ms",false)],points.ToArray(),
            [$"{payloadMiB} MiB in each direction; one TCP stream. LAN session code is excluded from reports.",
             "Latency includes TCP connection and protocol exchange, not ICMP. Upload includes the receiver's full-payload acknowledgment.",
             "Both computers, VPN, network route and software can limit the result. Plaintext protocol is for a trusted private LAN; not compatible with iperf."]);

        async Task<TcpClient> Connect(byte operation)
        {
            var peer = new TcpClient { NoDelay = true };
            try
            {
                await peer.ConnectAsync(address,port,ct);
                byte[] header = new byte[HeaderSize]; Magic.CopyTo(header,0); header[8] = operation; secret.CopyTo(header,9);
                await peer.GetStream().WriteAsync(header,ct); return peer;
            }
            catch { peer.Dispose(); throw; }
        }
        async Task<double> Transfer(bool write,double basePercent)
        {
            var clock = Stopwatch.StartNew(); using var peer = await Connect((byte)(write?'U':'D'));
            var stream = peer.GetStream(); int length = payloadMiB*1048576; byte[] size = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(size,length); await stream.WriteAsync(size,ct);
            var buffer = RandomNumberGenerator.GetBytes(65536); int count = 0, lastCount = 0; double lastTime = 0;
            while (count < length)
            {
                int next = Math.Min(buffer.Length,length-count);
                if (write) await stream.WriteAsync(buffer.AsMemory(0,next),ct);
                else await stream.ReadExactlyAsync(buffer.AsMemory(0,next),ct);
                count += next; double elapsed = clock.Elapsed.TotalSeconds;
                if (elapsed-lastTime >= .2)
                {
                    double rate = (count-lastCount)*8/1_000_000d/(elapsed-lastTime);
                    points.Add(new(watch.Elapsed.TotalSeconds,write?"upload":"download",rate));
                    progress?.Report(new(write?"upload":"download",basePercent+count*39d/length,rate,"Mbit/s"));
                    lastTime = elapsed; lastCount = count;
                }
            }
            if (write)
            {
                var ack = new byte[1]; await stream.ReadExactlyAsync(ack,ct);
                if (ack[0] != 6) throw new InvalidDataException("The LAN server did not acknowledge the upload.");
            }
            double result = count*8/1_000_000d/clock.Elapsed.TotalSeconds;
            points.Add(new(watch.Elapsed.TotalSeconds,write?"upload":"download",result)); return result;
        }
    }
}
