using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rezerwo.Api.Infrastructure;
using Rezerwo.Finance.Weeks;

namespace Rezerwo.Api.Rooms;

[ApiController, Route("rooms")]
public class RoomsController(Db db, TimeProvider time) : ControllerBase
{
    private static readonly TimeSpan FinanceWeekStartTime = TimeSpan.FromHours(6);

    [HttpGet]
    public async Task<IEnumerable<Room>> List(
        [FromQuery] int? officeId,
        [FromQuery] string? equipment
    )
    {
        await using var c = db.Open();
        var rows = (
            await c.QueryAsync<RoomRow>(
                "SELECT rooms.id,rooms.office_id,rooms.name,rooms.capacity,rooms.hourly_rate_minor,"
                    + "rooms.equipment,rooms.is_active,o.time_zone "
                    + "FROM rooms JOIN offices o ON o.id=rooms.office_id "
                    + "WHERE (@officeId IS NULL OR rooms.office_id=@officeId) AND rooms.is_active=1",
                new { officeId }
            )
        ).ToList();

        var now = time.GetUtcNow();
        var counts = new Dictionary<int, int>();
        foreach (var office in rows.GroupBy(r => (r.office_id, r.time_zone)))
        {
            var (start, endExclusive) = CurrentFinanceWeekUtc(
                now,
                TimeZoneInfo.FindSystemTimeZoneById(office.Key.time_zone)
            );
            var officeCounts = await c.QueryAsync<RoomBookingCount>(
                "SELECT room_id, COUNT(*) AS booking_count FROM bookings "
                    + "WHERE status='confirmed' AND starts_at_utc >= @start "
                    + "AND starts_at_utc < @endExclusive "
                    + "AND room_id IN (SELECT id FROM rooms WHERE office_id=@officeId) "
                    + "GROUP BY room_id",
                new
                {
                    start,
                    endExclusive,
                    officeId = office.Key.office_id,
                }
            );
            foreach (var row in officeCounts)
                counts[(int)row.room_id] = (int)row.booking_count;
        }

        return rows.Select(r => new
            {
                r,
                Equipment = JsonSerializer.Deserialize<string[]>(r.equipment ?? "[]")
                    ?? Array.Empty<string>(),
            })
            .Where(r =>
                equipment is null
                || r.Equipment.Contains(equipment, StringComparer.OrdinalIgnoreCase)
            )
            .Select(r => new Room(
                r.r.id,
                r.r.office_id,
                r.r.name,
                r.r.capacity,
                r.r.hourly_rate_minor,
                r.Equipment.Length > 0 ? r.Equipment : null,
                r.r.is_active != 0,
                counts.GetValueOrDefault(r.r.id)
            ));
    }

    // Finance week (OpenWiki workshop, week-policy.md#finance-week): Monday 06:00 office-local
    // time inclusive to the next Monday 06:00 exclusive. Computed here instead of
    // FinanceWeek.LocalDay/Bounds: LocalDay ignores the 06:00 offset and Bounds returns local
    // wall-clock values with DateTimeKind.Unspecified (see .plans/REZ-101.md, Odstępstwa).
    private static (DateTime start, DateTime endExclusive) CurrentFinanceWeekUtc(
        DateTimeOffset now,
        TimeZoneInfo zone
    )
    {
        var shifted = TimeZoneInfo.ConvertTime(now, zone).DateTime - FinanceWeekStartTime;
        var daysSinceMonday = ((int)shifted.DayOfWeek + 6) % 7;
        var startLocal = shifted.Date.AddDays(-daysSinceMonday) + FinanceWeekStartTime;
        var endLocal = startLocal.AddDays(7);
        return (
            TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(startLocal, DateTimeKind.Unspecified), zone),
            TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(endLocal, DateTimeKind.Unspecified), zone)
        );
    }

    [HttpGet("{id:int}/availability")]
    public async Task<IActionResult> Availability(int id, [FromQuery] DateOnly date)
    {
        await using var c = db.Open();
        var zoneId = await c.ExecuteScalarAsync<string>(
            "SELECT o.time_zone FROM rooms r JOIN offices o ON o.id=r.office_id WHERE r.id=@id",
            new { id }
        );
        if (zoneId is null)
            return new NotFoundResult();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        var localStart = new DateTimeOffset(
            date.ToDateTime(TimeOnly.MinValue),
            zone.GetUtcOffset(date.ToDateTime(TimeOnly.MinValue))
        ).ToUniversalTime();
        var day = FinanceWeek.LocalDay(localStart, zone);
        var localEnd = FinanceWeek.FollowingMidnightUtc(day, zone);
        var rows = await c.QueryAsync<object>(
            "SELECT starts_at_utc startsAtUtc,ends_at_utc endsAtUtc FROM bookings "
                + "WHERE room_id=@id AND status='confirmed' AND starts_at_utc < @end "
                + "AND ends_at_utc > @start ORDER BY starts_at_utc",
            new
            {
                id,
                start = localStart.UtcDateTime,
                end = localEnd.UtcDateTime,
            }
        );
        return Ok(rows);
    }
}

file sealed record RoomRow(
    int id,
    int office_id,
    string name,
    int capacity,
    int hourly_rate_minor,
    string? equipment,
    int is_active,
    string time_zone
);

file sealed record RoomBookingCount(long room_id, long booking_count);
