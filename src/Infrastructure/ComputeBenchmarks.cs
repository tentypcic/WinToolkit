using System.Diagnostics;
using System.Security.Cryptography;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public static class ComputeBenchmarks
{
    public static async Task<PerformanceRun> CpuAsync(int workers, CancellationToken token,
        IProgress<PerformanceProgress>? progress = null, int seconds = 5)
    {
        if (workers is < 1 or > 64 || seconds is < 1 or > 30) throw new ArgumentOutOfRangeException(nameof(workers));
        token.ThrowIfCancellationRequested();
        var buffers = Enumerable.Range(0,workers).Select(_ => RandomNumberGenerator.GetBytes(1024*1024)).ToArray();
        var points = new List<PerformancePoint>();
        long bytes = 0;
        using var ready = new CountdownEvent(workers);
        using var start = new ManualResetEventSlim();
        var watch = new Stopwatch();
        var tasks = buffers.Select(buffer => Task.Factory.StartNew(() =>
        {
            try { token.ThrowIfCancellationRequested(); SHA256.HashData(buffer); }
            finally { ready.Signal(); }
            start.Wait(token);
            Span<byte> digest = stackalloc byte[32];
            while (watch.Elapsed.TotalSeconds < seconds)
            {
                token.ThrowIfCancellationRequested();
                SHA256.HashData(buffer,digest);
                Interlocked.Add(ref bytes,buffer.Length);
            }
        },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default)).ToArray();
        var complete = Task.WhenAll(tasks);
        try { await Task.Run(() => ready.Wait(token),CancellationToken.None).ConfigureAwait(false); }
        catch
        {
            start.Set();
            try { await complete.ConfigureAwait(false); } catch { }
            throw;
        }
        var started = DateTimeOffset.UtcNow;
        watch.Start(); start.Set();
        long lastBytes = 0;
        double lastTime = 0;
        while (!complete.IsCompleted)
        {
            await Task.WhenAny(complete,Task.Delay(200,CancellationToken.None)).ConfigureAwait(false);
            double elapsed = watch.Elapsed.TotalSeconds;
            long current = Interlocked.Read(ref bytes);
            double rate = (current-lastBytes)/1048576d/Math.Max(.001,elapsed-lastTime);
            points.Add(new(elapsed,"CPU",rate));
            progress?.Report(new("CPU",Math.Min(100,elapsed/seconds*100),rate,"MiB/s"));
            lastBytes = current; lastTime = elapsed;
        }
        await complete.ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        double duration = watch.Elapsed.TotalSeconds;
        return new($"cpu-sha256-v2/w{workers}/b1048576/s{seconds}","CPU",$"workers={workers}",started,
            duration,[new("throughput",bytes/1048576d/duration,"MiB/s"),new("processed-bytes",bytes,"bytes")],points.ToArray(),
            ["SHA-256, 1 MiB per worker; runtime CPU instruction acceleration may affect the result.","Throughput of this workload; not a whole-CPU rating."]);
    }

    public static PerformanceRun Memory(CancellationToken token,IProgress<PerformanceProgress>? progress = null,int seconds = 5)
    {
        if (seconds is < 1 or > 30) throw new ArgumentOutOfRangeException(nameof(seconds));
        token.ThrowIfCancellationRequested();
        const int size = 32*1024*1024;
        var source = RandomNumberGenerator.GetBytes(size); var target = new byte[size];
        Buffer.BlockCopy(source,0,target,0,size);
        var started = DateTimeOffset.UtcNow; var watch = Stopwatch.StartNew();
        long bytes = 0, lastBytes = 0; double lastTime = 0;
        var points = new List<PerformancePoint>();
        while (watch.Elapsed.TotalSeconds < seconds)
        {
            token.ThrowIfCancellationRequested();
            Buffer.BlockCopy(source,0,target,0,size); bytes += size;
            double elapsed = watch.Elapsed.TotalSeconds;
            if (elapsed-lastTime >= .2)
            {
                double rate = (bytes-lastBytes)/1048576d/(elapsed-lastTime);
                points.Add(new(elapsed,"RAM",rate)); progress?.Report(new("RAM",elapsed/seconds*100,rate,"MiB/s"));
                lastTime = elapsed; lastBytes = bytes;
            }
        }
        double duration = watch.Elapsed.TotalSeconds;
        token.ThrowIfCancellationRequested();
        if (!source.AsSpan().SequenceEqual(target)) throw new InvalidDataException("Memory copy verification failed.");
        return new($"memory-copy-v2/b{size}/s{seconds}","RAM","32 MiB",started,duration,
            [new("throughput",bytes/1048576d/duration,"MiB/s"),new("processed-bytes",bytes,"bytes")],points.ToArray(),
            ["32 MiB Buffer.BlockCopy; copied bytes counted once. CPU caches and runtime affect the result.","Last copy verified. This is not a full memory error or stability test."]);
    }
}
