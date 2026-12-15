# REZ-101: przegląd planu

Przejrzane: `.plans/REZ-101.md`, `.plans/REZ-101-changes.md`, `tickets/REZ-101.md`.
Sprawdzone przez wbudowane C# LSP (`hover`, `documentSymbol`, `findReferences`, `workspaceSymbol`) po `./setup.sh all` oraz w OpenWiki `workshop`: `openwiki/week-policy.md`, sekcja `finance-week`.
Typ `FinanceWeek.Bounds` sprawdzony przez `hover` w tymczasowym pliku z wywołaniem metody; plik usunięty zaraz potem. Treść seeda i schemat bazy czytane tekstowo (LSP nie pokazuje ciał metod ani SQL).

## Uwagi blokujące

1. **`FinanceWeek.LocalDay` nie zwraca chwili UTC typu `DateTime`.**
   LSP `hover` (`api/src/Rezerwo.Api/Rooms/RoomsController.cs:61`): `DateOnly FinanceWeek.LocalDay(DateTimeOffset instant, TimeZoneInfo zone)`.
   Kroki 2–3 planu i opis zmian w `RoomsController.cs` („chwila `DateTime` w UTC”, „porównaj bezpośrednio ze `starts_at_utc`”) opierają się na złym typie.

2. **Plan pomija `FinanceWeek.Bounds`, która wygląda na właściwe narzędzie.**
   LSP `hover`: `(DateTime start, DateTime endExclusive) FinanceWeek.Bounds(DateOnly date, TimeZoneInfo zone)`.
   Naturalny łańcuch to `LocalDay(now, zone)` → `Bounds(day, zone)` → porównanie z `starts_at_utc`.
   `FollowingMidnightUtc(DateOnly, TimeZoneInfo)` zwraca `DateTimeOffset` i z nazwy dotyczy północy, nie 06:00, więc nie nadaje się na granice tygodnia.
   LSP daje tylko sygnatury. Plan musi wymagać testu, który potwierdzi, że `Bounds`:
   - zaczyna tydzień w poniedziałek 06:00 czasu lokalnego,
   - zwraca `DateTime` w UTC (`DateTimeKind.Utc`), a nie w czasie lokalnym,
   - zwraca `endExclusive` równe następnemu poniedziałkowi 06:00.

## Uwagi ważne

3. **`RoomRow` nie ma strefy czasowej.**
   `RoomRow` (`RoomsController.cs:78`) to rekord `file` z polami samej tabeli `rooms`. Plan każe „pobrać strefę przez projekcję `RoomRow`”, ale nie wspomina o `JOIN offices` ani o polu `time_zone` w zapytaniu i rekordzie.

4. **Format granic przy porównaniu z `starts_at_utc` (`TEXT`).**
   W SQLite to porównanie napisów. Reszta kodu przekazuje granice jako `DateTime` w UTC (`.UtcDateTime` w `Availability` i w `BookingService.cs:52`, `74`, `131`) i zapisuje rezerwacje tak samo, więc format jest spójny, o ile wartości z `Bounds` mają `Kind = Utc` (patrz pkt 2). Warto zapisać to w planie.

5. **Seed wpada w domyślny tydzień testowy, więc dokładne liczniki nie przejdą bez przesunięcia zegara.**
   `SeedAsync` (`Infrastructure/SqliteExtensions.cs:8`) działa przy starcie z zegarem `ApiFactory.Clock` = `2026-12-01T09:00:00Z` (wtorek) i dodaje:
   - 20 nadchodzących rezerwacji 2–6 grudnia w salach 1–5, czyli w tygodniu 30.11–7.12,
   - 4 rezerwacje „MKT Bzura” 17–20 listopada w sali 6, czyli w tygodniu 16–23.11,
   - 56 rezerwacji historycznych 1–14 listopada.
   Tydzień 23–30 listopada jest wolny od danych z seeda. To wyjaśnia kryterium „ustaw zegar na chwilę wcześniejszą niż domyślna data”. Plan powinien wskazać ten tydzień i powód wprost.

6. **Chwila zegara musi trafić w czysty tydzień w obu biurach.**
   Proponuję np. `2026-11-25T12:00:00Z`, w tygodniu 23–30.11 dla Warszawy i Lizbony.
   Granice do sprawdzenia:
   - Warszawa (UTC+1): początek `2026-11-23T05:00:00Z` (uwzględniona), koniec `2026-11-30T05:00:00Z` (wyłączona),
   - Lizbona (UTC+0): początek `2026-11-23T06:00:00Z` (uwzględniona), koniec `2026-11-30T06:00:00Z` (wyłączona).
   Rezerwacja o `2026-11-23T05:30:00Z` rozróżnia biura: liczy się w Warszawie, a w Lizbonie należy do poprzedniego tygodnia.
   Nie używaj chwili po `2026-11-30T05:00:00Z`: w Warszawie zaczyna się wtedy tydzień z 20 rezerwacjami z seeda.

## Sprawdzone, bez uwag

- `Room` jest używany tylko przez `RoomsController.List` (LSP `findReferences`: `RoomModels.cs:3`, `RoomsController.cs:14`, `RoomsController.cs:35`). Nowe pole nie zmieni innych tras, a rekord jest tworzony w jednym miejscu.
- `weekly_booking_count` pasuje do konwencji snake_case w `Room`.
- `TimeProvider` jest zarejestrowany w `Program.cs:10`. `ApiFactory.Clock` to `FakeTimeProvider` (LSP `hover`) i podmienia go w testach. Wstrzyknięcie do `RoomsController(Db db)` jest zgodne z `api/AGENTS.md`.
- Reguła tygodnia w planie zgadza się z OpenWiki `finance-week`.
- W kodzie występują tylko statusy `confirmed` i `cancelled`, więc „tylko potwierdzone” pokrywa regułę biletu „anulowane nie są liczone”.
- Filtr `equipment` działa w pamięci po zapytaniu (`OrdinalIgnoreCase`). Zliczanie trzeba dołączyć tak, żeby go nie ominąć.

## Sugestie

- Grudniowe i listopadowe daty nie obejmą zmiany czasu. Warto dodać tydzień ze zmianą czasu (np. 22–29.03.2027, zmiana 28.03) albo zapisać, że to poza zakresem.
- Zliczanie: jedno zapytanie `GROUP BY room_id` z granicami per biuro (biura są dwa) zamiast zapytania na salę.
