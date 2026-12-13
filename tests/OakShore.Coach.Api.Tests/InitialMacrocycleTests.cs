using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace OakShore.Coach.Api.Tests;

public sealed partial class ProfileTests
{
    [Fact]
    public async Task An_agreed_outline_without_workouts_round_trips_with_explicit_recovery()
    {
        await using var host = new CoachHost(database)
        {
            Clock = new MutableClock(DateTimeOffset.Parse("2026-10-05T00:00:00Z"))
        };
        using var owner = AthleteClient(host, "outline-only-owner");
        await CallTool(owner, "set_macrocycle", new
        {
            plannedStartDate = "2026-10-05", plannedEndDate = "2026-10-11", goalsTargetDate = "2026-10-11",
            goals = new[] { new { description = "Recover before the next build." } },
            mesocycles = new[] { new { startDate = "2026-10-05", endDate = "2026-10-11",
                intendedAdaptation = "Recover.", progressionIntent = "Maintain.", recoveryIntent = "Reduce load." } }
        });
        var saved = await CallTool(owner, "prescribe", new
        {
            weekOutline = new { startDate = "2026-10-05", endDate = "2026-10-11", order = 1, cardioCount = 1,
                strengthCount = 0, progressionIntent = "Maintain.", recoveryIntent = "Rest Tuesday.",
                substitutionIntent = "Use an indoor bike." },
            scheduledWorkouts = Array.Empty<object>(),
            recoveryDays = new[] { "2026-10-06" }
        });
        Assert.Equal("unprescribed", saved.GetProperty("days")[0].GetProperty("status").GetString());
        Assert.Equal("recovery", saved.GetProperty("days")[1].GetProperty("status").GetString());
        var macrocycle = await CallTool(owner, "get_macrocycle", new { date = "2026-10-05" });
        Assert.Equal(1, macrocycle.GetProperty("weekOutline").GetProperty("cardioCount").GetInt32());
    }

    [Fact]
    public async Task Training_summary_keeps_allocation_prescription_and_no_baseline_periods_distinct()
    {
        var clock = new MutableClock(DateTimeOffset.Parse("2026-10-05T00:00:00Z"));
        await using var host = new CoachHost(database) { Clock = clock };
        using var owner = AthleteClient(host, "allocation-adherence-owner");
        using var other = AthleteClient(host, "Allocation-adherence-owner");
        var plan = new
        {
            plannedStartDate = "2026-10-05", plannedEndDate = "2026-11-01", goalsTargetDate = "2026-11-01",
            goals = new[] { new { description = "Build endurance." } },
            mesocycles = new[]
            {
                new { startDate = "2026-10-05", endDate = "2026-10-18", intendedAdaptation = "Base.",
                    progressionIntent = "Build gradually.", recoveryIntent = "Ease off week two." },
                new { startDate = "2026-10-19", endDate = "2026-11-01", intendedAdaptation = "Build.",
                    progressionIntent = "Increase duration.", recoveryIntent = "Rest as needed." }
            }
        };
        await CallTool(owner, "set_macrocycle", plan);
        await Prescribe("2026-10-05", "2026-10-11", 1, 1,
            [new { date = "2026-10-05", modality = "Cardio", description = "Easy ride." }]);
        await Prescribe("2026-10-12", "2026-10-18", 2, 1, []);
        await Prescribe("2026-10-19", "2026-10-25", 1, 2, []);
        clock.Set(DateTimeOffset.Parse("2026-10-25T00:00:00Z"));
        using var ingest = await owner.PostAsJsonAsync("/ingest", new
        {
            version = 2,
            activityRange = new { fromDate = "2026-10-05", toDate = "2026-10-21" },
            activities = new[] { Activity(1, "05"), Activity(2, "12"), Activity(3, "19") }
        });
        ingest.EnsureSuccessStatusCode();

        var before = await Summary("2026-10-05", "2026-11-01");
        Assert.Equal(1, before.GetProperty("adherence").GetProperty("completed").GetInt32());
        var baselines = before.GetProperty("adherenceBaselines");
        var periods = baselines.GetProperty("periods");
        Assert.Equal("scheduledWorkouts", periods[0].GetProperty("baseline").GetString());
        Assert.Equal("allocation", periods[1].GetProperty("baseline").GetString());
        Assert.Equal(1, periods[1].GetProperty("agreedCardioCount").GetInt32());
        Assert.Equal(1, periods[1].GetProperty("recordedCardioCount").GetInt32());
        Assert.False(periods[2].GetProperty("hasCompleteActivityCoverage").GetBoolean());
        Assert.Equal("none", periods[3].GetProperty("baseline").GetString());
        Assert.Equal(1, baselines.GetProperty("allocation").GetProperty("agreedCardioCount").GetInt64());

        var clipped = (await Summary("2026-10-12", "2026-10-14")).GetProperty("adherenceBaselines");
        var partial = clipped.GetProperty("periods")[0];
        Assert.True(partial.GetProperty("partial").GetBoolean());
        Assert.Equal("2026-10-18", partial.GetProperty("weekEndDate").GetString());
        Assert.Equal("2026-10-14", partial.GetProperty("to").GetString());
        Assert.Equal(1, partial.GetProperty("recordedCardioCount").GetInt32());
        Assert.Equal(1, partial.GetProperty("agreedCardioCount").GetInt32());
        Assert.Equal(0, clipped.GetProperty("allocation").GetProperty("agreedCardioCount").GetInt64());

        var historical = await Summary("2026-10-05", "2026-10-18");
        await CallTool(owner, "set_macrocycle", new
        {
            plan.plannedStartDate, plan.plannedEndDate, plan.goalsTargetDate,
            goals = new[] { new { description = "Consolidate endurance." } },
            mesocycles = new[] { plan.mesocycles[0], plan.mesocycles[1] with { intendedAdaptation = "Consolidate." } },
            revisionEffectiveDate = "2026-10-25"
        });
        Assert.True(JsonElement.DeepEquals(historical, await Summary("2026-10-05", "2026-10-18")));
        var beforeReprescription = await Summary("2026-10-19", "2026-10-24");
        await Prescribe("2026-10-25", "2026-10-25", 1, 1,
            [new { date = "2026-10-25", modality = "Cardio", description = "Easy ride." }]);
        Assert.True(JsonElement.DeepEquals(beforeReprescription, await Summary("2026-10-19", "2026-10-24")));

        await Prescribe("2026-10-26", "2026-11-01", 2, 2, []);
        var beforeReplacement = await Summary("2026-10-26", "2026-10-28");
        await CallTool(owner, "set_macrocycle", new
        {
            plannedStartDate = "2026-10-29", plannedEndDate = "2026-11-08", goalsTargetDate = "2026-11-08",
            goals = new[] { new { description = "Recover before building again." } },
            mesocycles = new[] { plan.mesocycles[0] with { startDate = "2026-10-29", endDate = "2026-11-08" } },
            replacedMacrocycleStartDate = plan.plannedStartDate, stopDate = "2026-10-28"
        });
        Assert.True(JsonElement.DeepEquals(beforeReplacement, await Summary("2026-10-26", "2026-10-28")));
        var replaced = (await Summary("2026-10-26", "2026-11-01")).GetProperty("adherenceBaselines")
            .GetProperty("periods");
        Assert.Equal("2026-10-28", replaced[0].GetProperty("to").GetString());
        Assert.Equal("2026-11-01", replaced[0].GetProperty("weekEndDate").GetString());
        Assert.Equal("none", replaced[1].GetProperty("baseline").GetString());

        await Prescribe("2026-10-29", "2026-11-01", 1, 1, []);
        clock.Set(DateTimeOffset.Parse("2026-11-03T00:00:00Z"));
        using var laterIngest = await owner.PostAsJsonAsync("/ingest", new
        {
            version = 2,
            activityRange = new { fromDate = "2026-10-29", toDate = "2026-11-02" },
            activities = new[] { Activity(4, "29"), new { activityId = 5L, startTimeUtc = "2026-11-02T08:00:00Z",
                typeKey = "cycling", durationSeconds = 600 } }
        });
        laterIngest.EnsureSuccessStatusCode();
        var acrossMacrocycles = (await Summary("2026-10-05", "2026-11-02")).GetProperty("adherenceBaselines");
        Assert.Equal(2, acrossMacrocycles.GetProperty("allocation").GetProperty("agreedCardioCount").GetInt64());
        var noBaseline = acrossMacrocycles.GetProperty("periods").EnumerateArray().Last();
        Assert.Equal("none", noBaseline.GetProperty("baseline").GetString());
        Assert.Equal(1, noBaseline.GetProperty("recordedCardioCount").GetInt32());

        var isolated = await CallTool(other, "get_training_summary", new { from = "2026-10-05", to = "2026-10-25" });
        Assert.Equal("none", isolated.GetProperty("adherenceBaselines").GetProperty("periods")[0]
            .GetProperty("baseline").GetString());

        Task<JsonElement> Summary(string from, string to) =>
            CallTool(owner, "get_training_summary", new { from, to });
        Task<JsonElement> Prescribe(string startDate, string endDate, int order, int cardioCount, object[] scheduledWorkouts) =>
            CallTool(owner, "prescribe", new
            {
                weekOutline = new { startDate, endDate, order, cardioCount, strengthCount = 0,
                    progressionIntent = "Maintain.", recoveryIntent = "Easy week.", substitutionIntent = "Use an indoor bike." },
                scheduledWorkouts, recoveryDays = Array.Empty<string>()
            });
        static object Activity(long activityId, string day) =>
            new { activityId, startTimeUtc = $"2026-10-{day}T08:00:00Z", typeKey = "cycling", durationSeconds = 600 };
    }

    [Fact]
    public async Task Training_summary_matches_only_unique_Activities_on_the_prescribed_UTC_date_and_modality()
    {
        var clock = new MutableClock(DateTimeOffset.Parse("2026-10-05T00:00:00Z"));
        await using var host = new CoachHost(database) { Clock = clock };
        using var owner = AthleteClient(host, "completion-adherence-owner");
        using var other = AthleteClient(host, "Completion-adherence-owner");
        await CallTool(owner, "set_macrocycle", new
        {
            plannedStartDate = "2026-10-05", plannedEndDate = "2026-10-11", goalsTargetDate = "2026-10-11",
            goals = new[] { new { description = "Build endurance" } },
            mesocycles = new[] { new { startDate = "2026-10-05", endDate = "2026-10-11",
                intendedAdaptation = "Aerobic base.", progressionIntent = "Increase duration.", recoveryIntent = "Rest." } }
        });
        await CallTool(owner, "prescribe", new
        {
            weekOutline = new { startDate = "2026-10-05", endDate = "2026-10-11", order = 1, cardioCount = 3,
                strengthCount = 4, progressionIntent = "Increase duration.", recoveryIntent = "Rest Friday.",
                substitutionIntent = "Use the indoor bike." },
            scheduledWorkouts = new[]
            {
                Workout("05", "Cardio", "Easy ride"), Workout("05", "Strength", "Squat"),
                Workout("06", "Cardio", "Easy run"), Workout("07", "Cardio", "Intervals"),
                Workout("08", "Strength", "Deadlift"), Workout("08", "Strength", "Bench"),
                Workout("11", "Strength", "Strength circuit")
            },
            recoveryDays = new[] { "2026-10-09" }
        });
        var range = new { from = "2026-10-05", to = "2026-10-11" };
        var before = await CallTool(owner, "get_training_summary", range);
        Assert.Equal(JsonValueKind.Null, before.GetProperty("lastSyncedAt").ValueKind);
        Assert.Equal(7, before.GetProperty("adherence").GetProperty("insufficientCoverage").GetInt32());

        using var partialDay = await owner.PostAsJsonAsync("/ingest", new
        {
            version = 2,
            activityRange = new { fromDate = range.from, toDate = range.from },
            activities = Array.Empty<object>()
        });
        partialDay.EnsureSuccessStatusCode();
        clock.Set(DateTimeOffset.Parse("2026-10-12T00:00:00Z"));
        var afterPartialDay = await CallTool(owner, "get_training_summary", range);
        Assert.Equal(0, afterPartialDay.GetProperty("adherence").GetProperty("missed").GetInt32());

        using var ingested = await owner.PostAsJsonAsync("/ingest", new
        {
            version = 2,
            activityRange = new { fromDate = range.from, toDate = "2026-10-09" },
            activities = new[]
            {
                Activity(11, "05", "cycling"), Activity(12, "06", "running"), Activity(13, "06", "cycling"),
                Activity(14, "08", "strength_training"), Activity(15, "09", "running")
            }
        });
        ingested.EnsureSuccessStatusCode();

        var summary = await CallTool(owner, "get_training_summary", range);
        Assert.True(JsonElement.DeepEquals(summary, await CallTool(owner, "get_training_summary", range)));
        Assert.Equal(clock.GetUtcNow(), summary.GetProperty("lastSyncedAt").GetDateTimeOffset());
        var adherence = summary.GetProperty("adherence");
        Assert.Equal(7, adherence.GetProperty("scheduled").GetInt32());
        Assert.Equal(1, adherence.GetProperty("completed").GetInt32());
        Assert.Equal(0, adherence.GetProperty("missed").GetInt32());
        Assert.Equal(5, adherence.GetProperty("uncertain").GetInt32());
        Assert.Equal(1, adherence.GetProperty("insufficientCoverage").GetInt32());
        var evidence = adherence.GetProperty("scheduledWorkouts").EnumerateArray()
            .ToDictionary(item => item.GetProperty("scheduledWorkout").GetProperty("description").GetString()!);
        Assert.Equal(11, evidence["Easy ride"].GetProperty("activityId").GetInt64());
        Assert.Equal("multipleCandidates", evidence["Easy run"].GetProperty("status").GetString());
        Assert.Equal(2, evidence["Easy run"].GetProperty("sameDayActivityCandidates").GetInt32());
        Assert.Equal("multipleCandidates", evidence["Deadlift"].GetProperty("status").GetString());
        Assert.Equal(2, evidence["Deadlift"].GetProperty("sameDayScheduledWorkoutCandidates").GetInt32());
        Assert.Equal("multipleCandidates", evidence["Bench"].GetProperty("status").GetString());
        Assert.Equal("possibleMovedWorkout", evidence["Intervals"].GetProperty("status").GetString());
        Assert.Equal(3, evidence["Intervals"].GetProperty("otherDateActivityCandidates").GetInt32());
        Assert.Equal(JsonValueKind.Null, evidence["Intervals"].GetProperty("activityId").ValueKind);
        Assert.Equal("insufficientCoverage", evidence["Strength circuit"].GetProperty("status").GetString());
        Assert.False(evidence["Strength circuit"].GetProperty("hasCompleteActivityCoverage").GetBoolean());
        Assert.Equal(4, summary.GetProperty("modalities")[0].GetProperty("activityCount").GetInt32());

        var boundary = await CallTool(owner, "get_training_summary", range with { to = range.from });
        Assert.Equal(1, boundary.GetProperty("adherence").GetProperty("missed").GetInt32());
        var isolated = await CallTool(other, "get_training_summary", range);
        Assert.Equal(JsonValueKind.Null, isolated.GetProperty("adherence").ValueKind);

        static object Workout(string day, string modality, string description) =>
            new { date = $"2026-10-{day}", modality, description };
        static object Activity(long activityId, string day, string typeKey) =>
            new { activityId, startTimeUtc = $"2026-10-{day}T00:00:00Z", typeKey, durationSeconds = 600 };
    }

    [Fact]
    public async Task Training_summary_matches_named_workouts_across_dates_without_double_counting()
    {
        var clock = new MutableClock(DateTimeOffset.Parse("2026-10-05T00:00:00Z"));
        await using var host = new CoachHost(database) { Clock = clock };
        using var owner = AthleteClient(host, "named-workouts-owner");
        await CallTool(owner, "set_macrocycle", new
        {
            plannedStartDate = "2026-10-05", plannedEndDate = "2026-10-11", goalsTargetDate = "2026-10-11",
            goals = new[] { new { description = "Build endurance." } },
            mesocycles = new[] { new { startDate = "2026-10-05", endDate = "2026-10-11",
                intendedAdaptation = "Aerobic base.", progressionIntent = "Maintain.", recoveryIntent = "Rest." } }
        });
        var saved = await CallTool(owner, "prescribe", new
        {
            weekOutline = new { startDate = "2026-10-05", endDate = "2026-10-11", order = 1, cardioCount = 6,
                strengthCount = 0, progressionIntent = "Maintain.", recoveryIntent = "Rest where possible.",
                substitutionIntent = "Use the indoor bike." },
            scheduledWorkouts = new[]
            {
                Workout("05", "Intervals", "Bike 4x8 W41"), Workout("06", "Easy", "Bike Easy W41"),
                Workout("05", "Unnamed", null), Workout("07", "Tempo", "Bike Tempo W41"),
                Workout("08", "Repeat tempo", "Bike Tempo W41"), Workout("10", "Steady", "Bike Steady W41")
            },
            recoveryDays = new[] { "2026-10-09" }
        });
        Assert.Equal("Bike 4x8 W41", saved.GetProperty("days")[0].GetProperty("scheduledWorkouts")[0].GetProperty("name").GetString());
        clock.Set(DateTimeOffset.Parse("2026-10-12T00:00:00Z"));
        using var ingested = await owner.PostAsJsonAsync("/ingest", new
        {
            version = 2,
            activityRange = new { fromDate = "2026-10-05", toDate = "2026-10-11" },
            activities = new[]
            {
                Activity(11, "06", " bike 4X8 w41 "), Activity(12, "05", "Bike Easy W41"),
                Activity(13, "09", "Bike Tempo W41"), Activity(14, "10", "Cycling"),
                Activity(15, "07", "Bike 4x8 W41", "strength_training")
            }
        });
        ingested.EnsureSuccessStatusCode();

        var summary = await CallTool(owner, "get_training_summary", new { from = "2026-10-05", to = "2026-10-11" });
        var adherence = summary.GetProperty("adherence");
        Assert.Equal(2, adherence.GetProperty("completed").GetInt32());
        var matches = adherence.GetProperty("scheduledWorkouts").EnumerateArray()
            .ToDictionary(item => item.GetProperty("scheduledWorkout").GetProperty("description").GetString()!);
        Assert.Equal(11, matches["Intervals"].GetProperty("activityId").GetInt64());
        Assert.Equal("2026-10-06", matches["Intervals"].GetProperty("activityDate").GetString());
        Assert.Equal(12, matches["Easy"].GetProperty("activityId").GetInt64());
        Assert.Equal("2026-10-05", matches["Easy"].GetProperty("activityDate").GetString());
        Assert.Equal(JsonValueKind.Null, matches["Unnamed"].GetProperty("activityId").ValueKind);
        Assert.Equal("multipleCandidates", matches["Tempo"].GetProperty("status").GetString());
        Assert.Equal("multipleCandidates", matches["Repeat tempo"].GetProperty("status").GetString());
        Assert.Equal("unconfirmedWorkout", matches["Steady"].GetProperty("status").GetString());

        static object Workout(string day, string description, string? name) =>
            new { date = $"2026-10-{day}", modality = "Cardio", description, name };
        static object Activity(long activityId, string day, string activityName, string typeKey = "cycling") =>
            new { activityId, activityName, startTimeUtc = $"2026-10-{day}T08:00:00Z", typeKey, durationSeconds = 600 };
    }

    [Fact]
    public async Task Agreed_Macrocycle_revision_preserves_prescription_intent_until_re_prescribed()
    {
        var clock = new MutableClock(DateTimeOffset.Parse("2026-10-05T10:00:00Z"));
        await using var host = new CoachHost(database) { Clock = clock };
        using var owner = AthleteClient(host, "macrocycle-revision-owner");
        const string originalIntent = "  Start with easy volume.\nRecover after the long ride.  ";
        var original = new
        {
            plannedStartDate = "2026-10-05", plannedEndDate = "2026-10-18", goalsTargetDate = "2026-10-18",
            goals = new[] { new { description = "Build endurance" } },
            mesocycles = new[] { new { startDate = "2026-10-05", endDate = "2026-10-18",
                intendedAdaptation = "Aerobic base.", progressionIntent = originalIntent, recoveryIntent = "Rest." } },
            revisionEffectiveDate = (string?)null
        };
        await CallTool(owner, "set_macrocycle", original);
        var prescription = new
        {
            weekOutline = new { startDate = "2026-10-05", endDate = "2026-10-11", order = 1, cardioCount = 1,
                strengthCount = 0, progressionIntent = originalIntent, recoveryIntent = "Rest Friday.",
                substitutionIntent = "Use the indoor bike." },
            scheduledWorkouts = new[] { new { date = "2026-10-08", modality = "Cardio", description = "Easy ride." } },
            recoveryDays = new[] { "2026-10-06", "2026-10-09" }
        };
        await CallTool(owner, "prescribe", prescription);
        clock.Set(DateTimeOffset.Parse("2026-10-07T10:00:00Z"));
        await CallTool(owner, "update_athlete_profile", new
        {
            goals = new[] { new { description = "Improve climbing" } }, goalsTargetDate = "2026-10-18"
        });
        Assert.Equal("Build endurance", Goal((await Read("2026-10-07")).GetProperty("macrocycle")));
        var revised = original with
        {
            revisionEffectiveDate = "2026-10-07",
            goals = [new { description = "Maintain endurance" }],
            mesocycles = [original.mesocycles[0] with { endDate = "2026-10-11", intendedAdaptation = "Maintain aerobic fitness." },
                original.mesocycles[0] with { startDate = "2026-10-12", intendedAdaptation = "Build again." }]
        };
        await CallTool(owner, "set_macrocycle", revised);

        var past = await Read("2026-10-06");
        Assert.Equal("Build endurance", Goal(past.GetProperty("macrocycle")));
        Assert.Equal(originalIntent, past.GetProperty("mesocycle").GetProperty("progressionIntent").GetString());
        var future = await Read("2026-10-07");
        Assert.Equal("2026-10-07", future.GetProperty("revisionEffectiveDate").GetString());
        Assert.Equal("Maintain endurance", Goal(future.GetProperty("macrocycle")));
        Assert.Equal("Maintain aerobic fitness.", future.GetProperty("mesocycle").GetProperty("intendedAdaptation").GetString());
        Assert.Equal("Build again.", (await Read("2026-10-12")).GetProperty("mesocycle").GetProperty("intendedAdaptation").GetString());
        Assert.Equal("Build endurance", Goal(future.GetProperty("weekOutlineMacrocycle")));
        Assert.True(JsonElement.DeepEquals(past.GetProperty("weekOutline"), future.GetProperty("weekOutline")));
        await using var reopened = new CoachHost(database) { Clock = clock };
        using var reader = AthleteClient(reopened, "macrocycle-revision-owner");
        Assert.True(JsonElement.DeepEquals(future, await CallTool(reader, "get_macrocycle", new { date = "2026-10-07" })));
        using var other = AthleteClient(reopened, "Macrocycle-revision-owner");
        await Reject(revised, other);

        clock.Set(clock.GetUtcNow().AddHours(1));
        await CallTool(owner, "set_macrocycle", revised);
        Assert.True(JsonElement.DeepEquals(future, await Read("2026-10-07")));
        foreach (var invalid in new[]
        {
            revised with { revisionEffectiveDate = "2026-10-06" },
            revised with { revisionEffectiveDate = "2026-10-19" },
            revised with
            {
                mesocycles = [revised.mesocycles[0] with { endDate = "2026-10-10" },
                    revised.mesocycles[1] with { startDate = "2026-10-11" }]
            },
            revised with
            {
                plannedEndDate = "2026-10-08", goalsTargetDate = "2026-10-08",
                mesocycles = [revised.mesocycles[0] with { endDate = "2026-10-08" }]
            }
        })
            await Reject(invalid, owner);
        Assert.True(JsonElement.DeepEquals(future, await Read("2026-10-07")));
        var scheduled = await CallTool(owner, "get_scheduled_workouts", new { from = "2026-10-08", to = "2026-10-09" });
        Assert.Equal("Easy ride.", scheduled.GetProperty("days")[0].GetProperty("scheduledWorkouts")[0]
            .GetProperty("description").GetString());
        Assert.Equal("recovery", scheduled.GetProperty("days")[1].GetProperty("status").GetString());

        await CallTool(owner, "prescribe", prescription with
        {
            weekOutline = prescription.weekOutline with { startDate = "2026-10-07" },
            recoveryDays = ["2026-10-09"]
        });
        Assert.Equal(JsonValueKind.Null, (await Read("2026-10-07")).GetProperty("weekOutlineMacrocycle").ValueKind);
        Assert.True(JsonElement.DeepEquals(past.GetProperty("weekOutline"), (await Read("2026-10-06")).GetProperty("weekOutline")));

        var scheduledRevision = revised with
        {
            revisionEffectiveDate = "2026-10-12",
            goals = [new { description = "Build endurance again" }]
        };
        await CallTool(owner, "set_macrocycle", scheduledRevision);
        await Reject(scheduledRevision with { revisionEffectiveDate = "2026-10-09" }, owner);
        Assert.Equal("Maintain endurance", Goal((await Read("2026-10-11")).GetProperty("macrocycle")));
        Assert.Equal("Build endurance again", Goal((await Read("2026-10-12")).GetProperty("macrocycle")));

        Task<JsonElement> Read(string date) => CallTool(owner, "get_macrocycle", new { date });
        static string? Goal(JsonElement macrocycle) => macrocycle.GetProperty("goals")[0].GetProperty("description").GetString();
        static async Task Reject(object arguments, HttpClient client)
        {
            var result = (await Rpc(client, "tools/call", new { name = "set_macrocycle", arguments })).GetProperty("result");
            Assert.True(result.GetProperty("isError").GetBoolean());
            Assert.Empty(result.GetProperty("content").EnumerateArray());
            Assert.Equal(JsonValueKind.Null, result.GetProperty("structuredContent").GetProperty("lastSyncedAt").ValueKind);
        }
    }

    [Fact]
    public async Task Weekly_prescription_round_trips_authored_work_and_distinguishes_recovery_from_a_gap()
    {
        var savedAt = DateTimeOffset.Parse("2026-10-07T10:00:00Z");
        var clock = new MutableClock(savedAt);
        const string userId = "weekly-prescription-owner";
        const string progression = "  Keep the bike steady.\nAdd time next week.  ";
        await using var host = new CoachHost(database) { Clock = clock };
        using var owner = AthleteClient(host, userId);
        await CallTool(owner, "set_macrocycle", new
        {
            plannedStartDate = "2026-10-07", plannedEndDate = "2026-10-21", goalsTargetDate = "2026-10-21",
            goals = new[] { new { description = "Build endurance" } },
            mesocycles = new[]
            {
                new { startDate = "2026-10-07", endDate = "2026-10-18", intendedAdaptation = "Base",
                    progressionIntent = "Add easy time.", recoveryIntent = "Rest as needed." },
                new { startDate = "2026-10-19", endDate = "2026-10-21", intendedAdaptation = "Consolidate",
                    progressionIntent = "Maintain.", recoveryIntent = "Rest." }
            }
        });
        var outline = new { startDate = "2026-10-07", endDate = "2026-10-11", order = 1,
            cardioCount = 1, strengthCount = 0, progressionIntent = progression, recoveryIntent = "Agree three recovery days.",
            substitutionIntent = "Use an indoor bike if needed." };
        var prescription = new
        {
            weekOutline = outline,
            scheduledWorkouts = new[] { new { date = "2026-10-07", modality = "Cardio", description = "Bike, 55 minutes steady." } },
            recoveryDays = new[] { "2026-10-08", "2026-10-10", "2026-10-11" }
        };
        clock.Set(savedAt.AddHours(1));
        foreach (var invalid in new[]
        {
            prescription with { weekOutline = outline with { startDate = "2026-10-06" } },
            prescription with { weekOutline = outline with { endDate = "2026-10-12" } },
            prescription with { weekOutline = outline with { endDate = "2026-10-11T00:00:00" } },
            prescription with { weekOutline = outline with { order = 2 } },
            prescription with { weekOutline = outline with { cardioCount = 2 } },
            prescription with { recoveryDays = ["2026-10-07"] },
            prescription with { scheduledWorkouts = [prescription.scheduledWorkouts[0] with { description = " " }] }
        })
            await RejectPrescription(owner, invalid);
        await RejectPrescription(owner, prescription with
        {
            weekOutline = outline with { startDate = "2026-10-12", endDate = "2026-10-19", order = 2, cardioCount = 0 },
            scheduledWorkouts = [],
            recoveryDays = ["2026-10-19"]
        });

        var untouched = await CallTool(owner, "get_macrocycle", new { date = "2026-10-07" });
        Assert.Equal("absent", untouched.GetProperty("weekOutlineStatus").GetString());
        Assert.Equal(savedAt, untouched.GetProperty("lastSyncedAt").GetDateTimeOffset());
        var missing = await CallTool(owner, "get_scheduled_workouts", new { from = "2026-10-07", to = "2026-10-07" });
        Assert.Equal("unprescribed", missing.GetProperty("days")[0].GetProperty("status").GetString());

        var saved = await CallTool(owner, "prescribe", prescription);
        Assert.Equal(savedAt.AddHours(1), saved.GetProperty("lastSyncedAt").GetDateTimeOffset());

        await CallTool(owner, "prescribe", prescription with
        {
            weekOutline = outline with { startDate = "2026-10-19", endDate = "2026-10-21", order = 1, cardioCount = 0 },
            scheduledWorkouts = [],
            recoveryDays = ["2026-10-19", "2026-10-20", "2026-10-21"]
        });

        await using var reopened = new CoachHost(database) { Clock = clock };
        using var reader = AthleteClient(reopened, userId);
        var macrocycle = await CallTool(reader, "get_macrocycle", new { date = "2026-10-09" });
        Assert.Equal("present", macrocycle.GetProperty("weekOutlineStatus").GetString());
        Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(outline), macrocycle.GetProperty("weekOutline")));
        var schedule = await CallTool(reader, "get_scheduled_workouts", new { from = "2026-10-07", to = "2026-10-21" });
        Assert.Equal("Bike, 55 minutes steady.", schedule.GetProperty("days")[0]
            .GetProperty("scheduledWorkouts")[0].GetProperty("description").GetString());
        Assert.Equal("recovery", schedule.GetProperty("days")[1].GetProperty("status").GetString());
        Assert.Equal("unprescribed", schedule.GetProperty("days")[2].GetProperty("status").GetString());
        Assert.Equal("unprescribed", schedule.GetProperty("days")[5].GetProperty("status").GetString());
        Assert.Equal("2026-10-12", schedule.GetProperty("days")[5].GetProperty("date").GetString());
        Assert.Equal("2026-10-18", schedule.GetProperty("days")[5].GetProperty("throughDate").GetString());
        Assert.Equal("recovery", schedule.GetProperty("days")[8].GetProperty("status").GetString());
        Assert.Equal(savedAt.AddHours(1), schedule.GetProperty("lastSyncedAt").GetDateTimeOffset());

        using var other = AthleteClient(reopened, "Weekly-prescription-owner");
        var isolated = await CallTool(other, "get_scheduled_workouts", new { from = "2026-10-07", to = "2026-10-07" });
        Assert.Equal("unprescribed", isolated.GetProperty("days")[0].GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, isolated.GetProperty("lastSyncedAt").ValueKind);
        var emptyRange = await CallTool(other, "get_scheduled_workouts", new { from = "0001-01-01", to = "9999-12-31" });
        var gap = Assert.Single(emptyRange.GetProperty("days").EnumerateArray());
        Assert.Equal("0001-01-01", gap.GetProperty("date").GetString());
        Assert.Equal("9999-12-31", gap.GetProperty("throughDate").GetString());

        static async Task RejectPrescription(HttpClient client, object arguments)
        {
            var result = (await Rpc(client, "tools/call", new { name = "prescribe", arguments })).GetProperty("result");
            Assert.True(result.GetProperty("isError").GetBoolean());
            Assert.Empty(result.GetProperty("content").EnumerateArray());
            Assert.Equal(JsonValueKind.Null, result.GetProperty("structuredContent").GetProperty("lastSyncedAt").ValueKind);
        }
    }

    [Fact]
    public async Task Re_prescribing_under_a_Constraint_replaces_remaining_work_and_preserves_past_intent()
    {
        var clock = new MutableClock(DateTimeOffset.Parse("2026-10-05T10:00:00Z"));
        await using var host = new CoachHost(database) { Clock = clock };
        using var owner = AthleteClient(host, "re-prescription-owner");
        using var ingest = await owner.PostAsJsonAsync("/ingest", new
        {
            version = 2,
            activityRange = new { fromDate = "2026-10-05", toDate = "2026-10-05" },
            activities = new[] { new { activityId = 123L, startTimeUtc = "2026-10-05T08:00:00Z",
                activityName = "Morning ride", typeKey = "cycling", durationSeconds = 1800.0, distanceMeters = 10000.0 } }
        });
        ingest.EnsureSuccessStatusCode();
        await CallTool(owner, "update_athlete_profile", new { bodyWeightKg = 80m });
        await CallTool(owner, "set_macrocycle", new
        {
            plannedStartDate = "2026-10-05", plannedEndDate = "2026-10-18", goalsTargetDate = "2026-10-18",
            goals = new[] { new { description = "Build endurance" } },
            mesocycles = new[] { new { startDate = "2026-10-05", endDate = "2026-10-18",
                intendedAdaptation = "Aerobic base.", progressionIntent = "Build easy time.", recoveryIntent = "Rest." } }
        });
        var original = new
        {
            weekOutline = new { startDate = "2026-10-05", endDate = "2026-10-11", order = 1, cardioCount = 3,
                strengthCount = 0, progressionIntent = "Build running time.", recoveryIntent = "Rest Tuesday.",
                substitutionIntent = "Keep the easy effort when substituting." },
            scheduledWorkouts = new[] { Workout("2026-10-05", "Easy bike."), Workout("2026-10-08", "Easy run."),
                Workout("2026-10-11", "Long run.") },
            recoveryDays = new[] { "2026-10-06" }
        };
        await CallTool(owner, "prescribe", original);
        var pastOutline = await Outline("2026-10-06");
        clock.Set(DateTimeOffset.Parse("2026-10-07T10:00:00Z"));
        const string limitation = "Avoid running and use the two available evenings.";
        await CallTool(owner, "update_athlete_profile", new
        {
            constraint = new { description = limitation, validFrom = "2026-10-07T10:00:00Z", validUntil = "2026-10-14T10:00:00Z" }
        });
        var reduced = original with
        {
            weekOutline = original.weekOutline with { startDate = "2026-10-07", cardioCount = 1,
                progressionIntent = "Maintain aerobic time with one short ride.", recoveryIntent = "Rest Saturday." },
            scheduledWorkouts = [Workout("2026-10-08", "Short ride.")],
            recoveryDays = ["2026-10-10"]
        };
        await CallTool(owner, "prescribe", reduced);
        var reducedDays = (await Schedule()).GetProperty("days").EnumerateArray().ToArray();
        Assert.Equal("unprescribed", reducedDays[^1].GetProperty("status").GetString());
        Assert.Equal(new[] { "Easy bike.", "Short ride." }, Descriptions(reducedDays));
        Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(reduced.weekOutline), await Outline("2026-10-08")));

        var substituted = reduced with
        {
            weekOutline = reduced.weekOutline with { cardioCount = 2, progressionIntent = "Maintain aerobic base.",
                substitutionIntent = "Use rides on Thursday and Sunday evenings." },
            scheduledWorkouts = [Workout("2026-10-08", "Thursday easy ride."), Workout("2026-10-11", "Sunday steady ride.")]
        };
        await CallTool(owner, "prescribe", substituted);
        await CallTool(owner, "prescribe", substituted);
        var current = await Schedule();
        var days = current.GetProperty("days").EnumerateArray().ToArray();
        Assert.Equal("recovery", days[1].GetProperty("status").GetString());
        Assert.Equal(new[] { "Easy bike.", "Thursday easy ride.", "Sunday steady ride." }, Descriptions(days));
        Assert.True(JsonElement.DeepEquals(pastOutline, await Outline("2026-10-06")));
        var currentOutline = await Outline("2026-10-08");
        Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(substituted.weekOutline), currentOutline));

        clock.Set(clock.GetUtcNow().AddHours(1));
        var rejected = (await Rpc(owner, "tools/call", new { name = "prescribe", arguments = original })).GetProperty("result");
        Assert.True(rejected.GetProperty("isError").GetBoolean());
        Assert.Empty(rejected.GetProperty("content").EnumerateArray());
        Assert.True(JsonElement.DeepEquals(current, await Schedule()));
        Assert.True(JsonElement.DeepEquals(currentOutline, await Outline("2026-10-08")));

        clock.Set(DateTimeOffset.Parse("2026-10-12T10:00:00Z"));
        var nextWeek = await CallTool(owner, "get_athlete_profile");
        Assert.Equal(new[] { limitation }, ConstraintDescriptions(nextWeek));
        Assert.Equal(80m, nextWeek.GetProperty("profile").GetProperty("bodyWeightKg").GetDecimal());
        clock.Set(DateTimeOffset.Parse("2026-10-14T10:00:00Z"));
        Assert.Empty(ConstraintDescriptions(await CallTool(owner, "get_athlete_profile")));

        static ScheduledWorkoutInput Workout(string date, string description) => new(date, "Cardio", description);
        static IEnumerable<string?> Descriptions(IEnumerable<JsonElement> days) =>
            days.SelectMany(day => day.GetProperty("scheduledWorkouts").EnumerateArray())
                .Select(workout => workout.GetProperty("description").GetString());
        Task<JsonElement> Schedule() => CallTool(owner, "get_scheduled_workouts", new { from = "2026-10-05", to = "2026-10-11" });
        async Task<JsonElement> Outline(string date) =>
            (await CallTool(owner, "get_macrocycle", new { date })).GetProperty("weekOutline");
    }

    [Fact]
    public async Task Replacement_Macrocycles_preserve_intent_and_change_direction_only_after_an_agreed_stop()
    {
        var clock = new MutableClock(DateTimeOffset.Parse("2026-10-05T10:00:00Z"));
        await using var host = new CoachHost(database) { Clock = clock };
        using var owner = AthleteClient(host, "replacement-owner");
        using var other = AthleteClient(host, "Replacement-owner");
        var draft = (string start, string end) => new
        {
            plannedStartDate = start, plannedEndDate = end, goalsTargetDate = end,
            goals = new[] { new { description = "Build endurance" }, new { description = "Finish strong" } },
            mesocycles = new[] { new { startDate = start, endDate = end, intendedAdaptation = "Base",
                progressionIntent = "Add easy time.", recoveryIntent = "Rest as needed." } },
            replacedMacrocycleStartDate = (string?)null, stopDate = (string?)null
        };
        var initial = draft("2026-10-05", "2026-10-18");
        await CallTool(owner, "set_macrocycle", initial);
        await CallTool(other, "set_macrocycle", initial);
        var prescription = new
        {
            weekOutline = new { startDate = "2026-10-05", endDate = "2026-10-11", order = 1,
                cardioCount = 2, strengthCount = 0, progressionIntent = "Add easy time.",
                recoveryIntent = "Rest as needed.", substitutionIntent = "Walk indoors." },
            scheduledWorkouts = new[]
            {
                new { date = "2026-10-07", modality = "Cardio", description = "Easy bike." },
                new { date = "2026-10-10", modality = "Cardio", description = "Easy walk." }
            },
            recoveryDays = new[] { "2026-10-08", "2026-10-11" }
        };
        await CallTool(owner, "prescribe", prescription);
        await CallTool(other, "prescribe", prescription);
        await CallTool(owner, "prescribe", prescription with
        {
            weekOutline = prescription.weekOutline with
            {
                startDate = "2026-10-12", endDate = "2026-10-18", order = 2, cardioCount = 1
            },
            scheduledWorkouts = [prescription.scheduledWorkouts[0] with { date = "2026-10-13" }],
            recoveryDays = []
        });
        var old = await Read(owner, "2026-10-05");
        var scheduled = await Schedule(owner);
        var later = await CallTool(owner, "set_macrocycle", draft("2026-10-20", "2026-10-25"));
        Assert.Equal("future", later.GetProperty("status").GetString());
        Assert.True(JsonElement.DeepEquals(old, await Read(owner, "2026-10-05")));
        Assert.True(JsonElement.DeepEquals(scheduled, await Schedule(owner)));

        clock.Set(DateTimeOffset.Parse("2026-10-08T10:00:00Z"));
        foreach (var invalid in new[]
        {
            draft("2026-10-09", "2026-10-15") with { stopDate = "2026-10-08" },
            draft("2026-10-09", "2026-10-15") with { replacedMacrocycleStartDate = "2026-10-05",
                stopDate = "2026-10-08", goalsTargetDate = "2026-10-16" },
            draft("2026-10-09", "2026-10-20") with { replacedMacrocycleStartDate = "2026-10-05", stopDate = "2026-10-08" },
            draft("2026-10-08", "2026-10-15") with { replacedMacrocycleStartDate = "2026-10-05", stopDate = "2026-10-08" },
            draft("2026-10-09", "2026-10-15") with { replacedMacrocycleStartDate = "2026-10-05", stopDate = "2026-10-04" }
        })
        {
            var response = (await Rpc(owner, "tools/call", new { name = "set_macrocycle", arguments = invalid }))
                .GetProperty("result");
            Assert.True(response.GetProperty("isError").GetBoolean());
            Assert.Empty(response.GetProperty("content").EnumerateArray());
            Assert.Equal(JsonValueKind.Null, response.GetProperty("structuredContent").GetProperty("lastSyncedAt").ValueKind);
            var unchanged = await Read(owner, "2026-10-09");
            Assert.True(JsonElement.DeepEquals(old.GetProperty("macrocycle"), unchanged.GetProperty("macrocycle")));
            Assert.Equal(old.GetProperty("lastSyncedAt").GetDateTimeOffset(), unchanged.GetProperty("lastSyncedAt").GetDateTimeOffset());
            Assert.Equal("noEffectiveMacrocycle", (await Read(owner, "2026-10-19")).GetProperty("status").GetString());
            Assert.True(JsonElement.DeepEquals(scheduled, await Schedule(owner)));
        }

        var replacement = draft("2026-10-10", "2026-10-15") with
        {
            replacedMacrocycleStartDate = "2026-10-05", stopDate = "2026-10-08"
        };
        await CallTool(owner, "set_macrocycle", replacement);
        var stopped = await Read(owner, "2026-10-08");
        Assert.Equal("current", stopped.GetProperty("status").GetString());
        Assert.Equal("2026-10-08", stopped.GetProperty("effectiveEndDate").GetString());
        Assert.Equal("2026-10-08", stopped.GetProperty("macrocycle").GetProperty("stopDate").GetString());
        Assert.Equal("2026-10-08", stopped.GetProperty("weekEndDate").GetString());
        foreach (var property in old.GetProperty("macrocycle").EnumerateObject().Where(property => property.Name != "stopDate"))
            Assert.True(JsonElement.DeepEquals(property.Value, stopped.GetProperty("macrocycle").GetProperty(property.Name)), property.Name);

        clock.Set(DateTimeOffset.Parse("2026-10-10T10:00:00Z"));
        Assert.Equal("historical", (await Read(owner, "2026-10-07")).GetProperty("status").GetString());
        Assert.Equal("noEffectiveMacrocycle", (await Read(owner, "2026-10-09")).GetProperty("status").GetString());
        var current = await Read(owner, "2026-10-10");
        Assert.Equal("current", current.GetProperty("status").GetString());
        Assert.Equal("2026-10-10", current.GetProperty("effectiveStartDate").GetString());
        Assert.Equal("2026-10-10", current.GetProperty("weekStartDate").GetString());
        Assert.Equal("absent", current.GetProperty("weekOutlineStatus").GetString());
        Assert.Equal(stopped.GetProperty("lastSyncedAt").GetDateTimeOffset(), current.GetProperty("lastSyncedAt").GetDateTimeOffset());
        Assert.Equal(DateTimeOffset.Parse("2026-10-08T10:00:00Z"), current.GetProperty("lastSyncedAt").GetDateTimeOffset());
        var staleApproval = (await Rpc(owner, "tools/call", new
        {
            name = "set_macrocycle",
            arguments = draft("2026-10-14", "2026-10-18") with
            {
                replacedMacrocycleStartDate = "2026-10-05", stopDate = "2026-10-13"
            }
        })).GetProperty("result");
        Assert.True(staleApproval.GetProperty("isError").GetBoolean());
        var lastDay = await Read(owner, "2026-10-15");
        Assert.Equal("2026-10-15", lastDay.GetProperty("weekEndDate").GetString());
        Assert.True(JsonElement.DeepEquals(current.GetProperty("macrocycle"), lastDay.GetProperty("macrocycle")));
        Assert.Equal("noEffectiveMacrocycle", (await Read(owner, "2026-10-16")).GetProperty("status").GetString());
        Assert.True(JsonElement.DeepEquals(later, await Read(owner, "2026-10-20")));
        Assert.Equal("2026-10-18", (await Read(other, "2026-10-10")).GetProperty("effectiveEndDate").GetString());
        var days = (await Schedule(owner)).GetProperty("days");
        Assert.Equal("scheduled", days[0].GetProperty("status").GetString());
        Assert.Equal("recovery", days[1].GetProperty("status").GetString());
        Assert.Equal("unprescribed", days[2].GetProperty("status").GetString());
        Assert.Equal("2026-10-11", days[2].GetProperty("throughDate").GetString());
        Assert.Equal(2, stopped.GetProperty("weekOutline").GetProperty("cardioCount").GetInt32());
        var retired = Assert.Single((await Schedule(owner, true)).GetProperty("retiredWeeks").EnumerateArray());
        Assert.Equal("2026-10-05", retired.GetProperty("macrocycleStartDate").GetString());
        Assert.Equal("2026-10-09", retired.GetProperty("from").GetString());
        Assert.Equal("2026-10-11", retired.GetProperty("to").GetString());
        Assert.Equal("2026-10-05", retired.GetProperty("weekOutline").GetProperty("startDate").GetString());
        Assert.Equal(2, retired.GetProperty("weekOutline").GetProperty("cardioCount").GetInt32());
        Assert.Equal("Easy walk.", retired.GetProperty("scheduledWorkouts")[0].GetProperty("description").GetString());
        Assert.Equal("2026-10-11", retired.GetProperty("recoveryDays")[0].GetString());
        Assert.Empty((await Schedule(other, true)).GetProperty("retiredWeeks").EnumerateArray());
        var replacementDates = await CallTool(owner, "get_scheduled_workouts", new
        {
            from = "2026-10-10", to = "2026-10-11", includeRetired = true
        });
        Assert.Equal("unprescribed", replacementDates.GetProperty("days")[0].GetProperty("status").GetString());
        Assert.Single(replacementDates.GetProperty("retiredWeeks").EnumerateArray());
        var futureWeek = await CallTool(owner, "get_scheduled_workouts", new
        {
            from = "2026-10-12", to = "2026-10-18", includeRetired = true
        });
        Assert.Equal("unprescribed", Assert.Single(futureWeek.GetProperty("days").EnumerateArray())
            .GetProperty("status").GetString());
        Assert.Equal("2026-10-12", Assert.Single(futureWeek.GetProperty("retiredWeeks").EnumerateArray())
            .GetProperty("from").GetString());

        await CallTool(owner, "prescribe", prescription with
        {
            weekOutline = prescription.weekOutline with { startDate = "2026-10-10", cardioCount = 1 },
            scheduledWorkouts = [prescription.scheduledWorkouts[1] with { description = "New direction." }],
            recoveryDays = ["2026-10-11"]
        });
        var withNewWork = await CallTool(owner, "get_scheduled_workouts", new
        {
            from = "2026-10-10", to = "2026-10-10", includeRetired = true
        });
        Assert.Equal("New direction.", withNewWork.GetProperty("days")[0]
            .GetProperty("scheduledWorkouts")[0].GetProperty("description").GetString());
        Assert.Equal("Easy walk.", withNewWork.GetProperty("retiredWeeks")[0]
            .GetProperty("scheduledWorkouts")[0].GetProperty("description").GetString());

        static Task<JsonElement> Read(HttpClient client, string date) => CallTool(client, "get_macrocycle", new { date });
        static Task<JsonElement> Schedule(HttpClient client, bool includeRetired = false) =>
            CallTool(client, "get_scheduled_workouts", new { from = "2026-10-07", to = "2026-10-11", includeRetired });
    }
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
