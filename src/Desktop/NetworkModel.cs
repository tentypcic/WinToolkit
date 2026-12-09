using System.IO;
using System.Windows;
using System.Windows.Input;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;

namespace WinToolkit.Desktop;

internal sealed partial class ShellModel
{
    private readonly ProfileStore profiles = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinToolkit", "Networks"));
    private AdapterSnapshot? adapter;
    public ICommand NetworkAction { get; private set; } = null!;
    public Visibility ProfilesVisible => Visible("Profiles");
    public AdapterSnapshot[] Adapters { get; private set; } = [];
    public IReadOnlyList<NetworkProfile> Profiles { get; private set; } = [];
    public NetworkProfile? ChosenProfile { get; set; }
    public AdapterSnapshot? Adapter
    {
        get => adapter;
        set
        {
            if (ReferenceEquals(adapter, value)) return;
            adapter = value;
            ChosenProfile = null;
            Profiles = [];
            try { if (adapter != null) Profiles = profiles.Load(adapter.Id); }
            catch (Exception ex) { SetStatus("Failed", " · " + ex.Message); }
            ResetEditor();
            Notify(nameof(CurrentAddress)); Notify(nameof(Profiles)); Notify(nameof(ChosenProfile));
        }
    }
    public string CurrentAddress => Adapter is not { } a ? "—" :
        $"{a.Name} · {a.Config?.Summary ?? this["UnsupportedNet"]}\nIPv4: {Display(a.Addresses)}   ·   {this["Gateway"]}: {Display(a.Gateways)}   ·   DNS: {Display(a.DnsServers)}";
    private static string Display(string value) => value.Length == 0 ? "—" : value;
    public string NewDns { get; set; } = "";
    public bool ManageDns { get; set; }
    public string ProfileName { get; set; } = "";
    public string NewAddress { get; set; } = "";
    public string NewMask { get; set; } = "";
    public string NewGateway { get; set; } = "";
    public bool UseDhcp { get; set; }

    private void ResetEditor()
    {
        var config = Adapter?.Config ?? Ipv4Config.Automatic;
        UseDhcp = config.Dhcp;
        NewAddress = config.Address;
        NewMask = config.Dhcp ? "255.255.255.0" : config.Mask;
        NewGateway = config.Gateway;
        ManageDns = config.Dns != null;
        NewDns = config.Dns ?? "";
        Notify(nameof(ManageDns)); Notify(nameof(NewDns));
        ProfileName = "";
        foreach (var key in new[]{nameof(UseDhcp), nameof(NewAddress), nameof(NewMask), nameof(NewGateway), nameof(ProfileName)}) Notify(key);
    }

    private async Task RefreshAdapters()
    {
        var id = Adapter?.Id;
        var list = await Task.Run(() => NetworkConfiguration.Read().OrderBy(a => a.Name).ToArray());
        var select = list.FirstOrDefault(x => x.Id == id) ?? list.FirstOrDefault();
        Adapters = list;
        Notify(nameof(Adapters));
        Adapter = select;
        Notify(nameof(Adapter));
    }

    private async Task ProfileActionAsync(string action)
    {
        if (action == "refresh") { await RefreshAdapters(); return; }
        if (Adapter is not { } target) { SetStatus("PickAdapter"); return; }
        var chosen = ChosenProfile;
        if (action == "save")
        {
            var name = ProfileName.Trim();
            var config = UseDhcp ? Ipv4Config.Automatic : new Ipv4Config(false, NewAddress.Trim(), NewMask.Trim(), NewGateway.Trim());
            if (ManageDns) config = config with { Dns = string.Join(",", NewDns.Split(',').Select(s => s.Trim())) };
            if (!config.IsValid() || name.Length is 0 or > 80) { SetStatus("InvalidProfile"); return; }
            var existing = Profiles.FirstOrDefault(x => x.Id != Guid.Empty && string.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase));
            if (existing != null && !confirm(name, this["OverwriteProfile"])) { SetStatus("Aborted"); return; }
            var p = new NetworkProfile(existing?.Id ?? Guid.NewGuid(), target.Id, name, config);
            profiles.Save(p, existing != null);
            Profiles = profiles.Load(target.Id);
            Notify(nameof(Profiles));
            ChosenProfile = Profiles.First(x => x.Id == p.Id);
            Notify(nameof(ChosenProfile));
            return;
        }
        if (chosen == null || chosen.AdapterId != target.Id) { SetStatus("PickProfile"); return; }
        if (action == "delete")
        {
            if (!confirm(chosen.Name, this["DeleteProfile"])) { SetStatus("Aborted"); return; }
            profiles.Delete(chosen);
            Profiles = profiles.Load(target.Id);
            ChosenProfile = null;
            Notify();
            return;
        }
        if (pc?.Elevated != true) { SetStatus("NeedsAdmin"); return; }
        var fresh = await Task.Run(() => NetworkConfiguration.Read().SingleOrDefault(x => x.Id == target.Id));
        if (fresh?.Config == null) { SetStatus("UnsupportedNet"); return; }
        if (chosen.Config.Matches(fresh.Config)) { SetStatus("AlreadyActive"); return; }
        if (chosen.Config.Dns != null && fresh.Config.Dns == null) { SetStatus("UnsupportedNet"); return; }
        var message = $"{fresh.Name} · {chosen.Name}\n\n{fresh.Config.Summary}\n→ {chosen.Config.Summary}\n\n{this["NetDisconnect"]}";
        if (!confirm(message, this["ApplyProfile"])) { SetStatus("Aborted"); return; }
        // Preserve the known recovery target if restoring it fails midway.
        if (chosen.Id != Guid.Empty)
            profiles.Save(new(Guid.Empty, fresh.Id, this["PreviousNet"], fresh.Config), true);
        await Journal("network.profile", async () =>
        {
            try { await NetworkConfiguration.ApplyAsync(fresh, chosen, true); }
            finally { await RefreshAdapters(); }
            for (int attempt = 0; attempt < 5 && !Verified(); attempt++)
            {
                await Task.Delay(700);
                await RefreshAdapters();
            }
            bool Verified() => Adapter is { Config: { } cfg } actual && actual.Id == fresh.Id &&
                chosen.Config.Matches(cfg) && (string.IsNullOrEmpty(chosen.Config.Dns) ||
                actual.DnsServers.Replace(", ", ",") == chosen.Config.Dns) && (!cfg.Dhcp || (actual.Addresses.Length > 0 && !actual.Addresses.StartsWith("169.254.")));
            var details = $"{fresh.Name} · {chosen.Name}\n{fresh.Config.Summary} → {chosen.Config.Summary}\n{CurrentAddress}";
            if (!Verified()) { SetStatus("CheckNet"); return (1, details); }
            SetStatus("Done");
            return (0, details);
        }, $"{fresh.Name} · {chosen.Name}\n{fresh.Config.Summary} → {chosen.Config.Summary}");
    }
}
