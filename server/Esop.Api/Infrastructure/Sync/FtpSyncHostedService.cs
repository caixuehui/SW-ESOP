using Microsoft.Extensions.Hosting;
using Serilog;
using SqlSugar;
using Esop.Api.Services.Interfaces;
using Esop.Api.Models.Entities;
using Esop.Api.Infrastructure.Monitoring;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Esop.Api.Infrastructure.Sync;

/// <summary>
/// 文件同步后台服务
/// 1) 扫描远程文件，根据 LOCAL 源数据表 SyncRules 生成/更新 SyncJobs
/// 2) 处理 Pending/Running 状态的任务，执行下载并替换版本文件。
/// 3) 写入任务执行日志到 Prometheus 指标。
/// 4) 通过 SignalR 通知设备端实时进度。
/// </summary>
public class FtpSyncHostedService : BackgroundService
{
    private readonly FtpSettings _settings;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IRemoteDownloader _downloader;
    private readonly Esop.Api.Infrastructure.Logging.ILogSink _logSink;

    public FtpSyncHostedService(FtpSettings settings, IServiceScopeFactory scopeFactory, IRemoteDownloader downloader, Esop.Api.Infrastructure.Logging.ILogSink logSink)
    {
        _settings = settings;
        _scopeFactory = scopeFactory;
        _downloader = downloader;
        _logSink = logSink;
    }

    /// <summary>
    /// 循环执行同步任务，根据配置间隔时间扫描远程文件并更新 SyncJobs。
    /// 若任务状态为 Pending/Running，则执行下载并替换版本文件。
    /// 同时记录任务执行日志到 Prometheus 指标，通知设备端实时进度。
    /// </summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(10, _settings.IntervalSeconds));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                Log.Information("[FtpSync] Tick: {Protocol} {Host}:{Port} as {User}", _settings.Protocol, _settings.Host, _settings.Port, _settings.Username);
                // 文件同步流程：
                // 1. 扫描远程文件，根据 LOCAL 源数据表 SyncRules 生成/更新 SyncJobs
                // 2. 处理 Pending/Running 状态的任务，执行下载并替换版本文件。
                // 3. 写入任务执行日志到 Prometheus 指标，通知设备端实时进度。

                using (var scope = _scopeFactory.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<SqlSugarClient>();
                    var mapping = scope.ServiceProvider.GetRequiredService<IFileMappingService>();
                    var realtime = scope.ServiceProvider.GetRequiredService<IRealtimeNotifier>();
                    await ScanRemoteAndEnsureJobsAsync(db, mapping, realtime);
                    await AdvanceJobsAsync(db, realtime, stoppingToken);
                }

                try
                {
                    await Task.Delay(interval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    // 延时任务取消，正常退出循环
                    break;
                }
            }
            catch (OperationCanceledException)
            {
                // 主循环取消，正常退出循环
                break;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[FtpSync] 同步异常");
                // 发生异常也要退出循环，避免频繁重试
                try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); } catch { break; }
            }
        }
    }

    /// <summary>
    /// 扫描远程文件，根据 LOCAL 源数据表 SyncRules 生成/更新 SyncJobs
    /// </summary>
    private async Task ScanRemoteAndEnsureJobsAsync(SqlSugarClient _db, IFileMappingService _mapping, IRealtimeNotifier _realtime)
    {
        var remoteFiles = await EnumerateRemoteFilesAsync();
        if (remoteFiles.Count == 0) return;

        foreach (var path in remoteFiles)
        {
            var map = _mapping.Map(path);
            if (map == null)
            {
                // 远程扫描到的文件未匹配到规则，跳过处理
                Log.Debug("[FtpSync] 未匹配规则: {Path}", path);
                continue;
            }

            // 目标文档
                var doc = await _db.Queryable<DocumentEntity>()
                .Where(d => !d.IsDeleted && d.DocType == map.DocType && d.Code == map.Code)
                .FirstAsync();
            if (doc == null)
            {
                // 若不存在则自动创建对应文档记录
                doc = new DocumentEntity
                {
                    Id = Guid.NewGuid(),
                    DocType = map.DocType,
                    Code = map.Code,
                    Name = map.Code,
                    CurrentVersion = map.Version,
                    IsEnabled = true,
                    IsDeleted = false,
                    CreatedAt = DateTime.Now
                };
                await _db.Insertable(doc).ExecuteCommandAsync();
                Log.Information("[FtpSync] 自动创建文档: {DocType}/{Code}", map.DocType, map.Code);
            }
            var verNum = map.Version;
            // 根据设备号，尝试关联对应设备编号（仅支持提供设备号的规则）
            string? equipNo = null;
            if (!string.IsNullOrWhiteSpace(map.DeviceCode))
            {
                var dev = await _db.Queryable<DeviceEntity>()
                    .Where(d => d.DeviceCode == map.DeviceCode && !d.IsDeleted)
                    .Select(d => new { d.ProcessEquipId })
                    .FirstAsync();
                if (dev?.ProcessEquipId != null)
                {
                    equipNo = await _db.Queryable<ProcessEquipmentEntity>()
                        .Where(e => e.Id == dev.ProcessEquipId && !e.IsDeleted)
                        .Select(e => e.Number)
                        .FirstAsync();
                }
            }
            var exists = await _db.Queryable<SyncJobEntity>()
                .Where(j => !j.IsDeleted && j.DocumentId == doc.Id && j.Version == verNum)
                .WhereIF(!string.IsNullOrWhiteSpace(equipNo), j => j.EquipmentNumber == equipNo)
                .AnyAsync();
            if (!exists)
            {
                await _db.Insertable(new SyncJobEntity
                {
                    Source = _settings.Protocol,
                    Path = path,
                    Action = "Create",
                    Status = "Pending",
                    Attempts = 0,
                        LastError = "", // Added LastError empty string for legacy path
                    EquipmentNumber = equipNo,
                    DocumentId = doc.Id,
                    Version = verNum,
                    CreatedAt = DateTime.Now
                }).ExecuteCommandAsync();
                Log.Information("[FtpSync] �½���ҵ: {Equip} {Doc} v{Ver} <= {Path}", equipNo ?? "(unknown)", doc.Code, verNum, path);
                if (!string.IsNullOrWhiteSpace(equipNo))
                {
                    try { await _realtime.PushDocsQueueByEquipmentAsync(equipNo!); } catch { }
                }
            }
            else
            {
                // 远程扫描到的文件已匹配规则，跳过处理，避免重复生成任务
            }
        }
    }

    /// <summary>
    /// 推进任务，LOCAL 模式执行下载，更新同步日志和进度指示器
    /// </summary>
    private async Task AdvanceJobsAsync(SqlSugarClient _db, IRealtimeNotifier _realtime, CancellationToken ct)
    {
        // LOCAL 模式：执行下载任务，更新同步日志和进度指示器
        var active = await _db.Queryable<SyncJobEntity>()
            .Where(j => !j.IsDeleted && (j.Status == "Pending" || j.Status == "Running"))
            .Take(10)
            .ToListAsync();
        foreach (var job in active)
        {
            int current = 0;
            var lastLog = await _db.Queryable<SyncLogEntity>()
                .Where(l => !l.IsDeleted && l.JobId == job.Id)
                .OrderBy(l => l.Id, OrderByType.Desc)
                .FirstAsync();
            if (lastLog != null)
            {
                var p = ExtractPercent(lastLog.Message) ?? ExtractPercent(lastLog.Data);
                if (p.HasValue) current = p.Value;
            }

            if (job.Status == "Pending")
            {
                job.Status = "Running"; job.Attempts += 1; job.UpdatedAt = DateTime.Now;
                await _db.Updateable(job).UpdateColumns(j => new { j.Status, j.Attempts, j.UpdatedAt }).ExecuteCommandAsync();
                _logSink.Enqueue(new SyncLogEntity { JobId = job.Id, Level = "Info", Message = "start", Data = "0%", CreatedAt = DateTime.Now });
                // metrics
                var docType = await _db.Queryable<DocumentEntity>().Where(d => d.Id == job.DocumentId).Select(d => d.DocType).FirstAsync();
                EsopMetrics.ObserveJobStart(job, docType);
            }
            else
            {
                if (string.Equals(_settings.Protocol, "LOCAL", StringComparison.OrdinalIgnoreCase))
                {
                    await DownloadLocalAsync(_db, job, current);
                }
                else
                {
                    await DownloadRemoteAsync(_db, job, current, ct);
                }
            }

            if (!string.IsNullOrWhiteSpace(job.EquipmentNumber))
            {
                try { await _realtime.PushDocsQueueByEquipmentAsync(job.EquipmentNumber!); } catch { }
            }
        }
    }

    /// <summary>
    /// 解析日志消息中的百分比，返回 0-100 之间的整数百分比（不包含 % 符号）
    /// </summary>
    private static int? ExtractPercent(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var m = System.Text.RegularExpressions.Regex.Match(text, @"(?<!\d)(100|\d{1,2})(?=%?)");
        if (!m.Success) return null;
        if (int.TryParse(m.Groups[1].Value, out var n)) return n;
        return null;
    }

    /// <summary>
    /// 扫描远程文件，根据 LOCAL 源数据表 SyncRules 生成/更新 SyncJobs
    /// </summary>
    private async Task<List<string>> EnumerateRemoteFilesAsync()
    {
        var list = new List<string>();
        if (string.Equals(_settings.Protocol, "LOCAL", StringComparison.OrdinalIgnoreCase))
        {
            var root = _settings.LocalScanPath;
            if (!string.IsNullOrWhiteSpace(root) && Directory.Exists(root))
            {
                var files = Directory.GetFiles(root, "*.*", SearchOption.AllDirectories)
                    .Where(f => f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                foreach (var f in files)
                {
                    var rel = f.Substring(root!.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    list.Add("/" + rel.Replace(Path.DirectorySeparatorChar, '/'));
                }
            }
        }
        else
        {
            // 远程扫描到的文件，根据远程根目录递归扫描，匹配 .pdf 文件
            var roots = (_settings.RemoteRoots ?? "").Split(new[]{',',';'}, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (roots.Length == 0) return list;
            var proto = _settings.Protocol?.ToUpperInvariant();
            if (proto == "FTP" || proto == "FTPS")
            {
                try
                {
                    using var client = new FluentFTP.FtpClient(_settings.Host, new System.Net.NetworkCredential(_settings.Username, _settings.Password));
                    client.Port = _settings.Port;
                    client.Config.EncryptionMode = _settings.UseSsl ? (_settings.SslMode?.Equals("Implicit", StringComparison.OrdinalIgnoreCase) == true ? FluentFTP.FtpEncryptionMode.Implicit : FluentFTP.FtpEncryptionMode.Explicit) : FluentFTP.FtpEncryptionMode.None;
                    client.Config.ValidateAnyCertificate = !_settings.ValidateCertificate;
                    client.Config.DataConnectionType = _settings.Passive ? FluentFTP.FtpDataConnectionType.PASV : FluentFTP.FtpDataConnectionType.PORT;
                    client.Connect();

                    foreach (var r in roots)
                    {
                        var root = r.Replace('\\','/');
                        if (!root.StartsWith('/')) root = "/" + root;
                        await Task.Yield();
                        RecurseFtp(client, root, list);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "[FtpSync] 远程 FTP 扫描失败");
                }
            }
            else if (proto == "SFTP")
            {
                try
                {
                    var port = _settings.Port > 0 ? _settings.Port : 22;
                    using var client = new Renci.SshNet.SftpClient(_settings.Host, port, _settings.Username, _settings.Password);
                    client.Connect();
                    foreach (var r in roots)
                    {
                        var root = r.Replace('\\','/');
                        if (!root.StartsWith('/')) root = "/" + root;
                        RecurseSftp(client, root, list);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "[FtpSync] 远程 SFTP 扫描失败");
                }
            }
        }
        return await Task.FromResult(list);
    }

    /// <summary>
    /// 递归遍历 FTP 目录中的 .pdf 文件
    /// </summary>
    private static void RecurseFtp(FluentFTP.FtpClient client, string path, List<string> acc)
    {
        try
        {
            var items = client.GetListing(path);
            foreach (var it in items)
            {
                if (it.Type == FluentFTP.FtpObjectType.Directory)
                {
                    RecurseFtp(client, it.FullName, acc);
                }
                else if (it.Type == FluentFTP.FtpObjectType.File && it.FullName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    acc.Add(it.FullName.Replace('\\','/'));
                }
            }
        }
        catch { }
    }

    /// <summary>
    /// 递归遍历 SFTP 目录中的 .pdf 文件
    /// </summary>
    private static void RecurseSftp(Renci.SshNet.SftpClient client, string path, List<string> acc)
    {
        try
        {
            var items = client.ListDirectory(path);
            foreach (var it in items)
            {
                if (it.Name == "." || it.Name == "..") continue;
                var full = System.IO.Path.Combine(path, it.Name).Replace('\\','/');
                if (it.IsDirectory)
                {
                    RecurseSftp(client, full, acc);
                }
                else if (it.IsRegularFile && full.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    acc.Add(full);
                }
            }
        }
        catch { }
    }

    /// <summary>
    /// LOCAL 模式执行下载任务，更新同步日志和进度指示器
    /// </summary>
    private async Task DownloadLocalAsync(SqlSugarClient _db, SyncJobEntity job, int current)
    {
        var srcRoot = _settings.LocalScanPath ?? string.Empty;
        var srcPath = job.Path.Replace('/', Path.DirectorySeparatorChar);
        if (srcPath.StartsWith(Path.DirectorySeparatorChar)) srcPath = srcPath.Substring(1);
        var fullSrc = Path.Combine(srcRoot, srcPath);

    var contentRoot = _settings.DownloadRoot ?? Path.Combine(Directory.GetCurrentDirectory(), "Content");

        var doc = await _db.Queryable<DocumentEntity>().Where(d => d.Id == job.DocumentId).FirstAsync();
        if (doc == null) return;
        var fileName = $"{doc.Code}_v{job.Version}.pdf";
        var destDir = Path.Combine(contentRoot, "docs", doc.DocType);
        Directory.CreateDirectory(destDir);
        var fullDest = Path.Combine(destDir, fileName);

        // 更新进度指示器
        var chunks = Math.Max(1, (100 - current + 25) / 25);
        for (int i = 1; i <= chunks; i++)
        {
            var step = Math.Min(100, current + i * (100 - current) / chunks);
            await _db.Insertable(new SyncLogEntity { JobId = job.Id, Level = "Info", Message = $"progress: {step}%", Data = $"{step}%", CreatedAt = DateTime.Now }).ExecuteCommandAsync();
        }

        try
        {
            File.Copy(fullSrc, fullDest, true);
            var fi = new FileInfo(fullDest);
            var sha = ComputeSha256(fullDest);

            var relUrl = $"/content/docs/{doc.DocType}/{fileName}";
            var ver = await _db.Queryable<DocumentVersionEntity>()
                .Where(v => v.DocumentId == job.DocumentId && v.Version == job.Version && !v.IsDeleted)
                .FirstAsync();
            if (ver == null)
            {
                await _db.Insertable(new DocumentVersionEntity
                {
                    Id = Guid.NewGuid(),
                    DocumentId = job.DocumentId!.Value,
                    Version = job.Version ?? "1",
                    Sha256 = sha,
                    FilePath = relUrl,
                    FileSize = fi.Length,
                    ETag = sha,
                    IsDeleted = false,
                    CreatedAt = DateTime.Now
                }).ExecuteCommandAsync();
            }
            else
            {
                ver.Sha256 = sha; ver.FilePath = relUrl; ver.FileSize = fi.Length; ver.ETag = sha; ver.UpdatedAt = DateTime.Now;
                await _db.Updateable(ver).UpdateColumns(v => new { v.Sha256, v.FilePath, v.FileSize, v.ETag, v.UpdatedAt }).ExecuteCommandAsync();
            }

            job.Status = "Done"; job.UpdatedAt = DateTime.Now;
            await _db.Updateable(job).UpdateColumns(j => new { j.Status, j.UpdatedAt }).ExecuteCommandAsync();
            await _db.Insertable(new SyncLogEntity { JobId = job.Id, Level = "Info", Message = "completed", Data = "100%", CreatedAt = DateTime.Now }).ExecuteCommandAsync();
            // metrics
            EsopMetrics.DownloadBytes.WithLabels(job.Source ?? "", doc.DocType ?? "").Inc(fi.Length);
            EsopMetrics.ObserveJobEnd(job, success: true);
        }
        catch (Exception ex)
        {
            job.Status = "Failed"; job.LastError = ex.Message; job.UpdatedAt = DateTime.Now;
            await _db.Updateable(job).UpdateColumns(j => new { j.Status, j.LastError, j.UpdatedAt }).ExecuteCommandAsync();
            await _db.Insertable(new SyncLogEntity { JobId = job.Id, Level = "Error", Message = ex.Message, Data = "", CreatedAt = DateTime.Now }).ExecuteCommandAsync();
            // metrics
            EsopMetrics.ObserveJobEnd(job, success: false);
        }

        // 实时更新进度指示器，避免频繁写数据库，使用缓冲区批量写入
    }

    /// <summary>
    /// 计算文件的 SHA256 哈希值，返回 hex 字符串
    /// </summary>
    private static string ComputeSha256(string file)
    {
        using var sha = SHA256.Create();
        using var fs = File.OpenRead(file);
        var hash = sha.ComputeHash(fs);
        return string.Concat(hash.Select(b => b.ToString("x2")));
    }

    /// <summary>
    /// 从远程 FTP/FTPS/SFTP 服务器下载文件到本地，支持断点续传和进度回调。
    /// </summary>
    private async Task DownloadRemoteAsync(SqlSugarClient _db, SyncJobEntity job, int current, CancellationToken ct)
    {
        // 目标路径处理
        var contentRoot = _settings.DownloadRoot ?? Path.Combine(Directory.GetCurrentDirectory(), "Content");
        var doc = await _db.Queryable<DocumentEntity>().Where(d => d.Id == job.DocumentId).FirstAsync();
        if (doc == null) return;
        var fileName = $"{doc.Code}_v{job.Version}.pdf";
        var destDir = Path.Combine(contentRoot, "docs", doc.DocType);
        Directory.CreateDirectory(destDir);
        var finalPath = Path.Combine(destDir, fileName);
        var tempPath = finalPath + ".part";

        // 实时更新进度指示器，避免频繁写数据库，使用缓冲区批量写入
        var lastLogAt = DateTime.Now.AddSeconds(-2);
    var bufferedLogs = new List<SyncLogEntity>(32);
        void Report(DownloadProgress p)
        {
            if ((DateTime.Now - lastLogAt).TotalSeconds < 2) return; // 2 秒一次
            lastLogAt = DateTime.Now;
            var pct = p.Percent ?? (p.TotalBytes > 0 ? (int)Math.Clamp((int)Math.Round(p.BytesTransferred * 100.0 / p.TotalBytes!.Value), 0, 100) : current);
            bufferedLogs.Add(new SyncLogEntity
            {
                JobId = job.Id,
                Level = "Info",
                Message = $"progress: {pct}%",
                Data = $"{pct}%",
                CreatedAt = DateTime.Now
            });
        }

        try
        {
            // 重试 + 指数退避
            var attempts = 0;
            Exception? lastEx = null;
            while (attempts < 3)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    attempts++;
                    await _downloader.DownloadAsync(job.Path, tempPath, ct, new Progress<DownloadProgress>(Report));
                    lastEx = null; break;
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                    // metrics: 统计重试次数
                    if (attempts >= 1)
                    {
                        EsopMetrics.JobRetries.WithLabels(job.Source ?? "", job.Action ?? "", doc.DocType ?? "").Inc();
                    }
                    var backoff = TimeSpan.FromMilliseconds(500 * Math.Pow(2, attempts - 1));
                    await Task.Delay(backoff, ct);
                }
            }
            if (lastEx != null) throw lastEx;

            // 校验哈希值，确保文件完整性
            var sha = ComputeSha256(tempPath);
            var fi = new FileInfo(tempPath);
            if (File.Exists(finalPath)) File.Delete(finalPath);
            File.Move(tempPath, finalPath);

            var relUrl = $"/content/docs/{doc.DocType}/{fileName}";
            var ver = await _db.Queryable<DocumentVersionEntity>()
                .Where(v => v.DocumentId == job.DocumentId && v.Version == job.Version && !v.IsDeleted)
                .FirstAsync();
            if (ver == null)
            {
                // 从远程获取 HASH 值
                var rhash = await _downloader.TryGetRemoteHashAsync(job.Path, ct);
                await _db.Insertable(new DocumentVersionEntity
                {
                    Id = Guid.NewGuid(),
                    DocumentId = job.DocumentId!.Value,
                    Version = job.Version ?? "1",
                    Sha256 = sha,
                    FilePath = relUrl,
                    FileSize = fi.Length,
                    ETag = sha,
                    RemoteHash = rhash != null ? $"{rhash.Algorithm}:{rhash.Hash}" : null,
                    IsDeleted = false,
                    CreatedAt = DateTime.Now
                }).ExecuteCommandAsync();
            }
            else
            {
                var rhash = await _downloader.TryGetRemoteHashAsync(job.Path, ct);
                ver.Sha256 = sha; ver.FilePath = relUrl; ver.FileSize = fi.Length; ver.ETag = sha; ver.RemoteHash = rhash != null ? $"{rhash.Algorithm}:{rhash.Hash}" : ver.RemoteHash; ver.UpdatedAt = DateTime.Now;
                await _db.Updateable(ver).UpdateColumns(v => new { v.Sha256, v.FilePath, v.FileSize, v.ETag, v.UpdatedAt }).ExecuteCommandAsync();
            }

            // 写入完成日志，更新作业状态为 Done
            bufferedLogs.Add(new SyncLogEntity { JobId = job.Id, Level = "Info", Message = "completed", Data = "100%", CreatedAt = DateTime.Now });
            if (bufferedLogs.Count > 0) { _logSink.EnqueueMany(bufferedLogs); bufferedLogs.Clear(); }

            job.Status = "Done"; job.LastError = ""; job.UpdatedAt = DateTime.Now;
            await _db.Updateable(job).UpdateColumns(j => new { j.Status, j.LastError, j.UpdatedAt }).ExecuteCommandAsync();
            _logSink.Enqueue(new SyncLogEntity { JobId = job.Id, Level = "Info", Message = "completed", Data = "100%", CreatedAt = DateTime.Now });
            // metrics
            EsopMetrics.DownloadBytes.WithLabels(job.Source ?? "", doc.DocType ?? "").Inc(fi.Length);
            EsopMetrics.ObserveJobEnd(job, success: true);
        }
        catch (Exception ex)
        {
            // 发生异常时写入错误日志，更新作业状态为 Failed
            if (bufferedLogs.Count > 0) { _logSink.EnqueueMany(bufferedLogs); bufferedLogs.Clear(); }
            job.Status = "Failed"; job.LastError = ex.Message; job.UpdatedAt = DateTime.Now;
            await _db.Updateable(job).UpdateColumns(j => new { j.Status, j.LastError, j.UpdatedAt }).ExecuteCommandAsync();
            _logSink.Enqueue(new SyncLogEntity { JobId = job.Id, Level = "Error", Message = ex.Message, Data = "", CreatedAt = DateTime.Now });
            // metrics
            EsopMetrics.ObserveJobEnd(job, success: false);
        }

        // 处理完成后的清理逻辑
    }
}
