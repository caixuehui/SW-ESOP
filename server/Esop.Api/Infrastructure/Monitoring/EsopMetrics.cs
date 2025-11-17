using System.Collections.Concurrent;
using Prometheus;
using Esop.Api.Models.Entities;

namespace Esop.Api.Infrastructure.Monitoring;

/// <summary>
/// 同步作业指标监控，提供 /metrics 端点用于 Prometheus 抓取，支持作业启动、完成、失败、重试、下载字节数等指标，以及后台日志写入指标。
/// </summary>
public static class EsopMetrics
{
    // Sync jobs
    public static readonly Counter JobsStarted = Metrics.CreateCounter(
        "esop_sync_jobs_started_total", "Number of sync jobs started.",
        new CounterConfiguration { LabelNames = new[] { "source", "action", "doctype" } });

    public static readonly Counter JobsCompleted = Metrics.CreateCounter(
        "esop_sync_jobs_completed_total", "Number of sync jobs completed successfully.",
        new CounterConfiguration { LabelNames = new[] { "source", "action", "doctype" } });

    public static readonly Counter JobsFailed = Metrics.CreateCounter(
        "esop_sync_jobs_failed_total", "Number of sync jobs failed.",
        new CounterConfiguration { LabelNames = new[] { "source", "action", "doctype" } });

    public static readonly Gauge RunningJobs = Metrics.CreateGauge(
        "esop_sync_jobs_running", "Current running sync jobs.",
        new GaugeConfiguration { LabelNames = new[] { "source", "action", "doctype" } });

    public static readonly Histogram JobDurationSeconds = Metrics.CreateHistogram(
        "esop_sync_job_duration_seconds", "Sync job execution duration in seconds.",
        new HistogramConfiguration
        {
            LabelNames = new[] { "source", "action", "doctype", "status" },
            Buckets = Histogram.ExponentialBuckets(start: 0.1, factor: 2, count: 10) // 0.1s ~ ~50s
        });

    // Retry & size/bandwidth
    public static readonly Counter JobRetries = Metrics.CreateCounter(
        "esop_sync_job_retries_total", "Total number of retry attempts for sync jobs.",
        new CounterConfiguration { LabelNames = new[] { "source", "action", "doctype" } });

    public static readonly Counter DownloadBytes = Metrics.CreateCounter(
        "esop_sync_download_bytes_total", "Total bytes downloaded by sync jobs.",
        new CounterConfiguration { LabelNames = new[] { "source", "doctype" } });

    // Log sink
    public static readonly Counter LogEnqueuedTotal = Metrics.CreateCounter(
        "esop_log_sink_enqueued_total", "Total logs enqueued to background writer.");

    public static readonly Counter LogFlushedBatches = Metrics.CreateCounter(
        "esop_log_sink_flushed_batches_total", "Total flush batches executed by background log writer.");

    public static readonly Counter LogWrittenTotal = Metrics.CreateCounter(
        "esop_log_sink_written_total", "Total log rows written to database by background writer.");

    public static readonly Gauge LogBufferSize = Metrics.CreateGauge(
        "esop_log_sink_buffer_size", "Current buffered log count pending flush.");

    public static readonly Histogram LogFlushDurationSeconds = Metrics.CreateHistogram(
        "esop_log_sink_flush_duration_seconds", "Duration of background log DB flush operations.",
        new HistogramConfiguration { Buckets = Histogram.ExponentialBuckets(0.005, 2, 10) });

    // In-flight tracking for durations
    private static readonly ConcurrentDictionary<long, (DateTime startUtc, string source, string action, string doctype)> _inflight = new();

    /// <summary>
    /// 记录同步作业的开始时间，更新 Started/Running 指标，记录作业 ID 与元数据。
    /// </summary>
    /// <param name="job">同步作业实体</param>
    /// <param name="docType">文档类型，可选</param>
    public static void ObserveJobStart(SyncJobEntity job, string? docType)
    {
        var src = job.Source ?? ""; var act = job.Action ?? ""; var dt = docType ?? "";
        JobsStarted.WithLabels(src, act, dt).Inc();
        RunningJobs.WithLabels(src, act, dt).Inc();
        _inflight[job.Id] = (DateTime.Now, src, act, dt);
    }

    /// <summary>
    /// 记录同步作业的完成时间，更新 Running 指标，根据成功/失败状态增加 Completed/Failed 指标，记录作业执行时长。
    /// </summary>
    /// <param name="job">同步作业实体</param>
    /// <param name="success">作业是否成功完成</param>
    public static void ObserveJobEnd(SyncJobEntity job, bool success)
    {
        var src = job.Source ?? ""; var act = job.Action ?? ""; var dt = "";
        if (_inflight.TryRemove(job.Id, out var s))
        {
            dt = s.doctype;
            RunningJobs.WithLabels(src, act, dt).Dec();
            if (success) JobsCompleted.WithLabels(src, act, dt).Inc(); else JobsFailed.WithLabels(src, act, dt).Inc();
            var dur = Math.Max(0.0, (DateTime.Now - s.startUtc).TotalSeconds);
            JobDurationSeconds.WithLabels(src, act, dt, success ? "success" : "failed").Observe(dur);
        }
        else
        {
            // 若未找到记录，根据 UpdatedAt/CreatedAt 计算作业执行时长（可能作业已被其他进程处理），并记录失败指标
            // 注意：此场景下作业执行时长可能为负数，需取最大值 0.0 避免 Prometheus 异常
            var start = job.UpdatedAt ?? job.CreatedAt ?? DateTime.Now;
            var dur = Math.Max(0.0, (DateTime.Now - start).TotalSeconds);
            JobDurationSeconds.WithLabels(src, act, dt, success ? "success" : "failed").Observe(dur);
        }
    }
}
