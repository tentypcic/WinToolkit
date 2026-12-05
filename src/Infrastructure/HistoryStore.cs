using System.Text.Json;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public sealed class HistoryStore(string directory)
{
    public async Task SaveAsync(RunResult result)
    {
        Directory.CreateDirectory(directory);
        var target = Path.Combine(directory, $"{result.Started.UtcTicks:D19}-{Guid.NewGuid():N}.json");
        var temp = target + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(result));
            File.Move(temp, target);
        }
        finally { File.Delete(temp); }
    }

    public async Task<IReadOnlyList<RunResult>> RecentAsync()
    {
        if (!Directory.Exists(directory)) return [];
        var results = new List<RunResult>();
        foreach (var file in Directory.EnumerateFiles(directory, "*.json").OrderDescending().Take(50))
        {
            if (new FileInfo(file).Length > 3_000_000) continue;
            try
            {
                if (JsonSerializer.Deserialize<RunResult>(await File.ReadAllTextAsync(file)) is { } result)
                    results.Add(result);
            }
            catch (JsonException) { /* An incomplete external file must not hide valid reports. */ }
        }
        return results;
    }
}
