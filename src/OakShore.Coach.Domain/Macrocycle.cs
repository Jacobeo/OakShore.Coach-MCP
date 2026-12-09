namespace OakShore.Coach.Domain;

public sealed record Mesocycle(DateOnly StartDate, DateOnly EndDate, string IntendedAdaptation,
    string ProgressionIntent, string RecoveryIntent);

public sealed record MacrocycleStop(DateOnly PlannedStartDate, DateOnly StopDate);

public sealed record Macrocycle(DateOnly PlannedStartDate, DateOnly PlannedEndDate, DateOnly GoalsTargetDate,
    IReadOnlyList<Goal> Goals, IReadOnlyList<Mesocycle> Mesocycles, DateOnly? StopDate = null)
{
    internal DateOnly EffectiveEndDate => StopDate ?? PlannedEndDate;

    internal void Validate()
    {
        if (PlannedStartDate > PlannedEndDate || PlannedEndDate != GoalsTargetDate)
            throw new ArgumentException("Macrocycle dates must be ordered and the planned end must equal the shared Goal deadline.");
        if (Goals is not { Count: > 0 } || Goals.Any(goal => string.IsNullOrWhiteSpace(goal?.Description)))
            throw new ArgumentException("Provide at least one Goal description in priority order.");
        if (Mesocycles is not { Count: > 0 })
            throw new ArgumentException("Provide at least one Mesocycle.");

        var expectedStart = PlannedStartDate.DayNumber;
        for (var index = 0; index < Mesocycles.Count; index++)
        {
            var mesocycle = Mesocycles[index];
            if (mesocycle is null || mesocycle.StartDate.DayNumber != expectedStart
                || mesocycle.EndDate < mesocycle.StartDate || mesocycle.EndDate > PlannedEndDate)
                throw new ArgumentException("Mesocycles must cover the Macrocycle in date order without gaps or overlaps.");
            if (index < Mesocycles.Count - 1 && mesocycle.EndDate.DayOfWeek != DayOfWeek.Sunday)
                throw new ArgumentException("Internal Mesocycle boundaries must end on Sunday and start on Monday.");
            if (string.IsNullOrWhiteSpace(mesocycle.IntendedAdaptation)
                || string.IsNullOrWhiteSpace(mesocycle.ProgressionIntent)
                || string.IsNullOrWhiteSpace(mesocycle.RecoveryIntent))
                throw new ArgumentException("Each Mesocycle requires adaptation, progression and recovery prose.");
            expectedStart = mesocycle.EndDate.DayNumber + 1;
        }

        if (expectedStart != PlannedEndDate.DayNumber + 1)
            throw new ArgumentException("The final Mesocycle must end on the planned Macrocycle end date.");
    }
}

public sealed record MacrocycleResponse(DateOnly Date, string Status, Macrocycle? Macrocycle,
    DateTimeOffset? LastSyncedAt, Mesocycle? Mesocycle = null, int? ElapsedDays = null, int? MesocycleWeek = null,
    DateOnly? WeekStartDate = null, DateOnly? WeekEndDate = null, string? WeekOutlineStatus = null)
{
    public DateOnly? EffectiveStartDate => Macrocycle?.PlannedStartDate;
    public DateOnly? EffectiveEndDate => Macrocycle?.EffectiveEndDate;
}

public interface IMacrocycleRepository
{
    Task AddAsync(string userId, Macrocycle macrocycle, MacrocycleStop? stop, DateTimeOffset lastSyncedAt,
        CancellationToken cancellationToken);
    Task<(Macrocycle Macrocycle, DateTimeOffset LastSyncedAt)?> FindAsync(string userId, DateOnly date,
        CancellationToken cancellationToken);
}

public sealed class MacrocycleService(IMacrocycleRepository repository, TimeProvider clock)
{
    public async Task<MacrocycleResponse> SetAsync(string userId, Macrocycle macrocycle, MacrocycleStop? stop,
        CancellationToken cancellationToken)
    {
        macrocycle.Validate();
        if (stop is not null && (stop.StopDate < stop.PlannedStartDate || stop.StopDate >= macrocycle.PlannedStartDate))
            throw new ArgumentException("The stop date must fall from the existing Macrocycle's start up to the day before the replacement starts.");
        var savedAt = clock.GetUtcNow();
        await repository.AddAsync(userId, macrocycle, stop, savedAt, cancellationToken);
        return Locate(macrocycle, savedAt, macrocycle.PlannedStartDate, DateOnly.FromDateTime(savedAt.UtcDateTime));
    }

    public async Task<MacrocycleResponse> GetAsync(string userId, DateOnly? date, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var requestedDate = date ?? today;
        var saved = await repository.FindAsync(userId, requestedDate, cancellationToken);
        return saved is { } entry
            ? Locate(entry.Macrocycle, entry.LastSyncedAt, requestedDate, today)
            : new(requestedDate, "noEffectiveMacrocycle", null, null);
    }

    private static MacrocycleResponse Locate(Macrocycle macrocycle, DateTimeOffset lastSyncedAt, DateOnly date, DateOnly today)
    {
        var mesocycle = macrocycle.Mesocycles.Single(item => item.StartDate <= date && date <= item.EndDate);
        var elapsed = date.DayNumber - mesocycle.StartDate.DayNumber;
        var monday = MondayDayNumber(date);
        var firstMonday = MondayDayNumber(mesocycle.StartDate);
        var status = today < macrocycle.PlannedStartDate ? "future"
            : today > macrocycle.EffectiveEndDate ? "historical" : "current";
        return new(date, status, macrocycle, lastSyncedAt, mesocycle, elapsed, (monday - firstMonday) / 7 + 1,
            DateOnly.FromDayNumber(Math.Max(monday, mesocycle.StartDate.DayNumber)),
            DateOnly.FromDayNumber(Math.Min(monday + 6, Math.Min(mesocycle.EndDate.DayNumber,
                macrocycle.EffectiveEndDate.DayNumber))), "absent");
    }

    private static int MondayDayNumber(DateOnly date) => date.DayNumber - ((int)date.DayOfWeek + 6) % 7;
}
