# 01: Summarize recorded training

**What to build:** The athlete can ask how much they trained over a date range
and receive a compact summary of recorded Activities by modality, with Cardio
intensity distribution, the available strength detail, and enough freshness and
coverage information to judge what the summary can establish.

**Blocked by:** None (can start immediately).

**Status:** done

**Source:** [Macrocycle and prescription](../../04-macrocycle-and-prescription.md),
[build order](../../../docs/build-order.md),
[ADR 0002](../../../docs/adr/0002-own-datastore-is-the-system-of-record.md),
[ADR 0008](../../../docs/adr/0008-one-heart-rate-zone-set.md).

- [x] `get_training_summary(from, to)` validates the requested dates and returns
  server-aggregated Activity counts, duration and applicable distance by modality.
  The response supports comparison with another requested period without asking
  the client to aggregate raw Activity rows.
- [x] Cardio intensity distribution uses the agreed source and makes missing
  observations explicit. Where HeartRateZones are used, retain the SportProfile
  revision and observation-date context needed to interpret comparisons. An
  absent time is not zero, and historical boundaries are not claimed to have
  been observed when the Activity happened.
- [x] Available strength detail distinguishes working and CancelledExerciseSets.
  Volume stays within one Activity's StrengthDetail; it is not summed across
  Activities into TrainingLoad. EstimatedOneRepMax trends are ticket 02.
- [x] Freshness and covered dates distinguish a successfully synced empty period,
  an unsynced period, and history supplied only by a Backfill. Missing records
  never establish that the athlete did no training.
- [x] The result stays within the client's response budget across a realistic
  ninety-day history and a longer historical comparison. Aggregation remains
  deterministic and reads only the store, without Garmin or model calls.
- [x] The tool is annotated read-only and returns structuredContent only, with
  UserId isolation and the sync times of the data it uses.
- [x] Existing real SQL Server MCP boundary tests seed through authenticated
  ingest and verify range boundaries, aggregation, absent observations, empty
  and partially covered ranges, response size, freshness and isolation. No
  repository mock or additional test seam is introduced.
- [x] Domain vocabulary and dependency rules remain enforced, and every added
  tracked file appears in the solution.

## Cardio intensity

Report stored seconds per HeartRateZone grouped by SportProfile revision.
Include when the boundaries were observed and how many Activities supplied or
missed each observation. Preserve recorded zero seconds and use null when
there are no observations for a zone.

## Verification

The authenticated SQL Server MCP tests check inclusive UTC Activity dates,
modality totals, revision and observation context, per-Activity StrengthDetail,
sync coverage, Backfill-only history, and UserId isolation. The 90-day and
720-day fixtures each produce less than 8 KiB of structured content.
