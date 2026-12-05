# WinToolkit
## Specyfikacja produktu i plan realizacji • wydanie projektowe 0.1

### 1. Stanowisko serwisowe

Technik uruchamia aplikację z pendrive’a na komputerze klienta. Najpierw identyfikuje komputer i kontekst uprawnień, następnie wybiera diagnostykę, ocenia wynik i decyduje o zmianie. Na koniec zapisuje raport dla utrzymania ruchu. Drugi scenariusz dotyczy laptopa automatyka z kilkoma kartami sieciowymi. Technik potrzebuje zestawienia interfejsów, tras i adresacji przed uruchomieniem TIA Portal. Trzeci scenariusz to komputer bez internetu, z dostępem do lokalnych instalatorów i obrazów na Ventoy.

Jednostką pracy jest operacja z określonym celem, wejściem, skutkiem i wynikiem. Polecenie Windows jest jednym z możliwych wykonawców. Inwentaryzacja korzysta także z API systemu, a katalog nośnika korzysta z systemu plików. Podstawowy zakres dotyczy aktualnie uruchomionego Windows. Naprawa innej instalacji podłączonej przez USB wymaga osobnego identyfikowania celu i będzie osobnym trybem.

### 2. Mapa funkcjonalna i odbiór modułów

| Moduł docelowy | Zakres i kryterium odbioru |
|---|---|
| Pulpit | Bieżące dane, poziom uprawnień, ostatni wynik, szybka diagnostyka jednym wyborem. Brak danych ma osobny stan. |
| Informacje o komputerze | Wersja i kompilacja OS, CPU, RAM, woluminy. Porównanie dwóch raportów uwidacznia zmianę sprzętu. |
| Ustawienia Windows | Kategorie systemowe i skróty do dostępnych stron. Zmiana pokazuje wartość obecną i żądaną. |
| Diagnostyka | Profil podstawowy i szczegółowy. Wynik rozróżnia problem badanego komponentu i błąd samego pomiaru. |
| Naprawa | SFC i DISM jako oddzielne procedury, wybór lokalnego źródła, wynik i informacja o restarcie. Brak automatycznej kolejnej naprawy. |
| Dyski i partycje | Mapa dysk fizyczny → partycja → wolumin. Wskazanie urządzenia po identyfikatorze i pojemności przed zmianą. |
| Sieć | Interfejsy, DNS, trasy i diagnostyka. Odświeżenie pokazuje stan po zmianie. |
| Procesy i usługi | Lista z filtrem i stanem. Potwierdzenie zatrzymania identyfikuje usługę lub konkretną instancję procesu. |
| Użytkownicy i uprawnienia | Tożsamość bieżąca, grupy lokalne i stan tokenu. Zmiany członkostwa mają rejestr przed/po. |
| Sterowniki | Inwentaryzacja pakietów, dostawców i wersji. Eksport pakietów do wybranego folderu przed zmianą. |
| Bezpieczeństwo | Odczyt stanu zapory, ochrony i szyfrowania tam, gdzie API jest dostępne. Raport odróżnia brak dostępu od wyłączonej ochrony. |
| Instalacja programów | Instalator lokalny z manifestu, architektura, wersja, podpis lub hash, parametry i kod zakończenia. |
| Biblioteki systemowe | Inwentaryzacja .NET i VC++ według architektury. Wskazanie zgodnego redystrybuowalnego instalatora na nośniku. |
| Biblioteka CMD i PowerShell | Wyszukiwanie po celu, nazwie, kategorii i platformie. Widoczne argumenty, uprawnienia, ryzyko, przykładowy wynik. |
| Automatyka przemysłowa | Raport laptopa serwisowego, adresacja NIC, trasy, porty COM, wersje środowisk inżynierskich. Odczyt lokalny także przy odłączonej sieci zakładowej. |
| Kopie zapasowe | Jawny zakres źródła, miejsce docelowe, wolne miejsce, kopia, weryfikacja i test odtworzenia do pustego katalogu. |
| Raporty | Eksport do wskazanego pliku. Docelowo raport techniczny i kopia z anonimizacją przed przekazaniem klientowi. |
| Historia | Czas UTC, identyfikator operacji, wejścia, rezultat i czas trwania. Rozróżnienie anulowania, awarii i niezerowego kodu. |
| Własne polecenia i ulubione | Ulubione wskazują stabilne ID. Własny wpis domyślnie jako tekst. Wykonanie wymaga osobnej oceny i jawnego zatwierdzenia treści. |

### 3. Granice architektury

Domain przechowuje kontrakt operacji i wynik. Application dobiera operację po stabilnym ID, weryfikuje warunki wykonania i wywołuje port wykonawcy. Infrastructure zawiera adapter procesu Windows i repozytorium wyników. Desktop jest punktem składania zależności. Widok WPF wiąże stan i akcje z ViewModel. Zależności kompilacyjne biegną od adapterów do wnętrza. Domain nie odwołuje się do WPF, systemu plików ani procesów. Kod odpowiedzialny za wygląd i okna dialogowe należy do prezentacji.

Repozytorium zawiera src/Domain, src/Application, src/Infrastructure, src/Desktop, tests/Tests, docs oraz .github/workflows. Jeden moduł funkcjonalny może mieć pliki w kilku warstwach. Kolejny adapter otrzymuje interfejs dopiero po określeniu jego rzeczywistej odpowiedzialności. Każda istotna zmiana kontraktu katalogu, formatu raportu lub modelu uprawnień otrzymuje krótką decyzję architektoniczną z konsekwencjami migracji.

### 4. Model wykonania i bezpieczeństwa

Przepływ docelowy obejmuje wybór celu, podgląd parametrów, kontrolę dostępności, potwierdzenie zmian, wykonanie, interpretację wyniku i zapis historii. Uprawnienia i ryzyko są niezależnymi polami. UAC potwierdza podniesienie uprawnień, a dialog produktu potwierdza skutek konkretnej operacji. Po odmowie oba przepływy kończą się przed wykonaniem. W pierwszej wersji operacja wymagająca podniesionych uprawnień jest blokowana przy zwykłym tokenie. W kolejnej wersji osobny podpisany proces uruchamiany na czas jednej operacji ponownie sprawdzi identyfikator, cel i argumenty. Główny interfejs domyślnie pracuje z uprawnieniami użytkownika.

Poziomy ryzyka: odczyt, zmiana odwracalna, zmiana z przerwą w pracy i utrata danych. Dla ostatnich dwóch obowiązuje opis wpływu, urządzenie docelowe i plan odzyskania. Operacje dyskowe wymagają ponownego odczytu identyfikatora po potwierdzeniu. Polecenia systemowe są rozwiązywane przez pełną ścieżkę, z rozdzielnymi argumentami. Własne wpisy i pliki z USB mają odrębne pochodzenie. Katalog użytkownika nie może podmienić definicji wbudowanej. Brak telemetrii w podstawowym profilu. Wyniki mogą zawierać nazwy komputerów, adresy IP i nazwy kont. Technik wybiera miejsce eksportu.

### 5. Dane, awarie i praca offline

Katalog wbudowany podróżuje z aplikacją. Wyniki sesji zapisują się lokalnie w profilu technika. Oddzielny plik dla każdej operacji ogranicza skutki przerwanego zapisu. Docelowo retencja według wieku i rozmiaru, filtrowanie i usunięcie sesji. Odłączenie USB lub brak miejsca powinny pozostawić czytelny błąd i wynik w pamięci. Powtórzenie eksportu nie może uruchomić operacji drugi raz.

Dla katalogu 300–500 pozycji przewidujemy wersjonowaną definicję z ID, tytułem i celem PL/EN, wykonawcą, parametrami typowanymi, dozwolonym zakresem, minimalnym buildem, architekturą, wymaganymi składnikami, ryzykiem, uprawnieniami, skutkiem, sposobem cofnięcia, limitami czasu, źródłem i datą weryfikacji. Wariant polecenia ma osobny wpis, jeśli zmienia cel lub ryzyko. Rozbudowa partiami po 25–40 pozycji. Każda partia przechodzi przegląd argumentów i próbę na maszynach referencyjnych PL i EN. Brak potwierdzenia kompatybilności pozostaje jawny.

### 6. Ventoy i serwis offline

Wybór głównej partycji danych przez operatora uniezależnia katalog od litery dysku. W pierwszym etapie technik może wskazać katalog narzędzi i obejrzeć jego zawartość. Docelowy manifest odwołuje się do ścieżek względnych, np. ISO/Windows, ISO/Diagnostics, Tools/Portable, Installers, Runtimes. Istniejący układ pendrive’a można zmapować. Katalog dopuszcza obrazy ISO/WIM/VHD(X), EXE, MSI i archiwa. Przed uruchomieniem pliku ponownie sprawdzamy ścieżkę pod katalogiem głównym, punkty ponownej analizy i zaufanie do pliku. Obrazy służą do wyboru przy starcie z Ventoy. Aplikacja działa wewnątrz uruchomionego Windows. Partycja EFI i konfiguracja rozruchowa są poza zakresem zmian.

### 7. Interfejs i dostępność

Z przesłanego wzoru przyjmujemy pionową nawigację, cztery kafle sprzętu, niebieski akcent i obszar wyniku. Pulpit zaczyna się od rzeczywistych danych. Menu pierwszego wydania pokazuje dostępne funkcje. W bibliotece kliknięcie wpisu pokazuje treść działania; przycisk wykonania jest oddzielny. Zmiana konfiguracji otwiera dialog z konkretnym skutkiem i bezpiecznym domyślnym wyborem. Wynik ma zaznaczalny tekst o stałej szerokości znaków oraz eksport. Komunikaty aplikacji zmieniają język, oryginalny wynik Windows zachowuje język badanego systemu.

Docelowy odbiór wizualny obejmuje 1366×768 i 1920×1080, DPI 100–200%, oba motywy, długie angielskie i polskie nazwy, Tab/Enter/Escape, czytnik ekranu i tryb wysokiego kontrastu. Kolor uzupełnia tekst ryzyka. Przy małej wysokości zawartość przewija się. Makieta nie zastępuje testu na fizycznym laptopie.

### 8. Platforma i publikacja

Główna linia: C#, WPF, .NET 10, początkowo win-x64. Samodzielna publikacja single-file zawiera runtime. Biblioteki natywne mogą być wypakowywane przy uruchomieniu, więc profil użytkownika musi umożliwiać zapis. Użycie bez sieci dotyczy gotowego wydania. Pierwsze budowanie potrzebuje SDK i pakietów. Każda publikacja single-file jest zależna od systemu i architektury.

Macierz odbioru: Windows 11 x64 i Windows 10 22H2 x64 w dokładnie zapisanych kompilacjach oraz edycjach klienta. Zgodność produktu i cykl wsparcia systemu śledzimy osobno. Windows 7 SP1 nie jest platformą głównego wydania. Jeśli konkretne stanowisko wymusi obsługę, proponujemy osobny mały host WPF dla .NET Framework 4.8, z potwierdzonymi aktualizacjami systemu, lokalnym instalatorem runtime i ograniczonym profilem odczytu. Współdzielimy schemat katalogu i testy kontraktu, nie zakładamy binarnej zgodności adapterów. Decyzję o Legacy poprzedza próba na rzeczywistym obrazie klienta. WinPE i ARM64 wymagają osobnych prób.

### 9. Standard pracy i kryteria wydania

Nullable włączone, jawne granice I/O, CancellationToken przy pracy z procesem, UTC w danych trwałych, tekst użytkownika w obu językach. Nazwy publicznych typów po angielsku. Żadnych haseł, kluczy, raportów klienta ani instalatorów w Git. Przegląd PR obejmuje wpływ na starsze dane, uprawnienia, błędy częściowe i wydajność UI. Dodanie operacji zmienia katalog i test jej polityki. Wydanie produkcyjne wymaga wersji, SHA-256, podpisu Authenticode i prób offline z odłączonym internetem.

Testy jednostkowe obejmują odmowę wykonania i nieznane ID. Integracyjne obejmują zapis/odczyt historii i rzeczywisty proces odczytowy Windows. Dalsze bramki: anulowanie, brak uprawnień, odłączenie USB, pełny dysk, dwie instancje, błędna wersja manifestu i nietypowe kodowanie. Zmiany systemowe testujemy na VM z migawką. Budżety docelowe do pomiaru na sprzęcie referencyjnym: pulpit interaktywny w 3 s po rozgrzaniu, filtrowanie 500 pozycji poniżej 100 ms, ograniczona pamięć wyjścia procesu. Mierzymy osobno pierwszy start z USB.

### 10. Harmonogram orientacyjny dla jednej osoby

| Etap | Czas | Wynik do odbioru |
|---|---|---|
| 1. Pionowy przekrój | 1–2 tyg. | Pulpit, odczyt, kontrolowana zmiana, historia, eksport, motywy, języki, publikacja x64. |
| 2. Diagnostyka stanowiska | 2–3 tyg. | Dyski, sieć, procesy, sterowniki, raport lokalnych NIC i COM; pierwsze 50 sprawdzonych wpisów. |
| 3. Procedury serwisowe | 3–4 tyg. | Broker UAC, konfiguracja, naprawy, kopie i próby odtworzenia. |
| 4. Pendrive i oprogramowanie | 2–3 tyg. | Manifest, podpisy, instalatory offline, biblioteki i odłączenie nośnika podczas pracy. |
| 5. Biblioteka ekspercka | 4–8 tyg. | 300–500 zweryfikowanych wpisów, ulubione, własne wpisy i wyszukiwanie parametrów. |
| 6. Pilotaż | 2–3 tyg. | Macierz Windows/DPI, próby u technika, podpisane wydanie, procedura aktualizacji offline. |

Szacunki zakładają dostęp do maszyn testowych. Producent aplikacji musi osobno ustalić prawo redystrybucji cudzych instalatorów i narzędzi przed dołączeniem ich do dystrybucji. Pierwszy pomiar wersji roboczej pozwoli skorygować harmonogram.

### Dokumentacja producentów

- Microsoft, systemy obsługiwane przez .NET 10: https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md
- Microsoft, publikacja single-file: https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview
- Microsoft, wymagania .NET Framework: https://learn.microsoft.com/en-us/dotnet/framework/get-started/system-requirements
- Ventoy, układ partycji danych i rozruchu: https://www.ventoy.net/en/doc_disk_layout.html
