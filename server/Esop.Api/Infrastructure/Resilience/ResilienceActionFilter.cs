using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Esop.Api.Infrastructure.Resilience
{
    /// <summary>
    /// 全局动作过滤器，处理带有 ResilienceAttribute 的操作，应用重试和断路器策略。
    /// </summary>
    public class ResilienceActionFilter : IAsyncActionFilter
    {
        private readonly ResilienceState _state;
        private readonly IOptions<ResilienceOptions> _options;

        public ResilienceActionFilter(ResilienceState state, IOptions<ResilienceOptions> options)
        {
            _state = state;
            _options = options;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var attr = context.ActionDescriptor.EndpointMetadata?.OfType<ResilienceAttribute>()?.FirstOrDefault()
                       ?? context.Controller.GetType().GetCustomAttributes(typeof(ResilienceAttribute), true).FirstOrDefault() as ResilienceAttribute;

            if (attr == null)
            {
                await next();
                return;
            }

            var httpMethod = context.HttpContext.Request.Method?.ToUpperInvariant() ?? "GET";
            var key = httpMethod + " " + context.HttpContext.Request.Path.Value;
            var cfg = _options.Value;

            // 应用断路器策略
            if (attr.EnableCircuitBreaker && cfg.CircuitBreaker.Enabled && cfg.CircuitBreaker.Methods.Contains(httpMethod))
            {
                if (_state.IsOpen(key, TimeSpan.FromSeconds(cfg.CircuitBreaker.BreakDurationSeconds), out var remaining))
                {
                    context.Result = new StatusCodeResult(StatusCodes.Status503ServiceUnavailable);
                    return;
                }
            }

            int attempts = 0;
            Exception? lastEx = null;
            var maxRetries = (attr.EnableRetry && cfg.Retry.Enabled && cfg.Retry.Methods.Contains(httpMethod)) ? cfg.Retry.MaxRetries : 0;

            do
            {
                try
                {
                    var executed = await next();
                    if (executed.Exception == null || executed.ExceptionHandled)
                    {
                        // 成功时重置断路器状态
                        _state.OnSuccess(key, TimeSpan.FromSeconds(cfg.CircuitBreaker.SamplingWindowSeconds));
                        return;
                    }
                    lastEx = executed.Exception;
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                }

                attempts++;
                // 记录失败次数，触发断路器打开状态
                if (attr.EnableCircuitBreaker && cfg.CircuitBreaker.Enabled && cfg.CircuitBreaker.Methods.Contains(httpMethod))
                {
                    _state.OnFailure(key,
                        TimeSpan.FromSeconds(cfg.CircuitBreaker.SamplingWindowSeconds),
                        cfg.CircuitBreaker.FailureThresholdCount,
                        TimeSpan.FromSeconds(cfg.CircuitBreaker.BreakDurationSeconds));
                }

                if (attempts > maxRetries)
                {
                    break;
                }
                // 指数退避策略，每次重试延迟增加一倍
                var delayMs = cfg.Retry.BaseDelayMs * (int)Math.Pow(2, attempts - 1);
                await Task.Delay(delayMs, context.HttpContext.RequestAborted);
            }
            while (attempts <= maxRetries);

            // 重试次数用完仍失败，返回 500 错误
            if (lastEx != null)
            {
                context.Result = new StatusCodeResult(StatusCodes.Status500InternalServerError);
            }
        }
    }
}
