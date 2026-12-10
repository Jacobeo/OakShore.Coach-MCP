using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OakShore.Coach.Domain;

namespace OakShore.Coach.Infrastructure;

public sealed class MacrocycleRepository(AthleteProfileStore store) : IMacrocycleRepository
{
    public async Task AddAsync(string userId, Macrocycle macrocycle, MacrocycleStop? stop, DateTimeOffset lastSyncedAt,
        CancellationToken cancellationToken)
    {
        await using var transaction = await store.Database.BeginTransactionAsync(cancellationToken);
        // Lock the candidate periods and the insertion range together.
        var firstDate = stop?.StopDate ?? macrocycle.PlannedStartDate;
        var candidates = await store.Macrocycles.FromSql($"""
            SELECT * FROM dbo.Macrocycles WITH (UPDLOCK, HOLDLOCK)
            WHERE UserId = {userId} AND PlannedStartDate <= {macrocycle.PlannedEndDate}
                AND COALESCE(StopDate, PlannedEndDate) >= {firstDate}
            """).ToListAsync(cancellationToken);

        MacrocycleRow? stopped = null;
        if (stop is not null)
        {
            stopped = candidates.SingleOrDefault(row => row.PlannedStartDate == stop.PlannedStartDate
                && (row.StopDate ?? row.PlannedEndDate) > stop.StopDate);
            if (stopped is null)
                throw new ArgumentException("The stop date must shorten the specified Macrocycle's effective period.");
        }

        if (candidates.Any(row => row != stopped && (row.StopDate ?? row.PlannedEndDate) >= macrocycle.PlannedStartDate))
            throw new ArgumentException("An effective Macrocycle overlaps the planned dates.");

        if (stopped is not null)
        {
            stopped.StopDate = stop?.StopDate;
            stopped.LastSyncedAt = lastSyncedAt;
        }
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
    }

    public async Task SavePrescriptionAsync(string userId, Microcycle microcycle,
        DateTimeOffset lastSyncedAt, CancellationToken cancellationToken)
    {
        await using var transaction = await store.Database.BeginTransactionAsync(cancellationToken);
        var date = microcycle.WeekOutline.StartDate;
        // Serialize prescription writes with other prescriptions and Macrocycle stops.
        var row = await store.Macrocycles.FromSql($"""
            SELECT * FROM dbo.Macrocycles WITH (UPDLOCK, HOLDLOCK)
            WHERE UserId = {userId} AND PlannedStartDate <= {date}
                AND COALESCE(StopDate, PlannedEndDate) >= {date}
            """).SingleOrDefaultAsync(cancellationToken);
        if (row is null)
            throw new ArgumentException("The WeekOutline must start within an effective Macrocycle.");

        var saved = Read(row).SavePrescription(microcycle, lastSyncedAt);
        row.MicrocyclesJson = JsonSerializer.Serialize(saved.Microcycles);
        row.LastSyncedAt = saved.LastSyncedAt;
        await store.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SavedMacrocycle>> ReadAsync(string userId, DateOnly from, DateOnly to,
        CancellationToken cancellationToken)
    {
        // Keep the lookup consistent across a concurrent stop and insert.
        var rows = await store.Macrocycles.FromSql($"""
            SELECT * FROM dbo.Macrocycles WITH (HOLDLOCK)
            WHERE UserId = {userId} AND PlannedStartDate <= {to}
                AND COALESCE(StopDate, PlannedEndDate) >= {from}
            """).AsNoTracking().ToListAsync(cancellationToken);
        return rows.Select(Read).ToArray();
    }

    private static SavedMacrocycle Read(MacrocycleRow row) =>
        new(new Macrocycle(row.PlannedStartDate, row.PlannedEndDate, row.GoalsTargetDate,
            JsonSerializer.Deserialize<Goal[]>(row.GoalsJson)!,
            JsonSerializer.Deserialize<Mesocycle[]>(row.MesocyclesJson)!, row.StopDate), row.LastSyncedAt,
            row.MicrocyclesJson is null ? [] : JsonSerializer.Deserialize<Microcycle[]>(row.MicrocyclesJson)!);
}

internal sealed class MacrocycleRow
{
    public string UserId { get; set; } = "";
    public DateOnly PlannedStartDate { get; set; }
    public DateOnly PlannedEndDate { get; set; }
    public DateOnly? StopDate { get; set; }
    public DateOnly GoalsTargetDate { get; set; }
    public string GoalsJson { get; set; } = "";
    public string MesocyclesJson { get; set; } = "";
    public string? MicrocyclesJson { get; set; }
    public DateTimeOffset LastSyncedAt { get; set; }
}
