// Offline test (M4): serves the published app, lets the service worker cache it, stops the server
// and checks the app still starts, navigates and reads its data. Started by tests/e2e/offline.sh.
//   node tests/e2e/offline.mjs --root <publish>/wwwroot --webdriver http://localhost:4444 --out tests/e2e/artifacts
import { createServer } from 'node:http';
import { existsSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { extname, join, normalize } from 'node:path';
import { parseArgs } from 'node:util';

const { values: args } = parseArgs({
  options: {
    root: { type: 'string' },
    port: { type: 'string', default: '5290' },
    webdriver: { type: 'string', default: 'http://localhost:4444' },
    out: { type: 'string', default: 'tests/e2e/artifacts' },
  },
});
const ROOT = args.root;
const APP = `http://localhost:${args.port}`;
const WD = args.webdriver;
const TYPES = {
  '.html': 'text/html', '.js': 'text/javascript', '.mjs': 'text/javascript', '.css': 'text/css', '.json': 'application/json',
  '.wasm': 'application/wasm', '.png': 'image/png', '.svg': 'image/svg+xml', '.woff2': 'font/woff2', '.woff': 'font/woff',
  '.webmanifest': 'application/manifest+json', '.dat': 'application/octet-stream', '.blat': 'application/octet-stream',
};

// A static host like the real one: files as they are, every other path gets index.html (client-side routes).
const sockets = new Set();
let requests = 0;
const server = createServer((req, res) => {
  requests++;
  const path = normalize(decodeURIComponent(new URL(req.url, APP).pathname)).replace(/^([/\\])+/, '');
  let file = join(ROOT, path);
  if (!file.startsWith(ROOT) || !existsSync(file) || statSync(file).isDirectory()) file = join(ROOT, 'index.html');
  res.writeHead(200, { 'content-type': TYPES[extname(file)] ?? 'application/octet-stream', 'cache-control': 'no-cache' });
  res.end(readFileSync(file));
});
server.on('connection', (socket) => { sockets.add(socket); socket.on('close', () => sockets.delete(socket)); });
await new Promise((resolve) => server.listen(Number(args.port), 'localhost', resolve));
const goOffline = () => new Promise((resolve) => { server.close(resolve); for (const socket of sockets) socket.destroy(); });

const ELEMENT = 'element-6066-11e4-a52e-4f735466cecf';
const results = [];
let session;
async function wd(method, path, body) {
  const res = await fetch(`${WD}${path}`, { method, headers: { 'content-type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) });
  const json = await res.json();
  if (json.value && json.value.error) throw new Error(`${path}: ${json.value.error}: ${json.value.message}`);
  return json.value;
}
const s = (path) => `/session/${session}${path}`;
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const go = (url) => wd('POST', s('/url'), { url: APP + url });
const exec = (script, a = []) => wd('POST', s('/execute/sync'), { script, args: a });
const execAsync = (script, a = []) => wd('POST', s('/execute/async'), { script, args: a });
const text = (css) => exec('const e = document.querySelector(arguments[0]); return e ? e.textContent.trim() : null;', [css]);
const blazorError = () => exec("const e = document.getElementById('blazor-error-ui'); return e && getComputedStyle(e).display !== 'none';");
async function waitFor(label, fn, timeoutMs = 30000) {
  const end = Date.now() + timeoutMs;
  let last;
  while (Date.now() < end) {
    try { last = await fn(); if (last) return last; } catch (e) { last = e.message; }
    await sleep(250);
  }
  throw new Error(`Timed out waiting for ${label} (last: ${JSON.stringify(last)})`);
}
function check(name, ok, detail) {
  results.push({ name, ok: !!ok });
  console.log(`${ok ? 'PASS' : 'FAIL'}  ${name}${detail === undefined ? '' : `  -> ${JSON.stringify(detail)}`}`);
}
async function screenshot(name) {
  writeFileSync(`${args.out}/${name}.png`, Buffer.from(await wd('GET', s('/screenshot')), 'base64'));
}

try {
  await waitFor('geckodriver', async () => (await fetch(`${WD}/status`)).ok);
  session = (await wd('POST', '/session', { capabilities: { alwaysMatch: { browserName: 'firefox', 'moz:firefoxOptions': { args: ['-headless'] } } } })).sessionId;
  await wd('POST', s('/timeouts'), { script: 60000 });

  // 1. Online: the app starts and the service worker caches every asset
  await go('/');
  await waitFor('home online', () => text('h1'));
  const cached = await execAsync(`const done = arguments[arguments.length - 1];
    navigator.serviceWorker.ready.then(async () => {
      const name = (await caches.keys()).find((k) => k.startsWith('offline-cache-'));
      const urls = name ? (await (await caches.open(name)).keys()).map((r) => r.url) : [];
      done({ name, count: urls.length, font: urls.some((u) => u.endsWith('.woff2')), experiments: urls.some((u) => u.endsWith('experiments.json')) });
    }).catch((e) => done({ error: String(e) }));`);
  check('offline: the service worker caches the app', cached.count > 50, cached);
  check('offline: fonts and experiments are cached too', cached.font && cached.experiments, cached);
  // Store something to read back offline.
  await go('/setup');
  await waitFor('setup', () => text('#setup-save'));
  await exec("document.querySelectorAll('input[type=radio]')[0].click()");
  await waitFor('save enabled', () => exec("return !document.getElementById('setup-save').disabled"));
  await exec("document.getElementById('setup-save').click()");
  await waitFor('setup saved', async () => ((await text('.listening')) ?? '').includes('level set'));

  // 2. Offline: the server is gone; the app still starts, navigates and reads its data
  await goOffline();
  const before = requests;
  await go('/');
  const home = await waitFor('home offline', () => text('h1'));
  check('offline: the app starts without the server', home.length > 0 && !(await blazorError()), home);
  await go('/explore');
  const experiments = await waitFor('experiments offline', () => exec("return document.querySelectorAll('.experiment').length"));
  check('offline: Explore lists the guided experiments', experiments >= 5, experiments);
  await go('/progress');
  const progress = await waitFor('progress offline', () => text('h1'));
  check('offline: a deep link opens', progress === 'How your ears are doing', progress);
  check('offline: the stored listening setup is there', ((await text('.listening')) ?? '').includes('level set'), await text('.listening'));
  const fonts = await exec("return document.fonts.check('16px Inter')");
  check('offline: the fonts load from the cache', fonts, fonts);
  check('offline: nothing reached the server', requests === before, requests - before);
  check('offline: no Blazor error', !(await blazorError()));
  await screenshot('offline-progress');
} catch (error) {
  check('run completed', false, error.message);
  if (session) await screenshot('offline-failure').catch(() => {});
} finally {
  if (session) await wd('DELETE', s('')).catch(() => {});
  if (server.listening) await goOffline();
}

const failed = results.filter((r) => !r.ok).length;
console.log(`\n${results.length - failed} passed, ${failed} failed`);
process.exit(failed ? 1 : 0);
