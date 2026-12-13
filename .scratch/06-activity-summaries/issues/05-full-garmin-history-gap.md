# 05: Fill and verify the full Garmin history gap

**What to build:** Complete the missing Activity summaries between the ExportArchive and the first
successful normal sync with the expanded summary. A paced, resumable pass reads
the full interval and reports progress without advancing the Watermark or
regular daily sync coverage.

**Blocked by:** [04 Fill missing Activity fields from the ExportArchive](04-export-archive-activity-summary-import.md).

**Status:** ready-for-agent

**Source:** [Activity summaries](../../06-activity-summaries.md).

- [ ] The pass includes both the recording day of the latest Activity in the
  ExportArchive and the actual cutover day. A replay fixture covers multiple
  activity-list pages, an empty checked date, and an Activity near local
  midnight.
- [ ] The full page sequence supplies the agreed fields. Ingest matches existing
  Activities by user and Garmin ID, inserts missing Activities, and makes the
  recovered summaries available through MCP.
- [ ] The pass shares SelfEvaluation completion state with normal sync. It checks
  each eligible Activity only when the check is pending and the ExportArchive
  did not supply both ratings. The recording day must have ended before the
  lookup is eligible.
- [ ] An interrupted or rate-limited run resumes the remaining work with the
  existing pacing and stop rules. A replay reuses retrieved results and
  preserves Activity identity and completed lookups.
- [ ] The report reconciles the full inclusive range through cutover, with counts
  of processed Activities and pending checks. Coverage is complete when every
  date is checked and every eligible SelfEvaluation is accounted for.
