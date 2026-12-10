# 06: Deliver the reusable Macrocycle creation Skill

**What to build:** The athlete can run the same ChatGPT Skill for every new
Macrocycle, complete an interview that establishes direction and a realistic
starting point, approve the full suggestion, and receive readback of the saved
Macrocycle and Mesocycle outlines.

**Blocked by:** [01: Summarize recorded training](01-recorded-training-summary.md);
[03: Expose current form with interpretation](03-current-form-with-interpretation.md);
[05: Create later and replacement Macrocycles](05-later-and-replacement-macrocycles.md).

**Status:** done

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
- [x] Real ChatGPT demonstrations cover an existing profile, an empty profile,
  missing or stale recent history, an interrupted interview, and a rejected
  suggestion. Tool readback verifies that unapproved interviews changed nothing
  and approved results match the complete suggestion.
- [x] Demonstrate advance planning and an agreed early replacement before
  weekly work exists. Ticket 10 and the final coaching demonstration cover
  replacement with existing prescriptions.
- [x] Record the actual evidence for build-order step 5's done-when criterion,
  including Mesocycle orientation and absent upfront weekly work. Do not mark
  the ticket done on the strength of written instructions or server tests alone.
- [x] All new tracked Skill instructions and demonstration records appear in
  the solution; server validation and deterministic behavior remain intact.

## Comments

The [Skill](../../../docs/skills/create-macrocycle/SKILL.md) and
[ChatGPT setup](../../../README.md#create-a-macrocycle) are in the repository.
Live verification and build-order step 5 evidence are recorded below.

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

### 2026-12-09 — Empty profile and missing history

The [ChatGPT Skill interview](https://chatgpt.com/c/6b19bbd6-dd50-83eb-aee7-f18ccb1f88dc)
used Coach Demo with a disposable athlete. The AthleteProfile was absent, all
eight sync collections were empty, and the 28-day summary had no coverage. The
Skill attributed the starting point to the synthetic athlete’s account and
presented a complete proposal for approval.

Independent MCP reads before approval still returned an empty AthleteProfile
and no effective Macrocycle on the proposed start or deadline. After approval,
readback matched the ordered Goals, 14 December 2026–7 February 2027 dates,
the two Mesocycle outlines, AthleteProfile fields and one active travel
Constraint. Lookups on 14 December and 11 January each located week 1 of
the corresponding Mesocycle with `elapsedDays` 0 and
`weekOutlineStatus` equal to `absent`. The demo API exposes no weekly
prescription tool. The second approval message triggered only a readback,
and the profile still contained one Constraint.

### 2026-12-10 — Interrupted and rejected interviews

The [interrupted interview](https://chatgpt.com/c/6b1a5430-ce18-83eb-84a8-432a618e3471)
read the existing AthleteProfile, Macrocycle and travel Constraint, then asked
for the missing Goals, deadline, training history and timing confirmation.
The interview ended at those questions without approval.

The [rejected proposal](https://chatgpt.com/c/6b1a5441-49cc-83ea-af41-8645ff8266d6)
reached the approval step with a proposed 8 February–7 March 2027 Macrocycle
and a change from three 45-minute sessions to two 35-minute sessions. The
synthetic athlete explicitly rejected the complete proposal.

Independent MCP readback after these scenarios returned the original
AthleteProfile and Macrocycle freshness timestamps, three 45-minute sessions,
the same active travel Constraint and the original effective end of 7 February.
Lookups on 8 February and 7 March reported `noEffectiveMacrocycle`.

### 2026-12-10 — Advance planning

The [advance-planning interview](https://chatgpt.com/c/6b1a5484-1c5c-83eb-a7b5-09c1548bd68a)
confirmed the existing profile and Constraints and proposed a separate
Macrocycle for 8 February–7 March 2027, with one Goal and one dated Mesocycle.
After the synthetic athlete approved the exact proposal, the Skill saved the
new Macrocycle and read it back.

Independent MCP readback matched the approved Goal, deadline and all three
Mesocycle intent fields. The 8 February lookup returned Mesocycle week 1,
`elapsedDays` 0, and an absent WeekOutline. Before-and-after responses were
identical for the AthleteProfile, active Constraint and existing Macrocycle,
which retained its 7 February effective end.

### 2026-12-10 — Agreed early replacement and step 5 verification

The [replacement interview](https://chatgpt.com/c/6b1a54e4-1bc8-83ed-bbf6-6904797e9cc4)
proposed stopping the original Macrocycle on 17 January 2027, inclusive,
and starting the replacement on 18 January with one approved Goal and one
Mesocycle through 7 February. The synthetic athlete explicitly approved that
proposal before it was saved.

Independent MCP readback matched the approved Goal, deadline and all three
Mesocycle intent fields. The original Macrocycle's Goals, planned dates,
deadline and both Mesocycle outlines matched its pre-replacement snapshot.
Its effective end and stop date were 17 January. The profile, active
Constraint and separate February Macrocycle matched their pre-replacement
responses.

| Date | Effective Macrocycle | Mesocycle week | Elapsed days | WeekOutline |
| --- | --- | --- | --- | --- |
| 17 January 2027 | Original, last effective day | 1 of the second Mesocycle | 6 | Absent |
| 18 January 2027 | Replacement, first day | 1 | 0 | Absent |
| 7 February 2027 | Replacement, last day | 3 | 20 | Absent |
| 8 February 2027 | Advance plan, first day | 1 | 0 | Absent |

The approved writes were initial creation with `set_macrocycle` and
`update_athlete_profile`, followed by one `set_macrocycle` for advance planning
and one `set_macrocycle` for early replacement. The Coach Demo tool surface
contained no weekly prescription tool, and the date lookups confirmed absent
WeekOutlines. These live interviews and MCP readbacks demonstrate the
[build-order step 5 done-when criterion](../../../docs/build-order.md#step-5--macrocycle-creation-through-a-skill).
