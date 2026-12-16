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

async function shellResponse(request, key) {
    try {
        const response = await fetch(request, { cache: "no-cache" });
        if (response.ok && response.type === "basic") {
            try {
                const cache = await caches.open(cacheName);
                await cache.put(key, response.clone());
            } catch (error) { /* Keep serving on quota or storage errors. */ }
        }
        return response;
    } catch (error) {
        const cache = await caches.open(cacheName);
        const fallback = request.mode === "navigate" ? await cache.match(new URL("index.html", scope).href) ||
            await cache.match(scope) : null;
        const cached = await cache.match(key) || fallback;
        if (cached) return cached;
        throw error;
    }
}

self.addEventListener("fetch", event => {
    const request = event.request;
    if (request.method !== "GET" || request.headers.has("range") || !request.url.startsWith(scope)) return;
    const url = new URL(request.url);
    url.search = "";
    if (shellPaths.has(url.href)) {
        event.respondWith(shellResponse(request, url.href));
        return;
    }

    // Tables and the decoder must match the files in the current export.
    if (url.href === new URL("StreamingAssets/HdArt/aliases.txt", scope).href ||
        url.href === new URL("StreamingAssets/HdArt/brotli-worker.js", scope).href ||
        url.href === new URL("StreamingAssets/Media/image-aliases.txt", scope).href)
        event.respondWith(fetch(request, { cache: "no-cache" }));
});
