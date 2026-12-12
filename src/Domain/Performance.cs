namespace WinToolkit.Domain;

public sealed record Measurement(string Id, double Value, string Unit, bool HigherIsBetter = true);
public sealed record PerformancePoint(double Seconds, string Series, double Value);
public sealed record PerformanceProgress(string Phase, double Percent, double? Value = null, string Unit = "");
public sealed record PerformanceRun(string Method, string Category, string Target, DateTimeOffset Started,
    double Seconds, Measurement[] Measurements, PerformancePoint[] Points, string[] Notes)
{
    public string ComparisonKey => $"{Method}|{Target}";
}
public sealed record PerformanceReport(int SchemaVersion, string Computer, string Hardware, string Toolkit,
    DateTimeOffset Exported, PerformanceRun[] Runs)
{
    public PerformanceRun[] Reference { get; init; } = [];
    public MonitorPoint[] Monitoring { get; init; } = [];
    public string? Adapter { get; init; }
}
public sealed record MonitorPoint(DateTimeOffset Captured, double? Cpu, double Memory,
    double? DiskRead, double? DiskWrite, double? Receive, double? Send);

public static class PerformanceComparison
{
    public static double? Change(Measurement current, Measurement previous)
    {
        if (current.Id != previous.Id || current.Unit != previous.Unit || previous.Value <= 0 ||
            !double.IsFinite(current.Value) || !double.IsFinite(previous.Value)) return null;
        double change = 100d * (current.Value / previous.Value - 1d);
        return double.IsFinite(change) ? change : null;
    }

    public static bool Compatible(PerformanceReport current, PerformanceReport previous) =>
        current.SchemaVersion == 2 && previous.SchemaVersion == 2 && current.Hardware != "unavailable" && previous.Hardware != "unavailable" &&
        current.Computer == previous.Computer && current.Hardware == previous.Hardware;
}
