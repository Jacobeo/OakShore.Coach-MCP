# 04: Fill missing Activity fields from the ExportArchive

**What to build:** Import the complete agreed summary field set from the ExportArchive with zero
Garmin requests. Insert missing Activities and fill unknown summary fields on
Activities already held, including each SelfEvaluation rating independently.

**Blocked by:** [02 Capture IntervalMarker and the remaining Activity measurements](02-interval-marker-and-remaining-measurements.md) and [03 Collect SelfEvaluation after the recording day](03-self-evaluation-after-recording-day.md).

**Status:** ready-for-agent

**Source:** [Activity summaries](../../06-activity-summaries.md).

- [ ] Paired API and ExportArchive fixtures normalize to equivalent values in the
  agreed units. Exported active and recovery groups together supply an
  IntervalMarker. An active group alone leaves it unknown.
- [ ] Ingest matches Activities by Garmin Activity ID within the authenticated user
  and fills only unknown agreed fields on matches. Existing API values,
  explicit false, and observed zero retain precedence, and a later supplied
  API value supersedes an export value.
- [ ] Existing base fields, ExerciseSets, and time in HeartRateZones are preserved
  for matched Activities. Re-importing the same archive is safe and fresh
  live-sync coverage still reflects actual syncs.
- [ ] The Python seam demonstrates the offline import of allowlisted values. The
  .NET seam verifies the insert, merge, repeat import, and MCP readback with
  freshness.
- [ ] ADR 0014 and the Backfill glossary entry describe the exception for filling
  unknown Activity summary fields on an existing Activity.
