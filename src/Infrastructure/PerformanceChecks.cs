using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public sealed record RuntimeSample(DateTimeOffset Captured, double? CpuPercent, ulong TotalMemory, ulong AvailableMemory,
    long ToolkitWorkingSet, TimeSpan Uptime)
{
    public double MemoryPercent => TotalMemory == 0 ? 0 : (TotalMemory - AvailableMemory) * 100d / TotalMemory;
}

[SupportedOSPlatform("windows")]
public sealed class RuntimeStatistics
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Size, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile,
            TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }
    [DllImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus memory);
    [DllImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    private (long Idle, long Total)? previous;

    public RuntimeSample Read()
    {
        double? percent = null;
        if (GetSystemTimes(out var idle,out var kernel,out var user))
        {
            var total = kernel + user;
            if (previous is { } last && total > last.Total && Environment.ProcessorCount <= 64)
                percent = Math.Clamp(100d * (1 - (idle-last.Idle) / (double)(total-last.Total)),0,100);
            previous = (idle,total);
        }
        var memory = new MemoryStatus { Size = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref memory)) throw new Win32Exception(Marshal.GetLastWin32Error());
        using var process = Process.GetCurrentProcess();
        return new(DateTimeOffset.UtcNow,percent,memory.TotalPhysical,memory.AvailablePhysical,
            process.WorkingSet64,TimeSpan.FromMilliseconds(Environment.TickCount64));
    }
}

public static class PerformanceChecks
{
    public const int DurationSeconds = 5;
    public static async Task<BenchmarkResult> CpuAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        int workers = Math.Min(Environment.ProcessorCount,4);
        // Preallocate and warm up each worker before starting the timed window.
        var buffers = Enumerable.Range(0,workers).Select(_ => RandomNumberGenerator.GetBytes(1024 * 1024)).ToArray();
        foreach (var buffer in buffers) SHA256.HashData(buffer);
        var started = DateTimeOffset.UtcNow;
        var watch = Stopwatch.StartNew();
        var jobs = buffers.Select(buffer => Task.Run(() =>
        {
            long bytes = 0;
            Span<byte> digest = stackalloc byte[32];
            while (watch.Elapsed.TotalSeconds < DurationSeconds)
            {
                token.ThrowIfCancellationRequested();
                SHA256.HashData(buffer,digest);
                bytes += buffer.Length;
            }
            return bytes;
        },token)).ToArray();
        var counts = await Task.WhenAll(jobs).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return new("SHA-256 / 1 MiB",started,watch.Elapsed.TotalSeconds,counts.Sum(),workers,1,true);
    }

    public static BenchmarkResult Memory(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        const int size = 32 * 1024 * 1024;
        var source = RandomNumberGenerator.GetBytes(size);
        var target = new byte[size];
        Buffer.BlockCopy(source,0,target,0,size);
        var started = DateTimeOffset.UtcNow;
        var watch = Stopwatch.StartNew();
        long bytes = 0;
        while (watch.Elapsed.TotalSeconds < DurationSeconds)
        {
            token.ThrowIfCancellationRequested();
            Buffer.BlockCopy(source,0,target,0,size);
            bytes += size;
        }
        double elapsed = watch.Elapsed.TotalSeconds;
        token.ThrowIfCancellationRequested();
        if (!source.AsSpan().SequenceEqual(target)) throw new InvalidDataException("Memory copy verification failed.");
        return new("Buffer.BlockCopy / 32 MiB",started,elapsed,bytes,1,32,true);
    }
}
