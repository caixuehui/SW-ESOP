using System.Threading.Channels;
using Esop.Api.Models.Entities;
using Microsoft.Extensions.Hosting;
using Serilog;
using SqlSugar;
using Esop.Api.Infrastructure.Monitoring;

namespace Esop.Api.Infrastructure.Logging;

/// <summary>
/// 将同步日志写入数据库的后台服务。
/// 通过有界 Channel 做削峰与批量落库，使用独立 SqlSugarClient 规避 MARS 冲突。
/// 指标：队列大小、入队计数、批次刷新次数、写入行数、刷新耗时。
/// </summary>
public class DbLogBackgroundWriterHostedService : BackgroundService, ILogSink
{
    private readonly Channel<SyncLogEntity> _channel = Channel.CreateBounded<SyncLogEntity>(new BoundedChannelOptions(4096)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true,
        SingleWriter = false
    });
    private readonly string _connStr;

    public DbLogBackgroundWriterHostedService(IConfiguration config)
    {
        _connStr = config.GetConnectionString("SqlServer") ?? throw new InvalidOperationException("Missing ConnectionStrings:SqlServer");
    }

    /// <summary>
    /// 入队单条日志（若满则丢弃最旧项）
    /// </summary>
    public void Enqueue(SyncLogEntity log)
    {
        if (_channel.Writer.TryWrite(log))
        {
            EsopMetrics.LogEnqueuedTotal.Inc();
        }
    }

    /// <summary>
    /// 批量入队日志（逐条 TryWrite）
    /// </summary>
    public void EnqueueMany(IEnumerable<SyncLogEntity> logs)
    {
        foreach (var l in logs)
        {
            if (_channel.Writer.TryWrite(l)) EsopMetrics.LogEnqueuedTotal.Inc();
        }
    }

    /// <summary>
    /// 后台消费循环：周期刷新或达阈值即批量写入数据库。
    /// </summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // 独立 SqlSugarClient，避免与主线程共享连接（规避 MARS）
        var db = new SqlSugarClient(new ConnectionConfig
        {
            ConnectionString = _connStr,
            DbType = DbType.SqlServer,
            IsAutoCloseConnection = true,
            InitKeyType = InitKeyType.Attribute
        });

        var buffer = new List<SyncLogEntity>(256);
        var flushInterval = TimeSpan.FromSeconds(2);
        var lastFlush = DateTime.Now;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                while (buffer.Count < 256 && _channel.Reader.TryRead(out var item))
                {
                    buffer.Add(item);
                }
                if (buffer.Count == 0)
                {
                    // 等待一条或超时
                    var readTask = _channel.Reader.ReadAsync(stoppingToken).AsTask();
                    var delayTask = Task.Delay(flushInterval, stoppingToken);
                    var t = await Task.WhenAny(readTask, delayTask);
                    if (t == readTask && readTask.Status == TaskStatus.RanToCompletion)
                    {
                        buffer.Add(readTask.Result);
                        // 多读尽可能多
                        while (buffer.Count < 256 && _channel.Reader.TryRead(out var more)) buffer.Add(more);
                    }
                }

                EsopMetrics.LogBufferSize.Set(buffer.Count);
                if (buffer.Count > 0 && (buffer.Count >= 100 || (DateTime.Now - lastFlush) >= flushInterval))
                {
                    var copy = buffer.ToList();
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    await db.Insertable(copy).ExecuteCommandAsync();
                    sw.Stop();
                    EsopMetrics.LogFlushedBatches.Inc();
                    EsopMetrics.LogWrittenTotal.Inc(copy.Count);
                    EsopMetrics.LogFlushDurationSeconds.Observe(sw.Elapsed.TotalSeconds);
                    buffer.Clear();
                    lastFlush = DateTime.Now;
                }
            }
            catch (OperationCanceledException ex)
            {
                 Log.Warning(ex, "DbLogBackgroundWriter flush failed");

            }
            catch (Exception ex)
            {
                Log.Warning(ex, "DbLogBackgroundWriter flush failed");
            }
        }

        if (buffer.Count > 0)
        {
            try { await db.Insertable(buffer).ExecuteCommandAsync(); } catch (Exception ex)
            {
                Log.Warning(ex, "DbLogBackgroundWriter flush failed");
            }
        }
    }
}
