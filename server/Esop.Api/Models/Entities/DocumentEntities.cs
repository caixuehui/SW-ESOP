using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 文档基础实体（SOP、技术卡、模具卡、点检表等）。
/// </summary>
[SugarTable("Documents")]
public class DocumentEntity
{
    /// <summary>
    /// 文档主键。
    /// </summary>
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }
    /// <summary>
    /// 文档类型，例如 SOP/TECH_CARD/MOULD_CARD/INSPECT。
    /// </summary>
    public string DocType { get; set; } = default!;    // SOP/TECH_CARD/MOULD_CARD/INSPECT
    /// <summary>
    /// 文档编号（业务唯一）。
    /// </summary>
    public string Code { get; set; } = default!;
    /// <summary>
    /// 文档名称（展示用）。
    /// </summary>
    public string Name { get; set; } = default!;
    /// <summary>
    /// 当前有效版本号（字符串，例如 "1"、"1.0.0"、"A"）。
    /// </summary>
    [SugarColumn(ColumnDataType = "nvarchar(64)", IsNullable = false)]
    public string CurrentVersion { get; set; } = "1";
    /// <summary>
    /// 是否启用。
    /// </summary>
    public bool IsEnabled { get; set; }
    /// <summary>
    /// 文档状态。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Status { get; set; }
    /// <summary>
    /// 软删除标记。
    /// </summary>
    public bool IsDeleted { get; set; }

    // 审计字段
    /// <summary>
    /// 备注。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Remark { get; set; }
    /// <summary>
    /// 创建人。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? CreatedBy { get; set; }
    /// <summary>
    /// 创建时间（UTC）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? CreatedAt { get; set; }
    /// <summary>
    /// 更新人。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? UpdatedBy { get; set; }
    /// <summary>
    /// 更新时间（UTC）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// 文档版本信息。
/// </summary>
[SugarTable("DocumentVersions")]
public class DocumentVersionEntity
{
    /// <summary>
    /// 版本主键。
    /// </summary>
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }
    /// <summary>
    /// 文档 Id。
    /// </summary>
    public Guid DocumentId { get; set; }
    /// <summary>
    /// 版本号，字符串，例如 "1"、"1.0.0"、"A"。
    /// </summary>
    [SugarColumn(ColumnDataType = "nvarchar(64)", IsNullable = false)]
    public string Version { get; set; } = default!;
    /// <summary>
    /// 文件摘要（SHA256）。
    /// </summary>
    public string Sha256 { get; set; } = default!;
    /// <summary>
    /// 文档文件路径，例如 /content/docs/...
    /// </summary>
    public string FilePath { get; set; } = default!; // /content/...
    /// <summary>
    /// 文件大小，单位字节。
    /// </summary>
    public long FileSize { get; set; }
    /// <summary>
    /// 实际签名（可空：存储外部数字签名等信息）。
    /// </summary>
    public string? ETag { get; set; }
    /// <summary>
    /// 远程文件摘要信息，例如 "MD5:abcdef..."、"SHA1:..."。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? RemoteHash { get; set; } // 远端 HASH/MD5，如可获取
    /// <summary>
    /// 软删除标记。
    /// </summary>
    public bool IsDeleted { get; set; }

    // 审计字段
    /// <summary>
    /// 备注。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? Remark { get; set; }
    /// <summary>
    /// 创建人。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? CreatedBy { get; set; }
    /// <summary>
    /// 创建时间（UTC）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? CreatedAt { get; set; }
    /// <summary>
    /// 更新人。
    /// </summary>
    [SugarColumn(IsNullable = true)] public string? UpdatedBy { get; set; }
    /// <summary>
    /// 更新时间（UTC）。
    /// </summary>
    [SugarColumn(IsNullable = true)] public DateTime? UpdatedAt { get; set; }
}
