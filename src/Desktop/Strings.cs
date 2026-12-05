using WinToolkit.Domain;
namespace WinToolkit.Desktop;

internal static class Strings
{
    internal static readonly Dictionary<string, Label> Text = new()
    {
        ["Home"] = new("Pulpit", "Dashboard"), ["Library"] = new("Biblioteka poleceń", "Command library"),
        ["History"] = new("Historia operacji", "Operation history"), ["Ventoy"] = new("Nośnik Ventoy", "Ventoy media"),
        ["Theme"] = new("Zmień motyw", "Switch theme"), ["Language"] = new("English", "Polski"),
        ["System"] = new("System operacyjny", "Operating system"), ["CPU"] = new("Procesor", "Processor"),
        ["Free"] = new("Wolne na dysku systemowym", "System drive free space"),
        ["Network"] = new("Sprawdź sieć", "Inspect network"), ["Inspect"] = new("Sprawdź system", "Inspect system"),
        ["Save"] = new("Eksportuj raport", "Export report"), ["Cancel"] = new("Anuluj", "Cancel"),
        ["Search"] = new("Szukaj nazwy lub polecenia", "Search titles or commands"),
        ["Run"] = new("Wykonaj operację", "Run operation"), ["Folder"] = new("Wybierz folder", "Choose folder"),
        ["Open"] = new("Otwórz wynik", "Open result"),
        ["UsbHint"] = new("Wskaż folder na partycji danych. Widok pokazuje do 500 obrazów, instalatorów i archiwów bezpośrednio w tym folderze.", "Choose a data folder. The view lists up to 500 images, installers and archives directly in that folder."),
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
