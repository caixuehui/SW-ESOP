namespace Esop.Api.Services.Interfaces;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Esop.Api.Models.Dtos;
using Esop.Api.Models.Dtos.Common;

/// <summary>
/// 实时推送通知接口（SignalR 包装）。
/// 分组约定：device:{deviceCode}；事件名称：WorkOrdersSnapshot / DocsQueueSnapshot。
/// </summary>
public interface IRealtimeNotifier
{
    /// <summary>
    /// 推送某设备的“今日工单快照”（完整列表），供前端无感刷新。
    /// </summary>
    Task PushWorkOrdersSnapshotAsync(string deviceCode, PushLogContext? context = null, IReadOnlyList<WorkOrderDto>? payloadOverride = null);

    /// <summary>
    /// 推送某设备的“文档下载队列快照”（完整列表），供前端文档管理页无感刷新。
    /// </summary>
    Task PushDocsQueueSnapshotAsync(string deviceCode, PushLogContext? context = null, IReadOnlyList<DocQueueItemDto>? payloadOverride = null);
    
    /// <summary>
    /// 推送“今日工单快照”到指定工序设备分组（equip:{number}）。
    /// </summary>
    Task PushWorkOrdersSnapshotByEquipmentAsync(string equipmentNumber, PushLogContext? context = null, IReadOnlyList<WorkOrderDto>? payloadOverride = null);

    /// <summary>
    /// 推送“文档下载队列快照”到指定工序设备分组（equip:{number}）。
    /// </summary>
    Task PushDocsQueueByEquipmentAsync(string equipmentNumber, PushLogContext? context = null, IReadOnlyList<DocQueueItemDto>? payloadOverride = null);

    /// <summary>
    /// 根据历史日志触发重放。
    /// </summary>
    Task ReplayAsync(PushReplayRequest request, CancellationToken cancellationToken = default);
}
