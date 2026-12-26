/* Clara Press (MIT) — 📲 app do site (26/12/2026): sempre busca na internet primeiro (o site fica sempre atualizado);
   sem internet, mostra a última versão guardada de cada página. Vídeos e o que vem de fora do site não são guardados. */
'use strict';
const GUARDA = 'clara-site-v1';
const TIPOS = ['document', 'style', 'script', 'image', 'font', 'manifest', ''];

self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', e => e.waitUntil(
  caches.keys().then(l => Promise.all(l.filter(k => k.startsWith('clara-site-') && k !== GUARDA).map(k => caches.delete(k))))
    .then(() => self.clients.claim())));

self.addEventListener('fetch', e => {
  const r = e.request;
  if (r.method !== 'GET' || r.headers.has('range') || new URL(r.url).origin !== location.origin || !TIPOS.includes(r.destination)) return;
  e.respondWith(
    fetch(r).then(resp => {
      if (resp.ok && resp.type === 'basic') { const c = resp.clone(); caches.open(GUARDA).then(g => g.put(r, c)); }
      return resp;
    }).catch(() => caches.match(r, { ignoreSearch: r.mode === 'navigate' }).then(x => x ||
      (r.mode === 'navigate' ? caches.match(new URL('index.html', self.registration.scope).href) : undefined) ||
      new Response('Sem internet no momento.', { status: 503, headers: { 'Content-Type': 'text/plain; charset=utf-8' } })))
  );
});
