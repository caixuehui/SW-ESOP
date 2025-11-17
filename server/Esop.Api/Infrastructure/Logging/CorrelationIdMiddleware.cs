using System.Diagnostics;
using Serilog.Context;

namespace Esop.Api.Infrastructure.Logging
{
    /// <summary>
    /// 中间件用于从请求头中提取 Correlation ID 并将其添加到 Serilog 日志上下文。
    /// </summary>
    /// <remarks>
    /// - 从请求头中提取 X-Correlation-ID 值。
    /// - 如果不存在，则生成新的 Correlation ID。
    /// - 将 Correlation ID 添加到 Serilog 日志上下文，方便日志跟踪。
    /// </remarks>
    public class CorrelationIdMiddleware
    {
        private const string HeaderName = "X-Correlation-ID";
        private readonly RequestDelegate _next;

        public CorrelationIdMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task Invoke(HttpContext context)
        {
            var cid = context.Request.Headers.TryGetValue(HeaderName, out var values)
                ? values.ToString()
                : null;
            if (string.IsNullOrWhiteSpace(cid))
            {
                cid = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("n");
            }

            context.Response.Headers[HeaderName] = cid;

            using (LogContext.PushProperty("CorrelationId", cid))
            {
                await _next(context);
            }
        }
    }
}
