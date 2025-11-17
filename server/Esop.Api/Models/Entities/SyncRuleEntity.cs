using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 同步文件匹配规则配置。
/// </summary>
[SugarTable("SyncRules")]
public class SyncRuleEntity
{
    /// <summary>
    /// 主键。
    /// </summary>
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }
    /// <summary>
    /// 规则名称，用于展示与管理。
    /// </summary>
    public string Name { get; set; } = default!;
    /// <summary>
    /// 匹配优先级，数值越小优先级越高。
    /// </summary>
    public int Priority { get; set; } = 100; // 匹配优先级
    /// <summary>
    /// 路径匹配正则，可捕获 device/docType/code/version 等分组。
    /// </summary>
    public string Pattern { get; set; } = default!; // 支持捕获组 device/docType/code/version

    // 动态分组：匹配组为空时可回退到静态配置
    /// <summary>
    /// 设备分组（来自 device 捕获组，为空时表示未限定）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? DeviceGroup { get; set; }
    /// <summary>
    /// 文档类型分组（docType 捕获组）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? DocTypeGroup { get; set; }
    /// <summary>
    /// 文档编号分组（code 捕获组）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? CodeGroup { get; set; }
    /// <summary>
    /// 版本分组（version 捕获组）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? VersionGroup { get; set; }

    // 静态回退配置
    /// <summary>
    /// 固定文档类型（捕获失败时使用）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? DocType { get; set; }
    /// <summary>
    /// 固定文档编号。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? StaticCode { get; set; }
    /// <summary>
    /// 固定版本号。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? StaticVersion { get; set; }

    /// <summary>
    /// 是否启用该规则。
    /// </summary>
    public bool IsEnabled { get; set; } = true;
    /// <summary>
    /// 软删除标记。
    /// </summary>
    public bool IsDeleted { get; set; }

    // 可选的生效区间
    /// <summary>
    /// 生效开始时间（UTC，可空）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? EffectiveStart { get; set; }
    /// <summary>
    /// 生效结束时间（UTC，可空）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? EffectiveEnd { get; set; }
}
