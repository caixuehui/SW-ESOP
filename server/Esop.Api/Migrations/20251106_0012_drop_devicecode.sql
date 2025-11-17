/* 20251106_0012_drop_devicecode.sql
   目的：在完成按设备编号（EquipmentNumber）回填并验证后，移除 WorkOrders/SyncJobs 表中的 DeviceCode 列。
   注意：本脚本假设 0010_equipment_scope 已执行并上线，且应用层已不再依赖上述两表的 DeviceCode 列。
*/
SET NOCOUNT ON;
PRINT '==> 0012: 开始移除 WorkOrders/SyncJobs 的 DeviceCode 列（若存在）';

-- WorkOrders.DeviceCode
IF EXISTS (SELECT 1 FROM sys.columns WHERE Name = N'DeviceCode' AND Object_ID = Object_ID(N'dbo.WorkOrders'))
BEGIN
    -- 尝试移除依赖该列的索引
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WorkOrders_Device_Schedule' AND object_id = OBJECT_ID(N'dbo.WorkOrders'))
    BEGIN
        PRINT ' - 删除索引 IX_WorkOrders_Device_Schedule';
        DROP INDEX IX_WorkOrders_Device_Schedule ON dbo.WorkOrders;
    END
    PRINT ' - 移除 WorkOrders.DeviceCode';
    ALTER TABLE dbo.WorkOrders DROP COLUMN DeviceCode;
END
ELSE
BEGIN
    PRINT ' - WorkOrders.DeviceCode 不存在，跳过';
END

-- SyncJobs.DeviceCode
IF EXISTS (SELECT 1 FROM sys.columns WHERE Name = N'DeviceCode' AND Object_ID = Object_ID(N'dbo.SyncJobs'))
BEGIN
    -- 尝试移除依赖该列的索引
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SyncJobs_Device_Doc_Ver' AND object_id = OBJECT_ID(N'dbo.SyncJobs'))
    BEGIN
        PRINT ' - 删除索引 IX_SyncJobs_Device_Doc_Ver';
        DROP INDEX IX_SyncJobs_Device_Doc_Ver ON dbo.SyncJobs;
    END
    PRINT ' - 移除 SyncJobs.DeviceCode';
    ALTER TABLE dbo.SyncJobs DROP COLUMN DeviceCode;
END
ELSE
BEGIN
    PRINT ' - SyncJobs.DeviceCode 不存在，跳过';
END

PRINT '==> 0012: 完成';
