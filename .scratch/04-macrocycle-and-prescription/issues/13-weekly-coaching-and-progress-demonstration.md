# 13: Demonstrate weekly coaching and progress review

**What to build:** The athlete can use the completed tools in real ChatGPT
conversations to prescribe a week, adapt it under Constraints, agree a change of
direction after disruption, and review progress using preserved intent and
recorded evidence.

**Blocked by:** [02: Show strength progression per Exercise](02-strength-progression-per-exercise.md);
[06: Deliver the reusable Macrocycle creation Skill](06-macrocycle-creation-skill.md);
[08: Re-prescribe remaining work under Constraints](08-represcription-under-constraints.md);
[12: Assess allocation Adherence across mixed periods](12-allocation-and-historical-adherence.md).

**Status:** ready-for-agent

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md).

- [ ] Exercise the completed MCP tools in ChatGPT and record actual requests,
  saved results and readback evidence. Keep weekly coaching separate from the
  initial creation Skill; server tests or a scripted authored prescription alone
  do not satisfy this live demonstration.
- [ ] Asking for a week reads the Macrocycle, active Constraints, recent
  Activities and current form, then saves a client-authored WeekOutline and
  Microcycle without an extra approval step for ordinary prescription. The
  explanation connects the work to the Mesocycle's intent and prioritized Goals.
- [ ] A temporary limitation and only two available evenings produce revised
  remaining work, with a persisted expiry and no duplicates or changes to past
  work. Later coaching observes the Constraint until it expires.
- [ ] Significant disruption prompts a discussion of the remaining Mesocycles.
  The client proposes a structural revision and saves it only after agreement.
  An approved early replacement with existing weekly work leaves no old future
  prescriptions in current use and retains historical readback.
- [ ] Returning after a prolonged sync gap distinguishes missing records from
  a gap in training. The client asks about recent training and remaining
  direction before prescribing, and explains when completion is unknown despite
  an existing baseline.
- [ ] A monthly review distinguishes prescribed, outline-only and no-baseline
  periods, reports freshness, and demonstrates unchanged historical Adherence
  after a later structural revision.
- [ ] Progress discussions combine the Macrocycle's intended adaptations,
  recorded Cardio intensity distribution, per-Exercise strength progression and
  current-form trends. Demonstrate a comparison with an earlier period and a
  VO2max discussion without inventing evidence or turning load progression into
  a target or injury-risk estimate.
- [ ] A short request for today's work, including from the phone, distinguishes
  prescribed work, an agreed recovery day and a day without a prescription.
- [ ] Record which done-when criteria for build-order steps 5, 6 and 7 were
  actually demonstrated and how, using ticket 06's creation evidence as well.
  Any demonstration that still needs a human stays open with that limitation
  stated; no ticket is marked done before its work is committed.
- [ ] Demonstration records are tracked and visible in the solution. The
  workflow adds no Garmin write, step-level Workout generation, server model
  call, new test seam or additional MCP tool.

## Comments

Recreate the isolated Coach Demo Azure environment before running this live
demonstration. Deploy the completed weekly coaching and Adherence tools and
seed synthetic training and current-form data before testing progress review.
See the [ticket 06 recreation runbook and routing checks](06-macrocycle-creation-skill.md#recreate-coach-demo-for-ticket-13).
Ticket 06's committed creation evidence remains available in that ticket.
