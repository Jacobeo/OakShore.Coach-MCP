IF COL_LENGTH('dbo.Macrocycles', 'MicrocyclesJson') IS NULL
BEGIN
    ALTER TABLE dbo.Macrocycles ADD MicrocyclesJson nvarchar(max) NULL;
END;
