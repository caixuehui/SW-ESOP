-- 为除 SJ-ESOP-DEVIC-0001 外的所有设备补充两张今日工单并关联文档（幂等）
-- 若 WorkOrders.DeviceCode 列不存在（新库或已完成 0012），则跳过本脚本
-- @skip-if-missing-column dbo.WorkOrders.DeviceCode
-- 已禁用：根据“零业务数据初始化”要求，整个脚本不再执行任何种子写入。
RETURN;

IF COL_LENGTH('dbo.WorkOrders','DeviceCode') IS NULL
BEGIN
    PRINT '0004: WorkOrders.DeviceCode 不存在，跳过按设备造工单脚本';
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

;WITH D AS (
    SELECT DeviceCode, ProcessType FROM dbo.Devices WITH (NOLOCK)
    WHERE IsDeleted=0 AND DeviceCode <> 'SJ-ESOP-DEVIC-0001'
)
SELECT * INTO #D FROM D;

DECLARE @dc NVARCHAR(64), @pt NVARCHAR(16);
DECLARE c CURSOR FAST_FORWARD FOR SELECT DeviceCode, ProcessType FROM #D;
OPEN c; FETCH NEXT FROM c INTO @dc, @pt;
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

    FETCH NEXT FROM c INTO @dc, @pt;
END
CLOSE c; DEALLOCATE c;

DROP TABLE #D;
