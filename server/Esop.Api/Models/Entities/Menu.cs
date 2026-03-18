using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 菜单实体
/// </summary>
[SugarTable("Menus")]
public class Menu : BaseEntity
{
    /// <summary>
    /// 菜单名称
    /// </summary>
    [SugarColumn(IsNullable = false, Length = 100)]
    public string MenuName { get; set; } = string.Empty;

    /// <summary>
    /// 菜单编码
    /// </summary>
    [SugarColumn(IsNullable = false, Length = 50)]
    public string MenuCode { get; set; } = string.Empty;

    /// <summary>
    /// 上级菜单ID
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public Guid? ParentId { get; set; }

    /// <summary>
    /// 菜单类型 (1:目录, 2:菜单, 3:按钮)
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "1")]
    public int MenuType { get; set; } = 1;

    /// <summary>
    /// 菜单路径
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 200)]
    public string? Path { get; set; }

    /// <summary>
    /// 组件路径
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 200)]
    public string? Component { get; set; }

    /// <summary>
    /// 权限标识
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 100)]
    public string? Permission { get; set; }

    /// <summary>
    /// 图标
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 50)]
    public string? Icon { get; set; }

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
    /// 菜单路径
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 500)]
    public string? MenuPath { get; set; }

    /// <summary>
    /// 菜单描述
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 500)]
    public string? Description { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "1")]
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 是否外链
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "0")]
    public bool IsExternal { get; set; } = false;

    /// <summary>
    /// 导航属性 - 上级菜单
    /// </summary>
    [Navigate(NavigateType.OneToOne, nameof(ParentId))]
    public Menu? Parent { get; set; }

    /// <summary>
    /// 导航属性 - 下级菜单
    /// </summary>
    [Navigate(NavigateType.OneToMany, nameof(ParentId))]
    public List<Menu>? Children { get; set; }

    /// <summary>
    /// 导航属性 - 角色菜单关联
    /// </summary>
    [Navigate(NavigateType.OneToMany, nameof(RoleMenu.MenuId))]
    public List<RoleMenu>? RoleMenus { get; set; }
}