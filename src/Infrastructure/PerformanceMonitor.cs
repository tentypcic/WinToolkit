using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public sealed record MonitorAdapter(string Id, string Name);

[SupportedOSPlatform("windows")]
public sealed class PerformanceMonitor : IDisposable
{
    private readonly RuntimeStatistics runtime = new();
    private readonly DiskCounters disk = new();
    private (string Id, long Received, long Sent, long Timestamp)? previous;
    public static MonitorAdapter[] Adapters() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.OperationalStatus == OperationalStatus.Up)
        .Select(n => new MonitorAdapter(n.Id,n.Name)).OrderBy(n => n.Name).ToArray();

    public (RuntimeSample Runtime, MonitorPoint Point) Read(string? adapterId)
    {
        var sample = runtime.Read();
        var (read,write) = disk.Read();
        double? receive = null, send = null;
        try
        {
            var adapter = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Id == adapterId && n.OperationalStatus == OperationalStatus.Up);
            if (adapter != null)
            {
                var stats = adapter.GetIPStatistics();
                long now = System.Diagnostics.Stopwatch.GetTimestamp();
                if (previous is { } p && p.Id == adapter.Id && stats.BytesReceived >= p.Received && stats.BytesSent >= p.Sent)
                {
                    double seconds = System.Diagnostics.Stopwatch.GetElapsedTime(p.Timestamp,now).TotalSeconds;
                    if (seconds > 0)
                    {
                        receive = (stats.BytesReceived-p.Received)*8d/1_000_000/seconds;
                        send = (stats.BytesSent-p.Sent)*8d/1_000_000/seconds;
                    }
                }
                previous = (adapter.Id,stats.BytesReceived,stats.BytesSent,now);
            }
            else previous = null;
        }
        catch (NetworkInformationException) { previous = null; }
        return (sample,new(sample.Captured,sample.CpuPercent,sample.MemoryPercent,read,write,receive,send));
    }
    public void Dispose() => disk.Dispose();

    private sealed class DiskCounters : IDisposable
    {
        private IntPtr query, read, write;
        [StructLayout(LayoutKind.Explicit)]
        private struct Value { [FieldOffset(0)] public uint Status; [FieldOffset(8)] public double Number; }
        [DllImport("pdh.dll")] private static extern uint PdhOpenQueryW(IntPtr source,UIntPtr user,out IntPtr query);
        [DllImport("pdh.dll",CharSet=CharSet.Unicode)] private static extern uint PdhAddEnglishCounterW(IntPtr query,string path,UIntPtr user,out IntPtr counter);
        [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll")] private static extern uint PdhGetFormattedCounterValue(IntPtr counter,uint format,out uint type,out Value value);
        [DllImport("pdh.dll")] private static extern uint PdhCloseQuery(IntPtr query);
        public DiskCounters()
        {
            if (PdhOpenQueryW(IntPtr.Zero,UIntPtr.Zero,out query) != 0) return;
            if (PdhAddEnglishCounterW(query,@"\PhysicalDisk(_Total)\Disk Read Bytes/sec",UIntPtr.Zero,out read) != 0 ||
                PdhAddEnglishCounterW(query,@"\PhysicalDisk(_Total)\Disk Write Bytes/sec",UIntPtr.Zero,out write) != 0)
                Dispose();
            if (query != IntPtr.Zero) PdhCollectQueryData(query);
        }
        public (double?,double?) Read()
        {
            if (query == IntPtr.Zero || PdhCollectQueryData(query) != 0) return (null,null);
            return (Get(read),Get(write));
        }
        private static double? Get(IntPtr counter) =>
            PdhGetFormattedCounterValue(counter,0x200,out _,out var value) == 0 && value.Status is 0 or 1 &&
            double.IsFinite(value.Number) && value.Number >= 0 ? value.Number/1048576d : null;
        public void Dispose() { if (query != IntPtr.Zero) { PdhCloseQuery(query); query = IntPtr.Zero; } }
    }
}
