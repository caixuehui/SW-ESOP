using Esop.Api.Models.Dtos;
using Esop.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Esop.Api.Controllers;

/// <summary>
/// 用户管理控制器
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UserController : ControllerBase
{
    private readonly IUserService _userService;

    public UserController(IUserService userService)
    {
        _userService = userService;
    }

    /// <summary>
    /// 创建用户
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserDto dto)
    {
        try
        {
            var result = await _userService.CreateUserAsync(dto);
            return Ok(new { success = true, data = result, message = "用户创建成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 更新用户
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateUser(Guid id, [FromBody] UpdateUserDto dto)
    {
        try
        {
            dto.Id = id;
            var result = await _userService.UpdateUserAsync(dto);
            return Ok(new { success = true, data = result, message = "用户更新成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 删除用户
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteUser(Guid id)
    {
        try
        {
            var result = await _userService.DeleteUserAsync(id);
            if (result)
                return Ok(new { success = true, message = "用户删除成功" });
            else
                return NotFound(new { success = false, message = "用户不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取用户详情
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetUser(Guid id)
    {
        try
        {
            var result = await _userService.GetUserByIdAsync(id);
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
    /// 获取用户列表
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetUsers([FromQuery] UserQueryDto query)
    {
        try
        {
            var result = await _userService.GetUsersAsync(query);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 重置用户密码
    /// </summary>
    [HttpPost("{id}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid id)
    {
        try
        {
            var result = await _userService.ResetPasswordAsync(id, "123456");
            if (result)
                return Ok(new { success = true, message = "密码重置成功" });
            else
                return NotFound(new { success = false, message = "用户不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 修改用户密码
    /// </summary>
    [HttpPost("{id}/change-password")]
    public async Task<IActionResult> ChangePassword(Guid id, [FromBody] ChangePasswordDto dto)
    {
        try
        {
            var result = await _userService.ChangePasswordAsync(id, "", dto.NewPassword);
            if (result)
                return Ok(new { success = true, message = "密码修改成功" });
            else
                return BadRequest(new { success = false, message = "原密码错误或用户不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 设置用户状态
    /// </summary>
    [HttpPatch("{id}/status")]
    public async Task<IActionResult> SetUserStatus(Guid id, [FromBody] SetUserStatusDto dto)
    {
        try
        {
            var result = await _userService.SetUserStatusAsync(id, dto.IsEnabled);
            if (result)
                return Ok(new { success = true, message = "用户状态更新成功" });
            else
                return NotFound(new { success = false, message = "用户不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 分配用户角色
    /// </summary>
    [HttpPost("{id}/assign-roles")]
    public async Task<IActionResult> AssignUserRoles(Guid id, [FromBody] UserRoleAssignmentDto dto)
    {
        try
        {
            var result = await _userService.AssignUserRolesAsync(dto);
            if (result)
                return Ok(new { success = true, message = "角色分配成功" });
            else
                return NotFound(new { success = false, message = "用户不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取用户权限
    /// </summary>
    [HttpGet("{id}/permissions")]
    public async Task<IActionResult> GetUserPermissions(Guid id)
    {
        try
        {
            var result = await _userService.GetUserPermissionsAsync(id);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 验证用户登录
    /// </summary>
    [HttpPost("validate-login")]
    [AllowAnonymous]
    public async Task<IActionResult> ValidateUserLogin([FromBody] LoginRequestDto dto)
    {
        try
        {
            var result = await _userService.ValidateUserAsync(dto.UserName, dto.Password);
            if (result != null)
                return Ok(new { success = true, message = "登录验证成功" });
            else
                return Unauthorized(new { success = false, message = "用户名或密码错误" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }
}