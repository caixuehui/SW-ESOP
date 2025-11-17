// 同步作业管理页面脚本
const API_BASE = '/api/admin/syncjobs';
const DEFAULT_HEADERS = {
    'Content-Type': 'application/json',
    'Accept': 'application/json'
};

// 状态管理
const state = {
    currentPage: 1,
    pageSize: 20,
    totalCount: 0,
    totalPages: 0,
    searchParams: {}
};

// DOM元素引用
const elements = {
    searchForm: document.getElementById('searchForm'),
    tableBody: document.getElementById('tableBody'),
    loadingOverlay: document.querySelector('.loading-overlay'),
    pagerInfo: document.getElementById('pagerInfo'),
    pageSize: document.getElementById('pageSize'),
    pagination: document.getElementById('pagination'),
    retryBatchBtn: document.getElementById('retryBatchBtn'),
    resetBtn: document.getElementById('resetBtn')
};

// 初始化页面
function init() {
    initDatePickers();
    bindEvents();
    loadData();
    scheduleHeightAdjust();
}

// 初始化日期选择器
function initDatePickers() {
    flatpickr('.flatpickr', {
        enableTime: true,
        dateFormat: 'Y-m-d H:i',
        locale: 'zh',
        time_24hr: true
    });
}

// 绑定事件
function bindEvents() {
    elements.searchForm.addEventListener('submit', function(e) {
        e.preventDefault();
        state.currentPage = 1;
        loadData();
    });

    elements.resetBtn.addEventListener('click', function() {
        elements.searchForm.reset();
        state.currentPage = 1;
        state.searchParams = {};
        loadData();
    });

    elements.pageSize.addEventListener('change', function() {
        state.pageSize = parseInt(this.value);
        state.currentPage = 1;
        loadData();
    });

    elements.pagination.addEventListener('click', function(e) {
        e.preventDefault();
        if (e.target.tagName === 'A') {
            const pageAction = e.target.getAttribute('data-page');
            handlePageChange(pageAction);
        }
    });

    elements.retryBatchBtn.addEventListener('click', handleBatchRetry);

    // 窗口大小调整时重新计算表格高度
    window.addEventListener('resize', adjustTableHeight);
}

// 处理分页变化
function handlePageChange(action) {
    switch (action) {
        case 'first':
            state.currentPage = 1;
            break;
        case 'prev':
            state.currentPage = Math.max(1, state.currentPage - 1);
            break;
        case 'next':
            state.currentPage = Math.min(state.totalPages, state.currentPage + 1);
            break;
        case 'last':
            state.currentPage = state.totalPages;
            break;
        default:
            state.currentPage = parseInt(action);
    }
    loadData();
}

// 构建查询参数
function buildQuery() {
    const formData = new FormData(elements.searchForm);
    const params = {
        page: state.currentPage,
        pageSize: state.pageSize
    };

    // 添加筛选条件
    const deviceCode = document.getElementById('deviceCode').value.trim();
    const equipmentNumber = document.getElementById('equipmentNumber').value.trim();
    const docCode = document.getElementById('docCode').value.trim();
    const docType = document.getElementById('docType').value.trim();
    const statuses = document.getElementById('statuses').value;
    const createdFrom = document.getElementById('createdFrom').value;
    const createdTo = document.getElementById('createdTo').value;
    const updatedFrom = document.getElementById('updatedFrom').value;
    const updatedTo = document.getElementById('updatedTo').value;

    if (deviceCode) params.deviceCode = deviceCode;
    if (equipmentNumber) params.equipmentNumber = equipmentNumber;
    if (docCode) params.docCode = docCode;
    if (docType) params.docType = docType;
    if (statuses) params.statuses = statuses;
    if (createdFrom) params.createdFrom = createdFrom;
    if (createdTo) params.createdTo = createdTo;
    if (updatedFrom) params.updatedFrom = updatedFrom;
    if (updatedTo) params.updatedTo = updatedTo;

    state.searchParams = params;
    return params;
}

// 设置加载状态
function setLoading(loading) {
    elements.loadingOverlay.style.display = loading ? 'flex' : 'none';
}

// 加载数据
async function loadData() {
    setLoading(true);
    
    try {
        const queryParams = buildQuery();
        const queryString = new URLSearchParams(queryParams).toString();
        const url = `${API_BASE}/list?${queryString}`;
        
        const response = await fetch(url, {
            method: 'GET',
            headers: DEFAULT_HEADERS
        });

        if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
        }

        const result = await response.json();
        
        // API返回的是PagedResult对象，没有success字段，直接使用数据
         const data = result;
         state.totalCount = data.total;
         state.totalPages = Math.ceil(data.total / state.pageSize);
         
         renderTable(data.items);
         renderPager();
    } catch (error) {
        console.error('加载数据失败:', error);
        showError('加载数据失败: ' + error.message);
        renderTable([]);
    } finally {
        setLoading(false);
    }
}

// 渲染表格
function renderTable(items) {
    if (!items || items.length === 0) {
        elements.tableBody.innerHTML = `
            <tr>
                <td colspan="12" class="text-center text-muted py-4">
                    <i class="fas fa-inbox fa-2x mb-2"></i><br>
                    暂无数据
                </td>
            </tr>
        `;
        return;
    }

    const rows = items.map(item => {
        const statusBadge = getStatusBadge(item.status);
        const actionBadge = getActionBadge(item.action);
        const lastError = item.lastError ? 
            `<span class="text-danger text-truncate-2" title="${escapeHtml(item.lastError)}">${escapeHtml(item.lastError)}</span>` : 
            '<span class="text-muted">-</span>';
        
        const createdAt = item.createdAt ? formatDateTime(item.createdAt) : '-';
        const updatedAt = item.updatedAt ? formatDateTime(item.updatedAt) : '-';
        
        return `
            <tr data-id="${item.id}">
                <td>${item.id}</td>
                <td>${escapeHtml(item.source || '-')}</td>
                <td>
                    <div class="text-truncate-2" title="${escapeHtml(item.path || '')}">
                        ${escapeHtml(item.path || '-')}
                    </div>
                </td>
                <td>${actionBadge}</td>
                <td>${statusBadge}</td>
                <td>${item.attempts}</td>
                <td>${escapeHtml(item.equipmentNumber || '-')}</td>
                <td>${escapeHtml(item.docCode || '-')}</td>
                <td>${escapeHtml(item.docType || '-')}</td>
                <td>${createdAt}</td>
                <td>${updatedAt}</td>
                <td class="action-buttons">
                    <button class="btn btn-sm btn-outline-primary me-1" onclick="viewDetail(${item.id})" title="查看详情">
                        <i class="fas fa-eye"></i>
                    </button>
                    <button class="btn btn-sm btn-outline-warning" onclick="retryJob(${item.id})" title="重试作业" ${item.status === 'Running' ? 'disabled' : ''}>
                        <i class="fas fa-redo-alt"></i>
                    </button>
                </td>
            </tr>
        `;
    }).join('');

    elements.tableBody.innerHTML = rows;
}

// 获取状态徽章
function getStatusBadge(status) {
    const statusMap = {
        'Pending': { class: 'badge-pending', text: '待处理' },
        'Running': { class: 'badge-running', text: '执行中' },
        'Done': { class: 'badge-done', text: '已完成' },
        'Failed': { class: 'badge-failed', text: '失败' },
        'Skip': { class: 'badge-skip', text: '跳过' }
    };
    
    const statusInfo = statusMap[status] || { class: 'badge-secondary', text: status };
    return `<span class="badge ${statusInfo.class}">${statusInfo.text}</span>`;
}

// 获取操作徽章
function getActionBadge(action) {
    const actionMap = {
        'Create': { class: 'badge-create', text: '创建' },
        'Update': { class: 'badge-update', text: '更新' },
        'Delete': { class: 'badge-delete', text: '删除' },
        'Skip': { class: 'badge-skip', text: '跳过' }
    };
    
    const actionInfo = actionMap[action] || { class: 'badge-secondary', text: action };
    return `<span class="badge ${actionInfo.class}">${actionInfo.text}</span>`;
}

// 渲染分页器
function renderPager() {
    elements.pagerInfo.textContent = `${state.totalCount} 条记录`;
    
    if (state.totalPages <= 1) {
        elements.pagination.innerHTML = `
            <li class="page-item disabled"><a class="page-link" href="#" data-page="first">首页</a></li>
            <li class="page-item disabled"><a class="page-link" href="#" data-page="prev">上一页</a></li>
            <li class="page-item active"><a class="page-link" href="#" data-page="1">1</a></li>
            <li class="page-item disabled"><a class="page-link" href="#" data-page="next">下一页</a></li>
            <li class="page-item disabled"><a class="page-link" href="#" data-page="last">末页</a></li>
        `;
        return;
    }

    let paginationHtml = '';
    
    // 首页和上一页
    paginationHtml += `
        <li class="page-item ${state.currentPage === 1 ? 'disabled' : ''}">
            <a class="page-link" href="#" data-page="first">首页</a>
        </li>
        <li class="page-item ${state.currentPage === 1 ? 'disabled' : ''}">
            <a class="page-link" href="#" data-page="prev">上一页</a>
        </li>
    `;

    // 页码
    const startPage = Math.max(1, state.currentPage - 2);
    const endPage = Math.min(state.totalPages, startPage + 4);
    
    for (let i = startPage; i <= endPage; i++) {
        paginationHtml += `
            <li class="page-item ${i === state.currentPage ? 'active' : ''}">
                <a class="page-link" href="#" data-page="${i}">${i}</a>
            </li>
        `;
    }

    // 下一页和末页
    paginationHtml += `
        <li class="page-item ${state.currentPage === state.totalPages ? 'disabled' : ''}">
            <a class="page-link" href="#" data-page="next">下一页</a>
        </li>
        <li class="page-item ${state.currentPage === state.totalPages ? 'disabled' : ''}">
            <a class="page-link" href="#" data-page="last">末页</a>
        </li>
    `;

    elements.pagination.innerHTML = paginationHtml;
}

// 查看详情
async function viewDetail(id) {
    try {
        const response = await fetch(`${API_BASE}/detail/${id}`, {
            method: 'GET',
            headers: DEFAULT_HEADERS
        });

        if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
        }

        const result = await response.json();
        
        if (result.success) {
            showDetailModal(result.data);
        } else {
            throw new Error(result.message || '获取详情失败');
        }
    } catch (error) {
        console.error('获取详情失败:', error);
        showError('获取详情失败: ' + error.message);
    }
}

// 显示详情模态框
function showDetailModal(data) {
    const modalHtml = `
        <div class="modal fade" id="detailModal" tabindex="-1">
            <div class="modal-dialog modal-lg">
                <div class="modal-content">
                    <div class="modal-header">
                        <h5 class="modal-title">同步作业详情 - ID: ${data.id}</h5>
                        <button type="button" class="btn-close" data-bs-dismiss="modal"></button>
                    </div>
                    <div class="modal-body">
                        <div class="row">
                            <div class="col-md-6">
                                <strong>基本信息</strong>
                                <table class="table table-sm table-borderless">
                                    <tr><td width="120">源类型:</td><td>${escapeHtml(data.source || '-')}</td></tr>
                                    <tr><td>操作:</td><td>${getActionBadge(data.action)}</td></tr>
                                    <tr><td>状态:</td><td>${getStatusBadge(data.status)}</td></tr>
                                    <tr><td>尝试次数:</td><td>${data.attempts}</td></tr>
                                    <tr><td>文件大小:</td><td>${data.fileSize ? formatFileSize(data.fileSize) : '-'}</td></tr>
                                </table>
                            </div>
                            <div class="col-md-6">
                                <strong>关联信息</strong>
                                <table class="table table-sm table-borderless">
                                    <tr><td width="120">设备号:</td><td>${escapeHtml(data.equipmentNumber || '-')}</td></tr>
                                    <tr><td>设备代码:</td><td>${escapeHtml(data.deviceCode || '-')}</td></tr>
                                    <tr><td>单据编码:</td><td>${escapeHtml(data.docCode || '-')}</td></tr>
                                    <tr><td>单据类型:</td><td>${escapeHtml(data.docType || '-')}</td></tr>
                                    <tr><td>版本:</td><td>${escapeHtml(data.version || '-')}</td></tr>
                                </table>
                            </div>
                        </div>
                        <div class="row">
                            <div class="col-12">
                                <strong>路径信息</strong>
                                <div class="border rounded p-2 bg-light">
                                    <code>${escapeHtml(data.path || '')}</code>
                                </div>
                            </div>
                        </div>
                        <div class="row mt-3">
                            <div class="col-md-6">
                                <strong>时间信息</strong>
                                <table class="table table-sm table-borderless">
                                    <tr><td width="120">创建时间:</td><td>${data.createdAt ? formatDateTime(data.createdAt) : '-'}</td></tr>
                                    <tr><td>更新时间:</td><td>${data.updatedAt ? formatDateTime(data.updatedAt) : '-'}</td></tr>
                                </table>
                            </div>
                            <div class="col-md-6">
                                <strong>校验信息</strong>
                                <table class="table table-sm table-borderless">
                                    <tr><td width="120">ETag:</td><td>${escapeHtml(data.eTag || '-')}</td></tr>
                                    <tr><td>版本哈希:</td><td>${escapeHtml(data.versionHash || '-')}</td></tr>
                                </table>
                            </div>
                        </div>
                        ${data.lastError ? `
                        <div class="row mt-3">
                            <div class="col-12">
                                <strong class="text-danger">错误信息</strong>
                                <div class="border rounded p-2 bg-danger bg-opacity-10">
                                    <pre class="mb-0 text-danger">${escapeHtml(data.lastError)}</pre>
                                </div>
                            </div>
                        </div>` : ''}
                    </div>
                    <div class="modal-footer">
                        <button type="button" class="btn btn-secondary" data-bs-dismiss="modal">关闭</button>
                        <button type="button" class="btn btn-warning" onclick="retryJob(${data.id})" ${data.status === 'Running' ? 'disabled' : ''}>
                            <i class="fas fa-redo-alt me-1"></i>重试作业
                        </button>
                    </div>
                </div>
            </div>
        </div>
    `;
    
    // 移除现有模态框
    const existingModal = document.getElementById('detailModal');
    if (existingModal) {
        existingModal.remove();
    }
    
    // 添加新模态框
    document.body.insertAdjacentHTML('beforeend', modalHtml);
    
    // 显示模态框
    const modal = new bootstrap.Modal(document.getElementById('detailModal'));
    modal.show();
}

// 重试单个作业
async function retryJob(id) {
    if (!confirm('确定要重试此同步作业吗？')) {
        return;
    }

    try {
        const response = await fetch(`${API_BASE}/retry/${id}`, {
            method: 'POST',
            headers: DEFAULT_HEADERS
        });

        if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
        }

        const result = await response.json();
        
        if (result.success) {
            showSuccess('作业重试成功');
            loadData(); // 刷新数据
        } else {
            throw new Error(result.message || '重试作业失败');
        }
    } catch (error) {
        console.error('重试作业失败:', error);
        showError('重试作业失败: ' + error.message);
    }
}

// 批量重试
async function handleBatchRetry() {
    if (!confirm('确定要批量重试符合条件的作业吗？这将重试所有非运行状态的作业。')) {
        return;
    }

    try {
        const queryParams = buildQuery();
        const queryString = new URLSearchParams(queryParams).toString();
        const url = `${API_BASE}/retry/batch?${queryString}`;
        
        const response = await fetch(url, {
            method: 'POST',
            headers: DEFAULT_HEADERS
        });

        if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
        }

        const result = await response.json();
        
        if (result.success) {
            showSuccess(`批量重试成功，共重试 ${result.data} 个作业`);
            loadData(); // 刷新数据
        } else {
            throw new Error(result.message || '批量重试失败');
        }
    } catch (error) {
        console.error('批量重试失败:', error);
        showError('批量重试失败: ' + error.message);
    }
}

// 工具函数
function escapeHtml(text) {
    const div = document.createElement('div');
    div.textContent = text;
    return div.innerHTML;
}

function formatDateTime(dateTimeStr) {
    if (!dateTimeStr) return '-';
    const date = new Date(dateTimeStr);
    return date.toLocaleString('zh-CN');
}

function formatFileSize(bytes) {
    if (!bytes) return '-';
    const sizes = ['Bytes', 'KB', 'MB', 'GB'];
    if (bytes === 0) return '0 Bytes';
    const i = parseInt(Math.floor(Math.log(bytes) / Math.log(1024)));
    return Math.round(bytes / Math.pow(1024, i) * 100) / 100 + ' ' + sizes[i];
}

function showSuccess(message) {
    showAlert(message, 'success');
}

function showError(message) {
    showAlert(message, 'danger');
}

function showAlert(message, type) {
    const alertHtml = `
        <div class="alert alert-${type} alert-dismissible fade show" role="alert">
            ${message}
            <button type="button" class="btn-close" data-bs-dismiss="alert"></button>
        </div>
    `;
    
    // 移除现有警告
    const existingAlerts = document.querySelectorAll('.alert');
    existingAlerts.forEach(alert => alert.remove());
    
    // 添加新警告
    const container = document.querySelector('.container-fluid');
    container.insertAdjacentHTML('afterbegin', alertHtml);
    
    // 自动隐藏
    setTimeout(() => {
        const alert = document.querySelector('.alert');
        if (alert) {
            const bsAlert = new bootstrap.Alert(alert);
            bsAlert.close();
        }
    }, 5000);
}

// 表格高度调整
function adjustTableHeight() {
    const tableContainer = document.querySelector('.table-container');
    const tableResponsive = document.querySelector('.table-responsive');
    const headerHeight = document.querySelector('.card-header')?.offsetHeight || 0;
    const footerHeight = document.querySelector('.table-footer')?.offsetHeight || 0;
    const padding = 40;
    
    if (tableContainer && tableResponsive) {
        const availableHeight = window.innerHeight - tableContainer.offsetTop - headerHeight - footerHeight - padding;
        tableResponsive.style.maxHeight = Math.max(300, availableHeight) + 'px';
    }
}

function scheduleHeightAdjust() {
    setTimeout(adjustTableHeight, 100);
}

// 页面加载完成后初始化
document.addEventListener('DOMContentLoaded', init);