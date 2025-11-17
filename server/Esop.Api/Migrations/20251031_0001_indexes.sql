-- 安全建索引（若不存在）

-- Documents(DocType, Code) 唯一
IF OBJECT_ID('dbo.Documents','U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes i
    JOIN sys.objects o ON i.object_id = o.object_id
    WHERE o.name = 'Documents' AND i.name = 'UX_Documents_Code_Type'
)
BEGIN
    CREATE UNIQUE INDEX UX_Documents_Code_Type ON dbo.Documents(DocType, Code);
END

-- DocumentVersions(DocumentId, Version) 唯一
IF OBJECT_ID('dbo.DocumentVersions','U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes i
    JOIN sys.objects o ON i.object_id = o.object_id
    WHERE o.name = 'DocumentVersions' AND i.name = 'UX_DocVer_Doc_Version'
)
BEGIN
    CREATE UNIQUE INDEX UX_DocVer_Doc_Version ON dbo.DocumentVersions(DocumentId, Version);
END

-- DocumentVersions(DocumentId) 普通索引
IF OBJECT_ID('dbo.DocumentVersions','U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes i
    JOIN sys.objects o ON i.object_id = o.object_id
    WHERE o.name = 'DocumentVersions' AND i.name = 'IX_DocVer_Doc'
)
BEGIN
    CREATE INDEX IX_DocVer_Doc ON dbo.DocumentVersions(DocumentId);
END

-- ProcessEquipments(ProcessType, Number)
IF OBJECT_ID('dbo.ProcessEquipments','U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes i
    JOIN sys.objects o ON i.object_id = o.object_id
    WHERE o.name = 'ProcessEquipments' AND i.name = 'IX_ProcessEquipments_Process_Number'
)
BEGIN
    CREATE INDEX IX_ProcessEquipments_Process_Number ON dbo.ProcessEquipments(ProcessType, Number);
END

-- WorkOrders(DeviceCode, ScheduleTime DESC) - 仅当列存在时创建（新库已移除 DeviceCode）
IF OBJECT_ID('dbo.WorkOrders','U') IS NOT NULL
AND COL_LENGTH('dbo.WorkOrders','DeviceCode') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes i
    JOIN sys.objects o ON i.object_id = o.object_id
    WHERE o.name = 'WorkOrders' AND i.name = 'IX_WorkOrders_Device_Schedule'
)
BEGIN
    CREATE INDEX IX_WorkOrders_Device_Schedule ON dbo.WorkOrders(DeviceCode, ScheduleTime DESC);
END
