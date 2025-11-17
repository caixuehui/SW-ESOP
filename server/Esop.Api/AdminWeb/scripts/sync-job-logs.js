const API_BASE = "/api/admin/syncjobs/logs";
const DEFAULT_HEADERS = { "Content-Type": "application/json" };

(function() {
  const state = {
    pageIndex: 1,
    pageSize: 20,
    total: 0,
    totalPages: 0
  };

  const elements = {};

  document.addEventListener("DOMContentLoaded", function() {
    initializeElements();
    initializeEventListeners();
    loadData();
  });

  function initializeElements() {
    elements.filterForm = document.getElementById("filterForm");
    elements.filterBegin = document.getElementById("filterBegin");
    elements.filterEnd = document.getElementById("filterEnd");
    elements.filterJobId = document.getElementById("filterJobId");
    elements.filterLevel = document.getElementById("filterLevel");
    elements.filterMessage = document.getElementById("filterMessage");
    elements.btnSearch = document.getElementById("btnSearch");
    elements.btnReset = document.getElementById("btnReset");
    elements.tableWrapper = document.getElementById("tableWrapper");
    elements.loadingOverlay = document.getElementById("loadingOverlay");
    elements.tbody = document.querySelector("#logTable tbody");
    elements.tableFooter = document.getElementById("tableFooter");
    elements.pagerInfo = document.getElementById("pagerInfo");
    elements.pageSizeSelect = document.getElementById("pageSizeSelect");
    elements.pager = document.getElementById("pager");
  }

  function initializeEventListeners() {
    elements.btnSearch.addEventListener("click", loadData);
    elements.btnReset.addEventListener("click", resetFilters);
    elements.pageSizeSelect.addEventListener("change", function() {
      state.pageSize = Number(this.value);
      state.pageIndex = 1;
      loadData();
    });
    elements.pager.addEventListener("click", function(e) {
      const target = e.target.closest("a.page-link");
      if (!target) return;
      e.preventDefault();
      const page = Number(target.dataset.page);
      if (!isNaN(page) && page >= 1 && page <= state.totalPages && page !== state.pageIndex) {
        state.pageIndex = page;
        loadData();
      }
    });
  }

  function resetFilters() {
    elements.filterForm.reset();
    state.pageIndex = 1;
    loadData();
  }

  function buildQuery() {
    const params = new URLSearchParams();
    params.append("page", state.pageIndex);
    params.append("pageSize", state.pageSize);

    const begin = elements.filterBegin.value;
    const end = elements.filterEnd.value;
    const jobId = elements.filterJobId.value.trim();
    const level = elements.filterLevel.value;
    const message = elements.filterMessage.value.trim();

    if (begin) params.append("begin", begin);
    if (end) params.append("end", end);
    if (jobId) params.append("jobId", jobId);
    if (level) params.append("level", level);
    if (message) params.append("message", message);

    return params.toString();
  }

  function setLoading(isLoading) {
    elements.tableWrapper.classList.toggle("loading", isLoading);
    if (elements.tableFooter) {
      elements.tableFooter.classList.toggle("disabled", isLoading);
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
        UI.error("加载同步作业日志失败");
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
      console.error("Failed to load sync job logs", err);
      UI.error("无法连接同步作业日志接口");
    } finally {
      setLoading(false);
    }
  }

  function renderTable(items) {
    if (!items.length) {
      elements.tbody.innerHTML = '<tr><td colspan="6" class="text-center text-muted py-4">暂无数据</td></tr>';
      scheduleHeightAdjust();
      return;
    }

    elements.tbody.innerHTML = items
      .map(item => {
        const time = item.time || item.Time || "";
        const level = item.level || item.Level || "Information";
        const jobId = item.jobId || item.JobId || "";
        const message = item.message || item.Message || "";
        const data = item.data || item.Data || "";
        
        const levelBadge = renderLevelBadge(level);
        const formattedTime = formatDate(time);
        const formattedData = data ? `<code class="text-wrap">${escapeHtml(JSON.stringify(data))}</code>` : "-";
        
        return `<tr>
          <td class="text-nowrap" data-role="time">${formattedTime}</td>
          <td data-role="level">${levelBadge}</td>
          <td data-role="jobId">${escapeHtml(jobId)}</td>
          <td data-role="message"><div class="text-wrap">${escapeHtml(message)}</div></td>
          <td data-role="data">${formattedData}</td>
          <td class="text-nowrap" data-role="actions">
            <button class="btn btn-sm btn-outline-primary" data-action="view" title="查看详情"><i class="bi bi-eye"></i></button>
          </td>
        </tr>`;
      })
      .join("");

    scheduleHeightAdjust();
  }

  function renderLevelBadge(level) {
    const levelMap = {
      "Information": { class: "bg-info text-white", icon: "info-circle", text: "信息" },
      "Warning": { class: "bg-warning text-dark", icon: "exclamation-triangle", text: "警告" },
      "Error": { class: "bg-danger text-white", icon: "exclamation-octagon", text: "错误" },
      "Debug": { class: "bg-secondary text-white", icon: "bug", text: "调试" }
    };
    
    const config = levelMap[level] || levelMap["Information"];
    return `<span class="level-badge ${config.class}"><i class="bi bi-${config.icon}"></i> ${config.text}</span>`;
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
      return li;
    };

    ul.appendChild(createItem(1, "首页", state.pageIndex === 1));
    ul.appendChild(createItem(state.pageIndex - 1, "上一页", state.pageIndex === 1));

    const startPage = Math.max(1, state.pageIndex - 2);
    const endPage = Math.min(state.totalPages, startPage + 4);

    for (let i = startPage; i <= endPage; i++) {
      ul.appendChild(createItem(i, i, false, i === state.pageIndex));
    }

    ul.appendChild(createItem(state.pageIndex + 1, "下一页", state.pageIndex === state.totalPages));
    ul.appendChild(createItem(state.totalPages, "尾页", state.pageIndex === state.totalPages));
  }

  function formatDate(dateString) {
    if (!dateString) return "-";
    try {
      const date = new Date(dateString);
      return date.toLocaleString("zh-CN", {
        year: "numeric",
        month: "2-digit",
        day: "2-digit",
        hour: "2-digit",
        minute: "2-digit",
        second: "2-digit"
      });
    } catch {
      return dateString;
    }
  }

  function escapeHtml(text) {
    const div = document.createElement("div");
    div.textContent = text;
    return div.innerHTML;
  }

  function scheduleHeightAdjust() {
    setTimeout(() => {
      const table = document.getElementById("logTable");
      if (table) {
        const tbody = table.querySelector("tbody");
        const thead = table.querySelector("thead");
        if (tbody && thead) {
          const headerHeight = thead.offsetHeight;
          const bodyHeight = tbody.offsetHeight;
          const wrapper = elements.tableWrapper.querySelector(".table-scroll");
          if (wrapper) {
            wrapper.style.height = Math.max(220, headerHeight + bodyHeight + 2) + "px";
          }
        }
      }
    }, 100);
  }
})();