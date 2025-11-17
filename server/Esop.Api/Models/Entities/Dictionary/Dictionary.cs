using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 数据字典条目。
/// </summary>
[SugarTable("Dictionary")]
public class Dictionary : BaseEntity
{
    /// <summary>
    /// 所属分类 Id。
    /// </summary>
    [SugarColumn(IsNullable = false)]
    public Guid CategoryId { get; set; }

    /// <summary>
    /// 字典编码。
    /// </summary>
    [SugarColumn(Length = 50, IsNullable = false)]
    public string DictCode { get; set; } = default!;

    /// <summary>
    /// 字典名称。
    /// </summary>
    [SugarColumn(Length = 100, IsNullable = false)]
    public string DictName { get; set; } = default!;

    /// <summary>
    /// 字典值。
    /// </summary>
    [SugarColumn(Length = 200, IsNullable = true)]
    public string DictValue { get; set; } = default!;

    /// <summary>
    /// 描述信息。
    /// </summary>
    [SugarColumn(Length = 500)]
    public string? Description { get; set; }

    /// <summary>
    /// 排序号。
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "0")]
    public int SortOrder { get; set; }

    /// <summary>
    /// 是否启用（1=启用，0=禁用）。
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "1")]
    public bool IsEnabled { get; set; }

    /// <summary>
    /// 关联的分类信息。
    /// </summary>
    [Navigate(NavigateType.OneToOne, nameof(CategoryId))]
    public DictionaryCategory DictionaryCategory { get; set; } = default!;
}
