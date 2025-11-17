using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Esop.Api.Models.Dtos;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Models.Entities;
using Esop.Api.Services.Interfaces;
using Microsoft.Extensions.Logging;
using SqlSugar;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 推送日志持久化与重放服务实现。
/// </summary>
public class PushLogService : IPushLogService
{
    private readonly SqlSugarClient _db;
    private readonly ILogger<PushLogService> _logger;
    private readonly IWorkOrderService _workOrderService;
    private readonly IDocumentService _documentService;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const int DefaultRetentionDays = 30;

    public PushLogService(
        SqlSugarClient db,
        ILogger<PushLogService> logger,
        IWorkOrderService workOrderService,
        IDocumentService documentService)
    {
        _db = db;
        _logger = logger;
        _workOrderService = workOrderService;
        _documentService = documentService;
    }
    /// <summary>
    /// 创建推送日志记录
    /// <param name="entity">推送日志实体</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns></returns>
    /// <response code="201">已创建，返回推送日志实体</response>
    /// <response code="400">校验失败：设备代码格式错误</response>
    /// <response code="404">设备不存在</response>
    /// </summary>
    public async Task<PushLogEntity> CreateAsync(PushLogEntity entity, CancellationToken cancellationToken = default)
    {
        entity.Id = entity.Id == Guid.Empty ? Guid.NewGuid() : entity.Id;
        if (entity.TriggeredAt == default)
        {
            entity.TriggeredAt = DateTime.Now;
        }
        if (entity.AttemptCount <= 0)
        {
            entity.AttemptCount = 1;
        }
        if (entity.PayloadSize < 0)
        {
            entity.PayloadSize = 0;
        }
        if (entity.ExpireAt == null)
        {
            entity.ExpireAt = entity.TriggeredAt.AddDays(DefaultRetentionDays);
        }

        await _db.Insertable(entity).ExecuteCommandAsync();
        return entity;
    }
    /// <summary>
    /// 更新推送日志记录
    /// <param name="entity">推送日志实体</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns></returns>
    /// </summary>
    public async Task UpdateAsync(PushLogEntity entity, CancellationToken cancellationToken = default)
    {
        await _db.Updateable(entity).ExecuteCommandAsync();
    }
    /// <summary>
    /// 查询推送日志（分页）
    /// <param name="query">查询参数</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns></returns>
    /// </summary>
    public async Task<PagedResult<PushLogEntity>> QueryAsync(PushLogQuery query, CancellationToken cancellationToken = default)
    {
        var q = _db.Queryable<PushLogEntity>();

        if (query.Begin.HasValue)
        {
            q = q.Where(x => x.TriggeredAt >= query.Begin.Value);
        }
        if (query.End.HasValue)
        {
            q = q.Where(x => x.TriggeredAt < query.End.Value);
        }
        if (!string.IsNullOrWhiteSpace(query.DeviceCode))
        {
            q = q.Where(x => x.DeviceCode == query.DeviceCode);
        }
        if (!string.IsNullOrWhiteSpace(query.EquipmentNumber))
        {
            q = q.Where(x => x.EquipmentNumber == query.EquipmentNumber);
        }
        if (!string.IsNullOrWhiteSpace(query.EventName))
        {
            q = q.Where(x => x.EventName == query.EventName);
        }
        if (query.Status.HasValue)
        {
            q = q.Where(x => x.Status == query.Status.Value);
        }
        if (query.TriggerType.HasValue)
        {
            q = q.Where(x => x.TriggerType == query.TriggerType.Value);
        }
        if (!string.IsNullOrWhiteSpace(query.Channel))
        {
            q = q.Where(x => x.Channel == query.Channel);
        }
        if (query.ParentId.HasValue)
        {
            q = q.Where(x => x.ParentId == query.ParentId.Value);
        }
        if (query.CorrelationId.HasValue)
        {
            q = q.Where(x => x.CorrelationId == query.CorrelationId.Value);
        }

        var pageIndex = query.PageIndex <= 0 ? 1 : query.PageIndex;
        var pageSize = query.PageSize <= 0 ? 20 : Math.Min(query.PageSize, 200);

        RefAsync<int> total = 0;
        var items = await q.OrderBy(x => x.TriggeredAt, OrderByType.Desc)
            .ToPageListAsync(pageIndex, pageSize, total);

        return PagedResult<PushLogEntity>.From((int)total, pageIndex, pageSize, items);
    }
    /// <summary>
    /// 获取推送日志记录
    /// <param name="id">推送日志ID</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns></returns>
    /// </summary>

    public async Task<PushLogEntity?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _db.Queryable<PushLogEntity>()
            .FirstAsync(x => x.Id == id);
    }
    /// <summary>
    /// 确认推送日志为已读  
    /// <param name="id">推送日志ID</param>
    /// <param name="handledBy">处理人</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns></returns>
    /// </summary>

    public async Task AcknowledgeAsync(Guid id, string? handledBy, CancellationToken cancellationToken = default)
    {
        var log = await GetAsync(id, cancellationToken);
        if (log == null)
        {
            throw new InvalidOperationException($"推送日志 {id} 不存在");
        }
        if (log.Status == PushLogStatus.Success)
        {
            return; // 已成功则视为幂等
        }

        log.Status = PushLogStatus.Success;
        log.CompletedAt = DateTime.Now;
        log.ErrorReason = null;
        log.TriggeredBy = handledBy ?? log.TriggeredBy;

        await UpdateAsync(log, cancellationToken);
    }
    /// <summary>
    /// 重放推送日志        
    /// <param name="id">推送日志ID</param>
    /// <param name="triggeredBy">触发人</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns></returns>
    /// </summary>
    public async Task<PushReplayRequest> ReplayAsync(Guid id, string? triggeredBy, CancellationToken cancellationToken = default)
    {
        var log = await GetAsync(id, cancellationToken);
        if (log == null)
        {
            throw new InvalidOperationException($"推送日志 {id} 不存在");
        }
        if (log.Status == PushLogStatus.Pending)
        {
            throw new InvalidOperationException("待处理的推送尚未完成，无法重放");
        }

        await EnsureTargetAvailableAsync(log, cancellationToken);

        IReadOnlyList<WorkOrderDto> workOrders = Array.Empty<WorkOrderDto>();
        IReadOnlyList<DocQueueItemDto> docQueue = Array.Empty<DocQueueItemDto>();
        var useRawPayload = false;

        if (!string.IsNullOrWhiteSpace(log.RawPayload))
        {
            try
            {
                if (string.Equals(log.EventName, "WorkOrdersSnapshot", StringComparison.OrdinalIgnoreCase))
                {
                    var parsed = JsonSerializer.Deserialize<List<WorkOrderDto>>(log.RawPayload!, JsonOptions);
                    if (parsed is { Count: > 0 })
                    {
                        workOrders = parsed;
                        useRawPayload = true;
                    }
                }
                else if (string.Equals(log.EventName, "DocsQueueSnapshot", StringComparison.OrdinalIgnoreCase))
                {
                    var parsed = JsonSerializer.Deserialize<List<DocQueueItemDto>>(log.RawPayload!, JsonOptions);
                    if (parsed is { Count: > 0 })
                    {
                        docQueue = parsed;
                        useRawPayload = true;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "重放解析 RawPayload 失败，将回退为重新生成：LogId={LogId}", id);
            }
        }

        if (!useRawPayload)
        {
            if (string.Equals(log.EventName, "WorkOrdersSnapshot", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(log.DeviceCode))
                {
                    var fresh = await _workOrderService.GetTodayWorkOrdersAsync(log.DeviceCode);
                    if (fresh != null && fresh.Count > 0)
                    {
                        workOrders = fresh;
                    }
                }
                else if (!string.IsNullOrWhiteSpace(log.EquipmentNumber))
                {
                    // 设备分组重放时，仍交由调用方通过 Notifier 聚合；此处返回空集合即可。
                    workOrders = Array.Empty<WorkOrderDto>();
                }
            }
            else if (string.Equals(log.EventName, "DocsQueueSnapshot", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(log.DeviceCode))
            {
                var fresh = await _documentService.GetQueueAsync(log.DeviceCode);
                if (fresh != null && fresh.Count > 0)
                {
                    docQueue = fresh;
                }
            }
        }

        var correlation = log.CorrelationId.HasValue && log.CorrelationId.Value != Guid.Empty
            ? log.CorrelationId.Value
            : Guid.NewGuid();
        var context = PushLogContext.Replay(log.Id, correlation, triggeredBy, log.RawPayload);

        return new PushReplayRequest
        {
            OriginalLog = log,
            Context = context,
            WorkOrders = workOrders,
            DocQueue = docQueue
        };
    }
     /// <summary>
     /// 确保重放目标可用
     /// <param name="log">推送日志实体</param>
     /// <param name="cancellationToken">取消令牌</param>
     /// <returns></returns>
     /// </summary>

    private async Task EnsureTargetAvailableAsync(PushLogEntity log, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(log.DeviceCode))
        {
            var exists = await _db.Queryable<DeviceEntity>()
                .Where(d => d.DeviceCode == log.DeviceCode && !d.IsDeleted && d.IsEnabled)
                .AnyAsync();
            if (!exists)
            {
                throw new InvalidOperationException($"设备 {log.DeviceCode} 已被禁用或删除，无法重放");
            }
        }

        if (!string.IsNullOrWhiteSpace(log.EquipmentNumber))
        {
            var exists = await _db.Queryable<ProcessEquipmentEntity>()
                .Where(e => e.Number == log.EquipmentNumber && !e.IsDeleted)
                .AnyAsync();
            if (!exists)
            {
                throw new InvalidOperationException($"工序设备 {log.EquipmentNumber} 不存在或已删除，无法重放");
            }
        }
    }
}
