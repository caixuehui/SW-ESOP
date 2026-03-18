using System;

namespace Esop.Api.Models.Dtos;

/// <summary>
/// 用户权限信息DTO
/// </summary>
public class UserPermissionDto
{
    /// <summary>
    /// 用户ID
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// 用户名
    /// </summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>
    /// 真实姓名
    /// </summary>
    public string? RealName { get; set; }

    /// <summary>
    /// 部门ID
    /// </summary>
    public Guid? DepartmentId { get; set; }

    /// <summary>
    /// 部门名称
    /// </summary>
    public string? DepartmentName { get; set; }

    /// <summary>
    /// 角色列表
    /// </summary>
    public List<RoleDto> Roles { get; set; } = new List<RoleDto>();

    /// <summary>
    /// 权限列表
    /// </summary>
    public List<PermissionDto> Permissions { get; set; } = new List<PermissionDto>();

    /// <summary>
    /// 菜单列表
    /// </summary>
    public List<MenuDto> Menus { get; set; } = new List<MenuDto>();
}

/// <summary>
/// 用户角色分配DTO
/// </summary>
public class UserRoleAssignmentDto
{
    /// <summary>
    /// 用户ID
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// 角色ID列表
    /// </summary>
    public List<Guid> RoleIds { get; set; } = new List<Guid>();
}

/// <summary>
/// 角色权限分配DTO
/// </summary>
public class RolePermissionAssignmentDto
{
    /// <summary>
    /// 角色ID
    /// </summary>
    public Guid RoleId { get; set; }

    /// <summary>
    /// 权限ID列表
    /// </summary>
    public List<Guid> PermissionIds { get; set; } = new List<Guid>();
}

/// <summary>
/// 角色菜单分配DTO
/// </summary>
public class RoleMenuAssignmentDto
{
    /// <summary>
    /// 角色ID
    /// </summary>
    public Guid RoleId { get; set; }

    /// <summary>
    /// 菜单ID列表
    /// </summary>
    public List<Guid> MenuIds { get; set; } = new List<Guid>();
}

/// <summary>
/// 登录请求DTO
/// </summary>
public class LoginRequestDto
{
    /// <summary>
    /// 用户名
    /// </summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>
    /// 密码
    /// </summary>
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// 登录响应DTO
/// </summary>
public class LoginResponseDto
{
    /// <summary>
    /// 访问令牌
    /// </summary>
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>
    /// 刷新令牌
    /// </summary>
    public string RefreshToken { get; set; } = string.Empty;

    /// <summary>
    /// 过期时间
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// 用户信息
    /// </summary>
    public UserDto User { get; set; } = new UserDto();

    /// <summary>
    /// 权限信息
    /// </summary>
    public UserPermissionDto Permissions { get; set; } = new UserPermissionDto();
}

/// <summary>
/// 通用响应DTO
/// </summary>
public class ApiResponseDto<T>
{
    /// <summary>
    /// 是否成功
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// 消息
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// 数据
    /// </summary>
    public T? Data { get; set; }

    /// <summary>
    /// 错误代码
    /// </summary>
    public string? ErrorCode { get; set; }
}

/// <summary>
/// 分页响应DTO
/// </summary>
public class PagedResponseDto<T>
{
    /// <summary>
    /// 数据列表
    /// </summary>
    public List<T> Items { get; set; } = new List<T>();

    /// <summary>
    /// 总记录数
    /// </summary>
    public int TotalCount { get; set; }

    /// <summary>
    /// 当前页码
    /// </summary>
    public int PageIndex { get; set; }

    /// <summary>
    /// 页大小
    /// </summary>
    public int PageSize { get; set; }

    /// <summary>
    /// 总页数
    /// </summary>
    public int TotalPages { get; set; }
}