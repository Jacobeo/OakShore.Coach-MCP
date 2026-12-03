using System.ComponentModel;
using System.Text.Json;
using OakShore.Coach.Domain;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace OakShore.Coach.Api;

[McpServerToolType]
public sealed class AthleteProfileTools(AthleteProfileService profiles, SyncStatusService syncStatus,
    TrainingSummaryService trainingSummary, CurrentFormService currentForm, IHttpContextAccessor context)
{
    [McpServerTool(Name = "get_current_form", ReadOnly = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(CurrentForm))]
    [Description("Read stored current form with observation dates, evidence coverage and sync freshness. Garmin's weekly TrainingLoad against its tunnel describes load progression. Strength TrainingLoad counts working ExerciseSets. Sleep duration is an upper bound on a fragmented night. Garmin's dated six-week VO2max trend can be flat during strength-focused Mesocycles. Ranges include the current UTC date.")]
    public async Task<CallToolResult> GetCurrentForm(CancellationToken cancellationToken)
    {
        var userId = context.HttpContext!.User.FindFirst("sub")!.Value;
        var response = await currentForm.GetAsync(userId, cancellationToken);
        return new CallToolResult
        {
            Content = [],
            StructuredContent = JsonSerializer.SerializeToElement(response, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        };
    }

    [McpServerTool(Name = "get_training_summary", ReadOnly = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(TrainingSummary))]
    [Description("Read recorded Activity totals by modality, Cardio times by SportProfile revision, up to 20 recent Activity strength details, per-Exercise estimated strength trends and sync coverage for inclusive UTC dates. Coverage describes delivered ActivityRanges. SportProfile times date the observed boundaries. Trends sample the requested range. Follow nextExerciseOffset for more Exercises.")]
    public async Task<CallToolResult> GetTrainingSummary(
        [Description("First date, inclusive, in UTC as YYYY-MM-DD.")] string from,
        [Description("Last date, inclusive, in UTC as YYYY-MM-DD.")] string to,
        CancellationToken cancellationToken,
        [Description("Offset into Exercises ordered by category and name. Start at zero, then use nextExerciseOffset.")] int exerciseOffset = 0)
    {
        (DateOnly From, DateOnly To) dates;
        try
        {
            dates = new ActivityRange(from, to).Validate();
        }
        catch (ArgumentException)
        {
            return Error("Use YYYY-MM-DD dates with from no later than to.");
        }
        if (exerciseOffset < 0)
            return Error("exerciseOffset must be nonnegative.");
        var userId = context.HttpContext!.User.FindFirst("sub")!.Value;
        var response = await trainingSummary.GetAsync(userId, dates.From, dates.To, exerciseOffset, cancellationToken);
        return new CallToolResult
        {
            Content = [],
            StructuredContent = JsonSerializer.SerializeToElement(response, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        };
    }

    [McpServerTool(Name = "get_sync_status", ReadOnly = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(SyncStatusResponse))]
    [Description("Read stored record counts, last sync times, the most recent Activity summary including its stored ExerciseSets or HeartRateZone times, and which kinds of daily record the latest synced day holds.")]
    public async Task<CallToolResult> GetSyncStatus(CancellationToken cancellationToken)
    {
        var userId = context.HttpContext!.User.FindFirst("sub")!.Value;
        var response = await syncStatus.GetAsync(userId, cancellationToken);
        return new CallToolResult
        {
            Content = [],
            StructuredContent = JsonSerializer.SerializeToElement(response, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        };
    }

    [McpServerTool(Name = "get_athlete_profile", ReadOnly = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(AthleteProfileResponse))]
    [Description("Read saved AthleteProfile facts, prioritized Goals, active Constraints, and when they were last synced.")]
    public async Task<CallToolResult> GetAthleteProfile(CancellationToken cancellationToken)
    {
        var userId = context.HttpContext!.User.FindFirst("sub")!.Value;
        var response = await profiles.GetAsync(userId, cancellationToken);
        return Result(response);
    }

    [McpServerTool(Name = "update_athlete_profile", ReadOnly = false, Destructive = false, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(AthleteProfileResponse))]
    [Description("Save supplied AthleteProfile facts or add a temporary Constraint; return saved values and added Constraints.")]
    public async Task<CallToolResult> UpdateAthleteProfile(
        CancellationToken cancellationToken,
        [Description("Positive kilograms, at most one decimal place.")] decimal? bodyWeightKg = null,
        [Description("Available equipment as a free-text list; an empty list clears it.")] IReadOnlyList<string?>? availableEquipment = null,
        [Description("Intended training frequency, 1 to 21 times per week.")] int? intendedTrainingFrequencyPerWeek = null,
        [Description("Intended training duration, 1 to 1440 minutes.")] int? intendedTrainingDurationMinutes = null,
        [Description("Lasting limitations as a free-text list; an empty list clears it.")] IReadOnlyList<string?>? lastingLimitations = null,
        [Description("Goals in priority order, highest first; an empty list clears them.")] IReadOnlyList<GoalInput?>? goals = null,
        [Description("One shared target date for the Goals in YYYY-MM-DD, today or later (UTC).")] string? goalsTargetDate = null,
        [Description("Add a Constraint with description, validFrom and validUntil as UTC timestamps ending in Z. Start is inclusive; end is exclusive.")] ConstraintInput? constraint = null)
    {
        try
        {
            return Result(await profiles.UpdateAsync(new AthleteProfileChange(bodyWeightKg, availableEquipment,
                intendedTrainingFrequencyPerWeek, intendedTrainingDurationMinutes, lastingLimitations,
                goals, goalsTargetDate, Constraint: constraint), cancellationToken));
        }
        catch (ArgumentException error)
        {
            return Error(error.Message);
        }
    }

    private static CallToolResult Error(string error) => new()
    {
        IsError = true, Content = [],
        StructuredContent = JsonSerializer.SerializeToElement(new { error, lastSyncedAt = (DateTimeOffset?)null })
    };

    private static CallToolResult Result(AthleteProfileResponse response)
    {
        return new CallToolResult
        {
            Content = [],
            StructuredContent = JsonSerializer.SerializeToElement(response, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        };
    }
}
