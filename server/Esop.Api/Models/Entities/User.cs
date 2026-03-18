using System;
using SqlSugar;

namespace Esop.Api.Models.Entities;

/// <summary>
/// 用户实体
/// </summary>
[SugarTable("Users")]
public class User : BaseEntity
{
    /// <summary>
    /// 用户名
    /// </summary>
    [SugarColumn(IsNullable = false, Length = 50)]
    public string UserName { get; set; } = string.Empty;

    /// <summary>
    /// 密码哈希
    /// </summary>
    [SugarColumn(IsNullable = false, Length = 256)]
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>
    /// 邮箱
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 100)]
    public string? Email { get; set; }

    /// <summary>
    /// 手机号
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 20)]
    public string? PhoneNumber { get; set; }

    /// <summary>
    /// 真实姓名
    /// </summary>
    [SugarColumn(IsNullable = false, Length = 50)]
    public string RealName { get; set; } = string.Empty;

    /// <summary>
    /// 头像URL
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 500)]
    public string? Avatar { get; set; }

    /// <summary>
    /// 所属部门ID
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public Guid? DepartmentId { get; set; }

    /// <summary>
    /// 职位
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 50)]
    public string? Position { get; set; }

    /// <summary>
    /// 是否激活
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "1")]
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// 是否锁定
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "0")]
    public bool IsLocked { get; set; } = false;

    /// <summary>
    /// 锁定结束时间
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? LockoutEnd { get; set; }

    /// <summary>
    /// 登录失败次数
    /// </summary>
    [SugarColumn(IsNullable = false, DefaultValue = "0")]
    public int AccessFailedCount { get; set; } = 0;

    /// <summary>
    /// 最后登录时间
    /// </summary>
    [SugarColumn(IsNullable = true)]
    public DateTime? LastLoginTime { get; set; }

    /// <summary>
    /// 最后登录IP
    /// </summary>
    [SugarColumn(IsNullable = true, Length = 50)]
    public string? LastLoginIp { get; set; }

    /// <summary>
    /// 导航属性 - 所属部门
    /// </summary>
    [Navigate(NavigateType.OneToOne, nameof(DepartmentId))]
    public Department? Department { get; set; }

    /// <summary>
    /// 导航属性 - 用户角色
    /// </summary>
    [Navigate(NavigateType.OneToMany, nameof(UserRole.UserId))]
    public List<UserRole>? UserRoles { get; set; }
}