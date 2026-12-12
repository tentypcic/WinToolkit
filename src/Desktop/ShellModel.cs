using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using WinToolkit.Application;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;

namespace WinToolkit.Desktop;

internal sealed record Choice(Operation Operation, string Title);

internal sealed partial class ShellModel : INotifyPropertyChanged
{
    private readonly OperationService service;
    private readonly HistoryStore store;
    private readonly Func<string, string, bool> confirm;
    private readonly Func<string?> savePath;
    private readonly Action<bool> setTheme;
    private CancellationTokenSource? active;
    private Inventory? pc;
    private RunResult? result;
    private bool polish = true, light;
    private string section = "Home", search = "", statusKey = "Ready", extra = "";
    private Choice? selected;

    public ShellModel(OperationService service, HistoryStore store, Func<string,string,bool> confirm,
        Func<string?> savePath, Action<bool> setTheme, MaintenanceDialogs dialogs)
    {
        this.dialogs = dialogs;
        ServiceAction = new UiCommand(async p => await Guard(() => PerformMaintenanceAsync((string)p!)), () => !IsBusy);
        this.service = service;
        this.store = store;
        this.confirm = confirm;
        this.savePath = savePath;
        this.setTheme = setTheme;
        OpenRepository = new UiCommand(_ =>
        {
            try { Process.Start(new ProcessStartInfo("https://github.com/tentypcic/WinToolkit") { UseShellExecute = true })?.Dispose(); }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException) { SetStatus("Failed", " · " + e.Message); }
        });
        NetworkAction = new UiCommand(async p => await Guard(() => ProfileActionAsync((string)p!)), () => !IsBusy);
        Navigate = new UiCommand(async p => { if (section == "Performance" && (string)p! != section) PausePerformance(); palette = false; section = (string)p!; Notify(); if (section == "Profiles") await Guard(RefreshAdapters); if (section == "Performance") await Guard(RefreshPerformanceDevices); }, () => !IsBusy);
        Theme = new UiCommand(_ =>
        {
            light = !light;
            this.setTheme(light);
            Notify(nameof(ThemeAction));
            Notify(nameof(ThemeGlyph));
        });
        Language = new UiCommand(_ => { polish = !polish; RefreshChoices(); Notify(); });
        Quick = new UiCommand(async p => await Guard(() => Execute((string)p!)), () => !IsBusy);
        Run = new UiCommand(async _ => await Guard(() => Execute(Selected!.Operation.Id)), () => !IsBusy && Selected != null);
        Cancel = new UiCommand(_ => RequestCancel(), () => active != null);
        Launch = new UiCommand(async p => await Guard(() => LaunchAsync((string)p!)), () => !IsBusy);
        Export = new UiCommand(async _ => await Guard(ExportAsync), () => !IsBusy && result != null);
        InitializeServiceSearch();
        InitializePerformance();
        RefreshChoices();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Notify(string? key = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(key));
        CommandManager.InvalidateRequerySuggested();
    }
    public string this[string key] => Strings.Text[key].In(polish);
    public string ProductTitle { get; } = $"WinToolkit {typeof(ShellModel).Assembly.GetName().Version!.ToString(3)}";
    public string Author { get; } = typeof(ShellModel).Assembly.GetCustomAttribute<AssemblyCompanyAttribute>()!.Company;
    public ICommand OpenRepository { get; }
    public ICommand Navigate { get; }
    public ICommand Theme { get; }
    public ICommand Language { get; }
    public ICommand Quick { get; }
    public ICommand Run { get; }
    public ICommand Cancel { get; }
    public ICommand Launch { get; }
    public ICommand Export { get; }
    public string Section => section;
    public Visibility OutputVisible => result == null ? Visibility.Collapsed : Visibility.Visible;
    public string Heading => this[section];
    public string Status => this[statusKey] + extra;
    public bool IsBusy { get; private set; }
    private Visibility Visible(string page) => page == section ? Visibility.Visible : Visibility.Collapsed;
    public Visibility HomeVisible => Visible("Home");
    public Visibility LibraryVisible => Visible("Library");
    public Visibility ShortcutsVisible => Visible("Shortcuts");
    public string OS => pc?.OS ?? "—";
    public string Cpu => pc?.Cpu ?? "—";
    public string Ram => pc?.Ram ?? "—";
    public string ThemeAction => this[light ? "UseDarkTheme" : "UseLightTheme"];
    public string ThemeGlyph => light ? "\uE708" : "\uE706";
    public string DiskTitle => pc?.SystemDrive is { } drive
        ? $"{this["SystemDrive"]} ({drive.Root.TrimEnd('\\')})" : this["SystemDrive"];
    public string DiskFree => pc?.SystemDrive is { UsedPercent: not null } drive
        ? $"{drive.FreeBytes / 1073741824d:N1} GiB {this["SpaceFree"]}" : "—";
    public string DiskCapacity => pc?.SystemDrive is { UsedPercent: { } used } drive
        ? string.Format(this["SpaceCapacity"], drive.TotalBytes / 1073741824d, used) : "—";
    public double DiskUsedPercent => pc?.SystemDrive?.UsedPercent ?? 0;
    public bool LowDiskSpace => pc?.SystemDrive?.LowFreeSpace == true;
    public Visibility DiskUsageVisible => pc?.SystemDrive?.UsedPercent != null ? Visibility.Visible : Visibility.Collapsed;
    public string Search
    {
        get => search;
        set { search = value; RefreshChoices(); Notify(nameof(Choices)); }
    }
    public Choice[] Choices { get; private set; } = [];
    public Choice? Selected
    {
        get => selected;
        set { selected = value; Notify(nameof(Detail)); Notify(nameof(Preview)); }
    }
    public string Detail => Selected is { Operation: var op }
        ? $"{op.Description.In(polish)}\n{this[op.Impact == Impact.Read ? "Read" : "Change"]}  ·  {this[op.Admin ? "Admin" : "User"]}  ·  Windows 10 / 11 x64" : "";
    public string Preview => Selected?.Operation.Preview ?? "";
    public string Output => result == null ? "" : $"{result.Id}   {result.Started.ToLocalTime():g}   {this["Code"]} {result.ExitCode}\n\n{result.Output}\n{result.Error}";
    public IEnumerable<ShortcutRow> ToolRows => Rows(false);
    public IEnumerable<ShortcutRow> BootRows => Rows(true);
    private IEnumerable<ShortcutRow> Rows(bool restart) => Shortcuts.Items.Where(x => !x.Settings && x.Restart == restart)
        .Select(x => new ShortcutRow(x.Id, x.Name.In(polish)));
    private void RefreshChoices()
    {
        var id = Selected?.Operation.Id;
        Choices = Catalog.Items.Where(x => (x.Title.In(polish) + " " + x.Preview).Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(x => new Choice(x, x.Title.In(polish))).ToArray();
        Selected = Choices.FirstOrDefault(x => x.Operation.Id == id) ?? Choices.FirstOrDefault();
        Notify(nameof(Selected));
    }
    private void SetStatus(string key, string details = "") { statusKey = key; extra = details; Notify(); }
    public Task InitializeAsync() => Guard(async () => { pc = await Task.Run(Inventory.Capture); });
    public void RequestCancel() => active?.Cancel();
    private async Task Guard(Func<Task> work)
    {
        if (IsBusy) return;
        IsBusy = true;
        SetStatus("Working");
        try { await work(); if (statusKey == "Working") SetStatus("Done"); }
        catch (OperationCanceledException) { SetStatus("Aborted"); }
        catch (TimeoutException) { SetStatus("Limit"); }
        catch (Exception e) { SetStatus("Failed", " · " + e.Message); }
        finally { IsBusy = false; Notify(); }
    }
    private async Task Execute(string id)
    {
        var op = Catalog.Items.Single(x => x.Id == id);
        if (op.Admin && pc?.Elevated != true) { SetStatus("NeedsAdmin"); return; }
        bool confirmed = op.Impact == Impact.Change && confirm($"{op.Description.In(polish)}\n\n{op.Preview}", this["Confirm"]);
        if (op.Impact == Impact.Change && !confirmed) { SetStatus("Aborted"); return; }
        section = "Home";
        result = null;
        using var source = new CancellationTokenSource();
        active = source;
        Notify();
        try { result = await Task.Run(() => service.ExecuteAsync(id, confirmed, pc?.Elevated == true, source.Token)); }
        finally { active = null; Notify(); }
        try { await store.SaveAsync(result); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { SetStatus("Storage", " · " + e.Message); return; }
        SetStatus("Code", $" {result.ExitCode}");
    }
    private async Task Journal(string id, Func<Task<(int Code,string Detail)>> work, string context = "")
    {
        var start = DateTimeOffset.UtcNow;
        RunResult Entry(int code, string detail, string error) =>
            new(id, start, DateTimeOffset.UtcNow - start, code, detail, error);
        RunResult entry;
        try { var outcome = await work(); entry = Entry(outcome.Code, outcome.Detail, ""); }
        catch (Exception ex)
        {
            await store.SaveAsync(Entry(-1, context, ex.Message));
            throw;
        }
        await store.SaveAsync(entry);
    }

    private async Task ExportAsync()
    {
        if (savePath() is not { } path) { SetStatus("Aborted"); return; }
        var report = new { schemaVersion = 2, exportedAt = DateTimeOffset.UtcNow, exportSessionComputer = pc, operation = result };
        var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { await File.WriteAllTextAsync(temp, json); File.Move(temp, path, true); }
        finally { File.Delete(temp); }
        SetStatus("Saved");
    }
    private async Task LaunchAsync(string id)
    {
        var item = Shortcuts.Items.Single(x => x.Id == id);
        if (item.Firmware && !ShortcutLauncher.SupportsUefi) { SetStatus("Legacy"); return; }
        bool approved = false;
        if (item.Restart)
        {
            approved = confirm(this["RestartWarning"] + "\n\n" + this[item.Firmware ? "FirmwareHint" : "SafeHint"], item.Name.In(polish));
            if (!approved) { SetStatus("Aborted"); return; }
        }
        try { await ShortcutLauncher.LaunchAsync(id, approved); }
        catch (Win32Exception error) when (error.NativeErrorCode == 1223) { SetStatus("Aborted"); }
    }
}

internal sealed record ShortcutRow(string Id, string Title);
