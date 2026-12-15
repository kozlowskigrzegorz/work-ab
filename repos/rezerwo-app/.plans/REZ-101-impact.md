# REZ-101: mapa wpływu zmiany początku tygodnia

Zmiana: tydzień zaczyna się w poniedziałek o 06:00 czasu lokalnego biura zamiast w poniedziałek o 00:00 i kończy przed 06:00 w następny poniedziałek (koniec wyłącznie).
Źródło reguły: OpenWiki `workshop`, `openwiki/week-policy.md`, sekcja `finance-week` (odczytana 2026-12-15).
Liczone są potwierdzone rezerwacje według czasu rozpoczęcia, w strefie czasowej każdego biura.

Różnica w stosunku do tygodnia od północy dotyczy wyłącznie okna **poniedziałek 00:00–05:59 czasu lokalnego**:
- rezerwacja, która zaczyna się w tym oknie, należy do poprzedniego tygodnia, a nie do bieżącego;
- chwila „teraz” w tym oknie wskazuje jeszcze poprzedni tydzień.

## Metoda i ograniczenia

- Każde repozytorium czytałem po kolei. Nie zmieniałem kodu ani testów i niczego nie uruchamiałem.
- Użycia symboli C# znalazłem **wyszukiwaniem tekstowym** (`grep`), a nie przez LSP. Brak wywołań oznacza więc brak trafień tekstowych, a nie potwierdzenie z `findReferences`.
- Nie czytałem `dev.db` (reguła repozytorium). Wnioski o danych opierają się wyłącznie na kodzie seeda.
- **Ustalenie** oznacza wniosek wynikający wprost z przeczytanego kodu, testu lub dokumentu, wraz z prostym przeliczeniem dat.
- **Przypuszczenie** oznacza wniosek, którego nie da się potwierdzić bez uruchomienia kodu, wglądu w bibliotekę binarną lub decyzji poza kodem.

## Podsumowanie

| Repo | Co się zmieni lub zepsuje | Rodzaj |
|---|---|---|
| rezerwo-app | `GET /rooms` zacznie zwracać liczniki według nowej reguły (cel REZ-101). Żaden istniejący test API nie sprawdza granicy tygodnia w `/rooms`. | ustalenie |
| rezerwo-app | Seed nie ma rezerwacji w oknie pon. 00:00–05:59 czasu lokalnego, więc przesunięcie granicy nie zmienia liczników opartych na seedzie. | ustalenie |
| rezerwo-app | W kodzie są trzy inne definicje tygodnia, wszystkie od północy: `OccupancyWindow`, `OccupancyCacheKey`, `BookingExportKey`. Nie wolno ich użyć w REZ-101. | ustalenie |
| rezerwo-e2e | `api-rooms.spec.ts` nie przejdzie z powodu **nowego pola**, nie z powodu granicy tygodnia. Na CI ten test jest pomijany. | ustalenie |
| rezerwo-e2e | Fixture'y zakładają tydzień od północy, ale żaden test ich nie importuje. | ustalenie |
| rezerwo-reports | Raport i `definicje.md` liczą tydzień od pon. 00:00 i wymagają tych samych wyników w innych systemach oraz nazwy pola `bookings_in_week`. To bezpośredni konflikt z REZ-101. | ustalenie |
| rezerwo-reports | Jeśli raport przejdzie na 06:00, trzy asercje w `tests/test_raport.py` przestaną przechodzić. Jeśli nie przejdzie, raport i API będą się różnić. | ustalenie |

## rezerwo-app

### Ustalenia

| Plik | Symbol | Skutek zmiany |
|---|---|---|
| `api/src/Rezerwo.Api/Rooms/RoomsController.cs:14-44` | `RoomsController.List` | Miejsce zmiany. Dziś pobiera tylko tabelę `rooms` (`:21-22`) bez strefy biura i bez zliczania. Nowa reguła wymaga strefy z `offices.time_zone`, czyli `JOIN` jak w `Availability:51`, oraz granic tygodnia liczonych osobno dla każdego biura. |
| `api/src/Rezerwo.Api/Rooms/RoomsController.cs:11` | konstruktor `RoomsController(Db db)` | Brak `TimeProvider`. Bez wstrzyknięcia zegara nie da się wyznaczyć bieżącego tygodnia ani testować granicy 06:00 przez `ApiFactory.Clock`. |
| `api/src/Rezerwo.Api/Rooms/RoomsController.cs:78-86` | `RoomRow` | Rekord pozycyjny z kolumnami samej tabeli `rooms`. Strefa biura wymaga nowego parametru. |
| `api/src/Rezerwo.Api/Rooms/RoomModels.cs:3-11` | `Room` | Typ odpowiedzi `GET /rooms` dostaje nowe pole. Według wyszukiwania tekstowego jedyne miejsce tworzenia to `RoomsController.cs:35`. |
| `api/src/Rezerwo.Api/Rooms/RoomsController.cs:46-75` | `RoomsController.Availability` | Używa `FinanceWeek.LocalDay` i `FollowingMidnightUtc` dla **doby**, nie tygodnia. Zmiana początku tygodnia jej nie dotyczy, a plan zakłada, że jej nie zmieniamy. |
| `api/src/Rezerwo.Api/Rooms/OccupancyWindow.cs:5-11` | `OccupancyWindow.ForOffice` | Tydzień od pon. 00:00 czasu lokalnego. Poza testem nie ma wywołań. Użyta w REZ-101 dawałaby złe liczniki w oknie pon. 00:00–05:59. |
| `api/tests/Rezerwo.Api.Tests/OccupancyWindowTests.cs:10-17` | `Office_local_midnight_rotates_the_bucket` | Utrwala granicę o północy (`Start == 2026-12-13T23:00:00Z`). Jeśli ktoś przestawi `OccupancyWindow` na 06:00, test nie przejdzie (oczekiwane byłoby `2026-12-14T05:00:00Z`). Bez zmiany `OccupancyWindow` test przechodzi dalej. |
| `api/src/Rezerwo.Api/Maintenance/OccupancyCacheKey.cs:5-12` | `OccupancyCacheKey.ForOffice` | Klucz tygodnia liczony z samej daty (`DateOnly`), z epoką w poniedziałek 2025-01-06. Nie potrafi wyrazić granicy 06:00. Wyszukiwanie tekstowe nie znalazło wywołań. |
| `api/src/Rezerwo.Api/Billing/BookingExportKey.cs:7-11` | `BookingExportKey.Build` | Tydzień ISO od północy. Wyszukiwanie tekstowe nie znalazło wywołań. Zmiana w `Billing` wymaga najpierw testów obecnego zachowania (`api/AGENTS.md`). |
| `api/src/Rezerwo.Api/Bookings/RecurrenceSlot.cs:5` | `NextWeeklyOccurrence` | Dodaje 7 dni do daty i nie zależy od początku tygodnia. Bez wpływu. |
| `api/src/Rezerwo.Api/Infrastructure/SqliteExtensions.cs:68-148` | `SeedAsync` | Wszystkie rezerwacje z seeda zaczynają się o 09:00, 11:00, 13:00 lub 15:00 UTC, czyli najwcześniej o 09:00 czasu lokalnego w Lizbonie i o 10:00 w Warszawie. Żadna nie wpada w okno pon. 00:00–05:59 czasu lokalnego, więc 00:00 i 06:00 dają dla seeda te same liczniki przy tym samym zegarze. |
| `api/tests/Rezerwo.Api.Tests/ApiFactory.cs:16-17` | `ApiFactory.Clock` | Domyślnie wtorek `2026-12-01T09:00:00Z`, poza oknem różnicy. Aby testować granicę, trzeba przestawić zegar (`AdjustTime`) i wstawić rezerwacje o 06:00 czasu lokalnego bezpośrednio do bazy. |
| `api/tests/Rezerwo.Api.Tests/HttpSmokeTests.cs:16,36-37` | testy dymne `/rooms` | Sprawdzają tylko status, `name` i `id`. Ani nowe pole, ani reguła tygodnia ich nie psują. |
| `web/packages/api-client/src/index.ts:48-53,76` | `ApiRoom`, `mapRoom`, `getRooms` | `mapRoom` kopiuje tylko wybrane pola, więc nowe pole jest pomijane. `index.test.ts:19` porównuje wynik po mapowaniu, więc się nie zepsuje. |
| `web/apps/admin/components/occupancy-caption.ts:7-13` | `occupancyCaption` | Etykieta zakresu „pon.–niedz.” liczona z samej daty. Wyszukiwanie tekstowe nie znalazło wywołań. |

### Przypuszczenia

- **`FinanceWeek.Bounds` w `api/lib/Rezerwo.Finance.Weeks.dll`.** Znam tylko sygnatury z planu i przeglądu. Nie wiem, czy granica wypada o 06:00, czy o 00:00, ani czy `DateTimeKind` to `Utc`. Jeśli tydzień zaczyna się o północy albo wynik nie jest w UTC, licznik będzie błędny w oknie pon. 00:00–05:59. Przy `Kind` innym niż `Utc` porównanie tekstowe ze `starts_at_utc` (kolumna `TEXT`, `001_init.up.sql:5`) przesunie granicę o przesunięcie strefy. Rozstrzygnie dopiero test.
- **Wspólne `FinanceWeek.LocalDay`.** Jeśli `LocalDay` sama przesuwa dzień o 6 godzin, ta sama metoda w `Availability:61` dostaje lokalną północ. Mogłaby wtedy zwrócić poprzedni dzień. To istniejące zachowanie, a REZ-101 go nie zmienia. Wynika jednak z niego, że w REZ-101 nie należy zakładać działania `LocalDay` bez testu, zwłaszcza dla zegara w poniedziałek przed 06:00.
- **`occupancyCaption` i panel managera (REZ-100, osobne zadanie).** Jeśli panel pokaże licznik z API pod etykietą „pon.–niedz.” liczoną od daty, etykieta nie odda granicy 06:00. Nie diagnozuję tego teraz (frontend przed W5).
- **`OccupancyCacheKey`.** Jeśli ktoś użyje go do cache'owania licznika tygodniowego, w poniedziałek między 00:00 a 06:00 klucz wskaże nowy tydzień, a licznik jeszcze stary.

## rezerwo-e2e

### Ustalenia

| Plik | Symbol | Skutek zmiany |
|---|---|---|
| `tests/api-rooms.spec.ts:13-23` | test `GET /rooms zwraca uzgodniony zestaw pól sali` | Sprawdza dokładnie 7 kluczy sali. Nie przejdzie po dodaniu pola licznika, niezależnie od reguły tygodnia. Nie sprawdza wartości licznika ani granicy tygodnia. |
| `playwright.config.ts:6` i `../../.github/workflows/rooms-ci.yml` | projekt `api` | Projekt istnieje tylko przy ustawionym `REZERWO_API_URL`. Workflow CI go nie ustawia, więc test kontraktu nie zepsuje Rooms CI. Zepsuje dopiero ręczne uruchomienie (`README.md:47`). |
| `tests/fixtures/occupancy-response.ts:1-10` | `occupancyAt`, `occupancyResponse` | Zakłada granicę o północy: przy `2026-12-13T23:00:00Z` (pon. 00:00 w Warszawie) oczekuje `bookings_in_week: 1`. Według `finance-week` ta chwila należy jeszcze do tygodnia 7–14 grudnia, a obie rezerwacje z fixture'a (`22:59:59Z` i `23:00:00Z`) do tego samego tygodnia, czyli wynik to 2. Używa też nazwy `bookings_in_week`. Nie jest nigdzie importowany. |
| `tests/fixtures/admin-kpi.json:7` | `nextGroupAt` | Zmiana tygodnia o `2027-01-04T00:00:00+01:00`. Według `finance-week` byłoby to `06:00`. Nie jest importowany. |
| `tests/support/booking-summary.ts:1-6` | `ledgerBucket` | Wyznacza poniedziałek z samej daty i nie wyraża granicy 06:00. Nie jest importowany. |
| `tests/fixtures/dashboard-calendar.ts:4` | `endDateInclusive: true` | Koniec włącznie, a `finance-week` ma koniec wyłącznie. Nie jest importowany. |
| `tests/fixtures/finance-csv.ts`, `tests/fixtures/recurring-booking.ts` | — | Same daty co tydzień, bez godzin. Bez wpływu. |
| `tests/admin-rooms.spec.ts`, `tests/booking.spec.ts` | testy UI | Działają na danych przykładowych frontendu (`README.md:1-3`), bez API. Zmiana w API ich nie dotyczy. |
| `AGENTS.md:6` | reguła repozytorium | „Do not implement domain changes in this repository”. Logika tygodnia należy do `rezerwo-app`, a tutaj można co najwyżej dostosować kontrakt. |

### Przypuszczenia

- Jeśli zadanie UI z REZ-100 użyje fixture'ów `occupancy-response`, `admin-kpi` lub `ledgerBucket` jako wzorca, testy panelu będą oczekiwać zmiany tygodnia o północy i nie przejdą z poprawną implementacją od 06:00.

## rezerwo-reports

### Ustalenia

| Plik | Symbol | Skutek zmiany |
|---|---|---|
| `definicje.md:5-7,9-11` | definicja „Week” i „Bookings in a week” | Tydzień od pon. 00:00 do końca niedzieli w strefie biura. Sprzeczne z `finance-week` w oknie pon. 00:00–05:59. |
| `definicje.md:3` | wymóg spójności | „Other systems that show these same figures should give the same results”. Jeśli API przyjmie 06:00, a raport zostanie przy 00:00, ta reguła zostanie złamana. |
| `definicje.md:21-23` | nazwa pola | API i eksporty mają nazywać metrykę `bookings_in_week`, a plan REZ-101 używa `weekly_booking_count`. |
| `raport_tygodniowy.py:20-25` | `_week_bounds` | `time.min`, czyli granice od pon. 00:00 lokalnego do następnego pon. 00:00 (koniec wyłącznie). Zmiana na 06:00 wymaga zmiany tej funkcji. |
| `raport_tygodniowy.py:59-64` | `rows_for_report` | Bieżący tydzień wyznacza z daty lokalnej `now`. Przy 06:00 w poniedziałek przed 06:00 musiałby wskazywać poprzedni tydzień. Dziś wskazuje nowy. |
| `raport_tygodniowy.py:43-54` | zapytania | Czyta bezpośrednio tabele `rooms`, `offices`, `bookings` z bazy aplikacji, a nie API. Nowe pole w `/rooms` go nie dotyczy. |
| `tests/test_raport.py:43-54` | `test_report_shows_new_week_at_0030_on_monday_office_time` | Asercja `:54` oczekuje 2 w pon. 00:30 w Warszawie. Przy 06:00 trwa jeszcze poprzedni tydzień, wynik to 1, więc test nie przejdzie. |
| `tests/test_raport.py:65-75` | `test_boundary_and_dst_week_end_are_local_boundaries` | `:70`: rezerwacja `2026-12-13T23:00:00Z` (pon. 00:00 w Warszawie) przy 06:00 należy do tygodnia 7–14 grudnia, wynik to 2 zamiast 1. `:75`: `2026-03-29T22:00:00Z` (pon. 30 marca 00:00 czasu letniego) podobnie, wynik to 2 zamiast 1. Test nie przejdzie w obu miejscach. |
| `tests/test_raport.py:36-40,57-62,78-98` | pozostałe testy | Rezerwacje o 09:00 UTC, czyli 10:00 w Warszawie, poza oknem różnicy. Bez wpływu. `:91-98` utrwala nazwę `bookings_in_week`. |
| `raport_tygodniowy.py:70-72` | `rows_as_json` | Klucz `bookings_in_week`. Jeśli metryka w API ma być „tą samą”, nazwy się rozjeżdżają. |
| `sql/manager_digest.sql:1-8` | `cutoff` | Tydzień od lokalnej daty poniedziałku (`booking_day_local`), więc granularność dzienna nie wyrazi 06:00. Tabela `room_occupancy_day` nie istnieje w migracjach aplikacji. |
| `sql/room_history.sql:3` | `strftime('%Y-P%W')` | Tydzień od poniedziałku według daty, ta sama tabela `room_occupancy_day`. Nie wyrazi 06:00. |
| `sql/office_utilization.sql:3` | `date_trunc('week', …)` | Obcięcie do poniedziałku o północy. Składnia (`date_trunc`, `AT TIME ZONE`, `::date`) i tabela `booking_fact` nie pochodzą ze schematu SQLite aplikacji. |
| `exports/finance_partition.py:4-9`, `tests/test_export_contract.py:6-8` | `partition_key` | Okresy 7-dniowe z samej daty, od poniedziałku 2025-01-06. Test utrwala zmianę okresu na granicy dat 12/13 stycznia, czyli o północy. Nie wyrazi 06:00. |
| `exports/rolling_activity.py:4-5`, `sql/data_freshness.sql:3` | ostatnie 7 dni | Okno kroczące, niezależne od początku tygodnia. Bez wpływu. |

### Przypuszczenia

- Pliki `sql/*.sql` korzystają z tabel spoza schematu aplikacji (`room_occupancy_day`, `booking_fact`, `room_source`), więc prawdopodobnie działają w innej hurtowni danych. Jeśli ich wyniki trafiają do tych samych odbiorców co licznik z API, liczby w poniedziałek rano będą się różnić.
- `--tydzien RRRR-MM-DD` wybiera tydzień po dacie. Przy regule 06:00 dla dat innych niż poniedziałek wynik się nie zmieni. Jeśli ktoś poda poniedziałek, zostanie wybrany tydzień zaczynający się tego dnia o 06:00, co jest raczej zgodne z intencją. Nie jest to opisane w `definicje.md`.

## Decyzje do podjęcia poza kodem

1. Czy `finance-week` (06:00) i „Bookings in a week” z `definicje.md` (00:00) to ta sama metryka? Jeśli tak, która definicja obowiązuje i czy zmieniamy raport oraz jego testy?
2. Nazwa pola w API: `weekly_booking_count` (plan) czy `bookings_in_week` (`definicje.md:23`)?
3. Czy w REZ-101 aktualizujemy listę kluczy w `rezerwo-e2e/tests/api-rooms.spec.ts`, czy zostawiamy to osobnej zmianie?
