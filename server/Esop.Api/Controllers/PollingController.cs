using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Esop.Api.Services.Interfaces;
using Esop.Api.Services.Impl;

namespace Esop.Api.Controllers;

/// <summary>
/// 轮询控制器（长轮询和定期轮询）
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class PollingController : ControllerBase
{
    private readonly ILogger<PollingController> _logger;
    private readonly IConnectionManager _connectionManager;
    private readonly IConnectionHealthMonitor _healthMonitor;
    private readonly IDataConsistencyService _dataConsistencyService;
    private static readonly ConcurrentDictionary<string, PollingSession> _sessions = new();
    private static readonly ConcurrentDictionary<string, List<PollingMessage>> _messageQueues = new();
    private static readonly ConcurrentDictionary<string, DateTime> _lastPollTimes = new();

    public PollingController(
        ILogger<PollingController> logger,
        IConnectionManager connectionManager,
        IConnectionHealthMonitor healthMonitor,
        IDataConsistencyService dataConsistencyService)
    {
        _logger = logger;
        _connectionManager = connectionManager;
        _healthMonitor = healthMonitor;
        _dataConsistencyService = dataConsistencyService;
    }

    /// <summary>
    /// 长轮询 - 等待新消息（最多30秒）
    /// </summary>
    [HttpGet("longpoll/{deviceCode}")]
    public async Task<IActionResult> LongPoll(string deviceCode, [FromQuery] long? lastMessageId = null)
    {
        try
        {
            var sessionId = GetSessionId(deviceCode);
            var session = _sessions.GetOrAdd(sessionId, _ => new PollingSession
            {
                SessionId = sessionId,
                DeviceCode = deviceCode,
                LastPollTime = DateTime.Now
            });

            // 更新轮询时间
            session.LastPollTime = DateTime.Now;
            _lastPollTimes[deviceCode] = DateTime.Now;

            // 检查是否有待处理消息
            var messages = GetPendingMessages(deviceCode, lastMessageId);
            if (messages.Any())
            {
                _healthMonitor.ReportActivity("LongPolling");
                return Ok(new PollingResponse
                {
                    Success = true,
                    Messages = messages,
                    LastMessageId = messages.Max(m => m.Id),
                    PollType = "long"
                });
            }

            // 设置长轮询等待（最多30秒）
            var timeout = TimeSpan.FromSeconds(30);
            var startTime = DateTime.Now;

            while (DateTime.Now - startTime < timeout)
            {
                // 检查是否有新消息
                messages = GetPendingMessages(deviceCode, lastMessageId);
                if (messages.Any())
                {
                    _healthMonitor.ReportActivity("LongPolling");
                    return Ok(new PollingResponse
                    {
                        Success = true,
                        Messages = messages,
                        LastMessageId = messages.Max(m => m.Id),
                        PollType = "long"
                    });
                }

                // 检查客户端是否断开连接
                if (HttpContext.RequestAborted.IsCancellationRequested)
                {
                    _logger.LogInformation($"长轮询客户端断开连接 (设备: {deviceCode})");
                    return StatusCode(499, "客户端断开连接");
                }

                // 等待1秒后再次检查
                await Task.Delay(1000, HttpContext.RequestAborted);
            }

            // 超时返回空响应
            _healthMonitor.ReportActivity("LongPolling");
            return Ok(new PollingResponse
            {
                Success = true,
                Messages = new List<PollingMessage>(),
                LastMessageId = lastMessageId,
                PollType = "long",
                Timeout = true
            });
        }
        catch (TaskCanceledException)
        {
            _logger.LogInformation($"长轮询客户端断开连接 (设备: {deviceCode})");
            return StatusCode(499, "客户端断开连接");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"长轮询异常 (设备: {deviceCode})");
            _healthMonitor.ReportFailure("LongPolling", ex.Message);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// 定期轮询 - 立即返回当前消息
    /// </summary>
    [HttpGet("shortpoll/{deviceCode}")]
    public Task<IActionResult> ShortPoll(string deviceCode, [FromQuery] long? lastMessageId = null)
    {
        try
        {
            var sessionId = GetSessionId(deviceCode);
            var session = _sessions.GetOrAdd(sessionId, _ => new PollingSession
            {
                SessionId = sessionId,
                DeviceCode = deviceCode,
                LastPollTime = DateTime.Now
            });

            // 更新轮询时间
            session.LastPollTime = DateTime.Now;
            _lastPollTimes[deviceCode] = DateTime.Now;

            // 获取待处理消息
            var messages = GetPendingMessages(deviceCode, lastMessageId);

            _healthMonitor.ReportActivity("ShortPolling");
            
            return Task.FromResult<IActionResult>(Ok(new PollingResponse
            {
                Success = true,
                Messages = messages,
                LastMessageId = messages.Any() ? messages.Max(m => m.Id) : lastMessageId,
                PollType = "short"
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"定期轮询异常 (设备: {deviceCode})");
            _healthMonitor.ReportFailure("ShortPolling", ex.Message);
            return Task.FromResult<IActionResult>(StatusCode(500, new { error = ex.Message }));
        }
    }

    /// <summary>
    /// 向设备发送消息
    /// </summary>
    [HttpPost("send/{deviceCode}")]
    public Task<IActionResult> SendToDevice(string deviceCode, [FromBody] PollingMessage message)
    {
        try
        {
            message.Id = GenerateMessageId();
            message.Timestamp = DateTime.Now;
            message.DeviceCode = deviceCode;

            AddMessageToQueue(deviceCode, message);

            _healthMonitor.ReportActivity("Polling");
            
            _logger.LogInformation($"向设备 {deviceCode} 发送轮询消息: {message.EventType}");
            
            return Task.FromResult<IActionResult>(Ok(new
            {
                success = true,
                messageId = message.Id,
                deviceCode,
                eventType = message.EventType
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"向设备 {deviceCode} 发送轮询消息失败");
            _healthMonitor.ReportFailure("Polling", ex.Message);
            return Task.FromResult<IActionResult>(StatusCode(500, new { error = ex.Message }));
        }
    }

    /// <summary>
    /// 获取设备轮询状态
    /// </summary>
    [HttpGet("status/{deviceCode}")]
    public IActionResult GetStatus(string deviceCode)
    {
        var sessionId = GetSessionId(deviceCode);
        var hasSession = _sessions.TryGetValue(sessionId, out var session);
        var lastPollTime = _lastPollTimes.TryGetValue(deviceCode, out var time) ? time : (DateTime?)null;
        var pendingMessages = _messageQueues.TryGetValue(deviceCode, out var queue) ? queue.Count : 0;

        return Ok(new
        {
            deviceCode,
            hasActiveSession = hasSession,
            lastPollTime,
            pendingMessages,
            sessionAge = hasSession ? DateTime.Now - session!.LastPollTime : TimeSpan.Zero
        });
    }

    /// <summary>
    /// 清理过期的轮询会话和消息
    /// </summary>
    [HttpPost("cleanup")]
    public async Task<IActionResult> Cleanup([FromQuery] int maxAgeMinutes = 30)
    {
        try
        {
            var cutoffTime = DateTime.Now.AddMinutes(-maxAgeMinutes);
            var removedSessions = 0;
            var removedMessages = 0;
            var emptyQueues = new List<string>();

            // 清理过期会话
            lock (_sessions)
            {
                var expiredSessions = _sessions.Where(s => s.Value.LastPollTime < cutoffTime).ToList();
                foreach (var session in expiredSessions)
                {
                    _sessions.Remove(session.Key, out _);
                    removedSessions++;
                }
            }

            // 清理过期消息
            lock (_messageQueues)
            {
                var expiredMessages = _messageQueues.Where(m => m.Value.Any() && m.Value.First().Timestamp < cutoffTime).ToList();
                foreach (var message in expiredMessages)
                {
                    _messageQueues.Remove(message.Key, out _);
                    removedMessages++;
                }

                // 清理空队列
                var emptyQueueKeys = _messageQueues.Where(q => q.Value == null || !q.Value.Any()).Select(q => q.Key).ToList();
                foreach (var key in emptyQueueKeys)
                {
                    _messageQueues.Remove(key, out _);
                    emptyQueues.Add(key);
                }
            }

            return await Task.FromResult<IActionResult>(Ok(new
            {
                removedSessions,
                removedMessages,
                emptyQueuesCleaned = emptyQueues.Count
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "轮询清理失败");
            return await Task.FromResult<IActionResult>(StatusCode(500, new { error = ex.Message }));
        }
    }

    /// <summary>
    /// 获取待处理消息
    /// </summary>
    private static List<PollingMessage> GetPendingMessages(string deviceCode, long? lastMessageId)
    {
        if (!_messageQueues.TryGetValue(deviceCode, out var queue))
        {
            return new List<PollingMessage>();
        }

        if (!lastMessageId.HasValue)
        {
            // 返回所有消息
            return queue.ToList();
        }

        // 返回自上次消息ID之后的新消息
        return queue.Where(m => m.Id > lastMessageId.Value).ToList();
    }

    /// <summary>
    /// 添加消息到队列
    /// </summary>
    private static void AddMessageToQueue(string deviceCode, PollingMessage message)
    {
        var queue = _messageQueues.GetOrAdd(deviceCode, _ => new List<PollingMessage>());
        
        lock (queue)
        {
            queue.Add(message);
            
            // 限制队列大小，防止内存溢出
            if (queue.Count > 100)
            {
                queue.RemoveRange(0, queue.Count - 50); // 保留最新的50条消息
            }
        }
    }

    /// <summary>
    /// 生成会话ID
    /// </summary>
    private static string GetSessionId(string deviceCode)
    {
        return $"polling_{deviceCode}";
    }

    /// <summary>
    /// 生成消息ID
    /// </summary>
    private static long GenerateMessageId()
    {
        return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }

    /// <summary>
    /// 向设备发送消息（静态方法，供其他服务调用）
    /// </summary>
    public static Task SendToDeviceAsync(string deviceCode, string eventType, object data)
    {
        if (string.IsNullOrWhiteSpace(deviceCode) || string.IsNullOrWhiteSpace(eventType))
        {
            return Task.CompletedTask;
        }

        var message = new PollingMessage
        {
            Id = GenerateMessageId(),
            EventType = eventType,
            Data = data,
            Timestamp = DateTime.Now,
            DeviceCode = deviceCode
        };

        AddMessageToQueue(deviceCode, message);
        _lastPollTimes[deviceCode] = DateTime.Now;

        if (_sessions.TryGetValue(GetSessionId(deviceCode), out var session))
        {
            session.LastPollTime = DateTime.Now;
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// 轮询会话
/// </summary>
public class PollingSession
{
    public string SessionId { get; set; } = string.Empty;
    public string DeviceCode { get; set; } = string.Empty;
    public DateTime LastPollTime { get; set; }
    public DateTime CreatedTime { get; set; } = DateTime.Now;
}

/// <summary>
/// 轮询消息
/// </summary>
public class PollingMessage
{
    public long Id { get; set; }
    public string EventType { get; set; } = string.Empty;
    public object? Data { get; set; }
    public DateTime Timestamp { get; set; }
    public string DeviceCode { get; set; } = string.Empty;
}

/// <summary>
/// 轮询响应
/// </summary>
public class PollingResponse
{
    public bool Success { get; set; }
    public List<PollingMessage> Messages { get; set; } = new();
    public long? LastMessageId { get; set; }
    public string PollType { get; set; } = string.Empty;
    public bool Timeout { get; set; }
}