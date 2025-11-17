using Esop.Api.Models.Dtos;
using Esop.Api.Models.Dtos.Admin;
using Esop.Api.Models.Dtos.Common;
using Esop.Api.Models.Entities;
using Esop.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using SqlSugar;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Esop.Api.Controllers.Admin;

/// <summary>
/// 文档管理（Admin）：提供文档与文档版本的增删改，以及变更后的设备推送。
/// </summary>
[ApiController]
[Route("api/admin/documents")] 
[ApiExplorerSettings(GroupName = "Admin")]
public class DocumentsAdminController : ControllerBase
{
    private readonly SqlSugarClient _db;
    private readonly IRealtimeNotifier _realtime;
    private readonly Esop.Api.Infrastructure.EsopSettings _esop;
    private readonly IWebHostEnvironment _env;
    public DocumentsAdminController(SqlSugarClient db, IRealtimeNotifier realtime, Esop.Api.Infrastructure.EsopSettings esop, IWebHostEnvironment env)
    {
        _db = db;
        _realtime = realtime;
        _esop = esop;
        _env = env;
    }

    private string? TryAdmin() => Request.Headers.TryGetValue("X-Admin-User", out var v) ? v.ToString() : null;
    private ActionResult RequireAdmin()
    {
        var u = TryAdmin();
        return string.IsNullOrWhiteSpace(u) ? BadRequest(new { message = "X-Admin-User header required" }) : null!;
    }

    // 统一版本号生成（基于 Vx.y.z 递增，默认从 V1.0.0 开始；若已有最大 V 则在其上 +1）
    private async Task<string> NextVersionAsync(Guid documentId, string? currentVersion)
    {
        string IncPatch(string v)
        {
            var m = System.Text.RegularExpressions.Regex.Match(v ?? string.Empty, @"^V(\d+)\.(\d+)\.(\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!m.Success) return "V1.0.0";
            int major = int.Parse(m.Groups[1].Value);
            int minor = int.Parse(m.Groups[2].Value);
            int patch = int.Parse(m.Groups[3].Value);
            return $"V{major}.{minor}.{patch + 1}";
        }

        var cur = currentVersion;
        if (!string.IsNullOrWhiteSpace(cur))
        {
            var m = System.Text.RegularExpressions.Regex.Match(cur, @"^V(\d+)\.(\d+)\.(\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success) return IncPatch(cur);
        }
        // 扫描已有版本，找最大 Vx.y.z
        var all = await _db.Queryable<DocumentVersionEntity>()
            .Where(v => v.DocumentId == documentId && !v.IsDeleted)
            .Select(v => v.Version)
            .ToListAsync();
        var parsed = all.Select(v => new { v, m = System.Text.RegularExpressions.Regex.Match(v ?? string.Empty, @"^V(\d+)\.(\d+)\.(\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase) })
            .Where(x => x.m.Success)
            .Select(x => new { x.v, Major = int.Parse(x.m.Groups[1].Value), Minor = int.Parse(x.m.Groups[2].Value), Patch = int.Parse(x.m.Groups[3].Value) })
            .OrderByDescending(x => x.Major).ThenByDescending(x => x.Minor).ThenByDescending(x => x.Patch)
            .FirstOrDefault();
        if (parsed != null) return $"V{parsed.Major}.{parsed.Minor}.{parsed.Patch + 1}";
        return "V1.0.0";
    }

    /// <summary>
    /// 文档分页列表（管理端）。支持按类型/编号/名称/启用状态筛选。
    /// </summary>
    [HttpGet("list")]
    [ProducesResponseType(typeof(PagedResult<DocumentAdminBrief>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<DocumentAdminBrief>>> List(
        [FromQuery] string? docType = null,
        [FromQuery] string? code = null,
        [FromQuery] string? name = null,
        [FromQuery] string? remark = null,
        [FromQuery] string? createdBy = null,
        [FromQuery] string? updatedBy = null,
        [FromQuery] bool? enabled = null,
        [FromQuery] string? sort = null,
        [FromQuery] bool desc = false,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20)
    {
        pageIndex = Math.Max(1, pageIndex); pageSize = Math.Clamp(pageSize, 1, 200);
        var q = _db.Queryable<DocumentEntity>().Where(d => !d.IsDeleted);
        if (!string.IsNullOrWhiteSpace(docType)) q = q.Where(d => d.DocType == docType);
        if (!string.IsNullOrWhiteSpace(code)) q = q.Where(d => d.Code.Contains(code));
        if (!string.IsNullOrWhiteSpace(name)) q = q.Where(d => d.Name.Contains(name));
        if (!string.IsNullOrWhiteSpace(remark)) q = q.Where(d => d.Remark != null && d.Remark.Contains(remark));
        if (!string.IsNullOrWhiteSpace(createdBy)) q = q.Where(d => d.CreatedBy != null && d.CreatedBy.Contains(createdBy));
        if (!string.IsNullOrWhiteSpace(updatedBy)) q = q.Where(d => d.UpdatedBy != null && d.UpdatedBy.Contains(updatedBy));
        if (enabled.HasValue) q = q.Where(d => d.IsEnabled == enabled.Value);
        // 排序策略：默认按 UpdatedAt DESC，其次 DocType+Code ASC；支持 sort=created|updated|code|name|version
        var orderDesc = desc;
        string sortKey = string.IsNullOrWhiteSpace(sort) ? "updated" : sort!.ToLowerInvariant();
        switch (sortKey)
        {
            case "created":
                q = orderDesc ? q.OrderBy(d => d.CreatedAt, OrderByType.Desc) : q.OrderBy(d => d.CreatedAt, OrderByType.Asc); break;
            case "name":
                q = orderDesc ? q.OrderBy(d => d.Name, OrderByType.Desc) : q.OrderBy(d => d.Name, OrderByType.Asc); break;
            case "code":
                q = orderDesc ? q.OrderBy(d => d.Code, OrderByType.Desc) : q.OrderBy(d => d.Code, OrderByType.Asc); break;
            case "version":
                q = orderDesc ? q.OrderBy(d => d.CurrentVersion, OrderByType.Desc) : q.OrderBy(d => d.CurrentVersion, OrderByType.Asc); break;
            case "updated":
            default:
                q = q.OrderBy(d => d.UpdatedAt, OrderByType.Desc); break;
        }
        // 次级固定排序保证稳定性
        q = q.OrderBy(d => d.DocType).OrderBy(d => d.Code);
        RefAsync<int> total = 0;
        var rows = await q
            .Select(d => new DocumentAdminBrief
            {
                Id = d.Id,
                DocType = d.DocType,
                Code = d.Code,
                Name = d.Name,
                CurrentVersion = d.CurrentVersion,
                IsEnabled = d.IsEnabled,
                Remark = d.Remark,
                CreatedBy = d.CreatedBy,
                CreatedAt = d.CreatedAt,
                UpdatedBy = d.UpdatedBy,
                UpdatedAt = d.UpdatedAt
            })
            .ToPageListAsync(pageIndex, pageSize, total);
        return Ok(PagedResult<DocumentAdminBrief>.From((int)total, pageIndex, pageSize, rows));
    }

    /// <summary>
    /// 新建文档。
    /// <param name="dto">文档基本信息（类型/编号/名称/当前版本等）。</param>
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Guid>> Create([FromBody] DocumentCreateDto dto)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        var currentVersion = string.IsNullOrWhiteSpace(dto.CurrentVersion) ? "1" : dto.CurrentVersion!.Trim();
        var remark = string.IsNullOrWhiteSpace(dto.Remark) ? null : dto.Remark.Trim();
        var now = DateTime.Now;
        var id = Guid.NewGuid();
        await _db.Insertable(new DocumentEntity
        {
            Id = id,
            DocType = dto.DocType,
            Code = dto.Code,
            Name = dto.Name,
            CurrentVersion = currentVersion,
            IsEnabled = true,
            IsDeleted = false,
            Remark = remark,
            CreatedAt = now,
            CreatedBy = adminUser,
            UpdatedAt = now,
            UpdatedBy = adminUser
        }).ExecuteCommandAsync();
        // 可选：若提供初始版本文件元数据，则立即插入一条 DocumentVersions（Version=CurrentVersion）
        if (dto.InitialFile != null)
        {
            var exists = await _db.Queryable<DocumentVersionEntity>()
                .Where(v => v.DocumentId == id && v.Version == currentVersion && !v.IsDeleted)
                .AnyAsync();
            if (!exists)
            {
                await _db.Insertable(new DocumentVersionEntity
                {
                    Id = Guid.NewGuid(),
                    DocumentId = id,
                    Version = currentVersion,
                    Sha256 = dto.InitialFile.Sha256,
                    FilePath = dto.InitialFile.FilePath,
                    FileSize = dto.InitialFile.FileSize,
                    ETag = dto.InitialFile.ETag ?? dto.InitialFile.Sha256,
                    IsDeleted = false,
                    CreatedAt = now,
                    CreatedBy = adminUser
                }).ExecuteCommandAsync();
            }
        }
        // 新文档一般尚未关联工单，这里不推送；如需也可根据关联关系推送。
        return Created($"/api/documents/{id}", id);
    }

    /// <summary>
    /// 更新文档基本信息（名称/当前版本/启用状态）。
    /// <param name="id">文档 Id</param>
    /// <param name="dto">需要更新的字段（为空则忽略）。</param>
    /// <response code="204">已更新（无内容返回）</response>
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] DocumentUpdateDto dto)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        var updateCols = new List<string>();
        var entity = new DocumentEntity { Id = id };
        if (dto.Name != null) { entity.Name = dto.Name; updateCols.Add(nameof(DocumentEntity.Name)); }
        if (dto.CurrentVersion != null) { entity.CurrentVersion = dto.CurrentVersion; updateCols.Add(nameof(DocumentEntity.CurrentVersion)); }
        if (dto.IsEnabled.HasValue) { entity.IsEnabled = dto.IsEnabled.Value; updateCols.Add(nameof(DocumentEntity.IsEnabled)); }
        if (dto.Remark != null)
        {
            entity.Remark = string.IsNullOrWhiteSpace(dto.Remark) ? null : dto.Remark.Trim();
            updateCols.Add(nameof(DocumentEntity.Remark));
        }
        entity.UpdatedAt = DateTime.Now; updateCols.Add(nameof(DocumentEntity.UpdatedAt));
        entity.UpdatedBy = adminUser; updateCols.Add(nameof(DocumentEntity.UpdatedBy));
        if (updateCols.Count == 0) return NoContent();
        await _db.Updateable(entity).UpdateColumns(updateCols.ToArray()).ExecuteCommandAsync();
        // 推送受影响设备（关联了该文档的今日工单）
        await PushByDocumentAsync(id);
        return NoContent();
    }

    /// <summary>
    /// 软删除文档。
    /// <param name="id">文档 Id</param>
    /// <response code="204">已删除</response>
     /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete([FromRoute] Guid id)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        await _db.Updateable(new DocumentEntity { Id = id, IsDeleted = true, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
            .UpdateColumns(x => new { x.IsDeleted, x.UpdatedAt, x.UpdatedBy })
            .ExecuteCommandAsync();
        await PushByDocumentAsync(id);
        return NoContent();
    }

    /// <summary>
    /// 创建文档版本（上传文件时调用）。
    /// <param name="id">文档 Id</param>
    /// <param name="dto">版本创建请求DTO（包含文件元数据）</param>
    /// <returns>新创建的版本 Id</returns>
    /// <response code="201">返回新版本元信息</response>
    /// <response code="400">校验失败：文档不存在、文件格式错误、大小超出上限等</response>
    /// <response code="409">冲突：版本号已存在</response>
    /// </summary>
    [HttpPost("{id}/versions")]
    public async Task<ActionResult<Guid>> AddVersion([FromRoute] Guid id, [FromBody] DocumentVersionCreateDto dto)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        // 允许 Version 为空或为 AUTO/NEXT 时由服务端生成
        var version = dto.Version;
        if (string.IsNullOrWhiteSpace(version) || string.Equals(version, "AUTO", StringComparison.OrdinalIgnoreCase) || string.Equals(version, "NEXT", StringComparison.OrdinalIgnoreCase))
        {
            var doc = await _db.Queryable<DocumentEntity>().Where(d => d.Id == id && !d.IsDeleted).FirstAsync();
            if (doc == null) return NotFound(new { message = "文档不存在" });
            version = await NextVersionAsync(id, doc.CurrentVersion);
        }
        // 重复版本检测
        var exists = await _db.Queryable<DocumentVersionEntity>().Where(v => v.DocumentId == id && v.Version == version && !v.IsDeleted).AnyAsync();
        if (exists) return Conflict(new { message = $"版本已存在: {version}" });

        var verId = Guid.NewGuid();
        await _db.Insertable(new DocumentVersionEntity
        {
            Id = verId,
            DocumentId = id,
            Version = version!,
            Sha256 = dto.Sha256,
            FilePath = dto.FilePath,
            FileSize = dto.FileSize,
            ETag = dto.ETag,
            IsDeleted = false,
            CreatedAt = DateTime.Now,
            CreatedBy = adminUser
        }).ExecuteCommandAsync();
        await PushByDocumentAsync(id);
        return Created($"/api/admin/document-versions/{verId}", verId);
    }

    /// <summary>
    /// 获取指定文档的版本列表（最新在前）。
    /// <param name="id">文档 Id</param>
    /// <response code="200">返回版本列表：版本号、路径、大小、SHA256、ETag、RemoteHash、上传时间、上传人、备注</response>
    /// <response code="404">文档不存在</response>
    /// </summary>
    [HttpGet("{id}/versions")]
    [ProducesResponseType(typeof(List<Esop.Api.Models.Dtos.Admin.DocumentVersionAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<Esop.Api.Models.Dtos.Admin.DocumentVersionAdminDto>>> ListVersions([FromRoute] Guid id)
    {
        var rows = await _db.Queryable<DocumentVersionEntity>()
            .Where(v => v.DocumentId == id && !v.IsDeleted)
            .Select(v => new Esop.Api.Models.Dtos.Admin.DocumentVersionAdminDto
            {
                Id = v.Id,
                Version = v.Version,
                FilePath = v.FilePath,
                FileSize = v.FileSize,
                Sha256 = v.Sha256,
                ETag = v.ETag,
                RemoteHash = v.RemoteHash,
                CreatedAt = v.CreatedAt,
                CreatedBy = v.CreatedBy,
                Remark = v.Remark
            })
            .ToListAsync();

        // 排序：优先按 Vx.y.z 语义版本号倒序；若无法解析，则按 CreatedAt 倒序。
        rows = rows
            .OrderByDescending(r => TryParseV(r.Version) is var p && p.HasValue)
            .ThenByDescending(r => TryParseV(r.Version)?.Major)
            .ThenByDescending(r => TryParseV(r.Version)?.Minor)
            .ThenByDescending(r => TryParseV(r.Version)?.Patch)
            .ThenByDescending(r => r.CreatedAt)
            .ToList();

        return Ok(rows);
    }

    private static (int Major, int Minor, int Patch)? TryParseV(string? v)
    {
        if (string.IsNullOrWhiteSpace(v)) return null;
        var m = System.Text.RegularExpressions.Regex.Match(v, @"^V(\d+)\.(\d+)\.(\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        return (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value));
    }

    /// <summary>
    /// 上传 PDF 创建新版本：自动递增版本号（Vx.y.z → Vx.y.(z+1)，否则从 V1.0.0 开始）。
    /// 保存至 Content/docs/{DocType}/{Code}_v{Version}.pdf。默认更新 Documents.CurrentVersion。
    /// <param name="id">文档 Id</param>
    /// <param name="file">上传的 PDF 文件</param>
    /// <param name="setCurrent">是否将新版本设为当前版本（默认 true）</param>
    /// <param name="pathTemplate">可选：覆盖配置的路径模板（格式需满足 Esop:Upload:AllowedPathPrefix 前缀，如 /content/...；支持 {DocType} {Code} {Version}）</param>
    /// </summary>
    [HttpPost("{id}/upload")]
    [RequestSizeLimit(1024L * 1024L * 200L)] // 200MB 上限，可按需调整
    [ProducesResponseType(typeof(DocumentUploadResult), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentUploadResult>> Upload([FromRoute] Guid id, IFormFile file, [FromQuery] bool setCurrent = true, [FromQuery] string? pathTemplate = null)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        if (file == null || file.Length == 0) return BadRequest(new { message = "未选择文件或文件为空" });
        if (!string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "仅支持 PDF" });
        if (!string.Equals(file.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Content-Type 必须为 application/pdf" });
        // 大小二次校验（从配置读取）
        var maxMb = _esop?.Upload?.MaxSizeMB > 0 ? _esop.Upload.MaxSizeMB : 200;
        var maxBytes = (long)maxMb * 1024L * 1024L;
        if (file.Length > maxBytes) return BadRequest(new { message = $"文件过大（超过 {maxMb}MB）" });

        var doc = await _db.Queryable<DocumentEntity>().Where(d => d.Id == id && !d.IsDeleted && d.IsEnabled).FirstAsync();
        if (doc == null) return NotFound(new { message = "文档不存在或已停用" });
        // 先计算 SHA256（不落盘）
        string sha256Hex;
        using (var s = file.OpenReadStream())
        using (var sha = SHA256.Create())
        {
            var hash = await sha.ComputeHashAsync(s);
            sha256Hex = Convert.ToHexString(hash).ToLowerInvariant();
        }
        // 重复版本检测：同一文档同一文件（SHA256）已存在则冲突
        var dupFile = await _db.Queryable<DocumentVersionEntity>().Where(v => v.DocumentId == id && v.Sha256 == sha256Hex && !v.IsDeleted).AnyAsync();
        if (dupFile) return Conflict(new { message = "相同文件内容的版本已存在（SHA256 重复）" });

        // 事务 + 冲突重试：生成版本号，插入版本，落盘并提交
        // 计算路径模板（优先 query，其次配置）
        var tpl = !string.IsNullOrWhiteSpace(pathTemplate) ? pathTemplate! : (_esop?.Upload?.PathTemplate ?? "/content/docs/{DocType}/{Code}_v{Version}.pdf");
        // 模板前缀合法性校验：必须以配置的 AllowedPathPrefix 开头（默认 /content）
        var allowedPrefix = _esop?.Upload?.AllowedPathPrefix ?? "/content";
        if (!tpl.StartsWith(allowedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = $"无效的路径模板：必须以 '{allowedPrefix}' 开头" });
        }
        string BuildWebPath(string version)
        {
            return tpl.Replace("{DocType}", doc.DocType, StringComparison.OrdinalIgnoreCase)
                      .Replace("{Code}", doc.Code, StringComparison.OrdinalIgnoreCase)
                      .Replace("{Version}", version, StringComparison.OrdinalIgnoreCase);
        }
        string ToPhysical(string webPath)
        {
            // webPath 期望以 /content 开头；映射为 {ContentRoot}/...
            var root = _esop?.ContentRoot ?? "Content";
            var rel = webPath.StartsWith("/content/", StringComparison.OrdinalIgnoreCase)
                ? webPath.Substring("/content/".Length)
                : webPath.TrimStart('/');
            return Path.Combine(_env.ContentRootPath, root, rel.Replace('/', Path.DirectorySeparatorChar));
        }

        string? finalPath = null; string? finalFileName = null; long finalSize = 0; Guid verId = Guid.Empty; string version = await NextVersionAsync(id, doc.CurrentVersion);
        for (int attempt = 0; attempt < 5; attempt++)
        {
            var candidate = (attempt == 0) ? version : await NextVersionAsync(id, version);
            var webPath = BuildWebPath(candidate);
            // 运行时二次前缀校验（覆盖模板替换后仍需以 allowedPrefix 开头）
            if (!webPath.StartsWith(allowedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { message = $"生成的文件路径不合法：必须以 '{allowedPrefix}' 开头" });
            }
            var finalPhysical = ToPhysical(webPath);
            Directory.CreateDirectory(Path.GetDirectoryName(finalPhysical)!);
            var physical = finalPhysical + ".tmp";
            try
            {
                // 写入临时文件
                using (var fs = new FileStream(physical, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    await file.CopyToAsync(fs);
                }
                var fi = new FileInfo(physical);
                finalSize = fi.Length;

                _db.Ado.BeginTran();
                try
                {
                    // 再次确认版本是否冲突
                    var existsVer = await _db.Queryable<DocumentVersionEntity>().Where(v => v.DocumentId == id && v.Version == candidate && !v.IsDeleted).AnyAsync();
                    if (existsVer) { _db.Ado.RollbackTran(); System.IO.File.Delete(physical); version = candidate; continue; }
                    verId = Guid.NewGuid();
                    await _db.Insertable(new DocumentVersionEntity
                    {
                        Id = verId,
                        DocumentId = id,
                        Version = candidate,
                        Sha256 = sha256Hex,
                        FilePath = webPath,
                        FileSize = finalSize,
                        ETag = sha256Hex,
                        IsDeleted = false,
                        CreatedAt = DateTime.Now,
                        CreatedBy = adminUser
                    }).ExecuteCommandAsync();

                    if (setCurrent)
                    {
                        await _db.Updateable(new DocumentEntity { Id = id, CurrentVersion = candidate, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                            .UpdateColumns(x => new { x.CurrentVersion, x.UpdatedAt, x.UpdatedBy })
                            .ExecuteCommandAsync();
                    }

                    _db.Ado.CommitTran();

                    // 重命名临时文件为最终文件
                    if (System.IO.File.Exists(finalPhysical)) System.IO.File.Delete(finalPhysical);
                    System.IO.File.Move(physical, finalPhysical);
                    finalPath = webPath;
                    finalFileName = Path.GetFileName(finalPhysical);
                    version = candidate;
                    break; // 成功
                }
                catch
                {
                    _db.Ado.RollbackTran();
                    System.IO.File.Delete(physical);
                    // 冲突重试
                    version = candidate; continue;
                }
            }
            catch
            {
                // 写文件失败，直接返回
                return StatusCode(StatusCodes.Status500InternalServerError, new { message = "文件保存失败" });
            }
        }

        if (verId == Guid.Empty || string.IsNullOrWhiteSpace(finalPath))
            return Conflict(new { message = "版本生成冲突，请重试" });

        var result = new DocumentUploadResult
        {
            VersionId = verId,
            Version = version,
            FilePath = finalPath!,
            FileSize = finalSize,
            Sha256 = sha256Hex,
            ETag = sha256Hex
        };
        return Created($"/api/admin/document-versions/{verId}", result);
    }

    /// <summary>
    /// 软删除指定文档版本。
    /// <param name="versionId">版本 Id</param>
    /// <response code="204">已删除</response>
    /// <response code="404">版本不存在</response>
    /// </summary>
    [HttpDelete("/api/admin/document-versions/{versionId}")]
    public async Task<IActionResult> DeleteVersion([FromRoute] Guid versionId)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        // 删除前取出 DocumentId
        var ver = await _db.Queryable<DocumentVersionEntity>().In(versionId).FirstAsync();
        await _db.Updateable(new DocumentVersionEntity { Id = versionId, IsDeleted = true, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
            .UpdateColumns(x => new { x.IsDeleted, x.UpdatedAt, x.UpdatedBy })
            .ExecuteCommandAsync();
        if (ver != null)
        {
            await PushByDocumentAsync(ver.DocumentId);
        }
        return NoContent();
    }

    private async Task PushByDocumentAsync(Guid documentId)
    {
        var today = DateTime.Today;
        // 找出关联了该文档的“今日工单”的设备编码
        var deviceCodes = await _db.Queryable<WorkOrderEntity, WorkOrderDocumentEntity>((wo, wod) => wo.Id == wod.WorkOrderId)
            .Where((wo, wod) => !wo.IsDeleted && wo.IsEnabled && !wod.IsDeleted && wod.DocumentId == documentId)
            .Where((wo, wod) => SqlFunc.DateIsSame(wo.ScheduleTime, today))
            .Select((wo, wod) => wo.EquipmentNumber)
            .Distinct()
            .ToListAsync();
        foreach (var equipNo in deviceCodes)
        {
            if (!string.IsNullOrWhiteSpace(equipNo))
            {
                await _realtime.PushWorkOrdersSnapshotByEquipmentAsync(equipNo);
                await _realtime.PushDocsQueueByEquipmentAsync(equipNo);
            }
        }
    }

    /// <summary>
    /// 推广文档生效版本（切换 CurrentVersion 并按策略批量更新工单文档版本）。
    /// <param name="id">文档 Id</param>
    /// <param name="req">推广参数（新版本 / 仅未生产 / dry-run / EnsureJobPathTemplate）</param>
    /// </summary>
    [HttpPost("{id}/promote")]
    [ProducesResponseType(typeof(DocumentPromoteResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentPromoteResponse>> Promote([FromRoute] Guid id, [FromBody] DocumentPromoteRequest req)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        var doc = await _db.Queryable<DocumentEntity>().Where(d => d.Id == id && !d.IsDeleted).FirstAsync();
        if (doc == null) return NotFound();
        var oldCur = doc.CurrentVersion;
        if (string.Equals(oldCur, req.NewVersion, StringComparison.OrdinalIgnoreCase))
        {
            return Ok(new DocumentPromoteResponse
            {
                DocumentId = id.ToString(),
                OldCurrentVersion = oldCur,
                NewCurrentVersion = oldCur,
                AffectedWorkOrders = 0,
                UpdatedWorkOrderDocuments = 0,
                SkippedByStatus = 0,
                SkippedByPinnedVersion = 0,
                CreatedPushLogIds = new List<Guid>()
            });
        }

        // 校验目标版本是否已有物理版本（可选策略：不存在则允许 pending，这里简单要求存在）
        var hasVersion = await _db.Queryable<DocumentVersionEntity>()
            .Where(v => v.DocumentId == id && v.Version == req.NewVersion && !v.IsDeleted)
            .AnyAsync();
        if (!hasVersion && !(_esop?.Promote?.AllowMissingVersion ?? false))
        {
            return BadRequest(new { message = "Target version file not found (DocumentVersions missing). Upload or enable Esop:Promote:AllowMissingVersion to proceed." });
        }

        // 找出今日关联该文档的工单与其链接
        var today = DateTime.Today;
        var workOrders = await _db.Queryable<WorkOrderEntity, WorkOrderDocumentEntity>((wo, wod) => wo.Id == wod.WorkOrderId)
            .Where((wo, wod) => !wo.IsDeleted && wo.IsEnabled && !wod.IsDeleted && wod.DocumentId == id)
            .Where((wo, wod) => SqlFunc.DateIsSame(wo.ScheduleTime, today))
            .Select((wo, wod) => new { wo.Id, wo.Status, wo.EquipmentNumber, wod.VersionRequired })
            .ToListAsync();
        var affectedWoIds = workOrders.Select(x => x.Id).Distinct().ToList();
        int skippedByStatus = 0; int skippedPinned = 0; int updatedLinks = 0; int affectedWoCount = 0;

        // 批量更新：仅 status=Planned（未生产） 且 VersionRequired 为空或等于旧 CurrentVersion
        var planned = workOrders.Where(x => string.Equals(x.Status, "Planned", StringComparison.OrdinalIgnoreCase)).ToList();
        affectedWoCount = planned.Select(x => x.Id).Distinct().Count();
        var toUpdateWoIds = new HashSet<Guid>(planned.Where(x => x.VersionRequired == null || x.VersionRequired == oldCur).Select(x => x.Id));
        skippedByStatus = workOrders.Count - planned.Count;
        skippedPinned = planned.Count(x => x.VersionRequired != null && x.VersionRequired != oldCur);

        long? createdJobId = null;
        var createdPushLogIds = new List<Guid>();
        if (!req.DryRun)
        {
            _db.Ado.BeginTran();
            try
            {
                // 更新 Documents.CurrentVersion
                await _db.Updateable(new DocumentEntity { Id = id, CurrentVersion = req.NewVersion, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                    .UpdateColumns(d => new { d.CurrentVersion, d.UpdatedAt, d.UpdatedBy })
                    .ExecuteCommandAsync();

                if (toUpdateWoIds.Count > 0)
                {
                    // 读取全部关联行再逐条更新 VersionRequired（避免覆盖 pinned）
                    var relRows = await _db.Queryable<WorkOrderDocumentEntity>()
                        .Where(r => r.DocumentId == id && toUpdateWoIds.Contains(r.WorkOrderId) && !r.IsDeleted)
                        .ToListAsync();
                    foreach (var r in relRows)
                    {
                        var oldVer = r.VersionRequired; // 可能为空
                        r.VersionRequired = req.NewVersion; r.UpdatedAt = DateTime.Now;
                        await _db.Updateable(r)
                            .UpdateColumns(x => new { x.VersionRequired, x.UpdatedAt })
                            .ExecuteCommandAsync();
                        updatedLinks++;
                        // 履历去重：若最近一次记录的新版本等于目标版本，则跳过
                        var hasSame = await _db.Queryable<WorkOrderVersionEntity>()
                            .Where(v => v.WorkOrderId == r.WorkOrderId && v.DocumentId == r.DocumentId && !v.IsDeleted)
                            .OrderBy(v => v.ChangedAt, SqlSugar.OrderByType.Desc)
                            .Take(1)
                            .Select(v => v.NewVersion)
                            .FirstAsync();
                        if (!string.Equals(hasSame, req.NewVersion, StringComparison.OrdinalIgnoreCase))
                        {
                            await _db.Insertable(new WorkOrderVersionEntity
                            {
                                Id = Guid.NewGuid(),
                                WorkOrderId = r.WorkOrderId,
                                DocumentId = r.DocumentId,
                                OldVersion = oldVer,
                                NewVersion = req.NewVersion,
                                Reason = req.Reason ?? "Promote",
                                ChangedBy = adminUser,
                                ChangedAt = DateTime.Now,
                                IsDeleted = false
                            }).ExecuteCommandAsync();
                        }
                    }
                }
                _db.Ado.CommitTran();
            }
            catch
            {
                _db.Ado.RollbackTran(); throw;
            }
        }
        else
        {
            // dry-run：不更新，仅估算 updatedLinks 数
            updatedLinks = planned.Count(x => x.VersionRequired == null || x.VersionRequired == oldCur);
        }

        // EnsureJob：当目标版本缺失且允许放行时，尝试为每个受影响设备创建一个 Pending 作业（避免重复）
        if (!req.DryRun && !hasVersion && (_esop?.Promote?.EnsureJob ?? false))
        {
            // 目标路径模板：优先使用请求提供；否则回退到默认与内置映射一致
            var tpl = string.IsNullOrWhiteSpace(req.EnsureJobPathTemplate)
                ? "/content/docs/{DocType}/{Code}_v{Version}.pdf"
                : req.EnsureJobPathTemplate!;
            string BuildPath(DocumentEntity d, string version)
            {
                return tpl.Replace("{DocType}", d.DocType, StringComparison.OrdinalIgnoreCase)
                          .Replace("{Code}", d.Code, StringComparison.OrdinalIgnoreCase)
                          .Replace("{Version}", version, StringComparison.OrdinalIgnoreCase);
            }
            var equipNosList = workOrders.Select(x => x.EquipmentNumber).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
            if (equipNosList.Count == 0)
            {
                // 创建一个共享（无设备维度）作业
                var existsJob = await _db.Queryable<SyncJobEntity>()
                    .Where(j => !j.IsDeleted && j.DocumentId == id && j.Version == req.NewVersion && j.EquipmentNumber == null)
                    .AnyAsync();
                if (!existsJob)
                {
                    var path = BuildPath(doc, req.NewVersion);
                    var job = new SyncJobEntity
                    {
                        Source = "LOCAL",
                        Path = path,
                        Action = "Create",
                        Status = "Pending",
                        Attempts = 0,
                        LastError = "",
                        EquipmentNumber = null,
                        DocumentId = id,
                        Version = req.NewVersion,
                        CreatedAt = DateTime.Now
                    };
                    var jid = await _db.Insertable(job).ExecuteReturnIdentityAsync();
                    createdJobId ??= jid;
                }
            }
            else
            {
                foreach (var en in equipNosList)
                {
                    var existsJob = await _db.Queryable<SyncJobEntity>()
                        .Where(j => !j.IsDeleted && j.DocumentId == id && j.Version == req.NewVersion && j.EquipmentNumber == en)
                        .AnyAsync();
                    if (existsJob) continue;
                    var path = BuildPath(doc, req.NewVersion);
                    var job = new SyncJobEntity
                    {
                        Source = "LOCAL",
                        Path = path,
                        Action = "Create",
                        Status = "Pending",
                        Attempts = 0,
                        LastError = "",
                        EquipmentNumber = en,
                        DocumentId = id,
                        Version = req.NewVersion,
                        CreatedAt = DateTime.Now
                    };
                    var jid = await _db.Insertable(job).ExecuteReturnIdentityAsync();
                    createdJobId ??= jid;
                    var ensureCtx = PushLogContext.Manual(triggeredBy: adminUser);
                    try { await _realtime.PushDocsQueueByEquipmentAsync(en!, ensureCtx); } catch { }
                    createdPushLogIds.AddRange(ensureCtx.CreatedLogIds);
                }
            }
        }

        // 推送（非 dry-run 且有实际影响时）
        if (!req.DryRun)
        {
            var equipNos = workOrders.Select(x => x.EquipmentNumber).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct();
            foreach (var eq in equipNos)
            {
                var workCtx = PushLogContext.Manual(triggeredBy: adminUser);
                try
                {
                    await _realtime.PushWorkOrdersSnapshotByEquipmentAsync(eq!, workCtx);
                }
                finally
                {
                    createdPushLogIds.AddRange(workCtx.CreatedLogIds);
                }

                var docsCtx = PushLogContext.Manual(workCtx.CorrelationId, adminUser);
                try
                {
                    await _realtime.PushDocsQueueByEquipmentAsync(eq!, docsCtx);
                }
                finally
                {
                    createdPushLogIds.AddRange(docsCtx.CreatedLogIds);
                }
            }
        }

        return Ok(new DocumentPromoteResponse
        {
            DocumentId = id.ToString(),
            OldCurrentVersion = oldCur,
            NewCurrentVersion = req.DryRun ? oldCur : req.NewVersion,
            AffectedWorkOrders = affectedWoCount,
            UpdatedWorkOrderDocuments = updatedLinks,
            SkippedByStatus = skippedByStatus,
            SkippedByPinnedVersion = skippedPinned,
            CreatedJobId = createdJobId,
            CreatedPushLogIds = createdPushLogIds
        });
    }

    /// <summary>
    /// 批量推广文档版本：支持文档 Id 列表与计划时间窗口筛选。
    /// <param name="req">批量推广参数（文档 Id 列表、新版本、时间窗口、仅未生产、dry-run）</param>
    /// </summary>
    [HttpPost("promote/batch")]
    [ProducesResponseType(typeof(DocumentPromoteBatchResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentPromoteBatchResponse>> PromoteBatch([FromBody] DocumentPromoteBatchRequest req)
    {
        var adminCheck = RequireAdmin(); if (adminCheck != null) return adminCheck;
        var adminUser = TryAdmin()!;
        if (req.DocumentIds == null || req.DocumentIds.Count == 0)
            return BadRequest(new { message = "DocumentIds is required" });

        var result = new DocumentPromoteBatchResponse();
        foreach (var id in req.DocumentIds.Distinct())
        {
            var doc = await _db.Queryable<DocumentEntity>().Where(d => d.Id == id && !d.IsDeleted).FirstAsync();
            if (doc == null) continue;
            var oldCur = doc.CurrentVersion;
            if (string.Equals(oldCur, req.NewVersion, StringComparison.OrdinalIgnoreCase))
            {
                result.Items.Add(new DocumentPromoteResponse
                {
                    DocumentId = id.ToString(),
                    OldCurrentVersion = oldCur,
                    NewCurrentVersion = oldCur,
                    AffectedWorkOrders = 0,
                    UpdatedWorkOrderDocuments = 0,
                    SkippedByStatus = 0,
                    SkippedByPinnedVersion = 0,
                    CreatedPushLogIds = new List<Guid>()
                });
                continue;
            }

            var hasVersion = await _db.Queryable<DocumentVersionEntity>()
                .Where(v => v.DocumentId == id && v.Version == req.NewVersion && !v.IsDeleted)
                .AnyAsync();
            if (!hasVersion && !(_esop?.Promote?.AllowMissingVersion ?? false))
            {
                result.Items.Add(new DocumentPromoteResponse
                {
                    DocumentId = id.ToString(),
                    OldCurrentVersion = oldCur,
                    NewCurrentVersion = oldCur,
                    AffectedWorkOrders = 0,
                    UpdatedWorkOrderDocuments = 0,
                    SkippedByStatus = 0,
                    SkippedByPinnedVersion = 0,
                    CreatedPushLogIds = new List<Guid>()
                });
                continue;
            }

            // 选择工单范围
            var q = _db.Queryable<WorkOrderEntity, WorkOrderDocumentEntity>((wo, wod) => wo.Id == wod.WorkOrderId)
                .Where((wo, wod) => !wo.IsDeleted && wo.IsEnabled && !wod.IsDeleted && wod.DocumentId == id);
            if (!req.IncludeAll)
            {
                if (req.ScheduleFrom.HasValue)
                    q = q.Where((wo, wod) => wo.ScheduleTime >= req.ScheduleFrom);
                if (req.ScheduleTo.HasValue)
                    q = q.Where((wo, wod) => wo.ScheduleTime <= req.ScheduleTo);
                if (!req.ScheduleFrom.HasValue && !req.ScheduleTo.HasValue)
                {
                    var today = DateTime.Today;
                    q = q.Where((wo, wod) => SqlFunc.DateIsSame(wo.ScheduleTime, today));
                }
            }
            var workOrders = await q.Select((wo, wod) => new { wo.Id, wo.Status, wo.EquipmentNumber, wod.VersionRequired }).ToListAsync();

            int skippedByStatus = 0; int skippedPinned = 0; int updatedLinks = 0; int affectedWoCount = 0;
            var candidates = req.UpdateUnstartedOnly
                ? workOrders.Where(x => string.Equals(x.Status, "Planned", StringComparison.OrdinalIgnoreCase)).ToList()
                : workOrders.ToList();
            affectedWoCount = candidates.Select(x => x.Id).Distinct().Count();
            skippedByStatus = workOrders.Count - candidates.Count;
            var toUpdateWoIds = new HashSet<Guid>(candidates.Where(x => x.VersionRequired == null || x.VersionRequired == oldCur).Select(x => x.Id));
            skippedPinned = candidates.Count(x => x.VersionRequired != null && x.VersionRequired != oldCur);

            long? createdJobId = null;
            var createdPushLogIds = new List<Guid>();
            if (!req.DryRun)
            {
                _db.Ado.BeginTran();
                try
                {
                    await _db.Updateable(new DocumentEntity { Id = id, CurrentVersion = req.NewVersion, UpdatedAt = DateTime.Now, UpdatedBy = adminUser })
                        .UpdateColumns(d => new { d.CurrentVersion, d.UpdatedAt, d.UpdatedBy })
                        .ExecuteCommandAsync();

                    if (toUpdateWoIds.Count > 0)
                    {
                        var relRows = await _db.Queryable<WorkOrderDocumentEntity>()
                            .Where(r => r.DocumentId == id && toUpdateWoIds.Contains(r.WorkOrderId) && !r.IsDeleted)
                            .ToListAsync();
                        foreach (var r in relRows)
                        {
                            var oldVer = r.VersionRequired;
                            r.VersionRequired = req.NewVersion; r.UpdatedAt = DateTime.Now;
                            await _db.Updateable(r).UpdateColumns(x => new { x.VersionRequired, x.UpdatedAt }).ExecuteCommandAsync();
                            updatedLinks++;
                            var hasSame = await _db.Queryable<WorkOrderVersionEntity>()
                                .Where(v => v.WorkOrderId == r.WorkOrderId && v.DocumentId == r.DocumentId && !v.IsDeleted)
                                .OrderBy(v => v.ChangedAt, SqlSugar.OrderByType.Desc)
                                .Take(1)
                                .Select(v => v.NewVersion)
                                .FirstAsync();
                            if (!string.Equals(hasSame, req.NewVersion, StringComparison.OrdinalIgnoreCase))
                            {
                                await _db.Insertable(new WorkOrderVersionEntity
                                {
                                    Id = Guid.NewGuid(), WorkOrderId = r.WorkOrderId, DocumentId = r.DocumentId,
                                    OldVersion = oldVer, NewVersion = req.NewVersion, Reason = req.Reason ?? "Promote",
                                    ChangedBy = adminUser,
                                    ChangedAt = DateTime.Now, IsDeleted = false
                                }).ExecuteCommandAsync();
                            }
                        }
                    }
                    _db.Ado.CommitTran();
                }
                catch
                {
                    _db.Ado.RollbackTran(); throw;
                }
            }
            else
            {
                updatedLinks = candidates.Count(x => x.VersionRequired == null || x.VersionRequired == oldCur);
            }

            if (!req.DryRun && !hasVersion && (_esop?.Promote?.EnsureJob ?? false))
            {
                var tpl = string.IsNullOrWhiteSpace(req.EnsureJobPathTemplate)
                    ? "/content/docs/{DocType}/{Code}_v{Version}.pdf"
                    : req.EnsureJobPathTemplate!;
                string BuildPath(DocumentEntity d, string version)
                {
                    return tpl.Replace("{DocType}", d.DocType, StringComparison.OrdinalIgnoreCase)
                              .Replace("{Code}", d.Code, StringComparison.OrdinalIgnoreCase)
                              .Replace("{Version}", version, StringComparison.OrdinalIgnoreCase);
                }
                var equipNosList = workOrders.Select(x => x.EquipmentNumber).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
                if (equipNosList.Count == 0)
                {
                    var existsJob = await _db.Queryable<SyncJobEntity>()
                        .Where(j => !j.IsDeleted && j.DocumentId == id && j.Version == req.NewVersion && j.EquipmentNumber == null)
                        .AnyAsync();
                    if (!existsJob)
                    {
                        var path = BuildPath(doc, req.NewVersion);
                        var job = new SyncJobEntity { Source = "LOCAL", Path = path, Action = "Create", Status = "Pending", Attempts = 0, LastError = "", EquipmentNumber = null, DocumentId = id, Version = req.NewVersion, CreatedAt = DateTime.Now };
                        var jid = await _db.Insertable(job).ExecuteReturnIdentityAsync();
                        createdJobId ??= jid;
                    }
                }
                else
                {
                    foreach (var en in equipNosList)
                    {
                        var existsJob = await _db.Queryable<SyncJobEntity>()
                            .Where(j => !j.IsDeleted && j.DocumentId == id && j.Version == req.NewVersion && j.EquipmentNumber == en)
                            .AnyAsync();
                        if (existsJob) continue;
                        var path = BuildPath(doc, req.NewVersion);
                        var job = new SyncJobEntity { Source = "LOCAL", Path = path, Action = "Create", Status = "Pending", Attempts = 0, LastError = "", EquipmentNumber = en, DocumentId = id, Version = req.NewVersion, CreatedAt = DateTime.Now };
                        var jid = await _db.Insertable(job).ExecuteReturnIdentityAsync();
                        createdJobId ??= jid;
                        var ensureCtx = PushLogContext.Manual(triggeredBy: adminUser);
                        try { await _realtime.PushDocsQueueByEquipmentAsync(en!, ensureCtx); } catch { }
                        createdPushLogIds.AddRange(ensureCtx.CreatedLogIds);
                    }
                }
            }

            if (!req.DryRun)
            {
                var equipNos = workOrders.Select(x => x.EquipmentNumber).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct();
                foreach (var eq in equipNos)
                {
                    var workCtx = PushLogContext.Manual(triggeredBy: adminUser);
                    try
                    {
                        await _realtime.PushWorkOrdersSnapshotByEquipmentAsync(eq!, workCtx);
                    }
                    finally
                    {
                        createdPushLogIds.AddRange(workCtx.CreatedLogIds);
                    }

                    var docsCtx = PushLogContext.Manual(workCtx.CorrelationId, adminUser);
                    try
                    {
                        await _realtime.PushDocsQueueByEquipmentAsync(eq!, docsCtx);
                    }
                    finally
                    {
                        createdPushLogIds.AddRange(docsCtx.CreatedLogIds);
                    }
                }
            }

            result.Items.Add(new DocumentPromoteResponse
            {
                DocumentId = id.ToString(),
                OldCurrentVersion = oldCur,
                NewCurrentVersion = req.DryRun ? oldCur : req.NewVersion,
                AffectedWorkOrders = affectedWoCount,
                UpdatedWorkOrderDocuments = updatedLinks,
                SkippedByStatus = skippedByStatus,
                SkippedByPinnedVersion = skippedPinned,
                CreatedJobId = createdJobId,
                CreatedPushLogIds = createdPushLogIds
            });
        }
        return Ok(result);
    }
}
