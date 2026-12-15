# REZ-101: Lista zmian w plikach

Ścieżki są podane względem katalogu głównego klonu warsztatowego.
Sygnatury symboli sprawdzone przez C# LSP; działanie metod z `Rezerwo.Finance.Weeks.dll` potwierdza dopiero test (patrz `.plans/REZ-101.md`, sekcja „Do potwierdzenia testem”).

## Zmień `repos/rezerwo-app/api/src/Rezerwo.Api/Rooms/RoomsController.cs`

- Wstrzyknij `TimeProvider` do konstruktora `RoomsController(Db db)`, obok `Db`. `TimeProvider` jest zarejestrowany w `Program.cs:10`, a `ApiFactory` podmienia go na `FakeTimeProvider`.
- W `List` rozszerz zapytanie o `JOIN offices o ON o.id=rooms.office_id` i kolumnę `o.time_zone`. Dodaj pole `time_zone` do rekordu `RoomRow` (`RoomsController.cs:78`), bo dziś ma on tylko kolumny tabeli `rooms`.
- Dla każdej strefy biura: `FinanceWeek.LocalDay(time.GetUtcNow(), zone)` → `DateOnly`, potem `FinanceWeek.Bounds(day, zone)` → `(DateTime start, DateTime endExclusive)`. Nie traktuj wyniku `LocalDay` jako chwili UTC. Nie używaj `FinanceWeek.FollowingMidnightUtc` (granica doby) ani `OccupancyWindow.ForOffice` (tydzień od poniedziałku 00:00).
- Porównaj `starts_at_utc >= start AND starts_at_utc < endExclusive` przy `status='confirmed'` i przekaż granice jako `DateTime` w UTC, tak jak `Availability`. Jeśli `Bounds` nie zwraca `DateTimeKind.Utc`, przelicz wartości przed zapytaniem.
- Zaktualizuj istniejący typ odpowiedzi `Room` zwracany przez `List` (jedyne miejsce tworzenia: `RoomsController.cs:35`). Zachowaj filtr `equipment` w pamięci z `StringComparer.OrdinalIgnoreCase`.
- Nie zmieniaj `Availability`.

## Zmień `repos/rezerwo-app/api/src/Rezerwo.Api/Rooms/RoomModels.cs`

Dodaj `int weekly_booking_count` do `Room`. LSP `findReferences` pokazuje, że `Room` jest używany tylko w `RoomsController.List`, więc zmiana nie dotyczy innych tras. Nie zmieniaj `Office` ani `RoomRequest`.

## Dodaj `repos/rezerwo-app/api/tests/Rezerwo.Api.Tests/WeeklyRoomCountTests.cs`

- Użyj `ApiFactory`. Ustaw `Clock.AdjustTime` na `2026-11-25T12:00:00Z`, czyli tydzień 23–30 listopada bez danych z `SqliteExtensions.SeedAsync`.
- Wstaw rezerwacje bezpośrednio przez `Db` z `ApiFactory.Services`, nie przez `POST /bookings`, bo `BookingService` odrzuca starty o 06:00 i w przeszłości.
- Sprawdź dla Warszawy i Lizbony obie granice tygodnia (początek uwzględniony, koniec wyłączony), rezerwację zaczętą przed tygodniem, anulowaną rezerwację, sale z licznikiem zero oraz oba filtry: `officeId` i `equipment` bez rozróżniania wielkości liter.
- Sprawdź, że `Availability` nie zwraca nowego pola.
- Odczytaj odpowiedź jako JSON, bez nowego typu odpowiedzi w C#.
