using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Esop.Api.Controllers;
using Esop.Api.Hubs;
using Esop.Api.Models.Dtos;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Models.Entities;
using Esop.Api.Services.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using SqlSugar;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 实时推送实现：封装 SignalR Hub 分组推送逻辑。
/// - 分组约定：device:{deviceCode}
/// - 事件：WorkOrdersSnapshot / DocsQueueSnapshot
/// </summary>
public class RealtimeNotifier : IRealtimeNotifier
{
    private readonly IHubContext<EsopHub> _hub;
    private readonly IWorkOrderService _workOrderService;
    private readonly IDocumentService _documentService;
    private readonly SqlSugarClient _db;
    private readonly IPushLogService _pushLogService;
    private readonly IPushAlertService _pushAlertService;
    private readonly ILogger<RealtimeNotifier> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };
    private const int RawPayloadLimit = 4096;

    public RealtimeNotifier(
        IHubContext<EsopHub> hub,
        IWorkOrderService workOrderService,
        IDocumentService documentService,
        SqlSugarClient db,
        IPushLogService pushLogService,
        IPushAlertService pushAlertService,
        ILogger<RealtimeNotifier> logger)
    {
        _hub = hub;
        _workOrderService = workOrderService;
        _documentService = documentService;
        _db = db;
        _pushLogService = pushLogService;
        _pushAlertService = pushAlertService;
        _logger = logger;
    }

    private static string DeviceGroup(string deviceCode) => $"device:{deviceCode}";
    private static string EquipmentGroup(string equipNo) => $"equip:{equipNo}";

    private async Task<string?> ResolveEquipmentNumberAsync(string deviceCode)
    {
        var dev = await _db.Queryable<DeviceEntity>()
            .Where(d => d.DeviceCode == deviceCode && !d.IsDeleted)
            .Select(d => new { d.ProcessEquipId })
            .FirstAsync();
        if (dev?.ProcessEquipId == null) return null;
        var equip = await _db.Queryable<ProcessEquipmentEntity>()
            .Where(e => e.Id == dev.ProcessEquipId.Value && !e.IsDeleted)
            .Select(e => new { e.Number })
            .FirstAsync();
        return equip?.Number;
    }

    public async Task PushWorkOrdersSnapshotAsync(string deviceCode, PushLogContext? context = null, IReadOnlyList<WorkOrderDto>? payloadOverride = null)
    {
        if (string.IsNullOrWhiteSpace(deviceCode)) return;

        var ctx = context ?? PushLogContext.Auto();
        var payload = payloadOverride ?? await _workOrderService.GetTodayWorkOrdersAsync(deviceCode) ?? new List<WorkOrderDto>();
        var envelope = PrepareEnvelope(payload);
        var failures = new List<Exception>();

        var equipNo = await ResolveEquipmentNumberAsync(deviceCode);

        failures.AddIfNotNull(await PushChannelAsync(
            "WorkOrdersSnapshot",
            "SignalR",
            envelope,
            deviceCode,
            null,
            data => _hub.Clients.Group(DeviceGroup(deviceCode)).SendAsync("WorkOrdersSnapshot", data),
            ctx));

        failures.AddIfNotNull(await PushChannelAsync(
            "WorkOrdersSnapshot",
            "SSE",
            envelope,
            deviceCode,
            null,
            data => SseController.SendToDeviceAsync(deviceCode, "WorkOrdersSnapshot", data),
            ctx));

        failures.AddIfNotNull(await PushChannelAsync(
            "WorkOrdersSnapshot",
            "Polling",
            envelope,
            deviceCode,
            null,
            data => PollingController.SendToDeviceAsync(deviceCode, "WorkOrdersSnapshot", data),
            ctx));

        if (!string.IsNullOrWhiteSpace(equipNo))
        {
            failures.AddIfNotNull(await PushChannelAsync(
                "WorkOrdersSnapshot",
                "SignalR",
                envelope,
                null,
                equipNo,
                data => _hub.Clients.Group(EquipmentGroup(equipNo!)).SendAsync("WorkOrdersSnapshot", data),
                ctx));
        }

        ThrowIfFailures(failures);
    }

    public async Task PushDocsQueueSnapshotAsync(string deviceCode, PushLogContext? context = null, IReadOnlyList<DocQueueItemDto>? payloadOverride = null)
    {
        _logger.LogInformation("开始推送文档队列到指定的ESOP终端: {DeviceCode}", deviceCode);
        if (string.IsNullOrWhiteSpace(deviceCode)) return;

        var ctx = context ?? PushLogContext.Auto();
        var payload = payloadOverride ?? await _documentService.GetQueueAsync(deviceCode) ?? new List<DocQueueItemDto>();
        var envelope = PrepareEnvelope(payload);
        var failures = new List<Exception>();

        var equipNo = await ResolveEquipmentNumberAsync(deviceCode);

        failures.AddIfNotNull(await PushChannelAsync(
            "DocsQueueSnapshot",
            "SignalR",
            envelope,
            deviceCode,
            null,
            data => _hub.Clients.Group(DeviceGroup(deviceCode)).SendAsync("DocsQueueSnapshot", data),
            ctx));

        failures.AddIfNotNull(await PushChannelAsync(
            "DocsQueueSnapshot",
            "SSE",
            envelope,
            deviceCode,
            null,
            data => SseController.SendToDeviceAsync(deviceCode, "DocsQueueSnapshot", data),
            ctx));

        failures.AddIfNotNull(await PushChannelAsync(
            "DocsQueueSnapshot",
            "Polling",
            envelope,
            deviceCode,
            null,
            data => PollingController.SendToDeviceAsync(deviceCode, "DocsQueueSnapshot", data),
            ctx));

        if (!string.IsNullOrWhiteSpace(equipNo))
        {
            failures.AddIfNotNull(await PushChannelAsync(
                "DocsQueueSnapshot",
                "SignalR",
                envelope,
                null,
                equipNo,
                data => _hub.Clients.Group(EquipmentGroup(equipNo!)).SendAsync("DocsQueueSnapshot", data),
                ctx));
                _logger.LogInformation("已推送文档队列到关联该工序设备的所有终端:{type} {EquipmentNumber}", "SignalR", equipNo);
        }

        ThrowIfFailures(failures);
        _logger.LogInformation("已推送文档队列到指定的ESOP终端: {DeviceCode}", deviceCode);
    }

    public async Task PushWorkOrdersSnapshotByEquipmentAsync(string equipmentNumber, PushLogContext? context = null, IReadOnlyList<WorkOrderDto>? payloadOverride = null)
    {
        _logger.LogInformation("开始推送工单到关联该工序设备的所有终端: {EquipmentNumber}", equipmentNumber);
        if (string.IsNullOrWhiteSpace(equipmentNumber)) return;

        var ctx = context ?? PushLogContext.Auto();
        var failures = new List<Exception>();

        IReadOnlyList<WorkOrderDto> equipmentPayload;
        var deviceSnapshots = new Dictionary<string, IReadOnlyList<WorkOrderDto>>(StringComparer.OrdinalIgnoreCase);

        if (payloadOverride != null)
        {
            equipmentPayload = payloadOverride;
        }
        else
        {
            var deviceCodes = await _db.Queryable<DeviceEntity, ProcessEquipmentEntity>((device, equip) => device.ProcessEquipId == equip.Id)
                .Where((device, equip) => !device.IsDeleted && !equip.IsDeleted && equip.Number == equipmentNumber)
                .Select((device, equip) => device.DeviceCode)
                .ToListAsync();

            if (deviceCodes.Count == 0)
            {
                equipmentPayload = Array.Empty<WorkOrderDto>();
            }
            else
            {
                var merged = new Dictionary<string, WorkOrderDto>(StringComparer.OrdinalIgnoreCase);
                foreach (var code in deviceCodes)
                {
                    if (string.IsNullOrWhiteSpace(code)) continue;
                    var list = await _workOrderService.GetTodayWorkOrdersAsync(code) ?? new List<WorkOrderDto>();
                    deviceSnapshots[code] = list;
                    foreach (var dto in list)
                    {
                        if (dto == null || string.IsNullOrWhiteSpace(dto.Id)) continue;
                        merged.TryAdd(dto.Id, dto);
                    }
                }

                equipmentPayload = merged.Values.ToList();
            }
        }

        var equipmentEnvelope = PrepareEnvelope(equipmentPayload);

        failures.AddIfNotNull(await PushChannelAsync(
            "WorkOrdersSnapshot",
            "SignalR",
            equipmentEnvelope,
            null,
            equipmentNumber,
            data => _hub.Clients.Group(EquipmentGroup(equipmentNumber)).SendAsync("WorkOrdersSnapshot", data),
            ctx));

        foreach (var kvp in deviceSnapshots)
        {
            var deviceEnvelope = PrepareEnvelope(kvp.Value);

            failures.AddIfNotNull(await PushChannelAsync(
                "WorkOrdersSnapshot",
                "SignalR",
                deviceEnvelope,
                kvp.Key,
                null,
                data => _hub.Clients.Group(DeviceGroup(kvp.Key)).SendAsync("WorkOrdersSnapshot", data),
                ctx));

            failures.AddIfNotNull(await PushChannelAsync(
                "WorkOrdersSnapshot",
                "SSE",
                deviceEnvelope,
                kvp.Key,
                null,
                data => SseController.SendToDeviceAsync(kvp.Key, "WorkOrdersSnapshot", data),
                ctx));

            failures.AddIfNotNull(await PushChannelAsync(
                "WorkOrdersSnapshot",
                "Polling",
                deviceEnvelope,
                kvp.Key,
                null,
                data => PollingController.SendToDeviceAsync(kvp.Key, "WorkOrdersSnapshot", data),
                ctx));
        }

        ThrowIfFailures(failures);
        _logger.LogInformation("已推送工单到关联该工序设备的所有终端: {EquipmentNumber}", equipmentNumber);
    }

    public async Task PushDocsQueueByEquipmentAsync(string equipmentNumber, PushLogContext? context = null, IReadOnlyList<DocQueueItemDto>? payloadOverride = null)
    {
        if (string.IsNullOrWhiteSpace(equipmentNumber)) return;

        var ctx = context ?? PushLogContext.Auto();
        var failures = new List<Exception>();

        IReadOnlyList<DocQueueItemDto> equipPayload;
        var deviceQueues = new Dictionary<string, IReadOnlyList<DocQueueItemDto>>(StringComparer.OrdinalIgnoreCase);

        if (payloadOverride != null)
        {
            equipPayload = payloadOverride;
        }
        else
        {
            var deviceCodes = await _db.Queryable<DeviceEntity, ProcessEquipmentEntity>((device, equip) => device.ProcessEquipId == equip.Id)
                .Where((device, equip) => !device.IsDeleted && !equip.IsDeleted && equip.Number == equipmentNumber)
                .Select((device, equip) => device.DeviceCode)
                .ToListAsync();

            if (deviceCodes.Count == 0)
            {
                equipPayload = Array.Empty<DocQueueItemDto>();
            }
            else
            {
                var merged = new List<DocQueueItemDto>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var code in deviceCodes)
                {
                    if (string.IsNullOrWhiteSpace(code)) continue;
                    var items = await _documentService.GetQueueAsync(code) ?? new List<DocQueueItemDto>();
                    deviceQueues[code] = items;
                    foreach (var item in items)
                    {
                        if (item == null) continue;
                        if (!string.IsNullOrWhiteSpace(item.Id) && !seen.Add(item.Id)) continue;
                        merged.Add(item);
                    }
                }

                equipPayload = merged;
            }
        }

        var equipEnvelope = PrepareEnvelope(equipPayload);

        failures.AddIfNotNull(await PushChannelAsync(
            "DocsQueueSnapshot",
            "SignalR",
            equipEnvelope,
            null,
            equipmentNumber,
            data => _hub.Clients.Group(EquipmentGroup(equipmentNumber)).SendAsync("DocsQueueSnapshot", data),
            ctx));

        foreach (var kvp in deviceQueues)
        {
            var deviceEnvelope = PrepareEnvelope(kvp.Value);

            failures.AddIfNotNull(await PushChannelAsync(
                "DocsQueueSnapshot",
                "SignalR",
                deviceEnvelope,
                kvp.Key,
                null,
                data => _hub.Clients.Group(DeviceGroup(kvp.Key)).SendAsync("DocsQueueSnapshot", data),
                ctx));

            failures.AddIfNotNull(await PushChannelAsync(
                "DocsQueueSnapshot",
                "SSE",
                deviceEnvelope,
                kvp.Key,
                null,
                data => SseController.SendToDeviceAsync(kvp.Key, "DocsQueueSnapshot", data),
                ctx));

            failures.AddIfNotNull(await PushChannelAsync(
                "DocsQueueSnapshot",
                "Polling",
                deviceEnvelope,
                kvp.Key,
                null,
                data => PollingController.SendToDeviceAsync(kvp.Key, "DocsQueueSnapshot", data),
                ctx));
        }

        ThrowIfFailures(failures);
    }

    public async Task ReplayAsync(PushReplayRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("开始重放记录: {Id}", request.OriginalLog.Id);
        if (request == null) throw new ArgumentNullException(nameof(request));

        var log = request.OriginalLog;
        var ctx = request.Context;

        if (!string.IsNullOrWhiteSpace(log.DeviceCode))
        {
            if (string.Equals(log.EventName, "WorkOrdersSnapshot", StringComparison.OrdinalIgnoreCase))
            {
                await PushWorkOrdersSnapshotAsync(log.DeviceCode!, ctx, request.WorkOrders);
            }
            else if (string.Equals(log.EventName, "DocsQueueSnapshot", StringComparison.OrdinalIgnoreCase))
            {
                await PushDocsQueueSnapshotAsync(log.DeviceCode!, ctx, request.DocQueue);
            }
        }
        else if (!string.IsNullOrWhiteSpace(log.EquipmentNumber))
        {
            if (string.Equals(log.EventName, "WorkOrdersSnapshot", StringComparison.OrdinalIgnoreCase))
            {
                await PushWorkOrdersSnapshotByEquipmentAsync(log.EquipmentNumber!, ctx, request.WorkOrders);
            }
            else if (string.Equals(log.EventName, "DocsQueueSnapshot", StringComparison.OrdinalIgnoreCase))
            {
                await PushDocsQueueByEquipmentAsync(log.EquipmentNumber!, ctx, request.DocQueue);
            }
        }
        else
        {
            throw new InvalidOperationException($"无法重放未知目标的记录：{log.Id}");
        }
        _logger.LogInformation("重放记录完成: {Id}", request.OriginalLog.Id);
    }
     /// <summary>
     /// 准备负载封装
     /// </summary>
     /// <param name="payload"> 要封装的负载对象 </param>
     /// <returns></returns>
    private PayloadEnvelope PrepareEnvelope(object payload)
    {
        _logger.LogInformation("准备负载封装: {Payload}", payload);
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var bytes = Encoding.UTF8.GetBytes(json);
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        var snippet = json.Length > RawPayloadLimit ? json.Substring(0, RawPayloadLimit) : json;
        _logger.LogInformation("负载封装: {Hash} {Size} {Snippet}", hash, bytes.Length, snippet);
        return new PayloadEnvelope(payload, bytes.Length, hash, snippet);
    }
    /// <summary>
    /// 推送通道
    /// </summary>
    /// <param name="eventName"></param>
    /// <param name="channel"></param>
    /// <param name="envelope"></param>
    /// <param name="deviceCode"></param>
    /// <param name="equipmentNumber"></param>
    /// <param name="sender"></param>
    /// <param name="context"></param>
    /// <returns></returns>
    private async Task<Exception?> PushChannelAsync(
        string eventName,
        string channel,
        PayloadEnvelope envelope,
        string? deviceCode,
        string? equipmentNumber,
        Func<object, Task> sender,
        PushLogContext context)
    {
        _logger.LogInformation("准备推送通道: {Event} to {Channel} (Device:{Device}, Equip:{Equip})", eventName, channel, deviceCode ?? "-", equipmentNumber ?? "-");
        var log = new PushLogEntity
        {
            DeviceCode = deviceCode,
            EquipmentNumber = equipmentNumber,
            EventName = eventName,
            Channel = channel,
            PayloadHash = envelope.Hash,
            PayloadSize = envelope.Size,
            Status = PushLogStatus.Pending,
            AttemptCount = 1,
            TriggerType = context.TriggerType,
            TriggeredBy = context.TriggeredBy,
            TriggeredAt = DateTime.Now,
            CorrelationId = context.CorrelationId,
            ParentId = context.ParentId,
            RawPayload = envelope.RawSnippet
        };

        await _pushLogService.CreateAsync(log);
        context.AddCreatedLogId(log.Id);

        try
        {
            _logger.LogInformation(
                "Pushing {Event} to {Channel} (Device:{Device}, Equip:{Equip})",
                eventName,
                channel,
                string.IsNullOrWhiteSpace(deviceCode) ? "-" : deviceCode,
                string.IsNullOrWhiteSpace(equipmentNumber) ? "-" : equipmentNumber);
            await sender(envelope.Data);
            log.Status = PushLogStatus.Success;
            log.CompletedAt = DateTime.Now;
            return null;
        }
        catch (Exception ex)
        {
            log.Status = PushLogStatus.Failed;
            log.CompletedAt = DateTime.Now;
            log.ErrorReason = ex.Message;
            log.AttemptCount++;
            _logger.LogError(ex, "推送 {Event} 到 {Channel} 失败 (Device:{Device}, Equip:{Equip})", eventName, channel, deviceCode, equipmentNumber);
            try
            {
                await _pushAlertService.NotifyFailureAsync(log, ex);
            }
            catch (Exception alertEx)
            {
                _logger.LogWarning(alertEx, "推送失败告警通知失败: LogId={LogId}", log.Id);
            }
            return ex;
        }
        finally
        {
            await _pushLogService.UpdateAsync(log);
            _logger.LogInformation("推送通道完成: {Event} to {Channel} (Device:{Device}, Equip:{Equip})", eventName, channel, deviceCode ?? "-", equipmentNumber ?? "-");
        }
      
    }
    /// <summary>
    /// 抛出聚合异常（如有）
    /// </summary>
    /// <param name="failures"></param>
    private static void ThrowIfFailures(List<Exception> failures)
    {
    
        if (failures.Count == 0) return;
        if (failures.Count == 1) throw failures[0];
        throw new AggregateException(failures);
    }

    private sealed record PayloadEnvelope(object Data, int Size, string Hash, string? RawSnippet);
}

internal static class ExceptionListExtensions
{
    public static void AddIfNotNull(this List<Exception> list, Exception? ex)
    {
        if (ex != null) list.Add(ex);
    }
}
