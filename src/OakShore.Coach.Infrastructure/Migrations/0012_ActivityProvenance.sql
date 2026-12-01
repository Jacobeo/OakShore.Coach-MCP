IF COL_LENGTH(N'dbo.Activities', N'Backfill') IS NULL
BEGIN
    -- Existing Activities have no per-record ingest provenance.
    ALTER TABLE dbo.Activities ADD Backfill bit NULL, LastSyncedAt datetimeoffset NULL;
END;
