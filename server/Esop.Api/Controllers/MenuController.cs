using Esop.Api.Models.Dtos;
using Esop.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Esop.Api.Controllers;

/// <summary>
/// 菜单管理控制器
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class MenuController : ControllerBase
{
    private readonly IMenuService _menuService;

    public MenuController(IMenuService menuService)
    {
        _menuService = menuService;
    }

    /// <summary>
    /// 创建菜单
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateMenu([FromBody] CreateMenuDto dto)
    {
        try
        {
            var result = await _menuService.CreateMenuAsync(dto);
            return Ok(new { success = true, data = result, message = "菜单创建成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 更新菜单
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateMenu(int id, [FromBody] UpdateMenuDto dto)
    {
        try
        {
            var result = await _menuService.UpdateMenuAsync(id, dto);
            return Ok(new { success = true, data = result, message = "菜单更新成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 删除菜单
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteMenu(Guid id)
    {
        try
        {
            var result = await _menuService.DeleteMenuAsync(id);
            if (result)
                return Ok(new { success = true, message = "菜单删除成功" });
            else
                return NotFound(new { success = false, message = "菜单不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取菜单详情
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetMenu(Guid id)
    {
        try
        {
            var result = await _menuService.GetMenuByIdAsync(id);
            if (result == null)
                return NotFound(new { success = false, message = "菜单不存在" });

            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取菜单列表
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetMenus([FromQuery] MenuQueryDto query)
    {
        try
        {
            var result = await _menuService.GetMenusAsync(query);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取用户菜单树
    /// </summary>
    [HttpGet("user/{userId}/tree")]
    public async Task<IActionResult> GetUserMenuTree(Guid userId)
    {
        try
        {
            var result = await _menuService.GetUserMenuTreeAsync(userId);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取角色菜单树
    /// </summary>
    [HttpGet("role/{roleId}/tree")]
    public async Task<IActionResult> GetRoleMenuTree(Guid roleId)
    {
        try
        {
            var result = await _menuService.GetRoleMenuTreeAsync(roleId);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 设置菜单状态
    /// </summary>
    [HttpPatch("{id}/status")]
    public async Task<IActionResult> SetMenuStatus(Guid id, [FromBody] SetMenuStatusDto dto)
    {
        try
        {
            var result = await _menuService.SetMenuStatusAsync(id, dto.IsEnabled);
            if (result)
                return Ok(new { success = true, message = "菜单状态更新成功" });
            else
                return NotFound(new { success = false, message = "菜单不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 验证菜单访问权限
    /// </summary>
    [HttpGet("validate-access")]
    public async Task<IActionResult> ValidateMenuAccess([FromQuery] Guid userId, [FromQuery] string routePath)
    {
        try
        {
            var result = await _menuService.ValidateMenuAccessAsync(userId, routePath);
            return Ok(new { success = true, data = new { hasAccess = result } });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取菜单路径
    /// </summary>
    [HttpGet("{id}/path")]
    public async Task<IActionResult> GetMenuPath(Guid id)
    {
        try
        {
            var result = await _menuService.GetMenuPathAsync(id);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }
}