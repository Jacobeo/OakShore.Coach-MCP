# 11: Assess Adherence against ScheduledWorkouts

**What to build:** The athlete can ask how much of their prescribed work they
completed and receive completion Adherence against individual ScheduledWorkouts,
with uncertain matches and incomplete synced evidence made explicit.

**Blocked by:** [01: Summarize recorded training](01-recorded-training-summary.md);
[07: Prescribe and read a Microcycle](07-weekly-prescription-and-readback.md).

**Status:** done

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[ADR 0002](../../../docs/adr/0002-own-datastore-is-the-system-of-record.md).

- [x] `get_training_summary` compares recorded Activities with individual
  ScheduledWorkouts under the agreed matching rule, returning enough matched,
  unmatched and uncertain evidence to explain its completion Adherence.
- [x] Matching is deterministic, uses only supported stored facts, and does not
  count one Activity as completing multiple ScheduledWorkouts. Ambiguous cases
  are surfaced rather than resolved by a confident guess.
- [x] The matching contract makes date interpretation, modality compatibility,
  moved work and multiple candidate Activities or ScheduledWorkouts explicit.
  It does not assume that a mutable Garmin Workout identifies its original
  prescription.
- [x] An agreed recovery day creates no ScheduledWorkout to mark as missed.
  Additional recorded Activities remain visible as recorded training without
  automatically satisfying unrelated prescriptions or changing the baseline.
- [x] A baseline with missing Activity coverage is distinguished from confirmed
  missed work. Reports carry freshness and identify what cannot yet be assessed;
  a null sync time or a gap is never converted into a confirmed zero.
- [x] The measure is completion Adherence only. HeartRateZone distribution may
  be shown, but intensity Adherence and judgements about inferred intent remain
  deferred. No new tool or server-side model call is introduced.
- [x] Existing MCP boundary tests ingest Activities and prescribe work through
  their tools, then verify precise matches, nonmatches, multiple candidates,
  moved work, repeated queries, recovery days, range boundaries, sparse coverage and
  isolation against real SQL Server.
- [x] Responses remain bounded, read-only and structuredContent only, with
  freshness and UserId isolation. Architecture checks pass and all new tracked
  files appear in the solution.

## Matching rule

Within the requested UTC range, match a ScheduledWorkout with a name to a
recorded Activity with the same name and modality when each is the other's only
candidate. Compare names ignoring case and surrounding whitespace. Report
the recorded UTC date on completion. Leave duplicate name matches uncertain.
Activities in outline-only periods continue to count against the allocation.

For unnamed ScheduledWorkouts, match mutual unique candidates by UTC date
and modality after reserving Activities with name evidence. Date and modality
alone leave a named ScheduledWorkout uncertain. For ScheduledWorkouts without a
same-day candidate, report unpaired same-modality Activities on other dates
as possible moved work.

Assess full Activity coverage using a sync delivery after the ScheduledWorkout's
UTC date ends. Report coverage independently of observed ambiguity so both
conditions are visible.

## Comments

### 2026-12-10 — Verified

The SQL Server-backed MCP boundary test demonstrates the ScheduledWorkout
comparison and sync-coverage portion of build-order step 7. It verifies unique
matches, modality and UTC-range boundaries, ambiguity on both sides, possible
moved work, recovery days, partial-day delivery, repeatability and UserId
isolation. Ticket 12 covers WeekOutline allocation and historical Adherence.
