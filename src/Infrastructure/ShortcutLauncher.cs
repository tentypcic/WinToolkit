using System.Diagnostics;
using System.Runtime.InteropServices;
using WinToolkit.Application;

namespace WinToolkit.Infrastructure;

public static class ShortcutLauncher
{
    [DllImport("kernel32")]
    private static extern bool GetFirmwareType(out uint type);
    public static bool SupportsUefi => GetFirmwareType(out var type) && type == 2;

    public static async Task LaunchAsync(string id, bool confirmed)
    {
        var item = Shortcuts.Resolve(id, confirmed, SupportsUefi);
        var system = Environment.SystemDirectory;
        var target = item.Executable.StartsWith("ms-settings:", StringComparison.Ordinal)
            ? item.Executable : Path.Combine(system, item.Executable);
        var start = new ProcessStartInfo(target)
        {
            WorkingDirectory = system,
            UseShellExecute = true,
            WindowStyle = item.Restart ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal
        };
        if (item.Firmware) start.Verb = "runas";
        foreach (var arg in item.Arguments)
            start.ArgumentList.Add(arg.EndsWith(".msc") || arg.EndsWith(".cpl") ? Path.Combine(system, arg) : arg);
        using var process = Process.Start(start);
        if (item.Restart && process != null)
        {
            await process.WaitForExitAsync();
            if (process.ExitCode != 0) throw new System.ComponentModel.Win32Exception(process.ExitCode);
        }
    }
}
