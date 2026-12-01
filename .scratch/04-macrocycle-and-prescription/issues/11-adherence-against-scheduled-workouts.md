# 11: Assess Adherence against ScheduledWorkouts

**What to build:** The athlete can ask how much of their prescribed work they
completed and receive completion Adherence against individual ScheduledWorkouts,
with uncertain matches and incomplete synced evidence made explicit.

**Blocked by:** [01: Summarize recorded training](01-recorded-training-summary.md);
[07: Prescribe and read a Microcycle](07-weekly-prescription-and-readback.md).

**Status:** needs-info

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[ADR 0002](../../../docs/adr/0002-own-datastore-is-the-system-of-record.md).

- [ ] `get_training_summary` compares recorded Activities with individual
  ScheduledWorkouts under the agreed matching rule, returning enough matched,
  unmatched and uncertain evidence to explain its completion Adherence.
- [ ] Matching is deterministic, uses only supported stored facts, and does not
  count one Activity as completing multiple ScheduledWorkouts. Ambiguous cases
  are surfaced rather than resolved by a confident guess.
- [ ] The matching contract makes date interpretation, modality compatibility,
  moved work and multiple candidate Activities or ScheduledWorkouts explicit.
  It does not assume that a mutable Garmin Workout identifies its original
  prescription.
- [ ] An agreed recovery day creates no ScheduledWorkout to mark as missed.
  Additional recorded Activities remain visible as recorded training without
  automatically satisfying unrelated prescriptions or changing the baseline.
- [ ] A baseline with missing Activity coverage is distinguished from confirmed
  missed work. Reports carry freshness and identify what cannot yet be assessed;
  a null sync time or a gap is never converted into a confirmed zero.
- [ ] The measure is completion Adherence only. HeartRateZone distribution may
  be shown, but intensity Adherence and judgements about inferred intent remain
  deferred. No new tool or server-side model call is introduced.
- [ ] Existing MCP boundary tests ingest Activities and prescribe work through
  their tools, then verify precise matches, nonmatches, multiple candidates,
  repeated queries, recovery days, range boundaries, sparse coverage and
  isolation against real SQL Server.
- [ ] Responses remain bounded, read-only and structuredContent only, with
  freshness and UserId isolation. Architecture checks pass and all new tracked
  files appear in the solution.

## Open decision

Choose how an Activity is matched to a ScheduledWorkout before implementation.
Stored Activities have no prescription link. Unique UTC-date-and-modality
matching, with one-to-one use and explicit ambiguity, was proposed but has not
been explicitly selected; requiring an explicit link is the other discussed
option. Confirm the associated date and modality rules instead of treating
approval of the ticket breakdown as a matching decision.
