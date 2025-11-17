using Esop.Api.Models.Dtos;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Esop.Api.Controllers;

/// <summary>
/// EOPS 终端工单管理接口
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class WorkOrdersController : ControllerBase
{
    private readonly IWorkOrderService _service;

    public WorkOrdersController(IWorkOrderService service)
    {
        _service = service;
    }

    /// <summary>
    /// 获取当天指定设备编码的工单列表
    /// <param name="deviceCode">设备编码</param>
    /// <response code="200">当天工单列表</response>
    /// </summary>
    [HttpGet("today")]
    [ResponseCache(Duration = 5)]
    [ProducesResponseType(typeof(List<WorkOrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<WorkOrderDto>>> GetToday([FromQuery] string deviceCode)
    {
        if (string.IsNullOrWhiteSpace(deviceCode)) return BadRequest("deviceCode 不能为空");
        return await _service.GetTodayWorkOrdersAsync(deviceCode);
    }

    /// <summary>
    /// 分页获取当天工单列表，统一分页格式，接口路径为 /today/paged
    /// <param name="deviceCode">设备编码</param>
    /// <param name="pageIndex">页码，起始为 1，默认 1</param>
    /// <param name="pageSize">每页大小，范围 1~200，默认 20 </param>
    /// </summary>
    [HttpGet("today/paged")]
    [ResponseCache(Duration = 5)]
    [ProducesResponseType(typeof(PagedResult<WorkOrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<WorkOrderDto>>> GetTodayPaged([FromQuery] string deviceCode, [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 20)
    {
        if (string.IsNullOrWhiteSpace(deviceCode)) return BadRequest("deviceCode 不能为空");
        pageIndex = Math.Max(1, pageIndex); pageSize = Math.Clamp(pageSize, 1, 200);
        var all = await _service.GetTodayWorkOrdersAsync(deviceCode);
        var total = all.Count;
        var items = all.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToList();
        return Ok(PagedResult<WorkOrderDto>.From(total, pageIndex, pageSize, items));
    }
}
