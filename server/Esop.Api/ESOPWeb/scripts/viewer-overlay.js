// ESOP 通用全屏文档预览模块
// 用法：EsopViewer.open({ documents, defaultType, workOrderMeta, source })
// 依赖：viewer.css, doc-viewer-core.css, pdfjs (自动延迟加载)

const EsopViewer = (() => {
    let overlay = null;
    let refs = resetRefs();
    let isOpen = false;
    let pdfjsReady = false;
    let pdfDoc = null;
    let zoomLevel = 1;
    let currentDocType = null;
    let currentDocs = [];
    let currentMeta = null;
    let currentSource = null;
    let currentPdfUrl = null;
    let currentViewingPage = 1;
    let pdfRendering = false;
    let multiPage = false;
    let onClose = null;
    let keydownHandler = null;
    let fullscreenHandler = null;
    let scrollHandler = null;
    let wheelZoomAttached = false;
    let gestureAttached = false;
    let bodyOverflowBackup = null;

    function resetRefs() {
        return {
            docType: null,
            docTitle: null,
            docMeta: null,
            tabs: null,
            pagesHost: null,
            pageIndicator: null,
            hint: null,
            closeBtn: null
        };
    }

    function ensurePdfJsLoaded() {
        return new Promise((resolve, reject) => {
            if (window.pdfjsLib) {
                pdfjsReady = true;
                return resolve();
            }
            const sources = [
                './scripts/lib/pdfjs/pdf.min.js',
                './scripts/lib/pdfjs/pdf.js'
            ];
            const head = document.head || document.getElementsByTagName('head')[0];
            let index = 0;
            const tryNext = () => {
                if (index >= sources.length) {
                    reject(new Error('无法加载 PDF.js'));
                    return;
                }
                const script = document.createElement('script');
                script.src = sources[index++];
                script.defer = true;
                script.onload = () => {
                    if (!window.pdfjsLib) {
                        tryNext();
                        return;
                    }
                    window.pdfjsLib.GlobalWorkerOptions.workerSrc = './scripts/lib/pdfjs/pdf.worker.min.js';
                    pdfjsReady = true;
                    resolve();
                };
                script.onerror = tryNext;
                head.appendChild(script);
            };
            tryNext();
        });
    }

    function normalizeDocuments(list) {
        if (!Array.isArray(list)) return [];
        return list
            .map((doc, idx) => {
                const rawType = (doc?.type || doc?.docType || `DOC-${idx}`);
                const url = doc?.url || doc?.href || doc?.downloadUrl || '';
                return {
                    type: String(rawType).toUpperCase(),
                    typeName: doc?.typeName || doc?.displayName || doc?.label || doc?.name || rawType || '文档',
                    name: doc?.name || doc?.title || doc?.displayName || doc?.typeName || rawType || '文档',
                    url: url,
                    code: doc?.code || doc?.documentCode || '',
                    version: doc?.version || doc?.revision || '',
                    sizeKb: typeof doc?.sizeKb === 'number' ? doc.sizeKb : (typeof doc?.size === 'number' ? doc.size : null),
                    cached: doc?.cached ?? false,
                    status: doc?.status || '',
                    raw: doc
                };
            })
            .filter(doc => !!doc.url);
    }

    function createOverlay() {
        if (overlay) return overlay;
        overlay = document.createElement('div');
        overlay.className = 'viewer-overlay';
        overlay.setAttribute('role', 'dialog');
        overlay.setAttribute('aria-modal', 'true');
        overlay.innerHTML = `
            <div class="viewer-header">
                <div class="viewer-title">
                    <div class="viewer-doc-type" id="viewerDocType"></div>
                    <div class="viewer-doc-name" id="viewerDocTitle"></div>
                    <div class="viewer-meta" id="viewerDocMeta"></div>
                </div>
                <div class="viewer-header-right">
                    <div class="viewer-tabs" id="docTabs"></div>
                    <div class="viewer-controls">
                        <span class="viewer-indicator hidden" id="pdfPageIndicator">第 1 / 1 页</span>
                        <button class="viewer-close-btn" id="btnViewerClose" type="button" aria-label="关闭文档">
                            <i class="bi bi-x-lg"></i>
                        </button>
                    </div>
                </div>
            </div>
            <div class="viewer-stage">
                <div class="viewer-pages" id="viewerPages" aria-live="polite"></div>
                <div class="viewer-hint hidden" id="viewerHint">
                    <i class="bi bi-arrows-fullscreen"></i>
                    双指缩放 · 上下滑动翻页
                </div>
            </div>
        `;
        document.body.appendChild(overlay);

        refs.docType = overlay.querySelector('#viewerDocType');
        refs.docTitle = overlay.querySelector('#viewerDocTitle');
        refs.docMeta = overlay.querySelector('#viewerDocMeta');
        refs.tabs = overlay.querySelector('#docTabs');
        refs.pagesHost = overlay.querySelector('#viewerPages');
        refs.pageIndicator = overlay.querySelector('#pdfPageIndicator');
        refs.hint = overlay.querySelector('#viewerHint');
        refs.closeBtn = overlay.querySelector('#btnViewerClose');

        bindOverlayEvents();
        return overlay;
    }

    function bindOverlayEvents() {
        if (!overlay) return;
        overlay.addEventListener('click', (event) => {
            if (event.target === overlay) close();
        });
        if (refs.closeBtn) {
            refs.closeBtn.addEventListener('click', close);
        }
    }

    function open({ documents, defaultType, workOrderMeta, source, onclose } = {}) {
        const normalizedDocs = normalizeDocuments(documents);
        if (!normalizedDocs.length) {
            console.warn('EsopViewer.open: 未提供可预览的文档');
            return;
        }

        if (isOpen) {
            close({ skipCallback: true });
        }

        currentDocs = normalizedDocs;
        currentDocType = resolveDocType(defaultType, normalizedDocs);
        currentMeta = workOrderMeta || null;
        currentSource = source || null;
        onClose = typeof onclose === 'function' ? onclose : null;
        zoomLevel = 1;
        currentViewingPage = 1;
        currentPdfUrl = null;
        pdfDoc = null;
        multiPage = false;

        createOverlay();
        bodyOverflowBackup = document.body.style.overflow;
        document.body.style.overflow = 'hidden';
        overlay.classList.add('active');
        isOpen = true;

        updateDocTabs();
        updateDocDisplay();
        attachGlobalListeners();
        requestAnimationFrame(() => attemptFullscreen());
    }

    function close({ triggeredByFullscreen = false, skipCallback = false } = {}) {
        if (!isOpen && !overlay) return;
        isOpen = false;

        detachGlobalListeners();

        if (!triggeredByFullscreen && document.fullscreenElement) {
            try {
                document.exitFullscreen();
            } catch (err) {
                console.warn('退出全屏失败', err);
            }
        }

        if (refs.pagesHost && scrollHandler) {
            refs.pagesHost.removeEventListener('scroll', scrollHandler);
            scrollHandler = null;
        }

        if (overlay) {
            overlay.classList.remove('active');
            overlay.remove();
        }
        overlay = null;
        refs = resetRefs();
        wheelZoomAttached = false;
        gestureAttached = false;

        if (bodyOverflowBackup !== null) {
            document.body.style.overflow = bodyOverflowBackup;
            bodyOverflowBackup = null;
        } else {
            document.body.style.removeProperty('overflow');
        }

        pdfDoc = null;
        currentDocs = [];
        currentDocType = null;
        currentMeta = null;
        currentSource = null;
        currentPdfUrl = null;
        currentViewingPage = 1;
        multiPage = false;

        const callback = onClose;
        onClose = null;
        if (!skipCallback && typeof callback === 'function') {
            try {
                callback();
            } catch (err) {
                console.warn('EsopViewer onClose 回调异常', err);
            }
        }
    }

    function attemptFullscreen() {
        if (!overlay || typeof overlay.requestFullscreen !== 'function') return;
        overlay.requestFullscreen().catch(() => {});
    }

    function attachGlobalListeners() {
        if (!keydownHandler) {
            keydownHandler = (event) => {
                if (event.key === 'Escape') {
                    event.preventDefault();
                    close();
                }
            };
            document.addEventListener('keydown', keydownHandler);
        }
        if (!fullscreenHandler) {
            fullscreenHandler = () => {
                if (!document.fullscreenElement && overlay) {
                    close({ triggeredByFullscreen: true });
                }
            };
            document.addEventListener('fullscreenchange', fullscreenHandler);
        }
    }

    function detachGlobalListeners() {
        if (keydownHandler) {
            document.removeEventListener('keydown', keydownHandler);
            keydownHandler = null;
        }
        if (fullscreenHandler) {
            document.removeEventListener('fullscreenchange', fullscreenHandler);
            fullscreenHandler = null;
        }
    }

    function resolveDocType(preferredType, docs) {
        if (!Array.isArray(docs) || !docs.length) return null;
        if (preferredType) {
            const normalized = String(preferredType).toUpperCase();
            const found = docs.find(doc => doc.type === normalized);
            if (found) return found.type;
        }
        return docs[0].type;
    }

    function getActiveDocument() {
        if (!currentDocs.length) return null;
        return currentDocs.find(doc => doc.type === currentDocType) || currentDocs[0];
    }

    function updateDocDisplay() {
        const doc = getActiveDocument();
        if (!doc) {
            showMessage('bi bi-file-earmark-x', '未找到可预览的文档', '请稍后重试。');
            togglePageIndicator(false);
            return;
        }

        setHeaderForDoc(doc);
        refs.pagesHost?.scrollTo?.({ top: 0 });

        if (isPdf(doc.url)) {
            renderPdf(doc.url);
        } else if (isImage(doc.url)) {
            renderImage(doc.url);
        } else {
            renderFallback(doc);
        }
    }

    function setHeaderForDoc(doc) {
        if (refs.docType) {
            refs.docType.textContent = doc.typeName || doc.type || '文档';
        }
        if (refs.docTitle) {
            const segments = [];
            if (currentMeta?.workOrderNo) segments.push(currentMeta.workOrderNo);
            if (doc.name) segments.push(doc.name);
            refs.docTitle.textContent = segments.join(' · ') || doc.name || doc.typeName;
        }
        if (refs.docMeta) {
            const metaParts = [];
            if (doc.code) metaParts.push(doc.code);
            if (doc.version) metaParts.push(`V${doc.version}`);
            if (currentMeta?.productCode) metaParts.push(currentMeta.productCode);
            if (currentMeta?.productName) metaParts.push(currentMeta.productName);
            refs.docMeta.textContent = metaParts.join(' · ');
        }
    }

    function updateDocTabs() {
        if (!refs.tabs) return;
        refs.tabs.innerHTML = '';
        if (currentDocs.length <= 1) {
            refs.tabs.classList.add('hidden');
            return;
        }
        refs.tabs.classList.remove('hidden');
        currentDocs.forEach(doc => {
            const tab = document.createElement('button');
            tab.type = 'button';
            tab.className = `viewer-tab${doc.type === currentDocType ? ' active' : ''}`;
            tab.textContent = doc.typeName || doc.type;
            tab.addEventListener('click', () => {
                if (doc.type === currentDocType) return;
                currentDocType = doc.type;
                updateDocTabs();
                updateDocDisplay();
            });
            refs.tabs.appendChild(tab);
        });
    }

    function renderDocument(doc) {
        if (isPdf(doc.url)) {
            renderPdf(doc.url);
        } else if (isImage(doc.url)) {
            renderImage(doc.url);
        } else {
            renderFallback(doc);
        }
    }

    function showMessage(icon, title, desc, variant = 'viewer-placeholder') {
        if (!refs.pagesHost) return;
        refs.pagesHost.innerHTML = `
            <div class="${variant}">
                <i class="bi ${icon}"></i>
                <h3>${title}</h3>
                ${desc ? `<p>${desc}</p>` : ''}
            </div>
        `;
        refs.hint?.classList.add('hidden');
    }

    async function renderPdf(url) {
        if (!refs.pagesHost) return;
        currentPdfUrl = url;
        showMessage('bi bi-arrow-repeat spin', '正在打开文档', '请稍候...');
        togglePageIndicator(false);
        refs.hint?.classList.remove('hidden');

        try {
            if (!pdfjsReady) {
                await ensurePdfJsLoaded();
            }
            const doc = await window.pdfjsLib.getDocument(url).promise;
            if (url !== currentPdfUrl) return;
            pdfDoc = doc;
            const firstPage = await pdfDoc.getPage(1);
            const baseViewport = firstPage.getViewport({ scale: 1 });
            const hostWidth = refs.pagesHost.clientWidth || refs.pagesHost.getBoundingClientRect().width || baseViewport.width;
            zoomLevel = Math.max(0.3, Math.min(3, hostWidth / baseViewport.width));
            multiPage = pdfDoc.numPages > 1;
            refs.pagesHost.innerHTML = '';
            await renderAllPages(refs.pagesHost, url);
            currentViewingPage = 1;
            updatePageIndicator(1);
            togglePageIndicator(true);
            attachWheelZoom(refs.pagesHost);
            attachGestureZoom(refs.pagesHost);
            attachScrollWatcher(refs.pagesHost);
        } catch (error) {
            if (url !== currentPdfUrl) return;
            console.error('PDF 渲染失败', error);
            showMessage('bi bi-exclamation-triangle', '文档加载失败', '请检查文件是否有效或稍后重试。', 'viewer-error');
            togglePageIndicator(false);
        } finally {
            pdfRendering = false;
        }
    }

    async function renderAllPages(host, expectedUrl) {
        if (!pdfDoc || expectedUrl !== currentPdfUrl) return;
        pdfRendering = true;
        host.innerHTML = '';
        for (let pageNumber = 1; pageNumber <= pdfDoc.numPages; pageNumber++) {
            if (expectedUrl !== currentPdfUrl) {
                pdfRendering = false;
                return;
            }
            const page = await pdfDoc.getPage(pageNumber);
            const viewport = page.getViewport({ scale: zoomLevel });
            const canvas = document.createElement('canvas');
            canvas.width = viewport.width;
            canvas.height = viewport.height;
            canvas.id = `page-${pageNumber}`;
            canvas.style.display = 'block';
            canvas.style.margin = '0 auto 1rem';
            const context = canvas.getContext('2d');
            host.appendChild(canvas);
            await page.render({ canvasContext: context, viewport }).promise;
            if (expectedUrl !== currentPdfUrl) {
                pdfRendering = false;
                return;
            }
        }
        pdfRendering = false;
    }

    function rerenderPdfIfAny() {
        if (!pdfDoc || pdfRendering) return;
        if (refs.pagesHost) {
            renderAllPages(refs.pagesHost, currentPdfUrl);
        }
    }

    function attachWheelZoom(host) {
        if (!host || wheelZoomAttached) return;
        host.addEventListener('wheel', (event) => {
            if (!pdfDoc || !event.ctrlKey) return;
            event.preventDefault();
            const factor = event.deltaY < 0 ? 1.1 : 0.9;
            zoomLevel = Math.max(0.3, Math.min(3, zoomLevel * factor));
            debouncedRerender();
        }, { passive: false });
        wheelZoomAttached = true;
    }

    function attachGestureZoom(host) {
        if (!host || gestureAttached) return;
        let pinching = false;
        let startDist = 0;
        let startZoom = 1;
        let tempZoom = null;

        host.addEventListener('touchstart', (event) => {
            if (event.touches && event.touches.length === 2) {
                pinching = true;
                tempZoom = null;
                startDist = Math.hypot(
                    event.touches[0].clientX - event.touches[1].clientX,
                    event.touches[0].clientY - event.touches[1].clientY
                );
                startZoom = zoomLevel;
            }
        }, { passive: true });

        host.addEventListener('touchmove', (event) => {
            if (!pinching || !pdfDoc || event.touches.length !== 2) return;
            event.preventDefault();
            const dist = Math.hypot(
                event.touches[0].clientX - event.touches[1].clientX,
                event.touches[0].clientY - event.touches[1].clientY
            );
            const factor = dist / (startDist || 1);
            tempZoom = Math.max(0.3, Math.min(3, startZoom * factor));
            host.style.transformOrigin = 'center center';
            host.style.transform = `scale(${tempZoom})`;
        }, { passive: false });

        const endPinch = () => {
            if (!pinching) return;
            pinching = false;
            host.style.transform = '';
            if (tempZoom != null) {
                zoomLevel = tempZoom;
                debouncedRerender();
            }
        };

        host.addEventListener('touchend', endPinch, { passive: true });
        host.addEventListener('touchcancel', endPinch, { passive: true });
        gestureAttached = true;
    }

    function attachScrollWatcher(host) {
        if (!host) return;
        if (scrollHandler) {
            host.removeEventListener('scroll', scrollHandler);
            scrollHandler = null;
        }
        if (!pdfDoc || pdfDoc.numPages <= 1) {
            togglePageIndicator(pdfDoc ? true : false);
            return;
        }
        scrollHandler = () => {
            const canvases = host.querySelectorAll('canvas[id^="page-"]');
            if (!canvases.length) return;
            const hostRect = host.getBoundingClientRect();
            let closestPage = 1;
            let closestOffset = Number.POSITIVE_INFINITY;
            canvases.forEach(canvas => {
                const rect = canvas.getBoundingClientRect();
                const offset = Math.abs(rect.top - hostRect.top);
                if (offset < closestOffset) {
                    closestOffset = offset;
                    closestPage = Number(canvas.id.replace('page-', '')) || 1;
                }
            });
            if (closestPage !== currentViewingPage) {
                updatePageIndicator(closestPage);
            }
        };
        host.addEventListener('scroll', scrollHandler);
    }

    function updatePageIndicator(page) {
        currentViewingPage = page;
        if (refs.pageIndicator && pdfDoc) {
            refs.pageIndicator.textContent = `第 ${page} / ${pdfDoc.numPages} 页`;
        }
    }

    function togglePageIndicator(visible) {
        if (!refs.pageIndicator) return;
        if (visible) {
            refs.pageIndicator.classList.remove('hidden');
        } else {
            refs.pageIndicator.classList.add('hidden');
        }
    }

    function scrollToPage(page) {
        if (!refs.pagesHost) return;
        const canvas = refs.pagesHost.querySelector(`#page-${page}`);
        if (canvas) {
            canvas.scrollIntoView({ block: 'start', behavior: 'smooth' });
            updatePageIndicator(page);
        }
    }

    function isPdf(url = '') {
        return /\.pdf(\?|$)/i.test(url);
    }

    function isImage(url = '') {
        return /\.(png|jpe?g|bmp|gif|webp|svg)(\?|$)/i.test(url);
    }

    function renderImage(url) {
        pdfDoc = null;
        currentPdfUrl = null;
        togglePageIndicator(false);
        refs.hint?.classList.add('hidden');
        if (!refs.pagesHost) return;
        refs.pagesHost.innerHTML = '';
        const wrapper = document.createElement('div');
        wrapper.className = 'viewer-image-wrapper';
        const img = document.createElement('img');
        img.src = url;
        img.alt = '文档预览';
        wrapper.appendChild(img);
        refs.pagesHost.appendChild(wrapper);
    }

    function renderFallback(doc) {
        togglePageIndicator(false);
        const link = doc.url ? `<a href="${doc.url}" target="_blank" rel="noopener">点击下载原文件</a>` : '';
        showMessage('bi bi-link-45deg', '暂不支持的格式', link || '请下载后查看。', 'viewer-error');
    }

    function debounce(fn, delay) {
        let timer = null;
        return (...args) => {
            clearTimeout(timer);
            timer = setTimeout(() => fn.apply(null, args), delay);
        };
    }

    const debouncedRerender = debounce(() => rerenderPdfIfAny(), 120);

    return {
        open,
        close
    };
})();

if (typeof window !== 'undefined') window.EsopViewer = EsopViewer;
