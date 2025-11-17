(function(){
  const apiBase = (window.EsopApi?.baseUrl)||'';
  let pageIndex = 1, pageSize = 20, total = 0;
  let lastQuery = {};
  let currentDetailId = null;
  let logsSkip = 0;

  function qsel(id){ return document.getElementById(id); }
  function fmtTime(t){ if(!t) return '-'; const dt = new Date(t); return dt.toLocaleString(); }
  function ell(s,len){ if(!s) return ''; s=String(s); return s.length>len? (s.slice(0,len-2)+'..'):s; }

  async function fetchList(){
    const p = new URLSearchParams();
    if(lastQuery.deviceCode) p.append('deviceCode', lastQuery.deviceCode);
    if(lastQuery.statuses) p.append('statuses', lastQuery.statuses);
    if(lastQuery.docType) p.append('docType', lastQuery.docType);
    if(lastQuery.docCode) p.append('docCode', lastQuery.docCode);
    if(lastQuery.createdFrom) p.append('createdFrom', lastQuery.createdFrom);
    if(lastQuery.createdTo) p.append('createdTo', lastQuery.createdTo);
    if(lastQuery.updatedFrom) p.append('updatedFrom', lastQuery.updatedFrom);
    if(lastQuery.updatedTo) p.append('updatedTo', lastQuery.updatedTo);
    p.append('pageIndex', pageIndex); p.append('pageSize', pageSize);
    const url = `${apiBase}/api/admin/syncjobs/list?${p}`;
    const r = await fetch(url, { cache:'no-cache' });
    if(!r.ok) throw new Error('list failed');
    return await r.json();
  }

  function renderList(data){
    total = data.total||0;
    const items = data.items||[];
    qsel('pagerInfo').textContent = `第 ${data.pageIndex}/${Math.max(1, Math.ceil(total/pageSize))} 页，共 ${total} 条`;
    const tbody = qsel('jobsBody');
    tbody.innerHTML = '';
    items.forEach(it => {
      const tr = document.createElement('tr');
      tr.innerHTML = `
        <td>${it.id}</td>
        <td class="ellipsis" title="${it.deviceCode||''}">${it.deviceCode||''}</td>
        <td>${it.status} (${it.attempts})</td>
        <td class="ellipsis" title="${it.docType||''}/${it.docCode||''}">${it.docType||''}/${it.docCode||''}</td>
        <td>${it.version??''}</td>
        <td>${fmtTime(it.updatedAt)}</td>
        <td class="hash-mono ellipsis" title="${it.etag||''}">${ell(it.etag||'', 32)}</td>
        <td class="hash-mono ellipsis" title="${it.sha256||''}">${ell(it.sha256||'', 48)}</td>
        <td class="hash-mono ellipsis" title="${it.remoteHash||''}">${ell(it.remoteHash||'', 32)}</td>
      `;
      tr.style.cursor='pointer';
      tr.addEventListener('click', ()=> openDetail(it.id));
      tbody.appendChild(tr);
    });
  }

  async function openDetail(id){
    currentDetailId = id; logsSkip = 0;
    const url = `${apiBase}/api/admin/syncjobs/${id}`;
    const r = await fetch(url, { cache:'no-cache' });
    if(!r.ok) return;
    const d = await r.json();
    const t = qsel('detailTable'); t.innerHTML = '';
    const rows = [
      ['JobId', d.id],
      ['设备', d.deviceCode||'-'],
      ['状态/尝试', `${d.status} / ${d.attempts}`],
      ['文档', `${d.docType||''}/${d.docCode||''}`],
      ['版本', d.version??'-'],
      ['更新时间', fmtTime(d.updatedAt)],
      ['ETag', d.etag||'-'],
      ['Sha256', d.sha256||'-'],
      ['RemoteHash', d.remoteHash||'-'],
      ['文件大小', (d.fileSize||0)+' B']
    ];
    rows.forEach(([k,v])=>{ const tr=document.createElement('tr'); tr.innerHTML=`<td style="width:120px;">${k}</td><td class="hash-mono">${v}</td>`; t.appendChild(tr); });
    qsel('logBox').innerHTML='';
    loadMoreLogs();
    const modal = new bootstrap.Modal(qsel('jobDetailModal'));
    modal.show();
  }

  async function loadMoreLogs(){
    if(!currentDetailId) return;
    const url = `${apiBase}/api/admin/syncjobs/${currentDetailId}/logs?skip=${logsSkip}&take=100`;
    const r = await fetch(url, { cache:'no-cache' });
    if(!r.ok) return;
    const data = await r.json();
    const items = data.items||[];
    const box = qsel('logBox');
    items.forEach(l => {
      const div = document.createElement('div');
      div.className = 'log-line';
      div.textContent = `[${fmtTime(l.time)}] [${String(l.level||'info').toUpperCase()}] ${l.message}${l.data?(' ['+l.data+']'):''}`;
      box.appendChild(div);
    });
    logsSkip += items.length;
  }

  function bind(){
    qsel('btnQuery').addEventListener('click', async ()=>{
      pageIndex = 1;
      lastQuery = {
        deviceCode: qsel('fDevice').value.trim(),
        statuses: qsel('fStatuses').value.trim(),
        docType: qsel('fDocType').value.trim(),
        docCode: qsel('fDocCode').value.trim(),
        createdFrom: qsel('fCreatedFrom').value || '',
        createdTo: qsel('fCreatedTo').value || '',
        updatedFrom: qsel('fUpdatedFrom').value || '',
        updatedTo: qsel('fUpdatedTo').value || ''
      };
      const res = await fetchList();
      renderList(res);
    });
    qsel('btnClear').addEventListener('click', ()=>{
      ['fDevice','fStatuses','fDocType','fDocCode','fCreatedFrom','fCreatedTo','fUpdatedFrom','fUpdatedTo'].forEach(id=> qsel(id).value='');
    });
    qsel('btnPrev').addEventListener('click', async ()=>{
      if(pageIndex>1){ pageIndex--; const res=await fetchList(); renderList(res); }
    });
    qsel('btnNext').addEventListener('click', async ()=>{
      const maxPage = Math.max(1, Math.ceil(total/pageSize));
      if(pageIndex<maxPage){ pageIndex++; const res=await fetchList(); renderList(res); }
    });
    qsel('btnLogsMore').addEventListener('click', loadMoreLogs);
  }

  // 初始加载
  document.addEventListener('DOMContentLoaded', async ()=>{
    bind();
    try{
      const res = await fetchList();
      renderList(res);
    }catch(e){ console.warn('load list fail', e); }
  });
})();
