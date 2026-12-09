# 04: Save and read an initial Macrocycle

**What to build:** The athlete can save a client-authored Macrocycle with its
prioritized Goal snapshot and dated Mesocycle outlines, retrieve the full intent
in readable structured form, and ask where a date falls before any weekly work
has been prescribed.

**Blocked by:** None (can start immediately).

**Status:** done

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md),
[ADR 0002](../../../docs/adr/0002-own-datastore-is-the-system-of-record.md).

- [x] `set_macrocycle` accepts and persists the authored ordered Goal snapshot,
  shared deadline, planned dates and ordered Mesocycles. Each Mesocycle retains
  its dates, intended adaptation, broad progression intent and recovery prose
  without paraphrasing or flattening them into numeric targets.
- [x] The planned end date equals the captured shared Goal deadline. Invalid
  date ranges, conflicting effective Macrocycles or invalid Mesocycle ordering
  and containment are rejected without a partial save.
- [x] Internal Mesocycle boundaries follow Monday-Sunday calendar weeks. The
  first and last weeks may be shorter to fit the Macrocycle's dates. Three to
  six weeks is guidance, not a Mesocycle length validation rule.
- [x] Saving this initial structure requires and creates no WeekOutlines,
  Microcycle object or ScheduledWorkouts. The response distinguishes an absent
  WeekOutline from an agreed recovery day.
- [x] `get_macrocycle` supports readback of current, future and historical
  structures and locates a requested date. It reports the Mesocycle and elapsed
  time within it, or explicitly reports that the date has no effective
  Macrocycle. Calendar-week transitions and shortened boundary weeks resolve
  consistently.
- [x] Later AthleteProfile Goal edits or reordering do not change the saved
  Goal snapshot or dates. The full saved prose and order remain retrievable.
- [x] Tools validate input, call one domain service and return structuredContent
  only with freshness. Reads are annotated read-only; every stored table and
  query carries UserId. No coaching reasoning or model call runs on the server.
- [x] Existing MCP boundary tests create Macrocycles through the tools, change
  profile facts through their tool, and verify round-trip persistence, host
  recreation, date orientation, rejected writes, snapshot independence,
  freshness and UserId isolation against real SQL Server.
- [x] All added tracked files appear in the solution and dependency checks
  enforce the existing architecture.

## Comments

### 2026-12-09 — Verified

Implementation commit: `f951149`.

The .NET solution passed 170 API tests against SQL Server 2022 and 19
architecture tests. The Macrocycle boundary tests verified authored Goal
and Mesocycle readback after AthleteProfile edits and host recreation, date
orientation across shortened weeks, absence of a WeekOutline, freshness,
UserId isolation, and rejection of invalid and competing writes.

This verifies the server-side save and readback portion of build-order
step 5. The ChatGPT Skill interview demonstration belongs to ticket 06.
