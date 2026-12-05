# WinToolkit 0.2
Centrum serwisowe Windows w C# i WPF. [Specyfikacja i harmonogram](docs/Projekt.md).

## Uruchomienie

Rozpakuj wydanie win-x64 i uruchom WinToolkit.exe z dysku lub partycji danych pendrive’a. Wybierz **Sprawdź sieć**, odczytaj wynik, następnie **Eksportuj raport**. Dane diagnostyczne pozostają lokalne. Historia ukończonych poleceń znajduje się w %LOCALAPPDATA%/WinToolkit/History. Widok pokazuje ostatnie 50 zapisów. Eksport zawiera pełny wynik i bieżące dane komputera. Historia nie ma automatycznej retencji w 0.2.

## Zakres 0.2

Pulpit z danymi systemu, CPU, fizycznej pamięci i wolnego miejsca, PL/EN, motywy, 11 operacji, historia, raport JSON oraz zakładka Skróty Windows z 11 narzędziami systemowymi i dwiema opcjami rozruchu. Restart wymaga potwierdzenia. UEFI wymaga zgodnego firmware, a wybór trybu awaryjnego odbywa się w środowisku odzyskiwania Windows. Wybór języka i motywu obowiązuje do zamknięcia programu. Operacja zmieniająca pamięć DNS wymaga potwierdzenia i uruchomienia z tokenem administratora. Pozostałe polecenia są odczytowe. Anulowanie zatrzymuje uruchomiony proces; rozpoczęte zmiany mogą już obowiązywać.

## Budowanie i testy

Wymagany .NET 10 SDK. Na Windows:

~~~powershell
dotnet build WinToolkit.sln -c Release
dotnet test tests/Tests -c Release
dotnet run --project src/Desktop
dotnet publish src/Desktop -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o portable
~~~

Testy przenośne na Linux: dotnet test tests/Tests --filter "Platform!=Windows". CI na Windows dodatkowo uruchamia rzeczywiste ipconfig i sprawdza otwarcie okna opublikowanego EXE. Ręczna kwalifikacja na Windows 10/11 i fizycznym nośniku stanowi kolejny krok przed wydaniem produkcyjnym.
