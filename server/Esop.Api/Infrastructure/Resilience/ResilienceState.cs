using System.Collections.Concurrent;

namespace Esop.Api.Infrastructure.Resilience
{
    /// <summary>
    /// 断路器状态管理类，用于存储和管理每个操作的断路器状态。
    /// 包括失败次数、窗口开始时间、断路器打开时间等。
    /// </summary>
    public class ResilienceState
    {
        private class Bucket
        {
            public int Failures;
            public DateTime WindowStartUtc;
            public DateTime? OpenUntilUtc;
        }

        private readonly ConcurrentDictionary<string, Bucket> _buckets = new();

        public bool IsOpen(string key, TimeSpan breakDuration, out TimeSpan? remaining)
        {
            remaining = null;
            var b = _buckets.GetOrAdd(key, _ => new Bucket { WindowStartUtc = DateTime.Now });
            var openUntil = b.OpenUntilUtc;
            if (openUntil.HasValue)
            {
                var left = openUntil.Value - DateTime.Now;
                if (left > TimeSpan.Zero)
                {
                    remaining = left;
                    return true;
                }
                else
                {
                    // 断路器已关闭，重置失败次数和窗口开始时间
                    b.OpenUntilUtc = null;
                    b.Failures = 0;
                    b.WindowStartUtc = DateTime.Now;
                }
            }
            return false;
        }

        public void OnSuccess(string key, TimeSpan samplingWindow)
        {
            var b = _buckets.GetOrAdd(key, _ => new Bucket { WindowStartUtc = DateTime.Now });
            // 成功时，重置失败次数和窗口开始时间
            if (DateTime.Now - b.WindowStartUtc > samplingWindow)
            {
                b.WindowStartUtc = DateTime.Now;
                b.Failures = 0;
            }
            else if (b.Failures > 0)
            {
                b.Failures = Math.Max(0, b.Failures - 1);
            }
        }

        public void OnFailure(string key, TimeSpan samplingWindow, int threshold, TimeSpan breakDuration)
        {
            var b = _buckets.GetOrAdd(key, _ => new Bucket { WindowStartUtc = DateTime.Now });
            if (DateTime.Now - b.WindowStartUtc > samplingWindow)
            {
                b.WindowStartUtc = DateTime.Now;
                b.Failures = 1;
                return;
            }

            b.Failures++;
            if (b.Failures >= threshold)
            {
                b.OpenUntilUtc = DateTime.Now + breakDuration;
            }
        }
    }
}
