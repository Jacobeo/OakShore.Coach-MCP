IF COL_LENGTH('dbo.Macrocycles', 'RevisionsJson') IS NULL
BEGIN
    ALTER TABLE dbo.Macrocycles ADD RevisionsJson nvarchar(max) NULL;
END;
