using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 工单（今日/历史）
/// </summary>
[SugarTable("WorkOrders")]
public class WorkOrderEntity
{
    /// <summary>
    /// 主键
    /// </summary>
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }
    /// <summary>
    /// 工单编号
    /// </summary>
    public string Code { get; set; } = default!;  // 工单编号
    /// <summary>
    /// 排产时间
    /// </summary>
    public DateTime ScheduleTime { get; set; }
    /// <summary>
    /// 产品编码
    /// </summary>
    public string ProductCode { get; set; } = default!;
    /// <summary>
    /// 产品名称
    /// </summary>
    public string ProductName { get; set; } = default!;
    /// <summary>
    /// 产品型号（可空，数据库要求非 null，未提供时存储为空字符串）。
    /// </summary>
    public string? ProductModel { get; set; } = string.Empty;
    /// <summary>
    /// 模具型号（可空，未提供时存储为空字符串）。
    /// </summary>
    public string? MoldModel { get; set; } = string.Empty;
    /// <summary>
    /// 计划产量
    /// </summary>
    public int PlanQty { get; set; }
    /// <summary>
    /// 已生产数量
    /// </summary>
    public int ProducedQty { get; set; }
    /// <summary>
    /// 状态（Producing/Paused/Planned/Done）
    /// </summary>
    public string Status { get; set; } = default!; // Producing/Paused/Planned/Done
    // 注意：原 DeviceCode 列已移除，改为按 EquipmentNumber 维度关联
    /// <summary>
    /// 关联的工序设备编号（按设备维度共享工单/文档）
    /// </summary>
    [SugarColumn(Length = 64)]
    public string EquipmentNumber { get; set; } = default!;
    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; }
    /// <summary>
    /// 软删除标记
    /// </summary>
    public bool IsDeleted { get; set; }

    // 审计与备注
    /// <summary>
    /// 备注
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Remark { get; set; }
    /// <summary>
    /// 创建人
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? CreatedBy { get; set; }
    /// <summary>
    /// 创建时间（UTC）
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? CreatedAt { get; set; }
    /// <summary>
    /// 更新人
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? UpdatedBy { get; set; }
    /// <summary>
    /// 更新时间（UTC）
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// 工单关联文档（多对多）
/// </summary>
[SugarTable("WorkOrderDocuments")]
public class WorkOrderDocumentEntity
{
    /// <summary>
    /// 工单 Id（复合主键）
    /// </summary>
    [SugarColumn(IsPrimaryKey = true)]
    public Guid WorkOrderId { get; set; }
    /// <summary>
    /// 文档 Id（复合主键）
    /// </summary>
    [SugarColumn(IsPrimaryKey = true)]
    public Guid DocumentId { get; set; }
    /// <summary>
    /// 文档类型（冗余）
    /// </summary>
    public string DocType { get; set; } = default!;
    /// <summary>
    /// 要求的版本（可空；为空表示使用当前版本）。字符串形式，例如 "1"、"1.0.0"。
    /// </summary>
    [SugarColumn(ColumnDataType = "nvarchar(64)", IsNullable = true)]
    public string? VersionRequired { get; set; }
    /// <summary>
    /// 软删除标记
    /// </summary>
    public bool IsDeleted { get; set; }

    // 审计与备注
    /// <summary>
    /// 备注
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Remark { get; set; }
    /// <summary>
    /// 创建人
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? CreatedBy { get; set; }
    /// <summary>
    /// 创建时间（UTC）
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? CreatedAt { get; set; }
    /// <summary>
    /// 更新人
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? UpdatedBy { get; set; }
    /// <summary>
    /// 更新时间（UTC）
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// 工单文档版本变更履历（审计）。
/// </summary>
[SugarTable("WorkOrderVersions")]
public class WorkOrderVersionEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }
    /// <summary>
    /// 工单 Id
    /// </summary>
    public Guid WorkOrderId { get; set; }
    /// <summary>
    /// 文档 Id
    /// </summary>
    public Guid DocumentId { get; set; }
    /// <summary>
    /// 旧版本（可空：首次建立或原来跟随 CurrentVersion 时为空）
    /// </summary>
    [SugarColumn(IsNullable = true, ColumnDataType = "nvarchar(64)")] public string? OldVersion { get; set; }
    /// <summary>
    /// 新版本（字符串）
    /// </summary>
    [SugarColumn(ColumnDataType = "nvarchar(64)")] public string NewVersion { get; set; } = default!;
    /// <summary>
    /// 变更原因（如：Promote/DryRun/ManualOverride）
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Reason { get; set; }
    /// <summary>
    /// 操作人（可空）
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? ChangedBy { get; set; }
    /// <summary>
    /// 变更时间 
    /// </summary>
    public DateTime ChangedAt { get; set; }
    /// <summary>
    /// 软删除标记（保留扩展可能）
    /// </summary>
    public bool IsDeleted { get; set; }
}
