using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 通用基础实体，包含主键与审计字段。
/// </summary>
public class BaseEntity
{
    /// <summary>
    /// 主键 Id。
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, IsNullable = false)]
    public Guid Id { get; set; }

    /// <summary>
    /// 备注。
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? Remark { get; set; }

    /// <summary>
    /// 软删除标记（true 表示已删除）。
    /// </summary>
    [SugarColumn(ColumnName = "IsDeleted", IsNullable = false, DefaultValue = "0")]
    public bool IsDelete { get; set; }

    /// <summary>
    /// 创建人。
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? CreatedBy { get; set; }

    /// <summary>
    /// 创建时间（UTC）。
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? CreatedAt { get; set; }

    /// <summary>
    /// 更新人。
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? UpdatedBy { get; set; }

    /// <summary>
    /// 更新时间（UTC）。
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? UpdatedAt { get; set; }
}
