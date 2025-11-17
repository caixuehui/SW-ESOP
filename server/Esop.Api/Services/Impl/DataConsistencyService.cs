using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Esop.Api.Services.Interfaces;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 数据一致性服务实现类
/// </summary>
public class DataConsistencyService : IDataConsistencyService
{
    private readonly ConcurrentDictionary<string, DeviceSyncInfo> _deviceSyncInfos = new();
    private readonly ConcurrentDictionary<string, List<SyncOperation>> _pendingOperations = new();
    private readonly ConcurrentDictionary<string, DateTime> _lastSyncTimestamps = new();
    private readonly ConcurrentDictionary<string, string> _lastKnownStates = new();
    private readonly object _lock = new object();

    /// <summary>
    /// 设备同步信息
    /// </summary>
    public class DeviceSyncInfo
    {
        public string DeviceCode { get; set; } = string.Empty;
        public DateTime? LastSyncTime { get; set; }
        public int SyncCount { get; set; }
        public string? LastError { get; set; }
        public DateTime? LastErrorTime { get; set; }
        public int ErrorCount { get; set; }
        public double SuccessRate { get; set; }
    }



    public async Task<DateTime> GetLastSyncTimestampAsync(string deviceCode)
    {
        await Task.CompletedTask;
        return _lastSyncTimestamps.TryGetValue(deviceCode, out var timestamp) ? timestamp : DateTime.MinValue;
    }

    public async Task SetLastSyncTimestampAsync(string deviceCode, DateTime timestamp)
    {
        _lastSyncTimestamps[deviceCode] = timestamp;
        
        // 更新设备同步信息
        if (!_deviceSyncInfos.TryGetValue(deviceCode, out var syncInfo))
        {
            syncInfo = new DeviceSyncInfo { DeviceCode = deviceCode };
            _deviceSyncInfos[deviceCode] = syncInfo;
        }
        
        syncInfo.LastSyncTime = timestamp;
        syncInfo.SyncCount++;
        
        await Task.CompletedTask;
    }

    public async Task<SyncResult> SyncDataAsync(string deviceCode, DateTime? since = null)
    {
        var result = new SyncResult
        {
            DeviceCode = deviceCode,
            SyncTime = DateTime.Now,
            Success = true,
            AppliedOperations = new List<SyncOperation>()
        };

        // 删除待同步操作
        if (_pendingOperations.TryRemove(deviceCode, out var pendingOps))
        {
            result.SyncedOperations = pendingOps.Count;
            result.AppliedOperations = pendingOps;
        }
        
        // 更新设备同步信息
        await SetLastSyncTimestampAsync(deviceCode, DateTime.Now);

        return result;
    }

    public async Task<long> GetDataVersionAsync(string deviceCode)
    {
        await Task.CompletedTask;
        if (_deviceSyncInfos.TryGetValue(deviceCode, out var syncInfo))
        {
            return syncInfo.SyncCount;
        }
        return 0;
    }

    public async Task SetDataVersionAsync(string deviceCode, long version)
    {
        if (!_deviceSyncInfos.TryGetValue(deviceCode, out var syncInfo))
        {
            syncInfo = new DeviceSyncInfo { DeviceCode = deviceCode };
            _deviceSyncInfos[deviceCode] = syncInfo;
        }
        syncInfo.SyncCount = (int)version;
        
        await Task.CompletedTask;
    }

    public async Task<bool> HasPendingChangesAsync(string deviceCode)
    {
        await Task.CompletedTask;
        return _pendingOperations.TryGetValue(deviceCode, out var pendingOps) && pendingOps.Any();
    }

    public async Task MarkAsSyncedAsync(string deviceCode)
    {
        _pendingOperations.TryRemove(deviceCode, out _);
        await SetLastSyncTimestampAsync(deviceCode, DateTime.Now);
    }

    public async Task<DataConsistencyResult> ValidateConsistencyAsync(string deviceCode)
    {
        var result = new DataConsistencyResult
        {
            IsConsistent = true,
            LastConsistentTime = DateTime.Now
        };

        // 检查设备是否有最近的同步记录
        var lastSyncTime = await GetLastSyncTimestampAsync(deviceCode);
        if (lastSyncTime != DateTime.MinValue)
        {
            var timeDiff = Math.Abs((DateTime.Now - lastSyncTime).TotalSeconds);
            
            // 时间差超过30秒被认为是不一致            
            if (timeDiff > 30)
            {
                result.IsConsistent = false;
                result.InconsistentItems++;
                result.Details.Add(new InconsistencyDetail
                {
                    ItemType = "SyncTimestamp",
                    ItemId = deviceCode,
                    ServerVersion = lastSyncTime.ToString("yyyy-MM-dd HH:mm:ss"),
                    ClientVersion = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                });
            }
        }

        // 检查是否有未同步的操作
        if (_pendingOperations.TryGetValue(deviceCode, out var pendingOps) && pendingOps.Any())
        {
            result.IsConsistent = false;
            result.InconsistentItems += pendingOps.Count;
            result.Details.AddRange(pendingOps.Select(op => new InconsistencyDetail
            {
                ItemType = "PendingOperation",
                ItemId = op.OperationId,
                ServerVersion = op.Timestamp.ToString("yyyy-MM-dd HH:mm:ss"),
                ClientVersion = "未同步"
            }));
        }

        return result;
    }

    public Task<SyncResult> SyncDataAsync(string deviceCode, object data, string operationType = "update")
    {
        var result = new SyncResult
        {
            DeviceCode = deviceCode,
            OperationType = operationType,
            SyncTime = DateTime.Now,
            Success = true,
            AppliedOperations = new List<SyncOperation>()
        };

        SyncOperation? recordedOperation = null;

        try
        {
            recordedOperation = new SyncOperation
            {
                DeviceCode = deviceCode,
                OperationType = operationType,
                Data = data,
                Timestamp = DateTime.Now,
                AttemptCount = 1
            };

            AddPendingOperation(deviceCode, recordedOperation);

            if (_pendingOperations.TryGetValue(deviceCode, out var pendingOps) && pendingOps.Any())
            {
                result.ProcessedPendingOperations = pendingOps.Count;

                foreach (var pending in pendingOps)
                {
                    result.AppliedOperations.Add(pending);
                }

                pendingOps.Clear();
            }

            Console.WriteLine($"设备 {deviceCode} 同步成功，已应用 {result.AppliedOperations.Count} 个操作");
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.ErrorMessage = ex.Message;
            result.FailedItems++;

            result.Details.Add(new SyncDetail
            {
                ItemType = "SyncOperation",
                ItemId = recordedOperation?.OperationId ?? Guid.NewGuid().ToString("N"),
                Operation = recordedOperation,
                Success = false,
                Error = ex.Message,
                Timestamp = DateTime.Now
            });

            var failedOp = new SyncOperation
            {
                DeviceCode = deviceCode,
                OperationType = operationType,
                Data = data,
                Timestamp = DateTime.Now,
                AttemptCount = 1
            };

            AddPendingOperation(deviceCode, failedOp);

            Console.WriteLine($"设备 {deviceCode} 同步失败，记录失败操作 {failedOp.OperationId}");
        }

        return Task.FromResult(result);
    }

    public async Task<bool> HasPendingOperationsAsync(string deviceCode)
    {
        await Task.CompletedTask;
        return _pendingOperations.TryGetValue(deviceCode, out var ops) && ops.Any();
    }

    public async Task<IReadOnlyList<SyncOperation>> GetPendingOperationsAsync(string deviceCode)
    {
        await Task.CompletedTask;
        return _pendingOperations.TryGetValue(deviceCode, out var ops) ? 
            ops.AsReadOnly() : new List<SyncOperation>().AsReadOnly();
    }

    public async Task AddPendingOperationAsync(string deviceCode, SyncOperation operation)
    {
        AddPendingOperation(deviceCode, operation);
        await Task.CompletedTask;
    }

    public async Task ClearPendingOperationsAsync(string deviceCode)
    {
        if (_pendingOperations.TryGetValue(deviceCode, out var ops))
        {
            ops.Clear();
        }
        await Task.CompletedTask;
    }

    public async Task<DeviceSyncInfo> GetDeviceSyncInfoAsync(string deviceCode)
    {
        await Task.CompletedTask;
        if (_deviceSyncInfos.TryGetValue(deviceCode, out var syncInfo))
        {
            return syncInfo;
        }
        
        return new DeviceSyncInfo
        {
            DeviceCode = deviceCode,
            LastSyncTime = null,
            SyncCount = 0,
            LastError = null,
            SuccessRate = 100
        };
    }

    public async Task<IReadOnlyList<DeviceSyncInfo>> GetAllDeviceSyncInfosAsync()
    {
        await Task.CompletedTask;
        return _deviceSyncInfos.Values.ToList().AsReadOnly();
    }

    public async Task RecordSyncErrorAsync(string deviceCode, string error)
    {
        if (!_deviceSyncInfos.TryGetValue(deviceCode, out var syncInfo))
        {
            syncInfo = new DeviceSyncInfo { DeviceCode = deviceCode };
            _deviceSyncInfos[deviceCode] = syncInfo;
        }
        
        syncInfo.LastError = error;
        syncInfo.LastErrorTime = DateTime.Now;
        syncInfo.ErrorCount++;
        
        // 记录同步错误
        syncInfo.LastError = error;
        syncInfo.LastErrorTime = DateTime.Now;
        syncInfo.ErrorCount++;
        
        // 更新成功率
        var totalOperations = syncInfo.SyncCount + syncInfo.ErrorCount;
        syncInfo.SuccessRate = totalOperations > 0 ? 
            (syncInfo.SyncCount * 100.0 / totalOperations) : 100.0;
        
        await Task.CompletedTask;
    }

    /// <summary>
    /// 记录设备同步操作到未同步操作队列
    /// </summary>
    private void AddPendingOperation(string deviceCode, SyncOperation operation)
    {
        var operations = _pendingOperations.GetOrAdd(deviceCode, _ => new List<SyncOperation>());
        
        lock (operations)
        {
            // 检查是否已存在相同类型的操作，时间差小于1秒，认为是重复操作
            var existingOp = operations.FirstOrDefault(op => 
                op.OperationType == operation.OperationType &&
                Math.Abs((op.Timestamp - operation.Timestamp).TotalSeconds) < 1);
            
            if (existingOp != null)
            {
                // 存在重复操作，增加尝试次数
                existingOp.AttemptCount++;
                existingOp.LastAttemptTime = DateTime.Now;
            }
            else
            {
                // 不存在重复操作，添加到队列
                operations.Add(operation);
            }
        }
    }

    /// <summary>
    /// 获取数据状态哈希值，用于比较数据是否变化
    /// </summary>
    private string GetDataStateHash(object data)
    {
        if (data == null) return "null";
        
        try
        {
            // 序列化数据为 JSON 字符串
            var json = System.Text.Json.JsonSerializer.Serialize(data);
            using var sha256 = System.Security.Cryptography.SHA256.Create();
            var hashBytes = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(json));
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
        }
        catch
        {
            // 序列化失败，使用类型名和哈希码作为替代
            return $"{data.GetType().Name}:{data.GetHashCode()}";
        }
    }

    /// <summary>
    /// 清理过期的设备同步信息和未同步操作队列中的数据
    /// </summary>
    public async Task CleanupExpiredDataAsync(TimeSpan expirationTime)
    {
        await Task.CompletedTask;
        var cutoffTime = DateTime.Now.Subtract(expirationTime);
        
        // 清理过期的设备同步时间戳
        var expiredTimestamps = _lastSyncTimestamps
            .Where(kv => kv.Value < cutoffTime)
            .Select(kv => kv.Key)
            .ToList();
        
        foreach (var deviceCode in expiredTimestamps)
        {
            _lastSyncTimestamps.TryRemove(deviceCode, out _);
        }
        
        // 清理过期的未同步操作，时间阈值为1小时
        var operationCutoffTime = DateTime.Now.Subtract(TimeSpan.FromHours(1));
        foreach (var kvp in _pendingOperations)
        {
            var operations = kvp.Value;
            lock (operations)
            {
                operations.RemoveAll(op => op.Timestamp < operationCutoffTime);
            }
        }
        
        // 清理空操作队列，避免内存泄漏
        var emptyOperationKeys = _pendingOperations
            .Where(kv => !kv.Value.Any())
            .Select(kv => kv.Key)
            .ToList();
        
        foreach (var deviceCode in emptyOperationKeys)
        {
            _pendingOperations.TryRemove(deviceCode, out _);
        }
        
        Console.WriteLine($"清理过期的设备同步信息，移除 {expiredTimestamps.Count} 条过期时间戳，移除 {emptyOperationKeys.Count} 个空操作队列");
    }
}
