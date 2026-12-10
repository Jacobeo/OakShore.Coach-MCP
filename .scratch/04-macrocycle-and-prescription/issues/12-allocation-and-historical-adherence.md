# 12: Assess allocation Adherence across mixed periods

**What to build:** The athlete can compare recorded training with the work
agreed over a month or longer, including prescribed periods, outline-only weeks
and periods with no baseline. Later revisions and replacements preserve the
meaning of earlier comparisons.

**Blocked by:** [09: Revise future Macrocycle intent after agreement](09-agreed-future-macrocycle-revisions.md);
[10: Retire remaining weekly work during replacement](10-retire-weekly-work-on-replacement.md);
[11: Assess Adherence against ScheduledWorkouts](11-adherence-against-scheduled-workouts.md).

**Status:** done

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md).

- [x] The athlete can save an agreed WeekOutline without ScheduledWorkouts
  through `prescribe`, then retrieve and assess it through MCP. Recovery days
  require explicit agreement. Dates omitted from both ScheduledWorkouts and
  recovery days remain unprescribed. No extra tool, creation-time weekly
  planning or stored interview draft is introduced.
- [x] For a full week with only a WeekOutline, `get_training_summary` compares recorded
  Activity counts by modality with its agreed allocation. Lighter recovery
  weeks use their actual allocation, without deriving a quota from Mesocycle
  prose or AthleteProfile frequency.
- [x] Where neither ScheduledWorkouts nor an agreed WeekOutline exists, return
  the recorded training and an explicit absence of an Adherence baseline. Do
  not score the period as zero or include it as missed work in an aggregate.
- [x] Mixed ranges distinguish ScheduledWorkout matching, allocation comparison
  and no-baseline periods, with no double counting or fallback that overrides
  an individual prescription. Incomplete synced coverage remains qualified
  separately from a missing baseline.
- [x] When the requested range or a Macrocycle replacement clips a WeekOutline,
  `get_training_summary` shows recorded Activity counts by modality for the
  covered dates alongside the original full-week allocation. It reports the
  original week dates and the effective dates being compared, marks the
  comparison as partial and excludes it from aggregate allocation scoring.
  Dated ScheduledWorkouts can still be assessed for the dates they applied.
- [x] Historical Adherence uses the intent and prescriptions that applied at
  the time. Re-prescription, agreed structural revision and early replacement
  preserve past comparisons; retired future work supplies no baseline from the
  replacement's start date.
- [x] Summaries aggregate across Mesocycles and historical Macrocycles while
  keeping baseline types and evidence limitations visible. The same range can
  be compared before and after a later revision without changing its past
  meaning.
- [x] Existing MCP boundary tests create all intent through the tools and seed
  recorded data through ingest. Cover prescribed, outline-only and no-baseline
  periods; recovery allocations; partial weeks; gaps; mixed ranges; stale sync;
  and history before and after revisions, re-prescription and replacements.
- [x] Responses stay within the client budget, carry freshness and
  structuredContent only, and isolate every query and write by UserId.
  Dependency checks pass and added tracked files appear in the solution.
- [x] Demonstrate the server-side behavior required by build-order step 7:
  comparison against the work agreed, explicit data gaps and unchanged past
  Adherence after a later structural revision. Ticket 13 demonstrates the
  corresponding real coaching conversation.
