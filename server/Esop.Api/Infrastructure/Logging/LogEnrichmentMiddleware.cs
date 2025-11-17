using Serilog.Context;

namespace Esop.Api.Infrastructure.Logging
{
    /// <summary>
    /// 中间件用于从请求的 Header、Route、Query 中提取 DeviceCode、WorkOrderId、JobId 并添加到日志上下文，方便统一日志追踪。
    /// 优先级顺序为 HttpContext.Items -> Header -> Route -> Query
    /// </summary>
    public class LogEnrichmentMiddleware
    {
        private readonly RequestDelegate _next;
        public const string KeyDevice = "DeviceCode";
        public const string KeyWorkOrder = "WorkOrderId";
        public const string KeyJob = "JobId";

        public LogEnrichmentMiddleware(RequestDelegate next) => _next = next;

        public async Task Invoke(HttpContext ctx)
        {
            string? dev = TryGet(ctx, KeyDevice, new[] { "X-Device-Code", "deviceCode", "device" });
            string? wo = TryGet(ctx, KeyWorkOrder, new[] { "X-WorkOrder-Id", "workOrderId", "orderId" });
            string? job = TryGet(ctx, KeyJob, new[] { "X-Job-Id", "jobId" });

            using (LogContext.PushProperty(KeyDevice, dev ?? string.Empty))
            using (LogContext.PushProperty(KeyWorkOrder, wo ?? string.Empty))
            using (LogContext.PushProperty(KeyJob, job ?? string.Empty))
            {
                await _next(ctx);
            }
        }

        private static string? TryGet(HttpContext ctx, string itemKey, string[] aliases)
        {
            if (ctx.Items.TryGetValue(itemKey, out var v) && v is string s && !string.IsNullOrWhiteSpace(s)) return s;
            foreach (var a in aliases)
            {
                if (ctx.Request.Headers.TryGetValue(a, out var hv) && !string.IsNullOrWhiteSpace(hv)) return hv.ToString();
            }
            var ep = ctx.GetEndpoint();
            if (ep != null)
            {
                var rv = ctx.Request.RouteValues;
                foreach (var a in aliases)
                {
                    if (rv.TryGetValue(a, out var rvv) && rvv is string rs && !string.IsNullOrWhiteSpace(rs)) return rs;
                }
            }
            var q = ctx.Request.Query;
            foreach (var a in aliases)
            {
                if (q.TryGetValue(a, out var qv) && !string.IsNullOrWhiteSpace(qv)) return qv.ToString();
            }
            return null;
        }
    }
}
