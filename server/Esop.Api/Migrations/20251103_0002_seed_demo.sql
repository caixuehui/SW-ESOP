-- 已禁用：根据“零业务数据初始化”要求，整个脚本不再执行任何种子写入。
RETURN;

SET NOCOUNT ON;

-- 文档常量代码
DECLARE @codeSOP NVARCHAR(64) = N'SOP-DEMO';
DECLARE @codeTECH NVARCHAR(64) = N'TC-DEMO';
DECLARE @codeMOULD NVARCHAR(64) = N'MC-DEMO';
DECLARE @codeINSP NVARCHAR(64) = N'INSP-DEMO';

DECLARE @docSOP UNIQUEIDENTIFIER, @docTECH UNIQUEIDENTIFIER, @docMOULD UNIQUEIDENTIFIER, @docINSP UNIQUEIDENTIFIER;

-- SOP 文档
SELECT @docSOP = Id FROM dbo.Documents WHERE DocType='SOP' AND Code=@codeSOP;
IF @docSOP IS NULL
BEGIN
    SET @docSOP = NEWID();
    INSERT INTO dbo.Documents(Id, DocType, Code, Name, CurrentVersion, IsEnabled, IsDeleted)
    VALUES(@docSOP, 'SOP', @codeSOP, N'SOP 标准作业指导书', 1, 1, 0);
END
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docSOP AND Version=1)
BEGIN
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docSOP, 1, '', '/content/docs/SOP/sample.pdf', 1024, '', 0);
END

-- TECH_CARD 文档
SELECT @docTECH = Id FROM dbo.Documents WHERE DocType='TECH_CARD' AND Code=@codeTECH;
IF @docTECH IS NULL
BEGIN
    SET @docTECH = NEWID();
    INSERT INTO dbo.Documents(Id, DocType, Code, Name, CurrentVersion, IsEnabled, IsDeleted)
    VALUES(@docTECH, 'TECH_CARD', @codeTECH, N'工艺卡', 1, 1, 0);
END
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docTECH AND Version=1)
BEGIN
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docTECH, 1, '', '/content/docs/TECH_CARD/sample.pdf', 1024, '', 0);
END

-- MOULD_CARD 文档
SELECT @docMOULD = Id FROM dbo.Documents WHERE DocType='MOULD_CARD' AND Code=@codeMOULD;
IF @docMOULD IS NULL
BEGIN
    SET @docMOULD = NEWID();
    INSERT INTO dbo.Documents(Id, DocType, Code, Name, CurrentVersion, IsEnabled, IsDeleted)
    VALUES(@docMOULD, 'MOULD_CARD', @codeMOULD, N'成型工艺卡', 1, 1, 0);
END
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docMOULD AND Version=1)
BEGIN
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docMOULD, 1, '', '/content/docs/MOULD_CARD/sample.pdf', 1024, '', 0);
END

-- INSPECT 文档
SELECT @docINSP = Id FROM dbo.Documents WHERE DocType='INSPECT' AND Code=@codeINSP;
IF @docINSP IS NULL
BEGIN
    SET @docINSP = NEWID();
    INSERT INTO dbo.Documents(Id, DocType, Code, Name, CurrentVersion, IsEnabled, IsDeleted)
    VALUES(@docINSP, 'INSPECT', @codeINSP, N'设备点检表', 1, 1, 0);
END
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docINSP AND Version=1)
BEGIN
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docINSP, 1, '', '/content/docs/INSPECT/sample.pdf', 1024, '', 0);
END

-- 选择设备或工序设备（优先 SJ）并按现有列进行插入
DECLARE @today DATETIME2 = CAST(CAST(GETDATE() AS date) AS datetime2);
DECLARE @wo1 UNIQUEIDENTIFIER, @wo2 UNIQUEIDENTIFIER;

IF COL_LENGTH('dbo.WorkOrders','DeviceCode') IS NOT NULL
BEGIN
    DECLARE @deviceCode NVARCHAR(64);
    SELECT TOP 1 @deviceCode = DeviceCode FROM dbo.Devices WHERE ProcessType='SJ' ORDER BY DeviceCode;
    IF @deviceCode IS NULL
        SELECT TOP 1 @deviceCode = DeviceCode FROM dbo.Devices ORDER BY DeviceCode;

    IF @deviceCode IS NOT NULL
    BEGIN
        -- 工单 1
        SELECT @wo1 = Id FROM dbo.WorkOrders WHERE Code='MO-DEMO-0001';
        IF @wo1 IS NULL
        BEGIN
            SET @wo1 = NEWID();
            INSERT INTO dbo.WorkOrders(Id, Code, ScheduleTime, ProductCode, ProductName, ProductModel, MoldModel, PlanQty, ProducedQty, Status, DeviceCode, IsEnabled, IsDeleted)
            VALUES(@wo1, 'MO-DEMO-0001', DATEADD(HOUR, 8, @today), 'P-10001', N'演示产品 A', 'M-100', 'MD-20', 300, 120, 'producing', @deviceCode, 1, 0);
        END

        -- 工单 2
        SELECT @wo2 = Id FROM dbo.WorkOrders WHERE Code='MO-DEMO-0002';
        IF @wo2 IS NULL
        BEGIN
            SET @wo2 = NEWID();
            INSERT INTO dbo.WorkOrders(Id, Code, ScheduleTime, ProductCode, ProductName, ProductModel, MoldModel, PlanQty, ProducedQty, Status, DeviceCode, IsEnabled, IsDeleted)
            VALUES(@wo2, 'MO-DEMO-0002', DATEADD(HOUR, 10, @today), 'P-20002', N'演示产品 B', 'M-200', 'MD-30', 180, 0, 'planned', @deviceCode, 1, 0);
        END
    END
END
ELSE IF COL_LENGTH('dbo.WorkOrders','EquipmentNumber') IS NOT NULL
BEGIN
    DECLARE @equipNumber NVARCHAR(64);
    -- 优先选择 SJ 工序设备；若无则取任意
    SELECT TOP 1 @equipNumber = Number FROM dbo.ProcessEquipments WHERE IsDeleted=0 AND IsEnabled=1 AND ProcessType='SJ' ORDER BY Number;
    IF @equipNumber IS NULL
        SELECT TOP 1 @equipNumber = Number FROM dbo.ProcessEquipments WHERE IsDeleted=0 AND IsEnabled=1 ORDER BY Number;

    IF @equipNumber IS NOT NULL
    BEGIN
        -- 工单 1（EquipmentNumber 模式）
        SELECT @wo1 = Id FROM dbo.WorkOrders WHERE Code='MO-DEMO-0001';
        IF @wo1 IS NULL
        BEGIN
            SET @wo1 = NEWID();
            INSERT INTO dbo.WorkOrders(Id, Code, ScheduleTime, ProductCode, ProductName, ProductModel, MoldModel, PlanQty, ProducedQty, Status, EquipmentNumber, IsEnabled, IsDeleted)
            VALUES(@wo1, 'MO-DEMO-0001', DATEADD(HOUR, 8, @today), 'P-10001', N'演示产品 A', 'M-100', 'MD-20', 300, 120, 'producing', @equipNumber, 1, 0);
        END

        -- 工单 2（EquipmentNumber 模式）
        SELECT @wo2 = Id FROM dbo.WorkOrders WHERE Code='MO-DEMO-0002';
        IF @wo2 IS NULL
        BEGIN
            SET @wo2 = NEWID();
            INSERT INTO dbo.WorkOrders(Id, Code, ScheduleTime, ProductCode, ProductName, ProductModel, MoldModel, PlanQty, ProducedQty, Status, EquipmentNumber, IsEnabled, IsDeleted)
            VALUES(@wo2, 'MO-DEMO-0002', DATEADD(HOUR, 10, @today), 'P-20002', N'演示产品 B', 'M-200', 'MD-30', 180, 0, 'planned', @equipNumber, 1, 0);
        END
    END
END

-- 关联文档（无论按何列插入，统一执行幂等挂载）
IF @wo1 IS NOT NULL
BEGIN
    IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@wo1 AND DocumentId=@docSOP)
        INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
        VALUES(@wo1, @docSOP, 'SOP', 1, 0);
    IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@wo1 AND DocumentId=@docTECH)
        INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
        VALUES(@wo1, @docTECH, 'TECH_CARD', 1, 0);
END

IF @wo2 IS NOT NULL
BEGIN
    IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@wo2 AND DocumentId=@docSOP)
        INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
        VALUES(@wo2, @docSOP, 'SOP', 1, 0);
    IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@wo2 AND DocumentId=@docINSP)
        INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
        VALUES(@wo2, @docINSP, 'INSPECT', 1, 0);
END
