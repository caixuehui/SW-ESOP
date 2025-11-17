using Esop.Api.Models.Dtos;
using Esop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using HttpSameSiteMode = Microsoft.AspNetCore.Http.SameSiteMode;
using SqlSugar;

namespace Esop.Api.Controllers;

/// <summary>
/// ESOP 设备管理控制器。
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class DevicesController : ControllerBase
{
    private readonly IDeviceService _service;
    private readonly SqlSugarClient _db;

    public DevicesController(IDeviceService service, SqlSugarClient db)
    {
        _service = service;
        _db = db;
    }

    // 设备注册接口，客户端环境接口已移除，IP 由前端传入，标准接口为 /api/devices/{deviceCode}

    /// <summary>
    /// 根据 IP+MAC+工序(+生产设备) 获取最可能的设备建议，避免重复注册
    /// </summary>
    /// <param name="ip">设备 IP</param>
    /// <param name="mac">设备 MAC 地址，可选</param>
    /// <param name="processType">工序类型，SJ/HJ/DPH 等</param>
    /// <param name="equipmentId">工序设备 Id，可选</param>
    /// <response code="200">返回最可能的设备建议信息</response>
    [HttpGet("register-info")]
    [ProducesResponseType(typeof(DeviceSuggestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DeviceSuggestDto>> GetRegisterSuggestion([FromQuery] string ip, [FromQuery] string? mac, [FromQuery] string processType, [FromQuery] string? equipmentId)
    {
        if (string.IsNullOrWhiteSpace(ip) || string.IsNullOrWhiteSpace(processType)) return BadRequest("ip, processType ����");
        return await _service.GetRegisterSuggestionAsync(ip, mac, processType, equipmentId);
    }

    /// <summary>
    /// 注册设备接口，客户端环境接口已移除，IP 由前端传入，标准接口为 /api/devices/{deviceCode}
    /// </summary>
    [HttpPost("register")]
    [ProducesResponseType(typeof(DeviceInfoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DeviceInfoDto>> Register([FromBody] DeviceRegisterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Ip) || string.IsNullOrWhiteSpace(request.ProcessType) || string.IsNullOrWhiteSpace(request.EquipmentId))
            return BadRequest("设备 IP/工序类型/工序设备 Id 不能为空");

        // 检查工序设备是否存在
        if (!Guid.TryParse(request.EquipmentId, out var equipId))
            return BadRequest("工序设备 Id 格式错误，必须是 GUID 格式");

        var equip = await _db.Queryable<Esop.Api.Models.Entities.ProcessEquipmentEntity>()
            .Where(e => e.Id == equipId && !e.IsDeleted && e.IsEnabled)
            .FirstAsync();
        if (equip == null)
            return BadRequest("工序设备不存在或已被删除");
        var info = await _service.RegisterAsync(request);
        return Created($"api/devices/{info.DeviceCode}", info);
    }

    /// <summary>
    /// 登录设备接口，根据 IP+MAC+工序(+生产设备) 查找已注册的设备
    /// </summary>
    [HttpPost("login")]
    [ProducesResponseType(typeof(DeviceInfoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeviceInfoDto>> Login([FromBody] DeviceLoginRequest request)
    {
        var info = await _service.LoginAsync(request);
        if (info == null) return NotFound("设备未注册或已被删除");
        return info;
    }

    /// <summary>
    /// 获取设备信息接口，根据设备 Code 查询已注册的设备信息
    /// </summary>
    [HttpGet("{deviceCode}")]
    [ProducesResponseType(typeof(DeviceInfoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeviceInfoDto>> GetInfo([FromRoute] string deviceCode)
    {
        var info = await _service.GetDeviceInfoAsync(deviceCode);
        if (info == null) return NotFound();
        return info;
    }
}
