using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;

namespace WinToolkit.Desktop;

internal sealed partial class ShellModel
{
    private ComputerReport? computerReport;
    private RuntimeSample? runtimeSample;
    private readonly RuntimeStatistics statistics = new();
    private readonly List<BenchmarkResult> benchmarks = [];
    private string? monitorError;
    private Func<bool,string?> reportPath = _ => null;
    public bool IncludeHardware { get; set; } = true;
    public bool IncludeDrivers { get; set; } = true;
    public bool IncludePrograms { get; set; } = true;
    public Visibility ReportsVisible => Visible("Reports");
    public Visibility PerformanceVisible => Visible("Performance");
    public bool CanEditReport => !IsBusy;
    public ICommand CollectReport { get; private set; } = null!;
    public ICommand SaveComputerReport { get; private set; } = null!;
    public ICommand Benchmark { get; private set; } = null!;
    public ICommand SaveBenchmarks { get; private set; } = null!;
    public string ReportPreview => computerReport == null ? this["ReportEmpty"] : ComputerReports.Summary(computerReport,polish);
    public string CpuLive => runtimeSample?.CpuPercent is { } value ? $"{value:N1}%" : "—";
    public double CpuValue => runtimeSample?.CpuPercent ?? 0;
    public double RamValue => runtimeSample?.MemoryPercent ?? 0;
    public string RamLive => runtimeSample is { } s ?
        $"{(s.TotalMemory-s.AvailableMemory)/1073741824d:N1} / {s.TotalMemory/1073741824d:N1} GiB · {s.MemoryPercent:N1}%" : "—";
    public string MonitorDetail => monitorError ?? (runtimeSample is { } s ?
        $"{s.Captured.ToLocalTime():T} · {this["Uptime"]} {s.Uptime:d\\.hh\\:mm\\:ss} · WinToolkit {s.ToolkitWorkingSet/1048576d:N0} MiB" : "—");
    public string BenchmarkOutput => benchmarks.Count == 0 ? this["BenchmarkEmpty"] : string.Join("\n\n",benchmarks.Select(FormatBenchmark));
    private string FormatBenchmark(BenchmarkResult b) =>
        $"{b.Started.ToLocalTime():g} · {b.Workload}\n{b.MiBPerSecond:N1} MiB/s · {b.Seconds:N2} s · {this["Workers"]} {b.Workers}";

    public void ConfigureReports(Func<bool,string?> choosePath)
    {
        reportPath = choosePath;
        CollectReport = new UiCommand(async _ => await Guard(async () =>
        {
            if (!IncludeHardware && !IncludeDrivers && !IncludePrograms) { SetStatus("PickScope"); return; }
            using var cancel = new CancellationTokenSource();
            active = cancel;
            Notify();
            try
            {
                var scope = new ReportScope(IncludeHardware,IncludeDrivers,IncludePrograms);
                // Replace the previous snapshot only after the complete collection succeeds.
                computerReport = await Task.Run(() => ComputerReports.CollectAsync(scope,typeof(ShellModel).Assembly.GetName().Version!.ToString(3),cancel.Token));
                SetStatus(computerReport.Sections.Any(s => s.Error != null) ? "PartialReport" : "Done");
            }
            finally { active = null; Notify(); }
        }), () => !IsBusy);
        SaveComputerReport = new UiCommand(async _ => await Guard(async () =>
        {
            if (reportPath(false) is not { } path) { SetStatus("Aborted"); return; }
            await ComputerReports.SaveAsync(computerReport!,path,polish);
            SetStatus("Saved", " · " + path);
        }), () => !IsBusy && computerReport != null);
        Benchmark = new UiCommand(async p => await Guard(async () =>
        {
            using var cancel = new CancellationTokenSource();
            active = cancel;
            Notify();
            try
            {
                var check = (string?)p == "cpu"
                    ? await Task.Run(() => PerformanceChecks.CpuAsync(cancel.Token))
                    : await Task.Run(() => PerformanceChecks.Memory(cancel.Token));
                benchmarks.Add(check);
                if (benchmarks.Count > 20) benchmarks.RemoveAt(0);
                await Journal("performance.check", () => Task.FromResult((0,FormatBenchmark(check))));
            }
            finally { active = null; Notify(); }
        }), () => !IsBusy);
        SaveBenchmarks = new UiCommand(async _ => await Guard(async () =>
        {
            if (reportPath(true) is not { } path) { SetStatus("Aborted"); return; }
            var data = new { schemaVersion = 1, computer = Environment.MachineName, toolkit = ProductTitle,
                exportedAt = DateTimeOffset.UtcNow, latestSample = runtimeSample, benchmarks = benchmarks.ToArray() };
            await ComputerReports.SaveTextAsync(path,JsonSerializer.Serialize(data,new JsonSerializerOptions { WriteIndented = true }));
            SetStatus("Saved", " · " + path);
        }), () => !IsBusy && benchmarks.Count > 0);
    }

    public void SamplePerformance()
    {
        if (section != "Performance") return;
        try { runtimeSample = statistics.Read(); monitorError = null; }
        catch (Exception ex) { monitorError = ex.Message; }
        foreach (var name in new[]{nameof(CpuLive),nameof(CpuValue),nameof(RamLive),nameof(RamValue),nameof(MonitorDetail)}) Notify(name);
    }
}
