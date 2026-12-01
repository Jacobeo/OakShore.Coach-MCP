# 05: Create later and replacement Macrocycles

**What to build:** The athlete can keep the current Macrocycle while creating a
later one, or agree to stop it early and start a replacement. Readback makes the
effective direction clear for any date while retaining the original intent.

**Blocked by:** [04: Save and read an initial Macrocycle](04-initial-macrocycle.md).

**Status:** ready-for-agent

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md).

- [ ] The existing Macrocycle tools support both a later Macrocycle and an
  explicitly chosen early replacement, with the stop and start dates supplied
  by the client after agreement. No additional lifecycle tool is added.
- [ ] Creating a later Macrocycle leaves the current one unchanged. Effective
  periods allow at most one Macrocycle to govern a date; dates outside them
  are reported explicitly rather than assigned a direction.
- [ ] An early stop retains the old Macrocycle's original planned dates, shared
  Goal deadline, ordered Goal snapshot and Mesocycle intent alongside its stop
  date. Readback distinguishes planned dates from its effective period.
- [ ] Stopping the old Macrocycle and saving the replacement take effect
  together. Rejected replacements leave the old Macrocycle unchanged and create
  no partial replacement.
- [ ] Readback resolves dates before the stop and from the replacement's start,
  including a stop within a calendar week and shortened effective boundary
  weeks. The new Macrocycle starts with Mesocycle outlines and no weekly detail.
- [ ] MCP boundary tests verify advance planning, replacement, conflicting
  periods, invalid replacement rollback, retained original intent, date
  boundaries, freshness, structuredContent only and UserId isolation.
- [ ] The implementation preserves domain dependency rules and adds every new
  tracked file to the solution. Retirement of already prescribed weekly work
  is delivered and verified by ticket 10, after that work exists.
