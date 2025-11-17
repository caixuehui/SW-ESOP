using Esop.Api.Models.Dtos.Admin;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace Esop.Api.Controllers.Admin;

/// <summary>
/// 工序设备管理（Admin）：分页/筛选/新增/更新/批量删除。
/// 约定：
/// - Number 为全局唯一（通过迁移添加过滤唯一索引：IsDeleted=0）。
/// - 状态字段统一：IsEnabled。
/// - IsDeleted 为软删除，所有列表 API 默认过滤 IsDeleted=1。
/// </summary>
[ApiController]
[Route("api/admin/process-equipments")]
[ApiExplorerSettings(GroupName = "Admin")]
public class ProcessEquipmentsAdminController : ControllerBase
{
    private readonly SqlSugarClient _db;
    public ProcessEquipmentsAdminController(SqlSugarClient db) { _db = db; }

    private string? TryAdmin() => Request.Headers.TryGetValue("X-Admin-User", out var v) ? v.ToString() : null;
    private ActionResult RequireAdmin()
    {
        var u = TryAdmin();
        return string.IsNullOrWhiteSpace(u) ? BadRequest(new { message = "X-Admin-User header required" }) : null!;
    }

    /// <summary>
    /// 分页列表（默认仅返回未删除数据）。支持按工序类型与关键字（编号/名称）筛选。
    /// </summary>
    [HttpGet("list")]
    [ProducesResponseType(typeof(PagedResult<ProcessEquipmentAdminBrief>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ProcessEquipmentAdminBrief>>> List(
        [FromQuery] string? processType = null,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20)
    {
        pageIndex = Math.Max(1, pageIndex); pageSize = Math.Clamp(pageSize, 1, 200);
        var q = _db.Queryable<ProcessEquipmentEntity>().Where(x => !x.IsDeleted);
        if (!string.IsNullOrWhiteSpace(processType)) q = q.Where(x => x.ProcessType == processType);
        var statusFilter = NormalizeStatusFilter(status);
        if (statusFilter.HasValue) q = q.Where(x => x.IsEnabled == statusFilter.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim();
            q = q.Where(x => x.Number.Contains(kw) || x.Name.Contains(kw));
        }
        RefAsync<int> total = 0;
        var rows = await q.OrderBy(x => x.ProcessType).OrderBy(x => x.Number)
            .Select(x => new ProcessEquipmentAdminBrief
            {
                Id = x.Id,
                ProcessType = x.ProcessType,
                Number = x.Number,
                Name = x.Name,
                IsEnabled = x.IsEnabled,
                IsBound = x.IsBound,
                Remark = x.Remark,
                CreatedBy = x.CreatedBy,
                CreatedAt = x.CreatedAt,
                UpdatedBy = x.UpdatedBy,
                UpdatedAt = x.UpdatedAt
            })
            .ToPageListAsync(pageIndex, pageSize, total);
        return Ok(PagedResult<ProcessEquipmentAdminBrief>.From((int)total, pageIndex, pageSize, rows));
    }

    private static bool? NormalizeStatusFilter(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return null;
        return status.Trim().ToLowerInvariant() switch
        {
            "enabled" or "enable" or "normal" or "true" or "1" or "yes" or "启用" or "正常" => true,
            "disabled" or "disable" or "false" or "0" or "no" or "停用" => false,
            _ => null
        };
    }

    /// <summary>
    /// 新建设备。
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    public async Task<ActionResult<Guid>> Create([FromBody] ProcessEquipmentCreateDto dto)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        if (string.IsNullOrWhiteSpace(dto.ProcessType) || string.IsNullOrWhiteSpace(dto.Number) || string.IsNullOrWhiteSpace(dto.Name))
            return BadRequest(new { message = "ProcessType/Number/Name 必填" });

        // 工序类型存在校验（且未删除）
        var ptExists = await _db.Queryable<ProcessTypeEntity>()
            .Where(p => p.Code == dto.ProcessType && !p.IsDeleted)
            .AnyAsync();
        if (!ptExists) return BadRequest(new { message = $"工序类型无效: {dto.ProcessType}" });

        // Number 唯一（仅校验未删除记录）
        var dup = await _db.Queryable<ProcessEquipmentEntity>()
            .Where(x => !x.IsDeleted && x.Number == dto.Number)
            .AnyAsync();
        if (dup) return Conflict(new { message = $"编号已存在: {dto.Number}" });

        var id = Guid.NewGuid();
        var now = DateTime.Now;
        await _db.Insertable(new ProcessEquipmentEntity
        {
            Id = id,
            ProcessType = dto.ProcessType,
            Number = dto.Number,
            Name = dto.Name,
            IsEnabled = dto.IsEnabled,
            IsBound = false,
            IsDeleted = false,
                Remark = NormalizeRemark(dto.Remark),
            CreatedAt = now,
            CreatedBy = adminUser
        }).ExecuteCommandAsync();
        return Created($"/api/admin/process-equipments/{id}", id);
    }

    /// <summary>
    /// 更新设备（支持修改 ProcessType/Number/Name/IsEnabled）。
    /// </summary>
    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] ProcessEquipmentUpdateDto dto)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        var entity = await _db.Queryable<ProcessEquipmentEntity>().Where(x => x.Id == id && !x.IsDeleted).FirstAsync();
        if (entity == null) return NotFound();

        // 校验变更
        if (!string.IsNullOrWhiteSpace(dto.ProcessType))
        {
            var ptExists = await _db.Queryable<ProcessTypeEntity>()
                .Where(p => p.Code == dto.ProcessType && !p.IsDeleted)
                .AnyAsync();
            if (!ptExists) return BadRequest(new { message = $"工序类型无效: {dto.ProcessType}" });
            entity.ProcessType = dto.ProcessType!;
        }
        // 按规格：设备编号 Number 不可变更
        if (!string.IsNullOrWhiteSpace(dto.Number) && !string.Equals(dto.Number, entity.Number, StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new { message = "工序设备编号不可变更" });
        }
        if (!string.IsNullOrWhiteSpace(dto.Name)) entity.Name = dto.Name!;
        if (dto.IsEnabled.HasValue) entity.IsEnabled = dto.IsEnabled.Value;
            if (dto.Remark != null) entity.Remark = NormalizeRemark(dto.Remark);
        entity.UpdatedAt = DateTime.Now;
        entity.UpdatedBy = adminUser;
        await _db.Updateable(entity).ExecuteCommandAsync();
        return NoContent();
    }

    /// <summary>
    /// 软删除单个设备（删除保护：已绑定或被设备/工单引用禁止删除）。
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete([FromRoute] Guid id)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        var e = await _db.Queryable<ProcessEquipmentEntity>().InSingleAsync(id);
        if (e == null || e.IsDeleted) return NoContent();
        // 删除保护
        if (e.IsBound) return Conflict(new { message = "已绑定设备，不可删除" });
        var hasDev = await _db.Queryable<DeviceEntity>().Where(d => d.ProcessEquipId == id && !d.IsDeleted).AnyAsync();
        if (hasDev) return Conflict(new { message = "存在注册终端关联，不可删除" });
        var hasWo = await _db.Queryable<WorkOrderEntity>().Where(w => !w.IsDeleted && w.EquipmentNumber == e.Number).AnyAsync();
        if (hasWo) return Conflict(new { message = "存在关联工单，不可删除" });

        await _db.Updateable(new ProcessEquipmentEntity { Id = id, IsDeleted = true, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
            .UpdateColumns(x => new { x.IsDeleted, x.UpdatedAt, x.UpdatedBy })
            .ExecuteCommandAsync();
        return NoContent();
    }

    /// <summary>
    /// 批量软删除（逐个应用删除保护；返回成功与失败详情）。
    /// </summary>
    [HttpPost("batch-delete")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> BatchDelete([FromBody] IdsRequest request)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        if (request?.Ids == null || request.Ids.Count == 0) return BadRequest(new { message = "Ids 不能为空" });
        var success = new List<Guid>();
        var failed = new List<object>();
        int boundCnt = 0, devCnt = 0, woCnt = 0;
        foreach (var id in request.Ids)
        {
            var e = await _db.Queryable<ProcessEquipmentEntity>().InSingleAsync(id);
            if (e == null || e.IsDeleted) { success.Add(id); continue; }
            if (e.IsBound)
            {
                failed.Add(new { id, reasonCode = "BOUND", reasonMessage = "已绑定" }); boundCnt++;
                continue;
            }
            var hasDev = await _db.Queryable<DeviceEntity>().Where(d => d.ProcessEquipId == id && !d.IsDeleted).AnyAsync();
            if (hasDev) { failed.Add(new { id, reasonCode = "HAS_DEVICES", reasonMessage = "存在终端" }); devCnt++; continue; }
            var hasWo = await _db.Queryable<WorkOrderEntity>().Where(w => !w.IsDeleted && w.EquipmentNumber == e.Number).AnyAsync();
            if (hasWo) { failed.Add(new { id, reasonCode = "HAS_WORKORDERS", reasonMessage = "存在工单" }); woCnt++; continue; }
            await _db.Updateable(new ProcessEquipmentEntity { Id = id, IsDeleted = true, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                .UpdateColumns(x => new { x.IsDeleted, x.UpdatedAt, x.UpdatedBy })
                .ExecuteCommandAsync();
            success.Add(id);
        }
        return Ok(new
        {
            successIds = success,
            failed,
            successCount = success.Count,
            failedCount = failed.Count,
            total = success.Count + failed.Count,
            reasonsSummary = new { BOUND = boundCnt, HAS_DEVICES = devCnt, HAS_WORKORDERS = woCnt }
        });
    }

    /// <summary>
    /// 手工设置绑定状态（IsBound）。
    /// </summary>
    [HttpPost("{id}/bind-status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetBindStatus([FromRoute] Guid id, [FromBody] BindStateDto dto)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        var e = await _db.Queryable<ProcessEquipmentEntity>().InSingleAsync(id);
        if (e == null || e.IsDeleted) return NotFound();
        e.IsBound = dto.IsBound;
        e.UpdatedAt = DateTime.Now;
        e.UpdatedBy = adminUser;
        await _db.Updateable(e).UpdateColumns(x => new { x.IsBound, x.UpdatedAt, x.UpdatedBy }).ExecuteCommandAsync();
        return NoContent();
    }

    private static string? NormalizeRemark(string? remark)
    {
        if (string.IsNullOrWhiteSpace(remark)) return null;
        var trimmed = remark.Trim();
        return trimmed.Length > 200 ? trimmed[..200] : trimmed;
    }
}
