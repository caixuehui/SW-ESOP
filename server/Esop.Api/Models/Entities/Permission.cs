using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 权限实体
/// </summary>
[SugarTable("Permissions")]
public class Permission : BaseEntity
{
    /// <summary>
    /// 权限编码
    /// </summary>
    [SugarColumn(IsNullable = false, Length = 100)]
    public string PermissionCode { get; set; } = string.Empty;

    /// <summary>
    /// 权限名称
    /// </summary>
    [SugarColumn(IsNullable = false, Length = 100)]
    public string PermissionName { get; set; } = string.Empty;

    /// <summary>
    /// 权限类型 (1:菜单权限, 2:操作权限, 3:数据权限)
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "1")]
    public int PermissionType { get; set; } = 1;

    /// <summary>
    /// 菜单ID
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public Guid? MenuId { get; set; }

    /// <summary>
    /// 操作类型
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 50)]
    public string? Action { get; set; }

    /// <summary>
    /// 资源标识
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 200)]
    public string? Resource { get; set; }

    /// <summary>
    /// 权限描述
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 500)]
    public string? Description { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "1")]
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 导航属性 - 关联菜单
    /// </summary>
    [Navigate(NavigateType.OneToOne, nameof(MenuId))]
    public Menu? Menu { get; set; }

    /// <summary>
    /// 导航属性 - 角色权限关联
    /// </summary>
    [Navigate(NavigateType.OneToMany, nameof(RolePermission.PermissionId))]
    public List<RolePermission>? RolePermissions { get; set; }
}