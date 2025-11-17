using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Esop.Api.Hubs;
using Esop.Api.Services.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 连接管理服务，实现多协议自动降级与健康监测。
/// </summary>
public class ConnectionManager : IConnectionManager
{
    private readonly List<IConnectionProtocol> _protocols = new();
    private readonly IConnectionHealthMonitor _healthMonitor;
    private readonly IDataConsistencyService _dataConsistencyService;
    private readonly object _syncRoot = new();
    private IConnectionProtocol? _currentProtocol;
    private string? _currentDeviceCode;
    private bool _initialized;

    public ConnectionManager(
        IHubContext<EsopHub> hubContext,
        IConnectionHealthMonitor healthMonitor,
        IDataConsistencyService dataConsistencyService)
    {
        _healthMonitor = healthMonitor;
        _dataConsistencyService = dataConsistencyService;
        _healthMonitor.Attach(this);
        InitializeProtocols(hubContext);
    }

    public IConnectionProtocol CurrentProtocol => _currentProtocol ?? NullProtocol.Instance;

    public string CurrentProtocolName => CurrentProtocol.ProtocolName;

    public ConnectionStatus Status => CurrentProtocol.Status;

    public int HealthScore => CurrentProtocol.HealthScore;

    public DateTime LastActivity => CurrentProtocol.LastActivity;

    public async Task<bool> ConnectAsync(string deviceCode)
    {
        lock (_syncRoot)
        {
            _currentDeviceCode = deviceCode;
        }

        foreach (var protocol in _protocols.Where(p => p.IsSupported).OrderBy(p => p.Priority))
        {
            try
            {
                if (!await protocol.ConnectAsync(deviceCode))
                {
                    continue;
                }

                lock (_syncRoot)
                {
                    _currentProtocol = protocol;
                }

                await _healthMonitor.StartMonitoringAsync(deviceCode);
                return true;
            }
            catch (Exception ex)
            {
                _healthMonitor.ReportError(protocol.ProtocolName, ex.Message);
            }
        }

        return false;
    }

    public async Task DisconnectAsync()
    {
        var protocol = _currentProtocol;
        if (protocol != null)
        {
            await protocol.DisconnectAsync();
        }

        await _healthMonitor.StopMonitoringAsync();

        lock (_syncRoot)
        {
            _currentProtocol = null;
            _currentDeviceCode = null;
        }
    }

    public async Task<bool> SendAsync(string eventName, object data)
    {
        if (_currentProtocol == null || string.IsNullOrEmpty(_currentDeviceCode))
        {
            return false;
        }

        try
        {
            await _dataConsistencyService.SetLastSyncTimestampAsync(_currentDeviceCode, DateTime.Now);

            if (await _currentProtocol.SendAsync(eventName, data))
            {
                _healthMonitor.ReportActivity(_currentProtocol.ProtocolName);
                return true;
            }

            _healthMonitor.ReportFailure(_currentProtocol.ProtocolName);
            return await TryFallbackSendAsync(eventName, data);
        }
        catch (Exception ex)
        {
            _healthMonitor.ReportFailure(_currentProtocol.ProtocolName, ex.Message);
            return await TryFallbackSendAsync(eventName, data);
        }
    }

    public async Task<bool> DegradeToProtocolAsync(string protocolName)
    {
        var protocol = _protocols.FirstOrDefault(p =>
            p.ProtocolName.Equals(protocolName, StringComparison.OrdinalIgnoreCase));

        if (protocol == null || !protocol.IsSupported)
        {
            return false;
        }

        if (string.Equals(_currentProtocol?.ProtocolName, protocol.ProtocolName, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return await SwitchToProtocolAsync(protocol);
    }

    public IReadOnlyDictionary<string, ProtocolStatus> GetProtocolStatuses()
    {
        return _protocols.ToDictionary(
            protocol => protocol.ProtocolName,
            protocol => new ProtocolStatus
            {
                Name = protocol.ProtocolName,
                Priority = protocol.Priority,
                IsSupported = protocol.IsSupported,
                Status = protocol.Status,
                HealthScore = protocol.HealthScore,
                LastActivity = protocol.LastActivity,
                Latency = 0,
                ErrorCount = 0
            });
    }

    public IConnectionProtocol? GetProtocolByName(string protocolName)
    {
        return _protocols.FirstOrDefault(p =>
            p.ProtocolName.Equals(protocolName, StringComparison.OrdinalIgnoreCase));
    }

    public IReadOnlyList<string> GetAvailableProtocols()
    {
        return _protocols.Select(p => p.ProtocolName).ToList().AsReadOnly();
    }

    public async Task OnHealthImprovedAsync(string protocolName, int healthScore)
    {
        if (_currentProtocol == null || string.IsNullOrEmpty(_currentDeviceCode))
        {
            return;
        }

        var candidate = _protocols
            .Where(p => p.IsSupported)
            .FirstOrDefault(p =>
                p.ProtocolName.Equals(protocolName, StringComparison.OrdinalIgnoreCase));

        if (candidate == null)
        {
            return;
        }

        if (candidate.Priority < _currentProtocol.Priority && healthScore >= 80)
        {
            await SwitchToProtocolAsync(candidate);
        }
    }

    public async Task OnHealthDegradedAsync(string protocolName, int healthScore)
    {
        if (_currentProtocol == null || string.IsNullOrEmpty(_currentDeviceCode))
        {
            return;
        }

        if (!_currentProtocol.ProtocolName.Equals(protocolName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (healthScore >= 50)
        {
            return;
        }

        var next = _protocols
            .Where(p => p.IsSupported && p.Priority > _currentProtocol.Priority)
            .OrderBy(p => p.Priority)
            .FirstOrDefault();

        if (next != null)
        {
            await SwitchToProtocolAsync(next);
        }
    }

    public IConnectionProtocol? GetCurrentProtocol() => _currentProtocol;

    public async Task<bool> SwitchProtocolAsync(string protocolName)
    {
        var protocol = GetProtocolByName(protocolName);
        if (protocol == null)
        {
            return false;
        }

        return await SwitchToProtocolAsync(protocol);
    }

    private async Task<bool> TryFallbackSendAsync(string eventName, object data)
    {
        if (string.IsNullOrEmpty(_currentDeviceCode))
        {
            return false;
        }

        var currentPriority = _currentProtocol?.Priority ?? int.MaxValue;
        var fallbacks = _protocols
            .Where(p => p.IsSupported && p.Priority > currentPriority)
            .OrderBy(p => p.Priority);

        foreach (var protocol in fallbacks)
        {
            try
            {
                if (!await protocol.ConnectAsync(_currentDeviceCode))
                {
                    continue;
                }

                if (await protocol.SendAsync(eventName, data))
                {
                    lock (_syncRoot)
                    {
                        _currentProtocol = protocol;
                    }

                    _healthMonitor.ReportActivity(protocol.ProtocolName);
                    return true;
                }

                await protocol.DisconnectAsync();
            }
            catch (Exception ex)
            {
                _healthMonitor.ReportFailure(protocol.ProtocolName, ex.Message);
            }
        }

        return false;
    }

    private async Task<bool> SwitchToProtocolAsync(IConnectionProtocol protocol)
    {
        if (string.IsNullOrEmpty(_currentDeviceCode))
        {
            return false;
        }

        var current = _currentProtocol;
        if (current != null)
        {
            await current.DisconnectAsync();
        }

        if (!await protocol.ConnectAsync(_currentDeviceCode))
        {
            return false;
        }

        lock (_syncRoot)
        {
            _currentProtocol = protocol;
        }

        return true;
    }

    private void InitializeProtocols(IHubContext<EsopHub> hubContext)
    {
        if (_initialized)
        {
            return;
        }

        _protocols.Clear();
        _protocols.Add(new SignalRConnectionProtocol(hubContext));
        _protocols.Add(new SseConnectionProtocol());
        _protocols.Add(new PollingConnectionProtocol());

        _protocols.Sort((left, right) => left.Priority.CompareTo(right.Priority));
        _initialized = true;
    }

    private sealed class NullProtocol : IConnectionProtocol
    {
        public static readonly NullProtocol Instance = new();

        public string ProtocolName => "None";

        public int Priority => int.MaxValue;

        public bool IsSupported => false;

        public ConnectionStatus Status => ConnectionStatus.Disconnected;

        public int HealthScore => 0;

        public DateTime LastActivity => DateTime.MinValue;

        public Task<bool> ConnectAsync(string deviceCode) => Task.FromResult(false);

        public Task DisconnectAsync() => Task.CompletedTask;

        public Task<bool> SendAsync(string eventName, object data) => Task.FromResult(false);
    }
}
