using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 工序类型（例如 SJ=塑胶、HJ=焊接、DPH=动平衡 等）。
/// </summary>
[SugarTable("ProcessTypes")]
public class ProcessTypeEntity
{
    /// <summary>
    /// 类型编码，主键。
    /// </summary>
    [SugarColumn(IsPrimaryKey = true)]
    public string Code { get; set; } = default!;   // 类型编码
    /// <summary>
    /// 类型名称。
    /// </summary>
    public string Name { get; set; } = default!;   // 类型名称
    /// <summary>
    /// 是否启用。
    /// </summary>
    public bool IsEnabled { get; set; }           // 是否启用
    /// <summary>
    /// 软删除标记。
    /// </summary>
    public bool IsDeleted { get; set; }

    // 审计字段
    /// <summary>
    /// 备注。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Remark { get; set; }
    /// <summary>
    /// 创建人。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? CreatedBy { get; set; }
    /// <summary>
    /// 创建时间（UTC）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? CreatedAt { get; set; }
    /// <summary>
    /// 更新人。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? UpdatedBy { get; set; }
    /// <summary>
    /// 更新时间（UTC）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// 工序设备实体，对应产线上的设备主数据。
/// </summary>
[SugarTable("ProcessEquipments")]
public class ProcessEquipmentEntity
{
    /// <summary>
    /// 主键。
    /// </summary>
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }
    /// <summary>
    /// 工序类型编码（关联 ProcessTypes.Code）。
    /// </summary>
    public string ProcessType { get; set; } = default!;  // 工序类型编码，关联 ProcessTypes.Code
    /// <summary>
    /// 设备编号。
    /// </summary>
    public string Number { get; set; } = default!;       // 设备编号
    /// <summary>
    /// 设备名称。
    /// </summary>
    public string Name { get; set; } = default!;         // 设备名称
    /// <summary>
    /// 是否已绑定终端。
    /// </summary>
    public bool IsBound { get; set; }
    /// <summary>
    /// 是否启用。
    /// </summary>
    public bool IsEnabled { get; set; }
    /// <summary>
    /// 软删除标记。
    /// </summary>
    public bool IsDeleted { get; set; }

    // 审计字段
    /// <summary>
    /// 备注。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Remark { get; set; }
    /// <summary>
    /// 创建人。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? CreatedBy { get; set; }
    /// <summary>
    /// 创建时间（UTC）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? CreatedAt { get; set; }
    /// <summary>
    /// 更新人。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? UpdatedBy { get; set; }
    /// <summary>
    /// 更新时间（UTC）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? UpdatedAt { get; set; }
}
