-- 2025-11-06: Add EquipmentNumber scope for WorkOrders and SyncJobs
-- 1) Add nullable EquipmentNumber nvarchar(64) to WorkOrders and SyncJobs
-- 2) Backfill from Devices -> ProcessEquipments.Number when possible
-- 3) Add indexes to accelerate queries by EquipmentNumber

IF COL_LENGTH('dbo.WorkOrders','EquipmentNumber') IS NULL
BEGIN
	ALTER TABLE dbo.WorkOrders ADD EquipmentNumber NVARCHAR(64) NULL;
END

IF COL_LENGTH('dbo.SyncJobs','EquipmentNumber') IS NULL
BEGIN
	ALTER TABLE dbo.SyncJobs ADD EquipmentNumber NVARCHAR(64) NULL;
END

-- Backfill WorkOrders: map WorkOrders.DeviceCode -> Devices.ProcessEquipId -> ProcessEquipments.Number（仅当 DeviceCode 列存在时）
IF COL_LENGTH('dbo.WorkOrders','DeviceCode') IS NOT NULL
BEGIN
	DECLARE @sql_wo NVARCHAR(MAX) = N'
		UPDATE W
		SET EquipmentNumber = PE.Number
		FROM dbo.WorkOrders W
		INNER JOIN dbo.Devices D ON W.DeviceCode = D.DeviceCode
		INNER JOIN dbo.ProcessEquipments PE ON D.ProcessEquipId = PE.Id
		WHERE W.EquipmentNumber IS NULL AND D.ProcessEquipId IS NOT NULL AND PE.Number IS NOT NULL;
	';
	EXEC sp_executesql @sql_wo;
END

-- Backfill SyncJobs similarly（仅当 DeviceCode 列存在时）
IF COL_LENGTH('dbo.SyncJobs','DeviceCode') IS NOT NULL
BEGIN
	DECLARE @sql_sj NVARCHAR(MAX) = N'
		UPDATE S
		SET EquipmentNumber = PE.Number
		FROM dbo.SyncJobs S
		INNER JOIN dbo.Devices D ON S.DeviceCode = D.DeviceCode
		INNER JOIN dbo.ProcessEquipments PE ON D.ProcessEquipId = PE.Id
		WHERE S.EquipmentNumber IS NULL AND S.DeviceCode IS NOT NULL AND D.ProcessEquipId IS NOT NULL AND PE.Number IS NOT NULL;
	';
	EXEC sp_executesql @sql_sj;
END

-- Create indexes to support equipment-scoped queries. Use IF NOT EXISTS checks to be idempotent.
IF NOT EXISTS (SELECT 1 FROM sys.indexes i JOIN sys.objects o ON i.object_id = o.object_id WHERE o.name = 'WorkOrders' AND i.name = 'IX_WorkOrders_EquipmentNumber')
BEGIN
	CREATE INDEX IX_WorkOrders_EquipmentNumber ON dbo.WorkOrders(EquipmentNumber);
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes i JOIN sys.objects o ON i.object_id = o.object_id WHERE o.name = 'SyncJobs' AND i.name = 'IX_SyncJobs_EquipmentNumber_Doc_Version')
BEGIN
	CREATE INDEX IX_SyncJobs_EquipmentNumber_Doc_Version ON dbo.SyncJobs(EquipmentNumber, DocumentId, Version);
END

-- Optional: update existing SyncJobs that target a specific Path/FilePath by joining DocumentVersion -> DocumentId
-- (Not performed automatically here to avoid unexpected path matching). If needed, run an admin script to fill EquipmentNumber for path-based jobs.

-- End of migration

