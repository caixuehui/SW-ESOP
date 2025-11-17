using Esop.Api.Models.Dtos;
using Esop.Api.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace Esop.Api.Controllers;

/// <summary>
/// 设备日志控制器
/// </summary>
[ApiController]
[Route("api/logs")] 
public class LogsController : ControllerBase
{
    private readonly SqlSugarClient _db;
    public LogsController(SqlSugarClient db) { _db = db; }

    /// <summary>
    /// 写入设备日志，支持单条记录写入
    /// <param name="dto">设备日志创建数据，包含设备代码、日志级别、事件类型、消息和可选数据</param>
    /// <response code="202">已接受，日志写入成功</response>
    /// </summary>

    [HttpPost("device")]
    public async Task<IActionResult> WriteDeviceLog([FromBody] DeviceLogCreateDto dto)
    {
        await _db.Insertable(new DeviceLogEntity
        {
            DeviceCode = dto.DeviceCode,
            Level = dto.Level,
            EventType = dto.EventType,
            Message = dto.Message,
            Data = dto.Data,
            CreatedAt = DateTime.Now,
            IsDeleted = false
        }).ExecuteCommandAsync();
        return Accepted();
    }

    /// <summary>
    /// 批量写入设备日志，支持批量记录写入
    /// <param name="items">设备日志创建数据列表，每个元素包含设备代码、日志级别、事件类型、消息和可选数据</param>
    /// <response code="202">已接受，日志写入成功</response>
    /// </summary>
 
    [HttpPost("device/batch")]
    public async Task<IActionResult> WriteDeviceLogsBatch([FromBody] List<DeviceLogCreateDto> items)
    {
        if (items == null || items.Count == 0) return BadRequest("empty batch");
        var entities = items.Select(dto => new DeviceLogEntity
        {
            DeviceCode = dto.DeviceCode,
            Level = dto.Level,
            EventType = dto.EventType,
            Message = dto.Message,
            Data = dto.Data,
            CreatedAt = DateTime.Now,
            IsDeleted = false
        }).ToList();
        await _db.Insertable(entities).ExecuteCommandAsync();
        return Accepted(new { count = entities.Count });
    }
}
