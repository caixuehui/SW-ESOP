using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Esop.Api.Services.Interfaces;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 轮询连接协议实现，兼容长轮询和短轮询模式。
/// </summary>
public class PollingConnectionProtocol : IConnectionProtocol
{
    private readonly ConcurrentDictionary<string, PollingSession> _sessions = new();
    private readonly ConcurrentDictionary<string, ConcurrentQueue<PollingMessage>> _messageQueues = new();
    private readonly ConcurrentDictionary<string, DateTime> _lastUpdates = new();
    private ConnectionStatus _status = ConnectionStatus.Disconnected;
    private int _healthScore = 60;
    private DateTime _lastActivity = DateTime.MinValue;
    private string? _currentDeviceCode;
    private Timer? _healthTimer;

    public string ProtocolName => "Polling";
    public int Priority => 3;
    public bool IsSupported => true;
    public ConnectionStatus Status => _status;
    public int HealthScore => _healthScore;
    public DateTime LastActivity => _lastActivity;

    public async Task<bool> ConnectAsync(string deviceCode)
    {
        try
        {
            _status = ConnectionStatus.Connecting;
            _currentDeviceCode = deviceCode;

            var session = new PollingSession(deviceCode);
            _sessions.AddOrUpdate(deviceCode, session, (_, _) => session);
            _messageQueues.GetOrAdd(deviceCode, _ => new ConcurrentQueue<PollingMessage>());
            _lastUpdates[deviceCode] = DateTime.Now;

            _healthTimer ??= new Timer(HealthCheckCallback, null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));

            await Task.Delay(10);

            _status = ConnectionStatus.Connected;
            _healthScore = 70;
            _lastActivity = DateTime.Now;
            return true;
        }
        catch (Exception ex)
        {
            _status = ConnectionStatus.Failed;
            _healthScore = Math.Max(0, _healthScore - 15);
            Console.WriteLine($"轮询连接失败: {ex.Message}");
            return false;
        }
    }

    public Task DisconnectAsync()
    {
        _healthTimer?.Dispose();
        _healthTimer = null;

        if (_currentDeviceCode is { } deviceCode)
        {
            _sessions.TryRemove(deviceCode, out _);
            _messageQueues.TryRemove(deviceCode, out _);
            _lastUpdates.TryRemove(deviceCode, out _);
        }

        _status = ConnectionStatus.Disconnected;
        _currentDeviceCode = null;
        _healthScore = Math.Max(0, _healthScore - 5);
        return Task.CompletedTask;
    }

    public Task<bool> SendAsync(string eventName, object data)
    {
        try
        {
            if (_status != ConnectionStatus.Connected || string.IsNullOrEmpty(_currentDeviceCode))
            {
                return Task.FromResult(false);
            }

            var message = new PollingMessage
            {
                Id = Guid.NewGuid().ToString("N"),
                Event = eventName,
                Data = JsonSerializer.Serialize(data),
                Timestamp = DateTime.Now
            };

            if (_messageQueues.TryGetValue(_currentDeviceCode, out var queue))
            {
                queue.Enqueue(message);
                _lastUpdates[_currentDeviceCode] = DateTime.Now;

                if (_sessions.TryGetValue(_currentDeviceCode, out var session))
                {
                    session.NotifyNewMessage();
                }

                _lastActivity = DateTime.Now;
                _healthScore = Math.Min(100, _healthScore + 2);
                return Task.FromResult(true);
            }

            return Task.FromResult(false);
        }
        catch (Exception ex)
        {
            _healthScore = Math.Max(0, _healthScore - 8);
            Console.WriteLine($"轮询发送失败: {ex.Message}");
            return Task.FromResult(false);
        }
    }

    /// <summary>
    /// 长轮询，等待消息直到超时。
    /// </summary>
    public async Task<PollingResponse> LongPollAsync(string deviceCode, TimeSpan timeout, DateTime? lastCheck = null)
    {
        try
        {
            if (!_sessions.TryGetValue(deviceCode, out var session))
            {
                return new PollingResponse { Success = false, Error = "会话不存在" };
            }

            var startTime = DateTime.Now;
            var hasPendingMessage = HasPendingMessages(deviceCode, lastCheck);

            if (!hasPendingMessage)
            {
                using var cts = new CancellationTokenSource(timeout);
                await session.WaitForMessageAsync(cts.Token).ConfigureAwait(false);
            }

            var messages = DequeueMessages(deviceCode);
            _lastActivity = DateTime.Now;
            _healthScore = Math.Min(100, _healthScore + 1);

            return new PollingResponse
            {
                Success = true,
                Messages = messages,
                LastUpdate = _lastUpdates.GetValueOrDefault(deviceCode, DateTime.Now),
                PollDuration = DateTime.Now - startTime,
                IsTimeout = messages.Count == 0
            };
        }
        catch (OperationCanceledException)
        {
            return new PollingResponse
            {
                Success = true,
                Messages = new List<PollingMessage>(),
                LastUpdate = _lastUpdates.GetValueOrDefault(deviceCode, DateTime.Now),
                IsTimeout = true
            };
        }
        catch (Exception ex)
        {
            _healthScore = Math.Max(0, _healthScore - 5);
            return new PollingResponse { Success = false, Error = ex.Message };
        }
    }

    /// <summary>
    /// 短轮询，立即返回现有消息。
    /// </summary>
    public PollingResponse ShortPoll(string deviceCode)
    {
        try
        {
            var messages = DequeueMessages(deviceCode);
            _lastActivity = DateTime.Now;
            _healthScore = Math.Min(100, _healthScore + 1);

            return new PollingResponse
            {
                Success = true,
                Messages = messages,
                LastUpdate = _lastUpdates.GetValueOrDefault(deviceCode, DateTime.Now)
            };
        }
        catch (Exception ex)
        {
            _healthScore = Math.Max(0, _healthScore - 3);
            return new PollingResponse { Success = false, Error = ex.Message };
        }
    }

    public void UpdateStatus(ConnectionStatus status, int healthScore = -1)
    {
        _status = status;
        if (healthScore >= 0)
        {
            _healthScore = Math.Clamp(healthScore, 0, 100);
        }
        _lastActivity = DateTime.Now;
    }

    private bool HasPendingMessages(string deviceCode, DateTime? lastCheck)
    {
        if (_messageQueues.TryGetValue(deviceCode, out var queue) && !queue.IsEmpty)
        {
            return true;
        }

        if (lastCheck.HasValue && _lastUpdates.TryGetValue(deviceCode, out var lastUpdate))
        {
            return lastUpdate > lastCheck.Value;
        }

        return false;
    }

    private List<PollingMessage> DequeueMessages(string deviceCode)
    {
        var messages = new List<PollingMessage>();

        if (_messageQueues.TryGetValue(deviceCode, out var queue))
        {
            while (queue.TryDequeue(out var message))
            {
                messages.Add(message);
            }
        }

        return messages;
    }

    private void HealthCheckCallback(object? state)
    {
        try
        {
            var cutoff = DateTime.Now.AddMinutes(-30);
            var expired = _sessions.Where(pair => pair.Value.LastActivity < cutoff).Select(pair => pair.Key).ToList();

            foreach (var deviceCode in expired)
            {
                _sessions.TryRemove(deviceCode, out _);
                _messageQueues.TryRemove(deviceCode, out _);
                _lastUpdates.TryRemove(deviceCode, out _);
            }

            _healthScore = Math.Max(0, _healthScore - 1);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"轮询健康检查失败: {ex.Message}");
        }
    }
}

public sealed class PollingSession : IDisposable
{
    private readonly SemaphoreSlim _signal = new(0, 1);

    public PollingSession(string deviceCode)
    {
        DeviceCode = deviceCode;
        LastActivity = DateTime.Now;
    }

    public string DeviceCode { get; }
    public DateTime LastActivity { get; private set; }

    public void NotifyNewMessage()
    {
        LastActivity = DateTime.Now;
        if (_signal.CurrentCount == 0)
        {
            _signal.Release();
        }
    }

    public async Task WaitForMessageAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _signal.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (_signal.CurrentCount > 0)
            {
                _signal.Wait();
            }
        }
    }

    public void Dispose()
    {
        _signal.Dispose();
    }
}

public class PollingMessage
{
    public string Id { get; set; } = string.Empty;
    public string Event { get; set; } = string.Empty;
    public string Data { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}

public class PollingResponse
{
    public bool Success { get; set; }
    public List<PollingMessage> Messages { get; set; } = new();
    public DateTime LastUpdate { get; set; }
    public TimeSpan PollDuration { get; set; }
    public bool IsTimeout { get; set; }
    public string? Error { get; set; }
}