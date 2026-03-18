# ESOP权限模型设计文档

## 1. 权限模型概述

### 1.1 模型设计原则
- **RBAC（基于角色的访问控制）**: 用户通过角色获得权限
- **最小权限原则**: 用户只拥有完成工作所需的最小权限
- **职责分离**: 关键操作需要多角色协作
- **可扩展性**: 支持未来权限模型的扩展

### 1.2 核心概念
- **用户(User)**: 系统使用者
- **角色(Role)**: 权限的集合
- **权限(Permission)**: 对资源的操作许可
- **菜单(Menu)**: 系统功能入口
- **部门(Department)**: 组织架构单元

## 2. 权限关系模型

### 2.1 核心关系图

```
┌─────────┐    ┌──────────┐    ┌──────────┐    ┌─────────────┐
│  用户   │───▶│  用户角色 │───▶│   角色   │───▶│  角色权限   │
└─────────┘    └──────────┘    └──────────┘    └─────────────┘
     │              │              │                 │
     │              │              │                 │
     ▼              ▼              ▼                 ▼
┌─────────┐    ┌──────────┐    ┌──────────┐    ┌─────────────┐
│  部门   │    │  组织架构 │    │  菜单    │    │   权限      │
└─────────┘    └──────────┘    └──────────┘    └─────────────┘
```

### 2.2 关系详细说明

#### 2.2.1 用户-角色关系
- **多对多关系**: 一个用户可以拥有多个角色，一个角色可以分配给多个用户
- **角色继承**: 支持角色间的权限继承
- **角色优先级**: 当用户拥有多个角色时，取权限的并集

#### 2.2.2 角色-权限关系
- **多对多关系**: 一个角色可以包含多个权限，一个权限可以分配给多个角色
- **权限粒度**: 支持菜单权限、按钮权限、接口权限
- **权限继承**: 支持角色间的权限继承

#### 2.2.3 权限-菜单关系
- **一对多关系**: 一个菜单可以对应多个权限
- **权限类型**: 
  - 菜单权限: 控制菜单是否可见
  - 按钮权限: 控制按钮是否可用
  - 接口权限: 控制API是否可访问

## 3. 权限类型设计

### 3.1 菜单权限 (Menu Permission)
- **控制目标**: 系统菜单的可见性
- **权限值**: 菜单编码
- **应用场景**: 控制用户能看到哪些功能模块

### 3.2 按钮权限 (Button Permission)
- **控制目标**: 页面按钮的操作权限
- **权限值**: 按钮编码（如：user:add, user:delete）
- **应用场景**: 控制用户能执行哪些操作

### 3.3 接口权限 (API Permission)
- **控制目标**: API接口的访问权限
- **权限值**: 接口路径 + HTTP方法（如：GET:/api/users）
- **应用场景**: 控制用户能调用哪些API

### 3.4 数据权限 (Data Permission)
- **控制目标**: 数据访问范围
- **权限值**: 数据范围（如：全部、本部门、本人）
- **应用场景**: 控制用户能看到哪些数据

## 4. 权限验证流程

### 4.1 登录认证流程
```
用户登录 → 验证凭证 → 生成Token → 返回用户信息和权限列表
```

### 4.2 权限验证流程
```
请求到达 → Token验证 → 获取用户权限 → 权限校验 → 执行操作
```

### 4.3 权限缓存流程
```
用户登录 → 权限数据缓存 → 权限变更 → 缓存失效 → 重新加载
```

## 5. 权限粒度控制

### 5.1 功能权限控制

#### 5.1.1 菜单级权限
```csharp
// 前端控制：根据用户权限动态生成菜单
var userMenus = allMenus.Where(menu => 
    userPermissions.Contains(menu.MenuCode));
```

#### 5.1.2 按钮级权限
```csharp
// 前端控制：根据权限控制按钮显示
<button v-if="hasPermission('user:add')">添加用户</button>
```

#### 5.1.3 接口级权限
```csharp
// 后端控制：接口权限验证
[Authorize(Policy = "user:read")]
public IActionResult GetUsers() { ... }
```

### 5.2 数据权限控制

#### 5.2.1 数据范围定义
- **全部数据**: 无限制
- **本部门数据**: 只能访问本部门及下级部门数据
- **本人数据**: 只能访问自己创建的数据

#### 5.2.2 数据过滤实现
```csharp
// 数据访问层添加权限过滤
public IQueryable<User> GetUsersWithPermission(string userId)
{
    var user = GetUser(userId);
    var query = dbContext.Users.AsQueryable();
    
    // 根据用户数据权限过滤
    if (user.DataScope == DataScope.Department)
    {
        query = query.Where(u => u.Department.Path.StartsWith(user.Department.Path));
    }
    else if (user.DataScope == DataScope.Self)
    {
        query = query.Where(u => u.CreatedBy == userId);
    }
    
    return query;
}
```

## 6. 权限继承机制

### 6.1 角色继承
- **直接继承**: 角色A继承角色B的所有权限
- **多级继承**: 支持多级角色继承
- **权限合并**: 继承角色的权限与自身权限合并

### 6.2 部门继承
- **组织架构继承**: 下级部门继承上级部门的某些权限
- **岗位继承**: 相同岗位的用户具有相同的权限模板

## 7. 权限变更管理

### 7.1 权限变更类型

#### 7.1.1 用户权限变更
- 角色分配/取消
- 直接权限授予/撤销

#### 7.1.2 角色权限变更
- 权限添加/移除
- 权限继承关系调整

#### 7.1.3 菜单权限变更
- 菜单新增/删除
- 菜单权限规则调整

### 7.2 权限变更同步

#### 7.2.1 实时同步
- 用户登录时重新加载权限
- 权限变更时通知在线用户

#### 7.2.2 延迟同步
- 权限变更后下次登录生效
- 定时任务刷新权限缓存

## 8. 权限验证策略

### 8.1 前端权限验证

#### 8.1.1 路由守卫
```javascript
// 路由权限验证
router.beforeEach((to, from, next) => {
    if (to.meta.requiresAuth && !hasPermission(to.meta.permission)) {
        next('/403'); // 无权限页面
    } else {
        next();
    }
});
```

#### 8.1.2 组件权限
```javascript
// 自定义权限指令
Vue.directive('permission', {
    inserted: function (el, binding) {
        if (!hasPermission(binding.value)) {
            el.parentNode.removeChild(el);
        }
    }
});
```

### 8.2 后端权限验证

#### 8.2.1 控制器级别
```csharp
// 基于策略的权限验证
[Authorize(Policy = "user:management")]
public class UserController : ControllerBase { ... }
```

#### 8.2.2 方法级别
```csharp
// 方法级别的权限验证
[Authorize(Policy = "user:read")]
public async Task<IActionResult> GetUser(string id) { ... }
```

#### 8.2.3 自定义权限验证
```csharp
// 自定义权限验证属性
public class PermissionAttribute : AuthorizeAttribute
{
    public PermissionAttribute(string permission)
    {
        Policy = permission;
    }
}
```

## 9. 权限数据模型

### 9.1 用户权限数据结构
```json
{
    "userId": "user123",
    "roles": ["admin", "user"],
    "permissions": [
        "system:user:read",
        "system:user:write",
        "system:role:read"
    ],
    "menus": [
        {
            "code": "SYSTEM",
            "name": "系统管理",
            "children": [ ... ]
        }
    ],
    "dataScope": "department"
}
```

### 9.2 权限缓存策略

#### 9.2.1 Redis缓存结构
```redis
# 用户权限缓存
key: permissions:user:{userId}
value: JSON格式的权限数据

# 角色权限缓存
key: permissions:role:{roleId}
value: 权限列表

# 菜单缓存
key: menus:all
value: 完整的菜单树
```

#### 9.2.2 缓存失效策略
- 用户权限变更: 删除对应用户缓存
- 角色权限变更: 删除所有相关用户缓存
- 菜单变更: 删除菜单缓存
- 定时刷新: 每天凌晨刷新缓存

## 10. 权限审计与监控

### 10.1 权限变更审计
- 记录权限分配/撤销操作
- 记录角色权限变更
- 记录用户登录和权限使用

### 10.2 权限使用监控
- 监控权限使用频率
- 检测异常权限使用
- 权限使用统计报表

## 11. 安全考虑

### 11.1 权限提升防护
- 防止用户自行提升权限
- 权限变更需要审批流程
- 敏感操作二次验证

### 11.2 数据安全
- 数据权限严格隔离
- 敏感数据加密存储
- 操作日志完整记录

## 12. 性能优化

### 12.1 权限查询优化
- 使用缓存减少数据库查询
- 权限数据预加载
- 懒加载非核心权限

### 12.2 权限验证优化
- 权限验证结果缓存
- 批量权限验证优化
- 异步权限加载

---

**文档版本**: v1.0  
**创建时间**: 2024年  
**下次更新**: 技术实现阶段