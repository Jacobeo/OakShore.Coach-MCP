# Activity summaries

## Problem Statement

Coach records enough about a Garmin Activity to count it, review its
ExerciseSets, and summarize time in HeartRateZones. It drops measurements that
would help compare similar Activities, such as moving time, average heart rate,
and elevation gain. Two runs can have the same distance and average heart rate
even when one contains intervals. The athlete's own effort and feeling ratings
also give Coach context that those averages cannot supply.

Activities already in the store need the additional fields too. The
ExportArchive supplies older history. Garmin must supply the entire date range
between the end of that archive and the start of the expanded sync.

## Solution

Save the agreed summary values on the same Activity, keyed by `UserId` and
Garmin Activity ID. Use the activity list for the normal summary fields. Read
SelfEvaluation from the single-Activity summary on the first successful sync
after the recording day. Use the ExportArchive first for history, then cover the
full gap with paced Garmin reads. Make the saved measurements visible to Coach
through a bounded per-Activity MCP read with data freshness.

## Activity fields

Add the following optional fields to the existing Activity data. Record each
value when Garmin supplies it. Preserve observed zero and false values. Missing
or null values are unknown.

| Field | What Coach can do with it |
| --- | --- |
| Moving time and elapsed time, in seconds | Compare time spent moving with total time out and calculate moving pace from the stored distance. |
| Garmin's average speed, in metres per second | Compare the speed Garmin reported and express it as pace where appropriate. |
| Average and measured peak heart rate, in beats per minute | Compare pace or power at a similar heart rate and read the peak alongside time in HeartRateZones. |
| Elevation gain and loss, in metres | Account for climbing and descending when comparing Activities. |
| Aerobic and anaerobic Training Effect and Garmin's per-Activity training load estimate | Show the stimulus and load Garmin estimated for each Activity alongside the weekly TrainingLoad. |

| Sport-specific field | What Coach can do with it |
| --- | --- |
| Average running cadence in steps per minute and average stride length in metres | See whether a change in pace came with a change in step rate, stride length, or both. |
| Average cycling cadence in revolutions per minute | Compare pedalling rate at a similar output. |
| Average and normalized cycling power, in watts | Compare output at similar effort and account for variable power across a ride. |

**IntervalMarker.** Use the activity list's explicit `hasIntensityIntervals`
when present. When the flag is unavailable, Garmin's grouped summaries with
both `INTERVAL_ACTIVE` and `INTERVAL_RECOVERY` supply positive evidence. In the
paired ExportArchive sample those groups use codes `3` and `7`. Active alone
leaves the marker unknown when the flag is missing. An explicit false flag
means Garmin reported no intervals. Coach can identify the recorded interval
Activity among runs with matching averages.

**SelfEvaluation.** Store perceived effort and how the athlete felt as two
independent ratings. The single-Activity summary supplies
`summaryDTO.directWorkoutRpe` and `summaryDTO.directWorkoutFeel`. The
ExportArchive supplies `workoutRpe` and `workoutFeel`. Preserve the meaning of
Garmin's scales, including a feeling value of zero. Coach can compare how hard
similar Activities felt and distinguish a hard effort that felt strong from an
easy effort that felt poor.

**Source conversion.** Normalize units at the source boundary using paired
records from both sources. In the observed ExportArchive, durations are in
milliseconds, elevation differences are in centimetres, and top-level average
speed needs a factor of ten to match the activity list. Exported running cadence
matched the API's steps per minute in `avgDoubleCadence`. Use source-specific
conversions and verify them with fixture pairs.

## Normal sync

1. Save the activity-list summary fields as soon as the Activity is listed.
   Use Garmin's local recording date, consistent with the normal sync calendar,
   to determine when that day has ended. The Activity keeps its UTC start time.
2. On the first successful sync that sees the Activity after its recording day,
   fetch its single-Activity summary once. Save whatever SelfEvaluation ratings
   are supplied and record that the lookup completed even if both are absent.
3. Use durable completion state per `UserId` and Activity ID, shared with the gap
   fill. Reuse an already retrieved result if an ingest delivery has to be
   replayed. A failed Garmin read stays pending and uses the existing retry and
   pacing rules. A completed check only describes the ratings available at that
   time.

Python uses the existing Garmin client, saved sign-in and SyncSlot. It delivers
normalized values through authenticated ingest. Accept existing IngestBatch
versions and preserve stored summary values when an older batch omits them.

## ExportArchive import

Use the existing ExportImport path to read the Activity summaries and their
available ratings without Garmin requests. Insert Activities that are missing
from the store. For an Activity already stored, fill only unknown values among
the new fields in this spec. This includes each rating independently.

The ingest boundary enforces the merge. A supplied API value has precedence
over an export value, and omitted values keep any observation already held.
The export can fill a hole on an API-synced Activity by matching its Garmin ID
within the authenticated user. It carries no authority over the Activity's
existing base fields, ExerciseSets, time in HeartRateZones, or live sync
freshness. Importing the same archive again has no additional effect.

This is a narrow exception to the current insert-only Activity rule in
[ADR 0014](../docs/adr/0014-export-data-is-backfill-only.md). Document that
exception in the ADR and Backfill definition with the implementation. Keep the
existing rules for other fields and record types.

## Full gap fill

1. Start on the recording day of the latest Activity in the ExportArchive. End
   on the day of the first successful normal sync with the expanded summary.
   Include both boundary days and match by Activity ID so the overlap is safe.
   Use the observed Activity date as the lower bound. The archive has no
   verified capture cutoff.
2. Read every page of the Garmin activity list for that range. Attach the new
   fields to the matching Activities and insert any Activities that were missed
   entirely. For each Activity past its recording day, get the single-Activity
   summary once when SelfEvaluation is still unchecked and the ExportArchive
   has not already supplied both ratings. The current day becomes eligible on
   the next post-day sync. Use the same completion state as normal sync.
3. Process the entire range in bounded, resumable runs using the existing
   request pacing and stop rules. Track which date ranges and Activity lookups
   are complete. Treat an empty, successfully checked range as covered. Report
   the date bounds, Activities processed and lookups still pending. Keep this
   progress separate from the Watermark and regular daily sync coverage.

The gap pass uses the activity list and the single-Activity summary for the new
fields. Existing ExerciseSets, zone data and daily records keep their own sync
paths. A rate limit or a per-run cap postpones the remaining work. Completion
requires checking both boundaries and every day between them, including
SelfEvaluation checks once each recording day is eligible. A successful summary
response completes the lookup whether it supplies both, one, or neither rating.
[Bounded sync](../docs/adr/0005-bounded-resumable-sync.md)

The 13 December 2026 read-only check found 31 Activities over two list pages
from 10 September through 13 December inclusive. The list supplied neither
rating for any of the 31. The single-Activity summary returned both ratings on
a known rated Activity and matched the ExportArchive. That snapshot would cost
31 additional summary requests, or two minutes and four seconds of pacing at
four seconds per request, plus response time. Count the gap again against the
actual cutover. At the observed rate of ten Activities in 28 complete days,
normal sync would add two or three requests per week.

## Data Boundary

Allowlist the fields above and pass them through ingest alongside the existing
Activity data. Keep raw Garmin payloads, FIT files, sensor streams, individual
laps or splits, and GPS coordinates and routes out of the new deliveries,
datastore fields, logs, and MCP responses. Grouped splits may supply the
IntervalMarker at the source boundary. Deliver that marker as a summary field.

## Testing Decisions

Use the [existing seams](00-README.md#test-seams). The Python seam replays
scrubbed Garmin responses and asserts the exact request sequence and posted
fields. The .NET seam posts IngestBatches and reads the resulting Activity data
and freshness through MCP. No automated test makes a Garmin request.

Cover these cases at the two boundaries:

1. Paired API and ExportArchive records normalize to the same summary. A valid
   zero rating, a skipped rating, and an omitted field retain their distinct
   meanings. Only allowlisted fields appear in the posted batch, even when the
   source includes nested split coordinates or raw data.
2. Two runs with matching summary averages expose different IntervalMarkers
   when Garmin records intervals for one. An archive record with only an active
   group remains unknown. The MCP read makes both SelfEvaluation ratings
   available alongside the rest of the Activity.
3. Export import fills absent agreed fields on a previously synced Activity.
   Replay is harmless, other stored data stays intact, and a later API value
   wins. The import leaves live freshness and daily sync coverage intact.
4. The gap fill covers both boundary days, empty dates, multiple pages, and an
   Activity near local midnight. It resumes after interruption without
   duplicating Activities or repeating a completed SelfEvaluation lookup.
5. Same-day sync saves the list summary. The first successful later sync makes
   the evaluation lookup, and subsequent runs respect the recorded outcome,
   including a successful lookup with no ratings. A transient failure leaves the
   check pending. An ingest retry reuses the retrieved ratings.

## Done When

Coach can read the agreed measurements and ratings on Activities gathered by
normal sync, ExportArchive import, and the complete gap fill. A run report
accounts for the entire inclusive gap through the actual cutover, with no
eligible lookup pending and missing Garmin values represented as unknown. The
boundary tests demonstrate the request count, safe replays, and the
steady-versus-interval case.
