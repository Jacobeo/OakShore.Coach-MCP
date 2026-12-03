namespace OakShore.Coach.Domain;

public sealed record ExerciseSetObservation(Exercise Exercise, long ActivityId, DateTimeOffset StartTimeUtc, int Position,
    int? Repetitions, decimal? WeightKg, bool Bodyweight, string Source)
{
    internal decimal? EstimateKg => this switch
    {
        { WeightKg: > 0, Repetitions: 1 } => WeightKg,
        { WeightKg: > 0, Repetitions: > 1 } => WeightKg * (30 + Repetitions) / 30,
        _ => null
    };

    // FIT has no encoding for a stated bodyweight load (ADR 0016).
    private bool StatedBodyweight => Source == ExerciseSetSource.GarminApi && Bodyweight;

    private string Status => this switch
    {
        { Repetitions: null } => "missingRepetitions",
        { StatedBodyweight: true } => "bodyweight",
        { WeightKg: null } => "missingWeight",
        { WeightKg: 0 } => "zeroWeight",
        { Repetitions: > 10 } => "lowerConfidence",
        _ => "estimated"
    };

    internal EstimatedOneRepMax ToEstimatedOneRepMax(bool? repSchemeChanged) =>
        new(ActivityId, DateOnly.FromDateTime(StartTimeUtc.UtcDateTime), Position, Repetitions,
            WeightKg, StatedBodyweight, Source, EstimateKg is decimal kg ? decimal.Round(kg, 4) : null,
            Status, repSchemeChanged);
}

public sealed record EstimatedOneRepMax(long ActivityId, DateOnly Date, int ExerciseSetPosition,
    int? Repetitions, decimal? WeightKg, bool Bodyweight, string Source, decimal? EstimatedOneRepMaxKg,
    string Status, bool? RepSchemeChanged);

public sealed record ExerciseTrend(Exercise Exercise, IReadOnlyList<EstimatedOneRepMax> Observations, int OmittedObservations)
{
    public const int PageSize = 3;
    private const int ObservationBudget = 9;

    internal static ExerciseTrend[] From(IReadOnlyList<ExerciseSetObservation> sets)
    {
        var exercises = sets.GroupBy(set => set.Exercise)
            .OrderBy(group => group.Key.Category, StringComparer.Ordinal).ThenBy(group => group.Key.Name, StringComparer.Ordinal)
            .ToArray();
        if (exercises.Length == 0)
            return [];

        var limit = ObservationBudget / exercises.Length;
        return exercises.Select(exercise =>
        {
            var topSets = exercise.GroupBy(set => set.ActivityId)
                .Select(activity => activity.OrderByDescending(set => set.EstimateKg)
                    .ThenBy(set => set.EstimateKg.HasValue ? set.Repetitions : null).ThenBy(set => set.Position).First())
                .OrderBy(set => set.StartTimeUtc).ThenBy(set => set.ActivityId).ToArray();
            var observations = Sample(topSets, limit);
            return new ExerciseTrend(exercise.Key, observations, topSets.Length - observations.Count);
        }).ToArray();
    }

    private static IReadOnlyList<EstimatedOneRepMax> Sample(ExerciseSetObservation[] topSets, int limit)
    {
        var count = Math.Min(topSets.Length, limit);
        var observations = new List<EstimatedOneRepMax>(count);
        var previousIndex = 0;
        for (var i = 0; i < count; i++)
        {
            // Space samples across the range, including the first and last Activity.
            var index = count == 1 ? 0 : (int)((long)i * (topSets.Length - 1) / (count - 1));
            var changed = i == 0 ? null : RepSchemeChanged(topSets, previousIndex, index);
            observations.Add(topSets[index].ToEstimatedOneRepMax(changed));
            previousIndex = index;
        }
        return observations;
    }

    private static bool? RepSchemeChanged(ExerciseSetObservation[] sets, int start, int end)
    {
        int? firstRepetitions = null;
        var missing = false;
        for (var i = start; i <= end; i++)
        {
            if (sets[i].Repetitions is not int repetitions)
            {
                missing = true;
                continue;
            }
            firstRepetitions ??= repetitions;
            if (repetitions != firstRepetitions)
                return true;
        }
        return missing ? null : false;
    }
}
