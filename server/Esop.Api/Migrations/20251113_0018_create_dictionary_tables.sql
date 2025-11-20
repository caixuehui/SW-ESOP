-- 创建数据字典相关表
-- DictionaryCategory 表
IF OBJECT_ID('dbo.DictionaryCategory','U') IS NULL
BEGIN
    CREATE TABLE [dbo].[DictionaryCategory] (
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWSEQUENTIALID(),
        [CategoryCode] [nvarchar](50) NOT NULL,
        [CategoryName] [nvarchar](100) NOT NULL,
        [Description] [nvarchar](500) NULL,
        [IsEnabled] [bit] NOT NULL DEFAULT 1,
        [SortOrder] [int] NOT NULL DEFAULT 0,
        [Remark] [nvarchar](500) NULL,
        [CreatedBy] [nvarchar](100) NULL,
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        [UpdatedBy] [nvarchar](100) NULL,
        [UpdatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        [IsDeleted] [bit] NOT NULL DEFAULT 0,
        CONSTRAINT [PK_DictionaryCategory] PRIMARY KEY ([Id])
    );
    
    -- 创建唯一索引
    CREATE UNIQUE NONCLUSTERED INDEX [IX_DictionaryCategory_CategoryCode] ON [dbo].[DictionaryCategory] ([CategoryCode]) WHERE [IsDeleted] = 0;
    
    PRINT 'Created table DictionaryCategory';
END
ELSE
BEGIN
    PRINT 'Table DictionaryCategory already exists';
END

-- Dictionary 表
IF OBJECT_ID('dbo.Dictionary','U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Dictionary] (
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWSEQUENTIALID(),
        [CategoryId] [uniqueidentifier] NOT NULL,
        [DictCode] [nvarchar](50) NOT NULL,
        [DictName] [nvarchar](100) NOT NULL,
        [DictValue] [nvarchar](500) NULL,
        [Description] [nvarchar](500) NULL,
        [IsEnabled] [bit] NOT NULL DEFAULT 1,
        [SortOrder] [int] NOT NULL DEFAULT 0,
        [Remark] [nvarchar](500) NULL,
        [CreatedBy] [nvarchar](100) NULL,
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        [UpdatedBy] [nvarchar](100) NULL,
        [UpdatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        [IsDeleted] [bit] NOT NULL DEFAULT 0,
        CONSTRAINT [PK_Dictionary] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Dictionary_DictionaryCategory] FOREIGN KEY ([CategoryId]) REFERENCES [DictionaryCategory]([Id])
    );
    
    -- 创建索引
    CREATE NONCLUSTERED INDEX [IX_Dictionary_CategoryId] ON [dbo].[Dictionary] ([CategoryId]);
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Dictionary_CategoryId_DictCode] ON [dbo].[Dictionary] ([CategoryId], [DictCode]) WHERE [IsDeleted] = 0;
    
    PRINT 'Created table Dictionary';
END
ELSE
BEGIN
    PRINT 'Table Dictionary already exists';
END

-- 插入一些测试数据
INSERT INTO [dbo].[DictionaryCategory] ([Id], [CategoryCode], [CategoryName], [Description], [SortOrder])
SELECT NEWID(), 'SYSTEM_STATUS', '系统状态', '系统运行状态字典', 1
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[DictionaryCategory] WHERE [CategoryCode] = 'SYSTEM_STATUS');

INSERT INTO [dbo].[DictionaryCategory] ([Id], [CategoryCode], [CategoryName], [Description], [SortOrder])
SELECT NEWID(), 'DOCUMENT_TYPE', '文档类型', '文档类型字典', 2
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[DictionaryCategory] WHERE [CategoryCode] = 'DOCUMENT_TYPE');

PRINT 'Inserted sample dictionary categories';