# Build order

Ordered so that the two largest unknowns are attacked first, before either can
waste a week. Terminology follows [CONTEXT.md](../CONTEXT.md); decisions are
recorded in [docs/adr](./adr).

Each step states the risk it retires. A step is not done until its "done when"
is demonstrably true.

## Step 1 — Spike: is the strength data real?

**Risk retired:** the differentiated half of this project assumes your Garmin
account holds exercise names, reps and weights. If it does not, the schema and
several tools change shape.

Throwaway Python script, run from home, not kept:

- Log in interactively with `python-garminconnect`, handle MFA, save the token
- `get_activities_by_date` for the last 90 days
- For one strength Activity: dump `get_activity_exercise_sets(id)` raw
- For one run: dump `get_activity_hr_in_timezones(id)` raw
- Also dump `totalSets` / `activeSets` / `totalReps` / `summarizedExerciseSets`
  straight off the list entry

**Done when** you can answer, from real output: is `weight` populated or null?
Is `exercises[].name` a real exercise or `UNKNOWN`? Did your on-watch corrections
survive into the API? Is `summarizedExerciseSets` ever non-empty?

Lives in `spikes/`, committed for the record, never imported.

## Step 2 — Vertical slice with no Garmin in it

**Risk retired:** the whole hosting, auth and client path. Until a real ChatGPT
conversation reaches a real tool on Azure, every later step is built on hope.

- Datastore: Azure SQL, free offer. Schema carries `UserId` from the first table
- `OakShore.Coach.Api`: ASP.NET Core, `ModelContextProtocol.AspNetCore`, stateless,
  `MapMcp("/mcp")`, separate `/health` for probes
- OAuth against a hosted identity provider (WorkOS or Stytch), protected
  resource metadata published, audience validated
- Two tools only: `get_athlete_profile`, `update_athlete_profile`
- Authenticated ingest endpoint, no callers yet
- Deployed to Container Apps, consumption, scale to zero, image on ghcr.io,
  logs destination `none`, CORS enabled

**Done when** you add the connector in ChatGPT developer mode, ask it your body
weight, and it answers from Azure. Then do the same from your phone.

Tool descriptions are load-bearing here, not documentation: ChatGPT's safety
scanner rejects connectors over wording, and health data is exactly the trigger
area. Return `structuredContent` only, with no duplicate serialized JSON block.

## Step 3 — The sync engine

**Risk retired:** rate limiting and IP blocking, the failure mode that is
painful to recover from.

Python, on your PC, per [ADR 0005](./adr/0005-bounded-resumable-sync.md):

- Watermark table; every run works forward from the last date completed, one day
  committed at a time
- Hard ceiling on wellness-days per run, most recent first
- Paced requests; abort and notify on 401, 403, 429; retry only network and 5xx
- Activities: list by date range, then one enrichment call per *strength*
  Activity for exercise sets. Time in zones is read off the list entry and the
  zone boundaries are fetched once per run, per
  [ADR 0008](./adr/0008-one-heart-rate-zone-set.md)
- Wellness per day: sleep and the daily summary, which carries body battery and
  stress, per [ADR 0010](./adr/0010-wellness-reads-sleep-and-the-daily-summary.md);
  no HRV, which this watch does not record, per
  [ADR 0011](./adr/0011-this-watch-records-no-hrv.md). Training status follows
  in the same loop, one call per day, per
  [ADR 0012](./adr/0012-daily-form-is-one-training-status-call.md)
- POSTs batches to the ingest endpoint. Never touches the database directly
- ntfy email notification on final failure
- Windows Task Scheduler, daily, with "run as soon as possible after a missed
  start"

**Done when** a deliberately stale watermark causes a paced catch-up that
completes without a 429, and killing it mid-run loses nothing on the next run.

## Step 4 — History backfill from the export

**Risk retired:** a decade of history through per-day endpoints would be tens of
thousands of calls.

- Parse the export archive: `summarizedActivities.json` for activity history,
  nested `UploadedFiles_*.zip` for raw FIT
- `Garmin.FIT.Sdk` in .NET for FIT parsing: `set` messages for per-set reps and
  weight, HR series for time in zones computed against `get_heart_rate_zones()`
- Defensive field access throughout; archive structure varies between exports
- Glob every matching file; these are date-range chunked, never one per type

**Done when** your full history is queryable and activity counts reconcile
against Garmin Connect.

## Step 5 — Macrocycle creation through a Skill

**Risk retired:** initial structure must come from an interview that establishes
Goals and a realistic starting point, with weekly detail left to later coaching.

- Deliver a reusable ChatGPT Skill for creating each new Macrocycle. Confirm
  stored AthleteProfile facts, prioritized Goals, start date and shared deadline
  through the interview before designing the Mesocycles
- Provide the read dependencies here: `get_training_summary(from, to)` for
  recorded training and strength detail, and `get_current_form` for TrainingLoad,
  VO2max and sleep. Each response carries freshness. Current-form interpretation
  follows [ADR 0009](./adr/0009-trainingload-has-two-axes.md),
  [ADR 0011](./adr/0011-this-watch-records-no-hrv.md) and
  [ADR 0012](./adr/0012-daily-form-is-one-training-status-call.md)
- Read the existing profile, expiring Constraints, Macrocycles and sync status.
  Interview the athlete about fitness and recent training when history is missing
  or stale; missing records do not establish that no training happened
- Save nothing, including AthleteProfile changes, until the interview is complete
  and the athlete approves the full suggestion
- `set_macrocycle`: accept the client-authored Macrocycle and dated Mesocycle
  outlines. Keep adaptation and broad progression and recovery intent in prose.
  Internal Mesocycle boundaries follow Monday–Sunday weeks, with shorter first or
  last weeks where dates require them. Roughly three to six weeks is guidance
- `get_macrocycle`: distinguish current, future and historical Macrocycles;
  locate the current Mesocycle and report when its week has no WeekOutline
- Capture the ordered Goal snapshot and shared deadline as the planned end date.
  Later profile edits do not silently retarget a saved Macrocycle
- Ask whether an existing Macrocycle continues while a later one is created, or
  stops on an agreed date for a replacement. Preserve original intent and the
  early stop in history; only one Macrocycle is in effect for any date

**Done when** a real ChatGPT Skill interview creates an approved Macrocycle and
dated Mesocycle outlines, and readback locates the Mesocycle with no upfront
WeekOutlines or ScheduledWorkouts. An interrupted or unapproved interview writes
nothing. Creation also works from an interviewed starting point without recent
history, and supports both a later Macrocycle and an agreed early replacement.

## Step 6 — Weekly prescription and revision

- Weekly coaching creates the WeekOutline and Microcycle together using the
  Mesocycle's intent, recent Activities, current form and active Constraints.
  This is separate from the initial creation Skill
- `prescribe`: accept client-authored weekly intent and ScheduledWorkouts. The
  server validates and stores them; it never calls a model. An ordinary request
  to prescribe the week writes directly
- `get_scheduled_workouts(from, to)`: return current prescribed work and
  distinguish an agreed recovery day from a day that has not been prescribed
- A new Constraint can re-prescribe the remaining days. Preserve past weekly
  intent and prescriptions
- Coaching can proactively propose revised future Mesocycles after significant
  disruption; save structural changes after agreement
- An approved replacement Macrocycle retires the old remaining WeekOutlines and
  ScheduledWorkouts from current use, retaining their details as history. Apply
  that retirement together with the replacement

**Done when** a weekly conversation creates the WeekOutline and Microcycle, and
"I took a knock and only have two evenings" produces revised remaining work that
serves the Mesocycle's intent. An agreed structural revision preserves past work,
and an early replacement leaves no old future prescriptions in current use.

## Step 7 — Looking back and assessing Adherence

- Extend `get_training_summary(from, to)` with completion Adherence against
  ScheduledWorkouts, or an agreed WeekOutline's allocation where no
  ScheduledWorkouts exist
- Where neither exists, return recorded training and state that no Adherence
  baseline exists. Separate such periods within mixed ranges; do not score them
  as zero or infer counts from Mesocycle prose
- Preserve historical comparisons through later revisions and replacements.
  Retired future work does not provide a baseline after its Macrocycle stops
- Qualify completion when synced Activities do not cover the period. After a
  prolonged gap, discuss recent training and the remaining direction before
  prescribing the current week

**Done when** the agent answers "how much have I actually trained this month,
and how does it compare to what we agreed" across prescribed, outline-only and
unplanned periods, explains data gaps, and retains the same historical Adherence
after a later structural revision.

## Step 8 — Write back to Garmin

Complete [Activity summaries](../.scratch/06-activity-summaries.md) before
starting Garmin write-back.

Last, because it is the only step that can damage anything, and by now the
prescriptions are known to be good.

Per [ADR 0004](./adr/0004-garmin-writes-are-additive-only.md): additive and
reversible only. Create Workout, schedule it, push to device. Validate every
exercise against the bundled catalog first. Never write to a recorded Activity.

Note the push runs from the home sync, not from Azure, and that write tools are
reported to fail from the ChatGPT mobile app — so treat the desktop as the place
where scheduling happens.

**Done when** a prescribed strength session appears on your watch with the
prescribed weights, and the resulting Activity comes back with its Exercise
attached — the category, and a name where the Exercise has one. A null `name`
against a populated `category` is the answer for the flat bench press, not a
failure ([findings](../spikes/strength-data-spike/findings.md)).

## Layout

```
coach-mcp/
├── CONTEXT.md
├── docs/{adr,example-session.md,build-order.md}
├── fixtures/garmin/         real scrubbed Garmin payloads, replayed by both seams
├── spikes/                  throwaway, committed for the record
├── src/
│   ├── OakShore.Coach.Api/           MCP server, ingest endpoint
│   ├── OakShore.Coach.Domain/        Macrocycle, Mesocycle, Activity, ExerciseSet, Constraint
│   ├── OakShore.Coach.ExportFit/     console, reads an ExportArchive's FIT files at home
│   ├── OakShore.Coach.Infrastructure/ persistence, FIT parsing
│   └── sync/                Python, runs at home
└── tests/
```
