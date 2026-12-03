namespace OakShore.Coach.Domain;

public sealed record CurrentForm(DateOnly AsOfDate, SystemicLoad SystemicLoad, StrengthLoad StrengthLoad,
    SleepDuration Sleep, VO2maxSummary DatedVO2max, DateTimeOffset? LastSyncedAt);

public sealed record SystemicLoad(DateOnly? ObservationDate, int? WeeklyTrainingLoad, int? LoadTunnelMin,
    int? LoadTunnelMax, string? Status, string Evidence, bool? IsStale, string Interpretation,
    DateTimeOffset? LastSyncedAt);

public sealed record StrengthLoad(DateOnly SevenDaysFrom, DateOnly FourWeeksFrom, DateOnly Through,
    int WorkingExerciseSetsLastSevenDays, decimal WorkingExerciseSetsFourWeekWeeklyAverage,
    int SyncedDaysLastSevenDays, int SyncedDaysLastFourWeeks, int StrengthActivitiesWithoutExerciseSets,
    string Interpretation, DateTimeOffset? LastSyncedAt);

public sealed record StrengthActivitySets(DateTimeOffset StartTimeUtc, int? WorkingExerciseSets);

public sealed record SleepDuration(DateOnly SevenDaysFrom, DateOnly LastNightDate, int? LastNightMinutes,
    string LastNightEvidence, double? AverageMinutes, int NightsRecorded, int NightsWithDuration,
    string Interpretation, DateTimeOffset? LastSyncedAt);

public sealed record SleepNightDuration(DateOnly CalendarDate, int? SleepMinutes);

public sealed record VO2maxSummary(DateOnly From, DateOnly Through, IReadOnlyList<VO2maxTrend> Trends,
    string Interpretation, DateTimeOffset? LastSyncedAt);

public sealed record VO2maxTrend(string Sport, DateOnly LatestEstimateDate, IReadOnlyList<VO2maxPoint> Estimates,
    string Evidence);

public sealed record VO2maxPoint(DateOnly CalendarDate, double MlPerKgMin);

public sealed record VO2maxObservationDate(string Sport, DateOnly CalendarDate);

public sealed record CurrentFormDates(DateTimeOffset Now)
{
    public DateOnly Today => DateOnly.FromDateTime(Now.UtcDateTime);
    public DateOnly SevenDaysFrom => Today.AddDays(-6);
    public DateOnly FourWeeksFrom => Today.AddDays(-27);
    public DateOnly SixWeeksFrom => Today.AddDays(-41);
}

public sealed record CurrentFormRecords(TrainingLoad? Load, DateTimeOffset? DailyFormLastSyncedAt,
    IReadOnlyList<StrengthActivitySets> StrengthActivities, IReadOnlyList<SyncedActivityRange> ActivityRanges,
    DateTimeOffset? ActivityLastSyncedAt, IReadOnlyList<SleepNightDuration> SleepNights,
    DateTimeOffset? SleepLastSyncedAt, IReadOnlyList<VO2max> VO2maxEstimates,
    IReadOnlyList<VO2maxObservationDate> LatestVO2maxDates);

public interface ICurrentFormRepository
{
    Task<CurrentFormRecords> ReadAsync(string userId, CurrentFormDates dates, CancellationToken cancellationToken);
}

public sealed class CurrentFormService(ICurrentFormRepository repository, TimeProvider clock)
{
    private const string LoadInterpretation = "Garmin's weekly TrainingLoad against its tunnel describes load progression.";

    public async Task<CurrentForm> GetAsync(string userId, CancellationToken cancellationToken)
    {
        var dates = new CurrentFormDates(clock.GetUtcNow());
        var records = await repository.ReadAsync(userId, dates, cancellationToken);
        return new CurrentForm(dates.Today, SummarizeSystemicLoad(dates, records), SummarizeStrengthLoad(dates, records),
            SummarizeSleep(dates, records), SummarizeVO2max(dates, records), records.ActivityLastSyncedAt);
    }

    private static SystemicLoad SummarizeSystemicLoad(CurrentFormDates dates, CurrentFormRecords records)
    {
        var load = records.Load;
        var status = load is { WeeklyTrainingLoad: int value, LoadTunnelMin: int min, LoadTunnelMax: int max } && min <= max
            ? value < min ? "below" : value > max ? "above" : "inside"
            : null;
        return new SystemicLoad(load?.CalendarDate, load?.WeeklyTrainingLoad, load?.LoadTunnelMin,
            load?.LoadTunnelMax, status, load is null ? "missing" : status is null ? "incomplete" : "recorded",
            load is null ? null : dates.Today.DayNumber - load.CalendarDate.DayNumber > 1, LoadInterpretation,
            records.DailyFormLastSyncedAt);
    }

    private static StrengthLoad SummarizeStrengthLoad(CurrentFormDates dates, CurrentFormRecords records)
    {
        var shortCount = records.StrengthActivities
            .Where(activity => DateOnly.FromDateTime(activity.StartTimeUtc.UtcDateTime) >= dates.SevenDaysFrom)
            .Sum(activity => activity.WorkingExerciseSets ?? 0);
        return new StrengthLoad(dates.SevenDaysFrom, dates.FourWeeksFrom, dates.Today, shortCount,
            records.StrengthActivities.Sum(activity => activity.WorkingExerciseSets ?? 0) / 4m,
            SyncedDays(dates.SevenDaysFrom, dates.Today, records.ActivityRanges),
            SyncedDays(dates.FourWeeksFrom, dates.Today, records.ActivityRanges),
            records.StrengthActivities.Count(activity => activity.WorkingExerciseSets is null),
            "Counts reflect stored working ExerciseSets. Unsynced dates and strength Activities without ExerciseSets can leave work uncounted.",
            records.ActivityLastSyncedAt);
    }

    private static SleepDuration SummarizeSleep(CurrentFormDates dates, CurrentFormRecords records)
    {
        var lastNight = records.SleepNights.SingleOrDefault(night => night.CalendarDate == dates.Today);
        return new SleepDuration(dates.SevenDaysFrom, dates.Today, lastNight?.SleepMinutes,
            lastNight is null ? "missingNight" : lastNight.SleepMinutes is null ? "missingDuration" : "recorded",
            records.SleepNights.Select(night => night.SleepMinutes).Average(), records.SleepNights.Count,
            records.SleepNights.Count(night => night.SleepMinutes.HasValue),
            "Recorded sleep duration is an upper bound on sleep during a fragmented night. The average uses only nights with a duration.",
            records.SleepLastSyncedAt);
    }

    private static VO2maxSummary SummarizeVO2max(CurrentFormDates dates, CurrentFormRecords records)
    {
        var estimates = records.VO2maxEstimates.ToLookup(estimate => estimate.Sport);
        var trends = records.LatestVO2maxDates.OrderBy(latest => latest.Sport, StringComparer.Ordinal).Select(latest =>
        {
            var points = estimates[latest.Sport].OrderBy(estimate => estimate.CalendarDate)
                .Select(estimate => new VO2maxPoint(estimate.CalendarDate, estimate.MlPerKgMin)).ToArray();
            return new VO2maxTrend(latest.Sport, latest.CalendarDate, points,
                points.Length == 0 ? "missingInRange" : points.Length == 1 ? "oneEstimate" : "recorded");
        }).ToArray();
        return new VO2maxSummary(dates.SixWeeksFrom, dates.Today, trends,
            "Garmin's estimates stay on their original dates. A trend needs at least two estimates for the same sport. A flat trend can be expected during strength-focused Mesocycles.",
            records.DailyFormLastSyncedAt);
    }

    private static int SyncedDays(DateOnly from, DateOnly to, IReadOnlyList<SyncedActivityRange> ranges) =>
        Enumerable.Range(from.DayNumber, to.DayNumber - from.DayNumber + 1)
            .Count(day => ranges.Any(range => range.From.DayNumber <= day && range.To.DayNumber >= day));
}
