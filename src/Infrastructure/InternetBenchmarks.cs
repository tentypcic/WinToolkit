using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public sealed record SpeedServer(string Name, Uri Download, Uri Upload, Uri Latency)
{
    public string Caption => $"{Name} · {Download.Host}";
}

public static class InternetBenchmarks
{
    public const string DirectoryUrl = "https://librespeed.org/backend-servers/servers.php";
    public static HttpClient CreateClient() => new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.None,
        ConnectTimeout = TimeSpan.FromSeconds(8), PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    }) { Timeout = TimeSpan.FromSeconds(60) };

    public static async Task<SpeedServer[]> ServersAsync(HttpClient client,CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,DirectoryUrl);
        using var response = await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
        response.EnsureSuccessStatusCode();
        await using var body = await response.Content.ReadAsStreamAsync(token);
        using var memory = new MemoryStream(); var buffer = new byte[16384]; int read;
        while ((read = await body.ReadAsync(buffer,token)) > 0)
        {
            if (memory.Length+read > 1024*1024) throw new InvalidDataException("Server directory exceeds its size limit.");
            memory.Write(buffer,0,read);
        }
        return ParseServers(memory.ToArray());
    }

    public static SpeedServer[] ParseServers(byte[] json)
    {
        if (json.Length > 1024*1024) throw new InvalidDataException("Server directory too large.");
        using var document = JsonDocument.Parse(json,new JsonDocumentOptions { MaxDepth = 16 });
        if (document.RootElement.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Invalid server directory.");
        var result = new List<SpeedServer>();
        foreach (var row in document.RootElement.EnumerateArray().Take(500))
        {
            if (row.ValueKind != JsonValueKind.Object) continue;
            string Text(string key) => row.TryGetProperty(key,out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
            string origin = Text("server"); if (origin.StartsWith("//")) origin = "https:"+origin;
            if (!Uri.TryCreate(origin.TrimEnd('/')+"/",UriKind.Absolute,out var root) || root.Scheme != "https" || root.UserInfo.Length != 0 || root.Query.Length != 0) continue;
            Uri? Endpoint(string field)
            {
                string path = Text(field);
                if (path.Length == 0 || !Uri.TryCreate(root,path,out var uri) || uri.Scheme != "https" || uri.Authority != root.Authority || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 || uri.AbsoluteUri.Length > 1000) return null;
                return uri;
            }
            var down = Endpoint("dlURL"); var up = Endpoint("ulURL"); var ping = Endpoint("pingURL");
            string name = new(Text("name").Where(c => !char.IsControl(c)).Take(120).ToArray());
            if (down != null && up != null && ping != null && name.Length > 0) result.Add(new(name,down,up,ping));
        }
        return result.DistinctBy(s => s.Download.AbsoluteUri).OrderBy(s => s.Name).ToArray();
    }

    public static async Task<PerformanceRun> RunAsync(HttpClient client,SpeedServer server,int payloadMiB,
        CancellationToken token,IProgress<PerformanceProgress>? progress = null)
    {
        if (payloadMiB is not (4 or 16 or 64)) throw new ArgumentOutOfRangeException(nameof(payloadMiB));
        foreach (var uri in new[]{server.Download,server.Upload,server.Latency})
            if (uri.Scheme != "https" || uri.UserInfo.Length != 0) throw new ArgumentException("Public tests require HTTPS endpoints.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        var ct = timeout.Token;
        long payload = payloadMiB*1048576L;
        var started = DateTimeOffset.UtcNow; var watch = Stopwatch.StartNew();
        var points = new List<PerformancePoint>(); var latencies = new List<double>();
        // First request warms the HTTP/TLS connection; it is not included in latency statistics.
        for (int i = 0; i < 6; i++)
        {
            using var request = Request(HttpMethod.Get,Query(server.Latency,"r="+Guid.NewGuid().ToString("N")));
            var timer = Stopwatch.StartNew();
            using var response = await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            byte[] tiny = new byte[4096];
            int received = 0, count;
            while ((count = await stream.ReadAsync(tiny,ct)) > 0)
                if ((received += count) > 16384) throw new InvalidDataException("Unexpected latency response.");
            if (i > 0) latencies.Add(timer.Elapsed.TotalMilliseconds);
            progress?.Report(new("http-latency",(i+1)*20d/6));
        }
        var downloadClock = Stopwatch.StartNew();
        long downloaded = 0;
        using (var request = Request(HttpMethod.Get,Query(server.Download,$"ckSize={payloadMiB}&r={Guid.NewGuid():N}")))
        using (var response = await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct))
        {
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentEncoding.Count != 0 ||
                !string.Equals(response.Content.Headers.ContentType?.MediaType,"application/octet-stream",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Download endpoint did not return uncompressed binary test data.");
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var buffer = new byte[65536]; double last = 0; long lastBytes = 0;
            while (downloaded < payload)
            {
                int count = await stream.ReadAsync(buffer.AsMemory(0,(int)Math.Min(buffer.Length,payload-downloaded)),ct);
                if (count == 0) throw new EndOfStreamException("The download test ended before the requested payload arrived.");
                downloaded += count;
                double elapsed = downloadClock.Elapsed.TotalSeconds;
                if (elapsed-last >= .2)
                {
                    double rate = (downloaded-lastBytes)*8/1_000_000d/(elapsed-last);
                    points.Add(new(watch.Elapsed.TotalSeconds,"download",rate));
                    progress?.Report(new("download",20+downloaded*40d/payload,rate,"Mbit/s"));
                    last = elapsed; lastBytes = downloaded;
                }
            }
        }
        double downSeconds = downloadClock.Elapsed.TotalSeconds;
        var content = new PayloadContent(payload,(bytes,elapsed) =>
        {
            double rate = bytes*8/1_000_000d/Math.Max(.001,elapsed);
            points.Add(new(watch.Elapsed.TotalSeconds,"upload",rate));
            progress?.Report(new("upload",60+bytes*39d/payload,rate,"Mbit/s"));
        });
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        double upSeconds;
        using (var request = Request(HttpMethod.Post,server.Upload))
        {
            request.Content = content;
            var uploadClock = Stopwatch.StartNew();
            using var response = await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
            response.EnsureSuccessStatusCode();
            upSeconds = uploadClock.Elapsed.TotalSeconds;
            if (content.Written != payload) throw new InvalidDataException("The server did not accept the complete upload payload.");
        }
        token.ThrowIfCancellationRequested();
        var ordered = latencies.Order().ToArray(); double latency = ordered[ordered.Length/2];
        double jitter = latencies.Zip(latencies.Skip(1),(a,b) => Math.Abs(b-a)).Average();
        double download = payload*8/1_000_000d/downSeconds, upload = payload*8/1_000_000d/upSeconds;
        points.Add(new(watch.Elapsed.TotalSeconds,"download",download)); points.Add(new(watch.Elapsed.TotalSeconds,"upload",upload));
        progress?.Report(new("done",100));
        return new($"http-librespeed-v1/bytes{payload}/single-stream/latency5","Internet",
            server.Download.GetLeftPart(UriPartial.Path)+" | "+server.Upload.GetLeftPart(UriPartial.Path),started,watch.Elapsed.TotalSeconds,
            [new("download",download,"Mbit/s"),new("upload",upload,"Mbit/s"),new("http-latency",latency,"ms",false),new("http-jitter",jitter,"ms",false),
             new("download-bytes",downloaded,"bytes"),new("upload-bytes",content.Written,"bytes")],points.ToArray(),
            [$"{server.Name}; {server.Download}; {payloadMiB} MiB in each direction; OS routing, proxy and VPN apply.",
             "One HTTP stream; elapsed time includes request/response overhead. Latency is HTTP RTT, not ICMP ping. Upload requires a successful response and complete payload submission.",
             "Small, short transfers can understate connection capacity. This is path performance to the chosen server, not a rating of the network adapter.",
             "Test content only; no computer reports, user files, telemetry or IP-location service are submitted."]);
    }

    private static Uri Query(Uri uri,string query) => new UriBuilder(uri) { Query = query }.Uri;
    private static HttpRequestMessage Request(HttpMethod method,Uri uri)
    {
        var r = new HttpRequestMessage(method,uri);
        r.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true,NoStore = true };
        r.Headers.AcceptEncoding.ParseAdd("identity"); return r;
    }
    private sealed class PayloadContent(long length,Action<long,double> progress) : HttpContent
    {
        public long Written { get; private set; }
        protected override bool TryComputeLength(out long size) { size = length; return true; }
        protected override Task SerializeToStreamAsync(Stream stream,TransportContext? context) => Write(stream,CancellationToken.None);
        protected override Task SerializeToStreamAsync(Stream stream,TransportContext? context,CancellationToken token) => Write(stream,token);
        private async Task Write(Stream stream,CancellationToken token)
        {
            var buffer = RandomNumberGenerator.GetBytes(65536); var clock = Stopwatch.StartNew(); double last = 0;
            while (Written < length)
            {
                int count = (int)Math.Min(buffer.Length,length-Written);
                await stream.WriteAsync(buffer.AsMemory(0,count),token); Written += count;
                double elapsed = clock.Elapsed.TotalSeconds;
                if (elapsed-last >= .2) { progress(Written,elapsed); last = elapsed; }
            }
        }
    }
}
