using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 部门实体
/// </summary>
[SugarTable("Departments")]
public class Department : BaseEntity
{
    /// <summary>
    /// 部门编码
    /// </summary>
    [SugarColumn(IsNullable = false, Length = 50)]
    public string DepartmentCode { get; set; } = string.Empty;

    /// <summary>
    /// 部门名称
    /// </summary>
    [SugarColumn(IsNullable = false, Length = 100)]
    public string DepartmentName { get; set; } = string.Empty;

    /// <summary>
    /// 上级部门ID
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public Guid? ParentId { get; set; }

    /// <summary>
    /// 排序
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "0")]
    public int SortOrder { get; set; } = 0;

    /// <summary>
    /// 层级
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "1")]
    public int Level { get; set; } = 1;

    /// <summary>
    /// 部门路径
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 500)]
    public string? Path { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "1")]
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 导航属性 - 上级部门
    /// </summary>
    [Navigate(NavigateType.OneToOne, nameof(ParentId))]
    public Department? Parent { get; set; }

    /// <summary>
    /// 导航属性 - 下级部门
    /// </summary>
    [Navigate(NavigateType.OneToMany, nameof(ParentId))]
    public List<Department>? Children { get; set; }

    /// <summary>
    /// 导航属性 - 部门用户
    /// </summary>
    [Navigate(NavigateType.OneToMany, nameof(User.DepartmentId))]
    public List<User>? Users { get; set; }
}