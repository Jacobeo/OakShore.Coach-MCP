# 10: Retire remaining weekly work during replacement

**What to build:** An approved replacement Macrocycle becomes the direction for
weekly coaching from its agreed start date, with the old remaining weekly work
removed from current use and all earlier intent retained as history.

**Blocked by:** [05: Create later and replacement Macrocycles](05-later-and-replacement-macrocycles.md);
[07: Prescribe and read a Microcycle](07-weekly-prescription-and-readback.md).

**Status:** done

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md).

- [x] The existing replacement operation stops the old Macrocycle, saves its
  replacement and retires the old remaining WeekOutlines and ScheduledWorkouts
  from current use in one atomic change.
- [x] From the replacement's start date, `get_scheduled_workouts` returns none of
  the old remaining work as current. `get_macrocycle` resolves the replacement
  and explicitly reports that its weekly detail has not yet been created.
- [x] The stopped Macrocycle retains its original Goal snapshot, deadline,
  planned dates and Mesocycle intent, plus its actual stop. Historical readback
  retains retired WeekOutline and ScheduledWorkout details and distinguishes
  them from current work.
- [x] A stop within a prescribed week retires only its remaining portion.
  Earlier days keep the prescriptions and weekly intent that applied to them;
  the original WeekOutline detail is not rewritten into an invented allocation
  for those days. Ticket 12 determines how partial outline-only comparisons are
  reported.
- [x] Invalid replacements and failed saves leave the old effective period and
  all current weekly work unchanged. The operation cannot expose a replacement
  alongside still-current old work from the same dates.
- [x] Creating a later Macrocycle leaves the current Macrocycle and its weekly
  work unchanged. Weekly coaching authors new weekly detail separately after a
  replacement rather than copying the old remaining prescriptions.
- [x] Existing MCP boundary tests create weekly work and replace Macrocycles
  through the tools, verifying current versus historical readback, midweek
  cutoffs, original intent, atomic rejection and isolation. Ticket 12 asserts
  that retired future work supplies no later Adherence baseline.
- [x] Responses retain freshness and structuredContent only. Every stored table
  and query carries UserId, dependency checks stay green and added tracked files
  appear in the solution. Recorded Activities and Garmin remain untouched.

## Comments

### 2026-12-10 — Verified

The SQL Server-backed MCP boundary test demonstrates the replacement portion
of build-order step 6. It verifies that a midweek replacement preserves past
weekly intent, retires the rest of that week and subsequent prescribed weeks,
and leaves the replacement unprescribed until new work is authored. The optional
`includeRetired` argument to `get_scheduled_workouts` returns the full retired
portions of overlapping weeks in `retiredWeeks`. The test also covers rejection,
later Macrocycles and UserId isolation. Ticket 13 covers live weekly coaching.
