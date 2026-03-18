# ESOP权限管理系统技术设计文档

## 1. 项目概述

### 1.1 项目背景

ESOP（电子作业指导书系统）需要构建完整的权限管理系统，实现用户、组织架构、菜单、角色和权限的统一管理。

### 1.2 设计目标

- **统一权限管理**: 实现基于RBAC的权限控制模型
- **高性能访问**: 毫秒级权限校验响应
- **高可用性**: 支持分布式部署和故障转移
- **易扩展性**: 模块化设计便于功能扩展
- **安全性**: 完善的认证授权和安全防护

## 2. 系统架构设计

### 2.1 整体架构

```mermaid
graph TB
    A[前端应用] --> B[API网关]
    B --> C[认证服务]
    B --> D[权限服务]
    B --> E[业务服务]
    C --> F[用户认证]
    D --> G[权限校验]
    E --> H[数据访问]
    F --> I[JWT Token]
    G --> J[Redis缓存]
    H --> K[数据库]
    J --> K
```

### 2.2 技术栈选择

| 组件 | 技术选型 | 说明 |
|------|----------|------|
| **前端框架** | jQuery + Bootstrap 5 + VXE UI | 轻量级前端框架，VXE UI用于表格组件 |
| **后端框架** | ASP.NET Core 8.0 | 高性能Web框架 |
| **数据库** | SQL Server | 关系型数据库 |
| **缓存** | Redis | 分布式缓存 |
| **ORM** | SqlSugar | 轻量级ORM框架 |
| **认证** | JWT + Redis | 无状态认证方案 |
| **监控** | Prometheus + Grafana | 系统监控 |

## 3. 数据库设计

### 3.1 核心表结构

#### 3.1.1 用户表 (Users)
```sql
CREATE TABLE Users (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    UserName NVARCHAR(50) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(255) NOT NULL,
    Email NVARCHAR(100),
    Phone NVARCHAR(20),
    RealName NVARCHAR(50) NOT NULL,
    DepartmentId UNIQUEIDENTIFIER,
    IsActive BIT NOT NULL DEFAULT 1,
    LastLoginTime DATETIME2,
    CreatedBy UNIQUEIDENTIFIER,
    CreatedTime DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy UNIQUEIDENTIFIER,
    UpdatedTime DATETIME2 NOT NULL DEFAULT GETDATE(),
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500)
);
```

#### 3.1.2 角色表 (Roles)
```sql
CREATE TABLE Roles (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    RoleCode NVARCHAR(50) NOT NULL UNIQUE,
    RoleName NVARCHAR(100) NOT NULL,
    Description NVARCHAR(500),
    IsSystem BIT NOT NULL DEFAULT 0,
    CreatedBy UNIQUEIDENTIFIER,
    CreatedTime DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy UNIQUEIDENTIFIER,
    UpdatedTime DATETIME2 NOT NULL DEFAULT GETDATE(),
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500)
);
```

#### 3.1.3 权限表 (Permissions)
```sql
CREATE TABLE Permissions (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    PermissionCode NVARCHAR(100) NOT NULL UNIQUE,
    PermissionName NVARCHAR(100) NOT NULL,
    PermissionType INT NOT NULL, -- 1:菜单 2:按钮 3:接口 4:数据
    ParentId UNIQUEIDENTIFIER,
    MenuPath NVARCHAR(200),
    ApiPath NVARCHAR(200),
    HttpMethod NVARCHAR(10),
    SortOrder INT NOT NULL DEFAULT 0,
    Icon NVARCHAR(50),
    IsVisible BIT NOT NULL DEFAULT 1,
    CreatedBy UNIQUEIDENTIFIER,
    CreatedTime DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy UNIQUEIDENTIFIER,
    UpdatedTime DATETIME2 NOT NULL DEFAULT GETDATE(),
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500)
);
```

### 3.2 关系表

#### 3.2.1 用户角色关系表 (UserRoles)
```sql
CREATE TABLE UserRoles (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    UserId UNIQUEIDENTIFIER NOT NULL,
    RoleId UNIQUEIDENTIFIER NOT NULL,
    CreatedBy UNIQUEIDENTIFIER,
    CreatedTime DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy UNIQUEIDENTIFIER,
    UpdatedTime DATETIME2 NOT NULL DEFAULT GETDATE(),
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500),
    CONSTRAINT UK_UserRoles_UserId_RoleId UNIQUE (UserId, RoleId)
);
```

#### 3.2.2 角色权限关系表 (RolePermissions)
```sql
CREATE TABLE RolePermissions (
    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
    RoleId UNIQUEIDENTIFIER NOT NULL,
    PermissionId UNIQUEIDENTIFIER NOT NULL,
    CreatedBy UNIQUEIDENTIFIER,
    CreatedTime DATETIME2 NOT NULL DEFAULT GETDATE(),
    UpdatedBy UNIQUEIDENTIFIER,
    UpdatedTime DATETIME2 NOT NULL DEFAULT GETDATE(),
    IsDeleted BIT NOT NULL DEFAULT 0,
    Remark NVARCHAR(500),
    CONSTRAINT UK_RolePermissions_RoleId_PermissionId UNIQUE (RoleId, PermissionId)
);
```

## 4. 认证授权设计

### 4.1 JWT认证方案

#### 4.1.1 JWT配置
```csharp
// Program.cs
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:SecretKey"]))
        };
        
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                // 认证失败处理
                return Task.CompletedTask;
            },
            OnTokenValidated = context =>
            {
                // Token验证成功处理
                return Task.CompletedTask;
            }
        };
    });
```

#### 4.1.2 登录服务
```csharp
// Services/AuthService.cs
public class AuthService : IAuthService
{
    private readonly IUserService _userService;
    private readonly ICacheService _cacheService;
    private readonly IConfiguration _configuration;

    public AuthService(IUserService userService, ICacheService cacheService, IConfiguration configuration)
    {
        _userService = userService;
        _cacheService = cacheService;
        _configuration = configuration;
    }

    public async Task<LoginResult> LoginAsync(LoginRequest request)
    {
        // 验证用户
        var user = await _userService.ValidateUserAsync(request.UserName, request.Password);
        if (user == null)
        {
            return new LoginResult { Success = false, Message = "用户名或密码错误" };
        }

        // 生成JWT Token
        var token = GenerateJwtToken(user);
        
        // 缓存用户权限信息
        await CacheUserPermissionsAsync(user.Id);

        return new LoginResult 
        { 
            Success = true, 
            Token = token,
            UserInfo = new UserInfoDto
            {
                Id = user.Id,
                UserName = user.UserName,
                RealName = user.RealName,
                Email = user.Email
            }
        };
    }

    private string GenerateJwtToken(User user)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName),
            new Claim(ClaimTypes.GivenName, user.RealName),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:SecretKey"]));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.Now.AddHours(8),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
```

## 5. 权限控制设计

### 5.1 权限中间件

#### 5.1.1 认证中间件
```csharp
// Middleware/JwtAuthenticationMiddleware.cs
public class JwtAuthenticationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ICacheService _cacheService;

    public JwtAuthenticationMiddleware(RequestDelegate next, ICacheService cacheService)
    {
        _next = next;
        _cacheService = cacheService;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var token = context.Request.Headers["Authorization"].FirstOrDefault()?.Split(" ").Last();
        
        if (!string.IsNullOrEmpty(token))
        {
            try
            {
                var tokenHandler = new JwtSecurityTokenHandler();
                var key = Encoding.ASCII.GetBytes(_configuration["Jwt:SecretKey"]);
                
                tokenHandler.ValidateToken(token, new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(key),
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidIssuer = _configuration["Jwt:Issuer"],
                    ValidAudience = _configuration["Jwt:Audience"],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero
                }, out SecurityToken validatedToken);

                var jwtToken = (JwtSecurityToken)validatedToken;
                var userId = jwtToken.Claims.First(x => x.Type == ClaimTypes.NameIdentifier).Value;

                // 验证用户状态和权限缓存
                var userPermissions = await _cacheService.GetAsync<UserPermissions>($"user_permissions:{userId}");
                if (userPermissions != null)
                {
                    context.Items["UserId"] = userId;
                    context.Items["UserPermissions"] = userPermissions;
                }
            }
            catch (Exception)
            {
                // Token验证失败
            }
        }

        await _next(context);
    }
}
```

#### 5.1.2 权限校验中间件
```csharp
// Middleware/PermissionMiddleware.cs
public class PermissionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IPermissionService _permissionService;

    public PermissionMiddleware(RequestDelegate next, IPermissionService permissionService)
    {
        _next = next;
        _permissionService = permissionService;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var endpoint = context.GetEndpoint();
        var requirePermissionAttribute = endpoint?.Metadata.GetMetadata<RequirePermissionAttribute>();

        if (requirePermissionAttribute != null)
        {
            var userId = context.Items["UserId"]?.ToString();
            if (string.IsNullOrEmpty(userId))
            {
                context.Response.StatusCode = 401;
                await context.Response.WriteAsync("未授权访问");
                return;
            }

            var hasPermission = await _permissionService.CheckPermissionAsync(
                userId, 
                requirePermissionAttribute.PermissionCode);

            if (!hasPermission)
            {
                context.Response.StatusCode = 403;
                await context.Response.WriteAsync("权限不足");
                return;
            }
        }

        await _next(context);
    }
}
```

### 5.2 权限特性

#### 5.2.1 权限特性类
```csharp
// Attributes/RequirePermissionAttribute.cs
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public class RequirePermissionAttribute : Attribute
{
    public string PermissionCode { get; }

    public RequirePermissionAttribute(string permissionCode)
    {
        PermissionCode = permissionCode;
    }
}

// Attributes/DataPermissionAttribute.cs
[AttributeUsage(AttributeTargets.Method)]
public class DataPermissionAttribute : Attribute
{
    public string EntityType { get; }
    public string PermissionType { get; }

    public DataPermissionAttribute(string entityType, string permissionType)
    {
        EntityType = entityType;
        PermissionType = permissionType;
    }
}
```

## 6. 缓存策略设计

### 6.1 缓存架构

#### 6.1.1 多级缓存设计
```csharp
// Services/CacheService.cs
public class CacheService : ICacheService
{
    private readonly IDistributedCache _distributedCache;
    private readonly IMemoryCache _memoryCache;
    private readonly ILogger<CacheService> _logger;

    public CacheService(IDistributedCache distributedCache, IMemoryCache memoryCache, ILogger<CacheService> logger)
    {
        _distributedCache = distributedCache;
        _memoryCache = memoryCache;
        _logger = logger;
    }

    public async Task<T> GetAsync<T>(string key) where T : class
    {
        // 先查内存缓存
        if (_memoryCache.TryGetValue(key, out T memoryValue))
        {
            _logger.LogDebug("Memory cache hit for key: {Key}", key);
            return memoryValue;
        }

        // 再查分布式缓存
        var distributedValue = await _distributedCache.GetStringAsync(key);
        if (!string.IsNullOrEmpty(distributedValue))
        {
            var value = JsonSerializer.Deserialize<T>(distributedValue);
            
            // 回写到内存缓存
            _memoryCache.Set(key, value, TimeSpan.FromMinutes(5));
            
            _logger.LogDebug("Distributed cache hit for key: {Key}", key);
            return value;
        }

        _logger.LogDebug("Cache miss for key: {Key}", key);
        return null;
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan expiration) where T : class
    {
        var options = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = expiration
        };

        var serializedValue = JsonSerializer.Serialize(value);
        await _distributedCache.SetStringAsync(key, serializedValue, options);
        
        // 同时设置内存缓存
        _memoryCache.Set(key, value, TimeSpan.FromMinutes(5));
        
        _logger.LogDebug("Cache set for key: {Key} with expiration: {Expiration}", key, expiration);
    }
}
```

### 6.2 缓存策略

#### 6.2.1 用户权限缓存
```csharp
// Services/UserPermissionCacheService.cs
public class UserPermissionCacheService
{
    private readonly ICacheService _cacheService;
    private readonly IPermissionService _permissionService;
    private readonly TimeSpan _cacheExpiration = TimeSpan.FromHours(1);

    public UserPermissionCacheService(ICacheService cacheService, IPermissionService permissionService)
    {
        _cacheService = cacheService;
        _permissionService = permissionService;
    }

    public async Task<UserPermissions> GetUserPermissionsAsync(Guid userId)
    {
        var cacheKey = $"user_permissions:{userId}";
        
        return await _cacheService.GetWithProtectionAsync(cacheKey, 
            async () => await _permissionService.GetUserPermissionsAsync(userId),
            _cacheExpiration);
    }

    public async Task InvalidateUserPermissionsAsync(Guid userId)
    {
        var cacheKey = $"user_permissions:{userId}";
        await _cacheService.RemoveAsync(cacheKey);
    }
}
```

## 7. 前端集成设计

### 7.1 权限状态管理

#### 7.1.1 基于SessionStorage的权限管理
```javascript
// scripts/permission.js
class PermissionManager {
  constructor() {
    this.userPermissions = [];
    this.menuPermissions = [];
    this.buttonPermissions = [];
    this.dataPermissions = [];
    this.hasLoaded = false;
  }

  // 检查权限
  hasPermission(permissionCode) {
    return this.userPermissions.includes(permissionCode);
  }

  // 检查菜单权限
  hasMenuPermission(menuPath) {
    return this.menuPermissions.some(menu => menu.path === menuPath);
  }

  // 检查按钮权限
  hasButtonPermission(buttonCode) {
    return this.buttonPermissions.includes(buttonCode);
  }

  // 加载用户权限
  async loadUserPermissions() {
    try {
      const response = await fetch('/api/auth/permissions', {
        headers: {
          'X-Admin-User': sessionStorage.getItem('adminUser')
        }
      });
      
      if (response.ok) {
        const data = await response.json();
        this.userPermissions = data.permissions || [];
        this.menuPermissions = data.menus || [];
        this.buttonPermissions = data.buttons || [];
        this.dataPermissions = data.dataPermissions || [];
        this.hasLoaded = true;
        
        // 保存到sessionStorage
        sessionStorage.setItem('userPermissions', JSON.stringify(this.userPermissions));
        sessionStorage.setItem('menuPermissions', JSON.stringify(this.menuPermissions));
      }
    } catch (error) {
      console.error('加载用户权限失败:', error);
    }
  }

  // 清除权限
  clearPermissions() {
    this.userPermissions = [];
    this.menuPermissions = [];
    this.buttonPermissions = [];
    this.dataPermissions = [];
    this.hasLoaded = false;
    sessionStorage.removeItem('userPermissions');
    sessionStorage.removeItem('menuPermissions');
  }

  // 从sessionStorage恢复权限
  restoreFromStorage() {
    const userPerms = sessionStorage.getItem('userPermissions');
    const menuPerms = sessionStorage.getItem('menuPermissions');
    
    if (userPerms) {
      this.userPermissions = JSON.parse(userPerms);
      this.menuPermissions = JSON.parse(menuPerms);
      this.hasLoaded = true;
    }
  }
}

// 全局权限管理器实例
window.permissionManager = new PermissionManager();
```

### 7.2 路由权限控制

#### 7.2.1 页面权限控制

##### 7.2.1.1 页面权限检查
```javascript
// scripts/page-permission.js
class PagePermission {
  // 页面加载时检查权限
  static checkPagePermission(requiredPermission) {
    if (!window.permissionManager.hasLoaded) {
      // 如果权限未加载，先尝试从sessionStorage恢复
      window.permissionManager.restoreFromStorage();
    }
    
    if (requiredPermission && !window.permissionManager.hasPermission(requiredPermission)) {
      // 无权限，跳转到403页面
      window.location.href = '/403.html';
      return false;
    }
    return true;
  }

  // 动态加载菜单
  static loadAuthorizedMenus() {
    const menuPermissions = window.permissionManager.menuPermissions;
    const menuContainer = document.getElementById('sidebar-menu');
    
    if (menuContainer) {
      menuContainer.innerHTML = '';
      
      menuPermissions.forEach(menu => {
        const menuItem = document.createElement('li');
        menuItem.className = 'nav-item';
        menuItem.innerHTML = `
          <a class="nav-link" href="${menu.path}">
            <i class="${menu.icon || 'bi bi-list'}"></i>
            <span>${menu.name}</span>
          </a>
        `;
        menuContainer.appendChild(menuItem);
      });
    }
  }

  // 初始化页面权限
  static initPage(requiredPermission) {
    // 检查页面权限
    if (!this.checkPagePermission(requiredPermission)) {
      return false;
    }
    
    // 加载授权菜单
    this.loadAuthorizedMenus();
    
    return true;
  }
}

// 页面使用示例
// 在页面加载时调用
$(document).ready(function() {
  // 检查用户管理页面权限
  if (PagePermission.initPage('users:read')) {
    // 有权限，初始化页面功能
    initUserManagement();
  }
});
```

#### 7.2.2 动态路由生成
```typescript
// router/utils/dynamicRoutes.ts
export function generateRoutes(menuPermissions: MenuPermission[]): RouteRecordRaw[] {
  const routes: RouteRecordRaw[] = [];

  menuPermissions.forEach(menu => {
    const route: RouteRecordRaw = {
      path: menu.path,
      name: menu.name,
      component: () => import(`@/views/${menu.component}.vue`),
      meta: {
        title: menu.title,
        icon: menu.icon,
        permission: menu.permissionCode,
        keepAlive: menu.keepAlive
      }
    };

    if (menu.children && menu.children.length > 0) {
      route.children = generateRoutes(menu.children);
    }

    routes.push(route);
  });

  return routes;
}
```

### 7.3 按钮权限控制

#### 7.3.1 按钮权限控制

##### 7.3.1.1 权限按钮组件
```javascript
// scripts/permission-button.js
class PermissionButton {
  // 创建权限按钮
  static createButton(buttonConfig) {
    const { 
      permission, 
      text, 
      type = 'primary', 
      icon, 
      onClick, 
      container 
    } = buttonConfig;
    
    // 检查权限
    if (!window.permissionManager.hasButtonPermission(permission)) {
      return null;
    }
    
    const button = document.createElement('button');
    button.type = 'button';
    button.className = `btn btn-${type}`;
    button.textContent = text;
    
    if (icon) {
      const iconElement = document.createElement('i');
      iconElement.className = icon;
      button.prepend(iconElement);
      button.innerHTML += ' ';
    }
    
    if (onClick) {
      button.addEventListener('click', onClick);
    }
    
    if (container) {
      container.appendChild(button);
    }
    
    return button;
  }

  // 批量创建权限按钮
  static createButtons(buttonConfigs, container) {
    buttonConfigs.forEach(config => {
      this.createButton({ ...config, container });
    });
  }

  // 隐藏无权限按钮
  static hideUnauthorizedButtons() {
    const permissionButtons = document.querySelectorAll('[data-permission]');
    
    permissionButtons.forEach(button => {
      const permission = button.getAttribute('data-permission');
      if (permission && !window.permissionManager.hasButtonPermission(permission)) {
        button.style.display = 'none';
      }
    });
  }
}

// HTML使用示例
/*
<div id="user-buttons">
  <!-- 通过data-permission属性控制显示 -->
  <button class="btn btn-primary" data-permission="users:create">
    新增用户
  </button>
  <button class="btn btn-warning" data-permission="users:update">
    编辑用户
  </button>
  <button class="btn btn-danger" data-permission="users:delete">
    删除用户
  </button>
</div>

<script>
// 页面加载时隐藏无权限按钮
$(document).ready(function() {
  PermissionButton.hideUnauthorizedButtons();
});
</script>
*/
```

#### 7.3.2 权限组件
```vue
<!-- components/PermissionButton.vue -->
<template>
  <button 
    v-if="hasPermission"
    :class="className"
    :disabled="disabled"
    @click="handleClick"
  >
    <slot></slot>
  </button>
</template>

<script setup lang="ts">
import { computed } from 'vue';
import { usePermissionStore } from '@/stores/permission';

interface Props {
  permission: string;
  className?: string;
  disabled?: boolean;
}

const props = withDefaults(defineProps<Props>(), {
  className: '',
  disabled: false
});

const emit = defineEmits<{
  click: [event: MouseEvent]
}>();

const permissionStore = usePermissionStore();
const hasPermission = computed(() => 
  permissionStore.hasPermission(props.permission)
);

const handleClick = (event: MouseEvent) => {
  emit('click', event);
};
</script>
```

## 8. 系统衔接与变更优化

### 8.1 与现有系统衔接

#### 8.1.1 认证机制衔接
基于现有系统的X-Admin-User请求头认证机制，权限管理系统将：

1. **用户认证升级**
   - 保留现有X-Admin-User请求头认证方式
   - 新增基于JWT Token的认证机制，与现有认证并存
   - 用户登录后，系统同时设置X-Admin-User和Authorization请求头

2. **权限检查升级**
   - 现有Admin控制器的TryAdmin()和RequireAdmin()方法升级为基于RBAC的权限检查
   - 新增权限拦截器，在原有认证基础上增加权限验证
   - 向后兼容：现有功能继续使用原有权限检查逻辑

3. **用户实体集成**
   - 新增UserEntity继承BaseEntity，与现有设备、文档等实体保持一致
   - 用户表与现有系统表结构保持一致的审计字段设计
   - 通过SqlSugar ORM进行统一数据访问

#### 8.1.2 前端集成
基于现有前端技术栈（jQuery + Bootstrap 5 + axios），权限管理系统将：

1. **权限管理页面**
   - 在AdminWeb目录下新增Permission管理模块
   - 使用现有Bootstrap 5 UI组件和jQuery交互模式
   - 集成现有的Toast通知和确认对话框组件

2. **权限控制集成**
   - 在现有页面基础上增加权限检查逻辑
   - 使用data-permission属性控制按钮显示
   - 动态加载授权菜单和页面内容

3. **API接口集成**
   - 新增AuthController提供登录、权限获取等接口
   - 与现有设备、文档等API保持一致的返回格式
   - 使用现有的错误处理和日志记录机制

### 8.2 变更优化内容

#### 8.2.1 新增功能模块
1. **用户管理模块**
   - 用户增删改查、密码重置、状态管理
   - 用户角色分配、权限查看

2. **角色管理模块**
   - 角色定义、权限分配、用户关联
   - 角色继承、权限继承机制

3. **权限管理模块**
   - 权限定义、分类管理
   - 菜单权限、按钮权限、数据权限配置

4. **部门管理模块**
   - 组织架构管理、部门树形结构
   - 部门负责人设置、用户部门分配

5. **菜单管理模块**
   - 系统菜单配置、权限关联
   - 菜单排序、图标设置、路由配置

#### 8.2.2 优化改进
1. **权限缓存优化**
   - 用户权限信息Redis缓存
   - 权限变更实时刷新机制

2. **性能优化**
   - 权限检查SQL优化
   - 批量权限验证接口

3. **安全增强**
   - 细粒度权限控制
   - 操作日志记录
   - 敏感操作二次确认

## 9. API接口设计

### 9.1 认证相关接口

#### 9.1.1 用户登录
```csharp
// Controllers/AuthController.cs
[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResult>> Login([FromBody] LoginRequest request)
    {
        var result = await _authService.LoginAsync(request);
        
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<ActionResult> Logout()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!string.IsNullOrEmpty(userId))
        {
            await _authService.LogoutAsync(Guid.Parse(userId));
        }

        return Ok(new { message = "退出成功" });
    }
}
```

#### 9.1.2 刷新Token
```csharp
[HttpPost("refresh-token")]
[Authorize]
public async Task<ActionResult<RefreshTokenResult>> RefreshToken()
{
    var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    if (string.IsNullOrEmpty(userId))
    {
        return Unauthorized();
    }

    var result = await _authService.RefreshTokenAsync(Guid.Parse(userId));
    
    if (!result.Success)
    {
        return BadRequest(result);
    }

    return Ok(result);
}
```

### 9.2 用户管理接口

#### 9.2.1 用户查询
```csharp
// Controllers/UsersController.cs
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    [RequirePermission("user:query")]
    public async Task<ActionResult<PagedResult<UserDto>>> GetUsers([FromQuery] UserQueryRequest request)
    {
        var result = await _userService.GetUsersAsync(request);
        return Ok(result);
    }

    [HttpGet("{id}")]
    [RequirePermission("user:detail")]
    public async Task<ActionResult<UserDto>> GetUser(Guid id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        
        if (user == null)
        {
            return NotFound();
        }

        return Ok(user);
    }

    [HttpPost]
    [RequirePermission("user:create")]
    public async Task<ActionResult<UserDto>> CreateUser([FromBody] CreateUserRequest request)
    {
        var result = await _userService.CreateUserAsync(request);
        
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return CreatedAtAction(nameof(GetUser), new { id = result.Data.Id }, result.Data);
    }

    [HttpPut("{id}")]
    [RequirePermission("user:update")]
    public async Task<ActionResult> UpdateUser(Guid id, [FromBody] UpdateUserRequest request)
    {
        var result = await _userService.UpdateUserAsync(id, request);
        
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [HttpDelete("{id}")]
    [RequirePermission("user:delete")]
    public async Task<ActionResult> DeleteUser(Guid id)
    {
        var result = await _userService.DeleteUserAsync(id);
        
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }
}
```

## 10. 部署配置

### 9.1 应用配置

#### 9.1.1 appsettings.json
```json
{
  "Jwt": {
    "SecretKey": "your-super-secret-key-at-least-32-characters-long",
    "Issuer": "ESOP-API",
    "Audience": "ESOP-Client",
    "ExpireHours": 8
  },
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=ESOP;Trusted_Connection=true;TrustServerCertificate=true;",
    "Redis": "localhost:6379"
  },
  "Cache": {
    "DefaultExpiration": 3600,
    "UserPermissionsExpiration": 3600,
    "MenuExpiration": 86400
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

### 9.2 Docker配置

#### 9.2.1 Dockerfile
```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 80
EXPOSE 443

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["Esop.Api/Esop.Api.csproj", "Esop.Api/"]
RUN dotnet restore "Esop.Api/Esop.Api.csproj"
COPY . .
WORKDIR "/src/Esop.Api"
RUN dotnet build "Esop.Api.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Esop.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Esop.Api.dll"]
```

#### 9.2.2 docker-compose.yml
```yaml
version: '3.8'

services:
  esop-api:
    build:
      context: .
      dockerfile: Esop.Api/Dockerfile
    ports:
      - "5000:80"
    environment:
      - ASPNETCORE_ENVIRONMENT=Production
      - ConnectionStrings__DefaultConnection=Server=sql-server;Database=ESOP;User=sa;Password=YourPassword123!;
      - ConnectionStrings__Redis=redis:6379
    depends_on:
      - sql-server
      - redis

  sql-server:
    image: mcr.microsoft.com/mssql/server:2022-latest
    environment:
      SA_PASSWORD: "YourPassword123!"
      ACCEPT_EULA: "Y"
    ports:
      - "1433:1433"

  redis:
    image: redis:7-alpine
    ports:
      - "6379:6379"
```

## 10. 监控与日志

### 10.1 健康检查

#### 10.1.1 健康检查配置
```csharp
// Program.cs
builder.Services.AddHealthChecks()
    .AddSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"), 
        name: "database",
        tags: new[] { "db", "sqlserver" })
    .AddRedis(builder.Configuration.GetConnectionString("Redis"),
        name: "redis",
        tags: new[] { "cache", "redis" })
    .AddDiskStorageHealthCheck(s => s.AddDrive("C:\", 1024),
        name: "disk",
        tags: new[] { "storage", "disk" });

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        var result = JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration
            })
        });
        
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(result);
    }
});
```

### 10.2 性能监控

#### 10.2.1 Prometheus指标
```csharp
// Services/MetricsService.cs
public class MetricsService
{
    private static readonly Counter _loginCounter = Metrics
        .CreateCounter("esop_login_total", "Total login attempts", new CounterConfiguration
        {
            LabelNames = new[] { "status" }
        });

    private static readonly Counter _permissionCheckCounter = Metrics
        .CreateCounter("esop_permission_check_total", "Total permission checks", new CounterConfiguration
        {
            LabelNames = new[] { "result" }
        });

    private static readonly Histogram _permissionCheckDuration = Metrics
        .CreateHistogram("esop_permission_check_duration_seconds", "Permission check duration");

    public void RecordLogin(string status)
    {
        _loginCounter.WithLabels(status).Inc();
    }

    public void RecordPermissionCheck(string result, double duration)
    {
        _permissionCheckCounter.WithLabels(result).Inc();
        _permissionCheckDuration.Observe(duration);
    }
}
```

## 11. 安全考虑

### 11.1 安全防护

#### 11.1.1 密码安全
```csharp
// Utils/PasswordHasher.cs
public class PasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 10000;

    public static string HashPassword(string password)
    {
        using var rng = RandomNumberGenerator.Create();
        var salt = new byte[SaltSize];
        rng.GetBytes(salt);

        using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256);
        var testHash = pbkdf2.GetBytes(HashSize);

        return CryptographicOperations.FixedTimeEquals(hash, testHash);
    }
}
```

#### 11.1.2 输入验证
```csharp
// Filters/InputValidationFilter.cs
public class InputValidationFilter : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (!context.ModelState.IsValid)
        {
            var errors = context.ModelState
                .Where(e => e.Value.Errors.Count > 0)
                .ToDictionary(
                    e => e.Key,
                    e => e.Value.Errors.Select(error => error.ErrorMessage).ToArray()
                );

            context.Result = new BadRequestObjectResult(new
            {
                Success = false,
                Message = "输入验证失败",
                Errors = errors
            });
        }
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
        // 不需要实现
    }
}
```

#### 11.1.3 SQL注入防护
```csharp
// Services/BaseService.cs
public abstract class BaseService
{
    protected readonly ApplicationDbContext _context;

    protected BaseService(ApplicationDbContext context)
    {
        _context = context;
    }

    // 使用参数化查询
    protected async Task<List<T>> ExecuteRawSqlAsync<T>(string sql, Dictionary<string, object> parameters)
    {
        var query = _context.Database.SqlQueryRaw<T>(sql, parameters.Values.ToArray());
        return await query.ToListAsync();
    }

    // 使用LINQ避免SQL注入
    protected IQueryable<User> GetUsersWithPermissions()
    {
        return _context.Users
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                    .ThenInclude(r => r.RolePermissions)
                        .ThenInclude(rp => rp.Permission)
            .Where(u => u.IsActive && !u.IsDeleted);
    }
}
```

### 11.2 数据保护

#### 11.2.1 敏感数据加密
```csharp
// Services/DataProtectionService.cs
public class DataProtectionService
{
    private readonly IDataProtector _protector;

    public DataProtectionService(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("ESOP.SensitiveData");
    }

    public string Protect(string plainText)
    {
        return _protector.Protect(plainText);
    }

    public string Unprotect(string protectedText)
    {
        try
        {
            return _protector.Unprotect(protectedText);
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException("数据解密失败");
        }
    }

    // 保护敏感字段
    public string ProtectSensitiveField(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        return Protect(value);
    }
}
```

## 12. 性能优化

### 12.1 缓存策略优化

#### 12.1.1 多级缓存
```csharp
// Services/CacheService.cs
public class CacheService
{
    private readonly IDistributedCache _distributedCache;
    private readonly IMemoryCache _memoryCache;
    private readonly ILogger<CacheService> _logger;

    public CacheService(IDistributedCache distributedCache, IMemoryCache memoryCache, ILogger<CacheService> logger)
    {
        _distributedCache = distributedCache;
        _memoryCache = memoryCache;
        _logger = logger;
    }

    public async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null)
    {
        // 先检查内存缓存
        if (_memoryCache.TryGetValue(key, out T memoryValue))
        {
            _logger.LogDebug("从内存缓存获取数据: {Key}", key);
            return memoryValue;
        }

        // 检查分布式缓存
        var distributedValue = await _distributedCache.GetStringAsync(key);
        if (distributedValue != null)
        {
            try
            {
                var value = JsonSerializer.Deserialize<T>(distributedValue);
                
                // 存入内存缓存
                var memoryOptions = new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
                };
                _memoryCache.Set(key, value, memoryOptions);

                _logger.LogDebug("从分布式缓存获取数据: {Key}", key);
                return value;
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "分布式缓存数据反序列化失败: {Key}", key);
            }
        }

        // 从数据源获取
        var newValue = await factory();

        // 序列化并存储到分布式缓存
        var serializedValue = JsonSerializer.Serialize(newValue);
        var distributedOptions = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = expiration ?? TimeSpan.FromHours(1)
        };
        await _distributedCache.SetStringAsync(key, serializedValue, distributedOptions);

        // 存储到内存缓存
        var memoryCacheOptions = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
        };
        _memoryCache.Set(key, newValue, memoryCacheOptions);

        _logger.LogDebug("从数据源获取并缓存数据: {Key}", key);
        return newValue;
    }
}
```

### 12.2 数据库优化

#### 12.2.1 索引优化
```sql
-- 用户表索引
CREATE NONCLUSTERED INDEX IX_Users_Username ON Users(Username);
CREATE NONCLUSTERED INDEX IX_Users_Email ON Users(Email);
CREATE NONCLUSTERED INDEX IX_Users_IsActive_IsDeleted ON Users(IsActive, IsDeleted);

-- 角色权限关联索引
CREATE NONCLUSTERED INDEX IX_RolePermissions_RoleId ON RolePermissions(RoleId);
CREATE NONCLUSTERED INDEX IX_RolePermissions_PermissionId ON RolePermissions(PermissionId);

-- 用户角色关联索引
CREATE NONCLUSTERED INDEX IX_UserRoles_UserId ON UserRoles(UserId);
CREATE NONCLUSTERED INDEX IX_UserRoles_RoleId ON UserRoles(RoleId);

-- 菜单权限索引
CREATE NONCLUSTERED INDEX IX_MenuPermissions_MenuId ON MenuPermissions(MenuId);
CREATE NONCLUSTERED INDEX IX_MenuPermissions_PermissionId ON MenuPermissions(PermissionId);
```

#### 12.2.2 查询优化
```csharp
// Services/OptimizedUserService.cs
public class OptimizedUserService
{
    private readonly ApplicationDbContext _context;

    public OptimizedUserService(ApplicationDbContext context)
    {
        _context = context;
    }

    // 使用投影减少数据传输
    public async Task<List<UserSummaryDto>> GetUserSummariesAsync()
    {
        return await _context.Users
            .Where(u => u.IsActive && !u.IsDeleted)
            .Select(u => new UserSummaryDto
            {
                Id = u.Id,
                Username = u.Username,
                DisplayName = u.DisplayName,
                Email = u.Email,
                CreatedAt = u.CreatedAt,
                LastLoginAt = u.LastLoginAt
            })
            .AsNoTracking()
            .ToListAsync();
    }

    // 分页查询优化
    public async Task<PagedResult<UserDto>> GetUsersPagedAsync(UserQueryRequest request)
    {
        var query = _context.Users
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
            .Where(u => u.IsActive && !u.IsDeleted);

        // 应用筛选条件
        if (!string.IsNullOrEmpty(request.Username))
        {
            query = query.Where(u => u.Username.Contains(request.Username));
        }

        if (!string.IsNullOrEmpty(request.Email))
        {
            query = query.Where(u => u.Email.Contains(request.Email));
        }

        // 获取总数
        var totalCount = await query.CountAsync();

        // 应用排序和分页
        var users = await query
            .OrderBy(u => u.Username)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(u => new UserDto
            {
                Id = u.Id,
                Username = u.Username,
                DisplayName = u.DisplayName,
                Email = u.Email,
                IsActive = u.IsActive,
                CreatedAt = u.CreatedAt,
                LastLoginAt = u.LastLoginAt,
                Roles = u.UserRoles.Select(ur => new RoleDto
                {
                    Id = ur.Role.Id,
                    Name = ur.Role.Name,
                    Description = ur.Role.Description
                }).ToList()
            })
            .AsNoTracking()
            .ToListAsync();

        return new PagedResult<UserDto>
        {
            Items = users,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }
}
```

## 13. 测试策略

### 13.1 单元测试

#### 13.1.1 权限服务测试
```csharp
// Tests/Services/PermissionServiceTests.cs
public class PermissionServiceTests
{
    private readonly Mock<ApplicationDbContext> _mockContext;
    private readonly PermissionService _permissionService;

    public PermissionServiceTests()
    {
        _mockContext = new Mock<ApplicationDbContext>();
        _permissionService = new PermissionService(_mockContext.Object);
    }

    [Fact]
    public async Task HasPermissionAsync_UserHasPermission_ReturnsTrue()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var permissionCode = "user:query";

        var mockUsers = new List<User>
        {
            new User { Id = userId, Username = "testuser" }
        }.AsQueryable().BuildMockDbSet();

        var mockUserRoles = new List<UserRole>
        {
            new UserRole { UserId = userId, RoleId = Guid.NewGuid() }
        }.AsQueryable().BuildMockDbSet();

        var mockRolePermissions = new List<RolePermission>
        {
            new RolePermission 
            { 
                RoleId = Guid.NewGuid(), 
                Permission = new Permission { Code = permissionCode }
            }
        }.AsQueryable().BuildMockDbSet();

        _mockContext.Setup(c => c.Users).Returns(mockUsers.Object);
        _mockContext.Setup(c => c.UserRoles).Returns(mockUserRoles.Object);
        _mockContext.Setup(c => c.RolePermissions).Returns(mockRolePermissions.Object);

        // Act
        var result = await _permissionService.HasPermissionAsync(userId, permissionCode);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task GetUserPermissionsAsync_ReturnsUserPermissions()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var expectedPermissions = new List<string> { "user:query", "user:create" };

        // Setup mock data...

        // Act
        var result = await _permissionService.GetUserPermissionsAsync(userId);

        // Assert
        Assert.Equal(expectedPermissions, result);
    }
}
```

### 13.2 集成测试

#### 13.2.1 API集成测试
```csharp
// Tests/Controllers/UsersControllerTests.cs
public class UsersControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public UsersControllerTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task GetUsers_WithValidToken_ReturnsUsers()
    {
        // Arrange
        var token = await GetAuthTokenAsync();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await _client.GetAsync("/api/users");

        // Assert
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<PagedResult<UserDto>>(content);
        
        Assert.NotNull(result);
        Assert.NotNull(result.Items);
    }

    private async Task<string> GetAuthTokenAsync()
    {
        var loginRequest = new LoginRequest
        {
            Username = "admin",
            Password = "admin123"
        };

        var response = await _client.PostAsJsonAsync("/api/auth/login", loginRequest);
        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<LoginResult>(content);

        return result.Token;
    }
}
```

## 14. 部署与运维

### 14.1 CI/CD流水线

#### 14.1.1 GitHub Actions配置
```yaml
# .github/workflows/deploy.yml
name: Deploy ESOP API

on:
  push:
    branches: [ main ]
  pull_request:
    branches: [ main ]

jobs:
  build-and-test:
    runs-on: ubuntu-latest
    
    steps:
    - uses: actions/checkout@v3
    
    - name: Setup .NET
      uses: actions/setup-dotnet@v3
      with:
        dotnet-version: '8.0.x'
    
    - name: Restore dependencies
      run: dotnet restore
    
    - name: Build
      run: dotnet build --configuration Release --no-restore
    
    - name: Run tests
      run: dotnet test --configuration Release --no-build --verbosity normal
    
    - name: Publish
      run: dotnet publish --configuration Release --no-build --output ./publish
    
    - name: Upload artifact
      uses: actions/upload-artifact@v3
      with:
        name: esop-api
        path: ./publish

  deploy:
    needs: build-and-test
    runs-on: ubuntu-latest
    if: github.ref == 'refs/heads/main'
    
    steps:
    - name: Download artifact
      uses: actions/download-artifact@v3
      with:
        name: esop-api
        
    - name: Deploy to server
      run: |
        # 部署脚本
        echo "Deploying to production..."
```

## 15. 总结

### 15.1 系统特点

1. **完整的权限体系**：支持用户、角色、权限、菜单的多维度权限控制
2. **灵活的权限分配**：支持基于角色的权限分配和细粒度的权限控制
3. **高性能设计**：采用多级缓存、数据库优化、异步处理等技术
4. **安全性保障**：完善的密码安全、输入验证、SQL注入防护机制
5. **易于扩展**：模块化设计，支持功能扩展和定制化开发
6. **现代化技术栈**：基于.NET 8、Entity Framework Core、Redis等技术

### 15.2 部署建议

1. **生产环境配置**：
   - 使用强密码和安全的JWT密钥
   - 配置HTTPS和安全的CORS策略
   - 启用数据库连接池和性能监控

2. **监控告警**：
   - 配置应用性能监控(APM)
   - 设置关键指标告警
   - 定期检查系统日志

3. **备份策略**：
   - 定期备份数据库
   - 备份应用配置和密钥
   - 测试恢复流程

### 15.3 后续优化方向

1. **性能优化**：
   - 实现读写分离
   - 引入消息队列处理异步任务
   - 优化数据库查询性能

2. **功能扩展**：
   - 支持多租户架构
   - 增加审计日志功能
.SHA256);
        var hash = pbkdf2.GetBytes(HashSize);

        var hashBytes = new byte[SaltSize + HashSize];
        Array.Copy(salt, 0, hashBytes, 0, SaltSize);
        Array.Copy(hash, 0, hashBytes, SaltSize, HashSize);

        return Convert.ToBase64String(hashBytes);
    }

    public static bool VerifyPassword(string password, string hashedPassword)
    {
        var hashBytes = Convert.FromBase64String(hashedPassword);

        var salt = new byte[SaltSize];
        Array.Copy(hashBytes, 0, salt, 0, SaltSize);

        var hash = new byte[HashSize];
        Array.Copy(hashBytes, SaltSize, hash, 0, HashSize);

        using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName