# 05: Create later and replacement Macrocycles

**What to build:** The athlete can keep the current Macrocycle while creating a
later one, or agree to stop it early and start a replacement. Readback makes the
effective direction clear for any date while retaining the original intent.

**Blocked by:** [04: Save and read an initial Macrocycle](04-initial-macrocycle.md).

**Status:** done

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md).

- [x] The existing Macrocycle tools support both a later Macrocycle and an
  explicitly chosen early replacement, with the stop and start dates supplied
  by the client after agreement. No additional lifecycle tool is added.
- [x] Creating a later Macrocycle leaves the current one unchanged. Effective
  periods allow at most one Macrocycle to govern a date; dates outside them
  are reported explicitly rather than assigned a direction.
- [x] An early stop retains the old Macrocycle's original planned dates, shared
  Goal deadline, ordered Goal snapshot and Mesocycle intent alongside its stop
  date. Readback distinguishes planned dates from its effective period.
- [x] Stopping the old Macrocycle and saving the replacement take effect
  together. Rejected replacements leave the old Macrocycle unchanged and create
  no partial replacement.
- [x] Readback resolves dates before the stop and from the replacement's start,
  including a stop within a calendar week and shortened effective boundary
  weeks. The new Macrocycle starts with Mesocycle outlines and no weekly detail.
- [x] MCP boundary tests verify advance planning, replacement, conflicting
  periods, invalid replacement rollback, retained original intent, date
  boundaries, freshness, structuredContent only and UserId isolation.
- [x] The implementation preserves domain dependency rules and adds every new
  tracked file to the solution. Retirement of already prescribed weekly work
  is delivered and verified by ticket 10, after that work exists.

## Comments

### 2026-12-09 — Verified

The .NET solution passed 171 API tests against SQL Server 2022 and 19
architecture tests. The Python sync passed 123 tests.

The MCP boundary tests demonstrate the server-side advance planning and agreed
replacement portion of build-order step 5. They verify the inclusive stop,
effective date gaps and shortened weeks, preserved intent, rejection of
conflicts and stale approvals, structuredContent, freshness and UserId isolation.
The ChatGPT Skill interview demonstration belongs to ticket 06.
