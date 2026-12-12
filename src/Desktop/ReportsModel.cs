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
    private Func<bool,string?> reportPath = _ => null;
    public bool IncludeHardware { get; set; } = true;
    public bool IncludeDrivers { get; set; } = true;
    public bool IncludePrograms { get; set; } = true;
    public Visibility ReportsVisible => Visible("Reports");
    public bool CanEditReport => !IsBusy;
    public ICommand CollectReport { get; private set; } = null!;
    public ICommand SaveComputerReport { get; private set; } = null!;
    public string ReportPreview => computerReport == null ? this["ReportEmpty"] : ComputerReports.Summary(computerReport,polish);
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
    }
}
