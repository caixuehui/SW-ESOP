using Esop.Api.Models.Dtos;
using Esop.Api.Models.Dtos.Admin;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Models.Entities;
using Esop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;
using System.Linq;
using System.Text.Json;

namespace Esop.Api.Controllers.Admin;

/// <summary>
/// 工单管理（Admin）：支持创建/更新/删除工单，以及工单与文档的关联/取消关联，并联动推送到对应设备。
/// </summary>
[ApiController]
[Route("api/admin/workorders")]
[ApiExplorerSettings(GroupName = "Admin")]
public class WorkOrdersAdminController : ControllerBase
{
    private readonly SqlSugarClient _db;
    private readonly IRealtimeNotifier _realtime;

     private readonly ILogger<WorkOrdersAdminController> _logger;

    public WorkOrdersAdminController(SqlSugarClient db, IRealtimeNotifier realtime, ILogger<WorkOrdersAdminController> logger)
    {
        _db = db;
        _realtime = realtime;
        _logger = logger;
    }

    private string? TryAdmin() => Request.Headers.TryGetValue("X-Admin-User", out var v) ? v.ToString() : null;

    private ActionResult? RequireAdmin()
    {
        var u = TryAdmin();
        return string.IsNullOrWhiteSpace(u) ? BadRequest(new { message = "X-Admin-User header required" }) : null;
    }

    private async Task<(Guid? ProcessEquipmentId, string? EquipmentNumber, string? ErrorMessage)> ResolveProcessEquipmentAsync(
        Guid? processEquipmentId,
        string? equipmentNumber,
        string? deviceCode,
        string? currentEquipmentNumber = null)
    {
        Guid? resolvedId = null;
        string? resolvedNumber = null;

        if (!string.IsNullOrWhiteSpace(currentEquipmentNumber))
        {
            var existing = await _db.Queryable<ProcessEquipmentEntity>()
                .Where(pe => pe.Number == currentEquipmentNumber && !pe.IsDeleted)
                .Select(pe => new { pe.Id, pe.Number })
                .FirstAsync();
            if (existing != null)
            {
                resolvedId = existing.Id;
                resolvedNumber = existing.Number;
            }
            else
            {
                resolvedNumber = currentEquipmentNumber;
            }
        }

        if (processEquipmentId.HasValue)
        {
            var equip = await _db.Queryable<ProcessEquipmentEntity>()
                .Where(pe => pe.Id == processEquipmentId.Value && !pe.IsDeleted)
                .Select(pe => new { pe.Id, pe.Number })
                .FirstAsync();
            if (equip == null) return (null, null, "工序设备不存在");
            resolvedId = equip.Id;
            resolvedNumber = equip.Number;
        }

        if (!string.IsNullOrWhiteSpace(equipmentNumber))
        {
            var equip = await _db.Queryable<ProcessEquipmentEntity>()
                .Where(pe => pe.Number == equipmentNumber && !pe.IsDeleted)
                .Select(pe => new { pe.Id, pe.Number })
                .FirstAsync();
            if (equip == null) return (null, null, $"工序设备不存在: {equipmentNumber}");
            if (resolvedId.HasValue && resolvedId.Value != equip.Id) return (null, null, "工序设备参数不一致");
            resolvedId = equip.Id;
            resolvedNumber = equip.Number;
        }

        if (!string.IsNullOrWhiteSpace(deviceCode))
        {
            var devEquipId = await _db.Queryable<DeviceEntity>()
                .Where(d => d.DeviceCode == deviceCode && !d.IsDeleted)
                .Select(d => d.ProcessEquipId)
                .FirstAsync();
            if (devEquipId == null) return (null, null, $"终端设备不存在: {deviceCode}");
            if (devEquipId == Guid.Empty) return (null, null, $"终端设备未绑定工序设备: {deviceCode}");
            var equip = await _db.Queryable<ProcessEquipmentEntity>()
                .Where(pe => pe.Id == devEquipId && !pe.IsDeleted)
                .Select(pe => new { pe.Id, pe.Number })
                .FirstAsync();
            if (equip == null) return (null, null, $"终端设备关联的工序设备不存在: {deviceCode}");
            if (resolvedId.HasValue && resolvedId.Value != equip.Id) return (null, null, "终端所属工序设备与已选择的不一致");
            resolvedId = equip.Id;
            resolvedNumber = equip.Number;
        }

        return (resolvedId, resolvedNumber, null);
    }

    private Task<List<WorkOrderDocumentAdminItem>> LoadDocumentsAsync(Guid workOrderId)
    {
        return _db.Queryable<WorkOrderDocumentEntity>()
            .LeftJoin<DocumentEntity>((link, doc) => link.DocumentId == doc.Id)
            .Where((link, doc) => link.WorkOrderId == workOrderId && !link.IsDeleted)
            .OrderBy((link, doc) => link.CreatedAt, OrderByType.Desc)
            .Select((link, doc) => new WorkOrderDocumentAdminItem
            {
                DocumentId = link.DocumentId,
                DocType = link.DocType,
                DocumentCode = SqlFunc.IsNull(doc.Code, string.Empty)!,
                DocumentName = SqlFunc.IsNull(doc.Name, string.Empty)!,
                VersionRequired = link.VersionRequired,
                CurrentVersion = SqlFunc.IsNull(doc.CurrentVersion, string.Empty)!,
                Status = SqlFunc.IsNull(doc.Status, string.Empty)!,
                Remark = doc.Remark,
                LinkedAt = link.CreatedAt,
                LinkedBy = link.CreatedBy
            })
            .ToListAsync();
    }

    /// <summary>
    /// 工单分页列表（管理端）。支持按编号、排产时间范围、产品信息、生产状态筛选。
    /// </summary>
    [HttpGet("list")]
    [ProducesResponseType(typeof(PagedResult<WorkOrderAdminBrief>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<WorkOrderAdminBrief>>> List(
        [FromQuery] string? code = null,
        [FromQuery] DateTime? scheduleFrom = null,
        [FromQuery] DateTime? scheduleTo = null,
        [FromQuery] string? productCode = null,
        [FromQuery] string? productName = null,
        [FromQuery] string? productModel = null,
        [FromQuery] string? moldModel = null,
        [FromQuery] string? status = null,
        [FromQuery] string? orderStatus = null,
        [FromQuery] string? processType = null,
        [FromQuery] Guid? processEquipmentId = null,
        [FromQuery] string? equipmentNumber = null,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20)
    {
        pageIndex = Math.Max(1, pageIndex); pageSize = Math.Clamp(pageSize, 1, 200);
        var q = _db.Queryable<WorkOrderEntity>()
            .LeftJoin<ProcessEquipmentEntity>((wo, pe) => wo.EquipmentNumber == pe.Number && !pe.IsDeleted)
            .Where((wo, pe) => !wo.IsDeleted);

        if (!string.IsNullOrWhiteSpace(code))
        {
            var kw = code.Trim();
            q = q.Where((wo, pe) => wo.Code.Contains(kw));
        }
        if (scheduleFrom.HasValue) q = q.Where((wo, pe) => wo.ScheduleTime >= scheduleFrom.Value);
        if (scheduleTo.HasValue) q = q.Where((wo, pe) => wo.ScheduleTime <= scheduleTo.Value);
        if (!string.IsNullOrWhiteSpace(productCode))
        {
            var kw = productCode.Trim();
            q = q.Where((wo, pe) => wo.ProductCode.Contains(kw));
        }
        if (!string.IsNullOrWhiteSpace(productName))
        {
            var kw = productName.Trim();
            q = q.Where((wo, pe) => wo.ProductName.Contains(kw));
        }
        if (!string.IsNullOrWhiteSpace(productModel))
        {
            var kw = productModel.Trim();
            q = q.Where((wo, pe) => wo.ProductModel != null && wo.ProductModel.Contains(kw));
        }
        if (!string.IsNullOrWhiteSpace(moldModel))
        {
            var kw = moldModel.Trim();
            q = q.Where((wo, pe) => wo.MoldModel != null && wo.MoldModel.Contains(kw));
        }
        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = status.Trim();
            q = q.Where((wo, pe) => wo.Status == normalized);
        }
        if (!string.IsNullOrWhiteSpace(orderStatus))
        {
            var normalized = orderStatus.Trim().ToUpperInvariant();
            if (normalized is "NORMAL" or "ENABLED" or "正常")
            {
                q = q.Where((wo, pe) => wo.IsEnabled);
            }
            else if (normalized is "DISABLED" or "停用")
            {
                q = q.Where((wo, pe) => !wo.IsEnabled);
            }
            else if (normalized is "PAUSED" or "暂停")
            {
                q = q.Where((wo, pe) => wo.Status == "Paused");
            }
            else if (normalized is "DONE" or "COMPLETED" or "已完成")
            {
                q = q.Where((wo, pe) => wo.Status == "Done" || wo.Status == "Completed");
            }
        }
        if (!string.IsNullOrWhiteSpace(processType))
        {
            var kw = processType.Trim();
            q = q.Where((wo, pe) => pe.ProcessType == kw);
        }
        if (processEquipmentId.HasValue)
        {
            q = q.Where((wo, pe) => pe.Id == processEquipmentId.Value);
        }
        if (!string.IsNullOrWhiteSpace(equipmentNumber))
        {
            var kw = equipmentNumber.Trim();
            q = q.Where((wo, pe) => wo.EquipmentNumber == kw);
        }

        RefAsync<int> total = 0;
        var rows = await q.OrderBy((wo, pe) => wo.ScheduleTime, OrderByType.Desc)
            .OrderBy((wo, pe) => wo.CreatedAt, OrderByType.Desc)
            .Select((wo, pe) => new WorkOrderAdminBrief
            {
                Id = wo.Id,
                Code = wo.Code,
                ScheduleTime = wo.ScheduleTime,
                ProductCode = wo.ProductCode,
                ProductName = wo.ProductName,
                ProductModel = wo.ProductModel,
                MoldModel = wo.MoldModel,
                PlanQty = wo.PlanQty,
                ProducedQty = wo.ProducedQty,
                Status = wo.Status,
                EquipmentNumber = wo.EquipmentNumber,
                ProcessEquipmentId = pe.Id,
                ProcessType = pe.ProcessType,
                EquipmentName = pe.Name,
                Remark = wo.Remark,
                IsEnabled = wo.IsEnabled,
                DocumentCount = SqlFunc.Subqueryable<WorkOrderDocumentEntity>()
                    .Where(d => d.WorkOrderId == wo.Id && !d.IsDeleted)
                    .Count(),
                CreatedBy = wo.CreatedBy,
                CreatedAt = wo.CreatedAt,
                UpdatedBy = wo.UpdatedBy,
                UpdatedAt = wo.UpdatedAt
            })
            .ToPageListAsync(pageIndex, pageSize, total);
        return Ok(PagedResult<WorkOrderAdminBrief>.From((int)total, pageIndex, pageSize, rows));
    }

    /// <summary>
    /// 获取单个工单详情及关联文档列表。
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(WorkOrderAdminDetail), StatusCodes.Status200OK)]
    public async Task<ActionResult<WorkOrderAdminDetail>> Get([FromRoute] Guid id)
    {
        var detail = await _db.Queryable<WorkOrderEntity>()
            .Where(wo => wo.Id == id && !wo.IsDeleted)
            .Select(wo => new WorkOrderAdminDetail
            {
                Id = wo.Id,
                Code = wo.Code,
                ScheduleTime = wo.ScheduleTime,
                ProductCode = wo.ProductCode,
                ProductName = wo.ProductName,
                ProductModel = wo.ProductModel,
                MoldModel = wo.MoldModel,
                PlanQty = wo.PlanQty,
                ProducedQty = wo.ProducedQty,
                Status = wo.Status,
                IsEnabled = wo.IsEnabled,
                Remark = wo.Remark,
                EquipmentNumber = wo.EquipmentNumber,
                CreatedBy = wo.CreatedBy,
                CreatedAt = wo.CreatedAt,
                UpdatedBy = wo.UpdatedBy,
                UpdatedAt = wo.UpdatedAt
            })
            .FirstAsync();
        if (detail == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(detail.EquipmentNumber))
        {
            var equipment = await _db.Queryable<ProcessEquipmentEntity>()
                .Where(pe => pe.Number == detail.EquipmentNumber && !pe.IsDeleted)
                .Select(pe => new
                {
                    pe.Id,
                    pe.ProcessType,
                    pe.Name,
                    pe.IsBound
                })
                .FirstAsync();
            if (equipment != null)
            {
                detail.ProcessEquipmentId = equipment.Id;
                detail.ProcessType = equipment.ProcessType;
                detail.ProcessEquipmentName = equipment.Name;
                detail.EquipmentBound = equipment.IsBound;
            }
        }
        detail.Documents = await LoadDocumentsAsync(id);
        return Ok(detail);
    }

    /// <summary>
    /// 获取工单关联文档（弹窗使用）。
    /// </summary>
    [HttpGet("{id}/documents")]
    [ProducesResponseType(typeof(List<WorkOrderDocumentAdminItem>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<WorkOrderDocumentAdminItem>>> Documents([FromRoute] Guid id)
    {
        var exists = await _db.Queryable<WorkOrderEntity>()
            .Where(w => w.Id == id && !w.IsDeleted)
            .AnyAsync();
        if (!exists) return NotFound();
        var docs = await LoadDocumentsAsync(id);
        return Ok(docs);
    }

    /// <summary>
    /// 查看工单绑定的工序设备下的终端信息（注册时间降序）。
    /// </summary>
    [HttpGet("{id}/devices-binding")]
    [ProducesResponseType(typeof(List<WorkOrderDevicesBrief>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<WorkOrderDevicesBrief>>> DevicesBinding([FromRoute] Guid id)
    {
        var wo = await _db.Queryable<WorkOrderEntity>().Where(w => w.Id == id && !w.IsDeleted).FirstAsync();
        if (wo == null) return NotFound();
        if (string.IsNullOrWhiteSpace(wo.EquipmentNumber)) return Ok(new List<WorkOrderDevicesBrief>());

        var list = await _db.Queryable<ProcessEquipmentEntity, DeviceEntity>((pe, d) => pe.Id == d.ProcessEquipId)
            .Where((pe, d) => !pe.IsDeleted && !d.IsDeleted && pe.Number == wo.EquipmentNumber)
            .OrderBy((pe, d) => d.RegisteredAt, OrderByType.Desc)
            .Select((pe, d) => new WorkOrderDevicesBrief
            {
                ProcessType = pe.ProcessType,
                EquipmentNumber = pe.Number,
                EquipmentName = pe.Name,
                DeviceId = d.Id,
                DeviceCode = d.DeviceCode,
                DeviceName = d.DeviceName,
                TerminalIp = d.TerminalIp,
                MacAddress = d.MacAddress,
                Status = d.Status,
                IsEnabled = d.IsEnabled,
                RegisteredAt = d.RegisteredAt,
                LastSeenAt = d.LastSeenAt,
                EquipmentBound = pe.IsBound
            })
            .ToListAsync();
        return Ok(list);
    }

    /// <summary>
    /// 新建工单。
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Guid>> Create([FromBody] WorkOrderCreateDto dto)
    {
        _logger.LogInformation("开始新建工单请求: {Code}", JsonSerializer.Serialize(dto));

        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin();
        if (adminUser == null) return Unauthorized();

        if (string.IsNullOrWhiteSpace(dto.Code)) return BadRequest(new { message = "工单编号必填" });
        if (dto.ScheduleTime == default) return BadRequest(new { message = "排产时间必填" });
        if (string.IsNullOrWhiteSpace(dto.ProductCode)) return BadRequest(new { message = "产品编码必填" });
        if (string.IsNullOrWhiteSpace(dto.ProductName)) return BadRequest(new { message = "产品名称必填" });
        if (dto.PlanQty < 0) return BadRequest(new { message = "计划产量需大于等于 0" });
        if (!Esop.Api.Models.Constants.WorkOrderStatus.IsValid(dto.Status))
            return BadRequest(new { message = $"Invalid status '{dto.Status}'. Allowed: {string.Join('/', Esop.Api.Models.Constants.WorkOrderStatus.All)}" });

        dto.Code = dto.Code.Trim();
        dto.ProductCode = dto.ProductCode.Trim();
        dto.ProductName = dto.ProductName.Trim();
    dto.ProductModel = string.IsNullOrWhiteSpace(dto.ProductModel) ? string.Empty : dto.ProductModel.Trim();
    dto.MoldModel = string.IsNullOrWhiteSpace(dto.MoldModel) ? string.Empty : dto.MoldModel.Trim();
        dto.Remark = string.IsNullOrWhiteSpace(dto.Remark) ? null : dto.Remark.Trim();

        var exists = await _db.Queryable<WorkOrderEntity>()
            .Where(w => w.Code == dto.Code && !w.IsDeleted)
            .AnyAsync();
        if (exists) return Conflict(new { message = $"工单编号已存在: {dto.Code}" });

        var (_, resolvedEquipNumber, equipError) = await ResolveProcessEquipmentAsync(
            dto.ProcessEquipmentId,
            dto.EquipmentNumber,
            dto.DeviceCode);
        if (!string.IsNullOrWhiteSpace(equipError)) return BadRequest(new { message = equipError });

        var docRows = new List<WorkOrderDocumentEntity>();
        var versionRows = new List<WorkOrderVersionEntity>();
        var now = DateTime.Now;
        var id = Guid.NewGuid();

        if (dto.Documents != null && dto.Documents.Count > 0)
        {
            var distinct = dto.Documents.GroupBy(x => x.DocumentId).Select(g => g.First()).ToList();
            var docIds = distinct.Select(x => x.DocumentId).ToList();
            var docs = await _db.Queryable<DocumentEntity>()
                .Where(d => docIds.Contains(d.Id) && !d.IsDeleted && d.IsEnabled)
                .Select(d => new { d.Id, d.DocType, d.CurrentVersion })
                .ToListAsync();
            if (docs.Count != distinct.Count)
            {
                var missing = docIds.Except(docs.Select(d => d.Id)).ToList();
                return BadRequest(new { message = "部分文档不存在或已停用", documentIds = missing });
            }
            var docMap = docs.ToDictionary(d => d.Id, d => d);

            var typeCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var link in distinct)
            {
                var info = docMap[link.DocumentId];
                var docTypeKey = info.DocType;
                typeCounts[docTypeKey] = typeCounts.TryGetValue(docTypeKey, out var c) ? c + 1 : 1;
            }
            var duplicates = typeCounts.Where(kv => kv.Value > 1).Select(kv => kv.Key).ToList();
            if (duplicates.Count > 0)
            {
                return Conflict(new { message = "同一文档类型仅能选择一份", docTypes = duplicates });
            }

            foreach (var link in distinct)
            {
                var info = docMap[link.DocumentId];
                var targetVersion = string.IsNullOrWhiteSpace(link.VersionRequired)
                    ? info.CurrentVersion
                    : link.VersionRequired!.Trim();
                if (string.IsNullOrWhiteSpace(targetVersion))
                {
                    return BadRequest(new { message = "目标版本不能为空", documentId = link.DocumentId });
                }
                if (!string.IsNullOrWhiteSpace(link.VersionRequired))
                {
                    var existsVersion = await _db.Queryable<DocumentVersionEntity>()
                        .Where(v => v.DocumentId == link.DocumentId && v.Version == targetVersion && !v.IsDeleted)
                        .AnyAsync();
                    if (!existsVersion)
                    {
                        return BadRequest(new { message = $"文档版本不存在: {targetVersion}", documentId = link.DocumentId });
                    }
                }

                docRows.Add(new WorkOrderDocumentEntity
                {
                    WorkOrderId = id,
                    DocumentId = link.DocumentId,
                    DocType = info.DocType,
                    VersionRequired = targetVersion,
                    IsDeleted = false,
                    CreatedAt = now,
                    CreatedBy = adminUser
                });

                versionRows.Add(new WorkOrderVersionEntity
                {
                    Id = Guid.NewGuid(),
                    WorkOrderId = id,
                    DocumentId = link.DocumentId,
                    OldVersion = null,
                    NewVersion = targetVersion,
                    Reason = "Create",
                    ChangedBy = adminUser,
                    ChangedAt = now,
                    IsDeleted = false
                });
            }
        }

        var workOrder = new WorkOrderEntity
        {
            Id = id,
            Code = dto.Code,
            ScheduleTime = dto.ScheduleTime,
            ProductCode = dto.ProductCode,
            ProductName = dto.ProductName,
            ProductModel = string.IsNullOrWhiteSpace(dto.ProductModel) ? string.Empty : dto.ProductModel.Trim(),
            MoldModel = string.IsNullOrWhiteSpace(dto.MoldModel) ? string.Empty : dto.MoldModel.Trim(),
            PlanQty = dto.PlanQty,
            ProducedQty = 0,
            Status = dto.Status,
            EquipmentNumber = resolvedEquipNumber ?? string.Empty,
            IsEnabled = dto.IsEnabled,
            IsDeleted = false,
            Remark = dto.Remark,
            CreatedAt = now,
            CreatedBy = adminUser,
            UpdatedAt = now,
            UpdatedBy = adminUser
        };



        _db.Ado.BeginTran();
        try
        {
            await _db.Insertable(workOrder).ExecuteCommandAsync();
            if (docRows.Count > 0)
            {
                await _db.Insertable(docRows).ExecuteCommandAsync();
            }
            if (versionRows.Count > 0)
            {
                await _db.Insertable(versionRows).ExecuteCommandAsync();
            }
            _db.Ado.CommitTran();
        }
        catch
        {
            if (_db.Ado?.Transaction != null)
            {
                _db.Ado.RollbackTran();
            }
            throw;
        }

        if (!string.IsNullOrWhiteSpace(dto.DeviceCode))
        {
            //推送工单信息到指定的ESOP终端
            await _realtime.PushWorkOrdersSnapshotAsync(dto.DeviceCode);

             _logger.LogInformation("已推送工单信息到指定的ESOP终端: {DeviceCode}", dto.DeviceCode);
            //推送文档队列到指定的ESOP终端
            await _realtime.PushDocsQueueSnapshotAsync(dto.DeviceCode);

            _logger.LogInformation("已推送文档队列到指定的ESOP终端: {DeviceCode}", dto.DeviceCode);
        }

        if (!string.IsNullOrWhiteSpace(resolvedEquipNumber))
        {
            // 推送工单信息到关联该工序设备的所有终端
            await _realtime.PushWorkOrdersSnapshotByEquipmentAsync(resolvedEquipNumber!);
             _logger.LogInformation("已推送工单信息到关联该工序设备的所有终端: {EquipmentNumber}", resolvedEquipNumber);
            // 推送文档队列到关联该工序设备的所有终端
            await _realtime.PushDocsQueueByEquipmentAsync(resolvedEquipNumber!);
             _logger.LogInformation("已推送文档队列到关联该工序设备的所有终端: {EquipmentNumber}", resolvedEquipNumber);
        }

        _logger.LogInformation("结束新建工单请求: {Code}", dto.Code);
        return Created($"/api/workorders/{id}", id);
    }

    /// <summary>
    /// 更新工单基础信息（排程时间/计划量/生产量/状态）。
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] WorkOrderUpdateDto dto)
    {
        _logger.LogInformation("开始更新工单请求: {Id} 参数{dto}", id, JsonSerializer.Serialize(dto));
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin();
        if (adminUser == null) return Unauthorized();

        var entity = await _db.Queryable<WorkOrderEntity>()
            .Where(w => w.Id == id && !w.IsDeleted)
            .FirstAsync();
        if (entity == null) return NotFound();

        var changed = false;
        var equipmentChanged = false;
        var oldEquipmentNumber = entity.EquipmentNumber;

        if (dto.ScheduleTime.HasValue && dto.ScheduleTime.Value != entity.ScheduleTime)
        {
            entity.ScheduleTime = dto.ScheduleTime.Value;
            changed = true;
        }
        if (dto.PlanQty.HasValue)
        {
            if (dto.PlanQty.Value < 0) return BadRequest(new { message = "计划产量需大于等于 0" });
            entity.PlanQty = dto.PlanQty.Value;
            changed = true;
        }
        if (dto.ProducedQty.HasValue)
        {
            if (dto.ProducedQty.Value < 0) return BadRequest(new { message = "已生产数量需大于等于 0" });
            entity.ProducedQty = dto.ProducedQty.Value;
            changed = true;
        }
        if (!string.IsNullOrWhiteSpace(dto.Status))
        {
            if (!Esop.Api.Models.Constants.WorkOrderStatus.IsValid(dto.Status))
                return BadRequest(new { message = $"Invalid status '{dto.Status}'. Allowed: {string.Join('/', Esop.Api.Models.Constants.WorkOrderStatus.All)}" });
            if (!string.Equals(entity.Status, dto.Status, StringComparison.Ordinal))
            {
                entity.Status = dto.Status!;
                changed = true;
            }
        }
        if (!string.IsNullOrWhiteSpace(dto.ProductCode))
        {
            var trimmed = dto.ProductCode.Trim();
            if (!string.Equals(entity.ProductCode, trimmed, StringComparison.Ordinal))
            {
                entity.ProductCode = trimmed;
                changed = true;
            }
        }
        if (!string.IsNullOrWhiteSpace(dto.ProductName))
        {
            var trimmed = dto.ProductName.Trim();
            if (!string.Equals(entity.ProductName, trimmed, StringComparison.Ordinal))
            {
                entity.ProductName = trimmed;
                changed = true;
            }
        }
        if (dto.ProductModel != null)
        {
            var trimmed = string.IsNullOrWhiteSpace(dto.ProductModel) ? string.Empty : dto.ProductModel.Trim();
            if (!string.Equals(entity.ProductModel, trimmed, StringComparison.Ordinal))
            {
                entity.ProductModel = trimmed;
                changed = true;
            }
        }
        if (dto.MoldModel != null)
        {
            var trimmed = string.IsNullOrWhiteSpace(dto.MoldModel) ? string.Empty : dto.MoldModel.Trim();
            if (!string.Equals(entity.MoldModel, trimmed, StringComparison.Ordinal))
            {
                entity.MoldModel = trimmed;
                changed = true;
            }
        }
        if (dto.IsEnabled.HasValue && dto.IsEnabled.Value != entity.IsEnabled)
        {
            entity.IsEnabled = dto.IsEnabled.Value;
            changed = true;
        }
        if (dto.Remark != null)
        {
            var trimmed = string.IsNullOrWhiteSpace(dto.Remark) ? null : dto.Remark.Trim();
            if (!string.Equals(entity.Remark, trimmed, StringComparison.Ordinal))
            {
                entity.Remark = trimmed;
                changed = true;
            }
        }

        if (dto.ProcessEquipmentId.HasValue || !string.IsNullOrWhiteSpace(dto.EquipmentNumber) || !string.IsNullOrWhiteSpace(dto.DeviceCode))
        {
            var (_, resolvedEquipNumber, equipError) = await ResolveProcessEquipmentAsync(
                dto.ProcessEquipmentId,
                dto.EquipmentNumber,
                dto.DeviceCode,
                entity.EquipmentNumber);
            if (!string.IsNullOrWhiteSpace(equipError)) return BadRequest(new { message = equipError });
            if (resolvedEquipNumber != null && !string.Equals(resolvedEquipNumber, entity.EquipmentNumber, StringComparison.Ordinal))
            {
                entity.EquipmentNumber = resolvedEquipNumber;
                changed = true;
                equipmentChanged = true;
            }
        }

        if (!changed) return NoContent();

        entity.UpdatedAt = DateTime.Now;
        entity.UpdatedBy = adminUser;
        await _db.Updateable(entity).ExecuteCommandAsync();

        var targetEquipment = entity.EquipmentNumber;
        if (!string.IsNullOrWhiteSpace(targetEquipment))
        {
            await _realtime.PushWorkOrdersSnapshotByEquipmentAsync(targetEquipment!);
            _logger.LogInformation("已推送工单信息到关联该工序设备的所有终端: {EquipmentNumber}", targetEquipment);
            await _realtime.PushDocsQueueByEquipmentAsync(targetEquipment!);
            _logger.LogInformation("已推送文档队列到关联该工序设备的所有终端: {EquipmentNumber}", targetEquipment);
        }
        if (equipmentChanged && !string.IsNullOrWhiteSpace(oldEquipmentNumber) && !string.Equals(oldEquipmentNumber, targetEquipment, StringComparison.Ordinal))
        {
            await _realtime.PushWorkOrdersSnapshotByEquipmentAsync(oldEquipmentNumber!);
            _logger.LogInformation("已推送工单信息到关联该工序设备的所有终端: {EquipmentNumber}", oldEquipmentNumber);
            await _realtime.PushDocsQueueByEquipmentAsync(oldEquipmentNumber!);
            _logger.LogInformation("已推送文档队列到关联该工序设备的所有终端: {EquipmentNumber}", oldEquipmentNumber);
        }
        _logger.LogInformation("结束更新工单请求: {Id}", id);
        return NoContent();
    }

    /// <summary>
    /// 软删除工单。
    /// <param name="id">工单 Id</param>
    /// <response code="204">已删除</response>
    /// </summary>

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete([FromRoute] Guid id)
    {
        _logger.LogInformation("开始删除工单请求: {Id}", id);
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin();
        if (adminUser == null) return Unauthorized();

        await _db.Updateable(new WorkOrderEntity { Id = id, IsDeleted = true, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
            .UpdateColumns(x => new { x.IsDeleted, x.UpdatedAt, x.UpdatedBy })
            .ExecuteCommandAsync();
        // 查询工单所属设备编号并推送
        var equipNo3 = await _db.Queryable<WorkOrderEntity>()
            .Where(x => x.Id == id)
            .Select(x => x.EquipmentNumber)
            .FirstAsync();
        //判断工序设备编号是否为空
        if (!string.IsNullOrWhiteSpace(equipNo3))
        {
            //推送工序设备工单信息
            await _realtime.PushWorkOrdersSnapshotByEquipmentAsync(equipNo3!);
            _logger.LogInformation("已推送工单信息到关联该工序设备的所有终端: {EquipmentNumber}", equipNo3);
        }
        _logger.LogInformation("结束删除工单请求: {Id}", id);
        return NoContent();
    }

    /// <summary>
    /// 关联工单与文档。
    /// <param name="id">工单 Id</param>
    /// <param name="dto">文档关联信息（文档 Id/类型/版本约束）</param>
    /// <response code="201">已创建关联</response>
    /// </summary>  
    [HttpPost("{id}/documents")]
    public async Task<IActionResult> LinkDocument([FromRoute] Guid id, [FromBody] WorkOrderDocLinkDto dto)
    {
        _logger.LogInformation("开始关联工单与文档请求: {Id} 参数{dto}", id, JsonSerializer.Serialize(dto));
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin();
        if (adminUser == null) return Unauthorized();
        var now = DateTime.Now;
        // 校验工单存在
        var wo = await _db.Queryable<WorkOrderEntity>().Where(w => w.Id == id && !w.IsDeleted).FirstAsync();
        if (wo == null) return NotFound(new { message = "工单不存在" });
        // 校验文档存在且启用
        var doc = await _db.Queryable<DocumentEntity>().Where(d => d.Id == dto.DocumentId && !d.IsDeleted && d.IsEnabled).FirstAsync();
        if (doc == null) return BadRequest(new { message = "文档不存在或已停用" });
        // 每 DocType 仅允许一个文档：检查是否已存在同 DocType 未删除记录
        var hasSameType = await _db.Queryable<WorkOrderDocumentEntity>()
            .Where(r => r.WorkOrderId == id && r.DocType == doc.DocType && !r.IsDeleted)
            .AnyAsync();
        if (hasSameType) return Conflict(new { message = $"该工单已存在文档类型 {dto.DocType} 的关联" });
        // 若 VersionRequired 为空则使用当前版本
        var versionRequired = string.IsNullOrWhiteSpace(dto.VersionRequired) ? doc.CurrentVersion : dto.VersionRequired!.Trim();
        if (string.IsNullOrWhiteSpace(versionRequired))
            return BadRequest(new { message = "目标版本不能为空" });
        if (!string.IsNullOrWhiteSpace(dto.VersionRequired))
        {
            var existsVersion = await _db.Queryable<DocumentVersionEntity>()
                .Where(v => v.DocumentId == dto.DocumentId && v.Version == versionRequired && !v.IsDeleted)
                .AnyAsync();
            if (!existsVersion) return BadRequest(new { message = $"文档版本不存在: {versionRequired}" });
        }

        var existingLink = await _db.Queryable<WorkOrderDocumentEntity>()
            .Where(r => r.WorkOrderId == id && r.DocumentId == dto.DocumentId)
            .FirstAsync();
        if (existingLink != null && !existingLink.IsDeleted)
        {
            return Conflict(new { message = "该工单已关联该文档" });
        }

        _db.Ado.BeginTran();
        try
        {
            if (existingLink == null)
            {
                await _db.Insertable(new WorkOrderDocumentEntity
                {
                    WorkOrderId = id,
                    DocumentId = dto.DocumentId,
                    DocType = doc.DocType,
                    VersionRequired = versionRequired,
                    IsDeleted = false,
                    CreatedAt = now,
                    CreatedBy = adminUser
                }).ExecuteCommandAsync();
            }
            else
            {
                // 复用已软删除的关联，避免违反复合主键约束
                await _db.Updateable<WorkOrderDocumentEntity>()
                    .SetColumns(x => new WorkOrderDocumentEntity
                    {
                        DocType = doc.DocType,
                        VersionRequired = versionRequired,
                        IsDeleted = false,
                        UpdatedAt = now,
                        UpdatedBy = adminUser
                    })
                    .Where(x => x.WorkOrderId == id && x.DocumentId == dto.DocumentId)
                    .ExecuteCommandAsync();
            }

            await _db.Insertable(new WorkOrderVersionEntity
            {
                Id = Guid.NewGuid(),
                WorkOrderId = id,
                DocumentId = dto.DocumentId,
                OldVersion = existingLink?.VersionRequired,
                NewVersion = versionRequired,
                Reason = existingLink == null ? "Link" : "Relink",
                ChangedBy = adminUser,
                ChangedAt = now,
                IsDeleted = false
            }).ExecuteCommandAsync();

            await _db.Updateable(new WorkOrderEntity { Id = id, UpdatedAt = now, UpdatedBy = adminUser })
                .UpdateColumns(x => new { x.UpdatedAt, x.UpdatedBy })
                .ExecuteCommandAsync();

            _db.Ado.CommitTran();
        }
        catch
        {
            if (_db.Ado?.Transaction != null)
            {
                _db.Ado.RollbackTran();
            }
            throw;
        }
        // 推送
        var equipNo4 = await _db.Queryable<WorkOrderEntity>()
            .Where(x => x.Id == id)
            .Select(x => x.EquipmentNumber)
            .FirstAsync();
        if (!string.IsNullOrWhiteSpace(equipNo4))
        {
            //推送工序设备工单信息和文档队列
            await _realtime.PushWorkOrdersSnapshotByEquipmentAsync(equipNo4!);
            _logger.LogInformation("已推送工单信息到关联该工序设备的所有终端: {EquipmentNumber}", equipNo4);
            //推送工序设备文档队列
            await _realtime.PushDocsQueueByEquipmentAsync(equipNo4!);
            _logger.LogInformation("已推送文档队列到关联该工序设备的所有终端: {EquipmentNumber}", equipNo4);
        }
        _logger.LogInformation("结束关联工单与文档请求: {Id}", id);
        return Created($"/api/admin/workorders/{id}/documents/{dto.DocumentId}", null);
    }

    /// <summary>
    /// 取消工单与文档的关联。
    /// <param name="id">工单 Id</param>
    /// <param name="docId">文档 Id</param>
    /// <response code="204">已取消</response>
    /// </summary>
    [HttpDelete("{id}/documents/{docId}")]
    public async Task<IActionResult> UnlinkDocument([FromRoute] Guid id, [FromRoute] Guid docId)
    {
        _logger.LogInformation("开始取消关联工单与文档请求: {Id} {DocId}", id, docId);
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin();
        if (adminUser == null) return Unauthorized();

        var link = await _db.Queryable<WorkOrderDocumentEntity>()
            .Where(r => r.WorkOrderId == id && r.DocumentId == docId && !r.IsDeleted)
            .FirstAsync();
        if (link == null) return NoContent();

        var now = DateTime.Now;
        await _db.Updateable(new WorkOrderDocumentEntity
        {
            WorkOrderId = id,
            DocumentId = docId,
            IsDeleted = true,
            UpdatedAt = now,
            UpdatedBy = adminUser
        }).UpdateColumns(x => new { x.IsDeleted, x.UpdatedAt, x.UpdatedBy }).ExecuteCommandAsync();

        await _db.Updateable(new WorkOrderEntity { Id = id, UpdatedAt = now, UpdatedBy = adminUser })
            .UpdateColumns(x => new { x.UpdatedAt, x.UpdatedBy })
            .ExecuteCommandAsync();
        // 推送
        var equipNo5 = await _db.Queryable<WorkOrderEntity>()
            .Where(x => x.Id == id)
            .Select(x => x.EquipmentNumber)
            .FirstAsync();
        if (!string.IsNullOrWhiteSpace(equipNo5))
        {
            await _realtime.PushWorkOrdersSnapshotByEquipmentAsync(equipNo5!);
            _logger.LogInformation("已推送工单信息到关联该工序设备的所有终端: {EquipmentNumber}", equipNo5);
            //推送工序设备文档队列
            await _realtime.PushDocsQueueByEquipmentAsync(equipNo5!);
            _logger.LogInformation("已推送文档队列到关联该工序设备的所有终端: {EquipmentNumber}", equipNo5);
        }
        _logger.LogInformation("结束取消关联工单与文档请求: {Id} {DocId}", id, docId);
        return NoContent();
    }

    /// <summary>
    /// 更新已关联文档的目标版本。
    /// </summary>
    [HttpPut("{id}/documents/{docId}")]
    public async Task<IActionResult> UpdateDocumentVersion([FromRoute] Guid id, [FromRoute] Guid docId, [FromBody] WorkOrderDocumentVersionUpdateDto dto)
    {

        _logger.LogInformation("开始更新关联工单文档版本请求: {Id} {DocId} 参数{dto}", id, docId, JsonSerializer.Serialize(dto));
        
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin();
        if (adminUser == null) return Unauthorized();

        var link = await _db.Queryable<WorkOrderDocumentEntity>()
            .Where(r => r.WorkOrderId == id && r.DocumentId == docId && !r.IsDeleted)
            .FirstAsync();
        if (link == null) return NotFound(new { message = "未找到工单文档关联" });

        var doc = await _db.Queryable<DocumentEntity>()
            .Where(d => d.Id == docId && !d.IsDeleted && d.IsEnabled)
            .FirstAsync();
        if (doc == null) return BadRequest(new { message = "文档不存在或已停用" });

        var targetVersion = string.IsNullOrWhiteSpace(dto.VersionRequired)
            ? doc.CurrentVersion
            : dto.VersionRequired!.Trim();
        if (string.IsNullOrWhiteSpace(targetVersion))
            return BadRequest(new { message = "目标版本不能为空" });

        if (!string.Equals(targetVersion, doc.CurrentVersion, StringComparison.OrdinalIgnoreCase))
        {
            var existsVersion = await _db.Queryable<DocumentVersionEntity>()
                .Where(v => v.DocumentId == docId && v.Version == targetVersion && !v.IsDeleted)
                .AnyAsync();
            if (!existsVersion) return BadRequest(new { message = $"文档版本不存在: {targetVersion}" });
        }

        var oldVersion = link.VersionRequired;
        if (string.Equals(oldVersion ?? string.Empty, targetVersion ?? string.Empty, StringComparison.OrdinalIgnoreCase))
        {
            return NoContent();
        }

        link.VersionRequired = targetVersion;
        link.UpdatedAt = DateTime.Now;
        link.UpdatedBy = adminUser;
        await _db.Updateable(link)
            .UpdateColumns(x => new { x.VersionRequired, x.UpdatedAt, x.UpdatedBy })
            .ExecuteCommandAsync();

        await _db.Insertable(new WorkOrderVersionEntity
        {
            Id = Guid.NewGuid(),
            WorkOrderId = id,
            DocumentId = docId,
            OldVersion = oldVersion,
            NewVersion = targetVersion!,
            Reason = string.IsNullOrWhiteSpace(dto.Reason) ? "ManualUpdate" : dto.Reason.Trim(),
            ChangedBy = adminUser,
            ChangedAt = DateTime.Now,
            IsDeleted = false
        }).ExecuteCommandAsync();

        await _db.Updateable(new WorkOrderEntity { Id = id, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
            .UpdateColumns(x => new { x.UpdatedAt, x.UpdatedBy })
            .ExecuteCommandAsync();

        var equipNo = await _db.Queryable<WorkOrderEntity>()
            .Where(x => x.Id == id)
            .Select(x => x.EquipmentNumber)
            .FirstAsync();
        if (!string.IsNullOrWhiteSpace(equipNo))
        {
            await _realtime.PushDocsQueueByEquipmentAsync(equipNo!);
            _logger.LogInformation("已推送文档队列到关联该工序设备的所有终端: {EquipmentNumber}", equipNo);
            await _realtime.PushWorkOrdersSnapshotByEquipmentAsync(equipNo!);
            _logger.LogInformation("已推送工单信息到关联该工序设备的所有终端: {EquipmentNumber}", equipNo);
        }
        _logger.LogInformation("结束更新关联工单文档版本请求: {Id} {DocId}", id, docId);
        return NoContent();
    }

     /// <summary>
     /// /push-data/{equipNo}/{deviceCode}
     /// 推送指定工序设备或终端的工单和文档队列数据。
     /// <param name="equipNo">工序设备编号</param>
     /// <param name="deviceCode">ESOP 终端编号</param>
     /// <returns></returns>
     /// </summary>

    [HttpPost("push-data/{equipNo}/{deviceCode}")]
    public async Task<IActionResult> PushData([FromRoute] string? equipNo, [FromRoute] string? deviceCode)
    { 
        _logger.LogInformation("开始推送指定工序设备或终端的工单和文档队列数据请求: {EquipNo} {DeviceCode}", equipNo, deviceCode);
        
           if(string.IsNullOrWhiteSpace(equipNo) && string.IsNullOrWhiteSpace(deviceCode))
                return BadRequest(new { message = "工序设备编号或终端编号不能为空" });

        if (!string.IsNullOrWhiteSpace(equipNo))
        {
            //根据工序设备编号推送工单和文档队列
            await _realtime.PushWorkOrdersSnapshotByEquipmentAsync(equipNo!);
            _logger.LogInformation("已推送工单信息到关联该工序设备的所有终端: {EquipmentNumber}", equipNo);
            await _realtime.PushDocsQueueByEquipmentAsync(equipNo!);
            _logger.LogInformation("已推送文档队列到关联该工序设备的所有终端: {EquipmentNumber}", equipNo);
        }

        if (!string.IsNullOrWhiteSpace(deviceCode))
        {
            //根据终端编号推送工单和文档队列
            await _realtime.PushWorkOrdersSnapshotAsync(deviceCode!);
            _logger.LogInformation("已推送工单信息到指定的ESOP终端: {DeviceCode}", deviceCode);
            await _realtime.PushDocsQueueSnapshotAsync(deviceCode!);
            _logger.LogInformation("已推送文档队列到指定的ESOP终端: {DeviceCode}", deviceCode);

        }
        _logger.LogInformation("结束推送指定工序设备或终端的工单和文档队列数据请求: {EquipNo} {DeviceCode}", equipNo, deviceCode);
        return NoContent();
    }

}
