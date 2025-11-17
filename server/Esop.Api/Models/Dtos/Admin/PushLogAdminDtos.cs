using System;
using Esop.Api.Models.Entities;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Services.Interfaces;

namespace Esop.Api.Models.Dtos.Admin;

public class PushLogAdminItem
{
    public Guid Id { get; set; }
    public string? DeviceCode { get; set; }
    public string? EquipmentNumber { get; set; }
    public string EventName { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public PushLogStatus Status { get; set; }
    public string? ErrorReason { get; set; }
    public int AttemptCount { get; set; }
    public PushTriggerType TriggerType { get; set; }
    public string? TriggeredBy { get; set; }
    public DateTime TriggeredAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public Guid? CorrelationId { get; set; }
    public Guid? ParentId { get; set; }
    public int PayloadSize { get; set; }
}

public class PushLogsQueryDto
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

    public PushLogQuery ToQuery() => new()
    {
        Begin = Begin,
        End = End,
        DeviceCode = DeviceCode,
        EquipmentNumber = EquipmentNumber,
        EventName = EventName,
        Channel = Channel,
        Status = Status,
        TriggerType = TriggerType,
        ParentId = ParentId,
        CorrelationId = CorrelationId,
        PageIndex = PageIndex,
        PageSize = PageSize
    };
}

public class PushReplaySummaryDto
{
    public Guid SourceLogId { get; set; }
    public Guid CorrelationId { get; set; }
    public string? DeviceCode { get; set; }
    public string? EquipmentNumber { get; set; }
    public PushTriggerType TriggerType { get; set; }
    public string? TriggeredBy { get; set; }
}
