using Esop.Api.Models.Dtos;
using Esop.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Esop.Api.Controllers;

/// <summary>
/// 认证控制器
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// 用户登录
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto dto)
    {
        try
        {
            var result = await _authService.LoginAsync(dto);
            if (result == null)
                return Unauthorized(new { success = false, message = "用户名或密码错误" });

            return Ok(new { success = true, data = result, message = "登录成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 用户登出
    /// </summary>
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        try
        {
            var userId = User.FindFirst("userId")?.Value;
            if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var userIdGuid))
                return Unauthorized(new { success = false, message = "无效的用户信息" });

            await _authService.LogoutAsync(userIdGuid);
            return Ok(new { success = true, message = "登出成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 刷新令牌
    /// </summary>
    [HttpPost("refresh-token")]
    [AllowAnonymous]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequestDto dto)
    {
        try
        {
            var result = await _authService.RefreshTokenAsync(dto.RefreshToken);
            if (result == null)
                return Unauthorized(new { success = false, message = "刷新令牌无效" });

            return Ok(new { success = true, data = result, message = "令牌刷新成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取当前用户信息
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> GetCurrentUser()
    {
        try
        {
            var userId = User.FindFirst("userId")?.Value;
            if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var userIdGuid))
                return Unauthorized(new { success = false, message = "无效的用户信息" });

            var result = await _authService.GetCurrentUserAsync(userIdGuid);
            if (result == null)
                return NotFound(new { success = false, message = "用户不存在" });

            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取当前用户权限列表
    /// </summary>
    [HttpGet("me/permissions")]
    [Authorize]
    public async Task<IActionResult> GetCurrentUserPermissions()
    {
        try
        {
            var userId = User.FindFirst("userId")?.Value;
            if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var userIdGuid))
                return Unauthorized(new { success = false, message = "无效的用户信息" });

            var result = await _authService.GetUserPermissionsAsync(userIdGuid);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取当前用户菜单列表
    /// </summary>
    [HttpGet("me/menus")]
    [Authorize]
    public async Task<IActionResult> GetCurrentUserMenus()
    {
        try
        {
            var userId = User.FindFirst("userId")?.Value;
            if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var userIdGuid))
                return Unauthorized(new { success = false, message = "无效的用户信息" });

            var result = await _authService.GetUserMenusAsync(userIdGuid);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 验证用户权限
    /// </summary>
    [HttpGet("validate-permission")]
    [Authorize]
    public async Task<IActionResult> ValidatePermission([FromQuery] string permissionCode)
    {
        try
        {
            var userId = User.FindFirst("userId")?.Value;
            if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var userIdGuid))
                return Unauthorized(new { success = false, message = "无效的用户信息" });

            var result = await _authService.ValidatePermissionAsync(userIdGuid, permissionCode);
            return Ok(new { success = true, data = new { hasPermission = result } });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 强制下线用户
    /// </summary>
    [HttpPost("force-logout")]
    [Authorize(Roles = "超级管理员,管理员")]
    public async Task<IActionResult> ForceLogout([FromBody] ForceLogoutRequestDto dto)
    {
        try
        {
            var result = await _authService.ForceLogoutAsync(dto.UserId);
            if (result)
                return Ok(new { success = true, message = "用户已强制下线" });
            else
                return NotFound(new { success = false, message = "用户不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 验证密码强度
    /// </summary>
    [HttpPost("validate-password")]
    [AllowAnonymous]
    public IActionResult ValidatePassword([FromBody] ValidatePasswordRequestDto dto)
    {
        try
        {
            var result = _authService.ValidatePasswordStrength(dto.Password);
            return Ok(new { success = true, data = new { isValid = result } });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }
}