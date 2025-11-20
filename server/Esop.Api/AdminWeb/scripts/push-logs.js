(function () {
  const API_BASE = "/api/admin/pushlogs";
  const DEFAULT_HEADERS = {
    "Content-Type": "application/json",
    "X-Admin-User": window.LOCAL_ADMIN_USER || "demo-admin"
  };

  const state = {
    pageIndex: 1,
    pageSize: 20,
    total: 0,
    totalPages: 0,
    isLoading: false
  };

  const elements = {
    form: document.getElementById("filterForm"),
    btnSearch: document.getElementById("btnSearch"),
    btnReset: document.getElementById("btnReset"),
    tbody: document.querySelector("#logTable tbody"),
    pager: document.getElementById("pager"),
    pagerInfo: document.getElementById("pagerInfo"),
    pageSizeSelect: document.getElementById("pageSizeSelect"),
    tableWrapper: document.getElementById("tableWrapper"),
    loadingOverlay: document.getElementById("loadingOverlay"),
    footer: document.getElementById("tableFooter")
  };

  let heightAdjustFrame = null;

  function adjustTableHeight() {
   

    // 获取页面高度
    var pageHeight = window.innerHeight ;
            
    // 获取头部高度
     var headerHeight = $('#filterForm').outerHeight(true);
            
    // 计算内容区域应有的高度
    var contentHeight = pageHeight - headerHeight-100; // 预留底部空间  - 80
   // contentHeight = Math.max(contentHeight, 220);

    // 将计算后的高度应用到内容区域
    $('.table-scroll').height(contentHeight);

  }

  function scheduleHeightAdjust() {
    if (heightAdjustFrame) {
      cancelAnimationFrame(heightAdjustFrame);
    }
    heightAdjustFrame = requestAnimationFrame(() => {
      heightAdjustFrame = null;
      adjustTableHeight();
    });
  }

  window.addEventListener("resize", scheduleHeightAdjust);

  function buildQuery() {
    const params = new URLSearchParams();
    const formData = new FormData(elements.form);

    const begin = formData.get("filterBegin");
    const end = formData.get("filterEnd");
    const device = formData.get("filterDevice");
    const equipment = formData.get("filterEquipment");
    const evt = formData.get("filterEvent");
    const channel = formData.get("filterChannel");
    const status = formData.get("filterStatus");
    const trigger = formData.get("filterTrigger");
    const correlation = formData.get("filterCorrelation");
    const parent = formData.get("filterParent");

    const beginIso = toLocalIsoString(begin);
    const endIso = toLocalIsoString(end);
    if (beginIso) params.append("begin", beginIso);
    if (endIso) params.append("end", endIso);
    if (device) params.append("deviceCode", device.trim());
    if (equipment) params.append("equipmentId", equipment.trim());
    if (evt) params.append("eventName", evt);
    if (channel) params.append("channel", channel);
    if (status) params.append("status", status);
    if (trigger) params.append("trigger", trigger);
    if (correlation) params.append("correlationId", correlation.trim());
    if (parent) params.append("parentId", parent.trim());

    params.append("page", state.pageIndex.toString());
    params.append("pageSize", state.pageSize.toString());

    return params.toString();
  }

  function setLoading(isLoading) {
    state.isLoading = isLoading;
    if (elements.loadingOverlay) {
      elements.loadingOverlay.style.display = isLoading ? "flex" : "none";
    }
    if (elements.tableWrapper) {
      elements.tableWrapper.classList.toggle("loading", isLoading);
    }
    if (elements.footer) {
      elements.footer.classList.toggle("disabled", isLoading);
    }
  }

  async function loadData() {
    setLoading(true);
    const query = buildQuery();
    try {
      const response = await fetch(`${API_BASE}?${query}`, {
        method: "GET",
        headers: DEFAULT_HEADERS
      });

      if (!response.ok) {
        UI.error("加载推送日志失败");
        return;
      }

      const payload = await response.json();
      const total = payload.total ?? payload.Total ?? 0;
      const pageSize = payload.pageSize ?? payload.PageSize ?? state.pageSize;
      state.total = total;
      state.pageSize = Number(pageSize) || state.pageSize;
      state.totalPages = total > 0 ? Math.ceil(total / state.pageSize) : 0;
      if (elements.pageSizeSelect && elements.pageSizeSelect.value !== String(state.pageSize)) {
        elements.pageSizeSelect.value = String(state.pageSize);
      }
      renderTable(payload.items || payload.Items || []);
      renderPager();
    } catch (err) {
      console.error("Failed to load push logs", err);
      UI.error("无法连接推送日志接口");
    } finally {
      setLoading(false);
    }
  }

  function renderTable(items) {
    if (!items.length) {
      elements.tbody.innerHTML = '<tr><td colspan="10" class="text-center text-muted py-4">暂无数据</td></tr>';
      scheduleHeightAdjust();
      return;
    }

    elements.tbody.innerHTML = items
      .map(item => {
        const status = normalizeStatus(item.status ?? item.Status);
        const attempts = item.attemptCount ?? item.attempts ?? item.AttemptCount ?? 0;
        const maxAttempts = item.maxAttempts ?? item.MaxAttempts ?? attempts;
        const triggerType = normalizeTrigger(item.triggerType ?? item.TriggerType);
        const triggeredBy = item.triggeredBy || item.TriggeredBy;
        const channel = item.channel || item.Channel;
        const errorMessage = item.errorReason || item.errorMessage || item.ErrorReason || "";
        const rowClass = status === "Failed" ? "table-danger" : status === "Pending" ? "table-warning" : "";
        const disabledReplay = status === "Pending";
        const disabledAck = status === "Success";
        const ackButtonClass = disabledAck ? "btn btn-sm btn-success" : "btn btn-sm btn-outline-success";
        const ackButtonTitle = disabledAck ? "已标记成功" : "标记成功";
        const ackButtonIcon = disabledAck ? "patch-check-fill" : "check-lg";
        return `<tr data-id="${item.id || item.Id}" data-status="${status}" data-trigger="${triggerType}" data-attempts="${attempts}" data-max-attempts="${maxAttempts}" class="${rowClass}">
          <td class="text-nowrap" data-role="triggeredAt">${formatDate(item.triggeredAt || item.createdUtc || item.CreatedUtc)}</td>
          <td data-role="target"><div>${escapeHtml(item.deviceCode || item.DeviceCode || "-")}</div><div class="text-muted small">${escapeHtml(item.equipmentNumber || item.equipmentId || item.EquipmentNumber || "-")}</div></td>
          <td data-role="event">${escapeHtml(item.eventName || item.EventName || "-")}</td>
          <td class="text-nowrap" data-role="channel">${renderChannel(channel)}</td>
          <td data-role="status">${renderStatusBadge(status)}</td>
          <td data-role="attempts">${attempts}/${maxAttempts}</td>
          <td data-role="trigger">${renderTriggerBadge(triggerType, triggeredBy)}</td>
          <td class="text-nowrap" data-role="completed">${formatDate(item.completedAt || item.finishedUtc || item.CompletedAt)}</td>
          <td data-role="error">${renderErrorCell(errorMessage)}</td>
          <td class="text-nowrap" data-role="actions">
            <button class="btn btn-sm btn-outline-primary me-1" data-action="replay" ${disabledReplay ? "disabled" : ""} title="重放"><i class="bi bi-arrow-repeat"></i></button>
            <button class="${ackButtonClass}" data-action="ack" ${disabledAck ? "disabled" : ""} title="${ackButtonTitle}"><i class="bi bi-${ackButtonIcon}"></i></button>
          </td>
        </tr>`;
      })
      .join("");

    scheduleHeightAdjust();
  }

  function renderPager() {
    elements.pagerInfo.textContent = `${state.total} 条记录`;
    const ul = elements.pager;
    ul.innerHTML = "";

    if (state.totalPages <= 1) {
      return;
    }

    const createItem = (page, label, disabled = false, active = false) => {
      const li = document.createElement("li");
      li.className = `page-item${disabled ? " disabled" : ""}${active ? " active" : ""}`;
      const a = document.createElement("a");
      a.className = "page-link";
      a.href = "#";
      a.textContent = label;
      a.dataset.page = page;
      li.appendChild(a);
      ul.appendChild(li);
    };

    createItem(state.pageIndex - 1, "上一页", state.pageIndex === 1);

    const maxPages = Math.max(1, state.totalPages);
    const windowSize = 7;
    const half = Math.floor(windowSize / 2);
    const start = Math.max(1, state.pageIndex - half);
    const end = Math.min(maxPages, start + windowSize - 1);

    for (let i = start; i <= end; i++) {
      createItem(i, i.toString(), false, i === state.pageIndex);
    }

    createItem(state.pageIndex + 1, "下一页", state.pageIndex === maxPages);
  }

  function renderStatusBadge(status) {
    const statusMap = {
      Success: { text: "成功", cls: "success", icon: "check-circle" },
      Failed: { text: "失败", cls: "danger", icon: "exclamation-octagon" },
      Pending: { text: "排队", cls: "secondary", icon: "hourglass-split" }
    };
    const meta = statusMap[status] || { text: status || "未知", cls: "secondary", icon: "question-circle" };
    return `<span class="status-badge bg-${meta.cls}-subtle text-${meta.cls}"><i class="bi bi-${meta.icon}"></i><span>${meta.text}</span></span>`;
  }

  function renderTriggerBadge(triggerType, triggeredBy) {
    const triggerMap = {
      Auto: { text: "自动任务", cls: "info", icon: "cpu" },
      Manual: { text: "人工", cls: "warning", icon: "person" },
      Replay: { text: "重放", cls: "primary", icon: "arrow-repeat" },
      WorkOrder: { text: "工单变更", cls: "primary", icon: "clipboard-check" },
      Document: { text: "文档更新", cls: "secondary", icon: "file-earmark-text" },
      Schedule: { text: "定时任务", cls: "info", icon: "clock-history" },
      System: { text: "系统", cls: "info", icon: "gear" },
      Mark: { text: "标记", cls: "success", icon: "check2-circle" },
      Ack: { text: "标记", cls: "success", icon: "check2-circle" }
    };
    const meta = triggerMap[triggerType] || { text: triggerType || "未知", cls: "secondary", icon: "question-circle" };
    const suffix = triggeredBy ? ` · ${escapeHtml(triggeredBy)}` : "";
    return `<span class="trigger-badge bg-${meta.cls}-subtle text-${meta.cls}"><i class="bi bi-${meta.icon}"></i><span>${meta.text}${suffix}</span></span>`;
  }

  function renderErrorCell(errorMessage) {
    if (!errorMessage) return "";
    const text = escapeHtml(trimText(errorMessage, 50));
    const title = escapeHtml(errorMessage);
    return `<span class="text-danger" title="${title}">${text}</span>`;
  }

  function toLocalIsoString(input) {
    if (!input) return null;
    const raw = input.toString().trim();
    if (!raw) return null;
    const normalized = raw.replace(' ', 'T');
    const dt = new Date(normalized);
    if (Number.isNaN(dt.getTime())) return null;
    const year = dt.getFullYear();
    const month = String(dt.getMonth() + 1).padStart(2, '0');
    const day = String(dt.getDate()).padStart(2, '0');
    const hour = String(dt.getHours()).padStart(2, '0');
    const minute = String(dt.getMinutes()).padStart(2, '0');
    const second = String(dt.getSeconds()).padStart(2, '0');
    return `${year}-${month}-${day}T${hour}:${minute}:${second}`;
  }

  function renderChannel(channel) {
    const icons = { SignalR: "broadcast", SSE: "wifi", Polling: "arrow-repeat" };
    const icon = icons[channel] || "question-circle";
    return `<span class="badge bg-light text-dark"><i class="bi bi-${icon}"></i> ${channel || "-"}</span>`;
  }

  function formatDate(value) {
    if (!value) return "";
    const dt = new Date(value);
    if (Number.isNaN(dt.getTime())) return value;
    return dt.toLocaleString();
  }

  function trimText(text, maxLength) {
    if (!text) return "";
    return text.length > maxLength ? `${text.slice(0, maxLength)}…` : text;
  }

  function escapeHtml(unsafe) {
    return unsafe
      ? unsafe
          .replace(/&/g, "&amp;")
          .replace(/</g, "&lt;")
          .replace(/>/g, "&gt;")
          .replace(/"/g, "&quot;")
          .replace(/'/g, "&#039;")
      : "";
  }

  elements.pager.addEventListener("click", async (event) => {
    const link = event.target.closest("a.page-link");
    if (!link) return;
    event.preventDefault();
    const page = Number(link.dataset.page);
    if (Number.isNaN(page) || page < 1 || page > state.totalPages || page === state.pageIndex) {
      return;
    }
    state.pageIndex = page;
    await loadData();
  });

  elements.form.addEventListener("submit", async (event) => {
    event.preventDefault();
    state.pageIndex = 1;
    await loadData();
  });

  elements.pageSizeSelect.addEventListener("change", async () => {
    state.pageSize = Number(elements.pageSizeSelect.value) || 20;
    state.pageIndex = 1;
    await loadData();
  });

  elements.btnSearch.addEventListener("click", async () => {
    state.pageIndex = 1;
    await loadData();
  });

  elements.btnReset.addEventListener("click", () => {
    elements.form.reset();
    if (window.AdminDatetimePicker) {
      window.AdminDatetimePicker.clear(elements.form);
    }
    state.pageIndex = 1;
    loadData();
  });

  elements.tbody.addEventListener("click", async (event) => {
    const button = event.target.closest("button[data-action]");
    if (!button) return;

    const action = button.dataset.action;
    const tr = button.closest("tr");
    const id = tr?.dataset.id;
    if (!id) return;

    if (action === "replay") {
      disableRowButtons(tr, true);
      await replayLog(id, tr);
    } else if (action === "ack") {
      disableRowButtons(tr, true);
      await acknowledge(id, tr);
    }
  });

  function disableRowButtons(row, disabled) {
    const buttons = row?.querySelectorAll("button[data-action]") || [];
    buttons.forEach(btn => {
      btn.disabled = disabled;
      btn.classList.toggle("disabled", disabled);
    });
  }

  async function replayLog(id, row) {
    const confirmed = await UI.confirm({
      title: "确认重放",
      message: "确认要重放该推送任务吗？",
      okText: "重放",
      cancelText: "取消"
    });
    if (!confirmed) {
      disableRowButtons(row, false);
      return;
    }

    const response = await fetch(`${API_BASE}/${id}/replay`, {
      method: "POST",
      headers: DEFAULT_HEADERS
    });
    if (response.status === 404) {
      UI.warn("记录不存在或无法重放");
      disableRowButtons(row, false);
      return;
    }
    if (!response.ok) {
      UI.error("重放失败");
      disableRowButtons(row, false);
      return;
    }
    UI.success("重放任务已触发");
    await loadData();
  }

  async function acknowledge(id, row) {
    try {
      const response = await fetch(`${API_BASE}/${id}/ack`, {
        method: "POST",
        headers: DEFAULT_HEADERS
      });
      if (!response.ok) {
        let message = "无法重置状态";
        try {
          const raw = await response.text();
          if (raw) {
            try {
              const parsed = JSON.parse(raw);
              if (parsed && typeof parsed === "object" && parsed.message) {
                message = parsed.message;
              } else if (typeof parsed === "string") {
                message = parsed;
              } else {
                message = raw;
              }
            } catch (err) {
              message = raw;
            }
          }
        } catch (err) {
          // ignore parsing failure
        }
        UI.error(message);
        disableRowButtons(row, false);
        return;
      }

      let payload = null;
      try {
        if (response.status !== 204) {
          payload = await response.json();
        }
      } catch (err) {
        payload = null;
      }

      disableRowButtons(row, false);
      applyAcknowledgedState(row, payload);
      UI.success("状态已更新");
      scheduleHeightAdjust();
    } catch (err) {
      console.error("Failed to acknowledge push log", err);
      UI.error("无法重置状态");
      disableRowButtons(row, false);
    }
  }

  function applyAcknowledgedState(row, payload) {
    if (!row) return;

    row.classList.remove("table-danger", "table-warning");
    row.dataset.status = "Success";

    const resolvedStatus = payload ? normalizeStatus(payload.status ?? payload.Status) || "Success" : "Success";
    const attemptsValue = payload?.attemptCount ?? payload?.AttemptCount;
    const maxAttemptsValue = payload?.maxAttempts ?? payload?.MaxAttempts ?? attemptsValue;
    const triggerTypeValue = payload ? normalizeTrigger(payload.triggerType ?? payload.TriggerType) : null;
    const triggeredByValue = payload?.triggeredBy ?? payload?.TriggeredBy ?? null;
    const completedValue = payload?.completedAt ?? payload?.CompletedAt ?? payload?.finishedUtc ?? new Date().toISOString();
    const errorMessage = payload?.errorReason ?? payload?.ErrorReason ?? "";

    if (attemptsValue !== undefined) {
      row.dataset.attempts = String(attemptsValue);
    }
    if (maxAttemptsValue !== undefined) {
      row.dataset.maxAttempts = String(maxAttemptsValue);
    }
    if (triggerTypeValue) {
      row.dataset.trigger = triggerTypeValue;
    }

    const statusCell = row.querySelector('[data-role="status"]');
    if (statusCell) {
      statusCell.innerHTML = renderStatusBadge(resolvedStatus);
    }

    const attemptsCell = row.querySelector('[data-role="attempts"]');
    if (attemptsCell) {
      const attemptsDisplay = `${row.dataset.attempts || attemptsCell.textContent?.split("/")[0] || 0}/${row.dataset.maxAttempts || attemptsCell.textContent?.split("/")[1] || row.dataset.attempts || 0}`;
      attemptsCell.textContent = attemptsDisplay;
    }

    const triggerCell = row.querySelector('[data-role="trigger"]');
    if (triggerCell) {
      const triggerToRender = triggerTypeValue || row.dataset.trigger || "";
      triggerCell.innerHTML = renderTriggerBadge(triggerToRender, triggeredByValue);
    }

    const completedCell = row.querySelector('[data-role="completed"]');
    if (completedCell) {
      completedCell.textContent = formatDate(completedValue);
    }

    const errorCell = row.querySelector('[data-role="error"]');
    if (errorCell) {
      errorCell.textContent = "";
    }

    const replayButton = row.querySelector('button[data-action="replay"]');
    if (replayButton) {
      replayButton.disabled = false;
      replayButton.classList.remove("disabled");
    }

    const ackButton = row.querySelector('button[data-action="ack"]');
    if (ackButton) {
      ackButton.disabled = true;
      ackButton.className = "btn btn-sm btn-success";
      ackButton.title = "已标记成功";
      ackButton.innerHTML = '<i class="bi bi-patch-check-fill"></i>';
    }
  }

  function normalizeStatus(value) {
    if (value === null || value === undefined) return "";
    const map = { 0: "Pending", 1: "Success", 2: "Failed" };
    if (typeof value === "number") return map[value] || String(value);
    const text = value.toString();
    if (map[text]) return map[text];
    if (/^-?\d+$/.test(text)) return map[Number(text)] || text;
    return text;
  }

  function normalizeTrigger(value) {
    if (value === null || value === undefined) return "";
    const map = {
      0: "Auto",
      1: "Manual",
      2: "Replay",
      3: "WorkOrder",
      4: "Document",
      5: "Schedule",
      6: "System",
      7: "Mark",
      8: "Ack"
    };
    if (typeof value === "number") return map[value] || String(value);
    const text = value.toString();
    if (map[text]) return map[text];
    if (/^-?\d+$/.test(text)) return map[Number(text)] || text;
    return text;
  }

  (async function init() {
    try {
      if (window.AdminDatetimePicker) {
        window.AdminDatetimePicker.refresh(elements.form);
      }
      await loadData();
      scheduleHeightAdjust();
    } catch (err) {
      console.error("Failed to initialize push log page", err);
      UI.error("无法加载推送日志");
    }
  })();
})();
