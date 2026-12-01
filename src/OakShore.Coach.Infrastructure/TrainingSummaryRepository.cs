using System.Data;
using Microsoft.EntityFrameworkCore;
using OakShore.Coach.Domain;

namespace OakShore.Coach.Infrastructure;

public sealed class TrainingSummaryRepository(AthleteProfileStore store) : ITrainingSummaryRepository
{
    public async Task<TrainingSummaryRecords> ReadAsync(string userId, DateOnly from, DateOnly to,
        CancellationToken cancellationToken)
    {
        var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var end = new DateTimeOffset(to.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
        var activities = store.Activities.AsNoTracking()
            .Where(row => row.UserId == userId && row.StartTimeUtc >= start && row.StartTimeUtc <= end);

        await using var transaction = await store.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var batches = await store.IngestBatches.AsNoTracking()
            .Where(row => row.UserId == userId && row.FromDate <= to && row.ToDate >= from)
            .Select(row => new SyncedActivityRange(row.FromDate, row.ToDate, row.LastSyncedAt))
            .ToArrayAsync(cancellationToken);
        var records = await activities.OrderBy(row => row.ActivityId)
            .Select(row => new TrainingActivity(row.ActivityId, row.StartTimeUtc, row.TypeKey,
                row.DurationSeconds, row.DistanceMeters, row.SportProfileName, row.SportProfileRevision,
                row.Backfill, row.LastSyncedAt))
            .ToArrayAsync(cancellationToken);
        var activitiesWithSets = activities
            .Where(activity => EF.Functions.Collate(activity.TypeKey, "Latin1_General_100_BIN2") == TrainingActivity.StrengthTypeKey
                && store.ExerciseSets.Any(set => set.UserId == userId && set.ActivityId == activity.ActivityId));
        var activitiesWithStrengthDetail = await activitiesWithSets.CountAsync(cancellationToken);
        var recentStrength = activitiesWithSets.OrderByDescending(row => row.StartTimeUtc)
            .ThenByDescending(row => row.ActivityId).Take(TrainingSummaryService.StrengthActivityDetailLimit);
        var sets = await (from row in store.ExerciseSets.AsNoTracking()
                          join activity in recentStrength on new { row.UserId, row.ActivityId }
                              equals new { activity.UserId, activity.ActivityId }
                          where row.UserId == userId
                          orderby row.ActivityId, row.Position
                          select new
                          {
                              row.ActivityId,
                              Set = new ExerciseSet(row.SetType, row.Repetitions, row.WeightKg, row.Bodyweight,
                                  row.ExerciseCategory == null ? null : new Exercise(row.ExerciseCategory, row.ExerciseName),
                                  row.CandidateCount, row.TopProbability, row.StartTimeUtc, row.DurationSeconds,
                                  row.WktStepIndex, row.Source)
                          }).ToArrayAsync(cancellationToken);
        var times = await (from row in store.TimeInHeartRateZones.AsNoTracking()
                           join activity in activities on new { row.UserId, row.ActivityId }
                               equals new { activity.UserId, activity.ActivityId }
                           where row.UserId == userId && EF.Functions.Collate(activity.TypeKey, "Latin1_General_100_BIN2") != TrainingActivity.StrengthTypeKey
                           orderby row.ActivityId, row.ZoneNumber
                           select new { row.ActivityId, Time = new TimeInHeartRateZone(row.ZoneNumber, row.Seconds) })
            .ToArrayAsync(cancellationToken);
        var profiles = store.SportProfiles.AsNoTracking().Where(row => row.UserId == userId
            && activities.Any(activity => EF.Functions.Collate(activity.TypeKey, "Latin1_General_100_BIN2") != TrainingActivity.StrengthTypeKey
                && activity.SportProfileName == row.Name && activity.SportProfileRevision == row.Revision));
        var profileRows = await profiles.ToArrayAsync(cancellationToken);
        var zones = await (from row in store.HeartRateZones.AsNoTracking()
                           join profile in profiles on new { row.UserId, Name = row.SportProfileName, Revision = row.SportProfileRevision }
                               equals new { profile.UserId, profile.Name, profile.Revision }
                           where row.UserId == userId
                           select row).ToArrayAsync(cancellationToken);
        var zonesByRevision = zones.ToLookup(row => (row.SportProfileName, row.SportProfileRevision));
        await transaction.CommitAsync(cancellationToken);

        var observedProfiles = profileRows.Select(row => new ObservedSportProfile(
            row.ToSportProfile(zonesByRevision[(row.Name, row.Revision)]), row.Revision,
            row.FirstObservedAt, row.LastObservedAt)).ToArray();
        return new TrainingSummaryRecords(records, activitiesWithStrengthDetail, sets.ToLookup(row => row.ActivityId, row => row.Set),
            times.ToLookup(row => row.ActivityId, row => row.Time), observedProfiles, batches);
    }
}
