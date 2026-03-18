using Esop.Api.Models.Dtos;
using Esop.Api.Models.Entities;
using Esop.Api.Services;
using SqlSugar;
using BCrypt.Net;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 用户管理服务实现
/// </summary>
public class UserService : IUserService
{
    private readonly ISqlSugarClient _db;

    public UserService(ISqlSugarClient db)
    {
        _db = db;
    }

    /// <summary>
    /// 创建用户
    /// </summary>
    public async Task<UserDto> CreateUserAsync(CreateUserDto dto)
    {
        var user = new User
            {
                Id = Guid.NewGuid(),
                UserName = dto.UserName,
                PasswordHash = GeneratePasswordHash(dto.Password),
                Email = dto.Email,
                PhoneNumber = dto.PhoneNumber,
                RealName = !string.IsNullOrEmpty(dto.RealName) ? dto.RealName : (dto.UserName ?? "User"), // 确保RealName非空
                DepartmentId = dto.DepartmentId,
                IsActive = true,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                CreatedBy = "System",
                UpdatedBy = "System"
            };

        await _db.Insertable(user).ExecuteCommandAsync();
        return await GetUserByIdAsync(user.Id);
    }

    /// <summary>
    /// 更新用户
    /// </summary>
    public async Task<UserDto> UpdateUserAsync(UpdateUserDto dto)
    {
        var user = await _db.Queryable<User>().FirstAsync(x => x.Id == dto.Id);
        if (user == null)
            throw new Exception("用户不存在");

        user.Email = dto.Email;
        user.PhoneNumber = dto.PhoneNumber;
        user.RealName = dto.RealName;
        user.DepartmentId = dto.DepartmentId;
        user.UpdatedAt = DateTime.Now;
        user.IsActive = dto.IsEnabled;

        await _db.Updateable(user).ExecuteCommandAsync();
        return await GetUserByIdAsync(dto.Id);
    }

    /// <summary>
    /// 删除用户
    /// </summary>
    public async Task<bool> DeleteUserAsync(Guid id)
    {
        var user = await _db.Queryable<User>().FirstAsync(x => x.Id == id);
        if (user == null)
            return false;

        user.IsDelete = true;
        user.UpdatedAt = DateTime.Now;
        await _db.Updateable(user).ExecuteCommandAsync();
        return true;
    }

    /// <summary>
    /// 根据用户名获取用户
    /// </summary>
    public async Task<UserDto?> GetUserByUserNameAsync(string userName)
    {
        var user = await _db.Queryable<User>()
            .Where(x => x.UserName == userName && !x.IsDelete)
            .FirstAsync();

        if (user == null)
            return null;

        return new UserDto
        {
            Id = user.Id,
            UserName = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            RealName = user.RealName ?? string.Empty,
            DepartmentId = user.DepartmentId,
            IsEnabled = user.IsActive,
            CreatedAt = user.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = user.UpdatedAt ?? DateTime.MinValue
        };
    }

    /// <summary>
    /// 获取用户信息
    /// </summary>
    public async Task<UserDto?> GetUserByIdAsync(Guid id)
    {
        var user = await _db.Queryable<User>()
            .Where(x => x.Id == id && !x.IsDelete)
            .FirstAsync();

        if (user == null)
            return null;

        return new UserDto
        {
            Id = user.Id,
            UserName = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            RealName = user.RealName ?? string.Empty,
            DepartmentId = user.DepartmentId,
            IsEnabled = user.IsActive,
            CreatedAt = user.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = user.UpdatedAt ?? DateTime.MinValue
        };
    }

    /// <summary>
    /// 获取用户列表
    /// </summary>
    public async Task<PagedResponseDto<UserDto>> GetUsersAsync(UserQueryDto query)
    {
        var total = 0;
        var users = await _db.Queryable<User>()
            .Where(x => !x.IsDelete)
            .WhereIF(!string.IsNullOrEmpty(query.UserName), x => (x.UserName ?? string.Empty).Contains(query.UserName ?? string.Empty))
            .WhereIF(!string.IsNullOrEmpty(query.RealName), x => (x.RealName ?? string.Empty).Contains(query.RealName ?? string.Empty))
            .WhereIF(query.DepartmentId.HasValue, x => x.DepartmentId == query.DepartmentId)
            .WhereIF(query.IsEnabled.HasValue, x => x.IsActive == query.IsEnabled)
            .ToPageListAsync(query.PageIndex, query.PageSize, total);

        var userDtos = users.Select(user => new UserDto
        {
            Id = user.Id,
            UserName = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            RealName = user.RealName ?? string.Empty,
            DepartmentId = user.DepartmentId,
            IsEnabled = user.IsActive,
            CreatedAt = user.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = user.UpdatedAt ?? DateTime.MinValue
        }).ToList();

        return new PagedResponseDto<UserDto>
        {
            Items = userDtos,
            TotalCount = total,
            PageIndex = query.PageIndex,
            PageSize = query.PageSize
        };
    }

    /// <summary>
    /// 重置用户密码
    /// </summary>
    public async Task<bool> ResetPasswordAsync(Guid id, string newPassword)
    {
        var user = await _db.Queryable<User>().FirstAsync(x => x.Id == id);
        if (user == null)
            return false;

        user.PasswordHash = GeneratePasswordHash(newPassword);
        user.UpdatedAt = DateTime.Now;
        await _db.Updateable(user).ExecuteCommandAsync();
        return true;
    }

    /// <summary>
    /// 修改用户密码
    /// </summary>
    public async Task<bool> ChangePasswordAsync(Guid id, string oldPassword, string newPassword)
    {
        var user = await _db.Queryable<User>().FirstAsync(x => x.Id == id);
        if (user == null || !VerifyPassword(oldPassword, user.PasswordHash))
            return false;

        user.PasswordHash = GeneratePasswordHash(newPassword);
        user.UpdatedAt = DateTime.Now;
        await _db.Updateable(user).ExecuteCommandAsync();
        return true;
    }

    /// <summary>
    /// 设置用户状态
    /// </summary>
    public async Task<bool> SetUserStatusAsync(Guid id, bool isActive)
    {
        var user = await _db.Queryable<User>().FirstAsync(x => x.Id == id);
        if (user == null)
            return false;

        user.IsActive = isActive;
        user.UpdatedAt = DateTime.Now;
        await _db.Updateable(user).ExecuteCommandAsync();
        return true;
    }

    /// <summary>
    /// 分配用户角色
    /// </summary>
    public async Task<bool> AssignUserRolesAsync(UserRoleAssignmentDto dto)
    {
        // 删除现有用户角色
        await _db.Deleteable<UserRole>()
            .Where(x => x.UserId == dto.UserId)
            .ExecuteCommandAsync();

        // 添加新角色
        var userRoles = dto.RoleIds.Select(roleId => new UserRole
        {
            Id = Guid.NewGuid(),
            UserId = dto.UserId,
            RoleId = roleId,
            CreatedAt = DateTime.Now
        }).ToList();

        await _db.Insertable(userRoles).ExecuteCommandAsync();
        return true;
    }

    /// <summary>
    /// 获取用户权限
    /// </summary>
    public async Task<UserPermissionDto> GetUserPermissionsAsync(Guid userId)
    {
        var permissions = await _db.Queryable<UserRole>()
            .LeftJoin<Role>((ur, r) => ur.RoleId == r.Id)
            .LeftJoin<RolePermission>((ur, r, rp) => r.Id == rp.RoleId)
            .LeftJoin<Permission>((ur, r, rp, p) => rp.PermissionId == p.Id)
            .Where((ur, r, rp, p) => ur.UserId == userId && !r.IsDelete && !p.IsDelete)
            .Select((ur, r, rp, p) => p.PermissionCode)
            .Distinct()
            .ToListAsync();

        return new UserPermissionDto
        {
            UserId = userId,
            Permissions = permissions.Select(p => new PermissionDto { PermissionCode = p }).ToList()
        };
    }

    /// <summary>
    /// 验证用户登录
    /// </summary>
    public async Task<UserDto?> ValidateUserAsync(string userName, string password)
    {
        var user = await _db.Queryable<User>()
            .Where(x => x.UserName == userName && !x.IsDelete && x.IsActive)
            .FirstAsync();

        if (user == null || !VerifyPassword(password, user.PasswordHash))
            return null;

        return new UserDto
        {
            Id = user.Id,
            UserName = user.UserName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            RealName = user.RealName,
            DepartmentId = user.DepartmentId,
            IsEnabled = user.IsActive,
            CreatedAt = user.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = user.UpdatedAt ?? DateTime.MinValue
        };
    }

    /// <summary>
    /// 生成密码哈希
    /// </summary>
    private string GeneratePasswordHash(string password)
    {
        return BCrypt.Net.BCrypt.HashPassword(password);
    }

    /// <summary>
    /// 验证密码
    /// </summary>
    private bool VerifyPassword(string password, string passwordHash)
    {
        return BCrypt.Net.BCrypt.Verify(password, passwordHash);
    }
}