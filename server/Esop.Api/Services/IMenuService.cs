using Esop.Api.Models.Dtos;

namespace Esop.Api.Services;

/// <summary>
/// 菜单管理服务接口
/// </summary>
public interface IMenuService
{
    /// <summary>
    /// 创建菜单
    /// </summary>
    /// <param name="dto">菜单创建信息</param>
    /// <returns>创建的菜单信息</returns>
    Task<MenuDto> CreateMenuAsync(CreateMenuDto dto);

    /// <summary>
    /// 更新菜单
    /// </summary>
    /// <param name="id">菜单ID</param>
    /// <param name="dto">菜单更新信息</param>
    /// <returns>更新后的菜单信息</returns>
    Task<MenuDto> UpdateMenuAsync(int id, UpdateMenuDto dto);

    /// <summary>
    /// 删除菜单
    /// </summary>
    /// <param name="menuId">菜单ID</param>
    /// <returns>是否删除成功</returns>
    Task<bool> DeleteMenuAsync(Guid menuId);

    /// <summary>
    /// 根据ID获取菜单
    /// </summary>
    /// <param name="menuId">菜单ID</param>
    /// <returns>菜单信息</returns>
    Task<MenuDto?> GetMenuByIdAsync(Guid menuId);

    /// <summary>
    /// 根据菜单编码获取菜单
    /// </summary>
    /// <param name="menuCode">菜单编码</param>
    /// <returns>菜单信息</returns>
    Task<MenuDto?> GetMenuByCodeAsync(string menuCode);

    /// <summary>
    /// 查询菜单列表
    /// </summary>
    /// <param name="query">查询条件</param>
    /// <returns>分页菜单列表</returns>
    Task<PagedResponseDto<MenuDto>> GetMenusAsync(MenuQueryDto query);

    /// <summary>
    /// 获取所有菜单
    /// </summary>
    /// <returns>菜单列表</returns>
    Task<List<MenuDto>> GetAllMenusAsync();

    /// <summary>
    /// 获取用户菜单树
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns>菜单树形结构</returns>
    Task<List<MenuDto>> GetUserMenusAsync(Guid userId);

    /// <summary>
    /// 获取角色菜单树
    /// </summary>
    /// <param name="roleId">角色ID</param>
    /// <returns>菜单树形结构</returns>
    Task<List<MenuDto>> GetRoleMenusAsync(Guid roleId);

    /// <summary>
    /// 获取菜单树形结构
    /// </summary>
    /// <returns>菜单树形结构</returns>
    Task<List<MenuDto>> GetMenuTreeAsync();

    /// <summary>
    /// 根据父菜单ID获取子菜单列表
    /// </summary>
    /// <param name="parentId">父菜单ID</param>
    /// <returns>子菜单列表</returns>
    Task<List<MenuDto>> GetChildMenusAsync(Guid? parentId);

    /// <summary>
    /// 启用/禁用菜单
    /// </summary>
    /// <param name="menuId">菜单ID</param>
    /// <param name="isEnabled">是否启用</param>
    /// <returns>是否操作成功</returns>
    Task<bool> SetMenuStatusAsync(Guid menuId, bool isEnabled);

    /// <summary>
    /// 验证用户是否拥有菜单访问权限
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="menuCode">菜单编码</param>
    /// <returns>是否拥有访问权限</returns>
    Task<bool> CheckUserMenuAccessAsync(Guid userId, string menuCode);

    /// <summary>
    /// 获取菜单路径
    /// </summary>
    /// <param name="menuId">菜单ID</param>
    /// <returns>菜单路径列表</returns>
    Task<List<MenuDto>> GetMenuPathAsync(Guid menuId);

    /// <summary>
    /// 获取用户菜单树
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns>菜单树列表</returns>
    Task<List<MenuDto>> GetUserMenuTreeAsync(Guid userId);

    /// <summary>
    /// 获取角色菜单树
    /// </summary>
    /// <param name="roleId">角色ID</param>
    /// <returns>菜单树列表</returns>
    Task<List<MenuDto>> GetRoleMenuTreeAsync(Guid roleId);

    /// <summary>
    /// 验证菜单访问权限
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="routePath">路由路径</param>
    /// <returns>是否有访问权限</returns>
    Task<bool> ValidateMenuAccessAsync(Guid userId, string routePath);
}