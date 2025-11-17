using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Esop.Api.Services.Interfaces;

/// <summary>
/// 统一抽象的实时通信协议接口。
/// </summary>
public interface IConnectionProtocol
{
    /// <summary>
    /// 协议名称。
    /// </summary>
    string ProtocolName { get; }

    /// <summary>
    /// 协议优先级，数值越小优先级越高。
    /// </summary>
    int Priority { get; }

    /// <summary>
    /// 当前环境是否支持该协议。
    /// </summary>
    bool IsSupported { get; }

    /// <summary>
    /// 建立连接。
    /// </summary>
    Task<bool> ConnectAsync(string deviceCode);

    /// <summary>
    /// 断开连接。
    /// </summary>
    Task DisconnectAsync();

    /// <summary>
    /// 发送消息。
    /// </summary>
    Task<bool> SendAsync(string eventName, object data);

    /// <summary>
    /// 当前协议状态。
    /// </summary>
    ConnectionStatus Status { get; }

    /// <summary>
    /// 协议健康分值（0-100）。
    /// </summary>
    int HealthScore { get; }

    /// <summary>
    /// 协议最近一次活动时间。
    /// </summary>
    DateTime LastActivity { get; }
}

/// <summary>
/// 连接状态。
/// </summary>
public enum ConnectionStatus
{
    /// <summary>
    /// 未连接。
    /// </summary>
    Disconnected,

    /// <summary>
    /// 正在连接。
    /// </summary>
    Connecting,

    /// <summary>
    /// 已连接。
    /// </summary>
    Connected,

    /// <summary>
    /// 正在重连。
    /// </summary>
    Reconnecting,

    /// <summary>
    /// 连接失败。
    /// </summary>
    Failed,

    /// <summary>
    /// 连接降级。
    /// </summary>
    Degraded
}

/// <summary>
/// 在多协议策略下管理终端连接。
/// </summary>
public interface IConnectionManager
{
    /// <summary>
    /// 当前使用的连接协议。
    /// </summary>
    IConnectionProtocol CurrentProtocol { get; }

    /// <summary>
    /// 当前协议名称。
    /// </summary>
    string CurrentProtocolName { get; }

    /// <summary>
    /// 当前连接状态。
    /// </summary>
    ConnectionStatus Status { get; }

    /// <summary>
    /// 当前连接的健康分值。
    /// </summary>
    int HealthScore { get; }

    /// <summary>
    /// 最后一次活动时间。
    /// </summary>
    DateTime LastActivity { get; }

    /// <summary>
    /// 根据优先级尝试连接终端。
    /// </summary>
    Task<bool> ConnectAsync(string deviceCode);

    /// <summary>
    /// 断开当前连接。
    /// </summary>
    Task DisconnectAsync();

    /// <summary>
    /// 发送消息到终端。
    /// </summary>
    Task<bool> SendAsync(string eventName, object data);

    /// <summary>
    /// 手动降级到指定协议。
    /// </summary>
    Task<bool> DegradeToProtocolAsync(string protocolName);

    /// <summary>
    /// 获取所有协议状态视图。
    /// </summary>
    IReadOnlyDictionary<string, ProtocolStatus> GetProtocolStatuses();

    /// <summary>
    /// 通过名称获取协议实例。
    /// </summary>
    IConnectionProtocol? GetProtocolByName(string protocolName);

    /// <summary>
    /// 获取支持的协议名称列表。
    /// </summary>
    IReadOnlyList<string> GetAvailableProtocols();

    /// <summary>
    /// 当协议健康度提升时的回调。
    /// </summary>
    Task OnHealthImprovedAsync(string protocolName, int healthScore);

    /// <summary>
    /// 当协议健康度下降时的回调。
    /// </summary>
    Task OnHealthDegradedAsync(string protocolName, int healthScore);
}

/// <summary>
/// 协议状态摘要。
/// </summary>
public class ProtocolStatus
{
    /// <summary>
    /// 协议名称。
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 协议优先级。
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// 是否支持当前环境。
    /// </summary>
    public bool IsSupported { get; set; }

    /// <summary>
    /// 协议状态。
    /// </summary>
    public ConnectionStatus Status { get; set; }

    /// <summary>
    /// 健康分值。
    /// </summary>
    public int HealthScore { get; set; }

    /// <summary>
    /// 最后活动时间。
    /// </summary>
    public DateTime LastActivity { get; set; }

    /// <summary>
    /// 当前检测到的延迟（毫秒）。
    /// </summary>
    public long Latency { get; set; }

    /// <summary>
    /// 错误次数。
    /// </summary>
    public int ErrorCount { get; set; }
}
