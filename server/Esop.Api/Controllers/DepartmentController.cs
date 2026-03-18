using Esop.Api.Models.Dtos;
using Esop.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Esop.Api.Controllers;

/// <summary>
/// 部门管理控制器
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DepartmentController : ControllerBase
{
    private readonly IDepartmentService _departmentService;

    public DepartmentController(IDepartmentService departmentService)
    {
        _departmentService = departmentService;
    }

    /// <summary>
    /// 创建部门
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateDepartment([FromBody] CreateDepartmentDto dto)
    {
        try
        {
            var result = await _departmentService.CreateDepartmentAsync(dto);
            return Ok(new { success = true, data = result, message = "部门创建成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 更新部门
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateDepartment(Guid id, [FromBody] UpdateDepartmentDto dto)
    {
        try
        {
            dto.Id = id;
            var result = await _departmentService.UpdateDepartmentAsync(dto);
            return Ok(new { success = true, data = result, message = "部门更新成功" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 删除部门
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteDepartment(Guid id)
    {
        try
        {
            var result = await _departmentService.DeleteDepartmentAsync(id);
            if (result)
                return Ok(new { success = true, message = "部门删除成功" });
            else
                return NotFound(new { success = false, message = "部门不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取部门详情
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetDepartment(Guid id)
    {
        try
        {
            var result = await _departmentService.GetDepartmentByIdAsync(id);
            if (result == null)
                return NotFound(new { success = false, message = "部门不存在" });

            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取部门列表
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetDepartments([FromQuery] DepartmentQueryDto query)
    {
        try
        {
            var result = await _departmentService.GetDepartmentsAsync(query);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取部门树形结构
    /// </summary>
    [HttpGet("tree")]
    public async Task<IActionResult> GetDepartmentTree()
    {
        try
        {
            var result = await _departmentService.GetDepartmentTreeAsync();
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取部门用户列表
    /// </summary>
    [HttpGet("{id}/users")]
    public async Task<IActionResult> GetDepartmentUsers(Guid id)
    {
        try
        {
            var result = await _departmentService.GetDepartmentUsersAsync(id);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 移动部门
    /// </summary>
    [HttpPatch("{id}/move")]
    public async Task<IActionResult> MoveDepartment(Guid id, [FromBody] MoveDepartmentDto dto)
    {
        try
        {
            var result = await _departmentService.MoveDepartmentAsync(id, dto.NewParentId);
            if (result)
                return Ok(new { success = true, message = "部门移动成功" });
            else
                return NotFound(new { success = false, message = "部门不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 设置部门状态
    /// </summary>
    [HttpPatch("{id}/status")]
    public async Task<IActionResult> SetDepartmentStatus(Guid id, [FromBody] SetDepartmentStatusDto dto)
    {
        try
        {
            var result = await _departmentService.SetDepartmentStatusAsync(id, dto.IsEnabled);
            if (result)
                return Ok(new { success = true, message = "部门状态更新成功" });
            else
                return NotFound(new { success = false, message = "部门不存在" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取部门路径
    /// </summary>
    [HttpGet("{id}/path")]
    public async Task<IActionResult> GetDepartmentPath(Guid id)
    {
        try
        {
            var result = await _departmentService.GetDepartmentPathAsync(id);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// 获取用户所属部门
    /// </summary>
    [HttpGet("user/{userId}")]
    public async Task<IActionResult> GetUserDepartments(Guid userId)
    {
        try
        {
            var result = await _departmentService.GetUserDepartmentAsync(userId);
            return Ok(new { success = true, data = result });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }
}