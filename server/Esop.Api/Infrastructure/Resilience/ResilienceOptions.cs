namespace Esop.Api.Infrastructure.Resilience
{
    public class ResilienceOptions
    {
        public RetryOptions Retry { get; set; } = new RetryOptions();
        public CircuitBreakerOptions CircuitBreaker { get; set; } = new CircuitBreakerOptions();

        public class RetryOptions
        {
            public bool Enabled { get; set; } = true;
            public int MaxRetries { get; set; } = 2; // 最大重试次数
            public int BaseDelayMs { get; set; } = 100; // 初始重试延迟毫秒数
            public string[] Methods { get; set; } = new[] { "GET" }; // 默认为 GET 方法
        }

        public class CircuitBreakerOptions
        {
            public bool Enabled { get; set; } = true;
            public int FailureThresholdCount { get; set; } = 10; // 失败阈值次数
            public int SamplingWindowSeconds { get; set; } = 60; // 采样窗口秒数
            public int BreakDurationSeconds { get; set; } = 30; // 断路器打开后的持续时间秒数
            public string[] Methods { get; set; } = new[] { "GET" }; // 默认为 GET 方法
        }
    }
}
