namespace OakShore.Coach.Domain;

public sealed record TrainingSummary(
    DateOnly From, DateOnly To, IReadOnlyList<ModalitySummary> Modalities,
    CardioIntensity CardioIntensity, StrengthSummary Strength, TrainingCoverage Coverage,
    DateTimeOffset? LastSyncedAt);

public sealed record ModalitySummary(string Modality, int ActivityCount, double DurationSeconds,
    double? DistanceMeters, int ActivitiesWithDistance);

public sealed record CardioIntensity(int ActivitiesWithoutZoneTimes, IReadOnlyList<SportProfileIntensity> SportProfiles);

public sealed record SportProfileIntensity(SportProfile SportProfile, int Revision, DateTimeOffset BoundariesObservedAt,
    DateTimeOffset LastObservedAt, int ActivityCount, IReadOnlyList<HeartRateZoneTotal> HeartRateZoneTotals);

public sealed record HeartRateZoneTotal(int ZoneNumber, double? Seconds, int ObservedActivities, int MissingActivities);

public sealed record StrengthSummary(int ActivitiesWithStrengthDetail, int ActivitiesWithoutStrengthDetail,
    int OmittedActivityDetails, IReadOnlyList<ActivityStrengthSummary> ActivityDetails,
    IReadOnlyList<ExerciseTrend> ExerciseTrends, int? NextExerciseOffset);

public sealed record ActivityStrengthSummary(long ActivityId, DateTimeOffset StartTimeUtc, int WorkingExerciseSets,
    int CancelledExerciseSets, decimal VolumeKg, double? AverageRepetitions);

public sealed record TrainingCoverage(IReadOnlyList<CoveredActivityRange> SyncedRanges, int UnsyncedDays,
    int BackfillActivities, BackfillActivityDates? BackfillOutsideSyncedRanges, int ActivitiesWithUnknownProvenance);

public sealed record BackfillActivityDates(DateOnly FirstRecordedDate, DateOnly LastRecordedDate, int RecordedDays);

public sealed record CoveredActivityRange(DateOnly From, DateOnly To,
    DateTimeOffset EarliestDeliveryAt, DateTimeOffset LatestDeliveryAt);

public sealed record TrainingActivity(
    long ActivityId, DateTimeOffset StartTimeUtc, string TypeKey, double DurationSeconds, double? DistanceMeters,
    string? SportProfileName, int? SportProfileRevision, bool? Backfill, DateTimeOffset? LastSyncedAt)
{
    public const string StrengthTypeKey = "strength_training";

    public bool IsStrength => TypeKey == StrengthTypeKey;
}

public sealed record ObservedSportProfile(SportProfile SportProfile, int Revision,
    DateTimeOffset FirstObservedAt, DateTimeOffset LastObservedAt);

public sealed record SyncedActivityRange(DateOnly From, DateOnly To, DateTimeOffset LastSyncedAt);

public sealed record TrainingSummaryRecords(
    IReadOnlyList<TrainingActivity> Activities,
    int ActivitiesWithStrengthDetail,
    ILookup<long, ExerciseSet> ExerciseSets,
    IReadOnlyList<ExerciseSetObservation> ExerciseSetObservations,
    int? NextExerciseOffset,
    ILookup<long, TimeInHeartRateZone> HeartRateZoneTimes,
    IReadOnlyList<ObservedSportProfile> SportProfiles,
    IReadOnlyList<SyncedActivityRange> SyncedRanges);

public interface ITrainingSummaryRepository
{
    Task<TrainingSummaryRecords> ReadAsync(string userId, DateOnly from, DateOnly to, int exerciseOffset, CancellationToken cancellationToken);
}

public sealed class TrainingSummaryService(ITrainingSummaryRepository repository)
{
    public const int StrengthActivityDetailLimit = 20;

    public async Task<TrainingSummary> GetAsync(string userId, DateOnly from, DateOnly to, int exerciseOffset, CancellationToken cancellationToken)
    {
        var records = await repository.ReadAsync(userId, from, to, exerciseOffset, cancellationToken);
        var cardio = records.Activities.Where(activity => !activity.IsStrength).ToArray();
        var strength = records.Activities.Where(activity => activity.IsStrength).ToArray();

        var activityDetails = strength.Where(activity => records.ExerciseSets.Contains(activity.ActivityId))
            .OrderByDescending(activity => activity.StartTimeUtc).ThenByDescending(activity => activity.ActivityId)
            .Select(activity =>
            {
                var detail = StrengthDetail.From(records.ExerciseSets[activity.ActivityId].ToArray())!;
                return new ActivityStrengthSummary(activity.ActivityId, activity.StartTimeUtc, detail.WorkingExerciseSets,
                    detail.CancelledExerciseSets, detail.VolumeKg, detail.AverageRepetitions);
            }).ToArray();
        var strengthSummary = new StrengthSummary(records.ActivitiesWithStrengthDetail,
            strength.Length - records.ActivitiesWithStrengthDetail,
            records.ActivitiesWithStrengthDetail - activityDetails.Length, activityDetails,
            ExerciseTrend.From(records.ExerciseSetObservations), records.NextExerciseOffset);

        var profiles = cardio.ToLookup(activity => (activity.SportProfileName, activity.SportProfileRevision));
        var intensity = records.SportProfiles
            .OrderBy(item => item.SportProfile.Name, StringComparer.Ordinal).ThenBy(item => item.Revision)
            .Select(item => SummarizeIntensity(item, profiles[(item.SportProfile.Name, item.Revision)].ToArray(),
                records.HeartRateZoneTimes)).ToArray();
        var cardioIntensity = new CardioIntensity(
            cardio.Count(activity => !records.HeartRateZoneTimes.Contains(activity.ActivityId)), intensity);

        var syncedRanges = MergeRanges(from, to, records.SyncedRanges);
        var syncedDays = syncedRanges.Sum(range => range.To.DayNumber - range.From.DayNumber + 1);
        var backfilled = records.Activities.Where(activity => activity.Backfill is true).ToArray();
        var backfillOutsideSync = backfilled.Select(activity => DateOnly.FromDateTime(activity.StartTimeUtc.UtcDateTime))
            .Distinct().Where(date => !syncedRanges.Any(range => date >= range.From && date <= range.To)).ToArray();
        var coverage = new TrainingCoverage(syncedRanges, to.DayNumber - from.DayNumber + 1 - syncedDays,
            backfilled.Length, backfillOutsideSync.Length == 0 ? null
                : new BackfillActivityDates(backfillOutsideSync.Min(), backfillOutsideSync.Max(), backfillOutsideSync.Length),
            records.Activities.Count(activity => activity.Backfill is null));
        var lastSyncedAt = records.SyncedRanges.Select(range => (DateTimeOffset?)range.LastSyncedAt)
            .Concat(records.Activities.Select(activity => activity.LastSyncedAt)).Max();
        return new TrainingSummary(from, to, [Summarize("Cardio", cardio), Summarize("Strength", strength)],
            cardioIntensity, strengthSummary, coverage, lastSyncedAt);
    }

    private static ModalitySummary Summarize(string modality, TrainingActivity[] activities)
    {
        var distances = activities.Select(activity => activity.DistanceMeters).OfType<double>().ToArray();
        return new ModalitySummary(modality, activities.Length, activities.Sum(activity => activity.DurationSeconds),
            distances.Length == 0 ? null : distances.Sum(), distances.Length);
    }

    private static SportProfileIntensity SummarizeIntensity(ObservedSportProfile item, TrainingActivity[] activities,
        ILookup<long, TimeInHeartRateZone> times)
    {
        var byZone = activities.SelectMany(activity => times[activity.ActivityId]).ToLookup(time => time.ZoneNumber);
        var zones = item.SportProfile.HeartRateZones.Select(zone => zone.ZoneNumber).Union(byZone.Select(zone => zone.Key))
            .Order().Select(zone =>
            {
                var observations = byZone[zone].ToArray();
                return new HeartRateZoneTotal(zone, observations.Length == 0 ? null : observations.Sum(time => time.Seconds),
                    observations.Length, activities.Length - observations.Length);
            }).ToArray();
        return new SportProfileIntensity(item.SportProfile, item.Revision, item.FirstObservedAt, item.LastObservedAt,
            activities.Length, zones);
    }

    private static IReadOnlyList<CoveredActivityRange> MergeRanges(DateOnly from, DateOnly to,
        IReadOnlyList<SyncedActivityRange> syncedRanges)
    {
        var result = new List<CoveredActivityRange>();
        foreach (var range in syncedRanges.OrderBy(range => range.From).ThenBy(range => range.To))
        {
            var start = range.From < from ? from : range.From;
            var end = range.To > to ? to : range.To;
            if (result.Count == 0 || start.DayNumber > result[^1].To.DayNumber + 1)
            {
                result.Add(new CoveredActivityRange(start, end, range.LastSyncedAt, range.LastSyncedAt));
                continue;
            }

            var covered = result[^1];
            result[^1] = covered with
            {
                To = end > covered.To ? end : covered.To,
                EarliestDeliveryAt = range.LastSyncedAt < covered.EarliestDeliveryAt ? range.LastSyncedAt : covered.EarliestDeliveryAt,
                LatestDeliveryAt = range.LastSyncedAt > covered.LatestDeliveryAt ? range.LastSyncedAt : covered.LatestDeliveryAt
            };
        }
        return result;
    }
}
