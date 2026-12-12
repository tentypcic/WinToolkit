using System.Net;
using System.Text;
using System.Text.Json;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public static class PerformanceReports
{
    public static async Task<PerformanceReport> LoadAsync(string path,CancellationToken token)
    {
        var info = new FileInfo(path);
        if (info.Length > 5*1024*1024) throw new InvalidDataException("Performance report exceeds 5 MiB.");
        var json = await File.ReadAllTextAsync(path,token);
        if (Encoding.UTF8.GetByteCount(json) > 5*1024*1024) throw new InvalidDataException("Performance report too large.");
        return Parse(json);
    }
    public static PerformanceReport Parse(string json)
    {
        if (json.Length > 5*1024*1024) throw new InvalidDataException("Performance report too large.");
        var report = JsonSerializer.Deserialize<PerformanceReport>(json,new JsonSerializerOptions { MaxDepth = 24 })
            ?? throw new InvalidDataException("Empty performance report.");
        if (report.SchemaVersion != 2 || string.IsNullOrWhiteSpace(report.Computer) || report.Computer.Length > 256 ||
            string.IsNullOrWhiteSpace(report.Hardware) || report.Hardware.Length > 4096 || report.Runs is not { Length: >0 and <=100 })
            throw new InvalidDataException("Unsupported or invalid performance report.");
        foreach (var run in report.Runs)
        {
            if (run == null || string.IsNullOrWhiteSpace(run.Method) || run.Method.Length > 2048 || string.IsNullOrWhiteSpace(run.Target) || run.Target.Length > 4096 ||
                run.Category is not ("CPU" or "RAM" or "Disk" or "Internet" or "LAN") || !double.IsFinite(run.Seconds) || run.Seconds <= 0 || run.Seconds > 3600 ||
                run.Measurements is not { Length: >0 and <=20 } || run.Points is not { Length: <=1000 } || run.Notes is not { Length: <=20 })
                throw new InvalidDataException("Invalid performance run.");
            if (run.Measurements.Select(m => m?.Id).Distinct().Count() != run.Measurements.Length ||
                run.Measurements.Any(m => m == null || m.Id is not { Length: >0 and <=100 } || m.Unit is not ("MiB/s" or "Mbit/s" or "ms" or "IOPS" or "bytes") || !double.IsFinite(m.Value) || m.Value < 0) ||
                run.Points.Any(p => p == null || p.Series is not { Length: >0 and <=100 } || !double.IsFinite(p.Seconds) || p.Seconds < 0 || p.Seconds > run.Seconds+1 || !double.IsFinite(p.Value) || p.Value < 0) ||
                run.Notes.Any(n => n == null || n.Length > 4096)) throw new InvalidDataException("Invalid performance measurement.");
        }
        return report;
    }
    public static string Json(PerformanceReport report) => JsonSerializer.Serialize(report,new JsonSerializerOptions { WriteIndented = true });
    public static async Task SaveAsync(PerformanceReport report,string path,bool polish)
    {
        string body = Path.GetExtension(path).Equals(".json",StringComparison.OrdinalIgnoreCase) ? Json(report) : Html(report,polish);
        await ComputerReports.SaveTextAsync(path,body);
    }
    public static string Metric(string id,bool polish) => (id,polish) switch
    {
        ("throughput",true) => "Przepustowość", ("throughput",false) => "Throughput",
        ("download",true) => "Pobieranie", ("download",false) => "Download",
        ("upload",true) => "Wysyłanie", ("upload",false) => "Upload",
        ("sequential-read",true) => "Odczyt sekwencyjny", ("sequential-read",false) => "Sequential read",
        ("sequential-write",true) => "Zapis sekwencyjny", ("sequential-write",false) => "Sequential write",
        ("random-read",true) => "Odczyt losowy 4 KiB", ("random-read",false) => "Random read 4 KiB",
        ("random-write",true) => "Zapis losowy 4 KiB", ("random-write",false) => "Random write 4 KiB",
        _ => id.Replace('-',' ')
    };
    public static string Html(PerformanceReport report,bool polish)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
        string title = polish ? "Raport wydajności" : "Performance report";
        var html = new StringBuilder($"<!doctype html><html lang='{(polish?"pl":"en")}'><meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1'><title>{title}</title><style>body{{font:15px system-ui;max-width:1100px;margin:30px auto;padding:0 20px;background:#f3f6fb;color:#17263b}}section{{background:white;border:1px solid #d3dde9;border-radius:10px;padding:20px;margin:20px 0}}table{{border-collapse:collapse;width:100%}}td,th{{text-align:left;padding:8px;border-bottom:1px solid #d3dde9}}p{{overflow-wrap:anywhere}}svg{{width:100%;height:160px;background:#f3f6fb}}small{{color:#53647a}}</style><h1>{title}</h1><p>{E(report.Computer)} · {E(report.Toolkit)} · {report.Exported:O}</p><p>{E(report.Hardware)}</p>");
        foreach (var run in report.Runs)
        {
            html.Append($"<section><h2>{E(run.Category)} · {run.Started.ToLocalTime():g}</h2><p>{E(run.Target)}</p><small>{E(run.Method)}</small><table>");
            foreach (var metric in run.Measurements)
                html.Append($"<tr><td>{E(Metric(metric.Id,polish))}</td><td>{metric.Value:N2} {E(metric.Unit)}</td></tr>");
            html.Append("</table>");
            foreach (var series in run.Points.GroupBy(p => p.Series))
            {
                var points = series.ToArray(); double maxX = Math.Max(.001,points.Max(p => p.Seconds)), maxY = Math.Max(1,points.Max(p => p.Value));
                string coords = string.Join(" ",points.Select(p => FormattableString.Invariant($"{p.Seconds/maxX*960:F2},{140-p.Value/maxY*120:F2}")));
                html.Append($"<p>{E(series.Key)} · {maxY:N1} max</p><svg viewBox='0 0 960 160' role='img' aria-label='{E(series.Key)}'><polyline points='{coords}' fill='none' stroke='#175fa8' stroke-width='2'/></svg>");
            }
            foreach (string note in run.Notes) html.Append($"<p>{E(note)}</p>");
            html.Append("</section>");
        }
        return html.Append("</html>").ToString();
    }
}
