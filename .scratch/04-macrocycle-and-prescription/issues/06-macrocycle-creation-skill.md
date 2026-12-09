# 06: Deliver the reusable Macrocycle creation Skill

**What to build:** The athlete can run the same ChatGPT Skill for every new
Macrocycle, complete an interview that establishes direction and a realistic
starting point, approve the full suggestion, and receive readback of the saved
Macrocycle and Mesocycle outlines.

**Blocked by:** [01: Summarize recorded training](01-recorded-training-summary.md);
[03: Expose current form with interpretation](03-current-form-with-interpretation.md);
[05: Create later and replacement Macrocycles](05-later-and-replacement-macrocycles.md).

**Status:** ready-for-agent

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md).

- [x] Maintained reusable Skill instructions are delivered in the repository and
  solution, with enough usage information to exercise the workflow in ChatGPT
  against the MCP tools. The Skill handles initial creation of each Macrocycle.
- [x] The interview reads the AthleteProfile, active Constraints, existing
  Macrocycles and sync status, plus available training summaries and current
  form. It presents stored Goals and their order, training availability,
  equipment and lasting limitations for confirmation or change.
- [x] Direction is established before Mesocycles are designed: prioritized
  Goals, start date and one shared deadline are agreed. Missing or stale synced
  history prompts an interview about fitness and recent training, distinguishing
  the athlete's account from synced evidence.
- [x] When a Macrocycle already exists, the Skill establishes whether the
  athlete wants advance planning or an early replacement, and agrees the dates
  and effects before requesting approval.
- [x] Every proposed write stays in the conversation until the interview is
  complete. The final suggestion recaps Macrocycle and Mesocycle intent, all
  AthleteProfile and Constraint changes, and effects on an existing Macrocycle.
  Approval covers that complete suggestion; no stored interview draft exists.
- [x] Only after approval does the client save the agreed changes and confirm
  them from tool responses. Initial creation creates no WeekOutlines or
  ScheduledWorkouts. Weekly prescription and structural revision remain
  separate coaching conversations.
- [ ] Real ChatGPT demonstrations cover an existing profile, an empty profile,
  missing or stale recent history, an interrupted interview, and a rejected
  suggestion. Tool readback verifies that unapproved interviews changed nothing
  and approved results match the complete suggestion.
- [ ] Demonstrate advance planning and an agreed early replacement before
  weekly work exists. Ticket 10 and the final coaching demonstration cover
  replacement with existing prescriptions.
- [ ] Record the actual evidence for build-order step 5's done-when criterion,
  including Mesocycle orientation and absent upfront weekly work. Do not mark
  the ticket done on the strength of written instructions or server tests alone.
- [ ] All new tracked Skill instructions and demonstration records appear in
  the solution; server validation and deterministic behavior remain intact.

## Comments

The [Skill](../../../docs/skills/create-macrocycle/SKILL.md) and
[ChatGPT setup](../../../README.md#create-a-macrocycle) are in the repository.
The checked workflow items describe the Skill instructions. Live verification
and build-order step 5 evidence are pending.

On 2026-12-09 the Skill passed frontmatter validation and the archive contained
`create-macrocycle/SKILL.md`. The .NET solution passed 171 API tests against
SQL Server and 19 architecture tests, and the Python suite passed 123 tests.

For each real ChatGPT demonstration, record the date, scenario, approval
outcome, and relevant tool readback. Use test athlete accounts and omit personal
training data from the record.

| Scenario | Readback to record |
| --- | --- |
| Existing profile, approved advance planning | Before-and-after profile and active Constraints, existing Macrocycle retaining its effective end, and saved Macrocycle with ordered Goals and dated Mesocycle intent |
| Empty profile, missing or stale recent history, approved creation | Empty starting profile, freshness or coverage gap and interview-based starting point, saved profile and Macrocycle, and date lookup giving Mesocycle orientation and absent WeekOutline |
| Interrupted interview | Same profile, Constraints and date lookups before and after the interruption |
| Rejected suggestion | Same profile, Constraints and date lookups before and after rejection |
| Approved early replacement before weekly work | Old Macrocycle retaining original intent and showing its inclusive stop, replacement readback from its start, Mesocycle orientation, and absent WeekOutline |

For each approved creation, record the chat's write calls to establish that no
weekly prescription ran. At this step Coach has no ScheduledWorkout read tool.
