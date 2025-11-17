'use strict';
// 工单管理前端脚本：列表、创建/编辑、文档关联，以及关联文档的版本维护
(function(){
  const ADMIN_USER = 'demo-admin';
  const api = {
    list: '/api/admin/workorders/list',
    get: id => `/api/admin/workorders/${id}`,
    create: '/api/admin/workorders',
    update: id => `/api/admin/workorders/${id}`,
    delete: id => `/api/admin/workorders/${id}`,
    documents: id => `/api/admin/workorders/${id}/documents`,
    linkDocument: id => `/api/admin/workorders/${id}/documents`,
    unlinkDocument: (id, docId) => `/api/admin/workorders/${id}/documents/${docId}`,
    updateDocVersion: (id, docId) => `/api/admin/workorders/${id}/documents/${docId}`,
    documentsSearch: '/api/admin/documents/list',
    equipments: '/api/admin/process-equipments/list'
  };

  const statusOptions = [
    { value: 'Planned', label: '计划 (Planned)' },
    { value: 'Producing', label: '生产中 (Producing)' },
    { value: 'Paused', label: '暂停 (Paused)' },
    { value: 'Completed', label: '完成 (Completed)' }
  ];

  let pageIndex = 1;
  let pageSize = 20;
  let total = 0;
  let currentWorkOrderId = null;
  let docTypesCache = [];
  let docTypesLoaded = false;
  let docSearchPage = 1;
  let docSearchTotal = 0;
  let linkSelectedDoc = null;
  let currentDocForUpdate = null;
  const pushStatusCache = new Map();
  const pushStatusLoading = new Set();
  const pushSummaryLastEl = document.getElementById('pushSummaryLast');
  const pushSummaryFailEl = document.getElementById('pushSummaryFail');
  const pushSummaryRefreshBtn = document.getElementById('btnPushSummaryRefresh');
  const pushSummaryViewBtn = document.getElementById('btnPushSummaryView');
  let pushSummaryState = { lastSuccess: null, lastFailure: null };
  let equipmentChoices = null;
  let equipmentOptionsCache = [];
  let equipmentSearchTimer = null;
  let equipmentFetchToken = 0;
  let equipmentLastSearch = '';
  let equipmentCurrentSelection = null;

  function init(){
    if(window.AdminDatetimePicker){
      window.AdminDatetimePicker.refresh(document.body);
    }
    populateStatusSelects();
    initEquipmentPicker();
    bindEvents();
    loadData();
    refreshPushSummary();
  }

  function populateStatusSelects(){
    const filterSel = $('#filterStatus');
    filterSel.empty();
    filterSel.append($('<option>').val('').text('工单状态(全部)'));
    statusOptions.forEach(opt => filterSel.append($('<option>').val(opt.value).text(opt.label)));

    const statusSel = $('#wStatus');
    statusSel.empty();
    statusOptions.forEach(opt => statusSel.append($('<option>').val(opt.value).text(opt.label)));
    statusSel.val('Planned');
  }

  function bindEvents(){
    $('#btnSearch').on('click', ()=>{ pageIndex = 1; loadData(); });
    $('#btnReset').on('click', ()=>{ resetFilters(); pageIndex = 1; loadData(); });
    $('#btnCreate').on('click', openCreateWorkOrder);
    $('#btnSaveWorkOrder').on('click', saveWorkOrder);
    $('#btnRefreshDocs').on('click', ()=> loadDocLinks());
    $('#btnLinkDoc').on('click', openLinkDocModal);
    $('#btnSearchDocs').on('click', ()=> searchDocs(true));
    $('#btnConfirmLinkDoc').on('click', confirmLinkDoc);
    $('#btnUpdateDocVersion').on('click', submitDocVersionUpdate);

    $('.toolbar input').on('keyup', e => { if(e.key === 'Enter'){ pageIndex = 1; loadData(); }});

    $(document).on('click', '.page-link[data-page]', e => {
      const p = parseInt($(e.currentTarget).attr('data-page'), 10);
      if(!isNaN(p) && p !== pageIndex){ pageIndex = p; loadData(); }
    });

    $(document).on('click', '.btn-edit-workorder', e => {
      const id = $(e.currentTarget).closest('tr').data('id');
      if(id) openEditWorkOrder(id);
    });
    $(document).on('click', '.btn-docs', e => {
      const id = $(e.currentTarget).closest('tr').data('id');
      if(id) openDocsModal(id);
    });
    $(document).on('click', '.btn-delete-workorder', e => {
      const id = $(e.currentTarget).closest('tr').data('id');
      if(id) deleteWorkOrder(id);
    });

    $(document).on('click', '#linkDocPager .page-link[data-page]', e => {
      const p = parseInt($(e.currentTarget).attr('data-page'), 10);
      if(!isNaN(p) && p !== docSearchPage){ docSearchPage = p; searchDocs(false); }
    });

    $(document).on('click', '.btn-select-doc', e => {
      const tr = $(e.currentTarget).closest('tr');
      selectDoc(tr);
    });
    $(document).on('click', '.btn-doc-version', e => {
      const tr = $(e.currentTarget).closest('tr');
      const doc = tr.data('doc');
      if(doc) openUpdateDocVersion(doc);
    });
    $(document).on('click', '.btn-doc-unlink', e => {
      const tr = $(e.currentTarget).closest('tr');
      const doc = tr.data('doc');
      if(doc) unlinkDoc(doc);
    });

    if(pushSummaryRefreshBtn){
      pushSummaryRefreshBtn.addEventListener('click', e => {
        e.preventDefault();
        refreshPushSummary();
        refreshPushStatusIndicators(true);
      });
    }
    if(pushSummaryViewBtn){
      pushSummaryViewBtn.addEventListener('click', () => {
        window.open('/admin/LogManage/push-logs.html', '_blank');
      });
    }
  }

  function initEquipmentPicker(){
    const selectEl = document.getElementById('wEquipmentSelect');
    if(!selectEl || typeof Choices === 'undefined') return;
    if(equipmentChoices) return;
    equipmentChoices = new Choices(selectEl, {
      searchEnabled: true,
      shouldSort: false,
      itemSelectText: '',
      searchResultLimit: 50,
      placeholderValue: '选择工序设备',
      searchPlaceholderValue: '输入编号或名称',
      allowHTML: true,
      removeItemButton: true
    });
    selectEl.addEventListener('search', handleEquipmentSearch);
    selectEl.addEventListener('showDropdown', handleEquipmentDropdownShow);
    selectEl.addEventListener('change', syncEquipmentSelection);
    selectEl.addEventListener('removeItem', syncEquipmentSelection);
  }

  function handleEquipmentDropdownShow(){
    if(!equipmentOptionsCache.length){
      requestEquipmentOptions('', true);
    }
  }

  function handleEquipmentSearch(event){
    const raw = event?.detail?.value ?? '';
    if(equipmentSearchTimer){
      clearTimeout(equipmentSearchTimer);
    }
    equipmentSearchTimer = window.setTimeout(() => {
      requestEquipmentOptions(raw.trim(), true);
    }, 250);
  }

  function requestEquipmentOptions(keyword, preserveSelection){
    if(!equipmentChoices) return Promise.resolve([]);
    const term = keyword || '';
    const params = new URLSearchParams({ pageIndex: '1', pageSize: '50' });
    if(term) params.append('search', term);
    equipmentLastSearch = term;
    const token = ++equipmentFetchToken;
    return fetchJson(`${api.equipments}?${params.toString()}`).then(res => {
      if(token !== equipmentFetchToken) return [];
      const items = (res?.items ?? res?.Items ?? []).map(normalizeEquipmentItem).filter(Boolean);
      equipmentOptionsCache = items;
      updateEquipmentChoices(items, preserveSelection);
      return items;
    }).catch(() => []);
  }

  function updateEquipmentChoices(items, preserveSelection){
    if(!equipmentChoices) return;
    const selectedId = preserveSelection ? getSelectedEquipmentId() : null;
    const prepared = items.map(item => buildEquipmentChoice(item, selectedId));
    equipmentChoices.setChoices(prepared, 'value', 'label', true);
    if(selectedId){
      const match = items.find(item => item.id === selectedId || item.number === selectedId);
      if(match){
        equipmentChoices.setChoiceByValue(match.id || match.number);
        setCurrentEquipment(match);
      } else if(equipmentCurrentSelection && (equipmentCurrentSelection.id === selectedId || (!equipmentCurrentSelection.id && equipmentCurrentSelection.number === selectedId))){
        ensureSelectedChoice(equipmentCurrentSelection);
      }
    } else {
      equipmentChoices.removeActiveItems();
      setCurrentEquipment(null);
    }
  }

  function buildEquipmentChoice(item, selectedId){
    const value = item.id || item.number;
    return {
      value,
      label: renderEquipmentChoiceLabel(item),
      selected: Boolean(selectedId && value && selectedId === value),
      customProperties: {
        id: item.id,
        number: item.number,
        name: item.name,
        isEnabled: item.isEnabled,
        isBound: item.isBound
      }
    };
  }

  function renderEquipmentChoiceLabel(item){
    const colorClass = getEquipmentColorClass(item);
    const nameSection = item.name ? `<span class="equip-choice-name">${esc(item.name)}</span>` : '<span class="equip-choice-name text-muted">--</span>';
    const statusText = `${item.isBound ? '已绑定' : '未绑定'} · ${item.isEnabled ? '启用' : '停用'}`;
    return `<span class="equip-choice ${colorClass}"><span class="equip-choice-dot"></span><span class="equip-choice-main mono">${esc(item.number || '')}</span>${nameSection}<span class="equip-choice-status">${esc(statusText)}</span></span>`;
  }

  function getEquipmentColorClass(item){
    const bound = !!item.isBound;
    const enabled = !!item.isEnabled;
    if(bound && enabled) return 'equip-choice--green';
    if(!bound && enabled) return 'equip-choice--yellow';
    if(bound && !enabled) return 'equip-choice--gray';
    return 'equip-choice--black';
  }

  function syncEquipmentSelection(evt){
    if(!equipmentChoices) return;
    const values = equipmentChoices.getValue();
    if(!values || (Array.isArray(values) && values.length === 0)){
      setCurrentEquipment(null);
      return;
    }

    let choice = null;
    if(Array.isArray(values)){
      choice = values[0];
    } else {
      choice = values;
    }

    if(!choice){
      setCurrentEquipment(null);
      return;
    }

    let meta = null;
    if(typeof choice === 'string'){
      meta = resolveEquipmentByValue(choice, evt?.detail?.customProperties);
    } else if(typeof choice === 'object'){
      const props = choice.customProperties || evt?.detail?.customProperties || {};
      meta = normalizeEquipmentItem({
        id: props.id ?? choice.value,
        number: props.number ?? choice.value,
        name: props.name,
        isEnabled: props.isEnabled,
        isBound: props.isBound
      });
      if((!meta.id || !meta.number) && choice.value){
        const fallback = resolveEquipmentByValue(choice.value, props);
        if(fallback) meta = fallback;
      }
    }

    if(!meta || (!meta.id && !meta.number)){
      setCurrentEquipment(null);
      return;
    }
    setCurrentEquipment(meta);
  }

  function resolveEquipmentByValue(value, props){
    if(!value) return null;
    const found = equipmentOptionsCache.find(item => item.id === value || item.number === value);
    if(found) return found;
    if(props && (props.id || props.number)){
      return normalizeEquipmentItem({
        id: props.id ?? value,
        number: props.number ?? value,
        name: props.name,
        isEnabled: props.isEnabled,
        isBound: props.isBound
      });
    }
    if(equipmentCurrentSelection && (equipmentCurrentSelection.id === value || equipmentCurrentSelection.number === value)){
      return equipmentCurrentSelection;
    }
    return null;
  }

  function clearEquipmentPicker(){
    setCurrentEquipment(null);
    if(equipmentChoices){
      equipmentChoices.removeActiveItems();
      equipmentChoices.clearInput();
      equipmentChoices.clearChoices();
      equipmentChoices.setChoices([], 'value', 'label', true);
    }
    equipmentOptionsCache = [];
    equipmentLastSearch = '';
  }

  function ensureSelectedChoice(item){
    if(!equipmentChoices) return;
    const normalized = normalizeEquipmentItem(item);
    if(!normalized) return;
    const value = normalized.id || normalized.number;
    if(!value){
      setCurrentEquipment(null);
      return;
    }
    const exists = equipmentOptionsCache.some(opt => (normalized.id && opt.id === normalized.id) || opt.number === normalized.number);
    if(!exists){
      equipmentOptionsCache.push(normalized);
      equipmentChoices.setChoices([buildEquipmentChoice(normalized, value)], 'value', 'label', false);
    }
    equipmentChoices.setChoiceByValue(value);
    setCurrentEquipment(normalized);
  }

  function prefillEquipmentSelection(detail){
    if(!detail){
      clearEquipmentPicker();
      return;
    }
    const preset = normalizeEquipmentItem({
      processEquipmentId: detail.processEquipmentId ?? detail.ProcessEquipmentId,
      equipmentNumber: detail.equipmentNumber ?? detail.EquipmentNumber,
      processEquipmentName: detail.processEquipmentName ?? detail.ProcessEquipmentName,
      equipmentBound: detail.equipmentBound ?? detail.EquipmentBound,
      equipmentEnabled: detail.equipmentEnabled ?? detail.EquipmentEnabled
    });
    if(!preset || (!preset.id && !preset.number)){
      clearEquipmentPicker();
      return;
    }
    setCurrentEquipment(preset);
    ensureSelectedChoice(preset);
    const searchTerm = preset.number || '';
    requestEquipmentOptions(searchTerm, true).then(items => {
      if(!items || !items.length) return;
      const match = items.find(item => (preset.id && item.id === preset.id) || (!preset.id && item.number === preset.number));
      if(match){
        ensureSelectedChoice(match);
      }
    });
  }

  function getSelectedEquipmentId(){
    const id = trimOrNull($('#wProcessEquipmentId').val());
    if(id) return id;
    return trimOrNull($('#wEquipmentNumber').val());
  }

  function setCurrentEquipment(item){
    if(!item || (!item.id && !item.number)){
      equipmentCurrentSelection = null;
      $('#wProcessEquipmentId').val('');
      $('#wEquipmentNumber').val('');
      return;
    }
    equipmentCurrentSelection = item;
    $('#wProcessEquipmentId').val(item.id || '');
    $('#wEquipmentNumber').val(item.number || '');
  }

  function normalizeEquipmentItem(data){
    if(!data) return null;
    const idValue = data.id ?? data.Id ?? data.processEquipmentId ?? data.ProcessEquipmentId;
    const numberValue = data.number ?? data.Number ?? data.equipmentNumber ?? data.EquipmentNumber ?? '';
    const nameValue = data.name ?? data.Name ?? data.processEquipmentName ?? data.ProcessEquipmentName ?? '';
    const enabledValue = data.isEnabled ?? data.IsEnabled ?? data.equipmentEnabled ?? data.EquipmentEnabled;
    const boundValue = data.isBound ?? data.IsBound ?? data.equipmentBound ?? data.EquipmentBound;
    return {
      id: idValue ? idValue.toString() : '',
      number: numberValue ? numberValue.toString() : '',
      name: nameValue ? nameValue.toString() : '',
      isEnabled: !!(enabledValue ?? false),
      isBound: !!(boundValue ?? false)
    };
  }

  function resetFilters(){
    $('#filterCode').val('');
    $('#filterScheduleFrom').val('');
    $('#filterScheduleTo').val('');
    $('#filterProductCode').val('');
    $('#filterProductName').val('');
    $('#filterStatus').val('');
    $('#filterEnabled').val('');
    $('#filterEquipment').val('');
  }

  function buildQuery(){
    const qs = new URLSearchParams({ pageIndex: pageIndex.toString(), pageSize: pageSize.toString() });
    const code = trimOrNull($('#filterCode').val()); if(code) qs.append('code', code);
    const productCode = trimOrNull($('#filterProductCode').val()); if(productCode) qs.append('productCode', productCode);
    const productName = trimOrNull($('#filterProductName').val()); if(productName) qs.append('productName', productName);
    const status = $('#filterStatus').val(); if(status) qs.append('status', status);
    const enabled = $('#filterEnabled').val();
    if(enabled === 'enabled') qs.append('orderStatus', 'enabled');
    else if(enabled === 'disabled') qs.append('orderStatus', 'disabled');
    const equip = trimOrNull($('#filterEquipment').val()); if(equip) qs.append('equipmentNumber', equip);
    const scheduleFrom = $('#filterScheduleFrom').val();
    if(scheduleFrom){ const iso = toIsoString(scheduleFrom); if(iso) qs.append('scheduleFrom', iso); }
    const scheduleTo = $('#filterScheduleTo').val();
    if(scheduleTo){ const iso = toIsoString(scheduleTo); if(iso) qs.append('scheduleTo', iso); }
    return qs;
  }

  function loadData(){
  $('#woTable tbody').html('<tr><td colspan="10" class="text-center text-secondary">加载中...</td></tr>');
    fetchJson(`${api.list}?${buildQuery().toString()}`).then(res => {
      total = res.total ?? res.Total ?? 0;
      pageIndex = res.pageIndex ?? res.PageIndex ?? pageIndex;
      pageSize = res.pageSize ?? res.PageSize ?? pageSize;
      const items = res.items ?? res.Items ?? [];
      renderRows(items);
      renderPager();
      refreshPushStatusIndicators();
      refreshPushSummary();
    }).catch(err => {
  $('#woTable tbody').html(`<tr><td colspan="10" class="text-center text-danger">${esc(err.message || '加载失败')}</td></tr>`);
      $('#woPager').empty();
    });
  }

  function renderRows(items){
    const tbody = $('#woTable tbody');
    if(!Array.isArray(items) || items.length === 0){
  tbody.html('<tr><td colspan="10" class="text-center text-muted">暂无数据</td></tr>');
      return;
    }
    tbody.empty();
    items.forEach(item => {
      const id = item.id ?? item.Id;
      const code = item.code ?? item.Code ?? '';
      const schedule = fmtTime(item.scheduleTime ?? item.ScheduleTime);
      const productCode = item.productCode ?? item.ProductCode ?? '';
      const productName = item.productName ?? item.ProductName ?? '';
      const productModel = item.productModel ?? item.ProductModel ?? '';
      const moldModel = item.moldModel ?? item.MoldModel ?? '';
      const planQty = item.planQty ?? item.PlanQty ?? 0;
      const producedQty = item.producedQty ?? item.ProducedQty ?? 0;
      const status = item.status ?? item.Status ?? '';
      const isEnabled = item.isEnabled ?? item.IsEnabled ?? false;
      const equipmentNumber = item.equipmentNumber ?? item.EquipmentNumber ?? '';
      const equipmentName = item.equipmentName ?? item.EquipmentName ?? '';
      const processType = item.processType ?? item.ProcessType ?? '';
      const documentCount = item.documentCount ?? item.DocumentCount ?? 0;
      const updatedAt = fmtTime(item.updatedAt ?? item.UpdatedAt);
      const updatedBy = item.updatedBy ?? item.UpdatedBy ?? '';

      const productHtml = `<div class="mono">${esc(productCode || '-')}</div><div>${esc(productName || '')}</div>` +
        (productModel || moldModel ? `<div class="small-muted">${esc([productModel, moldModel].filter(Boolean).join(' / '))}</div>` : '');
      const planHtml = `<div class="mono">计划 ${planQty}</div><div class="small-muted">已完成 ${producedQty}</div>`;
      const statusHtml = `${renderStatusBadge(status)}${isEnabled ? '<span class="badge bg-success ms-1">启用</span>' : '<span class="badge bg-secondary ms-1">停用</span>'}`;
      const equipHtml = `<div class="mono">${esc(equipmentNumber || '-')}</div><div class="small-muted">${esc(equipmentName || '')}${processType ? ` · ${esc(processType)}` : ''}</div>`;
      const docHtml = `<span class="badge bg-info-subtle text-info">${documentCount}</span>`;
      const updatedHtml = `<div>${esc(updatedAt || '-')}</div><div class="small-muted">${esc(updatedBy || '')}</div>`;
      const actionsHtml = `
        <div class="btn-group btn-group-sm" role="group">
          <button class="btn btn-outline-primary btn-docs">文档</button>
          <button class="btn btn-outline-secondary btn-edit-workorder">编辑</button>
          <button class="btn btn-outline-danger btn-delete-workorder">删除</button>
        </div>`;

      const tr = $(`
        <tr data-id="${id}">
          <td class="mono">${esc(code)}</td>
          <td>${esc(schedule || '-')}</td>
          <td>${productHtml}</td>
          <td>${planHtml}</td>
          <td>${statusHtml}</td>
          <td>${equipHtml}</td>
          <td>${docHtml}</td>
          <td class="push-cell"><div class="push-status"><span class="badge bg-secondary-subtle text-secondary">加载中</span></div></td>
          <td>${updatedHtml}</td>
          <td>${actionsHtml}</td>
        </tr>`);
      tr.data('row', item);
      tr.data('equip', equipmentNumber || '');
      tbody.append(tr);
    });
  }

  function renderPager(){
    const pager = $('#woPager');
    pager.empty();
    const pages = Math.max(1, Math.ceil(total / pageSize));
    const start = Math.max(1, pageIndex - 4);
    const end = Math.min(pages, start + 9);
    pager.append(buildPagerItem(Math.max(1, pageIndex - 1), '«', pageIndex <= 1));
    for(let p = start; p <= end; p++){
      pager.append(buildPagerItem(p, p.toString(), false, p === pageIndex));
    }
    pager.append(buildPagerItem(Math.min(pages, pageIndex + 1), '»', pageIndex >= pages));
  }

  function buildPagerItem(page, text, disabled, active){
    const li = $('<li>').addClass('page-item');
    if(disabled) li.addClass('disabled');
    if(active) li.addClass('active');
    const link = $('<a>').addClass('page-link').attr('href', '#').attr('data-page', page).text(text);
    li.append(link);
    return li;
  }

  function openCreateWorkOrder(){
    $('#workOrderModalTitle').text('新建工单');
    $('#wId').val('');
    $('#wCode').prop('disabled', false).val('');
    if(window.AdminDatetimePicker){
      window.AdminDatetimePicker.setValue('wSchedule', '');
    } else {
      $('#wSchedule').val('');
    }
    $('#wStatus').val('Planned');
    $('#wProductCode').val('');
    $('#wProductName').val('');
    $('#wProductModel').val('');
    $('#wMoldModel').val('');
    $('#wPlanQty').val('0');
    $('#wProducedQty').val('0');
    clearEquipmentPicker();
    $('#wRemark').val('');
    $('#wIsEnabled').prop('checked', true);
    $('#workOrderFormErr').text('');
    bootstrap.Modal.getOrCreateInstance(document.getElementById('workOrderModal')).show();
  }

  function openEditWorkOrder(id){
    $('#workOrderFormErr').text('');
    clearEquipmentPicker();
    fetchJson(api.get(id)).then(detail => {
      $('#workOrderModalTitle').text(`编辑工单 - ${detail.code ?? detail.Code ?? ''}`);
      $('#wId').val(detail.id ?? detail.Id ?? id);
      $('#wCode').val(detail.code ?? detail.Code ?? '').prop('disabled', true);
      const scheduleValue = toLocalInput(detail.scheduleTime ?? detail.ScheduleTime);
      if(window.AdminDatetimePicker){
        window.AdminDatetimePicker.setValue('wSchedule', scheduleValue);
      } else {
        $('#wSchedule').val(scheduleValue);
      }
      $('#wStatus').val(detail.status ?? detail.Status ?? 'Planned');
      $('#wProductCode').val(detail.productCode ?? detail.ProductCode ?? '');
      $('#wProductName').val(detail.productName ?? detail.ProductName ?? '');
      $('#wProductModel').val(detail.productModel ?? detail.ProductModel ?? '');
      $('#wMoldModel').val(detail.moldModel ?? detail.MoldModel ?? '');
      $('#wPlanQty').val(detail.planQty ?? detail.PlanQty ?? 0);
      $('#wProducedQty').val(detail.producedQty ?? detail.ProducedQty ?? 0);
      $('#wRemark').val(detail.remark ?? detail.Remark ?? '');
      $('#wIsEnabled').prop('checked', !!(detail.isEnabled ?? detail.IsEnabled ?? true));
      prefillEquipmentSelection(detail);
      bootstrap.Modal.getOrCreateInstance(document.getElementById('workOrderModal')).show();
    }).catch(err => {
      alert(err.message || '加载工单详情失败');
    });
  }

  function saveWorkOrder(){
    $('#workOrderFormErr').text('');
    const id = $('#wId').val();
    const code = trimOrNull($('#wCode').val());
    const scheduleRaw = $('#wSchedule').val().replace('T', ' ');
    const scheduleIso = toIsoString(scheduleRaw);
    const productCode = trimOrNull($('#wProductCode').val());
    const productName = trimOrNull($('#wProductName').val());
    const productModel = trimOrNull($('#wProductModel').val());
    const moldModel = trimOrNull($('#wMoldModel').val());
    const planQty = Number($('#wPlanQty').val());
    const producedInput = $('#wProducedQty').val();
    const producedQty = producedInput === '' ? null : Number(producedInput);
    const status = $('#wStatus').val();
    const equipmentNumber = trimOrNull($('#wEquipmentNumber').val());
    const processEquipmentId = trimOrNull($('#wProcessEquipmentId').val());
    const remark = trimOrNull($('#wRemark').val());
    const isEnabled = $('#wIsEnabled').is(':checked');

    if(!code){ return setFormError('工单编号不能为空'); }
    if(!scheduleIso){ return setFormError('排程时间格式不正确'); }
    if(!productCode){ return setFormError('产品编码不能为空'); }
    if(!productName){ return setFormError('产品名称不能为空'); }
    if(Number.isNaN(planQty) || planQty < 0){ return setFormError('计划产量需为非负整数'); }
    if(producedQty !== null && (Number.isNaN(producedQty) || producedQty < 0)){ return setFormError('已生产数量需为非负整数'); }
    if(!status){ return setFormError('请选择状态'); }
    if(!processEquipmentId || !equipmentNumber){ return setFormError('工序设备不能为空'); }

    if(!id){
      const body = {
        code,
        scheduleTime: scheduleIso,
        productCode,
        productName,
        productModel,
        moldModel,
        planQty,
        status,
        isEnabled,
        remark,
        processEquipmentId,
        equipmentNumber
      };
      ['productModel','moldModel','remark'].forEach(k => { if(body[k] === null) delete body[k]; });
      fetchJson(api.create, { method:'POST', headers:{ 'Content-Type':'application/json' }, body: JSON.stringify(body) }).then(() => {
        hideModalById('workOrderModal');
        loadData();
      }).catch(err => setFormError(err.message || '保存失败'));
    } else {
      const body = {
        scheduleTime: scheduleIso,
        planQty,
        producedQty,
        status,
        productCode,
        productName,
        productModel,
        moldModel,
        isEnabled,
        remark,
        processEquipmentId,
        equipmentNumber
      };
      if(producedQty === null) delete body.producedQty;
      ['productModel','moldModel','remark'].forEach(k => { if(body[k] === null) body[k] = null; });
      fetchJson(api.update(id), { method:'PUT', headers:{ 'Content-Type':'application/json' }, body: JSON.stringify(body) }, true).then(() => {
        hideModalById('workOrderModal');
        loadData();
      }).catch(err => setFormError(err.message || '保存失败'));
    }
  }

  function setFormError(msg){ $('#workOrderFormErr').text(msg); }

  function deleteWorkOrder(id){
    if(!confirm('确认删除该工单？')) return;
    fetchJson(api.delete(id), { method:'DELETE' }, true).then(() => {
      loadData();
    }).catch(err => alert(err.message || '删除失败'));
  }

  function openDocsModal(id){
    currentWorkOrderId = id;
    $('#workOrderDocsErr').text('');
    $('#workOrderDocsTable tbody').html('<tr><td colspan="6" class="text-center text-secondary">加载中...</td></tr>');
    fetchJson(api.get(id)).then(detail => {
      const code = detail.code ?? detail.Code ?? '';
      const schedule = fmtTime(detail.scheduleTime ?? detail.ScheduleTime);
      const productName = detail.productName ?? detail.ProductName ?? '';
      const equipmentName = detail.processEquipmentName ?? detail.ProcessEquipmentName ?? '';
      const equipmentNumber = detail.equipmentNumber ?? detail.EquipmentNumber ?? '';
      const processType = detail.processType ?? detail.ProcessType ?? '';
      $('#docsModalTitle').text(`工单文档 - ${code}`);
      $('#docsMeta').html(`排程 ${esc(schedule || '-')} · 产品 ${esc(productName || '-')} · 工序设备 ${esc(equipmentName || '-')}${equipmentNumber ? ` (${esc(equipmentNumber)})` : ''}${processType ? ` · ${esc(processType)}` : ''}`);
      bootstrap.Modal.getOrCreateInstance(document.getElementById('workOrderDocsModal')).show();
      loadDocLinks();
    }).catch(err => {
      alert(err.message || '加载工单详情失败');
    });
  }

  function loadDocLinks(){
    if(!currentWorkOrderId) return;
    $('#workOrderDocsErr').text('');
    $('#workOrderDocsTable tbody').html('<tr><td colspan="6" class="text-center text-secondary">加载中...</td></tr>');
    fetchJson(api.documents(currentWorkOrderId)).then(list => {
      renderDocLinks(Array.isArray(list) ? list : []);
    }).catch(err => {
      $('#workOrderDocsErr').text(err.message || '加载失败');
      $('#workOrderDocsTable tbody').html('<tr><td colspan="6" class="text-center text-danger">加载失败</td></tr>');
    });
  }

  function renderDocLinks(list){
    const tbody = $('#workOrderDocsTable tbody');
    if(!list.length){
      tbody.html('<tr><td colspan="6" class="text-center text-muted">暂无关联文档</td></tr>');
      return;
    }
    tbody.empty();
    list.forEach(raw => {
      const doc = normalizeLinkedDoc(raw);
      const versionHtml = doc.versionRequired ? `<span class="mono">${esc(doc.versionRequired)}</span>` : '<span class="small-muted">跟随当前</span>';
      const currentHtml = `<span class="mono">${esc(doc.currentVersion || '-')}</span>`;
      const statusBadge = doc.status ? `<span class="badge bg-secondary ms-1">${esc(doc.status)}</span>` : '';
      const infoHtml = `<div class="mono"><span class="badge bg-info-subtle text-info me-1">${esc(doc.docType)}</span>${esc(doc.documentCode)}</div><div>${esc(doc.documentName || '')}</div>`;
      const remarkHtml = `<div class="small">${esc(doc.remark || '')}</div>`;
      const linkMeta = `<div>${esc(fmtTime(doc.linkedAt) || '-')}</div><div class="small-muted">${esc(doc.linkedBy || '')}</div>`;
      const actions = `
        <div class="btn-group btn-group-sm" role="group">
          <button class="btn btn-outline-primary btn-doc-version">更新版本</button>
          <button class="btn btn-outline-danger btn-doc-unlink">取消关联</button>
        </div>`;
      const tr = $(`
        <tr data-doc-id="${doc.documentId}">
          <td>${infoHtml}</td>
          <td>${versionHtml}</td>
          <td>${currentHtml}${statusBadge}</td>
          <td>${remarkHtml}</td>
          <td>${linkMeta}</td>
          <td>${actions}</td>
        </tr>`);
      tr.data('doc', doc);
      tbody.append(tr);
    });
  }

  function openLinkDocModal(){
    if(!currentWorkOrderId) return;
    $('#linkDocDocType').val('');
    $('#linkDocCode').val('');
    $('#linkDocName').val('');
    $('#linkDocEnabled').val('');
    $('#linkDocErr').text('');
    $('#linkDocSelected').text('未选择文档。');
    $('#linkDocVersion').val('');
    linkSelectedDoc = null;
    docSearchPage = 1;
    ensureDocTypes().then(() => {
      populateDocTypeSelect();
      searchDocs(true);
    });
    bootstrap.Modal.getOrCreateInstance(document.getElementById('linkDocModal')).show();
  }

  function ensureDocTypes(){
    if(docTypesLoaded) return Promise.resolve(docTypesCache);
    return fetchJson(`${api.documentsSearch}?pageIndex=1&pageSize=500`).then(res => {
      const items = res.items ?? res.Items ?? [];
      const set = new Set();
      items.forEach(it => {
        const type = it.docType ?? it.DocType;
        if(type) set.add(type);
      });
      docTypesCache = Array.from(set).sort();
      docTypesLoaded = true;
      return docTypesCache;
    }).catch(() => {
      docTypesCache = [];
      docTypesLoaded = true;
      return docTypesCache;
    });
  }

  function populateDocTypeSelect(){
    const sel = $('#linkDocDocType');
    const current = sel.val();
    sel.empty();
    sel.append($('<option>').val('').text('全部类型'));
    docTypesCache.forEach(t => sel.append($('<option>').val(t).text(t)));
    if(current && docTypesCache.includes(current)) sel.val(current);
  }

  function searchDocs(resetPage){
    if(resetPage) docSearchPage = 1;
    $('#linkDocErr').text('');
    const qs = new URLSearchParams({ pageIndex: docSearchPage.toString(), pageSize: '10' });
    const docType = $('#linkDocDocType').val(); if(docType) qs.append('docType', docType);
    const code = trimOrNull($('#linkDocCode').val()); if(code) qs.append('code', code);
    const name = trimOrNull($('#linkDocName').val()); if(name) qs.append('name', name);
    const enabled = $('#linkDocEnabled').val(); if(enabled !== '') qs.append('enabled', enabled);
    $('#linkDocTable tbody').html('<tr><td colspan="5" class="text-center text-secondary">加载中...</td></tr>');
    fetchJson(`${api.documentsSearch}?${qs.toString()}`).then(res => {
      renderDocSearch(res.items ?? res.Items ?? [], res.total ?? res.Total ?? 0);
    }).catch(err => {
      $('#linkDocTable tbody').html(`<tr><td colspan="5" class="text-center text-danger">${esc(err.message || '加载失败')}</td></tr>`);
      $('#linkDocPager').empty();
    });
  }

  function renderDocSearch(items, totalCount){
    docSearchTotal = totalCount;
    const tbody = $('#linkDocTable tbody');
    if(!items.length){
      tbody.html('<tr><td colspan="5" class="text-center text-muted">无匹配文档</td></tr>');
    } else {
      tbody.empty();
      items.forEach(raw => {
        const doc = normalizeDocument(raw);
        const enabledBadge = doc.isEnabled ? '<span class="badge bg-success">启用</span>' : '<span class="badge bg-secondary">停用</span>';
        const tr = $(`
          <tr>
            <td><div class="mono"><span class="badge bg-info-subtle text-info me-1">${esc(doc.docType)}</span>${esc(doc.code)}</div><div>${esc(doc.name || '')}</div></td>
            <td class="mono">${esc(doc.currentVersion || '-')}</td>
            <td>${enabledBadge}</td>
            <td class="small">${esc(doc.remark || '')}</td>
            <td><button type="button" class="btn btn-outline-primary btn-sm btn-select-doc">选择</button></td>
          </tr>`);
        tr.data('doc', doc);
        tbody.append(tr);
      });
    }
    renderDocPager();
  }

  function renderDocPager(){
    const pager = $('#linkDocPager');
    pager.empty();
    const pages = Math.max(1, Math.ceil(docSearchTotal / 10));
    const start = Math.max(1, docSearchPage - 4);
    const end = Math.min(pages, start + 9);
    pager.append(buildDocPagerItem(Math.max(1, docSearchPage - 1), '«', docSearchPage <= 1));
    for(let p = start; p <= end; p++){
      pager.append(buildDocPagerItem(p, p.toString(), false, p === docSearchPage));
    }
    pager.append(buildDocPagerItem(Math.min(pages, docSearchPage + 1), '»', docSearchPage >= pages));
  }

  function buildDocPagerItem(page, text, disabled, active){
    const li = $('<li>').addClass('page-item');
    if(disabled) li.addClass('disabled');
    if(active) li.addClass('active');
    const link = $('<a>').addClass('page-link').attr('href', '#').attr('data-page', page).text(text);
    li.append(link);
    return li;
  }

  function selectDoc(tr){
    const doc = tr.data('doc');
    if(!doc) return;
    $('#linkDocTable tbody tr').removeClass('table-active');
    tr.addClass('table-active');
    linkSelectedDoc = doc;
    $('#linkDocSelected').html(`已选择 <span class="mono">${esc(doc.docType)}</span> · <span class="mono">${esc(doc.code)}</span> ${esc(doc.name || '')}`);
    $('#linkDocSelected').css('color','green !important');
  }

  function confirmLinkDoc(){
    if(!currentWorkOrderId){ $('#linkDocErr').text('未找到当前工单'); return; }
    if(!linkSelectedDoc){ $('#linkDocErr').text('请先选择文档'); return; }
    const version = trimOrNull($('#linkDocVersion').val());
    const body = {
      documentId: linkSelectedDoc.id,
      docType: linkSelectedDoc.docType,
      versionRequired: version
    };
    if(body.versionRequired === null) delete body.versionRequired;
    fetchJson(api.linkDocument(currentWorkOrderId), { method:'POST', headers:{ 'Content-Type':'application/json' }, body: JSON.stringify(body) }).then(() => {
      hideModalById('linkDocModal');
      loadDocLinks();
      loadData();
    }).catch(err => {
      $('#linkDocErr').text(err.message || '关联失败');
    });
  }

  function openUpdateDocVersion(doc){
    currentDocForUpdate = doc;
    $('#updVersion').val(doc.versionRequired || '');
    $('#updReason').val('');
    $('#updVersionErr').text('');
    $('#updateDocVersionTitle').text(`更新目标版本 - ${doc.documentName || doc.documentCode}`);
    $('#updateDocVersionInfo').html(`文档 <span class="mono">${esc(doc.docType)}</span> · <span class="mono">${esc(doc.documentCode)}</span> · 当前版本 <span class="mono">${esc(doc.currentVersion || '-')}</span>`);
    bootstrap.Modal.getOrCreateInstance(document.getElementById('updateDocVersionModal')).show();
  }

  function submitDocVersionUpdate(){
    if(!currentWorkOrderId || !currentDocForUpdate){ return; }
    $('#updVersionErr').text('');
    const version = trimOrNull($('#updVersion').val());
    const reason = trimOrNull($('#updReason').val());
    const body = { versionRequired: version, reason };
    fetchJson(api.updateDocVersion(currentWorkOrderId, currentDocForUpdate.documentId), { method:'PUT', headers:{ 'Content-Type':'application/json' }, body: JSON.stringify(body) }, true).then(() => {
      hideModalById('updateDocVersionModal');
      loadDocLinks();
      loadData();
    }).catch(err => {
      $('#updVersionErr').text(err.message || '更新失败');
    });
  }

  function unlinkDoc(doc){
    if(!currentWorkOrderId) return;
    if(!confirm(`确认取消关联文档 ${doc.documentCode} ?`)) return;
    fetchJson(api.unlinkDocument(currentWorkOrderId, doc.documentId), { method:'DELETE' }, true).then(() => {
      loadDocLinks();
      loadData();
    }).catch(err => alert(err.message || '取消关联失败'));
  }

  function normalizeLinkedDoc(raw){
    return {
      documentId: raw.documentId ?? raw.DocumentId,
      docType: raw.docType ?? raw.DocType ?? '',
      documentCode: raw.documentCode ?? raw.DocumentCode ?? '',
      documentName: raw.documentName ?? raw.DocumentName ?? '',
      versionRequired: raw.versionRequired ?? raw.VersionRequired ?? null,
      currentVersion: raw.currentVersion ?? raw.CurrentVersion ?? '',
      status: raw.status ?? raw.Status ?? '',
      remark: raw.remark ?? raw.Remark ?? '',
      linkedAt: raw.linkedAt ?? raw.LinkedAt ?? null,
      linkedBy: raw.linkedBy ?? raw.LinkedBy ?? ''
    };
  }

  function normalizeDocument(raw){
    return {
      id: raw.id ?? raw.Id,
      docType: raw.docType ?? raw.DocType ?? '',
      code: raw.code ?? raw.Code ?? '',
      name: raw.name ?? raw.Name ?? '',
      currentVersion: raw.currentVersion ?? raw.CurrentVersion ?? '',
      isEnabled: raw.isEnabled ?? raw.IsEnabled ?? false,
      remark: raw.remark ?? raw.Remark ?? ''
    };
  }

  function renderStatusBadge(status){
    const normalized = (status || '').toString().toLowerCase();
    switch(normalized){
      case 'producing': return '<span class="badge bg-success">生产中</span>';
      case 'paused': return '<span class="badge bg-warning text-dark">暂停</span>';
      case 'completed': return '<span class="badge bg-primary">完成</span>';
      case 'planned': return '<span class="badge bg-secondary">计划</span>';
      default: return `<span class="badge bg-light text-dark">${esc(status || '-')}</span>`;
    }
  }

  function toIsoString(input){
    if(!input) return null;
    const raw = input.toString().trim();
    if(!raw) return null;
    const normalized = raw.replace(' ', 'T');
    const dt = new Date(normalized);
    if(Number.isNaN(dt.getTime())) return null;
    const year = dt.getFullYear();
    const month = String(dt.getMonth() + 1).padStart(2, '0');
    const day = String(dt.getDate()).padStart(2, '0');
    const hour = String(dt.getHours()).padStart(2, '0');
    const minute = String(dt.getMinutes()).padStart(2, '0');
    const second = String(dt.getSeconds()).padStart(2, '0');
    return `${year}-${month}-${day}T${hour}:${minute}:${second}`;
  }

  function toLocalInput(value){
    if(!value) return '';
    const dt = new Date(value);
    if(Number.isNaN(dt.getTime())) return '';
    const year = dt.getFullYear();
    const month = String(dt.getMonth() + 1).padStart(2, '0');
    const day = String(dt.getDate()).padStart(2, '0');
    const hour = String(dt.getHours()).padStart(2, '0');
    const minute = String(dt.getMinutes()).padStart(2, '0');
    const second = String(dt.getSeconds()).padStart(2, '0');
    return `${year}-${month}-${day} ${hour}:${minute}:${second}`;
  }

  function fmtTime(value){
    if(!value) return '';
    const dt = new Date(value);
    if(Number.isNaN(dt.getTime())) return '';
    return dt.toLocaleString();
  }

  function trimOrNull(v){
    if(v === undefined || v === null) return null;
    const text = v.toString().trim();
    return text === '' ? null : text;
  }

  function esc(str){
    return (str ?? '').toString().replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c])).replace(/'/g, '&#39;');
  }

  function shortText(text, maxLength){
    if(!text) return '';
    const normalized = text.toString();
    if(normalized.length <= maxLength) return normalized;
    const safeLen = Math.max(0, maxLength - 3);
    return normalized.slice(0, safeLen) + '...';
  }

  function normalizeStatus(value){
    if(value === undefined || value === null) return 'Unknown';
    if(typeof value === 'number') return numberToStatus(value);
    const text = value.toString();
    if(/^-?\d+$/.test(text)) return numberToStatus(Number(text));
    return text;
  }

  function numberToStatus(num){
    switch(num){
      case 0: return 'Pending';
      case 1: return 'Success';
      case 2: return 'Failed';
      default: return `Unknown(${num})`;
    }
  }

  function getStatusMeta(status){
    const map = {
      Success: { text: '成功', className: 'bg-success-subtle text-success', icon: 'bi-check-circle' },
      Failed: { text: '失败', className: 'bg-danger-subtle text-danger', icon: 'bi-exclamation-octagon' },
      Pending: { text: '排队', className: 'bg-warning-subtle text-warning', icon: 'bi-hourglass-split' }
    };
    return map[status] || { text: status || '未知', className: 'bg-secondary-subtle text-secondary', icon: 'bi-question-circle' };
  }

  function parsePushLog(raw){
    if(!raw) return null;
    const status = normalizeStatus(raw.status ?? raw.Status);
    return {
      id: raw.id ?? raw.Id ?? null,
      status,
      triggeredAt: raw.triggeredAt ?? raw.TriggeredAt ?? raw.createdUtc ?? raw.CreatedUtc ?? null,
      completedAt: raw.completedAt ?? raw.CompletedAt ?? raw.finishedUtc ?? raw.FinishedUtc ?? null,
      errorReason: raw.errorReason ?? raw.ErrorReason ?? '',
      channel: raw.channel ?? raw.Channel ?? '',
      deviceCode: raw.deviceCode ?? raw.DeviceCode ?? '',
      equipmentNumber: raw.equipmentNumber ?? raw.EquipmentNumber ?? ''
    };
  }

  function extractFirstPush(result){
    if(!result) return null;
    const list = result.items ?? result.Items;
    if(!Array.isArray(list) || list.length === 0) return null;
    return parsePushLog(list[0]);
  }

  function renderPushStatus(info){
    if(!info){
      return '<div class="push-status"><span class="badge bg-secondary-subtle text-secondary">暂无记录</span></div>';
    }
    const meta = getStatusMeta(info.status);
    const timeText = fmtTime(info.completedAt || info.triggeredAt) || '--';
  const badge = `<span class='badge ${meta.className}'>${meta.icon ? `<i class='bi ${meta.icon} me-1'></i>` : ''}${meta.text}</span>`;
    const error = info.status === 'Failed' && info.errorReason ? `<div class='text-danger mt-1'>${esc(shortText(info.errorReason, 48))}</div>` : '';
    return `<div class='push-status'>${badge}<span class='time'>${esc(timeText || '--')}</span>${error}</div>`;
  }

  function refreshPushStatusIndicators(force){
    const equipments = new Set();
    $('#woTable tbody tr').each((_, tr) => {
      const eq = $(tr).data('equip');
      if(eq) equipments.add(eq);
    });
    equipments.forEach(eq => loadPushStatusForEquipment(eq, !!force));
  }

  function loadPushStatusForEquipment(equipmentNumber, forceReload){
    if(!equipmentNumber) return;
    if(!forceReload && pushStatusCache.has(equipmentNumber)){
      applyPushStatus(equipmentNumber, pushStatusCache.get(equipmentNumber));
      return;
    }
    if(pushStatusLoading.has(equipmentNumber)) return;
    pushStatusLoading.add(equipmentNumber);
    fetchLatestPush({ equipmentNumber }).then(res => {
      const info = extractFirstPush(res);
      pushStatusCache.set(equipmentNumber, info);
      applyPushStatus(equipmentNumber, info);
    }).catch(() => {
      pushStatusCache.set(equipmentNumber, null);
      applyPushStatus(equipmentNumber, null);
    }).finally(() => {
      pushStatusLoading.delete(equipmentNumber);
    });
  }

  function applyPushStatus(equipmentNumber, info){
    $('#woTable tbody tr').each(function(){
      if(($(this).data('equip') || '') === equipmentNumber){
        const cell = $(this).find('td.push-cell');
        if(cell.length){
          cell.html(renderPushStatus(info));
        }
      }
    });
  }

  function fetchLatestPush(filter){
    const params = new URLSearchParams();
    params.set('pageIndex', '1');
    params.set('pageSize', '1');
    params.set('eventName', 'WorkOrdersSnapshot');
    if(filter && filter.status !== undefined) params.set('status', String(filter.status));
    if(filter && filter.equipmentNumber) params.set('equipmentNumber', filter.equipmentNumber);
    return fetchJson(`/api/admin/pushlogs?${params.toString()}`);
  }

  function refreshPushSummary(){
    Promise.allSettled([
      fetchLatestPush({ status: 1 }),
      fetchLatestPush({ status: 2 })
    ]).then(results => {
      const successInfo = results[0].status === 'fulfilled' ? extractFirstPush(results[0].value) : null;
      const failureInfo = results[1].status === 'fulfilled' ? extractFirstPush(results[1].value) : null;
      updatePushSummaryDisplay(successInfo, failureInfo);
    }).catch(() => updatePushSummaryDisplay(null, null));
  }

  function updatePushSummaryDisplay(successInfo, failureInfo){
    pushSummaryState = { lastSuccess: successInfo, lastFailure: failureInfo };
    if(pushSummaryLastEl){
      const timeText = successInfo ? (fmtTime(successInfo.completedAt || successInfo.triggeredAt) || '--') : '--';
      pushSummaryLastEl.textContent = timeText || '--';
      if(successInfo){
        const detail = [
          successInfo.channel ? `渠道: ${successInfo.channel}` : '',
          successInfo.deviceCode ? `设备: ${successInfo.deviceCode}` : '',
          successInfo.equipmentNumber ? `工装: ${successInfo.equipmentNumber}` : ''
        ].filter(Boolean).join(' | ');
        pushSummaryLastEl.title = detail;
      } else {
        pushSummaryLastEl.title = '';
      }
    }
    if(pushSummaryFailEl){
      if(failureInfo){
        const failTime = fmtTime(failureInfo.triggeredAt) || '--';
        const reason = failureInfo.errorReason ? shortText(failureInfo.errorReason, 50) : '未知原因';
        pushSummaryFailEl.textContent = `${failTime} · ${reason}`;
        pushSummaryFailEl.classList.add('text-danger');
        pushSummaryFailEl.title = failureInfo.errorReason || '';
      } else {
        pushSummaryFailEl.textContent = '无';
        pushSummaryFailEl.classList.remove('text-danger');
        pushSummaryFailEl.title = '';
      }
    }
  }

  function fetchJson(url, options = {}, treatNoContent = false){
    const opts = { ...options };
    opts.headers = Object.assign({ 'X-Admin-User': ADMIN_USER }, opts.headers || {});
    return fetch(url, opts).then(async res => {
      if(res.ok){
        if(res.status === 204 || treatNoContent){ return null; }
        const text = await res.text();
        return text ? JSON.parse(text) : null;
      }
      let message = `请求失败(${res.status})`;
      try {
        const err = await res.json();
        if(err && err.message) message = err.message;
      } catch { /* ignore */ }
      throw new Error(message);
    });
  }

  function hideModalById(id){
    const el = document.getElementById(id);
    if(!el) return;
    const instance = bootstrap.Modal.getInstance(el);
    if(instance) instance.hide();
  }

  $(init);
})();
