using System;

namespace Esop.Api.Models.Dtos;

/// <summary>
/// 刷新令牌请求DTO
/// </summary>
public class RefreshTokenRequestDto
{
    /// <summary>
    /// 刷新令牌
    /// </summary>
    public string RefreshToken { get; set; } = string.Empty;
}

/// <summary>
/// 强制登出请求DTO
/// </summary>
public class ForceLogoutRequestDto
{
    /// <summary>
    /// 用户ID
    /// </summary>
    public Guid UserId { get; set; }
    
    /// <summary>
    /// 登出原因
    /// </summary>
    public string? Reason { get; set; }
}

/// <summary>
/// 验证密码请求DTO
/// </summary>
public class ValidatePasswordRequestDto
{
    /// <summary>
    /// 用户ID
    /// </summary>
    public Guid UserId { get; set; }
    
    /// <summary>
    /// 密码
    /// </summary>
    public string Password { get; set; } = string.Empty;
}