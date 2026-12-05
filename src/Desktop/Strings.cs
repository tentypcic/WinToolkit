using WinToolkit.Domain;
namespace WinToolkit.Desktop;

internal static class Strings
{
    internal static readonly Dictionary<string, Label> Text = new()
    {
        ["Author"] = new("Autor:", "Author:"),
        ["Home"] = new("Pulpit", "Dashboard"), ["Library"] = new("Biblioteka poleceń", "Command library"),
        ["History"] = new("Historia operacji", "Operation history"), ["Shortcuts"] = new("Skróty Windows", "Windows shortcuts"),
        ["Theme"] = new("Zmień motyw", "Switch theme"), ["Language"] = new("English", "Polski"),
        ["System"] = new("System operacyjny", "Operating system"), ["CPU"] = new("Procesor", "Processor"),
        ["Free"] = new("Wolne na dysku systemowym", "System drive free space"),
        ["Network"] = new("Sprawdź sieć", "Inspect network"), ["Inspect"] = new("Sprawdź system", "Inspect system"),
        ["Save"] = new("Eksportuj raport", "Export report"), ["Cancel"] = new("Anuluj", "Cancel"),
        ["Search"] = new("Szukaj nazwy lub polecenia", "Search titles or commands"),
        ["Run"] = new("Wykonaj operację", "Run operation"),
        ["Open"] = new("Otwórz wynik", "Open result"),
        ["Tools"] = new("Narzędzia systemowe", "System tools"),
        ["Boot"] = new("Rozruch i odzyskiwanie", "Startup and recovery"),
        ["RestartWarning"] = new("Zapisałeś pracę? Wybranie Tak natychmiast rozpocznie restart tego komputera.", "Have you saved your work? Choosing Yes immediately starts a restart of this computer."),
        ["FirmwareHint"] = new("Komputer spróbuje otworzyć ustawienia oprogramowania układowego UEFI.", "The computer will attempt to open its UEFI firmware settings."),
        ["Legacy"] = new("Ten skrót wymaga uruchomienia Windows w trybie UEFI. Przy starszym BIOS użyj klawisza producenta podczas startu.", "Windows must be running in UEFI mode. For legacy BIOS, use the manufacturer's setup key during startup."),
        ["SafeHint"] = new("Aby włączyć tryb awaryjny, po restarcie wybierz Rozwiąż problemy → Opcje zaawansowane → Ustawienia uruchamiania → Uruchom ponownie → 4 (lub 5 z siecią). Przy szyfrowaniu urządzenia może być potrzebny klucz odzyskiwania BitLocker.", "For Safe Mode, after restart choose Troubleshoot → Advanced options → Startup Settings → Restart → 4 (or 5 with networking). Encrypted devices may require the BitLocker recovery key."),
        ["User"] = new("Uprawnienia użytkownika", "Standard privileges"), ["Admin"] = new("Administrator", "Administrator"),
        ["NeedsAdmin"] = new("Ta operacja wymaga uruchomienia WinToolkit jako administrator.", "Start WinToolkit as administrator to run this operation."),
        ["Read"] = new("Odczyt", "Read only"), ["Change"] = new("Zmienia konfigurację", "Changes configuration"),
        ["Ready"] = new("Gotowy", "Ready"), ["Working"] = new("Trwa operacja…", "Working…"),
        ["Aborted"] = new("Anulowano", "Cancelled"), ["Limit"] = new("Upłynął limit dwóch minut.", "Two-minute timeout reached."),
        ["Done"] = new("Zakończono", "Completed"), ["Code"] = new("Kod wyjścia", "Exit code"),
        ["Confirm"] = new("Potwierdź zmianę", "Confirm change"), ["Storage"] = new("Błąd zapisu historii", "History write failed"),
        ["Failed"] = new("Błąd", "Error"), ["Saved"] = new("Zapisano raport", "Report saved")
    };
}
