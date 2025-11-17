using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Esop.Api.Services.Interfaces;
using Esop.Api.Services.Impl;

namespace Esop.Api.Controllers;

/// <summary>
/// SSE (Server-Sent Events) 服务器发送事件接口
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class SseController : ControllerBase
{
    private readonly ILogger<SseController> _logger;
    private readonly IConnectionManager _connectionManager;
    private readonly IConnectionHealthMonitor _healthMonitor;
    private readonly IDataConsistencyService _dataConsistencyService;
    private static readonly ConcurrentDictionary<string, SseClient> _clients = new();

    public SseController(
        ILogger<SseController> logger,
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
    /// ����SSE����
    /// </summary>
    [HttpGet("connect/{deviceCode}")]
    public async Task Connect(string deviceCode)
    {
        Response.Headers.Append("Content-Type", "text/event-stream");
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");
        Response.Headers.Append("Access-Control-Allow-Origin", "*");

        var clientId = Guid.NewGuid().ToString();
        var client = new SseClient
        {
            Id = clientId,
            DeviceCode = deviceCode,
            Response = Response,
            CancellationToken = HttpContext.RequestAborted
        };

        _clients[clientId] = client;

        try
        {
            // 发送连接成功事件
            await SendEventAsync(client, "connected", new
            {
                clientId,
                deviceCode,
                timestamp = DateTime.Now
            });

            _logger.LogInformation($"SSE 客户端 {clientId} 连接成功 (设备: {deviceCode})");

            // 保持连接活跃
            while (!client.CancellationToken.IsCancellationRequested)
            {
                // 发送心跳事件
                await SendEventAsync(client, "heartbeat", new
                {
                    timestamp = DateTime.Now
                });

                // 报告活动状态            
                _healthMonitor.ReportActivity("SSE");

                // 每隔 5 秒发送一次心跳        
                await Task.Delay(5000, client.CancellationToken);
            }
        }
        catch (TaskCanceledException)
        {
            // 客户端主动断开连接
            _logger.LogInformation($"SSE 客户端 {clientId} 主动断开连接 (设备: {deviceCode})");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"SSE发生异常 (客户端 {clientId})");
            _healthMonitor.ReportFailure("SSE", ex.Message);
        }
        finally
        {
            // 移除客户端
            _clients.TryRemove(clientId, out _);

            // 注销SSE连接协议中的客户端
            var sseProtocol = _connectionManager.GetProtocolByName("SSE") as SseConnectionProtocol;
            sseProtocol?.UnregisterClient(clientId);
        }
    }

    /// <summary>
    /// 发送到指定设备的SSE客户端
    /// </summary>
    [HttpPost("send/{deviceCode}")]
    public async Task<IActionResult> SendToDevice(string deviceCode, [FromBody] SseMessage message)
    {
        try
        {
            var clients = _clients.Values
                .Where(c => c.DeviceCode == deviceCode && !c.CancellationToken.IsCancellationRequested)
                .ToList();

            if (!clients.Any())
            {
                return NotFound($"未找到设备 {deviceCode} 的 SSE 客户端");
            }

            var tasks = clients.Select(client => SendEventAsync(client, message.EventType, message.Data));
            await Task.WhenAll(tasks);

            _healthMonitor.ReportActivity("SSE");

            return Ok(new
            {
                message = $"已成功发送事件 {message.EventType} 到设备 {deviceCode} 的 {clients.Count} 个客户端",
                eventType = message.EventType
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"发送事件 {message.EventType} 到设备 {deviceCode} 的 SSE 客户端时出错");
            _healthMonitor.ReportFailure("SSE", ex.Message);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// 广播发送到所有SSE客户端
    /// </summary>
    [HttpPost("broadcast")]
    public async Task<IActionResult> Broadcast([FromBody] SseMessage message)
    {
        try
        {
            var clients = _clients.Values
                .Where(c => !c.CancellationToken.IsCancellationRequested)
                .ToList();

            if (!clients.Any())
            {
                return NotFound($"未找到任何 SSE 客户端");
            }

            var tasks = clients.Select(client => SendEventAsync(client, message.EventType, message.Data));
            await Task.WhenAll(tasks);

            _healthMonitor.ReportActivity("SSE");

            return Ok(new
            {
                message = $"已成功广播事件 {message.EventType} 到 {clients.Count} 个 SSE 客户端",
                eventType = message.EventType
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"广播事件 {message.EventType} 到所有 SSE 客户端时出错");
            _healthMonitor.ReportFailure("SSE", ex.Message);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// 获取当前所有SSE客户端  
    /// </summary>
    [HttpGet("clients")]
    public IActionResult GetClients()
    {
        var clients = _clients.Values
            .Where(c => !c.CancellationToken.IsCancellationRequested)
            .Select(c => new
            {
                c.Id,
                c.DeviceCode,
                ConnectedTime = c.ConnectedTime
            })
            .ToList();

        return Ok(new
        {
            totalClients = clients.Count,
            clients
        });
    }

    /// <summary>
    /// 发送事件到SSE客户端
    /// </summary>
    private async Task SendEventAsync(SseClient client, string eventType, object? data)
    {
        try
        {
            var jsonData = System.Text.Json.JsonSerializer.Serialize(data, new System.Text.Json.JsonSerializerOptions
            {
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
            });

            var eventMessage = $"event: {eventType}\ndata: {jsonData}\n\n";
            var bytes = Encoding.UTF8.GetBytes(eventMessage);

            await client.Response.Body.WriteAsync(bytes, 0, bytes.Length, client.CancellationToken);
            await client.Response.Body.FlushAsync(client.CancellationToken);

            _logger.LogDebug($"已成功发送事件 {eventType} 到 SSE 客户端 {client.Id}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"发送事件 {eventType} 到 SSE 客户端 {client.Id} 时出错");
            // 发送失败，移除客户端
            _logger.LogError(ex, $"发送事件 {eventType} 到 SSE 客户端 {client.Id} 时出错");
            _healthMonitor.ReportFailure("SSE", ex.Message);
            _clients.TryRemove(client.Id, out _);
            throw;
        }
    }

    /// <summary>
    /// 获取指定设备的所有客户端
    /// </summary>
    public static List<SseClient> GetClientsByDevice(string deviceCode)
    {
        return _clients.Values
            .Where(c => c.DeviceCode == deviceCode && !c.CancellationToken.IsCancellationRequested)
            .ToList();
    }

    /// <summary>
    /// 发送事件到指定设备的所有客户端
    /// </summary>
    public static async Task SendToDeviceAsync(string deviceCode, string eventType, object data)
    {
        var clients = GetClientsByDevice(deviceCode);

        if (!clients.Any()) return;

        var tasks = clients.Select(client =>
        {
            // 由于是静态方法，无法访问非静态成员
            // 直接构造消息，使用每个客户端的响应流发送
            var jsonData = System.Text.Json.JsonSerializer.Serialize(data, new System.Text.Json.JsonSerializerOptions
            {
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
            });

            var eventMessage = $"event: {eventType}\ndata: {jsonData}\n\n";
            var bytes = Encoding.UTF8.GetBytes(eventMessage);

            try
            {
                return client.Response.Body.WriteAsync(bytes, 0, bytes.Length, client.CancellationToken);
            }
            catch (Exception)
            {
                // 发送失败，移除客户端
                return Task.CompletedTask;
            }
        });

        await Task.WhenAll(tasks);
    }
}

/// <summary>
/// SSE客户端
/// </summary>
public class SseClient
{
    public string Id { get; set; } = string.Empty;
    public string DeviceCode { get; set; } = string.Empty;
    public HttpResponse Response { get; set; } = null!;
    public CancellationToken CancellationToken { get; set; }
    public DateTime ConnectedTime { get; set; } = DateTime.Now;
}

/// <summary>
/// SSE消息
/// </summary>
public class SseMessage
{
    public string EventType { get; set; } = string.Empty;
    public object? Data { get; set; }
}
