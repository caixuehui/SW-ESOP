using System;

namespace Esop.Api.Models.Dtos;

/// <summary>
/// 角色创建DTO
/// </summary>
public class CreateRoleDto
{
    /// <summary>
    /// 角色编码
    /// </summary>
    public string RoleCode { get; set; } = string.Empty;

    /// <summary>
    /// 角色名称
    /// </summary>
    public string RoleName { get; set; } = string.Empty;

    /// <summary>
    /// 角色类型 (1:系统角色, 2:自定义角色)
    /// </summary>
    public int RoleType { get; set; } = 1;

    /// <summary>
    /// 角色描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 权限ID列表
    /// </summary>
    public List<Guid>? PermissionIds { get; set; }

    /// <summary>
    /// 菜单ID列表
    /// </summary>
    public List<Guid>? MenuIds { get; set; }
}

/// <summary>
/// 角色更新DTO
/// </summary>
public class UpdateRoleDto
{
    /// <summary>
    /// 角色ID
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// 角色名称
    /// </summary>
    public string RoleName { get; set; } = string.Empty;

    /// <summary>
    /// 角色类型 (1:系统角色, 2:自定义角色)
    /// </summary>
    public int RoleType { get; set; } = 2;

    /// <summary>
    /// 角色描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 权限ID列表
    /// </summary>
    public List<Guid>? PermissionIds { get; set; }

    /// <summary>
    /// 菜单ID列表
    /// </summary>
    public List<Guid>? MenuIds { get; set; }
}

/// <summary>
/// 角色信息DTO
/// </summary>
public class RoleDto
{
    /// <summary>
    /// 角色ID
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// 角色编码
    /// </summary>
    public string RoleCode { get; set; } = string.Empty;

    /// <summary>
    /// 角色名称
    /// </summary>
    public string RoleName { get; set; } = string.Empty;

    /// <summary>
    /// 角色类型
    /// </summary>
    public int RoleType { get; set; }

    /// <summary>
    /// 角色描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// 权限列表
    /// </summary>
    public List<PermissionDto>? Permissions { get; set; }

    /// <summary>
    /// 菜单列表
    /// </summary>
    public List<MenuDto>? Menus { get; set; }

    /// <summary>
    /// 用户数量
    /// </summary>
    public int UserCount { get; set; }
}

/// <summary>
/// 角色查询DTO
/// </summary>
public class RoleQueryDto
{
    /// <summary>
    /// 角色编码
    /// </summary>
    public string? RoleCode { get; set; }

    /// <summary>
    /// 角色名称
    /// </summary>
    public string? RoleName { get; set; }

    /// <summary>
    /// 角色类型
    /// </summary>
    public int? RoleType { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool? IsEnabled { get; set; }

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
/// 设置角色状态DTO
/// </summary>
public class SetRoleStatusDto
{
    /// <summary>
    /// 角色ID
    /// </summary>
    public Guid RoleId { get; set; }
    
    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; }
}