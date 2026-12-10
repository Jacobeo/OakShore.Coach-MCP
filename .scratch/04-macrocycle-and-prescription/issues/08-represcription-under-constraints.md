# 08: Re-prescribe remaining work under Constraints

**What to build:** The athlete can report a temporary limitation or reduced
availability and receive a revised remainder of the week, with substitutions
that retain the Mesocycle's intent and a Constraint that continues to apply until
it expires.

**Blocked by:** [07: Prescribe and read a Microcycle](07-weekly-prescription-and-readback.md).

**Status:** done

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md).

- [x] The coaching workflow uses the existing AthleteProfile tools to persist
  an agreed temporary Constraint with its validity period, preserving unrelated
  profile facts and other Constraints. It does not apply the limitation only to
  one prescription call.
- [x] The client authors revised allocation, substitution and recovery intent
  and remaining ScheduledWorkouts using active Constraints and Mesocycle intent.
  The server validates and stores the submitted result without reasoning about
  the limitation or calling a model.
- [x] Prescribing over an existing period replaces its remaining work rather
  than appending duplicates. Readback returns one current result for the
  remaining days, with past prescriptions and the intent that applied to those
  days preserved.
- [x] Updating the remaining WeekOutline allocation or prose does not overwrite
  the historical intent for earlier days. Rejected revisions leave the current
  prescription unchanged and do not create partially replaced work.
- [x] Round-trip a reduced week and a substituted week, including the case
  where only two remaining evenings are available. Confirm that the client's
  authored result and intent are retained rather than silently regenerated.
- [x] Subsequent coaching reads still see the Constraint during its validity
  period and stop applying it at expiry. Controlled-time boundary tests cover
  active, future and expired Constraints without deleting their history.
- [x] Existing MCP boundary tests seed Activities through ingest, create all
  planning and Constraints through their tools, and verify remaining-work
  replacement, repeated submission without duplicate work, unchanged past
  readback, rollback and expiry against real SQL Server.
- [x] Freshness, structuredContent only, UserId isolation and the dependency
  rules remain enforced. Every added tracked file appears in the solution.
  No recorded Activity or Garmin data is written.

## Comments

### 2026-12-10 — Verified

The .NET solution passed 173 API tests against SQL Server and 19 architecture
tests. The Python sync passed 123 tests.

The MCP boundary test demonstrates the re-prescription portion of build-order
step 6. It reads back both a reduced week and a two-evening substitution,
checks unchanged earlier intent and work, and verifies that replay and a
rejected revision leave one current prescription. The saved Constraint remains
active into the following week and expires at its agreed boundary. The live
weekly coaching demonstration belongs to ticket 13.
