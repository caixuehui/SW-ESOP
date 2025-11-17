using Esop.Api.Models.Entities;

namespace Esop.Api.Infrastructure.Logging;

/// <summary>
/// 日志接收器接口，定义统一的日志接收方法，支持后台异步写入等功能。
/// </summary>
/// <remarks>
/// 需要注意：
/// - 线程安全，避免多线程/多后台写入导致数据冲突，应保证数据一致性。
/// - 避免频繁写入内存或IO操作导致线程阻塞。
/// - 支持压缩，实现批量写入，减少等待和数据丢失风险。
/// </remarks>
public interface ILogSink
{
    /// <summary>
    /// 添加单条日志到队列。
    /// </summary>
    /// <param name="log">要添加的日志实体，不能为空。</param>
    /// <exception cref="ArgumentNullException">如果 <paramref name="log"/> 为 null，则抛出此异常。</exception>
    void Enqueue(SyncLogEntity log);

    /// <summary>
    /// 添加多条日志到队列，保证原始顺序。
    /// </summary>
    /// <param name="logs">要添加的日志实体集合，不能为空。</param>
    /// <exception cref="ArgumentNullException">如果 <paramref name="logs"/> 为 null，则抛出此异常。</exception>
    /// <remarks>
    /// 实现时应考虑批量处理，避免频繁写入内存或IO操作。
    /// 建议每次批量处理不超过100条日志，以平衡写入频率和风险。
    /// 需要保证批量写入的顺序一致性。
    /// </remarks>
    void EnqueueMany(IEnumerable<SyncLogEntity> logs);
}
