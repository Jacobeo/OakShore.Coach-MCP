# 09: Revise future Macrocycle intent after agreement

**What to build:** When a Constraint, recent training or a prolonged gap changes
what is realistic, the coaching client can propose revised remaining Mesocycles
or Goal priorities, save the agreed structure, and retain the meaning of the work
already done.

**Blocked by:** [07: Prescribe and read a Microcycle](07-weekly-prescription-and-readback.md).

**Status:** done

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md).

- [x] `set_macrocycle` accepts an agreed client-authored revision of remaining
  Mesocycle dates or adaptation and progression/recovery intent. Revised
  structures satisfy date containment, calendar-week boundaries, ordering and
  effective-period validation.
- [x] An explicit agreed revision can change the Macrocycle's Goal snapshot
  and priorities for future work while retaining the intent that applied to
  past work. Editing the AthleteProfile alone never retargets a Macrocycle.
- [x] The revision preserves past weekly intent and prescriptions, including
  when the change takes effect within a week. Historical readback retains the
  structure and Goal intent needed to interpret earlier Activities and later
  historical Adherence.
- [x] Existing future weekly work that still fits retains its authored Macrocycle
  intent until re-prescribed. A revision that would leave a WeekOutline outside
  its effective week is rejected atomically.
- [x] Tool descriptions support proposing a structural change proactively but
  require agreement before saving it. The creation Skill remains limited to
  initial creation, and the server never decides that a gap requires a change.
- [x] Readback shows the revised direction for future dates and unchanged past
  intent. An unchanged proposal or a rejected revision leaves stored work
  unchanged.
- [x] Existing MCP boundary tests create Macrocycles and prescriptions through
  their tools, then verify valid and invalid revisions, future and past date
  readback, Goal-snapshot independence, original prose and effective boundaries.
  Ticket 12 verifies that resulting historical Adherence stays unchanged.
- [x] All stored access is isolated by UserId, all responses carry freshness and
  structuredContent only, architecture checks pass and added tracked files
  appear in the solution.

## Comments

### 2026-12-10 — Verified

The MCP boundary test demonstrates the structural revision portion of
build-order step 6 against SQL Server. It checks readback on both sides of
a midweek effective date, retention of the original prescription intent and
prose, and re-prescription under the revised intent. It also checks
AthleteProfile Goal independence, persistence, UserId isolation, and rejection
without changing stored work. Ticket 13 covers the live coaching conversation.
