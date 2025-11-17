using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 终端设备注册信息（ESOP 终端）。
/// </summary>
[SugarTable("Devices")]
[SugarIndex("UX_Devices_DeviceCode", nameof(DeviceEntity.DeviceCode), OrderByType.Asc, true)]
public class DeviceEntity
{
    /// <summary>
    /// 主键。
    /// </summary>
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }
    /// <summary>
    /// 设备编码（唯一，作为 SignalR 连接及数据库标识）。
    /// </summary>
    [SugarColumn(Length = 64, IsNullable = false)]
    public string DeviceCode { get; set; } = default!;
    /// <summary>
    /// 设备显示名称。
    /// </summary>
    public string DeviceName { get; set; } = default!;
    /// <summary>
    /// 工序类型编码，如 SJ（塑胶）、HJ（焊接）、DPH（打平衡）等。
    /// </summary>
    public string ProcessType { get; set; } = default!; // SJ/HJ/DPH
    /// <summary>
    /// 绑定的工序设备 Id，可空。
    /// </summary>
    public Guid? ProcessEquipId { get; set; }
    /// <summary>
    /// 终端 IP 地址，记录最近上报值。
    /// </summary>
    public string TerminalIp { get; set; } = default!;
    /// <summary>
    /// 终端网卡 MAC 地址，可空。
    /// </summary>
    public string? MacAddress { get; set; }
    /// <summary>
    /// 首次注册时间（UTC）。
    /// </summary>
    public DateTime RegisteredAt { get; set; }
    /// <summary>
    /// 最近一次活跃时间（UTC）。
    /// </summary>
    public DateTime? LastSeenAt { get; set; }
    /// <summary>
    /// 当前状态，例如 Online/Offline/Disabled。
    /// </summary>
    public string Status { get; set; } = "Online";
    /// <summary>
    /// 是否启用。
    /// </summary>
    public bool IsEnabled { get; set; }
    /// <summary>
    /// 软删除标记。
    /// </summary>
    public bool IsDeleted { get; set; }

    // 审计字段
    /// <summary>
    /// 备注。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Remark { get; set; }
    /// <summary>
    /// 创建人。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? CreatedBy { get; set; }
    /// <summary>
    /// 创建时间（UTC）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? CreatedAt { get; set; }
    /// <summary>
    /// 更新人。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? UpdatedBy { get; set; }
    /// <summary>
    /// 更新时间（UTC）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? UpdatedAt { get; set; }
}
