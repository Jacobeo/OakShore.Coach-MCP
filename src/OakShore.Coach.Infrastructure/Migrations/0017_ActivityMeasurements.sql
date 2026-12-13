IF COL_LENGTH('dbo.Activities', 'ElapsedSeconds') IS NULL
BEGIN
    ALTER TABLE dbo.Activities ADD
        ElapsedSeconds FLOAT NULL,
        MovingSeconds FLOAT NULL,
        AverageSpeedMetersPerSecond FLOAT NULL,
        AverageHeartRateBpm FLOAT NULL,
        PeakHeartRateBpm FLOAT NULL;
END;
