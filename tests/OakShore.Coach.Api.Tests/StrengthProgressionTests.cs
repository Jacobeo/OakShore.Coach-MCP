using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace OakShore.Coach.Api.Tests;

public sealed partial class ProfileTests
{
    [Fact]
    public async Task Strength_progression_selects_the_highest_estimate_per_Exercise_and_exposes_scheme_changes()
    {
        await using var host = new CoachHost(database);
        using var client = AthleteClient(host, "progression-owner");
        var bench = new { category = "BENCH_PRESS" };
        var incline = new { category = "BENCH_PRESS", name = "INCLINE_BENCH_PRESS" };
        using var posted = await client.PostAsJsonAsync("/ingest", new
        {
            version = 2,
            activityRange = new { fromDate = "2026-07-01", toDate = "2026-09-10" },
            activities = new[]
            {
                StrengthActivity(21, "2026-07-01", [
                    new("ACTIVE", 6, 70, Exercise: bench), // 84 kg
                    new("ACTIVE", 5, 72, Exercise: bench), // 84 kg, fewer reps
                    new("ACTIVE", 5, 72, Exercise: bench),
                    new("ACTIVE", 2, 75, Exercise: bench),
                    new("REST", 5, 200, Exercise: bench),
                    new("ACTIVE", 0, 200, Exercise: bench),
                    new("ACTIVE", 1, 60, Exercise: incline)]),
                StrengthActivity(11, "2026-08-03", [
                    new("ACTIVE", 5, 75, Exercise: bench),
                    new("ACTIVE", 5, 72.0001m, Exercise: incline), new("ACTIVE", 6, 70.0001m, Exercise: incline)]),
                StrengthActivity(18, "2026-09-10", [
                    new("ACTIVE", 10, 70, Exercise: bench),
                    new("ACTIVE", 12, 70, Exercise: bench)])
            }
        });
        Assert.Equal(HttpStatusCode.OK, posted.StatusCode);

        var period = new { from = "2026-07-01", to = "2026-09-10" };
        var summary = await CallTool(client, "get_training_summary", period);
        var trends = summary.GetProperty("strength").GetProperty("exerciseTrends").EnumerateArray().ToArray();
        Assert.Equal(2, trends.Length);
        Assert.All(trends, trend => Assert.Equal("BENCH_PRESS", trend.GetProperty("exercise").GetProperty("category").GetString()));
        var flat = Assert.Single(trends, trend => trend.GetProperty("exercise").GetProperty("name").ValueKind == JsonValueKind.Null);
        var points = flat.GetProperty("observations").EnumerateArray().ToArray();
        Assert.Equal(new[] { 21, 11, 18 }, points.Select(point => point.GetProperty("activityId").GetInt32()));
        Assert.Equal(new[] { 84m, 87.5m, 98m }, points.Select(point => point.GetProperty("estimatedOneRepMaxKg").GetDecimal()));
        Assert.Equal(new[] { 5, 5, 12 }, points.Select(point => point.GetProperty("repetitions").GetInt32()));
        Assert.Equal(new[] { 72m, 75m, 70m }, points.Select(point => point.GetProperty("weightKg").GetDecimal()));
        Assert.Equal("GARMIN_API", points[0].GetProperty("source").GetString());
        Assert.Equal(1, points[0].GetProperty("exerciseSetPosition").GetInt32());
        Assert.Equal(JsonValueKind.Null, points[0].GetProperty("repSchemeChanged").ValueKind);
        Assert.False(points[1].GetProperty("repSchemeChanged").GetBoolean());
        Assert.True(points[2].GetProperty("repSchemeChanged").GetBoolean());
        Assert.Equal("lowerConfidence", points[2].GetProperty("status").GetString());
        var variant = Assert.Single(trends, trend => trend.GetProperty("exercise").GetProperty("name").GetString() == "INCLINE_BENCH_PRESS");
        var variantPoints = variant.GetProperty("observations");
        var single = variantPoints[0];
        Assert.Equal(60m, single.GetProperty("estimatedOneRepMaxKg").GetDecimal());
        Assert.Equal("estimated", single.GetProperty("status").GetString());
        Assert.Equal(84.0001m, variantPoints[1].GetProperty("estimatedOneRepMaxKg").GetDecimal());
        Assert.Equal(6, variantPoints[1].GetProperty("repetitions").GetInt32());

        using var other = AthleteClient(host, "Progression-owner");
        var isolated = await CallTool(other, "get_training_summary", period);
        Assert.Empty(isolated.GetProperty("strength").GetProperty("exerciseTrends").EnumerateArray());
    }

    [Fact]
    public async Task Strength_progression_preserves_unavailable_loads_and_missing_repetitions_with_their_source()
    {
        await using var host = new CoachHost(database);
        using var client = AthleteClient(host);
        await CallTool(client, "update_athlete_profile", new { bodyWeightKg = 82m });
        var calfRaise = new { category = "CALF_RAISE", name = "STANDING_CALF_RAISE" };
        var cancelled = new { category = "CURL" };
        using var backfill = await client.PostAsJsonAsync("/ingest", new
        {
            version = 2, backfill = true,
            activityRange = new { fromDate = "2026-07-01", toDate = "2026-07-31" },
            activities = new[]
            {
                StrengthActivity(1, "2026-07-01", [new("ACTIVE", 5, Exercise: calfRaise, Source: "EXPORT_FIT")]),
                StrengthActivity(2, "2026-07-08", [new("ACTIVE", 5, 0, Exercise: calfRaise, Source: "EXPORT_FIT")]),
                StrengthActivity(6, "2026-07-15", [new("ACTIVE", 12, Bodyweight: true, Exercise: calfRaise, Source: "EXPORT_FIT")])
            }
        });
        Assert.Equal(HttpStatusCode.OK, backfill.StatusCode);
        using var sync = await client.PostAsJsonAsync("/ingest", new
        {
            version = 2,
            activityRange = new { fromDate = "2026-08-01", toDate = "2026-08-31" },
            activities = new[]
            {
                StrengthActivity(3, "2026-08-01", [new("ACTIVE", 5, Bodyweight: true, Exercise: calfRaise)]),
                StrengthActivity(4, "2026-08-08", [
                    new("ACTIVE", WeightKg: 20, Exercise: calfRaise), new("REST", 5, 40, Exercise: cancelled),
                    new("ACTIVE", 0, 40, Exercise: cancelled), new("ACTIVE", 5, 70)]),
                StrengthActivity(5, "2026-08-15", [
                    new("ACTIVE", 10, Bodyweight: true, Exercise: calfRaise), new("ACTIVE", 10, 30, Exercise: calfRaise)])
            }
        });
        Assert.Equal(HttpStatusCode.OK, sync.StatusCode);

        var summary = await CallTool(client, "get_training_summary", new { from = "2026-07-01", to = "2026-08-31" });
        var trend = Assert.Single(summary.GetProperty("strength").GetProperty("exerciseTrends").EnumerateArray());
        var points = trend.GetProperty("observations").EnumerateArray().ToArray();
        Assert.Equal(new[] { "missingWeight", "zeroWeight", "missingWeight", "bodyweight", "missingRepetitions", "estimated" },
            points.Select(point => point.GetProperty("status").GetString()));
        Assert.All(points.Take(5), point => Assert.Equal(JsonValueKind.Null, point.GetProperty("estimatedOneRepMaxKg").ValueKind));
        Assert.Equal(new[] { "EXPORT_FIT", "EXPORT_FIT", "EXPORT_FIT", "GARMIN_API", "GARMIN_API", "GARMIN_API" },
            points.Select(point => point.GetProperty("source").GetString()));
        Assert.Equal(new[] { false, false, false, true, false, false }, points.Select(point => point.GetProperty("bodyweight").GetBoolean()));
        Assert.Equal(JsonValueKind.Null, points[0].GetProperty("weightKg").ValueKind);
        Assert.Equal(0m, points[1].GetProperty("weightKg").GetDecimal());
        Assert.True(points[2].GetProperty("repSchemeChanged").GetBoolean());
        Assert.Equal(JsonValueKind.Null, points[4].GetProperty("repetitions").ValueKind);
        Assert.Equal(40m, points[5].GetProperty("estimatedOneRepMaxKg").GetDecimal());
    }

    private static object StrengthActivity(long activityId, string date, ExerciseSetInput[] exerciseSets) => new
    {
        activityId, startTimeUtc = date + "T12:00:00Z", typeKey = "strength_training",
        durationSeconds = 2800, exerciseSets
    };
}
