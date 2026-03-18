using System;

namespace Esop.Api.Models.Dtos;

/// <summary>
/// 部门创建DTO
/// </summary>
public class CreateDepartmentDto
{
    /// <summary>
    /// 部门编码
    /// </summary>
    public string DepartmentCode { get; set; } = string.Empty;

    /// <summary>
    /// 部门名称
    /// </summary>
    public string DepartmentName { get; set; } = string.Empty;

    /// <summary>
    /// 上级部门ID
    /// </summary>
    public Guid? ParentId { get; set; }

    /// <summary>
    /// 部门描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 排序号
    /// </summary>
    public int SortOrder { get; set; } = 0;
}

/// <summary>
/// 部门更新DTO
/// </summary>
public class UpdateDepartmentDto
{
    /// <summary>
    /// 部门ID
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// 部门名称
    /// </summary>
    public string DepartmentName { get; set; } = string.Empty;

    /// <summary>
    /// 上级部门ID
    /// </summary>
    public Guid? ParentId { get; set; }

    /// <summary>
    /// 部门描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 排序号
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; } = true;
}

/// <summary>
/// 部门信息DTO
/// </summary>
public class DepartmentDto
{
    /// <summary>
    /// 部门ID
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// 部门编码
    /// </summary>
    public string DepartmentCode { get; set; } = string.Empty;

    /// <summary>
    /// 部门名称
    /// </summary>
    public string DepartmentName { get; set; } = string.Empty;

    /// <summary>
    /// 上级部门ID
    /// </summary>
    public Guid? ParentId { get; set; }

    /// <summary>
    /// 上级部门名称
    /// </summary>
    public string? ParentName { get; set; }

    /// <summary>
    /// 部门描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 排序号
    /// </summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// 子部门列表
    /// </summary>
    public List<DepartmentDto>? Children { get; set; }

    /// <summary>
    /// 用户数量
    /// </summary>
    public int UserCount { get; set; }
}

/// <summary>
/// 部门查询DTO
/// </summary>
public class DepartmentQueryDto
{
    /// <summary>
    /// 部门编码
    /// </summary>
    public string? DepartmentCode { get; set; }

    /// <summary>
    /// 部门名称
    /// </summary>
    public string? DepartmentName { get; set; }

    /// <summary>
    /// 上级部门ID
    /// </summary>
    public Guid? ParentId { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool? IsEnabled { get; set; }

    /// <summary>
    /// 页码
    /// </summary>
    public int PageIndex { get; set; } = 1;

    /// <summary>
    /// 页大小
    /// </summary>
    public int PageSize { get; set; } = 20;
}

/// <summary>
/// 设置部门状态DTO
/// </summary>
public class SetDepartmentStatusDto
{
    /// <summary>
    /// 部门ID
    /// </summary>
    public Guid DepartmentId { get; set; }
    
    /// <summary>
    /// 是否启用
    /// </summary>
    public bool IsEnabled { get; set; }
}

/// <summary>
/// 移动部门DTO
/// </summary>
public class MoveDepartmentDto
{
    /// <summary>
    /// 部门ID
    /// </summary>
    public Guid DepartmentId { get; set; }

    /// <summary>
    /// 新的上级部门ID
    /// </summary>
    public Guid? NewParentId { get; set; }
}