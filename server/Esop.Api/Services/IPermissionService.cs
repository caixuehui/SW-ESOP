using Esop.Api.Models.Dtos;

namespace Esop.Api.Services;

/// <summary>
/// 权限管理服务接口
/// </summary>
public interface IPermissionService
{
    /// <summary>
    /// 创建权限
    /// </summary>
    /// <param name="dto">权限创建信息</param>
    /// <returns>创建的权限信息</returns>
    Task<PermissionDto> CreatePermissionAsync(CreatePermissionDto dto);

    /// <summary>
    /// 更新权限
    /// </summary>
    /// <param name="id">权限ID</param>
    /// <param name="dto">权限更新信息</param>
    /// <returns>更新后的权限信息</returns>
    Task<PermissionDto> UpdatePermissionAsync(int id, UpdatePermissionDto dto);

    /// <summary>
    /// 删除权限
    /// </summary>
    /// <param name="permissionId">权限ID</param>
    /// <returns>是否删除成功</returns>
    Task<bool> DeletePermissionAsync(Guid permissionId);

    /// <summary>
    /// 根据ID获取权限
    /// </summary>
    /// <param name="permissionId">权限ID</param>
    /// <returns>权限信息</returns>
    Task<PermissionDto?> GetPermissionByIdAsync(Guid permissionId);

    /// <summary>
    /// 根据权限编码获取权限
    /// </summary>
    /// <param name="permissionCode">权限编码</param>
    /// <returns>权限信息</returns>
    Task<PermissionDto?> GetPermissionByCodeAsync(string permissionCode);

    /// <summary>
    /// 查询权限列表
    /// </summary>
    /// <param name="query">查询条件</param>
    /// <returns>分页权限列表</returns>
    Task<PagedResponseDto<PermissionDto>> GetPermissionsAsync(PermissionQueryDto query);

    /// <summary>
    /// 获取所有权限
    /// </summary>
    /// <returns>权限列表</returns>
    Task<List<PermissionDto>> GetAllPermissionsAsync();

    /// <summary>
    /// 根据权限类型获取权限列表
    /// </summary>
    /// <param name="permissionType">权限类型</param>
    /// <returns>权限列表</returns>
    Task<List<PermissionDto>> GetPermissionsByTypeAsync(string permissionType);

    /// <summary>
    /// 获取菜单关联的权限
    /// </summary>
    /// <param name="menuId">菜单ID</param>
    /// <returns>权限列表</returns>
    Task<List<PermissionDto>> GetPermissionsByMenuAsync(Guid menuId);

    /// <summary>
    /// 获取角色关联的权限
    /// </summary>
    /// <param name="roleId">角色ID</param>
    /// <returns>权限列表</returns>
    Task<List<PermissionDto>> GetPermissionsByRoleAsync(Guid roleId);

    /// <summary>
    /// 获取用户关联的权限
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns>权限列表</returns>
    Task<List<PermissionDto>> GetPermissionsByUserAsync(Guid userId);

    /// <summary>
    /// 验证用户是否拥有指定权限
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="permissionCode">权限编码</param>
    /// <returns>是否拥有权限</returns>
    Task<bool> CheckUserPermissionAsync(Guid userId, string permissionCode);

    /// <summary>
    /// 验证用户是否拥有指定权限列表中的任一权限
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="permissionCodes">权限编码列表</param>
    /// <returns>是否拥有任一权限</returns>
    Task<bool> CheckUserAnyPermissionAsync(Guid userId, List<string> permissionCodes);

    /// <summary>
    /// 验证用户是否拥有指定权限列表中的所有权限
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="permissionCodes">权限编码列表</param>
    /// <returns>是否拥有所有权限</returns>
    Task<bool> CheckUserAllPermissionsAsync(Guid userId, List<string> permissionCodes);

    /// <summary>
    /// 验证用户权限
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="permissionCode">权限编码</param>
    /// <returns>是否拥有权限</returns>
    Task<bool> ValidateUserPermissionAsync(Guid userId, string permissionCode);

    /// <summary>
    /// 设置权限状态
    /// </summary>
    /// <param name="permissionId">权限ID</param>
    /// <param name="isEnabled">是否启用</param>
    /// <returns>是否设置成功</returns>
    Task<bool> SetPermissionStatusAsync(Guid permissionId, bool isEnabled);
}