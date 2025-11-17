using Esop.Api.Models.Dtos;
using Esop.Api.Services.Interfaces;
using SqlSugar;
using Esop.Api.Models.Entities;
using System.Text.RegularExpressions;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 文档服务实现
/// </summary>
public class DocumentService : IDocumentService
{
    private readonly SqlSugarClient _db;

    public DocumentService(SqlSugarClient db)
    {
        _db = db;
    }

    /// <summary>
    /// 获取文档队列视图
    /// - 指定 deviceCode 时，优先根据设备号获取相关工单及文档版本信息，若无工单则尝试根据设备号获取SyncJobs视图
    /// - 未指定设备号时，返回最近50条SyncJobs视图，合并相同文档的版本信息
    /// </summary>
    public async Task<List<DocQueueItemDto>> GetQueueAsync(string? deviceCode = null)
    {
        // 构建队列视图
        // 1) 指定 deviceCode 时，优先根据设备号获取相关工单及文档版本信息，若无工单则尝试根据设备号获取SyncJobs视图
        // 2) 未指定设备号时，返回最近50条SyncJobs视图，合并相同文档的版本信息

        if (!string.IsNullOrWhiteSpace(deviceCode))
        {
            var today = DateTime.Today;
            // 根据设备号解析设备编号   
            var equipNo = await ResolveEquipmentNumberAsync(deviceCode);
            var orders = await _db.Queryable<WorkOrderEntity>()
                .Where(w => !w.IsDeleted && w.IsEnabled)
                .WhereIF(!string.IsNullOrWhiteSpace(equipNo), w => w.EquipmentNumber == equipNo)
                .WhereIF(string.IsNullOrWhiteSpace(equipNo), w => false)
                .Where(w => SqlFunc.DateIsSame(w.ScheduleTime, today))
                .Select(w => new { w.Id })
                .ToListAsync();
            if (orders.Count == 0)
            {
                // 若无工单且设备编号解析失败时，尝试根据设备号获取SyncJobs视图
                return await BuildRecentJobsViewAsync(deviceCode);
            }
            var woIds = orders.Select(o => o.Id).ToList();

            var rels = await _db.Queryable<WorkOrderDocumentEntity>()
                .Where(r => woIds.Contains(r.WorkOrderId) && !r.IsDeleted)
                .ToListAsync();
            if (rels.Count == 0) return new List<DocQueueItemDto>();

            var docIds = rels.Select(r => r.DocumentId).Distinct().ToList();
            var docs = await _db.Queryable<DocumentEntity>()
                .Where(d => docIds.Contains(d.Id) && !d.IsDeleted && d.IsEnabled)
                .ToListAsync();
            var vers = await _db.Queryable<DocumentVersionEntity>()
                .Where(v => docIds.Contains(v.DocumentId) && !v.IsDeleted)
                .ToListAsync();

            var docMap = docs.ToDictionary(d => d.Id, d => d);
            // 筛选出需要的文档版本
            var need = rels
                .Select(r => new {
                    DocId = r.DocumentId,
                    Version = r.VersionRequired,
                })
                .GroupBy(x => x.DocId)
                .Select(g => new { DocId = g.Key, Version = g.First().Version })
                .ToList();

            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var mapNeedToVersion = new Dictionary<Guid, DocumentVersionEntity?>();
            foreach (var n in need)
            {
                if (!docMap.TryGetValue(n.DocId, out var d)) { mapNeedToVersion[n.DocId] = null; continue; }
                var verNum = n.Version ?? d.CurrentVersion;
                var v = vers.FirstOrDefault(vv => vv.DocumentId == d.Id && vv.Version == verNum);
                mapNeedToVersion[n.DocId] = v;
                if (v != null && !string.IsNullOrWhiteSpace(v.FilePath)) paths.Add(v.FilePath);
            }

            // 根据文档版本筛选SyncJobs视图，合并相同文档的版本信息
            var jobsByDoc = await _db.Queryable<SyncJobEntity>()
                .Where(j => !j.IsDeleted && j.DocumentId != null && j.Version != null)
                .WhereIF(!string.IsNullOrWhiteSpace(equipNo), j => j.EquipmentNumber == equipNo)
                .WhereIF(string.IsNullOrWhiteSpace(equipNo), j => false)
                .ToListAsync();
            var pathJobs = paths.Count == 0 ? new List<SyncJobEntity>() : await _db.Queryable<SyncJobEntity>()
                .Where(j => !j.IsDeleted && paths.Contains(j.Path))
                .ToListAsync();
            var latestJobByPath = pathJobs
                .GroupBy(j => j.Path, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First(), StringComparer.OrdinalIgnoreCase);
            var latestJobByDoc = jobsByDoc
                .GroupBy(j => new { j.DocumentId, j.Version })
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First());
            var jobsAll = latestJobByPath.Values.Concat(latestJobByDoc.Values)
                .GroupBy(j => j.Id)
                .Select(g => g.First())
                .ToList();
            var jobIds = jobsAll.Select(j => j.Id).ToList();
            var logs = jobIds.Count == 0 ? new List<SyncLogEntity>() : await _db.Queryable<SyncLogEntity>()
                .Where(l => !l.IsDeleted && jobIds.Contains(l.JobId))
                .ToListAsync();
            var lastLogByJob = logs.GroupBy(l => l.JobId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First());

            var result = new List<DocQueueItemDto>();
            foreach (var kv in mapNeedToVersion)
            {
                var docId = kv.Key;
                var d = docMap[docId];
                var v = kv.Value;
                string status; int progress; bool cached; DateTime? downloadedAt = null; string url = v?.FilePath ?? string.Empty;
                long? jobIdVal = null;
                string? failure = null; double? speed = null; int? eta = null;

                if (v == null || string.IsNullOrWhiteSpace(v.FilePath))
                {
                    status = "pending"; progress = 0; cached = false;
                }
                else
                {
                    SyncJobEntity? job = null;
                    if (latestJobByDoc.TryGetValue(new { DocumentId = (Guid?)d.Id, Version = (string?)v.Version }, out var jobDoc))
                        job = jobDoc;
                    else if (latestJobByPath.TryGetValue(v.FilePath!, out var jobPath))
                        job = jobPath;

                    if (job != null)
                    {
                        jobIdVal = job.Id;
                        var lg = lastLogByJob.TryGetValue(job.Id, out var tmp) ? tmp : null;
                        (status, progress) = MapJobStatusAndProgress(job, lg);
                        if (status == "failed") failure = job.LastError;
                        if (status == "downloading" && v != null)
                        {
                            var logsJob = logs.Where(x => x.JobId == job.Id)
                                .OrderByDescending(x => x.Id)
                                .Take(5)
                                .ToList();
                            var p1 = logsJob.FirstOrDefault();
                            var p2 = logsJob.Skip(1).FirstOrDefault();
                            var lastP = TryParsePercent(p1?.Message) ?? TryParsePercent(p1?.Data);
                            var prevP = TryParsePercent(p2?.Message) ?? TryParsePercent(p2?.Data);
                            (speed, eta) = ComputeSpeedAndEta(prevP, p2?.CreatedAt, lastP, p1?.CreatedAt, v.FileSize);
                        }
                        cached = status == "completed"; downloadedAt = cached ? (job.UpdatedAt ?? job.CreatedAt) : null;
                    }
                    else
                    {
                        // 若未找到对应SyncJob记录，则根据文档版本判断是否已完成下载
                        status = "completed"; progress = 100; cached = true; downloadedAt = null;
                    }
                }

                var verDisplay = v?.Version ?? (rels.FirstOrDefault(r => r.DocumentId == docId)?.VersionRequired ?? d.CurrentVersion);
                result.Add(new DocQueueItemDto
                {
                    Id = v?.Id.ToString() ?? d.Id.ToString(),
                    JobId = jobIdVal?.ToString(),
                    Name = d.Name,
                    Url = url,
                    Type = d.DocType,
                    Status = status,
                    Progress = progress,
                    SizeKb = (v?.FileSize ?? 0) / 1024,
                    Cached = cached,
                    CreatedAt = DateTime.Now,
                    DownloadedAt = downloadedAt,
                    FailureReason = failure,
                    SpeedKBps = speed,
                    EtaSeconds = eta,
                    Version = verDisplay
                });
            }
            return result;
        }

        // 若未指定设备号，显示最近500条SyncJobs视图，合并相同文档的版本信息
        var recentJobs = await _db.Queryable<SyncJobEntity>()
            .Where(j => !j.IsDeleted)
            .OrderBy(j => j.Id, OrderByType.Desc)
            .Take(500)
            .ToListAsync();

        var pathsAll = recentJobs.Select(j => j.Path).Distinct().ToList();
        var versAll = pathsAll.Count == 0 ? new List<DocumentVersionEntity>() : await _db.Queryable<DocumentVersionEntity>()
            .Where(v => !v.IsDeleted && pathsAll.Contains(v.FilePath))
            .ToListAsync();
        var docIdsAll = versAll.Select(v => v.DocumentId).Distinct().ToList();
        var docsAll = docIdsAll.Count == 0 ? new List<DocumentEntity>() : await _db.Queryable<DocumentEntity>()
            .Where(d => docIdsAll.Contains(d.Id))
            .ToListAsync();
        var verByPath = versAll.ToDictionary(v => v.FilePath, v => v, StringComparer.OrdinalIgnoreCase);
        var docById = docsAll.ToDictionary(d => d.Id, d => d);

        var logsAll = recentJobs.Select(j => j.Id).ToList();
        var lastLogs = logsAll.Count == 0 ? new List<SyncLogEntity>() : await _db.Queryable<SyncLogEntity>()
            .Where(l => !l.IsDeleted && logsAll.Contains(l.JobId))
            .ToListAsync();
        var lastLogByJobAll = lastLogs.GroupBy(l => l.JobId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First());

        var result2 = new List<DocQueueItemDto>();
        foreach (var job in recentJobs)
        {
            var lg = lastLogByJobAll.TryGetValue(job.Id, out var tmp) ? tmp : null;
            var (status, progress) = MapJobStatusAndProgress(job, lg);
            string? failure = status == "failed" ? job.LastError : null;
            double? speed = null; int? eta = null;
            string name = System.IO.Path.GetFileName(job.Path);
            string url = job.Path;
            string type = ""; long sizeKb = 0; Guid? docVerId = null;
            if (verByPath.TryGetValue(job.Path, out var v))
            {
                docVerId = v.Id;
                if (docById.TryGetValue(v.DocumentId, out var d))
                {
                    name = d.Name;
                    type = d.DocType;
                    sizeKb = v.FileSize / 1024;
                    url = v.FilePath;
                }
            }
            if (status == "downloading")
            {
                var pathVer = verByPath.TryGetValue(job.Path, out var vv) ? vv : null;
                if (pathVer != null)
                {
                    var logsJob = lastLogs.Where(x => x.JobId == job.Id)
                        .OrderByDescending(x => x.Id)
                        .Take(5)
                        .ToList();
                    var p1 = logsJob.FirstOrDefault();
                    var p2 = logsJob.Skip(1).FirstOrDefault();
                    var lastP = TryParsePercent(p1?.Message) ?? TryParsePercent(p1?.Data);
                    var prevP = TryParsePercent(p2?.Message) ?? TryParsePercent(p2?.Data);
                    (speed, eta) = ComputeSpeedAndEta(prevP, p2?.CreatedAt, lastP, p1?.CreatedAt, pathVer.FileSize);
                }
            }

            result2.Add(new DocQueueItemDto
            {
                Id = docVerId?.ToString() ?? $"JOB-{job.Id}",
                JobId = job.Id.ToString(),
                Name = name,
                Url = url,
                Type = string.IsNullOrEmpty(type) ? GuessDocTypeFromPath(job.Path) : type,
                Status = status,
                Progress = progress,
                SizeKb = sizeKb,
                Cached = status == "completed",
                CreatedAt = job.CreatedAt ?? DateTime.Now,
                DownloadedAt = status == "completed" ? (job.UpdatedAt ?? job.CreatedAt) : null,
                FailureReason = failure,
                SpeedKBps = speed,
                EtaSeconds = eta,
                Version = v?.Version ?? job.Version
            });
        }
        return result2;
    }

    private async Task<List<DocQueueItemDto>> BuildRecentJobsViewAsync(string deviceCode)
    {
        var equipNo = await ResolveEquipmentNumberAsync(deviceCode);
        var recentJobs = await _db.Queryable<SyncJobEntity>()
            .Where(j => !j.IsDeleted)
            .WhereIF(!string.IsNullOrWhiteSpace(equipNo), j => j.EquipmentNumber == equipNo)
            .WhereIF(string.IsNullOrWhiteSpace(equipNo), j => false)
            .OrderBy(j => j.Id, OrderByType.Desc)
            .Take(50)
            .ToListAsync();

        var pathsAll = recentJobs.Select(j => j.Path).Distinct().ToList();
        var versAll = pathsAll.Count == 0 ? new List<DocumentVersionEntity>() : await _db.Queryable<DocumentVersionEntity>()
            .Where(v => !v.IsDeleted && pathsAll.Contains(v.FilePath))
            .ToListAsync();
        var docIdsAll = versAll.Select(v => v.DocumentId).Distinct().ToList();
        var docsAll = docIdsAll.Count == 0 ? new List<DocumentEntity>() : await _db.Queryable<DocumentEntity>()
            .Where(d => docIdsAll.Contains(d.Id))
            .ToListAsync();
        var verByPath = versAll.ToDictionary(v => v.FilePath, v => v, StringComparer.OrdinalIgnoreCase);
        var docById = docsAll.ToDictionary(d => d.Id, d => d);

        var jobIds = recentJobs.Select(j => j.Id).ToList();
        var lastLogs = jobIds.Count == 0 ? new List<SyncLogEntity>() : await _db.Queryable<SyncLogEntity>()
            .Where(l => !l.IsDeleted && jobIds.Contains(l.JobId))
            .ToListAsync();
        var lastLogByJob = lastLogs.GroupBy(l => l.JobId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Id).First());

        var result = new List<DocQueueItemDto>();
        foreach (var job in recentJobs)
        {
            var lg = lastLogByJob.TryGetValue(job.Id, out var tmp) ? tmp : null;
            var (status, progress) = MapJobStatusAndProgress(job, lg);
            string? failure = status == "failed" ? job.LastError : null;
            double? speed = null; int? eta = null;
            string name = System.IO.Path.GetFileName(job.Path);
            string url = job.Path;
            string type = ""; long sizeKb = 0; Guid? docVerId = null;
            if (verByPath.TryGetValue(job.Path, out var v))
            {
                docVerId = v.Id;
                if (docById.TryGetValue(v.DocumentId, out var d))
                {
                    name = d.Name;
                    type = d.DocType;
                    sizeKb = v.FileSize / 1024;
                    url = v.FilePath;
                }
            }
            if (status == "downloading")
            {
                var pathVer = verByPath.TryGetValue(job.Path, out var vv) ? vv : null;
                if (pathVer != null)
                {
                    var logsJob = lastLogs.Where(x => x.JobId == job.Id)
                        .OrderByDescending(x => x.Id)
                        .Take(5)
                        .ToList();
                    var p1 = logsJob.FirstOrDefault();
                    var p2 = logsJob.Skip(1).FirstOrDefault();
                    var lastP = TryParsePercent(p1?.Message) ?? TryParsePercent(p1?.Data);
                    var prevP = TryParsePercent(p2?.Message) ?? TryParsePercent(p2?.Data);
                    (speed, eta) = ComputeSpeedAndEta(prevP, p2?.CreatedAt, lastP, p1?.CreatedAt, pathVer.FileSize);
                }
            }

            result.Add(new DocQueueItemDto
            {
                Id = docVerId?.ToString() ?? $"JOB-{job.Id}",
                JobId = job.Id.ToString(),
                Name = name,
                Url = url,
                Type = string.IsNullOrEmpty(type) ? GuessDocTypeFromPath(job.Path) : type,
                Status = status,
                Progress = progress,
                SizeKb = sizeKb,
                Cached = status == "completed",
                CreatedAt = job.CreatedAt ?? DateTime.Now,
                DownloadedAt = status == "completed" ? (job.UpdatedAt ?? job.CreatedAt) : null,
                FailureReason = failure,
                SpeedKBps = speed,
                EtaSeconds = eta
            });
        }
        return result;
    }

    // 根据设备号解析设备编号
    private async Task<string?> ResolveEquipmentNumberAsync(string deviceCode)
    {
        if (string.IsNullOrWhiteSpace(deviceCode)) return null;
        var dev = await _db.Queryable<Esop.Api.Models.Entities.DeviceEntity>()
            .Where(d => d.DeviceCode == deviceCode && !d.IsDeleted)
            .Select(d => new { d.ProcessEquipId })
            .FirstAsync();
        if (dev?.ProcessEquipId == null) return null;
        var equip = await _db.Queryable<Esop.Api.Models.Entities.ProcessEquipmentEntity>()
            .Where(e => e.Id == dev.ProcessEquipId.Value && !e.IsDeleted)
            .Select(e => new { e.Number })
            .FirstAsync();
        return equip?.Number;
    }

    private static (string status, int progress) MapJobStatusAndProgress(SyncJobEntity job, SyncLogEntity? lastLog)
    {
        string status = job.Status?.ToLower() switch
        {
            "pending" => "pending",
            "running" => "downloading",
            "done" => "completed",
            "failed" => "failed",
            _ => "pending"
        };
        int progress = status switch
        {
            "downloading" => 50,
            "completed" => 100,
            _ => 0
        };
        if (lastLog != null)
        {
            var p = TryParsePercent(lastLog.Message) ?? TryParsePercent(lastLog.Data);
            if (p.HasValue) progress = Math.Clamp(p.Value, 0, 100);
        }
        return (status, progress);
    }

    private static int? TryParsePercent(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var m = Regex.Match(text, @"(?<!\d)(100|\d{1,2})(?=%?)");
        if (!m.Success) return null;
        if (int.TryParse(m.Groups[1].Value, out var n)) return n;
        return null;
    }

    private static string GuessDocTypeFromPath(string path)
    {
        path = path.ToLower();
        if (path.Contains("/sop/")) return "SOP";
        if (path.Contains("/tech_card/")) return "TECH_CARD";
        if (path.Contains("/mould_card/")) return "MOULD_CARD";
        if (path.Contains("/inspect/")) return "INSPECT";
        return "";
    }

    private static (double? speedKBps, int? etaSeconds) ComputeSpeedAndEta(int? prevPercent, DateTime? prevAt, int? lastPercent, DateTime? lastAt, long sizeBytes)
    {
        if (!prevPercent.HasValue || !lastPercent.HasValue || !prevAt.HasValue || !lastAt.HasValue) return (null, null);
        var dp = lastPercent.Value - prevPercent.Value;
        var dt = (lastAt.Value - prevAt.Value).TotalSeconds;
        if (dp <= 0 || dt <= 0 || sizeBytes <= 0) return (null, null);
        var bytesPerPercent = sizeBytes / 100.0;
        var bytesPerSec = dp * bytesPerPercent / dt;
        var speedKBps = bytesPerSec / 1024.0;
        var remainingBytes = (100 - lastPercent.Value) * bytesPerPercent;
        var etaSeconds = bytesPerSec > 0 ? (int)Math.Ceiling(remainingBytes / bytesPerSec) : (int?)null;
        return (speedKBps, etaSeconds);
    }
}
