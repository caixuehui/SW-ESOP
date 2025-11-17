
一份“最小人工准备 SQL 清单”，按使用场景分成独立小节，随用随贴执行；都为 SQL Server T‑SQL，幂等（不存在才插入），且不会自动触发其他业务写入。

0. 快速自检（可选）
用于确认关键表是否存在与当前基础数据状态。
-- 表是否存在
SELECT name FROM sys.objects WHERE type='U' AND name IN
('Devices','ProcessEquipments','WorkOrders','WorkOrderDocuments','Documents','DocumentVersions','SyncRules');

-- 默认同步规则是否存在（迁移 0007 会插入）
SELECT TOP 1 * FROM dbo.SyncRules WHERE [Name]='default-device-doctype-code-version';

-- 当前设备/工单/文档概况（应为空，除非已手工插入）
SELECT COUNT(*) AS Devices FROM dbo.Devices;
SELECT COUNT(*) AS WorkOrders FROM dbo.WorkOrders;
SELECT COUNT(*) AS Documents FROM dbo.Documents;
SELECT COUNT(*) AS DocumentVersions FROM dbo.DocumentVersions;

1) 仅验证“设备查询/登录”接口（不绑定台账、不产出工单/文档）
目的：让 register.html 里“按编码读取设备信息”与“设备登录”可用。

DECLARE @deviceCode NVARCHAR(64) = N'SJ-ESOP-DEVIC-0001';

IF NOT EXISTS (SELECT 1 FROM dbo.Devices WHERE DeviceCode = @deviceCode)
BEGIN
    INSERT INTO dbo.Devices
        (Id, DeviceCode, DeviceName, ProcessType, ProcessEquipId,
         TerminalIp, MacAddress, RegisteredAt, LastSeenAt, Status,
         IsEnabled, IsDeleted, CreatedAt)
    VALUES
        (NEWID(), @deviceCode, N'塑胶ESOP设备0001', 'SJ', NULL,
         '127.0.0.1', NULL, SYSUTCDATETIME(), SYSUTCDATETIME(), 'Online',
         1, 0, SYSUTCDATETIME());
END

-- 验证：应能返回设备信息（设备编号/名称可能为空，因为未绑定台账）
-- SELECT * FROM dbo.Devices WHERE DeviceCode = @deviceCode;

前端使用方式：

注册页输入设备编码 SJ-ESOP-DEVIC-0001 → 读取设备信息
点击“设备登录”（login 接口按 IP/MAC/工序匹配，以上插入使用 IP=127.0.0.1、MAC=NULL、ProcessType='SJ'）

2) 验证“今日工单”列表（设备 → 设备台账 → 工单）
目的：让 /api/workorders/today?deviceCode=... 返回非空。需要：

1条工序设备台账（ProcessEquipments）
设备与台账绑定（Devices.ProcessEquipId）
1条按“设备编号 EquipmentNumber”维度的工单

DECLARE @deviceCode NVARCHAR(64) = N'SJ-ESOP-DEVIC-0001';
DECLARE @equipNumber NVARCHAR(64) = N'SJ-001';
DECLARE @equipId UNIQUEIDENTIFIER;

-- 2.1 工序设备台账（若无则创建）
SELECT @equipId = Id FROM dbo.ProcessEquipments WHERE Number = @equipNumber;
IF @equipId IS NULL
BEGIN
    SET @equipId = NEWID();
    INSERT INTO dbo.ProcessEquipments
        (Id, ProcessType, Number, Name, IsBound, IsEnabled, IsDeleted, CreatedAt)
    VALUES
        (@equipId, 'SJ', @equipNumber, N'塑胶一线', 0, 1, 0, SYSUTCDATETIME());
END

-- 2.2 将设备绑定到该台账（若未绑定）
UPDATE dbo.Devices
SET ProcessEquipId = @equipId
WHERE DeviceCode = @deviceCode AND (ProcessEquipId IS NULL OR ProcessEquipId <> @equipId);

-- 2.3 插入一条“今日工单”，按设备编号维度（EquipmentNumber）
DECLARE @today DATE = CAST(GETDATE() AS DATE);

IF NOT EXISTS (SELECT 1 FROM dbo.WorkOrders WHERE Code='MO-ONEDAY-DEMO' AND CAST(ScheduleTime AS DATE)=@today)
BEGIN
    INSERT INTO dbo.WorkOrders
        (Id, Code, ScheduleTime, ProductCode, ProductName, ProductModel, MoldModel,
         PlanQty, ProducedQty, Status, EquipmentNumber, IsEnabled, IsDeleted, CreatedAt)
    VALUES
        (NEWID(), 'MO-ONEDAY-DEMO', DATEADD(HOUR, 8, CAST(@today AS DATETIME2)),
         N'P00001', N'演示产品', N'M-100', N'MD-10',
         300, 0, 'Producing', @equipNumber, 1, 0, SYSUTCDATETIME());
END


3) 验证“文档 + 工单关联 + 版本”（可选）
目的：让工单详情中出现文档及其版本下载状态（ready）。

-- 常量
DECLARE @codeSOP NVARCHAR(64) = N'SOP-DEMO';
DECLARE @docId UNIQUEIDENTIFIER, @woId UNIQUEIDENTIFIER;

-- 3.1 文档与版本
SELECT @docId = Id FROM dbo.Documents WHERE DocType='SOP' AND Code=@codeSOP AND IsDeleted=0;
IF @docId IS NULL
BEGIN
    SET @docId = NEWID();
    INSERT INTO dbo.Documents (Id, DocType, Code, Name, CurrentVersion, IsEnabled, IsDeleted)
    VALUES (@docId, 'SOP', @codeSOP, N'SOP 标准作业指导书', N'1', 1, 0);
END
IF NOT EXISTS (SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docId AND Version=N'1' AND IsDeleted=0)
BEGIN
    INSERT INTO dbo.DocumentVersions
        (Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES
        (NEWID(), @docId, N'1', '', '/content/docs/SOP/sample.pdf', 1024, '', 0);
END

-- 3.2 关联到“今日工单”
SELECT @woId = Id FROM dbo.WorkOrders WHERE Code='MO-ONEDAY-DEMO';
IF @woId IS NOT NULL AND NOT EXISTS (
    SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@woId AND DocumentId=@docId AND IsDeleted=0
)
BEGIN
    INSERT INTO dbo.WorkOrderDocuments
        (WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
    VALUES
        (@woId, @docId, 'SOP', N'1', 0);
END


说明：

版本字段在当前模型中为字符串（为兼容“1”或“1.0.0”）；此处使用 '1'。
FilePath 可指向后端静态目录下的演示 PDF 路径；是否可预览取决于文件是否实际存在。



4) 默认同步规则（若意外缺失时可手动补）
迁移 0007 正常会插入，若你的库没有，可手动加一条：

IF NOT EXISTS (SELECT 1 FROM dbo.SyncRules WHERE [Name]='default-device-doctype-code-version')
BEGIN
    INSERT INTO dbo.SyncRules
        ([Name],[Priority],[Pattern],[DeviceGroup],[DocTypeGroup],[CodeGroup],[VersionGroup],[IsEnabled],[IsDeleted])
    VALUES
        (N'default-device-doctype-code-version',10,
         N'(?i)/?(?<device>[^/]+)/(?<docType>SOP|TECH_CARD|MOULD_CARD|INSPECT)/(?<code>[\\w\\-]+)/.*?[ _-]v(?<version>[^/\\.]+)\\.pdf$',
         N'device',N'docType',N'code',N'version',1,0);
END


5) 清理脚本（可选）
用于回滚本次手工插入的数据，按“编码/编号”进行删除，避免误删其他数据。

DECLARE @deviceCode NVARCHAR(64) = N'SJ-ESOP-DEVIC-0001';
DECLARE @equipNumber NVARCHAR(64) = N'SJ-001';
DECLARE @docCode NVARCHAR(64) = N'SOP-DEMO';

-- 先解除工单-文档关联
DELETE wod FROM dbo.WorkOrderDocuments wod
JOIN dbo.Documents d ON d.Id = wod.DocumentId
WHERE d.DocType='SOP' AND d.Code=@docCode;

-- 删除文档版本与文档本体
DELETE v FROM dbo.DocumentVersions v
JOIN dbo.Documents d ON d.Id = v.DocumentId
WHERE d.DocType='SOP' AND d.Code=@docCode;
DELETE FROM dbo.Documents WHERE DocType='SOP' AND Code=@docCode;

-- 删除工单
DELETE FROM dbo.WorkOrders WHERE Code='MO-ONEDAY-DEMO';

-- 解绑并删除设备
UPDATE dbo.Devices SET ProcessEquipId = NULL WHERE DeviceCode=@deviceCode;
DELETE FROM dbo.Devices WHERE DeviceCode=@deviceCode;

-- 删除工序设备台账（若仅为测试创建）
DELETE FROM dbo.ProcessEquipments WHERE Number=@equipNumber;


提示
建议按需执行：先用“设备”脚本验证注册/登录；若需要“今日工单”，再执行台账+工单；若需要“文档关联”，再执行文档与版本。
若之前跑过“零业务初始化”的迁移，这些脚本与其互不冲突；它们仅是你在需要时手工补充数据。