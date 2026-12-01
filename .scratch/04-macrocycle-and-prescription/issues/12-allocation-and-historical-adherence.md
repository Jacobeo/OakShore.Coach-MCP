# 12: Assess allocation Adherence across mixed periods

**What to build:** The athlete can compare recorded training with the work
agreed over a month or longer, including prescribed periods, outline-only weeks
and periods with no baseline. Later revisions and replacements preserve the
meaning of earlier comparisons.

**Blocked by:** [09: Revise future Macrocycle intent after agreement](09-agreed-future-macrocycle-revisions.md);
[10: Retire remaining weekly work during replacement](10-retire-weekly-work-on-replacement.md);
[11: Assess Adherence against ScheduledWorkouts](11-adherence-against-scheduled-workouts.md).

**Status:** needs-info

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md).

- [ ] The athlete can save an agreed WeekOutline without ScheduledWorkouts
  through the selected existing tool workflow, then retrieve and assess it
  through MCP. No extra tool, creation-time weekly planning or stored interview
  draft is introduced.
- [ ] Where only a WeekOutline exists, `get_training_summary` compares recorded
  Activity counts by modality with its agreed allocation. Lighter recovery
  weeks use their actual allocation, without deriving a quota from Mesocycle
  prose or AthleteProfile frequency.
- [ ] Where neither ScheduledWorkouts nor an agreed WeekOutline exists, return
  the recorded training and an explicit absence of an Adherence baseline. Do
  not score the period as zero or include it as missed work in an aggregate.
- [ ] Mixed ranges distinguish ScheduledWorkout matching, allocation comparison
  and no-baseline periods, with no double counting or fallback that overrides
  an individual prescription. Incomplete synced coverage remains qualified
  separately from a missing baseline.
- [ ] Partial-week and clipped-range comparisons follow the agreed rule. The
  response retains original allocation and effective-date information without
  inventing which days owned an undated weekly modality count.
- [ ] Historical Adherence uses the intent and prescriptions that applied at
  the time. Re-prescription, agreed structural revision and early replacement
  preserve past comparisons; retired future work supplies no baseline from the
  replacement's start date.
- [ ] Summaries aggregate across Mesocycles and historical Macrocycles while
  keeping baseline types and evidence limitations visible. The same range can
  be compared before and after a later revision without changing its past
  meaning.
- [ ] Existing MCP boundary tests create all intent through the tools and seed
  recorded data through ingest. Cover prescribed, outline-only and no-baseline
  periods; recovery allocations; partial weeks; gaps; mixed ranges; stale sync;
  and history before and after revisions, re-prescription and replacements.
- [ ] Responses stay within the client budget, carry freshness and
  structuredContent only, and isolate every query and write by UserId.
  Dependency checks pass and added tracked files appear in the solution.
- [ ] Demonstrate the server-side behavior required by build-order step 7:
  comparison against the work agreed, explicit data gaps and unchanged past
  Adherence after a later structural revision. Ticket 13 demonstrates the
  corresponding real coaching conversation.

## Open decisions

- Select how an agreed outline-only week is saved. Allowing `prescribe` to save
  the outline without ScheduledWorkouts was proposed, with explicit recovery
  days kept distinct from days without a prescription. Saving WeekOutlines
  through `set_macrocycle` was the alternative. Neither route has been
  explicitly selected.
- Agree how an allocation is compared when a range or replacement cuts a week
  short. Weekly counts have no daily breakdown, so a proportional quota or an
  earlier-days quota cannot be inferred. Retaining the full agreed allocation
  and qualifying the partial comparison is an option to discuss, not an
  approved scoring rule.
