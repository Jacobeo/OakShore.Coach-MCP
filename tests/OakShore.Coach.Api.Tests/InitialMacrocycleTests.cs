using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace OakShore.Coach.Api.Tests;

public sealed partial class ProfileTests
{
    [Fact]
    public async Task Initial_Macrocycles_preserve_authored_intent_across_profile_edits_and_host_recreation()
    {
        var savedAt = DateTimeOffset.Parse("2026-10-07T10:00:00Z");
        var clock = new MutableClock(savedAt);
        const string userId = "macrocycle-owner";
        const string progression = "  Add time outdoors.\nKeep Friday flexible.  ";
        var initial = new
        {
            plannedStartDate = "2026-10-07",
            plannedEndDate = "2026-10-21",
            goalsTargetDate = "2026-10-21",
            goals = new[] { new { description = "Finish strong" }, new { description = "Run comfortably" } },
            mesocycles = new[]
            {
                new { startDate = "2026-10-07", endDate = "2026-10-18", intendedAdaptation = "Aerobic base",
                    progressionIntent = progression, recoveryIntent = "Rest as needed." },
                new { startDate = "2026-10-19", endDate = "2026-10-21", intendedAdaptation = "Consolidate",
                    progressionIntent = "Hold volume.", recoveryIntent = "Keep the last day easy." }
            }
        };
        await using (var host = new CoachHost(database) { Clock = clock })
        {
            using var client = AthleteClient(host, userId);
            var saved = await CallTool(client, "set_macrocycle", initial);
            Assert.Equal(savedAt, saved.GetProperty("lastSyncedAt").GetDateTimeOffset());
            var current = await CallTool(client, "get_macrocycle");
            Assert.Equal("current", current.GetProperty("status").GetString());
            Assert.Equal("absent", current.GetProperty("weekOutlineStatus").GetString());
            Assert.Equal(0, current.GetProperty("elapsedDays").GetInt32());

            var next = initial with
            {
                plannedStartDate = "2026-10-23", plannedEndDate = "2026-10-24", goalsTargetDate = "2026-10-24",
                mesocycles = [initial.mesocycles[0] with { startDate = "2026-10-23", endDate = "2026-10-24" }]
            };
            await CallTool(client, "set_macrocycle", next);
            Assert.Equal("future", (await CallTool(client, "get_macrocycle", new { date = "2026-10-23" }))
                .GetProperty("status").GetString());

            await CallTool(client, "update_athlete_profile", new
            {
                goals = new[] { initial.goals[1], initial.goals[0] with { description = "New priority" } },
                goalsTargetDate = "2026-12-01"
            });
        }

        clock.Set(DateTimeOffset.Parse("2026-11-01T10:00:00Z"));
        await using var recreated = new CoachHost(database) { Clock = clock };
        using var owner = AthleteClient(recreated, userId);
        using var other = AthleteClient(recreated, "Macrocycle-owner");
        var sunday = await CallTool(owner, "get_macrocycle", new { date = "2026-10-11" });
        Assert.Equal("historical", sunday.GetProperty("status").GetString());
        Assert.Equal(4, sunday.GetProperty("elapsedDays").GetInt32());
        Assert.Equal(1, sunday.GetProperty("mesocycleWeek").GetInt32());
        Assert.Equal("2026-10-07", sunday.GetProperty("weekStartDate").GetString());
        var secondWeek = await CallTool(owner, "get_macrocycle", new { date = "2026-10-12" });
        Assert.Equal(5, secondWeek.GetProperty("elapsedDays").GetInt32());
        Assert.Equal(2, secondWeek.GetProperty("mesocycleWeek").GetInt32());
        Assert.Equal("2026-10-12", secondWeek.GetProperty("weekStartDate").GetString());
        var monday = await CallTool(owner, "get_macrocycle", new { date = "2026-10-19" });
        Assert.Equal("Consolidate", monday.GetProperty("mesocycle").GetProperty("intendedAdaptation").GetString());
        Assert.Equal(0, monday.GetProperty("elapsedDays").GetInt32());
        Assert.Equal("2026-10-21", monday.GetProperty("weekEndDate").GetString());
        Assert.Equal(savedAt, monday.GetProperty("lastSyncedAt").GetDateTimeOffset());
        var macrocycle = monday.GetProperty("macrocycle");
        foreach (var property in JsonSerializer.SerializeToElement(initial).EnumerateObject())
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(property.Value.GetRawText()),
                JsonNode.Parse(macrocycle.GetProperty(property.Name).GetRawText())), property.Name);

        foreach (var (client, date) in new[] { (owner, "2026-10-22"), (other, "2026-10-19") })
        {
            var absent = await CallTool(client, "get_macrocycle", new { date });
            Assert.Equal("noEffectiveMacrocycle", absent.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, absent.GetProperty("macrocycle").ValueKind);
            Assert.Equal(JsonValueKind.Null, absent.GetProperty("lastSyncedAt").ValueKind);
        }
    }

    [Fact]
    public async Task Initial_Macrocycles_reject_invalid_dates_and_conflicts_without_partial_saves()
    {
        await using var host = new CoachHost(database);
        using var client = AthleteClient(host, "macrocycle-validation");
        var first = new { startDate = "2026-10-05", endDate = "2026-10-11", intendedAdaptation = "Base",
            progressionIntent = "Add easy time.", recoveryIntent = "Rest as needed." };
        var second = first with { startDate = "2026-10-12", endDate = "2026-10-18" };
        var valid = new
        {
            plannedStartDate = first.startDate, plannedEndDate = second.endDate, goalsTargetDate = second.endDate,
            goals = new[] { new { description = "Build endurance" } }, mesocycles = new[] { first, second }
        };
        var invalid = new[]
        {
            valid with { plannedStartDate = "2026-10-32" },
            valid with { plannedStartDate = "2026-10-19" },
            valid with { goalsTargetDate = "2026-10-19" },
            valid with { mesocycles = [second, first] },
            valid with { mesocycles = [first, second with { endDate = "2026-10-19" }] },
            valid with { mesocycles = [first, second with { startDate = "2026-10-13" }] },
            valid with { mesocycles = [first with { endDate = "2026-10-10" }, second with { startDate = "2026-10-11" }] },
            valid with { mesocycles = [first with { recoveryIntent = " " }, second] }
        };
        foreach (var candidate in invalid)
        {
            var result = await Save(candidate);
            AssertRejected(result);
        }
        var badRead = await Rpc(client, "tools/call", new { name = "get_macrocycle", arguments = new { date = "2026-10-32" } });
        AssertRejected(badRead.GetProperty("result"));
        var absent = await CallTool(client, "get_macrocycle", new { date = first.startDate });
        Assert.Equal("noEffectiveMacrocycle", absent.GetProperty("status").GetString());

        var competing = valid with
        {
            plannedStartDate = second.startDate, plannedEndDate = "2026-10-25", goalsTargetDate = "2026-10-25",
            mesocycles = [second with { endDate = "2026-10-25" }]
        };
        var results = await Task.WhenAll(Save(valid), Save(competing));
        AssertRejected(Assert.Single(results, result => result.TryGetProperty("isError", out var error) && error.GetBoolean()));
        var accepted = Assert.Single(results, result => !result.TryGetProperty("isError", out var error) || !error.GetBoolean());
        var read = await CallTool(client, "get_macrocycle", new { date = second.startDate });
        Assert.Equal(accepted.GetProperty("structuredContent").GetProperty("macrocycle").GetRawText(),
            read.GetProperty("macrocycle").GetRawText());

        async Task<JsonElement> Save(object arguments) =>
            (await Rpc(client, "tools/call", new { name = "set_macrocycle", arguments })).GetProperty("result");

        static void AssertRejected(JsonElement result)
        {
            Assert.True(result.GetProperty("isError").GetBoolean());
            Assert.Empty(result.GetProperty("content").EnumerateArray());
            Assert.Equal(JsonValueKind.Null, result.GetProperty("structuredContent").GetProperty("lastSyncedAt").ValueKind);
        }
    }
}
