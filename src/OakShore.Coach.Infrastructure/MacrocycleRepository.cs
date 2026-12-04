using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OakShore.Coach.Domain;

namespace OakShore.Coach.Infrastructure;

public sealed class MacrocycleRepository(AthleteProfileStore store) : IMacrocycleRepository
{
    public async Task<bool> TryAddAsync(string userId, Macrocycle macrocycle, DateTimeOffset lastSyncedAt,
        CancellationToken cancellationToken)
    {
        await using var transaction = await store.Database.BeginTransactionAsync(cancellationToken);
        // Keep the overlap check's key range locked until the insert commits.
        var overlaps = await store.Macrocycles.FromSql($"""
            SELECT * FROM dbo.Macrocycles WITH (UPDLOCK, HOLDLOCK)
            WHERE UserId = {userId} AND PlannedStartDate <= {macrocycle.PlannedEndDate}
                AND PlannedEndDate >= {macrocycle.PlannedStartDate}
            """).AnyAsync(cancellationToken);
        if (overlaps)
            return false;

        store.Macrocycles.Add(new MacrocycleRow
        {
            UserId = userId,
            PlannedStartDate = macrocycle.PlannedStartDate,
            PlannedEndDate = macrocycle.PlannedEndDate,
            GoalsTargetDate = macrocycle.GoalsTargetDate,
            GoalsJson = JsonSerializer.Serialize(macrocycle.Goals),
            MesocyclesJson = JsonSerializer.Serialize(macrocycle.Mesocycles),
            LastSyncedAt = lastSyncedAt
        });
        await store.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<(Macrocycle Macrocycle, DateTimeOffset LastSyncedAt)?> FindAsync(string userId, DateOnly date,
        CancellationToken cancellationToken)
    {
        var row = await store.Macrocycles.AsNoTracking().SingleOrDefaultAsync(
            row => row.UserId == userId && row.PlannedStartDate <= date && date <= row.PlannedEndDate, cancellationToken);
        return row is null ? null : (new Macrocycle(row.PlannedStartDate, row.PlannedEndDate, row.GoalsTargetDate,
            JsonSerializer.Deserialize<Goal[]>(row.GoalsJson)!,
            JsonSerializer.Deserialize<Mesocycle[]>(row.MesocyclesJson)!), row.LastSyncedAt);
    }
}

internal sealed class MacrocycleRow
{
    public string UserId { get; set; } = "";
    public DateOnly PlannedStartDate { get; set; }
    public DateOnly PlannedEndDate { get; set; }
    public DateOnly GoalsTargetDate { get; set; }
    public string GoalsJson { get; set; } = "";
    public string MesocyclesJson { get; set; } = "";
    public DateTimeOffset LastSyncedAt { get; set; }
}
