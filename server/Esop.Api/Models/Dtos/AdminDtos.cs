namespace Esop.Api.Models.Dtos;

/// <summary>
/// 文档创建请求 DTO（Admin 用）。
/// 用于新增一条文档记录，通常后续还需创建至少一个版本。
/// </summary>
public class DocumentCreateDto
{
    /// <summary>
    /// 文档类型（例如：SOP/TECH_CARD/MOULD_CARD/INSPECT）。
    /// </summary>
    public string DocType { get; set; } = default!;

    /// <summary>
    /// 文档编码（业务唯一标识，例如 ABC-001）。
    /// </summary>
    public string Code { get; set; } = default!;

    /// <summary>
    /// 文档名称（人类可读名称或文件名）。
    /// </summary>
    public string Name { get; set; } = default!;

    /// <summary>
    /// 当前版本号（字符串，可选，默认 "1"）。可在创建版本后与版本信息保持一致。
    /// </summary>
    public string? CurrentVersion { get; set; } = "1";

    /// <summary>
    /// 可选：创建文档时同步写入的初始版本文件元数据。
    /// 若提供，则在创建 Documents 后立即插入对应的 DocumentVersions 记录（Version=CurrentVersion）。
    /// </summary>
    public DocumentInitialVersionFileDto? InitialFile { get; set; }

    /// <summary>
    /// 备注（可选，最长 200 字符）。
    /// </summary>
    public string? Remark { get; set; }
}

/// <summary>
/// 文档初始版本的文件元数据 DTO。
/// </summary>
public class DocumentInitialVersionFileDto
{
    /// <summary>文件相对路径（例如 /content/docs/SOP/ABC-001_v1.pdf）。</summary>
    public string FilePath { get; set; } = default!;
    /// <summary>文件内容 SHA256（hex）。</summary>
    public string Sha256 { get; set; } = default!;
    /// <summary>文件大小（字节）。</summary>
    public long FileSize { get; set; }
    /// <summary>可选：ETag。</summary>
    public string? ETag { get; set; }
}

/// <summary>
/// 文档更新请求 DTO（Admin 用）。
/// 支持按需更新名称/当前版本/启用状态。
/// </summary>
public class DocumentUpdateDto
{
    /// <summary>新名称（可选）。为空则忽略。</summary>
    public string? Name { get; set; }

    /// <summary>新的当前版本号（可选，字符串）。为空则忽略。</summary>
    public string? CurrentVersion { get; set; }

    /// <summary>
    /// 是否启用（可选）。设为 false 后，该文档不再参与队列下发。
    /// </summary>
    public bool? IsEnabled { get; set; }

    /// <summary>
    /// 备注（可选）。为空则忽略。
    /// </summary>
    public string? Remark { get; set; }
}

/// <summary>
/// 文档版本创建请求 DTO（Admin 用）。
/// 在指定文档下新增一个版本，包含哈希与文件元信息。
/// </summary>
public class DocumentVersionCreateDto
{
    /// <summary>
    /// 文档 Id（可选）：若通过路由 <c>/api/admin/documents/{id}/versions</c> 指定文档，则该字段可忽略。
    /// 控制器通常使用路由中的 Id。
    /// </summary>
    public Guid DocumentId { get; set; }

    /// <summary>版本号（字符串）。</summary>
    public string Version { get; set; } = default!;

    /// <summary>文件内容的 SHA256 哈希（用于去重/校验）。</summary>
    public string Sha256 { get; set; } = default!;

    /// <summary>
    /// 文件相对路径（通常位于 Content 根内，例如 /docs/SOP/SJ/ABC-001_v1.pdf）。
    /// 具体落盘位置由服务端静态目录配置决定。
    /// </summary>
    public string FilePath { get; set; } = default!;

    /// <summary>文件大小（字节）。</summary>
    public long FileSize { get; set; }

    /// <summary>
    /// 可选：ETag（来自上游或计算得到的实体标识，用于条件请求/缓存协商）。
    /// </summary>
    public string? ETag { get; set; }
}

/// <summary>
/// 文档版本推广请求 DTO。
/// </summary>
public class DocumentPromoteRequest
{
    /// <summary>新的生效版本（字符串）。</summary>
    public string NewVersion { get; set; } = default!;
    /// <summary>仅更新未生产工单（默认 true）。</summary>
    public bool UpdateUnstartedOnly { get; set; } = true;
    /// <summary>试运行（不做实际更新，只返回影响统计）。</summary>
    public bool DryRun { get; set; } = false;
    /// <summary>可选：变更原因。</summary>
    public string? Reason { get; set; }
    /// <summary>
    /// （可选）当启用 Esop:Promote:EnsureJob 且目标版本缺失版本记录时，用于生成 SyncJob.Path 的模板。
    /// 支持占位符：{DocType} {Code} {Version}；未提供则回退默认 /content/docs/{DocType}/{Code}_v{Version}.pdf
    /// </summary>
    public string? EnsureJobPathTemplate { get; set; }
}

/// <summary>
/// 文档版本推广响应 DTO。
/// </summary>
public class DocumentPromoteResponse
{
    public string DocumentId { get; set; } = string.Empty;
    public string OldCurrentVersion { get; set; } = string.Empty;
    public string NewCurrentVersion { get; set; } = string.Empty;
    public int AffectedWorkOrders { get; set; }
    public int UpdatedWorkOrderDocuments { get; set; }
    public int SkippedByStatus { get; set; }
    public int SkippedByPinnedVersion { get; set; }
    /// <summary>（可选）若 EnsureJob 逻辑创建了缺失版本的同步作业，返回其 Id（自增主键）。dry-run 或无创建则为空。</summary>
    public long? CreatedJobId { get; set; }
    /// <summary>本次操作产生的推送日志 Id 列表。</summary>
    public List<Guid> CreatedPushLogIds { get; set; } = new();
}

/// <summary>
/// 批量文档推广请求 DTO：支持多个文档 Id 与日期窗口筛选。
/// </summary>
public class DocumentPromoteBatchRequest
{
    /// <summary>文档 Id 列表（至少一个）。</summary>
    public List<Guid> DocumentIds { get; set; } = new();
    /// <summary>目标新版本号。</summary>
    public string NewVersion { get; set; } = default!;
    /// <summary>仅更新未生产工单（默认 true）。</summary>
    public bool UpdateUnstartedOnly { get; set; } = true;
    /// <summary>试运行。</summary>
    public bool DryRun { get; set; } = false;
    /// <summary>变更原因。</summary>
    public string? Reason { get; set; }
    /// <summary>计划时间起（可选）。</summary>
    public DateTime? ScheduleFrom { get; set; }
    /// <summary>计划时间止（可选）。</summary>
    public DateTime? ScheduleTo { get; set; }
    /// <summary>忽略计划时间窗口（覆盖 ScheduleFrom/To），对所有关联工单尝试更新。</summary>
    public bool IncludeAll { get; set; } = false;
    /// <summary>缺失版本时的 Path 模板（占位符同单个推广）。</summary>
    public string? EnsureJobPathTemplate { get; set; }
}

/// <summary>
/// 批量文档推广响应 DTO：包含每个文档结果与聚合统计。
/// </summary>
public class DocumentPromoteBatchResponse
{
    public List<DocumentPromoteResponse> Items { get; set; } = new();
    public int TotalDocuments => Items.Count;
    public int TotalAffectedWorkOrders => Items.Sum(i => i.AffectedWorkOrders);
    public int TotalUpdatedWorkOrderDocuments => Items.Sum(i => i.UpdatedWorkOrderDocuments);
    public int TotalSkippedByStatus => Items.Sum(i => i.SkippedByStatus);
    public int TotalSkippedByPinnedVersion => Items.Sum(i => i.SkippedByPinnedVersion);
    public List<long> CreatedJobIds => Items.Where(i => i.CreatedJobId.HasValue).Select(i => i.CreatedJobId!.Value).ToList();
    public List<Guid> CreatedPushLogIds => Items
        .SelectMany(i => i.CreatedPushLogIds ?? Enumerable.Empty<Guid>())
        .Distinct()
        .ToList();
}

/// <summary>
/// 工单创建请求 DTO（Admin 用）。
/// 新增一条工单并指定计划时间、产品信息、计划数量与目标设备。
/// </summary>
public class WorkOrderCreateDto
{
    /// <summary>工单编号（业务唯一）。</summary>
    public string Code { get; set; } = default!;

    /// <summary>计划执行时间（通常以本地时区或 UTC 存储）。</summary>
    public DateTime ScheduleTime { get; set; }

    /// <summary>产品编码。</summary>
    public string ProductCode { get; set; } = default!;

    /// <summary>产品名称。</summary>
    public string ProductName { get; set; } = default!;

    /// <summary>产品型号（可选）。</summary>
    public string? ProductModel { get; set; }

    /// <summary>模具型号（可选）。</summary>
    public string? MoldModel { get; set; }

    /// <summary>计划产量（>=0）。</summary>
    public int PlanQty { get; set; }

    /// <summary>
    /// 初始状态（默认 Planned）。可选值示例：Planned/Producing/Paused/Completed。
    /// </summary>
    public string Status { get; set; } = "Planned";

    /// <summary>工序设备 Id（可选）。</summary>
    public Guid? ProcessEquipmentId { get; set; }

    /// <summary>工序设备编号（可选）。</summary>
    public string? EquipmentNumber { get; set; }

    /// <summary>
    /// 目标终端设备编码（可选）。用于联动推送该设备的工单快照。
    /// 若同时指定工序设备，则以工序设备推断终端工单分发设备。
    /// </summary>
    public string? DeviceCode { get; set; }

    /// <summary>是否启用，默认 true。</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>备注（可选，最大 200 字符）。</summary>
    public string? Remark { get; set; }

    /// <summary>
    /// 可选：随工单一并创建的文档关联列表。VersionRequired 为空表示跟随文档当前版本。
    /// </summary>
    public List<WorkOrderDocLinkDto>? Documents { get; set; }
}

/// <summary>
/// 工单更新请求 DTO（Admin 用）。
/// 支持按需更新计划时间、计划数、已生产数与状态。
/// </summary>
public class WorkOrderUpdateDto
{
    /// <summary>
    /// 新的计划执行时间（可选）。
    /// </summary>
    public DateTime? ScheduleTime { get; set; }

    /// <summary>
    /// 新的计划产量（可选，>=0）。
    /// </summary>
    public int? PlanQty { get; set; }

    /// <summary>
    /// 已生产数量（可选，>=0）。
    /// </summary>
    public int? ProducedQty { get; set; }

    /// <summary>
    /// 新状态（可选）。可选值示例：Planned/Producing/Paused/Completed。
    /// </summary>
    public string? Status { get; set; }

    /// <summary>
    /// 产品编码（可选）。
    /// </summary>
    public string? ProductCode { get; set; }

    /// <summary>
    /// 产品名称（可选）。
    /// </summary>  
    public string? ProductName { get; set; }

    /// <summary>
    /// 产品型号（可选）。
    /// </summary>  
    public string? ProductModel { get; set; }

    /// <summary>
    /// 模具型号（可选）。
    /// </summary>  
    public string? MoldModel { get; set; }

    /// <summary>
    /// 启用状态（可选）。
    /// 若指定，将更新工单的启用状态。
    /// </summary>
    public bool? IsEnabled { get; set; }

    /// <summary>
    /// 备注（可选，最大 200 字符）。
    /// </summary>
    public string? Remark { get; set; }

    /// <summary>
    /// 目标工序设备 Id（可选）。
    /// 若指定，将更新工单的工序设备。
    /// </summary>
    public Guid? ProcessEquipmentId { get; set; }

    /// <summary>
    /// 目标工序设备编号（可选）。
    /// 若指定，将更新工单的工序设备编号。
    /// 若同时指定工序设备，则以工序设备推断终端工单分发设备。
    /// </summary>
    public string? EquipmentNumber { get; set; }

    /// <summary>
    /// 目标终端设备编码（可选）。
    /// 若指定，将更新工单的目标终端设备编码。
    /// </summary>
    public string? DeviceCode { get; set; }
}

/// <summary>
/// 工单与文档关联请求 DTO（Admin 用）。
/// 将某文档（及可选版本约束）关联到指定工单。
/// </summary>
public class WorkOrderDocLinkDto
{
    /// <summary>
    /// 文档 Id。
    /// 若指定，将关联到工单。
    /// </summary>
    public Guid DocumentId { get; set; }

    /// <summary>
    /// 文档类型（例如：SOP/TECH_CARD/MOULD_CARD/INSPECT）。
    /// 用于前端显示与校验。
    /// 若指定，将关联到工单。
    /// </summary>
    public string DocType { get; set; } = default!;

    /// <summary>
    /// 版本约束（可选，字符串）。为空表示跟随文档当前版本；有值时表示固定到该版本。
    /// </summary>
    public string? VersionRequired { get; set; }
}

/// <summary>
/// 设备日志写入请求 DTO（终端上报）。
/// Admin/调试可调用此接口写入设备侧事件与状态。
/// </summary>
public class DeviceLogCreateDto
{
    /// <summary>
    /// 设备编码。
    /// </summary>
    public string DeviceCode { get; set; } = default!;

    /// <summary>
    /// 日志级别（默认 Info）。建议使用 Trace/Debug/Info/Warn/Error 之一。
    /// </summary>
    public string Level { get; set; } = "Info";

    /// <summary>
    /// 事件类型（分类标识，例如 register/login/download/queue 等）。
    /// </summary>
    public string EventType { get; set; } = default!;

    /// <summary>
    /// 消息（可选）。
    /// </summary>
    public string? Message { get; set; }

    /// <summary>
    /// 附加数据（可选，JSON 字符串或任意文本）。
    /// 若指定，将作为日志的详细信息存储。
    /// </summary>
    public string? Data { get; set; }
}
