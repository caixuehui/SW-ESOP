using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 角色权限关联实体
/// </summary>
[SugarTable("RolePermissions")]
public class RolePermission : BaseEntity
{
    /// <summary>
    /// 角色ID
    /// </summary>
    [SugarColumn(IsNullable = false)]
    public Guid RoleId { get; set; }

    /// <summary>
    /// 权限ID
    /// </summary>
    [SugarColumn(IsNullable = false)]
    public Guid PermissionId { get; set; }

    /// <summary>
    /// 导航属性 - 角色
    /// </summary>
    [Navigate(NavigateType.OneToOne, nameof(RoleId))]
    public Role? Role { get; set; }

    /// <summary>
    /// 导航属性 - 权限
    /// </summary>
    [Navigate(NavigateType.OneToOne, nameof(PermissionId))]
    public Permission? Permission { get; set; }
}