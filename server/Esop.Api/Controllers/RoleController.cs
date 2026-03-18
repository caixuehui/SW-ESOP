using Esop.Api.Models.Dtos;
using Esop.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Esop.Api.Controllers;

/// <summary>
/// 角色管理控制器
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class RoleController : ControllerBase
{
    private readonly IRoleService _roleService;

    public RoleController(IRoleService roleService)
    {
        _roleService = roleService;
    }

    /// <summary>
    /// 创建角色
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateRole([FromBody] CreateRoleDto dto)
    {
        try
        {
            var result = await _roleService.CreateRoleAsync(dto);
            return Ok(new { success = true, data = result, message = "角色创建成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 更新角色
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateRole(Guid id, [FromBody] UpdateRoleDto dto)
    {
        try
        {
            dto.Id = id;
            var result = await _roleService.UpdateRoleAsync(dto);
            return Ok(new { success = true, data = result, message = "角色更新成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 删除角色
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteRole(Guid id)
    {
        try
        {
            var result = await _roleService.DeleteRoleAsync(id);
            if (result)
                return Ok(new { success = true, message = "角色删除成功" });
            else
                return NotFound(new { success = false, message = "角色不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取角色详情
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetRole(Guid id)
    {
        try
        {
            var result = await _roleService.GetRoleByIdAsync(id);
            if (result == null)
                return NotFound(new { success = false, message = "角色不存在" });

            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取角色列表
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetRoles([FromQuery] RoleQueryDto query)
    {
        try
        {
            var result = await _roleService.GetRolesAsync(query);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 分配角色权限
    /// </summary>
    [HttpPost("{id}/assign-permissions")]
    public async Task<IActionResult> AssignRolePermissions(Guid id, [FromBody] RolePermissionAssignmentDto dto)
    {
        try
        {
            var result = await _roleService.AssignRolePermissionsAsync(dto);
            if (result)
                return Ok(new { success = true, message = "权限分配成功" });
            else
                return NotFound(new { success = false, message = "角色不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 分配角色菜单
    /// </summary>
    [HttpPost("{id}/assign-menus")]
    public async Task<IActionResult> AssignRoleMenus(Guid id, [FromBody] RoleMenuAssignmentDto dto)
    {
        try
        {
            var result = await _roleService.AssignRoleMenusAsync(dto);
            if (result)
                return Ok(new { success = true, message = "菜单分配成功" });
            else
                return NotFound(new { success = false, message = "角色不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取角色权限
    /// </summary>
    [HttpGet("{id}/permissions")]
    public async Task<IActionResult> GetRolePermissions(Guid id)
    {
        try
        {
            var result = await _roleService.GetRolePermissionsAsync(id);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取角色菜单
    /// </summary>
    [HttpGet("{id}/menus")]
    public async Task<IActionResult> GetRoleMenus(Guid id)
    {
        try
        {
            var result = await _roleService.GetRoleMenusAsync(id);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取角色用户列表
    /// </summary>
    [HttpGet("{id}/users")]
    public async Task<IActionResult> GetRoleUsers(Guid id)
    {
        try
        {
            var result = await _roleService.GetRoleUsersAsync(id);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 设置角色状态
    /// </summary>
    [HttpPatch("{id}/status")]
    public async Task<IActionResult> SetRoleStatus(Guid id, [FromBody] SetRoleStatusDto dto)
    {
        try
        {
            var result = await _roleService.SetRoleStatusAsync(id, dto.IsEnabled);
            if (result)
                return Ok(new { success = true, message = "角色状态更新成功" });
            else
                return NotFound(new { success = false, message = "角色不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }
}