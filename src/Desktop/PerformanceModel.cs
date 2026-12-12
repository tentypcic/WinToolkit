using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Input;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;

namespace WinToolkit.Desktop;

internal sealed record PerformanceSeries(string Id,string Caption);
internal sealed record MetricRow(string Caption,string Value,string Previous,string Change,bool? Improved);
internal sealed partial class ShellModel
{
    private readonly List<MonitorPoint> monitorPoints = [];
    private readonly List<PerformanceRun> performanceRuns = [];
    private PerformanceMonitor? performanceMonitor;
    private RuntimeSample? runtimeSample;
    private PerformanceRun? selectedRun;
    private string? resultSeries;
    private PerformanceReport? reference;
    private Func<string?> openPerformanceReport = () => null;
    private string performanceState = "PerformanceReady", performanceExtra = "";
    private double performanceProgress;
    private IProgress<PerformanceProgress>? activeProgress;
    private int performanceGeneration;
    private string diskFolder = Path.GetTempPath();
    private MonitorAdapter? monitorAdapter;
    public Visibility PerformanceVisible => Visible("Performance");
    public int PerformanceTab { get; set; }
    public ICommand Benchmark { get; private set; } = null!;
    public ICommand SaveBenchmarks { get; private set; } = null!;
    public ICommand LoadPerformanceReference { get; private set; } = null!;
    public ICommand UsePerformanceReference { get; private set; } = null!;
    public ICommand PickDiskFolder { get; private set; } = null!;
    public ICommand RunDiskBenchmark { get; private set; } = null!;
    public ICommand LoadSpeedServers { get; private set; } = null!;
    public ICommand RunInternetBenchmark { get; private set; } = null!;
    public ICommand RunLanBenchmark { get; private set; } = null!;
    public ICommand StartLanServer { get; private set; } = null!;
    public ICommand RefreshPerformanceAdapters { get; private set; } = null!;
    public MonitorAdapter[] PerformanceAdapters { get; private set; } = [];
    public MonitorAdapter? PerformanceAdapter { get => monitorAdapter; set { if (monitorAdapter?.Id == value?.Id) return; monitorAdapter = value; monitorPoints.Clear(); Notify(); } }
    public SpeedServer[] SpeedServers { get; private set; } = [];
    public SpeedServer? SpeedServer { get; set; }
    public int[] NetworkPayloadOptions { get; } = [4,16,64];
    public int NetworkPayloadMiB { get; set; } = 16;
    public string LanHost { get; set; } = "";
    public string LanPort { get; set; } = "5201";
    public string LanSession { get; set; } = "";
    public string[] LanAddresses { get; private set; } = ["127.0.0.1"];
    public string LanAddress { get; set; } = "127.0.0.1";
    public string LanServerCode { get; private set; } = "";
    public string DiskFolder { get => diskFolder; set { diskFolder = value; Notify(nameof(DiskFolder)); } }
    public bool CanEditPerformance => !IsBusy;
    public bool ExportSelectedRun { get; set; }
    public string CpuLive => runtimeSample?.CpuPercent is { } value ? $"{value:N1}%" : "—";
    public string RamLive => runtimeSample is { } s ? $"{(s.TotalMemory-s.AvailableMemory)/1073741824d:N1} / {s.TotalMemory/1073741824d:N1} GiB · {s.MemoryPercent:N1}%" : "—";
    private static string Rate(double? rate,string unit) => rate is { } value ? $"{value:N1} {unit}" : "—";
    public string DiskReadLive => Rate(monitorPoints.LastOrDefault()?.DiskRead,"MiB/s");
    public string DiskWriteLive => Rate(monitorPoints.LastOrDefault()?.DiskWrite,"MiB/s");
    public string NetworkReceiveLive => Rate(monitorPoints.LastOrDefault()?.Receive,"Mbit/s");
    public string NetworkSendLive => Rate(monitorPoints.LastOrDefault()?.Send,"Mbit/s");
    public MonitorPoint[] Monitoring => monitorPoints.ToArray();
    public string MonitorDetail => runtimeSample is { } s ? $"{s.Captured.ToLocalTime():T} · {this["Uptime"]} {s.Uptime:d\\.hh\\:mm\\:ss} · WinToolkit {s.ToolkitWorkingSet/1048576d:N0} MiB" : "—";
    public string MonitorRange => monitorPoints.Count < 2 ? this["MonitorWarmup"] : $"{monitorPoints[0].Captured.ToLocalTime():T} – {monitorPoints[^1].Captured.ToLocalTime():T} · {this["SampleInterval"]}";
    public string PerformanceState => this[performanceState]+performanceExtra;
    public double PerformanceProgress => performanceProgress;
    public bool PerformanceIndeterminate => IsBusy && (performanceState is "LoadingServers" or "LanListening");
    public string MultiCpuLabel => string.Format(this["CpuMulti"],Math.Min(Environment.ProcessorCount,16));
    public PerformanceRun[] PerformanceRuns => performanceRuns.AsEnumerable().Reverse().ToArray();
    public PerformanceRun? SelectedPerformanceRun { get => selectedRun; set { selectedRun = value; resultSeries = null; Notify(); } }
    public string SelectedRunHeading => selectedRun == null ? this["NoPerformanceResults"] : $"{selectedRun.Category} · {selectedRun.Started.ToLocalTime():g}";
    public string SelectedRunDetails => selectedRun == null ? this["PerformanceResultHelp"] :
        $"{selectedRun.Method}\n{selectedRun.Target}\n{selectedRun.Seconds:N2} s\n" +
        this[selectedRun.Category switch { "CPU" or "RAM" => "ComputeHelp","Disk" => "DiskBenchmarkHelp","Internet" => "InternetHelp",_ => "LanHelp" }];
    public string SelectedRunNotes => selectedRun == null ? "" : string.Join("\n",selectedRun.Notes);
    public PerformanceSeries[] ResultSeries => selectedRun?.Points.Select(p => p.Series).Distinct()
        .Select(id => new PerformanceSeries(id,PerformanceReports.Metric(id,polish))).ToArray() ?? [];
    public PerformanceSeries? SelectedResultSeries
    {
        get => ResultSeries.FirstOrDefault(s => s.Id == resultSeries) ?? ResultSeries.FirstOrDefault();
        set { resultSeries = value?.Id; Notify(nameof(SelectedRunPoints)); Notify(nameof(SelectedResultSeries)); }
    }
    public PerformancePoint[] SelectedRunPoints => selectedRun?.Points.Where(p => p.Series == SelectedResultSeries?.Id).ToArray() ?? [];
    public string CpuSummary => Summary(monitorPoints.Select(p => p.Cpu),"%");
    public string RamSummary => Summary(monitorPoints.Select(p => (double?)p.Memory),"%");
    private string Summary(IEnumerable<double?> values,string unit)
    {
        var data = values.Where(v => v != null).Select(v => v!.Value).ToArray();
        return data.Length == 0 ? "—" : $"min / {this["Average"]} / max: {data.Min():N1} / {data.Average():N1} / {data.Max():N1} {unit}";
    }
    public MetricRow[] PerformanceMetrics => selectedRun?.Measurements.Where(m => m.Unit != "bytes").Select(metric =>
    {
        var baseline = reference?.Runs.LastOrDefault(r => r.ComparisonKey == selectedRun.ComparisonKey)?.Measurements.FirstOrDefault(m => m.Id == metric.Id);
        double? change = baseline == null ? null : PerformanceComparison.Change(metric,baseline);
        bool? better = change is { } delta && Math.Abs(delta) > .05 ? metric.HigherIsBetter ? delta > 0 : delta < 0 : null;
        return new MetricRow(PerformanceReports.Metric(metric.Id,polish),$"{metric.Value:N2} {metric.Unit}",
            baseline == null ? "—" : $"{this["Reference"]}: {baseline.Value:N2} {baseline.Unit}",change is { } c ? $"{this["ChangeResult"]}: {c:+0.0;-0.0;0.0}%" : "—",better);
    }).ToArray() ?? [];
    public string ReferenceLabel => reference == null ? this["NoPerformanceReference"] : $"{this["Reference"]}: {reference.Computer} · {reference.Exported.ToLocalTime():g}";

    public void ConfigurePerformance(Func<string?> chooseBaseline) => openPerformanceReport = chooseBaseline;
    private void InitializePerformance()
    {
        RefreshPerformanceAdapters = new UiCommand(async _ => await Guard(RefreshPerformanceDevices),() => !IsBusy);
        Benchmark = new UiCommand(async p => await RunPerformance(async token => (string?)p switch
        {
            "memory" => await Task.Run(() => ComputeBenchmarks.Memory(token,ProgressReporter())),
            "single" => await Task.Run(() => ComputeBenchmarks.CpuAsync(1,token,ProgressReporter())),
            _ => await Task.Run(() => ComputeBenchmarks.CpuAsync(Math.Min(Environment.ProcessorCount,16),token,ProgressReporter()))
        }),() => !IsBusy);
        PickDiskFolder = new UiCommand(_ => { if (dialogs.SourceFolder(this["DiskTestFolder"]) is { } path) DiskFolder = path; },() => !IsBusy);
        RunDiskBenchmark = new UiCommand(async _ =>
        {
            string folder = DiskFolder;
            if (!confirm(string.Format(this["DiskBenchmarkConfirm"],folder),this["Confirm"])) return;
            await RunPerformance(token => Task.Run(() => DiskBenchmarks.Run(folder,token,ProgressReporter()),token));
        },() => !IsBusy);
        LoadSpeedServers = new UiCommand(async _ => await Guard(async () =>
        {
            using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(30)); active = cancel; performanceProgress = 0;
            SetPerformanceState("LoadingServers"); Notify();
            try
            {
                using var client = InternetBenchmarks.CreateClient();
                SpeedServers = await InternetBenchmarks.ServersAsync(client,cancel.Token);
                SpeedServer = SpeedServers.FirstOrDefault();
                SetPerformanceState(SpeedServers.Length == 0 ? "NoSpeedServers" : "ServersLoaded");
            }
            catch (Exception error) { SetPerformanceState("PerformanceFailed"," · "+error.Message); throw; }
            finally { active = null; Notify(); }
        }),() => !IsBusy);
        RunInternetBenchmark = new UiCommand(async _ =>
        {
            var server = SpeedServer;
            if (server == null) { SetPerformanceState("PickSpeedServer"); return; }
            int payload = NetworkPayloadMiB;
            if (!confirm(string.Format(this["InternetBenchmarkConfirm"],server.Caption,2*payload),this["Confirm"])) return;
            await RunPerformance(async token =>
            {
                using var client = InternetBenchmarks.CreateClient();
                return await InternetBenchmarks.RunAsync(client,server,payload,token,ProgressReporter());
            });
        },() => !IsBusy);
        RunLanBenchmark = new UiCommand(async _ =>
        {
            if (!int.TryParse(LanPort,out int port)) { SetPerformanceState("InvalidLan"); return; }
            string host = LanHost.Trim(), key = LanSession.Trim(); int payload = NetworkPayloadMiB;
            if (!confirm(string.Format(this["LanBenchmarkConfirm"],host,port,2*payload),this["Confirm"])) return;
            await RunPerformance(token => LanBenchmarks.RunAsync(host,port,key,payload,token,ProgressReporter()));
        },() => !IsBusy);
        StartLanServer = new UiCommand(async _ =>
        {
            if (!IPAddress.TryParse(LanAddress,out var address) || !int.TryParse(LanPort,out int port) || port is < 1024 or > 65535)
            { SetPerformanceState("InvalidLan"); return; }
            if (!confirm(string.Format(this["LanServerConfirm"],address,port),this["Confirm"])) return;
            await Guard(async () =>
            {
                using var cancel = new CancellationTokenSource(); active = cancel;
                LanServerCode = LanBenchmarks.NewKey(); performanceProgress = 0; Notify();
                try { SetPerformanceState("LanListening"); await LanBenchmarks.ServeAsync(address,port,LanServerCode,cancel.Token); SetPerformanceState("LanStopped"); }
                catch (OperationCanceledException) { SetPerformanceState("LanStopped"); throw; }
                catch (Exception error) { SetPerformanceState("PerformanceFailed"," · "+error.Message); throw; }
                finally { LanServerCode = ""; active = null; Notify(); }
            });
        },() => !IsBusy);
        SaveBenchmarks = new UiCommand(async _ => await Guard(async () =>
        {
            if (reportPath(true) is not { } path) return;
            var report = CurrentPerformanceReport();
            if (ExportSelectedRun && selectedRun != null)
                report = report with { Runs = [selectedRun], Reference = report.Reference.Where(r => r.ComparisonKey == selectedRun.ComparisonKey).TakeLast(1).ToArray() };
            bool language = polish;
            await Task.Run(() => PerformanceReports.SaveAsync(report,path,language)); SetStatus("Saved"," · "+path);
        }),() => !IsBusy && performanceRuns.Count > 0);
        LoadPerformanceReference = new UiCommand(async _ => await Guard(async () =>
        {
            if (openPerformanceReport() is not { } path) return;
            var report = await PerformanceReports.LoadAsync(path,CancellationToken.None);
            if (!PerformanceComparison.Compatible(CurrentPerformanceReport(),report)) { SetPerformanceState("ReferenceMismatch"); return; }
            reference = report; Notify();
        }),() => !IsBusy);
        UsePerformanceReference = new UiCommand(_ => { reference = CurrentPerformanceReport() with { Runs = [selectedRun!] }; Notify(); },() => !IsBusy && selectedRun != null && HardwareFingerprint != "unavailable");
    }
    private string HardwareFingerprint => pc == null || pc.Cpu == "—" || pc.Ram == "—" ? "unavailable" :
        $"{pc.OS} | {pc.Cpu} | {pc.Ram} | {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}";
    private PerformanceReport CurrentPerformanceReport() => new(2,Environment.MachineName,HardwareFingerprint,ProductTitle,DateTimeOffset.UtcNow,performanceRuns.ToArray())
    { Reference = reference?.Runs ?? [], Monitoring = monitorPoints.ToArray(), Adapter = monitorAdapter?.Name };
    private async Task RunPerformance(Func<CancellationToken,Task<PerformanceRun>> work)
    {
        await Guard(async () =>
        {
            using var cancel = new CancellationTokenSource(); active = cancel; performanceProgress = 0;
            SetPerformanceState("PerformanceRunning");
            activeProgress = CreateProgress(++performanceGeneration); Notify();
            try
            {
                var result = await work(cancel.Token);
                cancel.Token.ThrowIfCancellationRequested();
                performanceRuns.Add(result); if (performanceRuns.Count > 50) performanceRuns.RemoveAt(0);
                selectedRun = result; resultSeries = null; performanceProgress = 100; PerformanceTab = 4;
                SetPerformanceState("PerformanceFinished"); Notify();
                await Journal("performance.check",() => Task.FromResult((0,$"{result.Category} · {result.Method} · {result.Seconds:N2} s")));
            }
            catch (OperationCanceledException) { SetPerformanceState(cancel.IsCancellationRequested ? "PerformanceCancelled" : "PerformanceTimeout"); throw; }
            catch (Exception error) { SetPerformanceState("PerformanceFailed"," · "+error.Message); throw; }
            finally { active = null; Notify(); }
        });
    }
    private IProgress<PerformanceProgress> ProgressReporter() => activeProgress ?? throw new InvalidOperationException("No running performance operation.");
    private IProgress<PerformanceProgress> CreateProgress(int generation) => new Progress<PerformanceProgress>(p =>
    {
        if (active == null || generation != performanceGeneration || performanceState != "PerformanceRunning") return;
        performanceProgress = Math.Clamp(p.Percent,0,100);
        string phase = Strings.Text.ContainsKey(p.Phase) ? this[p.Phase] : p.Phase;
        performanceExtra = $" · {phase}"+(p.Value is { } value ? $" · {value:N1} {p.Unit}" : "");
        Notify(nameof(PerformanceProgress)); Notify(nameof(PerformanceState));
    });
    private void SetPerformanceState(string key,string extra = "") { performanceState = key; performanceExtra = extra; Notify(nameof(PerformanceState)); Notify(nameof(PerformanceIndeterminate)); }
    private async Task RefreshPerformanceDevices()
    {
        try
        {
            string? id = monitorAdapter?.Id;
            var devices = await Task.Run(() => (Adapters:PerformanceMonitor.Adapters(),Addresses:LanBenchmarks.LocalAddresses()));
            PerformanceAdapters = devices.Adapters; monitorAdapter = PerformanceAdapters.FirstOrDefault(a => a.Id == id) ?? PerformanceAdapters.FirstOrDefault();
            LanAddresses = devices.Addresses; if (!LanAddresses.Contains(LanAddress)) LanAddress = LanAddresses.FirstOrDefault() ?? "127.0.0.1";
            Notify();
        }
        catch (Exception error) when (error is System.Net.NetworkInformation.NetworkInformationException or System.Net.Sockets.SocketException)
        { SetPerformanceState("PerformanceFailed"," · "+error.Message); }
    }
    public void SamplePerformance()
    {
        if (section != "Performance") return;
        try
        {
            performanceMonitor ??= new PerformanceMonitor();
            var sample = performanceMonitor.Read(monitorAdapter?.Id); runtimeSample = sample.Runtime;
            monitorPoints.Add(sample.Point); if (monitorPoints.Count > 120) monitorPoints.RemoveAt(0);
        }
        catch (Exception error) { SetPerformanceState("PerformanceFailed"," · "+error.Message); }
        foreach (var name in new[]{nameof(CpuLive),nameof(RamLive),nameof(DiskReadLive),nameof(DiskWriteLive),nameof(NetworkReceiveLive),nameof(NetworkSendLive),nameof(Monitoring),nameof(MonitorRange),nameof(MonitorDetail),nameof(CpuSummary),nameof(RamSummary)}) Notify(name);
    }
    private void PausePerformance()
    {
        performanceMonitor?.Dispose(); performanceMonitor = null; runtimeSample = null; monitorPoints.Clear();
    }
    public void DisposePerformance() => performanceMonitor?.Dispose();
}
