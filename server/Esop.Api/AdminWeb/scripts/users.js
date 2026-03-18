'use strict';
(function(){
    const ADMIN_HEADER = { 'X-Admin-User': 'demo-admin' };
    
    let userTable;
    let userModal;
    let currentEditId = null;

    const statusMap = {
        1: { text: '启用', class: 'status-active' },
        0: { text: '禁用', class: 'status-inactive' },
        2: { text: '锁定', class: 'status-locked' }
    };

    function init() {
        initTable();
        bindEvents();
        loadUsers();
        loadDepartments();
    }

    function initTable() {
        // 尝试使用vxe-pc-ui提供的表格组件
        if (window.VXETable && window.VXETable.grid) {
            userTable = VXETable.grid({
                el: '#userTable',
                height: 600,
                columns: [
                    { type: 'seq', width: 60, title: '序号' },
                    { field: 'username', title: '用户名', minWidth: 120 },
                    { field: 'fullName', title: '姓名', minWidth: 100 },
                    { field: 'email', title: '邮箱', minWidth: 150 },
                    { field: 'phone', title: '手机号', minWidth: 120 },
                    { field: 'departmentName', title: '部门', minWidth: 120 },
                    { 
                        field: 'status', 
                        title: '状态', 
                        width: 100,
                        slots: { default: ({ row }) => {
                            const status = statusMap[row.status];
                            return `<span class="${status.class}"><i class="bi bi-circle-fill me-1"></i>${status.text}</span>`;
                        }}
                    },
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
                                    <button class="btn btn-outline-warning btn-reset-pwd" data-id="${row.id}">
                                        <i class="bi bi-key"></i>
                                    </button>
                                    <button class="btn btn-outline-info btn-roles" data-id="${row.id}">
                                        <i class="bi bi-shield-check"></i>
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
             // 备用方案：使用简单的表格实现
             console.warn('VXETable not available, using simple table implementation');
             // 初始化一个空的表格，后续通过loadData函数填充数据
             userTable = {
                 reloadData: function(data) {
                     const tbody = $('#userTable tbody');
                     tbody.empty();
                     data.forEach((row, index) => {
                         const status = statusMap[row.status];
                         const tr = $(`
                             <tr>
                                 <td>${index + 1}</td>
                                 <td>${row.username}</td>
                                 <td>${row.fullName}</td>
                                 <td>${row.email}</td>
                                 <td>${row.phone}</td>
                                 <td>${row.departmentName}</td>
                                 <td><span class="${status.class}"><i class="bi bi-circle-fill me-1"></i>${status.text}</span></td>
                                 <td>${row.createTime}</td>
                                 <td>
                                     <div class="btn-group btn-group-sm">
                                         <button class="btn btn-outline-primary btn-edit" data-id="${row.id}">
                                             <i class="bi bi-pencil"></i>
                                         </button>
                                         <button class="btn btn-outline-warning btn-reset-pwd" data-id="${row.id}">
                                             <i class="bi bi-key"></i>
                                         </button>
                                         <button class="btn btn-outline-info btn-roles" data-id="${row.id}">
                                             <i class="bi bi-shield-check"></i>
                                         </button>
                                         <button class="btn btn-outline-danger btn-delete" data-id="${row.id}">
                                             <i class="bi bi-trash"></i>
                                         </button>
                                     </div>
                                 </td>
                             </tr>
                         `);
                         tbody.append(tr);
                     });
                 }
             };
         }
    }

    function bindEvents() {
        $('#btnAddUser').click(showAddModal);
        $('#btnSearch').click(searchUsers);
        $('#searchInput').on('keypress', e => {
            if (e.key === 'Enter') searchUsers();
        });
        $('#btnRefresh').click(loadUsers);
        $('#btnSaveUser').click(saveUser);

        $(document).on('click', '.btn-edit', function() {
            const userId = $(this).data('id');
            showEditModal(userId);
        });

        $(document).on('click', '.btn-reset-pwd', function() {
            const userId = $(this).data('id');
            resetPassword(userId);
        });

        $(document).on('click', '.btn-roles', function() {
            const userId = $(this).data('id');
            assignRoles(userId);
        });

        $(document).on('click', '.btn-delete', function() {
            const userId = $(this).data('id');
            deleteUser(userId);
        });

        userModal = new bootstrap.Modal(document.getElementById('userModal'));
    }

    async function loadUsers() {
        try {
            const response = await fetch('/api/User', {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });
            
            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    // 修复：使用result.data.items而不是result.data
                    const userList = result.data?.items || [];
                    // 检查userTable是否有loadData方法（VXETable）或reloadData方法（备用方案）
                    if (userTable && userTable.loadData) {
                        userTable.loadData(userList);
                    } else if (userTable && userTable.reloadData) {
                        userTable.reloadData(userList);
                    } else {
                        console.error('userTable没有可用的数据加载方法');
                        showError('表格初始化失败，无法加载数据');
                    }
                } else {
                    showError(result.message || '加载用户列表失败');
                }
            } else {
                showError('网络请求失败');
            }
        } catch (error) {
            showError('加载用户列表时发生错误: ' + error.message);
        }
    }

    async function loadDepartments() {
        try {
            const response = await fetch('/api/Department', {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });
            
            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    const select = $('select[name="departmentId"]');
                    select.empty().append('<option value="">请选择部门</option>');
                    // 修复：使用result.data.items而不是result.data
                    const departments = result.data?.items || [];
                    departments.forEach(dept => {
                        select.append(`<option value="${dept.id}">${dept.departmentName}</option>`);
                    });
                }
            }
        } catch (error) {
            console.error('加载部门列表失败:', error);
        }
    }

    function showAddModal() {
        currentEditId = null;
        $('#modalTitle').text('新增用户');
        $('#userForm')[0].reset();
        userModal.show();
    }

    async function showEditModal(userId) {
        try {
            const response = await fetch(`/api/User/${userId}`, {
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });
            
            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    const user = result.data;
                    currentEditId = userId;
                    $('#modalTitle').text('编辑用户');
                    
                    const form = $('#userForm')[0];
                    form.username.value = user.username || '';
                    form.fullName.value = user.fullName || '';
                    form.email.value = user.email || '';
                    form.phone.value = user.phone || '';
                    form.departmentId.value = user.departmentId || '';
                    form.status.value = user.status || 1;
                    form.remark.value = user.remark || '';
                    
                    userModal.show();
                } else {
                    showError(result.message || '获取用户信息失败');
                }
            }
        } catch (error) {
            showError('获取用户信息时发生错误: ' + error.message);
        }
    }

    async function saveUser() {
        const form = $('#userForm')[0];
        
        // 先手动检查手机号格式，避免HTML5验证的兼容性问题
        const phoneInput = $('input[name="phone"]');
        const phoneValue = phoneInput.val().trim();
        if (phoneValue) {
            // 使用更宽松的正则表达式，确保11位手机号能通过验证
            if (!/^1[3-9]\d{9}$/.test(phoneValue)) {
                showError('请输入正确的手机号码格式（11位数字）');
                phoneInput.focus();
                return;
            }
        }
        
        // 临时禁用HTML5的pattern验证，因为它可能与我们的JS验证冲突
        phoneInput.removeAttr('pattern');
        
        if (!form.checkValidity()) {
            form.reportValidity();
            // 恢复pattern属性
            phoneInput.attr('pattern', '1[3-9]\\d{9}');
            return;
        }
        
        // 恢复pattern属性
        phoneInput.attr('pattern', '1[3-9]\\d{9}');

        const formData = new FormData(form);
        const formEntries = Object.fromEntries(formData);
        
        // 构建用户数据对象，将前端字段名映射到后端CreateUserDto的格式
        const userData = {
            UserName: formEntries.username,                 // 用户名（必填）
            RealName: formEntries.fullName || formEntries.username || 'User',  // 确保RealName非空（数据库必填）
            Email: formEntries.email || '',                 // 邮箱
            PhoneNumber: formEntries.phone || '',           // 手机号
            DepartmentId: formEntries.departmentId === '' ? null : formEntries.departmentId,
            Password: '123456',                             // 默认密码，CreateUserDto必需
            Remark: formEntries.remark || ''
        };
        
        // 直接发送userData对象，不需要包装在dto字段中
        try {
            const url = currentEditId ? `/api/User/${currentEditId}` : '/api/User';
            const method = currentEditId ? 'PUT' : 'POST';
            
            // 对于更新操作，需要添加IsEnabled字段
            if (currentEditId) {
                userData.IsEnabled = formEntries.status === '1';
            }

            const response = await fetch(url, {
                method: method,
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' },
                body: JSON.stringify(userData)
            });

            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    userModal.hide();
                    showSuccess(currentEditId ? '用户更新成功' : '用户创建成功');
                    loadUsers();
                } else {
                    showError(result.message || '保存失败');
                }
            } else {
                showError('网络请求失败');
            }
        } catch (error) {
            showError('保存用户时发生错误: ' + error.message);
        }
    }

    async function resetPassword(userId) {
        if (!confirm('确定要重置该用户的密码吗？密码将重置为默认密码。')) {
            return;
        }

        try {
            const response = await fetch(`/api/User/${userId}/reset-password`, {
                method: 'POST',
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });

            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    showSuccess('密码重置成功');
                } else {
                    showError(result.message || '密码重置失败');
                }
            }
        } catch (error) {
            showError('重置密码时发生错误: ' + error.message);
        }
    }

    function assignRoles(userId) {
        // 角色分配功能将在角色管理页面实现
        alert('角色分配功能将在后续版本中实现');
    }

    async function deleteUser(userId) {
        if (!confirm('确定要删除该用户吗？此操作不可恢复。')) {
            return;
        }

        try {
            const response = await fetch(`/api/User/${userId}`, {
                method: 'DELETE',
                headers: { ...ADMIN_HEADER, 'Content-Type': 'application/json' }
            });

            if (response.ok) {
                const result = await response.json();
                if (result.success) {
                    showSuccess('用户删除成功');
                    loadUsers();
                } else {
                    showError(result.message || '删除失败');
                }
            }
        } catch (error) {
            showError('删除用户时发生错误: ' + error.message);
        }
    }

    function searchUsers() {
        const keyword = $('#searchInput').val().trim();
        // 这里可以实现搜索功能
        loadUsers();
    }

    function showSuccess(message) {
        // 使用Bootstrap的toast或alert显示成功消息
        alert(message);
    }

    function showError(message) {
        alert('错误: ' + message);
    }

    // 页面加载完成后初始化
    document.addEventListener('DOMContentLoaded', init);
})();