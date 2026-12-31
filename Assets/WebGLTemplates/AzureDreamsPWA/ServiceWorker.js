// Cache the small PWA shell. Unity Data Caching and the HTTP cache own the game payload.
const scope = self.registration.scope;
const product = "{{{ COMPANY_NAME }}}-{{{ PRODUCT_NAME }}}-";
const cachePrefix = product + "shell-v2:" + scope + ":";
const cacheName = cachePrefix + "{{{ PRODUCT_VERSION }}}";
const shellPaths = new Set([
    "./", "index.html", "Build/{{{ LOADER_FILENAME }}}",
    "mobile-startup.js", "TemplateData/style.css", "TemplateData/favicon.ico", "manifest.webmanifest"
].map(path => new URL(path, scope).href));

self.addEventListener("install", event => {
    event.waitUntil(self.skipWaiting());
});

async function cleanLegacyCache(name) {
    const cache = await caches.open(name);
    const requests = await cache.keys();
    await Promise.all(requests.filter(request => request.url.startsWith(scope))
        .map(request => cache.delete(request)));
    if ((await cache.keys()).length === 0) await caches.delete(name);
}

self.addEventListener("activate", event => {
    event.waitUntil((async () => {
        for (const name of await caches.keys()) {
            if (name.startsWith(cachePrefix) && name !== cacheName) await caches.delete(name);
            else if (name.startsWith(product) && !name.includes("shell-v2:")) {
                // The old Unity PWA cache name was shared across scopes. Purge only this build's entries.
                await cleanLegacyCache(name);
            }
        }
        await self.clients.claim();
    })());
});

const freshPaths = new Set([
    "StreamingAssets/HdArt/aliases.txt", "StreamingAssets/HdArt/brotli-worker.js",
    "StreamingAssets/Media/image-aliases.txt"
].map(path => new URL(path, scope).href));

function serveShell(event, key) {
    const request = event.request;
    const network = fetch(request, { cache: "no-cache" });
    // Register synchronously and clone before the browser consumes the response.
    event.waitUntil(network.then(response => {
        if (!response.ok || response.type !== "basic") return;
        const copy = response.clone();
        return caches.open(cacheName).then(cache => cache.put(key, copy));
    }).catch(() => {})); // Storage quota must not prevent startup.
    event.respondWith(network.catch(async error => {
        const cache = await caches.open(cacheName);
        const fallback = request.mode === "navigate" ? await cache.match(new URL("index.html", scope).href) ||
            await cache.match(scope) : null;
        const cached = await cache.match(key) || fallback;
        if (cached) return cached;
        throw error;
    }));
}

self.addEventListener("fetch", event => {
    const request = event.request;
    if (request.method !== "GET" || request.headers.has("range") || !request.url.startsWith(scope)) return;
    const url = new URL(request.url);
    url.search = "";
    if (shellPaths.has(url.href)) {
        serveShell(event, url.href);
        return;
    }

    // Tables and the decoder must match the files in the current export.
    if (freshPaths.has(url.href))
        event.respondWith(fetch(request, { cache: "no-cache" }));
});
