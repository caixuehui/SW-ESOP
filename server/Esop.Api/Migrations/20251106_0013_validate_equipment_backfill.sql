/* 20251106_0013_validate_equipment_backfill.sql
   目的：一次性校验报告，核对按设备编号（EquipmentNumber）回填后的完整性，输出问题汇总与样例。
   说明：仅输出与打印，不修改数据。
*/
SET NOCOUNT ON;
PRINT '==> 0013: 校验 EquipmentNumber 回填完整性';

-- 1) WorkOrders 缺失 EquipmentNumber
DECLARE @woMissing INT = (
    SELECT COUNT(1) FROM dbo.WorkOrders WITH (NOLOCK)
    WHERE ISNULL(EquipmentNumber, '') = '' AND IsDeleted = 0 AND IsEnabled = 1
);
PRINT ' - WorkOrders 缺失 EquipmentNumber 数量: ' + CAST(@woMissing AS NVARCHAR(32));
IF (@woMissing > 0)
BEGIN
    RAISERROR('WARN: 存在 WorkOrders.EquipmentNumber 为空的记录', 10, 1) WITH NOWAIT;
    SELECT TOP 20 Id, Code, ScheduleTime, Status FROM dbo.WorkOrders WITH (NOLOCK)
    WHERE ISNULL(EquipmentNumber, '') = '' AND IsDeleted = 0 AND IsEnabled = 1
    ORDER BY ScheduleTime DESC;
END

-- 2) SyncJobs 缺失 EquipmentNumber
DECLARE @jobMissing INT = (
    SELECT COUNT(1) FROM dbo.SyncJobs WITH (NOLOCK)
    WHERE ISNULL(EquipmentNumber, '') = '' AND IsDeleted = 0
);
PRINT ' - SyncJobs 缺失 EquipmentNumber 数量: ' + CAST(@jobMissing AS NVARCHAR(32));
IF (@jobMissing > 0)
BEGIN
    RAISERROR('WARN: 存在 SyncJobs.EquipmentNumber 为空的记录', 10, 1) WITH NOWAIT;
    SELECT TOP 20 Id, Source, Path, Status, CreatedAt, UpdatedAt FROM dbo.SyncJobs WITH (NOLOCK)
    WHERE ISNULL(EquipmentNumber, '') = '' AND IsDeleted = 0
    ORDER BY CASE WHEN UpdatedAt IS NULL THEN 1 ELSE 0 END,
             UpdatedAt DESC,
             Id DESC;
END

-- 3) 设备与工序设备绑定情况（设备未绑定工序设备）
DECLARE @devUnbound INT = (
    SELECT COUNT(1) FROM dbo.Devices d WITH (NOLOCK)
    WHERE d.IsDeleted = 0 AND d.IsEnabled = 1 AND d.ProcessEquipId IS NULL
);
PRINT ' - Devices 未绑定工序设备的数量: ' + CAST(@devUnbound AS NVARCHAR(32));
IF (@devUnbound > 0)
BEGIN
    RAISERROR('WARN: 存在未绑定工序设备的 Devices 记录', 10, 1) WITH NOWAIT;
    SELECT TOP 20 d.DeviceCode, d.DeviceName, d.ProcessType, d.CreatedAt, d.UpdatedAt FROM dbo.Devices d WITH (NOLOCK)
    WHERE d.IsDeleted = 0 AND d.IsEnabled = 1 AND d.ProcessEquipId IS NULL
    ORDER BY CASE WHEN d.UpdatedAt IS NULL THEN 1 ELSE 0 END,
             d.UpdatedAt DESC;
END

-- 4) 工序设备维度 - 未绑定任何设备的工序设备（仅提示）
DECLARE @equipNoBind INT = (
    SELECT COUNT(1) FROM dbo.ProcessEquipments pe WITH (NOLOCK)
    WHERE pe.IsDeleted = 0 AND pe.IsEnabled = 1 AND NOT EXISTS(
        SELECT 1 FROM dbo.Devices d WITH (NOLOCK) WHERE d.IsDeleted = 0 AND d.ProcessEquipId = pe.Id
    )
);
PRINT ' - 未绑定终端的工序设备数量: ' + CAST(@equipNoBind AS NVARCHAR(32));
IF (@equipNoBind > 0)
BEGIN
    RAISERROR('INFO: 存在未有设备绑定的工序设备，这不影响分发但请确认期望', 10, 1) WITH NOWAIT;
    SELECT TOP 20 pe.Number, pe.Name, pe.ProcessType, pe.CreatedAt, pe.UpdatedAt FROM dbo.ProcessEquipments pe WITH (NOLOCK)
    WHERE pe.IsDeleted = 0 AND pe.IsEnabled = 1 AND NOT EXISTS(
        SELECT 1 FROM dbo.Devices d WITH (NOLOCK) WHERE d.IsDeleted = 0 AND d.ProcessEquipId = pe.Id
    )
    ORDER BY CASE WHEN pe.UpdatedAt IS NULL THEN 1 ELSE 0 END,
             pe.UpdatedAt DESC;
END

PRINT '==> 0013: 完成';
