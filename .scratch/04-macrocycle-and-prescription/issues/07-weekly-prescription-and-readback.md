# 07: Prescribe and read a Microcycle

**What to build:** When the athlete asks for a week, the coaching client can
save its authored WeekOutline and Microcycle together and read back what to do
today or during the week, including agreed recovery days.

**Blocked by:** [04: Save and read an initial Macrocycle](04-initial-macrocycle.md).

**Status:** done

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md).

- [x] `prescribe` accepts client-authored WeekOutline dates, order, modality
  counts and progression, recovery and substitution prose, together with the
  Microcycle's dated ScheduledWorkouts and explicit recovery days. The client
  authors the choices; the server does not invent a prescription from dates.
- [x] The WeekOutline and its prescribed work save atomically. Invalid dates,
  relationships or authored work produce structured feedback and no partial
  save. WeekOutlines stay within their Mesocycle and do not overlap; gaps
  between WeekOutlines are valid.
- [x] Validation keeps the prescription within the effective Macrocycle and
  applicable Mesocycle, respects the authored modality allocation and distinguishes
  an agreed recovery day from an omission. Short first and last weeks fit their
  containing dates. No separately stored Microcycle object is required.
- [x] `get_scheduled_workouts(from, to)` returns the current prescribed work and
  explicit recovery days, while reporting dates without a prescription as such.
  A query for today carries enough information for a short answer on a phone.
- [x] `get_macrocycle` includes the saved WeekOutline's allocation and original
  prose and continues to report its absence for weeks without one.
- [x] An ordinary request to prescribe the week authorizes the write without
  an extra creation-style approval step. Tool descriptions distinguish that
  workflow from approval of Macrocycle creation and structural revisions.
- [x] ScheduledWorkouts contain enough detail to describe the authored work.
  Step-level Garmin targets and intervals, Garmin writes and automatic
  prescription generation remain outside this ticket.
- [x] Existing MCP boundary tests create the Macrocycle through its tools and
  verify atomic save, allocation and prose round-trip, recovery versus missing
  prescriptions, sparse weeks, containment, rejected input and persistence
  through the real SQL Server store. Data needed for any assertions is seeded
  through authenticated ingest.
- [x] All responses contain freshness and structuredContent only, reads are
  annotated read-only, and every stored table and query carries UserId.
  Dependency checks pass and all added tracked files appear in the solution.

Outline-only saves, where an agreed WeekOutline has no ScheduledWorkouts, are
added through the route selected for ticket 12. They are distinct from an
explicitly prescribed week of recovery days.

## Comments

### 2026-12-10 — Verified

The .NET solution passed 172 API tests against SQL Server 2022 and 19
architecture tests. The Python sync passed 123 tests.

The MCP boundary test demonstrates the initial weekly save and readback
portion of build-order step 6. It verifies authored allocation and prose,
explicit recovery and omissions, sparse weeks, rejection without partial
writes, shortened weeks, Mesocycle containment, freshness, UserId isolation
and persistence across host recreation. The live weekly coaching and revision
demonstration belongs to ticket 13.
