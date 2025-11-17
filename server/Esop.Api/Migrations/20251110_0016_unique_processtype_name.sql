-- 为 ProcessTypes.Name 添加过滤唯一索引（IsDeleted=0）
IF OBJECT_ID('dbo.ProcessTypes','U') IS NULL RETURN;

IF EXISTS (
  SELECT 1 FROM sys.indexes i JOIN sys.objects o ON i.object_id=o.object_id
  WHERE o.name='ProcessTypes' AND i.name='UX_ProcessTypes_Name_Active'
)
BEGIN
  DROP INDEX UX_ProcessTypes_Name_Active ON dbo.ProcessTypes;
END

CREATE UNIQUE INDEX UX_ProcessTypes_Name_Active
ON dbo.ProcessTypes(Name)
WHERE IsDeleted = 0;
