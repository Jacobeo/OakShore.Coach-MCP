# 02: Capture IntervalMarker and the remaining Activity measurements

**What to build:** Coach can identify a Garmin-recorded interval Activity among runs with matching
averages. Normal sync saves the rest of the agreed measurements on each Activity
and makes them available in the same MCP read.

**Blocked by:** [01 Save and read the first Activity measurements](01-first-activity-measurements.md).

**Status:** ready-for-agent

**Source:** [Activity summaries](../../06-activity-summaries.md).

- [ ] An explicit Garmin interval flag supplies the IntervalMarker, including an
  explicit false value. When the flag is missing, grouped active and recovery
  evidence identifies recorded intervals. An active group alone leaves the
  marker unknown.
- [ ] Normal sync saves elevation gain and loss, aerobic and anaerobic Training
  Effect, and Garmin's per-Activity training load estimate when supplied.
- [ ] Normal sync saves average running cadence and stride length, and average
  cycling cadence, average power, and normalized power when supplied. Readback
  uses the spec's units and preserves unknown and observed zero values.
- [ ] The Python seam proves the activity list supplies these fields and only the
  allowlisted values and marker reach ingest. The .NET seam reads them back
  from two runs with matching averages and different IntervalMarkers.
