namespace OakShore.Coach.Domain;

public sealed record WeekOutline(DateOnly StartDate, DateOnly EndDate, int Order,
    int CardioCount, int StrengthCount, string ProgressionIntent, string RecoveryIntent, string SubstitutionIntent)
{
    internal bool Contains(DateOnly date) => StartDate <= date && date <= EndDate;
}

public sealed record ScheduledWorkout(DateOnly Date, string Modality, string Description, string? Name = null);

public sealed record Microcycle(WeekOutline WeekOutline, IReadOnlyList<ScheduledWorkout> ScheduledWorkouts,
    IReadOnlyList<DateOnly> RecoveryDays, DateOnly? WeekOutlineThrough = null, int MacrocycleRevisionIndex = 0,
    DateOnly? RetiredFrom = null, bool OutlineOnly = false)
{
    internal DateOnly EffectiveEndDate => WeekOutlineThrough ?? WeekOutline.EndDate;

    // Truncation can remove every workout. Keep the agreed baseline, including older zero-allocation weeks.
    internal bool UsesAllocation => OutlineOnly || (WeekOutline.CardioCount == 0 && WeekOutline.StrengthCount == 0);

    internal bool Covers(DateOnly date) => RetiredFrom is null && WeekOutline.StartDate <= date && date <= EffectiveEndDate;

    internal Microcycle PreserveBefore(DateOnly date) => this with
    {
        // Keep the original allocation and prose for historical readback.
        WeekOutlineThrough = date.AddDays(-1),
        ScheduledWorkouts = ScheduledWorkouts.Where(workout => workout.Date < date).ToArray(),
        RecoveryDays = RecoveryDays.Where(day => day < date).ToArray()
    };

    internal void ValidateWork()
    {
        var outline = WeekOutline;
        if (outline.StartDate > outline.EndDate || outline.Order < 1)
            throw new ArgumentException("Provide ordered WeekOutline dates and a positive order.");
        if (string.IsNullOrWhiteSpace(outline.ProgressionIntent) || string.IsNullOrWhiteSpace(outline.RecoveryIntent)
            || string.IsNullOrWhiteSpace(outline.SubstitutionIntent))
            throw new ArgumentException("Provide progression, recovery and substitution prose for the WeekOutline.");
        if (outline.CardioCount < 0 || outline.StrengthCount < 0)
            throw new ArgumentException("WeekOutline modality counts must be nonnegative.");
        if (ScheduledWorkouts.Any(workout => !outline.Contains(workout.Date)
            || (workout.Modality != "Cardio" && workout.Modality != "Strength")
            || string.IsNullOrWhiteSpace(workout.Description)))
            throw new ArgumentException("Each ScheduledWorkout requires a date within the WeekOutline, a Cardio or Strength modality, and a description.");
        if (ScheduledWorkouts.Any(workout => workout.Name is { } name
            && (string.IsNullOrWhiteSpace(name) || name.Length > 500)))
            throw new ArgumentException("A ScheduledWorkout name must be 1 to 500 nonblank characters.");
        if (ScheduledWorkouts.Count > 0
            && (outline.CardioCount != ScheduledWorkouts.Count(workout => workout.Modality == "Cardio")
                || outline.StrengthCount != ScheduledWorkouts.Count(workout => workout.Modality == "Strength")))
            throw new ArgumentException("ScheduledWorkouts must match the WeekOutline's modality counts.");
        if (RecoveryDays.Any(date => !outline.Contains(date)) || RecoveryDays.Distinct().Count() != RecoveryDays.Count
            || ScheduledWorkouts.Any(workout => RecoveryDays.Contains(workout.Date)))
            throw new ArgumentException("Recovery days must be distinct dates within the WeekOutline without ScheduledWorkouts.");
    }
}

public sealed record ScheduledWorkoutsDay(DateOnly Date, string Status, IReadOnlyList<ScheduledWorkout> ScheduledWorkouts,
    DateOnly? ThroughDate = null);

public sealed record RetiredWeek(DateOnly MacrocycleStartDate, DateOnly From, DateOnly To, WeekOutline WeekOutline,
    IReadOnlyList<ScheduledWorkout> ScheduledWorkouts, IReadOnlyList<DateOnly> RecoveryDays);

public sealed record ScheduledWorkoutsResponse(DateOnly From, DateOnly To, IReadOnlyList<ScheduledWorkoutsDay> Days,
    DateTimeOffset? LastSyncedAt, IReadOnlyList<RetiredWeek>? RetiredWeeks = null)
{
    internal static ScheduledWorkoutsResponse ForRange(DateOnly from, DateOnly to, IEnumerable<Microcycle> microcycles,
        DateTimeOffset? lastSyncedAt)
    {
        var weeks = microcycles.ToArray();
        var workouts = weeks.SelectMany(week => week.ScheduledWorkouts).ToLookup(workout => workout.Date);
        var recoveryDays = weeks.SelectMany(week => week.RecoveryDays).ToHashSet();
        var dates = workouts.Select(group => group.Key).Concat(recoveryDays)
            .Where(date => from <= date && date <= to).Order();
        var days = new List<ScheduledWorkoutsDay>();
        var nextDay = from.DayNumber;
        foreach (var date in dates)
        {
            AddGap(nextDay, date.DayNumber - 1);
            var work = workouts[date].ToArray();
            days.Add(new(date, work.Length > 0 ? "scheduled" : "recovery", work));
            nextDay = date.DayNumber + 1;
        }
        AddGap(nextDay, to.DayNumber);
        return new(from, to, days, lastSyncedAt);

        void AddGap(int start, int end)
        {
            if (start <= end)
                days.Add(new(DateOnly.FromDayNumber(start), "unprescribed", [],
                    start == end ? null : DateOnly.FromDayNumber(end)));
        }
    }
}
