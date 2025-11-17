-- 补齐遗漏的设备工单（集合方式，无游标），为每台设备（除 SJ-ESOP-DEVIC-0001）创建 A/B 两张工单并挂文档（若不存在）
-- 若 WorkOrders.DeviceCode 列不存在（新库或已完成 0012），则跳过本脚本
-- @skip-if-missing-column dbo.WorkOrders.DeviceCode
-- 已禁用：根据“零业务数据初始化”要求，整个脚本不再执行任何种子写入。
RETURN;

IF COL_LENGTH('dbo.WorkOrders','DeviceCode') IS NULL
BEGIN
  PRINT '0005: WorkOrders.DeviceCode 不存在，跳过集合式补齐工单脚本';
  RETURN;
END

SET NOCOUNT ON;

DECLARE @codeSOP   NVARCHAR(64) = N'SOP-DEMO';
DECLARE @codeTECH  NVARCHAR(64) = N'TC-DEMO';
DECLARE @codeMOULD NVARCHAR(64) = N'MC-DEMO';
DECLARE @codeINSP  NVARCHAR(64) = N'INSP-DEMO';

DECLARE @docSOP UNIQUEIDENTIFIER, @docTECH UNIQUEIDENTIFIER, @docMOULD UNIQUEIDENTIFIER, @docINSP UNIQUEIDENTIFIER;
SELECT @docSOP = Id FROM dbo.Documents WHERE DocType='SOP' AND Code=@codeSOP AND IsDeleted=0;
SELECT @docTECH = Id FROM dbo.Documents WHERE DocType='TECH_CARD' AND Code=@codeTECH AND IsDeleted=0;
SELECT @docMOULD = Id FROM dbo.Documents WHERE DocType='MOULD_CARD' AND Code=@codeMOULD AND IsDeleted=0;
SELECT @docINSP = Id FROM dbo.Documents WHERE DocType='INSPECT' AND Code=@codeINSP AND IsDeleted=0;

IF @docSOP IS NULL OR @docTECH IS NULL OR @docMOULD IS NULL OR @docINSP IS NULL
    RETURN;

DECLARE @today DATETIME2 = CAST(CAST(GETDATE() AS date) AS datetime2);

-- A 工单批量插入
INSERT INTO dbo.WorkOrders(Id, Code, ScheduleTime, ProductCode, ProductName, ProductModel, MoldModel, PlanQty, ProducedQty, Status, DeviceCode, IsEnabled, IsDeleted)
SELECT NEWID(), 'MO-'+REPLACE(d.DeviceCode,'-','')+'-A', DATEADD(HOUR, 8, @today), 'P-'+RIGHT(REPLACE(d.DeviceCode,'-',''),6), N'演示产品 '+d.DeviceCode+N' A', 'M-100', 'MD-20', 200, 0, 'producing', d.DeviceCode, 1, 0
FROM dbo.Devices d WITH (NOLOCK)
WHERE d.IsDeleted=0 AND d.DeviceCode <> 'SJ-ESOP-DEVIC-0001'
  AND NOT EXISTS (
    SELECT 1 FROM dbo.WorkOrders w WHERE w.Code = 'MO-'+REPLACE(d.DeviceCode,'-','')+'-A'
  );

-- B 工单批量插入
INSERT INTO dbo.WorkOrders(Id, Code, ScheduleTime, ProductCode, ProductName, ProductModel, MoldModel, PlanQty, ProducedQty, Status, DeviceCode, IsEnabled, IsDeleted)
SELECT NEWID(), 'MO-'+REPLACE(d.DeviceCode,'-','')+'-B', DATEADD(HOUR, 10, @today), 'P-'+RIGHT(REPLACE(d.DeviceCode,'-',''),6), N'演示产品 '+d.DeviceCode+N' B', 'M-200', 'MD-30', 180, 0, 'planned', d.DeviceCode, 1, 0
FROM dbo.Devices d WITH (NOLOCK)
WHERE d.IsDeleted=0 AND d.DeviceCode <> 'SJ-ESOP-DEVIC-0001'
  AND NOT EXISTS (
    SELECT 1 FROM dbo.WorkOrders w WHERE w.Code = 'MO-'+REPLACE(d.DeviceCode,'-','')+'-B'
  );

-- 统一挂 SOP（A: v2, B: v3）
INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
SELECT w.Id, @docSOP, 'SOP', 2, 0
FROM dbo.WorkOrders w
WHERE w.Code LIKE 'MO-%-A' AND NOT EXISTS (
    SELECT 1 FROM dbo.WorkOrderDocuments x WHERE x.WorkOrderId=w.Id AND x.DocumentId=@docSOP
);

INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
SELECT w.Id, @docSOP, 'SOP', 3, 0
FROM dbo.WorkOrders w
WHERE w.Code LIKE 'MO-%-B' AND NOT EXISTS (
    SELECT 1 FROM dbo.WorkOrderDocuments x WHERE x.WorkOrderId=w.Id AND x.DocumentId=@docSOP
);

-- SJ: 挂 TECH_CARD + MOULD_CARD
INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
SELECT w.Id, @docTECH, 'TECH_CARD', CASE WHEN w.Code LIKE 'MO-%-A' THEN 2 ELSE 3 END, 0
FROM dbo.WorkOrders w
JOIN dbo.Devices d ON d.DeviceCode=w.DeviceCode
WHERE d.ProcessType='SJ' AND NOT EXISTS (
    SELECT 1 FROM dbo.WorkOrderDocuments x WHERE x.WorkOrderId=w.Id AND x.DocumentId=@docTECH
);

INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
SELECT w.Id, @docMOULD, 'MOULD_CARD', CASE WHEN w.Code LIKE 'MO-%-A' THEN 2 ELSE 3 END, 0
FROM dbo.WorkOrders w
JOIN dbo.Devices d ON d.DeviceCode=w.DeviceCode
WHERE d.ProcessType='SJ' AND NOT EXISTS (
    SELECT 1 FROM dbo.WorkOrderDocuments x WHERE x.WorkOrderId=w.Id AND x.DocumentId=@docMOULD
);

-- HJ: 挂 TECH_CARD
INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
SELECT w.Id, @docTECH, 'TECH_CARD', CASE WHEN w.Code LIKE 'MO-%-A' THEN 2 ELSE 3 END, 0
FROM dbo.WorkOrders w
JOIN dbo.Devices d ON d.DeviceCode=w.DeviceCode
WHERE d.ProcessType='HJ' AND NOT EXISTS (
    SELECT 1 FROM dbo.WorkOrderDocuments x WHERE x.WorkOrderId=w.Id AND x.DocumentId=@docTECH
);

-- DPH: 挂 INSPECT
INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
SELECT w.Id, @docINSP, 'INSPECT', CASE WHEN w.Code LIKE 'MO-%-A' THEN 2 ELSE 3 END, 0
FROM dbo.WorkOrders w
JOIN dbo.Devices d ON d.DeviceCode=w.DeviceCode
WHERE d.ProcessType='DPH' AND NOT EXISTS (
    SELECT 1 FROM dbo.WorkOrderDocuments x WHERE x.WorkOrderId=w.Id AND x.DocumentId=@docINSP
);
