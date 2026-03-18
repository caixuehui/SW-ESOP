using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 角色菜单关联实体
/// </summary>
[SugarTable("RoleMenus")]
public class RoleMenu : BaseEntity
{
    /// <summary>
    /// 角色ID
    /// </summary>
    [SugarColumn(IsNullable = false)]
    public Guid RoleId { get; set; }

    /// <summary>
    /// 菜单ID
    /// </summary>
    [SugarColumn(IsNullable = false)]
    public Guid MenuId { get; set; }

    /// <summary>
    /// 导航属性 - 角色
    /// </summary>
    [Navigate(NavigateType.OneToOne, nameof(RoleId))]
    public Role? Role { get; set; }

    /// <summary>
    /// 导航属性 - 菜单
    /// </summary>
    [Navigate(NavigateType.OneToOne, nameof(MenuId))]
    public Menu? Menu { get; set; }
}