using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using System.Windows.Input;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;

namespace WinToolkit.Desktop;

internal sealed partial class ShellModel
{
    private AppUpdate? update;
    private string? downloadedUpdate;
    private string updateState = "UpdateIdle";
    public Visibility UpdatesVisible => Visible("Updates");
    public ICommand CheckUpdate { get; private set; } = null!;
    public ICommand DownloadUpdate { get; private set; } = null!;
    public ICommand InstallUpdate { get; private set; } = null!;
    public ICommand OpenReleases { get; private set; } = null!;
    public double UpdateProgress { get; private set; }
    public string UpdateSummary => this[updateState] + (update == null ? "" : $"\n{update.Version.ToString(3)} · {update.Size/1048576d:N1} MiB\n{update.Notes}") +
        (downloadedUpdate == null ? "" : "\n" + downloadedUpdate);

    public void ConfigureUpdates(Func<string> token,Func<string,string?> chooseZip,Action shutdown)
    {
        async Task WithCancellation(Func<CancellationToken,Task> work)
        {
            using var cancel = new CancellationTokenSource();
            active = cancel;
            Notify();
            try { await work(cancel.Token); }
            catch (HttpRequestException ex) when (ex.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
            { SetStatus("UpdateAccess"); }
            catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { SetStatus("UpdateTimeout"); }
            finally { active = null; Notify(); }
        }
        CheckUpdate = new UiCommand(async _ => await Guard(() => WithCancellation(async cancel =>
        {
            update = null;
            downloadedUpdate = null;
            updateState = "UpdateIdle";
            UpdateProgress = 0;
            Notify();
            using var client = GitHubUpdates.CreateClient();
            update = await new GitHubUpdates(client).CheckAsync(token(),cancel);
            updateState = update.IsNewerThan(typeof(ShellModel).Assembly.GetName().Version!) ? "UpdateAvailable" : "UpdateCurrent";
        })), () => !IsBusy);
        DownloadUpdate = new UiCommand(async _ => await Guard(async () =>
        {
            if (chooseZip(update!.FileName) is not { } target) { SetStatus("Aborted"); return; }
            downloadedUpdate = null;
            await WithCancellation(async cancel =>
            {
                using var client = GitHubUpdates.CreateClient();
                var progress = new Progress<double>(value => { UpdateProgress = value; Notify(nameof(UpdateProgress)); });
                await new GitHubUpdates(client).DownloadAsync(update,token(),target,progress,cancel);
                downloadedUpdate = target;
                updateState = "UpdateDownloaded";
            });
        }), () => !IsBusy && update != null);
        InstallUpdate = new UiCommand(async _ =>
        {
            bool ready = false;
            await Guard(async () =>
            {
                if (!confirm(this["UpdateInstallPrompt"],this["InstallUpdate"])) { SetStatus("Aborted"); return; }
                await WithCancellation(async cancel =>
                {
                    string executable = Environment.ProcessPath ?? throw new InvalidOperationException("Missing executable path.");
                    if (!executable.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("A portable EXE is required.");
                    string plan = await PortableUpdates.PrepareAsync(downloadedUpdate!,update!,executable,cancel);
                    PortableUpdates.StartHelper(plan);
                    ready = true;
                });
            });
            if (ready) shutdown();
        }, () => !IsBusy && downloadedUpdate != null && update?.IsNewerThan(typeof(ShellModel).Assembly.GetName().Version!) == true);
        OpenReleases = new UiCommand(_ =>
        {
            try { Process.Start(new ProcessStartInfo("https://github.com/tentypcic/WinToolkit/releases") { UseShellExecute = true })?.Dispose(); }
            catch (Exception ex) { SetStatus("Failed", " · " + ex.Message); }
        });
    }
}
