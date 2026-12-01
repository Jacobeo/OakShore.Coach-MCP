# 09: Revise future Macrocycle intent after agreement

**What to build:** When a Constraint, recent training or a prolonged gap changes
what is realistic, the coaching client can propose revised remaining Mesocycles
or Goal priorities, save the agreed structure, and retain the meaning of the work
already done.

**Blocked by:** [07: Prescribe and read a Microcycle](07-weekly-prescription-and-readback.md).

**Status:** ready-for-agent

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md).

- [ ] `set_macrocycle` accepts an agreed client-authored revision of remaining
  Mesocycle dates or adaptation and progression/recovery intent. Revised
  structures satisfy date containment, calendar-week boundaries, ordering and
  effective-period validation.
- [ ] An explicit agreed revision can change the Macrocycle's Goal snapshot
  and priorities for future work while retaining the intent that applied to
  past work. Editing the AthleteProfile alone never retargets a Macrocycle.
- [ ] The revision preserves past weekly intent and prescriptions, including
  when the change takes effect within a week. Historical readback retains the
  structure and Goal intent needed to interpret earlier Activities and later
  historical Adherence.
- [ ] Existing future weekly work cannot silently become attached to a
  different historical intent or fall outside the structure it belongs to.
  Invalid relationships are rejected without a partial revision; weekly
  re-prescription remains a separate authored operation.
- [ ] Tool descriptions support proposing a structural change proactively but
  require agreement before saving it. The creation Skill remains limited to
  initial creation, and the server never decides that a gap requires a change.
- [ ] Readback shows the revised direction for future dates and unchanged past
  intent. An unchanged proposal or a rejected revision leaves stored work
  unchanged.
- [ ] Existing MCP boundary tests create Macrocycles and prescriptions through
  their tools, then verify valid and invalid revisions, future and past date
  readback, Goal-snapshot independence, original prose and effective boundaries.
  Ticket 12 verifies that resulting historical Adherence stays unchanged.
- [ ] All stored access is isolated by UserId, all responses carry freshness and
  structuredContent only, architecture checks pass and added tracked files
  appear in the solution.
