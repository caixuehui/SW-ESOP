# ESOP接口权限控制与数据缓存策略

## 1. 接口权限控制架构

### 1.1 整体架构设计

```mermaid
graph TB
    A[请求到达] --> B[认证中间件]
    B --> C[权限校验中间件]
    C --> D[数据权限过滤]
    D --> E[业务逻辑处理]
    E --> F[响应数据]
    
    B --> G[JWT Token验证]
    C --> H[权限规则匹配]
    D --> I[数据范围过滤]
    
    H --> J[权限缓存]
    I --> K[数据缓存]
```

### 1.2 权限控制层次

| 层次 | 控制内容 | 实现方式 |
|------|----------|----------|
| **认证层** | 用户身份验证 | JWT Token验证 |
| **接口层** | 接口访问权限 | 权限码匹配 |
| **数据层** | 数据访问范围 | 数据权限过滤 |
| **操作层** | 具体操作权限 | 操作权限校验 |

## 2. 权限中间件设计

### 2.1 认证中间件

#### 2.1.1 JWT认证中间件
```csharp
// Middleware/JwtAuthenticationMiddleware.cs
public class JwtAuthenticationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly JwtSettings _jwtSettings;
    private readonly IRedisCache _redisCache;

    public JwtAuthenticationMiddleware(
        RequestDelegate next,
        IOptions<JwtSettings> jwtSettings,
        IRedisCache redisCache)
    {
        _next = next;
        _jwtSettings = jwtSettings.Value;
        _redisCache = redisCache;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // 跳过认证的路径
        if (ShouldSkipAuthentication(context))
        {
            await _next(context);
            return;
        }

        var token = ExtractTokenFromHeader(context);
        
        if (string.IsNullOrEmpty(token))
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsJsonAsync(new { message = "未提供认证令牌" });
            return;
        }

        try
        {
            // 验证Token
            var principal = ValidateToken(token);
            
            // 检查Token是否在黑名单中
            if (await IsTokenBlacklisted(token))
            {
                context.Response.StatusCode = 401;
                await context.Response.WriteAsJsonAsync(new { message = "令牌已失效" });
                return;
            }

            // 设置用户上下文
            context.User = principal;
            
            // 续期Token（如果需要）
            await TryRefreshToken(context, token);
            
            await _next(context);
        }
        catch (SecurityTokenException)
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsJsonAsync(new { message = "令牌无效" });
        }
    }

    private bool ShouldSkipAuthentication(HttpContext context)
    {
        var path = context.Request.Path.Value ?? "";
        var skipPaths = new[] { "/api/auth/login", "/api/auth/refresh", "/health", "/swagger" };
        
        return skipPaths.Any(p => path.StartsWith(p));
    }

    private string? ExtractTokenFromHeader(HttpContext context)
    {
        var authHeader = context.Request.Headers["Authorization"].FirstOrDefault();
        return authHeader?.Replace("Bearer ", "", StringComparison.OrdinalIgnoreCase);
    }

    private ClaimsPrincipal ValidateToken(string token)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(_jwtSettings.SecretKey);
        
        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateIssuer = true,
            ValidIssuer = _jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = _jwtSettings.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };

        return tokenHandler.ValidateToken(token, validationParameters, out _);
    }

    private async Task<bool> IsTokenBlacklisted(string token)
    {
        var blacklistKey = $"token:blacklist:{token}";
        return await _redisCache.ExistsAsync(blacklistKey);
    }

    private async Task TryRefreshToken(HttpContext context, string token)
    {
        var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId)) return;

        var tokenKey = $"user:token:{userId}";
        var cachedToken = await _redisCache.GetAsync<string>(tokenKey);
        
        if (cachedToken == token)
        {
            // Token即将过期，自动续期
            var jwtToken = new JwtSecurityTokenHandler().ReadJwtToken(token);
            var timeToExpire = jwtToken.ValidTo - DateTime.UtcNow;
            
            if (timeToExpire.TotalMinutes < 10) // 10分钟内过期
            {
                await RefreshUserToken(context, userId);
            }
        }
    }

    private async Task RefreshUserToken(HttpContext context, string userId)
    {
        // 生成新Token
        var newToken = GenerateNewToken(userId);
        
        // 缓存新Token
        var tokenKey = $"user:token:{userId}";
        await _redisCache.SetAsync(tokenKey, newToken, TimeSpan.FromMinutes(_jwtSettings.ExpireMinutes));
        
        // 设置响应头
        context.Response.Headers["X-New-Token"] = newToken;
    }
}
```

### 2.2 权限校验中间件

#### 2.2.1 权限校验中间件
```csharp
// Middleware/PermissionMiddleware.cs
public class PermissionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IPermissionService _permissionService;

    public PermissionMiddleware(
        RequestDelegate next,
        IPermissionService permissionService)
    {
        _next = next;
        _permissionService = permissionService;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // 跳过权限检查的路径
        if (ShouldSkipPermissionCheck(context))
        {
            await _next(context);
            return;
        }

        var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsJsonAsync(new { message = "用户身份无效" });
            return;
        }

        // 获取请求的权限码
        var permissionCode = GetRequiredPermission(context);
        
        if (string.IsNullOrEmpty(permissionCode))
        {
            // 没有指定权限要求，直接通过
            await _next(context);
            return;
        }

        // 检查用户权限
        var hasPermission = await _permissionService.CheckUserPermissionAsync(userId, permissionCode);
        
        if (!hasPermission)
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsJsonAsync(new { message = "没有访问权限" });
            return;
        }

        await _next(context);
    }

    private bool ShouldSkipPermissionCheck(HttpContext context)
    {
        var path = context.Request.Path.Value ?? "";
        var skipPaths = new[] { "/api/auth", "/health", "/swagger" };
        
        return skipPaths.Any(p => path.StartsWith(p));
    }

    private string? GetRequiredPermission(HttpContext context)
    {
        var endpoint = context.GetEndpoint();
        
        // 从特性获取权限要求
        var permissionAttribute = endpoint?.Metadata.GetMetadata<RequirePermissionAttribute>();
        if (permissionAttribute != null)
        {
            return permissionAttribute.PermissionCode;
        }

        // 从路由模板推断权限
        return InferPermissionFromRoute(context);
    }

    private string? InferPermissionFromRoute(HttpContext context)
    {
        var route = context.Request.RouteValues;
        var controller = route["controller"]?.ToString();
        var action = route["action"]?.ToString();
        var httpMethod = context.Request.Method;

        if (string.IsNullOrEmpty(controller) || string.IsNullOrEmpty(action))
            return null;

        // 映射HTTP方法到操作类型
        var operation = httpMethod.ToUpper() switch
        {
            "GET" => "read",
            "POST" => "create",
            "PUT" => "update",
            "DELETE" => "delete",
            _ => "read"
        };

        return $"{controller.ToLower()}:{action.ToLower()}:{operation}";
    }
}
```

## 3. 权限特性设计

### 3.1 权限特性
```csharp
// Attributes/RequirePermissionAttribute.cs
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public class RequirePermissionAttribute : Attribute, IAuthorizationFilter
{
    public string PermissionCode { get; }

    public RequirePermissionAttribute(string permissionCode)
    {
        PermissionCode = permissionCode;
    }

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        // 权限检查已在中间件中处理
        // 这里主要用于标记权限要求
    }
}

// Attributes/DataPermissionAttribute.cs
[AttributeUsage(AttributeTargets.Method)]
public class DataPermissionAttribute : Attribute
{
    public DataScope DataScope { get; }
    public string? EntityType { get; }

    public DataPermissionAttribute(DataScope dataScope, string? entityType = null)
    {
        DataScope = dataScope;
        EntityType = entityType;
    }
}
```

### 3.2 控制器权限使用示例
```csharp
// Controllers/UserController.cs
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UserController : ControllerBase
{
    private readonly IUserService _userService;

    public UserController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    [RequirePermission("user:list:read")]
    [DataPermission(DataScope.Department, "User")]
    public async Task<ActionResult<PagedResult<UserDto>>> GetUsers([FromQuery] UserQuery query)
    {
        var result = await _userService.GetUsersAsync(query);
        return Ok(result);
    }

    [HttpGet("{id}")]
    [RequirePermission("user:detail:read")]
    public async Task<ActionResult<UserDto>> GetUser(string id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
            return NotFound();

        return Ok(user);
    }

    [HttpPost]
    [RequirePermission("user:create")]
    public async Task<ActionResult<UserDto>> CreateUser([FromBody] CreateUserRequest request)
    {
        var user = await _userService.CreateUserAsync(request);
        return CreatedAtAction(nameof(GetUser), new { id = user.Id }, user);
    }

    [HttpPut("{id}")]
    [RequirePermission("user:update")]
    public async Task<ActionResult<UserDto>> UpdateUser(string id, [FromBody] UpdateUserRequest request)
    {
        var user = await _userService.UpdateUserAsync(id, request);
        return Ok(user);
    }

    [HttpDelete("{id}")]
    [RequirePermission("user:delete")]
    public async Task<IActionResult> DeleteUser(string id)
    {
        await _userService.DeleteUserAsync(id);
        return NoContent();
    }
}
```

## 4. 数据权限过滤

### 4.1 数据权限服务
```csharp
// Services/DataPermissionService.cs
public class DataPermissionService : IDataPermissionService
{
    private readonly IPermissionService _permissionService;
    private readonly IUserContext _userContext;

    public DataPermissionService(
        IPermissionService permissionService,
        IUserContext userContext)
    {
        _permissionService = permissionService;
        _userContext = userContext;
    }

    public async Task<Expression<Func<T, bool>>> GetDataFilterAsync<T>(DataScope dataScope, string? entityType = null)
    {
        var userId = _userContext.UserId;
        if (string.IsNullOrEmpty(userId))
            return _ => false;

        // 获取用户的数据权限范围
        var userDataScope = await _permissionService.GetUserDataScopeAsync(userId, entityType ?? typeof(T).Name);
        
        // 取更严格的权限范围
        var effectiveScope = GetEffectiveDataScope(dataScope, userDataScope);

        return effectiveScope switch
        {
            DataScope.ALL => _ => true,
            DataScope.DEPARTMENT => CreateDepartmentFilter<T>(userId),
            DataScope.SELF => CreateSelfFilter<T>(userId),
            _ => _ => false
        };
    }

    private DataScope GetEffectiveDataScope(DataScope required, DataScope user)
    {
        // 权限范围优先级：ALL > DEPARTMENT > SELF
        return (DataScope)Math.Min((int)required, (int)user);
    }

    private Expression<Func<T, bool>> CreateDepartmentFilter<T>(string userId)
    {
        // 获取用户所在部门
        var userDepartment = await GetUserDepartmentAsync(userId);
        
        // 根据实体类型创建部门过滤条件
        if (typeof(T) == typeof(User))
        {
            return (User u) => u.DepartmentId == userDepartment.Id;
        }
        else if (typeof(T) == typeof(WorkOrder))
        {
            return (WorkOrder wo) => wo.DepartmentId == userDepartment.Id;
        }
        // 其他实体类型的过滤条件...
        
        return _ => true;
    }

    private Expression<Func<T, bool>> CreateSelfFilter<T>(string userId)
    {
        if (typeof(T) == typeof(User))
        {
            return (User u) => u.Id == userId;
        }
        else if (typeof(T) == typeof(WorkOrder))
        {
            return (WorkOrder wo) => wo.CreatedBy == userId;
        }
        // 其他实体类型的过滤条件...
        
        return _ => true;
    }

    private async Task<Department> GetUserDepartmentAsync(string userId)
    {
        // 从缓存或数据库获取用户部门信息
        var department = await _permissionService.GetUserDepartmentAsync(userId);
        return department ?? throw new InvalidOperationException("用户部门信息不存在");
    }
}
```

### 4.2 数据权限应用
```csharp
// Services/UserService.cs
public class UserService : IUserService
{
    private readonly ISqlSugarClient _db;
    private readonly IDataPermissionService _dataPermissionService;

    public UserService(
        ISqlSugarClient db,
        IDataPermissionService dataPermissionService)
    {
        _db = db;
        _dataPermissionService = dataPermissionService;
    }

    public async Task<PagedResult<UserDto>> GetUsersAsync(UserQuery query)
    {
        // 获取数据权限过滤条件
        var dataFilter = await _dataPermissionService.GetDataFilterAsync<User>(DataScope.Department, "User");
        
        var total = await _db.Queryable<User>()
            .Where(dataFilter)
            .WhereIF(!string.IsNullOrEmpty(query.Keyword), 
                u => u.UserName.Contains(query.Keyword) || u.RealName.Contains(query.Keyword))
            .WhereIF(query.DepartmentId.HasValue, u => u.DepartmentId == query.DepartmentId)
            .WhereIF(query.Enabled.HasValue, u => u.Enabled == query.Enabled)
            .OrderBy(u => u.CreatedTime, OrderByType.Desc)
            .ToPageListAsync(query.PageIndex, query.PageSize);

        var userDtos = users.Select(u => new UserDto
        {
            Id = u.Id,
            UserName = u.UserName,
            RealName = u.RealName,
            Email = u.Email,
            Phone = u.Phone,
            DepartmentName = u.Department?.Name,
            RoleNames = u.UserRoles.Select(ur => ur.Role.Name).ToList(),
            Enabled = u.Enabled,
            CreatedTime = u.CreatedTime
        }).ToList();

        return new PagedResult<UserDto>(userDtos, total, query.PageIndex, query.PageSize);
    }
}
```

## 5. 数据缓存策略

### 5.1 缓存架构设计

```mermaid
graph TB
    A[业务层] --> B[缓存服务]
    B --> C[Redis缓存]
    B --> D[内存缓存]
    
    C --> E[分布式缓存]
    D --> F[本地缓存]
    
    E --> G[高可用集群]
    F --> H[快速访问]
```

### 5.2 缓存策略类型

| 缓存类型 | 适用场景 | 优点 | 缺点 |
|----------|----------|------|------|
| **读缓存** | 频繁读取的数据 | 提升读取性能 | 数据可能不一致 |
| **写缓存** | 频繁写入的数据 | 提升写入性能 | 数据丢失风险 |
| **分布式缓存** | 多实例部署 | 数据共享 | 网络开销 |
| **本地缓存** | 单实例部署 | 访问速度快 | 数据不一致 |

### 5.3 缓存服务实现

```csharp
// Services/CacheService.cs
public class CacheService : ICacheService
{
    private readonly IRedisCache _redisCache;
    private readonly IMemoryCache _memoryCache;
    private readonly ILogger<CacheService> _logger;

    public CacheService(
        IRedisCache redisCache,
        IMemoryCache memoryCache,
        ILogger<CacheService> logger)
    {
        _redisCache = redisCache;
        _memoryCache = memoryCache;
        _logger = logger;
    }

    // 用户权限缓存
    public async Task<List<string>> GetUserPermissionsAsync(string userId)
    {
        var cacheKey = $"user:permissions:{userId}";
        
        // 先尝试从内存缓存获取
        if (_memoryCache.TryGetValue(cacheKey, out List<string> permissions))
        {
            return permissions;
        }

        // 从Redis缓存获取
        permissions = await _redisCache.GetAsync<List<string>>(cacheKey);
        
        if (permissions != null)
        {
            // 设置内存缓存
            _memoryCache.Set(cacheKey, permissions, TimeSpan.FromMinutes(5));
            return permissions;
        }

        // 从数据库获取
        permissions = await LoadUserPermissionsFromDbAsync(userId);
        
        // 设置缓存
        await SetUserPermissionsAsync(userId, permissions);
        
        return permissions;
    }

    public async Task SetUserPermissionsAsync(string userId, List<string> permissions)
    {
        var cacheKey = $"user:permissions:{userId}";
        
        // 设置Redis缓存（30分钟过期）
        await _redisCache.SetAsync(cacheKey, permissions, TimeSpan.FromMinutes(30));
        
        // 设置内存缓存（5分钟过期）
        _memoryCache.Set(cacheKey, permissions, TimeSpan.FromMinutes(5));
    }

    public async Task RemoveUserPermissionsAsync(string userId)
    {
        var cacheKey = $"user:permissions:{userId}";
        
        // 清除内存缓存
        _memoryCache.Remove(cacheKey);
        
        // 清除Redis缓存
        await _redisCache.RemoveAsync(cacheKey);
    }

    // 菜单数据缓存
    public async Task<List<MenuDto>> GetUserMenusAsync(string userId)
    {
        var cacheKey = $"user:menus:{userId}";
        
        if (_memoryCache.TryGetValue(cacheKey, out List<MenuDto> menus))
        {
            return menus;
        }

        menus = await _redisCache.GetAsync<List<MenuDto>>(cacheKey);
        
        if (menus != null)
        {
            _memoryCache.Set(cacheKey, menus, TimeSpan.FromMinutes(10));
            return menus;
        }

        menus = await LoadUserMenusFromDbAsync(userId);
        await SetUserMenusAsync(userId, menus);
        
        return menus;
    }

    public async Task SetUserMenusAsync(string userId, List<MenuDto> menus)
    {
        var cacheKey = $"user:menus:{userId}";
        
        await _redisCache.SetAsync(cacheKey, menus, TimeSpan.FromMinutes(60));
        _memoryCache.Set(cacheKey, menus, TimeSpan.FromMinutes(10));
    }

    // 通用缓存方法
    public async Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null)
    {
        // 先尝试内存缓存
        if (_memoryCache.TryGetValue(key, out T cachedValue))
        {
            return cachedValue;
        }

        // 再尝试Redis缓存
        cachedValue = await _redisCache.GetAsync<T>(key);
        if (cachedValue != null)
        {
            _memoryCache.Set(key, cachedValue, TimeSpan.FromMinutes(5));
            return cachedValue;
        }

        // 从工厂方法获取数据
        cachedValue = await factory();
        
        if (cachedValue != null)
        {
            var expire = expiration ?? TimeSpan.FromMinutes(30);
            await _redisCache.SetAsync(key, cachedValue, expire);
            _memoryCache.Set(key, cachedValue, TimeSpan.FromMinutes(5));
        }

        return cachedValue;
    }

    public async Task RemoveAsync(string key)
    {
        _memoryCache.Remove(key);
        await _redisCache.RemoveAsync(key);
    }

    public async Task RemoveByPatternAsync(string pattern)
    {
        await _redisCache.RemoveByPatternAsync(pattern);
        
        // 清除匹配的内存缓存（有限制）
        ClearMemoryCacheByPattern(pattern);
    }

    private void ClearMemoryCacheByPattern(string pattern)
    {
        // 内存缓存不支持模式删除，需要手动管理
        // 在实际项目中，可以维护一个缓存键列表
    }

    private async Task<List<string>> LoadUserPermissionsFromDbAsync(string userId)
    {
        // 从数据库加载用户权限
        var permissions = await _db.Queryable<UserRole>()
            .LeftJoin<Role>((ur, r) => ur.RoleId == r.Id)
            .LeftJoin<RolePermission>((ur, r, rp) => r.Id == rp.RoleId)
            .LeftJoin<Permission>((ur, r, rp, p) => rp.PermissionId == p.Id)
            .Where(ur => ur.UserId == userId)
            .Where(p => p.Enabled)
            .Select((ur, r, rp, p) => p.Code)
            .Distinct()
            .ToListAsync();

        return permissions;
    }

    private async Task<List<MenuDto>> LoadUserMenusFromDbAsync(string userId)
    {
        // 从数据库加载用户菜单
        var menus = await _db.Queryable<Menu>()
            .LeftJoin<RoleMenu>((m, rm) => m.Id == rm.MenuId)
            .LeftJoin<UserRole>((m, rm, ur) => rm.RoleId == ur.RoleId)
            .Where(m => m.Enabled)
            .Where(ur => ur.UserId == userId)
            .OrderBy(m => m.SortOrder)
            .Select(m => new MenuDto
            {
                Id = m.Id,
                Name = m.Name,
                Code = m.Code,
                Path = m.Path,
                Component = m.Component,
                Icon = m.Icon,
                ParentId = m.ParentId,
                SortOrder = m.SortOrder,
                IsExternal = m.IsExternal
            })
            .ToListAsync();

        return BuildMenuTree(menus);
    }

    private List<MenuDto> BuildMenuTree(List<MenuDto> menus)
    {
        var menuDict = menus.ToDictionary(m => m.Id);
        var rootMenus = new List<MenuDto>();

        foreach (var menu in menus)
        {
            if (menu.ParentId == null || !menuDict.ContainsKey(menu.ParentId.Value))
            {
                rootMenus.Add(menu);
            }
            else
            {
                var parent = menuDict[menu.ParentId.Value];
                parent.Children ??= new List<MenuDto>();
                parent.Children.Add(menu);
            }
        }

        return rootMenus.OrderBy(m => m.SortOrder).ToList();
    }
}
```

## 6. 缓存失效策略

### 6.1 缓存失效场景

| 场景 | 失效策略 | 实现方式 |
|------|----------|----------|
| **用户权限变更** | 立即失效 | 清除用户权限缓存 |
| **菜单数据变更** | 立即失效 | 清除相关菜单缓存 |
| **角色权限变更** | 延迟失效 | 清除相关角色用户缓存 |
| **部门结构调整** | 批量失效 | 清除部门相关缓存 |

### 6.2 缓存失效实现

```csharp
// Services/CacheInvalidationService.cs
public class CacheInvalidationService : ICacheInvalidationService
{
    private readonly ICacheService _cacheService;
    private readonly ILogger<CacheInvalidationService> _logger;

    public CacheInvalidationService(
        ICacheService cacheService,
        ILogger<CacheInvalidationService> logger)
    {
        _cacheService = cacheService;
        _logger = logger;
    }

    // 用户权限变更
    public async Task InvalidateUserPermissionsAsync(string userId)
    {
        await _cacheService.RemoveUserPermissionsAsync(userId);
        await _cacheService.RemoveAsync($"user:menus:{userId}");
        
        _logger.LogInformation("用户 {UserId} 权限缓存已失效", userId);
    }

    // 角色权限变更
    public async Task InvalidateRolePermissionsAsync(string roleId)
    {
        // 获取角色下的所有用户
        var userIds = await GetRoleUserIdsAsync(roleId);
        
        // 批量清除用户缓存
        foreach (var userId in userIds)
        {
            await InvalidateUserPermissionsAsync(userId);
        }
        
        _logger.LogInformation("角色 {RoleId} 权限缓存已失效，影响用户数: {UserCount}", roleId, userIds.Count);
    }

    // 菜单变更
    public async Task InvalidateMenuCacheAsync(string menuId)
    {
        // 清除所有用户的菜单缓存
        await _cacheService.RemoveByPatternAsync("user:menus:*");
        
        _logger.LogInformation("菜单 {MenuId} 缓存已失效", menuId);
    }

    // 部门变更
    public async Task InvalidateDepartmentCacheAsync(string departmentId)
    {
        // 清除部门相关的用户缓存
        var userIds = await GetDepartmentUserIdsAsync(departmentId);
        
        foreach (var userId in userIds)
        {
            await InvalidateUserPermissionsAsync(userId);
        }
        
        _logger.LogInformation("部门 {DepartmentId} 缓存已失效，影响用户数: {UserCount}", departmentId, userIds.Count);
    }

    private async Task<List<string>> GetRoleUserIdsAsync(string roleId)
    {
        return await _db.Queryable<UserRole>()
            .Where(ur => ur.RoleId == roleId)
            .Select(ur => ur.UserId)
            .ToListAsync();
    }

    private async Task<List<string>> GetDepartmentUserIdsAsync(string departmentId)
    {
        return await _db.Queryable<User>()
            .Where(u => u.DepartmentId == departmentId)
            .Select(u => u.Id)
            .ToListAsync();
    }
}
```

## 7. 性能优化策略

### 7.1 缓存预热

```csharp
// Services/CacheWarmupService.cs
public class CacheWarmupService : IHostedService
{
    private readonly ICacheService _cacheService;
    private readonly IUserService _userService;
    private readonly ILogger<CacheWarmupService> _logger;

    public CacheWarmupService(
        ICacheService cacheService,
        IUserService userService,
        ILogger<CacheWarmupService> logger)
    {
        _cacheService = cacheService;
        _userService = userService;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("开始缓存预热...");
        
        try
        {
            // 预热活跃用户权限缓存
            await WarmupActiveUsersCacheAsync();
            
            // 预热系统菜单缓存
            await WarmupSystemMenusCacheAsync();
            
            _logger.LogInformation("缓存预热完成");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "缓存预热失败");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    private async Task WarmupActiveUsersCacheAsync()
    {
        // 获取最近活跃的用户
        var activeUsers = await _userService.GetActiveUsersAsync(TimeSpan.FromDays(7));
        
        foreach (var user in activeUsers)
        {
            // 预加载用户权限和菜单
            await _cacheService.GetUserPermissionsAsync(user.Id);
            await _cacheService.GetUserMenusAsync(user.Id);
        }
        
        _logger.LogInformation("已预热 {Count} 个活跃用户缓存", activeUsers.Count);
    }

    private async Task WarmupSystemMenusCacheAsync()
    {
        // 预加载系统菜单
        var systemMenus = await _db.Queryable<Menu>()
            .Where(m => m.Enabled)
            .OrderBy(m => m.SortOrder)
            .ToListAsync();
        
        // 可以缓存到系统级别的菜单数据
        await _cacheService.SetAsync("system:menus", systemMenus, TimeSpan.FromHours(24));
        
        _logger.LogInformation("已预热系统菜单缓存，菜单数: {Count}", systemMenus.Count);
    }
}
```

### 7.2 监控和统计

```csharp
// Services/CacheMetricsService.cs
public class CacheMetricsService
{
    private readonly ICacheService _cacheService;
    private readonly Counter _cacheHits;
    private readonly Counter _cacheMisses;
    private readonly Gauge _cacheSize;

    public CacheMetricsService(ICacheService cacheService)
    {
        _cacheService = cacheService;
        
        _cacheHits = Metrics.CreateCounter("cache_hits_total", "Total cache hits", "type");
        _cacheMisses = Metrics.CreateCounter("cache_misses_total", "Total cache misses", "type");
        _cacheSize = Metrics.CreateGauge("cache_size_bytes", "Cache size in bytes", "type");
    }

    public void RecordHit(string cacheType)
    {
        _cacheHits.WithLabels(cacheType).Inc();
    }

    public void RecordMiss(string cacheType)
    {
        _cacheMisses.WithLabels(cacheType).Inc();
    }

    public void UpdateSize(string cacheType, long size)
    {
        _cacheSize.WithLabels(cacheType).Set(size);
    }
}
```

## 8. 安全考虑

### 8.1 缓存安全

- **敏感数据加密**: 缓存中的敏感数据应进行加密
- **缓存键安全**: 避免使用可预测的缓存键
- **缓存污染防护**: 防止恶意数据污染缓存
- **缓存穿透防护**: 对不存在的数据设置空值缓存

### 8.2 缓存穿透防护实现

```csharp
// Services/CacheProtectionService.cs
public class CacheProtectionService
{
    private readonly ICacheService _cacheService;
    private readonly TimeSpan _emptyCacheDuration = TimeSpan.FromMinutes(5);

    public CacheProtectionService(ICacheService cacheService)
    {
        _cacheService = cacheService;
    }

    // 防止缓存穿透
    public async Task<T> GetWithProtectionAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null)
        where T : class
    {
        var result = await _cacheService.GetAsync<T>(key);
        
        if (result != null)
        {
            // 如果是空值标记，返回null
            if (IsEmptyMarker(result))
            {
                return null;
            }
            return result;
        }

        // 从工厂方法获取数据
        result = await factory();
        
        if (result == null)
        {
            // 设置空值标记，防止缓存穿透
            await _cacheService.SetAsync(key, CreateEmptyMarker<T>(), _emptyCacheDuration);
            return null;
        }

        // 设置正常缓存
        await _cacheService.SetAsync(key, result, expiration ?? TimeSpan.FromMinutes(30));
        return result;
    }

    private bool IsEmptyMarker<T>(T value)
    {
        // 根据具体类型判断空值标记
        return value is EmptyCacheMarker;
    }

    private T CreateEmptyMarker<T>()
    {
        return (T)(object)new EmptyCacheMarker();
    }

    private class EmptyCacheMarker { }
}
```

## 9. 总结

### 9.1 核心优势

1. **高性能**: 通过多级缓存架构，实现毫秒级响应
2. **高可用**: 分布式缓存支持多实例部署
3. **易扩展**: 模块化设计，便于功能扩展
4. **安全性**: 完善的权限控制和缓存安全机制

### 9.2 性能指标

| 指标 | 目标值 | 说明 |
|------|--------|------|
| **接口响应时间** | < 100ms | 缓存命中时的响应时间 |
| **缓存命中率** | > 95% | 用户权限和菜单缓存命中率 |
| **并发用户数** | 1000+ | 支持的用户并发访问 |
| **缓存失效时间** | < 1s | 权限变更后的缓存失效时间 |

## 10. 未考虑的问题

### 10.1 技术层面

1. **分布式锁**: 多实例部署时的数据一致性保证
2. **缓存雪崩**: 大量缓存同时失效的防护机制
3. **热点数据**: 热点数据的特殊处理策略
4. **缓存压缩**: 大数据量的压缩存储
5. **缓存监控**: 实时监控和告警机制

### 10.2 业务层面

1. **数据权限**: 基于组织架构的数据权限控制
2. **操作日志**: 权限变更的完整操作日志
3. **审批流程**: 权限变更的审批机制
4. **数据同步**: 多系统间的权限数据同步
5. **灰度发布**: 新功能的灰度发布机制

### 10.3 运维层面

1. **备份恢复**: 缓存数据的备份和恢复策略
2. **容量规划**: 缓存容量的动态扩展
3. **故障转移**: 缓存集群的故障转移机制
4. **性能调优**: 基于实际使用情况的性能优化

## 11. 后续优化方向

1. **智能缓存**: 基于访问模式的智能缓存策略
2. **预测预热**: 基于用户行为的缓存预测预热
3. **自适应过期**: 基于数据变化频率的自适应过期时间
4. **多级缓存**: 更细粒度的多级缓存架构
5. **监控告警**: 完善的监控和告警体系

通过以上设计和实现，ESOP系统将具备高性能、高可用、高安全性的权限控制和数据缓存能力，能够满足企业级应用的需求。Enabled)
            .CountAsync();

        var users = await _db.Queryable<User>()
            .Where(dataFilter)
            .WhereIF(!string.IsNullOrEmpty(query.Keyword), 
                u => u.UserName.Contains(query.Keyword) || u.RealName.Contains(query.Keyword))
            .WhereIF(query.DepartmentId.HasValue, u => u.DepartmentId == query.DepartmentId)
            .WhereIF(query.Enabled.HasValue, u => u.Enabled == query.