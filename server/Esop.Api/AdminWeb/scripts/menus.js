'use strict';
(function(){
    const ADMIN_HEADER = { 'X-Admin-User': 'demo-admin' };
    
    let menuTable;
    let menuModal;
    let currentEditId = null;

    const statusMap = {
        1: { text: '启用', class: 'status-active' },
        0: { text: '禁用', class: 'status-inactive' }
    };

    const typeMap = {
        1: { text: '目录', class: 'text-primary' },
        2: { text: '菜单', class: 'text-success' },
        3: { text: '按钮', class: 'text-info' }
    };

    function init() {
        initTable();
        bindEvents();
        loadMenus();
        loadParentMenus();
    }

    function initTable() {
        // 尝试使用vxe-pc-ui提供的表格组件
        if (window.VXETable && window.VXETable.grid) {
            menuTable = VXETable.grid({
                el: '#menuTable',
                height: 600,
                columns: [
                    { type: 'seq', width: 60, title: '序号' },
                    { 
                        field: 'name', 
                        title: '菜单名称', 
                        minWidth: 200,
                        slots: { default: ({ row }) => {
                            const icon = row.icon ? `<i class="${row.icon} me-1"></i>` : '';
                            const levelClass = `menu-level-${row.level || 1}`;
                            return `<span class="${levelClass}">${icon}${row.name}</span>`;
                        }}
                    },
                    { field: 'code', title: '菜单编码', minWidth: 150 },
                    { field: 'path', title: '菜单路径', minWidth: 200 },
                    { 
                        field: 'type', 
                        title: '类型', 
                        width: 80,
                        slots: { default: ({ row }) => {
                            const type = typeMap[row.type];
                        return `<span class="${type.class}">${type.text}</span>`;
                    }}
                },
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
        } else {
            // 备用方案：使用简单的HTML表格
            console.warn('VXETable not available, using fallback table implementation');
            const tableElement = document.getElementById('menuTable');
            if (tableElement) {
                tableElement.innerHTML = `
                    <table class="table table-striped table-hover">
                        <thead>
                            <tr>
                                <th width="60">序号</th>
                                <th>菜单名称</th>
                                <th>菜单编码</th>
                                <th>菜单路径</th>
                                <th width="80">类型</th>
                                <th width="100">状态</th>
                                <th width="80">排序</th>
                                <th width="180">创建时间</th>
                                <th width="150">操作</th>
                            </tr>
                        </thead>
                        <tbody id="menuTableBody">
                        </tbody>
                    </table>
                `;
            }
            
            menuTable = {
                loadData: function(data) {
                    const tbody = document.getElementById('menuTableBody');
                    if (tbody && data) {
                        tbody.innerHTML = data.map((item, index) => `
                            <tr>
                                <td>${index + 1}</td>
                                <td>
                                    ${item.icon ? `<i class="${item.icon} me-1"></i>` : ''}
                                    <span class="menu-level-${item.level || 1}">${item.name}</span>
                                </td>
                                <td>${item.code || ''}</td>
                                <td>${item.path || ''}</td>
                                <td>
                                    <span class="${typeMap[item.type]?.class || ''}">
                                        ${typeMap[item.type]?.text || ''}
                                    </span>
                                </td>
                                <td>
                                    <span class="${statusMap[item.status]?.class || ''}">
                                        <i class="bi bi-circle-fill me-1"></i>
                                        ${statusMap[item.status]?.text || ''}
                                    </span>
                                </td>
                                <td>${item.sort || ''}</td>
                                <td>${item.createTime || ''}</td>
                                <td>
                                    <div class="btn-group btn-group-sm">
                                        <button class="btn btn-outline-primary btn-edit" data-id="${item.id}">
                                            <i class="bi bi-pencil"></i>
                                        </button>
                                        <button class="btn btn-outline-danger btn-delete" data-id="${item.id}">
                                            <i class="bi bi-trash"></i>
                                        </button>
                                    </div>
                                </td>
                            </tr>
                        `).join('');
                    }
                }
            };
        }
    }

    function bindEvents() {
        $('#btnAddMenu').click(showAddModal);
        $('#btnSearch').click(searchMenus);
        $('#searchInput').on('keypress', e => {
            if (e.key === 'Enter') searchMenus();
        });
        $('#btnRefresh').click(loadMenus);
        $('#btnSaveMenu').click(saveMenu);

        $(document).on('click', '.btn-edit', function() {
            const menuId = $(this).data('id');
            showEditModal(menuId);
        });

        $(document).on('click', '.btn-delete', function() {
            const menuId = $(this).data('id');
            deleteMenu(menuId);
        });

        menuModal = new bootstrap.Modal(document.getElementById('menuModal'));
    }

    async function loadMenus() {
        try {
            const response = await fetch('/api/Menu', {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });
            
            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    menuTable.loadData(result.data || []);
                } else {
                    showError(result.message || '加载菜单列表失败');
                }
            } else {
                showError('网络请求失败');
            }
        } catch (error) {
            showError('加载菜单列表时发生错误: ' + error.message);
        }
    }

    async function loadParentMenus() {
        try {
            const response = await fetch('/api/Menu/tree', {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });
            
            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    const menus = result.data || [];
                    const parentSelect = $('select[name="parentId"]');
                    parentSelect.empty().append('<option value="">无父级菜单</option>');
                    
                    function buildOptions(items, level = 0) {
                        items.forEach(item => {
                            const prefix = '&nbsp;'.repeat(level * 4);
                            parentSelect.append(`<option value="${item.id}">${prefix}${item.name}</option>`);
                            if (item.children && item.children.length > 0) {
                                buildOptions(item.children, level + 1);
                            }
                        });
                    }
                    
                    buildOptions(menus);
                }
            }
        } catch (error) {
            console.error('加载父级菜单失败:', error);
        }
    }

    function showAddModal() {
        currentEditId = null;
        $('#modalTitle').text('新增菜单');
        $('#menuForm')[0].reset();
        menuModal.show();
    }

    async function showEditModal(menuId) {
        try {
            const response = await fetch(`/api/Menu/${menuId}`, {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });
            
            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    const menu = result.data;
                    currentEditId = menuId;
                    $('#modalTitle').text('编辑菜单');
                    
                    const form = $('#menuForm')[0];
                    form.name.value = menu.name || '';
                    form.code.value = menu.code || '';
                    form.parentId.value = menu.parentId || '';
                    form.path.value = menu.path || '';
                    form.icon.value = menu.icon || '';
                    form.component.value = menu.component || '';
                    form.type.value = menu.type || 1;
                    form.status.value = menu.status || 1;
                    form.sort.value = menu.sort || 0;
                    form.remark.value = menu.remark || '';
                    
                    menuModal.show();
                } else {
                    showError(result.message || '获取菜单信息失败');
                }
            }
        } catch (error) {
            showError('获取菜单信息时发生错误: ' + error.message);
        }
    }

    async function saveMenu() {
        const form = $('#menuForm')[0];
        if (!form.checkValidity()) {
            form.reportValidity();
            return;
        }

        const formData = new FormData(form);
        const menuData = Object.fromEntries(formData);
        
        // 转换数据类型
        menuData.type = parseInt(menuData.type);
        menuData.status = parseInt(menuData.status);
        menuData.sort = parseInt(menuData.sort);
        menuData.parentId = menuData.parentId || null;

        try {
            const url = currentEditId ? `/api/Menu/${currentEditId}` : '/api/Menu';
            const method = currentEditId ? 'PUT' : 'POST';

            const response = await fetch(url, {
                method: method,
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' },
                body: JSON.stringify(menuData)
            });

            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    menuModal.hide();
                    showSuccess(currentEditId ? '菜单更新成功' : '菜单创建成功');
                    loadMenus();
                    loadParentMenus();
                } else {
                    showError(result.message || '保存失败');
                }
            } else {
                showError('网络请求失败');
            }
        } catch (error) {
            showError('保存菜单时发生错误: ' + error.message);
        }
    }

    async function deleteMenu(menuId) {
        if (!confirm('确定要删除该菜单吗？此操作不可恢复。')) {
            return;
        }

        try {
            const response = await fetch(`/api/Menu/${menuId}`, {
                method: 'DELETE',
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });

            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    showSuccess('菜单删除成功');
                    loadMenus();
                    loadParentMenus();
                } else {
                    showError(result.message || '删除失败');
                }
            }
        } catch (error) {
            showError('删除菜单时发生错误: ' + error.message);
        }
    }

    function searchMenus() {
        const keyword = $('#searchInput').val().trim();
        // 这里可以实现搜索功能
        loadMenus();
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