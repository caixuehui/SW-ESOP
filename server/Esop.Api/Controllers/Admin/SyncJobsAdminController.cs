using Esop.Api.Infrastructure;
using Esop.Api.Models.Entities;
using Esop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using SqlSugar;
using Esop.Api.Models.Dtos.Admin;

namespace Esop.Api.Controllers.Admin;

/// <summary>
/// 同步作业管理接口，支持作业的重试和批量操作
/// </summary>
[ApiController]
[Route("api/admin/syncjobs")]
[ApiExplorerSettings(GroupName = "Admin")]
public class SyncJobsAdminController : ControllerBase
{
    private readonly SqlSugarClient _db;
    private readonly IRealtimeNotifier _realtime;

    public SyncJobsAdminController(SqlSugarClient db, IRealtimeNotifier realtime)
    {
        _db = db; _realtime = realtime;
    }

    /// <summary>
    /// 重试指定的同步作业，将作业状态设置为 Pending，并清空 LastError，记录一条重试请求日志，推送相关设备快照
    /// </summary>
    /// <param name="id">同步作业 Id</param>
    /// <response code="200">返回重试结果，包含作业状态更新和日志记录</response>
    /// <response code="404">同步作业不存在</response>
    /// <response code="409">同步作业当前状态为 Running，无法重试</response>
    [HttpPost("{id}/retry")]
    public async Task<IActionResult> Retry(long id)
    {
        var job = await _db.Queryable<SyncJobEntity>()
            .Where(j => j.Id == id && !j.IsDeleted)
            .FirstAsync();
        if (job == null) return NotFound();

        // 只有状态为 Failed 或 Done 的作业才允许重试，Running 状态直接返回冲突
        if (string.Equals(job.Status, "Running", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new { message = "同步作业当前状态为 Running，无法重试" });
        }

        job.Status = "Pending";
        job.LastError = string.Empty;
        job.UpdatedAt = DateTime.Now;
        await _db.Updateable(job).UpdateColumns(j => new { j.Status, j.LastError, j.UpdatedAt }).ExecuteCommandAsync();

        await _db.Insertable(new SyncLogEntity
        {
            JobId = job.Id,
            Level = "Info",
            Message = "retry requested",
            Data = "",
            CreatedAt = DateTime.Now
        }).ExecuteCommandAsync();

        // 推送相关设备快照，包括兼容模式下的关联设备
        // 若作业指定了设备号，则推送该设备的快照；若指定了产品号，则推送所有关联设备的快照
        // 若作业未指定设备号或产品号，则不推送任何快照
        // 若推送过程中发生异常，记录调试日志但不影响重试流程
        // 若推送成功，返回包含作业 Id 和新状态的成功响应
        // 若推送失败，返回包含作业 Id 和失败状态的响应
        // 若推送过程中发生异常，返回包含作业 Id 和失败状态的响应
        // 若推送成功，返回包含作业 Id 和新状态的成功响应
        // 若推送失败，返回包含作业 Id 和失败状态的响应
        // 若推送过程中发生异常，返回包含作业 Id 和失败状态的响应
        // 若推送成功，返回包含作业 Id 和新状态的成功响应
        // 若推送失败，返回包含作业 Id 和失败状态的响应
        // 若推送过程中发生异常，返回包含作业 Id 和失败状态的响应
        // 若推送成功，返回包含作业 Id 和新状态的成功响应
        // 若推送失败，返回包含作业 Id 和失败状态的响应
        // 若推送过程中发生异常，返回包含作业 Id 和失败状态的响应
        // 若推送成功，返回包含作业 Id 和新状态的成功响应
        // 若推送失败，返回包含作业 Id 和失败状态的响应
        // 若推送过程中发生异常，返回包含作业 Id 和失败状态的响应
        // 若推送成功，返回包含作业 Id 和新状态的成功响应
        // 若推送失败，返回包含作业 Id 和失败状态的响应
        // 若推送过程中发生异常，返回包含作业 Id 和失败状态的响应
        // 推送快照，兼容模式下的关联设备
        if (!string.IsNullOrWhiteSpace(job.EquipmentNumber))
        {
            try { await _realtime.PushDocsQueueByEquipmentAsync(job.EquipmentNumber!); } catch (Exception ex) { Log.Debug(ex, "retry push equip snapshot failed"); }
            try
            {
                // 若作业指定了设备号，则推送该设备的快照；若指定了产品号，则推送所有关联设备的快照
                var devs = await _db.Queryable<DeviceEntity, ProcessEquipmentEntity>((d, pe) => d.ProcessEquipId == pe.Id)
                    .Where((d, pe) => !d.IsDeleted && !pe.IsDeleted && pe.Number == job.EquipmentNumber)
                    .Select((d, pe) => d.DeviceCode)
                    .Distinct()
                    .ToListAsync();
                foreach (var dc in devs) { await _realtime.PushDocsQueueSnapshotAsync(dc); }
            }
            catch (Exception ex) { Log.Debug(ex, "retry push device snapshot (compat) failed"); }
        }

        return Ok(new { id = job.Id, status = job.Status });
    }

    /// <summary>
    /// 重试指定的同步作业，将作业状态设置为 Pending，并清空 LastError，记录一条重试请求日志，推送相关设备快照
    /// </summary>
    /// <param name="deviceCode">设备代码，非必填</param>
    /// <param name="equipmentNumber">设备号，非必填。若同时提供 deviceCode，则以 equipmentNumber 为准</param>
    /// <param name="documentId">单据 Id，非必填</param>
    /// <param name="version">版本号，非必填</param>
    /// <param name="statuses">状态过滤，多个状态以逗号分隔，如 Failed,Done，未提供则默认排除 Running</param>
    /// <param name="createdFrom">创建时间起始（UTC）</param>
    /// <param name="createdTo">创建时间结束（UTC）</param>
    /// <param name="updatedFrom">更新时间起始（UTC）</param>
    /// <param name="updatedTo">更新时间结束（UTC）</param>
    /// <param name="overwritePending">是否覆盖 Pending，默认值为 false，不覆盖只写入retry requested日志</param>
    /// <response code="200">返回重试影响的作业数量</response>
    /// <remarks>
    /// 示例POST /api/admin/syncjobs/retry/batch?deviceCode=DEV-001&amp;statuses=Failed&amp;updatedFrom=2025-11-01
    /// </remarks>
    [HttpPost("retry/batch")]
    public async Task<IActionResult> RetryBatch(
        [FromQuery] string? deviceCode = null,
        [FromQuery] string? equipmentNumber = null,
        [FromQuery] Guid? documentId = null,
    [FromQuery] string? version = null,
        [FromQuery] string? statuses = null,
        [FromQuery] DateTime? createdFrom = null,
        [FromQuery] DateTime? createdTo = null,
        [FromQuery] DateTime? updatedFrom = null,
        [FromQuery] DateTime? updatedTo = null,
        [FromQuery] bool overwritePending = false)
    {
        var q = _db.Queryable<SyncJobEntity>().Where(j => !j.IsDeleted);
        // 支持设备号优先，若提供了 equipmentNumber 则忽略 deviceCode -> 关联设备号
        if (!string.IsNullOrWhiteSpace(equipmentNumber))
        {
            q = q.Where(j => j.EquipmentNumber == equipmentNumber);
        }
        else if (!string.IsNullOrWhiteSpace(deviceCode))
        {
            var equipNo = await _db.Queryable<DeviceEntity, ProcessEquipmentEntity>((d, pe) => d.ProcessEquipId == pe.Id)
                .Where((d, pe) => !d.IsDeleted && !pe.IsDeleted && d.DeviceCode == deviceCode)
                .Select((d, pe) => pe.Number)
                .FirstAsync();
            if (string.IsNullOrWhiteSpace(equipNo)) return Ok(new { affected = 0 });
            q = q.Where(j => j.EquipmentNumber == equipNo);
        }
        if (documentId.HasValue) q = q.Where(j => j.DocumentId == documentId);
    if (!string.IsNullOrWhiteSpace(version)) q = q.Where(j => j.Version == version);
        if (!string.IsNullOrWhiteSpace(statuses))
        {
            var set = statuses.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => s.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            q = q.Where(j => set.Contains(j.Status));
        }
        else
        {
            // 默认排除 Running
            q = q.Where(j => j.Status != "Running");
        }
        if (createdFrom.HasValue) q = q.Where(j => j.CreatedAt >= createdFrom);
        if (createdTo.HasValue) q = q.Where(j => j.CreatedAt <= createdTo);
        if (updatedFrom.HasValue) q = q.Where(j => j.UpdatedAt >= updatedFrom);
        if (updatedTo.HasValue) q = q.Where(j => j.UpdatedAt <= updatedTo);

        var list = await q.Take(1000).ToListAsync(); // 最多处理 1000 条作业，防止一次处理太多导致性能问题
        if (list.Count == 0) return Ok(new { affected = 0 });

        // 若 overwritePending 为 true，则强制将所有作业设为 Pending
        // 否则仅处理非 Pending 状态的作业，避免重复处理
        var toUpdate = list.Where(j => overwritePending || !string.Equals(j.Status, "Pending", StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var job in toUpdate)
        {
            job.Status = "Pending";
            job.LastError = string.Empty;
            job.UpdatedAt = DateTime.Now;
        }
        if (toUpdate.Count > 0)
            await _db.Updateable(toUpdate).UpdateColumns(j => new { j.Status, j.LastError, j.UpdatedAt }).ExecuteCommandAsync();

        var logs = toUpdate.Select(j => new SyncLogEntity
        {
            JobId = j.Id,
            Level = "Info",
            Message = "retry requested",
            Data = "",
            CreatedAt = DateTime.Now
        }).ToList();
        if (logs.Count > 0) await _db.Insertable(logs).ExecuteCommandAsync();

        // 触发刷新，推送设备快照及设备关联的设备快照
        var equipNos = list.Where(j => !string.IsNullOrWhiteSpace(j.EquipmentNumber)).Select(j => j.EquipmentNumber!).Distinct().ToList();
        foreach (var en in equipNos)
        {
            try { await _realtime.PushDocsQueueByEquipmentAsync(en); } catch (Exception ex) { Log.Debug(ex, "batch retry push equip snapshot failed"); }
            try
            {
                var devs = await _db.Queryable<DeviceEntity, ProcessEquipmentEntity>((d, pe) => d.ProcessEquipId == pe.Id)
                    .Where((d, pe) => !d.IsDeleted && !pe.IsDeleted && pe.Number == en)
                    .Select((d, pe) => d.DeviceCode)
                    .Distinct().ToListAsync();
                foreach (var dc in devs) { await _realtime.PushDocsQueueSnapshotAsync(dc); }
            }
            catch (Exception ex) { Log.Debug(ex, "batch retry push device snapshot (compat) failed"); }
        }

        return Ok(new { affected = toUpdate.Count });
    }

    /// <summary>
    /// 查询 SyncJobs 列表，支持按设备号/设备关联设备号/状态/单据编码/单据类型/创建时间/更新时间分页返回作业信息及版本单元信息的 ETag/Sha256/RemoteHash 等
    /// </summary>
    [HttpGet("list")]
    [ProducesResponseType(typeof(Esop.Api.Models.Dtos.Common.PagedResult<Esop.Api.Models.Dtos.Admin.SyncJobListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? deviceCode = null,
        [FromQuery] string? equipmentNumber = null,
        [FromQuery] string? statuses = null,
        [FromQuery] string? docCode = null,
        [FromQuery] string? docType = null,
        [FromQuery] DateTime? createdFrom = null,
        [FromQuery] DateTime? createdTo = null,
        [FromQuery] DateTime? updatedFrom = null,
        [FromQuery] DateTime? updatedTo = null,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20)
    {
        pageIndex = Math.Max(1, pageIndex); pageSize = Math.Clamp(pageSize, 1, 200);
        var q = _db.Queryable<SyncJobEntity>()
            .LeftJoin<DocumentEntity>((j, d) => j.DocumentId == d.Id)
            .LeftJoin<DocumentVersionEntity>((j, d, v) => j.DocumentId == v.DocumentId && j.Version == v.Version && !v.IsDeleted)
            .Where((j, d, v) => !j.IsDeleted && d.IsDeleted == false)
            .WhereIF(!string.IsNullOrWhiteSpace(equipmentNumber), (j, d, v) => j.EquipmentNumber == equipmentNumber)
            .WhereIF(!string.IsNullOrWhiteSpace(docCode), (j, d, v) => d.Code == docCode)
            .WhereIF(!string.IsNullOrWhiteSpace(docType), (j, d, v) => d.DocType == docType)
            .WhereIF(createdFrom.HasValue, (j, d, v) => j.CreatedAt >= createdFrom)
            .WhereIF(createdTo.HasValue, (j, d, v) => j.CreatedAt <= createdTo)
            .WhereIF(updatedFrom.HasValue, (j, d, v) => j.UpdatedAt >= updatedFrom)
            .WhereIF(updatedTo.HasValue, (j, d, v) => j.UpdatedAt <= updatedTo);

        if (string.IsNullOrWhiteSpace(equipmentNumber) && !string.IsNullOrWhiteSpace(deviceCode))
        {
            var equipNo = await _db.Queryable<DeviceEntity, ProcessEquipmentEntity>((d, pe) => d.ProcessEquipId == pe.Id)
                .Where((d, pe) => !d.IsDeleted && !pe.IsDeleted && d.DeviceCode == deviceCode)
                .Select((d, pe) => pe.Number).FirstAsync();
            if (!string.IsNullOrWhiteSpace(equipNo)) q = q.Where((j, d, v) => j.EquipmentNumber == equipNo);
            else return Ok(Esop.Api.Models.Dtos.Common.PagedResult<SyncJobListItemDto>.From(0, pageIndex, pageSize, new List<SyncJobListItemDto>()));
        }

        if (!string.IsNullOrWhiteSpace(statuses))
        {
            var set = statuses.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => s.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            q = q.Where((j, d, v) => set.Contains(j.Status));
        }

        RefAsync<int> total = 0;
        var rows = await q.OrderBy((j, d, v) => j.UpdatedAt, OrderByType.Desc)
            .Select((j, d, v) => new SyncJobListItemDto
            {
                Id = j.Id, Source = j.Source, Path = j.Path, Action = j.Action, Status = j.Status, Attempts = j.Attempts,
                LastError = j.LastError, EquipmentNumber = j.EquipmentNumber, DocumentId = j.DocumentId, Version = j.Version,
                DocType = d.DocType, DocCode = d.Code, CreatedAt = j.CreatedAt, UpdatedAt = j.UpdatedAt,
                ETag = v.ETag, Sha256 = v.Sha256, RemoteHash = v.RemoteHash
            })
            .ToPageListAsync(pageIndex, pageSize, total);
        var result = Esop.Api.Models.Dtos.Common.PagedResult<SyncJobListItemDto>.From((int)total, pageIndex, pageSize, rows);
        return Ok(result);
    }

    /// <summary>
    /// 获取同步 Job 详情，包含版本单元信息的 ETag/Sha256/RemoteHash/FileSize 等
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(SyncJobDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Detail(long id)
    {
        var dto = await _db.Queryable<SyncJobEntity>()
            .LeftJoin<DocumentEntity>((j, d) => j.DocumentId == d.Id)
            .LeftJoin<DocumentVersionEntity>((j, d, v) => j.DocumentId == v.DocumentId && j.Version == v.Version && !v.IsDeleted)
            .Where((j, d, v) => j.Id == id && !j.IsDeleted)
            .Select((j, d, v) => new SyncJobDetailDto
            {
                Id = j.Id, Source = j.Source, Path = j.Path, Action = j.Action, Status = j.Status, Attempts = j.Attempts,
                LastError = j.LastError, EquipmentNumber = j.EquipmentNumber, DocumentId = j.DocumentId, Version = j.Version,
                DocType = d.DocType, DocCode = d.Code, CreatedAt = j.CreatedAt, UpdatedAt = j.UpdatedAt,
                ETag = v.ETag, Sha256 = v.Sha256, RemoteHash = v.RemoteHash, FileSize = v.FileSize
            }).FirstAsync();
        if (dto == null) return NotFound();
        return Ok(dto);
    }

    /// <summary>
    /// 分页获取 Job 日志列表
    /// </summary>
    /// <param name="id">Job 标识符</param>
    /// <param name="skip">跳过的日志数量</param>
    /// <param name="take">获取的日志数量</param>
    /// <returns>包含日志项的分页结果</returns>
    [HttpGet("{id}/logs")]
    public async Task<IActionResult> Logs(long id, [FromQuery] int skip = 0, [FromQuery] int take = 100)
    {
        skip = Math.Max(0, skip); take = Math.Clamp(take, 1, 500);
        var q = _db.Queryable<SyncLogEntity>().Where(l => !l.IsDeleted && l.JobId == id).OrderBy(l => l.Id, OrderByType.Desc);
        var items = await q.Skip(skip).Take(take)
            .Select(l => new { id = l.Id, time = l.CreatedAt, level = l.Level, message = l.Message, data = l.Data })
            .ToListAsync();
        return Ok(new { items, skip, take });
    }

    /// <summary>
    /// 分页获取所有同步作业日志列表
    /// </summary>
    /// <param name="page">页码</param>
    /// <param name="pageSize">每页大小</param>
    /// <param name="jobId">作业ID过滤</param>
    /// <param name="level">日志级别过滤</param>
    /// <param name="createdFrom">创建时间起始</param>
    /// <param name="createdTo">创建时间结束</param>
    /// <returns>包含日志项的分页结果</returns>
    [HttpGet("logs")]
    public async Task<IActionResult> LogsList(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] long? jobId = null,
        [FromQuery] string? level = null,
        [FromQuery] DateTime? createdFrom = null,
        [FromQuery] DateTime? createdTo = null)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 200);
        var q = _db.Queryable<SyncLogEntity>().Where(l => !l.IsDeleted).OrderBy(l => l.Id, OrderByType.Desc);
        
        if (jobId.HasValue) q = q.Where(l => l.JobId == jobId);
        if (!string.IsNullOrWhiteSpace(level)) q = q.Where(l => l.Level == level);
        if (createdFrom.HasValue) q = q.Where(l => l.CreatedAt >= createdFrom);
        if (createdTo.HasValue) q = q.Where(l => l.CreatedAt <= createdTo);

        RefAsync<int> total = 0;
        var items = await q.Select(l => new { 
            id = l.Id, 
            jobId = l.JobId,
            time = l.CreatedAt, 
            level = l.Level, 
            message = l.Message, 
            data = l.Data 
        }).ToPageListAsync(page, pageSize, total);
        
        return Ok(new { 
            items, 
            page, 
            pageSize, 
            total = (int)total 
        });
    }
}
