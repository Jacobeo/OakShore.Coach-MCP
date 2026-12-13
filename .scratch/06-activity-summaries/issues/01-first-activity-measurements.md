# 01: Save and read the first Activity measurements

**What to build:** After a normal Garmin sync, Coach can compare the time, speed, and heart rate
recorded on individual Activities. This establishes the Activity summary fields
from the Garmin activity list through authenticated ingest to a bounded MCP read.

**Blocked by:** None (can start immediately).

**Status:** ready-for-agent

**Source:** [Activity summaries](../../06-activity-summaries.md).

- [ ] Normal sync saves elapsed and moving time in seconds, Garmin's average speed
  in metres per second, and average and measured peak heart rate in beats per
  minute on the existing Activity, scoped to the authenticated user.
- [ ] A bounded per-Activity MCP read returns those values and data freshness for
  the authenticated user. Older Activities remain readable with unknown values
  where the measurements are absent.
- [ ] Observed zero is kept as a value. An omitted or null field stays unknown when
  unset. Existing IngestBatch versions remain accepted and omission preserves
  any value already held.
- [ ] The Activity summary allowlist keeps raw Garmin payloads, FIT files, sensor
  streams, individual laps or splits, GPS coordinates, and routes out of the
  new deliveries, datastore fields, logs, and MCP responses.
- [ ] The Python Garmin client seam proves the activity-list request and posted
  summary. The .NET ingest and MCP seam proves per-user persistence, readback,
  and freshness.
