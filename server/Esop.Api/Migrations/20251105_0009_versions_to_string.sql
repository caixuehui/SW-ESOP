-- 迁移：将版本号相关字段改为 NVARCHAR(64)
SET NOCOUNT ON;

-- DocumentVersions.Version: int -> nvarchar(64)
IF EXISTS (
    SELECT 1 FROM sys.columns c
    JOIN sys.objects o ON c.object_id=o.object_id
    JOIN sys.types t ON c.user_type_id=t.user_type_id
    WHERE o.name='DocumentVersions' AND c.name='Version' AND t.name<>'nvarchar'
)
BEGIN
    -- 删除依赖索引（若存在）
    IF EXISTS (
        SELECT 1 FROM sys.indexes i JOIN sys.objects o ON i.object_id=o.object_id
        WHERE o.name='DocumentVersions' AND i.name='UX_DocVer_Doc_Version'
    )
    BEGIN
        DROP INDEX UX_DocVer_Doc_Version ON dbo.DocumentVersions;
    END

    ALTER TABLE dbo.DocumentVersions ALTER COLUMN Version NVARCHAR(64) NOT NULL;

    -- 重建唯一索引
    CREATE UNIQUE INDEX UX_DocVer_Doc_Version ON dbo.DocumentVersions(DocumentId, Version);
END

-- Documents.CurrentVersion: int -> nvarchar(64)
IF EXISTS (
    SELECT 1 FROM sys.columns c
    JOIN sys.objects o ON c.object_id=o.object_id
    JOIN sys.types t ON c.user_type_id=t.user_type_id
    WHERE o.name='Documents' AND c.name='CurrentVersion' AND t.name<>'nvarchar'
)
BEGIN
    ALTER TABLE dbo.Documents ALTER COLUMN CurrentVersion NVARCHAR(64) NOT NULL;
END

-- WorkOrderDocuments.VersionRequired: int -> nvarchar(64)
IF EXISTS (
    SELECT 1 FROM sys.columns c
    JOIN sys.objects o ON c.object_id=o.object_id
    JOIN sys.types t ON c.user_type_id=t.user_type_id
    WHERE o.name='WorkOrderDocuments' AND c.name='VersionRequired' AND t.name<>'nvarchar'
)
BEGIN
    ALTER TABLE dbo.WorkOrderDocuments ALTER COLUMN VersionRequired NVARCHAR(64) NULL;
END

-- SyncJobs.Version: int -> nvarchar(64)
IF EXISTS (
    SELECT 1 FROM sys.columns c
    JOIN sys.objects o ON c.object_id=o.object_id
    JOIN sys.types t ON c.user_type_id=t.user_type_id
    WHERE o.name='SyncJobs' AND c.name='Version' AND t.name<>'nvarchar'
)
BEGIN
    -- 删除依赖索引（若存在）
    IF EXISTS (
        SELECT 1 FROM sys.indexes WHERE name='IX_SyncJobs_Device_Doc_Ver' AND object_id=OBJECT_ID('dbo.SyncJobs')
    )
    BEGIN
        DROP INDEX IX_SyncJobs_Device_Doc_Ver ON dbo.SyncJobs;
    END

    ALTER TABLE dbo.SyncJobs ALTER COLUMN Version NVARCHAR(64) NULL;

    -- 重建索引（与 20251103_0006 中一致）
    CREATE NONCLUSTERED INDEX IX_SyncJobs_Device_Doc_Ver ON dbo.SyncJobs(DeviceCode, DocumentId, Version) INCLUDE(Status, Path);
END
