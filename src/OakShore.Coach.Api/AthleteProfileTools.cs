using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using OakShore.Coach.Domain;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace OakShore.Coach.Api;

[McpServerToolType]
public sealed class AthleteProfileTools(AthleteProfileService profiles, SyncStatusService syncStatus,
    TrainingSummaryService trainingSummary, CurrentFormService currentForm, MacrocycleService macrocycles, IHttpContextAccessor context)
{
    [McpServerTool(Name = "get_macrocycle", ReadOnly = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(MacrocycleResponse))]
    [Description("Read the saved Macrocycle intent effective on a date, its planned and effective dates, prioritized Goals and Mesocycles, and where the date falls within the Mesocycle. Returns the WeekOutline when present and weekOutlineMacrocycle when its prescription retains an earlier Macrocycle intent.")]
    public async Task<CallToolResult> GetMacrocycle(CancellationToken cancellationToken,
        [Description("Date as YYYY-MM-DD. Defaults to today in UTC.")] string? date = null)
    {
        try
        {
            var requestedDate = date is null ? (DateOnly?)null : ParseDate(date, nameof(date));
            var userId = context.HttpContext!.User.FindFirst("sub")!.Value;
            return Result(await macrocycles.GetAsync(userId, requestedDate, cancellationToken));
        }
        catch (ArgumentException error)
        {
            return Error(error.Message);
        }
    }

    [McpServerTool(Name = "set_macrocycle", ReadOnly = false, Destructive = false, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(MacrocycleResponse))]
    [Description("Save a Macrocycle creation, structural revision, or early replacement after the athlete agrees to the structure. Propose a revision when a Constraint, recent training, or a prolonged gap changes what is realistic. Wait for agreement before saving. To revise the same Macrocycle, supply its original plannedStartDate, the full revised structure, and revisionEffectiveDate. Prescriptions that still fit keep their original intent. To replace a Macrocycle early, identify the existing Macrocycle and supply its agreed stop date.")]
    public async Task<CallToolResult> SetMacrocycle(
        [Description("First planned date, inclusive, as YYYY-MM-DD.")] string plannedStartDate,
        [Description("Last planned date, inclusive, as YYYY-MM-DD. Equals goalsTargetDate.")] string plannedEndDate,
        [Description("Shared Goal deadline as YYYY-MM-DD.")] string goalsTargetDate,
        [Description("Authored Goals in priority order, highest first.")] IReadOnlyList<Goal> goals,
        [Description("Authored Mesocycles in date order, with inclusive YYYY-MM-DD dates and adaptation, progression and recovery prose.")] IReadOnlyList<MesocycleInput?> mesocycles,
        CancellationToken cancellationToken,
        [Description("For an agreed early replacement only, the planned start date of the Macrocycle to stop, as YYYY-MM-DD. Required with stopDate.")] string? replacedMacrocycleStartDate = null,
        [Description("For an agreed early replacement only, the last effective date of the existing Macrocycle as YYYY-MM-DD. Must precede the new plannedStartDate.")] string? stopDate = null,
        [Description("For an agreed revision only, the first date the revised structure applies, as YYYY-MM-DD. Must be today UTC or later, within the existing and revised Macrocycle, and no earlier than the latest agreed revision.")] string? revisionEffectiveDate = null)
    {
        try
        {
            var macrocycle = new Macrocycle(ParseDate(plannedStartDate, nameof(plannedStartDate)),
                ParseDate(plannedEndDate, nameof(plannedEndDate)), ParseDate(goalsTargetDate, nameof(goalsTargetDate)),
                goals, mesocycles?.Select(item => item is null
                    ? throw new ArgumentException("Each Mesocycle must be an outline.")
                    : new Mesocycle(ParseDate(item.StartDate, "Mesocycle startDate"),
                        ParseDate(item.EndDate, "Mesocycle endDate"),
                        item.IntendedAdaptation, item.ProgressionIntent, item.RecoveryIntent)).ToArray() ?? []);
            var userId = context.HttpContext!.User.FindFirst("sub")!.Value;
            if ((replacedMacrocycleStartDate is null) != (stopDate is null))
                throw new ArgumentException("Provide both replacedMacrocycleStartDate and stopDate for an early replacement.");
            var stop = stopDate is null ? null : new MacrocycleStop(
                ParseDate(replacedMacrocycleStartDate, nameof(replacedMacrocycleStartDate)), ParseDate(stopDate, nameof(stopDate)));
            var revisionDate = revisionEffectiveDate is null ? (DateOnly?)null
                : ParseDate(revisionEffectiveDate, nameof(revisionEffectiveDate));
            return Result(await macrocycles.SetAsync(userId, macrocycle, stop, revisionDate, cancellationToken));
        }
        catch (ArgumentException error)
        {
            return Error(error.Message);
        }
    }

    [McpServerTool(Name = "prescribe", ReadOnly = false, Destructive = false, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(ScheduledWorkoutsResponse))]
    [Description("Save the agreed client-authored WeekOutline and any ScheduledWorkouts and recovery days when the athlete asks to save or revise the week. Read active Constraints with get_athlete_profile and the Mesocycle intent with get_macrocycle before authoring the work. Save any agreed temporary Constraint and its validity period with update_athlete_profile. Macrocycle creation and structural changes require agreement through their own workflow.")]
    public async Task<CallToolResult> Prescribe(
        [Description("Authored WeekOutline with inclusive YYYY-MM-DD dates, week order within its Mesocycle, Cardio and Strength workout counts for the submitted dates, and progression, recovery and substitution prose. For an existing prescription, start on the first date to replace (today UTC or later) and end on the final date of the effective week. An initial WeekOutline can start on revisionEffectiveDate when revised Macrocycle intent takes effect midweek. Earlier intent and work are retained.")] WeekOutlineInput? weekOutline,
        [Description("Authored ScheduledWorkouts, each with a YYYY-MM-DD date, Cardio or Strength modality, a short distinct name to copy to the recorded Garmin Activity, and a description. Use an empty list to save the agreed allocation without individual workouts.")] IReadOnlyList<ScheduledWorkoutInput?>? scheduledWorkouts,
        [Description("Explicit recovery dates as YYYY-MM-DD. Dates without a ScheduledWorkout or explicit recovery remain unprescribed.")] IReadOnlyList<string?>? recoveryDays,
        CancellationToken cancellationToken)
    {
        try
        {
            if (weekOutline is null || weekOutline.Order is null || weekOutline.CardioCount is null || weekOutline.StrengthCount is null
                || scheduledWorkouts is null || recoveryDays is null)
                throw new ArgumentException("Provide a WeekOutline with its order and both modality counts, ScheduledWorkouts, and recovery days.");
            var outline = new WeekOutline(ParseDate(weekOutline.StartDate, "WeekOutline startDate"),
                ParseDate(weekOutline.EndDate, "WeekOutline endDate"), weekOutline.Order.Value,
                weekOutline.CardioCount.Value, weekOutline.StrengthCount.Value, weekOutline.ProgressionIntent,
                weekOutline.RecoveryIntent, weekOutline.SubstitutionIntent);
            var workouts = scheduledWorkouts.Select(item => item is null
                ? throw new ArgumentException("Provide a description of each ScheduledWorkout.")
                : new ScheduledWorkout(ParseDate(item.Date, "ScheduledWorkout date"), item.Modality, item.Description, item.Name)).ToArray();
            var microcycle = new Microcycle(outline, workouts, recoveryDays.Select(date => ParseDate(date, "Recovery date")).ToArray());
            var userId = context.HttpContext!.User.FindFirst("sub")!.Value;
            return Result(await macrocycles.PrescribeAsync(userId, microcycle, cancellationToken));
        }
        catch (ArgumentException error)
        {
            return Error(error.Message);
        }
    }

    [McpServerTool(Name = "get_scheduled_workouts", ReadOnly = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(ScheduledWorkoutsResponse))]
    [Description("Read the ScheduledWorkouts for inclusive dates. Results distinguish scheduled work, agreed recovery, and unprescribed dates. Gaps spanning several days include an inclusive throughDate. Set from and to to the same date for today's work.")]
    public async Task<CallToolResult> GetScheduledWorkouts(
        [Description("First date, inclusive, as YYYY-MM-DD.")] string from,
        [Description("Last date, inclusive, as YYYY-MM-DD.")] string to,
        CancellationToken cancellationToken,
        [Description("Include the full retired portion of each overlapping WeekOutline, with its ScheduledWorkouts, in a separate history list.")] bool includeRetired = false)
    {
        try
        {
            var first = ParseDate(from, nameof(from));
            var last = ParseDate(to, nameof(to));
            if (first > last)
                throw new ArgumentException("from must be no later than to.");
            var userId = context.HttpContext!.User.FindFirst("sub")!.Value;
            return Result(await macrocycles.GetScheduledWorkoutsAsync(userId, first, last, cancellationToken, includeRetired));
        }
        catch (ArgumentException error)
        {
            return Error(error.Message);
        }
    }

    private static DateOnly ParseDate(string? value, string name) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new ArgumentException($"{name} must be a YYYY-MM-DD date.");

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
    [Description("Read recorded Activity totals by modality, Cardio times by SportProfile revision, recent Activity strength details, per-Exercise estimated strength trends and sync coverage for inclusive UTC dates. Includes ScheduledWorkout completion and WeekOutline allocation comparisons. To review a move, include both dates. A unique name and modality match can link a workout to a recorded Activity on another date, shown in activityDate. Adherence periods identify prescribed, outline-only and no-baseline dates. Allocation totals assess full weeks with complete Activity coverage. Partial weeks show the original allocation and the recorded counts for the compared dates. Follow nextExerciseOffset for more Exercises.")]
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

    [McpServerTool(Name = "get_activity", ReadOnly = true, OpenWorld = false,
        UseStructuredContent = true, OutputSchemaType = typeof(ActivityResponse))]
    [Description("Read one recorded Activity by ID, including elapsed and moving seconds, average speed in metres per second, average and measured peak heart rate in beats per minute, and when the Activity was last synced.")]
    public async Task<CallToolResult> GetActivity(
        [Description("Positive Garmin Activity ID.")] long activityId, CancellationToken cancellationToken)
    {
        if (activityId <= 0)
            return Error("ActivityId must be positive.");
        var userId = context.HttpContext!.User.FindFirst("sub")!.Value;
        return Result(await syncStatus.GetActivityAsync(userId, activityId, cancellationToken));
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

    private static CallToolResult Result<T>(T response)
    {
        return new CallToolResult
        {
            Content = [],
            StructuredContent = JsonSerializer.SerializeToElement(response, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        };
    }
}

public sealed record MesocycleInput(string StartDate, string EndDate, string IntendedAdaptation,
    string ProgressionIntent, string RecoveryIntent);

public sealed record WeekOutlineInput(string StartDate, string EndDate, int? Order, int? CardioCount,
    int? StrengthCount, string ProgressionIntent, string RecoveryIntent, string SubstitutionIntent);

public sealed record ScheduledWorkoutInput(string Date, string Modality, string Description, string? Name = null);
