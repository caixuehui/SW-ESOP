-- 为 SyncJobs 增加设备与文档维度字段（幂等）
SET NOCOUNT ON;

IF COL_LENGTH('dbo.SyncJobs', 'DeviceCode') IS NULL
    ALTER TABLE dbo.SyncJobs ADD DeviceCode NVARCHAR(64) NULL;
IF COL_LENGTH('dbo.SyncJobs', 'DocumentId') IS NULL
    ALTER TABLE dbo.SyncJobs ADD DocumentId UNIQUEIDENTIFIER NULL;
IF COL_LENGTH('dbo.SyncJobs', 'Version') IS NULL
    ALTER TABLE dbo.SyncJobs ADD Version INT NULL;

-- 索引（设备 + 文档 + 版本）
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_SyncJobs_Device_Doc_Ver' AND object_id=OBJECT_ID('dbo.SyncJobs'))
    CREATE NONCLUSTERED INDEX IX_SyncJobs_Device_Doc_Ver ON dbo.SyncJobs(DeviceCode, DocumentId, Version) INCLUDE(Status, Path);
