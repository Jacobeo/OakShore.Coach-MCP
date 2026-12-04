IF OBJECT_ID(N'dbo.Macrocycles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Macrocycles (
        UserId nvarchar(255) COLLATE Latin1_General_100_BIN2 NOT NULL,
        PlannedStartDate date NOT NULL,
        PlannedEndDate date NOT NULL,
        GoalsTargetDate date NOT NULL,
        GoalsJson nvarchar(max) NOT NULL,
        MesocyclesJson nvarchar(max) NOT NULL,
        LastSyncedAt datetimeoffset NOT NULL,
        CONSTRAINT PK_Macrocycles PRIMARY KEY (UserId, PlannedStartDate),
        CONSTRAINT CK_Macrocycles_Dates CHECK (PlannedStartDate <= PlannedEndDate AND PlannedEndDate = GoalsTargetDate)
    );
END;
