// ESOP 终端 Demo - 模拟数据

// 工序类型
const PROCESS_TYPES = {
    SJ: { code: 'SJ', name: '塑胶' },
    HJ: { code: 'HJ', name: '焊接' },
    DPH: { code: 'DPH', name: '动平衡' }
};

// 工单状态
const WORK_ORDER_STATUS = {
    PENDING: { code: 'pending', name: '未生产', color: 'secondary' },
    PRODUCING: { code: 'producing', name: '正在生产', color: 'primary' },
    PAUSED: { code: 'paused', name: '已暂停', color: 'warning' },
    COMPLETED: { code: 'completed', name: '已生产', color: 'success' }
};

// 文档类型
const DOCUMENT_TYPES = {
    SOP: { code: 'SOP', name: '作业指导书', icon: 'bi-book' },
    TECH_CARD: { code: 'TECH_CARD', name: '工艺卡', icon: 'bi-file-earmark-text' },
    MOULD_CARD: { code: 'MOULD_CARD', name: '成型工艺卡', icon: 'bi-file-earmark-ruled' },
    INSPECT: { code: 'INSPECT', name: '点检表', icon: 'bi-clipboard-check' }
};

// 文档状态
const DOCUMENT_STATUS = {
    WAITING: { code: 'waiting', name: '等待下载', color: 'secondary' },
    DOWNLOADING: { code: 'downloading', name: '下载中', color: 'info' },
    READY: { code: 'ready', name: '可查看', color: 'success' }
};

// 生成模拟工单数据
function generateMockWorkOrders() {
    const today = new Date();
    const workOrders = [];
    
    // 模拟8个工单
    for (let i = 0; i < 8; i++) {
        const status = i === 0 ? 'PRODUCING' : 
                      i === 1 ? 'PAUSED' : 
                      i < 5 ? 'PENDING' : 
                      'COMPLETED';
        
        const plannedQty = Math.floor(Math.random() * 500) + 100;
        const producedQty = status === 'COMPLETED' ? plannedQty :
                           status === 'PRODUCING' ? Math.floor(plannedQty * 0.6) :
                           status === 'PAUSED' ? Math.floor(plannedQty * 0.3) :
                           0;
        
        const workOrder = {
            id: `WO${today.getFullYear()}${String(today.getMonth() + 1).padStart(2, '0')}${String(i + 1).padStart(4, '0')}`,
            orderNo: `MO-${today.getFullYear()}-${String(i + 1).padStart(5, '0')}`,
            status: status,
            scheduledDate: new Date(today.getFullYear(), today.getMonth(), today.getDate(), 8 + i, 0),
            startTime: status === 'PENDING' ? null : new Date(today.getFullYear(), today.getMonth(), today.getDate(), 8 + i, 0),
            endTime: status === 'COMPLETED' ? new Date(today.getFullYear(), today.getMonth(), today.getDate(), 8 + i + 2, 30) : null,
            product: {
                code: `P${String(Math.floor(Math.random() * 9999) + 1000).padStart(5, '0')}`,
                name: ['变速箱壳体', '离合器盖板', '油泵齿轮', '传动轴套', '密封垫片', '曲轴轴承', '凸轮轴', '气缸盖'][i],
                model: `M-${Math.floor(Math.random() * 999) + 100}`,
                mouldModel: `MD-${Math.floor(Math.random() * 99) + 10}`
            },
            plannedQty: plannedQty,
            producedQty: producedQty,
            progress: Math.round((producedQty / plannedQty) * 100),
            documents: generateWorkOrderDocuments(status),
            sortOrder: i
        };
        
        workOrders.push(workOrder);
    }
    
    return workOrders;
}

// 生成工单关联文档
function generateWorkOrderDocuments(workOrderStatus) {
    const docs = [];
    
    Object.values(DOCUMENT_TYPES).forEach((docType, index) => {
        const docStatus = workOrderStatus === 'COMPLETED' || workOrderStatus === 'PRODUCING' ? 'READY' :
                         workOrderStatus === 'PAUSED' ? (index < 2 ? 'READY' : 'DOWNLOADING') :
                         'WAITING';
        
        docs.push({
            type: docType.code,
            typeName: docType.name,
            code: `DOC-${docType.code}-${String(Math.floor(Math.random() * 999) + 100).padStart(4, '0')}`,
            name: `${docType.name}_V${Math.floor(Math.random() * 5) + 1}.pdf`,
            version: Math.floor(Math.random() * 5) + 1,
            status: docStatus,
            progress: docStatus === 'DOWNLOADING' ? Math.floor(Math.random() * 80) + 10 : 
                     docStatus === 'READY' ? 100 : 0,
            size: Math.floor(Math.random() * 10000) + 1000, // KB
            downloadedAt: docStatus === 'READY' ? new Date() : null
        });
    });
    
    return docs;
}

// 生成文档队列数据
function generateDocumentQueue() {
    const queue = [];
    const today = new Date();
    
    for (let i = 0; i < 12; i++) {
        const status = i < 3 ? 'downloading' :
                      i < 8 ? 'completed' :
                      'pending';
        
        const docType = Object.values(DOCUMENT_TYPES)[i % 4];
        
        queue.push({
            id: `DQ${String(i + 1).padStart(4, '0')}`,
            name: `${docType.name}_工单MO-${today.getFullYear()}-${String(Math.floor(Math.random() * 9999) + 1).padStart(5, '0')}.pdf`,
            url: `/content/docs/${docType.code}/${String(i + 1).padStart(4, '0')}.pdf`,
            type: docType.code,
            status: status,
            progress: status === 'downloading' ? Math.floor(Math.random() * 90) + 10 :
                     status === 'completed' ? 100 : 0,
            size: Math.floor(Math.random() * 20000) + 2000, // KB
            cached: status === 'completed',
            downloadedAt: status === 'completed' ? new Date(today.getTime() - Math.random() * 7200000) : null,
            createdAt: new Date(today.getTime() - Math.random() * 86400000),
            logs: generateDocumentLogs(status)
        });
    }
    
    return queue;
}

// 生成文档处理日志
function generateDocumentLogs(status) {
    const logs = [
        { time: new Date(), level: 'info', message: '文档加入下载队列' }
    ];
    
    if (status === 'downloading' || status === 'completed') {
        logs.push({ time: new Date(), level: 'info', message: '开始下载文档' });
        logs.push({ time: new Date(), level: 'info', message: '已下载 25%' });
        logs.push({ time: new Date(), level: 'info', message: '已下载 50%' });
    }
    
    if (status === 'completed') {
        logs.push({ time: new Date(), level: 'info', message: '已下载 75%' });
        logs.push({ time: new Date(), level: 'success', message: '下载完成' });
        logs.push({ time: new Date(), level: 'success', message: '文档已缓存到本地' });
    }
    
    return logs;
}

// 格式化文件大小
function formatFileSize(kb) {
    if (kb < 1024) {
        return kb.toFixed(2) + ' KB';
    } else {
        return (kb / 1024).toFixed(2) + ' MB';
    }
}

// 格式化日期时间
function formatDateTime(date) {
    if (!date) return '-';
    const d = new Date(date);
    const year = d.getFullYear();
    const month = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    const hour = String(d.getHours()).padStart(2, '0');
    const minute = String(d.getMinutes()).padStart(2, '0');
    return `${year}-${month}-${day} ${hour}:${minute}`;
}

// 格式化时间
function formatTime(date) {
    if (!date) return '-';
    const d = new Date(date);
    const hour = String(d.getHours()).padStart(2, '0');
    const minute = String(d.getMinutes()).padStart(2, '0');
    return `${hour}:${minute}`;
}

// 计算相对时间
function getRelativeTime(date) {
    if (!date) return '-';
    const now = new Date();
    const diff = now - new Date(date);
    const seconds = Math.floor(diff / 1000);
    const minutes = Math.floor(seconds / 60);
    const hours = Math.floor(minutes / 60);
    
    if (seconds < 60) return '刚刚';
    if (minutes < 60) return `${minutes}分钟前`;
    if (hours < 24) return `${hours}小时前`;
    return formatDateTime(date);
}

// 获取工单状态配置
function getWorkOrderStatusConfig(status) {
    return WORK_ORDER_STATUS[status] || WORK_ORDER_STATUS.PENDING;
}

// 获取文档状态配置
function getDocumentStatusConfig(status) {
    const statusMap = {
        'waiting': DOCUMENT_STATUS.WAITING,
        'downloading': DOCUMENT_STATUS.DOWNLOADING,
        'ready': DOCUMENT_STATUS.READY
    };
    return statusMap[status] || DOCUMENT_STATUS.WAITING;
}

// 导出到全局
if (typeof window !== 'undefined') {
    window.MockData = {
        PROCESS_TYPES,
        WORK_ORDER_STATUS,
        DOCUMENT_TYPES,
        DOCUMENT_STATUS,
        generateMockWorkOrders,
        generateDocumentQueue,
        formatFileSize,
        formatDateTime,
        formatTime,
        getRelativeTime,
        getWorkOrderStatusConfig,
        getDocumentStatusConfig
    };
}
