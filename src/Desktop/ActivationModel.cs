using System.Windows;
using System.Windows.Input;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;

namespace WinToolkit.Desktop;

internal sealed partial class ShellModel
{
    private ActivationSnapshot? activation;
    public Visibility ActivationVisible => Visible("Activation");
    public string ActivationOutput => activation == null ? this["ActivationEmpty"] : ActivationDiagnostics.Summary(activation,polish);
    public ICommand InspectActivation { get; private set; } = null!;
    public ICommand SaveActivation { get; private set; } = null!;

    public void ConfigureActivation(Func<string?> choosePath)
    {
        InspectActivation = new UiCommand(async _ => await Guard(async () =>
        {
            using var cancel = new CancellationTokenSource();
            active = cancel;
            Notify();
            try
            {
                activation = await Task.Run(() => ActivationDiagnostics.ReadAsync(cancel.Token));
                SetStatus(activation.Sources.Any(s => s.Error != null) ? "PartialActivation" : "Done");
            }
            finally { active = null; Notify(); }
        }), () => !IsBusy);
        SaveActivation = new UiCommand(async _ => await Guard(async () =>
        {
            if (choosePath() is not { } path) { SetStatus("Aborted"); return; }
            var report = ActivationDiagnostics.ToReport(activation!,typeof(ShellModel).Assembly.GetName().Version!.ToString(3),polish);
            await ComputerReports.SaveAsync(report,path,polish);
            SetStatus("Saved", " · " + path);
        }), () => !IsBusy && activation != null);
    }
}
