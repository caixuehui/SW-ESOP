using Esop.Api.Models.Dtos;
using Esop.Api.Models.Entities;
using Esop.Api.Services;
using SqlSugar;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 权限管理服务实现
/// </summary>
public class PermissionService : IPermissionService
{
    private readonly ISqlSugarClient _db;

    public PermissionService(ISqlSugarClient db)
    {
        _db = db;
    }

    /// <summary>
    /// 创建权限
    /// </summary>
    public async Task<PermissionDto> CreatePermissionAsync(CreatePermissionDto dto)
    {
        var permission = new Permission
        {
            Id = Guid.NewGuid(),
            PermissionCode = dto.PermissionCode,
            PermissionName = dto.PermissionName,
            PermissionType = dto.PermissionType,
            MenuId = dto.MenuId,
            Description = dto.Description,
            IsEnabled = true,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        await _db.Insertable(permission).ExecuteCommandAsync();
        return await GetPermissionByIdAsync(permission.Id);
    }

    /// <summary>
    /// 更新权限
    /// </summary>
    public async Task<PermissionDto> UpdatePermissionAsync(int id, UpdatePermissionDto dto)
    {
        var permission = await _db.Queryable<Permission>().FirstAsync(x => x.Id == new Guid(id.ToString()));
        if (permission == null)
            throw new Exception("权限不存在");

        permission.PermissionName = dto.PermissionName;
        permission.PermissionType = dto.PermissionType;
        permission.MenuId = dto.MenuId;
        permission.Description = dto.Description;
        permission.UpdatedAt = DateTime.Now;

        await _db.Updateable(permission).ExecuteCommandAsync();
        return await GetPermissionByIdAsync(dto.Id);
    }

    /// <summary>
    /// 删除权限
    /// </summary>
    public async Task<bool> DeletePermissionAsync(Guid id)
    {
        var permission = await _db.Queryable<Permission>().FirstAsync(x => x.Id == id);
        if (permission == null)
            return false;

        permission.IsDelete = true;
        permission.UpdatedAt = DateTime.Now;
        await _db.Updateable(permission).ExecuteCommandAsync();
        return true;
    }

    /// <summary>
    /// 获取权限信息
    /// </summary>
    public async Task<PermissionDto?> GetPermissionByIdAsync(Guid id)
    {
        var permission = await _db.Queryable<Permission>()
            .Where(x => x.Id == id && !x.IsDelete)
            .FirstAsync();

        if (permission == null)
            return null;

        return new PermissionDto
        {
            Id = permission.Id,
            PermissionCode = permission.PermissionCode ?? string.Empty,
            PermissionName = permission.PermissionName ?? string.Empty,
            PermissionType = permission.PermissionType,
            MenuId = permission.MenuId,
            Description = permission.Description ?? string.Empty,
            IsEnabled = permission.IsEnabled,
            CreatedAt = permission.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = permission.UpdatedAt ?? DateTime.MinValue
        };
    }

    /// <summary>
    /// 获取权限列表
    /// </summary>
    public async Task<PagedResponseDto<PermissionDto>> GetPermissionsAsync(PermissionQueryDto query)
    {
        var queryable = _db.Queryable<Permission>()
            .Where(x => !x.IsDelete);

        if (!string.IsNullOrEmpty(query.PermissionCode))
            queryable = queryable.Where(x => x.PermissionCode.Contains(query.PermissionCode));

        if (!string.IsNullOrEmpty(query.PermissionName))
            queryable = queryable.Where(x => x.PermissionName.Contains(query.PermissionName));

        if (query.PermissionType.HasValue)
            queryable = queryable.Where(x => x.PermissionType == query.PermissionType);

        if (query.MenuId.HasValue)
            queryable = queryable.Where(x => x.MenuId == query.MenuId);

        if (query.IsEnabled.HasValue)
            queryable = queryable.Where(x => x.IsEnabled == query.IsEnabled);

        var totalCount = await queryable.CountAsync();
        var permissions = await queryable.ToPageListAsync(query.PageIndex, query.PageSize);
        
        var items = permissions.Select(permission => new PermissionDto
        {
            Id = permission.Id,
            PermissionCode = permission.PermissionCode,
            PermissionName = permission.PermissionName,
            PermissionType = permission.PermissionType,
            MenuId = permission.MenuId,
            Description = permission.Description ?? string.Empty,
            IsEnabled = permission.IsEnabled,
            CreatedAt = permission.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = permission.UpdatedAt ?? DateTime.MinValue
        }).ToList();

        return new PagedResponseDto<PermissionDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageIndex = query.PageIndex,
            PageSize = query.PageSize
        };
    }

    /// <summary>
    /// 获取所有权限
    /// </summary>
    public async Task<List<PermissionDto>> GetAllPermissionsAsync()
    {
        var permissions = await _db.Queryable<Permission>()
            .Where(x => !x.IsDelete)
            .ToListAsync();

        return permissions.Select(permission => new PermissionDto
        {
            Id = permission.Id,
            PermissionCode = permission.PermissionCode,
            PermissionName = permission.PermissionName,
            PermissionType = permission.PermissionType,
            MenuId = permission.MenuId,
            Description = permission.Description ?? string.Empty,
            IsEnabled = permission.IsEnabled,
            CreatedAt = permission.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = permission.UpdatedAt ?? DateTime.MinValue
        }).ToList();
    }

    /// <summary>
    /// 根据类型获取权限
    /// </summary>
    public async Task<List<PermissionDto>> GetPermissionsByTypeAsync(string permissionType)
    {
        var permissions = await _db.Queryable<Permission>()
            .Where(x => x.PermissionType == int.Parse(permissionType) && !x.IsDelete)
            .ToListAsync();

        return permissions.Select(permission => new PermissionDto
        {
            Id = permission.Id,
            PermissionCode = permission.PermissionCode,
            PermissionName = permission.PermissionName,
            PermissionType = permission.PermissionType,
            MenuId = permission.MenuId,
            Description = permission.Description ?? string.Empty,
            IsEnabled = permission.IsEnabled,
            CreatedAt = permission.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = permission.UpdatedAt ?? DateTime.MinValue
        }).ToList();
    }

    /// <summary>
    /// 根据菜单获取权限
    /// </summary>
    public async Task<List<PermissionDto>> GetPermissionsByMenuAsync(Guid menuId)
    {
        var permissions = await _db.Queryable<Permission>()
            .Where(x => x.MenuId == menuId && !x.IsDelete)
            .ToListAsync();

        return permissions.Select(permission => new PermissionDto
        {
            Id = permission.Id,
            PermissionCode = permission.PermissionCode,
            PermissionName = permission.PermissionName,
            PermissionType = permission.PermissionType,
            MenuId = permission.MenuId,
            Description = permission.Description ?? string.Empty,
            IsEnabled = permission.IsEnabled,
            CreatedAt = permission.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = permission.UpdatedAt ?? DateTime.MinValue
        }).ToList();
    }

    /// <summary>
    /// 根据角色获取权限
    /// </summary>
    public async Task<List<PermissionDto>> GetPermissionsByRoleAsync(Guid roleId)
    {
        var permissions = await _db.Queryable<RolePermission>()
            .LeftJoin<Permission>((rp, p) => rp.PermissionId == p.Id)
            .Where((rp, p) => rp.RoleId == roleId && !p.IsDelete)
            .Select((rp, p) => new PermissionDto
            {
                Id = p.Id,
                PermissionCode = p.PermissionCode,
                PermissionName = p.PermissionName,
                PermissionType = p.PermissionType,
                MenuId = p.MenuId,
                Description = p.Description,
                IsEnabled = p.IsEnabled,
                CreatedAt = p.CreatedAt ?? DateTime.MinValue,
                UpdatedAt = p.UpdatedAt ?? DateTime.MinValue
            })
            .ToListAsync();

        return permissions;
    }

    /// <summary>
    /// 根据用户获取权限
    /// </summary>
    public async Task<List<PermissionDto>> GetPermissionsByUserAsync(Guid userId)
    {
        var permissions = await _db.Queryable<UserRole>()
            .LeftJoin<Role>((ur, r) => ur.RoleId == r.Id)
            .LeftJoin<RolePermission>((ur, r, rp) => r.Id == rp.RoleId)
            .LeftJoin<Permission>((ur, r, rp, p) => rp.PermissionId == p.Id)
            .Where((ur, r, rp, p) => ur.UserId == userId && !r.IsDelete && !p.IsDelete)
            .Select((ur, r, rp, p) => new PermissionDto
            {
                Id = p.Id,
                PermissionCode = p.PermissionCode,
                PermissionName = p.PermissionName,
                PermissionType = p.PermissionType,
                MenuId = p.MenuId,
                Description = p.Description ?? string.Empty,
                IsEnabled = p.IsEnabled,
                CreatedAt = p.CreatedAt ?? DateTime.MinValue,
                UpdatedAt = p.UpdatedAt ?? DateTime.MinValue
            })
            .Distinct()
            .ToListAsync();

        return permissions;
    }

    /// <summary>
    /// 根据权限编码获取权限
    /// </summary>
    public async Task<PermissionDto?> GetPermissionByCodeAsync(string permissionCode)
    {
        var permission = await _db.Queryable<Permission>()
            .Where(x => x.PermissionCode == permissionCode && !x.IsDelete)
            .FirstAsync();

        if (permission == null)
            return null;

        return new PermissionDto
        {
            Id = permission.Id,
            PermissionCode = permission.PermissionCode,
            PermissionName = permission.PermissionName,
            PermissionType = permission.PermissionType,
            MenuId = permission.MenuId,
            Description = permission.Description,
            IsEnabled = permission.IsEnabled,
            CreatedAt = permission.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = permission.UpdatedAt ?? DateTime.MinValue
        };
    }

    /// <summary>
    /// 验证用户权限
    /// </summary>
    public async Task<bool> CheckUserPermissionAsync(Guid userId, string permissionCode)
    {
        var hasPermission = await _db.Queryable<UserRole>()
            .LeftJoin<Role>((ur, r) => ur.RoleId == r.Id)
            .LeftJoin<RolePermission>((ur, r, rp) => r.Id == rp.RoleId)
            .LeftJoin<Permission>((ur, r, rp, p) => rp.PermissionId == p.Id)
            .Where((ur, r, rp, p) => ur.UserId == userId && p.PermissionCode == permissionCode && !r.IsDelete && !p.IsDelete)
            .AnyAsync();

        return hasPermission;
    }

    /// <summary>
    /// 验证用户是否拥有指定权限列表中的任一权限
    /// </summary>
    public async Task<bool> CheckUserAnyPermissionAsync(Guid userId, List<string> permissionCodes)
    {
        var hasPermission = await _db.Queryable<UserRole>()
            .LeftJoin<Role>((ur, r) => ur.RoleId == r.Id)
            .LeftJoin<RolePermission>((ur, r, rp) => r.Id == rp.RoleId)
            .LeftJoin<Permission>((ur, r, rp, p) => rp.PermissionId == p.Id)
            .Where((ur, r, rp, p) => ur.UserId == userId && permissionCodes.Contains(p.PermissionCode) && !r.IsDelete && !p.IsDelete)
            .AnyAsync();

        return hasPermission;
    }

    /// <summary>
    /// 验证用户是否拥有指定权限列表中的所有权限
    /// </summary>
    public async Task<bool> CheckUserAllPermissionsAsync(Guid userId, List<string> permissionCodes)
    {
        var userPermissions = await _db.Queryable<UserRole>()
            .LeftJoin<Role>((ur, r) => ur.RoleId == r.Id)
            .LeftJoin<RolePermission>((ur, r, rp) => r.Id == rp.RoleId)
            .LeftJoin<Permission>((ur, r, rp, p) => rp.PermissionId == p.Id)
            .Where((ur, r, rp, p) => ur.UserId == userId && !r.IsDelete && !p.IsDelete)
            .Select((ur, r, rp, p) => p.PermissionCode)
            .Distinct()
            .ToListAsync();

        return permissionCodes.All(code => userPermissions.Contains(code));
    }

    /// <summary>
    /// 验证用户权限
    /// </summary>
    public async Task<bool> ValidateUserPermissionAsync(Guid userId, string permissionCode)
    {
        var hasPermission = await _db.Queryable<UserRole>()
            .LeftJoin<Role>((ur, r) => ur.RoleId == r.Id)
            .LeftJoin<RolePermission>((ur, r, rp) => r.Id == rp.RoleId)
            .LeftJoin<Permission>((ur, r, rp, p) => rp.PermissionId == p.Id)
            .Where((ur, r, rp, p) => ur.UserId == userId && p.PermissionCode == permissionCode && !r.IsDelete && !p.IsDelete)
            .AnyAsync();

        return hasPermission;
    }


    public async Task<bool> SetPermissionStatusAsync(Guid permissionId, bool isEnabled)
    {
        var permission = await _db.Queryable<Permission>().FirstAsync(x => x.Id == permissionId);
        if (permission == null)
            return false;

        permission.IsEnabled = isEnabled;
        permission.UpdatedAt = DateTime.Now;
        await _db.Updateable(permission).ExecuteCommandAsync();
        return true;
    }
}