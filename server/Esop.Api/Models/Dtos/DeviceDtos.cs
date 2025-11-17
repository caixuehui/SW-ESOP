namespace Esop.Api.Models.Dtos;

/// <summary>
/// ESOP 终端设备 DTO
/// </summary>
public class DeviceSuggestDto
{
    /// <summary>
    /// ESOP设备编号，例如 SJ-ESOP-DEVICE-0001 等
    /// </summary>
    public string SuggestedCode { get; set; } = "";
    /// <summary>
    /// ESOP设备名称，例如 塑胶ESOP终端设备0001 等
    /// </summary>
    public string SuggestedName { get; set; } = "";
    /// <summary>
    /// 是否已注册，例如 是否已注册到该设备 等
    /// </summary>   
    public bool AlreadyRegistered { get; set; }
}

/// <summary>
/// ESOP 终端设备注册请求 DTO
/// </summary>
public class DeviceRegisterRequest
{
    /// <summary>
    /// ESOP 终端 IP 地址，例如 192.168.1.1 等
    /// </summary>
    public string Ip { get; set; } = "";
    /// <summary>
    /// ESOP 终端 MAC 地址，例如 00:11:22:33:44:55 等
    /// </summary>
    public string? Mac { get; set; }
    /// <summary>
    /// 工序类型，例如 SJ/HJ/DPH 等
    /// </summary>
    public string ProcessType { get; set; } = "";
    /// <summary>
    /// 工序设备 ID，GUID 格式
    /// </summary>
    public string EquipmentId { get; set; } = "";
    /// <summary>
    /// 设备编号，例如 SJ-ESOP-DEVIC-0001 等
    /// </summary>
    public string DeviceCode { get; set; } = "";
    /// <summary>
    /// 设备名称，例如 生产设备 等
    /// </summary>
    public string DeviceName { get; set; } = "";
}

/// <summary>
/// ESOP设备登录请求 DTO
/// </summary>
public class DeviceLoginRequest
{
    /// <summary>
    /// 终端 IP 地址，例如 192.168.1.1 等    
    ///   </summary>
    public string Ip { get; set; } = "";
    /// <summary>
    /// 终端 MAC 地址，例如 00:11:22:33:44:55 等
    /// </summary>
    public string? Mac { get; set; }
    /// <summary>
    /// 工序类型，例如 SJ/HJ/DPH 等
    /// </summary>
    public string ProcessType { get; set; } = "";
}

/// <summary>
/// ESOP 设备信息 DTO
/// </summary>
public class DeviceInfoDto
{
    /// <summary>
    /// ESOP 设备编号，例如 SJ-ESOP-DEVIC-0001 等
    /// </summary>
    public string DeviceCode { get; set; } = "";
    /// <summary>
    /// ESOP设备名称，例如 生产设备 等
    /// </summary>
    public string DeviceName { get; set; } = "";
    /// <summary>
    /// ESOP 终端 IP 地址，例如 192.168.1.1 等
    /// </summary>
    public string Ip { get; set; } = "";
    /// <summary>
    /// ESOP 终端 MAC 地址，例如 00:11:22:33:44:55 等
    /// </summary>
    public string? Mac { get; set; }
    /// <summary>
    /// 工序类型，例如 SJ/HJ/DPH 等
    /// </summary>
    public string ProcessType { get; set; } = "";
    /// <summary>
    /// 工序类型名称，例如 塑胶/焊接/动平衡 等
    /// </summary>
    public string ProcessName { get; set; } = "";
    /// <summary>
    /// 工序设备 ID，GUID 格式
    /// </summary>
    public string EquipmentId { get; set; } = "";
    /// <summary>
    /// 工序设备编码，例如 SJ-0001 等
    /// </summary>
    public string EquipmentCode { get; set; } = "";
    /// <summary>
    /// 工序设备名称，例如 塑胶-0001 等
    /// </summary>
    public string EquipmentName { get; set; } = "";
    /// <summary>
    /// 注册时间（UTC）
    /// </summary>
    public DateTime RegisteredAt { get; set; }
}
// 注意：ClientEnvDto 未在代码中定义，此处假设为客户端环境信息 DTO
