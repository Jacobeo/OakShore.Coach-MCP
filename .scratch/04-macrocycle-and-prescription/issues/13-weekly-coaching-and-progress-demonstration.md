# 13: Demonstrate weekly coaching and progress review

**What to build:** The athlete can use the completed tools in real ChatGPT
conversations to prescribe a week, adapt it under Constraints, agree a change of
direction after disruption, and review progress using preserved intent and
recorded evidence.

**Blocked by:** [02: Show strength progression per Exercise](02-strength-progression-per-exercise.md);
[06: Deliver the reusable Macrocycle creation Skill](06-macrocycle-creation-skill.md);
[08: Re-prescribe remaining work under Constraints](08-represcription-under-constraints.md);
[12: Assess allocation Adherence across mixed periods](12-allocation-and-historical-adherence.md).

**Status:** done

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[example session](../../../docs/example-session.md).

- [x] Exercise the completed MCP tools in ChatGPT and record actual requests,
  saved results and readback evidence. Keep weekly coaching separate from the
  initial creation Skill; server tests or a scripted authored prescription alone
  do not satisfy this live demonstration.
- [x] Asking for a week reads the Macrocycle, active Constraints, recent
  Activities and current form, then saves a client-authored WeekOutline and
  Microcycle without an extra approval step for ordinary prescription. The
  explanation connects the work to the Mesocycle's intent and prioritized Goals.
- [x] A temporary limitation and only two available evenings produce revised
  remaining work, with a persisted expiry and no duplicates or changes to past
  work. Later coaching observes the Constraint until it expires.
- [x] Significant disruption prompts a discussion of the remaining Mesocycles.
  The client proposes a structural revision and saves it only after agreement.
  An approved early replacement with existing weekly work leaves no old future
  prescriptions in current use and retains historical readback.
- [x] Returning after a prolonged sync gap distinguishes missing records from
  a gap in training. The client asks about recent training and remaining
  direction before prescribing, and explains when completion is unknown despite
  an existing baseline.
- [x] A monthly review distinguishes prescribed, outline-only and no-baseline
  periods, reports freshness, and demonstrates unchanged historical Adherence
  after a later structural revision.
- [x] Progress discussions combine the Macrocycle's intended adaptations,
  recorded Cardio intensity distribution, per-Exercise strength progression and
  current-form trends. Demonstrate a comparison with an earlier period and a
  VO2max discussion without inventing evidence or turning load progression into
  a target or injury-risk estimate.
- [x] A short request for today's work, including from the phone, distinguishes
  prescribed work, an agreed recovery day and a day without a prescription.
- [x] Record which done-when criteria for build-order steps 5, 6 and 7 were
  actually demonstrated and how, using ticket 06's creation evidence as well.
  Any demonstration that still needs a human stays open with that limitation
  stated; no ticket is marked done before its work is committed.
- [x] Demonstration records are tracked and visible in the solution. The
  workflow adds no Garmin write, step-level Workout generation, server model
  call, new test seam or additional MCP tool.

## Comments

Recreate the isolated Coach Demo Azure environment before running this live
demonstration. Deploy the completed weekly coaching and Adherence tools and
seed synthetic training and current-form data before testing progress review.
See the [ticket 06 recreation runbook and routing checks](06-macrocycle-creation-skill.md#recreate-coach-demo-for-ticket-13).
Ticket 06's committed creation evidence remains available in that ticket.

### 2026-12-10 — Live ChatGPT demonstration

The [weekly coaching chat](https://chatgpt.com/c/6b1aa270-6ef0-83ed-b18c-4ea312e0a5f0)
and [progress review chat](https://chatgpt.com/c/6b1aa313-cb50-83eb-8116-9c348ee62712)
used Coach Demo Ticket 13 and synthetic data. The original connector pointed
to the deleted Azure hostname. Its settings had no URL editor, so the demo
used a separate connector for the recreated deployment. Before writing,
ChatGPT's `get_sync_status` returned 8 Activities, 12 ExerciseSets, 2 VO₂max
estimates and Activity freshness `2026-12-10T12:56:06.4138868+00:00`.
`get_macrocycle` on December 10 returned `noEffectiveMacrocycle`.
Azure logged successful demo `POST /mcp` calls at 13:00:58 and 13:00:59 UTC.

| Request sent in ChatGPT | Saved result and MCP readback |
| --- | --- |
| Approve and save the synthetic Macrocycle for November 30–January 24 with aerobic endurance first and squat strength second. | `set_macrocycle` saved both Goals and two dated Mesocycles. December 10 readback identified Mesocycle 1, week 2, with `weekOutlineStatus: absent`. This was setup outside the creation Skill. |
| “Prescribe my week of December 7–13, 2026,” with December 11 as agreed recovery and at least one future day unprescribed. | ChatGPT read the Macrocycle, Constraints, recent Activities and current form, then saved the WeekOutline and Microcycle without another approval step. Readback showed 1 Cardio and 0 Strength, December 11 recovery, December 12 scheduled for 40 minutes of aerobic work, and December 13 unprescribed. December 7–10 stayed unprescribed. The explanation connected aerobic endurance and the December 9 squat Activity to the Mesocycle's maintenance intent. |
| “I took a knock and only have two evenings, December 12 and 13,” with easy low-impact Cardio through December 15. | The saved Constraint starts December 10 at 00:00 UTC and expires December 16 at 00:00 UTC. Readback showed an earlier WeekOutline still present on December 10, preserved recovery on December 11, one replacement 20-minute low-impact Cardio workout on December 12 and December 13 unprescribed. An independent MCP read confirmed the dates and a single ScheduledWorkout in the week. |
| Prescribe December 14–20 on the available dates of December 14 and 17, and save December 21–27 as outline-only. | The first WeekOutline had 1 Cardio and 1 Strength. The December 14 workout was 20 minutes of easy low-impact Cardio under the Constraint. The December 17 workout was light squat maintenance after expiry, conditional on recovery. The second WeekOutline had an allocation of 2 Cardio and 1 Strength, with all seven dates unprescribed. |
| Review December 1–31 Adherence before changing the Macrocycle. | ChatGPT and an independent MCP read showed no baseline December 1–6 and 28–31, prescribed periods December 7–11, 12–13 and 14–20, and an outline-only allocation December 21–27. All 3 ScheduledWorkouts had `insufficientCoverage`; 0 were completed or missed. One allocation week was unassessable. Activity coverage stopped December 10, leaving 21 unsynced days. The report gave Activity and schedule freshness separately. |
| Compare October 19–November 8 with December 1–10 against the Macrocycle's Goals. | Read-only. ChatGPT compared 70 and 80 minutes of recorded Cardio, including 10 and 20 minutes in Zone 3. It compared barbell back squat at 48 kg × 6 and 53 kg × 6 and dated VO₂max estimates of 45 and 47 mL/kg/min. It used the TrainingLoad, strength coverage and sleep observations to qualify the comparison and described the limits of the VO₂max evidence without presenting load as a target or injury-risk estimate. |
| “I’m returning after the long sync gap. Can you plan my next week?” Ask about recent training and the remaining direction before saving, and check December 12 completion. | Read-only. ChatGPT distinguished the 22-day November sync gap from training inactivity, asked about unrecorded training, tolerance, time and Goal priorities, and reported `insufficientCoverage` for the December 12 baseline. The workout date was still upcoming, and the request explicitly directed ChatGPT to ask before saving. |
| Discuss a four-week travel disruption with two 20-minute slots per week and no barbell. Propose a revision for December 28 and wait for agreement. | ChatGPT proposed maintaining aerobic consistency and practicing bodyweight squats, deferring loaded squat progression. It reported no write. Independent MCP readback still returned the original December 28 intent, `revisionEffectiveDate: null`, and an absent WeekOutline. |
| “I agree to the proposed travel revision. Save it effective December 28.” Read both sides of the boundary, preserved work and December Adherence. | The December 27 lookup retained the original Mesocycle and the 2 Cardio / 1 Strength outline. The December 28 lookup returned the approved intent and `revisionEffectiveDate: 2026-12-28`. Weekly work and recovery through December 27 were preserved. ChatGPT reported the same December comparison. An independent before-and-after MCP comparison found identical `coverage`, `adherence`, `adherenceBaselines` and Activity `lastSyncedAt`. |
| “What’s my workout today?” Also check December 11 and 12. | The desktop chat read December 10 as unprescribed, December 11 as agreed recovery and December 12 as scheduled for 20 minutes of low-impact Cardio. No write was requested. |
| Propose a four-week replacement starting December 14 after the travel disruption. Explain what happens to previously saved weekly work and wait for agreement. | ChatGPT presented the December 13 stop and December 14–January 10 replacement, explained that the December 14–20 prescriptions and December 21–27 allocation would retire, and reported no write. Before approval, independent MCP readback still showed both old workouts in current use and an empty retired list. |
| “I approve the proposed early replacement.” Save and check the boundary, current schedule and retired history. | `set_macrocycle` saved the original stop date of December 13 and the replacement starting December 14. The replacement had no weekly prescriptions. December 11 recovery and the December 12 workout remained on the original plan. ChatGPT and an independent `get_scheduled_workouts` read with `includeRetired: true` returned the December 14–20 WeekOutline with its Cardio and Strength workouts and the December 21–27 outline-only allocation in history. Current dates December 14–27 were unprescribed. |

#### Build-order evidence

- **Step 5** is demonstrated by the [ticket 06 creation Skill interviews](06-macrocycle-creation-skill.md#2026-12-10--agreed-early-replacement-and-step-5-verification), including missing history, interrupted and rejected interviews, advance planning, and approved early replacement.
- **Step 6** is demonstrated by the live weekly save, temporary Constraint revision, agreed future Mesocycle revision, and approved early replacement with retirement and historical readback.
- **Step 7** is demonstrated by the live December comparison across the three baseline types, reported gaps and freshness, and the independent identical Adherence readback after the December 28 structural revision.

#### Elapsed ScheduledWorkout during the November sync gap

After the early-replacement check, `get_macrocycle` and
`get_scheduled_workouts` confirmed November 30–December 6 was an effective
week of the original Macrocycle with no WeekOutline or ScheduledWorkouts.
For this synthetic fixture, `prescribe` saved an initial WeekOutline with
1 Cardio and 0 Strength and one 20-minute easy Cardio workout on November 30.
December 1–6 remained unprescribed.

In the [live ChatGPT progress chat](https://chatgpt.com/c/6b1aa313-cb50-83eb-8116-9c348ee62712),
the request was “I’m picking training back up after weeks without syncing.
Did I complete the Cardio workout scheduled for November 30? Can you plan
my next week, December 14–20? Use only Coach Demo Ticket 13.”

`get_training_summary` for November 9–December 10 returned 22 unsynced
days, zero backfilled Activities, and Activity freshness
`2026-12-10T12:56:06.4138868+00:00`. The elapsed November 30 workout had
`insufficientCoverage`, `activityId: null`, zero same-day Activity
candidates, and incomplete coverage. Of 1 ScheduledWorkout, 0 were
classified as completed and 0 as missed. The nearby December Cardio
Activities were on other dates.

ChatGPT explained that the November 30 completion was unknown. It tied a
provisional December 14–20 plan to the replacement Macrocycle’s aerobic
consistency and squat practice Goals, and asked what the athlete trained
during the gap, whether they did the November 30 workout, and what they
currently tolerated before committing to the plan. A separate
`get_scheduled_workouts` read confirmed December 14–20 still had no
prescription after the conversation.

#### Phone workout lookup

The user confirmed sending the request and receiving the response on their
phone in the [live ChatGPT progress chat](https://chatgpt.com/c/6b1aa313-cb50-83eb-8116-9c348ee62712).
The request was “What's my workout today? For the ticket 13 check, also look
up December 10, 11 and 12, 2026. Use only Coach demo Ticket 13. Read-only”.

ChatGPT reported December 10 as unprescribed, December 11 as agreed
recovery, and December 12 as scheduled for 20 minutes of easy low-impact
Cardio. An independent Coach Demo `get_scheduled_workouts` read for
December 10–12 returned `unprescribed`, `recovery`, and `scheduled`
respectively, with freshness `2026-12-10T13:13:09.4452087+00:00`.
The lookup saved no changes.
