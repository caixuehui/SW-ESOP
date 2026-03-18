# ESOP权限管理系统数据库设计

## 1. 数据库设计原则

### 1.1 设计原则
- **一致性**: 遵循现有数据库设计规范
- **扩展性**: 支持未来功能扩展
- **性能**: 合理使用索引和分区
- **安全性**: 敏感数据加密存储

### 1.2 命名规范
- 表名: 使用英文复数形式，如 `Users`
- 字段名: 使用帕斯卡命名法，如 `UserName`
- 外键: `ParentId`, `RoleId` 等
- 审计字段: 与现有表保持一致

## 2. 核心表结构设计

### 2.1 用户表 (Users)
```sql
CREATE TABLE Users (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    UserName NVARCHAR(50) NOT NULL UNIQUE,           -- 用户名
    PasswordHash NVARCHAR(256) NOT NULL,             -- 密码哈希
    Email NVARCHAR(100),                             -- 邮箱
    PhoneNumber NVARCHAR(20),                        -- 手机号
    RealName NVARCHAR(50) NOT NULL,                  -- 真实姓名
    Avatar NVARCHAR(500),                            -- 头像URL
    DepartmentId UNIQUEIDENTIFIER,                   -- 所属部门
    Position NVARCHAR(50),                           -- 职位
    IsActive BIT NOT NULL DEFAULT 1,                 -- 是否激活
    IsLocked BIT NOT NULL DEFAULT 0,                 -- 是否锁定
    LockoutEnd DATETIME2,                            -- 锁定结束时间
    AccessFailedCount INT NOT NULL DEFAULT 0,        -- 登录失败次数
    LastLoginTime DATETIME2,                         -- 最后登录时间
    LastLoginIp NVARCHAR(50),                        -- 最后登录IP
    
    -- 通用审计字段
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500),
    CreatedBy NVARCHAR(64) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy NVARCHAR(64) NOT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    
    CONSTRAINT FK_Users_Departments FOREIGN KEY (DepartmentId) REFERENCES Departments(Id)
);

-- 索引
CREATE UNIQUE INDEX IX_Users_UserName ON Users(UserName) WHERE IsDeleted = 0;
CREATE INDEX IX_Users_DepartmentId ON Users(DepartmentId) WHERE IsDeleted = 0;
CREATE INDEX IX_Users_Email ON Users(Email) WHERE IsDeleted = 0 AND Email IS NOT NULL;
```

### 2.2 部门表 (Departments)
```sql
CREATE TABLE Departments (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    DepartmentCode NVARCHAR(50) NOT NULL UNIQUE,     -- 部门编码
    DepartmentName NVARCHAR(100) NOT NULL,           -- 部门名称
    ParentId UNIQUEIDENTIFIER,                       -- 上级部门
    SortOrder INT NOT NULL DEFAULT 0,                -- 排序
    Level INT NOT NULL DEFAULT 1,                    -- 层级
    Path NVARCHAR(500),                              -- 部门路径
    IsEnabled BIT NOT NULL DEFAULT 1,                -- 是否启用
    
    -- 通用审计字段
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500),
    CreatedBy NVARCHAR(64) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy NVARCHAR(64) NOT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    
    CONSTRAINT FK_Departments_Parent FOREIGN KEY (ParentId) REFERENCES Departments(Id)
);

-- 索引
CREATE UNIQUE INDEX IX_Departments_Code ON Departments(DepartmentCode) WHERE IsDeleted = 0;
CREATE INDEX IX_Departments_ParentId ON Departments(ParentId) WHERE IsDeleted = 0;
CREATE INDEX IX_Departments_Path ON Departments(Path) WHERE IsDeleted = 0;
```

### 2.3 菜单表 (Menus)
```sql
CREATE TABLE Menus (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    MenuCode NVARCHAR(50) NOT NULL UNIQUE,           -- 菜单编码
    MenuName NVARCHAR(100) NOT NULL,                 -- 菜单名称
    ParentId UNIQUEIDENTIFIER,                       -- 上级菜单
    MenuType INT NOT NULL DEFAULT 1,                 -- 菜单类型(1:菜单 2:按钮 3:接口)
    RoutePath NVARCHAR(200),                         -- 路由路径
    ComponentPath NVARCHAR(200),                     -- 组件路径
    Icon NVARCHAR(100),                              -- 图标
    SortOrder INT NOT NULL DEFAULT 0,                -- 排序
    Level INT NOT NULL DEFAULT 1,                    -- 层级
    Path NVARCHAR(500),                              -- 菜单路径
    IsVisible BIT NOT NULL DEFAULT 1,                -- 是否可见
    IsEnabled BIT NOT NULL DEFAULT 1,                -- 是否启用
    
    -- 通用审计字段
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500),
    CreatedBy NVARCHAR(64) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy NVARCHAR(64) NOT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    
    CONSTRAINT FK_Menus_Parent FOREIGN KEY (ParentId) REFERENCES Menus(Id)
);

-- 索引
CREATE UNIQUE INDEX IX_Menus_Code ON Menus(MenuCode) WHERE IsDeleted = 0;
CREATE INDEX IX_Menus_ParentId ON Menus(ParentId) WHERE IsDeleted = 0;
CREATE INDEX IX_Menus_Path ON Menus(Path) WHERE IsDeleted = 0;
CREATE INDEX IX_Menus_SortOrder ON Menus(SortOrder) WHERE IsDeleted = 0;
```

### 2.4 角色表 (Roles)
```sql
CREATE TABLE Roles (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    RoleCode NVARCHAR(50) NOT NULL UNIQUE,           -- 角色编码
    RoleName NVARCHAR(100) NOT NULL,                 -- 角色名称
    RoleType INT NOT NULL DEFAULT 1,                 -- 角色类型(1:系统角色 2:自定义角色)
    Description NVARCHAR(500),                       -- 角色描述
    IsEnabled BIT NOT NULL DEFAULT 1,                -- 是否启用
    
    -- 通用审计字段
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500),
    CreatedBy NVARCHAR(64) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy NVARCHAR(64) NOT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE()
);

-- 索引
CREATE UNIQUE INDEX IX_Roles_Code ON Roles(RoleCode) WHERE IsDeleted = 0;
```

### 2.5 权限表 (Permissions)
```sql
CREATE TABLE Permissions (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    PermissionCode NVARCHAR(100) NOT NULL UNIQUE,    -- 权限编码
    PermissionName NVARCHAR(100) NOT NULL,           -- 权限名称
    PermissionType INT NOT NULL DEFAULT 1,           -- 权限类型(1:菜单 2:按钮 3:接口)
    MenuId UNIQUEIDENTIFIER,                         -- 关联菜单
    Action NVARCHAR(50),                             -- 操作类型
    Resource NVARCHAR(200),                          -- 资源标识
    Description NVARCHAR(500),                       -- 权限描述
    IsEnabled BIT NOT NULL DEFAULT 1,                -- 是否启用
    
    -- 通用审计字段
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500),
    CreatedBy NVARCHAR(64) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy NVARCHAR(64) NOT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    
    CONSTRAINT FK_Permissions_Menus FOREIGN KEY (MenuId) REFERENCES Menus(Id)
);

-- 索引
CREATE UNIQUE INDEX IX_Permissions_Code ON Permissions(PermissionCode) WHERE IsDeleted = 0;
CREATE INDEX IX_Permissions_MenuId ON Permissions(MenuId) WHERE IsDeleted = 0;
CREATE INDEX IX_Permissions_Type ON Permissions(PermissionType) WHERE IsDeleted = 0;
```

## 3. 关系表设计

### 3.1 用户角色关系表 (UserRoles)
```sql
CREATE TABLE UserRoles (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    UserId UNIQUEIDENTIFIER NOT NULL,                -- 用户ID
    RoleId UNIQUEIDENTIFIER NOT NULL,                -- 角色ID
    
    -- 通用审计字段
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500),
    CreatedBy NVARCHAR(64) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy NVARCHAR(64) NOT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    
    CONSTRAINT FK_UserRoles_Users FOREIGN KEY (UserId) REFERENCES Users(Id),
    CONSTRAINT FK_UserRoles_Roles FOREIGN KEY (RoleId) REFERENCES Roles(Id),
    CONSTRAINT UK_UserRoles_User_Role UNIQUE (UserId, RoleId)
);

-- 索引
CREATE INDEX IX_UserRoles_UserId ON UserRoles(UserId) WHERE IsDeleted = 0;
CREATE INDEX IX_UserRoles_RoleId ON UserRoles(RoleId) WHERE IsDeleted = 0;
```

### 3.2 角色权限关系表 (RolePermissions)
```sql
CREATE TABLE RolePermissions (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    RoleId UNIQUEIDENTIFIER NOT NULL,                -- 角色ID
    PermissionId UNIQUEIDENTIFIER NOT NULL,          -- 权限ID
    
    -- 通用审计字段
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500),
    CreatedBy NVARCHAR(64) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy NVARCHAR(64) NOT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    
    CONSTRAINT FK_RolePermissions_Roles FOREIGN KEY (RoleId) REFERENCES Roles(Id),
    CONSTRAINT FK_RolePermissions_Permissions FOREIGN KEY (PermissionId) REFERENCES Permissions(Id),
    CONSTRAINT UK_RolePermissions_Role_Permission UNIQUE (RoleId, PermissionId)
);

-- 索引
CREATE INDEX IX_RolePermissions_RoleId ON RolePermissions(RoleId) WHERE IsDeleted = 0;
CREATE INDEX IX_RolePermissions_PermissionId ON RolePermissions(PermissionId) WHERE IsDeleted = 0;
```

## 4. 扩展表设计

### 4.1 登录日志表 (LoginLogs)
```sql
CREATE TABLE LoginLogs (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    UserId UNIQUEIDENTIFIER NOT NULL,                -- 用户ID
    LoginTime DATETIME2 NOT NULL DEFAULT GETDATE(),  -- 登录时间
    LoginIp NVARCHAR(50),                            -- 登录IP
    UserAgent NVARCHAR(500),                         -- 用户代理
    LoginResult BIT NOT NULL,                        -- 登录结果
    FailureReason NVARCHAR(200),                     -- 失败原因
    
    -- 通用审计字段
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500),
    CreatedBy NVARCHAR(64) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy NVARCHAR(64) NOT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    
    CONSTRAINT FK_LoginLogs_Users FOREIGN KEY (UserId) REFERENCES Users(Id)
);

-- 索引
CREATE INDEX IX_LoginLogs_UserId ON LoginLogs(UserId) WHERE IsDeleted = 0;
CREATE INDEX IX_LoginLogs_LoginTime ON LoginLogs(LoginTime) WHERE IsDeleted = 0;
```

### 4.2 操作日志表 (OperationLogs)
```sql
CREATE TABLE OperationLogs (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    UserId UNIQUEIDENTIFIER NOT NULL,                -- 用户ID
    OperationTime DATETIME2 NOT NULL DEFAULT GETDATE(), -- 操作时间
    OperationType NVARCHAR(50) NOT NULL,             -- 操作类型
    OperationTarget NVARCHAR(200) NOT NULL,          -- 操作目标
    OperationDetail NVARCHAR(MAX),                   -- 操作详情
    IpAddress NVARCHAR(50),                          -- IP地址
    UserAgent NVARCHAR(500),                         -- 用户代理
    IsSuccess BIT NOT NULL,                          -- 是否成功
    ErrorMessage NVARCHAR(1000),                     -- 错误信息
    
    -- 通用审计字段
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500),
    CreatedBy NVARCHAR(64) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy NVARCHAR(64) NOT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    
    CONSTRAINT FK_OperationLogs_Users FOREIGN KEY (UserId) REFERENCES Users(Id)
);

-- 索引
CREATE INDEX IX_OperationLogs_UserId ON OperationLogs(UserId) WHERE IsDeleted = 0;
CREATE INDEX IX_OperationLogs_OperationTime ON OperationLogs(OperationTime) WHERE IsDeleted = 0;
CREATE INDEX IX_OperationLogs_OperationType ON OperationLogs(OperationType) WHERE IsDeleted = 0;
```

## 5. 数据字典

### 5.1 菜单类型字典
```sql
-- 菜单类型: 1-菜单, 2-按钮, 3-接口
```

### 5.2 权限类型字典
```sql
-- 权限类型: 1-菜单权限, 2-按钮权限, 3-接口权限
```

### 5.3 角色类型字典
```sql
-- 角色类型: 1-系统角色, 2-自定义角色
```

## 6. 初始化数据

### 6.1 默认角色
```sql
INSERT INTO Roles (Id, RoleCode, RoleName, RoleType, Description, IsEnabled, CreatedBy, UpdatedBy)
VALUES 
    (NEWID(), 'SUPER_ADMIN', '超级管理员', 1, '系统超级管理员，拥有所有权限', 1, 'system', 'system'),
    (NEWID(), 'ADMIN', '管理员', 1, '系统管理员，拥有大部分管理权限', 1, 'system', 'system'),
    (NEWID(), 'USER', '普通用户', 1, '普通用户，拥有基础权限', 1, 'system', 'system');
```

### 6.2 默认菜单
```sql
INSERT INTO Menus (Id, MenuCode, MenuName, ParentId, MenuType, RoutePath, ComponentPath, Icon, SortOrder, Level, Path, IsVisible, IsEnabled, CreatedBy, UpdatedBy)
VALUES 
    (NEWID(), 'SYSTEM', '系统管理', NULL, 1, '/system', 'Layout', 'setting', 100, 1, 'SYSTEM', 1, 1, 'system', 'system'),
    (NEWID(), 'USER_MANAGE', '用户管理', @systemId, 1, '/system/users', 'system/user/index', 'user', 101, 2, 'SYSTEM/USER_MANAGE', 1, 1, 'system', 'system'),
    (NEWID(), 'ROLE_MANAGE', '角色管理', @systemId, 1, '/system/roles', 'system/role/index', 'team', 102, 2, 'SYSTEM/ROLE_MANAGE', 1, 1, 'system', 'system');
```

## 7. 性能优化建议

### 7.1 索引策略
- 为经常查询的字段创建索引
- 为外键字段创建索引
- 使用复合索引优化复杂查询

### 7.2 分区策略
- 日志表按时间分区
- 大表按业务分区

### 7.3 缓存策略
- 用户权限数据使用Redis缓存
- 菜单数据使用内存缓存
- 配置信息使用分布式缓存

## 8. 安全考虑

### 8.1 数据加密
- 密码使用BCrypt加密
- 敏感信息加密存储

### 8.2 访问控制
- 最小权限原则
- 定期权限审计

---

**文档版本**: v1.0  
**创建时间**: 2024年  
**下次更新**: 技术实现阶段