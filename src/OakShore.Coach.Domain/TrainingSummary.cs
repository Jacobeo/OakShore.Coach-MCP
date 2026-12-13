namespace OakShore.Coach.Domain;

public sealed record TrainingSummary(
    DateOnly From, DateOnly To, IReadOnlyList<ModalitySummary> Modalities,
    CardioIntensity CardioIntensity, StrengthSummary Strength, TrainingCoverage Coverage,
    DateTimeOffset? LastSyncedAt, Adherence? Adherence, AdherenceBaselines AdherenceBaselines);

public sealed record AdherenceBaselines(AllocationAdherence Allocation, int DaysWithoutBaseline,
    int OmittedPeriods, IReadOnlyList<AdherencePeriod> Periods);

public sealed record AllocationAdherence(int AssessedWeeks, int PartialWeeks, int WeeksWithIncompleteCoverage,
    long AgreedCardioCount, long RecordedCardioCount, long CompletedCardioCount,
    long AgreedStrengthCount, long RecordedStrengthCount, long CompletedStrengthCount);

public sealed record AdherencePeriod(DateOnly From, DateOnly To, string Baseline,
    int RecordedCardioCount, int RecordedStrengthCount, bool HasCompleteActivityCoverage,
    DateOnly? WeekStartDate = null, DateOnly? WeekEndDate = null, bool? Partial = null,
    int? AgreedCardioCount = null, int? AgreedStrengthCount = null);

public sealed record Adherence(int Scheduled, int Completed, int Missed, int Uncertain,
    int InsufficientCoverage, int OmittedScheduledWorkouts, IReadOnlyList<ScheduledWorkoutAdherence> ScheduledWorkouts);

public sealed record ScheduledWorkoutAdherence(ScheduledWorkout ScheduledWorkout, string Status, long? ActivityId,
    int SameDayActivityCandidates, int SameDayScheduledWorkoutCandidates, int OtherDateActivityCandidates,
    bool HasCompleteActivityCoverage, DateOnly? ActivityDate = null);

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
    string? SportProfileName, int? SportProfileRevision, bool? Backfill, DateTimeOffset? LastSyncedAt,
    string? ActivityName = null)
{
    public const string StrengthTypeKey = "strength_training";

    public bool IsStrength => TypeKey == StrengthTypeKey;
    internal string Modality => IsStrength ? "Strength" : "Cardio";
    internal DateOnly UtcDate => DateOnly.FromDateTime(StartTimeUtc.UtcDateTime);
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

public sealed class TrainingSummaryService(ITrainingSummaryRepository repository, MacrocycleService macrocycles)
{
    public const int StrengthActivityDetailLimit = 20;
    private const int ScheduledWorkoutDetailLimit = 20;
    private const int AdherencePeriodDetailLimit = 20;
    private const string AllocationBaseline = "allocation";
    private const string ScheduledWorkoutBaseline = "scheduledWorkouts";
    private const string NoBaseline = "none";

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
        var backfillOutsideSync = backfilled.Select(activity => activity.UtcDate)
            .Distinct().Where(date => !syncedRanges.Any(range => date >= range.From && date <= range.To)).ToArray();
        var coverage = new TrainingCoverage(syncedRanges, to.DayNumber - from.DayNumber + 1 - syncedDays,
            backfilled.Length, backfillOutsideSync.Length == 0 ? null
                : new BackfillActivityDates(backfillOutsideSync.Min(), backfillOutsideSync.Max(), backfillOutsideSync.Length),
            records.Activities.Count(activity => activity.Backfill is null));
        var lastSyncedAt = records.SyncedRanges.Select(range => (DateTimeOffset?)range.LastSyncedAt)
            .Concat(records.Activities.Select(activity => activity.LastSyncedAt)).Max();
        var weeks = await macrocycles.ReadEffectiveWeeksAsync(userId, from, to, cancellationToken);
        var periods = CompareBaselines(from, to, weeks, records.Activities, records.SyncedRanges);
        var allocationDates = periods.Where(period => period.Baseline == AllocationBaseline)
            .SelectMany(period => Enumerable.Range(period.From.DayNumber, period.To.DayNumber - period.From.DayNumber + 1))
            .ToHashSet();
        var adherence = AssessAdherence(weeks.SelectMany(week => week.ScheduledWorkouts)
            .Where(workout => from <= workout.Date && workout.Date <= to).ToArray(),
            records.Activities.Where(activity => !allocationDates.Contains(activity.UtcDate.DayNumber)).ToArray(),
            records.SyncedRanges);
        return new TrainingSummary(from, to, [Summarize("Cardio", cardio), Summarize("Strength", strength)],
            cardioIntensity, strengthSummary, coverage, lastSyncedAt, adherence, SummarizeBaselines(periods));
    }

    private static IReadOnlyList<AdherencePeriod> CompareBaselines(DateOnly from, DateOnly to,
        IReadOnlyList<Microcycle> weeks, IReadOnlyList<TrainingActivity> activities, IReadOnlyList<SyncedActivityRange> syncedRanges)
    {
        var completeRanges = MergeRanges(from, to, syncedRanges.Select(range =>
        {
            var deliveryDay = DateOnly.FromDateTime(range.LastSyncedAt.UtcDateTime).DayNumber;
            return (Range: range, LastCompleteDay: Math.Min(range.To.DayNumber, deliveryDay - 1));
        }).Where(item => item.LastCompleteDay >= Math.Max(from.DayNumber, item.Range.From.DayNumber))
            .Select(item => item.Range with { To = DateOnly.FromDayNumber(item.LastCompleteDay) }).ToArray());
        var orderedActivities = activities.OrderBy(activity => activity.UtcDate).ToArray();
        var activityIndex = 0;
        var periods = new List<AdherencePeriod>();
        var nextDay = from.DayNumber;
        foreach (var week in weeks)
        {
            var outline = week.WeekOutline;
            var start = outline.StartDate < from ? from : outline.StartDate;
            var end = week.EffectiveEndDate > to ? to : week.EffectiveEndDate;
            if (nextDay < start.DayNumber)
                AddPeriod(DateOnly.FromDayNumber(nextDay), start.AddDays(-1), NoBaseline);

            if (week.UsesAllocation)
                AddPeriod(start, end, AllocationBaseline, outline);
            else
                AddPeriod(start, end, ScheduledWorkoutBaseline);
            nextDay = end.DayNumber + 1;
        }
        if (nextDay <= to.DayNumber)
            AddPeriod(DateOnly.FromDayNumber(nextDay), to, NoBaseline);
        return periods;

        void AddPeriod(DateOnly start, DateOnly end, string baseline, WeekOutline? outline = null)
        {
            var cardio = 0;
            var strength = 0;
            while (activityIndex < orderedActivities.Length && orderedActivities[activityIndex].UtcDate <= end)
            {
                if (orderedActivities[activityIndex++].IsStrength)
                    strength++;
                else
                    cardio++;
            }
            periods.Add(new(start, end, baseline, cardio, strength,
                completeRanges.Any(range => range.From <= start && end <= range.To),
                outline?.StartDate, outline?.EndDate,
                outline is null ? null : start != outline.StartDate || end != outline.EndDate,
                outline?.CardioCount, outline?.StrengthCount));
        }
    }

    private static AdherenceBaselines SummarizeBaselines(IReadOnlyList<AdherencePeriod> periods)
    {
        var allocations = periods.Where(period => period.Baseline == AllocationBaseline).ToArray();
        var assessed = allocations.Where(period => period.Partial == false && period.HasCompleteActivityCoverage).ToArray();
        var totals = new AllocationAdherence(assessed.Length, allocations.Count(period => period.Partial == true),
            allocations.Count(period => !period.HasCompleteActivityCoverage),
            assessed.Sum(period => (long)period.AgreedCardioCount!.Value),
            assessed.Sum(period => (long)period.RecordedCardioCount),
            assessed.Sum(period => (long)Math.Min(period.AgreedCardioCount!.Value, period.RecordedCardioCount)),
            assessed.Sum(period => (long)period.AgreedStrengthCount!.Value),
            assessed.Sum(period => (long)period.RecordedStrengthCount),
            assessed.Sum(period => (long)Math.Min(period.AgreedStrengthCount!.Value, period.RecordedStrengthCount)));
        return new(totals, periods.Where(period => period.Baseline == NoBaseline)
            .Sum(period => period.To.DayNumber - period.From.DayNumber + 1),
            Math.Max(0, periods.Count - AdherencePeriodDetailLimit),
            periods.TakeLast(AdherencePeriodDetailLimit).ToArray());
    }

    private static Adherence? AssessAdherence(IReadOnlyList<ScheduledWorkout> workouts,
        IReadOnlyList<TrainingActivity> activities, IReadOnlyList<SyncedActivityRange> syncedRanges)
    {
        if (workouts.Count == 0)
            return null;

        const string completed = "completed";
        const string missed = "missed";
        const string insufficientCoverage = "insufficientCoverage";
        var workoutsByName = workouts.Where(workout => workout.Name is not null)
            .ToLookup(workout => (workout.Modality, NormalizeName(workout.Name!)));
        var activitiesByName = activities.Where(activity => activity.ActivityName is not null)
            .ToLookup(activity => (activity.Modality, NormalizeName(activity.ActivityName!)));

        // Keep Activities with name evidence available only to the corresponding named prescriptions.
        var byWorkout = workouts.Where(workout => workout.Name is null
                || !activitiesByName.Contains((workout.Modality, NormalizeName(workout.Name))))
            .ToLookup(workout => (workout.Date, workout.Modality));
        var byActivity = activities.Where(activity => activity.ActivityName is null
                || !workoutsByName.Contains((activity.Modality, NormalizeName(activity.ActivityName))))
            .ToLookup(activity => (activity.UtcDate, activity.Modality));
        var unmatchedActivitiesByModality = byActivity
            .Where(group => byWorkout[group.Key].Count() != 1 || group.Count() != 1)
            .SelectMany(group => group).ToLookup(activity => activity.Modality);

        var results = workouts.Select(workout =>
        {
            var key = (workout.Date, workout.Modality);
            var candidates = byActivity[key];
            var activityCount = candidates.Count();
            var workoutCount = byWorkout[key].Count();
            var otherDateCount = activityCount == 0 ? unmatchedActivitiesByModality[workout.Modality].Count() : 0;
            // A same-day delivery may have happened before the athlete finished training.
            var covered = syncedRanges.Any(range => range.From <= workout.Date && workout.Date <= range.To
                && workout.Date < DateOnly.FromDateTime(range.LastSyncedAt.UtcDateTime));

            if (workout.Name is { } name)
            {
                var nameKey = (workout.Modality, NormalizeName(name));
                var namedCandidates = activitiesByName[nameKey];
                var namedCount = namedCandidates.Count();
                if (namedCount > 0)
                {
                    var sameDayCount = namedCandidates.Count(activity => activity.UtcDate == workout.Date);
                    var namedWorkouts = workoutsByName[nameKey];
                    var matched = namedCount == 1 && namedWorkouts.Count() == 1 ? namedCandidates.Single() : null;
                    return new ScheduledWorkoutAdherence(workout, matched is null ? "multipleCandidates" : completed,
                        matched?.ActivityId, sameDayCount, namedWorkouts.Count(candidate => candidate.Date == workout.Date),
                        namedCount - sameDayCount, covered, matched?.UtcDate);
                }
            }

            var status = (activityCount, workoutCount, covered, otherDateCount) switch
            {
                (> 1, _, _, _) or (> 0, > 1, _, _) => "multipleCandidates",
                (_, _, false, _) => insufficientCoverage,
                (0, _, true, > 0) => "possibleMovedWorkout",
                (1, 1, true, _) when workout.Name is not null => "unconfirmedWorkout",
                (1, 1, true, _) => completed,
                _ => missed
            };
            return new ScheduledWorkoutAdherence(workout, status, status == completed ? candidates.Single().ActivityId : null,
                activityCount, workoutCount, otherDateCount, covered, status == completed ? workout.Date : null);
        }).ToArray();

        return new Adherence(results.Length, results.Count(result => result.Status == completed),
            results.Count(result => result.Status == missed),
            results.Count(result => result.Status != completed && result.Status != missed && result.Status != insufficientCoverage),
            results.Count(result => result.Status == insufficientCoverage),
            Math.Max(0, results.Length - ScheduledWorkoutDetailLimit),
            results.OrderByDescending(result => result.ScheduledWorkout.Date).Take(ScheduledWorkoutDetailLimit).ToArray());

        static string NormalizeName(string name) => name.Trim().ToUpperInvariant();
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
