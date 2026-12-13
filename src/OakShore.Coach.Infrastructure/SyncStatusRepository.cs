using Microsoft.EntityFrameworkCore;
using OakShore.Coach.Domain;

namespace OakShore.Coach.Infrastructure;

public sealed class SyncStatusRepository(AthleteProfileStore store) : ISyncStatusRepository
{
    public async Task<ActivityResponse> GetActivityAsync(string userId, long activityId, CancellationToken cancellationToken)
    {
        var row = await store.Activities.AsNoTracking()
            .SingleOrDefaultAsync(row => row.UserId == userId && row.ActivityId == activityId, cancellationToken);
        return new ActivityResponse(row?.ToActivity(), row?.LastSyncedAt);
    }

    public async Task<SyncStatusResponse> GetAsync(string userId, CancellationToken cancellationToken)
    {
        var profile = await store.AthleteProfiles.AsNoTracking()
            .Where(row => row.UserId == userId)
            .Select(row => (DateTimeOffset?)row.LastSyncedAt)
            .SingleOrDefaultAsync(cancellationToken);
        var activityCount = await store.Activities.AsNoTracking()
            .CountAsync(row => row.UserId == userId, cancellationToken);
        var latest = await store.Activities.AsNoTracking()
            .Where(row => row.UserId == userId)
            .OrderByDescending(row => row.StartTimeUtc).ThenByDescending(row => row.ActivityId)
            .FirstOrDefaultAsync(cancellationToken);
        var latestActivity = latest?.ToActivity();
        var exerciseSetCount = await store.ExerciseSets.AsNoTracking()
            .CountAsync(row => row.UserId == userId, cancellationToken);
        IReadOnlyList<ExerciseSet> latestExerciseSets = latestActivity is null ? []
            : await store.ExerciseSets.AsNoTracking()
                .Where(row => row.UserId == userId && row.ActivityId == latestActivity.ActivityId)
                .OrderBy(row => row.Position)
                .Select(row => new ExerciseSet(row.SetType, row.Repetitions, row.WeightKg, row.Bodyweight,
                    row.ExerciseCategory == null ? null : new Exercise(row.ExerciseCategory, row.ExerciseName),
                    row.CandidateCount, row.TopProbability, row.StartTimeUtc, row.DurationSeconds,
                    row.WktStepIndex, row.Source))
                .ToArrayAsync(cancellationToken);
        CardioDetail? latestCardioDetail = null;
        IReadOnlyList<TimeInHeartRateZone> latestTimes = latest is null ? []
            : await store.TimeInHeartRateZones.AsNoTracking()
                .Where(row => row.UserId == userId && row.ActivityId == latest.ActivityId)
                .OrderBy(row => row.ZoneNumber)
                .Select(row => new TimeInHeartRateZone(row.ZoneNumber, row.Seconds))
                .ToArrayAsync(cancellationToken);
        // Cleared seconds keep their revision for a later re-send, but there is nothing to report.
        if (latestTimes.Count > 0 && latest is { SportProfileName: { } sportProfileName, SportProfileRevision: { } revision })
        {
            var sportProfileRow = await store.SportProfiles.AsNoTracking()
                .SingleAsync(row => row.UserId == userId && row.Name == sportProfileName && row.Revision == revision, cancellationToken);
            var heartRateZones = await store.HeartRateZones.AsNoTracking()
                .Where(row => row.UserId == userId && row.SportProfileName == sportProfileName && row.SportProfileRevision == revision)
                .ToListAsync(cancellationToken);
            latestCardioDetail = new CardioDetail(sportProfileRow.ToSportProfile(heartRateZones),
                sportProfileRow.FirstObservedAt, latestTimes);
        }
        var sportProfileCount = await store.SportProfiles.AsNoTracking()
            .Where(row => row.UserId == userId).Select(row => row.Name).Distinct().CountAsync(cancellationToken);
        var sportProfileLastSyncedAt = await store.SportProfiles.AsNoTracking()
            .Where(row => row.UserId == userId)
            .Select(row => (DateTimeOffset?)row.LastObservedAt)
            .MaxAsync(cancellationToken);
        var activityLastSyncedAt = await store.IngestBatches.AsNoTracking()
            .Where(row => row.UserId == userId && !row.ActivitySummaryGap)
            .Select(row => (DateTimeOffset?)row.LastSyncedAt)
            .MaxAsync(cancellationToken);
        var wellnessBatches = store.IngestBatches.AsNoTracking()
            .Where(row => row.UserId == userId && row.Version >= IngestBatch.FirstWellnessVersion);
        var wellnessLastSyncedAt = await wellnessBatches.Select(row => (DateTimeOffset?)row.LastSyncedAt).MaxAsync(cancellationToken);
        var latestWellnessDate = await wellnessBatches.Select(row => (DateOnly?)row.ToDate).MaxAsync(cancellationToken);
        var sleepNightCount = await store.SleepNights.AsNoTracking().CountAsync(row => row.UserId == userId, cancellationToken);
        var dailySummaryCount = await store.DailySummaries.AsNoTracking().CountAsync(row => row.UserId == userId, cancellationToken);
        var dailyFormLastSyncedAt = await store.IngestBatches.AsNoTracking()
            .Where(row => row.UserId == userId && row.Version >= IngestBatch.FirstDailyFormVersion)
            .Select(row => (DateTimeOffset?)row.LastSyncedAt).MaxAsync(cancellationToken);
        var trainingLoadCount = await store.TrainingLoads.AsNoTracking().CountAsync(row => row.UserId == userId, cancellationToken);
        var vo2maxEstimateCount = await store.VO2maxEstimates.AsNoTracking().CountAsync(row => row.UserId == userId, cancellationToken);
        LatestWellnessDay? latestWellnessDay = null;
        if (latestWellnessDate is { } calendarDate)
        {
            var holdsSleepNight = await store.SleepNights.AsNoTracking()
                .AnyAsync(row => row.UserId == userId && row.CalendarDate == calendarDate, cancellationToken);
            var dailySummary = await store.DailySummaries.AsNoTracking()
                .Where(row => row.UserId == userId && row.CalendarDate == calendarDate)
                .Select(row => new DailySummary(row.CalendarDate,
                    new BodyBattery(row.BodyBatteryCharged, row.BodyBatteryDrained, row.BodyBatteryHighest, row.BodyBatteryLowest),
                    new StressLevel(row.StressLevelAverage, row.StressLevelMaximum, row.StressLevelRestSeconds,
                        row.StressLevelLowSeconds, row.StressLevelMediumSeconds, row.StressLevelHighSeconds),
                    null))
                .SingleOrDefaultAsync(cancellationToken);
            var holdsTrainingLoad = await store.TrainingLoads.AsNoTracking()
                .AnyAsync(row => row.UserId == userId && row.CalendarDate == calendarDate, cancellationToken);
            latestWellnessDay = LatestWellnessDay.From(calendarDate, holdsSleepNight, dailySummary, holdsTrainingLoad);
        }
        return new SyncStatusResponse([
            new CollectionSyncStatus("AthleteProfile", profile is null ? 0 : 1, profile),
            new CollectionSyncStatus("Activity", activityCount, activityLastSyncedAt),
            // ExerciseSets arrive only inside Activity batches, so they share that sync time:
            // a zero count with a time means completed syncs have found none.
            new CollectionSyncStatus("ExerciseSet", exerciseSetCount, activityLastSyncedAt),
            // Boundaries arrive only with Activities that carry time in zones, so they keep
            // their own time: the last batch that delivered them.
            new CollectionSyncStatus("SportProfile", sportProfileCount, sportProfileLastSyncedAt),
            // Version 3 and later batches deliver both for every date in their range, so both share
            // the last such batch's time: a zero count with a time means Garmin held none.
            new CollectionSyncStatus(nameof(SleepNight), sleepNightCount, wellnessLastSyncedAt),
            new CollectionSyncStatus(nameof(DailySummary), dailySummaryCount, wellnessLastSyncedAt),
            // Likewise version 4 batches for daily form. VO2max counts estimates, not days.
            new CollectionSyncStatus(nameof(TrainingLoad), trainingLoadCount, dailyFormLastSyncedAt),
            new CollectionSyncStatus(nameof(VO2max), vo2maxEstimateCount, dailyFormLastSyncedAt)
        ], latestActivity, StrengthDetail.From(latestExerciseSets), latestCardioDetail, latestWellnessDay,
            profile is null ? activityLastSyncedAt : activityLastSyncedAt is null ? profile
            : (profile > activityLastSyncedAt ? profile : activityLastSyncedAt));
    }
}
