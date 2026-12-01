# Spec 04 — Macrocycle and prescription

## Problem Statement

This is the use case that caused the project to exist, and nothing before it
delivers the actual value.

The athlete wants to create a Macrocycle through an interview in ChatGPT. The
conversation must establish prioritized Goals, a planning horizon and a realistic
starting point, then outline Mesocycles that serve those Goals. A seven-a-side
football season starting in April is one example of a shared deadline; the
athlete's Goals determine the actual horizon.

That initial structure must leave room for what happens during training.
Constraints, reduced availability and prolonged gaps can change what is
realistic. Weekly detail needs to reflect recent Activities and current form,
and the remaining Mesocycles may need an agreed revision.

Garmin holds training history but has no concept of this long-range structure.
The question the athlete actually asks requires both: *given what I have done
recently, my Macrocycle and my current form, what should I do over the next week?*

Secondary questions follow the same shape: am I on track for my Goals, and where
should I change something to improve my VO2max?

Without this spec, the system is a well-built archive of training data. With it,
it is a coach.

## Solution

Deliver a reusable ChatGPT Skill for initial Macrocycle creation and the MCP
tools that support it. The Skill reads the AthleteProfile, existing Macrocycles
and available training data, then interviews the athlete before proposing a
Macrocycle and dated Mesocycle outlines. When recent data is missing or stale,
the interview establishes the athlete's fitness and recent training. The Skill
saves nothing until the interview is complete and the athlete approves the full
suggestion, including any AthleteProfile changes.

Initial creation records Goals, dates, Mesocycle adaptations and broad
progression and recovery intent. Weekly coaching creates the WeekOutline and
prescribes its Microcycle together, using recent Activities, current form and
Constraints. The creation Skill ends with the initial structure; weekly
prescription and revision are separate coaching conversations.

Adherence compares Activities against ScheduledWorkouts where they exist, and
against an agreed WeekOutline's allocation where they do not. A period with
neither has no Adherence baseline. Its Activities can still inform a discussion
of progress towards the Mesocycle's adaptation and the Macrocycle's Goals.

## User Stories

1. As the athlete, I want a ChatGPT Skill to interview me and create a Macrocycle, so that I can establish the structure through conversation.
2. As the athlete, I want the interview to confirm my AthleteProfile, prioritized Goals and planning dates, so that the structure serves what I actually want and can do.
3. As the athlete, I want a copy of my Macrocycle back in readable form whenever I ask, so that I am never locked into the tool.
4. As the athlete, I want each Mesocycle's adaptation and each week's progression or recovery focus preserved in the words they were written in, so that intent is not flattened into numbers.
5. As the athlete, I want to be told which Mesocycle today falls in, so that I know where I am in the Macrocycle.
6. As the athlete, I want to be told how far into the current Mesocycle I am, so that I can judge whether to push or consolidate.
7. As the athlete, I want to ask what I should do this week and get specific sessions, so that I do not have to interpret the Macrocycle myself.
8. As the athlete, I want prescriptions to respect the current WeekOutline's allocation and recovery intent, so that the week serves the Macrocycle rather than my mood.
9. As the athlete, I want prescriptions to take my recent training load into account, so that a hard block is not stacked on top of fatigue.
10. As the athlete, I want prescriptions to account for how I have slept, so that a bad week is not treated as a normal one.
11. As the athlete, I want prescribed sessions written straight into the store when I ask for a week, so that there is no extra confirmation step.
12. As the athlete, I want to change my mind afterwards and have the week rewritten, so that a prescription is a starting point rather than a commitment.
13. As the athlete, I want to say I have picked up an injury and get a revised week, so that I keep training around the problem rather than stopping.
14. As the athlete, I want a revised week to preserve the Mesocycle's intent by substituting sessions, so that a knock costs me a modality rather than the block.
15. As the athlete, I want to say I only have two evenings this week and get a shorter week that still prioritises correctly, so that reduced availability does not mean an abandoned plan.
16. As the athlete, I want a temporary Constraint to keep applying to next week's prescription until it expires, so that I do not have to repeat myself.
17. As the athlete, I want to ask what I am doing today and get a short answer, so that it is usable on a phone in the morning.
18. As the athlete, I want to ask what I am doing this week and see the prescribed sessions, so that I can plan around them.
19. As the athlete, I want to know how much of the last month I actually completed, so that I can see drift before it becomes a pattern.
20. As the athlete, I want to know whether I am on track for my prioritized Goals, so that I can correct early rather than discover the gap in April.
21. As the athlete, I want Adherence measured against specific prescribed sessions where they exist, so that the assessment is precise rather than a count.
22. As the athlete, I want Adherence measured against an agreed WeekOutline's allocation where no ScheduledWorkouts exist, so that the available weekly intent still provides a baseline.
23. As the athlete, I want to see how my training splits across intensity, so that I can tell whether I am training the middle at both ends.
24. As the athlete, I want to know where to change something to improve my VO2max, so that I get a specific action rather than general advice.
25. As the athlete, I want my strength progression over months, so that I can see whether loads are actually increasing.
26. As the athlete, I want to compare a period against an earlier one, so that I can tell whether this winter is better than the last.
27. As the athlete, I want the coach to say when its data is stale, so that I can discount its confidence accordingly.
28. As the athlete, I want the coach to say when it lacks the data to answer, so that I am not given a confident guess.
29. As a developer, I want the tool count kept small, so that model tool selection does not degrade.
30. As a developer, I want the server never to call a language model, so that it stays deterministic, testable and free to run.
31. As the athlete, I want broad progression and recovery intent in each Mesocycle, with the specific weekly pattern agreed during weekly coaching, so that recovery reflects what has actually happened.
32. As the athlete, I want several Goals ordered by priority, so that a weekly trade-off protects the higher-priority outcome.
33. As the athlete, I want my Goals to share the Macrocycle's end date, so that priorities point to one planning horizon rather than separate deadlines.
34. As the athlete, I want the creation Skill to save nothing until the interview is complete and I approve the full suggestion, so that unfinished ideas do not change my AthleteProfile or cycles.
35. As the athlete, I want to discuss my fitness and recent training when synced history is missing or stale, so that I can still create a Macrocycle from an explicit starting point.
36. As the athlete, I want initial creation to outline the Macrocycle and Mesocycles only, so that WeekOutlines and Microcycles can be created as each week approaches.
37. As the athlete, I want to use the same Skill for each new Macrocycle, so that creation is a repeatable process.
38. As the athlete, I want to choose between creating a later Macrocycle and stopping an existing one to start a new one, so that both advance planning and a change of Goals are supported.
39. As the athlete, I want an approved replacement to retire the old Macrocycle's remaining WeekOutlines and ScheduledWorkouts from current use while retaining their details, so that weekly coaching follows the new direction and history remains readable.
40. As the athlete, I want coaching to raise a mismatch between recent training and the remaining Mesocycles and propose a revision, so that prolonged disruption can change the structure after we agree it.
41. As the athlete, I want past weekly intent and prescriptions preserved through later changes, so that historical Adherence keeps its meaning.
42. As the athlete, I want periods without agreed weekly intent reported without an Adherence score, so that an unplanned period is not presented as missed prescribed work.
43. As the athlete, I want a gap in synced data distinguished from a gap in training, so that leaving my PC off does not cause the coach to assume I stopped training.

## Implementation Decisions

**The three cycles have distinct jobs.** A Macrocycle captures the AthleteProfile
Goals in priority order as agreed when it is saved, plus its own date range and
ordered Mesocycles. Each Mesocycle has dates, an intended adaptation and broad
progression and recovery intent. Weekly coaching supplies a WeekOutline's
modality counts and specific progression or recovery focus, then its Microcycle's
ScheduledWorkouts and recovery days. A Microcycle needs no separate stored
object. Garmin's TrainingPlan remains its series of dated, step-level Workouts.

**The creation Skill is a deliverable.** Its maintained instructions belong in
the repository and solution, and its creation workflow must be demonstrated in
ChatGPT against the MCP tools. It handles initial creation of each Macrocycle.
Weekly prescription and revision of an existing Macrocycle are outside this
Skill's scope.

**The interview establishes direction before designing cycles.** Read the
AthleteProfile, active Constraints, existing Macrocycles and data freshness.
Present stored Goals, priority order, availability, equipment and lasting
limitations for confirmation or change. Agree the start date and shared Goal
deadline before proposing Mesocycles. Use training summaries and current form
where available; when they are missing or stale, ask about fitness and recent
training. Distinguish the athlete's account from synced evidence.

**Creation writes only after approval.** All proposed changes stay in the
conversation until the interview is complete. Recap the Macrocycle, Mesocycles,
AthleteProfile changes and any effect on an existing Macrocycle, then obtain
approval for that full suggestion. This applies to every write, including
AthleteProfile and Constraint changes. An interrupted or unapproved interview
leaves the store unchanged; there is no stored draft Macrocycle.

**A Macrocycle keeps its Goals.** Editing or reordering the AthleteProfile Goals
later does not silently retarget an existing Macrocycle. The athlete revises that
Macrocycle through conversation when priorities change, preserving the meaning
of older prescriptions and Adherence. Earlier Macrocycles and the intent that
applied to past work remain available as history.

**Goals share one deadline.** AthleteProfile stores the ordered Goals and one
shared target date. The Macrocycle captures both; its planned end date equals
that date. If it is stopped early, retain its original Goal deadline and planned
dates alongside when it stopped. Individual Goals have no target date. The
highest-priority Goal guides trade-offs when time, fatigue or a Constraint makes
every outcome impossible to serve equally.

**Dates provide orientation while future intent remains revisable.** Structure
Macrocycle and Mesocycle dates and order. Approximately three to six weeks is
guidance for a Mesocycle, not a length validation rule. Internal Mesocycle
boundaries follow Monday–Sunday calendar weeks; a Macrocycle's first or last
week can be shorter to fit its dates, including an agreed early stop. Adaptation
and broad progression and recovery intent stay as prose.

**Weekly detail is created weekly.** Saving the initial structure requires no
WeekOutlines or ScheduledWorkouts. When weekly coaching creates a WeekOutline,
its dates, order and modality counts are structured; its progression, recovery
and substitution intent stays as prose. WeekOutlines stay within their
Mesocycle and do not overlap; gaps are valid because a week may never have been
outlined. Reading a date in a Mesocycle with no WeekOutline must report that
absence explicitly while still locating the Mesocycle and elapsed time within
it. An unplanned day is distinct from an agreed recovery day.

**Creation supports both advance planning and a change of direction.** When a
Macrocycle exists, ask whether the athlete wants a later Macrocycle or wants to
stop the existing one and start a replacement on an agreed date. Include that
choice and its dates in the final suggestion. The effective periods must give
weekly coaching one Macrocycle to follow for any date. Retain the stopped
Macrocycle's original structure and Goal snapshot as history. From the new
Macrocycle's start date, the old remaining WeekOutlines and ScheduledWorkouts
cease to be current work; keep their details for history and leave past work
unchanged. If the stop falls within a week, retire only its remaining portion.
Saving the replacement and retiring the old future work take effect together.
Weekly coaching creates the new weekly detail afterwards.

**Significant disruption can change the remaining structure.** Coaching may
proactively explain why recent training, a Constraint or a prolonged gap makes
the remaining Mesocycles unrealistic and propose revised dates or adaptations.
Save structural changes only after agreement. Preserve the weekly intent and
prescriptions that applied to past Activities. Future Mesocycle outlines guide
the conversation while remaining open to explicit revision.

**The client reasons; the server validates and stores.** The client model
conducts the interview, designs cycles and authors weekly prescriptions,
including adaptations under Constraints. It submits the structured result
through the MCP tools. The server validates inputs and domain relationships,
persists the accepted result and computes deterministic summaries; it never
calls a language model. Tool contracts must accept the authored structure and
work, rather than expecting the server to invent a prescription from dates alone.

**Prescription writes directly.** A request to prescribe a week writes its
WeekOutline and Microcycle's ScheduledWorkouts into the store immediately.
That request authorizes ordinary weekly prescription. The creation Skill instead
requires a completed interview and explicit approval. Structural changes proposed
during weekly coaching still need agreement. Nothing has reached Garmin at this
stage.

**Re-prescription is a first-class operation.** Prescribing over a period that is
already prescribed replaces the remaining work rather than duplicating it.
Past weekly intent and prescriptions remain unchanged. Constraints supplied in
weekly coaching are persisted with an expiry rather than being applied only to
the call in hand, so that next week's prescription still knows about this
week's limitation.

**Adherence needs an agreed baseline.** Where ScheduledWorkouts exist,
Activities are matched against them. Where only an agreed WeekOutline exists,
Activities are counted by modality against its allocation. Where neither
exists, return the recorded training and state that no Adherence baseline
exists; do not score it as zero or infer weekly counts from Mesocycle prose.
Summaries spanning these cases distinguish the periods with a baseline from
those without one. Historical comparisons use the intent in force at the time;
retired future work does not provide a baseline after a Macrocycle stops.

**A sync gap is not evidence of no training.** Every response carries data
freshness. When the home PC has been off, explain the missing coverage and ask
about recent training before drawing conclusions. A baseline can exist while
the Activities needed to assess it are not yet synced; qualify that assessment
rather than treating missing records as confirmed missed work. After a prolonged
gap, discuss what the remaining Macrocycle can still serve before prescribing
the current week.

**Intensity Adherence is defined but deferred.** The initial Adherence measure is
completion. Its intensity dimension — whether the Activity that followed an easy
prescription was actually easy — compares a cardio Activity's time in
HeartRateZones against the prescribed intent: easy is zones 1–2, hard is 4–5,
and zone 3 is the middle worth flagging. It applies only where a
ScheduledWorkout stated an intent; a Freestyle or historical Activity shows its
distribution and is never judged, because inferring intent is the confident
guess user story 28 forbids. It is built once completion Adherence is live and
shows drift; the zone data captured in spec 03 serves it either way.

**Current form is shaped so the right reading is the only one expressible.** The
ordinary coaching client needs interpretation rules in tool descriptions and
payloads, independently of the creation Skill, so those rules live in the response
shape
([ADR 0009](../docs/adr/0009-trainingload-has-two-axes.md)): wherever a trusted
range exists, a field is a triple — status, value and the range — and a bare
number never travels alone. TrainingLoad returns both axes, and the systemic
axis — weekly load against Garmin's load tunnel — is worded as load progression,
never a target and never injury risk. Sleep is duration — last night and the
7-day average — read as an upper bound on a fragmented night; stage minutes, body
battery and stress are stored but returned by no tool. VO2max returns as a
four-to-six-week trend, expected to sit flat through strength-focused
Mesocycles. This athlete's watch records no HRV and produces no
TrainingReadiness, acute:chronic ratio or load-focus buckets
([ADR 0011](../docs/adr/0011-this-watch-records-no-hrv.md),
[ADR 0012](../docs/adr/0012-daily-form-is-one-training-status-call.md)), so none
of them returns; where the intensity distribution comes from instead is decided
when this spec is refined.

**Strength progression is per Exercise, never combined.** The training summary
carries each Exercise's EstimatedOneRepMax from the best working set, labelled
an estimate, with the recorded top set and the rep scheme beside it, so a scheme
change reads as a discontinuity rather than a strength change; an estimate from
a set above ten repetitions is marked lower-confidence. Volume stays inside one
Activity's StrengthDetail and is never summed across Activities into a load.

**Tool surface.** Reuse the AthleteProfile tools and `get_sync_status` from
spec 02. Add `get_macrocycle`, `set_macrocycle`, `get_training_summary`,
`get_current_form`, `get_scheduled_workouts` and `prescribe`. Macrocycle reads
must distinguish current, future and historical structures, including an early
stop and an absent WeekOutline. Macrocycle writes support agreed creation and
revision while preserving history; prescription accepts client-authored weekly
intent and work. Keep the surface small and annotate read tools read-only.

**Response sizing.** Summaries are aggregated server-side and returned as
structured content within the client's response budget. Returning raw Activity
rows for a model to aggregate would be slow, expensive in context, and arithmetically
unreliable.

## Testing Decisions

Good tests here describe coaching behaviour in the vocabulary of the domain. A
test named for prescribing a week under a Constraint is useful; a test named for a
repository method is not. Tests assert on tool responses, never on how the
prescription was persisted internally. Client coaching choices are exercised
through the Skill and coaching demonstrations, while server tests submit the
authored choices and verify validation, persistence and deterministic summaries.

**The .NET seam established in spec 02 is reused unchanged.** Activities,
ExerciseSets and wellness data are seeded through the ingest endpoint; Macrocycles,
Constraints and prescriptions are created through their own tools; assertions are
made on tool responses.

**Macrocycle behaviours covered.** Round-trip the ordered Goal snapshot, dated
Mesocycle outlines and prose with no WeekOutlines or prescriptions. Resolve the
current Mesocycle and distinguish a missing WeekOutline, including calendar-week
boundaries, shortened first and last weeks, future dates and dates outside an
effective Macrocycle. Reject a planned end date that disagrees with the shared
Goal date; verify later AthleteProfile edits leave the saved snapshot unchanged.
Create a future Macrocycle without changing the current one. Stop an existing
Macrocycle and save a replacement together, retaining original deadlines and
past intent, retiring its remaining weekly work and leaving the old state intact
if the replacement is rejected. Cover a stop within a prescribed week that
preserves the earlier days' baseline. Reject conflicting effective periods.

**Weekly behaviours covered.** Save and read client-authored WeekOutlines and
ScheduledWorkouts together, preserving allocation and recovery prose. Accept
gaps between WeekOutlines. Re-prescribe remaining work without duplicates or
changes to past prescriptions. Round-trip reduced and substituted prescriptions
under active Constraints and show when those Constraints expire. An agreed
revision of future Mesocycles preserves past weekly intent and Adherence.

**Summary behaviours covered.** Adherence against ScheduledWorkouts; allocation
Adherence where only a WeekOutline exists, including a lighter recovery week;
no baseline where neither exists; mixed ranges that separate these cases; a
stale sync with prescribed work and unknown completion; and aggregation across
Mesocycles and historical Macrocycles. Retired future work is excluded from
current prescriptions and later Adherence baselines. All reads and writes carry
UserId isolation, freshness and structuredContent only.

**Skill demonstrations.** Exercise initial creation with an existing
AthleteProfile, an empty profile and missing or stale history. Observe no writes
before approval, including after an interrupted interview or a rejected
suggestion; confirm that the approved result matches the saved readback. Exercise
both advance planning and an early replacement, with their effects included in
the approval. Weekly coaching is demonstrated separately from this Skill.

**Fixtures** use realistic Macrocycles agreed through the interview and captured
Garmin responses from spec 01. Include sparse weekly intent and prolonged gaps
as well as continuously prescribed periods.

**Prior art.** Spec 02 for the seam and the test host; spec 03 for seeding through
ingest.

## Done When

- A ChatGPT creation-Skill interview produces an approved Macrocycle with its
  Goal snapshot and dated Mesocycle outlines, and MCP readback confirms it with
  no upfront WeekOutlines or ScheduledWorkouts.
- The interview can establish a starting point without recent synced history.
  An interrupted or unapproved interview changes nothing in the store.
- The same Skill can create a later Macrocycle or, after an explicit choice and
  approval, stop an existing one and start a replacement. History is preserved
  and old remaining weekly work ceases to be current.
- Separate weekly coaching creates a WeekOutline and Microcycle together,
  adapts remaining work under Constraints and proposes structural revisions for
  agreement after significant disruption.
- Summaries distinguish prescribed periods, outline-only periods and periods
  without a baseline, while reporting freshness and preserving the meaning of
  past work through later revisions.

## Out of Scope

Writing anything to Garmin, which is spec 05. Generating step-level workout
structures with targets and intervals, beyond what a ScheduledWorkout needs to
describe a session. Nutrition. Document-import workflows. Stored interview
drafts. Applying structural revisions without agreement; proactively proposing
them is in scope. Weekly prescription or revision through the initial creation
Skill. Sharing a Macrocycle with a coach or training partner. Multi-athlete use
beyond the athlete identifier already in the schema.

## Further Notes

The [TrainingPeaks guide to macrocycles, mesocycles and microcycles](https://www.trainingpeaks.com/blog/macrocycles-mesocycles-and-microcycles-understanding-the-3-cycles-of-periodization/)
informs this hierarchy: long-range Goal planning, focused adaptation periods,
and weekly work and recovery. The athlete's Goals and availability determine the
actual dates. Mesocycle outlines guide progression and recovery; weekly
conversations establish the WeekOutlines that later Adherence can use.

The VO2max user story is the sharpest illustration of why this project is not a
Garmin MCP server. Answering it requires the Macrocycle, which Garmin does not hold;
the Activities, which it does; and ninety days of both in one queryable place,
which only the datastore provides. No existing tool can produce that answer, and
that gap is the entire justification for building rather than adopting.

The creation interview is the entry point to useful coaching. Recent synced
history improves its evidence; the fitness interview establishes an explicit
starting point when that history is unavailable.

The current-form response shapes and the two-axis TrainingLoad follow
[ADR 0009](../docs/adr/0009-trainingload-has-two-axes.md); the evidence behind
them is recorded in [the literature pass](literature-pass-2026-10-07.md).
