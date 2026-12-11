using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using WinToolkit.Application;
using WinToolkit.Infrastructure;

namespace WinToolkit.Desktop;

internal sealed record SearchAction(string Key, string Title, string Category, string Keywords)
{
    public string Caption => $"{Title}   ·   {Category}";
}

internal sealed partial class ShellModel
{
    private readonly string favoriteFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WinToolkit", "favorites.json");
    private HashSet<string> favorites = ["op/network.ip", "op/system.info", "page/Profiles", "page/Usb"];
    private string query = "";
    private bool palette;
    private UsbDevice[]? baseline;
    public string Query
    {
        get => query;
        set { query = value; Notify(nameof(SearchResults)); Notify(nameof(NoMatches)); }
    }
    public Visibility PaletteVisible => palette ? Visibility.Visible : Visibility.Collapsed;
    public Visibility UsbVisible => Visible("Usb");
    public Visibility NoMatches => SearchResults.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    public string UsbReport { get; private set; } = "";
    public string UsbBaselineTime { get; private set; } = "";
    public ICommand PerformAction { get; private set; } = null!;
    public ICommand UsbAction { get; private set; } = null!;
    public ICommand PinAction { get; private set; } = null!;
    public SearchAction[] FavoriteActions => Actions().Where(a => favorites.Contains(a.Key)).ToArray();
    public SearchAction[] SearchResults
    {
        get
        {
            var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return Actions().Where(action =>
            {
                string text = $"{action.Title} {action.Keywords} {action.Category}";
                return words.All(word => text.Contains(word,StringComparison.CurrentCultureIgnoreCase));
            }).ToArray();
        }
    }

    private IEnumerable<SearchAction> Actions()
    {
        foreach (var op in Catalog.Items)
            yield return new("op/" + op.Id,op.Title.In(polish),this["Library"],op.Title.Pl + " " + op.Title.En + " " + op.Preview);
        foreach (var s in Shortcuts.Items)
        {
            var aliases = s.Id switch
            {
                "network" => "IP IPv4 Ethernet adres karta adapter properties",
                "folder-view" => "ukryte hidden pliki files rozszerzenia extensions",
                _ => ""
            };
            yield return new("tool/" + s.Id,s.Name.In(polish),this[s.Settings ? "Maintenance" : "Shortcuts"],s.Name.Pl + " " + s.Name.En + " " + aliases);
        }
        foreach (var page in new[]{"Home","Library","Maintenance","Shortcuts","Profiles","Usb","Hardware","Reports","Performance","Activation","Updates","History"})
            yield return new("page/" + page,this[page],this["Page"],page == "Profiles" ? "IP IPv4 DNS DHCP adres zmiana switch profile PLC" : page == "Usb" ? "port COM RS485 sterownik driver" : page == "Updates" ? "aktualizacja wersja pobierz update version download release" : page == "Hardware" ? "bateria battery napięcie voltage temperatury temperature CPU GPU charger ładowanie sensor czujniki zasilacz" : page == "Activation" ? "licencja aktywacja klucz KMS OEM MAK Retail Windows Office license activation" : page == "Reports" ? "raport komputer sprzęt sterowniki programy report hardware drivers software" : page == "Performance" ? "CPU RAM benchmark test obciążenie wydajność statystyki performance" : page);
        foreach (var (id,key) in new[]{("backup","Backup"),("timer","Timer"),("abort","AbortTimer"),("key","Oem"),("savekey","SaveKey")})
            yield return new("service/" + id,this[key],this["Maintenance"], Strings.Text[key].Pl + " " + Strings.Text[key].En);
    }

    public void ShowPalette(bool show)
    {
        palette = show;
        if (show) query = "";
        Notify();
    }

    private void InitializeServiceSearch()
    {
        try
        {
            if (File.Exists(favoriteFile))
                favorites = JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(favoriteFile)) ?? favorites;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { SetStatus("Storage", " · " + ex.Message); }
        PerformAction = new UiCommand(p =>
        {
            if (p is not SearchAction a) return;
            ShowPalette(false);
            var pair = a.Key.Split('/',2);
            var command = pair[0] switch { "op" => Quick, "tool" => Launch, "service" => ServiceAction, _ => Navigate };
            command.Execute(pair[1]);
        }, () => !IsBusy);
        PinAction = new UiCommand(async p => await Guard(async () =>
        {
            if (p is not SearchAction a) return;
            var next = new HashSet<string>(favorites);
            if (!next.Add(a.Key)) next.Remove(a.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(favoriteFile)!);
            var temp = favoriteFile + "." + Guid.NewGuid() + ".tmp";
            try { await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(next)); File.Move(temp,favoriteFile,true); }
            finally { File.Delete(temp); }
            favorites = next;
            Notify(nameof(FavoriteActions));
        }), () => !IsBusy);
        UsbAction = new UiCommand(async p => await Guard(async () =>
        {
            bool capture = (string?)p == "capture";
            if (!capture && baseline == null) return;
            using var cancel = new CancellationTokenSource();
            active = cancel;
            Notify();
            try
            {
                var devices = await UsbInventory.ReadAsync(cancel.Token);
                if (capture)
                {
                    baseline = devices;
                    UsbBaselineTime = DateTime.Now.ToString("G");
                    UsbReport = string.Join("\n\n", devices.Select(x => x.Summary));
                    if (devices.Length == 0) UsbReport = this["NoDevices"];
                }
                else
                {
                    var changes = UsbInventory.Compare(baseline!,devices);
                    UsbReport = changes.Length == 0 ? this["Unchanged"] :
                        string.Join("\n\n",changes.Select(x => this[x.Added ? "Added" : "Removed"] + " · " + x.Device.Summary));
                }
            }
            finally { active = null; Notify(); }
        }), () => !IsBusy);
    }
    public bool CanCompare => baseline != null && !IsBusy;
}
