// 注册/登录页新流程：
// 未注册：输入设备编码 → 获取设备信息（含工序/设备/IP/MAC）→ 切换到已注册视图
// 已注册：展示只读信息 → 点击“设备登录”→ 写入本地缓存并进入主界面

(function(){
    document.addEventListener('DOMContentLoaded', function() {
        const el = {
            title: document.getElementById('pageTitle'),
            sub: document.getElementById('pageSubtitle'),
            btnReset: document.getElementById('btnReset'),
            vUnreg: document.getElementById('viewUnregistered'),
            vReg: document.getElementById('viewRegistered'),
            inputCode: document.getElementById('inputDeviceCode'),
            btnRegister: document.getElementById('btnRegisterByCode'),
            btnLogin: document.getElementById('btnLogin'),
            vProcessName: document.getElementById('vProcessName'),
            vEquipCode: document.getElementById('vEquipCode'),
            vEquipName: document.getElementById('vEquipName'),
            vDeviceCode: document.getElementById('vDeviceCode'),
            vDeviceName: document.getElementById('vDeviceName'),
            vIp: document.getElementById('vIp'),
            vMac: document.getElementById('vMac'),
            regAlert: document.getElementById('registeredAlert')
        };
         // 本地存储键名（用于存储设备注册信息，包含：工序/设备/IP/MAC/注册时间）
        const PROFILE_KEY = 'esop_device_profile';
        //ESOP 终端 本地存储键名（用于存储已注册设备信息，包含：设备编码/注册时间）
        const DEVICE_KEY = 'esop_device';

        function loadProfile(){ const s = localStorage.getItem(PROFILE_KEY); return s? JSON.parse(s): null; }
        function saveProfile(p){ localStorage.setItem(PROFILE_KEY, JSON.stringify(p)); }

        function clearAll(){ localStorage.removeItem(PROFILE_KEY); localStorage.removeItem(DEVICE_KEY); }

        function toRegisteredView(info, message, disableLogin){
            el.title.textContent = '设备登录';
            el.sub.textContent = '设备已注册,请确认信息后登录';
            el.vUnreg.classList.add('d-none');
            el.vReg.classList.remove('d-none');
            el.btnReset.classList.remove('d-none');
            el.regAlert.classList.remove('d-none');
            if (message) { el.regAlert.innerHTML = `<i class="bi bi-info-circle"></i> ${message}`; }
            // 填充只读信息
            const procMap = { SJ:'塑胶', HJ:'焊接', DPH:'动平衡' };
            el.vProcessName.textContent = info.processName || procMap[info.processType] || '-';
            el.vEquipCode.textContent = info.equipmentCode || info.equipmentId || '-';
            el.vEquipName.textContent = info.equipmentName || '-';
            el.vDeviceCode.textContent = info.deviceCode || '-';
            el.vDeviceName.textContent = info.deviceName || '';
            el.vIp.textContent = info.ip || '-';
            el.vMac.textContent = info.mac || '-';
            el.btnLogin.disabled = !!disableLogin;
        }

        function toUnregisteredView(){
            el.title.textContent = '设备注册';
            el.sub.textContent = '请输入设备编码进行注册';
            el.vUnreg.classList.remove('d-none');
            el.vReg.classList.add('d-none');
            el.btnReset.classList.add('d-none');
            el.regAlert.classList.add('d-none');
        }

        // 初始：若已有已注册信息或资料，直接进入已注册视图
        const devStr = localStorage.getItem(DEVICE_KEY);
        const dev = devStr ? JSON.parse(devStr) : null;
        let profile = loadProfile();
        const prefillCode = sessionStorage.getItem('prefill_device_code');
        if (dev?.isRegistered) {
            if (!profile && dev?.deviceCode && window.EsopApi?.getDeviceInfo) {
                // 若只有本地登录信息而没有详细资料，尝试拉取设备资料以显示工序/设备编码名称
                (async ()=>{
                    try{
                        const info = await window.EsopApi.getDeviceInfo(dev.deviceCode);
                        if (info && info.deviceCode) { saveProfile(info); profile = info; toRegisteredView(info); return; }
                    }catch{}
                    toRegisteredView(dev);
                })();
            } else {
                toRegisteredView(profile || dev);
            }
        } else if (profile) {
            toRegisteredView(profile);
        } else if (prefillCode) {
            // 仅有编码时也进入已注册视图，引导用户修复
            sessionStorage.removeItem('prefill_device_code');
            toRegisteredView({ deviceCode: prefillCode }, '检测到当前设备登录无效，请检查设备状态或联系管理员', true);
        } else {
            toUnregisteredView();
        }

        // 事件：按编码注册（获取设备信息）
        el.btnRegister.addEventListener('click', async () => {
            const code = (el.inputCode.value || '').trim();
            if (!code) { el.inputCode.focus(); el.inputCode.classList.add('is-invalid'); return; }
            try{
                const info = await window.EsopApi?.getDeviceInfo(code);
                if (!info || !info.deviceCode) throw new Error('NOT_FOUND');
                saveProfile(info);
                toRegisteredView(info);
                if (window.UI && UI.success) 
                    UI.success('设备信息验证通过，请点击“设备登录”进入主界面。');
                 else 
                    console.log('设备信息验证通过');
            }catch(err){
                console.error(err);
                if (window.UI && UI.error) 
                    UI.error('设备不存在或不可用，请检查设备编码。'); 
                else 
                    alert('设备不存在或不可用，请检查设备编码。');
            }
        });

        // 事件：登录（写入 esop_device 并进入主界面）
        el.btnLogin.addEventListener('click', async () => {
            const p = loadProfile();
            if (!p) { 
            if (window.UI && UI.warn) 
                UI.warn('请先注册或读取设备信息'); 
             else 
                alert('请先注册或读取设备信息'); 
            return; 
                }
            try {
                // 服务端校验登录有效性
                const loginInfo = await window.EsopApi?.loginDevice({ ip: p.ip, mac: p.mac, processType: p.processType });
                const data = {
                    deviceCode: loginInfo.deviceCode,
                    deviceName: loginInfo.deviceName,
                    processType: loginInfo.processType,
                    equipmentId: loginInfo.equipmentId,
                    ip: loginInfo.ip,
                    mac: loginInfo.mac,
                    isRegistered: true,
                    registeredAt: loginInfo.registeredAt || new Date().toISOString()
                };
                localStorage.setItem(DEVICE_KEY, JSON.stringify(data));
                if (window.UI && UI.success) UI.success('登录成功，即将进入主界面...');
                setTimeout(()=> window.location.href='./main.html', 200);
            } catch (err) {
                console.error(err);
                if (window.UI && UI.error) 
                    UI.error('设备登录校验失败，请检查终端信息或联系管理员');
                 else
                     alert('设备登录校验失败，请检查终端信息或联系管理员');
            }
        });

        // 事件：重置（清空缓存，回未注册）
        el.btnReset.addEventListener('click', async () => {
            let ok = true;
            if (window.UI && UI.confirm) {
                ok = await UI.confirm({ title:'确认重置终端', message:'确认要重置【ESOP 智能终端】并返回注册页吗？', okText:'确认', cancelText:'取消' });
            } else {
                ok = confirm('确认要重置【ESOP 智能终端】吗？');
            }
            if (!ok) return;
            clearAll();
            toUnregisteredView();
        });
    });
})();
