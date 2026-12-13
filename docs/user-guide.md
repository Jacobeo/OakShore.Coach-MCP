# Coach user guide

Open ChatGPT with **Coach** selected. Use **Create a Macrocycle** when you want
to agree a new training direction. In ordinary Coach chats you can prescribe
a week, adapt it, look up today's work and review what you trained.

## Check what Coach knows

> Using Coach, when did my training data last sync? Which dates are covered
> in the last four weeks? Show me the gaps before drawing conclusions.

Coach reports the most recent delivery and the dates covered by synced
Activities. A covered day with no recorded Activities and a day with no
sync coverage are different. If the records look old, use **Sync now** on
the Windows PC, then ask again. The date range and freshness in ChatGPT
describe data stored in Coach.

## Create or replace a Macrocycle

In ChatGPT, start **Create a Macrocycle** with Coach selected. See the
[Skill setup instructions](../README.md#create-a-macrocycle) if it is missing.

> Use Create a Macrocycle to interview me for my next block. My first Goal
> is to build aerobic endurance and my second is to maintain squat strength.
> I have a bike and a gym. Ask me for the dates and anything you still need.

The Skill checks your profile, Constraints, any effective Macrocycle, recent
training and current form. It asks about your starting point if the evidence
is missing or stale, then proposes ordered Goals, dates and Mesocycle intent.

> I approve this Macrocycle and the profile changes you listed. Save them
> and read back the plan for its first day.

The Skill waits for explicit approval. It saves the agreed profile changes and
Macrocycle with its dated Mesocycles. Weekly work is prescribed in a separate
conversation. If a Macrocycle already exists, agree whether to let it finish
before the new one starts or to replace it early. Agree the stop date before
saving an early replacement. The original intent and retired weekly work remain
available in history.

## Prescribe and adapt a week

> Using Coach, prescribe the week starting Monday. I have Tuesday evening,
> Thursday evening and Sunday morning. Explain how the week serves my current
> Mesocycle and planned recovery.

An ordinary request to prescribe the week authorizes saving a **WeekOutline**
and **Microcycle**. The WeekOutline captures the week's intent and allocation.
The Microcycle also holds its ScheduledWorkouts and agreed recovery days.
Ask for a proposed week with no save if you want to discuss it first.

> I can only train on Thursday and Sunday. Save a temporary Constraint
> through Sunday and revise just the remaining days. Preserve the earlier work
> and read back the revised schedule.

Coach can save the Constraint with an expiry and revise the remaining work.
For a bigger change of direction, ask for a proposed Mesocycle revision and
approve it in a separate message before saving.

> I'll be traveling for four weeks. What should change in my remaining
> Mesocycles? Propose a revision and wait for my agreement before saving.

## Look up today's workout

> Using Coach, what's my workout today?

Coach can return a scheduled workout, an agreed recovery day or an
unprescribed day. An agreed recovery day is part of the plan. An
unprescribed day has no saved instruction.

## Review training and progress

> Using Coach, how much did I train this month compared with what we agreed?
> Separate scheduled work, outline-only allocation and dates with no
> baseline. Point out gaps in sync coverage.

For scheduled dates, Coach compares recorded Activities with ScheduledWorkouts.
For outline-only weeks with complete coverage, it can compare the recorded
Cardio and Strength counts with the agreed allocation. Dates without a baseline
still contribute recorded training. Completion may be unknown when coverage
is missing, even if a ScheduledWorkout exists.

> Compare my last four weeks with the previous four. Relate the recorded
> Cardio intensity, squat progression and current form to my Macrocycle.
> Which conclusions do the data support?

Coach can combine Cardio intensity distribution, per-Exercise strength
progression, sleep, TrainingLoad and dated VO2max evidence. Ask it to flag
sparse evidence and any change in HeartRateZone boundaries. TrainingLoad
describes load progression. Garmin workouts and calendar entries are outside
this release.

## MCP tools

| Tool | What it does |
| --- | --- |
| `get_activity` | Read one recorded Activity by Garmin ID with time, speed, heart rate and freshness. |
| `get_sync_status` | Read sync freshness, record counts and the latest Activity or wellness day. |
| `get_athlete_profile` | Read profile facts, ordered Goals and active Constraints. |
| `update_athlete_profile` | Save profile facts, Goals or temporary Constraints. |
| `get_macrocycle` | Locate a date in the effective Macrocycle, Mesocycle and WeekOutline. |
| `set_macrocycle` | Save an agreed new Macrocycle, future revision or early replacement. |
| `prescribe` | Save a WeekOutline, ScheduledWorkouts and recovery days. |
| `get_scheduled_workouts` | Read scheduled, recovery and unprescribed dates, with retired work on request. |
| `get_training_summary` | Compare recorded Activities and Adherence within a date range. |
| `get_current_form` | Read TrainingLoad, strength work, sleep and dated VO2max evidence. |

## Sync on the Windows PC

Launch the dashboard from the checkout on the PC that runs the sync:

```powershell
dotnet run --project src/OakShore.Coach.SyncDashboard
```

Click **Sync now** to start the same catch-up as the Windows task. You can do
this on battery. If a sync already holds the SyncSlot, the dashboard shows
the run in progress and disables **Sync now**.

The scheduled task runs with the dashboard closed. Keep Windows signed in to
your account and the PC awake and on AC power at the scheduled time. The
dashboard can catch up manually when the schedule is missed. Catch-up follows
the Watermark and can leave dates for a later run when it reaches its limit.

- **Last successful run** advances when the runner finishes successfully,
  including a run with no data to send.
- **Last data delivered** is the local time the latest accepted batch was
  acknowledged. It can advance during a run that later fails. Check it
  against Coach's freshness in ChatGPT when verifying a delivery.
- **What synced** shows the dates and record counts delivered in that run.
  Counts describe delivered batches, so they can include previously stored
  records. A batch that only confirms date coverage can have no records.
- **Recent runs and local log** shows 30 days of outcomes and per-date
  delivery details. The two latest timestamps survive log expiry.
  Dashboard launches are labeled **Dashboard**. The existing scheduled
  task and direct PowerShell launches share the **Scheduled or PowerShell**
  label.

Failure emails follow the existing setup. If a run calls for a Garmin or
Coach sign-in, follow the instructions in the email or see
[scheduled and manual sync setup](../README.md#scheduled-and-manual-runs).
If Windows skipped the task without starting the runner, check Task Scheduler
history for **Coach Garmin sync**. Such a skip has no local run record.
