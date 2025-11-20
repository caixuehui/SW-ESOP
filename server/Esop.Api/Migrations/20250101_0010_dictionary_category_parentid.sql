-- 为DictionaryCategory表添加ParentId字段，用于构建树形分类结构
IF OBJECT_ID('dbo.DictionaryCategory', 'U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.columns 
    WHERE object_id = OBJECT_ID('dbo.DictionaryCategory') 
    AND name = 'ParentId'
)
BEGIN
    ALTER TABLE dbo.DictionaryCategory 
    ADD ParentId UNIQUEIDENTIFIER NULL;
    
    -- 添加外键约束（可选，确保父级分类存在）
    IF NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys 
        WHERE parent_object_id = OBJECT_ID('dbo.DictionaryCategory') 
        AND name = 'FK_DictionaryCategory_Parent'
    )
    BEGIN
        ALTER TABLE dbo.DictionaryCategory
        ADD CONSTRAINT FK_DictionaryCategory_Parent 
        FOREIGN KEY (ParentId) REFERENCES dbo.DictionaryCategory(Id);
    END
    
    PRINT '已成功为DictionaryCategory表添加ParentId字段';
END
ELSE
BEGIN
    PRINT 'DictionaryCategory表不存在或已包含ParentId字段';
END