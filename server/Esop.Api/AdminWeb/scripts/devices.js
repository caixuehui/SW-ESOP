'use strict';
// 终端设备管理前端脚本
// 依赖：jQuery 3.x，Bootstrap 5

(function(){
  const ADMIN_USER = 'demo-admin'; // 简易占位，可替换为登录注入
  const hdr = { 'X-Admin-User': ADMIN_USER, 'Content-Type': 'application/json' };
  const api = {
    list: '/api/admin/devices/list',
    create: '/api/admin/devices',
    update: id => `/api/admin/devices/${id}`,
    setEnabled: id => `/api/admin/devices/${id}/enabled`,
    setStatus: id => `/api/admin/devices/${id}/status`,
    del: id => `/api/admin/devices/${id}`,
    batchEnable: '/api/admin/devices/batch-enable',
    batchBind: '/api/admin/devices/batch-bind',
    batchUnbind: '/api/admin/devices/batch-unbind',
    batchDelete: '/api/admin/devices/batch-delete',
    peList: '/api/admin/process-equipments/list'
  };

  let pageIndex=1, pageSize=20, total=0, processTypes=[];

  function init(){
    // 加载工序类型供筛选/下拉
    loadProcessTypes().then(()=>{
      loadData();
    });

    // 事件绑定
    $('#btnSearch').on('click', ()=>{ pageIndex=1; loadData(); });
    $('#btnCreate').on('click', openCreate);
    $('#btnSave').on('click', save);

    $('#chkAll').on('change', function(){ $('.rowChk').prop('checked', this.checked); });
    $(document).on('change', '.rowChk', function(){ /* noop */ });

    // 行内操作
    $(document).on('click', '.btn-edit', e => openEdit($(e.currentTarget).closest('tr').data('id')));
    $(document).on('click', '.btn-del', e => delOne($(e.currentTarget).closest('tr').data('id')));
    $(document).on('click', '.btn-enable-toggle', e => toggleEnable($(e.currentTarget).closest('tr')));
    $(document).on('click', '.btn-bind', e => openEditBind($(e.currentTarget).closest('tr').data('id')));
    $(document).on('click', '.page-link[data-page]', e => { e.preventDefault(); const p=parseInt($(e.currentTarget).attr('data-page')); if(!isNaN(p)){ pageIndex=p; loadData(); } });

    // 批量
    $('#actEnable').on('click', ()=> batchEnable(true));
    $('#actDisable').on('click', ()=> batchEnable(false));
    $('#actBind').on('click', openBatchBind);
    $('#actUnbind').on('click', batchUnbind);
    $('#actDelete').on('click', batchDelete);
    $('#btnDoBind').on('click', doBatchBind);

    // 下拉联动
    $('#fProcessType').on('change', refreshEquipOptions);
    $('#bProcessType').on('change', refreshBatchEquipOptions);
  }

  function loadProcessTypes(){
    return fetch('/api/process/types').then(r=>r.json()).then(d=>{
      processTypes = d || [];
      // 筛选下拉
      const sel = $('#filterProcess'); sel.empty(); sel.append('<option value="">工序(全部)</option>');
      processTypes.forEach(x=> sel.append(`<option value="${x.code||x.Code}">${x.code||x.Code}</option>`));
      // 编辑/批量绑定下拉
      const sel2 = $('#fProcessType'); sel2.empty(); processTypes.forEach(x=> sel2.append(`<option value="${x.code||x.Code}">${x.code||x.Code}</option>`));
      const sel3 = $('#bProcessType'); sel3.empty(); sel3.append('<option value="">(请选择)</option>'); processTypes.forEach(x=> sel3.append(`<option value="${x.code||x.Code}">${x.code||x.Code}</option>`));
    });
  }

  function buildQuery(){
    const qs = new URLSearchParams({ pageIndex, pageSize });
    const kw = $('#searchBox').val(); if(kw) qs.append('search', kw);
    const pt = $('#filterProcess').val(); if(pt) qs.append('processType', pt);
    const st = $('#filterStatus').val(); if(st) qs.append('status', st);
    const en = $('#filterEnabled').val(); if(en!=='' && en!=null) qs.append('enabled', en);
    return qs;
  }

  function loadData(){
    $('#devTable tbody').html('<tr><td colspan=9 class="text-center text-secondary">加载中...</td></tr>');
    fetch(`${api.list}?${buildQuery().toString()}`).then(r=>r.json()).then(res=>{
      total = res.total || 0;
      renderRows(res.items||[]);
      renderPager();
    });
  }

  function renderRows(items){
    const tbody=$('#devTable tbody'); if(!items.length){ tbody.html('<tr><td colspan=9 class="text-center text-muted">无数据</td></tr>'); return; }
    tbody.empty();
    items.forEach(it=>{
      const tr = $(
        `<tr data-id='${it.id}'>
          <td><input type='checkbox' class='rowChk'/></td>
          <td>${esc(it.deviceCode)}</td>
          <td>${esc(it.deviceName||'')}</td>
          <td>${esc(it.processType||'')}</td>
          <td>${esc(it.equipmentNumber||'')}</td>
          <td>${renderStatus(it.status)}</td>
          <td>${it.isEnabled?'<span class="badge bg-success status-badge">启用</span>':'<span class="badge bg-secondary status-badge">停用</span>'}</td>
          <td class='small-muted'>${fmtTime(it.registeredAt)}<br/>${fmtTime(it.lastSeenAt)}</td>
          <td>
            <div class='btn-group btn-group-sm'>
              <button class='btn btn-outline-primary btn-edit'>编辑</button>
              <button class='btn btn-outline-secondary btn-enable-toggle'>${it.isEnabled?'停用':'启用'}</button>
              <button class='btn btn-outline-info btn-bind'>绑定/解绑</button>
              <button class='btn btn-outline-danger btn-del'>删除</button>
            </div>
          </td>
        </tr>`);
      tbody.append(tr);
    });
  }

  function renderPager(){
    const pages = Math.max(1, Math.ceil(total/pageSize));
    const pager = $('#pager'); pager.empty();
    const mk = (p, text, disabled=false, active=false)=> `<li class='page-item ${disabled?'disabled':''} ${active?'active':''}'><a class='page-link' href='#' data-page='${p}'>${text}</a></li>`;
    pager.append(mk(Math.max(1,pageIndex-1),'«', pageIndex<=1));
    const start=1, end=Math.min(pages, 10);
    for(let p=start; p<=end; p++){ pager.append(mk(p, p, false, p===pageIndex)); }
    pager.append(mk(Math.min(pages,pageIndex+1),'»', pageIndex>=pages));
  }

  function openCreate(){
    $('#modalTitle').text('新建设备');
    $('#fId').val('');
    $('#fProcessType').prop('disabled', false);
    $('#fDeviceCode').prop('disabled', false).val('AUTO');
    $('#fDeviceName').val('');
    $('#fIp').val('');
    $('#fMac').val('');
    $('#fEnabled').prop('checked', true);
    $('#fEquip').empty(); $('#fEquip').append('<option value="">无（不绑定）</option>');
    const firstPt = $('#fProcessType').val();
    if(firstPt){ refreshEquipOptions(); }
    new bootstrap.Modal('#editModal').show();
  }

  function openEdit(id){
    $('#modalTitle').text('编辑设备');
    $('#fId').val(id);
    $('#formErr').text('');
    // 先清空，避免上次残留
    $('#fProcessType').val('');
    $('#fDeviceCode').val('');
    $('#fDeviceName').val('');
    $('#fIp').val('');
    $('#fMac').val('');
    $('#fEnabled').prop('checked', true);
    $('#fEquip').empty().append('<option value="">无（不绑定）</option>');

    // 打开弹窗后拉取详情再填充
    const modal = new bootstrap.Modal('#editModal');
    modal.show();

    fetch(`/api/admin/devices/${id}`)
      .then(r=> r.ok? r.json(): Promise.reject(r))
      .then(detail => {
        // 基本信息
        $('#fProcessType').val(detail.processType||detail.ProcessType).prop('disabled', true);
        $('#fDeviceCode').val(detail.deviceCode||detail.DeviceCode).prop('disabled', true);
        $('#fDeviceName').val(detail.deviceName||detail.DeviceName||'');
        $('#fIp').val(detail.terminalIp||detail.TerminalIp||'');
        $('#fMac').val(detail.macAddress||detail.MacAddress||'');
        $('#fEnabled').prop('checked', (detail.isEnabled??detail.IsEnabled) === true);

        // 绑定下拉：编辑场景不加启用过滤，确保现有关联可见
        const pt = detail.processType||detail.ProcessType;
        $('#fProcessType').val(pt);
        refreshEquipOptions(false).then(()=>{
          const peId = (detail.processEquipId??detail.ProcessEquipId) || '';
          if(peId){ $('#fEquip').val(peId); }
        });
      })
      .catch(async err => {
        try{ const j = await err.json(); $('#formErr').text(j.message||'加载详情失败'); }
        catch{ $('#formErr').text('加载详情失败'); }
      });
  }

  function save(){
    $('#formErr').text('');
    const id = $('#fId').val();
    const bodyCreate = {
      processType: $('#fProcessType').val(),
      deviceCode: $('#fDeviceCode').val()||'AUTO',
      deviceName: $('#fDeviceName').val(),
      terminalIp: $('#fIp').val(),
      macAddress: $('#fMac').val(),
      processEquipId: toGuidOrNull($('#fEquip').val()),
      isEnabled: $('#fEnabled').is(':checked')
    };
    const bodyUpdate = {
      deviceName: $('#fDeviceName').val(),
      terminalIp: $('#fIp').val(),
      macAddress: $('#fMac').val(),
      processEquipId: toGuidOrEmpty($('#fEquip').val()),
      isEnabled: $('#fEnabled').is(':checked')
    };
    if(!id){
      if(!bodyCreate.processType||!bodyCreate.deviceName||!bodyCreate.terminalIp){ $('#formErr').text('工序/名称/IP 为必填'); return; }
      fetch(api.create, {method:'POST', headers: hdr, body: JSON.stringify(bodyCreate)}).then(r=>
        r.ok? (bootstrap.Modal.getInstance(document.getElementById('editModal')).hide(), loadData()) : r.json().then(j=> $('#formErr').text(j.message||'创建失败'))
      );
    } else {
      fetch(api.update(id), {method:'PUT', headers: hdr, body: JSON.stringify(bodyUpdate)}).then(r=>
        r.status===204? (bootstrap.Modal.getInstance(document.getElementById('editModal')).hide(), loadData()) : r.json().then(j=> $('#formErr').text(j.message||'更新失败'))
      );
    }
  }

  function toggleEnable(tr){
    const id = tr.data('id');
    const enabled = tr.find('td').eq(6).find('.badge').hasClass('bg-success');
    fetch(api.setEnabled(id), {method:'PUT', headers: hdr, body: JSON.stringify({ isEnabled: !enabled })})
      .then(r=> r.status===204 ? loadData() : r.json().then(j=> alert(j.message||'操作失败')));
  }

  function delOne(id){ if(!confirm('确认删除?')) return; fetch(api.del(id), {method:'DELETE', headers: hdr}).then(r=> r.status===204? loadData(): r.json().then(j=> alert(j.message||'删除失败'))); }

  function batchIds(){ return $('.rowChk:checked').map((i,e)=> $(e).closest('tr').data('id')).get(); }

  function batchEnable(isEnabled){
    const ids = batchIds(); if(ids.length===0) { alert('请先勾选行'); return; }
    fetch(api.batchEnable, {method:'POST', headers: hdr, body: JSON.stringify({ ids, isEnabled })}).then(r=> r.json()).then(res=>{
      $('#opMsg').text(`已${isEnabled?'启用':'停用'} ${res.affected||0}/${res.total||ids.length}`);
      loadData();
    });
  }

  function openBatchBind(){
    const ids = batchIds(); if(ids.length===0) { alert('请先勾选行'); return; }
    // 默认选择筛选的工序
    $('#bProcessType').val($('#filterProcess').val());
    refreshBatchEquipOptions();
    new bootstrap.Modal('#bindModal').show();
  }

  function doBatchBind(){
    $('#bindErr').text('');
    const ids = batchIds(); if(ids.length===0){ $('#bindErr').text('未选择设备'); return; }
    const pe = $('#bEquip').val(); if(!pe){ $('#bindErr').text('请选择工序设备'); return; }
    fetch(api.batchBind, {method:'POST', headers: hdr, body: JSON.stringify({ ids, processEquipId: pe })}).then(r=> r.json()).then(res=>{
      $('#opMsg').text(`绑定成功 ${res.successCount}/${res.total}, 跳过 ${res.failedCount}`);
      bootstrap.Modal.getInstance(document.getElementById('bindModal')).hide();
      loadData();
    });
  }

  function batchUnbind(){
    const ids = batchIds(); if(ids.length===0) { alert('请先勾选行'); return; }
    fetch(api.batchUnbind, {method:'POST', headers: hdr, body: JSON.stringify({ ids })}).then(r=> r.json()).then(res=>{
      $('#opMsg').text(`解绑成功 ${res.successCount}/${res.total}`);
      loadData();
    });
  }

  function batchDelete(){
    const ids = batchIds(); if(ids.length===0) { alert('请先勾选行'); return; }
    if(!confirm('确认批量删除选中设备？')) return;
    fetch(api.batchDelete, {method:'POST', headers: hdr, body: JSON.stringify({ ids })}).then(r=> r.json()).then(res=>{
      $('#opMsg').text(`删除成功 ${res.successCount}/${res.total}, 失败 ${res.failedCount}`);
      loadData();
    });
  }

  function refreshEquipOptions(onlyEnabled = true){
    const pt = $('#fProcessType').val();
    const sel = $('#fEquip'); sel.empty(); sel.append('<option value="">无（不绑定）</option>');
    if(!pt){ return Promise.resolve(); }
    const qs = new URLSearchParams({ pageIndex:1, pageSize: 1000, processType: pt });
    if(onlyEnabled){ qs.append('enabled', 'true'); }
    return fetch(`${api.peList}?${qs.toString()}`).then(r=>r.json()).then(res=>{
      (res.items||[]).forEach(x=> sel.append(`<option value='${x.id}'>${x.number} - ${esc(x.name||'')}</option>`));
    });
  }

  function refreshBatchEquipOptions(){
    const pt = $('#bProcessType').val();
    const sel = $('#bEquip'); sel.empty();
    if(!pt){ sel.append('<option value="">(请选择工序类型)</option>'); return; }
    const qs = new URLSearchParams({ pageIndex:1, pageSize: 1000, processType: pt, enabled: true });
    fetch(`${api.peList}?${qs.toString()}`).then(r=>r.json()).then(res=>{
      sel.append('<option value="">(请选择)</option>');
      (res.items||[]).forEach(x=> sel.append(`<option value='${x.id}'>${x.number} - ${esc(x.name||'')}</option>`));
    });
  }

  function renderStatus(s){
    if(!s) return '<span class="badge bg-secondary">Unknown</span>';
    const map = { Online:'success', Offline:'secondary', Disabled:'dark'};
    const cls = map[s]||'info';
    return `<span class='badge bg-${cls}'>${esc(s)}</span>`;
  }

  function fmtTime(t){ if(!t) return ''; const d = new Date(t); if(isNaN(d)) return ''; return d.toLocaleString(); }
  function esc(s){ return (s||'').toString().replace(/[&<>"']/g, c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;','\'':'&#39;'}[c])); }
  function toGuidOrNull(v){ if(!v) return null; return v; }
  function toGuidOrEmpty(v){ if(!v) return '00000000-0000-0000-0000-000000000000'; return v; }

  // 启动
  $(init);
})();
