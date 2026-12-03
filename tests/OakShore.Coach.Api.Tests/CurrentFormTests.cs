using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace OakShore.Coach.Api.Tests;

public sealed partial class ProfileTests
{
    [Fact]
    public async Task Current_form_groups_VO2max_by_sport_and_keeps_Garmins_estimate_dates()
    {
        var now = new DateTimeOffset(2026, 9, 23, 12, 0, 0, TimeSpan.Zero);
        var clock = new MutableClock(now.AddHours(-2));
        await using var host = new CoachHost(database) { Clock = clock };
        using var client = AthleteClient(host, "form-vo2max");
        var repeated = new { sport = "generic", calendarDate = "2026-09-10", mlPerKgMin = 39.3 };
        using var first = await client.PostAsJsonAsync("/ingest", DailyFormBatch("2026-09-21", [],
            [new { sport = "generic", calendarDate = "2026-08-12", mlPerKgMin = 37.5 },
             new { sport = "generic", calendarDate = "2026-08-13", mlPerKgMin = 39.3 }, repeated,
             new { sport = "cycling", calendarDate = "2026-08-11", mlPerKgMin = 32.0 }]));
        clock.Set(now.AddHours(-1));
        using var second = await client.PostAsJsonAsync("/ingest", DailyFormBatch("2026-09-22", [], [repeated]));
        clock.Set(now);
        using var wellness = await client.PostAsJsonAsync("/ingest", WellnessBatch("2026-09-23", [], []));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.OK, wellness.StatusCode);
        var discovery = await Rpc(client, "tools/list", new { });
        var tool = Assert.Single(discovery.GetProperty("result").GetProperty("tools").EnumerateArray(),
            item => item.GetProperty("name").GetString() == "get_current_form");
        Assert.True(tool.GetProperty("annotations").GetProperty("readOnlyHint").GetBoolean());
        Assert.Contains("load progression", tool.GetProperty("description").GetString());

        var form = await CallTool(client, "get_current_form");
        var vo2max = form.GetProperty("datedVO2max");
        Assert.Equal("2026-08-13", vo2max.GetProperty("from").GetString());
        Assert.Equal("2026-09-23", vo2max.GetProperty("through").GetString());
        Assert.Equal(now.AddHours(-1), vo2max.GetProperty("lastSyncedAt").GetDateTimeOffset());
        Assert.Equal(now.AddHours(-1), form.GetProperty("systemicLoad").GetProperty("lastSyncedAt").GetDateTimeOffset());
        Assert.Equal(now, form.GetProperty("sleep").GetProperty("lastSyncedAt").GetDateTimeOffset());
        Assert.Equal(now, form.GetProperty("strengthLoad").GetProperty("lastSyncedAt").GetDateTimeOffset());
        Assert.Contains("strength-focused Mesocycles", vo2max.GetProperty("interpretation").GetString());
        var trends = vo2max.GetProperty("trends").EnumerateArray().ToArray();
        Assert.Equal(new[] { "cycling", "generic" }, trends.Select(trend => trend.GetProperty("sport").GetString()));
        Assert.Empty(trends[0].GetProperty("estimates").EnumerateArray());
        Assert.Equal("2026-08-11", trends[0].GetProperty("latestEstimateDate").GetString());
        Assert.Equal("missingInRange", trends[0].GetProperty("evidence").GetString());
        var estimates = trends[1].GetProperty("estimates").EnumerateArray().ToArray();
        Assert.Equal(new[] { "2026-08-13", "2026-09-10" }, estimates.Select(point => point.GetProperty("calendarDate").GetString()));
        Assert.All(estimates, point => Assert.Equal(39.3, point.GetProperty("mlPerKgMin").GetDouble()));
        foreach (var excluded in new[] { "bodyBattery", "stressLevel", "hrv", "trainingReadiness", "ratio", "loadFocus" })
            Assert.DoesNotContain("\"" + excluded + "\"", form.GetRawText(), StringComparison.OrdinalIgnoreCase);

        using var other = AthleteClient(host, "Form-vo2max");
        var isolated = await CallTool(other, "get_current_form");
        Assert.Empty(isolated.GetProperty("datedVO2max").GetProperty("trends").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, isolated.GetProperty("lastSyncedAt").ValueKind);
    }

    [Fact]
    public async Task Current_form_reports_last_night_and_averages_only_SleepNights_with_duration()
    {
        var now = new DateTimeOffset(2026, 9, 23, 12, 0, 0, TimeSpan.Zero);
        await using var host = new CoachHost(database) { Clock = new FixedClock(now) };
        using var client = AthleteClient(host, "form-sleep");
        foreach (var (date, minutes) in new (string, int?)[]
            { ("2026-09-16", 200), ("2026-09-17", 360), ("2026-09-20", null), ("2026-09-22", 480) })
        {
            using var batch = await client.PostAsJsonAsync("/ingest",
                DailyFormBatch(date, [], [], [FormSleepNight(date, minutes)]));
            Assert.Equal(HttpStatusCode.OK, batch.StatusCode);
        }

        var sleep = (await CallTool(client, "get_current_form")).GetProperty("sleep");
        Assert.Equal("2026-09-17", sleep.GetProperty("sevenDaysFrom").GetString());
        Assert.Equal("2026-09-23", sleep.GetProperty("lastNightDate").GetString());
        Assert.Equal("missingNight", sleep.GetProperty("lastNightEvidence").GetString());
        Assert.Equal(JsonValueKind.Null, sleep.GetProperty("lastNightMinutes").ValueKind);
        Assert.Equal(420m, sleep.GetProperty("averageMinutes").GetDecimal());
        Assert.Equal(2, sleep.GetProperty("nightsWithDuration").GetInt32());
        Assert.Equal(3, sleep.GetProperty("nightsRecorded").GetInt32());
        Assert.Equal(now, sleep.GetProperty("lastSyncedAt").GetDateTimeOffset());
        Assert.Contains("upper bound", sleep.GetProperty("interpretation").GetString());

        using var latest = await client.PostAsJsonAsync("/ingest",
            DailyFormBatch("2026-09-23", [], [], [FormSleepNight("2026-09-23", 450)]));
        Assert.Equal(HttpStatusCode.OK, latest.StatusCode);
        var form = await CallTool(client, "get_current_form");
        sleep = form.GetProperty("sleep");
        Assert.Equal(450, sleep.GetProperty("lastNightMinutes").GetInt32());
        Assert.Equal(430m, sleep.GetProperty("averageMinutes").GetDecimal());
        Assert.Equal(3, sleep.GetProperty("nightsWithDuration").GetInt32());
        Assert.Equal("recorded", sleep.GetProperty("lastNightEvidence").GetString());
        Assert.DoesNotContain("deepSleep", form.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    private static object FormSleepNight(string date, int? minutes) => new
    {
        calendarDate = date, startTimeUtc = date + "T00:00:00Z", endTimeUtc = date + "T08:00:00Z",
        sleepMinutes = minutes, deepSleepMinutes = 50
    };

    [Fact]
    public async Task Current_form_counts_only_working_strength_sets_in_the_requested_utc_dates()
    {
        var now = new DateTimeOffset(2026, 9, 23, 12, 0, 0, TimeSpan.Zero);
        await using var host = new CoachHost(database) { Clock = new FixedClock(now) };
        using var client = AthleteClient(host, "form-strength");
        using var sync = await client.PostAsJsonAsync("/ingest", new
        {
            version = 2,
            activityRange = new { fromDate = "2026-08-26", toDate = "2026-09-24" },
            activities = new object[]
            {
                StrengthActivity(1, "2026-08-26", [new("ACTIVE", 5, 50)]),
                StrengthActivity(2, "2026-08-27", [new("ACTIVE", 5, 50)]),
                StrengthActivity(3, "2026-09-16", [new("ACTIVE", 5, 50)]),
                StrengthActivity(4, "2026-09-17", [
                    new("ACTIVE", 7, Bodyweight: true), new("ACTIVE", 6, 50), new("ACTIVE", 0, 50),
                    new("ACTIVE", WeightKg: 50), new("REST", 5, 50), new("active", 5, 50)]),
                StrengthActivity(5, "2026-09-23", [new("ACTIVE", 3, 50)]),
                StrengthActivity(6, "2026-09-24", [new("ACTIVE", 3, 50)]),
                new { activityId = 7, startTimeUtc = "2026-09-23T09:00:00Z", typeKey = "strength_training", durationSeconds = 600 }
            }
        });
        Assert.Equal(HttpStatusCode.OK, sync.StatusCode);

        var form = await CallTool(client, "get_current_form");
        var strength = form.GetProperty("strengthLoad");
        Assert.Equal("2026-09-17", strength.GetProperty("sevenDaysFrom").GetString());
        Assert.Equal("2026-08-27", strength.GetProperty("fourWeeksFrom").GetString());
        Assert.Equal("2026-09-23", strength.GetProperty("through").GetString());
        Assert.Equal(3, strength.GetProperty("workingExerciseSetsLastSevenDays").GetInt32());
        Assert.Equal(1.25m, strength.GetProperty("workingExerciseSetsFourWeekWeeklyAverage").GetDecimal());
        Assert.Equal(7, strength.GetProperty("syncedDaysLastSevenDays").GetInt32());
        Assert.Equal(28, strength.GetProperty("syncedDaysLastFourWeeks").GetInt32());
        Assert.Equal(1, strength.GetProperty("strengthActivitiesWithoutExerciseSets").GetInt32());
        Assert.Equal(now, strength.GetProperty("lastSyncedAt").GetDateTimeOffset());
        Assert.False(strength.TryGetProperty("status", out _));
        Assert.False(strength.TryGetProperty("ratio", out _));

        using var other = AthleteClient(host, "Form-strength");
        var isolated = (await CallTool(other, "get_current_form")).GetProperty("strengthLoad");
        Assert.Equal(0, isolated.GetProperty("workingExerciseSetsLastSevenDays").GetInt32());
        Assert.Equal(0, isolated.GetProperty("syncedDaysLastFourWeeks").GetInt32());
        Assert.Equal(JsonValueKind.Null, isolated.GetProperty("lastSyncedAt").ValueKind);
    }

    [Theory]
    [InlineData(9, 10, 20, "below", false)]
    [InlineData(10, 10, 20, "inside", false)]
    [InlineData(20, 10, 20, "inside", false)]
    [InlineData(21, 10, 20, "above", false)]
    [InlineData(21, null, 20, null, false)]
    [InlineData(21, 30, 20, null, false)]
    [InlineData(21, 10, 20, "above", true)]
    public async Task Current_form_reports_the_stored_systemic_load_with_its_range_and_observation_date(
        int value, int? minimum, int maximum, string? status, bool stale)
    {
        var now = new DateTimeOffset(2026, 9, 23, 12, 0, 0, TimeSpan.Zero);
        await using var host = new CoachHost(database) { Clock = new FixedClock(now) };
        using var client = AthleteClient(host, $"form-owner-{value}-{minimum}-{maximum}-{stale}");
        var date = stale ? "2026-09-21" : "2026-09-23";
        using var sync = await client.PostAsJsonAsync("/ingest", DailyFormBatch(date,
            [new { calendarDate = date, weeklyTrainingLoad = value, loadTunnelMin = minimum, loadTunnelMax = maximum }], []));
        Assert.Equal(HttpStatusCode.OK, sync.StatusCode);
        var form = await CallTool(client, "get_current_form", new { });
        var load = form.GetProperty("systemicLoad");
        Assert.Equal(value, load.GetProperty("weeklyTrainingLoad").GetInt32());
        Assert.Equal(minimum, load.GetProperty("loadTunnelMin").Deserialize<int?>());
        Assert.Equal(maximum, load.GetProperty("loadTunnelMax").GetInt32());
        Assert.Equal(date, load.GetProperty("observationDate").GetString());
        Assert.Equal(now, load.GetProperty("lastSyncedAt").GetDateTimeOffset());
        Assert.Equal(status, load.GetProperty("status").GetString());
        Assert.Equal(stale, load.GetProperty("isStale").GetBoolean());
        Assert.Contains("load progression", load.GetProperty("interpretation").GetString());
        Assert.Equal(status is null, load.GetProperty("evidence").GetString() == "incomplete");
    }
}
