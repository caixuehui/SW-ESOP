using System;

namespace Esop.Api.Models.Dtos;

/// <summary>
/// 菜单创建DTO
/// </summary>
public class CreateMenuDto
{
    /// <summary>
    /// 菜单编码
    /// </summary>
    public string MenuCode { get; set; } = string.Empty;

    /// <summary>
    /// 菜单名称
    /// </summary>
    public string MenuName { get; set; } = string.Empty;

    /// <summary>
    /// 上级菜单ID
    /// </summary>
    public Guid? ParentId { get; set; }

    /// <summary>
    /// 菜单路径
    /// </summary>
    public string? MenuPath { get; set; }

    /// <summary>
    /// 菜单图标
    /// </summary>
    public string? MenuIcon { get; set; }

    /// <summary>
    /// 菜单类型 (1:目录, 2:菜单, 3:按钮)
    /// </summary>
    public int MenuType { get; set; } = 1;

    /// <summary>
    /// 排序号
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// 路由路径
    /// </summary>
    public string? RoutePath { get; set; }

    /// <summary>
    /// 图标
    /// </summary>
    public string? Icon { get; set; }

    /// <summary>
    /// 菜单描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 是否显示
    /// </summary>
    public bool IsVisible { get; set; } = true;
}

/// <summary>
/// 菜单更新DTO
/// </summary>
public class UpdateMenuDto
{
    /// <summary>
    /// 菜单ID
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// 菜单名称
    /// </summary>
    public string MenuName { get; set; } = string.Empty;

    /// <summary>
    /// 上级菜单ID
    /// </summary>
    public Guid? ParentId { get; set; }

    /// <summary>
    /// 菜单路径
    /// </summary>
    public string? MenuPath { get; set; }

    /// <summary>
    /// 菜单图标
    /// </summary>
    public string? MenuIcon { get; set; }

    /// <summary>
    /// 菜单类型
    /// </summary>
    public int MenuType { get; set; }

    /// <summary>
    /// 排序号
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// 菜单描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 是否显示
    /// </summary>
    public bool IsVisible { get; set; } = true;
}

/// <summary>
/// 菜单信息DTO
/// </summary>
public class MenuDto
{
    /// <summary>
    /// 菜单ID
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// 菜单编码
    /// </summary>
    public string MenuCode { get; set; } = string.Empty;

    /// <summary>
    /// 菜单名称
    /// </summary>
    public string MenuName { get; set; } = string.Empty;

    /// <summary>
    /// 上级菜单ID
    /// </summary>
    public Guid? ParentId { get; set; }

    /// <summary>
    /// 上级菜单名称
    /// </summary>
    public string? ParentName { get; set; }

    /// <summary>
    /// 菜单路径
    /// </summary>
    public string? MenuPath { get; set; }

    /// <summary>
    /// 菜单图标
    /// </summary>
    public string? MenuIcon { get; set; }

    /// <summary>
    /// 菜单类型
    /// </summary>
    public int MenuType { get; set; }

    /// <summary>
    /// 排序号
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// 菜单描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// 是否显示
    /// </summary>
    public bool IsVisible { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// 子菜单列表
    /// </summary>
    public List<MenuDto>? Children { get; set; }

    /// <summary>
    /// 权限列表
    /// </summary>
    public List<PermissionDto>? Permissions { get; set; }

    /// <summary>
    /// 角色数量
    /// </summary>
    public int RoleCount { get; set; }
}

/// <summary>
/// 菜单查询DTO
/// </summary>
public class MenuQueryDto
{
    /// <summary>
    /// 菜单编码
    /// </summary>
    public string? MenuCode { get; set; }

    /// <summary>
    /// 菜单名称
    /// </summary>
    public string? MenuName { get; set; }

    /// <summary>
    /// 菜单类型
    /// </summary>
    public int? MenuType { get; set; }

    /// <summary>
    /// 上级菜单ID
    /// </summary>
    public Guid? ParentId { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool? IsEnabled { get; set; }

    /// <summary>
    /// 是否显示
    /// </summary>
    public bool? IsVisible { get; set; }

    /// <summary>
    /// 页码
    /// </summary>
    public int PageIndex { get; set; } = 1;

    /// <summary>
    /// 页大小
    /// </summary>
    public int PageSize { get; set; } = 20;
}

/// <summary>
/// 设置菜单状态DTO
/// </summary>
public class SetMenuStatusDto
{
    /// <summary>
    /// 菜单ID
    /// </summary>
    public Guid MenuId { get; set; }
    
    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; }
}