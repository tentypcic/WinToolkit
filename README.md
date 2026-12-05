# WinToolkit

Przenośny zestaw narzędzi do serwisowania Windows. Na laptopie przy maszynie sprawdzisz adresację przed połączeniem z PLC, otworzysz Menedżer urządzeń i zapiszesz wynik diagnostyki do raportu. Aplikacja działa offline.

**Wersja 0.2.1 · Windows 10 i 11 x64 · interfejs polski i angielski**

**Autor:** tentypcic · [Repozytorium projektu na GitHubie](https://github.com/tentypcic/WinToolkit)

## Pierwsze uruchomienie

1. Rozpakuj `WinToolkit-0.2.1-win-x64.zip` na dysk lub pendrive serwisowy.
2. Uruchom `WinToolkit.exe` jako zwykły użytkownik. Gotowe wydanie zawiera środowisko .NET.
3. Na pulpicie kliknij **Sprawdź sieć**. Odszukaj kartę Ethernet i sprawdź jej adres IPv4 oraz maskę.
4. Kliknij **Eksportuj raport**, jeśli chcesz zachować wynik sprzed zmiany ustawień.

## Gdzie kliknąć podczas serwisu?

| Co chcesz zrobić | Ścieżka w aplikacji |
|---|---|
| Zmienić IP laptopa do połączenia z PLC | **Skróty Windows → Połączenia sieciowe**. Kliknij prawym przyciskiem właściwą kartę Ethernet, wybierz **Właściwości** i otwórz **Protokół internetowy w wersji 4 (TCP/IPv4)**. |
| Sprawdzić dysk podłączony przez adapter USB | **Skróty Windows → Zarządzanie dyskami**. Odszukaj dysk po pojemności i sprawdź jego partycje oraz literę woluminu. |
| Sprawdzić numer portu adaptera USB–RS485 | **Skróty Windows → Menedżer urządzeń → Porty (COM i LPT)**. Odczytaj numer COM przypisany do adaptera. |
| Otworzyć klasyczny Panel sterowania | **Skróty Windows → Panel sterowania**. |
| Wrócić do wcześniejszego pomiaru | **Historia operacji**. Wybierz wpis i kliknij **Otwórz wynik**. |

## Co zawiera wersja 0.2?

**Pulpit** pokazuje wersję systemu, procesor, pamięć RAM, wolne miejsce na dysku systemowym i poziom uprawnień. Język oraz jasny lub ciemny motyw możesz przełączyć na czas bieżącej sesji.

**Biblioteka poleceń** zawiera 11 operacji. Możesz sprawdzić m.in. trasy sieciowe, adresy MAC, procesy, usługi, sterowniki i profile zapory. Przed wykonaniem widzisz polecenie z argumentami. Opróżnienie pamięci DNS wymaga uprawnień administratora i potwierdzenia. Anulowanie zatrzymuje proces, ale wykonana już zmiana może nadal obowiązywać.

**Skróty Windows** otwierają 11 narzędzi systemowych. Dodatkowo w sekcji **Rozruch i odzyskiwanie** możesz wybrać restart do ustawień UEFI albo do opcji rozruchu. Zapisz pracę przed potwierdzeniem restartu. W trybie UEFI potrzebne jest zgodne oprogramowanie układowe. Aby włączyć tryb awaryjny, po restarcie wybierz **Rozwiąż problemy → Opcje zaawansowane → Ustawienia uruchamiania → Uruchom ponownie → 4**.

**Historia i raporty** pozostają na obsługiwanym komputerze. WinToolkit zapisuje wyniki ukończonych poleceń w `%LOCALAPPDATA%\WinToolkit\History` i wyświetla 50 ostatnich wpisów. Starsze pliki pozostają w folderze do ręcznego usunięcia. Eksport JSON zawiera wynik wybranej operacji i bieżące dane komputera.

## Budowanie i testy

Do pracy nad kodem potrzebujesz .NET 10 SDK. W katalogu rozwiązania na Windows wykonaj:

~~~powershell
dotnet build WinToolkit.sln -c Release
dotnet test tests/Tests -c Release
dotnet run --project src/Desktop
~~~

Aby zbudować samodzielny EXE w folderze `portable`:

~~~powershell
dotnet publish src/Desktop -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o portable
~~~

Na Linuksie testy przenośne uruchomisz poleceniem `dotnet test tests/Tests --filter "Platform!=Windows"`. GitHub Actions na Windows sprawdza także wykonanie `ipconfig`, start opublikowanego EXE oraz otwarcie zakładki ze skrótami. Ręczne próby na Windows 10 i 11 oraz fizycznym pendrivie pozostają częścią odbioru wydania produkcyjnego.

Docelowy zakres 19 modułów, architekturę i plan rozbudowy biblioteki do 300–500 poleceń opisuje [specyfikacja projektu](docs/Projekt.md).
