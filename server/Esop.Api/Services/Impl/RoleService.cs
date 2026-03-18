using Esop.Api.Models.Dtos;
using Esop.Api.Models.Entities;
using Esop.Api.Services;
using SqlSugar;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 角色管理服务实现
/// </summary>
public class RoleService : IRoleService
{
    private readonly ISqlSugarClient _db;

    public RoleService(ISqlSugarClient db)
    {
        _db = db;
    }

    /// <summary>
    /// 创建角色
    /// </summary>
    public async Task<RoleDto> CreateRoleAsync(CreateRoleDto dto)
    {
        var role = new Role
        {
            Id = Guid.NewGuid(),
            RoleCode = dto.RoleCode,
            RoleName = dto.RoleName,
            RoleType = dto.RoleType,
            Description = dto.Description,
            IsEnabled = true,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        await _db.Insertable(role).ExecuteCommandAsync();
        return await GetRoleByIdAsync(role.Id);
    }

    /// <summary>
    /// 更新角色
    /// </summary>
    public async Task<RoleDto> UpdateRoleAsync(UpdateRoleDto dto)
    {
        var role = await _db.Queryable<Role>().FirstAsync(x => x.Id == dto.Id && !x.IsDelete);
        if (role == null)
            throw new Exception("角色不存在");

        role.RoleName = dto.RoleName;
        role.RoleType = dto.RoleType;
        role.Description = dto.Description;
        role.UpdatedAt = DateTime.Now;

        await _db.Updateable(role).ExecuteCommandAsync();
        return await GetRoleByIdAsync(dto.Id);
    }

    /// <summary>
    /// 删除角色
    /// </summary>
    public async Task<bool> DeleteRoleAsync(Guid id)
    {
        var role = await _db.Queryable<Role>().FirstAsync(x => x.Id == id);
        if (role == null)
            return false;

        role.IsDelete = true;
        role.UpdatedAt = DateTime.Now;
        await _db.Updateable(role).ExecuteCommandAsync();
        return true;
    }

    /// <summary>
    /// 根据角色编码获取角色
    /// </summary>
    public async Task<RoleDto?> GetRoleByCodeAsync(string roleCode)
    {
        var role = await _db.Queryable<Role>().FirstAsync(x => x.RoleCode == roleCode && !x.IsDelete);
        if (role == null)
            return null;

        return new RoleDto
        {
            Id = role.Id,
            RoleCode = role.RoleCode ?? string.Empty,
            RoleName = role.RoleName ?? string.Empty,
            RoleType = role.RoleType,
            Description = role.Description ?? string.Empty,
            IsEnabled = role.IsEnabled,
            CreatedAt = role.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = role.UpdatedAt ?? DateTime.MinValue
        };
    }

    /// <summary>
    /// 获取所有角色
    /// </summary>
    public async Task<List<RoleDto>> GetAllRolesAsync()
    {
        var roles = await _db.Queryable<Role>().Where(x => !x.IsDelete).ToListAsync();
        return roles.Select(role => new RoleDto
        {
            Id = role.Id,
            RoleCode = role.RoleCode ?? string.Empty,
            RoleName = role.RoleName ?? string.Empty,
            RoleType = role.RoleType,
            Description = role.Description ?? string.Empty,
            IsEnabled = role.IsEnabled,
            CreatedAt = role.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = role.UpdatedAt ?? DateTime.MinValue
        }).ToList();
    }

    /// <summary>
    /// 获取角色信息
    /// </summary>
    public async Task<RoleDto?> GetRoleByIdAsync(Guid id)
    {
        var role = await _db.Queryable<Role>()
            .Where(x => x.Id == id && !x.IsDelete)
            .FirstAsync();

        if (role == null)
            return null;

        return new RoleDto
        {
            Id = role.Id,
            RoleCode = role.RoleCode,
            RoleName = role.RoleName,
            RoleType = role.RoleType,
            Description = role.Description,
            IsEnabled = role.IsEnabled,
            CreatedAt = role.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = role.UpdatedAt ?? DateTime.MinValue
        };
    }

    /// <summary>
    /// 获取角色列表
    /// </summary>
    public async Task<PagedResponseDto<RoleDto>> GetRolesAsync(RoleQueryDto query)
    {
        var total = 0;
        var roles = await _db.Queryable<Role>()
            .Where(x => !x.IsDelete)
            .WhereIF(!string.IsNullOrEmpty(query.RoleCode), x => x.RoleCode.Contains(query.RoleCode!))
            .WhereIF(!string.IsNullOrEmpty(query.RoleName), x => x.RoleName.Contains(query.RoleName!))
            .WhereIF(query.RoleType.HasValue, x => x.RoleType == query.RoleType)
            .WhereIF(query.IsEnabled.HasValue, x => x.IsEnabled == query.IsEnabled)
            .ToPageListAsync(query.PageIndex, query.PageSize, total);

        var roleDtos = roles.Select(role => new RoleDto
        {
            Id = role.Id,
            RoleCode = role.RoleCode,
            RoleName = role.RoleName,
            RoleType = role.RoleType,
            Description = role.Description,
            IsEnabled = role.IsEnabled,
            CreatedAt = role.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = role.UpdatedAt ?? DateTime.MinValue
        }).ToList();

        return new PagedResponseDto<RoleDto>
        {
            Items = roleDtos,
            TotalCount = total,
            PageIndex = query.PageIndex,
            PageSize = query.PageSize
        };
    }

    /// <summary>
    /// 分配角色权限
    /// </summary>
    public async Task<bool> AssignRolePermissionsAsync(RolePermissionAssignmentDto dto)
    {
        // 删除现有角色权限
        await _db.Deleteable<RolePermission>()
            .Where(x => x.RoleId == dto.RoleId)
            .ExecuteCommandAsync();

        // 添加新权限
        var rolePermissions = dto.PermissionIds.Select(permissionId => new RolePermission
        {
            Id = Guid.NewGuid(),
            RoleId = dto.RoleId,
            PermissionId = permissionId,
            CreatedAt = DateTime.Now
        }).ToList();

        await _db.Insertable(rolePermissions).ExecuteCommandAsync();
        return true;
    }

    /// <summary>
    /// 分配角色菜单
    /// </summary>
    public async Task<bool> AssignRoleMenusAsync(RoleMenuAssignmentDto dto)
    {
        // 删除现有角色菜单
        await _db.Deleteable<RoleMenu>()
            .Where(x => x.RoleId == dto.RoleId)
            .ExecuteCommandAsync();

        // 添加新菜单
        var roleMenus = dto.MenuIds.Select(menuId => new RoleMenu
        {
            Id = Guid.NewGuid(),
            RoleId = dto.RoleId,
            MenuId = menuId,
            CreatedAt = DateTime.Now
        }).ToList();

        await _db.Insertable(roleMenus).ExecuteCommandAsync();
        return true;
    }

    /// <summary>
    /// 获取角色权限
    /// </summary>
    public async Task<List<PermissionDto>> GetRolePermissionsAsync(Guid roleId)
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
    /// 获取角色菜单
    /// </summary>
    public async Task<List<MenuDto>> GetRoleMenusAsync(Guid roleId)
    {
        var menus = await _db.Queryable<RoleMenu>()
            .LeftJoin<Menu>((rm, m) => rm.MenuId == m.Id)
            .Where((rm, m) => rm.RoleId == roleId && !m.IsDelete)
            .Select((rm, m) => new MenuDto
            {
                Id = m.Id,
                MenuCode = m.MenuCode,
                MenuName = m.MenuName,
                MenuType = m.MenuType,
                ParentId = m.ParentId,
                MenuPath = m.Path ?? m.MenuPath,
                MenuIcon = m.Icon,
                SortOrder = m.SortOrder,
                IsEnabled = m.IsEnabled,
                CreatedAt = m.CreatedAt ?? DateTime.MinValue,
                UpdatedAt = m.UpdatedAt ?? DateTime.MinValue
            })
            .ToListAsync();

        return menus;
    }

    /// <summary>
    /// 获取角色用户列表
    /// </summary>
    public async Task<List<UserDto>> GetRoleUsersAsync(Guid roleId)
    {
        var users = await _db.Queryable<UserRole>()
            .LeftJoin<User>((ur, u) => ur.UserId == u.Id)
            .Where((ur, u) => ur.RoleId == roleId && !u.IsDelete)
            .Select((ur, u) => new UserDto
            {
                Id = u.Id,
                UserName = u.UserName,
                Email = u.Email,
                PhoneNumber = u.PhoneNumber,
                RealName = u.RealName,
                DepartmentId = u.DepartmentId,
                IsEnabled = u.IsActive,
                CreatedAt = u.CreatedAt ?? DateTime.MinValue,
                UpdatedAt = u.UpdatedAt ?? DateTime.MinValue
            })
            .ToListAsync();

        return users;
    }

    /// <summary>
    /// 设置角色状态
    /// </summary>
    public async Task<bool> SetRoleStatusAsync(Guid roleId, bool isEnabled)
    {
        var role = await _db.Queryable<Role>().FirstAsync(x => x.Id == roleId && !x.IsDelete);
        if (role == null)
            return false;

        role.IsEnabled = isEnabled;
        role.UpdatedAt = DateTime.Now;
        await _db.Updateable(role).ExecuteCommandAsync();
        return true;
    }
}