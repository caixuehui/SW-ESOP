// 简易 Bootstrap UI 工具：Toast 与确认对话框
// 依赖：Bootstrap 5 bundle 已加载（含 Modal/Toast JS）
(function(){
  function ensureToastContainer(){
    let c = document.getElementById('esopToastContainer');
    if (!c){
      c = document.createElement('div');
      c.id = 'esopToastContainer';
      // 默认屏幕正中
      c.className = 'toast-container position-fixed top-50 start-50 translate-middle p-3';
      c.style.zIndex = 2000; // 高于常规内容
      document.body.appendChild(c);
    }
    return c;
  }

  function toast({ title, message, type = 'info', delay = 3000 }){
    const container = ensureToastContainer();
    const id = 't'+Date.now()+Math.random().toString(16).slice(2);
    const color = (type==='success')? 'bg-success text-white'
      : (type==='danger' || type==='error')? 'bg-danger text-white'
      : (type==='warning')? 'bg-warning text-dark'
      : 'bg-info text-white';
    const headerIcon = (type==='success')? 'bi-check-circle'
      : (type==='danger' || type==='error')? 'bi-exclamation-octagon'
      : (type==='warning')? 'bi-exclamation-triangle'
      : 'bi-info-circle';

    const el = document.createElement('div');
    el.className = 'toast align-items-center show';
    el.role = 'alert'; el.ariaLive = 'assertive'; el.ariaAtomic = 'true';
    el.innerHTML = `
      <div class="toast-header ${color}">
        <i class="bi ${headerIcon} me-2"></i>
        <strong class="me-auto">${title || '提示'}</strong>
        <small class="text-light">现在</small>
        <button type="button" class="btn-close btn-close-white ms-2 mb-1" data-bs-dismiss="toast" aria-label="关闭"></button>
      </div>
      <div class="toast-body">${message || ''}</div>
    `;
    container.appendChild(el);
    try{
      const t = new bootstrap.Toast(el, { delay, autohide: true });
      t.show();
      el.addEventListener('hidden.bs.toast', ()=>{ el.remove(); });
    }catch{
      // 如果 Bootstrap JS 不可用，退回原生 alert
      alert((title? (title+': '):'') + (message||''));
      setTimeout(()=> el.remove(), delay);
    }
  }

  function ensureConfirmModal(){
    let m = document.getElementById('esopConfirmModal');
    if (m) return m;
    m = document.createElement('div');
    m.id = 'esopConfirmModal';
    m.className = 'modal fade';
    m.tabIndex = -1;
    m.innerHTML = `
      <div class="modal-dialog modal-dialog-centered">
        <div class="modal-content">
          <div class="modal-header">
            <h5 class="modal-title">请确认</h5>
            <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="关闭"></button>
          </div>
          <div class="modal-body"><p class="mb-0" id="esopConfirmMessage">确定吗？</p></div>
          <div class="modal-footer">
            <button type="button" class="btn btn-secondary" id="esopConfirmCancel">取消</button>
            <button type="button" class="btn btn-primary" id="esopConfirmOk">确定</button>
          </div>
        </div>
      </div>`;
    document.body.appendChild(m);
    return m;
  }

  function confirm(options){
    const { title = '请确认', message = '确定吗？', okText = '确定', cancelText = '取消' } = options || {};
    // 若未加载 Bootstrap JS，降级为原生 confirm，避免报错
    if (!(window.bootstrap && bootstrap.Modal)) {
      return Promise.resolve(window.confirm(message));
    }
    const modalEl = ensureConfirmModal();
    modalEl.querySelector('.modal-title').textContent = title;
    modalEl.querySelector('#esopConfirmMessage').textContent = message;
    modalEl.querySelector('#esopConfirmOk').textContent = okText;
    modalEl.querySelector('#esopConfirmCancel').textContent = cancelText;
    return new Promise((resolve)=>{
      const bs = new bootstrap.Modal(modalEl, { backdrop: 'static', keyboard: false });
      let finished = false;
      const btnOk = modalEl.querySelector('#esopConfirmOk');
      const btnCancel = modalEl.querySelector('#esopConfirmCancel');
      const btnClose = modalEl.querySelector('.btn-close');

      function cleanup(){
        btnOk?.removeEventListener('click', onOk);
        btnCancel?.removeEventListener('click', onCancel);
        btnClose?.removeEventListener('click', onCancel);
        modalEl.removeEventListener('hidden.bs.modal', onHidden);
      }
      function onHidden(){
        if (!finished) { finished = true; cleanup(); resolve(false); }
      }
      function onOk(){
        if (finished) return; finished = true; cleanup(); bs.hide(); resolve(true);
      }
      function onCancel(){
        if (finished) return; finished = true; cleanup(); bs.hide(); resolve(false);
      }
      btnOk?.addEventListener('click', onOk);
      btnCancel?.addEventListener('click', onCancel);
      btnClose?.addEventListener('click', onCancel);
      modalEl.addEventListener('hidden.bs.modal', onHidden, { once: true });
      bs.show();
    });
  }

  window.UI = {
    toast,
    confirm,
    info: (msg, title='提示', delay=3000)=> toast({ title, message: msg, type:'info', delay }),
    success: (msg, title='成功', delay=2500)=> toast({ title, message: msg, type:'success', delay }),
    warn: (msg, title='注意', delay=3500)=> toast({ title, message: msg, type:'warning', delay }),
    error: (msg, title='错误', delay=4000)=> toast({ title, message: msg, type:'danger', delay })
  };
})();
