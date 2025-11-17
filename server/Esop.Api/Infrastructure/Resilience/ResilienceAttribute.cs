using Microsoft.AspNetCore.Mvc.Filters;

namespace Esop.Api.Infrastructure.Resilience
{
    /// <summary>
    /// 重试和断路器特性，用于标记需要应用重试和断路器策略的操作或控制器。
    /// 由全局 ResilienceActionFilter 读取并执行相应策略。
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
    public sealed class ResilienceAttribute : Attribute
    {
        public bool EnableRetry { get; set; } = true;
        public bool EnableCircuitBreaker { get; set; } = true;
    }
}
