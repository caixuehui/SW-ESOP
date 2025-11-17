'use strict';
// 文档管理前端脚本：列表/筛选/创建/更新/删除/版本上传/查看版本/推广/批量推广
// 依赖：jQuery 3.x, Bootstrap 5.x
(function(){
  const ADMIN_USER = 'demo-admin';
  const hdrJson = { 'X-Admin-User': ADMIN_USER, 'Content-Type': 'application/json' };
  const hdrUpload = { 'X-Admin-User': ADMIN_USER }; // multipart 不手动设 Content-Type

  const api = {
    list: '/api/admin/documents/list',
    create: '/api/admin/documents',
    update: id => `/api/admin/documents/${id}`,
    delete: id => `/api/admin/documents/${id}`,
    upload: id => `/api/admin/documents/${id}/upload`,
    addVersion: id => `/api/admin/documents/${id}/versions`,
    deleteVersion: vid => `/api/admin/document-versions/${vid}`,
    promote: id => `/api/admin/documents/${id}/promote`,
    promoteBatch: '/api/admin/documents/promote/batch'
  };

  let pageIndex = 1, pageSize = 20, total = 0, currentDocId = null;

  function init(){
    bindEvents();
    loadDocTypes();
    loadData();
  }

  function bindEvents(){
    $('#btnSearch').on('click', ()=>{ pageIndex=1; loadData(); });
    $('#btnCreate').on('click', openCreate);
    $('#btnSave').on('click', saveDocument);
    $('#btnUpload').on('click', openUpload);
    $('#btnDoUpload').on('click', doUpload);
    $('#btnPromote').on('click', openPromote);
    $('#btnDryRun').on('click', ()=> doPromote(true));
    $('#btnDoPromote').on('click', ()=> doPromote(false));
    $('#btnBatchPromote').on('click', openBatchPromote);
    $('#btnBatchDryRun').on('click', ()=> doBatchPromote(true));
    $('#btnDoBatchPromote').on('click', ()=> doBatchPromote(false));

    $('#chkAll').on('change', function(){ $('.rowChk').prop('checked', this.checked); updateBatchButtons(); });
    $(document).on('change', '.rowChk', updateBatchButtons);

    // 行操作
    $(document).on('click', '.btn-edit', e => openEdit($(e.currentTarget).closest('tr').data('id')));
    $(document).on('click', '.btn-del', e => delOne($(e.currentTarget).closest('tr').data('id')));
    $(document).on('click', '.btn-versions', e => openVersions($(e.currentTarget).closest('tr').data('id')));
    $(document).on('click', '.btn-toggle-enabled', e => toggleEnabled($(e.currentTarget).closest('tr')));
    $(document).on('click', '.page-link[data-page]', e => { e.preventDefault(); const p=parseInt($(e.currentTarget).attr('data-page')); if(!isNaN(p)){ pageIndex=p; loadData(); } });

    // 版本删除（需求：仅未保存的草稿可删；当前后端无草稿概念，暂不提供删除按钮）
  }

  function buildQuery(){
    const qs = new URLSearchParams({ pageIndex, pageSize });
    const dt=$('#filterDocType').val(); if(dt) qs.append('docType', dt);
    const code=($('#filterCode').val()||'').toString().trim(); if(code) qs.append('code', code);
    const name=($('#filterName').val()||'').toString().trim(); if(name) qs.append('name', name);
    const remark=($('#filterRemark').val()||'').toString().trim(); if(remark) qs.append('remark', remark);
    const createdBy=($('#filterCreatedBy').val()||'').toString().trim(); if(createdBy) qs.append('createdBy', createdBy);
    const enabled=$('#filterEnabled').val(); if(enabled!=='') qs.append('enabled', enabled);
    const sort=$('#filterSort').val(); if(sort) qs.append('sort', sort);
    const desc=$('#filterDesc').val(); if(desc) qs.append('desc', desc);
    return qs;
  }

  function loadDocTypes(){
    // 简单从后端已有文档动态生成（调用一次列表取前 500）
    const qs = new URLSearchParams({ pageIndex:1, pageSize:500 });
    fetch(`${api.list}?${qs.toString()}`).then(r=>r.json()).then(res=>{
      const set = new Set((res.items||[]).map(x=> x.docType||x.DocType));
      const sel = $('#filterDocType'); sel.empty(); sel.append('<option value="">类型(全部)</option>');
      [...set].sort().forEach(t=> sel.append(`<option value='${t}'>${t}</option>`));
    });
  }

  function loadData(){
    $('#docTable tbody').html('<tr><td colspan=12 class="text-center text-secondary">加载中...</td></tr>');
    fetch(`${api.list}?${buildQuery().toString()}`).then(r=>r.json()).then(res=>{
      total = res.total||0; renderRows(res.items||[]); renderPager(); updateBatchButtons(); });
  }

  function renderRows(items){
    const tbody=$('#docTable tbody'); if(!items.length){ tbody.html('<tr><td colspan=12 class="text-center text-muted">无数据</td></tr>'); return; }
    tbody.empty();
    items.forEach(it=>{
      const docType = it.docType??it.DocType??'';
      const code = it.code??it.Code??'';
      const name = it.name??it.Name??'';
      const currentVersion = it.currentVersion??it.CurrentVersion??'-';
      const isEnabled = it.isEnabled??it.IsEnabled??false;
      const remark = esc(it.remark||it.Remark||'');
      const createdBy = esc(it.createdBy||it.CreatedBy||'');
      const updatedBy = esc(it.updatedBy||it.UpdatedBy||'');
      const createdAt = esc(fmtTime(it.createdAt||it.CreatedAt));
      const updatedAt = esc(fmtTime(it.updatedAt||it.UpdatedAt));
      const tr = $(
        `<tr data-id='${it.id}'>
          <td><input type='checkbox' class='rowChk'/></td>
          <td>${esc(docType)}</td>
          <td class='code-mono'>${esc(code)}</td>
          <td>${esc(name)}</td>
          <td>${esc(currentVersion||'-')}</td>
          <td>${isEnabled?'<span class="badge bg-success">启用</span>':'<span class="badge bg-secondary">停用</span>'}</td>
          <td class='small text-break'>${remark}</td>
          <td>${createdBy}</td>
          <td class='small-muted'>${createdAt}</td>
          <td>${updatedBy}</td>
          <td class='small-muted'>${updatedAt}</td>
          <td>
            <div class='btn-group btn-group-sm'>
              <button class='btn btn-outline-primary btn-edit'>编辑</button>
              <button class='btn btn-outline-info btn-versions'>版本</button>
              <button class='btn btn-outline-secondary btn-toggle-enabled'>${isEnabled?'停用':'启用'}</button>
              <button class='btn btn-outline-danger btn-del'>删除</button>
            </div>
          </td>
        </tr>`);
      tr.data('doc', {
        ...it,
        docType,
        code,
        name,
        currentVersion,
        isEnabled,
        remark: it.remark??it.Remark??'',
        createdBy: it.createdBy??it.CreatedBy??'',
        updatedBy: it.updatedBy??it.UpdatedBy??'',
        createdAt: it.createdAt??it.CreatedAt??null,
        updatedAt: it.updatedAt??it.UpdatedAt??null
      });
      tbody.append(tr);
    });
  }

  function renderPager(){
    const pages = Math.max(1, Math.ceil(total/pageSize));
    const pager=$('#pager'); pager.empty();
    const mk=(p,text,disabled=false,active=false)=> `<li class='page-item ${disabled?'disabled':''} ${active?'active':''}'><a class='page-link' href='#' data-page='${p}'>${text}</a></li>`;
    pager.append(mk(Math.max(1,pageIndex-1),'«', pageIndex<=1));
    const end=Math.min(pages,10); for(let p=1;p<=end;p++){ pager.append(mk(p,p,false,p===pageIndex)); }
    pager.append(mk(Math.min(pages,pageIndex+1),'»', pageIndex>=pages));
  }

  function updateBatchButtons(){
    const any = $('.rowChk:checked').length>0;
    $('#btnBatchPromote').prop('disabled', !any);
  }

  function openCreate(){
    currentDocId=null;
    $('#modalTitle').text('新建文档');
    $('#fId').val(''); $('#fDocType').prop('disabled', false).val('');
    $('#fCode').prop('disabled', false).val('');
    $('#fName').val('');
    $('#fRemark').val('');
    $('#fInitVersion').val('');
    $('#fInitFile').val('');
    $('#fEnabled').prop('checked', true);
    $('#formErr').text('');
    new bootstrap.Modal('#editModal').show();
  }

  function openEdit(id){
    currentDocId=id; $('#formErr').text('');
    const tr = $(`#docTable tr[data-id='${id}']`); const doc = tr.data('doc')||{}; const tds = tr.children('td');
    $('#modalTitle').text('编辑文档');
    $('#fId').val(id);
    $('#fDocType').val(doc.docType||doc.DocType||tds.eq(1).text()).prop('disabled', true);
    $('#fCode').val(doc.code||doc.Code||tds.eq(2).text()).prop('disabled', true);
    $('#fName').val(doc.name||doc.Name||tds.eq(3).text());
    $('#fRemark').val(doc.remark||doc.Remark||'');
    $('#fInitVersion').val(''); $('#fInitFile').val(''); // 编辑不再处理初始版本
    const enabled = doc.isEnabled!==undefined? !!doc.isEnabled : tds.eq(5).find('.badge').hasClass('bg-success');
    $('#fEnabled').prop('checked', enabled);
    new bootstrap.Modal('#editModal').show();
  }

  function saveDocument(){
    $('#formErr').text('');
    const id=$('#fId').val();
    const docType=$('#fDocType').val(); const code=$('#fCode').val(); const name=$('#fName').val();
    const enabled=$('#fEnabled').is(':checked');
    const remark=($('#fRemark').val()||'').toString().trim();
    const initVersion=$('#fInitVersion').val(); const initFile=$('#fInitFile')[0].files[0];

    if(!id){
      if(!docType||!code||!name){ $('#formErr').text('文档类型/编号/名称必填'); return; }
      // 创建流程：若有初始文件与版本则先创建文档，再上传版本；否则仅创建文档
      const body = { docType, code, name, currentVersion: initVersion||null, remark: remark||null };
      fetch(api.create, {method:'POST', headers: hdrJson, body: JSON.stringify(body)})
        .then(r=> r.ok? r.json(): r.json().then(j=> Promise.reject(j)))
        .then(docId => {
          if(initFile){
            // 上传版本（将版本设为当前）
            const fd = new FormData(); fd.append('file', initFile); fd.append('setCurrent','true');
            fetch(api.upload(docId), {method:'POST', headers: hdrUpload, body: fd})
              .then(r=> r.ok? r.json(): r.json().then(j=> Promise.reject(j)))
              .then(()=> { bootstrap.Modal.getInstance(document.getElementById('editModal')).hide(); loadData(); })
              .catch(err => { $('#formErr').text(err.message||'初始版本上传失败'); });
          } else {
            bootstrap.Modal.getInstance(document.getElementById('editModal')).hide(); loadData();
          }
        })
        .catch(err => { $('#formErr').text(err.message||'创建失败'); });
    } else {
      // 更新：仅名称/启用状态/当前版本（此处不给修改当前版本；版本变更通过上传+推广）
      const body = { name, isEnabled: enabled, remark };
      fetch(api.update(id), {method:'PUT', headers: hdrJson, body: JSON.stringify(body)})
        .then(r=> r.status===204? (bootstrap.Modal.getInstance(document.getElementById('editModal')).hide(), loadData()) : r.json().then(j=> $('#formErr').text(j.message||'更新失败')));
    }
  }

  function delOne(id){ if(!confirm('确认删除该文档?')) return; fetch(api.delete(id), {method:'DELETE', headers: hdrJson}).then(r=> r.status===204? loadData(): r.json().then(j=> alert(j.message||'删除失败'))); }

  function toggleEnabled(tr){
    const id = tr.data('id');
    const enabled = tr.find('td').eq(5).find('.badge').hasClass('bg-success');
    const body = { isEnabled: !enabled };
    fetch(api.update(id), {method:'PUT', headers: hdrJson, body: JSON.stringify(body)})
      .then(r=> r.status===204? loadData(): r.json().then(j=> alert(j.message||'操作失败')));
  }

  function openUpload(){
    const selected = $('.rowChk:checked').map((i,e)=> $(e).closest('tr').data('id')).get();
    if(selected.length!==1){ alert('请选择一个文档进行上传'); return; }
    $('#uDocId').val(selected[0]); $('#uFile').val(''); $('#uSetCurrent').prop('checked', true); $('#uPathTemplate').val(''); $('#uploadErr').text('');
    new bootstrap.Modal('#uploadModal').show();
  }

  function doUpload(){
    $('#uploadErr').text('');
    const id=$('#uDocId').val(); const file=$('#uFile')[0].files[0]; if(!file){ $('#uploadErr').text('请选择文件'); return; }
    const setCurrent=$('#uSetCurrent').is(':checked'); const pathTemplate=$('#uPathTemplate').val();
    const fd = new FormData(); fd.append('file', file); fd.append('setCurrent', setCurrent?'true':'false'); if(pathTemplate) fd.append('pathTemplate', pathTemplate);
    fetch(api.upload(id)+'?setCurrent='+setCurrent+(pathTemplate?`&pathTemplate=${encodeURIComponent(pathTemplate)}`:''), {method:'POST', headers: hdrUpload, body: fd})
      .then(r=> r.ok? r.json(): r.json().then(j=> Promise.reject(j)))
      .then(res=> { bootstrap.Modal.getInstance(document.getElementById('uploadModal')).hide(); loadData(); })
      .catch(err => { $('#uploadErr').text(err.message||'上传失败'); });
  }

  function openVersions(id){
    currentDocId=id;
    $('#versionsErr').text('');
    $('#versionsSummary').addClass('d-none').empty();
    $('#versionsContainer').html('<div class="text-secondary">加载中...</div>');
  const tr = $(`#docTable tr[data-id='${id}']`);
  const doc = tr.data('doc')||{};
  const docType = (doc.docType||doc.DocType||'').toString();
  const docCode = (doc.code||doc.Code||'').toString();
  const docName = (doc.name||doc.Name||'').toString();
  const curVerText = (doc.currentVersion||doc.CurrentVersion||'').toString();
    $('#versionsModal .modal-title').text(`版本列表 - ${docName || docCode || id}`);

    fetch(`/api/admin/documents/${id}/versions`).then(r=> r.ok? r.json(): r.json().then(j=> Promise.reject(j)))
      .then(listRaw => {
        const list = Array.isArray(listRaw) ? listRaw : [];
        const summaryHtml = `<div class='title mb-1'>${esc(docName||docCode||'未命名')}</div>
          <div class='meta'>类型 <span class='badge bg-info-subtle text-info ms-1'>${esc(docType||'-')}</span>
          · 编号 <span class='code-mono'>${esc(docCode||'-')}</span>
          · 当前版本 <span class='code-mono'>${esc(curVerText||'-')}</span>
          · 共 ${list.length} 个版本</div>`;
        $('#versionsSummary').html(summaryHtml).removeClass('d-none');
        if(!list.length){ $('#versionsContainer').html('<div class="small-muted">暂无版本</div>'); return; }
        const rows = list.map(v => {
          const versionText = (v.version||'').toString();
          const isCur = curVerText && versionText && versionText.toLowerCase()===curVerText.toLowerCase();
          const rowCls = isCur? 'table-success':'';
          const badge = isCur? "<span class='badge bg-primary-subtle text-primary ms-2'>当前</span>": '';
          return `<tr class='${rowCls}'>
            <td class='code-mono text-nowrap'>${esc(versionText)}${badge}</td>
            <td class='text-break small'>${esc(v.filePath)}</td>
            <td class='col-size'>${fmtSize(v.fileSize)}</td>
            <td class='code-mono small text-break'>${esc(v.sha256)}</td>
            <td class='small text-break'>${esc(v.eTag||'')}</td>
            <td class='small text-break'>${esc(v.remoteHash||'')}</td>
            <td class='col-meta small'>${fmtTime(v.createdAt)}<br/>${esc(v.createdBy||'')}</td>
            <td class='col-remark small text-break'>${esc(v.remark||'')}</td>
          </tr>`; }).join('');
        const html = `<table class='table table-sm table-striped table-hover align-middle'>
          <thead class='table-light'><tr>
            <th class='col-version'>版本号</th><th>路径</th><th class='col-size'>大小</th><th>SHA256</th><th>ETag</th><th>RemoteHash</th><th class='col-meta'>上传时间/人</th><th class='col-remark'>备注</th>
          </tr></thead><tbody>${rows}</tbody></table>`;
        $('#versionsContainer').html(html);
      })
      .catch(err => { $('#versionsErr').text(err.message||'加载失败'); $('#versionsContainer').html('<div class="small-muted">加载版本失败</div>'); });
    new bootstrap.Modal('#versionsModal').show();
  }

  function openPromote(){
    const selected = $('.rowChk:checked').map((i,e)=> $(e).closest('tr').data('id')).get(); if(selected.length!==1){ alert('请选择一个文档'); return; }
    $('#pDocId').val(selected[0]); $('#pNewVersion').val(''); $('#pUnstartedOnly').prop('checked', true); $('#pDryRun').prop('checked', false); $('#pReason').val(''); $('#promoteErr').text(''); $('#promoteResult').empty();
    new bootstrap.Modal('#promoteModal').show();
  }

  function doPromote(dryRun){
    $('#promoteErr').text(''); $('#promoteResult').text('执行中...');
    const id=$('#pDocId').val(); const newVersion=$('#pNewVersion').val(); if(!newVersion){ $('#promoteErr').text('目标版本必填'); return; }
    const body = { newVersion, updateUnstartedOnly: $('#pUnstartedOnly').is(':checked'), dryRun: dryRun, reason: $('#pReason').val() };
    fetch(api.promote(id), {method:'POST', headers: hdrJson, body: JSON.stringify(body)})
      .then(r=> r.ok? r.json(): r.json().then(j=> Promise.reject(j)))
      .then(res=> {
        $('#promoteResult').html(`<div>推广结果：更新工单 ${res.affectedWorkOrders}，更新关联行 ${res.updatedWorkOrderDocuments}，跳过(状态) ${res.skippedByStatus}，跳过(固定版本) ${res.skippedByPinnedVersion}</div>`);
        if(!dryRun){ loadData(); }
      })
      .catch(err => { $('#promoteErr').text(err.message||'推广失败'); $('#promoteResult').empty(); });
  }

  function openBatchPromote(){
    const ids = $('.rowChk:checked').map((i,e)=> $(e).closest('tr').data('id')).get(); if(ids.length===0){ alert('请选择至少一个文档'); return; }
    $('#bpNewVersion').val(''); $('#bpUnstartedOnly').prop('checked', true); $('#bpDryRun').prop('checked', false); $('#bpReason').val(''); $('#batchPromoteErr').text(''); $('#batchPromoteResult').empty();
    new bootstrap.Modal('#batchPromoteModal').show();
  }

  function doBatchPromote(dryRun){
    $('#batchPromoteErr').text(''); $('#batchPromoteResult').text('执行中...');
    const newVersion=$('#bpNewVersion').val(); if(!newVersion){ $('#batchPromoteErr').text('目标版本必填'); return; }
    const ids = $('.rowChk:checked').map((i,e)=> $(e).closest('tr').data('id')).get(); if(ids.length===0){ $('#batchPromoteErr').text('未选择文档'); return; }
    const body = { documentIds: ids, newVersion, updateUnstartedOnly: $('#bpUnstartedOnly').is(':checked'), dryRun: dryRun, reason: $('#bpReason').val(), includeAll: false };
    fetch(api.promoteBatch, {method:'POST', headers: hdrJson, body: JSON.stringify(body)})
      .then(r=> r.ok? r.json(): r.json().then(j=> Promise.reject(j)))
      .then(res=> {
        const lines = res.items.map(x=> `${x.documentId}: 更新工单 ${x.affectedWorkOrders}, 更新 ${x.updatedWorkOrderDocuments}, 跳过状态 ${x.skippedByStatus}, 跳过固定 ${x.skippedByPinnedVersion}`);
        $('#batchPromoteResult').html(`<div class='small'>结果:<br/>${lines.join('<br/>')}</div>`);
        if(!dryRun){ loadData(); }
      })
      .catch(err => { $('#batchPromoteErr').text(err.message||'批量推广失败'); $('#batchPromoteResult').empty(); });
  }

  function fmtSize(b){ if(b===undefined||b===null) return ''; const units=['B','KB','MB','GB','TB']; let value=Number(b); if(isNaN(value)) return ''; let idx=0; while(value>=1024 && idx<units.length-1){ value/=1024; idx++; } const display = idx===0? value.toString(): value.toFixed(2).replace(/\.00$/,''); return `${display} ${units[idx]}`; }
  function fmtTime(t){ if(!t) return ''; const d=new Date(t); if(isNaN(d)) return ''; return d.toLocaleString(); }
  function esc(s){ return (s||'').toString().replace(/[&<>"']/g, c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;','\'':'&#39;'}[c])); }

  $(init);
})();
