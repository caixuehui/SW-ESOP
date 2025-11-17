using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 实时推送日志：记录每一次向终端/设备分组推送的执行状态。
/// </summary>
[SugarTable("PushLogs")]
public class PushLogEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? DeviceCode { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? EquipmentNumber { get; set; }

    [SugarColumn(Length = 64, IsNullable = false)]
    public string EventName { get; set; } = default!;

    [SugarColumn(Length = 16, IsNullable = false)]
    public string Channel { get; set; } = "SignalR";

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? PayloadHash { get; set; }

    [SugarColumn(IsNullable = false)]
    public int PayloadSize { get; set; }

    [SugarColumn(ColumnDataType = "TINYINT", IsNullable = false)]
    public PushLogStatus Status { get; set; } = PushLogStatus.Pending;

    [SugarColumn(Length = 1024, IsNullable = true)]
    public string? ErrorReason { get; set; }

    [SugarColumn(IsNullable = false)]
    public int AttemptCount { get; set; } = 1;

    [SugarColumn(ColumnDataType = "TINYINT", IsNullable = false)]
    public PushTriggerType TriggerType { get; set; } = PushTriggerType.Auto;

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? TriggeredBy { get; set; }

    [SugarColumn(IsNullable = false)]
    public DateTime TriggeredAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? CompletedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? CorrelationId { get; set; }

    [SugarColumn(IsNullable = true)]
    public Guid? ParentId { get; set; }

    [SugarColumn(IsNullable = true, ColumnDataType = "NVARCHAR(MAX)")]
    public string? RawPayload { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? ExpireAt { get; set; }
}

/// <summary>
/// 推送执行状态。
/// </summary>
public enum PushLogStatus : byte
{
    Pending = 0,
    Success = 1,
    Failed = 2
}

/// <summary>
/// 推送触发来源。
/// </summary>
public enum PushTriggerType : byte
{
    Auto = 0,
    Manual = 1,
    Replay = 2
}
