using System;
using System.Collections.Generic;

namespace Esop.Api.Models.Dtos;

/// <summary>
/// 工单信息 DTO。
/// </summary>
public class WorkOrderDto
{
    /// <summary>
    /// 工单 ID，主键。
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// 工单编号，例如 WO20240801001 等
    /// </summary>
    public string OrderNo { get; set; } = string.Empty;

    /// <summary>
    /// 生成状态生命周期状态，例如 PRODUCING/PAUSED/PENDING/COMPLETED 等
    /// </summary>
    public string Status { get; set; } = "PENDING";

    /// <summary>
    /// 计划生产日期。
    /// </summary>
    public DateTime ScheduledDate { get; set; }

    /// <summary>
    /// 产品元数据。
    /// </summary>
    public ProductInfo Product { get; set; } = new();

    /// <summary>
    /// 计划产量。
    /// </summary>
    public int PlannedQty { get; set; }

    /// <summary>
    /// 已生产数量。
    /// </summary>
    public int ProducedQty { get; set; }

    /// <summary>
    /// 生产进度（0-100）。
    /// </summary>
    public int Progress { get; set; }

    /// <summary>
    /// 绑定到工单的文档列表。
    /// </summary>
    public List<WorkOrderDocDto> Documents { get; set; } = new();
}

/// <summary>
/// 产品信息 DTO。
/// </summary>
public class ProductInfo
{
    /// <summary>
    /// 产品编码。
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// 产品名称。
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 产品型号。
    /// </summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>
    /// 模具型号。
    /// </summary>
    public string MouldModel { get; set; } = string.Empty;
}

/// <summary>
/// 工单文档 DTO。
/// </summary>
public class WorkOrderDocDto
{
    /// <summary>
    /// 文档类型，例如 SOP/TECH_CARD/MOULD_CARD/INSPECT。
    /// </summary>
    public string Type { get; set; } = "SOP";

    /// <summary>
    /// 文档类型名称，例如 操作说明/技术卡片/模具卡片/检查卡片 等
    /// </summary>
    public string TypeName { get; set; } = "Work Instruction";

    /// <summary>
    /// 文档编码。
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// 文档名称。
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 目标版本字符串。
    /// 例如 1.0/2.0 等
    /// </summary>
    public string Version { get; set; } = "1";

    /// <summary>
    /// 文档状态，例如 waiting/downloading/ready。
    /// </summary>
    public string Status { get; set; } = "waiting";

    /// <summary>
    /// 下载进度（0-100）。
    /// </summary>
    public int Progress { get; set; }

    /// <summary>
    /// 文件大小（单位：KB）。
    /// </summary>
    public long SizeKb { get; set; }

    /// <summary>
    /// 下载完成时间戳。
    /// </summary>
    public DateTime? DownloadedAt { get; set; }

    /// <summary>
    /// 文档访问 URL，例如 /content/docs/...
    /// </summary>
    public string? Url { get; set; }
}

/// <summary>
/// 文档队列项 DTO，用于终端轮询。
/// </summary>
public class DocQueueItemDto
{
    /// <summary>
    /// 标识符，与工单文档 ID 或作业前缀共享。
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// 可选作业 ID。
    /// </summary>
    public string? JobId { get; set; }

    /// <summary>
    /// 显示名称。
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 下载 URL。
    /// </summary>
    public string Url { get; set; } = string.Empty;
    /// <summary>
    /// 文档类型。
    /// </summary>
    public string Type { get; set; } = "SOP";

    /// <summary>
    /// 队列状态，例如 pending/downloading/completed/failed。
    /// </summary>
    public string Status { get; set; } = "pending";

    /// <summary>
    /// 下载进度（0-100）。
    /// </summary>
    public int Progress { get; set; }

    /// <summary>
    /// 文件大小（单位：KB）。
    /// </summary>
    public long SizeKb { get; set; }

    /// <summary>
    /// 是否缓存到设备。
    /// </summary>
    public bool Cached { get; set; }

    /// <summary>
    /// 创建时间戳。
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// 下载完成时间戳。
    /// </summary>
    public DateTime? DownloadedAt { get; set; }

    /// <summary>
    /// 失败原因，当状态为 failed 时。
    /// </summary>
    public string? FailureReason { get; set; }

    /// <summary>
    /// 平均下载速度（单位：KB/s）。
    /// </summary>
    public double? SpeedKBps { get; set; }

    /// <summary>
    /// 估计剩余秒数。
    /// </summary>
    public int? EtaSeconds { get; set; }

    /// <summary>
    /// 文档版本字符串（如果可获取）。
    /// </summary>
    public string? Version { get; set; }
}
