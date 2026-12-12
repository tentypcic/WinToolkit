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
        var json = await File.ReadAllTextAsync(path,token).ConfigureAwait(false);
        if (Encoding.UTF8.GetByteCount(json) > 5*1024*1024) throw new InvalidDataException("Performance report too large.");
        return Parse(json);
    }
    public static PerformanceReport Parse(string json)
    {
        if (json.Length > 5*1024*1024) throw new InvalidDataException("Performance report too large.");
        var report = JsonSerializer.Deserialize<PerformanceReport>(json,new JsonSerializerOptions { MaxDepth = 24 })
            ?? throw new InvalidDataException("Empty performance report.");
        if (report.SchemaVersion != 2 || string.IsNullOrWhiteSpace(report.Computer) || report.Computer.Length > 256 ||
            string.IsNullOrWhiteSpace(report.Hardware) || report.Hardware.Length > 4096 || report.Runs is not { Length: >0 and <=100 } || report.Reference is not { Length: <=100 } ||
            report.Monitoring is not { Length: <=120 } || report.Adapter?.Length > 512)
            throw new InvalidDataException("Unsupported or invalid performance report.");
        foreach (var run in report.Runs.Concat(report.Reference))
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
        foreach (var point in report.Monitoring)
        {
            static bool Invalid(double? value) => value is { } v && (!double.IsFinite(v) || v < 0);
            if (point == null || !double.IsFinite(point.Memory) || point.Memory is <0 or >100 || point.Cpu >100 ||
                Invalid(point.Cpu) || Invalid(point.DiskRead) || Invalid(point.DiskWrite) || Invalid(point.Receive) || Invalid(point.Send))
                throw new InvalidDataException("Invalid monitor sample.");
        }
        return report;
    }
    public static string Json(PerformanceReport report) => JsonSerializer.Serialize(report,new JsonSerializerOptions { WriteIndented = true });
    public static async Task SaveAsync(PerformanceReport report,string path,bool polish)
    {
        string json = Json(report);
        if (Encoding.UTF8.GetByteCount(json) > 5*1024*1024) throw new InvalidDataException(polish ? "Raport przekracza 5 MiB. Zaznacz eksport tylko wybranego wyniku." : "Report exceeds 5 MiB. Export only the selected result.");
        Parse(json);
        string body = Path.GetExtension(path).Equals(".json",StringComparison.OrdinalIgnoreCase) ? json : Html(report,polish);
        if (Encoding.UTF8.GetByteCount(body) > 5*1024*1024) throw new InvalidDataException(polish ? "Raport przekracza 5 MiB. Zaznacz eksport tylko wybranego wyniku." : "Report exceeds 5 MiB. Export only the selected result.");
        await ComputerReports.SaveTextAsync(path,body);
    }
    public static string Metric(string id,bool polish)
    {
        if (id.EndsWith("-iops",StringComparison.Ordinal)) return Metric(id[..^5],polish)+" · IOPS";
        if (id.StartsWith("random-",StringComparison.Ordinal) && id.EndsWith("-latency",StringComparison.Ordinal))
            return Metric(id[..^8],polish)+(polish ? " · czas operacji" : " · operation time");
        return (id,polish) switch
        {
            ("throughput",true) => "Przepustowość", ("throughput",false) => "Throughput",
            ("download",true) => "Pobieranie", ("download",false) => "Download",
            ("upload",true) => "Wysyłanie", ("upload",false) => "Upload",
            ("sequential-read",true) => "Odczyt sekwencyjny", ("sequential-read",false) => "Sequential read",
            ("sequential-write",true) => "Zapis sekwencyjny", ("sequential-write",false) => "Sequential write",
            ("random-read",true) => "Odczyt losowy 4 KiB", ("random-read",false) => "Random read 4 KiB",
            ("random-write",true) => "Zapis losowy 4 KiB", ("random-write",false) => "Random write 4 KiB",
            ("http-latency",true) => "Opóźnienie HTTP", ("http-latency",false) => "HTTP latency",
            ("tcp-latency",true) => "Opóźnienie TCP", ("tcp-latency",false) => "TCP latency",
            ("http-jitter",true) => "Zmienność opóźnienia HTTP", ("http-jitter",false) => "HTTP jitter",
            ("tcp-jitter",true) => "Zmienność opóźnienia TCP", ("tcp-jitter",false) => "TCP jitter",
            _ => id.Replace('-',' ')
        };
    }
    public static string Html(PerformanceReport report,bool polish)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
        string title = polish ? "Raport wydajności" : "Performance report";
        var html = new StringBuilder($"<!doctype html><html lang='{(polish?"pl":"en")}'><meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1'><title>{title}</title><style>body{{font:15px system-ui;max-width:1100px;margin:30px auto;padding:0 20px;background:#f3f6fb;color:#17263b}}section{{background:white;border:1px solid #d3dde9;border-radius:10px;padding:20px;margin:20px 0}}table{{border-collapse:collapse;width:100%}}td,th{{text-align:left;padding:8px;border-bottom:1px solid #d3dde9}}p{{overflow-wrap:anywhere}}svg{{width:100%;height:160px;background:#f3f6fb}}small{{color:#53647a}}</style><h1>{title}</h1><p>{E(report.Computer)} · {E(report.Toolkit)} · {report.Exported:O}</p><p>{E(report.Hardware)}</p>");
        if (report.Monitoring.Length > 0)
        {
            html.Append($"<section><h2>{(polish?"Monitoring":"Monitoring")}</h2><p>{E(report.Adapter)} · {report.Monitoring.Length} samples</p><table><tr><th>Time</th><th>CPU %</th><th>RAM %</th><th>Disk R/W MiB/s</th><th>Network R/W Mbit/s</th></tr>");
            foreach (var p in report.Monitoring)
                html.Append($"<tr><td>{p.Captured.ToLocalTime():T}</td><td>{E(p.Cpu?.ToString("N1") ?? "—")}</td><td>{p.Memory:N1}</td><td>{E(p.DiskRead?.ToString("N1") ?? "—")} / {E(p.DiskWrite?.ToString("N1") ?? "—")}</td><td>{E(p.Receive?.ToString("N1") ?? "—")} / {E(p.Send?.ToString("N1") ?? "—")}</td></tr>");
            html.Append("</table></section>");
        }
        foreach (var run in report.Runs)
        {
            html.Append($"<section><h2>{E(run.Category)} · {run.Started.ToLocalTime():g}</h2><p>{E(run.Target)}</p><small>{E(run.Method)}</small><table>");
            html.Append(polish ? "<tr><th>Pomiar</th><th>Bieżący wynik</th><th>Odniesienie / zmiana</th></tr>" : "<tr><th>Measurement</th><th>Current</th><th>Reference / change</th></tr>");
            var previous = report.Reference.LastOrDefault(r => r.ComparisonKey == run.ComparisonKey);
            foreach (var metric in run.Measurements)
            {
                var baseline = previous?.Measurements.FirstOrDefault(m => m.Id == metric.Id);
                double? delta = baseline == null ? null : PerformanceComparison.Change(metric,baseline);
                string comparison = baseline == null ? "—" : $"{baseline.Value:N2} {E(baseline.Unit)} · " + (delta is { } change ? $"{change:+0.0;-0.0;0.0}%" : "—");
                html.Append($"<tr><td>{E(Metric(metric.Id,polish))}</td><td>{metric.Value:N2} {E(metric.Unit)}</td><td>{comparison}</td></tr>");
            }
            html.Append("</table>");
            foreach (var series in run.Points.GroupBy(p => p.Series))
            {
                var points = series.ToArray(); double maxX = Math.Max(.001,points.Max(p => p.Seconds)), maxY = Math.Max(1,points.Max(p => p.Value));
                string coords = string.Join(" ",points.Select(p => FormattableString.Invariant($"{p.Seconds/maxX*960:F2},{140-p.Value/maxY*120:F2}")));
                html.Append($"<p>{E(Metric(series.Key,polish))} · {maxY:N1} {(run.Category is "Internet" or "LAN" ? "Mbit/s" : "MiB/s")} max · 0–{maxX:N1} s</p><svg viewBox='0 0 960 160' role='img' aria-label='{E(series.Key)}'><polyline points='{coords}' fill='none' stroke='#175fa8' stroke-width='2'/>");
                if (points.Length == 1) html.Append(FormattableString.Invariant($"<circle cx='{points[0].Seconds/maxX*960:F2}' cy='{140-points[0].Value/maxY*120:F2}' r='3' fill='#175fa8'/>"));
                html.Append("</svg>");
            }
            html.Append($"<details><summary>{(polish?"Parametry metody (EN)":"Method parameters")}</summary>");
            foreach (string note in run.Notes) html.Append($"<p>{E(note)}</p>");
            html.Append("</details>");
            html.Append("</section>");
        }
        return html.Append("</html>").ToString();
    }
}
