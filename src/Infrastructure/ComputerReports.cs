using System.Net;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public static class ComputerReports
{
    [SupportedOSPlatform("windows")]
    public static async Task<ComputerReport> CollectAsync(ReportScope scope, string version, CancellationToken token)
    {
        if (!scope.Hardware && !scope.Drivers && !scope.Programs) throw new ArgumentException(nameof(scope));
        var started = DateTimeOffset.UtcNow;
        using var resource = typeof(ComputerReports).Assembly.GetManifestResourceStream("WinToolkit.Infrastructure.ComputerInventory.ps1")
            ?? throw new InvalidOperationException("Missing inventory script.");
        using var reader = new StreamReader(resource);
        var script = $"$includeHardware=${scope.Hardware};$includeDrivers=${scope.Drivers};$includePrograms=${scope.Programs};\n" +
            await reader.ReadToEndAsync(token);
        var title = new Label("Raport komputera", "Computer report");
        var result = await new WindowsRunner(8 * 1024 * 1024, utf8: true).RunAsync(new Operation("report.computer", title, title,
            @"WindowsPowerShell\v1.0\powershell.exe", ["-NoProfile", "-NonInteractive", "-EncodedCommand",
                Convert.ToBase64String(Encoding.Unicode.GetBytes(script))]), token);
        if (result.ExitCode != 0) throw new IOException(result.Error);
        if (result.Output.TrimEnd().EndsWith("[…]", StringComparison.Ordinal)) throw new IOException("Inventory exceeds 8 MiB.");
        var sections = JsonSerializer.Deserialize<ReportSection[]>(result.Output) ?? throw new InvalidDataException("Empty inventory.");
        return new(1, Environment.MachineName, Environment.UserName, version, started, DateTimeOffset.UtcNow, sections);
    }

    public static string SectionTitle(string id, bool polish) => id switch
    {
        "hardware-notes" => polish ? "Zakres odczytu sprzętu" : "Hardware reading scope",
        "hardware-power" => polish ? "Zasilanie systemu" : "System power",
        "hardware-batteries" => polish ? "Baterie" : "Batteries",
        "hardware-sensors" => polish ? "Czujniki" : "Sensors",
        "hardware-sources" => polish ? "Dostępność źródeł" : "Source availability",
        "activation-notes" => polish ? "Zakres diagnostyki aktywacji" : "Activation diagnostics scope",
        var name when name.StartsWith("activation-",StringComparison.Ordinal) => name[11..],
        "system" => polish ? "Komputer" : "Computer",
        "windows" => "Windows", "board" => polish ? "Płyta główna" : "Motherboard", "bios" => "BIOS / UEFI",
        "cpu" => polish ? "Procesor" : "CPU", "ram" => "RAM", "gpu" => polish ? "Grafika" : "Graphics",
        "disks" => polish ? "Dyski fizyczne" : "Physical disks", "network" => polish ? "Karty sieciowe" : "Network adapters",
        "drivers" => polish ? "Sterowniki urządzeń" : "Device drivers",
        "store" => polish ? "Pakiety aplikacji bieżącego użytkownika" : "Current user's app packages",
        _ when id.StartsWith("programs-",StringComparison.Ordinal) =>
            (polish ? "Programy — " : "Programs — ") + id[9..],
        _ => id
    };

    public static string Summary(ComputerReport report, bool polish) => string.Join(Environment.NewLine,
        new[] { $"{report.Computer} · {report.WindowsUser} · {report.Completed.ToLocalTime():g}" }
            .Concat(report.Sections.Select(s => $"{SectionTitle(s.Id,polish)} · {s.Rows.Length}" +
                (s.Error == null ? "" : " · " + s.Error))));

    public static string Html(ComputerReport report, bool polish)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
        bool activation = report.Sections.Length > 0 && report.Sections.All(s => s.Id.StartsWith("activation-",StringComparison.Ordinal));
        var title = activation ? (polish ? "Raport aktywacji" : "Activation report") : (polish ? "Raport komputera" : "Computer report");
        bool hardware = report.Sections.Length > 0 && report.Sections.All(s => s.Id.StartsWith("hardware-",StringComparison.Ordinal));
        if (hardware) title = polish ? "Raport baterii i czujników" : "Battery and sensor report";
        string introduction = polish
            ? "Sprzęt i sterowniki pochodzą z CIM. Programy obejmują rejestr komputera i bieżącego użytkownika oraz jego pakiety aplikacji. Programy Portable mogą nie pojawić się na liście. Nazwy pól odpowiadają źródłom Windows, pojemności podano w bajtach, prędkości pamięci w MHz. Puste pole oznacza brak wartości."
            : "Hardware and drivers come from CIM. Programs cover the machine and current user registry plus that user's app packages. Portable apps may be absent. Field names follow Windows sources, capacities use bytes and memory clock rates use MHz. An empty field indicates an unavailable value.";
        if (activation) introduction = polish ? "Lokalny odczyt statusu aktywacji, z oznaczeniem źródeł i błędów." : "Local activation status with source information and collection errors.";
        if (hardware) introduction = polish ? "Odczyt baterii i telemetrii z oznaczeniem źródeł, jednostek i błędów. Puste pola oznaczają brak danych." : "Battery and telemetry readings with sources, units and errors. Empty fields indicate unavailable data.";
        var html = new StringBuilder($$"""
            <!doctype html><html lang="{{(polish ? "pl" : "en")}}"><meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1"><title>{{title}} — {{E(report.Computer)}}</title>
            <style>body{font:15px system-ui,sans-serif;color:#162439;background:#f2f5fa;margin:24px auto;padding:0 20px;max-width:1280px}h1{font-size:28px}section{background:white;border:1px solid #d5deeb;border-radius:8px;padding:18px;margin:18px 0}.scroll{overflow-x:auto}table{width:100%;border-collapse:collapse;font-size:13px}th,td{text-align:left;padding:8px;border-bottom:1px solid #d5deeb;overflow-wrap:anywhere;vertical-align:top}th{background:#edf2f8}.error{color:#8e3017}@media print{body{background:white;margin:0;padding:0;max-width:none}section{break-inside:auto}thead{display:table-header-group} }</style>
            <h1>{{title}} — {{E(report.Computer)}}</h1><p>WinToolkit {{E(report.ToolkitVersion)}} · {{E(report.WindowsUser)}}</p>
            <p>{{report.Started:O}} → {{report.Completed:O}}</p>
            """);
        html.Append("<p>").Append(E(introduction)).Append("</p>");
        foreach (var section in report.Sections)
        {
            html.Append("<section><h2>").Append(E(SectionTitle(section.Id,polish))).Append(" (").Append(section.Rows.Length).Append(")</h2>");
            if (section.Error != null) html.Append("<p class=error>").Append(E(section.Error)).Append("</p>");
            var columns = section.Rows.SelectMany(row => row.EnumerateObject().Select(p => p.Name)).Distinct().ToArray();
            if (columns.Length == 0) html.Append("<p>").Append(polish ? "Brak wpisów w tym źródle." : "No entries from this source.").Append("</p>");
            else
            {
                html.Append("<div class=scroll><table><thead><tr>");
                foreach (var column in columns) html.Append("<th>").Append(E(column)).Append("</th>");
                html.Append("</tr></thead><tbody>");
                foreach (var row in section.Rows)
                {
                    html.Append("<tr>");
                    foreach (var column in columns)
                        html.Append("<td>").Append(E(row.TryGetProperty(column,out var cell) ? cell.ToString() : "")).Append("</td>");
                    html.Append("</tr>");
                }
                html.Append("</tbody></table></div>");
            }
            html.Append("</section>");
        }
        return html.Append("</html>").ToString();
    }

    public static async Task SaveAsync(ComputerReport report, string path, bool polish)
    {
        var content = Path.GetExtension(path).Equals(".json",StringComparison.OrdinalIgnoreCase)
            ? JsonSerializer.Serialize(report,new JsonSerializerOptions { WriteIndented = true }) : Html(report,polish);
        await SaveTextAsync(path,content);
    }

    public static async Task SaveTextAsync(string path, string content)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { await File.WriteAllTextAsync(temp,content,Encoding.UTF8); File.Move(temp,path,true); }
        finally { File.Delete(temp); }
    }
}
