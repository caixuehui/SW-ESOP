// ESOP 主界面逻辑

let workOrders = [];
let selectedOrderIndex = -1;
let isAutoMode = true;
let deviceData = null;
let equipmentData = null;
let useServerRealtime = false; // 连接上 SignalR 后改为 true
let signalRConnection = null;
let signalRReconnectTimer = null;
const SIGNALR_RETRY_DELAYS = [0, 2000, 10000, 30000];
const SIGNALR_RETRY_MAX_DELAY = 60000;
// 顶部进度条
let topProgTimer = null;
// 头部设备状态
let headerStatus = 'online'; // online | offline | error
let offlineTimer = null; // 避免页面跳转/短暂网络波动导致的离线闪烁
// 连接失败计数与离线判定策略（仅在确认多次失败后才判定离线）
let connectFailStreak = 0;
// 从本地存储读取可调阈值/延时（便于无改码调整）
function lsNum(key, def){ try{ const v = Number(localStorage.getItem(key)); return isNaN(v)? def : v; } catch { return def; } }
const OFFLINE_AFTER_FAILS = Math.max(1, Math.floor(lsNum('esop_offline_after_fails', 3))); // 连续失败次数阈值
let OFFLINE_DELAY_MS = Math.max(0, Math.floor(lsNum('esop_offline_delay_ms', 3000)));   // 离线延时（毫秒），减少“灰一下”闪烁
// 文档预览覆盖层引用
let viewerOverlayEl = null;
let viewerIframeEl = null;
let viewerOverlayCloseBtn = null;
let viewerOverlayActive = false;
let viewerFullscreenPending = false;
let viewerFullscreenRetryCleanup = null;

function getViewerTargetOrigin() {
    const origin = window.location.origin;
    return !origin || origin === 'null' ? '*' : origin;
}

function setHeaderStatus(state){
    headerStatus = state;
    const icon = document.querySelector('#btnStatus i');
    if (!icon) return;
    icon.classList.remove('status-online','status-offline','status-error','bi-exclamation-triangle-fill','bi-dash-circle','bi-circle-fill');
    switch(state){
        case 'offline':
            icon.classList.add('bi-dash-circle','status-offline');
            icon.setAttribute('aria-label','offline');
            break;
        case 'error':
            icon.classList.add('bi-exclamation-triangle-fill','status-error');
            icon.setAttribute('aria-label','error');
            break;
        case 'online':
        default:
            icon.classList.add('bi-circle-fill','status-online');
            icon.setAttribute('aria-label','online');
            break;
    }
}

function showTopProgress(){
    const wrap = document.getElementById('topProgress');
    const bar = wrap?.querySelector('.bar');
    if (!wrap || !bar) return;
    wrap.classList.remove('d-none');
    bar.style.width = '10%'; bar.setAttribute('aria-valuenow','10');
    // 模拟进度前进到 80%
    let cur = 10;
    clearInterval(topProgTimer);
    topProgTimer = setInterval(()=>{
        cur = Math.min(80, cur + Math.random()*12);
        bar.style.width = cur.toFixed(0)+'%'; bar.setAttribute('aria-valuenow', String(cur.toFixed(0)));
        if (cur >= 80) clearInterval(topProgTimer);
    }, 250);
}

function doneTopProgress(){
    const wrap = document.getElementById('topProgress');
    const bar = wrap?.querySelector('.bar');
    if (!wrap || !bar) return;
    clearInterval(topProgTimer);
    bar.style.width = '100%'; bar.setAttribute('aria-valuenow','100');
    setTimeout(()=>{ wrap.classList.add('d-none'); bar.style.width = '0%'; bar.setAttribute('aria-valuenow','0'); }, 200);
}

// 页面加载完成后初始化
document.addEventListener('DOMContentLoaded', function() {
    // 检查设备是否已注册，并进行一次服务端登录有效性校验
    const device = localStorage.getItem('esop_device');
    if (!device) { window.location.href = './register.html'; return; }
    deviceData = JSON.parse(device);
    if (!deviceData?.isRegistered) { window.location.href = './register.html'; return; }
    // 辅助：失败时友好跳转（尽量带上资料）
    async function redirectToRegisterWithPrefill() {
        try {
            if (deviceData?.deviceCode) {
                try {
                    const info = await window.EsopApi?.getDeviceInfo(deviceData.deviceCode);
                    if (info && info.deviceCode) {
                        localStorage.setItem('esop_device_profile', JSON.stringify(info));
                    } else {
                        sessionStorage.setItem('prefill_device_code', deviceData.deviceCode);
                    }
                } catch {
                    sessionStorage.setItem('prefill_device_code', deviceData.deviceCode);
                }
            }
        } finally {
            window.location.href = './register.html';
        }
    }

    // 初始状态：假定在线（已成功注册并进入主界面）
    setHeaderStatus('online');

    // 异步后台校验；失败则回注册页（带资料）
    (async () => {
        try {
            await window.EsopApi?.loginDevice({ ip: deviceData.ip, mac: deviceData.mac, processType: deviceData.processType });
        } catch {
            setHeaderStatus('error');
            if (window.UI && UI.warn) UI.warn('设备登录已失效，请重新登录'); else alert('设备登录已失效，请重新登录');
            await redirectToRegisterWithPrefill();
        }
    })();

    // 定时心跳校验（可配置，默认 5 分钟）
    const hbMinutes = Number(window.ESOP_HEARTBEAT_MINUTES ?? localStorage.getItem('esop_heartbeat_minutes') ?? 5);
    setInterval(async () => {
        try {
            await window.EsopApi?.loginDevice({ ip: deviceData.ip, mac: deviceData.mac, processType: deviceData.processType });
            setHeaderStatus('online');
        }
        catch {
            setHeaderStatus('error');
            if (window.UI && UI.warn) UI.warn('设备登录已失效，请重新登录'); else alert('设备登录已失效，请重新登录');
            await redirectToRegisterWithPrefill();
        }
    }, Math.max(1, hbMinutes) * 60 * 1000);

    // 初始化页面
    initPage();
    setupViewerOverlay();

    // 加载工单数据（仅后端，不再使用 Mock）
    loadWorkOrders();
    
    // 启动 SignalR 实时连接
    // 注意：CDN 可能异步加载，setupSignalR 会在加载完成后再次被调用
    setupSignalR();
    
    // 绑定事件
    bindEvents();
});

// 初始化页面
function initPage() {
    const processConfig = {
        'SJ': { name: '塑胶', shop: '塑胶工序' },
        'HJ': { name: '焊接', shop: '焊接工序' },
        'DPH': { name: '动平衡', shop: '动平衡工序' }
    };
    
    equipmentData = {
        processType: processConfig[deviceData.processType]?.name || '未知',
        processName: processConfig[deviceData.processType]?.shop || '工序',
        equipmentCode: deviceData.equipmentId,
        equipmentName: `${processConfig[deviceData.processType]?.name || ''}设备${deviceData.equipmentId}`
    };
    
    document.getElementById('headerProcessName').textContent = equipmentData.processName;
    const elDevCode = document.getElementById('headerDeviceCode');
    if (elDevCode) elDevCode.textContent = deviceData?.deviceCode || '-';
    
    updateClock();
    setInterval(updateClock, 1000);
}

function setupViewerOverlay() {
    viewerOverlayEl = document.getElementById('viewerOverlay');
    viewerIframeEl = document.getElementById('viewerIframe');
    viewerOverlayCloseBtn = document.getElementById('viewerOverlayClose');
    if (viewerOverlayCloseBtn) {
        viewerOverlayCloseBtn.addEventListener('click', () => {
            hideViewerOverlay({ fromButton: true });
        });
    }

    window.addEventListener('message', (event) => {
        if (!event) return;
        const sameOrigin = event.origin === window.location.origin;
        const nullOrigin = event.origin === 'null';
        if (!sameOrigin && !nullOrigin) return;
        if (viewerIframeEl && event.source && event.source !== viewerIframeEl.contentWindow) return;
            const payload = event.data;
            if (!payload || typeof payload !== 'object') return;

            switch (payload.type) {
                case 'esop-close-doc-viewer':
                    hideViewerOverlay({ fromIframe: true });
                    break;
                case 'esop-viewer-user-gesture':
                    if (viewerOverlayActive) {
                        requestViewerFullscreen('viewer-gesture');
                    }
                    break;
                case 'esop-viewer-ready':
                    if (viewerOverlayActive && viewerFullscreenPending) {
                        requestViewerFullscreen('viewer-ready');
                    }
                    break;
                default:
                    break;
            }
    });

    document.addEventListener('fullscreenchange', () => {
        if (document.fullscreenElement) {
            viewerFullscreenPending = false;
            clearViewerFullscreenRetry();
        } else if (viewerOverlayActive && viewerFullscreenPending) {
            scheduleViewerFullscreenRetry();
        }
    });
}

function clearViewerFullscreenRetry() {
    if (!viewerFullscreenRetryCleanup) return;
    viewerFullscreenRetryCleanup();
    viewerFullscreenRetryCleanup = null;
}

function scheduleViewerFullscreenRetry() {
    if (!viewerOverlayEl || viewerFullscreenRetryCleanup) return;
    const handler = () => {
        clearViewerFullscreenRetry();
        requestViewerFullscreen();
    };
    const keyHandler = (evt) => {
        if (evt.key === 'Enter' || evt.key === ' ') {
            evt.preventDefault();
            handler();
        }
    };
    viewerOverlayEl.addEventListener('pointerup', handler, { once: true });
    viewerOverlayEl.addEventListener('click', handler, { once: true });
    viewerOverlayEl.addEventListener('keydown', keyHandler, { once: true });
    viewerFullscreenRetryCleanup = () => {
        viewerOverlayEl.removeEventListener('pointerup', handler);
        viewerOverlayEl.removeEventListener('click', handler);
        viewerOverlayEl.removeEventListener('keydown', keyHandler);
    };
}

function requestViewerFullscreen(attempt = 'initial') {
    clearViewerFullscreenRetry();
    const target = (viewerOverlayEl && typeof viewerOverlayEl.requestFullscreen === 'function')
        ? viewerOverlayEl
        : document.documentElement;
    if (!target || typeof target.requestFullscreen !== 'function') return;

    const activeElement = document.fullscreenElement;
    if (activeElement) {
        if (activeElement === target) {
            viewerFullscreenPending = false;
            return;
        }
        try {
            const exitResult = document.exitFullscreen?.();
            viewerFullscreenPending = true;
            if (exitResult && typeof exitResult.then === 'function') {
                exitResult
                    .then(() => {
                        viewerFullscreenPending = false;
                        if (!viewerOverlayActive) return;
                        requestViewerFullscreen('after-exit');
                    })
                    .catch((err) => {
                        viewerFullscreenPending = false;
                        if (err) console.warn('退出已有全屏失败：', err);
                    });
                return;
            }
        } catch (exitErr) {
            console.warn('退出已有全屏失败：', exitErr);
        }
    }

    const handleReject = (err) => {
        if (err && err.name === 'NotAllowedError') {
            viewerFullscreenPending = true;
            scheduleViewerFullscreenRetry();
        } else if (err) {
            console.warn('进入全屏失败：', err);
        }
    };

    viewerFullscreenPending = true;
    try {
        const result = target.requestFullscreen();
        if (result && typeof result.then === 'function') {
            result
                .then(() => {
                    viewerFullscreenPending = false;
                })
                .catch((err) => {
                    viewerFullscreenPending = false;
                    handleReject(err);
                });
        } else {
            viewerFullscreenPending = false;
        }
    } catch (err) {
        viewerFullscreenPending = false;
        handleReject(err);
    }
}

function updateClock() {
    const now = new Date();
    const year = now.getFullYear();
    const month = String(now.getMonth() + 1).padStart(2, '0');
    const day = String(now.getDate()).padStart(2, '0');
    const hour = String(now.getHours()).padStart(2, '0');
    const minute = String(now.getMinutes()).padStart(2, '0');
    const second = String(now.getSeconds()).padStart(2, '0');
    
    document.getElementById('headerDate').textContent = `${year}-${month}-${day}`;
    document.getElementById('headerTime').textContent = `${hour}:${minute}:${second}`;
}

// 加载工单数据（仅后端）
async function loadWorkOrders() {
    const deviceCode = deviceData.deviceCode;
    let list = [];
    try { list = await (window.EsopApi?.getTodayWorkOrders(deviceCode)); } catch { list = []; }
    handleWorkOrdersSnapshot(list);
}

// API -> UI 字段映射（兼容 demo 结构）
function mapFromApiToUi(dto){
    return {
        id: dto.id,
        orderNo: dto.orderNo,
        status: dto.status,
        scheduledDate: dto.scheduledDate,
        product: {
            code: dto.product.code,
            name: dto.product.name,
            model: dto.product.model,
            mouldModel: dto.product.mouldModel
        },
        plannedQty: dto.plannedQty,
        producedQty: dto.producedQty,
        progress: dto.progress,
        documents: (dto.documents||[]).map(d=>({
            type: d.type,
            typeName: d.typeName,
            code: d.code,
            name: d.name,
            version: d.version,
            status: d.status,
            progress: d.progress,
            size: d.sizeKb,
            downloadedAt: d.downloadedAt,
            url: d.url
        }))
    };
}

const STATUS_CLASS_LIST = ['status-pending', 'status-producing', 'status-paused', 'status-completed'];

function getWorkOrderKey(order, index) {
    return order?.id || order?.orderNo || `order-${index}`;
}

function buildOrderSignature(order) {
    return JSON.stringify({
        id: order.id,
        orderNo: order.orderNo,
        status: order.status,
        scheduledDate: order.scheduledDate,
        plannedQty: order.plannedQty,
        producedQty: order.producedQty,
        progress: order.progress,
        documents: (order.documents || []).map(d => ({
            type: d.type,
            status: d.status,
            progress: d.progress,
            version: d.version,
            url: d.url,
            name: d.name
        }))
    });
}

function applyCardEnterAnimation(card) {
    if (!card) return;
    card.classList.add('card-fade-in');
    const handler = () => {
        card.classList.remove('card-fade-in');
        card.removeEventListener('animationend', handler);
    };
    card.addEventListener('animationend', handler, { once: true });
}

function applyCardUpdateAnimation(card) {
    if (!card) return;
    card.classList.add('card-update');
    const handler = () => {
        card.classList.remove('card-update');
        card.removeEventListener('animationend', handler);
    };
    card.addEventListener('animationend', handler, { once: true });
}

function applyDocUpdateAnimation(item) {
    if (!item) return;
    item.classList.add('doc-update');
    const handler = () => {
        item.classList.remove('doc-update');
        item.removeEventListener('animationend', handler);
    };
    item.addEventListener('animationend', handler, { once: true });
}

function renderWorkOrders() {
    const container = document.querySelector('.work-order-container');
    if (!container) return;

    if (!Array.isArray(workOrders) || workOrders.length === 0) {
        container.innerHTML = `
            <div class="no-orders">
                <i class="bi bi-inbox"></i>
                <h3>暂无生产计划</h3>
                <p>今日没有排产计划,请联系计划员</p>
            </div>
        `;
        selectedOrderIndex = -1;
        return;
    }

    const placeholder = container.querySelector('.no-orders');
    if (placeholder) {
        container.innerHTML = '';
    }

    const existingCards = Array.from(container.querySelectorAll('.work-order-card'));
    const cardMap = new Map(existingCards.map(card => [card.dataset.key || card.dataset.id || '', card]));
    const orderedCards = [];
    const seenKeys = new Set();

    workOrders.forEach((order, index) => {
        const key = getWorkOrderKey(order, index);
        if (seenKeys.has(key)) {
            return; // 跳过重复的工单，避免渲染多份
        }
        seenKeys.add(key);
        let card = cardMap.get(key);
        if (!card) {
            card = createWorkOrderCard(order, index);
            applyCardEnterAnimation(card);
        } else {
            const changed = updateWorkOrderCard(card, order, index);
            if (changed) applyCardUpdateAnimation(card);
        }
        cardMap.delete(key);
        orderedCards.push(card);
    });

    cardMap.forEach(card => {
        card.remove();
    });

    orderedCards.forEach((card, index) => {
        if (card.parentElement !== container) {
            container.insertBefore(card, container.children[index] || null);
        } else if (container.children[index] !== card) {
            container.insertBefore(card, container.children[index] || null);
        }
    });
}

function restoreSelection(preferredOrderId = null) {
    if (!Array.isArray(workOrders) || workOrders.length === 0) {
        selectedOrderIndex = -1;
        if (!isAutoMode) updateDocumentButtons();
        return;
    }

    if (isAutoMode) {
        autoSelectWorkOrder();
        return;
    }

    let targetIndex = -1;
    if (preferredOrderId) {
        targetIndex = workOrders.findIndex(o => o.id === preferredOrderId);
    }
    if (targetIndex < 0 && selectedOrderIndex >= 0 && selectedOrderIndex < workOrders.length) {
        targetIndex = selectedOrderIndex;
    }

    if (targetIndex >= 0) {
        selectWorkOrder(targetIndex, { scroll: false });
    } else {
        selectedOrderIndex = -1;
        updateDocumentButtons();
    }
}

function handleWorkOrdersSnapshot(list) {
    try {
        console.log('WorkOrdersSnapshot', list);
        const previousSelectedId = (selectedOrderIndex >= 0 && selectedOrderIndex < workOrders.length)
            ? workOrders[selectedOrderIndex]?.id
            : null;
        let normalized = [];
        if (Array.isArray(list)) {
            const seen = new Set();
            for (let i = 0; i < list.length; i++) {
                const raw = list[i];
                if (!raw) continue;
                const key = raw.id || raw.orderNo || `raw-${i}`;
                if (seen.has(key)) continue;
                seen.add(key);
                normalized.push(raw);
            }
        }
        workOrders = normalized.map(mapFromApiToUi);
        renderWorkOrders();
        restoreSelection(previousSelectedId);
    } catch (err) {
        console.error('处理 WorkOrdersSnapshot 失败:', err);
    }
}

function handleDocsQueueSnapshot(queueItems) {
    try {
        if (!Array.isArray(queueItems) || !workOrders.length) return;
        const latestByType = new Map();
        for (const it of queueItems) {
            const key = (it.type || it.Type || '').toString().toUpperCase();
            if (!key) continue;
            latestByType.set(key, {
                status: (it.status || it.Status || '').toString().toLowerCase(),
                progress: Number(it.progress || it.Progress || 0),
                url: it.url || it.Url || ''
            });
        }

        for (const order of workOrders) {
            if (!Array.isArray(order.documents)) continue;
            for (const d of order.documents) {
                const k = (d.type || '').toUpperCase();
                if (!latestByType.has(k)) continue;
                const v = latestByType.get(k);
                if (v.status === 'completed' || v.status === 'ready') {
                    d.status = 'ready';
                    if (v.url) d.url = v.url;
                    d.progress = 100;
                } else if (v.status === 'downloading' || v.status === 'running') {
                    d.status = 'downloading';
                    d.progress = Math.max(0, Math.min(100, Math.floor(v.progress)));
                }
            }
        }

        const previousSelectedId = (selectedOrderIndex >= 0 && selectedOrderIndex < workOrders.length)
            ? workOrders[selectedOrderIndex]?.id
            : null;
        renderWorkOrders();
        restoreSelection(previousSelectedId);
    } catch (e) {
        console.warn('处理 DocsQueueSnapshot 失败:', e);
    }
}

function createWorkOrderCard(order, index) {
    const template = document.getElementById('workOrderCardTemplate');
    const card = template.content.cloneNode(true).querySelector('.work-order-card');
    updateWorkOrderCard(card, order, index);
    card.addEventListener('click', onWorkOrderCardClick);
    card.addEventListener('dblclick', onWorkOrderCardDblClick);
    return card;
}

function createDocumentItem(doc) {
    const template = document.getElementById('documentItemTemplate');
    const item = template.content.cloneNode(true).querySelector('.document-item');
    updateDocumentItem(item, doc);
    return item;
}

function updateWorkOrderCard(card, order, index) {
    if (!card) return false;
    const key = getWorkOrderKey(order, index);
    const wasSelected = card.classList.contains('selected');
    card.dataset.index = index;
    card.dataset.id = order.id || '';
    card.dataset.key = key;
    const signature = buildOrderSignature(order);
    const previousSignature = card.dataset.signature;
    const hasChanged = previousSignature !== signature;
    card.dataset.signature = signature;

    if (!hasChanged) {
        if (wasSelected) card.classList.add('selected');
        return false;
    }

    STATUS_CLASS_LIST.forEach(cls => card.classList.remove(cls));
    const normalizedStatus = (order.status || '').toLowerCase();
    if (normalizedStatus) {
        card.classList.add(`status-${normalizedStatus}`);
    }
    if (wasSelected) card.classList.add('selected');

    card.querySelector('.order-number').textContent = order.orderNo;
    const statusConfig = getWorkOrderStatusConfig(order.status);
    const statusBadge = card.querySelector('.status-badge');
    statusBadge.textContent = statusConfig.name;
    statusBadge.className = `status-badge ${statusConfig.code}`;

    card.querySelector('.scheduled-time').textContent = formatDateTime(order.scheduledDate);
    card.querySelector('.product-code').textContent = order.product.code;
    card.querySelector('.product-name').textContent = order.product.name;
    card.querySelector('.product-model').textContent = order.product.model;
    card.querySelector('.mould-model').textContent = order.product.mouldModel;
    card.querySelector('.planned-qty').textContent = order.plannedQty + ' 件';
    card.querySelector('.produced-qty').textContent = order.producedQty + ' 件';

    card.querySelector('.progress-percent').textContent = order.progress + '%';
    const progressBar = card.querySelector('.progress-bar');
    progressBar.style.width = order.progress + '%';
    progressBar.setAttribute('aria-valuenow', order.progress);

    const docsGrid = card.querySelector('.documents-grid');
    const existingDocs = new Map();
    Array.from(docsGrid.children).forEach(child => {
        if (child instanceof HTMLElement) {
            const type = child.dataset.docType;
            if (type) existingDocs.set(type, child);
        }
    });

    const docFragment = document.createDocumentFragment();
    order.documents.forEach(doc => {
        let item = existingDocs.get(doc.type);
        let docChanged = true;
        if (item) {
            existingDocs.delete(doc.type);
            docChanged = updateDocumentItem(item, doc);
        } else {
            item = createDocumentItem(doc);
        }
        if (docChanged) applyDocUpdateAnimation(item);
        docFragment.appendChild(item);
    });

    existingDocs.forEach(el => el.remove());
    docsGrid.innerHTML = '';
    docsGrid.appendChild(docFragment);
    return true;
}

function updateDocumentItem(item, doc) {
    if (!item) return false;
    item.dataset.docType = doc.type;
    const iconMap = { 'SOP': 'bi-book', 'TECH_CARD': 'bi-file-earmark-text', 'MOULD_CARD': 'bi-file-earmark-ruled', 'INSPECT': 'bi-clipboard-check' };
    const icon = item.querySelector('.doc-icon i');
    if (icon) icon.className = `bi ${iconMap[doc.type] || 'bi-file-earmark'}`;
    item.querySelector('.doc-name').textContent = doc.typeName;
    item.querySelector('.doc-code').textContent = `${doc.code} ${doc.name}`;
    item.querySelector('.doc-version').textContent = `V${doc.version}`;
    const statusConfig = getDocumentStatusConfig(doc.status);
    const statusBadge = item.querySelector('.status-badge');
    statusBadge.textContent = statusConfig.name;
    statusBadge.className = `status-badge ${statusConfig.code}`;
    const progressEl = item.querySelector('.doc-progress');
    if (progressEl) {
        if (doc.status === 'downloading') {
            progressEl.textContent = `${doc.progress}%`;
        } else {
            progressEl.textContent = '';
        }
    }
    const signature = `${doc.type}|${doc.status}|${doc.progress}|${doc.version}|${doc.url}|${doc.name}`;
    const changed = item.dataset.signature !== signature;
    item.dataset.signature = signature;
    return changed;
}

function onWorkOrderCardClick(event) {
    const card = event.currentTarget;
    const idx = Number(card.dataset.index);
    if (!Number.isNaN(idx)) {
        selectWorkOrder(idx);
    }
}

function onWorkOrderCardDblClick(event) {
    const card = event.currentTarget;
    const idx = Number(card.dataset.index);
    if (!Number.isNaN(idx)) {
        const order = workOrders[idx];
        if (order) openDocumentViewer(order);
    }
}

function autoSelectWorkOrder() {
    if (workOrders.length === 0) return;
    let index = workOrders.findIndex(o => o.status === 'PRODUCING');
    if (index === -1) index = workOrders.findIndex(o => o.status === 'PENDING' || o.status === 'PAUSED');
    if (index === -1) index = 0;
    selectWorkOrder(index);
}

function selectWorkOrder(index, options = {}) {
    const { scroll = true } = options;
    if (!Number.isInteger(index) || index < 0 || index >= workOrders.length) {
        selectedOrderIndex = -1;
        if (!isAutoMode) updateDocumentButtons();
        return;
    }
    const previousIndex = selectedOrderIndex;
    selectedOrderIndex = index;
    const cards = document.querySelectorAll('.work-order-card');
    cards.forEach((card, i) => {
        card.classList.toggle('selected', i === index);
    });
    const selectedCard = cards[index];
    if (selectedCard && scroll && previousIndex !== index) {
        selectedCard.scrollIntoView({ behavior: 'smooth', block: 'center' });
    }
    if (!isAutoMode) updateDocumentButtons();
}

function updateDocumentButtons() {
    const order = workOrders[selectedOrderIndex];
    if (!order) return;
    document.querySelectorAll('.doc-btn[data-doc-type]').forEach(btn => {
        const docType = btn.dataset.docType;
        const doc = order.documents.find(d => d.type === docType);
        if (doc && doc.status === 'ready') {
            btn.classList.remove('disabled');
            btn.disabled = false;
        } else {
            btn.classList.add('disabled');
            btn.disabled = true;
        }
    });
}

function bindEvents() {
    // 设备信息弹窗
    document.getElementById('btnDeviceInfo').addEventListener('click', showDeviceInfoPopup);
    // 关闭弹窗点击区域
    document.getElementById('deviceInfoPopup').addEventListener('click', hideDeviceInfoPopup);
    // 防止内容区点击关闭弹窗
    document.querySelector('.popup-content').addEventListener('click', (e) => e.stopPropagation());
    /// 刷新设备资料按钮点击事件
    document.getElementById('btnStatus').addEventListener('click', async () => {
        // 强制刷新资料并显示顶部细进度条；失败时用本地缓存兜底
        showTopProgress();
        try{
            if (deviceData?.deviceCode && window.EsopApi?.getDeviceInfo){
                const info = await window.EsopApi.getDeviceInfo(deviceData.deviceCode);
                if (info && info.deviceCode) localStorage.setItem('esop_device_profile', JSON.stringify(info));
            }
        }catch(e){
            console.warn('刷新设备资料失败，使用本地缓存跳转：', e);
        } finally {
            doneTopProgress();
            // 稍作延时以便用户看到进度完成动画
            setTimeout(()=>{ window.location.href = './register.html'; }, 120);
        }
    });
    // 文档管理按钮点击事件
    document.getElementById('btnDocManager').addEventListener('click', () => { window.location.href = './doc-manager.html'; });
    // 系统设置按钮点击事件
    document.getElementById('btnSettings').addEventListener('click', () => { 
        if (window.UI && UI.info) 
            UI.info('系统设置功能开发中...'); 
        else 
            alert('系统设置功能开发中...'); 
    });
    // 退出系统按钮点击事件
    document.getElementById('btnPower').addEventListener('click', async () => {
        let ok = true;
        if (window.UI && UI.confirm) {
            ok = await UI.confirm({ title:'退出系统', message:'确定要退出系统吗？', okText:'退出', cancelText:'取消' });
        } else {
            ok = confirm('确定要退出系统吗?');
        }
        if (ok) {
            const device = JSON.parse(localStorage.getItem('esop_device'));
            if (device) { device.isRegistered = false; localStorage.setItem('esop_device', JSON.stringify(device)); }
            window.location.href = './index.html';
        }
    });
    // 切换模式按钮点击事件
    document.getElementById('btnModeToggle').addEventListener('click', () => {
        isAutoMode = !isAutoMode;
        const btn = document.getElementById('btnModeToggle');
        if (isAutoMode) {
            btn.classList.remove('manual');
            btn.querySelector('span').textContent = '自动';
            autoSelectWorkOrder();
        } else {
            btn.classList.add('manual');
            btn.querySelector('span').textContent = '手动';
        }
        updateDocumentButtons();
    });
    // 文档按钮点击事件
    document.querySelectorAll('.doc-btn[data-doc-type]').forEach(btn => {
        btn.addEventListener('click', () => {
            const docType = btn.dataset.docType;
            let order;
            if (isAutoMode) {
                const producingIndex = workOrders.findIndex(o => o.status === 'PRODUCING');
                order = workOrders[producingIndex >= 0 ? producingIndex : 0];
            } else {
                order = workOrders[selectedOrderIndex];
            }
            if (order) openDocumentViewer(order, docType);
        });
    });
    // 键盘上下键选择工单
    document.addEventListener('keydown', (e) => {
        if (viewerOverlayActive && e.key === 'Escape') {
            e.preventDefault();
            hideViewerOverlay({ fromKey: true });
            return;
        }
        if (viewerOverlayActive) {
            return;
        }
        if (e.key === 'ArrowUp') {
            e.preventDefault();
            if (selectedOrderIndex > 0) selectWorkOrder(selectedOrderIndex - 1);
        } else if (e.key === 'ArrowDown') {
            e.preventDefault();
            if (selectedOrderIndex < workOrders.length - 1) selectWorkOrder(selectedOrderIndex + 1);
        }
    });

    const floatingRefreshBtn = document.getElementById('btnFloatingRefresh');
    if (floatingRefreshBtn) {
        floatingRefreshBtn.addEventListener('click', async () => {
            if (floatingRefreshBtn.classList.contains('busy')) return;
            floatingRefreshBtn.classList.add('busy', 'spinning');
            showTopProgress();
            try {
                await loadWorkOrders();
            } catch (err) {
                console.warn('手动刷新工单失败', err);
                if (window.UI && UI.warn) {
                    UI.warn('刷新失败，请稍后重试');
                }
            } finally {
                doneTopProgress();
                setTimeout(() => floatingRefreshBtn.classList.remove('spinning'), 250);
                floatingRefreshBtn.classList.remove('busy');
            }
        });
    }

}

/// 打开文档查看器
function openDocumentViewer(order, defaultDocType = null) {
    if (!order) return;
    sessionStorage.setItem('currentWorkOrder', JSON.stringify(order));
    if (defaultDocType) sessionStorage.setItem('defaultDocType', defaultDocType);
    if (!viewerOverlayEl || !viewerIframeEl) {
        // 兜底：若覆盖层初始化失败，回退为原页面跳转
        window.location.href = './doc-viewer.html';
        return;
    }

    viewerOverlayActive = true;
    viewerOverlayEl.classList.remove('hidden');
    viewerOverlayEl.removeAttribute('hidden');
    viewerOverlayEl.setAttribute('aria-hidden', 'false');
    try {
        requestViewerFullscreen();
    } catch (e) {
        console.warn('进入全屏失败：', e);
    }

    if (viewerIframeEl) {
        const onViewerLoad = () => {
            try {
                viewerIframeEl.contentWindow?.postMessage({ type: 'esop-request-fullscreen' }, getViewerTargetOrigin());
            } catch (postErr) {
                console.warn('请求文档预览进入全屏失败:', postErr);
            }
        };
        viewerIframeEl.addEventListener('load', onViewerLoad, { once: true });
    }

    viewerIframeEl.src = `./doc-viewer.html?ts=${Date.now()}`;
    setTimeout(() => {
        try { viewerIframeEl.focus({ preventScroll: true }); } catch { /* ignore */ }
    }, 150);
}

function hideViewerOverlay(reason = {}) {
    if (!viewerOverlayActive) return;
    viewerOverlayActive = false;

    if (viewerIframeEl) {
        try {
            viewerIframeEl.contentWindow?.postMessage({ type: 'esop-exit-fullscreen' }, getViewerTargetOrigin());
        } catch (postErr) {
            console.warn('通知文档预览退出全屏失败:', postErr);
        }
        viewerIframeEl.src = 'about:blank';
    }
    if (viewerOverlayEl) {
        viewerOverlayEl.classList.add('hidden');
        viewerOverlayEl.setAttribute('aria-hidden', 'true');
        viewerOverlayEl.setAttribute('hidden', 'hidden');
    }

    clearViewerFullscreenRetry();
    viewerFullscreenPending = false;

    try {
        if (document.fullscreenElement) {
            document.exitFullscreen().catch(() => { /* ignore */ });
        }
    } catch (e) {
        console.warn('退出全屏失败：', e);
    }

    sessionStorage.removeItem('defaultDocType');
    sessionStorage.removeItem('currentWorkOrder');
}

function scheduleSignalRReconnect(delayMs) {
    const delay = Math.max(1000, Number(delayMs) || 5000);
    if (signalRReconnectTimer) {
        clearTimeout(signalRReconnectTimer);
    }
    signalRReconnectTimer = setTimeout(() => {
        signalRReconnectTimer = null;
        setupSignalR();
    }, delay);
}

// 连接 SignalR 并订阅推送
async function setupSignalR() {
    try {
        if (!window.signalR || !window.signalR.HubConnectionBuilder) {
            console.warn('SignalR 客户端未加载，3s 后重试');
            scheduleSignalRReconnect(3000);
            return;
        }
        if (signalRConnection) {
            const state = signalRConnection.state;
            if (state && state !== 'Disconnected') {
                return;
            }
            try { await signalRConnection.stop(); } catch (_) { /* ignore */ }
            signalRConnection = null;
            window.signalRConnection = null;
        }
        const hubUrl = (window.EsopApi?.baseUrl || '') + '/hubs/esop';
        const reconnectPolicy = {
            nextRetryDelayInMilliseconds: (context) => {
                const preset = SIGNALR_RETRY_DELAYS[context.previousRetryCount];
                if (preset !== undefined) {
                    return preset;
                }
                return Math.min(SIGNALR_RETRY_MAX_DELAY, 5000 * (context.previousRetryCount + 1));
            }
        };
        const builder = new signalR.HubConnectionBuilder()
            .withUrl(hubUrl)
            .withAutomaticReconnect(reconnectPolicy);
        signalRConnection = builder.build();
        window.signalRConnection = signalRConnection;

        signalRConnection.on('WorkOrdersSnapshot', handleWorkOrdersSnapshot);

        // 文档下载队列快照：用于实时更新下载进度与就绪状态
        signalRConnection.on('DocsQueueSnapshot', handleDocsQueueSnapshot);

        await signalRConnection.start();
        // 优先按工序设备编号分组；同时加入设备分组以兼容旧服务端推送
        if (deviceData?.equipmentCode) {
            try { await signalRConnection.invoke('JoinEquipment', deviceData.equipmentCode); } catch(e) { console.warn('JoinEquipment 失败', e); }
        }
        await signalRConnection.invoke('JoinDevice', deviceData.deviceCode);
        useServerRealtime = true;
        connectFailStreak = 0;
        console.log('SignalR 已连接，已加入设备分组:', deviceData.deviceCode);
        setHeaderStatus('online');

        // 正在重连事件：不立刻置灰，仅记录日志
        if (typeof signalRConnection.onreconnecting === 'function') {
            signalRConnection.onreconnecting((err)=>{
                console.warn('SignalR 正在重连...', err?.message || err);
            });
        }

        signalRConnection.onreconnected(async () => {
            try {
                if (deviceData?.equipmentCode) {
                    try { await signalRConnection.invoke('JoinEquipment', deviceData.equipmentCode); } catch(e) { /* ignore */ }
                }
                await signalRConnection.invoke('JoinDevice', deviceData.deviceCode);
                useServerRealtime = true;
                console.log('SignalR 已重连并重新加入分组');
                if (offlineTimer) { clearTimeout(offlineTimer); offlineTimer = null; }
                connectFailStreak = 0;
                setHeaderStatus('online');
                showTopProgress();
                try {
                    await loadWorkOrders();
                } catch (refreshErr) {
                    console.warn('重连后刷新工单失败', refreshErr);
                } finally {
                    doneTopProgress();
                }
            } catch (e) {
                console.warn('重连后加入分组失败:', e);
                setHeaderStatus('offline');
            }
        });

        signalRConnection.onclose((err) => {
            useServerRealtime = false;
            console.warn('SignalR 连接关闭，切换到本地模拟', err);
            // onclose 通常意味着自动重连已耗尽，此时可以按延时置灰
            if (offlineTimer) clearTimeout(offlineTimer);
            offlineTimer = setTimeout(()=>{ setHeaderStatus('offline'); }, OFFLINE_DELAY_MS);
            scheduleSignalRReconnect(5000);
        });
    } catch (err) {
        console.warn('SignalR 连接失败，5s 后重试。错误：', err);
        useServerRealtime = false;
        // 仅在连续失败达到阈值后才判定离线；否则保持当前状态（避免误判）
        connectFailStreak++;
        if (connectFailStreak >= OFFLINE_AFTER_FAILS) {
            if (offlineTimer) clearTimeout(offlineTimer);
            offlineTimer = setTimeout(()=>{ setHeaderStatus('offline'); }, OFFLINE_DELAY_MS);
        }
        scheduleSignalRReconnect(5000);
    }
}
// 多协议连接管理器
class MultiProtocolConnectionManager {
    constructor() {
        this.currentProtocol = 'signalr';
        this.protocols = ['signalr', 'sse', 'longpoll', 'shortpoll'];
        this.healthScores = {
            signalr: 100,
            sse: 80,
            longpoll: 70,
            shortpoll: 60
        };
        this.connectionAttempts = 0;
        this.maxAttempts = 3;
        this.isConnected = false;
        this.eventSource = null;
        this.pollingInterval = null;
        this.lastMessageId = null;
    }

    // 连接到最佳可用协议
    async connect() {
        console.log('开始多协议连接...');
        
        // 按优先级尝试连接
        for (const protocol of this.protocols) {
            try {
                await this.tryConnect(protocol);
                if (this.isConnected) {
                    console.log(`已连接到协议: ${protocol}`);
                    this.currentProtocol = protocol;
                    this.reportConnectionStatus('connected', protocol);
                    return;
                }
            } catch (error) {
                console.warn(`${protocol} 连接失败:`, error);
                this.updateHealthScore(protocol, -10);
            }
        }
        
        // 所有协议都失败
        console.error('所有连接协议都失败');
        this.reportConnectionStatus('failed', null);
    }

    // 尝试连接特定协议
    async tryConnect(protocol) {
        switch (protocol) {
            case 'signalr':
                await this.connectSignalR();
                break;
            case 'sse':
                await this.connectSSE();
                break;
            case 'longpoll':
                await this.connectLongPoll();
                break;
            case 'shortpoll':
                await this.connectShortPoll();
                break;
        }
    }

    // SignalR连接
    async connectSignalR() {
        if (!window.signalRConnection) {
            throw new Error('SignalR连接未初始化');
        }
        
        await window.signalRConnection.start();
        
        if (deviceData?.equipmentCode) {
            try { await window.signalRConnection.invoke('JoinEquipment', deviceData.equipmentCode); } catch(e) { console.warn('JoinEquipment 失败', e); }
        }
        await window.signalRConnection.invoke('JoinDevice', deviceData.deviceCode);
        
        this.isConnected = true;
        this.updateHealthScore('signalr', 5);
    }

    // SSE连接
    async connectSSE() {
        return new Promise((resolve, reject) => {
            try {
                const sseUrl = `/api/sse/connect/${deviceData.deviceCode}`;
                this.eventSource = new EventSource(sseUrl);
                
                this.eventSource.onopen = () => {
                    console.log('SSE连接已建立');
                    this.isConnected = true;
                    this.updateHealthScore('sse', 5);
                    resolve();
                };
                
                this.eventSource.onmessage = (event) => {
                    this.handleServerMessage(JSON.parse(event.data));
                };
                
                this.eventSource.onerror = (error) => {
                    console.error('SSE连接错误:', error);
                    this.isConnected = false;
                    this.updateHealthScore('sse', -10);
                    reject(error);
                };
                
                // 设置超时
                setTimeout(() => {
                    if (!this.isConnected) {
                        reject(new Error('SSE连接超时'));
                    }
                }, 10000);
                
            } catch (error) {
                reject(error);
            }
        });
    }

    // 长轮询连接
    async connectLongPoll() {
        try {
            const response = await fetch(`/api/polling/longpoll/${deviceData.deviceCode}${this.lastMessageId ? `?lastMessageId=${this.lastMessageId}` : ''}`);
            
            if (!response.ok) {
                throw new Error(`HTTP ${response.status}`);
            }
            
            const data = await response.json();
            
            if (data.success && data.messages) {
                data.messages.forEach(message => {
                    this.handleServerMessage(message);
                    this.lastMessageId = Math.max(this.lastMessageId || 0, message.id);
                });
                
                this.isConnected = true;
                this.updateHealthScore('longpoll', 3);
                
                // 继续长轮询
                setTimeout(() => this.connectLongPoll(), 100);
            }
            
        } catch (error) {
            console.warn('长轮询失败:', error);
            this.isConnected = false;
            this.updateHealthScore('longpoll', -5);
            
            // 失败后降级到短轮询
            setTimeout(() => this.connectShortPoll(), 1000);
        }
    }

    // 短轮询连接
    async connectShortPoll() {
        try {
            const response = await fetch(`/api/polling/shortpoll/${deviceData.deviceCode}${this.lastMessageId ? `?lastMessageId=${this.lastMessageId}` : ''}`);
            
            if (!response.ok) {
                throw new Error(`HTTP ${response.status}`);
            }
            
            const data = await response.json();
            
            if (data.success && data.messages) {
                data.messages.forEach(message => {
                    this.handleServerMessage(message);
                    this.lastMessageId = Math.max(this.lastMessageId || 0, message.id);
                });
                
                this.isConnected = true;
                this.updateHealthScore('shortpoll', 2);
            }
            
        } catch (error) {
            console.warn('短轮询失败:', error);
            this.isConnected = false;
            this.updateHealthScore('shortpoll', -3);
        }
        
        // 定期轮询
        setTimeout(() => this.connectShortPoll(), 5000);
    }

    // 处理服务器消息
    handleServerMessage(message) {
        if (message.eventType === 'WorkOrdersSnapshot') {
            handleWorkOrdersSnapshot(message.data);
        } else if (message.eventType === 'DocsQueueSnapshot') {
            handleDocsQueueSnapshot(message.data);
        }
    }

    // 更新协议健康度
    updateHealthScore(protocol, delta) {
        this.healthScores[protocol] = Math.max(0, Math.min(100, (this.healthScores[protocol] || 50) + delta));
        
        // 如果当前协议健康度太低，尝试切换到更好的协议
        if (protocol === this.currentProtocol && this.healthScores[protocol] < 50) {
            this.switchToBetterProtocol();
        }
    }

    // 切换到更好的协议
    async switchToBetterProtocol() {
        const sortedProtocols = Object.entries(this.healthScores)
            .sort(([,a], [,b]) => b - a)
            .map(([protocol]) => protocol);
        
        for (const protocol of sortedProtocols) {
            if (protocol !== this.currentProtocol && this.healthScores[protocol] > 60) {
                console.log(`协议降级: ${this.currentProtocol} -> ${protocol}`);
                await this.disconnect();
                await this.tryConnect(protocol);
                break;
            }
        }
    }

    // 断开连接
    async disconnect() {
        this.isConnected = false;
        
        if (this.eventSource) {
            this.eventSource.close();
            this.eventSource = null;
        }
        
        if (this.pollingInterval) {
            clearInterval(this.pollingInterval);
            this.pollingInterval = null;
        }
        
        if (window.signalRConnection) {
            try {
                await window.signalRConnection.stop();
            } catch (error) {
                console.warn('SignalR断开失败:', error);
            }
        }
    }

    // 报告连接状态
    reportConnectionStatus(status, protocol) {
        const statusMap = {
            connected: 'online',
            failed: 'offline',
            degraded: 'degraded'
        };
        
        setHeaderStatus(statusMap[status] || 'offline');
        
        // 在界面上显示当前协议
        const protocolIndicator = document.getElementById('protocolIndicator');
        if (protocolIndicator) {
            protocolIndicator.textContent = protocol ? `协议: ${protocol.toUpperCase()}` : '连接失败';
            protocolIndicator.className = `protocol-indicator ${status}`;
        }
    }
}

// 全局连接管理器实例
let connectionManager = null;

// 初始化多协议连接
async function setupMultiProtocolConnection() {
    if (!connectionManager) {
        connectionManager = new MultiProtocolConnectionManager();
    }
    
    try {
        await connectionManager.connect();
    } catch (error) {
        console.error('多协议连接失败:', error);
        setHeaderStatus('offline');
        
        // 重试连接
        setTimeout(setupMultiProtocolConnection, 5000);
    }
}

// 暴露给全局以便 CDN 异步加载后调用
if (typeof window !== 'undefined') {
    window.setupEsopSignalR = setupSignalR;
    window.setupMultiProtocolConnection = setupMultiProtocolConnection;
}

// ==== 本地工具函数（替代 MockData）====
function formatDateTime(dt) {
    const d = new Date(dt);
    const y = d.getFullYear();
    const m = String(d.getMonth()+1).padStart(2,'0');
    const day = String(d.getDate()).padStart(2,'0');
    const hh = String(d.getHours()).padStart(2,'0');
    const mm = String(d.getMinutes()).padStart(2,'0');
    const ss = String(d.getSeconds()).padStart(2,'0');
    return `${y}-${m}-${day} ${hh}:${mm}:${ss}`;
}

/// 获取工单状态配置
function getWorkOrderStatusConfig(status) {
    const s = (status||'').toUpperCase();
    switch(s){
        case 'PRODUCING': return { name: '生产中', code: 'producing' };
        case 'PAUSED': return { name: '已暂停', code: 'paused' };
        case 'COMPLETED': return { name: '已完成', code: 'completed' };
        case 'PENDING':
        default: return { name: '未开始', code: 'pending' };
    }
}

/// 获取文档状态配置
function getDocumentStatusConfig(status) {
    const s = (status||'').toLowerCase();
    if (s === 'downloading') return { name: '下载中', code: 'producing' };
    if (s === 'ready' || s === 'completed') return { name: '就绪', code: 'completed' };
    if (s === 'waiting' || s === 'pending') return { name: '等待', code: 'pending' };
    return { name: status || '-', code: 'pending' };
}

// 显示/隐藏设备信息弹窗
async function showDeviceInfoPopup() {
    const popup = document.getElementById('deviceInfoPopup');
    // 默认用本地缓存占位，随后用后端真实数据覆盖
    const setFields = (info) => {
        document.getElementById('popupDeviceCode').textContent = info.deviceCode || deviceData.deviceCode;
        document.getElementById('popupDeviceName').textContent = info.deviceName || deviceData.deviceName;
        document.getElementById('popupDeviceIP').textContent = info.ip || deviceData.ip;
        document.getElementById('popupDeviceMAC').textContent = info.mac || deviceData.mac || '-';
        const reg = info.registeredAt ? new Date(info.registeredAt) : new Date(deviceData.registeredAt);
        document.getElementById('popupRegisterTime').textContent = 
            `${reg.getFullYear()}-${String(reg.getMonth()+1).padStart(2,'0')}-${String(reg.getDate()).padStart(2,'0')} ` +
            `${String(reg.getHours()).padStart(2,'0')}:${String(reg.getMinutes()).padStart(2,'0')}:${String(reg.getSeconds()).padStart(2,'0')}`;
        // 工序/设备优先使用后端字段
        const procName = info.processName || equipmentData.processName;
        const procTypeName = (function(){
            // 将后端的 ProcessType/SJ/HJ/DPH 映射为中文名
            const map = { SJ:'塑胶', HJ:'焊接', DPH:'动平衡' };
            if (info.processType && map[info.processType]) return map[info.processType];
            return equipmentData.processType;
        })();
        document.getElementById('popupProcessType').textContent = procTypeName;
        document.getElementById('popupProcessName').textContent = procName || '-';
        document.getElementById('popupEquipmentCode').textContent = info.equipmentCode || equipmentData.equipmentCode || info.equipmentId || '-';
        document.getElementById('popupEquipmentName').textContent = info.equipmentName || equipmentData.equipmentName || '-';
    };

    // 先显示占位，再拉取真实数据
    setFields({});
    popup.classList.add('show');
    try {
        const latest = await (window.EsopApi?.getDeviceInfo(deviceData.deviceCode));
        if (latest && typeof latest === 'object') setFields(latest);
    } catch (err) {
        console.warn('获取设备信息失败，使用本地缓存：', err);
    }
}

// 隐藏设备信息弹窗
function hideDeviceInfoPopup() {
    document.getElementById('deviceInfoPopup').classList.remove('show');
}
