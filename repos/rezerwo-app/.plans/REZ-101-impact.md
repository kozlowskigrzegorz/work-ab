# REZ-101: mapa wpływu zmiany początku tygodnia

Zmiana: tydzień biura zaczyna się w poniedziałek o 06:00 czasu lokalnego (zamiast o 00:00) i kończy przed 06:00 w następny poniedziałek (koniec wyłącznie). Liczone są potwierdzone rezerwacje według czasu rozpoczęcia, w strefie czasowej każdego biura.
Źródło reguły: OpenWiki `workshop`, `openwiki/week-policy.md`, sekcja `finance-week` (odczytana 2026-12-15, zgodna z `.plans/REZ-101.md`).

Różnica względem tygodnia od północy dotyczy tylko okna **poniedziałek 00:00–05:59 czasu lokalnego**:
- rezerwacja rozpoczęta w tym oknie należy do poprzedniego tygodnia;
- chwila „teraz” w tym oknie wskazuje jeszcze poprzedni tydzień.

## Metoda i ograniczenia

- Każde repozytorium przeanalizował osobny subagent (model Haiku, tylko odczyt). Wyniki scaliłem. Kluczowe obliczenia dat dla `rezerwo-reports/tests/test_raport.py` i kryteriów akceptacji REZ-101 sprawdziłem ręcznie.
- Kod nie został zmieniony. Nie uruchamiano testów. Wyniki testów są **wyliczone ręcznie** z kodu i znaczników czasu.
- Użycia symboli C# szukano **tekstowo** (grep), nie przez LSP `findReferences`. W `rezerwo-app` jedno wyszukiwanie wywołań zablokowała automatyczna kontrola uprawnień. Nie powtarzałem go, więc brak wywołań `BookingExportKey` i `OccupancyCacheKey` jest niepotwierdzony (patrz przypuszczenia).
- Nie czytano `.env`, `*.db` ani `backup/`. Wnioski o danych pochodzą z kodu seeda.
- **Ustalenie**: wynika wprost z przeczytanego kodu, testu lub dokumentu, łącznie z prostym przeliczeniem dat.
- **Przypuszczenie**: wymaga uruchomienia kodu, wglądu w bibliotekę binarną, pełnego wyszukania użyć albo decyzji biznesowej.

## Podsumowanie

- **rezerwo-app**: zmiana dotyczy tylko `RoomsController.List` i `Room`. Żaden istniejący test API się nie zepsuje. Seed nie ma rezerwacji w oknie pon. 00:00–05:59. W kodzie są trzy inne definicje tygodnia od północy (`OccupancyWindow`, `OccupancyCacheKey`, `BookingExportKey`), których nie wolno użyć. Przykłady granic w kryteriach akceptacji w większości nie odróżniają reguły 06:00 od 00:00.
- **rezerwo-e2e**: `api-rooms.spec.ts` nie przejdzie z powodu **nowego pola**, nie z powodu granicy tygodnia. Na CI ten test nie jest uruchamiany. Fixture'y zakładają tydzień od północy, ale żaden test ich nie importuje.
- **rezerwo-reports**: bezpośredni konflikt. `definicje.md` i raport liczą tydzień od 00:00, wymagają tych samych wyników w innych systemach i nazwy `bookings_in_week`. Przejście raportu na 06:00 psuje 3 asercje w `tests/test_raport.py`. Pozostanie przy 00:00 oznacza rozjazd raportu i API w poniedziałek rano.

## rezerwo-app

### Ustalenia

| Plik | Symbol | Skutek zmiany |
|---|---|---|
| `api/src/Rezerwo.Api/Rooms/RoomsController.cs:14-44` | `RoomsController.List` | Miejsce zmiany. Dziś czyta tylko tabelę `rooms`, bez strefy biura i bez zliczania. Potrzebne są `JOIN offices` (`time_zone`) i granice tygodnia osobno dla każdego biura. |
| `api/src/Rezerwo.Api/Rooms/RoomsController.cs:11` | konstruktor `RoomsController(Db db)` | Brak `TimeProvider`. Bez niego nie da się wyznaczyć bieżącego tygodnia ani testować granicy przez `ApiFactory.Clock`. |
| `api/src/Rezerwo.Api/Rooms/RoomModels.cs:3-11` | `Room` | Nowy klucz JSON w `GET /rooms`. Tworzony tylko w `RoomsController.cs:35` (wyszukiwanie tekstowe). |
| `api/src/Rezerwo.Api/Rooms/RoomsController.cs:46-75` | `RoomsController.Availability` | Używa `FinanceWeek.LocalDay` (`:61`) i `FollowingMidnightUtc` (`:62`) dla **doby**, nie tygodnia. REZ-101 jej nie zmienia. |
| `api/src/Rezerwo.Api/Rooms/OccupancyWindow.cs:5-11` | `OccupancyWindow.ForOffice` | Tydzień od pon. 00:00 lokalnie. Poza testem brak wywołań. Użyta w REZ-101 dawałaby zły licznik w oknie pon. 00:00–05:59. |
| `api/tests/Rezerwo.Api.Tests/OccupancyWindowTests.cs:9-17` | `Office_local_midnight_rotates_the_bucket` | Utrwala granicę o północy (`Start == 2026-12-13T23:00:00Z`). Przechodzi, dopóki `OccupancyWindow` zostaje bez zmian. Przestawienie tej klasy na 06:00 zepsuje test. |
| `api/src/Rezerwo.Api/Maintenance/OccupancyCacheKey.cs:5-12` | `OccupancyCacheKey.ForOffice` | Klucz tygodnia z `DateOnly` (epoka: pon. 2025-01-06). Nie wyrazi 06:00. Wyszukiwanie tekstowe nie znalazło wywołań. |
| `api/src/Rezerwo.Api/Billing/BookingExportKey.cs:7-11` | `BookingExportKey.Build` | Tydzień ISO od północy. Wyszukiwanie tekstowe nie znalazło wywołań. Bez wpływu, jeśli zostanie nietknięty. |
| `api/src/Rezerwo.Api/Bookings/RecurrenceSlot.cs:5` | `NextWeeklyOccurrence` | `AddDays(7)` na dacie, niezależne od początku tygodnia. Bez wpływu. |
| `api/src/Rezerwo.Api/Infrastructure/SqliteExtensions.cs:8-149` | `SeedAsync` | Wszystkie rezerwacje z seeda dotyczą sal warszawskich (1–6) i zaczynają się między 09:00 a 15:00 UTC, czyli 10:00–16:00 w Warszawie. Lizbona nie ma rezerwacji. Żadna nie wpada w okno pon. 00:00–05:59, więc 00:00 i 06:00 dają dla seeda te same liczniki. |
| `api/tests/Rezerwo.Api.Tests/ApiFactory.cs:16-18,26-27` | `ApiFactory.Clock` | Domyślnie wtorek `2026-12-01T09:00:00Z`, poza oknem różnicy. Test granicy wymaga `AdjustTime` i wstawienia rezerwacji bezpośrednio do bazy. |
| `api/tests/Rezerwo.Api.Tests/HttpSmokeTests.cs:11-43` | testy dymne `/rooms` | Sprawdzają tylko status 200. Nowe pole ani reguła tygodnia ich nie psują. |
| `web/packages/api-client/src/index.ts:1,48,51-53,76` | `Room`, `ApiRoom`, `mapRoom`, `getRooms` | `mapRoom` kopiuje wybrane pola, więc nowy klucz jest pomijany. Nic się nie psuje, ale frontend nie zobaczy licznika bez rozszerzenia typu (UI poza zakresem). |
| `web/packages/api-client/src/index.test.ts:9-25` | test mapowania sal | `toEqual` na zmapowanym obiekcie. Bez wpływu, dopóki `mapRoom` się nie zmieni. |
| `.plans/REZ-101.md` („Kryteria akceptacji”) | przykłady granic | Warszawa `2026-11-23T05:00:00Z` (w) i `2026-11-30T05:00:00Z` (poza) oraz Lizbona `2026-11-23T06:00:00Z` (w) i `2026-11-30T06:00:00Z` (poza) dają **ten sam wynik przy regule 00:00 i 06:00**. Implementacja od północy przejdzie te asercje. Regułę odróżnia tylko przypadek `2026-11-23T05:30:00Z` w sali lizbońskiej (pon. 05:30 lokalnie: poza przy 06:00, w przy 00:00). Warto dodać np. Warszawę `2026-11-23T03:00:00Z` (poza przy 06:00) i `2026-11-30T04:00:00Z` (w przy 06:00). |

### Przypuszczenia

- **`FinanceWeek.Bounds` (`api/lib/Rezerwo.Finance.Weeks.dll`).** Znane są tylko sygnatury. Nie wiadomo, czy granica wypada o 06:00 i czy `DateTimeKind` to `Utc`. Przy innym `Kind` porównanie z tekstową kolumną `starts_at_utc` przesunie granicę o przesunięcie strefy. Rozstrzygnie test.
- **`FinanceWeek.LocalDay`.** Jeśli sama przesuwa dzień o 6 godzin, zmienia się też wynik `Availability:61` dla poniedziałku przed 06:00. To istniejące zachowanie, którego REZ-101 nie dotyka, ale nie należy na nim polegać bez testu.
- **Wywołania `BookingExportKey.Build` i `OccupancyCacheKey.ForOffice`.** Wyszukiwanie tekstowe nie znalazło żadnych, ale pełne sprawdzenie zostało zablokowane. Do potwierdzenia przez LSP `findReferences`.
- **`OccupancyCacheKey` jako cache licznika.** Gdyby ktoś go użył, w poniedziałek 00:00–06:00 klucz wskaże nowy tydzień, a licznik jeszcze stary.
- **Brak przypadku DST w testach.** Daty z listopada i grudnia nie obejmują zmiany czasu (uwaga z `.plans/REZ-101-review.md`). Zachowanie `Bounds` przy zmianie czasu jest niesprawdzone.
- **Inne miejsca w `web/`** (np. etykiety tygodnia w panelu admina) nie zostały sprawdzone w tym przebiegu.

## rezerwo-e2e

### Ustalenia

| Plik | Symbol | Skutek zmiany |
|---|---|---|
| `tests/api-rooms.spec.ts:14-22` | test `GET /rooms zwraca uzgodniony zestaw pól sali` | Sprawdza dokładną listę 7 kluczy sali. Nie przejdzie po dodaniu `weekly_booking_count`, niezależnie od reguły tygodnia. Nie sprawdza wartości licznika. |
| `playwright.config.ts:23-25` | projekt `api` | Rejestrowany tylko przy ustawionym `REZERWO_API_URL`. |
| `../../.github/workflows/rooms-ci.yml:48` | krok `npm test` w e2e | Uruchamiany bez `REZERWO_API_URL`, więc test kontraktu nie zepsuje CI. Zepsuje dopiero uruchomienie ręczne z API. |
| `tests/fixtures/occupancy-response.ts:1-10` | `occupancyAt`, `occupancyResponse` | Zakłada północ: przy `2026-12-13T23:00:00Z` (pon. 00:00 w Warszawie) oczekuje `bookings_in_week: 1`. Przy 06:00 obie rezerwacje (`22:59:59Z`, `23:00:00Z`) należą do tygodnia 7–14 grudnia, więc wynik to 2. Inna nazwa pola. Nieimportowany. |
| `tests/support/booking-summary.ts:1-5` | `ledgerBucket` | Poniedziałek wyznaczany z samej daty, nie wyrazi 06:00. Nieimportowany. |
| `tests/fixtures/admin-kpi.json:4-7` | `nextGroupAt` | `2027-01-04T00:00:00+01:00`, czyli północ. Przy `finance-week` byłoby 06:00. Nieużywany. |
| `tests/fixtures/dashboard-calendar.ts:1-5` | `endDateInclusive: true` | Koniec włącznie, a `finance-week` ma koniec wyłącznie. Nieimportowany. |
| `tests/fixtures/finance-csv.ts:1-12` | `financeCsv` | Wiersze z samą datą, więc nie wyrażą podziału o 06:00. Eksporty są poza zakresem. Nieimportowany. |
| `tests/fixtures/recurring-booking.ts:1-5` | `weeklySeries` | Środy, daleko od granicy. Bez wpływu. |
| `tests/admin-rooms.spec.ts:3-29` | `pokazuje sale biura i przełącza miasta` | Sprawdza 4 nagłówki tabeli. Nowa kolumna w UI by go zepsuła, ale UI jest poza zakresem REZ-101. Działa na danych przykładowych, bez API. |
| `tests/booking.spec.ts:3-25` | testy rezerwacji | Brak asercji dat i tygodni. Bez wpływu. |
| `AGENTS.md:6` | reguła repozytorium | Logiki domenowej nie implementuje się tutaj. Najwyżej dostosowanie kontraktu. |

Żaden spec nie importuje plików z `tests/fixtures/` ani `tests/support/`.

### Przypuszczenia

- Aplikacje booking i admin w testach e2e nie wołają `GET /rooms` (na podstawie `README.md:3`, kodu frontendu nie sprawdzano w tym repo).
- `rooms-ci.yml` w katalogu nadrzędnym to jedyny pipeline dla tego repo. Nie jest wersjonowany razem z nim.
- Jeśli zadanie UI (REZ-100) użyje fixture'ów `occupancy-response`, `admin-kpi` lub `ledgerBucket` jako wzorca, testy będą oczekiwać zmiany tygodnia o północy.
- Grupy `P52`/`P53`/`P01` w `admin-kpi.json` wyglądają na tygodnie ISO, a nie finansowe. Nie jest to udokumentowane.

## rezerwo-reports

### Ustalenia

| Plik | Symbol | Skutek zmiany |
|---|---|---|
| `definicje.md:7,11` | definicje „Week” i „Bookings in a week” | Tydzień od pon. 00:00 lokalnie. Sprzeczne z `finance-week`. |
| `definicje.md:3` | wymóg spójności | Inne systemy pokazujące te same liczby mają dawać te same wyniki. Zmiana tylko w API łamie ten wymóg w oknie pon. 00:00–05:59. |
| `definicje.md:23` | nazwa metryki | Wymaga `bookings_in_week` w API i eksportach. Plan REZ-101 używa `weekly_booking_count`. |
| `raport_tygodniowy.py:20-25` | `_week_bounds` | Granice o `time.min` (00:00). Przejście na 06:00 wymaga zmiany tej funkcji. |
| `raport_tygodniowy.py:63` | `rows_for_report` | Bieżący tydzień z `now.astimezone(zone).date()`. W pon. przed 06:00 wskazuje nowy tydzień, a przy `finance-week` powinien wskazywać poprzedni. |
| `raport_tygodniowy.py:72` | `rows_as_json` | Klucz `bookings_in_week`, ten sam konflikt nazw. |
| `raport_tygodniowy.py:87-93` | `--tydzien` | „Dowolny dzień tygodnia”. Przy 06:00 podanie poniedziałku jest niejednoznaczne. |
| `tests/test_raport.py:54` | `test_report_shows_new_week_at_0030_on_monday_office_time` | `now = 2026-12-13T23:30Z` (pon. 00:30 w Warszawie). Oczekuje 2. Przy 06:00 trwa tydzień 7–14 grudnia, w którym jest tylko rezerwacja z 11 grudnia, więc wynik to 1. **Test nie przejdzie.** |
| `tests/test_raport.py:70` | `test_boundary_and_dst_week_end_are_local_boundaries` | Rezerwacje `2026-12-13T22:59:59Z` i `23:00:00Z`. Przy 06:00 obie są w tygodniu 7 grudnia, więc wynik to 2 zamiast 1. **Test nie przejdzie.** |
| `tests/test_raport.py:75` | ten sam test, część z DST | Tydzień 23 marca 2026. Koniec przy 06:00 to 30 marca 06:00 CEST (`04:00Z`), więc obie rezerwacje (`21:59:59Z`, `22:00:00Z`) są w środku. Wynik to 2 zamiast 1. **Test nie przejdzie.** |
| `tests/test_raport.py:36-40,57-62,78-98` | pozostałe testy | Rezerwacje o 09:00 UTC, poza oknem różnicy. Przechodzą. `:91-98` utrwala nazwę `bookings_in_week`. |
| `tests/test_export_contract.py:6-8`, `exports/finance_partition.py:4-9` | `partition_key` | Okresy 7-dniowe z samej daty (od 2025-01-06). Test przechodzi przy każdej regule, ale funkcja nie wyrazi 06:00. |
| `sql/manager_digest.sql:2-7` | `cutoff`, zliczanie | Poniedziałek z daty (`strftime('%w')`), dzienna granularność `booking_day_local`. Nie wyrazi 06:00. |
| `sql/room_history.sql:3` | `strftime('%Y-P%W', …)` | Tydzień od poniedziałku według daty. Nie wyrazi 06:00. |
| `sql/office_utilization.sql:3` | `date_trunc('week', … AT TIME ZONE …)` | Składnia PostgreSQL, obcięcie do pon. 00:00. Tabela `booking_fact` spoza schematu aplikacji. |
| `sql/data_freshness.sql:3`, `exports/rolling_activity.py:4-5` | ostatnie 7 dni | Okno kroczące, niezależne od początku tygodnia. Bez wpływu. |
| `AGENTS.md:3` vs `../rezerwo-app/api/db/migrations/001_init.up.sql`, `002_billing.up.sql` | schemat | Raporty mają korzystać tylko ze schematu SQLite aplikacji, a `room_occupancy_day`, `room_source` i `booking_fact` nie występują w migracjach. Tylko `raport_tygodniowy.py` czyta rzeczywisty schemat. |

### Przypuszczenia

- Pliki `sql/*.sql` prawdopodobnie działają w innej hurtowni danych (inne tabele, składnia PostgreSQL) albo są nieużywane. W repo nie ma do nich odwołań. Jeśli trafiają do tych samych odbiorców co licznik z API, liczby w poniedziałek rano będą się różnić.
- Czy raport ma przejść na 06:00, czy pozostać „tygodniem kalendarzowym” od 00:00, to decyzja biznesowa, nie techniczna.
- Wyliczenia zakładają strefy Europe/Warsaw (CET/CEST, zmiana 2026-03-29) i Europe/Lisbon (WET/WEST). Testów nie uruchomiono.

## Decyzje do podjęcia poza kodem

1. Czy `finance-week` (06:00) i „Bookings in a week” z `rezerwo-reports/definicje.md` (00:00) to ta sama metryka? Jeśli tak, którą definicję stosujemy i czy w ramach REZ-101 zmieniamy raport oraz `tests/test_raport.py`?
2. Nazwa pola w API: `weekly_booking_count` (plan) czy `bookings_in_week` (`definicje.md:23`)?
3. Czy w REZ-101 aktualizujemy listę kluczy w `rezerwo-e2e/tests/api-rooms.spec.ts`?
4. Czy dodajemy do kryteriów akceptacji przypadki, które odróżniają 06:00 od 00:00 (pon. 00:00–05:59 lokalnie) i przypadek DST?
