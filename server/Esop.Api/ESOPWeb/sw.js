const CACHE_NAME = 'esop-pwa-cache-v1';
const PRECACHE_URLS = [
  './',
  './main.html',
  './styles/common.css',
  './styles/main.css',
  './scripts/main.js',
  './scripts/api.js',
  './scripts/ui.js'
];

self.addEventListener('install', event => {
  event.waitUntil(
    caches.open(CACHE_NAME).then(cache => cache.addAll(PRECACHE_URLS)).then(() => self.skipWaiting())
  );
});

self.addEventListener('activate', event => {
  event.waitUntil(
    caches.keys().then(keys => Promise.all(keys.filter(key => key !== CACHE_NAME).map(key => caches.delete(key)))).then(() => self.clients.claim())
  );
});

self.addEventListener('fetch', event => {
  const { request } = event;
  if (request.method !== 'GET') return;

  const url = new URL(request.url);
  const isSameOrigin = url.origin === self.location.origin;
  const isApiRequest = url.pathname.startsWith('/api/') || url.pathname.startsWith('/hubs/') || url.pathname.startsWith('/signalr');
  const hasBypassParam = url.searchParams.has('ts') || url.searchParams.has('_');

  // 优先处理API请求和跨域请求
  if (!isSameOrigin || isApiRequest || hasBypassParam) {
    event.respondWith(
      fetch(request).catch(() => caches.match(request))
    );
    return;
  }

  // 对AdminWeb资源使用网络优先策略（排除API请求）
  if (event.request.url.includes('/admin/') && !isApiRequest) { 
    event.respondWith(
      fetch(event.request).catch(() => caches.match(event.request))
    );
    return;
  }




  event.respondWith(
    caches.match(request).then(cached => cached || fetch(request).then(response => {
      const clone = response.clone();
      caches.open(CACHE_NAME).then(cache => cache.put(request, clone));
      return response;
    }).catch(() => cached))
  );


});
