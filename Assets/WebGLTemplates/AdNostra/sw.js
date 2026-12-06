// AD-NOSTRA offline support (a service worker).
// Every game file the page loads is kept in the browser's cache, so once the game has loaded online, it starts
// with no connection, from the browser or from the home-screen icon. The page tells it each new build's version
// (offline.json, written by the Ad-Nostra → Build for Web menu) so an update replaces the old files.

var FILES = "adnostra-files";
var META = "adnostra-meta";

self.addEventListener("install", function () { self.skipWaiting(); });
self.addEventListener("activate", function (e) { e.waitUntil(self.clients.claim()); });

function sameOrigin(url) { return new URL(url).origin === self.location.origin; }

self.addEventListener("fetch", function (e) {
  var req = e.request;
  if (req.method !== "GET" || !sameOrigin(req.url)) return;
  var path = new URL(req.url).pathname;
  if (/\/offline\.json$/.test(path)) return;                     // always from the network

  // the page itself: the newest from the network when there is one, else the saved copy
  if (req.mode === "navigate" || /\/(index\.html)?$/.test(path)) {
    e.respondWith(
      fetch(req).then(function (res) {
        if (res.ok) { var copy = res.clone(); caches.open(FILES).then(function (c) { c.put(stripQuery(req.url), copy); }); }
        return res;
      }).catch(function () {
        return caches.open(FILES).then(function (c) {
          return c.match(stripQuery(req.url))
            .then(function (r) { return r || c.match(scopeUrl("index.html")); })
            .then(function (r) { return r || c.match(scopeUrl("")); });
        }).then(function (r) { return r || offlinePage(); });
      })
    );
    return;
  }

  // everything else (the build, the models): the saved copy first, else download and keep it
  e.respondWith(
    caches.open(FILES).then(function (c) {
      return c.match(req.url).then(function (hit) {
        if (hit) return hit;
        return fetch(req).then(function (res) {
          if (res.ok && res.status === 200) c.put(req.url, res.clone());
          return res;
        });
      });
    })
  );
});

function stripQuery(u) { var x = new URL(u); x.search = ""; x.hash = ""; return x.href; }
function scopeUrl(p) { return new URL(p, self.registration.scope).href; }
function offlinePage() {
  return new Response("<!doctype html><meta name=viewport content='width=device-width,initial-scale=1'><body style='background:#05080b;color:#cfefff;font:18px system-ui;display:flex;align-items:center;justify-content:center;height:100vh;margin:0;text-align:center'>AD-NOSTRA needs to load once with an internet connection before it can play offline.</body>",
    { headers: { "Content-Type": "text/html; charset=utf-8" } });
}

// messages from the page:
//   { type: "version", version }  a build's version: when it changed, drop the old build's files
//   { type: "fill", files }       keep anything on the list that isn't saved yet; replies with how many are saved
self.addEventListener("message", function (e) {
  var msg = e.data || {}, port = e.ports && e.ports[0];
  function reply(v) { if (port) port.postMessage(v); }
  if (msg.type === "version") {
    e.waitUntil(caches.open(META).then(function (m) {
      return m.match("version").then(function (r) { return r ? r.text() : null; }).then(function (old) {
        if (old === String(msg.version)) { reply({ changed: false }); return; }
        return caches.delete(FILES)
          .then(function () { return m.put("version", new Response(String(msg.version))); })
          .then(function () { reply({ changed: true }); });
      });
    }).catch(function () { reply({ changed: false }); }));
  } else if (msg.type === "fill") {
    var files = msg.files || [];
    e.waitUntil(caches.open(FILES).then(function (c) {
      var saved = 0;
      return files.reduce(function (p, f) {
        return p.then(function () {
          var url = scopeUrl(f);
          return c.match(url).then(function (hit) {
            if (hit) { saved++; return; }
            return fetch(url).then(function (res) { if (res.ok && res.status === 200) { saved++; return c.put(url, res); } }).catch(function () {});
          });
        });
      }, Promise.resolve()).then(function () { reply({ saved: saved, total: files.length }); });
    }).catch(function () { reply({ saved: 0, total: files.length }); }));
  }
});
