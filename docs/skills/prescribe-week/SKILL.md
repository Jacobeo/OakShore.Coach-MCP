---
name: prescribe-week
description: Prescribe a WeekOutline and Microcycle through Coach MCP, or revise the remaining days of an existing Microcycle when the athlete's form, availability or Constraints change.
---

# Prescribe a week

Use the connected Coach app for the authenticated athlete. A direct request to
prescribe or revise the week authorizes `prescribe`. Keep drafts in the chat
until the athlete asks to save. A read-only question about today's or this
week's work calls `get_scheduled_workouts`.

## Read the week and the athlete's context

Resolve the requested dates with the athlete if unclear. Call `get_macrocycle`
for the target date and use its effective Mesocycle, `weekStartDate`,
`weekEndDate` and `mesocycleWeek`. Account for shorter first and last weeks.
If the date has no effective Macrocycle, explain what is needed before saving
a prescription. Handle Macrocycle creation and structural changes in their
own workflow.

Read `get_scheduled_workouts` for the whole effective week, `get_athlete_profile`
for preferences and active Constraints, `get_current_form`, and
`get_training_summary` for the most recent 14 calendar dates through today UTC.
Use freshness, observation dates and Activity coverage. If gaps affect the
prescription, ask what the athlete actually did or can do before choosing the
work. Keep athlete-reported training distinct from synced Activities.
Use the matched `activityDate` for the order of completed work. When reviewing
a known move, include both dates in the summary range. Ask which workout was
done when an uncertain match would affect the prescription.

## Create or revise the prescription

- **Create a week.** Start the WeekOutline on `weekStartDate`, or on
  `revisionEffectiveDate` if the revised Macrocycle intent begins later that
  week. If starting midweek with no earlier prescription, leave elapsed dates
  unprescribed. An existing WeekOutline may contain an allocation even when
  the workout readback shows only unprescribed days.
- **Revise an existing week.** Start on the first date the athlete wants to
  replace, today UTC or later. Check whether today's work has already happened
  if it affects the start date. Read the Mesocycle intent for that start date.
  If the revision starts midweek, capture the preceding date's WeekOutline
  with `get_macrocycle` for comparison after saving.
  Resubmit every ScheduledWorkout and recovery day to keep or add from that
  date through `weekEndDate`. The write replaces the whole submitted range.
  Earlier dates keep their original work and intent.

Use `weekEndDate` and `mesocycleWeek` for the end and order in both cases.
Use the Mesocycle's intended adaptation, recent Activities, current form and
availability to choose the work. Write progression, recovery and substitution
intent into the WeekOutline. Match its Cardio and Strength counts to the
ScheduledWorkouts in the submitted range. Give each ScheduledWorkout a date,
modality, actionable description and short, distinct `name`, such as
`Bike 4x8 W50`. Include a week or occurrence marker so repeat workouts can
be told apart in a multiweek review. Keep the name when moving the same work
during a revision. List agreed recovery dates explicitly.
Omitted dates remain unprescribed.

If the athlete agrees to record a temporary Constraint, agree its description
and validity period. Use `update_athlete_profile` to save it before prescribing.
Send `validFrom` and `validUntil` as UTC timestamps ending in `Z`. The start
is inclusive and the end exclusive. Use the Constraint when choosing work for
the dates it affects. If a disruption undermines the remaining Mesocycles,
discuss the revised direction and obtain agreement through the Macrocycle
workflow before saving structural changes.

## Save and verify

Send the WeekOutline, ScheduledWorkouts and explicit recovery dates together
in one `prescribe` call. Read back the WeekOutline with `get_macrocycle` on the
submitted start date and the days with `get_scheduled_workouts`. For a midweek
revision, compare the preceding WeekOutline and earlier days with the pre-write
readback. If a write result is uncertain, read back before retrying. Report an
unresolved outcome if readback cannot establish what saved. Report any
independently saved Constraint if the prescription fails.

Summarize the saved dates and work with the exact names to use on the recorded
Garmin Activities. Ask the athlete to apply the names before sync so they can
identify the work if the date moves.
Include explicit recovery days, any unprescribed dates, and how the work
serves the Mesocycle. Mention evidence gaps that shaped the prescription. If
revising, identify the dates replaced.
