// 常量定义
const API_BASE = '/api/admin/devices';
const DEFAULT_HEADERS = {
    'Content-Type': 'application/json'
};

// 状态管理
const state = {
    currentPage: 1,
    pageSize: 20,
    totalRecords: 0,
    isLoading: false
};

// 页面元素引用
const elements = {
    tableBody: $('#logTableBody'),
    loadingOverlay: $('#loadingOverlay'),
    pageInfo: $('#pageInfo'),
    currentPage: $('#currentPage'),
    totalPages: $('#totalPages'),
    totalRecords: $('#totalRecords'),
    pageSize: $('#pageSize'),
    pagination: $('#pagination'),
    prevPage: $('#prevPage'),
    nextPage: $('#nextPage'),
    btnSearch: $('#btnSearch'),
    btnReset: $('#btnReset'),
    deviceCode: $('#deviceCode'),
    level: $('#level'),
    eventType: $('#eventType'),
    beginTime: $('#beginTime'),
    endTime: $('#endTime')
};

// 调整表格高度
function adjustTableHeight() {
    const container = $('.table-container');
    const windowHeight = $(window).height();
    const containerOffset = container.offset().top;
    const margin = 100;
    container.css('max-height', (windowHeight - containerOffset - margin) + 'px');
}

// 定时调整高度
function scheduleHeightAdjust() {
    adjustTableHeight();
    $(window).on('resize', adjustTableHeight);
}

// 构建查询参数
function buildQuery() {
    const params = {
        page: state.currentPage,
        pageSize: state.pageSize
    };

    const deviceCode = elements.deviceCode.val().trim();
    if (deviceCode) {
        params.deviceCode = deviceCode;
    }

    const level = elements.level.val();
    if (level) {
        params.level = level;
    }

    const eventType = elements.eventType.val().trim();
    if (eventType) {
        params.eventType = eventType;
    }

    const beginTime = elements.beginTime.val();
    if (beginTime) {
        params.begin = beginTime;
    }

    const endTime = elements.endTime.val();
    if (endTime) {
        params.end = endTime;
    }

    return params;
}

// 设置加载状态
function setLoading(loading) {
    state.isLoading = loading;
    if (loading) {
        elements.loadingOverlay.show();
        elements.btnSearch.prop('disabled', true);
    } else {
        elements.loadingOverlay.hide();
        elements.btnSearch.prop('disabled', false);
    }
}

// 加载数据
async function loadData() {
    if (state.isLoading) return;

    setLoading(true);
    
    try {
        const queryParams = buildQuery();
        const queryString = new URLSearchParams(queryParams).toString();
        const url = `${API_BASE}/logs?${queryString}`;
        
        const response = await fetch(url, {
            method: 'GET',
            headers: DEFAULT_HEADERS
        });

        if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
        }

        const result = await response.json();
        
        state.totalRecords = result.total;
        renderTable(result.items);
        renderPager(result);
        
    } catch (error) {
        console.error('加载数据失败:', error);
        showError('加载数据失败，请稍后重试');
    } finally {
        setLoading(false);
    }
}

// 渲染表格
function renderTable(items) {
    if (!items || items.length === 0) {
        elements.tableBody.html(`
            <tr>
                <td colspan="8" class="text-center text-muted py-4">
                    <i class="bi bi-inbox display-4 d-block mb-2"></i>
                    暂无数据
                </td>
            </tr>
        `);
        return;
    }

    const rows = items.map(item => {
        const levelBadge = getLevelBadge(item.level);
        const createdAt = formatDateTime(item.createdAt);
        const dataPreview = item.data ? (item.data.length > 50 ? item.data.substring(0, 50) + '...' : item.data) : '-';
        
        return `
            <tr>
                <td>${item.id}</td>
                <td><code>${escapeHtml(item.deviceCode)}</code></td>
                <td>${levelBadge}</td>
                <td>${escapeHtml(item.eventType)}</td>
                <td>${escapeHtml(item.message)}</td>
                <td title="${escapeHtml(item.data || '')}">${escapeHtml(dataPreview)}</td>
                <td>${createdAt}</td>
                <td>${escapeHtml(item.createdBy || '-')}</td>
            </tr>
        `;
    }).join('');

    elements.tableBody.html(rows);
}

// 获取日志级别徽章
function getLevelBadge(level) {
    const levelMap = {
        'INFO': { class: 'badge-info', text: '信息' },
        'WARN': { class: 'badge-warning', text: '警告' },
        'ERROR': { class: 'badge-danger', text: '错误' },
        'DEBUG': { class: 'badge-secondary', text: '调试' }
    };
    
    const levelInfo = levelMap[level] || { class: 'badge-secondary', text: level };
    return `<span class="badge ${levelInfo.class}">${levelInfo.text}</span>`;
}

// 渲染分页器
function renderPager(result) {
    const totalPages = Math.ceil(result.total / state.pageSize);
    
    // 更新页面信息
    elements.currentPage.text(state.currentPage);
    elements.totalPages.text(totalPages);
    elements.totalRecords.text(result.total);
    
    // 更新分页按钮状态
    elements.prevPage.parent().toggleClass('disabled', state.currentPage <= 1);
    elements.nextPage.parent().toggleClass('disabled', state.currentPage >= totalPages);
    
    // 更新分页按钮点击事件
    elements.prevPage.off('click').on('click', function(e) {
        e.preventDefault();
        if (state.currentPage > 1) {
            state.currentPage--;
            loadData();
        }
    });
    
    elements.nextPage.off('click').on('click', function(e) {
        e.preventDefault();
        if (state.currentPage < totalPages) {
            state.currentPage++;
            loadData();
        }
    });
}

// 格式化日期时间
function formatDateTime(dateTimeStr) {
    if (!dateTimeStr) return '-';
    
    try {
        const date = new Date(dateTimeStr);
        return date.toLocaleString('zh-CN', {
            year: 'numeric',
            month: '2-digit',
            day: '2-digit',
            hour: '2-digit',
            minute: '2-digit',
            second: '2-digit'
        });
    } catch (error) {
        return dateTimeStr;
    }
}

// HTML转义
function escapeHtml(text) {
    if (!text) return '';
    const div = document.createElement('div');
    div.textContent = text;
    return div.innerHTML;
}

// 显示错误消息
function showError(message) {
    // 使用现有的UI工具显示错误消息
    if (window.showToast) {
        window.showToast(message, 'error');
    } else {
        alert(message);
    }
}

// 初始化页面
function initializePage() {
    // 绑定事件
    elements.btnSearch.on('click', function() {
        state.currentPage = 1;
        loadData();
    });

    elements.btnReset.on('click', function() {
        elements.deviceCode.val('');
        elements.level.val('');
        elements.eventType.val('');
        elements.beginTime.val('');
        elements.endTime.val('');
        state.currentPage = 1;
        loadData();
    });

    elements.pageSize.on('change', function() {
        state.pageSize = parseInt($(this).val());
        state.currentPage = 1;
        loadData();
    });

    // 初始化日期时间选择器
    if (window.initializeDateTimePicker) {
        window.initializeDateTimePicker('.datetime-picker');
    }

    // 调整表格高度
    scheduleHeightAdjust();

    // 加载初始数据
    loadData();
}

// 页面加载完成后初始化
$(document).ready(function() {
    initializePage();
});