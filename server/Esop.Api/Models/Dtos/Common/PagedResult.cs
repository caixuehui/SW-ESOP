using System.Collections.Generic;

namespace Esop.Api.Models.Dtos.Common;

/// <summary>
/// 分页结果模型
/// </summary>
public class PagedResult<T>
{
    /// <summary>
    /// 总记录数
    /// </summary>
    public int Total { get; set; }
    /// <summary>
    /// 当前页码（从 1 开始）
    /// </summary>
    public int PageIndex { get; set; }
    /// <summary>
    /// 每页记录数
    /// </summary>
    public int PageSize { get; set; }
    /// <summary>
    /// 当前页记录列表
    /// </summary>
    public List<T> Items { get; set; } = new();

    /// <summary>
    /// 总页数
    /// </summary>
    public static PagedResult<T> From(int total, int pageIndex, int pageSize, List<T> items)
        => new() { Total = total, PageIndex = pageIndex, PageSize = pageSize, Items = items };
}
