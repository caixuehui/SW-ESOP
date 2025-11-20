const { createApp } = Vue;
const { VXETable, VxeUI } = window;

const ADMIN_HEADER = 'X-Admin-User';
const DEFAULT_ADMIN = window.EsopAdminUser || localStorage.getItem('esop-admin-user') || 'admin';

const apiClient = axios.create({
  baseURL: '/api/admin',
  timeout: 20000
});

apiClient.interceptors.request.use((config) => {
  config.headers = config.headers || {};
  config.headers[ADMIN_HEADER] = window.EsopAdminUser || localStorage.getItem('esop-admin-user') || DEFAULT_ADMIN;
  return config;
});

const unwrapPayload = (raw) => {
  if (raw && Object.prototype.hasOwnProperty.call(raw, 'data')) {
    return raw.data;
  }
  return raw;
};

const defaultCategoryModel = () => ({
  id: null,
  categoryCode: '',
  categoryName: '',
  parentId: null,
  description: '',
  sortOrder: 0,
  isEnabled: true,
  remark: ''
});

const defaultDictionaryModel = () => ({
  id: null,
  categoryId: null,
  dictCode: '',
  dictName: '',
  dictValue: '',
  description: '',
  sortOrder: 0,
  isEnabled: true,
  remark: ''
});

const normalizeDictionaryResponse = (payload) => {
  if (Array.isArray(payload)) {
    return { mode: 'client', items: payload, total: payload.length };
  }
  if (Array.isArray(payload?.items)) {
    const total = payload.total ?? payload.totalCount ?? payload.items.length;
    return { mode: 'server', items: payload.items, total };
  }
  if (Array.isArray(payload?.data)) {
    const total = payload.total ?? payload.totalCount ?? payload.data.length;
    return { mode: 'server', items: payload.data, total };
  }
  return { mode: 'client', items: [], total: 0 };
};

const flattenCategories = (nodes, bucket = []) => {
  (nodes || []).forEach((node) => {
    bucket.push(node);
    if (Array.isArray(node.children) && node.children.length) {
      flattenCategories(node.children, bucket);
    }
  });
  return bucket;
};

const filterCategoryTree = (nodes, keyword) => {
  if (!keyword) return nodes || [];
  const lower = keyword.trim().toLowerCase();
  const pick = (items = []) => items
    .map((node) => {
      const label = `${node.categoryName ?? ''}${node.categoryCode ?? ''}`.toLowerCase();
      const filteredChildren = pick(node.children);
      if (label.includes(lower) || filteredChildren.length) {
        return { ...node, children: filteredChildren };
      }
      return null;
    })
    .filter(Boolean);
  return pick(nodes);
};

const ensureTreeExpanded = (nodes) => {
  (nodes || []).forEach((node) => {
    node.expand = true;
    if (Array.isArray(node.children) && node.children.length) {
      ensureTreeExpanded(node.children);
    }
  });
};

const normalizeId = (value) => {
  if (value === null || value === undefined) {
    return null;
  }
  return String(value);
};

const extractTreeNodeData = (payload) => {
  if (!payload) return null;
  if (payload.data) return payload.data;
  if (payload.node) {
    if (payload.node.data) return payload.node.data;
    if (payload.node.item) return payload.node.item;
    return payload.node;
  }
  if (payload.item) return payload.item;
  if (payload.row) return payload.row;
  return payload;
};

const showMessage = (status, content) => {
  if (VXETable?.modal) {
    VXETable.modal.message({ status, content });
  } else {
    window.alert?.(content);
  }
};

const normalizeConfirmResult = (result) => {
  if (!result) return { status: 'cancel' };
  if (result.status) return { status: result.status };
  if (result.type) return { status: result.type };
  if (typeof result === 'string') return { status: result };
  return { status: result.value ? 'confirm' : 'cancel' };
};

const confirmDialog = (content) => {
  if (VXETable?.modal) {
    return VXETable.modal
      .confirm(content)
      .then((res) => normalizeConfirmResult(res))
      .catch(() => ({ status: 'cancel' }));
  }
  const result = window.confirm?.(content);
  return Promise.resolve({ status: result ? 'confirm' : 'cancel' });
};

const app = createApp({
  data() {
    return {
      loading: false,
      categoryTree: [],
      categoryFilter: { keyword: '' },
      selectedCategoryId: null,
      dictionaries: [],
      dictionaryFilter: {
        keyword: '',
        isEnabled: null
      },
      pagination: {
        currentPage: 1,
        pageSize: 10,
        total: 0
      },
      useClientPager: true,
      treeExpandConfig: {
        expandAll: true
      },
      treeSelectFilters: {
        parent: '',
        dictionary: ''
      },
      categoryForm: {
        visible: false,
        title: '新增分类',
        model: defaultCategoryModel()
      },
      dictForm: {
        visible: false,
        title: '新增字典项',
        model: defaultDictionaryModel()
      },
      categoryRules: {
        categoryCode: [{ required: true, message: '请输入分类编码' }],
        categoryName: [{ required: true, message: '请输入分类名称' }]
      },
      dictRules: {
        categoryId: [{ required: true, message: '请选择所属分类' }],
        dictCode: [{ required: true, message: '请输入字典编码' }],
        dictName: [{ required: true, message: '请输入字典名称' }],
        dictValue: [{ required: true, message: '请输入字典值' }]
      }
    };
  },
  computed: {
    filteredTree() {
      return filterCategoryTree(this.categoryTree, this.categoryFilter.keyword);
    },
    clientFilteredDictionaries() {
      if (!this.useClientPager) {
        return this.dictionaries;
      }
      const keyword = (this.dictionaryFilter.keyword || '').trim().toLowerCase();
      const selectedId = this.selectedCategoryId;
      return this.dictionaries.filter((item) => {
        const matchCategory = selectedId ? String(item.categoryId) === selectedId : true;
        const matchKeyword = !keyword
          || [item.dictCode, item.dictName, item.dictValue, item.description]
            .some((field) => (field || '').toLowerCase().includes(keyword));
        const enabledFilter = this.dictionaryFilter.isEnabled;
        const matchEnabled = enabledFilter === null || enabledFilter === undefined
          ? true
          : item.isEnabled === enabledFilter;
        return matchCategory && matchKeyword && matchEnabled;
      });
    },
    flatCategories() {
      const clone = JSON.parse(JSON.stringify(this.categoryTree || []));
      return flattenCategories(clone, []);
    },
    visibleDictionaries() {
      if (!this.useClientPager) {
        return this.dictionaries;
      }
      const start = (this.pagination.currentPage - 1) * this.pagination.pageSize;
      return this.clientFilteredDictionaries.slice(start, start + this.pagination.pageSize);
    },
    pagerTotal() {
      return this.useClientPager ? this.clientFilteredDictionaries.length : this.pagination.total;
    }
  },
  mounted() {
    this.refreshAll();
  },
  methods: {
    async refreshAll(resetSelection = false) {
      if (resetSelection) {
        this.selectedCategoryId = null;
        this.$nextTick(() => this.syncTreeCurrentSelection());
      }
      await Promise.all([this.loadCategoryTree(), this.loadDictionaries()]);
    },
    async loadCategoryTree() {
      try {
        const response = await apiClient.get('/dictionary-categories/tree');
        const payload = unwrapPayload(response.data);
        const tree = Array.isArray(payload) ? payload : [];
        ensureTreeExpanded(tree);
        this.categoryTree = tree;
        this.resetTreeExpandState();
        const flatten = flattenCategories(tree, []);
        if (
          this.selectedCategoryId
          && !flatten.some((item) => normalizeId(item?.id ?? item?.Id) === this.selectedCategoryId)
        ) {
          this.selectedCategoryId = null;
        }
        this.$nextTick(() => this.syncTreeCurrentSelection());
      } catch (error) {
        console.error('加载分类树失败', error);
        showMessage('error', error?.response?.data?.message || '加载分类树失败');
      }
    },
    async loadDictionaries() {
      this.loading = true;
      try {
        const targetPage = this.useClientPager ? 1 : this.pagination.currentPage;
        if (this.useClientPager) {
          this.pagination.currentPage = 1;
        }
        const params = {
          categoryId: this.selectedCategoryId || undefined,
          keyword: this.dictionaryFilter.keyword || undefined,
          isEnabled: this.dictionaryFilter.isEnabled ?? undefined,
          pageIndex: targetPage,
          pageNumber: targetPage,
          page: targetPage,
          pageSize: this.pagination.pageSize
        };
        if (!params.categoryId) {
          delete params.categoryId;
        }
        const response = await apiClient.get('/dictionaries', { params });
        const payload = unwrapPayload(response.data);
        const normalized = normalizeDictionaryResponse(payload);
        this.useClientPager = normalized.mode === 'client';
        this.dictionaries = normalized.items;
        this.pagination.total = normalized.total ?? normalized.items.length;
        if (!this.useClientPager) {
          this.pagination.currentPage = targetPage;
        } else {
          this.pagination.currentPage = 1;
        }
      } catch (error) {
        console.error('加载字典项失败', error);
        showMessage('error', error?.response?.data?.message || '加载字典项失败');
      } finally {
        this.loading = false;
      }
    },
    handleCategorySelect(payload) {
      const data = extractTreeNodeData(payload);
      const rawId = data?.id ?? data?.Id ?? data?.ID ?? null;
      if (!rawId) {
        return;
      }
      this.selectedCategoryId = normalizeId(rawId);
      this.pagination.currentPage = 1;
      this.syncTreeCurrentSelection();
      this.loadDictionaries();
    },
    clearDictFilter() {
      this.dictionaryFilter.keyword = '';
      this.dictionaryFilter.isEnabled = null;
      this.pagination.currentPage = 1;
      this.loadDictionaries();
    },
    getCategoryLabel(id) {
      const targetId = normalizeId(id);
      if (!targetId) return '';
      const match = this.flatCategories.find((item) => normalizeId(item?.id ?? item?.Id) === targetId);
      return match ? (match.categoryName || match.categoryCode) : '';
    },
    getTreeSelectData(type) {
      const keyword = this.treeSelectFilters[type] || '';
      return filterCategoryTree(this.categoryTree, keyword);
    },
    toggleTreeSelect(refName) {
      const ref = this.$refs[refName];
      if (ref?.togglePanel) {
        ref.togglePanel();
      } else if (ref?.showPanel) {
        ref.showPanel();
      }
    },
    hideTreeSelect(refName) {
      const ref = this.$refs[refName];
      if (ref?.hidePanel) {
        ref.hidePanel();
      } else if (ref?.togglePanel) {
        ref.togglePanel(false);
      }
    },
    resetTreeExpandState() {
      this.treeExpandConfig.expandAll = false;
      this.$nextTick(() => {
        this.treeExpandConfig.expandAll = true;
        this.expandAllCategories();
      });
    },
    expandAllCategories() {
      const tree = this.$refs.categoryTreeRef;
      if (!tree) return;
      if (tree.setAllExpandNode) {
        tree.setAllExpandNode(true);
      } else if (tree.setAllTreeExpand) {
        tree.setAllTreeExpand(true);
      } else if (tree.setAllExpand) {
        tree.setAllExpand(true);
      }
    },
    handleTreeSelect(type, payload) {
      const data = extractTreeNodeData(payload);
      const selectedId = normalizeId(data?.id ?? data?.Id ?? data?.ID);
      if (!selectedId) return;
      if (type === 'parent') {
        if (selectedId === normalizeId(this.categoryForm.model.id)) {
          showMessage('warning', '不能选择当前分类作为上级');
          return;
        }
        this.categoryForm.model.parentId = selectedId;
        this.hideTreeSelect('categoryParentSelect');
      } else if (type === 'dictionary') {
        this.dictForm.model.categoryId = selectedId;
        this.hideTreeSelect('dictionaryCategorySelect');
      }
    },
    async saveCategory() {
      const valid = await this.validateForm('categoryFormRef');
      if (!valid) return;
      const payload = { ...defaultCategoryModel(), ...this.categoryForm.model };
      try {
        if (payload.id) {
          await apiClient.put(`/dictionary-categories/${payload.id}`, payload);
        } else {
          await apiClient.post('/dictionary-categories', payload);
        }
        showMessage('success', '分类保存成功');
        this.categoryForm.visible = false;
        this.categoryForm.model = defaultCategoryModel();
        await this.loadCategoryTree();
      } catch (error) {
        console.error('保存分类失败', error);
        showMessage('error', error?.response?.data?.message || '保存分类失败');
      }
    },
    async deleteCategory(category) {
      if (!category?.id) return;
      const { status } = await confirmDialog(`确定删除分类“${category.categoryName}”吗？`);
      if (status !== 'confirm') return;
      try {
        await apiClient.delete(`/dictionary-categories/${category.id}`);
        showMessage('success', '分类删除成功');
        if (this.selectedCategoryId === category.id) {
          this.selectedCategoryId = null;
          this.syncTreeCurrentSelection();
        }
        await this.loadCategoryTree();
        await this.loadDictionaries();
      } catch (error) {
        console.error('删除分类失败', error);
        showMessage('error', error?.response?.data?.message || '删除分类失败');
      }
    },
    openCategoryForm(category) {
      if (category) {
        this.categoryForm.title = '编辑分类';
        this.categoryForm.model = { ...category };
      } else {
        this.categoryForm.title = '新增分类';
        const model = defaultCategoryModel();
        model.parentId = this.selectedCategoryId;
        this.categoryForm.model = model;
      }
      this.treeSelectFilters.parent = '';
      this.categoryForm.visible = true;
    },
    async saveDictionary() {
      const valid = await this.validateForm('dictFormRef');
      if (!valid) return;
      const payload = { ...defaultDictionaryModel(), ...this.dictForm.model };
      try {
        if (payload.id) {
          await apiClient.put(`/dictionaries/${payload.id}`, payload);
        } else {
          await apiClient.post('/dictionaries', payload);
        }
        showMessage('success', '字典项保存成功');
        this.dictForm.visible = false;
        this.dictForm.model = defaultDictionaryModel();
        await this.loadDictionaries();
      } catch (error) {
        console.error('保存字典项失败', error);
        showMessage('error', error?.response?.data?.message || '保存字典项失败');
      }
    },
    async deleteDictionary(row) {
      const id = row?.id;
      if (!id) return;
      const { status } = await confirmDialog('确定删除该字典项吗？');
      if (status !== 'confirm') return;
      try {
        await apiClient.delete(`/dictionaries/${id}`);
        showMessage('success', '字典项删除成功');
        await this.loadDictionaries();
      } catch (error) {
        console.error('删除字典项失败', error);
        showMessage('error', error?.response?.data?.message || '删除字典项失败');
      }
    },
    openDictForm(dict) {
      if (dict) {
        this.dictForm.title = '编辑字典项';
        this.dictForm.model = { ...dict };
      } else {
        this.dictForm.title = '新增字典项';
        const model = defaultDictionaryModel();
        model.categoryId = this.selectedCategoryId;
        this.dictForm.model = model;
      }
      this.treeSelectFilters.dictionary = '';
      this.dictForm.visible = true;
    },
    formatDate({ cellValue }) {
      if (!cellValue) return '';
      const date = new Date(cellValue);
      if (Number.isNaN(date.getTime())) return cellValue;
      const pad = (val) => val.toString().padStart(2, '0');
      return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())} ${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}`;
    },
    handlePageChange({ currentPage, pageSize }) {
      this.pagination.currentPage = currentPage;
      this.pagination.pageSize = pageSize;
      if (!this.useClientPager) {
        this.loadDictionaries();
      }
    },
    filterCategories() {
      this.$nextTick(() => this.syncTreeCurrentSelection());
    },
    async validateForm(refName) {
      const form = this.$refs[refName];
      if (!form) return false;
      return new Promise((resolve) => {
        form.validate((errMap) => {
          resolve(!errMap);
        });
      });
    },
    syncTreeCurrentSelection() {
      const tree = this.$refs.categoryTreeRef;
      if (!tree) return;
      if (!this.selectedCategoryId) {
        if (typeof tree.clearCurrentNode === 'function') {
          tree.clearCurrentNode();
        }
        return;
      }
      if (typeof tree.setCurrentKey === 'function') {
        tree.setCurrentKey(this.selectedCategoryId);
      } else if (typeof tree.setCurrentNode === 'function') {
        const target = this.findCategoryNodeById(this.selectedCategoryId, this.categoryTree);
        if (target) {
          tree.setCurrentNode(target);
        }
      }
    },
    findCategoryNodeById(id, nodes = []) {
      const targetId = normalizeId(id);
      if (!targetId || !Array.isArray(nodes)) return null;
      for (const node of nodes) {
        if (normalizeId(node?.id ?? node?.Id) === targetId) {
          return node;
        }
        if (Array.isArray(node.children) && node.children.length) {
          const child = this.findCategoryNodeById(targetId, node.children);
          if (child) {
            return child;
          }
        }
      }
      return null;
    }
  }
});

if (VxeUI) {
  app.use(VxeUI);
}
if (VXETable) {
  app.use(VXETable);
}

app.mount('#app');