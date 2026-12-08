using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Text.Json;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public sealed class ProfileStore(string directory)
{
    public IReadOnlyList<NetworkProfile> Load(Guid adapter)
    {
        var dir = Path.Combine(directory, adapter.ToString("N"));
        if (!Directory.Exists(dir)) return [];
        var items = new List<NetworkProfile>();
        foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
        {
            var profile = JsonSerializer.Deserialize<NetworkProfile>(File.ReadAllText(file));
            if (profile == null || profile.AdapterId != adapter || profile.Config == null || !profile.Config.IsValid() ||
                profile.Id.ToString("N") != Path.GetFileNameWithoutExtension(file)) throw new InvalidDataException(file);
            items.Add(profile);
        }
        return items.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private string Location(Guid adapter, Guid id) =>
        Path.Combine(directory, adapter.ToString("N"), id.ToString("N") + ".json");

    public void Save(NetworkProfile profile, bool overwrite = false)
    {
        if (string.IsNullOrWhiteSpace(profile.Name) || profile.Name.Length > 80 || !profile.Config.IsValid())
            throw new InvalidDataException(nameof(profile));
        var target = Location(profile.AdapterId, profile.Id);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(profile));
            File.Move(temp, target, overwrite);
        }
        finally { File.Delete(temp); }
    }

    public void Delete(NetworkProfile profile) => File.Delete(Location(profile.AdapterId, profile.Id));
}

public sealed record AdapterSnapshot(Guid Id, int Index, string Name, string Addresses, Ipv4Config? Config, string DnsServers = "", string Gateways = "");

[SupportedOSPlatform("windows")]
public static class NetworkConfiguration
{
    public static IEnumerable<AdapterSnapshot> Read()
    {
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel ||
                !nic.Supports(NetworkInterfaceComponent.IPv4) || !Guid.TryParse(nic.Id, out var id)) continue;
            var props = nic.GetIPProperties();
            var ip = props.GetIPv4Properties();
            var addresses = props.UnicastAddresses.Where(x => x.Address.AddressFamily == AddressFamily.InterNetwork).ToArray();
            var gateways = props.GatewayAddresses.Where(x => x.Address.AddressFamily == AddressFamily.InterNetwork).ToArray();
            Ipv4Config? config = null;
            if (addresses.Length <= 1 && gateways.Length <= 1)
            {
                if (ip.IsDhcpEnabled) config = Ipv4Config.Automatic;
                else if (addresses.Length == 1) config = new(false, addresses[0].Address.ToString(),
                    addresses[0].IPv4Mask.ToString(), gateways.FirstOrDefault()?.Address.ToString() ?? "");
            }
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                $@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\{{{id}}}");
            var manual = (key?.GetValue("NameServer") as string ?? "").Split(
                new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
            var dns = string.Join(",", manual);
            if (config != null) config = config with { Dns = key != null && Ipv4Config.ValidDns(dns) ? dns : null };
            yield return new(id, ip.Index, nic.Name, string.Join(", ", addresses.Select(a => a.Address.ToString())),
                config?.IsValid() == true ? config : null,
                string.Join(", ", props.DnsAddresses.Where(x => x.AddressFamily == AddressFamily.InterNetwork)),
                string.Join(", ", gateways.Select(x => x.Address)));
        }
    }

    public static async Task ApplyAsync(AdapterSnapshot expected, NetworkProfile target, bool approved)
    {
        if (!approved || expected.Id != target.AdapterId || !target.Config.IsValid() || expected.Config == null)
            throw new InvalidOperationException();
        var current = Read().SingleOrDefault(x => x.Id == expected.Id);
        if (current == null || current.Config != expected.Config || current.Index != expected.Index)
            throw new InvalidOperationException("Adapter configuration changed.");
        if (target.Config.Dns != null && current.Config!.Dns == null)
            throw new InvalidOperationException("Cannot safely identify the current DNS configuration.");
        if ((current.Config! with { Dns = target.Config.Dns }) != target.Config)
            await SetAddress(current.Index, target.Config);
        if (target.Config.Dns is { } dns && current.Config!.Dns != dns)
        {
            var servers = dns.Split(',', StringSplitOptions.RemoveEmptyEntries);
            string adapter = $"name={current.Index}";
            if (servers.Length == 0) await Run(["interface","ipv4","set","dnsservers",adapter,"source=dhcp"]);
            else
            {
                await Run(["interface","ipv4","set","dnsservers",adapter,"source=static","address=" + servers[0],"validate=no"]);
                for (int i = 1; i < servers.Length; i++)
                    await Run(["interface","ipv4","add","dnsservers",adapter,"address=" + servers[i],$"index={i+1}","validate=no"]);
            }
        }
    }

    private static async Task SetAddress(int index, Ipv4Config config)
    {
        var args = new List<string> { "interface", "ipv4", "set", "address", $"name={index}" };
        if (config.Dhcp) args.Add("source=dhcp");
        else
        {
            args.AddRange(["source=static", $"address={config.Address}", $"mask={config.Mask}",
                "gateway=" + (config.Gateway.Length == 0 ? "none" : config.Gateway)]);
        }
        args.Add("store=persistent");
        await Run(args);
    }

    private static async Task Run(IReadOnlyList<string> args)
    {
        var label = new Label("IPv4", "IPv4");
        var r = await new WindowsRunner().RunAsync(new Operation("network.profile", label, label, "netsh.exe", args), default);
        if (r.ExitCode != 0) throw new IOException($"{r.ExitCode}: {r.Output} {r.Error}".Trim());
    }
}
