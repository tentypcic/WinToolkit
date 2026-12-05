using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public static class WindowsMaintenance
{
    public const int MaxDelayMinutes = 10080;

    public static string[] ShutdownArguments(int minutes, bool confirmed)
    {
        if (!confirmed) throw new InvalidOperationException();
        if (minutes is < 1 or > MaxDelayMinutes) throw new ArgumentOutOfRangeException(nameof(minutes));
        return ["/s", "/t", (minutes * 60).ToString(System.Globalization.CultureInfo.InvariantCulture)];
    }

    public static async Task ChangeTimerAsync(int? minutes, bool confirmed)
    {
        if (!confirmed) throw new InvalidOperationException();
        string[] args = minutes.HasValue ? ShutdownArguments(minutes.Value, true) : ["/a"];
        var result = await Run("shutdown.exe", args);
        if (result.ExitCode != 0)
            throw new IOException($"{result.ExitCode}: {result.Error} {result.Output}".Trim());
    }

    public static async Task<string?> ReadOemKeyAsync()
    {
        const string query = "(Get-CimInstance -ClassName SoftwareLicensingService -ErrorAction Stop).OA3xOriginalProductKey";
        var result = await Run(@"WindowsPowerShell\v1.0\powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", query]);
        if (result.ExitCode != 0) throw new IOException($"OEM query: {result.ExitCode}");
        var value = result.Output.Trim();
        if (value.Length == 0) return null;
        if (!System.Text.RegularExpressions.Regex.IsMatch(value, @"\A[A-Z0-9]{5}(-[A-Z0-9]{5}){4}\z"))
            throw new InvalidDataException("OEM key format");
        return value;
    }

    private static Task<RunResult> Run(string file, string[] arguments)
    {
        var label = new Label(file, file);
        return new WindowsRunner().RunAsync(new Operation("maintenance", label, label, file, arguments), default);
    }
}
