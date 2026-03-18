using Esop.Api.Models.Dtos;
using Esop.Api.Models.Entities;
using Esop.Api.Services;
using SqlSugar;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 菜单管理服务实现
/// </summary>
public class MenuService : IMenuService
{
    private readonly ISqlSugarClient _db;

    public MenuService(ISqlSugarClient db)
    {
        _db = db;
    }

    /// <summary>
    /// 创建菜单
    /// </summary>
    public async Task<MenuDto> CreateMenuAsync(CreateMenuDto dto)
    {
        var menu = new Menu
        {
            Id = Guid.NewGuid(),
            MenuCode = dto.MenuCode,
            MenuName = dto.MenuName,
            MenuType = dto.MenuType,
            ParentId = dto.ParentId,
            Path = dto.RoutePath,
            Icon = dto.Icon,
            SortOrder = dto.SortOrder,
            Description = dto.Description,
            IsEnabled = true,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        await _db.Insertable(menu).ExecuteCommandAsync();
        return await GetMenuByIdAsync(menu.Id);
    }

    /// <summary>
    /// 更新菜单
    /// </summary>
    public async Task<MenuDto> UpdateMenuAsync(int id, UpdateMenuDto dto)
    {
        var menu = await _db.Queryable<Menu>().FirstAsync(x => x.Id == new Guid(id.ToString()));
        if (menu == null)
            throw new Exception("菜单不存在");

        menu.MenuName = dto.MenuName;
        menu.MenuType = dto.MenuType;
        menu.ParentId = dto.ParentId;
        menu.Path = dto.MenuPath;
        menu.Icon = dto.MenuIcon;
        menu.SortOrder = dto.SortOrder;
        menu.Description = dto.Description;
        menu.UpdatedAt = DateTime.Now;

        await _db.Updateable(menu).ExecuteCommandAsync();
        return await GetMenuByIdAsync(dto.Id);
    }

    /// <summary>
    /// 删除菜单
    /// </summary>
    public async Task<bool> DeleteMenuAsync(Guid id)
    {
        var menu = await _db.Queryable<Menu>().FirstAsync(x => x.Id == id);
        if (menu == null)
            return false;

        menu.IsDelete = true;
        menu.UpdatedAt = DateTime.Now;
        await _db.Updateable(menu).ExecuteCommandAsync();
        return true;
    }

    /// <summary>
    /// 获取菜单信息
    /// </summary>
    public async Task<MenuDto?> GetMenuByIdAsync(Guid id)
    {
        var menu = await _db.Queryable<Menu>()
            .Where(x => x.Id == id && !x.IsDelete)
            .FirstAsync();

        if (menu == null)
            return null;

        return new MenuDto
        {
            Id = menu.Id,
            MenuCode = menu.MenuCode,
            MenuName = menu.MenuName,
            MenuType = menu.MenuType,
            ParentId = menu.ParentId,
            MenuPath = menu.Path ?? menu.MenuPath,
            MenuIcon = menu.Icon,
            SortOrder = menu.SortOrder,

            IsEnabled = menu.IsEnabled,
            CreatedAt = menu.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = menu.UpdatedAt ?? DateTime.MinValue
        };
    }

    /// <summary>
    /// 根据菜单编码获取菜单信息
    /// </summary>
    public async Task<MenuDto?> GetMenuByCodeAsync(string menuCode)
    {
        var menu = await _db.Queryable<Menu>()
            .Where(x => x.MenuCode == menuCode && !x.IsDelete)
            .FirstAsync();

        if (menu == null)
            return null;

        return new MenuDto
        {
            Id = menu.Id,
            MenuCode = menu.MenuCode ?? string.Empty,
            MenuName = menu.MenuName ?? string.Empty,
            MenuPath = menu.MenuPath ?? string.Empty,
            MenuIcon = menu.Icon ?? string.Empty,
            ParentId = menu.ParentId,
            MenuType = menu.MenuType,
            SortOrder = menu.SortOrder,
            IsEnabled = menu.IsEnabled,
            CreatedAt = menu.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = menu.UpdatedAt ?? DateTime.MinValue
        };
    }

    /// <summary>
    /// 获取菜单列表
    /// </summary>
    public async Task<PagedResponseDto<MenuDto>> GetMenusAsync(MenuQueryDto query)
    {
        var queryable = _db.Queryable<Menu>()
            .Where(x => !x.IsDelete);

        if (!string.IsNullOrEmpty(query.MenuCode))
            queryable = queryable.Where(x => x.MenuCode.Contains(query.MenuCode));

        if (!string.IsNullOrEmpty(query.MenuName))
            queryable = queryable.Where(x => x.MenuName.Contains(query.MenuName));

        if (query.MenuType.HasValue)
            queryable = queryable.Where(x => x.MenuType == query.MenuType);

        if (query.ParentId.HasValue)
            queryable = queryable.Where(x => x.ParentId == query.ParentId);

        if (query.IsEnabled.HasValue)
            queryable = queryable.Where(x => x.IsEnabled == query.IsEnabled);

        var totalCount = await queryable.CountAsync();
        var menus = await queryable.OrderBy(x => x.SortOrder)
            .ToPageListAsync(query.PageIndex, query.PageSize);
        
        var menuDtos = menus.Select(menu => new MenuDto
        {
            Id = menu.Id,
            MenuCode = menu.MenuCode,
            MenuName = menu.MenuName,
            MenuType = menu.MenuType,
            ParentId = menu.ParentId,
            MenuPath = menu.Path ?? menu.MenuPath,
            MenuIcon = menu.Icon,
            SortOrder = menu.SortOrder,
            Description = menu.Description,
            IsEnabled = menu.IsEnabled,
            CreatedAt = menu.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = menu.UpdatedAt ?? DateTime.MinValue
        }).ToList();

        return new PagedResponseDto<MenuDto>
        {
            Items = menuDtos,
            TotalCount = totalCount,
            PageIndex = query.PageIndex,
            PageSize = query.PageSize
        };
    }

    /// <summary>
    /// 获取所有菜单
    /// </summary>
    public async Task<List<MenuDto>> GetAllMenusAsync()
    {
        var menus = await _db.Queryable<Menu>()
            .Where(x => !x.IsDelete)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

        return menus.Select(menu => new MenuDto
        {
            Id = menu.Id,
            MenuCode = menu.MenuCode,
            MenuName = menu.MenuName,
            MenuType = menu.MenuType,
            ParentId = menu.ParentId,
            MenuPath = menu.Path ?? menu.MenuPath,
            MenuIcon = menu.Icon,
            SortOrder = menu.SortOrder,
            IsEnabled = menu.IsEnabled,
            CreatedAt = menu.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = menu.UpdatedAt ?? DateTime.MinValue
        }).ToList();
    }

    /// <summary>
    /// 获取用户菜单
    /// </summary>
    public async Task<List<MenuDto>> GetUserMenusAsync(Guid userId)
    {
        var menus = await _db.Queryable<UserRole>()
            .LeftJoin<Role>((ur, r) => ur.RoleId == r.Id)
            .LeftJoin<RoleMenu>((ur, r, rm) => r.Id == rm.RoleId)
            .LeftJoin<Menu>((ur, r, rm, m) => rm.MenuId == m.Id)
            .Where((ur, r, rm, m) => ur.UserId == userId && !r.IsDelete && !m.IsDelete && m.IsEnabled)
            .Select((ur, r, rm, m) => new MenuDto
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
            .Distinct()
            .ToListAsync();

        return menus;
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
    /// 获取用户菜单树
    /// </summary>
    public async Task<List<MenuDto>> GetUserMenuTreeAsync(Guid userId)
    {
        var menus = await _db.Queryable<UserRole>()
            .LeftJoin<Role>((ur, r) => ur.RoleId == r.Id)
            .LeftJoin<RoleMenu>((ur, r, rm) => r.Id == rm.RoleId)
            .LeftJoin<Menu>((ur, r, rm, m) => rm.MenuId == m.Id)
            .Where((ur, r, rm, m) => ur.UserId == userId && !r.IsDelete && !m.IsDelete && m.IsEnabled)
            .Select((ur, r, rm, m) => new MenuDto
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
            .Distinct()
            .ToListAsync();

        return BuildMenuTree(menus, null);
    }

    /// <summary>
    /// 获取菜单树
    /// </summary>
    public async Task<List<MenuDto>> GetMenuTreeAsync()
    {
        var menus = await GetAllMenusAsync();
        return BuildMenuTree(menus, null);
    }

    /// <summary>
    /// 获取子菜单
    /// </summary>
    public async Task<List<MenuDto>> GetChildMenusAsync(Guid? parentId)
    {
        var menus = await _db.Queryable<Menu>()
            .Where(x => x.ParentId == parentId && !x.IsDelete)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

        return menus.Select(menu => new MenuDto
        {
            Id = menu.Id,
            MenuCode = menu.MenuCode,
            MenuName = menu.MenuName,
            MenuType = menu.MenuType,
            ParentId = menu.ParentId,
            MenuPath = menu.Path ?? menu.MenuPath,
            MenuIcon = menu.Icon,
            SortOrder = menu.SortOrder,
            IsEnabled = menu.IsEnabled,
            CreatedAt = menu.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = menu.UpdatedAt ?? DateTime.MinValue
        }).ToList();
    }

    /// <summary>
    /// 获取角色菜单树
    /// </summary>
    public async Task<List<MenuDto>> GetRoleMenuTreeAsync(Guid roleId)
    {
        var menus = await _db.Queryable<RoleMenu>()
            .LeftJoin<Menu>((rm, m) => rm.MenuId == m.Id)
            .Where((rm, m) => rm.RoleId == roleId && !m.IsDelete && m.IsEnabled)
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

        return BuildMenuTree(menus, null);
    }

    /// <summary>
    /// 设置菜单状态
    /// </summary>
    public async Task<bool> SetMenuStatusAsync(Guid id, bool isEnabled)
    {
        var menu = await _db.Queryable<Menu>().FirstAsync(x => x.Id == id);
        if (menu == null)
            return false;

        menu.IsEnabled = isEnabled;
        menu.UpdatedAt = DateTime.Now;
        await _db.Updateable(menu).ExecuteCommandAsync();
        return true;
    }

    /// <summary>
    /// 验证菜单访问权限
    /// </summary>
    public async Task<bool> ValidateMenuAccessAsync(Guid userId, string routePath)
    {
        var hasAccess = await _db.Queryable<UserRole>()
            .LeftJoin<Role>((ur, r) => ur.RoleId == r.Id)
            .LeftJoin<RoleMenu>((ur, r, rm) => r.Id == rm.RoleId)
            .LeftJoin<Menu>((ur, r, rm, m) => rm.MenuId == m.Id)
            .Where((ur, r, rm, m) => ur.UserId == userId && m.MenuPath == routePath && !r.IsDelete && !m.IsDelete && m.IsEnabled)
            .AnyAsync();

        return hasAccess;
    }

    /// <summary>
    /// 获取菜单路径
    /// </summary>
    public async Task<List<MenuDto>> GetMenuPathAsync(Guid menuId)
    {
        var path = new List<MenuDto>();
        var currentMenu = await GetMenuByIdAsync(menuId);
        
        while (currentMenu != null)
        {
            path.Insert(0, currentMenu);
            if (currentMenu.ParentId.HasValue)
                currentMenu = await GetMenuByIdAsync(currentMenu.ParentId.Value);
            else
                currentMenu = null;
        }

        return path;
    }

    /// <summary>
    /// 检查用户菜单访问权限
    /// </summary>
    public async Task<bool> CheckUserMenuAccessAsync(Guid userId, string menuCode)
    {
        var hasAccess = await _db.Queryable<UserRole>()
            .LeftJoin<Role>((ur, r) => ur.RoleId == r.Id)
            .LeftJoin<RoleMenu>((ur, r, rm) => r.Id == rm.RoleId)
            .LeftJoin<Menu>((ur, r, rm, m) => rm.MenuId == m.Id)
            .Where((ur, r, rm, m) => ur.UserId == userId && m.MenuCode == menuCode && !r.IsDelete && !m.IsDelete && m.IsEnabled)
            .AnyAsync();

        return hasAccess;
    }

    /// <summary>
    /// 构建菜单树
    /// </summary>
    private List<MenuDto> BuildMenuTree(List<MenuDto> menus, Guid? parentId)
    {
        var result = new List<MenuDto>();
        var children = menus.Where(m => m.ParentId == parentId).OrderBy(m => m.SortOrder).ToList();

        foreach (var child in children)
        {
            var menuDto = new MenuDto
            {
                Id = child.Id,
                MenuCode = child.MenuCode,
                MenuName = child.MenuName,
                MenuType = child.MenuType,
                ParentId = child.ParentId,
                MenuPath = child.MenuPath,
                MenuIcon = child.MenuIcon,
                SortOrder = child.SortOrder,
                Description = child.Description,
                IsEnabled = child.IsEnabled,
                CreatedAt = child.CreatedAt,
                UpdatedAt = child.UpdatedAt,
                Children = BuildMenuTree(menus, child.Id)
            };
            result.Add(menuDto);
        }

        return result;
    }
}