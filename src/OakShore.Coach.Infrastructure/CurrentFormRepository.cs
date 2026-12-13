using System.Data;
using Microsoft.EntityFrameworkCore;
using OakShore.Coach.Domain;

namespace OakShore.Coach.Infrastructure;

public sealed class CurrentFormRepository(AthleteProfileStore store) : ICurrentFormRepository
{
    public async Task<CurrentFormRecords> ReadAsync(string userId, CurrentFormDates dates,
        CancellationToken cancellationToken)
    {
        await using var transaction = await store.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var batches = store.IngestBatches.AsNoTracking().Where(row => row.UserId == userId && !row.ActivitySummaryGap);
        var activityLastSyncedAt = await batches.MaxAsync(row => (DateTimeOffset?)row.LastSyncedAt, cancellationToken);
        var dailyFormLastSyncedAt = await batches.Where(row => row.Version >= IngestBatch.FirstDailyFormVersion)
            .MaxAsync(row => (DateTimeOffset?)row.LastSyncedAt, cancellationToken);
        var sleepLastSyncedAt = await batches.Where(row => row.Version >= IngestBatch.FirstWellnessVersion)
            .MaxAsync(row => (DateTimeOffset?)row.LastSyncedAt, cancellationToken);
        var load = await store.TrainingLoads.AsNoTracking()
            .Where(row => row.UserId == userId && row.CalendarDate <= dates.Today)
            .OrderByDescending(row => row.CalendarDate)
            .Select(row => new TrainingLoad(row.CalendarDate, row.WeeklyTrainingLoad, row.LoadTunnelMin, row.LoadTunnelMax, null))
            .FirstOrDefaultAsync(cancellationToken);
        var activityRanges = await batches.Where(row => row.FromDate <= dates.Today && row.ToDate >= dates.FourWeeksFrom)
            .Select(row => new SyncedActivityRange(row.FromDate, row.ToDate, row.LastSyncedAt))
            .ToArrayAsync(cancellationToken);
        var start = new DateTimeOffset(dates.FourWeeksFrom.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var strengthActivities = await store.Activities.AsNoTracking()
            .Where(activity => activity.UserId == userId && activity.StartTimeUtc >= start && activity.StartTimeUtc <= dates.Now
                && EF.Functions.Collate(activity.TypeKey, "Latin1_General_100_BIN2") == TrainingActivity.StrengthTypeKey)
            .Select(activity => new StrengthActivitySets(activity.StartTimeUtc,
                store.ExerciseSets.Any(set => set.UserId == userId && set.ActivityId == activity.ActivityId)
                ? store.ExerciseSets.Count(set => set.UserId == userId && set.ActivityId == activity.ActivityId
                    && EF.Functions.Collate(set.SetType, "Latin1_General_100_BIN2") == ExerciseSet.ActiveSetType
                    && set.Repetitions > 0)
                : null))
            .ToArrayAsync(cancellationToken);
        var sleepNights = await store.SleepNights.AsNoTracking()
            .Where(row => row.UserId == userId && row.CalendarDate >= dates.SevenDaysFrom && row.CalendarDate <= dates.Today
                && row.EndTimeUtc <= dates.Now)
            .Select(row => new SleepNightDuration(row.CalendarDate, row.SleepMinutes))
            .ToArrayAsync(cancellationToken);
        var estimates = store.VO2maxEstimates.AsNoTracking()
            .Where(row => row.UserId == userId && row.CalendarDate <= dates.Today);
        var latestVO2maxDates = await estimates.GroupBy(row => row.Sport)
            .Select(sport => new VO2maxObservationDate(sport.Key, sport.Max(row => row.CalendarDate)))
            .ToArrayAsync(cancellationToken);
        var vo2maxEstimates = await estimates.Where(row => row.CalendarDate >= dates.SixWeeksFrom)
            .Select(row => new VO2max(row.Sport, row.CalendarDate, row.MlPerKgMin))
            .ToArrayAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new CurrentFormRecords(load, dailyFormLastSyncedAt, strengthActivities, activityRanges, activityLastSyncedAt,
            sleepNights, sleepLastSyncedAt, vo2maxEstimates, latestVO2maxDates);
    }
}
