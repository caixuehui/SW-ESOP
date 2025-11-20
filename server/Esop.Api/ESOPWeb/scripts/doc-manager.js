// 文档管理页面逻辑

let documentQueue = [];
let filteredDocs = [];
let currentFilter = 'all';
let selectedDoc = null;
let deviceData = null;
let signalRConnection = null;
let signalRReconnectTimer = null;
const SIGNALR_RETRY_DELAYS = [0, 2000, 10000, 30000];
const SIGNALR_RETRY_MAX_DELAY = 60000;

// 页面加载
document.addEventListener('DOMContentLoaded', function() {
    const device = localStorage.getItem('esop_device');
    deviceData = device ? JSON.parse(device) : null;
    // 管理入口开关：window.ESOP_ADMIN_ENABLED 或 URL ?admin=1
    try{
        const adminEnabled = !!(window.ESOP_ADMIN_ENABLED || (new URLSearchParams(location.search).get('admin')==='1'));
        const link = document.getElementById('linkJobsAdmin');
        if (adminEnabled && link) link.classList.remove('d-none');
    }catch{}
    loadDocumentQueue();
    bindEvents();
    setupDocSignalR();
});

function scheduleSignalRReconnect(delayMs) {
    const delay = Math.max(1000, Number(delayMs) || 5000);
    if (signalRReconnectTimer) {
        clearTimeout(signalRReconnectTimer);
    }
    signalRReconnectTimer = setTimeout(() => {
        signalRReconnectTimer = null;
        setupDocSignalR();
    }, delay);
}

function updateLogAutoRefreshStatus(){
    const dot = document.getElementById('logAutoRefreshDot');
    if (!dot) return;
    if (docLogsAutoRefresh){
        dot.classList.remove('off');
        dot.classList.add('on');
        dot.title = '开启';
    } else {
        dot.classList.remove('on');
        dot.classList.add('off');
        dot.title = '暂停';
    }
}

// 加载文档队列
async function loadDocumentQueue() {
    const deviceCode = deviceData?.deviceCode;
    try { documentQueue = await (window.EsopApi?.getDocQueue(deviceCode)); }
    catch { documentQueue = []; }
    applyFilter();
    updateStats();
    renderDocumentList();
}

// 应用过滤
function applyFilter() {
    const searchTerm = document.getElementById('searchInput').value.toLowerCase();
    
    filteredDocs = documentQueue.filter(doc => {
        // 过滤状态
        let statusMatch = true;
        if (currentFilter !== 'all') {
            if (currentFilter === 'downloading') {
                statusMatch = doc.status === 'downloading';
            } else if (currentFilter === 'completed') {
                statusMatch = doc.status === 'completed';
            } else if (currentFilter === 'cached') {
                statusMatch = doc.cached;
            }
        }
        
        // 搜索关键词
        let searchMatch = true;
        if (searchTerm) {
            searchMatch = doc.name.toLowerCase().includes(searchTerm) ||
                         doc.url.toLowerCase().includes(searchTerm);
        }
        
        return statusMatch && searchMatch;
    });
}

// 更新统计信息
function updateStats() {
    const running = documentQueue.filter(d => d.status === 'downloading').length;
    const queued = documentQueue.filter(d => d.status === 'pending').length;
    const completed = documentQueue.filter(d => d.status === 'completed').length;
    const cached = documentQueue.filter(d => d.cached).length;
    
    document.getElementById('statRunning').textContent = running;
    document.getElementById('statQueued').textContent = queued;
    document.getElementById('statCompleted').textContent = completed;
    document.getElementById('statCached').textContent = cached;
}

// 渲染文档列表
function renderDocumentList() {
    const tbody = document.getElementById('docTableBody');
    tbody.innerHTML = '';
    
    if (filteredDocs.length === 0) {
        tbody.innerHTML = `
            <tr>
                <td colspan="7" style="text-align: center; padding: 3rem; color: #6c757d;">
                    <i class="bi bi-inbox" style="font-size: 3rem; display: block; margin-bottom: 1rem; opacity: 0.3;"></i>
                    <div>暂无符合条件的文档</div>
                </td>
            </tr>
        `;
        return;
    }
    
    filteredDocs.forEach(doc => {
        const row = createDocumentRow(doc);
        tbody.appendChild(row);
    });
}

// 创建文档行
function createDocumentRow(doc) {
    const row = document.createElement('tr');
    
    // 文档名称
    const nameCell = document.createElement('td');
    nameCell.innerHTML = `
        <div class="doc-name-cell">
            <div class="doc-icon-small">
                <i class="bi bi-file-earmark-pdf"></i>
            </div>
            <div class="doc-name-info">
                <div class="name">${doc.name}</div>
                <div class="url">${doc.url}</div>
            </div>
        </div>
    `;
    row.appendChild(nameCell);
    
    // 类型
    const typeCell = document.createElement('td');
    const typeNames = {
        'SOP': '作业指导书',
        'TECH_CARD': '工艺卡',
        'MOULD_CARD': '成型工艺卡',
        'INSPECT': '点检表'
    };
    typeCell.innerHTML = `<span class="doc-type-badge">${typeNames[doc.type] || doc.type}</span>`;
    row.appendChild(typeCell);
    
    // 版本
    const verCell = document.createElement('td');
    verCell.textContent = doc.version || '-';
    row.appendChild(verCell);

    // 大小
    const sizeCell = document.createElement('td');
    // 后端字段为 sizeKb（千字节），兼容旧字段名 size
    const sizeKb = (typeof doc.sizeKb === 'number') ? doc.sizeKb : (doc.size || 0);
    sizeCell.textContent = formatFileSize(sizeKb);
    row.appendChild(sizeCell);
    
    // 状态
    const statusCell = document.createElement('td');
    if (doc.status === 'downloading') {
        const speed = (typeof doc.speedKBps === 'number') ? `${doc.speedKBps.toFixed(1)} KB/s` : '';
        const eta = (typeof doc.etaSeconds === 'number') ? `剩余 ${Math.max(0, doc.etaSeconds)}s` : '';
        const meta = [speed, eta].filter(Boolean).join(' · ');
        statusCell.innerHTML = `
            <div class="progress-wrapper">
                <div class="progress-bar-small">
                    <div class="fill" style="width: ${doc.progress}%"></div>
                </div>
                <div class="progress-text">${doc.progress}%${meta ? `（${meta}）` : ''}</div>
            </div>
        `;
    } else {
        const statusNames = {
            'pending': '等待下载',
            'downloading': '下载中',
            'completed': '已完成',
            'failed': '失败'
        };
        const statusColors = {
            'pending': 'secondary',
            'downloading': 'info',
            'completed': 'success',
            'failed': 'danger'
        };
        if (doc.status === 'failed' && doc.failureReason) {
            statusCell.innerHTML = `
                <div>
                    <span class="status-badge ${statusColors[doc.status]}">${statusNames[doc.status]}</span>
                </div>
                <div class="text-danger" style="font-size:12px;max-width:260px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;" title="${doc.failureReason}">
                    ${doc.failureReason}
                </div>`;
        } else {
            statusCell.innerHTML = `<span class="status-badge ${statusColors[doc.status]}">${statusNames[doc.status]}</span>`;
        }
    }
    row.appendChild(statusCell);
    
    // 缓存
    const cacheCell = document.createElement('td');
    if (doc.cached) {
        cacheCell.innerHTML = `
            <span class="cache-indicator cached">
                <i class="bi bi-check-circle"></i>
                <span>已缓存</span>
            </span>
        `;
    } else {
        cacheCell.innerHTML = `
            <span class="cache-indicator not-cached">
                <i class="bi bi-x-circle"></i>
                <span>未缓存</span>
            </span>
        `;
    }
    row.appendChild(cacheCell);
    
    // 操作
    const actionCell = document.createElement('td');
    const retryBtn = (doc.status === 'failed' && doc.jobId) ? `
        <button class="btn-action" onclick="retryJob('${doc.jobId}')">
            <i class="bi bi-arrow-clockwise"></i> 重试
        </button>` : '';
    actionCell.innerHTML = `
        <div class="action-buttons">
            <button class="btn-action" onclick="viewDocDetail('${doc.id}', '${doc.jobId||''}')">
                <i class="bi bi-info-circle"></i> 详情
            </button>
            ${retryBtn}
        </div>
    `;
    row.appendChild(actionCell);
    
    return row;
}

// 查看文档详情
function viewDocDetail(docId, jobId) {
    selectedDoc = documentQueue.find(d => d.id === docId);
    if (!selectedDoc) return;
    
    // 填充详情
    document.getElementById('detailName').textContent = selectedDoc.name;
    document.getElementById('detailUrl').textContent = selectedDoc.url;
    const sizeKb = (typeof selectedDoc.sizeKb === 'number') ? selectedDoc.sizeKb : (selectedDoc.size || 0);
    document.getElementById('detailSize').textContent = formatFileSize(sizeKb);
    document.getElementById('detailCreated').textContent = formatDateTime(selectedDoc.createdAt);
    document.getElementById('detailDownloaded').textContent = selectedDoc.downloadedAt ? 
        formatDateTime(selectedDoc.downloadedAt) : '-';
    // 清空元信息占位
    const etagEl = document.getElementById('detailETag'); if (etagEl) etagEl.textContent = '-';
    const shaEl = document.getElementById('detailSha256'); if (shaEl) shaEl.textContent = '-';
    const rhashEl = document.getElementById('detailRemoteHash'); if (rhashEl) rhashEl.textContent = '-';
    
    // 填充日志
    const logContainer = document.getElementById('logContainer');
    logContainer.innerHTML = '';
    // 若有 jobId，从后端拉取日志
    if (jobId) {
        // 日志初始加载
        docLogsJobId = jobId; docLogsSkip = 0; docLogsAutoRefresh = true; updateLogAutoRefreshStatus();
        fetch((window.EsopApi?.baseUrl||'')+`/api/documents/queue/logs?jobId=${encodeURIComponent(jobId)}&skip=${docLogsSkip}&take=${docLogsTake}`, { cache:'no-cache' })
            .then(r => r.json()).then(resp => {
                const items = Array.isArray(resp) ? resp : (resp?.items || []);
                items.forEach(log => {
                    const logItem = document.createElement('div');
                    logItem.className = 'log-item';
                    logItem.innerHTML = `
                        <div class="log-time">${formatTime(log.time)}</div>
                        <div class="log-level ${log.level}">${String(log.level||'info').toUpperCase()}</div>
                        <div class="log-message">${log.message}${log.data?(' ['+log.data+']'):''}</div>
                    `;
                    logContainer.appendChild(logItem);
                });
            }).catch(()=>{});
        // 加载元信息（管理详情）
        fetch((window.EsopApi?.baseUrl||'')+`/api/admin/syncjobs/${encodeURIComponent(jobId)}`, { cache:'no-cache' })
            .then(r=>r.ok?r.json():null).then(info=>{
                if (!info) return;
                const v = info.version || info.versionMetadata || info;
                const pick = (obj, keys)=>{ if(!obj) return undefined; for(const k of keys){ if (obj[k] != null && obj[k] !== '') return obj[k]; } return undefined; };
                const etagVal = pick(v, ['eTag','ETag','etag']);
                const shaVal = pick(v, ['sha256','SHA256','Sha256','sha256Hex','sha256_hash']);
                const rHashVal = pick(v, ['remoteHash','RemoteHash','remote_hash','remoteMd5','remote_md5']);
                if (etagEl && etagVal) etagEl.textContent = etagVal;
                if (shaEl && shaVal) shaEl.textContent = shaVal;
                if (rhashEl && rHashVal) rhashEl.textContent = rHashVal;
            }).catch(()=>{});
    }
    
    // 显示模态框
    const modal = new bootstrap.Modal(document.getElementById('docDetailModal'));
    modal.show();
}

// 绑定事件
function bindEvents() {
    // 刷新按钮
    document.getElementById('btnRefresh').addEventListener('click', () => {
        loadDocumentQueue();
    });
    
    // 搜索输入
    document.getElementById('searchInput').addEventListener('input', () => {
        applyFilter();
        renderDocumentList();
    });
    
    // 过滤按钮
    document.querySelectorAll('.filter-btn').forEach(btn => {
        btn.addEventListener('click', function() {
            // 更新激活状态
            document.querySelectorAll('.filter-btn').forEach(b => b.classList.remove('active'));
            this.classList.add('active');
            
            // 应用过滤
            currentFilter = this.dataset.filter;
            applyFilter();
            renderDocumentList();
        });
    });
    
    // 查看文档按钮
    document.getElementById('btnViewDoc').addEventListener('click', () => {
        if (!selectedDoc) {
            if (window.UI && UI.warn) UI.warn('请先选择一个文档');
            else alert('请先选择一个文档');
            return;
        }

        if (!selectedDoc.cached) {
            if (window.UI && UI.warn) UI.warn('文档未缓存，无法预览');
            else alert('文档未缓存，无法预览');
            return;
        }

        if (window.UI && UI.info) UI.info('打开文档预览: ' + selectedDoc.name);

        if (!window.EsopViewer) {
            window.location.href = '../doc-viewer.html';
            return;
        }

        const docType = (selectedDoc.type || 'DOC').toUpperCase();
        const documents = [{
            type: docType,
            typeName: selectedDoc.typeName || selectedDoc.name || docType,
            name: selectedDoc.name || docType,
            url: selectedDoc.url,
            code: selectedDoc.code,
            version: selectedDoc.version,
            sizeKb: typeof selectedDoc.sizeKb === 'number' ? selectedDoc.sizeKb : selectedDoc.size,
            cached: true
        }];

        window.EsopViewer.open({
            documents,
            defaultType: docType,
            workOrderMeta: {
                workOrderNo: selectedDoc.orderNo || selectedDoc.name,
                productCode: selectedDoc.productCode,
                productName: selectedDoc.productName
            },
            source: 'doc-manager'
        });
    });
}

// 自动刷新
// 本地模拟已关闭：不再自动推进下载进度

// 导出到全局
window.viewDocDetail = viewDocDetail;
async function retryJob(jobId){
    try{
        const url = (window.EsopApi?.baseUrl||'')+`/api/admin/syncjobs/${encodeURIComponent(jobId)}/retry`;
        const resp = await fetch(url,{ method:'POST' });
        if(!resp.ok) throw new Error('retry failed');
        // 触发一次刷新
        await loadDocumentQueue();
        if (window.UI && UI.success) UI.success('已提交重试'); else alert('已提交重试');
    }catch(e){ if (window.UI && UI.error) UI.error('重试失败'); else alert('重试失败'); }
}
if (typeof window !== 'undefined') window.retryJob = retryJob;

// 批量重试（简单输入对话框收集过滤条件）
document.addEventListener('DOMContentLoaded', () => {
    const btn = document.getElementById('btnBatchRetry');
    if (btn) btn.addEventListener('click', async ()=>{
        const deviceCode = prompt('按设备编码筛选(可留空)：');
        const statuses = prompt('按状态筛选(逗号分隔，可留空，例如 Failed,Done)：');
        const updatedFrom = prompt('按更新时间起(YYYY-MM-DD，可留空)：');
        let ok = true;
        if (window.UI && UI.confirm) ok = await UI.confirm({ title:'批量重试', message:'确认提交批量重试请求？', okText:'提交', cancelText:'取消' });
        else ok = confirm('确认提交批量重试请求？');
        if (!ok) return;
        const params = new URLSearchParams();
        if (deviceCode) params.append('deviceCode', deviceCode);
        if (statuses) params.append('statuses', statuses);
        if (updatedFrom) params.append('updatedFrom', updatedFrom);
        const url = (window.EsopApi?.baseUrl||'')+`/api/admin/syncjobs/retry/batch?${params.toString()}`;
        try{
            const resp = await fetch(url,{ method:'POST' });
            if(!resp.ok) throw new Error('batch retry failed');
            const data = await resp.json();
            if (window.UI && UI.success) UI.success(`已提交批量重试，受影响：${data.affected||0}`); else alert(`已提交批量重试，受影响：${data.affected||0}`);
            await loadDocumentQueue();
        }catch(e){ if (window.UI && UI.error) UI.error('批量重试失败'); else alert('批量重试失败'); }
    });
});

// 详情日志自动刷新与分页
let logTimer = null;
let docLogsSkip = 0; const docLogsTake = 100; let docLogsJobId = null; let docLogsAutoRefresh = true;
const detailModalEl = document.getElementById('docDetailModal');
if (detailModalEl) {
    detailModalEl.addEventListener('shown.bs.modal', ()=>{
        const jobId = selectedDoc?.jobId;
        if (!jobId) return;
        if (logTimer) clearInterval(logTimer);
        updateLogAutoRefreshStatus();
        logTimer = setInterval(()=>{
            if (!docLogsAutoRefresh) return;
            fetch((window.EsopApi?.baseUrl||'')+`/api/documents/queue/logs?jobId=${encodeURIComponent(jobId)}&skip=0&take=${docLogsTake}`, { cache:'no-cache' })
                .then(r => r.json()).then(resp => {
                    const logContainer = document.getElementById('logContainer');
                    if (!logContainer) return;
                    logContainer.innerHTML = '';
                    const items = Array.isArray(resp) ? resp : (resp?.items || []);
                    items.forEach(log => {
                        const logItem = document.createElement('div');
                        logItem.className = 'log-item';
                        logItem.innerHTML = `
                            <div class="log-time">${formatTime(log.time)}</div>
                            <div class="log-level ${log.level}">${String(log.level||'info').toUpperCase()}</div>
                            <div class="log-message">${log.message}${log.data?(' ['+log.data+']'):''}</div>
                        `;
                        logContainer.appendChild(logItem);
                    });
                }).catch(()=>{});
        }, 3000);
    });
    detailModalEl.addEventListener('hide.bs.modal', ()=>{ if (logTimer) { clearInterval(logTimer); logTimer=null; } docLogsAutoRefresh=true; docLogsSkip=0; docLogsJobId=null; updateLogAutoRefreshStatus(); });
}

// “加载更多”日志
document.addEventListener('DOMContentLoaded', ()=>{
    const moreBtn = document.getElementById('btnDocLogsMore');
    const resumeBtn = document.getElementById('btnDocLogsResume');
    if (!moreBtn) return;
    moreBtn.addEventListener('click', ()=>{
        if (!docLogsJobId) return;
        docLogsAutoRefresh = false; // 使用手动分页时暂停自动刷新以避免清空
        updateLogAutoRefreshStatus();
        docLogsSkip += docLogsTake;
        fetch((window.EsopApi?.baseUrl||'')+`/api/documents/queue/logs?jobId=${encodeURIComponent(docLogsJobId)}&skip=${docLogsSkip}&take=${docLogsTake}`, { cache:'no-cache' })
            .then(r=>r.json()).then(resp=>{
                const items = Array.isArray(resp) ? resp : (resp?.items || []);
                const logContainer = document.getElementById('logContainer');
                items.forEach(log => {
                    const logItem = document.createElement('div');
                    logItem.className = 'log-item';
                    logItem.innerHTML = `
                        <div class="log-time">${formatTime(log.time)}</div>
                        <div class="log-level ${log.level}">${String(log.level||'info').toUpperCase()}</div>
                        <div class="log-message">${log.message}${log.data?(' ['+log.data+']'):''}</div>
                    `;
                    logContainer.appendChild(logItem);
                });
            }).catch(()=>{});
    });
    if (resumeBtn) {
        resumeBtn.addEventListener('click', ()=>{
            if (!docLogsJobId) return;
            docLogsAutoRefresh = true;
            docLogsSkip = 0; // 恢复后回到最新
            updateLogAutoRefreshStatus();
            // 立即刷新一次最新日志
            fetch((window.EsopApi?.baseUrl||'')+`/api/documents/queue/logs?jobId=${encodeURIComponent(docLogsJobId)}&skip=0&take=${docLogsTake}`, { cache:'no-cache' })
                .then(r => r.json()).then(resp => {
                    const logContainer = document.getElementById('logContainer');
                    if (!logContainer) return;
                    logContainer.innerHTML = '';
                    const items = Array.isArray(resp) ? resp : (resp?.items || []);
                    items.forEach(log => {
                        const logItem = document.createElement('div');
                        logItem.className = 'log-item';
                        logItem.innerHTML = `
                            <div class="log-time">${formatTime(log.time)}</div>
                            <div class="log-level ${log.level}">${String(log.level||'info').toUpperCase()}</div>
                            <div class="log-message">${log.message}${log.data?(' ['+log.data+']'):''}</div>
                        `;
                        logContainer.appendChild(logItem);
                    });
                }).catch(()=>{});
        });
    }
});

// ==== 本地工具函数（替代 MockData）====
function formatFileSize(sizeKb) {
    const bytes = (sizeKb || 0) * 1024;
    if (bytes < 1024) return bytes + ' B';
    const kb = bytes / 1024;
    if (kb < 1024) return kb.toFixed(0) + ' KB';
    const mb = kb / 1024;
    if (mb < 1024) return mb.toFixed(1) + ' MB';
    const gb = mb / 1024;
    return gb.toFixed(2) + ' GB';
}

function formatDateTime(dt) {
    const d = new Date(dt);
    if (isNaN(d.getTime())) return '-';
    const y = d.getFullYear();
    const m = String(d.getMonth()+1).padStart(2,'0');
    const day = String(d.getDate()).padStart(2,'0');
    const hh = String(d.getHours()).padStart(2,'0');
    const mm = String(d.getMinutes()).padStart(2,'0');
    const ss = String(d.getSeconds()).padStart(2,'0');
    return `${y}-${m}-${day} ${hh}:${mm}:${ss}`;
}

function formatTime(dt) {
    const d = new Date(dt);
    if (isNaN(d.getTime())) return '-';
    const hh = String(d.getHours()).padStart(2,'0');
    const mm = String(d.getMinutes()).padStart(2,'0');
    const ss = String(d.getSeconds()).padStart(2,'0');
    return `${hh}:${mm}:${ss}`;
}

// ========== SignalR: 接收 DocsQueueSnapshot ==========
function setupDocSignalR(){
    if (!window.signalR || !window.EsopApi) {
        // 等待 SignalR 客户端加载
        scheduleSignalRReconnect(1000);
        return;
    }
    if (signalRConnection) {
        const state = signalRConnection.state;
        if (state && state !== 'Disconnected') {
            return;
        }
        try { signalRConnection.stop(); } catch(_) { /* ignore */ }
        signalRConnection = null;
    }
    const hubUrl = (window.EsopApi.baseUrl || '') + '/hubs/esop';
    const reconnectPolicy = {
        nextRetryDelayInMilliseconds: (context) => {
            const preset = SIGNALR_RETRY_DELAYS[context.previousRetryCount];
            if (preset !== undefined) return preset;
            return Math.min(SIGNALR_RETRY_MAX_DELAY, 5000 * (context.previousRetryCount + 1));
        }
    };
    const builder = new signalR.HubConnectionBuilder().withUrl(hubUrl).withAutomaticReconnect(reconnectPolicy);
    signalRConnection = builder.build();
    signalRConnection.on('DocsQueueSnapshot', (list) => {
        if (Array.isArray(list)) {
            documentQueue = list;
            applyFilter(); updateStats(); renderDocumentList();
        }
    });
    signalRConnection.onreconnecting(err => {
        console.warn('Docs SignalR 正在重连', err?.message || err);
    });
    signalRConnection.onreconnected(async () => {
        try {
            if (deviceData?.equipmentCode) {
                await signalRConnection.invoke('JoinEquipment', deviceData.equipmentCode);
            }
            if (deviceData?.deviceCode) {
                await signalRConnection.invoke('JoinDevice', deviceData.deviceCode);
            }
            console.log('Docs SignalR 重连成功，已重新加入分组');
            try {
                await loadDocumentQueue();
            } catch (refreshErr) {
                console.warn('重连后刷新文档队列失败', refreshErr);
            }
        } catch (err) {
            console.warn('Docs SignalR 重连后加入分组失败', err);
        }
    });
    signalRConnection.onclose(err => {
        console.warn('Docs SignalR 连接关闭', err);
        scheduleSignalRReconnect(5000);
    });
    signalRConnection.start().then(async ()=>{
        try {
            if (deviceData?.equipmentCode) {
                await signalRConnection.invoke('JoinEquipment', deviceData.equipmentCode);
            }
            if (deviceData?.deviceCode) {
                await signalRConnection.invoke('JoinDevice', deviceData.deviceCode);
            }
            console.log('Docs SignalR 已连接并加入分组');
            await loadDocumentQueue();
        } catch (err) {
            console.warn('Docs SignalR 加入分组失败', err);
        }
    }).catch(err=>{
        console.warn('Docs SignalR 连接失败', err);
        scheduleSignalRReconnect(3000);
    });
}

if (typeof window !== 'undefined') window.setupDocManagerSignalR = setupDocSignalR;
