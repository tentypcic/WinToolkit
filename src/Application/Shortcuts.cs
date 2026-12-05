using WinToolkit.Domain;

namespace WinToolkit.Application;

public sealed record Shortcut(string Id, Label Name, string Executable, string[] Arguments,
    bool Restart = false, bool Firmware = false);

public static class Shortcuts
{
    private static Shortcut Console(string file, string pl, string en) =>
        new(file, new(pl, en), "mmc.exe", [file + ".msc"]);

    public static IReadOnlyList<Shortcut> Items { get; } = [
        Console("diskmgmt", "Zarządzanie dyskami", "Disk Management"),
        Console("devmgmt", "Menedżer urządzeń", "Device Manager"),
        Console("compmgmt", "Zarządzanie komputerem", "Computer Management"),
        Console("services", "Usługi", "Services"),
        Console("eventvwr", "Podgląd zdarzeń", "Event Viewer"),
        Console("taskschd", "Harmonogram zadań", "Task Scheduler"),
        new("control", new("Panel sterowania", "Control Panel"), "control.exe", []),
        new("network", new("Połączenia sieciowe", "Network Connections"), "control.exe", ["ncpa.cpl"]),
        new("programs", new("Programy i funkcje", "Programs and Features"), "control.exe", ["appwiz.cpl"]),
        new("taskmgr", new("Menedżer zadań", "Task Manager"), "Taskmgr.exe", []),
        new("msinfo", new("Informacje o systemie", "System Information"), "msinfo32.exe", []),
        new("firmware", new("Restart do ustawień UEFI", "Restart to UEFI settings"), "shutdown.exe", ["/r", "/fw", "/t", "0"], true, true),
        new("recovery", new("Opcje rozruchu i tryb awaryjny", "Startup options and Safe Mode"), "shutdown.exe", ["/r", "/o", "/t", "0"], true)
    ];

    public static Shortcut Resolve(string id, bool confirmed, bool uefi)
    {
        var item = Items.Single(x => x.Id == id);
        if (item.Firmware && !uefi) throw new PlatformNotSupportedException();
        if (item.Restart && !confirmed) throw new InvalidOperationException();
        return item;
    }
}
