/*
  04 · 数据库表结构（SQL Server）
  说明：本脚本为参考草案，包含中文注释与关键索引。正式上线前请根据实际环境与规范调整命名、数据类型与分区策略。
*/

-- 工序类型（SJ=塑胶；HJ=焊接；DPH=动平衡）
CREATE TABLE dbo.ProcessTypes (
    Code        NVARCHAR(16)  NOT NULL PRIMARY KEY, -- 工序编码
    Name        NVARCHAR(32)  NOT NULL,             -- 工序名称
    IsEnabled   BIT           NOT NULL DEFAULT 1,   -- 是否启用（1-有效/启用，0-无效/停用）
    -- 通用审计与软删除字段
    IsDeleted   BIT           NOT NULL DEFAULT 0,   -- 是否删除（1-已删除、0-未删除）
    Remark      NVARCHAR(512) NULL,                 -- 备注
    CreatedBy   NVARCHAR(64)  NULL,                 -- 创建人
    CreatedAt   DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(), -- 创建时间（UTC）
    UpdatedBy   NVARCHAR(64)  NULL,                 -- 修改人
    UpdatedAt   DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()  -- 修改时间（UTC）
);

-- 工序设备（来自外部/主数据）
CREATE TABLE dbo.ProcessEquipments (
    Id          UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID() PRIMARY KEY, -- 设备ID
    ProcessType NVARCHAR(16)  NOT NULL,    -- 工序编码（外键：ProcessTypes.Code）
    Number      NVARCHAR(32)  NOT NULL,    -- 设备编号（编号+名称 用于下拉显示）
    Name        NVARCHAR(128) NOT NULL,    -- 设备名称
    IsBound     BIT           NOT NULL DEFAULT 0, -- 是否已绑定
    IsEnabled   BIT           NOT NULL DEFAULT 1, -- 是否启用（1-有效/启用，0-无效/停用）
    -- 通用审计与软删除字段
    IsDeleted   BIT           NOT NULL DEFAULT 0,   -- 是否删除（1-已删除、0-未删除）
    Remark      NVARCHAR(512) NULL,                 -- 备注
    CreatedBy   NVARCHAR(64)  NULL,                 -- 创建人
    CreatedAt   DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(), -- 创建时间（UTC）
    UpdatedBy   NVARCHAR(64)  NULL,                 -- 修改人
    UpdatedAt   DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()  -- 修改时间（UTC）
);
CREATE INDEX IX_ProcessEquipments_Process_Number ON dbo.ProcessEquipments(ProcessType, Number);

-- 终端设备（注册后的 ESOP 终端）
CREATE TABLE dbo.Devices (
    Id            UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID() PRIMARY KEY, -- 终端唯一标识
    DeviceCode    NVARCHAR(64)  NOT NULL UNIQUE,   -- 设备编码（如 SJ-ESOP-DEVIC-0001）
    DeviceName    NVARCHAR(128) NOT NULL,          -- 设备名称（如 塑胶ESOP设备0001）
    ProcessType   NVARCHAR(16)  NOT NULL,          -- 工序（SJ/HJ/DPH）
    ProcessEquipId UNIQUEIDENTIFIER NULL,          -- 绑定的工序设备ID（可空）
    TerminalIp    NVARCHAR(64)  NOT NULL,          -- 终端 IP（文本）
    MacAddress    NVARCHAR(64)  NULL,              -- MAC 地址（纯 Web 可能手工）
    RegisteredAt  DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
    LastSeenAt    DATETIME2(3)  NULL,              -- 最后在线时间
    Status        NVARCHAR(16)  NOT NULL DEFAULT 'Online', -- Online/Offline 等
    IsEnabled     BIT           NOT NULL DEFAULT 1,   -- 是否启用（1-有效/启用，0-无效/停用）
    -- 通用审计与软删除字段
    IsDeleted     BIT           NOT NULL DEFAULT 0,   -- 是否删除（1-已删除、0-未删除）
    Remark        NVARCHAR(512) NULL,                 -- 备注
    CreatedBy     NVARCHAR(64)  NULL,                 -- 创建人
    CreatedAt     DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(), -- 创建时间（UTC）
    UpdatedBy     NVARCHAR(64)  NULL,                 -- 修改人
    UpdatedAt     DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()  -- 修改时间（UTC）
);
CREATE INDEX IX_Devices_Process ON dbo.Devices(ProcessType);
CREATE INDEX IX_Devices_Ip_Process_Mac ON dbo.Devices(TerminalIp, ProcessType, MacAddress);

-- 文档（逻辑实体）
CREATE TABLE dbo.Documents (
    Id           UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID() PRIMARY KEY,
    DocType      NVARCHAR(16)  NOT NULL,        -- guide/process/molding/check（作业指导书/工艺卡/成型工艺卡/点检表）
    Code         NVARCHAR(64)  NOT NULL,        -- 文档编号
    Name         NVARCHAR(256) NOT NULL,        -- 文档名称
    CurrentVersion INT         NOT NULL,        -- 当前版本号（与 Versions.Version 唯一）
    IsEnabled    BIT           NOT NULL DEFAULT 1,   -- 是否启用（1-有效/启用，0-无效/停用）
    -- 通用审计与软删除字段
    IsDeleted    BIT           NOT NULL DEFAULT 0,   -- 是否删除（1-已删除、0-未删除）
    Remark       NVARCHAR(512) NULL,                 -- 备注
    CreatedBy    NVARCHAR(64)  NULL,                 -- 创建人
    CreatedAt    DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(), -- 创建时间（UTC）
    UpdatedBy    NVARCHAR(64)  NULL,                 -- 修改人
    UpdatedAt    DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()  -- 修改时间（UTC）
);
CREATE UNIQUE INDEX UX_Documents_Code_Type ON dbo.Documents(DocType, Code);

-- 文档版本（物理版本）
CREATE TABLE dbo.DocumentVersions (
    Id           UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID() PRIMARY KEY,
    DocumentId   UNIQUEIDENTIFIER NOT NULL, -- 外键：Documents.Id
    Version      INT NOT NULL,              -- 版本号（从1递增）
    Sha256       CHAR(64) NOT NULL,         -- 文件校验（版本内容签名）
    FilePath     NVARCHAR(512) NOT NULL,    -- 物理落盘路径（/content/...）
    FileSize     BIGINT NOT NULL,           -- 字节数
    ETag         NVARCHAR(64) NULL,         -- 供静态服务返回
    -- 通用审计与软删除字段
    IsDeleted    BIT           NOT NULL DEFAULT 0,   -- 是否删除（1-已删除、0-未删除）
    Remark       NVARCHAR(512) NULL,                 -- 备注
    CreatedBy    NVARCHAR(64)  NULL,                 -- 创建人
    CreatedAt    DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(), -- 创建时间（UTC）
    UpdatedBy    NVARCHAR(64)  NULL,                 -- 修改人
    UpdatedAt    DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()  -- 修改时间（UTC）
);
CREATE UNIQUE INDEX UX_DocVer_Doc_Version ON dbo.DocumentVersions(DocumentId, Version);
CREATE INDEX IX_DocVer_Doc ON dbo.DocumentVersions(DocumentId);

-- 工单（今日/历史）
CREATE TABLE dbo.WorkOrders (
    Id            UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID() PRIMARY KEY,
    Code          NVARCHAR(64)  NOT NULL,         -- 工单编号
    ScheduleTime  DATETIME2(3)  NOT NULL,         -- 计划时间（用于排序）
    ProductCode   NVARCHAR(64)  NOT NULL,
    ProductName   NVARCHAR(256) NOT NULL,
    ProductModel  NVARCHAR(128) NULL,
    MoldModel     NVARCHAR(128) NULL,
    PlanQty       INT NOT NULL,
    ProducedQty   INT NOT NULL DEFAULT 0,
    Status        NVARCHAR(16) NOT NULL,          -- Producing/Paused/Planned/Done
    DeviceCode    NVARCHAR(64) NOT NULL,          -- 分配到哪台设备（设备-文档分配可拆表）
    IsEnabled     BIT           NOT NULL DEFAULT 1,   -- 是否启用（1-有效/启用，0-无效/停用）
    -- 通用审计与软删除字段
    IsDeleted     BIT           NOT NULL DEFAULT 0,   -- 是否删除（1-已删除、0-未删除）
    Remark        NVARCHAR(512) NULL,                 -- 备注
    CreatedBy     NVARCHAR(64)  NULL,                 -- 创建人
    CreatedAt     DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(), -- 创建时间（UTC）
    UpdatedBy     NVARCHAR(64)  NULL,                 -- 修改人
    UpdatedAt     DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()  -- 修改时间（UTC）
);
CREATE INDEX IX_WorkOrders_Device_Schedule ON dbo.WorkOrders(DeviceCode, ScheduleTime DESC);

-- 工单关联文档（多对多）
CREATE TABLE dbo.WorkOrderDocuments (
    WorkOrderId     UNIQUEIDENTIFIER NOT NULL,
    DocumentId      UNIQUEIDENTIFIER NOT NULL,
    DocType         NVARCHAR(16)  NOT NULL,
    VersionRequired INT           NULL,      -- 需要的版本（可空=用当前）
    -- 通用审计与软删除字段
    IsDeleted       BIT           NOT NULL DEFAULT 0,   -- 是否删除（1-已删除、0-未删除）
    Remark          NVARCHAR(512) NULL,                 -- 备注
    CreatedBy       NVARCHAR(64)  NULL,                 -- 创建人
    CreatedAt       DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(), -- 创建时间（UTC）
    UpdatedBy       NVARCHAR(64)  NULL,                 -- 修改人
    UpdatedAt       DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(), -- 修改时间（UTC）
    PRIMARY KEY (WorkOrderId, DocumentId)
);
CREATE INDEX IX_WODoc_WO_Type ON dbo.WorkOrderDocuments(WorkOrderId, DocType);

-- 同步作业与日志
CREATE TABLE dbo.SyncJobs (
    Id          BIGINT IDENTITY PRIMARY KEY,
    Source      NVARCHAR(64) NOT NULL,      -- FTP/FTPS/SFTP
    Path        NVARCHAR(512) NOT NULL,
    Action      NVARCHAR(32) NOT NULL,      -- Create/Update/Skip/Delete
    Status      NVARCHAR(16) NOT NULL,      -- Pending/Running/Done/Failed
    Attempts    INT NOT NULL DEFAULT 0,
    LastError   NVARCHAR(1024) NULL,
    -- 通用审计与软删除字段
    IsDeleted   BIT           NOT NULL DEFAULT 0,   -- 是否删除（1-已删除、0-未删除）
    Remark      NVARCHAR(512) NULL,                 -- 备注
    CreatedBy   NVARCHAR(64)  NULL,                 -- 创建人
    CreatedAt   DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(), -- 创建时间（UTC）
    UpdatedBy   NVARCHAR(64)  NULL,                 -- 修改人
    UpdatedAt   DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()  -- 修改时间（UTC）
);

CREATE TABLE dbo.SyncLogs (
    Id        BIGINT IDENTITY PRIMARY KEY,
    JobId     BIGINT NOT NULL,
    Level     NVARCHAR(16) NOT NULL,        -- Info/Warn/Error
    Message   NVARCHAR(2048) NOT NULL,
    Data      NVARCHAR(MAX) NULL,
    -- 通用审计与软删除字段
    IsDeleted BIT           NOT NULL DEFAULT 0,   -- 是否删除（1-已删除、0-未删除）
    Remark    NVARCHAR(512) NULL,                 -- 备注
    CreatedBy NVARCHAR(64)  NULL,                 -- 创建人
    CreatedAt DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()  -- 创建时间（UTC）
);

-- 终端日志（操作/异常/下载/查询等）
CREATE TABLE dbo.DeviceLogs (
    Id         BIGINT IDENTITY PRIMARY KEY,
    DeviceCode NVARCHAR(64) NOT NULL,
    Level      NVARCHAR(16) NOT NULL,
    EventType  NVARCHAR(64) NOT NULL, -- Login/Logout/Fetch/Download/Preview/Heartbeat
    Message    NVARCHAR(1024) NULL,
    Data       NVARCHAR(MAX) NULL,
    -- 通用审计与软删除字段
    IsDeleted  BIT           NOT NULL DEFAULT 0,   -- 是否删除（1-已删除、0-未删除）
    Remark     NVARCHAR(512) NULL,                 -- 备注
    CreatedBy  NVARCHAR(64)  NULL,                 -- 创建人
    CreatedAt  DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()  -- 创建时间（UTC）
);
CREATE INDEX IX_DeviceLogs_Device_Time ON dbo.DeviceLogs(DeviceCode, CreatedAt DESC);

-- 系统健康指标（可供仪表盘使用）
CREATE TABLE dbo.HealthMetrics (
    Id         BIGINT IDENTITY PRIMARY KEY,
    Metric     NVARCHAR(64) NOT NULL,   -- Cpu/Memory/Disk/Network/Qps/Latency...
    Value      DECIMAL(18,4) NOT NULL,
    Labels     NVARCHAR(256) NULL,
    -- 通用审计与软删除字段
    IsDeleted  BIT           NOT NULL DEFAULT 0,   -- 是否删除（1-已删除、0-未删除）
    Remark     NVARCHAR(512) NULL,                 -- 备注
    CreatedBy  NVARCHAR(64)  NULL,                 -- 创建人
    CreatedAt  DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()  -- 创建时间（UTC）
);

/*
 索引与注意事项：
 - 设备码、工单、文档版本为高频查询列，已建立组合索引；
 - 文档当前版本建议在 Documents 表中冗余，避免多表 join；
 - 大表可按时间或设备维度分区；日志表可做归档/分表；
 - 使用 SqlSugar 时，实体类同步需确保注释与索引一致。
*/

-- 可选：更新触发器示例（自动维护 UpdatedAt）
GO
CREATE OR ALTER TRIGGER dbo.trg_Devices_SetUpdatedAt ON dbo.Devices
AFTER UPDATE AS
BEGIN
    SET NOCOUNT ON;
    UPDATE d SET UpdatedAt = SYSUTCDATETIME()
    FROM dbo.Devices d
    INNER JOIN inserted i ON d.Id = i.Id;
END
GO

CREATE OR ALTER TRIGGER dbo.trg_ProcessEquipments_SetUpdatedAt ON dbo.ProcessEquipments
AFTER UPDATE AS
BEGIN
    SET NOCOUNT ON;
    UPDATE t SET UpdatedAt = SYSUTCDATETIME()
    FROM dbo.ProcessEquipments t
    INNER JOIN inserted i ON t.Id = i.Id;
END
GO

CREATE OR ALTER TRIGGER dbo.trg_Documents_SetUpdatedAt ON dbo.Documents
AFTER UPDATE AS
BEGIN
    SET NOCOUNT ON;
    UPDATE t SET UpdatedAt = SYSUTCDATETIME()
    FROM dbo.Documents t
    INNER JOIN inserted i ON t.Id = i.Id;
END
GO

CREATE OR ALTER TRIGGER dbo.trg_DocumentVersions_SetUpdatedAt ON dbo.DocumentVersions
AFTER UPDATE AS
BEGIN
    SET NOCOUNT ON;
    UPDATE t SET UpdatedAt = SYSUTCDATETIME()
    FROM dbo.DocumentVersions t
    INNER JOIN inserted i ON t.Id = i.Id;
END
GO

CREATE OR ALTER TRIGGER dbo.trg_WorkOrders_SetUpdatedAt ON dbo.WorkOrders
AFTER UPDATE AS
BEGIN
    SET NOCOUNT ON;
    UPDATE t SET UpdatedAt = SYSUTCDATETIME()
    FROM dbo.WorkOrders t
    INNER JOIN inserted i ON t.Id = i.Id;
END
GO


-- 创建 SyncRules 规则表（幂等）
SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[SyncRules]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[SyncRules](
        [Id] BIGINT IDENTITY(1,1) PRIMARY KEY,
        [Name] NVARCHAR(128) NOT NULL,
        [Priority] INT NOT NULL DEFAULT 100,
        [Pattern] NVARCHAR(400) NOT NULL,
        [DeviceGroup] NVARCHAR(64) NULL,
        [DocTypeGroup] NVARCHAR(64) NULL,
        [CodeGroup] NVARCHAR(64) NULL,
        [VersionGroup] NVARCHAR(64) NULL,
        [DocType] NVARCHAR(32) NULL,
        [StaticCode] NVARCHAR(128) NULL,
        [StaticVersion] NVARCHAR(32) NULL,
        [IsEnabled] BIT NOT NULL DEFAULT 1,
        [IsDeleted] BIT NOT NULL DEFAULT 0
    );
    CREATE INDEX IX_SyncRules_Priority ON [dbo].[SyncRules]([Priority]);
END

-- 默认示例规则： /{device}/{docType}/{code}_v{version}.pdf 
IF NOT EXISTS (SELECT 1 FROM [dbo].[SyncRules] WHERE [Name]='default-device-doctype-code-version')
BEGIN
    INSERT INTO [dbo].[SyncRules]([Name],[Priority],[Pattern],[DeviceGroup],[DocTypeGroup],[CodeGroup],[VersionGroup],[IsEnabled],[IsDeleted])
    VALUES(N'default-device-doctype-code-version',10,N'(?i)/?(?<device>[^/]+)/(?<docType>SOP|TECH_CARD|MOULD_CARD|INSPECT)/(?<code>[\w\-]+)/.*?[ _-]v(?<version>\d+)\.pdf$',N'device',N'docType',N'code',N'version',1,0);
END
