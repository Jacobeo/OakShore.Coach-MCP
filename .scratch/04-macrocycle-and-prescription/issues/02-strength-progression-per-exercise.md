# 02: Show strength progression per Exercise

**What to build:** The athlete can see whether strength is progressing over
months for each Exercise, with the recorded work beside each estimate so that a
change in repetition scheme is not mistaken for a change in strength.

**Blocked by:** [01: Summarize recorded training](01-recorded-training-summary.md).

**Status:** needs-info

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[ADR 0007](../../../docs/adr/0007-prescription-needs-per-exerciseset-detail.md),
[ADR 0016](../../../docs/adr/0016-fit-cannot-state-a-bodyweight-load.md).

- [ ] `get_training_summary` includes an EstimatedOneRepMax trend per Exercise
  using the agreed equation and best-working-ExerciseSet selection rule. Exercise
  identity retains its category and optional name; a category with no name is
  not discarded or merged into an unknown Exercise.
- [ ] Each estimate is labelled as an estimate and includes the recorded top
  ExerciseSet's repetitions and weight, with the repetition scheme visible.
  Comparisons expose a scheme change instead of presenting it as uninterrupted
  strength progression.
- [ ] An estimate based on more than ten repetitions is lower-confidence.
  Resting and CancelledExerciseSets contribute no estimate.
- [ ] Missing repetitions or usable load produce an explicit unavailable
  estimate. Bodyweight, missing weight and stated zero weight remain distinct;
  FIT-derived history is not used to invent a bodyweight load or substitute the
  athlete's current body weight for an unknown historical value.
- [ ] Strength progression is never combined across Exercises. Volume remains
  confined to one Activity's StrengthDetail and is not reported as accumulated
  TrainingLoad.
- [ ] Summary size remains bounded, and the extension preserves read-only
  annotation, structuredContent only, freshness and UserId isolation.
- [ ] Existing MCP boundary tests ingest realistic ExerciseSets and verify the
  agreed calculation, best-ExerciseSet selection, repeated observations, a
  repetition-scheme change, high-repetition confidence, missing data, complete
  category-only Exercise identity and ExerciseSetSource limitations.
- [ ] All added tracked files appear in the solution and dependency checks stay
  green. Recorded Activities and ExerciseSets remain read-only.

## Open decision

Select the EstimatedOneRepMax equation and make best-working-ExerciseSet
selection, including ties, explicit before implementation. Epley was proposed
but has not been explicitly selected. Approval of the ticket breakdown does not
choose a calculation rule.
