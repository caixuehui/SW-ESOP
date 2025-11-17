using System;

namespace Esop.Api.Models.Dtos.Admin;

/// <summary>
/// ESOP同步任务列表项 DTO
/// </summary>
public class SyncJobListItemDto
{
    /// <summary>ESOP同步任务 Id</summary>
    public long Id { get; set; }
    /// <summary>ESOP同步任务源类型 FTP/FTPS/SFTP/LOCAL 等</summary>
    public string Source { get; set; } = default!;
    /// <summary>ESOP同步任务路径</summary>
    public string Path { get; set; } = default!;
    /// <summary>ESOP同步任务操作 Create/Update/Skip/Delete 等</summary>
    public string Action { get; set; } = default!;
    /// <summary>ESOP同步任务状态 Pending/Running/Done/Failed 等</summary>
    public string Status { get; set; } = default!;
    /// <summary>ESOP同步任务尝试次数</summary>
    public int Attempts { get; set; }
    /// <summary>ESOP同步任务最后错误信息</summary>
    public string? LastError { get; set; }
    /// <summary>ESOP同步任务关联的设备编号</summary>
    public string? EquipmentNumber { get; set; }
    /// <summary>ESOP同步任务关联的设备代码</summary>
    public string? DeviceCode { get; set; }
    /// <summary>ESOP同步任务关联的文档 Id</summary>
    public Guid? DocumentId { get; set; }
    /// <summary>ESOP同步任务关联的文档类型</summary>
    public string? DocType { get; set; }
    /// <summary>ESOP同步任务关联的文档代码</summary>
    public string? DocCode { get; set; }
    /// <summary>ESOP同步任务关联的文档版本</summary>
    public string? Version { get; set; }
    /// <summary>ESOP同步任务创建时间（UTC）</summary>
    public DateTime? CreatedAt { get; set; }
    /// <summary>ESOP同步任务更新时间（UTC）</summary>
    public DateTime? UpdatedAt { get; set; }
    /// <summary>ESOP同步任务关联的文档 ETag 版本号</summary>
    public string? ETag { get; set; }
    /// <summary>ESOP同步任务关联的文档 Sha256 校验和</summary>
    public string? Sha256 { get; set; }
    /// <summary>ESOP同步任务关联的文档自定义 Hash 校验值 MD5:abcdef??</summary>
    public string? RemoteHash { get; set; }
}

/// <summary>
/// ESOP同步任务详细信息 DTO，包含文件大小等详细信息
/// </summary>
public class SyncJobDetailDto : SyncJobListItemDto
{
    /// <summary>ESOP同步任务关联的文档文件大小（bytes）</summary>
    public long FileSize { get; set; }
}
