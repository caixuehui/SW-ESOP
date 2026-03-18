-- 创建权限管理系统相关表
-- Users 表
IF OBJECT_ID('dbo.Users','U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Users] (
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWSEQUENTIALID(),
        [UserName] [nvarchar](50) NOT NULL,
        [PasswordHash] [nvarchar](256) NOT NULL,
        [Email] [nvarchar](100) NULL,
        [PhoneNumber] [nvarchar](20) NULL,
        [RealName] [nvarchar](50) NOT NULL,
        [Avatar] [nvarchar](500) NULL,
        [DepartmentId] [uniqueidentifier] NULL,
        [Position] [nvarchar](50) NULL,
        [IsActive] [bit] NOT NULL DEFAULT 1,
        [IsLocked] [bit] NOT NULL DEFAULT 0,
        [LockoutEnd] [datetime2](7) NULL,
        [AccessFailedCount] [int] NOT NULL DEFAULT 0,
        [LastLoginTime] [datetime2](7) NULL,
        [LastLoginIp] [nvarchar](50) NULL,
        
        -- 通用审计字段
        [IsDeleted] [bit] NOT NULL DEFAULT 0,
        [Remark] [nvarchar](500) NULL,
        [CreatedBy] [nvarchar](64) NOT NULL,
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        [UpdatedBy] [nvarchar](64) NOT NULL,
        [UpdatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
    );
    
    -- 创建唯一索引
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Users_UserName] ON [dbo].[Users] ([UserName]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_Users_Email] ON [dbo].[Users] ([Email]) WHERE [IsDeleted] = 0 AND [Email] IS NOT NULL;
    
    PRINT 'Created table Users';
END
ELSE
BEGIN
    PRINT 'Table Users already exists';
END

-- Departments 表
IF OBJECT_ID('dbo.Departments','U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Departments] (
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWSEQUENTIALID(),
        [DepartmentCode] [nvarchar](50) NOT NULL,
        [DepartmentName] [nvarchar](100) NOT NULL,
        [ParentId] [uniqueidentifier] NULL,
        [SortOrder] [int] NOT NULL DEFAULT 0,
        [Level] [int] NOT NULL DEFAULT 1,
        [Path] [nvarchar](500) NULL,
        [IsEnabled] [bit] NOT NULL DEFAULT 1,
        
        -- 通用审计字段
        [IsDeleted] [bit] NOT NULL DEFAULT 0,
        [Remark] [nvarchar](500) NULL,
        [CreatedBy] [nvarchar](64) NOT NULL,
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        [UpdatedBy] [nvarchar](64) NOT NULL,
        [UpdatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        
        CONSTRAINT [PK_Departments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Departments_Parent] FOREIGN KEY ([ParentId]) REFERENCES [Departments]([Id])
    );
    
    -- 创建索引
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Departments_Code] ON [dbo].[Departments] ([DepartmentCode]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_Departments_ParentId] ON [dbo].[Departments] ([ParentId]) WHERE [IsDeleted] = 0;
    
    PRINT 'Created table Departments';
END
ELSE
BEGIN
    PRINT 'Table Departments already exists';
END

-- 添加Users表的DepartmentId外键约束
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS WHERE CONSTRAINT_NAME = 'FK_Users_Departments')
BEGIN
    ALTER TABLE [dbo].[Users] ADD CONSTRAINT [FK_Users_Departments] FOREIGN KEY ([DepartmentId]) REFERENCES [Departments]([Id]);
    PRINT 'Added foreign key constraint FK_Users_Departments';
END

-- Menus 表
IF OBJECT_ID('dbo.Menus','U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Menus] (
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWSEQUENTIALID(),
        [MenuCode] [nvarchar](50) NOT NULL,
        [MenuName] [nvarchar](100) NOT NULL,
        [ParentId] [uniqueidentifier] NULL,
        [MenuType] [int] NOT NULL DEFAULT 1,
        [RoutePath] [nvarchar](200) NULL,
        [ComponentPath] [nvarchar](200) NULL,
        [Icon] [nvarchar](100) NULL,
        [SortOrder] [int] NOT NULL DEFAULT 0,
        [Level] [int] NOT NULL DEFAULT 1,
        [Path] [nvarchar](500) NULL,
        [IsVisible] [bit] NOT NULL DEFAULT 1,
        [IsEnabled] [bit] NOT NULL DEFAULT 1,
        
        -- 通用审计字段
        [IsDeleted] [bit] NOT NULL DEFAULT 0,
        [Remark] [nvarchar](500) NULL,
        [CreatedBy] [nvarchar](64) NOT NULL,
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        [UpdatedBy] [nvarchar](64) NOT NULL,
        [UpdatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        
        CONSTRAINT [PK_Menus] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Menus_Parent] FOREIGN KEY ([ParentId]) REFERENCES [Menus]([Id])
    );
    
    -- 创建索引
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Menus_Code] ON [dbo].[Menus] ([MenuCode]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_Menus_ParentId] ON [dbo].[Menus] ([ParentId]) WHERE [IsDeleted] = 0;
    
    PRINT 'Created table Menus';
END
ELSE
BEGIN
    PRINT 'Table Menus already exists';
END

-- Roles 表
IF OBJECT_ID('dbo.Roles','U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Roles] (
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWSEQUENTIALID(),
        [RoleCode] [nvarchar](50) NOT NULL,
        [RoleName] [nvarchar](100) NOT NULL,
        [RoleType] [int] NOT NULL DEFAULT 1,
        [Description] [nvarchar](500) NULL,
        [IsEnabled] [bit] NOT NULL DEFAULT 1,
        
        -- 通用审计字段
        [IsDeleted] [bit] NOT NULL DEFAULT 0,
        [Remark] [nvarchar](500) NULL,
        [CreatedBy] [nvarchar](64) NOT NULL,
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        [UpdatedBy] [nvarchar](64) NOT NULL,
        [UpdatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        
        CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
    );
    
    -- 创建索引
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Roles_Code] ON [dbo].[Roles] ([RoleCode]) WHERE [IsDeleted] = 0;
    
    PRINT 'Created table Roles';
END
ELSE
BEGIN
    PRINT 'Table Roles already exists';
END

-- Permissions 表
IF OBJECT_ID('dbo.Permissions','U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Permissions] (
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWSEQUENTIALID(),
        [PermissionCode] [nvarchar](100) NOT NULL,
        [PermissionName] [nvarchar](100) NOT NULL,
        [PermissionType] [int] NOT NULL DEFAULT 1,
        [MenuId] [uniqueidentifier] NULL,
        [Action] [nvarchar](50) NULL,
        [Resource] [nvarchar](200) NULL,
        [Description] [nvarchar](500) NULL,
        [IsEnabled] [bit] NOT NULL DEFAULT 1,
        
        -- 通用审计字段
        [IsDeleted] [bit] NOT NULL DEFAULT 0,
        [Remark] [nvarchar](500) NULL,
        [CreatedBy] [nvarchar](64) NOT NULL,
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        [UpdatedBy] [nvarchar](64) NOT NULL,
        [UpdatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        
        CONSTRAINT [PK_Permissions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Permissions_Menus] FOREIGN KEY ([MenuId]) REFERENCES [Menus]([Id])
    );
    
    -- 创建索引
    CREATE UNIQUE NONCLUSTERED INDEX [IX_Permissions_Code] ON [dbo].[Permissions] ([PermissionCode]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_Permissions_MenuId] ON [dbo].[Permissions] ([MenuId]) WHERE [IsDeleted] = 0;
    
    PRINT 'Created table Permissions';
END
ELSE
BEGIN
    PRINT 'Table Permissions already exists';
END

-- UserRoles 表
IF OBJECT_ID('dbo.UserRoles','U') IS NULL
BEGIN
    CREATE TABLE [dbo].[UserRoles] (
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWSEQUENTIALID(),
        [UserId] [uniqueidentifier] NOT NULL,
        [RoleId] [uniqueidentifier] NOT NULL,
        
        -- 通用审计字段
        [IsDeleted] [bit] NOT NULL DEFAULT 0,
        [Remark] [nvarchar](500) NULL,
        [CreatedBy] [nvarchar](64) NOT NULL,
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        [UpdatedBy] [nvarchar](64) NOT NULL,
        [UpdatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        
        CONSTRAINT [PK_UserRoles] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_UserRoles_Users] FOREIGN KEY ([UserId]) REFERENCES [Users]([Id]),
        CONSTRAINT [FK_UserRoles_Roles] FOREIGN KEY ([RoleId]) REFERENCES [Roles]([Id]),
        CONSTRAINT [UK_UserRoles_User_Role] UNIQUE ([UserId], [RoleId])
    );
    
    -- 创建索引
    CREATE INDEX [IX_UserRoles_UserId] ON [dbo].[UserRoles] ([UserId]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_UserRoles_RoleId] ON [dbo].[UserRoles] ([RoleId]) WHERE [IsDeleted] = 0;
    
    PRINT 'Created table UserRoles';
END
ELSE
BEGIN
    PRINT 'Table UserRoles already exists';
END

-- RolePermissions 表
IF OBJECT_ID('dbo.RolePermissions','U') IS NULL
BEGIN
    CREATE TABLE [dbo].[RolePermissions] (
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWSEQUENTIALID(),
        [RoleId] [uniqueidentifier] NOT NULL,
        [PermissionId] [uniqueidentifier] NOT NULL,
        
        -- 通用审计字段
        [IsDeleted] [bit] NOT NULL DEFAULT 0,
        [Remark] [nvarchar](500) NULL,
        [CreatedBy] [nvarchar](64) NOT NULL,
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        [UpdatedBy] [nvarchar](64) NOT NULL,
        [UpdatedAt] [datetime2](7) NOT NULL DEFAULT SYSUTCDATETIME(),
        
        CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RolePermissions_Roles] FOREIGN KEY ([RoleId]) REFERENCES [Roles]([Id]),
        CONSTRAINT [FK_RolePermissions_Permissions] FOREIGN KEY ([PermissionId]) REFERENCES [Permissions]([Id]),
        CONSTRAINT [UK_RolePermissions_Role_Permission] UNIQUE ([RoleId], [PermissionId])
    );
    
    -- 创建索引
    CREATE INDEX [IX_RolePermissions_RoleId] ON [dbo].[RolePermissions] ([RoleId]) WHERE [IsDeleted] = 0;
    CREATE INDEX [IX_RolePermissions_PermissionId] ON [dbo].[RolePermissions] ([PermissionId]) WHERE [IsDeleted] = 0;
    
    PRINT 'Created table RolePermissions';
END
ELSE
BEGIN
    PRINT 'Table RolePermissions already exists';
END

-- 插入初始数据
PRINT 'Inserting initial data...';

-- 插入超级管理员角色
IF NOT EXISTS (SELECT 1 FROM [dbo].[Roles] WHERE [RoleCode] = 'SUPER_ADMIN')
BEGIN
    INSERT INTO [dbo].[Roles] ([Id], [RoleCode], [RoleName], [RoleType], [Description], [CreatedBy], [UpdatedBy])
    VALUES (NEWID(), 'SUPER_ADMIN', '超级管理员', 1, '系统超级管理员，拥有所有权限', 'system', 'system');
    PRINT 'Inserted SUPER_ADMIN role';
END

-- 插入管理员角色
IF NOT EXISTS (SELECT 1 FROM [dbo].[Roles] WHERE [RoleCode] = 'ADMIN')
BEGIN
    INSERT INTO [dbo].[Roles] ([Id], [RoleCode], [RoleName], [RoleType], [Description], [CreatedBy], [UpdatedBy])
    VALUES (NEWID(), 'ADMIN', '管理员', 1, '系统管理员', 'system', 'system');
    PRINT 'Inserted ADMIN role';
END

-- 插入普通用户角色
IF NOT EXISTS (SELECT 1 FROM [dbo].[Roles] WHERE [RoleCode] = 'USER')
BEGIN
    INSERT INTO [dbo].[Roles] ([Id], [RoleCode], [RoleName], [RoleType], [Description], [CreatedBy], [UpdatedBy])
    VALUES (NEWID(), 'USER', '普通用户', 1, '普通系统用户', 'system', 'system');
    PRINT 'Inserted USER role';
END

PRINT 'Permission system tables created successfully!';