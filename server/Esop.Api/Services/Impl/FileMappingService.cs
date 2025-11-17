using System.Text.RegularExpressions;
using Esop.Api.Models.Entities;
using Esop.Api.Services.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using SqlSugar;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 文件映射服务实现，用于根据同步规则映射远程文件路径到本地文件路径
/// </summary>
public class FileMappingService : IFileMappingService
{
    private readonly SqlSugarClient _db;
    private readonly IMemoryCache _cache;
    private const string CacheKey = "SyncRulesCache";

    public FileMappingService(SqlSugarClient db, IMemoryCache cache)
    {
        _db = db; _cache = cache;
    }

    /// <summary>
    /// 根据同步规则映射远程文件路径到本地文件路径，如果规则无效或未匹配，则尝试内置规则
    /// </summary>
    /// <param name="remotePath">远程文件路径</param>
    /// <returns>映射后的本地文件路径结果，或null如果未匹配到有效规则</returns>
    public FileMapResult? Map(string remotePath)
    {
    var rules = _cache.GetOrCreate(CacheKey, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30);
            return _db.Queryable<SyncRuleEntity>()
        .Where(r => r.IsEnabled && !r.IsDeleted)
                .OrderBy(r => r.Priority)
                .ToList();
        })!;

        if (rules.Count == 0)
        {
            var res = TryBuiltIn(remotePath);
            return res;
        }

        var now = DateTime.Now;
        foreach (var r in rules)
        {
            // 有效时间段
            if (r.EffectiveStart.HasValue && now < r.EffectiveStart.Value) continue;
            if (r.EffectiveEnd.HasValue && now > r.EffectiveEnd.Value) continue;
            try
            {
                var rx = new Regex(r.Pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);
                var m = rx.Match(remotePath);
                if (!m.Success) continue;
                var device = string.IsNullOrWhiteSpace(r.DeviceGroup) ? null : m.Groups[r.DeviceGroup]?.Value;
                var docType = r.DocType?.ToUpper() ?? m.Groups[r.DocTypeGroup!]?.Value?.ToUpper();
                var code = string.IsNullOrWhiteSpace(r.CodeGroup) ? r.StaticCode : m.Groups[r.CodeGroup]?.Value;
                var versionStr = string.IsNullOrWhiteSpace(r.VersionGroup) ? r.StaticVersion : m.Groups[r.VersionGroup]?.Value;
                if (string.IsNullOrWhiteSpace(docType) || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(versionStr)) continue;
                return new FileMapResult(device, docType!, code!, versionStr!);
            }
            catch { }
        }
        // 未匹配到有效规则，尝试内置规则
        return TryBuiltIn(remotePath);
    }

    /// <summary>
    /// 尝试使用内置规则映射远程文件路径到本地文件路径
    /// </summary>
    private static FileMapResult? TryBuiltIn(string remotePath)
    {
        // 内置规则：/device/docType/code_vversion.pdf ??{code}-v{version}.pdf
    var m = Regex.Match(remotePath, @"(?i)/?(?<device>[^/]+)/(?<docType>SOP|TECH_CARD|MOULD_CARD|INSPECT)/(?<code>[^/]+).*?[ _-]v(?<version>[^/\\.]+)\.pdf$");
        if (!m.Success) return null;
        var device = m.Groups["device"].Value;
        var docType = m.Groups["docType"].Value.ToUpper();
        var code = m.Groups["code"].Value;
    var version = m.Groups["version"].Value;
    return new FileMapResult(device, docType, code, version);
    }
}
