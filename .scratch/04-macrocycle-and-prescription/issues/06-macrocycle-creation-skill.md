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

- [ ] Maintained reusable Skill instructions are delivered in the repository and
  solution, with enough usage information to exercise the workflow in ChatGPT
  against the MCP tools. The Skill handles initial creation of each Macrocycle.
- [ ] The interview reads the AthleteProfile, active Constraints, existing
  Macrocycles and sync status, plus available training summaries and current
  form. It presents stored Goals and their order, training availability,
  equipment and lasting limitations for confirmation or change.
- [ ] Direction is established before Mesocycles are designed: prioritized
  Goals, start date and one shared deadline are agreed. Missing or stale synced
  history prompts an interview about fitness and recent training, distinguishing
  the athlete's account from synced evidence.
- [ ] When a Macrocycle already exists, the Skill establishes whether the
  athlete wants advance planning or an early replacement, and agrees the dates
  and effects before requesting approval.
- [ ] Every proposed write stays in the conversation until the interview is
  complete. The final suggestion recaps Macrocycle and Mesocycle intent, all
  AthleteProfile and Constraint changes, and effects on an existing Macrocycle.
  Approval covers that complete suggestion; no stored interview draft exists.
- [ ] Only after approval does the client save the agreed changes and confirm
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
