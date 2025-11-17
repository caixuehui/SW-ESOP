using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Esop.Api.Services.Interfaces;

/// <summary>
/// 数据一致性服务接口，确保数据同步时的一致性检查和同步操作。
/// </summary>
public interface IDataConsistencyService
{
    /// <summary>
    /// 异步获取最后同步时间戳。
    /// </summary>
    Task<DateTime> GetLastSyncTimestampAsync(string deviceCode);
    
    /// <summary>
    /// 异步设置最后同步时间戳。
    /// </summary>
    Task SetLastSyncTimestampAsync(string deviceCode, DateTime timestamp);
    
    /// <summary>
    /// 异步验证数据一致性。
    /// </summary>
    Task<DataConsistencyResult> ValidateConsistencyAsync(string deviceCode);
    
    /// <summary>
    /// 异步同步数据。
    /// </summary>
    Task<SyncResult> SyncDataAsync(string deviceCode, DateTime? since = null);
    
    /// <summary>
    /// 异步获取数据版本号。
    /// </summary>
    Task<long> GetDataVersionAsync(string deviceCode);
    
    /// <summary>
    /// 异步设置数据版本号。
    /// </summary>
    Task SetDataVersionAsync(string deviceCode, long version);
    
    /// <summary>
    /// 异步检查是否有未同步的更改。
    /// </summary>
    Task<bool> HasPendingChangesAsync(string deviceCode);
    
    /// <summary>
    /// 异步标记为已同步。
    /// </summary>
    Task MarkAsSyncedAsync(string deviceCode);
}

/// <summary>
/// 数据一致性检查结果。
/// </summary>
public class DataConsistencyResult
{
    /// <summary>
    /// 是否一致。
    /// </summary>
    public bool IsConsistent { get; set; }
    
    /// <summary>
    /// 不一致的项数。
    /// </summary>
    public int InconsistentItems { get; set; }
    
    /// <summary>
    /// 最后一次一致时间。
    /// </summary>
    public DateTime LastConsistentTime { get; set; }
    
    /// <summary>
    /// 不一致的详细信息列表。
    /// </summary>
    public List<InconsistencyDetail> Details { get; set; } = new();
    
    /// <summary>
    /// 建议的操作
    /// </summary>
    public string SuggestedAction { get; set; } = string.Empty;
}

/// <summary>
/// 不一致的详细信息项。
/// </summary>
public class InconsistencyDetail
{
    /// <summary>
    /// 不一致项的类型（例如："Device"、"Equipment" 等）。
    /// </summary>
    public string ItemType { get; set; } = string.Empty;
    
    /// <summary>
    /// 不一致项的ID。
    /// </summary>
    public string ItemId { get; set; } = string.Empty;
    
    /// <summary>
    /// 服务器端的值。
    /// </summary>
    public object? ServerValue { get; set; }
    
    /// <summary>
    /// 客户端的值。
    /// </summary>
    public object? ClientValue { get; set; }
    
    /// <summary>
    /// 服务器端的数据版本号。
    /// </summary>
    public string ServerVersion { get; set; } = string.Empty;
    
    /// <summary>
    /// 客户端的数据版本号。
    /// </summary>
    public string ClientVersion { get; set; } = string.Empty;
    
    /// <summary>
    /// 不一致的原因。
    /// </summary>
    public string Reason { get; set; } = string.Empty;
    
    /// <summary>
    /// 不一致的严重性（例如："Warning"、"Error" 等）。
    /// </summary>
    public InconsistencySeverity Severity { get; set; }
}

/// <summary>
/// 同步结果
/// </summary>
public class SyncResult
{
    /// <summary>
    /// 是否成功。
    /// </summary>
    public bool Success { get; set; }
    
    /// <summary>
    /// 同步的项目数量。
    /// </summary>
    public int SyncedItems { get; set; }
    
    /// <summary>
    /// 同步的操作数量。
    /// </summary>
    public int SyncedOperations { get; set; }
    
    /// <summary>
    /// 同步失败的项目数量。
    /// </summary>
    public int FailedItems { get; set; }
    
    /// <summary>
    /// 同步开始时间。
    /// </summary>
    public DateTime SyncStartTime { get; set; }
    
    /// <summary>
    /// 同步结束时间。
    /// </summary>
    public DateTime SyncEndTime { get; set; }
    
    /// <summary>
    /// 设备编码
    /// </summary>
    public string DeviceCode { get; set; } = string.Empty;
    
    /// <summary>
    /// 操作类型
    /// </summary>
    public string OperationType { get; set; } = string.Empty;
    
    /// <summary>
    /// 同步时间。
    /// </summary>
    public DateTime SyncTime { get; set; }
    
    /// <summary>
    /// 同步持续时间。
    /// </summary>
    public TimeSpan Duration => SyncEndTime - SyncStartTime;
    
    /// <summary>
    /// 错误信息
    /// </summary>
    public string? ErrorMessage { get; set; }
    
    /// <summary>
    /// 同步详细信息列表。
    /// </summary>
    public List<SyncDetail> Details { get; set; } = new();
    
    /// <summary>
    /// 应用的操作列表。
    /// </summary>
    public List<SyncOperation> AppliedOperations { get; set; } = new();
    
    /// <summary>
    /// 数据状态哈希值。
    /// </summary>
    public string? DataStateHash { get; set; }
    
    /// <summary>
    /// 已处理的待处理操作数。
    /// </summary>
    public int ProcessedPendingOperations { get; set; }
}

/// <summary>
/// 同步详细信息项。
/// </summary>
public class SyncDetail
{
    /// <summary>
    /// 同步项类型（例如："Device"、"Equipment" 等）。
    /// </summary>
    public string ItemType { get; set; } = string.Empty;
    
    /// <summary>
    /// 同步项ID
    /// </summary>
    public string ItemId { get; set; } = string.Empty;
    
    /// <summary>
    /// 同步操作项（如果有）。
    /// </summary>
    public SyncOperation? Operation { get; set; }
    
    /// <summary>
    /// 是否成功。
    /// </summary>
    public bool Success { get; set; }
    
    /// <summary>
    /// 错误信息（如果有）。
    /// </summary>
    public string? Error { get; set; }
    
    /// <summary>
    /// 时间戳。
    /// </summary>
    public DateTime Timestamp { get; set; }
}

/// <summary>
/// 数据不一致严重性等级。
/// </summary>
public enum InconsistencySeverity
{
    /// <summary>
    /// 低 - 轻微不一致
    /// </summary>
    Low,
    
    /// <summary>
    /// 中 - 一般不一致
    /// </summary>
    Medium,
    
    /// <summary>
    /// 高 - 严重不一致
    /// </summary>
    High,
    
    /// <summary>
    /// 严重 - 系统无法处理的不一致
    /// </summary>
    Critical
}

/// <summary>
/// 同步操作项。
/// </summary>
public class SyncOperation
{
    /// <summary>
    /// 操作ID
    /// </summary>
    public string OperationId { get; set; } = Guid.NewGuid().ToString();
    
    /// <summary>
    /// 设备编码
    /// </summary>
    public string DeviceCode { get; set; } = string.Empty;

    /// <summary>
    /// 操作类型
    /// </summary>
    public string OperationType { get; set; } = string.Empty;
    
    /// <summary>
    /// 操作时间戳。
   /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.Now;
    
    /// <summary>
    /// 操作数据（JSON 格式）。
    /// </summary>
    public object? Data { get; set; }
    
    /// <summary>
    /// 操作尝试次数。
    /// </summary>
    public int AttemptCount { get; set; } = 1;
    
    /// <summary>
    /// 上次尝试时间（如果有）。
    /// </summary>
    public DateTime? LastAttemptTime { get; set; }
}
