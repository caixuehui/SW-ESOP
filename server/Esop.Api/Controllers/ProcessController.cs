using Esop.Api.Models.Dtos;
using Esop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Esop.Api.Infrastructure.Resilience;

namespace Esop.Api.Controllers;

/// <summary>
/// 工序类型
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ProcessController : ControllerBase
{
    private readonly IProcessService _service;

    public ProcessController(IProcessService service)
    {
        _service = service;
    }

    /// <summary>
    /// 获取工序类型列表，包括SJ/HJ/DPH等
    /// </summary>
    [Resilience] // 仅限于说明：熔断和重试
    [HttpGet("types")]
    [ResponseCache(Duration = 30)]
    [ProducesResponseType(typeof(List<ProcessTypeDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ProcessTypeDto>>> GetTypes()
        => await _service.GetProcessTypesAsync();

    /// <summary>
    /// 根据工序类型获取设备列表，包括未注册的设备
    /// <param name="processType">工序类型，如SJ/HJ/DPH等</param>
    /// <response code="200">设备列表</response>
    /// <response code="400">如果 processType 为空</response>
    /// </summary>
    [Resilience] // 仅限于说明：熔断和重试
    [HttpGet("equipments")]
    [ProducesResponseType(typeof(List<ProcessEquipmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<List<ProcessEquipmentDto>>> GetEquipments([FromQuery] string processType)
    {
        if (string.IsNullOrWhiteSpace(processType)) return BadRequest("processType 不能为空");
        return await _service.GetEquipmentsAsync(processType);
    }
}
