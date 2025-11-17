using Esop.Api.Models.Dtos;

namespace Esop.Api.Services.Interfaces;

/// <summary>
/// 设备注册/登录 服务接口，提供设备注册、登录和查询功能。
/// - 注册：根据设备信息注册新设备。
/// - 登录：根据设备信息验证登录请求。
/// - 查询：根据设备 ID 查询设备信息。
/// </summary>
public interface IDeviceService
{
    /// <summary>
    /// 根据 IP/MAC/工序类型/设备编码 获取注册建议。
    /// - 如果设备已注册，返回已注册信息，AlreadyRegistered=true。
    /// - 如果存在多个匹配项，返回匹配列表，数量为1以上。
    /// <param name="ip">当前 IP 地址</param>
    /// <param name="mac">设备标识/MAC地址（可选）</param>
    /// <param name="processType">工序类型（SJ/HJ/DPH）</param>
    /// <param name="equipmentId">设备 ID（可选）</param>
    /// <returns>设备注册建议</returns>
    /// </summary>
    Task<DeviceSuggestDto> GetRegisterSuggestionAsync(string ip, string? mac, string processType, string? equipmentId);

    /// <summary>
    /// 注册设备，写入 Devices 表并返回注册的设备信息。
    /// <param name="request">注册请求参数</param>
    /// <returns>注册的设备信息</returns>
    /// </summary>
    Task<DeviceInfoDto> RegisterAsync(DeviceRegisterRequest request);

    /// <summary>
    /// 登录设备，根据 IP/MAC/工序类型/设备编码 验证登录请求。
    /// - 如果设备已注册，返回已注册信息。
    /// - 如果存在多个匹配项，返回匹配列表，数量为1以上。
    /// <param name="request">登录请求参数</param>
    /// <returns>注册的设备信息（如果存在），否则为 null</returns>
    /// </summary>
    Task<DeviceInfoDto?> LoginAsync(DeviceLoginRequest request);

    /// <summary>
    /// 获取设备信息，根据设备编码查询设备注册信息。
    /// <param name="deviceCode">设备编码</param>
    /// <returns>设备注册信息（如果存在），否则为 null</returns>
   /// </summary>
    Task<DeviceInfoDto?> GetDeviceInfoAsync(string deviceCode);
}
