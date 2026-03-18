'use strict';
(function(){
  const STORAGE_ACTIVE = 'esop.admin.activeModule.v1';
  const STORAGE_SIDEBAR = 'esop.admin.sidebar.collapsed.v1';
  const STORAGE_TABS = 'esop.admin.openTabs.v1';
  const ADMIN_HEADER = { 'X-Admin-User': 'demo-admin' };

  const modules = {
    dashboard: { id: 'dashboard', title: '首页总览', icon: 'bi-speedometer2', type: 'internal-dashboard' },
    workorders: { id: 'workorders', title: '工单管理', icon: 'bi-clipboard-check', url: '/admin/WorkOrder/workorders.html' },
    documents: { id: 'documents', title: '文档管理', icon: 'bi-files', url: '/admin/Document/documents.html' },
  devices: { id: 'devices', title: '终端管理', icon: 'bi-display', url: '/admin/Device/devices.html' },
  pushlogs: { id: 'pushlogs', title: '推送日志', icon: 'bi-broadcast', url: '/admin/LogManage/push-logs.html' },
  syncjobs: { id: 'syncjobs', title: '同步作业管理', icon: 'bi-arrow-repeat', url: '/admin/LogManage/sync-jobs.html' },
    'process-equip': { id: 'process-equip', title: '工序设备管理', icon: 'bi-diagram-3', url: '/admin/Process/process-equipments.html' },
    'process-types': { id: 'process-types', title: '工序管理', icon: 'bi-collection', url: '/admin/Process/process-types.html' },
    'LogManage/device-logs.html': { id: 'LogManage/device-logs.html', title: '终端日志', icon: 'bi-phone', url: '/admin/LogManage/device-logs.html' },
    'LogManage/sync-job-logs.html': { id: 'LogManage/sync-job-logs.html', title: '同步作业日志', icon: 'bi-journal-text', url: '/admin/LogManage/sync-job-logs.html' },
    dictionaries: { id: 'dictionaries', title: '数据字典', icon: 'bi-journal-bookmark', url: '/admin/Dictionary/dictionaries.html' },
    users: { id: 'users', title: '用户管理', icon: 'bi-people', url: '/admin/User/users.html' },
    roles: { id: 'roles', title: '角色管理', icon: 'bi-person-badge', url: '/admin/Role/roles.html' },
    permissions: { id: 'permissions', title: '权限管理', icon: 'bi-shield-check', url: '/admin/Permission/permissions.html' },
    menus: { id: 'menus', title: '菜单管理', icon: 'bi-list', url: '/admin/Menu/menus.html' },
    settings: { id: 'settings', title: '系统设置', icon: 'bi-gear', type: 'internal-settings' }
  };

  const tabBar = document.getElementById('tabBar');
  const tabPanels = document.getElementById('tabPanels');
  const sidebar = document.getElementById('appSidebar');
  const sidebarToggle = document.getElementById('btnSidebarToggle');
  const aboutBtn = document.getElementById('btnAbout');
  const aboutModalEl = document.getElementById('aboutModal');
  const headerClock = document.getElementById('headerClock');
  const metaDevices = document.getElementById('metaDevices');
  const metaWorkorders = document.getElementById('metaWorkorders');
  const messageBtn = document.getElementById('btnMessageCenter');
  const messageBadge = document.getElementById('messageBadge');

  let metricsCache = {
    devicesOnline: 0,
    workordersActive: 0,
    documentsTotal: 0,
    alertsOpen: 0
  };

  function init(){
    document.querySelectorAll('#sidebarNav .nav-item').forEach(btn => {
      btn.addEventListener('click', () => openModule(btn.dataset.module));
    });
    sidebarToggle.addEventListener('click', toggleSidebar);
    if(aboutBtn && aboutModalEl && window.bootstrap){
      const aboutModal = new bootstrap.Modal(aboutModalEl);
      aboutBtn.addEventListener('click', () => aboutModal.show());
    }
    window.addEventListener('resize', syncSidebarState);
    document.addEventListener('click', closeSidebarOnOutsideClick);
    if(messageBtn){
      messageBtn.addEventListener('click', () => {
        openModule('pushlogs');
        if(messageBadge) messageBadge.classList.add('d-none');
      });
    }

    restoreSidebarState();
    ensureDashboardTab();
    restoreOpenTabs();

    const lastModule = safeGet(STORAGE_ACTIVE);
    if(lastModule && modules[lastModule]){
      openModule(lastModule);
    } else {
      activateTab('dashboard', true);
      persistOpenTabs();
    }

    startClock();
    fetchMetrics();
  }

  function ensureDashboardTab(){
    const existing = tabBar.querySelector('.tab-item[data-tab="dashboard"]');
    if(!existing){
      createTab(modules.dashboard);
    }
  }

  function restoreOpenTabs(){
    const stored = safeGet(STORAGE_TABS);
    if(!stored) return;
    let parsed;
    try {
      parsed = JSON.parse(stored);
    } catch (_) {
      return;
    }
    if(!Array.isArray(parsed)) return;
    parsed.forEach(id => {
      if(id === 'dashboard') return;
      if(!modules[id]) return;
      ensureTab(id);
    });
    persistOpenTabs();
  }

  function ensureTab(moduleId){
    const mod = modules[moduleId];
    if(!mod) return;
    const exists = tabBar.querySelector(`.tab-item[data-tab="${moduleId}"]`);
    if(!exists){
      createTab(mod);
    }
  }

  function openModule(moduleId){
    const mod = modules[moduleId];
    if(!mod) return;
    let tab = tabBar.querySelector(`.tab-item[data-tab="${moduleId}"]`);
    if(!tab){
      tab = createTab(mod);
    }
    activateTab(moduleId, true);
    persistOpenTabs();
    if(isMobile()){ sidebar.classList.remove('open'); }
  }

  function createTab(mod){
    const tab = document.createElement('div');
    tab.className = 'tab-item';
    tab.dataset.tab = mod.id;

    const mainBtn = document.createElement('button');
    mainBtn.type = 'button';
    mainBtn.className = 'tab-button';
    mainBtn.innerHTML = `<i class="bi ${mod.icon}"></i><span>${mod.title}</span>`;
    mainBtn.addEventListener('click', () => activateTab(mod.id, true));
    tab.appendChild(mainBtn);

    if(mod.id !== 'dashboard'){
      const closeBtn = document.createElement('button');
      closeBtn.type = 'button';
      closeBtn.className = 'tab-close';
      closeBtn.setAttribute('aria-label', '关闭标签页');
      closeBtn.innerHTML = '<i class="bi bi-x"></i>';
      closeBtn.addEventListener('click', evt => {
        evt.stopPropagation();
        closeTab(mod.id);
      });
      tab.appendChild(closeBtn);
    }

    tabBar.appendChild(tab);

    const panel = document.createElement('div');
    panel.className = 'tab-panel';
    panel.dataset.tab = mod.id;
    if(mod.url){
      const iframe = document.createElement('iframe');
      iframe.src = mod.url;
      iframe.title = mod.title;
      panel.appendChild(iframe);
    } else if(mod.type === 'internal-dashboard'){
      panel.appendChild(renderDashboard());
      applyMetrics();
    } else if(mod.type === 'internal-settings'){
      panel.appendChild(renderSettings());
    } else {
      panel.appendChild(document.createTextNode('模块暂未配置')); 
    }
    tabPanels.appendChild(panel);
    return tab;
  }

  function activateTab(moduleId, persist){
    tabBar.querySelectorAll('.tab-item').forEach(t => t.classList.toggle('active', t.dataset.tab === moduleId));
    tabPanels.querySelectorAll('.tab-panel').forEach(p => p.classList.toggle('active', p.dataset.tab === moduleId));
    highlightSidebar(moduleId);
    updateTitle(moduleId);
    if(persist){ safeSet(STORAGE_ACTIVE, moduleId); }
  }

  function closeTab(moduleId){
    if(moduleId === 'dashboard') return;
    const tab = tabBar.querySelector(`.tab-item[data-tab="${moduleId}"]`);
    const panel = tabPanels.querySelector(`.tab-panel[data-tab="${moduleId}"]`);
    if(tab) tab.remove();
    if(panel) panel.remove();
    const fallback = tabBar.querySelector('.tab-item:last-of-type');
    const target = fallback ? fallback.dataset.tab : 'dashboard';
    activateTab(target, true);
    persistOpenTabs();
  }

  function highlightSidebar(moduleId){
    document.querySelectorAll('#sidebarNav .nav-item').forEach(btn => {
      btn.classList.toggle('active', btn.dataset.module === moduleId);
    });
  }

  function updateTitle(moduleId){
    const mod = modules[moduleId];
    document.title = mod ? `ESOP 后台管理控制台 · ${mod.title}` : 'ESOP 后台管理控制台';
  }

  function toggleSidebar(){
    if(isMobile()){
      sidebar.classList.toggle('open');
      return;
    }
    const collapsed = sidebar.classList.toggle('collapsed');
    safeSet(STORAGE_SIDEBAR, collapsed ? '1' : '0');
  }

  function startClock(){
    const update = () => {
      if(!headerClock) return;
      headerClock.textContent = new Date().toLocaleString();
    };
    update();
    setInterval(update, 30000);
  }

  function fetchMetrics(){
    const workordersPromise = fetchDataset('/api/admin/workorders/list?pageIndex=1&pageSize=1');
    const devicesPromise = fetchDataset('/api/admin/devices/list?pageIndex=1&pageSize=1');
    const documentsPromise = fetchDataset('/api/admin/documents/list?pageIndex=1&pageSize=1');
    const failedPushPromise = fetchDataset('/api/admin/pushlogs?page=1&pageSize=1&status=Failed');
    const pendingPushPromise = fetchDataset('/api/admin/pushlogs?page=1&pageSize=1&status=Pending');

    Promise.all([workordersPromise, devicesPromise, documentsPromise, failedPushPromise, pendingPushPromise]).then(([wo, dev, doc, failedPush, pendingPush]) => {
      const workorderTotal = extractTotal(wo);
      const deviceTotal = extractTotal(dev);
      const documentTotal = extractTotal(doc);
      const failedTotal = extractTotal(failedPush);
      const pendingTotal = extractTotal(pendingPush);
      metricsCache = {
        workordersActive: workorderTotal,
        devicesOnline: deviceTotal,
        documentsTotal: documentTotal,
        alertsOpen: failedTotal + pendingTotal
      };
      applyMetrics();
    }).catch(() => {
      metricsCache = { workordersActive: 0, devicesOnline: 0, documentsTotal: 0, alertsOpen: 0 };
      applyMetrics();
    });
  }

  function fetchDataset(url){
    return fetch(url, { headers: ADMIN_HEADER }).then(r => {
      if(!r.ok) throw new Error('请求失败');
      return r.json();
    }).catch(() => null);
  }

  function extractTotal(result){
    if(!result) return 0;
    if(typeof result.total === 'number') return result.total;
    if(typeof result.Total === 'number') return result.Total;
    return 0;
  }

  function applyMetrics(){
    if(metaDevices) metaDevices.textContent = formatNumber(metricsCache.devicesOnline);
    if(metaWorkorders) metaWorkorders.textContent = formatNumber(metricsCache.workordersActive);
    const active = document.getElementById('metricActiveWorkorders');
    if(active) active.textContent = formatNumber(metricsCache.workordersActive);
    const docs = document.getElementById('metricDocuments');
    if(docs) docs.textContent = formatNumber(metricsCache.documentsTotal);
    const devicesEl = document.getElementById('metricDevices');
    if(devicesEl) devicesEl.textContent = formatNumber(metricsCache.devicesOnline);
    const alerts = document.getElementById('metricAlerts');
    if(alerts) alerts.textContent = formatNumber(metricsCache.alertsOpen);
    updateMessageBadge();
  }

  function updateMessageBadge(){
    if(!messageBadge) return;
    const count = metricsCache.alertsOpen;
    if(count > 0){
      messageBadge.textContent = formatNumber(count);
      messageBadge.classList.remove('d-none');
    } else {
      messageBadge.classList.add('d-none');
    }
  }

  function renderDashboard(){
    const wrapper = document.createElement('div');
    wrapper.className = 'dashboard';
    wrapper.innerHTML = `
      <div class="dashboard-grid">
        <div class="metric-card">
          <div class="metric-title">进行中工单</div>
          <div class="metric-value" id="metricActiveWorkorders">--</div>
          <div class="metric-trend"><i class="bi bi-graph-up-arrow me-1"></i>较昨日 +8%</div>
        </div>
        <div class="metric-card">
          <div class="metric-title">启用文档</div>
          <div class="metric-value" id="metricDocuments">--</div>
          <div class="metric-trend"><i class="bi bi-arrow-up-circle me-1"></i>新增 4</div>
        </div>
        <div class="metric-card">
          <div class="metric-title">在线终端</div>
          <div class="metric-value" id="metricDevices">--</div>
          <div class="metric-trend"><i class="bi bi-wifi me-1"></i>在线率 96%</div>
        </div>
        <div class="metric-card">
          <div class="metric-title">待处理告警</div>
          <div class="metric-value" id="metricAlerts">--</div>
          <div class="metric-trend down"><i class="bi bi-arrow-down-circle me-1"></i>较昨日 -5%</div>
        </div>
      </div>
      <div class="panel-card mt-4">
        <h5><i class="bi bi-lightning-charge-fill text-primary me-2"></i>实时协同监控</h5>
        <div class="audit-list">
          <div class="audit-item"><span>终端下载队列同步</span><span class="text-success">正常 · 2s 前</span></div>
          <div class="audit-item"><span>工单版本校验</span><span class="text-success">已完成 · 8s 前</span></div>
          <div class="audit-item"><span>设备心跳波动</span><span class="text-warning">观察中 · 35s 前</span></div>
        </div>
        <ul class="system-board mt-3">
          <li><span>最新上线终端</span><span class="text-primary">SJ-ESOP-1028</span></li>
          <li><span>文档推广待审批</span><span class="text-warning">3 项</span></li>
          <li><span>工序设备健康度</span><span class="text-success">98%</span></li>
        </ul>
      </div>
    `;
    return wrapper;
  }

  function renderSettings(){
    const wrapper = document.createElement('div');
    wrapper.className = 'settings-pane';
    wrapper.innerHTML = `
      <div class="settings-section">
        <h6><i class="bi bi-shield-lock me-2 text-primary"></i>安全策略</h6>
        <div class="settings-item"><i class="bi bi-check2-circle text-success"></i><div><strong>接口访问令牌</strong><br/>X-Admin-User Header 已启用并记录审计日志。</div></div>
        <div class="settings-item"><i class="bi bi-clock-history text-info"></i><div><strong>操作审计</strong><br/>关键操作写入日志表，支持按设备、工单追溯。</div></div>
        <div class="settings-item"><i class="bi bi-bell text-warning"></i><div><strong>异常告警路由</strong><br/>终端离线、文档同步失败触发企业微信推送。</div></div>
      </div>
      <div class="settings-section">
        <h6><i class="bi bi-diagram-3 me-2 text-primary"></i>平台集成</h6>
        <div class="settings-item"><i class="bi bi-hdd-network text-success"></i><div><strong>实时推送</strong><br/>SignalR Hub 聚合工单、文档版本变更；支持按工序设备分发。</div></div>
        <div class="settings-item"><i class="bi bi-cloud-arrow-up text-info"></i><div><strong>文档存储</strong><br/>支持本地与 FTP 双写，自动生成版本索引。</div></div>
        <div class="settings-item"><i class="bi bi-gear-wide-connected text-secondary"></i><div><strong>自动化任务</strong><br/>凌晨执行数据归档、日志压缩与指标同步。</div></div>
      </div>
    `;
    return wrapper;
  }

  function restoreSidebarState(){
    if(isMobile()){
      sidebar.classList.remove('collapsed');
      return;
    }
    const collapsed = safeGet(STORAGE_SIDEBAR) === '1';
    sidebar.classList.toggle('collapsed', collapsed);
  }

  function syncSidebarState(){
    if(isMobile()){
      sidebar.classList.remove('collapsed');
    } else {
      sidebar.classList.remove('open');
      restoreSidebarState();
    }
  }

  function closeSidebarOnOutsideClick(evt){
    if(!isMobile()) return;
    if(!sidebar.classList.contains('open')) return;
  if(sidebar.contains(evt.target) || sidebarToggle.contains(evt.target)) return;
    sidebar.classList.remove('open');
  }

  function isMobile(){
    return window.innerWidth <= 960;
  }

  function formatNumber(value){
    if(value === undefined || value === null) return '--';
    if(Number.isNaN(Number(value))) return '--';
    return new Intl.NumberFormat('zh-CN').format(Number(value));
  }

  function safeSet(key, value){
    try { localStorage.setItem(key, value); } catch (_) { /* ignore */ }
  }

  function safeGet(key){
    try { return localStorage.getItem(key); } catch (_) { return null; }
  }

  function persistOpenTabs(){
    const ids = Array.from(tabBar.querySelectorAll('.tab-item'))
      .map(t => t.dataset.tab)
      .filter(Boolean);
    safeSet(STORAGE_TABS, JSON.stringify(ids));
  }

  init();
})();
