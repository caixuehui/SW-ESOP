-- 为 ProcessEquipments.Number 添加全局唯一（过滤软删除）索引
IF OBJECT_ID('dbo.ProcessEquipments','U') IS NULL RETURN;

-- 删除可能存在的旧唯一索引（命名占位，若不存在则忽略）
IF EXISTS (
    SELECT 1 FROM sys.indexes i JOIN sys.objects o ON i.object_id=o.object_id
    WHERE o.name='ProcessEquipments' AND i.name='UX_ProcessEquipments_Number_Active'
)
BEGIN
    DROP INDEX UX_ProcessEquipments_Number_Active ON dbo.ProcessEquipments;
END

-- 创建过滤唯一索引：仅对未软删除的数据强制唯一
CREATE UNIQUE INDEX UX_ProcessEquipments_Number_Active
ON dbo.ProcessEquipments(Number)
WHERE IsDeleted = 0;

-- 保留非唯一的 (ProcessType, Number) 辅助查询索引（若缺失则创建）
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes i JOIN sys.objects o ON i.object_id=o.object_id
    WHERE o.name='ProcessEquipments' AND i.name='IX_ProcessEquipments_Process_Number'
)
BEGIN
    CREATE INDEX IX_ProcessEquipments_Process_Number ON dbo.ProcessEquipments(ProcessType, Number);
END
