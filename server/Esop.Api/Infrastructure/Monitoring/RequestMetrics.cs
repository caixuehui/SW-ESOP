using System.Diagnostics;
using System.Threading;

namespace Esop.Api.Infrastructure.Monitoring;

/// <summary>
/// 请求指标统计，累计请求次数和总耗时，用于计算平均响应时间和 QPS 等指标。
/// </summary>
public static class RequestMetrics
{
    /// <summary>
    /// 累计请求总次数。
    /// </summary>
    public static long TotalRequests = 0;
    /// <summary>
    /// 累计请求总耗时，除以 TotalRequests 得到平均响应时间。
    /// </summary>
    public static double TotalDurationSeconds = 0.0; // 累计请求总耗时，单位秒
}

/// <summary>
/// 请求中间件统计每次请求耗时并累加到 RequestMetrics。
/// </summary>
public class RequestMetricsMiddleware
{
    private readonly RequestDelegate _next;

    /// <summary>
    /// 请求中间件统计每次请求耗时并累加到 RequestMetrics。
    /// <param name="next">下一个中间件委托。</param>
    /// <remarks>
    /// 统计请求耗时并累加到 RequestMetrics.TotalDurationSeconds。
    /// </remarks>
    /// <remarks>
    /// 统计请求耗时并累加到 RequestMetrics.TotalDurationSeconds。
    /// </remarks>
    /// </summary>
    public RequestMetricsMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    /// <summary>
    /// 调用下一个中间件并统计请求耗时，将耗时累加到 RequestMetrics。
    /// <param name="context">HTTP 请求上下文。</param>
    /// <returns>任务完成时的 HTTP 响应。</returns>
    /// </summary>
    public async Task Invoke(HttpContext context)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            await _next(context);
        }
        finally
        {
            sw.Stop();
            Interlocked.Increment(ref RequestMetrics.TotalRequests);
            double sec = sw.Elapsed.TotalSeconds;
            double orig, updated;
            do
            {
                orig = RequestMetrics.TotalDurationSeconds;
                updated = orig + sec;
            } while (Interlocked.CompareExchange(ref RequestMetrics.TotalDurationSeconds, updated, orig) != orig);
        }
    }
}
