using System;
using System.Collections.Generic;
using System.Linq;
using Esop.Api.Models.Dtos;
using Esop.Api.Models.Entities;
using Esop.Api.Services.Interfaces;
using SqlSugar;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 负责设备注册、登录与查询的业务逻辑。
/// </summary>
public class DeviceService : IDeviceService
{
    private static readonly Dictionary<string, string> ProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SJ"] = "塑胶",
        ["HJ"] = "焊接",
        ["DPH"] = "动平衡"
    };

    private readonly SqlSugarClient _db;

    public DeviceService(SqlSugarClient db)
    {
        _db = db;
    }

    public async Task<DeviceSuggestDto> GetRegisterSuggestionAsync(string ip, string? mac, string processType, string? equipmentId)
    {
        var existing = await _db.Queryable<DeviceEntity>()
            .Where(d => !d.IsDeleted && d.TerminalIp == ip && d.MacAddress == mac && d.ProcessType == processType)
            .FirstAsync();

        if (existing != null)
        {
            return new DeviceSuggestDto
            {
                SuggestedCode = existing.DeviceCode,
                SuggestedName = existing.DeviceName,
                AlreadyRegistered = true
            };
        }

        var prefix = processType switch
        {
            "SJ" => "SJ-ESOP-DEVICE-",
            "HJ" => "HJ-ESOP-DEVICE-",
            "DPH" => "DPH-ESOP-DEVICE-",
            _ => "ESOP-DEVICE-"
        };

        var maxCode = await _db.Queryable<DeviceEntity>()
            .Where(d => !d.IsDeleted && d.DeviceCode.StartsWith(prefix))
            .MaxAsync(d => d.DeviceCode);

        var nextIndex = 1;
        if (!string.IsNullOrEmpty(maxCode))
        {
            var lastPart = maxCode.Split('-').LastOrDefault();
            if (int.TryParse(lastPart, out var value))
            {
                nextIndex = value + 1;
            }
        }

        var serial = nextIndex.ToString("D4");
        var processName = ProcessNames.TryGetValue(processType, out var name) ? name : processType;

        return new DeviceSuggestDto
        {
            SuggestedCode = $"{prefix}{serial}",
            SuggestedName = $"{processName}ESOP设备{serial}",
            AlreadyRegistered = false
        };
    }

    public async Task<DeviceInfoDto> RegisterAsync(DeviceRegisterRequest request)
    {
        ProcessEquipmentEntity? equipment = null;
        if (Guid.TryParse(request.EquipmentId, out var equipmentGuid))
        {
            equipment = await _db.Queryable<ProcessEquipmentEntity>().InSingleAsync(equipmentGuid);
        }

        var info = new DeviceInfoDto
        {
            DeviceCode = request.DeviceCode,
            DeviceName = request.DeviceName,
            Ip = request.Ip,
            Mac = request.Mac,
            ProcessType = request.ProcessType,
            ProcessName = ResolveProcessName(request.ProcessType),
            EquipmentId = request.EquipmentId ?? string.Empty,
            EquipmentCode = equipment?.Number ?? (request.EquipmentId ?? string.Empty),
            EquipmentName = equipment?.Name ?? string.Empty,
            RegisteredAt = DateTime.UtcNow
        };

        await _db.Insertable(new DeviceEntity
        {
            Id = Guid.NewGuid(),
            DeviceCode = info.DeviceCode,
            DeviceName = info.DeviceName,
            ProcessType = info.ProcessType,
            ProcessEquipId = equipment?.Id,
            TerminalIp = info.Ip,
            MacAddress = info.Mac,
            RegisteredAt = info.RegisteredAt,
            LastSeenAt = info.RegisteredAt,
            Status = "Online",
            IsEnabled = true,
            IsDeleted = false
        }).ExecuteCommandAsync();

        return info;
    }

    public async Task<DeviceInfoDto?> LoginAsync(DeviceLoginRequest request)
    {
        var device = await _db.Queryable<DeviceEntity>()
            .Where(d => !d.IsDeleted && d.TerminalIp == request.Ip && d.MacAddress == request.Mac && d.ProcessType == request.ProcessType)
            .FirstAsync();

        if (device == null)
        {
            return null;
        }

        ProcessEquipmentEntity? equipment = null;
        if (device.ProcessEquipId.HasValue)
        {
            equipment = await _db.Queryable<ProcessEquipmentEntity>().InSingleAsync(device.ProcessEquipId.Value);
        }

        return new DeviceInfoDto
        {
            DeviceCode = device.DeviceCode,
            DeviceName = device.DeviceName,
            Ip = device.TerminalIp,
            Mac = device.MacAddress,
            ProcessType = device.ProcessType,
            ProcessName = ResolveProcessName(device.ProcessType),
            EquipmentId = device.ProcessEquipId?.ToString() ?? string.Empty,
            EquipmentCode = equipment?.Number ?? string.Empty,
            EquipmentName = equipment?.Name ?? string.Empty,
            RegisteredAt = device.RegisteredAt
        };
    }

    public async Task<DeviceInfoDto?> GetDeviceInfoAsync(string deviceCode)
    {
        var device = await _db.Queryable<DeviceEntity>()
            .Where(d => !d.IsDeleted && d.DeviceCode == deviceCode)
            .FirstAsync();

        if (device == null)
        {
            return null;
        }

        ProcessEquipmentEntity? equipment = null;
        if (device.ProcessEquipId.HasValue)
        {
            equipment = await _db.Queryable<ProcessEquipmentEntity>().InSingleAsync(device.ProcessEquipId.Value);
        }

        return new DeviceInfoDto
        {
            DeviceCode = device.DeviceCode,
            DeviceName = device.DeviceName,
            Ip = device.TerminalIp,
            Mac = device.MacAddress,
            ProcessType = device.ProcessType,
            ProcessName = ResolveProcessName(device.ProcessType),
            EquipmentId = device.ProcessEquipId?.ToString() ?? string.Empty,
            EquipmentCode = equipment?.Number ?? string.Empty,
            EquipmentName = equipment?.Name ?? string.Empty,
            RegisteredAt = device.RegisteredAt
        };
    }

    private static string ResolveProcessName(string processType)
    {
        return ProcessNames.TryGetValue(processType, out var name) ? name : processType;
    }
}
