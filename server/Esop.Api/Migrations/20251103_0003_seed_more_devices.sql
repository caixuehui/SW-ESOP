-- 已禁用：根据“零业务数据初始化”要求，整个脚本不再执行任何种子写入。
RETURN;

-- 若 WorkOrders.DeviceCode 列不存在（新库或已完成 0012），则跳过本脚本
IF COL_LENGTH('dbo.WorkOrders','DeviceCode') IS NULL
BEGIN
    PRINT '0003: WorkOrders.DeviceCode 不存在，跳过设备造数脚本';
    RETURN;
END

-- 为除 SJ-ESOP-DEVIC-0001 外的设备批量造数，并补齐文档 v2/v3 版本（幂等）
SET NOCOUNT ON;

-- 常量文档代码（与 0002 保持一致）
DECLARE @codeSOP   NVARCHAR(64) = N'SOP-DEMO';
DECLARE @codeTECH  NVARCHAR(64) = N'TC-DEMO';
DECLARE @codeMOULD NVARCHAR(64) = N'MC-DEMO';
DECLARE @codeINSP  NVARCHAR(64) = N'INSP-DEMO';

DECLARE @docSOP UNIQUEIDENTIFIER, @docTECH UNIQUEIDENTIFIER, @docMOULD UNIQUEIDENTIFIER, @docINSP UNIQUEIDENTIFIER;
SELECT @docSOP = Id FROM dbo.Documents WHERE DocType='SOP' AND Code=@codeSOP AND IsDeleted=0;
SELECT @docTECH = Id FROM dbo.Documents WHERE DocType='TECH_CARD' AND Code=@codeTECH AND IsDeleted=0;
SELECT @docMOULD = Id FROM dbo.Documents WHERE DocType='MOULD_CARD' AND Code=@codeMOULD AND IsDeleted=0;
SELECT @docINSP = Id FROM dbo.Documents WHERE DocType='INSPECT' AND Code=@codeINSP AND IsDeleted=0;

-- 若任一基础文档不存在，则无需继续（等待 0002 成功）
IF @docSOP IS NULL OR @docTECH IS NULL OR @docMOULD IS NULL OR @docINSP IS NULL
    RETURN;

-- 确保 v2/v3 版本存在，更新 CurrentVersion=3
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docSOP AND Version=2)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docSOP, 2, '', '/content/docs/SOP/sample_v2.pdf', 2048, '', 0);
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docSOP AND Version=3)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docSOP, 3, '', '/content/docs/SOP/sample_v3.pdf', 3072, '', 0);
UPDATE dbo.Documents SET CurrentVersion=3 WHERE Id=@docSOP AND CurrentVersion < 3;

IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docTECH AND Version=2)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docTECH, 2, '', '/content/docs/TECH_CARD/sample_v2.pdf', 2048, '', 0);
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docTECH AND Version=3)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docTECH, 3, '', '/content/docs/TECH_CARD/sample_v3.pdf', 3072, '', 0);
UPDATE dbo.Documents SET CurrentVersion=3 WHERE Id=@docTECH AND CurrentVersion < 3;

IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docMOULD AND Version=2)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docMOULD, 2, '', '/content/docs/MOULD_CARD/sample_v2.pdf', 2048, '', 0);
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docMOULD AND Version=3)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docMOULD, 3, '', '/content/docs/MOULD_CARD/sample_v3.pdf', 3072, '', 0);
UPDATE dbo.Documents SET CurrentVersion=3 WHERE Id=@docMOULD AND CurrentVersion < 3;

IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docINSP AND Version=2)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docINSP, 2, '', '/content/docs/INSPECT/sample_v2.pdf', 2048, '', 0);
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docINSP AND Version=3)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docINSP, 3, '', '/content/docs/INSPECT/sample_v3.pdf', 3072, '', 0);
UPDATE dbo.Documents SET CurrentVersion=3 WHERE Id=@docINSP AND CurrentVersion < 3;

-- 为各设备（排除 SJ-ESOP-DEVIC-0001）创建两张今日工单并挂文档
DECLARE @today DATETIME2 = CAST(CAST(GETDATE() AS date) AS datetime2);

;WITH T AS (
    SELECT DeviceCode, ProcessType
    FROM dbo.Devices WITH (NOLOCK)
    WHERE IsDeleted=0 AND DeviceCode <> 'SJ-ESOP-DEVIC-0001'
)
SELECT * INTO #DevToSeed FROM T;

DECLARE @dc NVARCHAR(64), @pt NVARCHAR(16);
DECLARE device_cursor CURSOR FAST_FORWARD FOR SELECT DeviceCode, ProcessType FROM #DevToSeed;
OPEN device_cursor;
FETCH NEXT FROM device_cursor INTO @dc, @pt;
WHILE @@FETCH_STATUS = 0
BEGIN
    DECLARE @woA UNIQUEIDENTIFIER, @woB UNIQUEIDENTIFIER;
    DECLARE @codeA NVARCHAR(64) = 'MO-' + REPLACE(@dc, '-', '') + '-A';
    DECLARE @codeB NVARCHAR(64) = 'MO-' + REPLACE(@dc, '-', '') + '-B';

    -- A 工单
    SELECT @woA = Id FROM dbo.WorkOrders WHERE Code=@codeA;
    IF @woA IS NULL
    BEGIN
        SET @woA = NEWID();
        INSERT INTO dbo.WorkOrders(Id, Code, ScheduleTime, ProductCode, ProductName, ProductModel, MoldModel, PlanQty, ProducedQty, Status, DeviceCode, IsEnabled, IsDeleted)
        VALUES(@woA, @codeA, DATEADD(HOUR, 8, @today), 'P-' + RIGHT(REPLACE(@dc, '-', ''), 6), N'演示产品 ' + @dc + N' A', 'M-100', 'MD-20', 200, 0, 'producing', @dc, 1, 0);
    END

    -- B 工单
    SELECT @woB = Id FROM dbo.WorkOrders WHERE Code=@codeB;
    IF @woB IS NULL
    BEGIN
        SET @woB = NEWID();
        INSERT INTO dbo.WorkOrders(Id, Code, ScheduleTime, ProductCode, ProductName, ProductModel, MoldModel, PlanQty, ProducedQty, Status, DeviceCode, IsEnabled, IsDeleted)
        VALUES(@woB, @codeB, DATEADD(HOUR, 10, @today), 'P-' + RIGHT(REPLACE(@dc, '-', ''), 6), N'演示产品 ' + @dc + N' B', 'M-200', 'MD-30', 180, 0, 'planned', @dc, 1, 0);
    END

    -- 统一挂 SOP（A 要 v2，B 要 v3）
    IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@woA AND DocumentId=@docSOP)
        INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
        VALUES(@woA, @docSOP, 'SOP', 2, 0);
    IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@woB AND DocumentId=@docSOP)
        INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
        VALUES(@woB, @docSOP, 'SOP', 3, 0);

    -- 按工序挂额外文档
    IF @pt='SJ'
    BEGIN
        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@woA AND DocumentId=@docTECH)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@woA, @docTECH, 'TECH_CARD', 2, 0);
        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@woB AND DocumentId=@docTECH)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@woB, @docTECH, 'TECH_CARD', 3, 0);

        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@woA AND DocumentId=@docMOULD)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@woA, @docMOULD, 'MOULD_CARD', 2, 0);
        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@woB AND DocumentId=@docMOULD)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@woB, @docMOULD, 'MOULD_CARD', 3, 0);
    END
    ELSE IF @pt='HJ'
    BEGIN
        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@woA AND DocumentId=@docTECH)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@woA, @docTECH, 'TECH_CARD', 2, 0);
        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@woB AND DocumentId=@docTECH)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@woB, @docTECH, 'TECH_CARD', 3, 0);
    END
    ELSE IF @pt='DPH'
    BEGIN
        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@woA AND DocumentId=@docINSP)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@woA, @docINSP, 'INSPECT', 2, 0);
        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@woB AND DocumentId=@docINSP)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@woB, @docINSP, 'INSPECT', 3, 0);
    END

    FETCH NEXT FROM device_cursor INTO @dc, @pt;
END
CLOSE device_cursor; DEALLOCATE device_cursor;

DROP TABLE #DevToSeed;
GO
-- 为除 SJ-ESOP-DEVIC-0001 外的设备增加今日工单与文档关联，并补充文档版本2/3（幂等）
SET NOCOUNT ON;

-- 确保基础文档存在（与 0002 脚本一致）
DECLARE @codeSOP NVARCHAR(64) = N'SOP-DEMO';
DECLARE @codeTECH NVARCHAR(64) = N'TC-DEMO';
DECLARE @codeMOULD NVARCHAR(64) = N'MC-DEMO';
DECLARE @codeINSP NVARCHAR(64) = N'INSP-DEMO';

DECLARE @docSOP UNIQUEIDENTIFIER, @docTECH UNIQUEIDENTIFIER, @docMOULD UNIQUEIDENTIFIER, @docINSP UNIQUEIDENTIFIER;

-- SOP
SELECT @docSOP = Id FROM dbo.Documents WHERE DocType='SOP' AND Code=@codeSOP;
IF @docSOP IS NULL BEGIN
    SET @docSOP = NEWID();
    INSERT INTO dbo.Documents(Id, DocType, Code, Name, CurrentVersion, IsEnabled, IsDeleted)
    VALUES(@docSOP, 'SOP', @codeSOP, N'SOP 标准作业指导书', 1, 1, 0);
END
-- 版本 1/2/3（若不存在则补充）
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docSOP AND Version=1)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docSOP, 1, '', '/content/docs/SOP/sample.pdf', 1024, '', 0);
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docSOP AND Version=2)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docSOP, 2, '', '/content/docs/SOP/sample_v2.pdf', 1024, '', 0);
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docSOP AND Version=3)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docSOP, 3, '', '/content/docs/SOP/sample_v3.pdf', 1024, '', 0);

-- TECH_CARD
SELECT @docTECH = Id FROM dbo.Documents WHERE DocType='TECH_CARD' AND Code=@codeTECH;
IF @docTECH IS NULL BEGIN
    SET @docTECH = NEWID();
    INSERT INTO dbo.Documents(Id, DocType, Code, Name, CurrentVersion, IsEnabled, IsDeleted)
    VALUES(@docTECH, 'TECH_CARD', @codeTECH, N'工艺卡', 1, 1, 0);
END
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docTECH AND Version=1)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docTECH, 1, '', '/content/docs/TECH_CARD/sample.pdf', 1024, '', 0);
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docTECH AND Version=2)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docTECH, 2, '', '/content/docs/TECH_CARD/sample_v2.pdf', 1024, '', 0);
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docTECH AND Version=3)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docTECH, 3, '', '/content/docs/TECH_CARD/sample_v3.pdf', 1024, '', 0);

-- MOULD_CARD
SELECT @docMOULD = Id FROM dbo.Documents WHERE DocType='MOULD_CARD' AND Code=@codeMOULD;
IF @docMOULD IS NULL BEGIN
    SET @docMOULD = NEWID();
    INSERT INTO dbo.Documents(Id, DocType, Code, Name, CurrentVersion, IsEnabled, IsDeleted)
    VALUES(@docMOULD, 'MOULD_CARD', @codeMOULD, N'成型工艺卡', 1, 1, 0);
END
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docMOULD AND Version=1)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docMOULD, 1, '', '/content/docs/MOULD_CARD/sample.pdf', 1024, '', 0);
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docMOULD AND Version=2)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docMOULD, 2, '', '/content/docs/MOULD_CARD/sample_v2.pdf', 1024, '', 0);
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docMOULD AND Version=3)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docMOULD, 3, '', '/content/docs/MOULD_CARD/sample_v3.pdf', 1024, '', 0);

-- INSPECT
SELECT @docINSP = Id FROM dbo.Documents WHERE DocType='INSPECT' AND Code=@codeINSP;
IF @docINSP IS NULL BEGIN
    SET @docINSP = NEWID();
    INSERT INTO dbo.Documents(Id, DocType, Code, Name, CurrentVersion, IsEnabled, IsDeleted)
    VALUES(@docINSP, 'INSPECT', @codeINSP, N'设备点检表', 1, 1, 0);
END
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docINSP AND Version=1)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docINSP, 1, '', '/content/docs/INSPECT/sample.pdf', 1024, '', 0);
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docINSP AND Version=2)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docINSP, 2, '', '/content/docs/INSPECT/sample_v2.pdf', 1024, '', 0);
IF NOT EXISTS(SELECT 1 FROM dbo.DocumentVersions WHERE DocumentId=@docINSP AND Version=3)
    INSERT INTO dbo.DocumentVersions(Id, DocumentId, Version, Sha256, FilePath, FileSize, ETag, IsDeleted)
    VALUES(NEWID(), @docINSP, 3, '', '/content/docs/INSPECT/sample_v3.pdf', 1024, '', 0);

-- 为每台设备（排除 SJ-ESOP-DEVIC-0001）插入 2 张今日工单并关联不同文档
DECLARE @today DATETIME2 = CAST(CAST(GETDATE() AS date) AS datetime2);
DECLARE @devCode NVARCHAR(64), @pt NVARCHAR(16);
DECLARE devs CURSOR FAST_FORWARD FOR
    SELECT DeviceCode, ProcessType FROM dbo.Devices WHERE DeviceCode <> 'SJ-ESOP-DEVIC-0001';
OPEN devs;
FETCH NEXT FROM devs INTO @devCode, @pt;
WHILE @@FETCH_STATUS = 0
BEGIN
    DECLARE @wo1 UNIQUEIDENTIFIER, @wo2 UNIQUEIDENTIFIER;
    DECLARE @code1 NVARCHAR(100) = 'MO-' + @devCode + '-01';
    DECLARE @code2 NVARCHAR(100) = 'MO-' + @devCode + '-02';

    SELECT @wo1 = Id FROM dbo.WorkOrders WHERE Code=@code1;
    IF @wo1 IS NULL BEGIN
        SET @wo1 = NEWID();
        INSERT INTO dbo.WorkOrders(Id, Code, ScheduleTime, ProductCode, ProductName, ProductModel, MoldModel, PlanQty, ProducedQty, Status, DeviceCode, IsEnabled, IsDeleted)
        VALUES(@wo1, @code1, DATEADD(HOUR, 8, @today), 'P-'+RIGHT(@devCode,4), N'演示产品 '+RIGHT(@devCode,4), 'M-'+RIGHT(@devCode,3), 'MD-'+RIGHT(@devCode,2), 200, 80, 'producing', @devCode, 1, 0);
    END

    SELECT @wo2 = Id FROM dbo.WorkOrders WHERE Code=@code2;
    IF @wo2 IS NULL BEGIN
        SET @wo2 = NEWID();
        INSERT INTO dbo.WorkOrders(Id, Code, ScheduleTime, ProductCode, ProductName, ProductModel, MoldModel, PlanQty, ProducedQty, Status, DeviceCode, IsEnabled, IsDeleted)
        VALUES(@wo2, @code2, DATEADD(HOUR, 10, @today), 'P-'+RIGHT(@devCode,4), N'演示产品 '+RIGHT(@devCode,4), 'M-'+RIGHT(@devCode,3), 'MD-'+RIGHT(@devCode,2), 150, 0, 'planned', @devCode, 1, 0);
    END

    -- 按工序选择要关联的文档与版本
    -- 默认：SOP v1
    IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@wo1 AND DocumentId=@docSOP)
        INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
        VALUES(@wo1, @docSOP, 'SOP', CASE WHEN @pt='DPH' THEN 3 WHEN @pt='SJ' THEN 2 ELSE 1 END, 0);
    IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@wo2 AND DocumentId=@docSOP)
        INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
        VALUES(@wo2, @docSOP, 'SOP', 1, 0);

    -- 额外文档：
    IF @pt='SJ'
    BEGIN
        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@wo1 AND DocumentId=@docTECH)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@wo1, @docTECH, 'TECH_CARD', 2, 0);
        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@wo2 AND DocumentId=@docTECH)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@wo2, @docTECH, 'TECH_CARD', 1, 0);
    END
    ELSE IF @pt='HJ'
    BEGIN
        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@wo1 AND DocumentId=@docINSP)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@wo1, @docINSP, 'INSPECT', 1, 0);
    END
    ELSE IF @pt='DPH'
    BEGIN
        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@wo1 AND DocumentId=@docMOULD)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@wo1, @docMOULD, 'MOULD_CARD', 3, 0);
        IF NOT EXISTS(SELECT 1 FROM dbo.WorkOrderDocuments WHERE WorkOrderId=@wo2 AND DocumentId=@docMOULD)
            INSERT INTO dbo.WorkOrderDocuments(WorkOrderId, DocumentId, DocType, VersionRequired, IsDeleted)
            VALUES(@wo2, @docMOULD, 'MOULD_CARD', 2, 0);
    END

    FETCH NEXT FROM devs INTO @devCode, @pt;
END
CLOSE devs; DEALLOCATE devs;
