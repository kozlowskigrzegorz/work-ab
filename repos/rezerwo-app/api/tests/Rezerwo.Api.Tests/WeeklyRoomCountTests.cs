using System.Net;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Rezerwo.Api.Infrastructure;

namespace Rezerwo.Api.Tests;

// REZ-101: GET /rooms returns weekly_booking_count per active room.
// Finance week (OpenWiki workshop, openwiki/week-policy.md, finance-week):
// Monday 06:00 local (inclusive) to next Monday 06:00 local (exclusive), per office time zone,
// confirmed bookings counted by start time.
//
// Seed data (SqliteExtensions.SeedAsync, default clock 2026-12-01T09:00:00Z) has no bookings
// in the week 2026-11-23..2026-11-30, so the clock is moved there after start-up.
// Seed ids: Warszawa (office 1, Europe/Warsaw, UTC+1 in November): active rooms 1-5,
// room 6 inactive; Lizbona (office 2, Europe/Lisbon, UTC+0 in November): rooms 7-9.
[TestFixture]
public sealed class WeeklyRoomCountTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-11-25T12:00:00Z");

    private const string Field = "weekly_booking_count";

    // Expected counts for the scenario inserted by InsertScenario.
    private static readonly IReadOnlyDictionary<int, int> AllActiveRooms = new Dictionary<int, int>
    {
        [1] = 1, // Warszawa: week start (counted) + next Monday 06:00 local (excluded)
        [2] = 1, // Warszawa: 05:30Z = 06:30 local, counted
        [3] = 0, // Warszawa: started before the week, overlaps it
        [4] = 1, // Warszawa: one cancelled (excluded) + one confirmed
        [5] = 1, // Warszawa: last minute of the week
        [7] = 1, // Lizbona: week start (counted) + next Monday 06:00 local (excluded)
        [8] = 0, // Lizbona: 05:30Z = 05:30 local (previous week) + overlapping booking
        [9] = 0, // Lizbona: no bookings at all
    };

    [Test]
    public async Task List_returns_counts_for_finance_week_of_each_office()
    {
        using var app = await StartAsync();
        InsertScenario(app);
        using var client = CreateClient(app);

        var counts = await GetCounts(client, "/rooms");

        Assert.That(counts, Is.EquivalentTo(AllActiveRooms));
    }

    [Test]
    public async Task Warsaw_week_includes_monday_0600_local_and_excludes_next_monday_0600_local()
    {
        using var app = await StartAsync();
        InsertBooking(app, 1, "2026-11-23T05:00:00Z");
        InsertBooking(app, 1, "2026-11-30T05:00:00Z");
        using var client = CreateClient(app);

        var counts = await GetCounts(client, "/rooms?officeId=1");

        Assert.That(counts[1], Is.EqualTo(1));
    }

    [Test]
    public async Task Warsaw_week_counts_booking_in_last_minute_before_end()
    {
        using var app = await StartAsync();
        InsertBooking(app, 5, "2026-11-30T04:59:00Z");
        using var client = CreateClient(app);

        var counts = await GetCounts(client, "/rooms?officeId=1");

        Assert.That(counts[5], Is.EqualTo(1));
    }

    [Test]
    public async Task Lisbon_week_includes_monday_0600_local_and_excludes_next_monday_0600_local()
    {
        using var app = await StartAsync();
        InsertBooking(app, 7, "2026-11-23T06:00:00Z");
        InsertBooking(app, 7, "2026-11-30T06:00:00Z");
        using var client = CreateClient(app);

        var counts = await GetCounts(client, "/rooms?officeId=2");

        Assert.That(counts[7], Is.EqualTo(1));
    }

    [Test]
    public async Task Same_instant_counts_in_Warsaw_but_not_in_Lisbon()
    {
        using var app = await StartAsync();
        InsertBooking(app, 2, "2026-11-23T05:30:00Z");
        InsertBooking(app, 8, "2026-11-23T05:30:00Z");
        using var client = CreateClient(app);

        var counts = await GetCounts(client, "/rooms");

        Assert.Multiple(() =>
        {
            Assert.That(counts[2], Is.EqualTo(1), "Warszawa: 06:30 local is inside the week");
            Assert.That(counts[8], Is.EqualTo(0), "Lizbona: 05:30 local is before the week");
        });
    }

    [Test]
    public async Task Booking_started_before_the_week_and_overlapping_it_is_not_counted()
    {
        using var app = await StartAsync();
        // Warszawa: 05:00-07:00 local Monday, i.e. starts before 06:00 local.
        InsertBooking(app, 3, "2026-11-23T04:00:00Z", hours: 2);
        // Lizbona: 05:00-07:00 local Monday.
        InsertBooking(app, 8, "2026-11-23T05:00:00Z", hours: 2);
        using var client = CreateClient(app);

        var counts = await GetCounts(client, "/rooms");

        Assert.Multiple(() =>
        {
            Assert.That(counts[3], Is.EqualTo(0));
            Assert.That(counts[8], Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Cancelled_booking_is_not_counted()
    {
        using var app = await StartAsync();
        InsertBooking(app, 4, "2026-11-25T10:00:00Z", status: "cancelled");
        InsertBooking(app, 7, "2026-11-25T10:00:00Z", status: "cancelled");
        using var client = CreateClient(app);

        var counts = await GetCounts(client, "/rooms");

        Assert.Multiple(() =>
        {
            Assert.That(counts[4], Is.EqualTo(0));
            Assert.That(counts[7], Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Active_rooms_without_bookings_are_listed_with_zero()
    {
        using var app = await StartAsync();
        using var client = CreateClient(app);

        var counts = await GetCounts(client, "/rooms");

        Assert.That(
            counts,
            Is.EquivalentTo(new Dictionary<int, int>
            {
                [1] = 0, [2] = 0, [3] = 0, [4] = 0, [5] = 0,
                [7] = 0, [8] = 0, [9] = 0,
            })
        );
    }

    [TestCase(1, new[] { 1, 2, 3, 4, 5 })]
    [TestCase(2, new[] { 7, 8, 9 })]
    public async Task Office_filter_keeps_working_with_counts(int officeId, int[] roomIds)
    {
        using var app = await StartAsync();
        InsertScenario(app);
        using var client = CreateClient(app);

        var counts = await GetCounts(client, $"/rooms?officeId={officeId}");

        Assert.That(counts, Is.EquivalentTo(Expected(roomIds)));
    }

    [TestCase("wideokonferencja", new[] { 1, 2, 4, 7, 9 })]
    [TestCase("WideoKonferencja", new[] { 1, 2, 4, 7, 9 })]
    [TestCase("TABLICA", new[] { 1, 2, 3, 8 })]
    public async Task Equipment_filter_is_case_insensitive_with_counts(string equipment, int[] roomIds)
    {
        using var app = await StartAsync();
        InsertScenario(app);
        using var client = CreateClient(app);

        var counts = await GetCounts(client, $"/rooms?equipment={equipment}");

        Assert.That(counts, Is.EquivalentTo(Expected(roomIds)));
    }

    [Test]
    public async Task Office_and_equipment_filters_combine_with_counts()
    {
        using var app = await StartAsync();
        InsertScenario(app);
        using var client = CreateClient(app);

        var counts = await GetCounts(client, "/rooms?officeId=1&equipment=Wideokonferencja");

        Assert.That(counts, Is.EquivalentTo(Expected(new[] { 1, 2, 4 })));
    }

    [Test]
    public async Task Availability_does_not_return_weekly_booking_count()
    {
        using var app = await StartAsync();
        InsertBooking(app, 1, "2026-11-23T09:00:00Z");
        using var client = CreateClient(app);

        using var response = await client.GetAsync("/rooms/1/availability?date=2026-11-23");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);

        Assert.That(json.RootElement.ValueKind, Is.EqualTo(JsonValueKind.Array));
        Assert.That(json.RootElement.GetArrayLength(), Is.EqualTo(1));
        Assert.That(body, Does.Not.Contain(Field));
    }

    // Regression: an office with no confirmed bookings in its week made the COUNT query return
    // no rows; Microsoft.Data.Sqlite then reports the COUNT column as byte[], the typed Dapper
    // record could not be materialized and GET /rooms returned 500.
    [Test]
    public async Task Office_without_bookings_in_week_next_to_office_with_bookings_returns_zeros()
    {
        using var app = await StartAsync();
        InsertBooking(app, 1, "2026-11-25T10:00:00Z");
        using var client = CreateClient(app);

        var counts = await GetCounts(client, "/rooms");

        Assert.That(
            counts,
            Is.EquivalentTo(new Dictionary<int, int>
            {
                [1] = 1, [2] = 0, [3] = 0, [4] = 0, [5] = 0,
                [7] = 0, [8] = 0, [9] = 0,
            })
        );
    }

    // Default seed clock 2026-12-01T09:00:00Z (Tuesday): week 2026-11-30 06:00 local to
    // 2026-12-07 06:00 local. Seed adds 20 confirmed bookings on 2-6 December, 4 per room 1-5;
    // Lizbona has none (the empty-result case).
    [Test]
    public async Task List_with_default_seed_clock_returns_field_for_every_room()
    {
        using var app = new ApiFactory();
        using var client = CreateClient(app);

        var counts = await GetCounts(client, "/rooms");

        Assert.That(
            counts,
            Is.EquivalentTo(new Dictionary<int, int>
            {
                [1] = 4, [2] = 4, [3] = 4, [4] = 4, [5] = 4,
                [7] = 0, [8] = 0, [9] = 0,
            })
        );
    }

    // Monday 05:59 local still belongs to the previous finance week (16-23 November).
    // Bookings in separate rooms, so a week shifted by one (e.g. without the 06:00 offset)
    // cannot produce the same total. Seed: historical bookings end on 14 November and
    // room 6 (17-20 November) is inactive.
    [TestCase(1, "2026-11-23T04:59:00Z", 1, "2026-11-16T05:00:00Z", 2, "2026-11-23T05:00:00Z")]
    [TestCase(2, "2026-11-23T05:59:00Z", 7, "2026-11-16T06:00:00Z", 8, "2026-11-23T06:00:00Z")]
    public async Task Monday_0559_local_belongs_to_previous_week(
        int officeId,
        string clock,
        int previousMondayRoom,
        string previousMonday0600Local,
        int thisMondayRoom,
        string thisMonday0600Local
    )
    {
        using var app = await StartAsync(DateTimeOffset.Parse(clock));
        InsertBooking(app, previousMondayRoom, previousMonday0600Local);
        InsertBooking(app, thisMondayRoom, thisMonday0600Local);
        using var client = CreateClient(app);

        var counts = await GetCounts(client, $"/rooms?officeId={officeId}");

        Assert.Multiple(() =>
        {
            Assert.That(counts[previousMondayRoom], Is.EqualTo(1), "start of 16-23 Nov week");
            Assert.That(counts[thisMondayRoom], Is.EqualTo(0), "start of the next week");
        });
    }

    // Sunday evening local belongs to the week that started on the preceding Monday.
    [TestCase(1, "2026-11-29T22:00:00Z", 1, "2026-11-23T05:00:00Z", 2, "2026-11-30T05:00:00Z")]
    [TestCase(2, "2026-11-29T23:30:00Z", 7, "2026-11-23T06:00:00Z", 8, "2026-11-30T06:00:00Z")]
    public async Task Sunday_evening_local_belongs_to_current_week(
        int officeId,
        string clock,
        int weekStartRoom,
        string weekStart,
        int nextWeekRoom,
        string nextWeekStart
    )
    {
        using var app = await StartAsync(DateTimeOffset.Parse(clock));
        InsertBooking(app, weekStartRoom, weekStart);
        InsertBooking(app, nextWeekRoom, nextWeekStart);
        using var client = CreateClient(app);

        var counts = await GetCounts(client, $"/rooms?officeId={officeId}");

        Assert.Multiple(() =>
        {
            Assert.That(counts[weekStartRoom], Is.EqualTo(1), "start of the current week");
            Assert.That(counts[nextWeekRoom], Is.EqualTo(0), "start of the next week");
        });
    }

    // DST weeks in Warszawa: start and end have different UTC offsets, so the end is not
    // start + 7 days in UTC. No seed bookings fall in these weeks.
    // Spring forward (2027-03-28): start 2027-03-22T05:00Z (CET), end 2027-03-29T04:00Z (CEST).
    // Fall back (2026-10-25): start 2026-10-19T04:00Z (CEST), end 2026-10-26T05:00Z (CET).
    [TestCase("2027-03-28T12:00:00Z", "2027-03-22T05:00:00Z", "2027-03-29T04:00:00Z")]
    [TestCase("2026-10-25T12:00:00Z", "2026-10-19T04:00:00Z", "2026-10-26T05:00:00Z")]
    public async Task Warsaw_week_with_dst_change_uses_local_0600_on_both_boundaries(
        string clock,
        string startUtc,
        string endExclusiveUtc
    )
    {
        var start = DateTimeOffset.Parse(startUtc);
        var end = DateTimeOffset.Parse(endExclusiveUtc);
        using var app = await StartAsync(DateTimeOffset.Parse(clock));
        InsertBooking(app, 1, Iso(start.AddMinutes(-1))); // before start: excluded
        InsertBooking(app, 2, Iso(start)); // exactly start: counted
        InsertBooking(app, 3, Iso(end.AddMinutes(-1))); // last minute: counted
        InsertBooking(app, 4, Iso(end)); // exactly end: excluded
        using var client = CreateClient(app);

        var counts = await GetCounts(client, "/rooms?officeId=1");

        Assert.That(
            counts,
            Is.EquivalentTo(new Dictionary<int, int>
            {
                [1] = 0, [2] = 1, [3] = 1, [4] = 0, [5] = 0,
            })
        );
    }

    private static string Iso(DateTimeOffset value) => value.UtcDateTime.ToString("O");

    // Starts the app first, so SeedAsync runs with the factory's default clock,
    // then moves the clock to a week without seed bookings. Each test owns a fresh
    // ApiFactory, i.e. its own temporary SQLite file.
    private static Task<ApiFactory> StartAsync() => StartAsync(Now);

    private static Task<ApiFactory> StartAsync(DateTimeOffset clock)
    {
        var app = new ApiFactory();
        _ = app.Services;
        app.Clock.AdjustTime(clock);
        return Task.FromResult(app);
    }

    private static HttpClient CreateClient(ApiFactory app)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", "1");
        return client;
    }

    private static void InsertScenario(ApiFactory app)
    {
        InsertBooking(app, 1, "2026-11-23T05:00:00Z");
        InsertBooking(app, 1, "2026-11-30T05:00:00Z");
        InsertBooking(app, 2, "2026-11-23T05:30:00Z");
        InsertBooking(app, 3, "2026-11-23T04:00:00Z", hours: 2);
        InsertBooking(app, 4, "2026-11-25T10:00:00Z", status: "cancelled");
        InsertBooking(app, 4, "2026-11-25T12:00:00Z");
        InsertBooking(app, 5, "2026-11-30T04:59:00Z");
        InsertBooking(app, 6, "2026-11-25T10:00:00Z"); // inactive room, must not be listed
        InsertBooking(app, 7, "2026-11-23T06:00:00Z");
        InsertBooking(app, 7, "2026-11-30T06:00:00Z");
        InsertBooking(app, 8, "2026-11-23T05:30:00Z");
        InsertBooking(app, 8, "2026-11-23T05:00:00Z", hours: 2);
    }

    // Inserts directly through Db: POST /bookings rejects starts outside 08:00-20:00
    // and in the past, while the week boundaries are at 06:00 and before the clock.
    private static void InsertBooking(
        ApiFactory app,
        int roomId,
        string startsAtUtc,
        int hours = 1,
        string status = "confirmed"
    )
    {
        var start = DateTimeOffset.Parse(startsAtUtc).UtcDateTime;
        using var c = app.Services.GetRequiredService<Db>().Open();
        c.Execute(
            "INSERT INTO bookings(room_id,organizer_id,cost_center_id,title,attendees_count,"
                + "starts_at_utc,ends_at_utc,status,cost_minor,cancellation_fee_minor,"
                + "created_at_utc,cancelled_at_utc) VALUES(@roomId,1,1,'REZ-101 test',1,@start,"
                + "@end,@status,0,0,@created,@cancelled)",
            new
            {
                roomId,
                start,
                end = start.AddHours(hours),
                status,
                created = start.AddDays(-2),
                cancelled = status == "cancelled" ? start.AddHours(-1) : (DateTime?)null,
            }
        );
    }

    private static async Task<Dictionary<int, int>> GetCounts(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), path);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var counts = new Dictionary<int, int>();
        foreach (var room in json.RootElement.EnumerateArray())
        {
            var id = room.GetProperty("id").GetInt32();
            Assert.That(room.TryGetProperty(Field, out var count), Is.True, $"room {id}: no {Field}");
            Assert.That(count.ValueKind, Is.EqualTo(JsonValueKind.Number), $"room {id}");
            counts.Add(id, count.GetInt32());
        }
        return counts;
    }

    private static Dictionary<int, int> Expected(IEnumerable<int> roomIds) =>
        roomIds.ToDictionary(id => id, id => AllActiveRooms[id]);
}
