using WinToolkit.Domain;

namespace WinToolkit.Application;

public sealed record Shortcut(string Id, Label Name, string Executable, string[] Arguments,
    bool Restart = false, bool Firmware = false, bool Settings = false);

public static class Shortcuts
{
    private static Shortcut Console(string file, string pl, string en) =>
        new(file, new(pl, en), "mmc.exe", [file + ".msc"]);

    public static IReadOnlyList<Shortcut> Items { get; } = [
        new("folder-view", new("Opcje folderów – Widok", "Folder Options – View"), "rundll32.exe", ["shell32.dll,Options_RunDLL", "7"], Settings: true),
        new("clean", new("Oczyszczanie dysku", "Disk Cleanup"), "cleanmgr.exe", [], Settings: true),
        new("update", new("Windows Update", "Windows Update"), "ms-settings:windowsupdate", [], Settings: true),
        new("power", new("Opcje zasilania", "Power options"), "control.exe", ["powercfg.cpl"], Settings: true),
        new("button", new("Działanie przycisku zasilania", "Power button action"), "control.exe", ["/name", "Microsoft.PowerOptions", "/page", "pageGlobalSettings"], Settings: true),
        new("print", new("Klawisz Print Screen", "Print Screen key"), "ms-settings:easeofaccess-keyboard", [], Settings: true),
        new("icons", new("Ikony pulpitu", "Desktop icons"), "rundll32.exe", ["shell32.dll,Control_RunDLL", "desk.cpl,,0"], Settings: true),
        new("signin", new("Hasło i opcje logowania", "Password and sign-in options"), "ms-settings:signinoptions", [], Settings: true),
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
