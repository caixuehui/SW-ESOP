using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Esop.Api.Services.Interfaces;

namespace Esop.Api.Services.Impl;

/// <summary>
/// SSE（Server-Sent Events）连接协议实现类
/// </summary>
public class SseConnectionProtocol : IConnectionProtocol
{
    private readonly ConcurrentDictionary<string, SseClient> _clients = new();
    private ConnectionStatus _status = ConnectionStatus.Disconnected;
    private int _healthScore = 80; // 初始化健康评分，略低于SignalR
    private DateTime _lastActivity = DateTime.MinValue;
    private string? _currentDeviceCode;

    public string ProtocolName => "SSE";
    
    public int Priority => 2; // 低于SignalR的优先级
    public bool IsSupported => true; // SSE协议天然支持，无需额外配置    
    public ConnectionStatus Status => _status;
    
    public int HealthScore => _healthScore;
    
    public DateTime LastActivity => _lastActivity;

    public Task<bool> ConnectAsync(string deviceCode)
    {
        try
        {
            _status = ConnectionStatus.Connecting;
            _currentDeviceCode = deviceCode;
            
                // SSE连接到HTTP连接需要一定的准备时间
            
            _status = ConnectionStatus.Connected;
            _healthScore = 85; // SSE连接成功后健康评分略高于SignalR
            _lastActivity = DateTime.Now;
            
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _status = ConnectionStatus.Failed;
            _healthScore = Math.Max(0, _healthScore - 15);
            Console.WriteLine($"SSE连接失败: {ex.Message}");
            return Task.FromResult(false);
        }
    }

    public async Task DisconnectAsync()
    {
        if (_currentDeviceCode != null && _clients.TryRemove(_currentDeviceCode, out var client))
        {
            await client.DisposeAsync();
        }
        
        _status = ConnectionStatus.Disconnected;
        _currentDeviceCode = null;
        _healthScore = Math.Max(0, _healthScore - 8);
        await Task.CompletedTask;
    }

    public async Task<bool> SendAsync(string eventName, object data)
    {
        try
        {
            if (_status != ConnectionStatus.Connected || string.IsNullOrEmpty(_currentDeviceCode))
            {
                return false;
            }

            // 针对指定设备发送SSE消息
            if (_clients.TryGetValue(_currentDeviceCode, out var client))
            {
                var message = new SseMessage
                {
                    Event = eventName,
                    Data = JsonSerializer.Serialize(data),
                    Id = Guid.NewGuid().ToString(),
                    Retry = 3000 // 3秒后重试
                };

                await client.SendMessageAsync(message);
                _lastActivity = DateTime.Now;
                _healthScore = Math.Min(100, _healthScore + 3);
                return true;
            }
            
            return false;
        }
        catch (Exception ex)
        {
            _healthScore = Math.Max(0, _healthScore - 10);
            Console.WriteLine($"SSE消息发送失败: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// 注册SSE客户端，将其与设备关联    
    /// </summary>
    public void RegisterClient(string deviceCode, Stream responseStream, string contentType = "text/event-stream")
    {
        var client = new SseClient(responseStream, contentType);
        _clients.AddOrUpdate(deviceCode, client, (_, oldClient) =>
        {
            Task.Run(async () => await oldClient.DisposeAsync());
            return client;
        });
        
        _currentDeviceCode = deviceCode;
        _status = ConnectionStatus.Connected;
        _healthScore = 85;
        _lastActivity = DateTime.Now;
    }

    /// <summary>
    /// 注销SSE客户端，移除其与设备的关联    
    /// </summary>
    public void UnregisterClient(string deviceCode)
    {
        if (_clients.TryRemove(deviceCode, out var client))
        {
            Task.Run(async () => await client.DisposeAsync());
        }
        
        if (_currentDeviceCode == deviceCode)
        {
            _status = ConnectionStatus.Disconnected;
            _currentDeviceCode = null;
        }
    }

    /// <summary>
    /// 更新SSE连接状态和健康评分    
    /// </summary>
    public void UpdateStatus(ConnectionStatus status, int healthScore = -1)
    {
        _status = status;
        if (healthScore >= 0)
        {
            _healthScore = Math.Clamp(healthScore, 0, 100);
        }
        _lastActivity = DateTime.Now;
    }
}

/// <summary>
/// SSE客户端类，用于管理与单个设备的SSE连接    
/// </summary>
public class SseClient : IAsyncDisposable
{
    private readonly Stream _responseStream;
    private readonly StreamWriter _writer;
    private readonly string _contentType;
    private bool _disposed = false;

    public SseClient(Stream responseStream, string contentType)
    {
        _responseStream = responseStream;
        _contentType = contentType;
        _writer = new StreamWriter(responseStream, Encoding.UTF8)
        {
            AutoFlush = true
        };
        
        // 初始化SSE连接头信息
        _writer.Write($"Content-Type: {_contentType}\r\n");
        _writer.Write("Cache-Control: no-cache\r\n");
        _writer.Write("Connection: keep-alive\r\n");
        _writer.Write("\r\n");
        _writer.Flush();
    }

    public async Task SendMessageAsync(SseMessage message)
    {
        if (_disposed) return;

        try
        {
            if (!string.IsNullOrEmpty(message.Event))
            {
                await _writer.WriteAsync($"event: {message.Event}\r\n");
            }
            
            if (!string.IsNullOrEmpty(message.Data))
            {
                await _writer.WriteAsync($"data: {message.Data}\r\n");
            }
            
            if (!string.IsNullOrEmpty(message.Id))
            {
                await _writer.WriteAsync($"id: {message.Id}\r\n");
            }
            
            if (message.Retry.HasValue)
            {
                await _writer.WriteAsync($"retry: {message.Retry}\r\n");
            }
            
            await _writer.WriteAsync("\r\n");
            await _writer.FlushAsync();
        }
        catch (Exception)
        {
            // 发送失败时，尝试关闭连接
            await DisposeAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            await _writer.DisposeAsync();
        }
    }
}

/// <summary>
/// SSE消息
/// </summary>
public class SseMessage
{
    public string? Event { get; set; }
    public string? Data { get; set; }
    public string? Id { get; set; }
    public int? Retry { get; set; }
}
