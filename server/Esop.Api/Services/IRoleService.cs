using Esop.Api.Models.Dtos;

namespace Esop.Api.Services;

/// <summary>
/// 角色管理服务接口
/// </summary>
public interface IRoleService
{
    /// <summary>
    /// 创建角色
    /// </summary>
    /// <param name="dto">角色创建信息</param>
    /// <returns>创建的角色信息</returns>
    Task<RoleDto> CreateRoleAsync(CreateRoleDto dto);

    /// <summary>
    /// 更新角色
    /// </summary>
    /// <param name="dto">角色更新信息</param>
    /// <returns>更新后的角色信息</returns>
    Task<RoleDto> UpdateRoleAsync(UpdateRoleDto dto);

    /// <summary>
    /// 删除角色
    /// </summary>
    /// <param name="roleId">角色ID</param>
    /// <returns>是否删除成功</returns>
    Task<bool> DeleteRoleAsync(Guid roleId);

    /// <summary>
    /// 根据ID获取角色
    /// </summary>
    /// <param name="roleId">角色ID</param>
    /// <returns>角色信息</returns>
    Task<RoleDto?> GetRoleByIdAsync(Guid roleId);

    /// <summary>
    /// 根据角色编码获取角色
    /// </summary>
    /// <param name="roleCode">角色编码</param>
    /// <returns>角色信息</returns>
    Task<RoleDto?> GetRoleByCodeAsync(string roleCode);

    /// <summary>
    /// 查询角色列表
    /// </summary>
    /// <param name="query">查询条件</param>
    /// <returns>分页角色列表</returns>
    Task<PagedResponseDto<RoleDto>> GetRolesAsync(RoleQueryDto query);

    /// <summary>
    /// 获取所有角色
    /// </summary>
    /// <returns>角色列表</returns>
    Task<List<RoleDto>> GetAllRolesAsync();

    /// <summary>
    /// 分配角色权限
    /// </summary>
    /// <param name="dto">角色权限分配信息</param>
    /// <returns>是否分配成功</returns>
    Task<bool> AssignRolePermissionsAsync(RolePermissionAssignmentDto dto);

    /// <summary>
    /// 分配角色菜单
    /// </summary>
    /// <param name="dto">角色菜单分配信息</param>
    /// <returns>是否分配成功</returns>
    Task<bool> AssignRoleMenusAsync(RoleMenuAssignmentDto dto);

    /// <summary>
    /// 获取角色权限列表
    /// </summary>
    /// <param name="roleId">角色ID</param>
    /// <returns>权限列表</returns>
    Task<List<PermissionDto>> GetRolePermissionsAsync(Guid roleId);

    /// <summary>
    /// 获取角色菜单列表
    /// </summary>
    /// <param name="roleId">角色ID</param>
    /// <returns>菜单列表</returns>
    Task<List<MenuDto>> GetRoleMenusAsync(Guid roleId);

    /// <summary>
    /// 获取角色用户列表
    /// </summary>
    /// <param name="roleId">角色ID</param>
    /// <returns>用户列表</returns>
    Task<List<UserDto>> GetRoleUsersAsync(Guid roleId);

    /// <summary>
    /// 启用/禁用角色
    /// </summary>
    /// <param name="roleId">角色ID</param>
    /// <param name="isEnabled">是否启用</param>
    /// <returns>是否操作成功</returns>
    Task<bool> SetRoleStatusAsync(Guid roleId, bool isEnabled);
}