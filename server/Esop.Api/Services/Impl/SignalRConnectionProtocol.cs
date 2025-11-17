using System;
using System.Threading.Tasks;
using Esop.Api.Services.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Esop.Api.Hubs;

namespace Esop.Api.Services.Impl;

/// <summary>
/// SignalR连接协议实现，用于管理设备与SignalRHub的连接
/// </summary>
public class SignalRConnectionProtocol : IConnectionProtocol
{
    private readonly IHubContext<EsopHub> _hubContext;
    private ConnectionStatus _status = ConnectionStatus.Disconnected;
    private int _healthScore = 100;
    private DateTime _lastActivity = DateTime.MinValue;
    private string? _currentDeviceCode;

    public SignalRConnectionProtocol(IHubContext<EsopHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public string ProtocolName => "SignalR";
    
    public int Priority => 1; // SignalR连接优先级
    
    public bool IsSupported => true; // SignalR天然支持，无需额外配置
    
    public ConnectionStatus Status => _status;
    
    public int HealthScore => _healthScore;
    
    public DateTime LastActivity => _lastActivity;

    public async Task<bool> ConnectAsync(string deviceCode)
    {
        try
        {
            _status = ConnectionStatus.Connecting;
            _currentDeviceCode = deviceCode;
            
            // 连接到SignalRHub的设备组
            await _hubContext.Groups.AddToGroupAsync(deviceCode, EsopHub.DeviceGroup(deviceCode));
            
            _status = ConnectionStatus.Connected;
            _healthScore = 100;
            _lastActivity = DateTime.Now;
            
            return true;
        }
        catch (Exception ex)
        {
            _status = ConnectionStatus.Failed;
            _healthScore = Math.Max(0, _healthScore - 20);
            Console.WriteLine($"SignalR连接失败: {ex.Message}");
            return false;
        }
    }

    public async Task DisconnectAsync()
    {
        _status = ConnectionStatus.Disconnected;
        _currentDeviceCode = null;
        _healthScore = Math.Max(0, _healthScore - 10);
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

            // 向指定设备组发送事件
            await _hubContext.Clients.Group(EsopHub.DeviceGroup(_currentDeviceCode))
                .SendAsync(eventName, data);
            
            // 针对设备的设备号，也发送事件（如果有设备号）
            // 由于ResolveEquipmentNumberAsync是异步方法，且无法访问数据库，暂时注释掉
            // var equipmentNumber = await EsopHub.ResolveEquipmentNumberAsync(_currentDeviceCode);
            // if (!string.IsNullOrEmpty(equipmentNumber))
            // {
            //     await _hubContext.Clients.Group(EsopHub.EquipmentGroup(equipmentNumber))
            //         .SendAsync(eventName, data);
            // }

            _lastActivity = DateTime.Now;
            _healthScore = Math.Min(100, _healthScore + 5); // 成功发送事件，增加健康分
            
            return true;
        }
        catch (Exception ex)
        {
            _healthScore = Math.Max(0, _healthScore - 15);
            Console.WriteLine($"SignalR发送事件失败: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// 更新连接状态和健康分（通常在外部事件触发时调用）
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
