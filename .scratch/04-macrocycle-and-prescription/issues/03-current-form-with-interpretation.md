# 03: Expose current form with interpretation

**What to build:** The athlete and coaching client can read current form from
stored TrainingLoad, VO2max and SleepNights, with the interpretation and missing
evidence expressed in the response rather than left to a bare number.

**Blocked by:** None (can start immediately).

**Status:** ready-for-agent

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[ADR 0009](../../../docs/adr/0009-trainingload-has-two-axes.md),
[ADR 0011](../../../docs/adr/0011-this-watch-records-no-hrv.md),
[ADR 0012](../../../docs/adr/0012-daily-form-is-one-training-status-call.md).

- [ ] `get_current_form` returns Garmin's stored weekly TrainingLoad against its
  stored tunnel, with the value, available range, observation date and
  below/inside/above status together. Incomplete figures are identified as
  incomplete rather than assigned a fabricated status.
- [ ] Tool wording and payload interpretation describe the systemic axis as
  load progression, never a target or an injury-risk prediction. They are
  available to ordinary coaching independently of the creation Skill.
- [ ] The strength axis returns the count of working ExerciseSets in the last
  seven days and the four-week weekly average. It has no ratio or invented
  status. Bodyweight working ExerciseSets count; CancelledExerciseSets do not.
- [ ] Sleep is duration for last night and the seven-day average, with coverage
  and the interpretation that duration is an upper bound on a fragmented night.
  A missing night is not zero duration.
- [ ] VO2max returns a four-to-six-week trend per recorded sport under Garmin's
  estimate dates, without manufacturing daily observations from an unchanged
  estimate. Interpretation allows a flat trend during strength-focused
  Mesocycles.
- [ ] No tool returns sleep-stage minutes, BodyBattery, StressLevel, HRV,
  TrainingReadiness, a systemic acute:chronic ratio or Garmin load-focus buckets.
  No substitute model or extra Garmin call is introduced.
- [ ] Every part carries its applicable observation dates, sync freshness and
  missing-data qualifications. The read-only tool returns structuredContent
  only and isolates all stored reads by UserId.
- [ ] Existing MCP boundary tests seed through ingest and verify both load
  axes, controlled date boundaries, range statuses, incomplete and stale data,
  missing SleepNights, VO2max dating and the absence of excluded figures.
- [ ] All added tracked files appear in the solution and architecture checks
  pass. The server computes deterministic summaries and never calls a model.
