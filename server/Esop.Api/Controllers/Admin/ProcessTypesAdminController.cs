using Esop.Api.Models.Dtos.Admin;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Models.Entities;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;

namespace Esop.Api.Controllers.Admin;

/// <summary>
/// 工序类型管理接口，支持Admin权限访问/分页查询/新增/更新/软删除操作
/// 说明：
/// - Code 和 Name 不能为空且唯一，通过代码区分不同工序类型
/// - IsDeleted 表示软删除，默认不删除
/// </summary>
[ApiController]
[Route("api/admin/process-types")]
[ApiExplorerSettings(GroupName = "Admin")]
public class ProcessTypesAdminController : ControllerBase
{
    private readonly SqlSugarClient _db;
    public ProcessTypesAdminController(SqlSugarClient db) { _db = db; }

    private string? TryAdmin() => Request.Headers.TryGetValue("X-Admin-User", out var v) ? v.ToString() : null;
    private ActionResult RequireAdmin()
    {
        var u = TryAdmin();
        return string.IsNullOrWhiteSpace(u) ? BadRequest(new { message = "X-Admin-User header required" }) : null!;
    }

    [HttpGet("list")]
    [ProducesResponseType(typeof(PagedResult<ProcessTypeAdminBrief>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ProcessTypeAdminBrief>>> List([FromQuery] string? search = null, [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 20)
    {
        pageIndex = Math.Max(1, pageIndex); pageSize = Math.Clamp(pageSize, 1, 200);
        var q = _db.Queryable<ProcessTypeEntity>().Where(x => !x.IsDeleted);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim();
            q = q.Where(x => x.Code.Contains(kw) || x.Name.Contains(kw));
        }
        RefAsync<int> total = 0;
        var rows = await q.OrderBy(x => x.Code)
            .Select(x => new ProcessTypeAdminBrief { Code = x.Code, Name = x.Name, IsEnabled = x.IsEnabled })
            .ToPageListAsync(pageIndex, pageSize, total);
        return Ok(PagedResult<ProcessTypeAdminBrief>.From((int)total, pageIndex, pageSize, rows));
    }

    [HttpPost]
    [ProducesResponseType(typeof(string), StatusCodes.Status201Created)]
    public async Task<ActionResult<string>> Create([FromBody] ProcessTypeCreateDto dto)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        if (string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name))
            return BadRequest(new { message = "Code/Name 不能为空" });
        dto.Code = dto.Code.Trim().ToUpperInvariant();
        // 唯一校验
        var exists = await _db.Queryable<ProcessTypeEntity>().Where(x => x.Code == dto.Code).AnyAsync();
        if (exists) return Conflict(new { message = $"工序类型代码已存在: {dto.Code}" });
        var nameDup = await _db.Queryable<ProcessTypeEntity>().Where(x => !x.IsDeleted && x.Name == dto.Name).AnyAsync();
        if (nameDup) return Conflict(new { message = $"工序类型名称已存在: {dto.Name}" });   
        await _db.Insertable(new ProcessTypeEntity
        {
            Code = dto.Code,
            Name = dto.Name,
            IsEnabled = dto.IsEnabled,
            IsDeleted = false,
            CreatedAt = DateTime.Now,
            CreatedBy = adminUser
        }).ExecuteCommandAsync();
        return Created($"/api/admin/process-types/{dto.Code}", dto.Code);
    }

    [HttpPut("{code}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update([FromRoute] string code, [FromBody] ProcessTypeUpdateDto dto)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        code = code.Trim().ToUpperInvariant();
        var entity = await _db.Queryable<ProcessTypeEntity>().Where(x => x.Code == code && !x.IsDeleted).FirstAsync();
        if (entity == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(dto.Name) && !string.Equals(dto.Name, entity.Name, StringComparison.Ordinal))
        {
            var nameDup = await _db.Queryable<ProcessTypeEntity>().Where(x => !x.IsDeleted && x.Name == dto.Name && x.Code != code).AnyAsync();
            if (nameDup) return Conflict(new { message = $"工序类型名称已存在: {dto.Name}" });
            entity.Name = dto.Name!;
        }
        if (dto.IsEnabled.HasValue) entity.IsEnabled = dto.IsEnabled.Value;
        entity.UpdatedAt = DateTime.Now;
        entity.UpdatedBy = adminUser;
        await _db.Updateable(entity).ExecuteCommandAsync();
        return NoContent();
    }

    [HttpDelete("{code}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete([FromRoute] string code)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        code = code.Trim().ToUpperInvariant();
        var e = await _db.Queryable<ProcessTypeEntity>().Where(x => x.Code == code).FirstAsync();
        if (e == null || e.IsDeleted) return NoContent();
        // 软删除前检查是否存在未删除的关联设备，存在则禁止删除
        var hasEquip = await _db.Queryable<ProcessEquipmentEntity>().Where(pe => pe.ProcessType == code && !pe.IsDeleted).AnyAsync();
        if (hasEquip) return Conflict(new { message = "存在未删除的关联设备，禁止删除" });
        await _db.Updateable(new ProcessTypeEntity { Code = code, IsDeleted = true, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
            .UpdateColumns(x => new { x.IsDeleted, x.UpdatedAt, x.UpdatedBy })
            .ExecuteCommandAsync();
        return NoContent();
    }

    [HttpPost("batch-delete")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> BatchDelete([FromBody] CodesRequest request)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        if (request?.Codes == null || request.Codes.Count == 0) return BadRequest(new { message = "Codes 不能为空" });
        var success = new List<string>();
        var failed = new List<object>();
        int equipCnt = 0;
        foreach (var raw in request.Codes)
        {
            var code = raw.Trim().ToUpperInvariant();
            var e = await _db.Queryable<ProcessTypeEntity>().Where(x => x.Code == code).FirstAsync();
            if (e == null || e.IsDeleted) { success.Add(code); continue; }
            var hasEquip = await _db.Queryable<ProcessEquipmentEntity>().Where(pe => pe.ProcessType == code && !pe.IsDeleted).AnyAsync();
            if (hasEquip) { failed.Add(new { code, reasonCode = "HAS_EQUIPMENTS", reasonMessage = "存在未删除的关联设备，禁止删除" }); equipCnt++; continue; }
            await _db.Updateable(new ProcessTypeEntity { Code = code, IsDeleted = true, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                .UpdateColumns(x => new { x.IsDeleted, x.UpdatedAt, x.UpdatedBy })
                .ExecuteCommandAsync();
            success.Add(code);
        }
        return Ok(new { successCodes = success, failed, successCount = success.Count, failedCount = failed.Count, total = success.Count + failed.Count, reasonsSummary = new { HAS_EQUIPMENTS = equipCnt } });
    }
}
