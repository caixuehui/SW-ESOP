using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Esop.Api.Services.Interfaces;

/// <summary>
/// 负责采集并汇总连接健康状态的契约。
/// </summary>
public interface IConnectionHealthMonitor
{
    /// <summary>
    /// 绑定当前使用的连接管理器，便于回调降级策略。
    /// </summary>
    void Attach(IConnectionManager manager);

    /// <summary>
    /// 开始监听指定设备的连接指标。
    /// </summary>
    Task StartMonitoringAsync(string deviceCode);

    /// <summary>
    /// 停止所有连接健康度监听。
    /// </summary>
    Task StopMonitoringAsync();

    /// <summary>
    /// 上报一次正常的连接活动。
    /// </summary>
    void ReportActivity(string protocolName);

    /// <summary>
    /// 上报一次失败事件，可携带错误信息。
    /// </summary>
    void ReportFailure(string protocolName, string error = "");

    /// <summary>
    /// 上报一次异常错误。
    /// </summary>
    void ReportError(string protocolName, string errorMessage);

    /// <summary>
    /// 获取最新的连接健康报告。
    /// </summary>
    ConnectionHealthReport GetHealthReport();

    /// <summary>
    /// 总体健康度变化事件。
    /// </summary>
    event EventHandler<HealthStatusChangedEventArgs>? HealthStatusChanged;

    /// <summary>
    /// 协议被判定需要降级时触发。
    /// </summary>
    event EventHandler<ProtocolDegradedEventArgs>? ProtocolDegraded;

    /// <summary>
    /// 单个协议健康度变化事件。
    /// </summary>
    event EventHandler<ProtocolHealthChangedEventArgs>? ProtocolHealthChanged;
}

/// <summary>
/// 连接健康汇总。
/// </summary>
public class ConnectionHealthReport
{
    /// <summary>
    /// 设备编码。
    /// </summary>
    public string DeviceCode { get; set; } = string.Empty;

    /// <summary>
    /// 当前正在使用的协议。
    /// </summary>
    public string CurrentProtocol { get; set; } = string.Empty;

    /// <summary>
    /// 综合健康度，范围 0-100。
    /// </summary>
    public int OverallHealth { get; set; }

    /// <summary>
    /// 综合健康评分（历史加权）。
    /// </summary>
    public int OverallHealthScore { get; set; }

    /// <summary>
    /// 稳定性评分。
    /// </summary>
    public int StabilityScore { get; set; }

    /// <summary>
    /// 平均延迟（毫秒）。
    /// </summary>
    public long AverageLatency { get; set; }

    /// <summary>
    /// 错误率。
    /// </summary>
    public double ErrorRate { get; set; }

    /// <summary>
    /// 最近一次成功时间。
    /// </summary>
    public DateTime LastSuccess { get; set; }

    /// <summary>
    /// 监控启动时间。
    /// </summary>
    public DateTime MonitoringStartTime { get; set; }

    /// <summary>
    /// 各协议健康度字典。
    /// </summary>
    public Dictionary<string, ProtocolHealthInfo> ProtocolHealth { get; set; } = new();

    /// <summary>
    /// 建议降级的协议。
    /// </summary>
    public string? SuggestedDegradeProtocol { get; set; }

    /// <summary>
    /// 报告生成时间。
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.Now;

    /// <summary>
    /// 调整建议列表。
    /// </summary>
    public List<string> Recommendations { get; set; } = new();

    /// <summary>
    /// 当前状态描述。
    /// </summary>
    public string CurrentStatus { get; set; } = "Disconnected";

    /// <summary>
    /// 协议健康列表。
    /// </summary>
    public List<ProtocolHealthInfo> ProtocolHealthInfos { get; set; } = new();

    /// <summary>
    /// 最近一次错误时间。
    /// </summary>
    public DateTime? LastErrorTime { get; set; }

    /// <summary>
    /// 是否需要人工介入。
    /// </summary>
    public bool RequiresManualIntervention { get; set; }
}

/// <summary>
/// 单个协议的健康指标。
/// </summary>
public class ProtocolHealthInfo
{
    public string ProtocolName { get; set; } = string.Empty;
    public int HealthScore { get; set; }
    public DateTime LastActivity { get; set; }
    public ConnectionStatus Status { get; set; }
    public int FailureCount { get; set; }
    public int SuccessCount { get; set; }
    public TimeSpan AverageResponseTime { get; set; }
    public string? LastError { get; set; }
    public DateTime? LastErrorTime { get; set; }
}

/// <summary>
/// 健康度变化事件。
/// </summary>
public class HealthStatusChangedEventArgs : EventArgs
{
    public string DeviceCode { get; set; } = string.Empty;
    public int NewHealthScore { get; set; }
    public int OldHealthScore { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}

/// <summary>
/// 协议降级事件。
/// </summary>
public class ProtocolDegradedEventArgs : EventArgs
{
    public string DeviceCode { get; set; } = string.Empty;
    public string FromProtocol { get; set; } = string.Empty;
    public string ToProtocol { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}

/// <summary>
/// 协议健康度变化事件。
/// </summary>
public class ProtocolHealthChangedEventArgs : EventArgs
{
    public string ProtocolName { get; set; } = string.Empty;
    public int OldHealthScore { get; set; }
    public int NewHealthScore { get; set; }
    public DateTime Timestamp { get; set; }
}
