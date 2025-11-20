using System;
using System.Collections.Generic;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 数据字典分类。
/// </summary>
[SugarTable("DictionaryCategory")]
public class DictionaryCategory : BaseEntity
{
    /// <summary>
    /// 分类编码。
    /// </summary>
    [SugarColumn(Length = 50, IsNullable = false)]
    public string CategoryCode { get; set; } = default!;

    /// <summary>
    /// 分类名称。
    /// </summary>
    [SugarColumn(Length = 100, IsNullable = false)]
    public string CategoryName { get; set; } = default!;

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
    /// 父级分类ID，用于构建树形结构。
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public Guid? ParentId { get; set; }

    /// <summary>
    /// 该分类下的字典条目列表。
    /// </summary>
    [Navigate(NavigateType.OneToMany, nameof(Dictionary.CategoryId))]
    public List<Dictionary> Dictionaries { get; set; } = default!;
}
