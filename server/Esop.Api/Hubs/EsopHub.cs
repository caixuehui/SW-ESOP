using Esop.Api.Models.Entities;
using Microsoft.AspNetCore.SignalR;
using SqlSugar;

namespace Esop.Api.Hubs;

/// <summary>
/// SignalR Hub 用于设备与设备组、装备与装备组的订阅与取消订阅。
/// </summary>
public class EsopHub : Hub
{
    private readonly SqlSugarClient _db;
    private readonly ILogger<EsopHub> _logger;
    public EsopHub(SqlSugarClient db, ILogger<EsopHub> logger)
    {
        _db = db;
        _logger = logger;
    }

    public static string DeviceGroup(string deviceCode) => $"device:{deviceCode}";
    public static string EquipmentGroup(string equipNo) => $"equip:{equipNo}";

    private async Task<string?> ResolveEquipmentNumberAsync(string deviceCode)
    {
        if (string.IsNullOrWhiteSpace(deviceCode)) return null;

        var device = await _db.Queryable<DeviceEntity>()
            .Where(d => d.DeviceCode == deviceCode && !d.IsDeleted)
            .Select(d => new { d.ProcessEquipId })
            .FirstAsync();

        if (device?.ProcessEquipId == null) return null;

        var equipment = await _db.Queryable<ProcessEquipmentEntity>()
            .Where(e => e.Id == device.ProcessEquipId.Value && !e.IsDeleted)
            .Select(e => new { e.Number })
            .FirstAsync();

        return equipment?.Number;
    }

    /// <summary>
    /// 客户端请求加入设备组，若装备存在则同时加入装备组。
    /// </summary>
    public async Task JoinDevice(string deviceCode)
    {
        // 由于是静态方法无法访问实例字段，需要注意数据库操作??
    var equipNo = await ResolveEquipmentNumberAsync(deviceCode);
        _logger?.LogInformation("JoinDevice invoked: ConnectionId={Conn}, Device={Device}, Equip={Equip}", Context.ConnectionId, deviceCode, equipNo);
        if (!string.IsNullOrWhiteSpace(equipNo))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, EquipmentGroup(equipNo!));
            _logger?.LogInformation("Joined equipment group: ConnectionId={Conn}, Group={Group}", Context.ConnectionId, EquipmentGroup(equipNo!));
        }
        await Groups.AddToGroupAsync(Context.ConnectionId, DeviceGroup(deviceCode));
        _logger?.LogInformation("Joined device group: ConnectionId={Conn}, Group={Group}", Context.ConnectionId, DeviceGroup(deviceCode));
    }

    public override async Task OnConnectedAsync()
    {
        try
        {
            var http = Context.GetHttpContext();
            var remote = http?.Connection?.RemoteIpAddress?.ToString() ?? "-";
            _logger?.LogInformation("SignalR connected: ConnectionId={Conn}, Remote={Remote}", Context.ConnectionId, remote);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "OnConnectedAsync logging failed");
        }
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        try
        {
            _logger?.LogInformation(exception == null ? "SignalR disconnected: ConnectionId={Conn}" : "SignalR disconnected: ConnectionId={Conn}, Error={Error}", Context.ConnectionId, exception?.Message);
        }
        catch { }
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// 客户端请求离开设备组，若装备存在则同时离开装备组。
    /// </summary>
    public async Task LeaveDevice(string deviceCode)
    {
    var equipNo = await ResolveEquipmentNumberAsync(deviceCode);
        _logger?.LogInformation("LeaveDevice invoked: ConnectionId={Conn}, Device={Device}, Equip={Equip}", Context.ConnectionId, deviceCode, equipNo);
        if (!string.IsNullOrWhiteSpace(equipNo))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, EquipmentGroup(equipNo!));
            _logger?.LogInformation("Left equipment group: ConnectionId={Conn}, Group={Group}", Context.ConnectionId, EquipmentGroup(equipNo!));
        }
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, DeviceGroup(deviceCode));
        _logger?.LogInformation("Left device group: ConnectionId={Conn}, Group={Group}", Context.ConnectionId, DeviceGroup(deviceCode));
    }

    // (no OnReconnectedAsync override in ASP.NET Core SignalR)

    /// <summary>
    /// 客户端请求加入装备组。
    /// </summary>
    public async Task JoinEquipment(string equipmentNumber)
    {
        if (string.IsNullOrWhiteSpace(equipmentNumber))
            return;
        
        await Groups.AddToGroupAsync(Context.ConnectionId, EquipmentGroup(equipmentNumber));
    }

    /// <summary>
    /// 客户端请求离开装备组。
    /// </summary>
    public async Task LeaveEquipment(string equipmentNumber)
    {
        if (string.IsNullOrWhiteSpace(equipmentNumber))
            return;
        
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, EquipmentGroup(equipmentNumber));
    }
}
