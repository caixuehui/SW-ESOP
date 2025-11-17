// ESOP 前端 API 封装（支持同源 & 回退到 Mock）
// 说明：默认与后端同源部署（由后端托管 demo 目录），否则请将 API_BASE 指向后端地址。

const API_BASE = window.ESOP_API_BASE || '';

async function apiGet(path) {
    const url = `${API_BASE}/api${path}`;
    const resp = await fetch(url, { cache: 'no-cache' });
    if (!resp.ok) throw new Error(`GET ${path} ${resp.status}`);
    return await resp.json();
}

async function apiPost(path, body) {
    const url = `${API_BASE}/api${path}`;
    const resp = await fetch(url, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body)
    });
    if (!resp.ok) throw new Error(`POST ${path} ${resp.status}`);
    return await resp.json();
}

const EsopApi = {
    baseUrl: API_BASE,
    // 工序
    async getProcessTypes() {
        // 不再提供前端内置模拟数据；若接口失败，则返回空数组由页面提示
        try { return await apiGet('/process/types'); } catch { return []; }
    },
    async getEquipments(processType) {
        try { return await apiGet(`/process/equipments?processType=${encodeURIComponent(processType)}`); } catch { return []; }
    },
    // 设备
    async getRegisterSuggestion(ip, mac, processType, equipmentId) {
        return await apiGet(`/devices/register-info?ip=${encodeURIComponent(ip)}&mac=${encodeURIComponent(mac||'')}&processType=${encodeURIComponent(processType)}&equipmentId=${encodeURIComponent(equipmentId||'')}`);
    },
    async registerDevice(payload) { return await apiPost('/devices/register', payload); },
    async loginDevice(payload) { return await apiPost('/devices/login', payload); },
    async getDeviceInfo(deviceCode) { return await apiGet(`/devices/${encodeURIComponent(deviceCode)}`); },
    // 工单
    async getTodayWorkOrders(deviceCode) {
        try { return await apiGet(`/workorders/today?deviceCode=${encodeURIComponent(deviceCode)}`); } catch { return []; }
    },
    // 文档队列（可按设备过滤）
    async getDocQueue(deviceCode) {
        const q = deviceCode ? `?deviceCode=${encodeURIComponent(deviceCode)}` : '';
        try { return await apiGet(`/documents/queue${q}`); } catch { return []; }
    }
};

// 挂载到全局
if (typeof window !== 'undefined') window.EsopApi = EsopApi;
