-- 为开发环境提供仅设备编号（EquipmentNumber）维度的最小演示数据。
-- 注意：不向 ProcessEquipments 表插入任何种子数据（所有环境均如此）。
-- - 不依赖 WorkOrders/SyncJobs.DeviceCode（已移除）；
-- - 幂等：反复执行不报错；
-- - 兼容：若目标表缺失则安全跳过；
-- - 提示：注册页面可直接输入设备编码 SJ-ESOP-DEVIC-0001 读取设备信息。

-- 若缺少关键列（例如 WorkOrders.EquipmentNumber），则跳过整个脚本
-- @skip-if-missing-column dbo.WorkOrders.EquipmentNumber

-- 已禁用：根据“零业务数据初始化”要求，本脚本不再执行任何设备/工单种子。
RETURN;

-- 表存在性保护（CodeFirst 应已创建，若仍缺失则跳过）
IF OBJECT_ID('dbo.ProcessTypes','U') IS NULL RETURN;
IF OBJECT_ID('dbo.Devices','U') IS NULL RETURN;
IF OBJECT_ID('dbo.WorkOrders','U') IS NULL RETURN;

-- 结束（no-op）
