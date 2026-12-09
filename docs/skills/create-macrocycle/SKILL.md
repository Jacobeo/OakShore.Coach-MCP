---
name: create-macrocycle
description: Interview an athlete and save a new Macrocycle with dated Mesocycle outlines through Coach MCP after explicit approval.
---

# Create a Macrocycle

Use the connected Coach app for the authenticated athlete. Keep every proposed
AthleteProfile, Constraint and Macrocycle change in the conversation until the
athlete approves the full suggestion.

## 1. Read the starting point

Read `get_athlete_profile` (including active Constraints), `get_macrocycle` for
today, `get_sync_status`, `get_training_summary` for a recent inclusive UTC
date range, and `get_current_form`. Use the freshness, observation dates and
coverage returned by the tools. Summarize the available evidence and its gaps.
Keep the athlete's account separate from synced evidence. When recent history
is missing, stale or incomplete, ask what training the athlete has actually
done, how regularly, and what they can sustain now. Never infer inactivity from
a sync gap.

Present stored Goals in priority order, their shared deadline, training
frequency and duration, equipment, lasting limitations and active Constraints
for confirmation or change. Ask for missing facts that affect the plan.

## 2. Agree direction

Agree the ordered Goals, first planned date and one shared deadline before
designing Mesocycles. The deadline is the inclusive planned end date.

`get_macrocycle` looks up one effective date. Ask about any known future
Macrocycle or previous Macrocycle relevant to the planning window and read it
by date. Check the proposed start and deadline as dates become known. A result
of `noEffectiveMacrocycle` applies only to the date queried.

When an existing Macrocycle is relevant, ask whether to keep it and plan ahead
or stop it early and replace it. For advance planning, start after its effective
end. For replacement, identify its original planned start, agree an inclusive
last effective date within its effective period and before its effective end,
then agree a later replacement start and explain any gap. The
old planned dates, Goal snapshot and Mesocycle intent remain in history.
Use historical Macrocycles as context and resolve any known conflict before
asking for approval.

## 3. Propose and obtain approval

Design contiguous dated Mesocycles that cover the entire Macrocycle. Internal
boundaries end on Sunday and start on Monday. The first and last weeks can be
shorter. Use roughly three to six weeks per Mesocycle as guidance. Give each
Mesocycle its intended adaptation and broad progression and recovery intent.

Check proposed writes against the Coach tool schemas before asking for approval.
For AthleteProfile Goal changes, confirm the ordered list and shared date
together. Use at most 20 distinct descriptions (case-insensitive, at most
500 nonblank characters each, with surrounding whitespace removed) and a
shared deadline of today or later in UTC.

Show one complete suggestion with the dates, ordered Goals, each Mesocycle's
dates and intent, all proposed AthleteProfile changes, each proposed Constraint
with its start and expiry, and the agreed effect on any existing Macrocycle.
Ask whether the athlete approves saving that exact suggestion. If they revise
it, present the revised complete suggestion and ask again. An interruption,
rejection or ambiguous reply leaves the proposal in the chat.

## 4. Save and verify

After explicit approval, call `set_macrocycle` with the agreed dates, Goal
snapshot and outlines. For a replacement, include both
`replacedMacrocycleStartDate` and `stopDate`. Then use
`update_athlete_profile` only for approved changes, with at most one Constraint
per call. Use UTC timestamps for Constraints with an inclusive start and
exclusive expiry. Saving the Macrocycle first lets the server reject conflicts
before AthleteProfile or Constraint changes are made.

If a call fails, stop and read back the affected state before retrying,
especially after a timeout. A future or expired Constraint is absent from the
active-Constraint read even if saved. If the read cannot establish whether the
addition committed, report the outcome as unresolved and stop automated retries.
Report which approved changes were saved and which are pending. Obtain fresh
approval if resolution changes the suggestion.

Verify the saved Macrocycle with `get_macrocycle` on its start date. Read the
existing Macrocycle on its agreed last effective date when applicable. Verify
AthleteProfile changes and added Constraints from the write responses and use
`get_athlete_profile` to confirm current values and active Constraints. Summarize
the saved Goals, dates, Mesocycle outlines, Mesocycle orientation and
`weekOutlineStatus`. End at the Macrocycle and Mesocycle outlines. Do not
create WeekOutlines or ScheduledWorkouts. Weekly prescription and structural
revision belong in separate coaching conversations.
