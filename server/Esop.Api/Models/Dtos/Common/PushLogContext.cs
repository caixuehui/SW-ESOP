using System;
using System.Collections.Generic;
using Esop.Api.Models.Entities;

namespace Esop.Api.Models.Dtos.Common;

/// <summary>
/// 推送日志上下文：用于传递触发来源、关联标识等信息。
/// </summary>
public sealed class PushLogContext
{
    public PushTriggerType TriggerType { get; }
    public Guid CorrelationId { get; }
    public Guid? ParentId { get; }
    public string? TriggeredBy { get; }
    public string? RawPayload { get; }
    private readonly List<Guid> _createdLogIds = new();

    /// <summary>
    /// 已创建的推送日志 Id 列表（用于返回调用方做进一步追踪）。
    /// </summary>
    public IReadOnlyList<Guid> CreatedLogIds => _createdLogIds;

    private PushLogContext(PushTriggerType triggerType, Guid correlationId, Guid? parentId, string? triggeredBy, string? rawPayload)
    {
        TriggerType = triggerType;
        CorrelationId = correlationId;
        ParentId = parentId;
        TriggeredBy = triggeredBy;
        RawPayload = rawPayload;
    }

    public static PushLogContext Auto(Guid? correlationId = null, string? triggeredBy = null, string? rawPayload = null)
        => new(PushTriggerType.Auto, correlationId ?? Guid.NewGuid(), null, triggeredBy, rawPayload);

    public static PushLogContext Manual(Guid? correlationId = null, string? triggeredBy = null, string? rawPayload = null)
        => new(PushTriggerType.Manual, correlationId ?? Guid.NewGuid(), null, triggeredBy, rawPayload);

    public static PushLogContext Replay(Guid parentId, Guid? correlationId = null, string? triggeredBy = null, string? rawPayload = null)
        => new(PushTriggerType.Replay, correlationId ?? Guid.NewGuid(), parentId, triggeredBy, rawPayload);

    internal void AddCreatedLogId(Guid id)
    {
        if (id != Guid.Empty)
        {
            _createdLogIds.Add(id);
        }
    }
}
