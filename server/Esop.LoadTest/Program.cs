using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;

internal class LoadConfig
{
    public string BaseUrl { get; set; } = "http://localhost:5010";
    public bool UseApiAndWebMix { get; set; } = true;
    public double DownloadOnceProbability { get; set; } = 0.30; // 每阶段每 VU 下载一次的概率 (提升至 0.3)
    public double WriteOnceProbability { get; set; } = 0.01;    // 每阶段每 VU 写一次的概率
    public double WriteBatchProbability { get; set; } = 0.50;   // 写操作中使用批量接口概率
    public int MaxRetries { get; set; } = 2;                    // 失败重试次数
}

internal record ResultMetrics(
    long Success,
    long Fail,
    long Retries,
    TimeSpan Avg,
    TimeSpan P50,
    TimeSpan P95,
    TimeSpan P99,
    TimeSpan AvgTtfb,
    TimeSpan P95Ttfb,
    double Rps
);

internal record Stage(int VUs, int DurationSeconds, string Name);

internal class SysMetricsSample
{
    public DateTime Timestamp { get; init; }
    public double CpuPercent { get; init; }
    public double WorkingSetMB { get; init; }
    public int TcpConnections { get; init; }
}

class Program
{
    static async Task Main(string[] args)
    {
        var cfg = new LoadConfig();
        if (args.Length > 0 && !string.Equals(args[0], "single", StringComparison.OrdinalIgnoreCase))
            cfg.BaseUrl = args[0];

        EnsureTestDownloadFile();

        // 支持单阶段模式：参数 single <vus> [durationSeconds]
        if (args.Length > 0 && string.Equals(args[0], "single", StringComparison.OrdinalIgnoreCase))
        {
            int vus = args.Length > 1 && int.TryParse(args[1], out var v) ? v : 500;
            int dur = args.Length > 2 && int.TryParse(args[2], out var d) ? d : 60;
            EnsureTestDownloadFile();
            var stage = new Stage(vus, dur, $"SINGLE-{vus}");
            Console.WriteLine($"单阶段模式: VUs={vus}, Duration={dur}s BaseUrl={cfg.BaseUrl}");
            var (rm, _) = await RunStageAsync(cfg, stage);
            Console.WriteLine($"Result {stage.Name}: RPS={rm.Rps:F2}, succ={rm.Success}, fail={rm.Fail}, retries={rm.Retries}, p95={rm.P95.TotalMilliseconds:F1}ms, p95-ttfb={rm.P95Ttfb.TotalMilliseconds:F1}ms");
            try
            {
                var csvPath = Path.Combine(AppContext.BaseDirectory, "single-results.csv");
                bool exists = File.Exists(csvPath);
                using var sw = new StreamWriter(csvPath, append: true, Encoding.UTF8);
                if (!exists)
                {
                    sw.WriteLine("Stage,VUs,Success,Fail,Retries,RPS,AvgMs,P50Ms,P95Ms,P99Ms,AvgTTFBms,P95TTFBms");
                }
                sw.WriteLine(string.Join(',', new [] {
                    stage.Name,
                    stage.VUs.ToString(),
                    rm.Success.ToString(),
                    rm.Fail.ToString(),
                    rm.Retries.ToString(),
                    rm.Rps.ToString("F2"),
                    rm.Avg.TotalMilliseconds.ToString("F2"),
                    rm.P50.TotalMilliseconds.ToString("F2"),
                    rm.P95.TotalMilliseconds.ToString("F2"),
                    rm.P99.TotalMilliseconds.ToString("F2"),
                    rm.AvgTtfb.TotalMilliseconds.ToString("F2"),
                    rm.P95Ttfb.TotalMilliseconds.ToString("F2")
                }));
                Console.WriteLine($"已追加到 {csvPath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"单阶段 CSV 写入失败: {ex.Message}");
            }
            return;
        }

        var stages = new List<Stage>
        {
            new Stage(500, 60, "S1-500"),
            new Stage(1000, 60, "S2-1000"),
            new Stage(2000, 60, "S3-2000"),
            new Stage(3000, 60, "S4-3000"),
            new Stage(4000, 60, "S5-4000"),
            new Stage(6000, 60, "S6-6000"),
            new Stage(8000, 60, "S7-8000"),
            new Stage(10000, 60, "S8-10000"),
        };

        var stageResults = new List<(Stage stage, ResultMetrics result, List<SysMetricsSample> sys)>();
        foreach (var s in stages)
        {
            Console.WriteLine($"\n=== Stage {s.Name}: VUs={s.VUs}, Duration={s.DurationSeconds}s ===");
            var (rm, sys) = await RunStageAsync(cfg, s);
            stageResults.Add((s, rm, sys));
            Console.WriteLine($"Result {s.Name}: RPS={rm.Rps:F2}, succ={rm.Success}, fail={rm.Fail}, retries={rm.Retries}, p95={rm.P95.TotalMilliseconds:F1}ms, p95-ttfb={rm.P95Ttfb.TotalMilliseconds:F1}ms");
        }

        Console.WriteLine("\n==== p95 vs VUs ====");
        foreach (var (s, rm, _) in stageResults)
        {
            Console.WriteLine($"{s.VUs}\tFull p95={rm.P95.TotalMilliseconds:F1}ms\tTTFB p95={rm.P95Ttfb.TotalMilliseconds:F1}ms\tRPS={rm.Rps:F1}");
        }

        // 导出 CSV
        try
        {
            var csvPath = Path.Combine(AppContext.BaseDirectory, "load-results.csv");
            using var sw = new StreamWriter(csvPath, false, Encoding.UTF8);
            sw.WriteLine("Stage,VUs,Success,Fail,Retries,RPS,AvgMs,P50Ms,P95Ms,P99Ms,AvgTTFBms,P95TTFBms,AvgCPU%,MaxCPU%,AvgMemMB,MaxMemMB,AvgTcp,MaxTcp");
            foreach (var (stage, rm, sys) in stageResults)
            {
                double avgCpu = sys.Count == 0 ? 0 : sys.Where(x => x.CpuPercent >= 0).DefaultIfEmpty().Average(x => x.CpuPercent);
                double maxCpu = sys.Count == 0 ? 0 : sys.Where(x => x.CpuPercent >= 0).DefaultIfEmpty().Max(x => x.CpuPercent);
                double avgMem = sys.Count == 0 ? 0 : sys.Where(x => x.WorkingSetMB >= 0).DefaultIfEmpty().Average(x => x.WorkingSetMB);
                double maxMem = sys.Count == 0 ? 0 : sys.Where(x => x.WorkingSetMB >= 0).DefaultIfEmpty().Max(x => x.WorkingSetMB);
                double avgTcp = sys.Count == 0 ? 0 : sys.Where(x => x.TcpConnections >= 0).DefaultIfEmpty().Average(x => x.TcpConnections);
                double maxTcp = sys.Count == 0 ? 0 : sys.Where(x => x.TcpConnections >= 0).DefaultIfEmpty().Max(x => x.TcpConnections);
                sw.WriteLine(string.Join(',', new [] {
                    stage.Name,
                    stage.VUs.ToString(),
                    rm.Success.ToString(),
                    rm.Fail.ToString(),
                    rm.Retries.ToString(),
                    rm.Rps.ToString("F2"),
                    rm.Avg.TotalMilliseconds.ToString("F2"),
                    rm.P50.TotalMilliseconds.ToString("F2"),
                    rm.P95.TotalMilliseconds.ToString("F2"),
                    rm.P99.TotalMilliseconds.ToString("F2"),
                    rm.AvgTtfb.TotalMilliseconds.ToString("F2"),
                    rm.P95Ttfb.TotalMilliseconds.ToString("F2"),
                    avgCpu.ToString("F2"),
                    maxCpu.ToString("F2"),
                    avgMem.ToString("F2"),
                    maxMem.ToString("F2"),
                    avgTcp.ToString("F2"),
                    maxTcp.ToString("F2")
                }));
            }
            Console.WriteLine($"CSV 导出完成: {csvPath}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"CSV 导出失败: {ex.Message}");
        }
    }

    static async Task<(ResultMetrics, List<SysMetricsSample>)> RunStageAsync(LoadConfig cfg, Stage s)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(s.DurationSeconds));
        var token = cts.Token;

        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(1),
            MaxConnectionsPerServer = 4096,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };
        using var http = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
        http.DefaultRequestHeaders.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));
        http.DefaultRequestHeaders.AcceptEncoding.Add(new StringWithQualityHeaderValue("deflate"));

        var rand = new Random(12345 + s.VUs);
    var latencies = new ConcurrentBag<long>();
    var ttfbLatencies = new ConcurrentBag<long>();
        long success = 0, fail = 0, totalRequests = 0;
    long retries = 0;

        var startTime = DateTime.Now;
        var endTime = startTime.AddSeconds(s.DurationSeconds);

        // 系统指标采集
        var sysSamples = new List<SysMetricsSample>();
        var sysTask = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                sysSamples.Add(SampleSystem());
                await Task.Delay(TimeSpan.FromSeconds(2), token);
            }
        }, token);

        var deviceCodes = Enumerable.Range(1, 1000).Select(i => $"DEV-{i:0000}").ToArray();

        var tasks = new List<Task>(s.VUs);
        for (int i = 0; i < s.VUs; i++)
        {
            int vu = i;
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    var jitterMs = rand.Next(0, 1000);
                    await Task.Delay(jitterMs, token);

                    bool willDownload = rand.NextDouble() < cfg.DownloadOnceProbability;
                    DateTime? downloadAt = willDownload ? startTime.AddMilliseconds(rand.Next(5_000, s.DurationSeconds * 1000 - 1_000)) : null;

                    bool willWrite = rand.NextDouble() < cfg.WriteOnceProbability;
                    DateTime? writeAt = willWrite ? startTime.AddMilliseconds(rand.Next(3_000, s.DurationSeconds * 1000 - 1_000)) : null;

                    var next60 = startTime.AddMilliseconds(rand.Next(0, 60_000));
                    var next300 = startTime.AddMilliseconds(rand.Next(0, 300_000));

                    while (DateTime.Now < endTime && !token.IsCancellationRequested)
                    {
                        var now = DateTime.Now;
                        string? kind = null;
                        if (now >= next60) { kind = "q60"; next60 = now.AddSeconds(60); }
                        else if (now >= next300) { kind = "q300"; next300 = now.AddSeconds(300); }
                        else if (downloadAt.HasValue && now >= downloadAt.Value) { kind = "dl"; downloadAt = null; }
                        else if (writeAt.HasValue && now >= writeAt.Value) { kind = "wr"; writeAt = null; }
                        else
                        {
                            var nearest = new[] { next60, next300, downloadAt, writeAt }.Where(d => d.HasValue).Min();
                            var delay = nearest.HasValue ? nearest.Value - now : TimeSpan.FromMilliseconds(200);
                            if (delay < TimeSpan.Zero) delay = TimeSpan.FromMilliseconds(50);
                            await Task.Delay(delay, token);
                            continue;
                        }

                        Interlocked.Increment(ref totalRequests);
                        int attempt = 0;
                        while (true)
                        {
                            try
                            {
                                attempt++;
                                var reqSw = Stopwatch.StartNew();
                                HttpResponseMessage resp;
                                if (kind == "dl")
                                {
                                    var req = new HttpRequestMessage(HttpMethod.Get, $"{cfg.BaseUrl}/content/test-1_5mb.bin");
                                    var headersSw = Stopwatch.StartNew();
                                    resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token);
                                    headersSw.Stop();
                                    ttfbLatencies.Add(headersSw.ElapsedTicks);
                                    // 读取完整内容
                                    try { await resp.Content.ReadAsByteArrayAsync(); } catch { }
                                }
                                else if (kind == "wr")
                                {
                                    bool batch = rand.NextDouble() < cfg.WriteBatchProbability;
                                    if (batch)
                                    {
                                        var entries = Enumerable.Range(0, rand.Next(5,15)).Select(ix => new {
                                            deviceCode = deviceCodes[rand.Next(deviceCodes.Length)],
                                            level = "INFO",
                                            eventType = "loadtest",
                                            message = "perf-batch",
                                            data = new { ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), vu, seq = ix }
                                        }).ToArray();
                                        var json = new StringContent(JsonSerializer.Serialize(entries), Encoding.UTF8, "application/json");
                                        var req = new HttpRequestMessage(HttpMethod.Post, $"{cfg.BaseUrl}/api/logs/device/batch") { Content = json };
                                        var headersSw = Stopwatch.StartNew();
                                        resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token);
                                        headersSw.Stop();
                                        ttfbLatencies.Add(headersSw.ElapsedTicks);
                                        try { await resp.Content.ReadAsByteArrayAsync(); } catch { }
                                    }
                                    else
                                    {
                                        var payload = new
                                        {
                                            deviceCode = deviceCodes[rand.Next(deviceCodes.Length)],
                                            level = "INFO",
                                            eventType = "loadtest",
                                            message = "perf-signal",
                                            data = new { ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), vu }
                                        };
                                        var json = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                                        var req = new HttpRequestMessage(HttpMethod.Post, $"{cfg.BaseUrl}/api/logs/device") { Content = json };
                                        var headersSw = Stopwatch.StartNew();
                                        resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token);
                                        headersSw.Stop();
                                        ttfbLatencies.Add(headersSw.ElapsedTicks);
                                        try { await resp.Content.ReadAsByteArrayAsync(); } catch { }
                                    }
                                }
                                else
                                {
                                    HttpRequestMessage req;
                                    if (cfg.UseApiAndWebMix && rand.NextDouble() < 0.5)
                                    {
                                        var dc = Uri.EscapeDataString(deviceCodes[rand.Next(deviceCodes.Length)]);
                                        req = new HttpRequestMessage(HttpMethod.Get, $"{cfg.BaseUrl}/api/workorders/today?deviceCode={dc}");
                                    }
                                    else
                                    {
                                        req = new HttpRequestMessage(HttpMethod.Get, $"{cfg.BaseUrl}/swagger/v1/swagger.json");
                                    }
                                    var headersSw = Stopwatch.StartNew();
                                    resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token);
                                    headersSw.Stop();
                                    ttfbLatencies.Add(headersSw.ElapsedTicks);
                                    try { await resp.Content.ReadAsByteArrayAsync(); } catch { }
                                }
                                reqSw.Stop();
                                latencies.Add(reqSw.ElapsedTicks);
                                if ((int)resp.StatusCode < 400)
                                {
                                    Interlocked.Increment(ref success);
                                }
                                else
                                {
                                    Interlocked.Increment(ref fail);
                                }
                                break; // 成功或失败均结束本次尝试
                            }
                            catch
                            {
                                if (attempt <= cfg.MaxRetries)
                                {
                                    Interlocked.Increment(ref retries);
                                    await Task.Delay(50, token);
                                    continue; // 重试
                                }
                                Interlocked.Increment(ref fail);
                                break;
                            }
                        }
                    }
                }
                catch (OperationCanceledException) { }
            }, token));
        }

        await Task.WhenAll(tasks);
        try { await sysTask; } catch (OperationCanceledException) { }

        var elapsed = TimeSpan.FromSeconds(s.DurationSeconds);
        var list = latencies.Select(t => TimeSpan.FromTicks(t).TotalMilliseconds).OrderBy(x => x).ToArray();
        var ttfbList = ttfbLatencies.Select(t => TimeSpan.FromTicks(t).TotalMilliseconds).OrderBy(x => x).ToArray();
        TimeSpan avg = list.Length > 0 ? TimeSpan.FromMilliseconds(list.Average()) : TimeSpan.Zero;
        TimeSpan p50 = Percentile(list, 50);
        TimeSpan p95 = Percentile(list, 95);
        TimeSpan p99 = Percentile(list, 99);
        TimeSpan avgTtfb = ttfbList.Length > 0 ? TimeSpan.FromMilliseconds(ttfbList.Average()) : TimeSpan.Zero;
        TimeSpan p95Ttfb = Percentile(ttfbList, 95);
        double rps = totalRequests / elapsed.TotalSeconds;
        var result = new ResultMetrics(success, fail, retries, avg, p50, p95, p99, avgTtfb, p95Ttfb, rps);
        return (result, sysSamples);
    }

    static void EnsureTestDownloadFile()
    {
        try
        {
            var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Esop.Api", "Content", "test-1_5mb.bin"));
            var dir = Path.GetDirectoryName(path)!;
            Directory.CreateDirectory(dir);
            const int targetBytes = 1_500_000; // ~1.5MB
            if (!File.Exists(path) || new FileInfo(path).Length < targetBytes)
            {
                var buffer = new byte[64 * 1024];
                new Random(42).NextBytes(buffer);
                using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
                int written = 0;
                while (written < targetBytes)
                {
                    var toWrite = Math.Min(buffer.Length, targetBytes - written);
                    fs.Write(buffer, 0, toWrite);
                    written += toWrite;
                }
            }
        }
        catch { }
    }

    static TimeSpan Percentile(double[] sortedMs, double p)
    {
        if (sortedMs.Length == 0) return TimeSpan.Zero;
        var rank = (p / 100.0) * (sortedMs.Length - 1);
        int low = (int)Math.Floor(rank);
        int high = (int)Math.Ceiling(rank);
        if (low == high) return TimeSpan.FromMilliseconds(sortedMs[low]);
        var w = rank - low;
        var val = sortedMs[low] * (1 - w) + sortedMs[high] * w;
        return TimeSpan.FromMilliseconds(val);
    }

    static SysMetricsSample SampleSystem()
    {
        try
        {
            var p = Process.GetCurrentProcess();
            var cpuStart = p.TotalProcessorTime;
            var sw = Stopwatch.StartNew();
            Thread.Sleep(100);
            sw.Stop();
            var cpuEnd = p.TotalProcessorTime;
            var cpuUsedMs = (cpuEnd - cpuStart).TotalMilliseconds;
            var wallMs = sw.Elapsed.TotalMilliseconds;
            var cpuPercent = (cpuUsedMs / wallMs) * 100.0;
            var wsMb = p.WorkingSet64 / (1024.0 * 1024.0);
            int tcp = -1;
            try { tcp = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpConnections().Length; } catch { }
            return new SysMetricsSample { Timestamp = DateTime.Now, CpuPercent = Math.Max(0, Math.Min(100, cpuPercent)), WorkingSetMB = wsMb, TcpConnections = tcp };
        }
        catch
        {
            return new SysMetricsSample { Timestamp = DateTime.Now, CpuPercent = -1, WorkingSetMB = -1, TcpConnections = -1 };
        }
    }
}
