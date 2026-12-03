# 02: Show strength progression per Exercise

**What to build:** The athlete can see whether strength is progressing over
months for each Exercise, with the recorded work beside each estimate so that a
change in repetition scheme is not mistaken for a change in strength.

**Blocked by:** [01: Summarize recorded training](01-recorded-training-summary.md).

**Status:** done

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[ADR 0007](../../../docs/adr/0007-prescription-needs-per-exerciseset-detail.md),
[ADR 0016](../../../docs/adr/0016-fit-cannot-state-a-bodyweight-load.md).

- [x] `get_training_summary` includes an EstimatedOneRepMax trend per Exercise
  using the agreed equation and best-working-ExerciseSet selection rule. Exercise
  identity retains its category and optional name; a category with no name is
  not discarded or merged into an unknown Exercise.
- [x] Each estimate is labelled as an estimate and includes the recorded top
  ExerciseSet's repetitions and weight, with the repetition scheme visible.
  Comparisons expose a scheme change instead of presenting it as uninterrupted
  strength progression.
- [x] An estimate based on more than ten repetitions is lower-confidence.
  Resting and CancelledExerciseSets contribute no estimate.
- [x] Missing repetitions or usable load produce an explicit unavailable
  estimate. Bodyweight, missing weight and stated zero weight remain distinct;
  FIT-derived history is not used to invent a bodyweight load or substitute the
  athlete's current body weight for an unknown historical value.
- [x] Strength progression is never combined across Exercises. Volume remains
  confined to one Activity's StrengthDetail and is not reported as accumulated
  TrainingLoad.
- [x] Summary size remains bounded, and the extension preserves read-only
  annotation, structuredContent only, freshness and UserId isolation.
- [x] Existing MCP boundary tests ingest realistic ExerciseSets and verify the
  agreed calculation, best-ExerciseSet selection, repeated observations, a
  repetition-scheme change, high-repetition confidence, missing data, complete
  category-only Exercise identity and ExerciseSetSource limitations.
- [x] All added tracked files appear in the solution and dependency checks stay
  green. Recorded Activities and ExerciseSets remain read-only.

## Agreed calculation

For each Exercise within one Activity, use the recorded kilograms for a single
repetition and the Epley estimate for two or more repetitions. Choose the
highest unrounded estimate, breaking ties by fewer repetitions and then the
earliest ExerciseSet in recorded order. A set above ten repetitions can win.
Display estimates to at most four decimal places.

If no estimate is available, show the earliest active ExerciseSet with missing
repetitions or unusable load. Return its recorded fields, ExerciseSetSource
and reason. A resting or zero-repetition ExerciseSet supplies no observation.

## Reading the summary

`strength.exerciseTrends` covers the requested dates. Each page contains up to
three Exercises ordered by category and name, sharing a budget of nine dated
observations. When sampling is needed, the first and last Activities and evenly
spaced observations between them are retained. `omittedObservations` counts
the other Activities for that Exercise. Pass `nextExerciseOffset` as
`exerciseOffset` with the same dates to read the next page.

`repSchemeChanged` compares the recorded repetitions between successive
displayed observations, including intervening observations. True records a known
change. False means every observation in the interval recorded the same
repetitions. Null means the comparison is unavailable.

## Verification

The authenticated SQL Server MCP tests check calculation and tie-breaking,
Exercise identity, scheme changes across omitted observations, and unavailable
loads from Garmin's API and FIT. Both pages of the 90-day and 720-day fixtures
fit within 8 KiB. The .NET solution and Python sync suites pass.
