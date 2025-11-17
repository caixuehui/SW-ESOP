using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 同步作业（FTP/FTPS/SFTP 拉取与落盘）
/// </summary>
[SugarTable("SyncJobs")]
public class SyncJobEntity
{
    /// <summary>
    /// 主键（自增）
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    /// <summary>
    /// 来源协议（FTP/FTPS/SFTP/LOCAL）
    /// </summary>
    public string Source { get; set; } = default!; // FTP/FTPS/SFTP
    /// <summary>
    /// 远端文件路径（或 LOCAL 模式下的扫描相对路径，以 / 开头）
    /// </summary>
    public string Path { get; set; } = default!;   // 远端路径
    /// <summary>
    /// 动作类型（Create/Update/Skip/Delete）
    /// </summary>
    public string Action { get; set; } = default!; // Create/Update/Skip/Delete
    /// <summary>
    /// 状态（Pending/Running/Done/Failed）
    /// </summary>
    public string Status { get; set; } = default!; // Pending/Running/Done/Failed
    /// <summary>
    /// 尝试次数（每次 Running 时 +1）
    /// </summary>
    public int Attempts { get; set; }
    /// <summary>
    /// 最近一次错误消息（失败时写入；成功则置空）
    /// </summary>
    public string? LastError { get; set; }
    /// <summary>
    /// 软删除标记
    /// </summary>
    public bool IsDeleted { get; set; }

    // 细粒度归属（设备维度的下载队列）
    // 注意：原 DeviceCode 列已移除，改为按 EquipmentNumber 维度共享
    /// <summary>
    /// 工序设备编号（用于按设备编号维度共享下载队列，可空，逐步替代 DeviceCode）
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? EquipmentNumber { get; set; }
    /// <summary>
    /// 关联文档 Id（可空）
    /// </summary>
    [SugarColumn(IsNullable = true)] public Guid? DocumentId { get; set; }
    /// <summary>
    /// 目标版本号（可空，字符串）
    /// </summary>
    [SugarColumn(ColumnDataType = "nvarchar(64)", IsNullable = true)] public string? Version { get; set; }

    // 审计
    /// <summary>
    /// 备注
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Remark { get; set; }
    /// <summary>
    /// 创建人
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? CreatedBy { get; set; }
    /// <summary>
    /// 创建时间（UTC）
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? CreatedAt { get; set; }
    /// <summary>
    /// 更新人
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? UpdatedBy { get; set; }
    /// <summary>
    /// 更新时间（UTC）
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// 同步作业日志
/// </summary>
[SugarTable("SyncLogs")]
public class SyncLogEntity
{
    /// <summary>
    /// 主键（自增）
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    /// <summary>
    /// 关联作业 Id
    /// </summary>
    public long JobId { get; set; }
    /// <summary>
    /// 日志级别（Info/Warn/Error）
    /// </summary>
    public string Level { get; set; } = default!;   // Info/Warn/Error
    /// <summary>
    /// 文本消息（例如 start/completed/progress: 80%/异常文本 等）
    /// </summary>
    public string Message { get; set; } = default!;
    /// <summary>
    /// 附加数据（例如 "80%"），用于结构化展示
    /// </summary>
    public string? Data { get; set; }
    /// <summary>
    /// 软删除标记
    /// </summary>
    public bool IsDeleted { get; set; }

    // 审计
    /// <summary>
    /// 备注
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Remark { get; set; }
    /// <summary>
    /// 创建人
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? CreatedBy { get; set; }
    /// <summary>
    /// 创建时间（UTC）
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? CreatedAt { get; set; }
}

/// <summary>
/// 终端设备日志
/// </summary>
[SugarTable("DeviceLogs")]
public class DeviceLogEntity
{
    /// <summary>
    /// 主键（自增）
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    /// <summary>
    /// 设备编码
    /// </summary>
    public string DeviceCode { get; set; } = default!;
    /// <summary>
    /// 日志级别（Info/Warn/Error）
    /// </summary>
    public string Level { get; set; } = default!;
    /// <summary>
    /// 事件类型（Login/Logout/Fetch/Download/Preview/Heartbeat 等）
    /// </summary>
    public string EventType { get; set; } = default!; // Login/Logout/Fetch/Download/Preview/Heartbeat
    /// <summary>
    /// 文本消息
    /// </summary>
    public string? Message { get; set; }
    /// <summary>
    /// 附加数据（JSON 或简短文本）
    /// </summary>
    public string? Data { get; set; }
    /// <summary>
    /// 软删除标记
    /// </summary>
    public bool IsDeleted { get; set; }

    // 审计
    /// <summary>
    /// 备注
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Remark { get; set; }
    /// <summary>
    /// 创建人
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? CreatedBy { get; set; }
    /// <summary>
    /// 创建时间（UTC）
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? CreatedAt { get; set; }
}

/// <summary>
/// 系统健康指标
/// </summary>
[SugarTable("HealthMetrics")]
public class HealthMetricEntity
{
    /// <summary>
    /// 主键（自增）
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    /// <summary>
    /// 指标名称（Cpu/MemoryMB/DiskFreePct/Qps/LatencyMs）
    /// </summary>
    public string Metric { get; set; } = default!; // Cpu/Memory/Disk/Network/Qps/Latency
    /// <summary>
    /// 指标值
    /// </summary>
    public decimal Value { get; set; }
    /// <summary>
    /// 标签（可空），例如盘符路径等简短说明
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public string? Labels { get; set; }
    /// <summary>
    /// 软删除标记
    /// </summary>
    public bool IsDeleted { get; set; }

    // 审计
    /// <summary>
    /// 备注
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Remark { get; set; }
    /// <summary>
    /// 创建人
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? CreatedBy { get; set; }
    /// <summary>
    /// 创建时间（UTC）
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? CreatedAt { get; set; }
}
