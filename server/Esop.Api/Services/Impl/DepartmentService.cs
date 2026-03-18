using Esop.Api.Models.Dtos;
using Esop.Api.Models.Entities;
using Esop.Api.Services;
using SqlSugar;

namespace Esop.Api.Services.Impl;

/// <summary>
/// 部门管理服务实现
/// </summary>
public class DepartmentService : IDepartmentService
{
    private readonly ISqlSugarClient _db;

    public DepartmentService(ISqlSugarClient db)
    {
        _db = db;
    }

    /// <summary>
    /// 创建部门
    /// </summary>
    public async Task<DepartmentDto> CreateDepartmentAsync(CreateDepartmentDto dto)
    {
        // 计算层级和路径
        int level = 1;
        string? path = null;
        
        if (dto.ParentId.HasValue)
        {
            var parentDepartment = await _db.Queryable<Department>().FirstAsync(x => x.Id == dto.ParentId.Value);
            if (parentDepartment != null)
            {
                level = parentDepartment.Level + 1;
                path = string.IsNullOrEmpty(parentDepartment.Path) 
                    ? parentDepartment.Id.ToString() 
                    : $"{parentDepartment.Path},{parentDepartment.Id}";
            }
        }

        var department = new Department
        {
            Id = Guid.NewGuid(),
            DepartmentCode = dto.DepartmentCode,
            DepartmentName = dto.DepartmentName,
            ParentId = dto.ParentId,
            SortOrder = dto.SortOrder,
            Level = level,
            Path = path,
            IsEnabled = true,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        await _db.Insertable(department).ExecuteCommandAsync();
        return await GetDepartmentByIdAsync(department.Id);
    }

    /// <summary>
    /// 更新部门
    /// </summary>
    public async Task<DepartmentDto> UpdateDepartmentAsync(UpdateDepartmentDto dto)
    {
        var department = await _db.Queryable<Department>().FirstAsync(x => x.Id == dto.Id);
        if (department == null)
            throw new Exception("部门不存在");

        // 如果父部门ID发生变化，需要更新层级和路径
        if (department.ParentId != dto.ParentId)
        {
            await UpdateDepartmentHierarchyAsync(department, dto.ParentId);
        }

        department.DepartmentName = dto.DepartmentName;
        department.ParentId = dto.ParentId;
        department.SortOrder = dto.SortOrder;
        department.IsEnabled = dto.IsEnabled;
        department.UpdatedAt = DateTime.Now;

        await _db.Updateable(department).ExecuteCommandAsync();
        return await GetDepartmentByIdAsync(dto.Id);
    }

    /// <summary>
    /// 删除部门
    /// </summary>
    public async Task<bool> DeleteDepartmentAsync(Guid departmentId)
    {
        // 检查是否有子部门
        var hasChildren = await _db.Queryable<Department>().AnyAsync(x => x.ParentId == departmentId);
        if (hasChildren)
            throw new Exception("该部门下存在子部门，无法删除");

        // 检查是否有用户
        var hasUsers = await _db.Queryable<User>().AnyAsync(x => x.DepartmentId == departmentId);
        if (hasUsers)
            throw new Exception("该部门下存在用户，无法删除");

        var department = await _db.Queryable<Department>().FirstAsync(x => x.Id == departmentId);
        if (department == null)
            return false;

        // 软删除
        department.IsDelete = true;
        department.UpdatedAt = DateTime.Now;
        await _db.Updateable(department).ExecuteCommandAsync();
        return true;
    }

    /// <summary>
    /// 根据ID获取部门
    /// </summary>
    public async Task<DepartmentDto?> GetDepartmentByIdAsync(Guid departmentId)
    {
        var department = await _db.Queryable<Department>()
            .Where(x => x.Id == departmentId && !x.IsDelete)
            .FirstAsync();

        if (department == null)
            return null;

        return await MapToDepartmentDtoAsync(department);
    }

    /// <summary>
    /// 根据部门编码获取部门
    /// </summary>
    public async Task<DepartmentDto?> GetDepartmentByCodeAsync(string departmentCode)
    {
        var department = await _db.Queryable<Department>()
            .Where(x => x.DepartmentCode == departmentCode && !x.IsDelete)
            .FirstAsync();

        if (department == null)
            return null;

        return await MapToDepartmentDtoAsync(department);
    }

    /// <summary>
    /// 查询部门列表
    /// </summary>
    public async Task<PagedResponseDto<DepartmentDto>> GetDepartmentsAsync(DepartmentQueryDto query)
    {
        var departmentQuery = _db.Queryable<Department>()
            .Where(x => !x.IsDelete);

        // 应用过滤条件
        if (!string.IsNullOrEmpty(query.DepartmentCode))
        {
            departmentQuery = departmentQuery.Where(x => x.DepartmentCode.Contains(query.DepartmentCode));
        }

        if (!string.IsNullOrEmpty(query.DepartmentName))
        {
            departmentQuery = departmentQuery.Where(x => x.DepartmentName.Contains(query.DepartmentName));
        }

        if (query.ParentId.HasValue)
        {
            departmentQuery = departmentQuery.Where(x => x.ParentId == query.ParentId.Value);
        }

        if (query.IsEnabled.HasValue)
        {
            departmentQuery = departmentQuery.Where(x => x.IsEnabled == query.IsEnabled.Value);
        }

        // 执行分页查询
        var totalCount = await departmentQuery.CountAsync();
        var departments = await departmentQuery
            .OrderBy(x => x.SortOrder)
            .Skip((query.PageIndex - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync();

        // 转换为DTO
        var departmentDtos = new List<DepartmentDto>();
        foreach (var department in departments)
        {
            var dto = await MapToDepartmentDtoAsync(department);
            departmentDtos.Add(dto);
        }

        return new PagedResponseDto<DepartmentDto>
        {
            TotalCount = totalCount,
            Items = departmentDtos,
            PageIndex = query.PageIndex,
            PageSize = query.PageSize
        };
    }

    /// <summary>
    /// 获取所有部门
    /// </summary>
    public async Task<List<DepartmentDto>> GetAllDepartmentsAsync()
    {
        var departments = await _db.Queryable<Department>()
            .Where(x => !x.IsDelete)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

        var departmentDtos = new List<DepartmentDto>();
        foreach (var department in departments)
        {
            var dto = await MapToDepartmentDtoAsync(department);
            departmentDtos.Add(dto);
        }

        return departmentDtos;
    }

    /// <summary>
    /// 获取部门树形结构
    /// </summary>
    public async Task<List<DepartmentDto>> GetDepartmentTreeAsync()
    {
        // 查询所有部门
        var allDepartments = await _db.Queryable<Department>()
            .Where(x => !x.IsDelete)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

        // 转换为DTO
        var departmentDtos = new List<DepartmentDto>();
        foreach (var department in allDepartments)
        {
            var dto = await MapToDepartmentDtoAsync(department);
            departmentDtos.Add(dto);
        }

        // 构建树形结构
        var rootDepartments = departmentDtos.Where(d => d.ParentId == null).ToList();
        foreach (var root in rootDepartments)
        {
            BuildDepartmentTree(root, departmentDtos);
        }

        return rootDepartments;
    }

    /// <summary>
    /// 根据父部门ID获取子部门列表
    /// </summary>
    public async Task<List<DepartmentDto>> GetChildDepartmentsAsync(Guid? parentId)
    {
        var departments = await _db.Queryable<Department>()
            .Where(x => x.ParentId == parentId && !x.IsDelete)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

        var departmentDtos = new List<DepartmentDto>();
        foreach (var department in departments)
        {
            var dto = await MapToDepartmentDtoAsync(department);
            departmentDtos.Add(dto);
        }

        return departmentDtos;
    }

    /// <summary>
    /// 获取部门用户列表
    /// </summary>
    public async Task<List<UserDto>> GetDepartmentUsersAsync(Guid departmentId)
    {
        var users = await _db.Queryable<User>()
            .Where(x => x.DepartmentId == departmentId && !x.IsDelete)
            .ToListAsync();

        var userDtos = new List<UserDto>();
        foreach (var user in users)
        {
            userDtos.Add(new UserDto
            {
                Id = user.Id,
                UserName = user.UserName ?? string.Empty,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber ?? string.Empty,
                RealName = user.RealName ?? string.Empty,
                DepartmentId = user.DepartmentId,
                IsEnabled = user.IsActive,
                CreatedAt = user.CreatedAt ?? DateTime.MinValue
            });
        }

        return userDtos;
    }

    /// <summary>
    /// 移动部门
    /// </summary>
    public async Task<bool> MoveDepartmentAsync(Guid departmentId, Guid? newParentId)
    {
        // 检查是否存在循环引用
        if (newParentId.HasValue)
        {
            var hasCyclicReference = await CheckCyclicReferenceAsync(newParentId.Value, departmentId);
            if (hasCyclicReference)
                throw new Exception("不能将部门移动到其自身或子部门下");
        }

        var department = await _db.Queryable<Department>().FirstAsync(x => x.Id == departmentId);
        if (department == null)
            return false;

        // 更新部门层级和路径
        await UpdateDepartmentHierarchyAsync(department, newParentId);
        
        // 更新部门的父部门ID
        department.ParentId = newParentId;
        department.UpdatedAt = DateTime.Now;
        await _db.Updateable(department).ExecuteCommandAsync();
        
        return true;
    }

    /// <summary>
    /// 启用/禁用部门
    /// </summary>
    public async Task<bool> SetDepartmentStatusAsync(Guid departmentId, bool isEnabled)
    {
        var department = await _db.Queryable<Department>().FirstAsync(x => x.Id == departmentId);
        if (department == null)
            return false;

        department.IsEnabled = isEnabled;
        department.UpdatedAt = DateTime.Now;
        await _db.Updateable(department).ExecuteCommandAsync();
        
        return true;
    }

    /// <summary>
    /// 获取部门路径
    /// </summary>
    public async Task<List<DepartmentDto>> GetDepartmentPathAsync(Guid departmentId)
    {
        var department = await _db.Queryable<Department>().FirstAsync(x => x.Id == departmentId);
        if (department == null)
            return new List<DepartmentDto>();

        var pathList = new List<DepartmentDto>();
        
        // 先添加当前部门
        pathList.Add(await MapToDepartmentDtoAsync(department));
        
        // 递归获取上级部门
        var currentId = department.ParentId;
        while (currentId.HasValue)
        {
            var parent = await _db.Queryable<Department>().FirstAsync(x => x.Id == currentId.Value);
            if (parent == null)
                break;
                
            pathList.Insert(0, await MapToDepartmentDtoAsync(parent));
            currentId = parent.ParentId;
        }
        
        return pathList;
    }

    /// <summary>
    /// 获取用户所在部门
    /// </summary>
    public async Task<DepartmentDto?> GetUserDepartmentAsync(Guid userId)
    {
        var user = await _db.Queryable<User>().FirstAsync(x => x.Id == userId);
        if (user == null || user.DepartmentId == null)
            return null;

        return await GetDepartmentByIdAsync(user.DepartmentId.Value);
    }

    #region 私有辅助方法

    /// <summary>
    /// 将部门实体映射为DTO
    /// </summary>
    private async Task<DepartmentDto> MapToDepartmentDtoAsync(Department department)
    {
        var dto = new DepartmentDto
        {
            Id = department.Id,
            DepartmentCode = department.DepartmentCode,
            DepartmentName = department.DepartmentName,
            ParentId = department.ParentId,
            SortOrder = department.SortOrder,
            IsEnabled = department.IsEnabled,
            CreatedAt = department.CreatedAt ?? DateTime.MinValue,
            UpdatedAt = department.UpdatedAt ?? DateTime.MinValue
        };

        // 获取父部门名称
        if (department.ParentId.HasValue)
        {
            var parent = await _db.Queryable<Department>().FirstAsync(x => x.Id == department.ParentId.Value);
            if (parent != null)
            {
                dto.ParentName = parent.DepartmentName;
            }
        }

        // 获取用户数量
        dto.UserCount = await _db.Queryable<User>()
            .Where(x => x.DepartmentId == department.Id && !x.IsDelete)
            .CountAsync();

        return dto;
    }

    /// <summary>
    /// 构建部门树形结构
    /// </summary>
    private void BuildDepartmentTree(DepartmentDto parent, List<DepartmentDto> allDepartments)
    {
        parent.Children = allDepartments
            .Where(d => d.ParentId == parent.Id)
            .OrderBy(d => d.SortOrder)
            .ToList();

        foreach (var child in parent.Children)
        {
            BuildDepartmentTree(child, allDepartments);
        }
    }

    /// <summary>
    /// 更新部门层级和路径
    /// </summary>
    private async Task UpdateDepartmentHierarchyAsync(Department department, Guid? newParentId)
    {
        // 计算新的层级和路径
        int newLevel = 1;
        string? newPath = null;
        
        if (newParentId.HasValue)
        {
            var parent = await _db.Queryable<Department>().FirstAsync(x => x.Id == newParentId.Value);
            if (parent != null)
            {
                newLevel = parent.Level + 1;
                newPath = string.IsNullOrEmpty(parent.Path) 
                    ? parent.Id.ToString() 
                    : $"{parent.Path},{parent.Id}";
            }
        }

        // 更新当前部门的层级和路径
        department.Level = newLevel;
        department.Path = newPath;
        
        // 递归更新所有子部门的层级和路径
        await UpdateChildDepartmentsHierarchyAsync(department.Id, newLevel, newPath);
    }

    /// <summary>
    /// 递归更新子部门的层级和路径
    /// </summary>
    private async Task UpdateChildDepartmentsHierarchyAsync(Guid parentId, int parentLevel, string? parentPath)
    {
        var children = await _db.Queryable<Department>().Where(x => x.ParentId == parentId).ToListAsync();
        
        foreach (var child in children)
        {
            child.Level = parentLevel + 1;
            child.Path = string.IsNullOrEmpty(parentPath) 
                ? parentId.ToString() 
                : $"{parentPath},{parentId}";
            child.UpdatedAt = DateTime.Now;
            
            await _db.Updateable(child).ExecuteCommandAsync();
            
            // 递归更新子部门的子部门
            await UpdateChildDepartmentsHierarchyAsync(child.Id, child.Level, child.Path);
        }
    }

    /// <summary>
    /// 检查是否存在循环引用
    /// </summary>
    private async Task<bool> CheckCyclicReferenceAsync(Guid targetId, Guid sourceId)
    {
        // 如果目标ID等于源ID，则存在循环引用
        if (targetId == sourceId)
            return true;

        // 递归检查目标部门的上级部门
        var department = await _db.Queryable<Department>().FirstAsync(x => x.Id == targetId);
        if (department != null && department.ParentId.HasValue)
        {
            return await CheckCyclicReferenceAsync(department.ParentId.Value, sourceId);
        }

        return false;
    }

    #endregion
}