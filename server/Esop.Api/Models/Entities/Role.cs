using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 角色实体
/// </summary>
[SugarTable("Roles")]
public class Role : BaseEntity
{
    /// <summary>
    /// 角色编码
    /// </summary>
    [SugarColumn(IsNullable = false, Length = 50)]
    public string RoleCode { get; set; } = string.Empty;

    /// <summary>
    /// 角色名称
    /// </summary>
    [SugarColumn(IsNullable = false, Length = 100)]
    public string RoleName { get; set; } = string.Empty;

    /// <summary>
    /// 角色类型 (1:系统角色, 2:自定义角色)
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "1")]
    public int RoleType { get; set; } = 1;

    /// <summary>
    /// 角色描述
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 500)]
    public string? Description { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "1")]
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 导航属性 - 用户角色关联
    /// </summary>
    [Navigate(NavigateType.OneToMany, nameof(UserRole.RoleId))]
    public List<UserRole>? UserRoles { get; set; }

    /// <summary>
    /// 导航属性 - 角色菜单关联
    /// </summary>
    [Navigate(NavigateType.OneToMany, nameof(RoleMenu.RoleId))]
    public List<RoleMenu>? RoleMenus { get; set; }

    /// <summary>
    /// 导航属性 - 角色权限关联
    /// </summary>
    [Navigate(NavigateType.OneToMany, nameof(RolePermission.RoleId))]
    public List<RolePermission>? RolePermissions { get; set; }
}