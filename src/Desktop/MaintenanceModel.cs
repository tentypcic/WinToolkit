using System.IO;
using System.Windows;
using System.Windows.Input;
using WinToolkit.Application;
using WinToolkit.Infrastructure;

namespace WinToolkit.Desktop;

internal sealed record MaintenanceDialogs(Func<string,string?> SourceFolder, Func<string,string?> Archive,
    Action<string,string> Show, Func<string,string?> KeyFile);

internal sealed partial class ShellModel
{
    private readonly MaintenanceDialogs dialogs;
    public ICommand ServiceAction { get; }
    public string DelayMinutes { get; set; } = "30";
    public Visibility ServiceVisible => Visible("Maintenance");
    public IEnumerable<ShortcutRow> SettingsRows => Shortcuts.Items.Where(x => x.Settings && x.Id is not ("signin" or "folder-view"))
        .Select(x => new ShortcutRow(x.Id, x.Name.In(polish)));

    private async Task PerformMaintenanceAsync(string id)
    {
        switch (id)
        {
            case "timer":
            case "abort":
                int? minutes = null;
                if (id == "timer")
                {
                    if (!int.TryParse(DelayMinutes, out int value) || value is < 1 or > WindowsMaintenance.MaxDelayMinutes)
                    { SetStatus("DelayRange"); return; }
                    minutes = value;
                }
                var prompt = minutes.HasValue ? string.Format(this["TimerPrompt"], minutes.Value, DateTime.Now.AddMinutes(minutes.Value)) : this["AbortPrompt"];
                if (!confirm(prompt, this["Confirm"])) { SetStatus("Aborted"); return; }
                await Journal(id == "timer" ? "shutdown.schedule" : "shutdown.cancel", async () => { await WindowsMaintenance.ChangeTimerAsync(minutes, true); return (0, prompt); });
                SetStatus(minutes.HasValue ? "TimerOn" : "TimerOff", minutes.HasValue ? $" · {DateTime.Now.AddMinutes(minutes.Value):g}" : "");
                break;
            case "key":
            case "savekey":
                if (!confirm(this[id == "key" ? "RevealPrompt" : "KeyFilePrompt"], this["Oem"])) { SetStatus("Aborted"); return; }
                var key = await WindowsMaintenance.ReadOemKeyAsync();
                if (key == null) { SetStatus("NoKey"); return; }
                if (id == "key") dialogs.Show(key, this["Oem"]);
                else
                {
                    if (dialogs.KeyFile(this["SaveKey"]) is not { } target) { SetStatus("Aborted"); return; }
                    // Use a new file to avoid destroying an existing backup.
                    using var file = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    using var writer = new StreamWriter(file);
                    await writer.WriteLineAsync(key);
                }
                break;
            case "backup":
                await BackupFolderAsync();
                break;
        }
    }

    private async Task BackupFolderAsync()
    {
        if (dialogs.SourceFolder(this["Source"]) is not { } source ||
            dialogs.Archive(this["Target"]) is not { } path ||
            !confirm($"{source}\n→ {path}", this["Backup"]))
        { SetStatus("Aborted"); return; }
        using var cancel = new CancellationTokenSource();
        active = cancel;
        Notify();
        try
        {
            await Journal("backup.zip", async () =>
            {
                var summary = await Task.Run(() => FolderBackup.CreateAsync(source, path, cancel.Token));
                var details = $"{source} → {path}\n{string.Format(this["BackupCount"], summary.Files, summary.SkippedLinks)} · {this["Verified"]}";
                SetStatus("Done", " · " + details);
                return (0, details);
            }, path);
        }
        finally { active = null; Notify(); }
    }
}
