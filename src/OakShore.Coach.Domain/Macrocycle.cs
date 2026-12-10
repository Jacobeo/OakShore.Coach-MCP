namespace OakShore.Coach.Domain;

public sealed record Mesocycle(DateOnly StartDate, DateOnly EndDate, string IntendedAdaptation,
    string ProgressionIntent, string RecoveryIntent);

public sealed record MacrocycleStop(DateOnly PlannedStartDate, DateOnly StopDate);

public sealed record MacrocycleRevision(DateOnly EffectiveDate, Macrocycle Macrocycle);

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
    WeekOutline? WeekOutline = null, Macrocycle? WeekOutlineMacrocycle = null, DateOnly? RevisionEffectiveDate = null)
{
    public DateOnly? EffectiveStartDate => Macrocycle?.PlannedStartDate;
    public DateOnly? EffectiveEndDate => Macrocycle?.EffectiveEndDate;
}

public interface IMacrocycleRepository
{
    Task AddAsync(string userId, Macrocycle macrocycle, MacrocycleStop? stop, DateTimeOffset lastSyncedAt,
        CancellationToken cancellationToken);
    Task<SavedMacrocycle> ReviseAsync(string userId, MacrocycleRevision revision, DateTimeOffset lastSyncedAt,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<SavedMacrocycle>> ReadAsync(string userId, DateOnly from, DateOnly to,
        CancellationToken cancellationToken, bool includeRetired = false);
    Task SavePrescriptionAsync(string userId, Microcycle microcycle,
        DateTimeOffset lastSyncedAt, CancellationToken cancellationToken);
}

public sealed record SavedMacrocycle(Macrocycle Macrocycle, DateTimeOffset LastSyncedAt,
    IReadOnlyList<Microcycle> Microcycles, IReadOnlyList<MacrocycleRevision> Revisions)
{
    public SavedMacrocycle RetireAfter(DateOnly stopDate)
    {
        var microcycles = new List<Microcycle>();
        foreach (var week in Microcycles)
        {
            if (week.RetiredFrom is not null || week.EffectiveEndDate <= stopDate)
            {
                microcycles.Add(week);
                continue;
            }

            var retiredFrom = stopDate.AddDays(1);
            if (week.WeekOutline.StartDate < retiredFrom)
                microcycles.Add(week.PreserveBefore(retiredFrom));
            else
                retiredFrom = week.WeekOutline.StartDate;
            microcycles.Add(week with
            {
                RetiredFrom = retiredFrom,
                ScheduledWorkouts = week.ScheduledWorkouts.Where(workout => workout.Date >= retiredFrom).ToArray(),
                RecoveryDays = week.RecoveryDays.Where(date => date >= retiredFrom).ToArray()
            });
        }
        return this with { Microcycles = microcycles };
    }

    private int RevisionAt(DateOnly date)
    {
        for (var index = Revisions.Count - 1; index > 0; index--)
            if (Revisions[index].EffectiveDate <= date)
                return index;
        return 0;
    }

    internal Macrocycle At(DateOnly date) => Snapshot(RevisionAt(date));

    internal DateOnly? RevisionEffectiveDateAt(DateOnly date)
    {
        var index = RevisionAt(date);
        return index > 0 ? Revisions[index].EffectiveDate : null;
    }

    private Macrocycle Snapshot(int revision)
    {
        var snapshot = Revisions[revision].Macrocycle;
        return snapshot with { StopDate = Macrocycle.StopDate <= snapshot.PlannedEndDate ? Macrocycle.StopDate : null };
    }

    internal Macrocycle? PrescriptionIntentAt(DateOnly date, Microcycle? microcycle) =>
        microcycle is not null && microcycle.MacrocycleRevisionIndex != RevisionAt(date)
            ? Snapshot(microcycle.MacrocycleRevisionIndex)
            : null;

    public SavedMacrocycle Revise(MacrocycleRevision revision, DateTimeOffset savedAt)
    {
        var date = revision.EffectiveDate;
        var proposed = revision.Macrocycle with { StopDate = Macrocycle.StopDate };
        if (date < Macrocycle.PlannedStartDate || date > Macrocycle.EffectiveEndDate
            || date > proposed.PlannedEndDate || proposed.StopDate > proposed.PlannedEndDate)
            throw new ArgumentException("The revision date must be within both effective Macrocycle periods.");

        var current = At(date);
        if (current.PlannedEndDate == proposed.PlannedEndDate
            && current.Goals.SequenceEqual(proposed.Goals) && current.Mesocycles.SequenceEqual(proposed.Mesocycles))
            return this;
        if (date < Revisions[^1].EffectiveDate)
            throw new ArgumentException("The revision cannot take effect before an already agreed later revision.");

        foreach (var microcycle in Microcycles.Where(week => week.RetiredFrom is null))
        {
            var start = microcycle.WeekOutline.StartDate > date ? microcycle.WeekOutline.StartDate : date;
            var end = microcycle.EffectiveEndDate;
            if (Macrocycle.StopDate is { } stopDate && end > stopDate)
                end = stopDate;
            if (start > end)
                continue;
            if (end > proposed.EffectiveEndDate || end > proposed.WeekAt(start).End)
                throw new ArgumentException("An existing future WeekOutline would fall outside its effective week in the revised Macrocycle.");
        }

        // Prescriptions retain their indexes even when a revision is superseded on the same date.
        return this with { Macrocycle = proposed, LastSyncedAt = savedAt, Revisions = [.. Revisions, revision] };
    }

    public SavedMacrocycle SavePrescription(Microcycle microcycle, DateTimeOffset savedAt)
    {
        var outline = microcycle.WeekOutline;
        var revision = RevisionAt(outline.StartDate);
        var week = Snapshot(revision).WeekAt(outline.StartDate);
        var effectiveWeek = At(outline.EndDate);
        if (outline.EndDate > Macrocycle.EffectiveEndDate
            || outline.EndDate > effectiveWeek.PlannedEndDate)
            throw new ArgumentException("The WeekOutline must end within the effective Macrocycle.");
        if (outline.EndDate != week.End || outline.Order != week.Order)
            throw new ArgumentException("The WeekOutline dates and order must match its calendar week within the effective Mesocycle.");

        var overlaps = Microcycles.Any(item => item.RetiredFrom is null && item.WeekOutline.StartDate <= outline.EndDate
            && item.EffectiveEndDate >= outline.StartDate);
        var effectiveStart = Revisions[revision].EffectiveDate;
        if (outline.StartDate != week.Start && outline.StartDate != effectiveStart && !overlaps)
            throw new ArgumentException("An initial WeekOutline must start on the first effective date of its calendar week.");
        if (overlaps && outline.StartDate < DateOnly.FromDateTime(savedAt.UtcDateTime))
            throw new ArgumentException("A revision must start today (UTC) or later to preserve past prescriptions.");

        var retained = Microcycles
            .Where(item => item.RetiredFrom is not null
                || item.WeekOutline.StartDate < outline.StartDate || item.WeekOutline.StartDate > outline.EndDate)
            .Select(item => item.Covers(outline.StartDate) ? item.PreserveBefore(outline.StartDate) : item);
        return this with
        {
            LastSyncedAt = savedAt,
            Microcycles = [.. retained, microcycle with
            {
                MacrocycleRevisionIndex = revision,
                OutlineOnly = microcycle.ScheduledWorkouts.Count == 0
            }]
        };
    }
}

public sealed class MacrocycleService(IMacrocycleRepository repository, TimeProvider clock)
{
    public async Task<MacrocycleResponse> SetAsync(string userId, Macrocycle macrocycle, MacrocycleStop? stop,
        DateOnly? revisionEffectiveDate,
        CancellationToken cancellationToken)
    {
        macrocycle.Validate();
        if (stop is not null && (stop.StopDate < stop.PlannedStartDate || stop.StopDate >= macrocycle.PlannedStartDate))
            throw new ArgumentException("The stop date must fall from the existing Macrocycle's start up to the day before the replacement starts.");
        var savedAt = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(savedAt.UtcDateTime);
        if (revisionEffectiveDate is { } date)
        {
            if (stop is not null || date < today)
                throw new ArgumentException("A revision must start today (UTC) or later and cannot include a Macrocycle stop.");
            var saved = await repository.ReviseAsync(userId, new(date, macrocycle), savedAt, cancellationToken);
            return Locate(saved, date, today);
        }
        await repository.AddAsync(userId, macrocycle, stop, savedAt, cancellationToken);
        return Locate(macrocycle, savedAt, macrocycle.PlannedStartDate, today);
    }

    public async Task<MacrocycleResponse> GetAsync(string userId, DateOnly? date, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var requestedDate = date ?? today;
        var saved = (await repository.ReadAsync(userId, requestedDate, requestedDate, cancellationToken)).SingleOrDefault();
        return saved is not null
            ? Locate(saved, requestedDate, today)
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
        CancellationToken cancellationToken, bool includeRetired)
    {
        var saved = await repository.ReadAsync(userId, from, to, cancellationToken, includeRetired);
        var microcycles = saved.SelectMany(entry => entry.Microcycles).Where(week => week.RetiredFrom is null);
        var retiredWeeks = includeRetired
            ? saved.SelectMany(entry => entry.Microcycles
                .Where(week => week.RetiredFrom <= to && week.EffectiveEndDate >= from)
                .Select(week => new RetiredWeek(entry.Macrocycle.PlannedStartDate, week.RetiredFrom!.Value,
                    week.EffectiveEndDate, week.WeekOutline, week.ScheduledWorkouts, week.RecoveryDays)))
                .OrderBy(week => week.From).ThenBy(week => week.MacrocycleStartDate).ToArray()
            : null;
        var lastSyncedAt = saved.Where(entry => entry.Macrocycle.EffectiveEndDate >= from
                || retiredWeeks?.Any(week => week.MacrocycleStartDate == entry.Macrocycle.PlannedStartDate) == true)
            .Select(entry => (DateTimeOffset?)entry.LastSyncedAt).Max();
        return ScheduledWorkoutsResponse.ForRange(from, to, microcycles, lastSyncedAt)
            with { RetiredWeeks = retiredWeeks };
    }

    internal async Task<Microcycle[]> ReadEffectiveWeeksAsync(string userId, DateOnly from, DateOnly to,
        CancellationToken cancellationToken)
    {
        var saved = await repository.ReadAsync(userId, from, to, cancellationToken);
        return saved.SelectMany(entry => entry.Microcycles)
            .Where(week => week.RetiredFrom is null && week.WeekOutline.StartDate <= to && week.EffectiveEndDate >= from)
            .OrderBy(week => week.WeekOutline.StartDate).ToArray();
    }

    private static MacrocycleResponse Locate(SavedMacrocycle saved, DateOnly date, DateOnly today)
    {
        var microcycle = saved.Microcycles.SingleOrDefault(item => item.Covers(date));
        return Locate(saved.At(date), saved.LastSyncedAt, date, today, microcycle?.WeekOutline,
            saved.PrescriptionIntentAt(date, microcycle), saved.Macrocycle.EffectiveEndDate)
            with { RevisionEffectiveDate = saved.RevisionEffectiveDateAt(date) };
    }

    private static MacrocycleResponse Locate(Macrocycle macrocycle, DateTimeOffset lastSyncedAt, DateOnly date, DateOnly today,
        WeekOutline? weekOutline = null, Macrocycle? weekOutlineMacrocycle = null, DateOnly? effectiveEndDate = null)
    {
        var (mesocycle, weekStart, weekEnd, weekOrder) = macrocycle.WeekAt(date);
        var elapsed = date.DayNumber - mesocycle.StartDate.DayNumber;
        var status = today < macrocycle.PlannedStartDate ? "future"
            : today > (effectiveEndDate ?? macrocycle.EffectiveEndDate) ? "historical" : "current";
        return new(date, status, macrocycle, lastSyncedAt, mesocycle, elapsed, weekOrder,
            weekStart, weekEnd, weekOutline is null ? "absent" : "present", weekOutline, weekOutlineMacrocycle);
    }
}
