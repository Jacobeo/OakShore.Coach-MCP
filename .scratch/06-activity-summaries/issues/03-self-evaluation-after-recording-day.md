# 03: Collect SelfEvaluation after the recording day

**What to build:** Coach can read the athlete's own effort and feeling ratings alongside the
Activity measurements. Normal sync checks the single-Activity summary once on
the first successful sync that sees the Activity after its Garmin recording
day.

**Blocked by:** [01 Save and read the first Activity measurements](01-first-activity-measurements.md).

**Status:** ready-for-agent

**Source:** [Activity summaries](../../06-activity-summaries.md).

- [ ] A sync on the Activity's local recording day saves its activity-list fields.
  The first later successful sync performs the paced single-Activity summary
  lookup.
- [ ] The MCP read exposes perceived effort and how the athlete felt as independent
  ratings on the Activity. A feeling value of zero is a rating. Missing
  ratings remain unknown, and only the two rated values are extracted from
  this response for SelfEvaluation.
- [ ] Durable completion state scoped to the user and Activity records a successful
  lookup even when Garmin supplies neither rating. The same completion state
  can be used by the gap fill.
- [ ] A failed read stays pending under the existing pacing, retry, and stop rules.
  An ingest retry reuses the retrieved ratings and check result.
- [ ] The Python and .NET seams verify same-day deferral, the first later lookup,
  later repeats, and readback after Garmin returns one, both, or neither
  rating.
