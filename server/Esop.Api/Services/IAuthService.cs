using Esop.Api.Models.Dtos;

namespace Esop.Api.Services;

/// <summary>
/// 认证服务接口
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// 用户登录
    /// </summary>
    /// <param name="dto">登录请求信息</param>
    /// <returns>登录响应信息</returns>
    Task<LoginResponseDto> LoginAsync(LoginRequestDto dto);

    /// <summary>
    /// 用户登出
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns>是否登出成功</returns>
    Task<bool> LogoutAsync(Guid userId);

    /// <summary>
    /// 刷新令牌
    /// </summary>
    /// <param name="refreshToken">刷新令牌</param>
    /// <returns>新的登录响应信息</returns>
    Task<LoginResponseDto> RefreshTokenAsync(string refreshToken);

    /// <summary>
    /// 验证用户权限
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="permissionCode">权限代码</param>
    /// <returns>是否拥有权限</returns>
    Task<bool> ValidatePermissionAsync(Guid userId, string permissionCode);

    /// <summary>
    /// 验证访问令牌
    /// </summary>
    /// <param name="token">访问令牌</param>
    /// <returns>用户ID，验证失败返回null</returns>
    Task<Guid?> ValidateTokenAsync(string token);

    /// <summary>
    /// 获取当前用户信息
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns>用户信息</returns>
    Task<UserDto> GetCurrentUserAsync(Guid userId);

    /// <summary>
    /// 验证用户权限
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="permissionCode">权限编码</param>
    /// <returns>是否拥有权限</returns>
    Task<bool> CheckPermissionAsync(Guid userId, string permissionCode);

    /// <summary>
    /// 验证用户菜单访问权限
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="menuCode">菜单编码</param>
    /// <returns>是否拥有访问权限</returns>
    Task<bool> CheckMenuAccessAsync(Guid userId, string menuCode);

    /// <summary>
    /// 获取用户权限列表
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns>权限列表</returns>
    Task<List<string>> GetUserPermissionsAsync(Guid userId);

    /// <summary>
    /// 获取用户菜单列表
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns>菜单列表</returns>
    Task<List<MenuDto>> GetUserMenusAsync(Guid userId);

    /// <summary>
    /// 强制用户下线
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns>是否操作成功</returns>
    Task<bool> ForceLogoutAsync(Guid userId);

    /// <summary>
    /// 验证密码强度
    /// </summary>
    /// <param name="password">密码</param>
    /// <returns>是否满足强度要求</returns>
    bool ValidatePasswordStrength(string password);

    /// <summary>
    /// 生成密码哈希
    /// </summary>
    /// <param name="password">原始密码</param>
    /// <returns>密码哈希</returns>
    string GeneratePasswordHash(string password);

    /// <summary>
    /// 验证密码
    /// </summary>
    /// <param name="password">原始密码</param>
    /// <param name="passwordHash">密码哈希</param>
    /// <returns>是否验证成功</returns>
    bool VerifyPassword(string password, string passwordHash);
}