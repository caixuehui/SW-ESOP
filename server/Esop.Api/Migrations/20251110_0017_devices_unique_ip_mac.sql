-- 2025-11-10: Devices 过滤唯一索引（IP/MAC）与辅助索引
SET NOCOUNT ON;
PRINT '==> 0017: Start create filtered unique indexes for Devices';

IF OBJECT_ID('dbo.Devices','U') IS NULL
BEGIN
    PRINT ' - Table dbo.Devices not found, skip.';
    RETURN;
END

-- Unique on TerminalIp where active
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Devices_TerminalIp_Active' AND object_id = OBJECT_ID(N'dbo.Devices'))
BEGIN
    PRINT ' - Create UX_Devices_TerminalIp_Active';
    EXEC('CREATE UNIQUE NONCLUSTERED INDEX UX_Devices_TerminalIp_Active ON dbo.Devices(TerminalIp) WHERE ([IsDeleted]=(0) AND [TerminalIp] IS NOT NULL)');
END
ELSE PRINT ' - UX_Devices_TerminalIp_Active exists, skip';

-- Unique on MacAddress where active
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Devices_MacAddress_Active' AND object_id = OBJECT_ID(N'dbo.Devices'))
BEGIN
    PRINT ' - Create UX_Devices_MacAddress_Active';
    EXEC('CREATE UNIQUE NONCLUSTERED INDEX UX_Devices_MacAddress_Active ON dbo.Devices(MacAddress) WHERE ([IsDeleted]=(0) AND [MacAddress] IS NOT NULL)');
END
ELSE PRINT ' - UX_Devices_MacAddress_Active exists, skip';

-- Helper index on ProcessEquipId
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Devices_ProcessEquipId' AND object_id = OBJECT_ID(N'dbo.Devices'))
BEGIN
    PRINT ' - Create IX_Devices_ProcessEquipId';
    CREATE NONCLUSTERED INDEX IX_Devices_ProcessEquipId ON dbo.Devices(ProcessEquipId) INCLUDE(DeviceCode, IsDeleted);
END
ELSE PRINT ' - IX_Devices_ProcessEquipId exists, skip';

-- Helper index on ProcessType, Status
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Devices_ProcessType_Status' AND object_id = OBJECT_ID(N'dbo.Devices'))
BEGIN
    PRINT ' - Create IX_Devices_ProcessType_Status';
    CREATE NONCLUSTERED INDEX IX_Devices_ProcessType_Status ON dbo.Devices(ProcessType, Status) INCLUDE(IsDeleted, IsEnabled, RegisteredAt);
END
ELSE PRINT ' - IX_Devices_ProcessType_Status exists, skip';

PRINT '==> 0017: Completed.';
