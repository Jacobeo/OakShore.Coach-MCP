namespace OakShore.Coach.Domain;

public sealed record Mesocycle(DateOnly StartDate, DateOnly EndDate, string IntendedAdaptation,
    string ProgressionIntent, string RecoveryIntent);

public sealed record MacrocycleStop(DateOnly PlannedStartDate, DateOnly StopDate);

public sealed record Macrocycle(DateOnly PlannedStartDate, DateOnly PlannedEndDate, DateOnly GoalsTargetDate,
    IReadOnlyList<Goal> Goals, IReadOnlyList<Mesocycle> Mesocycles, DateOnly? StopDate = null)
{
    internal DateOnly EffectiveEndDate => StopDate ?? PlannedEndDate;

    internal (Mesocycle Mesocycle, DateOnly Start, DateOnly End, int Order) WeekAt(DateOnly date)
    {
        var mesocycle = Mesocycles.Single(item => item.StartDate <= date && date <= item.EndDate);
        var monday = MondayDayNumber(date);
        var firstMonday = MondayDayNumber(mesocycle.StartDate);
        return (mesocycle, DateOnly.FromDayNumber(Math.Max(monday, mesocycle.StartDate.DayNumber)),
            DateOnly.FromDayNumber(Math.Min(monday + 6, Math.Min(mesocycle.EndDate.DayNumber, EffectiveEndDate.DayNumber))),
            (monday - firstMonday) / 7 + 1);
    }

    private static int MondayDayNumber(DateOnly date) => date.DayNumber - ((int)date.DayOfWeek + 6) % 7;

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
    DateOnly? WeekStartDate = null, DateOnly? WeekEndDate = null, string? WeekOutlineStatus = null,
    WeekOutline? WeekOutline = null)
{
    public DateOnly? EffectiveStartDate => Macrocycle?.PlannedStartDate;
    public DateOnly? EffectiveEndDate => Macrocycle?.EffectiveEndDate;
}

public interface IMacrocycleRepository
{
    Task AddAsync(string userId, Macrocycle macrocycle, MacrocycleStop? stop, DateTimeOffset lastSyncedAt,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<SavedMacrocycle>> ReadAsync(string userId, DateOnly from, DateOnly to,
        CancellationToken cancellationToken);
    Task SavePrescriptionAsync(string userId, Microcycle microcycle,
        DateTimeOffset lastSyncedAt, CancellationToken cancellationToken);
}

public sealed record SavedMacrocycle(Macrocycle Macrocycle, DateTimeOffset LastSyncedAt,
    IReadOnlyList<Microcycle> Microcycles)
{
    public SavedMacrocycle SavePrescription(Microcycle microcycle, DateTimeOffset savedAt)
    {
        var outline = microcycle.WeekOutline;
        var week = Macrocycle.WeekAt(outline.StartDate);
        if (outline.EndDate != week.End || outline.Order != week.Order)
            throw new ArgumentException("The WeekOutline dates and order must match its calendar week within the effective Mesocycle.");

        var overlaps = Microcycles.Any(item => item.WeekOutline.StartDate <= outline.EndDate
            && item.EffectiveEndDate >= outline.StartDate);
        if (outline.StartDate != week.Start && !overlaps)
            throw new ArgumentException("An initial WeekOutline must start on the first date of its calendar week within the effective Mesocycle.");
        if (overlaps && outline.StartDate < DateOnly.FromDateTime(savedAt.UtcDateTime))
            throw new ArgumentException("A revision must start today (UTC) or later to preserve past prescriptions.");

        var retained = Microcycles
            .Where(item => item.WeekOutline.StartDate < outline.StartDate || item.WeekOutline.StartDate > outline.EndDate)
            .Select(item => item.Covers(outline.StartDate) ? item.PreserveBefore(outline.StartDate) : item);
        return this with { LastSyncedAt = savedAt, Microcycles = [.. retained, microcycle] };
    }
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
        var saved = (await repository.ReadAsync(userId, requestedDate, requestedDate, cancellationToken)).SingleOrDefault();
        return saved is not null
            ? Locate(saved.Macrocycle, saved.LastSyncedAt, requestedDate, today, saved.Microcycles
                .SingleOrDefault(microcycle => microcycle.Covers(requestedDate))?.WeekOutline)
            : new(requestedDate, "noEffectiveMacrocycle", null, null);
    }

    public async Task<ScheduledWorkoutsResponse> PrescribeAsync(string userId, Microcycle microcycle,
        CancellationToken cancellationToken)
    {
        var outline = microcycle.WeekOutline;
        microcycle.ValidateWork();
        var savedAt = clock.GetUtcNow();
        await repository.SavePrescriptionAsync(userId, microcycle, savedAt, cancellationToken);
        return ScheduledWorkoutsResponse.ForRange(outline.StartDate, outline.EndDate, [microcycle], savedAt);
    }

    public async Task<ScheduledWorkoutsResponse> GetScheduledWorkoutsAsync(string userId, DateOnly from, DateOnly to,
        CancellationToken cancellationToken)
    {
        var saved = await repository.ReadAsync(userId, from, to, cancellationToken);
        var microcycles = saved.SelectMany(entry => entry.Microcycles.Select(microcycle => new Microcycle(
            microcycle.WeekOutline,
            microcycle.ScheduledWorkouts.Where(workout => workout.Date <= entry.Macrocycle.EffectiveEndDate).ToArray(),
            microcycle.RecoveryDays.Where(date => date <= entry.Macrocycle.EffectiveEndDate).ToArray())));
        return ScheduledWorkoutsResponse.ForRange(from, to, microcycles,
            saved.Select(entry => (DateTimeOffset?)entry.LastSyncedAt).Max());
    }

    private static MacrocycleResponse Locate(Macrocycle macrocycle, DateTimeOffset lastSyncedAt, DateOnly date, DateOnly today,
        WeekOutline? weekOutline = null)
    {
        var (mesocycle, weekStart, weekEnd, weekOrder) = macrocycle.WeekAt(date);
        var elapsed = date.DayNumber - mesocycle.StartDate.DayNumber;
        var status = today < macrocycle.PlannedStartDate ? "future"
            : today > macrocycle.EffectiveEndDate ? "historical" : "current";
        return new(date, status, macrocycle, lastSyncedAt, mesocycle, elapsed, weekOrder,
            weekStart, weekEnd, weekOutline is null ? "absent" : "present", weekOutline);
    }
}
