using WinToolkit.Domain;

namespace WinToolkit.Application;

public static class Catalog
{
    private static Operation Read(string id, string pl, string en, string detailPl, string detailEn,
        string file, params string[] args) =>
        new(id, new(pl, en), new(detailPl, detailEn), file, Array.AsReadOnly(args));

    public static IReadOnlyList<Operation> Items { get; } = Array.AsReadOnly<Operation>([
        Read("network.ip", "Konfiguracja IP", "IP configuration", "Adresy kart, DNS, DHCP i brama.", "Adapter addresses, DNS, DHCP and gateway.", "ipconfig.exe", "/all"),
        Read("network.routes", "Tablica routingu", "Routing table", "Trasy używane przez lokalny komputer.", "Routes used by this computer.", "route.exe", "print"),
        Read("network.arp", "Pamięć ARP", "ARP cache", "Lokalne mapowania adresów IP i MAC.", "Local IP-to-MAC mappings.", "arp.exe", "-a"),
        Read("network.mac", "Adresy MAC", "MAC addresses", "Interfejsy i ich adresy fizyczne.", "Interfaces and physical addresses.", "getmac.exe", "/v"),
        Read("system.info", "Informacje o systemie", "System information", "Inwentaryzacja działającego systemu.", "Inventory of the running system.", "systeminfo.exe"),
        Read("system.processes", "Lista procesów", "Process list", "Procesy i zużycie pamięci.", "Processes and memory use.", "tasklist.exe"),
        Read("system.services", "Aktywne usługi", "Active services", "Stany aktywnych usług Windows.", "State of active Windows services.", "sc.exe", "query"),
        Read("system.drivers", "Lista sterowników", "Driver list", "Sterowniki zarejestrowane w systemie.", "Drivers registered on this machine.", "driverquery.exe"),
        Read("identity.admins", "Lokalni administratorzy", "Local administrators", "Bezpośredni członkowie lokalnej grupy Administratorzy.", "Direct members of the local Administrators group.",
            @"WindowsPowerShell\v1.0\powershell.exe", "-NoProfile", "-NonInteractive", "-Command", "Get-LocalGroupMember -SID S-1-5-32-544 -ErrorAction Stop | Select-Object Name,ObjectClass | Format-Table -AutoSize"),
        Read("identity.passwords", "Stan haseł kont lokalnych", "Local account password status", "Stan konta, wymóg hasła i data ostatniej zmiany.", "Account status, password requirement and last password change.",
            @"WindowsPowerShell\v1.0\powershell.exe", "-NoProfile", "-NonInteractive", "-Command", "Get-LocalUser -ErrorAction Stop | Select-Object Name,Enabled,PasswordRequired,PasswordLastSet | Format-Table -AutoSize"),
        Read("identity.groups", "Grupy użytkownika", "User groups", "Grupy bieżącego tokenu dostępu.", "Groups in the current access token.", "whoami.exe", "/groups"),
        Read("security.firewall", "Profile zapory", "Firewall profiles", "Konfiguracja profili zapory Windows.", "Windows firewall profile settings.", "netsh.exe", "advfirewall", "show", "allprofiles"),
        Read("power.plan", "Aktywny plan zasilania", "Active power plan", "Nazwa i identyfikator bieżącego planu.", "Current power scheme name and identifier.", "powercfg.exe", "/getactivescheme"),
        Read("power.sleep", "Dostępne stany uśpienia", "Available sleep states", "Tryby uśpienia obsługiwane przez komputer.", "Sleep states supported by the computer.", "powercfg.exe", "/a"),
        Read("power.wake", "Ostatnie wybudzenie", "Last wake source", "Źródło ostatniego wybudzenia, jeśli jest dostępne.", "Last reported wake source, when available.", "powercfg.exe", "/lastwake"),
        Read("drivers.packages", "Pakiety sterowników OEM", "OEM driver packages", "Pakiety innych producentów w magazynie sterowników.", "Third-party packages in the driver store.", "pnputil.exe", "/enum-drivers"),
        Read("storage.volumes", "Woluminy i punkty montowania", "Volumes and mount points", "Identyfikatory woluminów oraz ścieżki montowania.", "Volume identifiers and mount paths.", "mountvol.exe"),
        Read("system.timezone", "Strefa czasowa", "Time zone", "Identyfikator strefy dla porównania czasu w logach.", "Time zone identifier for correlating service logs.", "tzutil.exe", "/g"),
        new("network.flush", new("Opróżnij pamięć DNS", "Flush DNS cache"),
            new("Usuwa lokalne wpisy pamięci DNS. Kolejne zapytania ponownie pobiorą adresy.",
                "Clears the local DNS cache. Subsequent queries will resolve addresses again."),
            "ipconfig.exe", Array.AsReadOnly(new[]{"/flushdns"}), Impact.Change, true)
    ]);
}

public interface IRunner
{
    Task<RunResult> RunAsync(Operation operation, CancellationToken token);
}

public sealed class OperationService(IRunner runner)
{
    public Task<RunResult> ExecuteAsync(string id, bool confirmed, bool elevated, CancellationToken token)
    {
        var op = Catalog.Items.SingleOrDefault(x => x.Id == id)
            ?? throw new ArgumentOutOfRangeException(nameof(id));
        if (op.Admin && !elevated) throw new UnauthorizedAccessException();
        if (op.Impact == Impact.Change && !confirmed) throw new InvalidOperationException();
        token.ThrowIfCancellationRequested();
        return runner.RunAsync(op, token);
    }
}
