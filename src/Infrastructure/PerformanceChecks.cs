using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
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

// Compatibility API for v0.6–0.9 consumers; measurements use the versioned engine.
public static class PerformanceChecks
{
    public const int DurationSeconds = 5;
    public static async Task<BenchmarkResult> CpuAsync(CancellationToken token)
    {
        int workers = Math.Min(Environment.ProcessorCount,4);
        var result = await ComputeBenchmarks.CpuAsync(workers,token).ConfigureAwait(false);
        return new("SHA-256 / 1 MiB",result.Started,result.Seconds,
            (long)result.Measurements.Single(m => m.Id == "processed-bytes").Value,workers,1,true);
    }
    public static BenchmarkResult Memory(CancellationToken token)
    {
        var result = ComputeBenchmarks.Memory(token);
        return new("Memory copy / 32 MiB",result.Started,result.Seconds,
            (long)result.Measurements.Single(m => m.Id == "processed-bytes").Value,1,32,true);
    }
}
