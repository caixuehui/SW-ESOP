-- Extend SyncRules with EffectiveStart/EffectiveEnd if not exists
IF NOT EXISTS (
	SELECT 1 FROM sys.columns 
	WHERE Name = N'EffectiveStart' AND Object_ID = Object_ID(N'dbo.SyncRules')
)
BEGIN
	ALTER TABLE dbo.SyncRules ADD EffectiveStart DATETIME2 NULL;
END

IF NOT EXISTS (
	SELECT 1 FROM sys.columns 
	WHERE Name = N'EffectiveEnd' AND Object_ID = Object_ID(N'dbo.SyncRules')
)
BEGIN
	ALTER TABLE dbo.SyncRules ADD EffectiveEnd DATETIME2 NULL;
END

