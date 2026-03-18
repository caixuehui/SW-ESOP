using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 用户角色关联实体
/// </summary>
[SugarTable("UserRoles")]
public class UserRole : BaseEntity
{
    /// <summary>
    /// 用户ID
    /// </summary>
    [SugarColumn(IsNullable = false)]
    public Guid UserId { get; set; }

    /// <summary>
    /// 角色ID
    /// </summary>
    [SugarColumn(IsNullable = false)]
    public Guid RoleId { get; set; }

    /// <summary>
    /// 导航属性 - 用户
    /// </summary>
    [Navigate(NavigateType.OneToOne, nameof(UserId))]
    public User? User { get; set; }

    /// <summary>
    /// 导航属性 - 角色
    /// </summary>
    [Navigate(NavigateType.OneToOne, nameof(RoleId))]
    public Role? Role { get; set; }
}