using Microsoft.AspNetCore.Mvc;
using SqlSugar;
using Esop.Api.Models.Dtos.Admin;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Models.Entities;

namespace Esop.Api.Controllers.Admin;

/// <summary>
/// 设备管理（Admin）：分页/筛选/新增/更新/删除/批量删除。
/// </summary>
[ApiController]
[Route("api/admin/devices")]
[ApiExplorerSettings(GroupName = "Admin")]
public class DevicesAdminController : ControllerBase
{
    private readonly SqlSugarClient _db;
    public DevicesAdminController(SqlSugarClient db) { _db = db; }

    private string? TryAdmin() => Request.Headers.TryGetValue("X-Admin-User", out var v) ? v.ToString() : null;
    private ActionResult RequireAdmin()
    {
        var u = TryAdmin();
        return string.IsNullOrWhiteSpace(u) ? BadRequest(new { message = "X-Admin-User header required" }) : null!;
    }

    /// <summary>
    /// 获取最近注册的设备（最多 5000 条）。
    /// </summary>
    /// <response code="200">设备简要列表</response>
    [HttpGet]
    [ProducesResponseType(typeof(List<DeviceBrief>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<DeviceBrief>>> List()
    {
        var list = await _db.Queryable<DeviceEntity>()
            .Where(d => !d.IsDeleted)
            .OrderBy(d => d.RegisteredAt, OrderByType.Desc)
            .Take(5000)
            .Select(d => new DeviceBrief
            {
                Id = d.Id,
                DeviceCode = d.DeviceCode,
                DeviceName = d.DeviceName,
                ProcessType = d.ProcessType,
                Status = d.Status,
                IsEnabled = d.IsEnabled,
                EquipmentNumber = SqlFunc.Subqueryable<ProcessEquipmentEntity>()
                    .Where(pe => pe.Id == d.ProcessEquipId)
                    .Select(pe => pe.Number)
            }).ToListAsync();
        return list;
    }

    /// <summary>
    /// 获取终端日志分页列表
    /// </summary>
    /// <param name="deviceCode">设备编码</param>
    /// <param name="level">日志级别</param>
    /// <param name="eventType">事件类型</param>
    /// <param name="begin">开始时间</param>
    /// <param name="end">结束时间</param>
    /// <param name="page">页码</param>
    /// <param name="pageSize">页大小</param>
    /// <response code="200">终端日志分页列表</response>
    [HttpGet("logs")]
    [ProducesResponseType(typeof(PagedResult<DeviceLogDtos>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<DeviceLogDtos>>> GetDeviceLogs(
        [FromQuery] string? deviceCode = null,
        [FromQuery] string? level = null,
        [FromQuery] string? eventType = null,
        [FromQuery] DateTime? begin = null,
        [FromQuery] DateTime? end = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var query = _db.Queryable<DeviceLogEntity>()
            .Where(d => !d.IsDeleted);

        if (!string.IsNullOrWhiteSpace(deviceCode))
            query = query.Where(d => d.DeviceCode.Contains(deviceCode.Trim()));

        if (!string.IsNullOrWhiteSpace(level))
            query = query.Where(d => d.Level == level);

        if (!string.IsNullOrWhiteSpace(eventType))
            query = query.Where(d => d.EventType.Contains(eventType.Trim()));

        if (begin.HasValue)
            query = query.Where(d => d.CreatedAt >= begin.Value);

        if (end.HasValue)
            query = query.Where(d => d.CreatedAt <= end.Value);

        var total = await query.CountAsync();
        var items = await query
            .OrderBy(d => d.CreatedAt, OrderByType.Desc)
            .ToPageListAsync(page, pageSize);

        return new PagedResult<DeviceLogDtos>
        {
            Total = total,
            PageIndex = page,
            PageSize = pageSize,
            Items = items.Select(d => new Esop.Api.Models.Dtos.Admin.DeviceLogDtos
            {
                Id = d.Id,
                DeviceCode = d.DeviceCode ?? string.Empty,
                Level = d.Level ?? string.Empty,
                EventType = d.EventType ?? string.Empty,
                Message = d.Message ?? string.Empty,
                Data = d.Data,
                CreatedAt = d.CreatedAt ?? DateTime.MinValue,
                CreatedBy = d.CreatedBy
            }).ToList()
        };
    }

    /// <summary>
    /// 分页获取已注册设备（不影响原 GET 列表）。
    /// <param name="search">模糊搜索（编码/名称， 可选）</param>
    /// <param name="processType">工序类型（可选）</param>
    /// <param name="equipmentId">绑定的工序设备 Id（可选）</param>
    /// <param name="status">状态筛选 Online/Offline/Disabled（可选）</param>
    /// <param name="enabled">按启用状态筛选（可选）</param>
    /// <param name="pageIndex">页码（从 1 开始，默认 1）</param>
    /// <param name="pageSize">每页条数（1~200，默认 20）</param>
    /// <response code="200">PagedResult&lt;DeviceBrief&gt;</response>
    /// </summary>
    [HttpGet("list")] 
    [ProducesResponseType(typeof(PagedResult<DeviceBrief>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<DeviceBrief>>> ListPaged(
        [FromQuery] string? search = null,
        [FromQuery] string? processType = null,
        [FromQuery] Guid? equipmentId = null,
        [FromQuery] string? status = null,
        [FromQuery] bool? enabled = null,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20)
    {
        pageIndex = Math.Max(1, pageIndex); pageSize = Math.Clamp(pageSize, 1, 200);
        var q = _db.Queryable<DeviceEntity>().Where(d => !d.IsDeleted);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = $"%{search.Trim()}%";
            q = q.Where(d => d.DeviceCode.Contains(search) || d.DeviceName.Contains(search));
        }
        if (!string.IsNullOrWhiteSpace(processType)) q = q.Where(d => d.ProcessType == processType);
        if (equipmentId.HasValue) q = q.Where(d => d.ProcessEquipId == equipmentId.Value);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(d => d.Status == status);
        if (enabled.HasValue) q = q.Where(d => d.IsEnabled == enabled.Value);
        RefAsync<int> total = 0;
        var rows = await q.OrderBy(d => d.RegisteredAt, OrderByType.Desc)
            .Select(d => new DeviceBrief
            {
                Id = d.Id,
                DeviceCode = d.DeviceCode,
                DeviceName = d.DeviceName,
                ProcessType = d.ProcessType,
                Status = d.Status,
                IsEnabled = d.IsEnabled,
                EquipmentNumber = SqlFunc.Subqueryable<ProcessEquipmentEntity>()
                    .Where(pe => pe.Id == d.ProcessEquipId)
                    .Select(pe => pe.Number)
            })
            .ToPageListAsync(pageIndex, pageSize, total);
        return Ok(PagedResult<DeviceBrief>.From((int)total, pageIndex, pageSize, rows));
    }

    /// <summary>
    /// 根据 Id 获取设备详情。
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(DeviceAdminDetail), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeviceAdminDetail>> Get([FromRoute] Guid id)
    {
        var d = await _db.Queryable<DeviceEntity>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync();
        if (d == null) return NotFound();
        var detail = await _db.Queryable<DeviceEntity>()
            .LeftJoin<ProcessEquipmentEntity>((de, pe) => de.ProcessEquipId == pe.Id)
            .Where((de, pe) => de.Id == id && !de.IsDeleted)
            .Select((de, pe) => new DeviceAdminDetail
            {
                Id = de.Id,
                DeviceCode = de.DeviceCode,
                DeviceName = de.DeviceName,
                ProcessType = de.ProcessType,
                ProcessEquipId = de.ProcessEquipId,
                EquipmentNumber = pe.Number,
                EquipmentName = pe.Name,
                TerminalIp = de.TerminalIp,
                MacAddress = de.MacAddress,
                Status = de.Status,
                IsEnabled = de.IsEnabled,
                RegisteredAt = de.RegisteredAt,
                LastSeenAt = de.LastSeenAt,
                Remark = de.Remark,
                CreatedBy = de.CreatedBy,
                CreatedAt = de.CreatedAt,
                UpdatedBy = de.UpdatedBy,
                UpdatedAt = de.UpdatedAt
            }).FirstAsync();
        return detail;
    }

    // 统一前缀：改为 *-ESOP-DEVICE- （原 DEVIC- 已废弃，保留向后兼容逻辑可在需要时扩展）
    // 统一前缀：改为 *-ESOP-DEVICE- （原 DEVIC- 已废弃，向后兼容仅在读取老数据时保留）
    // 与规格一致：使用 *-ESOP-DEVIC- 前缀（历史 DEVICE 前缀已废弃）
    private static string CodePrefix(string processType) => processType switch
    {
        "SJ" => "SJ-ESOP-DEVIC-",
        "HJ" => "HJ-ESOP-DEVIC-",
        "DPH" => "DPH-ESOP-DEVIC-",
        _ => "ESOP-DEVIC-"
    };

    private async Task<string> GenerateNextCodeAsync(string processType)
    {
        var prefix = CodePrefix(processType);
        var maxCode = await _db.Queryable<DeviceEntity>()
            .Where(d => !d.IsDeleted && d.DeviceCode.StartsWith(prefix))
            .MaxAsync(d => d.DeviceCode);
        int next = 1;
        if (!string.IsNullOrEmpty(maxCode))
        {
            var parts = maxCode.Split('-');
            var last = parts.Length > 0 ? parts[^1] : null;
            if (int.TryParse(last, out var n)) next = n + 1;
        }
        return prefix + next.ToString().PadLeft(4, '0');
    }

    /// <summary>
    /// 创建设备（管理员）。
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    public async Task<ActionResult<Guid>> Create([FromBody] DeviceCreateDto dto)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        if (string.IsNullOrWhiteSpace(dto.ProcessType) || string.IsNullOrWhiteSpace(dto.TerminalIp))
            return BadRequest(new { message = "ProcessType/TerminalIp 必填" });

        // 工序类型存在
        var ptExists = await _db.Queryable<ProcessTypeEntity>().Where(p => p.Code == dto.ProcessType && !p.IsDeleted).AnyAsync();
        if (!ptExists) return BadRequest(new { message = $"无效工序类型: {dto.ProcessType}" });

        // 设备绑定校验（可选）
        ProcessEquipmentEntity? equip = null;
        if (dto.ProcessEquipId.HasValue)
        {
            equip = await _db.Queryable<ProcessEquipmentEntity>().Where(e => e.Id == dto.ProcessEquipId.Value && !e.IsDeleted && e.IsEnabled).FirstAsync();
            if (equip == null) return BadRequest(new { message = "工序设备不存在或已禁用" });
            if (!string.Equals(equip.ProcessType, dto.ProcessType, StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { message = "工序类型与设备不匹配" });
        }

        // DeviceCode
        var code = (string.IsNullOrWhiteSpace(dto.DeviceCode) || string.Equals(dto.DeviceCode, "AUTO", StringComparison.OrdinalIgnoreCase))
            ? await GenerateNextCodeAsync(dto.ProcessType)
            : dto.DeviceCode!.Trim();
        var dupCode = await _db.Queryable<DeviceEntity>().Where(d => !d.IsDeleted && d.DeviceCode == code).AnyAsync();
        if (dupCode) return Conflict(new { message = $"设备编码已存在: {code}" });

        // 唯一性：IP/MAC（仅校验未删除记录；MAC 可空时跳过）
        var dupIp = await _db.Queryable<DeviceEntity>().Where(d => !d.IsDeleted && d.TerminalIp == dto.TerminalIp).AnyAsync();
        if (dupIp) return Conflict(new { message = $"终端 IP 已存在: {dto.TerminalIp}" });
        if (!string.IsNullOrWhiteSpace(dto.MacAddress))
        {
            var dupMac = await _db.Queryable<DeviceEntity>().Where(d => !d.IsDeleted && d.MacAddress == dto.MacAddress).AnyAsync();
            if (dupMac) return Conflict(new { message = $"MAC 已存在: {dto.MacAddress}" });
        }

        var now = DateTime.Now;
        var id = Guid.NewGuid();
        var entity = new DeviceEntity
        {
            Id = id,
            DeviceCode = code,
            DeviceName = string.IsNullOrWhiteSpace(dto.DeviceName) ? code : dto.DeviceName!,
            ProcessType = dto.ProcessType,
            ProcessEquipId = dto.ProcessEquipId,
            TerminalIp = dto.TerminalIp,
            MacAddress = string.IsNullOrWhiteSpace(dto.MacAddress) ? null : dto.MacAddress,
            RegisteredAt = now,
            LastSeenAt = now,
            Status = string.IsNullOrWhiteSpace(dto.Status) ? "Online" : dto.Status!,
            IsEnabled = dto.IsEnabled,
            IsDeleted = false,
            Remark = dto.Remark,
            CreatedAt = now,
            CreatedBy = adminUser
        };
        await _db.Insertable(entity).ExecuteCommandAsync();

        // 若绑定了设备，设置 IsBound=true
        if (dto.ProcessEquipId.HasValue)
        {
            await _db.Updateable(new ProcessEquipmentEntity { Id = dto.ProcessEquipId.Value, IsBound = true, UpdatedAt = now, UpdatedBy = adminUser })
                .UpdateColumns(x => new { x.IsBound, x.UpdatedAt, x.UpdatedBy })
                .ExecuteCommandAsync();
        }

        return Created($"/api/admin/devices/{id}", id);
    }

    /// <summary>
    /// 更新设备信息（不允许修改 DeviceCode）。
    /// </summary>
    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] DeviceUpdateDto dto)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        var d = await _db.Queryable<DeviceEntity>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync();
        if (d == null) return NotFound();

        // IP/MAC 唯一
        if (!string.IsNullOrWhiteSpace(dto.TerminalIp) && !string.Equals(dto.TerminalIp, d.TerminalIp, StringComparison.OrdinalIgnoreCase))
        {
            var dupIp = await _db.Queryable<DeviceEntity>().Where(x => !x.IsDeleted && x.TerminalIp == dto.TerminalIp && x.Id != id).AnyAsync();
            if (dupIp) return Conflict(new { message = $"终端 IP 已存在: {dto.TerminalIp}" });
            d.TerminalIp = dto.TerminalIp!;
        }
        if (!string.IsNullOrWhiteSpace(dto.MacAddress) && !string.Equals(dto.MacAddress, d.MacAddress, StringComparison.OrdinalIgnoreCase))
        {
            var dupMac = await _db.Queryable<DeviceEntity>().Where(x => !x.IsDeleted && x.MacAddress == dto.MacAddress && x.Id != id).AnyAsync();
            if (dupMac) return Conflict(new { message = $"MAC 已存在: {dto.MacAddress}" });
            d.MacAddress = dto.MacAddress;
        }
        if (dto.MacAddress == null && d.MacAddress != null)
        {
            // 显式置空 MAC
            d.MacAddress = null;
        }

        // 重新绑定工序设备（可空）
        if (dto.ProcessEquipId.HasValue && dto.ProcessEquipId != d.ProcessEquipId)
        {
            var newEquip = await _db.Queryable<ProcessEquipmentEntity>().Where(e => e.Id == dto.ProcessEquipId.Value && !e.IsDeleted && e.IsEnabled).FirstAsync();
            if (newEquip == null) return BadRequest(new { message = "目标工序设备不存在或已禁用" });
            if (!string.Equals(newEquip.ProcessType, d.ProcessType, StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { message = "目标工序设备与设备工序类型不匹配" });

            var oldEquipId = d.ProcessEquipId;
            d.ProcessEquipId = dto.ProcessEquipId.Value;
            // 设置新设备为已绑定
            await _db.Updateable(new ProcessEquipmentEntity { Id = d.ProcessEquipId.Value, IsBound = true, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                .UpdateColumns(x => new { x.IsBound, x.UpdatedAt, x.UpdatedBy })
                .ExecuteCommandAsync();
            // 若旧设备不再被任何设备引用，则解绑
            if (oldEquipId.HasValue)
            {
                var still = await _db.Queryable<DeviceEntity>().Where(x => !x.IsDeleted && x.ProcessEquipId == oldEquipId.Value && x.Id != id).AnyAsync();
                if (!still)
                {
                    await _db.Updateable(new ProcessEquipmentEntity { Id = oldEquipId.Value, IsBound = false, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                        .UpdateColumns(x => new { x.IsBound, x.UpdatedAt, x.UpdatedBy })
                        .ExecuteCommandAsync();
                }
            }
        }
        else if (dto.ProcessEquipId.HasValue && dto.ProcessEquipId.Value == Guid.Empty)
        {
            // 解绑（传 Guid.Empty 表示清空绑定）
            var oldEquipId = d.ProcessEquipId;
            d.ProcessEquipId = null;
            if (oldEquipId.HasValue)
            {
                var still = await _db.Queryable<DeviceEntity>().Where(x => !x.IsDeleted && x.ProcessEquipId == oldEquipId.Value && x.Id != id).AnyAsync();
                if (!still)
                {
                    await _db.Updateable(new ProcessEquipmentEntity { Id = oldEquipId.Value, IsBound = false, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                        .UpdateColumns(x => new { x.IsBound, x.UpdatedAt, x.UpdatedBy })
                        .ExecuteCommandAsync();
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.DeviceName)) d.DeviceName = dto.DeviceName!;
        if (!string.IsNullOrWhiteSpace(dto.Status)) d.Status = dto.Status!;
        if (dto.IsEnabled.HasValue) d.IsEnabled = dto.IsEnabled.Value;
        if (dto.Remark != null) d.Remark = dto.Remark;
        d.UpdatedAt = DateTime.Now; d.UpdatedBy = adminUser;
        await _db.Updateable(d).ExecuteCommandAsync();
        return NoContent();
    }

    /// <summary>
    /// 设置启用/禁用（单个）。
    /// </summary>
    [HttpPut("{id}/enabled")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetEnabled([FromRoute] Guid id, [FromBody] DeviceEnabledRequest req)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        var d = await _db.Queryable<DeviceEntity>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync();
        if (d == null) return NotFound();
        d.IsEnabled = req.IsEnabled;
        d.UpdatedAt = DateTime.Now; d.UpdatedBy = adminUser;
        await _db.Updateable(d).UpdateColumns(x => new { x.IsEnabled, x.UpdatedAt, x.UpdatedBy }).ExecuteCommandAsync();
        return NoContent();
    }

    /// <summary>
    /// 设置状态（单个）。
    /// </summary>
    [HttpPut("{id}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetStatus([FromRoute] Guid id, [FromBody] DeviceStatusRequest req)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        var d = await _db.Queryable<DeviceEntity>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync();
        if (d == null) return NotFound();
        if (string.IsNullOrWhiteSpace(req.Status)) return BadRequest(new { message = "Status 必填" });
        d.Status = req.Status!;
        d.UpdatedAt = DateTime.Now; d.UpdatedBy = adminUser;
        await _db.Updateable(d).UpdateColumns(x => new { x.Status, x.UpdatedAt, x.UpdatedBy }).ExecuteCommandAsync();
        return NoContent();
    }

    /// <summary>
    /// 批量启用/禁用。
    /// </summary>
    [HttpPost("batch-enable")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> BatchEnable([FromBody] DeviceBatchEnableRequest req)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        if (req?.Ids == null || req.Ids.Count == 0) return BadRequest(new { message = "Ids 不能为空" });
        var now = DateTime.Now;
        int affected = 0;
        foreach (var id in req.Ids)
        {
            var d = await _db.Queryable<DeviceEntity>().InSingleAsync(id);
            if (d == null || d.IsDeleted) continue;
            if (d.IsEnabled != req.IsEnabled)
            {
                await _db.Updateable(new DeviceEntity { Id = id, IsEnabled = req.IsEnabled, UpdatedAt = now, UpdatedBy = adminUser })
                    .UpdateColumns(x => new { x.IsEnabled, x.UpdatedAt, x.UpdatedBy }).ExecuteCommandAsync();
                affected++;
            }
        }
        return Ok(new { affected, targetEnabled = req.IsEnabled, total = req.Ids.Count });
    }

    /// <summary>
    /// 批量绑定到工序设备。
    /// </summary>
    [HttpPost("batch-bind")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> BatchBind([FromBody] DeviceBatchBindRequest req)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        if (req?.Ids == null || req.Ids.Count == 0) return BadRequest(new { message = "Ids 不能为空" });
        if (req.ProcessEquipId == Guid.Empty) return BadRequest(new { message = "ProcessEquipId 无效" });
        var equip = await _db.Queryable<ProcessEquipmentEntity>().Where(e => e.Id == req.ProcessEquipId && !e.IsDeleted && e.IsEnabled).FirstAsync();
        if (equip == null) return BadRequest(new { message = "工序设备不存在或已禁用" });

        var success = new List<Guid>();
        var failed = new List<object>();
        foreach (var id in req.Ids)
        {
            var d = await _db.Queryable<DeviceEntity>().InSingleAsync(id);
            if (d == null || d.IsDeleted) { failed.Add(new { id, reasonCode = "NOT_FOUND" }); continue; }
            if (!string.Equals(d.ProcessType, equip.ProcessType, StringComparison.OrdinalIgnoreCase))
            { failed.Add(new { id, reasonCode = "TYPE_MISMATCH" }); continue; }
            if (d.ProcessEquipId == req.ProcessEquipId) { success.Add(id); continue; }
            await _db.Updateable(new DeviceEntity { Id = id, ProcessEquipId = req.ProcessEquipId, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                .UpdateColumns(x => new { x.ProcessEquipId, x.UpdatedAt, x.UpdatedBy }).ExecuteCommandAsync();
            success.Add(id);
        }
        // 设置目标设备为已绑定
        await _db.Updateable(new ProcessEquipmentEntity { Id = req.ProcessEquipId, IsBound = true, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
            .UpdateColumns(x => new { x.IsBound, x.UpdatedAt, x.UpdatedBy }).ExecuteCommandAsync();
        return Ok(new { successIds = success, failed, successCount = success.Count, failedCount = failed.Count, total = req.Ids.Count });
    }

    /// <summary>
    /// 批量解绑（若解绑后设备不再被任何设备使用，则置 IsBound=false）。
    /// </summary>
    [HttpPost("batch-unbind")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> BatchUnbind([FromBody] DeviceBatchUnbindRequest req)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        if (req?.Ids == null || req.Ids.Count == 0) return BadRequest(new { message = "Ids 不能为空" });
        var success = new List<Guid>();
        foreach (var id in req.Ids)
        {
            var d = await _db.Queryable<DeviceEntity>().InSingleAsync(id);
            if (d == null || d.IsDeleted) { continue; }
            var old = d.ProcessEquipId;
            if (!old.HasValue) { success.Add(id); continue; }
            await _db.Updateable(new DeviceEntity { Id = id, ProcessEquipId = null, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                .UpdateColumns(x => new { x.ProcessEquipId, x.UpdatedAt, x.UpdatedBy }).ExecuteCommandAsync();
            // 检查是否仍有设备使用该工序设备
            var still = await _db.Queryable<DeviceEntity>().Where(x => !x.IsDeleted && x.ProcessEquipId == old.Value).AnyAsync();
            if (!still)
            {
                await _db.Updateable(new ProcessEquipmentEntity { Id = old.Value, IsBound = false, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                    .UpdateColumns(x => new { x.IsBound, x.UpdatedAt, x.UpdatedBy }).ExecuteCommandAsync();
            }
            success.Add(id);
        }
        return Ok(new { successIds = success, successCount = success.Count, total = req.Ids.Count });
    }

    /// <summary>
    /// 删除设备（软删除，带删除保护）。
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete([FromRoute] Guid id)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        var d = await _db.Queryable<DeviceEntity>().InSingleAsync(id);
        if (d == null || d.IsDeleted) return NoContent();

        // 删除保护：若存在关联工单或同步作业则禁止
        string? equipNo = null;
        if (d.ProcessEquipId.HasValue)
        {
            var e = await _db.Queryable<ProcessEquipmentEntity>().InSingleAsync(d.ProcessEquipId.Value);
            equipNo = e?.Number;
        }
        if (!string.IsNullOrWhiteSpace(equipNo))
        {
            var hasWo = await _db.Queryable<WorkOrderEntity>().Where(w => !w.IsDeleted && w.EquipmentNumber == equipNo).AnyAsync();
            if (hasWo) return Conflict(new { message = "存在关联工单，不可删除", reasonCode = "HAS_WORKORDERS" });
            var hasJobs = await _db.Queryable<SyncJobEntity>().Where(j => !j.IsDeleted && j.EquipmentNumber == equipNo).AnyAsync();
            if (hasJobs) return Conflict(new { message = "存在关联下载作业，不可删除", reasonCode = "HAS_JOBS" });
        }

        // 额外删除保护：存在设备日志则禁止
        var hasLogs = await _db.Queryable<DeviceLogEntity>().Where(l => !l.IsDeleted && l.DeviceCode == d.DeviceCode).AnyAsync();
        if (hasLogs) return Conflict(new { message = "存在设备日志，不可删除", reasonCode = "HAS_LOGS" });

        await _db.Updateable(new DeviceEntity { Id = id, IsDeleted = true, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
            .UpdateColumns(x => new { x.IsDeleted, x.UpdatedAt, x.UpdatedBy })
            .ExecuteCommandAsync();

        // 若解绑后设备不再被任何设备使用，将其 IsBound 置为 false
        if (d.ProcessEquipId.HasValue)
        {
            var still = await _db.Queryable<DeviceEntity>().Where(x => !x.IsDeleted && x.ProcessEquipId == d.ProcessEquipId.Value && x.Id != id).AnyAsync();
            if (!still)
            {
                await _db.Updateable(new ProcessEquipmentEntity { Id = d.ProcessEquipId.Value, IsBound = false, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                    .UpdateColumns(x => new { x.IsBound, x.UpdatedAt, x.UpdatedBy })
                    .ExecuteCommandAsync();
            }
        }

        return NoContent();
    }

    /// <summary>
    /// 批量删除设备（逐个应用删除保护）。
    /// </summary>
    [HttpPost("batch-delete")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> BatchDelete([FromBody] DeviceIdsRequest req)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        if (req?.Ids == null || req.Ids.Count == 0) return BadRequest(new { message = "Ids 不能为空" });
        var success = new List<Guid>();
        var failed = new List<object>();
        int woCnt = 0, jobCnt = 0;
        foreach (var id in req.Ids)
        {
            var d = await _db.Queryable<DeviceEntity>().InSingleAsync(id);
            if (d == null || d.IsDeleted) { success.Add(id); continue; }
            string? equipNo = null;
            if (d.ProcessEquipId.HasValue)
            {
                var e = await _db.Queryable<ProcessEquipmentEntity>().InSingleAsync(d.ProcessEquipId.Value);
                equipNo = e?.Number;
            }
            if (!string.IsNullOrWhiteSpace(equipNo))
            {
                var hasWo = await _db.Queryable<WorkOrderEntity>().Where(w => !w.IsDeleted && w.EquipmentNumber == equipNo).AnyAsync();
                if (hasWo) { failed.Add(new { id, reasonCode = "HAS_WORKORDERS", reasonMessage = "存在关联工单" }); woCnt++; continue; }
                var hasJobs = await _db.Queryable<SyncJobEntity>().Where(j => !j.IsDeleted && j.EquipmentNumber == equipNo).AnyAsync();
                if (hasJobs) { failed.Add(new { id, reasonCode = "HAS_JOBS", reasonMessage = "存在关联作业" }); jobCnt++; continue; }
            }
            var hasLogs2 = await _db.Queryable<DeviceLogEntity>().Where(l => !l.IsDeleted && l.DeviceCode == d.DeviceCode).AnyAsync();
            if (hasLogs2) { failed.Add(new { id, reasonCode = "HAS_LOGS", reasonMessage = "存在设备日志" }); continue; }

            await _db.Updateable(new DeviceEntity { Id = id, IsDeleted = true, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                .UpdateColumns(x => new { x.IsDeleted, x.UpdatedAt, x.UpdatedBy })
                .ExecuteCommandAsync();

            // 绑定解除可能导致设备解绑
            if (d.ProcessEquipId.HasValue)
            {
                var still = await _db.Queryable<DeviceEntity>().Where(x => !x.IsDeleted && x.ProcessEquipId == d.ProcessEquipId.Value && x.Id != id).AnyAsync();
                if (!still)
                {
                    await _db.Updateable(new ProcessEquipmentEntity { Id = d.ProcessEquipId.Value, IsBound = false, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                        .UpdateColumns(x => new { x.IsBound, x.UpdatedAt, x.UpdatedBy })
                        .ExecuteCommandAsync();
                }
            }

            success.Add(id);
        }
        return Ok(new
        {
            successIds = success,
            failed,
            successCount = success.Count,
            failedCount = failed.Count,
            total = success.Count + failed.Count,
            reasonsSummary = new { HAS_WORKORDERS = woCnt, HAS_JOBS = jobCnt }
        });
    }
}
