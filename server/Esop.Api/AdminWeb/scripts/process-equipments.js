// 工序设备管理页面交互逻辑
(() => {
  const API_BASE = '/api/admin/process-equipments';
  const ADMIN_HEADERS = Object.freeze({ 'X-Admin-User': 'dev-admin' });
  const JSON_HEADERS = Object.freeze({ 'X-Admin-User': 'dev-admin', 'Content-Type': 'application/json' });

  const state = {
    pageIndex: 1,
    pageSize: 20,
    total: 0,
    processTypes: [],
    editingId: null
  };

  const $processFilter = $('#processFilter');
  const $searchInput = $('#searchInput');
  const $statusFilter = $('#statusFilter');
  const $tableBody = $('#equipTable tbody');
  const $pager = $('#pager');
  const $chkAll = $('#chkAll');
  const $btnBatchDelete = $('#btnBatchDelete');
  const $summary = $('#summary');
  const $opMsg = $('#opMsg');
  const $formError = $('#formError');
  const $modalProcessType = $('#fProcessType');
  const $modalNumber = $('#fNumber');
  const $modalName = $('#fName');
  const $modalRemark = $('#fRemark');
  const $modalEnabled = $('#fEnabled');
  const modalEl = document.getElementById('equipModal');
  const modal = new bootstrap.Modal(modalEl);
  const form = document.getElementById('equipForm');

  init();

  function init() {
    bindEvents();
    renderLoading();
    loadProcessTypes()
      .catch(err => showError('工序类型加载失败', err))
      .finally(() => loadList());
    modalEl.addEventListener('hidden.bs.modal', resetForm);
  }

  function bindEvents() {
    $('#btnSearch').on('click', () => { state.pageIndex = 1; loadList(); });
    $searchInput.on('keydown', (e) => { if (e.key === 'Enter') { state.pageIndex = 1; loadList(); } });
    $processFilter.on('change', () => { state.pageIndex = 1; loadList(); });
  $statusFilter.on('change', () => { state.pageIndex = 1; loadList(); });
    $('#btnCreate').on('click', openCreate);
    $('#btnSaveEquip').on('click', save);
    $btnBatchDelete.on('click', batchDelete);
    $chkAll.on('change', () => {
      const checked = $chkAll.is(':checked');
      $tableBody.find('.rowChk').prop('checked', checked);
      syncSelection();
    });
    $tableBody.on('change', '.rowChk', syncSelection);
    $tableBody.on('click', '.btn-edit', (e) => {
      const id = $(e.currentTarget).closest('tr').data('id');
      openEdit(id);
    });
    $tableBody.on('click', '.btn-del', (e) => {
      const id = $(e.currentTarget).closest('tr').data('id');
      deleteOne(id);
    });
    $tableBody.on('click', '.btn-bind-toggle', (e) => {
      const $row = $(e.currentTarget).closest('tr');
      const item = $row.data('item');
      if (item) {
        toggleBind(item.id, !!item.isBound);
      }
    });
  }

  async function loadProcessTypes() {
    const data = await requestJson('/api/process/types');
    state.processTypes = Array.isArray(data) ? data : [];
    renderProcessTypeOptions();
  }

  function renderProcessTypeOptions() {
    $processFilter.empty().append($('<option />').val('').text('全部工序'));
    $modalProcessType.empty();
    if (!state.processTypes.length) {
      $modalProcessType.append($('<option />').val('').text('请先维护工序类型'));
      $modalProcessType.prop('disabled', true);
      return;
    }
    $modalProcessType.prop('disabled', false);
    state.processTypes.forEach(pt => {
      const code = readProp(pt, ['code', 'Code']) || '';
      if (!code) return;
      const name = readProp(pt, ['name', 'Name']) || '';
      const display = name && name !== code ? `${code} - ${name}` : code;
      $processFilter.append($('<option />').val(code).text(code));
      $modalProcessType.append($('<option />').val(code).text(display));
    });
  }

  async function loadList() {
    $summary.text('加载中...');
    renderLoading();
    const params = new URLSearchParams({
      pageIndex: state.pageIndex,
      pageSize: state.pageSize
    });
    const processType = ($processFilter.val() || '').trim();
    const search = ($searchInput.val() || '').trim();
  const status = ($statusFilter.val() || '').trim();
    if (processType) params.append('processType', processType);
    if (search) params.append('search', search);
  if (status) params.append('status', status);
    try {
      const data = await requestJson(`${API_BASE}/list?${params.toString()}`);
      const items = Array.isArray(data?.items) ? data.items : [];
      const total = Number(data?.total ?? items.length ?? 0);
      const pageIndex = Number(data?.pageIndex ?? state.pageIndex);
      const pageSize = Number(data?.pageSize ?? state.pageSize);
      state.total = Number.isFinite(total) ? total : 0;
      state.pageIndex = Number.isFinite(pageIndex) && pageIndex > 0 ? pageIndex : 1;
      state.pageSize = Number.isFinite(pageSize) && pageSize > 0 ? pageSize : state.pageSize;
      if (state.total > 0 && items.length === 0 && state.pageIndex > 1) {
        const lastPage = Math.max(1, Math.ceil(state.total / state.pageSize));
        if (state.pageIndex !== lastPage) {
          state.pageIndex = lastPage;
          return loadList();
        }
      }
      renderRows(items);
      renderPager();
      updateSummary();
      showMessage('');
    } catch (err) {
      renderErrorRow(err?.message || '加载失败');
      showError('列表加载失败', err);
    }
  }

  function renderRows(items) {
    $tableBody.empty();
    if (!items.length) {
      const $row = $('<tr />');
      $row.append($('<td />', { colspan: 12, class: 'text-center text-muted' }).text('无数据'));
      $tableBody.append($row);
      $chkAll.prop('checked', false);
      $btnBatchDelete.prop('disabled', true);
      return;
    }
    items.forEach(item => {
      const rowData = {
        id: item.id,
        processType: item.processType,
        number: item.number,
        name: item.name,
        isEnabled: !!item.isEnabled,
        isBound: !!item.isBound,
        remark: item.remark ?? '',
        createdBy: item.createdBy ?? '',
        createdAt: item.createdAt ?? null,
        updatedBy: item.updatedBy ?? '',
        updatedAt: item.updatedAt ?? null
      };
      const $row = $('<tr />').attr('data-id', rowData.id).data('item', rowData);
      const $checkCell = $('<td />');
      const $checkbox = $('<input />', { type: 'checkbox', class: 'form-check-input rowChk', 'data-id': rowData.id });
      $checkCell.append($checkbox);
      $row.append($checkCell);
      $row.append($('<td />').text(rowData.processType || ''));
      $row.append($('<td />').text(rowData.number || ''));
      $row.append($('<td />').text(rowData.name || ''));
  $row.append($('<td />').text(rowData.remark ? rowData.remark : '—'));
      const $enabled = $('<span />').addClass(`badge status-badge ${rowData.isEnabled ? 'bg-success' : 'bg-secondary'}`).text(rowData.isEnabled ? '启用' : '停用');
      $row.append($('<td />').append($enabled));
      const $bind = $('<span />').addClass(`badge status-badge ${rowData.isBound ? 'bg-warning text-dark' : 'bg-light border text-body-secondary'}`).text(rowData.isBound ? '已绑定' : '未绑定');
      $row.append($('<td />').append($bind));
  $row.append($('<td />').text(rowData.createdBy || '—'));
  $row.append($('<td />').text(formatDateTime(rowData.createdAt)));
  $row.append($('<td />').text(rowData.updatedBy || '—'));
  $row.append($('<td />').text(formatDateTime(rowData.updatedAt)));
      const $actions = $('<td />');
      const $editBtn = $('<button />', { type: 'button', class: 'btn btn-sm btn-outline-primary me-1 btn-edit' }).text('编辑');
      const $bindBtn = $('<button />', { type: 'button', class: 'btn btn-sm btn-outline-secondary me-1 btn-bind-toggle' }).text(rowData.isBound ? '解绑' : '绑定');
      const $delBtn = $('<button />', { type: 'button', class: 'btn btn-sm btn-outline-danger btn-del' }).text('删除');
      $actions.append($editBtn, $bindBtn, $delBtn);
      $row.append($actions);
      $tableBody.append($row);
    });
    $chkAll.prop('checked', false);
    $btnBatchDelete.prop('disabled', true);
    syncSelection();
  }

  function renderPager() {
    const totalPages = Math.max(1, Math.ceil(state.total / state.pageSize));
    $pager.empty();
    if (totalPages <= 1) {
      return;
    }
    const createPageItem = (page, label, disabled = false, active = false) => {
      const $li = $('<li />').addClass('page-item');
      if (disabled) $li.addClass('disabled');
      if (active) $li.addClass('active');
      const $a = $('<a />').addClass('page-link').attr('href', '#').text(label);
      if (!disabled) {
        $a.on('click', (e) => {
          e.preventDefault();
          if (page !== state.pageIndex) {
            state.pageIndex = page;
            loadList();
          }
        });
      }
      $li.append($a);
      $pager.append($li);
    };
    createPageItem(Math.max(1, state.pageIndex - 1), '«', state.pageIndex === 1);
    const maxButtons = 7;
    let start = Math.max(1, state.pageIndex - Math.floor(maxButtons / 2));
    let end = start + maxButtons - 1;
    if (end > totalPages) {
      end = totalPages;
      start = Math.max(1, end - maxButtons + 1);
    }
    for (let page = start; page <= end; page += 1) {
      createPageItem(page, page, false, page === state.pageIndex);
    }
    createPageItem(Math.min(totalPages, state.pageIndex + 1), '»', state.pageIndex === totalPages);
  }

  function renderLoading() {
    const $row = $('<tr />');
    $row.append($('<td />', { colspan: 12, class: 'text-center text-secondary' }).text('加载中...'));
    $tableBody.html($row);
    $chkAll.prop('checked', false);
    $btnBatchDelete.prop('disabled', true);
  }

  function renderErrorRow(message) {
    const $row = $('<tr />');
    $row.append($('<td />', { colspan: 12, class: 'text-center text-danger' }).text(message));
    $tableBody.html($row);
    $chkAll.prop('checked', false);
    $btnBatchDelete.prop('disabled', true);
  }

  function updateSummary() {
    if (!state.total) {
      $summary.text('无记录');
      return;
    }
    const start = (state.pageIndex - 1) * state.pageSize + 1;
    const end = Math.min(state.total, start + state.pageSize - 1);
    $summary.text(`显示 ${start}-${end} / 共 ${state.total} 条`);
  }

  function syncSelection() {
    const $rows = $tableBody.find('tr');
    $rows.removeClass('selected');
    const $checked = $tableBody.find('.rowChk:checked');
    $checked.each((_, el) => $(el).closest('tr').addClass('selected'));
    $btnBatchDelete.prop('disabled', $checked.length === 0);
    if ($checked.length === 0) {
      $chkAll.prop('checked', false);
    } else if ($checked.length === $tableBody.find('.rowChk').length) {
      $chkAll.prop('checked', true);
    } else {
      $chkAll.prop('checked', false);
    }
  }

  function openCreate() {
    resetForm();
    $('#modalTitle').text('新建设备');
    if (!state.processTypes.length) {
      showMessage('请先维护工序类型后再创建设备', 'warning');
      return;
    }
    modal.show();
  }

  function openEdit(id) {
    const item = findRowData(id);
    if (!item) return;
    state.editingId = id;
    $('#modalTitle').text('编辑设备');
    ensureFormOption(item.processType);
    $modalProcessType.val(item.processType || '').prop('disabled', true);
    $modalNumber.val(item.number || '').prop('disabled', true);
    $modalName.val(item.name || '');
    $modalRemark.val(item.remark || '');
    $modalEnabled.prop('checked', !!item.isEnabled);
    $formError.text('');
    modal.show();
  }

  async function save() {
    $formError.text('');
    const dto = {
      processType: ($modalProcessType.val() || '').trim(),
      number: ($modalNumber.val() || '').trim(),
      name: ($modalName.val() || '').trim(),
      isEnabled: $modalEnabled.is(':checked'),
      remark: ($modalRemark.val() || '').trim()
    };
    if (!dto.processType || !dto.number || !dto.name) {
      $formError.text('必填项不能为空');
      return;
    }
    if (dto.remark.length > 200) {
      $formError.text('备注长度不能超过200字符');
      return;
    }
    try {
      if (state.editingId) {
        await requestJson(`${API_BASE}/${state.editingId}`, {
          method: 'PUT',
          headers: JSON_HEADERS,
          body: JSON.stringify({ name: dto.name, isEnabled: dto.isEnabled, remark: dto.remark })
        });
        showMessage('保存成功', 'success');
      } else {
        await requestJson(API_BASE, {
          method: 'POST',
          headers: JSON_HEADERS,
          body: JSON.stringify(dto)
        });
        showMessage('新建设备成功', 'success');
      }
      modal.hide();
      loadList();
    } catch (err) {
      $formError.text(err?.message || '保存失败');
    }
  }

  async function deleteOne(id) {
    if (!id || !window.confirm('确认删除该设备?')) return;
    try {
      await requestJson(`${API_BASE}/${id}`, { method: 'DELETE', headers: ADMIN_HEADERS });
      showMessage('删除成功', 'success');
      loadList();
    } catch (err) {
      showError('删除失败', err);
    }
  }

  async function toggleBind(id, isBound) {
    try {
      await requestJson(`${API_BASE}/${id}/bind-status`, {
        method: 'POST',
        headers: JSON_HEADERS,
        body: JSON.stringify({ isBound: !isBound })
      });
      showMessage(!isBound ? '绑定成功' : '已解绑', 'success');
      loadList();
    } catch (err) {
      showError('绑定状态更新失败', err);
    }
  }

  async function batchDelete() {
    const ids = $tableBody.find('.rowChk:checked').map((_, el) => $(el).data('id')).get();
    if (!ids.length) {
      showMessage('请先勾选至少一条', 'warning');
      return;
    }
    if (!window.confirm(`确认批量删除选中的 ${ids.length} 条?`)) return;
    try {
      const res = await requestJson(`${API_BASE}/batch-delete`, {
        method: 'POST',
        headers: JSON_HEADERS,
        body: JSON.stringify({ ids })
      });
      const successCount = Number(res?.successCount ?? 0);
      const failedCount = Number(res?.failedCount ?? 0);
      const type = failedCount > 0 ? 'warning' : 'success';
      showMessage(`成功 ${successCount} 条，失败 ${failedCount} 条`, type);
      loadList();
    } catch (err) {
      showError('批量删除失败', err);
    }
  }

  function resetForm() {
    state.editingId = null;
    form.reset();
    $modalProcessType.prop('disabled', state.processTypes.length === 0);
    $modalNumber.prop('disabled', false);
    $modalRemark.val('');
    $formError.text('');
  }

  function ensureFormOption(processType) {
    if (!processType) return;
    const exists = $modalProcessType.find('option').filter((_, opt) => $(opt).val() === processType).length > 0;
    if (!exists) {
      $modalProcessType.append($('<option />').val(processType).text(processType));
    }
  }

  function findRowData(id) {
    if (!id) return null;
    const $row = $tableBody.find('tr').filter((_, el) => $(el).data('id') === id).first();
    return $row.length ? ($row.data('item') || null) : null;
  }

  function readProp(obj, keys) {
    if (!obj) return '';
    for (const key of keys) {
      if (Object.prototype.hasOwnProperty.call(obj, key)) {
        const value = obj[key];
        if (value !== undefined && value !== null) return String(value);
      }
    }
    return '';
  }

  function showMessage(message, type = 'info') {
    const cls = {
      info: 'text-secondary',
      success: 'text-success',
      error: 'text-danger',
      warning: 'text-warning'
    };
    $opMsg.removeClass('text-secondary text-success text-danger text-warning')
      .addClass(cls[type] || 'text-secondary')
      .text(message || '');
  }

  function showError(context, error) {
    const message = error?.message || error || '操作失败';
    console.error(context, error);
    showMessage(`${context}: ${message}`, 'error');
  }

  async function requestJson(url, options = {}) {
    const res = await fetch(url, options);
    const contentType = res.headers.get('content-type') || '';
    const isJson = contentType.includes('application/json');
    let payload = null;
    if (res.status !== 204) {
      if (isJson) {
        payload = await res.json().catch(() => null);
      } else {
        const text = await res.text().catch(() => '');
        payload = text || null;
      }
    }
    if (!res.ok) {
      const message = isJson
        ? payload?.message || payload?.error || (typeof payload === 'string' ? payload : '')
        : (typeof payload === 'string' ? payload : '');
      throw new Error(message || `${res.status} ${res.statusText}`);
    }
    return payload;
  }

  function formatDateTime(value) {
    if (!value) return '—';
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) return '—';
    return date.toLocaleString('zh-CN', { hour12: false });
  }
})();