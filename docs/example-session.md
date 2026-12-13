# How coach-mcp is used

Worked examples of the intended interaction, used to sanity-check the tool
surface. Terminology follows [CONTEXT.md](../CONTEXT.md). Dates and figures are
illustrative. Current-form responses follow
[ADR 0009](adr/0009-trainingload-has-two-axes.md),
[ADR 0011](adr/0011-this-watch-records-no-hrv.md) and
[ADR 0012](adr/0012-daily-form-is-one-training-status-call.md).

## Tool surface

| Tool | Purpose |
| --- | --- |
| `get_athlete_profile` | Stable facts, plus active Constraints |
| `update_athlete_profile` | Change stable facts or prioritized Goals; add a Constraint |
| `get_activity` | One recorded Activity by Garmin ID, with measurements and freshness |
| `get_sync_status` | Record counts, freshness and the most recent Activity summary |
| `get_macrocycle` | Current, future or historical Macrocycle, its Mesocycles, any WeekOutlines, and where a date falls |
| `set_macrocycle` | Save an agreed Macrocycle creation or revision, including an early replacement, while preserving history |
| `get_training_summary` | Recorded training, strength detail and Adherence where an agreed baseline exists |
| `get_current_form` | Both TrainingLoad axes, VO2max trend and sleep duration, with interpretation and freshness |
| `get_scheduled_workouts` | Current prescribed work for a date range |
| `prescribe` | Save client-authored WeekOutline intent and its ScheduledWorkouts |

Deferred: `push_to_garmin` and ExerciseSets on `get_activity`.

Every response carries the time its underlying data was last synced. The client
does the coaching reasoning and submits authored structure and work. The server
validates, stores and computes deterministic summaries; it never calls a model.

## 1. Initial creation through the ChatGPT Skill

> **You:** Let's create a Macrocycle.

The athlete starts the creation Skill. It reads the AthleteProfile, active
Constraints, existing Macrocycles and sync status, plus training summaries and
current form where available. In this example no Macrocycle exists.

> **Agent:** Your recorded Activities mostly alternate between cycling and
> strength, usually three times a week. The data was synced six hours ago.
>
> Before we design the Macrocycle, what are your Goals and their shared
> deadline? Is three times a week still realistic? What equipment and lasting
> limitations should we account for?

With an existing AthleteProfile, the Skill presents its stored facts for
confirmation or change. It establishes Goals and dates before designing cycles.

> **You:** Being ready for seven-a-side football is my first Goal. Improving
> VO2max is second. Use 4 April 2027 as the shared deadline, starting 5 October
> 2026. Three times a week for about an hour. Full gym and a bike at home.
> My ankles are a lasting limitation. I have no pitch access over winter.

These are proposed AthleteProfile changes. Nothing is written during the
interview, including profile facts, Goals or Constraints.

The interview discusses a realistic starting point and the adaptations to work
towards. It develops the Macrocycle and Mesocycle outlines with the athlete.
When recent training history is missing or stale, it asks about fitness and
recent training and makes the evidence gap clear.

> **Agent:** Here is the full suggestion for approval.
>
> AthleteProfile: football first, VO2max second, shared deadline 4 April 2027;
> three training occasions a week of about an hour, gym and home bike, with the
> ankle limitation and winter pitch availability we discussed.
>
> Macrocycle: 5 October 2026 to 4 April 2027.
>
> | Mesocycle | Dates | Adaptation and broad intent |
> | --- | --- | --- |
> | Cardio Base and Stability | 5 Oct–1 Nov | Establish a sustainable cardio base and stability work |
> | Building Cardio Capacity | 2–29 Nov | Gradually increase duration while maintaining strength |
> | Strength Emphasis | 30 Nov–3 Jan | Emphasize strength while maintaining the cardio base |
> | Power and Intervals | 4–31 Jan | Develop power and introduce more demanding cardio work |
> | Football Preparation | 1 Feb–7 Mar | Progress towards football-specific demands |
> | Peak and Taper | 8 Mar–4 Apr | Consolidate, then reduce work towards the deadline |
>
> Weekly coaching will decide the specific progression, recovery pattern and
> ScheduledWorkouts as each week approaches.
>
> Do you approve the AthleteProfile changes and this Macrocycle with its
> Mesocycle outlines?

The internal Mesocycle boundaries use Monday–Sunday weeks. A shorter first or
last week is allowed when the Macrocycle's dates require one.

> **You:** Approved.

Only after approval does the client save the agreed AthleteProfile changes and
call `set_macrocycle`. It confirms the saved result from tool responses.

> **Agent:** Saved the agreed AthleteProfile changes and Macrocycle. It contains
> six Mesocycle outlines. Weekly coaching can create the first WeekOutline and
> Microcycle when you ask for that week.

There are no upfront WeekOutlines or ScheduledWorkouts. If the athlete stops the
interview before approval, the store remains unchanged. This Skill handles
initial creation; the following weekly conversations are separate coaching.

## 2. Creating a later Macrocycle or changing direction

The same Skill can create another Macrocycle. It checks existing Macrocycles
before making a suggestion.

> **You:** I have a new Goal. I want to create a Macrocycle for it.

> **Agent:** Your existing Macrocycle runs until 4 April. Should it continue while
> we create a later Macrocycle, or should we agree a date to stop it and start
> the new one?

> **You:** Stop it on 3 January. Start the new one on 4 January.

The interview establishes the new Goals, shared deadline and Mesocycle outlines.
Its final suggestion includes the AthleteProfile changes, the old Macrocycle's
stop date, the new Macrocycle's dates, and the effect on existing future work.
Nothing changes until the athlete approves that complete suggestion.

After approval, saving the replacement and retiring old future work take effect
together. The old Macrocycle keeps its original Goal snapshot and planned dates
alongside its early stop. Its WeekOutlines and ScheduledWorkouts from 4 January
onwards cease to be current work; their details remain available as history.
Past Activities, weekly intent and prescriptions stay unchanged.

If the athlete instead chooses advance planning, the new Macrocycle starts
after the existing one ends. The existing Macrocycle continues. In both cases,
weekly coaching has one Macrocycle to follow for any date.

## 3. The weekly loop

> **You:** Prescribe my week.

The client reads the AthleteProfile and active Constraints, the current
Macrocycle, current form, the last 14 days of training, and any ScheduledWorkouts
for the coming calendar week.

> **Agent:** You are entering the third week of **Building Cardio Capacity**.
> That week has no WeekOutline yet. Data was synced six hours ago.
>
> In the last two weeks, you completed five of six prescribed training
> occasions. Your systemic TrainingLoad is within its reported range; strength
> working ExerciseSets and their comparison window are shown separately.
> Sleep duration averaged 6h40m.
>
> This week's WeekOutline is two cardio and one strength, with a modest increase
> in cardio duration while maintaining strength.
>
> - **Mon** — Bike, 55 minutes steady.
> - **Wed** — Full-body strength using the agreed Exercises.
> - **Sat** — Bike, 40 minutes.
>
> Saved the WeekOutline and its Microcycle. The other days are recovery days.

The client authors the weekly intent and work, then calls `prescribe`. This
ordinary prescription request writes directly. Specific weekly choices reflect
the available evidence and the conversation; the server does not generate them.

> **You:** My knee is limiting me and I only have two evenings free.

The client discusses the limitation and its expected period with the athlete,
then `update_athlete_profile` records the agreed Constraint with an expiry.
Weekly coaching uses the active Constraints and Mesocycle intent to author a
revised allocation, recovery days and substitutions. For example, it could
schedule a short indoor ride Thursday evening and an easy ride Sunday evening
to maintain aerobic training. The client submits the revised WeekOutline and
work through `prescribe`, starting on the first date to replace (today UTC or
later) and ending on the last date of the week. The counts cover only those
dates. Earlier intent and work remain readable through `get_macrocycle` and
`get_scheduled_workouts`.

A Constraint affects subsequent weekly coaching until it expires. If the
disruption makes the remaining Mesocycles unrealistic, the client can propose
a structural revision and save that change after agreement.

## 4. Returning after a prolonged gap

> **You:** I haven't started the PC for weeks. Where am I now?

The client checks the Macrocycle, weekly intent, recorded Activities and
freshness. In this example, no weekly planning took place during the gap and
the sync has not covered it.

> **Agent:** The stored training data stops four weeks ago. Those weeks have no
> WeekOutlines or ScheduledWorkouts, so there is no Adherence baseline.
>
> What training have you done since then? Have your availability, limitations
> or Goals changed? We should discuss whether the remaining Mesocycles still
> fit before prescribing this week.

After the sync catches up, the client can summarize the recorded training and
discuss how it serves the intended adaptation. It still reports no Adherence
baseline for weeks without agreed weekly intent. If prescriptions existed
during a gap, their baseline remains; completion must be qualified until the
data covers the period.

If a revision is needed, the client explains the proposed future Mesocycle dates
or adaptations and waits for agreement before saving. Past weekly intent and
its Adherence retain their meaning.

## 5. From a phone

> **You:** What am I doing today?

`get_scheduled_workouts` for today.

> **Agent:** Today is an agreed recovery day.

If no week has been prescribed, the response instead says that there is no
prescription. An empty schedule alone does not establish a recovery day.

## 6. Progress towards Goals

> **You:** Where can I change something to improve my VO2max?

The client reads current form, a 90-day training summary and the Macrocycle.

> **Agent:** The VO2max trend has stayed flat through the strength-focused
> Mesocycle. We can review the recorded cardio work alongside its intended
> adaptation and discuss what to change in the coming week's prescription.
> Two of these weeks have no weekly baseline; I can summarize their Activities,
> but cannot score their Adherence.

Completion Adherence uses agreed prescriptions or WeekOutlines. Intensity
Adherence remains deferred as described in
[Spec 04](../.scratch/04-macrocycle-and-prescription.md).

This answer needs the Macrocycle, recorded Activities and current form in one
queryable place. It is the use case the datastore makes possible.
