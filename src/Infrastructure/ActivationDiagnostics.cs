using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public static class ActivationDiagnostics
{
    [SupportedOSPlatform("windows")]
    public static async Task<ActivationSnapshot> ReadAsync(CancellationToken token)
    {
        using var resource = typeof(ActivationDiagnostics).Assembly.GetManifestResourceStream("WinToolkit.Infrastructure.ActivationInventory.ps1")
            ?? throw new InvalidOperationException("Missing activation script.");
        using var reader = new StreamReader(resource);
        var script = await reader.ReadToEndAsync(token);
        var label = new Label("Diagnostyka aktywacji", "Activation diagnostics");
        var result = await new WindowsRunner(2 * 1024 * 1024,utf8: true).RunAsync(new Operation("activation.inspect",label,label,
            @"WindowsPowerShell\v1.0\powershell.exe",["-NoProfile","-NonInteractive","-EncodedCommand",
                Convert.ToBase64String(Encoding.Unicode.GetBytes(script))]),token);
        if (result.ExitCode != 0) throw new IOException(result.Error);
        if (result.Output.TrimEnd().EndsWith("[…]",StringComparison.Ordinal)) throw new InvalidDataException("Activation output exceeds 2 MiB.");
        var sources = JsonSerializer.Deserialize<ActivationSource[]>(result.Output) ?? throw new InvalidDataException("Empty activation response.");
        return new(DateTimeOffset.UtcNow,sources);
    }

    public static string Summary(ActivationSnapshot snapshot, bool polish)
    {
        string L(string pl,string en) => polish ? pl : en;
        string Value(object? value) => value?.ToString() is { Length: > 0 } text ? text : "—";
        string Endpoint(string? host,uint? port) => string.IsNullOrWhiteSpace(host) ? "—" : host + (port is > 0 ? $":{port}" : "");
        var text = new StringBuilder(snapshot.Captured.ToLocalTime().ToString("g"));
        foreach (var source in snapshot.Sources)
        {
            text.AppendLine().AppendLine().AppendLine(source.Name);
            if (source.Error != null) text.AppendLine(L("Źródło niedostępne lub odczyt częściowy: ","Source unavailable or partial read: ") + source.Error);
            if (source.Entries.Length == 0) text.AppendLine(L("Brak wpisów z zainstalowanym kluczem w tym źródle.","No entries with an installed key in this source."));
            foreach (var entry in source.Entries)
            {
                text.AppendLine().AppendLine($"{entry.Family} · {entry.Product}");
                text.AppendLine($"{L("Status","Status")}: {entry.Status(polish)} [{entry.LicenseStatus}]");
                text.AppendLine($"{L("Kanał klucza","Key channel")}: {entry.Channel}");
                text.AppendLine(entry.Description);
                text.AppendLine($"{L("Pozostały okres zgłoszony przez usługę (min)","Remaining period reported by the service (min)")}: {Value(entry.GraceMinutes)}");
                var expires = entry.EstimatedKmsExpiry(snapshot.Captured);
                text.AppendLine($"{L("Szacowany termin aktywacji zbiorczej (GVLK)","Estimated volume activation expiry (GVLK)")}: {Value(expires?.ToLocalTime().ToString("g"))}");
                if (entry.EvaluationEnds != null) text.AppendLine($"{L("Koniec wersji testowej","Evaluation end")}: {entry.EvaluationEnds.Value.ToLocalTime():g}");
                text.AppendLine($"{L("Skonfigurowany host KMS","Configured KMS host")}: {Endpoint(entry.ConfiguredKms,entry.ConfiguredPort)}");
                text.AppendLine($"{L("Ostatnio wykryty host KMS","Last discovered KMS host")}: {Endpoint(entry.DiscoveredKms,entry.DiscoveredPort)}");
                text.AppendLine($"{L("Interwał odnawiania (min)","Renewal interval (min)")}: {Value(entry.IsKmsClient ? entry.RenewalMinutes : null)}");
            }
        }
        return text.ToString();
    }

    public static ComputerReport ToReport(ActivationSnapshot snapshot, string version, bool polish)
    {
        string L(string pl,string en) => polish ? pl : en;
        var sections = snapshot.Sources.Select(source => new ReportSection("activation-" + source.Name,
            source.Entries.Select(entry => JsonSerializer.SerializeToElement(new
            {
                entry.Family,entry.Product,entry.Provider,entry.Id,entry.Description,KeyChannel = entry.Channel,
                Status = entry.Status(polish),entry.LicenseStatus,entry.GraceMinutes,
                EstimatedVolumeExpiryUtc = entry.EstimatedKmsExpiry(snapshot.Captured),entry.EvaluationEnds,
                entry.ConfiguredKms,entry.ConfiguredPort,entry.DiscoveredKms,entry.DiscoveredPort,RenewalMinutes = entry.IsKmsClient ? entry.RenewalMinutes : null
            })).ToArray(),source.Error)).ToArray();
        return new(1,Environment.MachineName,Environment.UserName,version,snapshot.Captured,snapshot.Captured,
            sections.Prepend(new ReportSection("activation-notes",[JsonSerializer.SerializeToElement(new
            {
                Scope = L("Windows i klasyczne Office z lokalnych usług SPP/OSPP. Microsoft 365 wymaga vnextdiag.ps1 -action list.",
                    "Windows and classic Office from local SPP/OSPP services. Microsoft 365 requires vnextdiag.ps1 -action list."),
                Interpretation = L("Status jest odczytem lokalnej usługi. Termin KMS jest szacowany z pozostałych minut. Puste pole oznacza brak danych.",
                    "Status is reported by the local service. KMS expiry is estimated from remaining minutes. Empty fields indicate unavailable data.")
            })],null)).ToArray());
    }
}
