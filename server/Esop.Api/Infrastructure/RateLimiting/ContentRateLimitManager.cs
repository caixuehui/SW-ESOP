using System.Threading.RateLimiting;

namespace Esop.Api.Infrastructure.RateLimiting
{
    /// <summary>
    /// 内容目录 /content 按 IP 的并发请求限制管理器，支持动态调整限值。
    /// </summary>
    public class ContentRateLimitManager
    {
    private System.Threading.RateLimiting.PartitionedRateLimiter<HttpContext> _limiter;
        private readonly object _gate = new object();
        public int CurrentLimit { get; private set; }

        public ContentRateLimitManager(int initialLimit)
        {
            CurrentLimit = Math.Max(1, initialLimit);
            _limiter = BuildLimiter(CurrentLimit);
        }

        private static System.Threading.RateLimiting.PartitionedRateLimiter<HttpContext> BuildLimiter(int permit)
        {
            return System.Threading.RateLimiting.PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return System.Threading.RateLimiting.RateLimitPartition.GetConcurrencyLimiter(ip + ":content", _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = Math.Max(1, permit),
                    QueueLimit = 0,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                });
            });
        }

        public void UpdateLimit(int newLimit)
        {
            var limit = Math.Max(1, newLimit);
            lock (_gate)
            {
                CurrentLimit = limit;
                _limiter = BuildLimiter(limit);
            }
        }

        public async Task<bool> AcquireAsync(HttpContext ctx, CancellationToken ct)
        {
            System.Threading.RateLimiting.PartitionedRateLimiter<HttpContext> limiter;
            lock (_gate) limiter = _limiter;
            using var lease = await limiter.AcquireAsync(ctx, 1, ct);
            return lease.IsAcquired;
        }
    }
}
