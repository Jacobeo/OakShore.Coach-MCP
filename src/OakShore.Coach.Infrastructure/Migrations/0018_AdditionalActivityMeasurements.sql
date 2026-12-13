IF COL_LENGTH('dbo.Activities', 'ElevationGainMeters') IS NULL
BEGIN
    ALTER TABLE dbo.Activities ADD
        ElevationGainMeters FLOAT NULL,
        ElevationLossMeters FLOAT NULL,
        AerobicTrainingEffect FLOAT NULL,
        AnaerobicTrainingEffect FLOAT NULL,
        ActivityTrainingLoad FLOAT NULL,
        AverageRunningCadenceStepsPerMinute FLOAT NULL,
        AverageStrideLengthMeters FLOAT NULL,
        AverageCyclingCadenceRevolutionsPerMinute FLOAT NULL,
        AveragePowerWatts FLOAT NULL,
        NormalizedPowerWatts FLOAT NULL,
        IntervalMarker BIT NULL,
        PerceivedEffort FLOAT NULL,
        Feeling FLOAT NULL,
        SelfEvaluationChecked BIT NULL;
END;

IF COL_LENGTH('dbo.IngestBatches', 'ActivitySummaryGap') IS NULL
BEGIN
    ALTER TABLE dbo.IngestBatches ADD ActivitySummaryGap BIT NOT NULL
        CONSTRAINT DF_IngestBatches_ActivitySummaryGap DEFAULT 0;
END;
