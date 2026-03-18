'use strict';
(function(){
    const ADMIN_HEADER = { 'X-Admin-User': 'demo-admin' };
    
    let permissionTable;
    let permissionModal;
    let currentEditId = null;

    const statusMap = {
        1: { text: '启用', class: 'status-active' },
        0: { text: '禁用', class: 'status-inactive' }
    };

    const typeMap = {
        1: { text: '菜单权限', class: 'type-menu' },
        2: { text: '按钮权限', class: 'type-button' },
        3: { text: 'API权限', class: 'type-api' }
    };

    function init() {
        initTable();
        bindEvents();
        loadPermissions();
        loadParentPermissions();
    }

    function initTable() {
        permissionTable = new VxeTable({
            el: '#permissionTable',
            height: 600,
            columns: [
                { type: 'seq', width: 60, title: '序号' },
                { 
                    field: 'name', 
                    title: '权限名称', 
                    minWidth: 150,
                    slots: { default: ({ row }) => {
                        const icon = row.icon ? `<i class="${row.icon} me-1"></i>` : '';
                        return `${icon}${row.name}`;
                    }}
                },
                { field: 'code', title: '权限编码', minWidth: 150 },
                { 
                    field: 'type', 
                    title: '类型', 
                    width: 120,
                    slots: { default: ({ row }) => {
                        const type = typeMap[row.type];
                        return `<span class="permission-type ${type.class}">${type.text}</span>`;
                    }}
                },
                { field: 'path', title: '路径/URL', minWidth: 200 },
                { 
                    field: 'status', 
                    title: '状态', 
                    width: 100,
                    slots: { default: ({ row }) => {
                        const status = statusMap[row.status];
                        return `<span class="${status.class}"><i class="bi bi-circle-fill me-1"></i>${status.text}</span>`;
                    }}
                },
                { field: 'sort', title: '排序', width: 80 },
                { field: 'createTime', title: '创建时间', width: 180 },
                { 
                    title: '操作', 
                    width: 150,
                    fixed: 'right',
                    slots: { default: ({ row }) => {
                        return `
                            <div class="btn-group btn-group-sm">
                                <button class="btn btn-outline-primary btn-edit" data-id="${row.id}">
                                    <i class="bi bi-pencil"></i>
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
    }

    function bindEvents() {
        $('#btnAddPermission').click(showAddModal);
        $('#btnSearch').click(searchPermissions);
        $('#searchInput').on('keypress', e => {
            if (e.key === 'Enter') searchPermissions();
        });
        $('#btnRefresh').click(loadPermissions);
        $('#btnSavePermission').click(savePermission);

        $(document).on('click', '.btn-edit', function() {
            const permissionId = $(this).data('id');
            showEditModal(permissionId);
        });

        $(document).on('click', '.btn-delete', function() {
            const permissionId = $(this).data('id');
            deletePermission(permissionId);
        });

        permissionModal = new bootstrap.Modal(document.getElementById('permissionModal'));
    }

    async function loadPermissions() {
        try {
            const response = await fetch('/api/Permission', {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });
            
            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    permissionTable.loadData(result.data || []);
                } else {
                    showError(result.message || '加载权限列表失败');
                }
            } else {
                showError('网络请求失败');
            }
        } catch (error) {
            showError('加载权限列表时发生错误: ' + error.message);
        }
    }

    async function loadParentPermissions() {
        try {
            const response = await fetch('/api/Permission/tree', {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });
            
            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    const permissions = result.data || [];
                    const parentSelect = $('select[name="parentId"]');
                    parentSelect.empty().append('<option value="">无父级权限</option>');
                    
                    function buildOptions(items, level = 0) {
                        items.forEach(item => {
                            const prefix = '&nbsp;'.repeat(level * 4);
                            parentSelect.append(`<option value="${item.id}">${prefix}${item.name}</option>`);
                            if (item.children && item.children.length > 0) {
                                buildOptions(item.children, level + 1);
                            }
                        });
                    }
                    
                    buildOptions(permissions);
                }
            }
        } catch (error) {
            console.error('加载父级权限失败:', error);
        }
    }

    function showAddModal() {
        currentEditId = null;
        $('#modalTitle').text('新增权限');
        $('#permissionForm')[0].reset();
        permissionModal.show();
    }

    async function showEditModal(permissionId) {
        try {
            const response = await fetch(`/api/Permission/${permissionId}`, {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });
            
            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    const permission = result.data;
                    currentEditId = permissionId;
                    $('#modalTitle').text('编辑权限');
                    
                    const form = $('#permissionForm')[0];
                    form.name.value = permission.name || '';
                    form.code.value = permission.code || '';
                    form.type.value = permission.type || '';
                    form.parentId.value = permission.parentId || '';
                    form.status.value = permission.status || 1;
                    form.icon.value = permission.icon || '';
                    form.path.value = permission.path || '';
                    form.sort.value = permission.sort || 0;
                    form.remark.value = permission.remark || '';
                    
                    permissionModal.show();
                } else {
                    showError(result.message || '获取权限信息失败');
                }
            }
        } catch (error) {
            showError('获取权限信息时发生错误: ' + error.message);
        }
    }

    async function savePermission() {
        const form = $('#permissionForm')[0];
        if (!form.checkValidity()) {
            form.reportValidity();
            return;
        }

        const formData = new FormData(form);
        const permissionData = Object.fromEntries(formData);
        
        // 转换数据类型
        permissionData.type = parseInt(permissionData.type);
        permissionData.status = parseInt(permissionData.status);
        permissionData.sort = parseInt(permissionData.sort);
        permissionData.parentId = permissionData.parentId || null;

        try {
            const url = currentEditId ? `/api/Permission/${currentEditId}` : '/api/Permission';
            const method = currentEditId ? 'PUT' : 'POST';

            const response = await fetch(url, {
                method: method,
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' },
                body: JSON.stringify(permissionData)
            });

            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    permissionModal.hide();
                    showSuccess(currentEditId ? '权限更新成功' : '权限创建成功');
                    loadPermissions();
                    loadParentPermissions();
                } else {
                    showError(result.message || '保存失败');
                }
            } else {
                showError('网络请求失败');
            }
        } catch (error) {
            showError('保存权限时发生错误: ' + error.message);
        }
    }

    async function deletePermission(permissionId) {
        if (!confirm('确定要删除该权限吗？此操作不可恢复。')) {
            return;
        }

        try {
            const response = await fetch(`/api/Permission/${permissionId}`, {
                method: 'DELETE',
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });

            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    showSuccess('权限删除成功');
                    loadPermissions();
                    loadParentPermissions();
                } else {
                    showError(result.message || '删除失败');
                }
            }
        } catch (error) {
            showError('删除权限时发生错误: ' + error.message);
        }
    }

    function searchPermissions() {
        const keyword = $('#searchInput').val().trim();
        // 这里可以实现搜索功能
        loadPermissions();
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