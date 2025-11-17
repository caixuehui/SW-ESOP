namespace Esop.Api.Models.Dtos.Admin;

/// <summary>
/// ESOP设备简要信息 DTO，用于列表展示
/// </summary>
public class DeviceBrief
{
    /// <summary>ESOP设备唯一标识 Guid</summary>
    public Guid Id { get; set; }
    /// <summary>ESOP设备编码</summary>
    public string DeviceCode { get; set; } = string.Empty;
    /// <summary>ESOP设备名称</summary>
    public string DeviceName { get; set; } = string.Empty;
    /// <summary>工序类型 SJ/HJ/DPH 等</summary>
    public string ProcessType { get; set; } = string.Empty;
    /// <summary>ESOP设备状态 Online/Offline/Disabled 等</summary>
    public string Status { get; set; } = string.Empty;
    /// <summary>是否启用</summary>
    public bool IsEnabled { get; set; }
    /// <summary>关联的工序设备编号（如果有）</summary>
    public string? EquipmentNumber { get; set; }
}

/// <summary>
/// 设备详细信息 DTO，用于查看详情
/// </summary>
public class DeviceAdminDetail
{
    public Guid Id { get; set; }
    public string DeviceCode { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string ProcessType { get; set; } = string.Empty;
    public Guid? ProcessEquipId { get; set; }
    public string? EquipmentNumber { get; set; }
    public string? EquipmentName { get; set; }
    public string TerminalIp { get; set; } = string.Empty;
    public string? MacAddress { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public DateTime RegisteredAt { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public string? Remark { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? CreatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// 新建设备 DTO，用于添加到 Admin 终端管理。
/// 如果 DeviceCode 为 null 或 "AUTO"，则自动生成以当前前缀+随机4位数字的唯一编码。
/// </summary>
public class DeviceCreateDto
{
    public string? DeviceCode { get; set; }
    public string? DeviceName { get; set; }
    public string ProcessType { get; set; } = string.Empty; // SJ/HJ/DPH
    public Guid? ProcessEquipId { get; set; }
    public string TerminalIp { get; set; } = string.Empty;
    public string? MacAddress { get; set; }
    public string Status { get; set; } = "Online"; // 初始状态 Online / Offline / Disabled
    public bool IsEnabled { get; set; } = true;
    public string? Remark { get; set; }
}

/// <summary>
/// 更新设备 DTO，用于修改设备信息。
/// 可以选择性更新 DeviceName, ProcessEquipId, TerminalIp, MacAddress, Status, IsEnabled, Remark 等字段。
/// </summary>
public class DeviceUpdateDto
{
    public string? DeviceName { get; set; }
    public Guid? ProcessEquipId { get; set; }
    public string? TerminalIp { get; set; }
    public string? MacAddress { get; set; }
    public string? Status { get; set; }
    public bool? IsEnabled { get; set; }
    public string? Remark { get; set; }
}

/// <summary>
/// 删除设备 DTO，用于批量删除设备。
/// 接收一个设备 ID 列表，删除列表中的所有设备。
/// </summary>
public class DeviceIdsRequest
{
    public List<Guid> Ids { get; set; } = new();
}

/// <summary>
/// 批量启用/禁用设备 DTO，用于批量修改设备的启用状态。
/// 接收一个设备 ID 列表和一个 IsEnabled 标志，将列表中的所有设备设置为指定的启用状态。
/// </summary>
public class DeviceEnabledRequest
{
    public bool IsEnabled { get; set; }
}

/// <summary>
/// 更新设备状态 DTO，用于批量修改设备的状态。
/// 接收一个设备 ID 列表和一个 Status 字符串，将列表中的所有设备设置为指定的状态。
/// </summary>
public class DeviceStatusRequest
{
    public string? Status { get; set; }
}

/// <summary>
/// 批量启用/禁用设备 DTO，用于批量修改设备的启用状态。
/// 接收一个设备 ID 列表和一个 IsEnabled 标志，将列表中的所有设备设置为指定的启用状态。
/// </summary>
public class DeviceBatchEnableRequest
{
    public List<Guid> Ids { get; set; } = new();
    public bool IsEnabled { get; set; }
}

/// <summary>
/// 批量绑定/解绑设备 DTO，用于批量修改设备的关联处理设备。
/// 接收一个设备 ID 列表和一个 ProcessEquipId，将列表中的所有设备设置为指定的关联处理设备。
/// </summary>
public class DeviceBatchBindRequest
{
    public List<Guid> Ids { get; set; } = new();
    public Guid ProcessEquipId { get; set; }
}

/// <summary>
/// 批量解绑设备 DTO，用于批量修改设备的关联处理设备。
/// 接收一个设备 ID 列表，将列表中的所有设备设置为无关联处理设备。
/// </summary>
public class DeviceBatchUnbindRequest
{
    public List<Guid> Ids { get; set; } = new();
}
