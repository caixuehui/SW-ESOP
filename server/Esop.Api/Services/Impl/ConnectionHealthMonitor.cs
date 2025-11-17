using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Esop.Api.Services.Interfaces;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 连接健康监控器实现
/// </summary>
public class ConnectionHealthMonitor : IConnectionHealthMonitor
{
    private readonly ConcurrentDictionary<string, ProtocolHealthInfo> _protocolHealth = new();
    private readonly ConcurrentDictionary<string, ConnectionHealthReport> _connectionReports = new();
    private Timer? _monitoringTimer;
    private IConnectionManager? _currentConnectionManager;
    private bool _isMonitoring = false;
    private readonly object _lock = new object();
    private string? _deviceCode;


    public event EventHandler<HealthStatusChangedEventArgs>? HealthStatusChanged;
    public event EventHandler<ProtocolDegradedEventArgs>? ProtocolDegraded;
    public event EventHandler<ProtocolHealthChangedEventArgs>? ProtocolHealthChanged;

    public void Attach(IConnectionManager manager)
    {
        _currentConnectionManager = manager;
    }
    public async Task StartMonitoringAsync(string deviceCode)
    {
        lock (_lock)
        {
            if (_isMonitoring) return;
            
            _isMonitoring = true;
            _deviceCode = deviceCode;
        }

        // 初始化协议健康信息
        var protocolNames = _currentConnectionManager?.GetAvailableProtocols() ?? new[] { "SignalR", "SSE", "Polling" };
        _protocolHealth.Clear();
        foreach (var protocolName in protocolNames)
        {
            _protocolHealth[protocolName] = new ProtocolHealthInfo
            {
                ProtocolName = protocolName,
                HealthScore = protocolName == "SignalR" ? 100 : protocolName == "SSE" ? 80 : 60,
                LastActivity = DateTime.Now,
                Status = ConnectionStatus.Connected,
                FailureCount = 0,
                SuccessCount = 0,
                AverageResponseTime = TimeSpan.Zero
            };
        }

        // 启动监控定时器（每10秒检查一次）
        _monitoringTimer = new Timer(MonitorCallback, null, TimeSpan.Zero, TimeSpan.FromSeconds(10));
        
        await Task.CompletedTask;
        Console.WriteLine("连接健康监控器已启动");
    }

    public async Task StopMonitoringAsync()
    {
        lock (_lock)
        {
            if (!_isMonitoring) return;
            
            _isMonitoring = false;
            _currentConnectionManager = null;
        }

        _monitoringTimer?.Dispose();
        _monitoringTimer = null;
        
        _protocolHealth.Clear();
        _connectionReports.Clear();
        _deviceCode = null;
        
        await Task.CompletedTask;
        Console.WriteLine("连接健康监控器已停止");
    }

    public void ReportActivity(string protocolName)
    {
        var healthInfo = _protocolHealth.GetOrAdd(protocolName, name => new ProtocolHealthInfo
        {
            ProtocolName = name,
            HealthScore = 80,
            LastActivity = DateTime.Now,
            Status = ConnectionStatus.Connected
        });

        int previousScore;
        int currentScore;
        lock (healthInfo)
        {
            previousScore = healthInfo.HealthScore;
            healthInfo.LastActivity = DateTime.Now;
            healthInfo.SuccessCount++;
            healthInfo.FailureCount = 0;
            healthInfo.Status = ConnectionStatus.Connected;
            healthInfo.HealthScore = Math.Min(100, healthInfo.HealthScore + 2);
            currentScore = healthInfo.HealthScore;
        }

        UpdateHealthScore(protocolName, previousScore, currentScore, "连接活动");
    }

    public void ReportError(string protocolName, string errorMessage)
    {
        ReportFailure(protocolName, errorMessage);
    }

    public void ReportFailure(string protocolName, string error = "")
    {
        var healthInfo = _protocolHealth.GetOrAdd(protocolName, name => new ProtocolHealthInfo
        {
            ProtocolName = name,
            HealthScore = 70,
            LastActivity = DateTime.Now,
            Status = ConnectionStatus.Disconnected
        });

        int previousScore;
        int currentScore;
        lock (healthInfo)
        {
            previousScore = healthInfo.HealthScore;
            healthInfo.FailureCount++;
            healthInfo.LastError = error;
            healthInfo.LastErrorTime = DateTime.Now;
            healthInfo.Status = ConnectionStatus.Degraded;
            healthInfo.HealthScore = Math.Max(0, healthInfo.HealthScore - 12);
            currentScore = healthInfo.HealthScore;
        }

        var reason = string.IsNullOrWhiteSpace(error) ? "连接失败" : error;
        UpdateHealthScore(protocolName, previousScore, currentScore, reason);
    }

    public void ReportResponseTime(string protocolName, TimeSpan responseTime)
    {
        if (!_protocolHealth.TryGetValue(protocolName, out var healthInfo))
        {
            return;
        }

        int previousScore;
        int currentScore;
        lock (healthInfo)
        {
            previousScore = healthInfo.HealthScore;

            if (healthInfo.SuccessCount == 0)
            {
                healthInfo.AverageResponseTime = responseTime;
            }
            else
            {
                healthInfo.AverageResponseTime = TimeSpan.FromTicks(
                    (healthInfo.AverageResponseTime.Ticks * 9 + responseTime.Ticks) / 10);
            }

            if (responseTime > TimeSpan.FromSeconds(5))
            {
                healthInfo.HealthScore = Math.Max(0, healthInfo.HealthScore - 3);
            }
            else if (responseTime < TimeSpan.FromSeconds(1))
            {
                healthInfo.HealthScore = Math.Min(100, healthInfo.HealthScore + 1);
            }

            currentScore = healthInfo.HealthScore;
        }

        UpdateHealthScore(protocolName, previousScore, currentScore, $"响应耗时 {responseTime.TotalMilliseconds:N0}ms");
    }

    public ConnectionHealthReport GetHealthReport()
    {
        var report = new ConnectionHealthReport
        {
            Timestamp = DateTime.Now,
            CurrentProtocol = _currentConnectionManager?.CurrentProtocolName ?? "None",
            CurrentStatus = (_currentConnectionManager?.Status.ToString() ?? "Disconnected"),
            OverallHealthScore = CalculateOverallHealthScore(),
            ProtocolHealthInfos = _protocolHealth.Values.Select(healthInfo => new Interfaces.ProtocolHealthInfo
            {
                ProtocolName = healthInfo.ProtocolName,
                HealthScore = healthInfo.HealthScore,
                LastActivity = healthInfo.LastActivity,
                Status = healthInfo.Status,
                FailureCount = healthInfo.FailureCount,
                SuccessCount = healthInfo.SuccessCount,
                AverageResponseTime = healthInfo.AverageResponseTime,
                LastError = healthInfo.LastError,
                LastErrorTime = healthInfo.LastErrorTime
            }).ToList(),
            Recommendations = GenerateRecommendations()
        };

        _connectionReports[report.Timestamp.ToString("yyyyMMddHHmmss")] = report;
        return report;
    }

    public IReadOnlyList<ConnectionHealthReport> GetHistoricalReports(int count = 10)
    {
        return _connectionReports.Values
            .OrderByDescending(r => r.Timestamp)
            .Take(count)
            .ToList()
            .AsReadOnly();
    }

    /// <summary>
    /// 监控回调
    /// </summary>
    private async void MonitorCallback(object? state)
    {
        if (!_isMonitoring || _currentConnectionManager == null) return;

        try
        {
            // 检查所有协议的健康状态
            var protocolNames = _currentConnectionManager.GetAvailableProtocols();
            foreach (var protocolName in protocolNames)
            {
                var protocol = _currentConnectionManager.GetProtocolByName(protocolName);
                if (protocol != null)
                {
                    await CheckProtocolHealthAsync(protocol);
                }
            }

            // 生成健康报告
            var report = GetHealthReport();
            
            // 如果整体健康度低，触发警报
            if (report.OverallHealthScore < 30)
            {
                Console.WriteLine($"警告：整体连接健康度低 ({report.OverallHealthScore})");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"健康监控异常: {ex.Message}");
        }
    }

    /// <summary>
    /// 检查协议健康状态
    /// </summary>
    private async Task CheckProtocolHealthAsync(IConnectionProtocol protocol)
    {
        if (!_protocolHealth.TryGetValue(protocol.ProtocolName, out var healthInfo))
            return;

        var oldHealthScore = healthInfo.HealthScore;
        int newHealthScore;

        lock (healthInfo)
        {
            healthInfo.Status = protocol.Status;
            healthInfo.HealthScore = protocol.HealthScore;

            if (protocol.LastActivity < DateTime.Now.AddMinutes(-1))
            {
                healthInfo.HealthScore = Math.Max(0, healthInfo.HealthScore - 5);
            }

            if (protocol.Status == ConnectionStatus.Failed)
            {
                healthInfo.HealthScore = Math.Max(0, healthInfo.HealthScore - 15);
            }

            newHealthScore = healthInfo.HealthScore;
        }

        if (newHealthScore != oldHealthScore)
        {
            UpdateHealthScore(protocol.ProtocolName, oldHealthScore, newHealthScore, "周期检查");
        }

        // 如果当前协议健康度低，通知连接管理器降级
        if (_currentConnectionManager?.CurrentProtocolName == protocol.ProtocolName && 
            healthInfo.HealthScore < 50)
        {
            await _currentConnectionManager.OnHealthDegradedAsync(protocol.ProtocolName, healthInfo.HealthScore);
        }
        
        // 如果其他协议健康度恢复，通知连接管理器升级
        else if (_currentConnectionManager?.CurrentProtocolName != protocol.ProtocolName && 
                 healthInfo.HealthScore >= 80 && _currentConnectionManager != null)
        {
            await _currentConnectionManager.OnHealthImprovedAsync(protocol.ProtocolName, healthInfo.HealthScore);
        }
    }

    /// <summary>
    /// 更新健康度分数并触发事件
    /// </summary>
    private void UpdateHealthScore(string protocolName, int oldHealthScore, int newHealthScore, string? reason = null)
    {
        if (!_protocolHealth.TryGetValue(protocolName, out var healthInfo))
        {
            return;
        }

        var overallBefore = CalculateOverallHealthScore();

        lock (healthInfo)
        {
            healthInfo.HealthScore = newHealthScore;
        }

        if (oldHealthScore != newHealthScore)
        {
            ProtocolHealthChanged?.Invoke(this, new ProtocolHealthChangedEventArgs
            {
                ProtocolName = protocolName,
                OldHealthScore = oldHealthScore,
                NewHealthScore = newHealthScore,
                Timestamp = DateTime.Now
            });
        }

        if (newHealthScore < 40 && oldHealthScore >= 40)
        {
            OnProtocolDegraded(protocolName, oldHealthScore, newHealthScore, reason);
        }

        var overallAfter = CalculateOverallHealthScore();
        if (overallAfter != overallBefore)
        {
            HealthStatusChanged?.Invoke(this, new HealthStatusChangedEventArgs
            {
                DeviceCode = _deviceCode ?? string.Empty,
                OldHealthScore = overallBefore,
                NewHealthScore = overallAfter,
                Reason = reason ?? $"协议 {protocolName} 健康度更新",
                Timestamp = DateTime.Now
            });
        }
    }

    /// <summary>
    /// 处理协议降级
    /// </summary>
    private void OnProtocolDegraded(string protocolName, int oldHealthScore, int newHealthScore, string? reason = null)
    {
        var message = reason ?? $"健康度从 {oldHealthScore} 降至 {newHealthScore}";

        ProtocolDegraded?.Invoke(this, new ProtocolDegradedEventArgs
        {
            DeviceCode = _deviceCode ?? "System",
            FromProtocol = protocolName,
            ToProtocol = "Degraded",
            Reason = message,
            Timestamp = DateTime.Now
        });

        Console.WriteLine($"协议 {protocolName} 降级: {message}");
    }

    /// <summary>
    /// 计算整体健康度分数
    /// </summary>
    private int CalculateOverallHealthScore()
    {
        if (_protocolHealth.IsEmpty) return 0;
        
        var currentProtocol = _currentConnectionManager?.CurrentProtocolName;
        var currentHealth = _protocolHealth.Values
            .Where(h => h.ProtocolName == currentProtocol)
            .Select(h => h.HealthScore)
            .FirstOrDefault();
        
        // 优先使用当前协议的健康度，如果没有则使用最高健康度
        return currentHealth > 0 ? currentHealth : _protocolHealth.Values.Max(h => h.HealthScore);
    }

    /// <summary>
    /// 生成健康建议
    /// </summary>
    private List<string> GenerateRecommendations()
    {
        var recommendations = new List<string>();
        var overallHealth = CalculateOverallHealthScore();

        if (overallHealth < 30)
        {
            recommendations.Add("整体连接健康度极低，建议检查网络连接和服务器状态");
        }
        else if (overallHealth < 60)
        {
            recommendations.Add("连接健康度一般，建议优化网络环境或切换到更稳定的协议");
        }

        // 检查各个协议的健康状况
        foreach (var healthInfo in _protocolHealth.Values)
        {
            if (healthInfo.HealthScore < 40)
            {
                recommendations.Add($"协议 {healthInfo.ProtocolName} 健康度低 ({healthInfo.HealthScore})，建议避免使用");
            }
            
            if (healthInfo.FailureCount > 5)
            {
                recommendations.Add($"协议 {healthInfo.ProtocolName} 失败次数过多 ({healthInfo.FailureCount})，可能存在配置问题");
            }
            
            if (healthInfo.AverageResponseTime > TimeSpan.FromSeconds(3))
            {
                recommendations.Add($"协议 {healthInfo.ProtocolName} 响应时间过长 ({healthInfo.AverageResponseTime.TotalSeconds:F1}s)，建议优化");
            }
        }

        return recommendations;
    }

    /// <summary>
    /// 协议健康信息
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
}