(function(){
  const DEFAULT_FORMAT = "Y-m-d H:i:S";

  function resolveInput(target){
    if(!target) return null;
    if(typeof target === "string"){
      if(target.startsWith("#")){
        return document.querySelector(target);
      }
      return document.getElementById(target);
    }
    if(target instanceof Element) return target;
    return null;
  }

  function buildOptions(input){
    const format = input.dataset.dateFormat || DEFAULT_FORMAT;
    const allowSeconds = /S/.test(format);
    const opts = {
      enableTime: true,
      time_24hr: true,
      allowInput: true,
      minuteIncrement: Number.parseInt(input.dataset.minuteStep || "1", 10),
      dateFormat: format,
      locale: window.flatpickr && window.flatpickr.l10ns && window.flatpickr.l10ns.zh ? window.flatpickr.l10ns.zh : undefined,
      enableSeconds: allowSeconds,
      onReady: attachFooter,
      onOpen: ensureFooter,
      onValueUpdate: syncDataset
    };
    if(input.dataset.maxDate) opts.maxDate = input.dataset.maxDate;
    if(input.dataset.minDate) opts.minDate = input.dataset.minDate;
    return opts;
  }

  function syncDataset(selectedDates, dateStr, instance){
    if(!instance || !instance.input) return;
    if(instance.input.dataset && dateStr){
      instance.input.dataset.currentValue = dateStr;
    } else if(instance.input.dataset) {
      delete instance.input.dataset.currentValue;
    }
  }

  function attachFooter(selectedDates, dateStr, instance){
    ensureFooter(selectedDates, dateStr, instance);
  }

  function ensureFooter(selectedDates, dateStr, instance){
    if(!instance || !instance.calendarContainer) return;
    const container = instance.calendarContainer;
    if(container.querySelector('.flatpickr-footer')) return;
    const footer = document.createElement('div');
    footer.className = 'flatpickr-footer';

    const nowBtn = document.createElement('button');
    nowBtn.type = 'button';
    nowBtn.textContent = '现在';
    nowBtn.addEventListener('click', () => {
      const now = new Date();
      instance.setDate(now, true);
    });

    const clearBtn = document.createElement('button');
    clearBtn.type = 'button';
    clearBtn.textContent = '清除';
    clearBtn.addEventListener('click', () => {
      instance.clear();
      instance.input.dispatchEvent(new Event('change', { bubbles: true }));
    });

    footer.appendChild(nowBtn);
    footer.appendChild(clearBtn);
    container.appendChild(footer);
  }

  function init(context){
    if(!window.flatpickr) return;
    const scope = context instanceof Element ? context : document;
    const inputs = scope.querySelectorAll('[data-datetime-picker]');
    inputs.forEach(input => {
      if(input.dataset.datetimePickerBound === '1') return;
      input.dataset.datetimePickerBound = '1';
      const instance = window.flatpickr(input, buildOptions(input));
      if(input.value){
        instance.setDate(input.value, false, input.dataset.dateFormat || DEFAULT_FORMAT);
      }
    });
  }

  function setValue(target, value){
    const input = resolveInput(target);
    if(!input) return;
    if(input._flatpickr){
      if(value){
        input._flatpickr.setDate(value, false, input.dataset.dateFormat || DEFAULT_FORMAT);
      } else {
        input._flatpickr.clear();
      }
    } else {
      input.value = value || '';
    }
  }

  function clear(context){
    const scope = resolveInput(context) || (context instanceof Element ? context : null) || null;
    const root = scope ? scope : document;
    const inputs = root.querySelectorAll('[data-datetime-picker]');
    inputs.forEach(input => {
      if(input._flatpickr){
        input._flatpickr.clear();
      } else {
        input.value = '';
      }
    });
  }

  document.addEventListener('DOMContentLoaded', () => init(document));

  // 导出初始化函数供其他脚本调用
  window.initializeDateTimePicker = function(selector) {
    const elements = document.querySelectorAll(selector);
    elements.forEach(element => {
      if (!element.hasAttribute('data-datetime-picker')) {
        element.setAttribute('data-datetime-picker', '');
      }
    });
    init(document);
  };

  window.AdminDatetimePicker = {
    refresh: init,
    setValue,
    clear
  };
})();
