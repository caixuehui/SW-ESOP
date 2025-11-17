using Microsoft.Extensions.Hosting;
using SqlSugar;
using System.Diagnostics;

namespace Esop.Api.Infrastructure.Monitoring;

/// <summary>
/// 周期性采集与落库健康指标（CPU、内存、磁盘、QPS、平均延迟）。
/// 数据来源：Process 信息、RequestMetrics 近一分钟增量统计。
/// </summary>
public class HealthMetricsCollectorHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IWebHostEnvironment _env;
    private long _lastReq = 0;
    private double _lastDur = 0.0;

    public HealthMetricsCollectorHostedService(IServiceScopeFactory scopeFactory, IWebHostEnvironment env)
    {
        _scopeFactory = scopeFactory; _env = env;
    }

    /// <summary>
    /// 每 60 秒采样一次，将多个指标批量写入 HealthMetrics 表。
    /// </summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(60);
        var proc = Process.GetCurrentProcess();
        var lastCpu = proc.TotalProcessorTime;
        var lastWall = DateTime.Now;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(interval, stoppingToken);

                proc.Refresh();
                var now = DateTime.Now;
                var cpu = proc.TotalProcessorTime;
                var wall = (now - lastWall).TotalMilliseconds;
                var cpuDelta = (cpu - lastCpu).TotalMilliseconds;
                var cpuPct = wall > 0 ? Math.Max(0, Math.Min(100, cpuDelta / wall * 100.0 / Math.Max(1, Environment.ProcessorCount))) : 0;
                lastCpu = cpu; lastWall = now;

                var memMb = proc.WorkingSet64 / 1024.0 / 1024.0;

                var contentRoot = Path.Combine(_env.ContentRootPath, "Content");
                var drive = new DriveInfo(Path.GetPathRoot(contentRoot)!);
                var diskFreePct = drive.TotalSize > 0 ? (drive.AvailableFreeSpace * 100.0 / drive.TotalSize) : 0;

                var totalReq = Interlocked.Read(ref RequestMetrics.TotalRequests);
                var totalDur = Volatile.Read(ref RequestMetrics.TotalDurationSeconds);
                var deltaReq = totalReq - _lastReq;
                var deltaDur = totalDur - _lastDur;
                _lastReq = totalReq; _lastDur = totalDur;
                var qps = deltaReq > 0 ? deltaReq / 60.0 : 0.0;
                var latencyMs = deltaReq > 0 ? (deltaDur / deltaReq) * 1000.0 : 0.0;

                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
                var nowUtc = DateTime.Now;
                var diskLabel = Path.GetPathRoot(contentRoot) ?? string.Empty;
                var rows = new List<Esop.Api.Models.Entities.HealthMetricEntity>
                {
                    new() { Metric = "Cpu", Value = (decimal)Math.Round(cpuPct, 2), Labels = string.Empty, CreatedAt = nowUtc },
                    new() { Metric = "MemoryMB", Value = (decimal)Math.Round(memMb, 2), Labels = string.Empty, CreatedAt = nowUtc },
                    new() { Metric = "DiskFreePct", Value = (decimal)Math.Round(diskFreePct, 2), Labels = diskLabel, CreatedAt = nowUtc },
                    new() { Metric = "Qps", Value = (decimal)Math.Round(qps, 3), Labels = string.Empty, CreatedAt = nowUtc },
                    new() { Metric = "LatencyMs", Value = (decimal)Math.Round(latencyMs, 2), Labels = string.Empty, CreatedAt = nowUtc }
                };
                await db.Insertable(rows).ExecuteCommandAsync();
            }
            catch (OperationCanceledException) { }
            catch { }
        }
    }
}
