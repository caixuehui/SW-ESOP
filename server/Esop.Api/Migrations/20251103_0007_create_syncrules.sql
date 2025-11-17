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
