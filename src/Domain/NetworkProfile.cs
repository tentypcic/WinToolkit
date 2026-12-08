using System.Net;
using System.Net.Sockets;

namespace WinToolkit.Domain;

public sealed record Ipv4Config(bool Dhcp, string Address, string Mask, string Gateway, string? Dns = null)
{
    public static Ipv4Config Automatic { get; } = new(true, "", "", "");
    // null preserves DNS in profiles written before 0.5. Empty selects automatic DNS.
    public bool Matches(Ipv4Config current) => this == (Dns == null ? current with { Dns = null } : current);
    public string Summary => (Dhcp ? "DHCP" : $"{Address} / {Mask}" + (Gateway.Length == 0 ? "" : $"  →  {Gateway}")) + (Dns == null ? "" : " · DNS " + (Dns == "" ? "auto" : Dns));

    public bool IsValid()
    {
        if (!ValidDns(Dns)) return false;
        if (Dhcp) return Address == "" && Mask == "" && Gateway == "";
        if (!TryIp(Address, out uint ip) || !TryIp(Mask, out uint mask)) return false;
        uint host = ~mask;
        if (mask == 0 || (host & (host + 1)) != 0 || !Usable(ip, mask)) return false;
        return Gateway.Length == 0 || (TryIp(Gateway, out uint gw) && gw != ip &&
            (gw & mask) == (ip & mask) && Usable(gw, mask));
    }

    public static bool ValidDns(string? dns)
    {
        if (string.IsNullOrEmpty(dns)) return true;
        var addresses = dns.Split(',');
        return addresses.Length <= 8 && addresses.Distinct().Count() == addresses.Length &&
            addresses.All(x => TryIp(x, out var ip) && ip != 0 && (ip >> 24) < 224);
    }

    private static bool Usable(uint ip, uint mask) =>
        (ip >> 24) is > 0 and < 224 and not 127 &&
        (~mask <= 1 || ((ip & ~mask) != 0 && (ip & ~mask) != ~mask));

    private static bool TryIp(string? value, out uint number)
    {
        number = 0;
        if (!IPAddress.TryParse(value, out var address) || address.AddressFamily != AddressFamily.InterNetwork ||
            address.ToString() != value) return false;
        number = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(address.GetAddressBytes());
        return true;
    }
}

public sealed record NetworkProfile(Guid Id, Guid AdapterId, string Name, Ipv4Config Config);
