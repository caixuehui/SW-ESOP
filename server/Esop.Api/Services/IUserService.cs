using Esop.Api.Models.Dtos;

namespace Esop.Api.Services;

/// <summary>
/// 用户管理服务接口
/// </summary>
public interface IUserService
{
    /// <summary>
    /// 创建用户
    /// </summary>
    /// <param name="dto">用户创建信息</param>
    /// <returns>创建的用户信息</returns>
    Task<UserDto> CreateUserAsync(CreateUserDto dto);

    /// <summary>
    /// 更新用户
    /// </summary>
    /// <param name="dto">用户更新信息</param>
    /// <returns>更新后的用户信息</returns>
    Task<UserDto> UpdateUserAsync(UpdateUserDto dto);

    /// <summary>
    /// 删除用户
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns>是否删除成功</returns>
    Task<bool> DeleteUserAsync(Guid userId);

    /// <summary>
    /// 根据ID获取用户
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns>用户信息</returns>
    Task<UserDto?> GetUserByIdAsync(Guid userId);

    /// <summary>
    /// 根据用户名获取用户
    /// </summary>
    /// <param name="userName">用户名</param>
    /// <returns>用户信息</returns>
    Task<UserDto?> GetUserByUserNameAsync(string userName);

    /// <summary>
    /// 查询用户列表
    /// </summary>
    /// <param name="query">查询条件</param>
    /// <returns>分页用户列表</returns>
    Task<PagedResponseDto<UserDto>> GetUsersAsync(UserQueryDto query);

    /// <summary>
    /// 重置用户密码
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="newPassword">新密码</param>
    /// <returns>是否重置成功</returns>
    Task<bool> ResetPasswordAsync(Guid userId, string newPassword);

    /// <summary>
    /// 修改用户密码
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="oldPassword">旧密码</param>
    /// <param name="newPassword">新密码</param>
    /// <returns>是否修改成功</returns>
    Task<bool> ChangePasswordAsync(Guid userId, string oldPassword, string newPassword);

    /// <summary>
    /// 启用/禁用用户
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="isEnabled">是否启用</param>
    /// <returns>是否操作成功</returns>
    Task<bool> SetUserStatusAsync(Guid userId, bool isEnabled);

    /// <summary>
    /// 分配用户角色
    /// </summary>
    /// <param name="dto">用户角色分配信息</param>
    /// <returns>是否分配成功</returns>
    Task<bool> AssignUserRolesAsync(UserRoleAssignmentDto dto);

    /// <summary>
    /// 获取用户权限信息
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns>用户权限信息</returns>
    Task<UserPermissionDto> GetUserPermissionsAsync(Guid userId);

    /// <summary>
    /// 验证用户登录
    /// </summary>
    /// <param name="userName">用户名</param>
    /// <param name="password">密码</param>
    /// <returns>用户信息，验证失败返回null</returns>
    Task<UserDto?> ValidateUserAsync(string userName, string password);
}