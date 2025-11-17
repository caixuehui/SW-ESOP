using System.Collections.Generic;

namespace Esop.Api.Models.Dtos.Admin;

public class WorkOrderAdminBrief
{
    public Guid Id { get; set; }
    public string Code { get; set; } = default!;
    public DateTime ScheduleTime { get; set; }
    public string ProductCode { get; set; } = default!;
    public string ProductName { get; set; } = default!;
    public string? ProductModel { get; set; }
    public string? MoldModel { get; set; }
    public int PlanQty { get; set; }
    public int ProducedQty { get; set; }
    public string Status { get; set; } = default!;
    public string EquipmentNumber { get; set; } = string.Empty;
    public Guid? ProcessEquipmentId { get; set; }
    public string? ProcessType { get; set; }
    public string? EquipmentName { get; set; }
    public string? Remark { get; set; }
    public bool IsEnabled { get; set; }
    public int DocumentCount { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? CreatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class WorkOrderDevicesBrief
{
    public string ProcessType { get; set; } = default!;
    public string EquipmentNumber { get; set; } = default!;
    public string? EquipmentName { get; set; }
    public Guid DeviceId { get; set; }
    public string DeviceCode { get; set; } = default!;
    public string DeviceName { get; set; } = default!;
    public string TerminalIp { get; set; } = default!;
    public string? MacAddress { get; set; }
    public string Status { get; set; } = default!;
    public bool IsEnabled { get; set; }
    public DateTime RegisteredAt { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public bool EquipmentBound { get; set; }
}

public class WorkOrderDocumentAdminItem
{
    public Guid DocumentId { get; set; }
    public string DocType { get; set; } = default!;
    public string DocumentCode { get; set; } = default!;
    public string DocumentName { get; set; } = default!;
    public string? VersionRequired { get; set; }
    public string CurrentVersion { get; set; } = default!;
    public string Status { get; set; } = default!;
    public string? Remark { get; set; }
    public DateTime? LinkedAt { get; set; }
    public string? LinkedBy { get; set; }
}

public class WorkOrderAdminDetail
{
    public Guid Id { get; set; }
    public string Code { get; set; } = default!;
    public DateTime ScheduleTime { get; set; }
    public string ProductCode { get; set; } = default!;
    public string ProductName { get; set; } = default!;
    public string? ProductModel { get; set; }
    public string? MoldModel { get; set; }
    public int PlanQty { get; set; }
    public int ProducedQty { get; set; }
    public string Status { get; set; } = default!;
    public bool IsEnabled { get; set; }
    public string? Remark { get; set; }
    public string EquipmentNumber { get; set; } = string.Empty;
    public Guid? ProcessEquipmentId { get; set; }
    public string? ProcessType { get; set; }
    public string? ProcessEquipmentName { get; set; }
    public bool? EquipmentBound { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? CreatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public List<WorkOrderDocumentAdminItem> Documents { get; set; } = new();
}

public class WorkOrderDocumentVersionUpdateDto
{
    /// <summary>
    /// 目标版本。为空表示使用文档当前版本。
    /// </summary>
    public string? VersionRequired { get; set; }

    /// <summary>
    /// 变更原因，写入 WorkOrderVersions 履历。
    /// </summary>
    public string? Reason { get; set; }
}
