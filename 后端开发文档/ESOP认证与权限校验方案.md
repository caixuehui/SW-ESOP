# ESOP认证与权限校验方案

## 1. 认证方案选择

### 1.1 方案对比分析

| 方案 | 优点 | 缺点 | 适用场景 |
|------|------|------|----------|
| **JWT** | 无状态、扩展性好、性能高 | Token无法主动撤销、Payload大小限制 | 内部系统、微服务架构 |
| **OAuth2.0** | 标准化、第三方集成、安全性高 | 实现复杂、需要授权服务器 | 第三方应用集成、开放平台 |

### 1.2 方案选择：JWT + Redis
基于ESOP系统现状，选择**JWT + Redis**组合方案：
- **JWT**: 用于无状态认证，减少服务端存储压力
- **Redis**: 用于权限缓存和Token黑名单管理
- **优势**: 结合了JWT的性能优势和Redis的灵活性

## 2. JWT认证设计

### 2.1 JWT Token结构

#### 2.1.1 Header
```json
{
  "alg": "HS256",
  "typ": "JWT"
}
```

#### 2.1.2 Payload
```json
{
  "sub": "user123",
  "name": "张三",
  "roles": ["admin", "user"],
  "permissions": ["system:user:read", "system:user:write"],
  "department": "技术部",
  "dataScope": "department",
  "iat": 1516239022,
  "exp": 1516242622,
  "jti": "unique-token-id"
}
```

#### 2.1.3 Signature
```
HMACSHA256(
  base64UrlEncode(header) + "." +
  base64UrlEncode(payload),
  secret
)
```

### 2.2 Token配置参数

```csharp
public class JwtSettings
{
    public string Secret { get; set; } = string.Empty;
    public string Issuer { get; set; } = "ESOP-System";
    public string Audience { get; set; } = "ESOP-Users";
    public int AccessTokenExpirationMinutes { get; set; } = 120; // 2小时
    public int RefreshTokenExpirationDays { get; set; } = 7; // 7天
}
```

## 3. 认证流程设计

### 3.1 用户登录流程

```mermaid
sequenceDiagram
    participant U as 用户
    participant F as 前端
    participant A as API服务
    participant R as Redis
    participant D as 数据库

    U->>F: 输入用户名密码
    F->>A: POST /api/auth/login
    A->>D: 验证用户凭证
    D-->>A: 返回用户信息
    A->>A: 生成JWT Token
    A->>R: 缓存用户权限数据
    A-->>F: 返回Token和用户信息
    F-->>U: 登录成功
```

### 3.2 Token刷新流程

```mermaid
sequenceDiagram
    participant U as 用户
    participant F as 前端
    participant A as API服务
    participant R as Redis

    U->>F: Token即将过期
    F->>A: POST /api/auth/refresh
    A->>A: 验证Refresh Token
    A->>A: 生成新Access Token
    A-->>F: 返回新Token
    F-->>U: Token已刷新
```

## 4. 权限校验机制

### 4.1 权限校验流程

```mermaid
sequenceDiagram
    participant C as 客户端
    participant M as 中间件
    participant A as 授权服务
    participant R as Redis
    participant H as 控制器

    C->>M: 请求带Token
    M->>M: 验证JWT Token
    M->>R: 获取用户权限
    R-->>M: 返回权限列表
    M->>A: 校验接口权限
    A-->>M: 权限校验结果
    alt 有权限
        M->>H: 执行控制器方法
        H-->>C: 返回数据
    else 无权限
        M-->>C: 返回403 Forbidden
    end
```

### 4.2 权限校验实现

#### 4.2.1 自定义权限策略
```csharp
public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    private readonly IRedisCache _redisCache;

    public PermissionAuthorizationHandler(IRedisCache redisCache)
    {
        _redisCache = redisCache;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            context.Fail();
            return;
        }

        var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            context.Fail();
            return;
        }

        // 从Redis获取用户权限
        var permissions = await _redisCache.GetAsync<List<string>>($"permissions:user:{userId}");
        
        if (permissions?.Contains(requirement.Permission) == true)
        {
            context.Succeed(requirement);
        }
        else
        {
            context.Fail();
        }
    }
}
```

#### 4.2.2 权限要求定义
```csharp
public class PermissionRequirement : IAuthorizationRequirement
{
    public string Permission { get; }

    public PermissionRequirement(string permission)
    {
        Permission = permission;
    }
}
```

## 5. 中间件设计

### 5.1 JWT认证中间件配置

```csharp
// Program.cs 中的配置
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSettings.Secret))
        };

        // 自定义Token验证事件
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                // 验证Token是否在黑名单中
                var token = context.SecurityToken as JwtSecurityToken;
                var jti = token?.Claims.FirstOrDefault(x => x.Type == "jti")?.Value;
                
                if (!string.IsNullOrEmpty(jti))
                {
                    var isBlacklisted = await redisCache.ExistsAsync($"blacklist:token:{jti}");
                    if (isBlacklisted)
                    {
                        context.Fail("Token已被撤销");
                    }
                }
            },
            OnAuthenticationFailed = context =>
            {
                // 记录认证失败日志
                logger.LogWarning($"JWT认证失败: {context.Exception.Message}");
                return Task.CompletedTask;
            }
        };
    });
```

### 5.2 权限策略配置

```csharp
// 权限策略注册
builder.Services.AddAuthorization(options =>
{
    // 系统管理权限
    options.AddPolicy("SystemManagement", policy =>
        policy.RequireAuthenticatedUser()
              .AddRequirements(new PermissionRequirement("system:management")));

    // 用户管理权限
    options.AddPolicy("UserManagement", policy =>
        policy.RequireAuthenticatedUser()
              .AddRequirements(new PermissionRequirement("system:user:management")));

    // 角色管理权限
    options.AddPolicy("RoleManagement", policy =>
        policy.RequireAuthenticatedUser()
              .AddRequirements(new PermissionRequirement("system:role:management")));

    // 默认策略
    options.DefaultPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

// 注册权限处理器
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
```

## 6. 缓存策略设计

### 6.1 Redis缓存结构

#### 6.1.1 用户权限缓存
```redis
# 用户权限缓存
key: permissions:user:{userId}
value: JSON格式权限列表
过期时间: 2小时

# 用户信息缓存
key: user:info:{userId}
value: JSON格式用户信息
过期时间: 2小时

# Token黑名单
key: blacklist:token:{jti}
value: "revoked"
过期时间: Token过期时间
```

#### 6.1.2 角色权限缓存
```redis
# 角色权限缓存
key: permissions:role:{roleId}
value: JSON格式权限列表
过期时间: 24小时

# 菜单缓存
key: menus:all
value: JSON格式菜单树
过期时间: 24小时
```

### 6.2 缓存更新策略

#### 6.2.1 权限变更缓存更新
```csharp
public class PermissionCacheService
{
    private readonly IRedisCache _redisCache;
    private readonly IPermissionRepository _permissionRepository;

    public async Task UpdateUserPermissionsAsync(string userId)
    {
        // 获取用户最新权限
        var permissions = await _permissionRepository.GetUserPermissionsAsync(userId);
        
        // 更新Redis缓存
        var cacheKey = $"permissions:user:{userId}";
        await _redisCache.SetAsync(cacheKey, permissions, TimeSpan.FromHours(2));
        
        // 删除相关缓存
        await _redisCache.RemoveAsync($"user:info:{userId}");
    }

    public async Task UpdateRolePermissionsAsync(string roleId)
    {
        // 获取角色最新权限
        var permissions = await _permissionRepository.GetRolePermissionsAsync(roleId);
        
        // 更新Redis缓存
        var cacheKey = $"permissions:role:{roleId}";
        await _redisCache.SetAsync(cacheKey, permissions, TimeSpan.FromHours(24));
        
        // 获取所有拥有该角色的用户
        var userIds = await _permissionRepository.GetUsersByRoleAsync(roleId);
        
        // 批量更新用户权限缓存
        foreach (var userId in userIds)
        {
            await UpdateUserPermissionsAsync(userId);
        }
    }
}
```

## 7. 安全防护措施

### 7.1 Token安全

#### 7.1.1 Token防篡改
- 使用强密钥（至少32位）
- 定期轮换密钥
- 启用Token签名验证

#### 7.1.2 Token防重放
- 使用JTI（JWT ID）防止重放攻击
- Token黑名单机制
- 短期Token有效期

#### 7.1.3 Token撤销机制
```csharp
public class TokenService
{
    private readonly IRedisCache _redisCache;

    public async Task RevokeTokenAsync(string jti, DateTimeOffset expiration)
    {
        var timeToLive = expiration - DateTimeOffset.UtcNow;
        if (timeToLive > TimeSpan.Zero)
        {
            await _redisCache.SetAsync($"blacklist:token:{jti}", "revoked", timeToLive);
        }
    }

    public async Task<bool> IsTokenRevokedAsync(string jti)
    {
        return await _redisCache.ExistsAsync($"blacklist:token:{jti}");
    }
}
```

### 7.2 登录安全

#### 7.2.1 密码安全
- 使用BCrypt加密密码
- 密码强度验证
- 登录失败次数限制

#### 7.2.2 登录审计
```csharp
public class LoginAuditService
{
    public async Task RecordLoginAsync(string userId, string ipAddress, bool success)
    {
        var loginLog = new LoginLog
        {
            UserId = userId,
            LoginTime = DateTime.UtcNow,
            IpAddress = ipAddress,
            Success = success,
            UserAgent = httpContextAccessor.HttpContext?.Request.Headers["User-Agent"]
        };

        await _loginLogRepository.AddAsync(loginLog);

        // 记录失败登录次数
        if (!success)
        {
            var failCount = await _redisCache.IncrementAsync($"login:failures:{userId}");
            await _redisCache.ExpireAsync($"login:failures:{userId}", TimeSpan.FromMinutes(30));

            // 超过阈值锁定账户
            if (failCount >= 5)
            {
                await LockUserAccountAsync(userId);
            }
        }
        else
        {
            // 登录成功，清除失败计数
            await _redisCache.RemoveAsync($"login:failures:{userId}");
        }
    }
}
```

## 8. 集成现有系统

### 8.1 与现有API集成

#### 8.1.1 控制器权限配置
```csharp
[ApiController]
[Route("api/[controller]")]
[Authorize] // 默认需要认证
public class UserController : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = "system:user:read")] // 需要读取权限
    public async Task<IActionResult> GetUsers()
    {
        // 实现代码
    }

    [HttpPost]
    [Authorize(Policy = "system:user:write")] // 需要写入权限
    public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
    {
        // 实现代码
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "system:user:delete")] // 需要删除权限
    public async Task<IActionResult> DeleteUser(string id)
    {
        // 实现代码
    }
}
```

#### 8.1.2 数据权限集成
```csharp
public class UserService
{
    public async Task<List<UserDto>> GetUsersWithPermissionAsync(string currentUserId)
    {
        var currentUser = await GetUserAsync(currentUserId);
        var query = _dbContext.Users.AsQueryable();

        // 根据数据权限过滤
        switch (currentUser.DataScope)
        {
            case DataScope.All:
                // 无过滤，返回所有数据
                break;
            case DataScope.Department:
                query = query.Where(u => u.Department.Path.StartsWith(currentUser.Department.Path));
                break;
            case DataScope.Self:
                query = query.Where(u => u.Id == currentUserId);
                break;
        }

        return await query.ProjectTo<UserDto>().ToListAsync();
    }
}
```

### 8.2 与现有中间件集成

#### 8.2.1 中间件顺序配置
```csharp
// Program.cs 中的中间件配置顺序
app.UseRouting();

// 认证中间件
app.UseAuthentication();

// 授权中间件
app.UseAuthorization();

// 现有中间件
app.UseSerilogRequestLogging();
app.UseCorrelationId();
app.UseLogEnrichment();
app.UseRequestMonitor();

// 响应压缩和缓存
app.UseResponseCompression();
app.UseResponseCaching();
app.UseRateLimiter();

// CORS
app.UseCors();

// 监控和静态文件
app.UseHttpMetrics();
app.UseStaticFiles();

// 控制器和SignalR
app.MapControllers();
app.MapHub<NotificationHub>("/notificationHub");
```

## 9. 性能优化

### 9.1 权限查询优化

#### 9.1.1 批量权限查询
```csharp
public class PermissionService
{
    public async Task<Dictionary<string, bool>> CheckPermissionsBatchAsync(
        string userId, List<string> permissions)
    {
        // 从Redis批量获取用户权限
        var userPermissions = await _redisCache.GetAsync<HashSet<string>>($"permissions:user:{userId}");
        
        return permissions.ToDictionary(
            p => p,
            p => userPermissions?.Contains(p) == true
        );
    }
}
```

#### 9.1.2