'use strict';
(function(){
    const ADMIN_HEADER = { 'X-Admin-User': 'demo-admin' };
    
    let roleTable;
    let roleModal;
    let permissionModal;
    let currentEditId = null;
    let currentPermissionRoleId = null;

    const statusMap = {
        1: { text: '启用', class: 'status-active' },
        0: { text: '禁用', class: 'status-inactive' }
    };

    function init() {
        initTable();
        bindEvents();
        loadRoles();
    }

    function initTable() {
        // 尝试使用vxe-pc-ui提供的表格组件
        if (window.VXETable && window.VXETable.grid) {
            roleTable = VXETable.grid({
                el: '#roleTable',
                height: 600,
                columns: [
                    { type: 'seq', width: 60, title: '序号' },
                    { field: 'name', title: '角色名称', minWidth: 120 },
                    { field: 'code', title: '角色编码', minWidth: 120 },
                    { 
                        field: 'status', 
                        title: '状态', 
                        width: 100,
                        slots: { default: ({ row }) => {
                            const status = statusMap[row.status];
                            return `<span class="${status.class}"><i class="bi bi-circle-fill me-1"></i>${status.text}</span>`;
                        }}
                    },
                    { field: 'userCount', title: '用户数', width: 100 },
                    { field: 'createTime', title: '创建时间', width: 180 },
                    { 
                        title: '操作', 
                        width: 200,
                        fixed: 'right',
                        slots: { default: ({ row }) => {
                            return `
                                <div class="btn-group btn-group-sm">
                                    <button class="btn btn-outline-primary btn-edit" data-id="${row.id}">
                                        <i class="bi bi-pencil"></i>
                                    </button>
                                <button class="btn btn-outline-success btn-permissions" data-id="${row.id}">
                                    <i class="bi bi-key-fill"></i>
                                </button>
                                <button class="btn btn-outline-info btn-users" data-id="${row.id}">
                                    <i class="bi bi-people"></i>
                                </button>
                                <button class="btn btn-outline-danger btn-delete" data-id="${row.id}">
                                    <i class="bi bi-trash"></i>
                                </button>
                            </div>
                        `;
                    }}
                }
            ],
            data: []
        });
        } else {
            // VXETable不可用时的备用方案
            console.warn('VXETable not available, using fallback table implementation');
            
            // 创建简单的表格结构
            const tableContainer = $('#roleTable');
            tableContainer.html(`
                <table class="table table-striped table-hover">
                    <thead>
                        <tr>
                            <th width="60">序号</th>
                            <th>角色名称</th>
                            <th>角色编码</th>
                            <th width="100">状态</th>
                            <th width="100">用户数</th>
                            <th width="180">创建时间</th>
                            <th width="200">操作</th>
                        </tr>
                    </thead>
                    <tbody></tbody>
                </table>
            `);
            
            // 简单的表格对象，提供必要的方法
            roleTable = {
                loadData: function(data) {
                    const tbody = tableContainer.find('tbody');
                    tbody.empty();
                    
                    data.forEach((item, index) => {
                        const status = statusMap[item.status];
                        const row = `
                            <tr>
                                <td>${index + 1}</td>
                                <td>${item.name || ''}</td>
                                <td>${item.code || ''}</td>
                                <td><span class="${status.class}"><i class="bi bi-circle-fill me-1"></i>${status.text}</span></td>
                                <td>${item.userCount || 0}</td>
                                <td>${item.createTime || ''}</td>
                                <td>
                                    <div class="btn-group btn-group-sm">
                                        <button class="btn btn-outline-primary btn-edit" data-id="${item.id}">
                                            <i class="bi bi-pencil"></i>
                                        </button>
                                        <button class="btn btn-outline-success btn-permissions" data-id="${item.id}">
                                            <i class="bi bi-key-fill"></i>
                                        </button>
                                        <button class="btn btn-outline-info btn-users" data-id="${item.id}">
                                            <i class="bi bi-people"></i>
                                        </button>
                                        <button class="btn btn-outline-danger btn-delete" data-id="${item.id}">
                                            <i class="bi bi-trash"></i>
                                        </button>
                                    </div>
                                </td>
                            </tr>
                        `;
                        tbody.append(row);
                    });
                }
            };
        }
    }

    function bindEvents() {
        $('#btnAddRole').click(showAddModal);
        $('#btnSearch').click(searchRoles);
        $('#searchInput').on('keypress', e => {
            if (e.key === 'Enter') searchRoles();
        });
        $('#btnRefresh').click(loadRoles);
        $('#btnSaveRole').click(saveRole);
        $('#btnSavePermissions').click(savePermissions);

        $(document).on('click', '.btn-edit', function() {
            const roleId = $(this).data('id');
            showEditModal(roleId);
        });

        $(document).on('click', '.btn-permissions', function() {
            const roleId = $(this).data('id');
            showPermissionModal(roleId);
        });

        $(document).on('click', '.btn-users', function() {
            const roleId = $(this).data('id');
            showRoleUsers(roleId);
        });

        $(document).on('click', '.btn-delete', function() {
            const roleId = $(this).data('id');
            deleteRole(roleId);
        });

        roleModal = new bootstrap.Modal(document.getElementById('roleModal'));
        permissionModal = new bootstrap.Modal(document.getElementById('permissionModal'));
    }

    async function loadRoles() {
        try {
            const response = await fetch('/api/Role', {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });
            
            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    roleTable.loadData(result.data || []);
                } else {
                    showError(result.message || '加载角色列表失败');
                }
            } else {
                showError('网络请求失败');
            }
        } catch (error) {
            showError('加载角色列表时发生错误: ' + error.message);
        }
    }

    function showAddModal() {
        currentEditId = null;
        $('#modalTitle').text('新增角色');
        $('#roleForm')[0].reset();
        roleModal.show();
    }

    async function showEditModal(roleId) {
        try {
            const response = await fetch(`/api/Role/${roleId}`, {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });
            
            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    const role = result.data;
                    currentEditId = roleId;
                    $('#modalTitle').text('编辑角色');
                    
                    const form = $('#roleForm')[0];
                    form.name.value = role.name || '';
                    form.code.value = role.code || '';
                    form.status.value = role.status || 1;
                    form.remark.value = role.remark || '';
                    
                    roleModal.show();
                } else {
                    showError(result.message || '获取角色信息失败');
                }
            }
        } catch (error) {
            showError('获取角色信息时发生错误: ' + error.message);
        }
    }

    async function saveRole() {
        const form = $('#roleForm')[0];
        if (!form.checkValidity()) {
            form.reportValidity();
            return;
        }

        const formData = new FormData(form);
        const roleData = Object.fromEntries(formData);

        try {
            const url = currentEditId ? `/api/Role/${currentEditId}` : '/api/Role';
            const method = currentEditId ? 'PUT' : 'POST';

            const response = await fetch(url, {
                method: method,
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' },
                body: JSON.stringify(roleData)
            });

            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    roleModal.hide();
                    showSuccess(currentEditId ? '角色更新成功' : '角色创建成功');
                    loadRoles();
                } else {
                    showError(result.message || '保存失败');
                }
            } else {
                showError('网络请求失败');
            }
        } catch (error) {
            showError('保存角色时发生错误: ' + error.message);
        }
    }

    async function showPermissionModal(roleId) {
        currentPermissionRoleId = roleId;
        
        try {
            // 获取角色当前权限
            const roleResponse = await fetch(`/api/Role/${roleId}/permissions`, {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });
            
            // 获取所有权限树
            const permissionsResponse = await fetch('/api/Permission/tree', {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });

            if (roleResponse.ok && permissionsResponse.ok) {
                const roleResult = await roleResponse.json();
                const permissionsResult = await permissionsResponse.json();
                
                if (roleResult.success && permissionsResult.success) {
                    const currentPermissions = roleResult.data || [];
                    const permissionTree = permissionsResult.data || [];
                    
                    renderPermissionTree(permissionTree, currentPermissions);
                    permissionModal.show();
                } else {
                    showError('获取权限数据失败');
                }
            }
        } catch (error) {
            showError('获取权限数据时发生错误: ' + error.message);
        }
    }

    function renderPermissionTree(permissionTree, currentPermissions) {
        const container = $('#permissionTree');
        container.empty();
        
        function buildTreeHtml(items, level = 0) {
            let html = '';
            items.forEach(item => {
                const isChecked = currentPermissions.some(p => p.id === item.id);
                const hasChildren = item.children && item.children.length > 0;
                
                html += `
                    <div class="permission-item" style="margin-left: ${level * 20}px;">
                        <div class="form-check">
                            <input class="form-check-input permission-checkbox" type="checkbox" 
                                   value="${item.id}" ${isChecked ? 'checked' : ''}>
                            <label class="form-check-label">
                                <i class="bi ${item.icon || 'bi-file-earmark'} me-1"></i>
                                ${item.name}
                                <small class="text-muted ms-2">${item.code || ''}</small>
                            </label>
                        </div>
                        ${hasChildren ? buildTreeHtml(item.children, level + 1) : ''}
                    </div>
                `;
            });
            return html;
        }
        
        container.html(buildTreeHtml(permissionTree));
    }

    async function savePermissions() {
        const checkedPermissions = [];
        $('.permission-checkbox:checked').each(function() {
            checkedPermissions.push($(this).val());
        });

        try {
            const response = await fetch(`/api/Role/${currentPermissionRoleId}/permissions`, {
                method: 'POST',
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' },
                body: JSON.stringify({ permissionIds: checkedPermissions })
            });

            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    permissionModal.hide();
                    showSuccess('权限分配成功');
                } else {
                    showError(result.message || '权限分配失败');
                }
            }
        } catch (error) {
            showError('保存权限时发生错误: ' + error.message);
        }
    }

    function showRoleUsers(roleId) {
        // 显示角色下的用户列表
        alert('角色用户管理功能将在后续版本中实现');
    }

    async function deleteRole(roleId) {
        if (!confirm('确定要删除该角色吗？此操作不可恢复。')) {
            return;
        }

        try {
            const response = await fetch(`/api/Role/${roleId}`, {
                method: 'DELETE',
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });

            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    showSuccess('角色删除成功');
                    loadRoles();
                } else {
                    showError(result.message || '删除失败');
                }
            }
        } catch (error) {
            showError('删除角色时发生错误: ' + error.message);
        }
    }

    function searchRoles() {
        const keyword = $('#searchInput').val().trim();
        // 这里可以实现搜索功能
        loadRoles();
    }

    function showSuccess(message) {
        alert(message);
    }

    function showError(message) {
        alert('错误: ' + message);
    }

    // 页面加载完成后初始化
    document.addEventListener('DOMContentLoaded', init);
})();