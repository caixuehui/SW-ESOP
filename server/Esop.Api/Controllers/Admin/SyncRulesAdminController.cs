using Microsoft.AspNetCore.Mvc;
using SqlSugar;
using Esop.Api.Models.Entities;
using Esop.Api.Services.Interfaces;
using Esop.Api.Models.Dtos.Admin;
using Esop.Api.Models.Dtos.Common;

namespace Esop.Api.Controllers.Admin;

/// <summary>
/// 同步规则管理接口，提供 CRUD 操作同步规则
/// </summary>
[ApiController]
[Route("api/admin/syncrules")]
[ApiExplorerSettings(GroupName = "Admin")]
public class SyncRulesAdminController : ControllerBase
{
    private readonly SqlSugarClient _db;
    private readonly IFileMappingService _mapping;
    public SyncRulesAdminController(SqlSugarClient db, IFileMappingService mapping)
    {
        _db = db; _mapping = mapping;
    }


    /// <summary>
    /// 查询同步规则列表接口，分页返回同步规则信息
    /// </summary>
    /// <param name="pageIndex">页码，默认值为 1</param>
    /// <param name="pageSize">每页数量，默认值为 20，最大不超过 200</param>
    /// <param name="enabled">是否查询启用的规则，默认值为 null，不筛选</param>
    /// <response code="200">PagedResult&lt;RuleListItemDto&gt;</response>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<RuleListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<RuleListItemDto>>> List([FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 20, [FromQuery] bool? enabled = null)
    {
        pageIndex = Math.Max(1, pageIndex); pageSize = Math.Clamp(pageSize, 1, 200);
        var q = _db.Queryable<SyncRuleEntity>().Where(r => !r.IsDeleted);
        if (enabled.HasValue)
            q = q.Where(r => r.IsEnabled == enabled.Value);
        RefAsync<int> total = 0;
        var items = await q.OrderBy(r => r.Priority)
            .Select(r => new RuleListItemDto
            {
                Id = r.Id,
                Name = r.Name,
                Priority = r.Priority,
                Pattern = r.Pattern,
                DeviceGroup = r.DeviceGroup,
                DocTypeGroup = r.DocTypeGroup,
                CodeGroup = r.CodeGroup,
                VersionGroup = r.VersionGroup,
                DocType = r.DocType,
                StaticCode = r.StaticCode,
                StaticVersion = r.StaticVersion,
                EffectiveStart = r.EffectiveStart,
                EffectiveEnd = r.EffectiveEnd,
                IsEnabled = r.IsEnabled
            })
            .ToPageListAsync(pageIndex, pageSize, total);
        return Ok(PagedResult<RuleListItemDto>.From((int)total, pageIndex, pageSize, items));
    }

    /// <summary>
    /// 创建同步规则接口，根据提供的同步规则数据传输对象创建新的同步规则
    /// </summary>
    /// <param name="dto">同步规则数据传输对象，包含同步规则的详细信息</param>
    /// <response code="201">返回创建的同步规则的 Id</response>
    [HttpPost]
    public async Task<ActionResult<long>> Create([FromBody] RuleDto dto)
    {
        var entity = new SyncRuleEntity
        {
            Name = dto.Name,
            Priority = dto.Priority,
            Pattern = dto.Pattern,
            DeviceGroup = dto.DeviceGroup,
            DocTypeGroup = dto.DocTypeGroup,
            CodeGroup = dto.CodeGroup,
            VersionGroup = dto.VersionGroup,
            DocType = dto.DocType,
            StaticCode = dto.StaticCode,
            StaticVersion = dto.StaticVersion,
            EffectiveStart = dto.EffectiveStart,
            EffectiveEnd = dto.EffectiveEnd,
            IsEnabled = dto.IsEnabled,
            IsDeleted = false
        };
        var id = await _db.Insertable(entity).ExecuteReturnIdentityAsync();
        // 创建成功后直接返回新建的 Id，前端可根据需要刷新列表或跳转详情页
        return Created($"/api/admin/syncrules/{id}", id);
    }

    /// <summary>
    /// 更新同步规则接口，根据提供的同步规则数据传输对象更新指定的同步规则
    /// </summary>
    /// <param name="id">同步规则 Id</param>
    /// <param name="dto">同步规则数据传输对象，包含更新后的同步规则信息</param>
    /// <response code="204">更新成功，无返回内容</response>
    [HttpPut("{id}")]
    public async Task<IActionResult> Update([FromRoute] long id, [FromBody] RuleDto dto)
    {
        var update = new SyncRuleEntity
        {
            Id = id,
            Name = dto.Name,
            Priority = dto.Priority,
            Pattern = dto.Pattern,
            DeviceGroup = dto.DeviceGroup,
            DocTypeGroup = dto.DocTypeGroup,
            CodeGroup = dto.CodeGroup,
            VersionGroup = dto.VersionGroup,
            DocType = dto.DocType,
            StaticCode = dto.StaticCode,
            StaticVersion = dto.StaticVersion,
            EffectiveStart = dto.EffectiveStart,
            EffectiveEnd = dto.EffectiveEnd,
            IsEnabled = dto.IsEnabled
        };
        await _db.Updateable(update)
            .UpdateColumns(r => new { r.Name, r.Priority, r.Pattern, r.DeviceGroup, r.DocTypeGroup, r.CodeGroup, r.VersionGroup, r.DocType, r.StaticCode, r.StaticVersion, r.EffectiveStart, r.EffectiveEnd, r.IsEnabled })
            .ExecuteCommandAsync();
        return NoContent();
    }

    /// <summary>
    /// 删除同步规则接口，根据提供的同步规则 Id 逻辑删除指定的同步规则
    /// </summary>
    /// <param name="id">同步规则 Id</param>
    /// <response code="204">删除成功，无返回内容</response>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete([FromRoute] long id)
    {
        await _db.Updateable(new SyncRuleEntity { Id = id, IsDeleted = true })
            .UpdateColumns(r => new { r.IsDeleted })
            .ExecuteCommandAsync();
        return NoContent();
    }

    // ToggleRequest 已定义于 Models/Dtos/Admin/SyncRuleDtos.cs
    /// <summary>
    /// 启用或禁用同步规则接口
    /// </summary>
    /// <param name="req">包含同步规则 Id 列表和操作类型（启用/禁用）的请求对象</param>
    /// <response code="204">操作成功，无返回内容</response>
    [HttpPost("toggle")] // 批量操作，前端可根据需要选择启用或禁用
    public async Task<IActionResult> Toggle([FromBody] ToggleRequest req)
    {
        if (req.Ids.Count == 0) return NoContent();
        await _db.Updateable<SyncRuleEntity>()
            .SetColumns(r => new SyncRuleEntity { IsEnabled = req.IsEnabled })
            .Where(r => req.Ids.Contains(r.Id))
            .ExecuteCommandAsync();
        return NoContent();
    }

    // PreviewRequest/PreviewResponse 已定义于 Models/Dtos/Admin/SyncRuleDtos.cs

    /// <summary>
    /// 预览给定自定义路径映射的设备/单据/版本信息
    /// </summary>
    /// <param name="req">包含自定义路径的请求对象</param>
    /// <response code="200">返回预览结果，包含设备/单据/版本信息</response>
    [HttpPost("preview")]
    public ActionResult<PreviewResponse> Preview([FromBody] PreviewRequest req)
    {
        var res = _mapping.Map(req.Path);
        if (res == null) return new PreviewResponse(null, null, null, null);
        return new PreviewResponse(res.DeviceCode, res.DocType, res.Code, res.Version);
    }
}
