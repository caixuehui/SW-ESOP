# ESOP前端权限控制与菜单动态加载方案

## 1. 前端权限控制架构

### 1.1 整体架构设计

```mermaid
graph TB
    A[用户登录] --> B[获取用户权限]
    B --> C[权限数据缓存]
    C --> D[菜单动态生成]
    C --> E[路由权限控制]
    C --> F[按钮权限控制]
    D --> G[侧边栏菜单渲染]
    E --> H[路由守卫]
    F --> I[按钮显示/隐藏]
```

### 1.2 技术栈选择

| 技术 | 用途 | 说明 |
|------|------|------|
| **jQuery** | DOM操作 | 页面元素操作，事件处理 |
| **Bootstrap 5** | UI框架 | 响应式布局，组件样式 |
| **VXE UI** | 表格组件 | 高级表格功能，数据展示 |
| **SessionStorage** | 状态存储 | 权限状态，用户信息缓存 |
| **AJAX** | HTTP请求 | API调用，异步数据交互 |

## 2. 权限数据管理

### 2.1 权限数据结构

#### 2.1.1 用户权限信息
```typescript
interface UserPermission {
  userId: string;
  userName: string;
  roles: string[];
  permissions: string[];
  menuPermissions: MenuPermission[];
  dataScope: DataScope;
  department?: string;
}

interface MenuPermission {
  menuId: string;
  menuCode: string;
  menuName: string;
  permissionCode: string;
  operations: string[]; // ['read', 'write', 'delete']
}

enum DataScope {
  ALL = 'all',
  DEPARTMENT = 'department',
  SELF = 'self'
}
```

#### 2.1.2 菜单数据结构
```typescript
interface MenuItem {
  id: string;
  parentId?: string;
  name: string;
  code: string;
  path: string;
  component?: string;
  icon?: string;
  sort: number;
  visible: boolean;
  enabled: boolean;
  children?: MenuItem[];
  permissions?: string[];
  meta?: {
    requiresAuth?: boolean;
    keepAlive?: boolean;
    title?: string;
    breadcrumb?: boolean;
  };
}
```

### 2.2 权限状态管理

#### 2.2.1 JavaScript权限管理器
```javascript
// scripts/permission-manager.js
class PermissionManager {
  constructor() {
    this.userPermissions = null;
    this.menuPermissions = [];
    this.buttonPermissions = new Set();
    this.dataScope = 'self';
    this.loading = false;
    
    // 从SessionStorage恢复权限状态
    this.restoreFromStorage();
  }
  
  // 权限检查方法
  hasPermission(permission) {
    return this.userPermissions?.permissions?.includes(permission) || false;
  }
  
  hasAnyPermission(permissions) {
    return permissions.some(permission => 
      this.userPermissions?.permissions?.includes(permission)
    );
  }
  
  hasButtonPermission(buttonCode) {
    return this.buttonPermissions.has(buttonCode);
  }
  
  // 权限设置方法
  setUserPermissions(permissions) {
    this.userPermissions = permissions;
    this.menuPermissions = permissions.menuPermissions || [];
    this.dataScope = permissions.dataScope || 'self';
    
    // 构建按钮权限集合
    this.buttonPermissions.clear();
    permissions.permissions?.forEach(permission => {
      this.buttonPermissions.add(permission);
    });
    
    // 保存到SessionStorage
    this.saveToStorage();
  }
  
  // 清除权限信息
  clearPermissions() {
    this.userPermissions = null;
    this.menuPermissions = [];
    this.buttonPermissions.clear();
    this.dataScope = 'self';
    
    // 清除SessionStorage
    sessionStorage.removeItem('userPermissions');
  }
  
  // 保存到SessionStorage
  saveToStorage() {
    const data = {
      userPermissions: this.userPermissions,
      menuPermissions: this.menuPermissions,
      dataScope: this.dataScope
    };
    sessionStorage.setItem('userPermissions', JSON.stringify(data));
  }
  
  // 从SessionStorage恢复
  restoreFromStorage() {
    const stored = sessionStorage.getItem('userPermissions');
    if (stored) {
      const data = JSON.parse(stored);
      this.userPermissions = data.userPermissions;
      this.menuPermissions = data.menuPermissions || [];
      this.dataScope = data.dataScope || 'self';
      
      // 重建按钮权限集合
      this.buttonPermissions.clear();
      this.userPermissions?.permissions?.forEach(permission => {
        this.buttonPermissions.add(permission);
      });
    }
  }
  
  // 异步加载权限数据
  async loadPermissions() {
    this.loading = true;
    try {
      const response = await $.ajax({
        url: '/api/auth/user-permissions',
        method: 'GET',
        headers: {
          'X-Admin-User': 'admin'
        }
      });
      
      this.setUserPermissions(response);
      return response;
    } catch (error) {
      console.error('加载权限数据失败:', error);
      throw error;
    } finally {
      this.loading = false;
    }
  }
}

// 全局权限管理器实例
window.permissionManager = new PermissionManager();
```



  actions: {
    // 设置用户权限
    setUserPermissions(permissions: UserPermission) {
      this.userPermissions = permissions;
      this.menuPermissions = permissions.menuPermissions || [];
      this.dataScope = permissions.dataScope;
      
      // 构建按钮权限集合
      this.buttonPermissions.clear();
      permissions.permissions.forEach(permission => {
        this.buttonPermissions.add(permission);
      });
    },

    // 清除权限信息
    clearPermissions() {
      this.userPermissions = null;
      this.menuPermissions = [];
      this.dynamicRoutes = [];
      this.buttonPermissions.clear();
      this.dataScope = DataScope.SELF;
    },

    // 异步加载权限数据
    async loadPermissions() {
      this.loading = true;
      try {
        const response = await api.get('/api/auth/user-permissions');
        this.setUserPermissions(response.data);
        
        // 生成动态路由
        await this.generateDynamicRoutes();
        
        return response.data;
      } catch (error) {
        console.error('加载权限数据失败:', error);
        throw error;
      } finally {
        this.loading = false;
      }
    },

    // 生成动态路由
    async generateDynamicRoutes() {
      // 获取有权限的菜单
      const accessibleMenus = await this.getAccessibleMenus();
      
      // 转换菜单为路由
      this.dynamicRoutes = this.transformMenusToRoutes(accessibleMenus);
    },

    // 获取可访问的菜单
    async getAccessibleMenus(): Promise<MenuItem[]> {
      const response = await api.get('/api/menus/accessible');
      return response.data;
    },

    // 转换菜单为路由
    transformMenusToRoutes(menus: MenuItem[]): RouteRecordRaw[] {
      return menus.map(menu => ({
        path: menu.path,
        name: menu.code,
        component: () => import(`@/views/${menu.component}.vue`),
        meta: {
          title: menu.name,
          icon: menu.icon,
          requiresAuth: true,
          permissions: menu.permissions,
          ...menu.meta
        },
        children: menu.children ? this.transformMenusToRoutes(menu.children) : []
      }));
    }
  }
});
```

## 3. 菜单动态加载

### 3.1 菜单加载流程

```mermaid
sequenceDiagram
    participant A as 应用启动
    participant P as PermissionStore
    participant S as 服务端
    participant R as Router

    A->>P: 检查Token
    P->>S: 请求用户权限
    S-->>P: 返回权限数据
    P->>P: 生成动态路由
    P->>R: 添加动态路由
    R-->>A: 路由就绪
```

### 3.2 菜单组件设计

#### 3.2.1 侧边栏菜单组件
```vue
<!-- components/Layout/SidebarMenu.vue -->
<template>
  <el-menu
    :default-active="activeMenu"
    :collapse="isCollapse"
    :unique-opened="true"
    router
    class="sidebar-menu"
  >
    <menu-item
      v-for="menu in menuTree"
      :key="menu.id"
      :menu="menu"
    />
  </el-menu>
</template>

<script setup lang="ts">
import { computed } from 'vue';
import { useRoute } from 'vue-router';
import { usePermissionStore } from '@/stores/permission';
import MenuItem from './MenuItem.vue';

const route = useRoute();
const permissionStore = usePermissionStore();

// 当前激活的菜单
const activeMenu = computed(() => route.path);

// 菜单树
const menuTree = computed(() => {
  return buildMenuTree(permissionStore.menuPermissions);
});

// 构建菜单树
function buildMenuTree(menus: MenuPermission[]): MenuItem[] {
  // 过滤有权限的菜单
  const accessibleMenus = menus.filter(menu => 
    permissionStore.hasAnyPermission(menu.permissions || [])
  );
  
  // 构建树形结构
  return buildTree(accessibleMenus);
}

// 构建树形结构辅助函数
function buildTree(menus: MenuPermission[], parentId?: string): MenuItem[] {
  return menus
    .filter(menu => menu.parentId === parentId)
    .sort((a, b) => a.sort - b.sort)
    .map(menu => ({
      ...menu,
      children: buildTree(menus, menu.id)
    }));
}
</script>
```

#### 3.2.2 菜单项组件
```vue
<!-- components/Layout/MenuItem.vue -->
<template>
  <el-sub-menu
    v-if="hasChildren"
    :index="menu.path"
  >
    <template #title>
      <el-icon v-if="menu.icon">
        <component :is="menu.icon" />
      </el-icon>
      <span>{{ menu.name }}</span>
    </template>
    <menu-item
      v-for="child in menu.children"
      :key="child.id"
      :menu="child"
    />
  </el-sub-menu>
  <el-menu-item
    v-else
    :index="menu.path"
  >
    <el-icon v-if="menu.icon">
      <component :is="menu.icon" />
    </el-icon>
    <span>{{ menu.name }}</span>
  </el-menu-item>
</template>

<script setup lang="ts">
import { computed } from 'vue';

interface Props {
  menu: MenuItem;
}

const props = defineProps<Props>();

// 是否有子菜单
const hasChildren = computed(() => {
  return props.menu.children && props.menu.children.length > 0;
});
</script>
```

## 4. 路由权限控制

### 4.1 路由守卫设计

#### 4.1.1 全局前置守卫
```typescript
// router/guards.ts
import type { RouteLocationNormalized, NavigationGuardNext } from 'vue-router';
import { useAuthStore } from '@/stores/auth';
import { usePermissionStore } from '@/stores/permission';

export async function permissionGuard(
  to: RouteLocationNormalized,
  from: RouteLocationNormalized,
  next: NavigationGuardNext
): Promise<void> {
  const authStore = useAuthStore();
  const permissionStore = usePermissionStore();

  // 检查是否需要认证
  if (to.meta.requiresAuth && !authStore.isAuthenticated) {
    next({ name: 'Login', query: { redirect: to.fullPath } });
    return;
  }

  // 已认证用户处理
  if (authStore.isAuthenticated) {
    // 首次加载权限数据
    if (!permissionStore.userPermissions) {
      try {
        await permissionStore.loadPermissions();
      } catch (error) {
        // 权限加载失败，跳转到登录页
        authStore.logout();
        next({ name: 'Login' });
        return;
      }
    }

    // 检查路由权限
    if (to.meta.permissions) {
      const hasPermission = permissionStore.hasAnyPermission(to.meta.permissions);
      if (!hasPermission) {
        // 无权限，跳转到403页面
        next({ name: 'Forbidden' });
        return;
      }
    }
  }

  next();
}
```

#### 4.1.2 路由配置
```typescript
// router/index.ts
import { createRouter, createWebHistory } from 'vue-router';
import { permissionGuard } from './guards';

const router = createRouter({
  history: createWebHistory(),
  routes: [
    {
      path: '/login',
      name: 'Login',
      component: () => import('@/views/Login.vue'),
      meta: { requiresAuth: false }
    },
    {
      path: '/',
      component: () => import('@/layouts/MainLayout.vue'),
      redirect: '/dashboard',
      meta: { requiresAuth: true },
      children: [
        // 静态路由
        {
          path: 'dashboard',
          name: 'Dashboard',
          component: () => import('@/views/Dashboard.vue'),
          meta: { 
            title: '仪表板',
            icon: 'dashboard',
            permissions: ['system:dashboard:read']
          }
        },
        // 动态路由将由PermissionStore添加
      ]
    },
    {
      path: '/403',
      name: 'Forbidden',
      component: () => import('@/views/error/403.vue'),
      meta: { requiresAuth: false }
    },
    {
      path: '/:pathMatch(.*)*',
      name: 'NotFound',
      component: () => import('@/views/error/404.vue'),
      meta: { requiresAuth: false }
    }
  ]
});

// 注册全局守卫
router.beforeEach(permissionGuard);

export default router;
```

### 4.2 动态路由管理

#### 4.2.1 动态路由添加
```typescript
// utils/router-utils.ts
import type { RouteRecordRaw } from 'vue-router';

export function addDynamicRoutes(routes: RouteRecordRaw[]) {
  routes.forEach(route => {
    if (!router.hasRoute(route.name as string)) {
      router.addRoute(route);
    }
  });
}

export function removeDynamicRoutes() {
  // 获取所有动态路由
  const dynamicRoutes = router.getRoutes().filter(route => 
    route.meta?.isDynamic
  );
  
  // 移除动态路由
  dynamicRoutes.forEach(route => {
    if (route.name) {
      router.removeRoute(route.name);
    }
  });
}
```

## 5. 按钮权限控制

### 5.1 权限指令设计

#### 5.1.1 权限指令实现
```typescript
// directives/permission.ts
import type { App, DirectiveBinding } from 'vue';
import { usePermissionStore } from '@/stores/permission';

function checkPermission(el: HTMLElement, binding: DirectiveBinding) {
  const permissionStore = usePermissionStore();
  const { value } = binding;
  
  if (value && Array.isArray(value)) {
    // 多个权限，需要满足任意一个
    const hasPermission = value.some(permission => 
      permissionStore.hasPermission(permission)
    );
    
    if (!hasPermission) {
      el.parentNode?.removeChild(el);
    }
  } else if (value && typeof value === 'string') {
    // 单个权限
    if (!permissionStore.hasPermission(value)) {
      el.parentNode?.removeChild(el);
    }
  } else {
    throw new Error('权限指令需要权限字符串或数组');
  }
}

export const permissionDirective = {
  mounted(el: HTMLElement, binding: DirectiveBinding) {
    checkPermission(el, binding);
  },
  updated(el: HTMLElement, binding: DirectiveBinding) {
    checkPermission(el, binding);
  }
};

export function setupPermissionDirective(app: App) {
  app.directive('permission', permissionDirective);
}
```

#### 5.1.2 按钮权限组件
```vue
<!-- components/Permission/Button.vue -->
<template>
  <el-button
    v-if="hasPermission"
    v-bind="$attrs"
    @click="$emit('click', $event)"
  >
    <slot />
  </el-button>
</template>

<script setup lang="ts">
import { computed } from 'vue';
import { usePermissionStore } from '@/stores/permission';

interface Props {
  permission?: string | string[];
}

const props = defineProps<Props>();
const permissionStore = usePermissionStore();

// 检查