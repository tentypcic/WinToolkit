namespace WinToolkit.Domain;

public sealed record ActivationEntry(string Product, string Family, string Provider, string Id, string Description,
    string? KeyChannel, int LicenseStatus, uint? GraceMinutes, DateTimeOffset? EvaluationEnds,
    string? ConfiguredKms, uint? ConfiguredPort, string? DiscoveredKms, uint? DiscoveredPort, uint? RenewalMinutes)
{
    public string Channel => !string.IsNullOrWhiteSpace(KeyChannel) ? KeyChannel : Description switch
    {
        var text when text.Contains("VOLUME_KMSCLIENT",StringComparison.OrdinalIgnoreCase) => "Volume / KMS client (GVLK)",
        var text when text.Contains("VOLUME_MAK",StringComparison.OrdinalIgnoreCase) => "Volume / MAK",
        var text when text.Contains("OEM",StringComparison.OrdinalIgnoreCase) => "OEM",
        var text when text.Contains("RETAIL",StringComparison.OrdinalIgnoreCase) => "Retail",
        _ => "—"
    };
    public bool IsKmsClient => Description.Contains("VOLUME_KMSCLIENT",StringComparison.OrdinalIgnoreCase) ||
        Channel.Contains("GVLK",StringComparison.OrdinalIgnoreCase);
    public DateTimeOffset? EstimatedKmsExpiry(DateTimeOffset captured)
    {
        if (!IsKmsClient || LicenseStatus != 1 || GraceMinutes is not > 0) return null;
        var remaining = TimeSpan.FromMinutes(GraceMinutes.Value);
        return remaining <= DateTimeOffset.MaxValue - captured ? captured.Add(remaining) : null;
    }
    public string Status(bool polish) => LicenseStatus switch
    {
        0 => polish ? "Brak aktywacji" : "Unlicensed",
        1 => polish ? "Aktywowano" : "Licensed",
        2 => polish ? "Początkowy okres karencji" : "Initial grace period",
        3 => polish ? "Okres karencji po zmianie sprzętu" : "Out-of-tolerance grace period",
        4 => polish ? "Okres karencji — weryfikacja oryginalności" : "Non-genuine grace period",
        5 => polish ? "Tryb powiadomień" : "Notification mode",
        6 => polish ? "Przedłużony okres karencji" : "Extended grace period",
        _ => polish ? $"Nieznany status ({LicenseStatus})" : $"Unknown status ({LicenseStatus})"
    };
}

public sealed record ActivationSource(string Name, ActivationEntry[] Entries, string? Error);
public sealed record ActivationSnapshot(DateTimeOffset Captured, ActivationSource[] Sources);
