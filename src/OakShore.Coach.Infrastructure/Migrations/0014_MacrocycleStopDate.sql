IF COL_LENGTH('dbo.Macrocycles', 'StopDate') IS NULL
BEGIN
    ALTER TABLE dbo.Macrocycles ADD StopDate date NULL,
        CONSTRAINT CK_Macrocycles_StopDate CHECK (StopDate >= PlannedStartDate AND StopDate < PlannedEndDate);
END;
