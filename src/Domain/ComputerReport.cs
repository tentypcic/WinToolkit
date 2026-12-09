using System.Text.Json;

namespace WinToolkit.Domain;

public sealed record ReportSection(string Id, JsonElement[] Rows, string? Error);
public sealed record ComputerReport(int SchemaVersion, string Computer, string WindowsUser, string ToolkitVersion,
    DateTimeOffset Started, DateTimeOffset Completed, ReportSection[] Sections);
public sealed record ReportScope(bool Hardware = true, bool Drivers = true, bool Programs = true);
public sealed record BenchmarkResult(string Workload, DateTimeOffset Started, double Seconds, long Bytes,
    int Workers, int BufferMiB, bool Completed)
{
    public double MiBPerSecond => Bytes / 1048576d / Seconds;
}
