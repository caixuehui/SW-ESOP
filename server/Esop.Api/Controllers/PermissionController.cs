using Esop.Api.Models.Dtos;
using Esop.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Esop.Api.Controllers;

/// <summary>
/// 权限管理控制器
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PermissionController : ControllerBase
{
    private readonly IPermissionService _permissionService;

    public PermissionController(IPermissionService permissionService)
    {
        _permissionService = permissionService;
    }

    /// <summary>
    /// 创建权限
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreatePermission([FromBody] CreatePermissionDto dto)
    {
        try
        {
            var result = await _permissionService.CreatePermissionAsync(dto);
            return Ok(new { success = true, data = result, message = "权限创建成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 更新权限
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdatePermission(int id, [FromBody] UpdatePermissionDto dto)
    {
        try
        {
            var result = await _permissionService.UpdatePermissionAsync(id, dto);
            return Ok(new { success = true, data = result, message = "权限更新成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 删除权限
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeletePermission(Guid id)
    {
        try
        {
            var result = await _permissionService.DeletePermissionAsync(id);
            if (result)
                return Ok(new { success = true, message = "权限删除成功" });
            else
                return NotFound(new { success = false, message = "权限不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取权限详情
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetPermission(Guid id)
    {
        try
        {
            var result = await _permissionService.GetPermissionByIdAsync(id);
            if (result == null)
                return NotFound(new { success = false, message = "权限不存在" });

            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取权限列表
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetPermissions([FromQuery] PermissionQueryDto query)
    {
        try
        {
            var result = await _permissionService.GetPermissionsAsync(query);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 根据类型获取权限
    /// </summary>
    [HttpGet("type/{permissionType}")]
    public async Task<IActionResult> GetPermissionsByType(string permissionType)
    {
        try
        {
            var result = await _permissionService.GetPermissionsByTypeAsync(permissionType);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 根据菜单获取权限
    /// </summary>
    [HttpGet("menu/{menuId}")]
    public async Task<IActionResult> GetPermissionsByMenu(Guid menuId)
    {
        try
        {
            var result = await _permissionService.GetPermissionsByMenuAsync(menuId);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 根据角色获取权限
    /// </summary>
    [HttpGet("role/{roleId}")]
    public async Task<IActionResult> GetPermissionsByRole(Guid roleId)
    {
        try
        {
            var result = await _permissionService.GetPermissionsByRoleAsync(roleId);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 根据用户获取权限
    /// </summary>
    [HttpGet("user/{userId}")]
    public async Task<IActionResult> GetPermissionsByUser(Guid userId)
    {
        try
        {
            var result = await _permissionService.GetPermissionsByUserAsync(userId);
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
    [HttpGet("validate")]
    public async Task<IActionResult> ValidateUserPermission([FromQuery] Guid userId, [FromQuery] string permissionCode)
    {
        try
        {
            var result = await _permissionService.ValidateUserPermissionAsync(userId, permissionCode);
            return Ok(new { success = true, data = new { hasPermission = result } });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 设置权限状态
    /// </summary>
    [HttpPatch("{id}/status")]
    public async Task<IActionResult> SetPermissionStatus(Guid id, [FromBody] SetPermissionStatusDto dto)
    {
        try
        {
            var result = await _permissionService.SetPermissionStatusAsync(id, dto.IsEnabled);
            if (result)
                return Ok(new { success = true, message = "权限状态更新成功" });
            else
                return NotFound(new { success = false, message = "权限不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }
}