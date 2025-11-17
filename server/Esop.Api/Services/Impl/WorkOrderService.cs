using Esop.Api.Models.Dtos;
using Esop.Api.Services.Interfaces;
using Esop.Api.Models.Entities;
using SqlSugar;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 工单服务实现类，提供工单查询功能。
/// </summary>

public class WorkOrderService : IWorkOrderService
{
    private readonly SqlSugarClient _db;

    public WorkOrderService(SqlSugarClient db)
    {
        _db = db;
    }

    /// <summary>
    /// 异步获取指定设备的待处理工单列表（包括工单状态、处理进度等）。
    /// </summary>
    /// <param name="deviceCode">设备编码</param>
    /// <returns>工单列表及其当前的处理状态集合</returns>
    public async Task<List<WorkOrderDto>> GetTodayWorkOrdersAsync(string deviceCode)
    {
        var today = DateTime.Today;
        // 0) 解析设备编码，获取关联的设备编号（如果有）
        var equipNo = await ResolveEquipmentNumberAsync(deviceCode);
        // 1) 查询待处理工单（包括工单状态、处理进度等），根据设备编号筛选
        var ordersQ = _db.Queryable<WorkOrderEntity>()
            .Where(w => !w.IsDeleted && w.IsEnabled)
            .Where(w => SqlFunc.DateIsSame(w.ScheduleTime, today))
            .OrderBy(w => w.ScheduleTime)
            .WhereIF(!string.IsNullOrWhiteSpace(equipNo), w => w.EquipmentNumber == equipNo)
            .WhereIF(string.IsNullOrWhiteSpace(equipNo), w => false); // 如果没有关联设备编号，则不返回任何工单
        var ordersList = await ordersQ.ToListAsync();

        var orders =new List<WorkOrderEntity>();
        // 正在生产优先、按计划时间排序
        var producingOrders = ordersList.Where(w => w.Status.ToLower() == "producing")
        .OrderBy(w => w.ScheduleTime).ToList();
        if(producingOrders.Count > 0)
        {
            orders.AddRange(producingOrders);
        }
        // 暂停工单优先、按计划时间排序
        var pausedOrders = ordersList.Where(w => w.Status.ToLower() == "paused")
        .OrderBy(w => w.ScheduleTime).ToList();
        if(pausedOrders.Count > 0)
        {
            orders.AddRange(pausedOrders);
        }
        // 计划工单优先、按计划时间排序
        var plannedOrders = ordersList.Where(w => w.Status.ToLower() == "planned")
        .OrderBy(w => w.ScheduleTime).ToList();
        if(plannedOrders.Count > 0)
        {
            orders.AddRange(plannedOrders);
        }   

        // 已完成工单优先、按计划时间排序
         var completedOrders = ordersList.Where(w => w.Status.ToLower() == "completed" || w.Status.ToLower() == "done")
        .OrderBy(w => w.ScheduleTime).ToList();
        if(completedOrders.Count > 0)
        {
            orders.AddRange(completedOrders);
        }



        var result = new List<WorkOrderDto>();
        if (orders.Count == 0) return result;

        // 2) 关联查询工单文档（包含文档版本信息），用于获取工单的详细文档内容
        var orderIds = orders.Select(x => x.Id).ToList();
        var wod = await _db.Queryable<WorkOrderDocumentEntity>()
            .Where(x => orderIds.Contains(x.WorkOrderId) && !x.IsDeleted)
            .ToListAsync();

        var docIds = wod.Select(x => x.DocumentId).Distinct().ToList();
        var docs = await _db.Queryable<DocumentEntity>()
            .Where(d => docIds.Contains(d.Id) && !d.IsDeleted && d.IsEnabled)
            .ToListAsync();

        var docVers = await _db.Queryable<DocumentVersionEntity>()
            .Where(v => docIds.Contains(v.DocumentId) && !v.IsDeleted)
            .ToListAsync();

        var docMap = docs.ToDictionary(d => d.Id, d => d);
        var docVerMap = docVers.GroupBy(v => v.DocumentId).ToDictionary(g => g.Key, g => g);

        foreach (var o in orders)
        {
            var dto = new WorkOrderDto
            {
                Id = o.Id.ToString(),
                OrderNo = o.Code,
                Status = MapOrderStatus(o.Status),
                ScheduledDate = o.ScheduleTime,
                Product = new ProductInfo
                {
                    Code = o.ProductCode,
                    Name = o.ProductName,
                    Model = o.ProductModel ?? string.Empty,
                    MouldModel = o.MoldModel ?? string.Empty
                },
                PlannedQty = o.PlanQty,
                ProducedQty = o.ProducedQty,
                Progress = o.PlanQty > 0 ? (int)Math.Round((double)o.ProducedQty / o.PlanQty * 100) : 0,
                Documents = new List<WorkOrderDocDto>()
            };

            var rels = wod.Where(x => x.WorkOrderId == o.Id).ToList();
            foreach (var r in rels)
            {
                if (!docMap.TryGetValue(r.DocumentId, out var d)) continue;
                // 选择需要的文档版本，默认使用文档的当前版本
                var ver = r.VersionRequired ?? d.CurrentVersion;
                var verEntity = docVerMap.TryGetValue(d.Id, out var grp) ? grp.FirstOrDefault(v => v.Version == ver) : null;

                dto.Documents.Add(new WorkOrderDocDto
                {
                    Type = d.DocType,
                    TypeName = MapDocTypeName(d.DocType),
                    Code = d.Code,
                    Name = d.Name,
                    Version = ver,
                    Status = verEntity != null ? "ready" : "waiting",
                    Progress = verEntity != null ? 100 : 0,
                    SizeKb = verEntity?.FileSize / 1024 ?? 0,
                    DownloadedAt = null,
                    Url = verEntity?.FilePath
                });
            }

            result.Add(dto);
        }

        return result;
    }

    // 解析设备编码，获取关联的设备编号（如果有）
    // 设备编码 -> 工序设备 ID -> 工序设备表（Number）
    // 若设备未关联工序设备，则返回 null
    private async Task<string?> ResolveEquipmentNumberAsync(string deviceCode)
    {
        if (string.IsNullOrWhiteSpace(deviceCode)) return null;
        // DeviceCode -> ProcessEquipId -> ProcessEquipments(Number)
        var dev = await _db.Queryable<Esop.Api.Models.Entities.DeviceEntity>()
            .Where(d => d.DeviceCode == deviceCode && !d.IsDeleted)
            .Select(d => new { d.ProcessEquipId })
            .FirstAsync();
        if (dev?.ProcessEquipId == null) return null;
        var equip = await _db.Queryable<Esop.Api.Models.Entities.ProcessEquipmentEntity>()
            .Where(e => e.Id == dev.ProcessEquipId.Value && !e.IsDeleted)
            .Select(e => new { e.Number })
            .FirstAsync();
        return equip?.Number;
    }

    // 映射数据库中的工单状态到应用层状态
    // DB Status -> App Status
    private static string MapOrderStatus(string db)
        => db?.ToLower() switch
        {
            "producing" => "PRODUCING",
            "paused" => "PAUSED",
            "planned" => "PENDING",
            "done" or "completed" => "COMPLETED",
            _ => "PENDING"
        };

    private static string MapDocTypeName(string code) => code switch
    {
        "SOP" => "作业指导书",
        "TECH_CARD" => "工艺卡",
        "MOULD_CARD" => "成型工艺卡",
        "INSPECT" => "点检表",
        _ => code
    };

    
}
