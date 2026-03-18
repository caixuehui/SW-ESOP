using Esop.Api.Models.Dtos;

namespace Esop.Api.Services;

/// <summary>
/// 部门管理服务接口
/// </summary>
public interface IDepartmentService
{
    /// <summary>
    /// 创建部门
    /// </summary>
    /// <param name="dto">部门创建信息</param>
    /// <returns>创建的部门信息</returns>
    Task<DepartmentDto> CreateDepartmentAsync(CreateDepartmentDto dto);

    /// <summary>
    /// 更新部门
    /// </summary>
    /// <param name="dto">部门更新信息</param>
    /// <returns>更新后的部门信息</returns>
    Task<DepartmentDto> UpdateDepartmentAsync(UpdateDepartmentDto dto);

    /// <summary>
    /// 删除部门
    /// </summary>
    /// <param name="departmentId">部门ID</param>
    /// <returns>是否删除成功</returns>
    Task<bool> DeleteDepartmentAsync(Guid departmentId);

    /// <summary>
    /// 根据ID获取部门
    /// </summary>
    /// <param name="departmentId">部门ID</param>
    /// <returns>部门信息</returns>
    Task<DepartmentDto?> GetDepartmentByIdAsync(Guid departmentId);

    /// <summary>
    /// 根据部门编码获取部门
    /// </summary>
    /// <param name="departmentCode">部门编码</param>
    /// <returns>部门信息</returns>
    Task<DepartmentDto?> GetDepartmentByCodeAsync(string departmentCode);

    /// <summary>
    /// 查询部门列表
    /// </summary>
    /// <param name="query">查询条件</param>
    /// <returns>分页部门列表</returns>
    Task<PagedResponseDto<DepartmentDto>> GetDepartmentsAsync(DepartmentQueryDto query);

    /// <summary>
    /// 获取所有部门
    /// </summary>
    /// <returns>部门列表</returns>
    Task<List<DepartmentDto>> GetAllDepartmentsAsync();

    /// <summary>
    /// 获取部门树形结构
    /// </summary>
    /// <returns>部门树形结构</returns>
    Task<List<DepartmentDto>> GetDepartmentTreeAsync();

    /// <summary>
    /// 根据父部门ID获取子部门列表
    /// </summary>
    /// <param name="parentId">父部门ID</param>
    /// <returns>子部门列表</returns>
    Task<List<DepartmentDto>> GetChildDepartmentsAsync(Guid? parentId);

    /// <summary>
    /// 获取部门用户列表
    /// </summary>
    /// <param name="departmentId">部门ID</param>
    /// <returns>用户列表</returns>
    Task<List<UserDto>> GetDepartmentUsersAsync(Guid departmentId);

    /// <summary>
    /// 移动部门
    /// </summary>
    /// <param name="departmentId">部门ID</param>
    /// <param name="newParentId">新的父部门ID</param>
    /// <returns>是否移动成功</returns>
    Task<bool> MoveDepartmentAsync(Guid departmentId, Guid? newParentId);

    /// <summary>
    /// 启用/禁用部门
    /// </summary>
    /// <param name="departmentId">部门ID</param>
    /// <param name="isEnabled">是否启用</param>
    /// <returns>是否操作成功</returns>
    Task<bool> SetDepartmentStatusAsync(Guid departmentId, bool isEnabled);

    /// <summary>
    /// 获取部门路径
    /// </summary>
    /// <param name="departmentId">部门ID</param>
    /// <returns>部门路径列表</returns>
    Task<List<DepartmentDto>> GetDepartmentPathAsync(Guid departmentId);

    /// <summary>
    /// 获取用户所属部门
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns>部门信息</returns>
    Task<DepartmentDto?> GetUserDepartmentAsync(Guid userId);
}