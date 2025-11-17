using System;
using System.Threading;
using System.Threading.Tasks;
using Esop.Api.Models.Dtos;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Models.Entities;

namespace Esop.Api.Services.Interfaces;

/// <summary>
/// 推送日志持久化与重放服务接口。
/// </summary>
public interface IPushLogService
{
    /// <summary>
    /// 创建推送日志记录（初始状态 Pending）。
    /// </summary>
    Task<PushLogEntity> CreateAsync(PushLogEntity entity, CancellationToken cancellationToken = default);

    /// <summary>
    /// 更新推送日志的状态、错误原因等字段。
    /// </summary>
    Task UpdateAsync(PushLogEntity entity, CancellationToken cancellationToken = default);

    /// <summary>
    /// 查询推送日志（分页）。
    /// </summary>
    Task<PagedResult<PushLogEntity>> QueryAsync(PushLogQuery query, CancellationToken cancellationToken = default);

    /// <summary>
    /// 获取单条推送日志。
    /// </summary>
    Task<PushLogEntity?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// 将失败日志标记为已处理（人工确认）。
    /// </summary>
    Task AcknowledgeAsync(Guid id, string? handledBy, CancellationToken cancellationToken = default);

    /// <summary>
    /// 手动触发重放，返回执行所需上下文与可复用的载荷。
    /// </summary>
    Task<PushReplayRequest> ReplayAsync(Guid id, string? triggeredBy, CancellationToken cancellationToken = default);
}

/// <summary>
/// 推送日志查询条件模型。
/// </summary>
public class PushLogQuery
{
    public DateTime? Begin { get; set; }
    public DateTime? End { get; set; }
    public string? DeviceCode { get; set; }
    public string? EquipmentNumber { get; set; }
    public string? EventName { get; set; }
    public string? Channel { get; set; }
    public PushLogStatus? Status { get; set; }
    public PushTriggerType? TriggerType { get; set; }
    public Guid? ParentId { get; set; }
    public Guid? CorrelationId { get; set; }
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

/// <summary>
/// 重放推送所需的上下文信息。
/// </summary>
public class PushReplayRequest
{
    public PushLogEntity OriginalLog { get; init; } = default!;
    public PushLogContext Context { get; init; } = default!;
    public IReadOnlyList<WorkOrderDto> WorkOrders { get; init; } = Array.Empty<WorkOrderDto>();
    public IReadOnlyList<DocQueueItemDto> DocQueue { get; init; } = Array.Empty<DocQueueItemDto>();
}
