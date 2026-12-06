// Browser smoke test: drives the running app in headless Firefox over W3C WebDriver (geckodriver).
// It checks what unit tests cannot: JS interop, the AudioWorklet limiter, real audio levels,
// canvas drawing, IndexedDB and the round trip between the TypeScript widgets and .NET.
//
// Usually started by tests/e2e/run.sh, which also starts the app and geckodriver.
//   node tests/e2e/smoke.mjs --app http://localhost:5280 --webdriver http://localhost:4444 --out tests/e2e/artifacts
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';

const { values: args } = parseArgs({
  options: {
    app: { type: 'string', default: 'http://localhost:5280' },
    webdriver: { type: 'string', default: 'http://localhost:4444' },
    out: { type: 'string', default: 'tests/e2e/artifacts' },
  },
});
const WD = args.webdriver;
const APP = args.app;
const OUT = args.out;
mkdirSync(OUT, { recursive: true });
/** W3C WebDriver key for element references. */
const ELEMENT = 'element-6066-11e4-a52e-4f735466cecf';
const results = [];
let session;

async function wd(method, path, body) {
  const res = await fetch(`${WD}${path}`, {
    method,
    headers: { 'content-type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const json = await res.json();
  if (json.value && json.value.error) throw new Error(`${path}: ${json.value.error}: ${json.value.message}`);
  return json.value;
}

const s = (path) => `/session/${session}${path}`;
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const go = (url) => wd('POST', s('/url'), { url: APP + url });
const exec = (script, args = []) => wd('POST', s('/execute/sync'), { script, args });
const find = async (css) => (await wd('POST', s('/element'), { using: 'css selector', value: css }))[ELEMENT];
const clickNow = async (css) => wd('POST', s(`/element/${await find(css)}/click`), {});
const keys = async (css, text) => wd('POST', s(`/element/${await find(css)}/value`), { text });

async function waitFor(label, fn, timeoutMs = 15000) {
  const end = Date.now() + timeoutMs;
  let last;
  while (Date.now() < end) {
    try {
      last = await fn();
      if (last) return last;
    } catch (e) {
      last = e.message;
    }
    await sleep(200);
  }
  throw new Error(`Timed out waiting for ${label} (last: ${JSON.stringify(last)})`);
}

/**
 * Clicks once the element exists and is enabled, like a person would. Pages keep Play disabled
 * until they have configured the engine, which takes longer on slow CI machines.
 */
async function click(css) {
  await waitFor(`${css} enabled`, () => exec('const e = document.querySelector(arguments[0]); return !!e && !e.disabled;', [css]));
  await clickNow(css);
}

function check(name, ok, detail) {
  results.push({ name, ok: !!ok, detail });
  console.log(`${ok ? 'PASS' : 'FAIL'}  ${name}${detail === undefined ? '' : `  -> ${JSON.stringify(detail)}`}`);
}

const meterText = () => text('.hr-meter__text');
const blazorError = () => exec("const e = document.getElementById('blazor-error-ui'); return e && getComputedStyle(e).display !== 'none';");
const text = (css) => exec('const e = document.querySelector(arguments[0]); return e ? e.textContent.trim() : null;', [css]);

/** A short 16-bit stereo WAV (220 Hz + 3 kHz), to import as the user's own track. */
function writeTestWav(path, seconds = 2, rate = 48000) {
  const frames = seconds * rate;
  const data = Buffer.alloc(frames * 4);
  for (let i = 0; i < frames; i++) {
    const t = i / rate;
    const v = Math.round(8000 * (Math.sin(2 * Math.PI * 220 * t) + 0.5 * Math.sin(2 * Math.PI * 3000 * t)));
    data.writeInt16LE(v, i * 4);
    data.writeInt16LE(v, i * 4 + 2);
  }
  const header = Buffer.alloc(44);
  header.write('RIFF', 0); header.writeUInt32LE(36 + data.length, 4); header.write('WAVE', 8);
  header.write('fmt ', 12); header.writeUInt32LE(16, 16); header.writeUInt16LE(1, 20); header.writeUInt16LE(2, 22);
  header.writeUInt32LE(rate, 24); header.writeUInt32LE(rate * 4, 28); header.writeUInt16LE(4, 32); header.writeUInt16LE(16, 34);
  header.write('data', 36); header.writeUInt32LE(data.length, 40);
  writeFileSync(path, Buffer.concat([header, data]));
}

async function screenshot(name) {
  const png = await wd('GET', s('/screenshot'));
  writeFileSync(`${OUT}/${name}.png`, Buffer.from(png, 'base64'));
}

/** axe-core, installed with the audio engine's dev dependencies (npm ci in src/audio-engine). */
const AXE = readFileSync(resolve(dirname(fileURLToPath(import.meta.url)), '../../src/audio-engine/node_modules/axe-core/axe.min.js'), 'utf8');
/** Accessibility problems found so far, per screen. */
const a11y = {};

/** Runs axe (WCAG 2.1 A and AA rules) on the page as it is now and records what it finds. */
async function audit(name) {
  await wd('POST', s('/timeouts'), { script: 30000 });
  const found = await wd('POST', s('/execute/async'), {
    args: [AXE],
    script: `const done = arguments[arguments.length - 1];
      if (!window.axe) (0, eval)(arguments[0]);
      axe.run(document, { runOnly: { type: 'tag', values: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'] } })
        .then((r) => done(r.violations.map((v) => ({ id: v.id, impact: v.impact, nodes: v.nodes.slice(0, 4).map((n) => n.target.join(' ')), help: v.help }))))
        .catch((e) => done([{ id: 'axe-error', nodes: [], help: String(e) }]));`,
  });
  if (found.length) a11y[name] = found;
}

/** Screenshot plus accessibility check of a screen the test reached. */
async function look(name) {
  await screenshot(name);
  await audit(name);
}

/** Wider than the window: something forces sideways scrolling. */
const overflow = () => exec(`const w = document.documentElement.clientWidth;
  return [...document.querySelectorAll('body *')].filter((e) => { const r = e.getBoundingClientRect(); return r.width > 0 && r.right > w + 1; })
    .slice(0, 5).map((e) => e.tagName.toLowerCase() + (e.id ? '#' + e.id : '') + (e.className && typeof e.className === 'string' ? '.' + e.className.split(' ').join('.') : '') + ' ' + Math.round(e.getBoundingClientRect().right));`);

/** Sum of alpha over the plot canvas: > 0 once something is drawn besides the grid. */
const canvasInk = () =>
  exec(`const c = document.querySelector('.hr-plot__canvas'); if (!c) return -1;
        const d = c.getContext('2d').getImageData(0, 0, c.width, c.height).data;
        let n = 0; for (let i = 3; i < d.length; i += 4) if (d[i] > 0) n++; return n;`);

/** A new Firefox session with a fresh profile. */
async function startBrowser(width, height) {
  const created = await wd('POST', '/session', {
    capabilities: {
      alwaysMatch: {
        browserName: 'firefox',
        'moz:firefoxOptions': {
          args: ['-headless', `-width=${width}`, `-height=${height}`],
          prefs: {
            'media.autoplay.default': 0,
            'media.autoplay.blocking_policy': 0,
            // Page console output goes to the geckodriver log, which CI uploads on failure.
            'devtools.console.stdout.content': true,
          },
        },
      },
    },
  });
  session = created.sessionId;
  await wd('POST', s('/window/rect'), { width, height });
}

try {
  await waitFor('geckodriver', async () => (await fetch(`${WD}/status`)).ok);
  await startBrowser(1440, 1100);

  // 0. Can this browser run Web Audio at all? (CI machines have no sound card.)
  await go('/');
  await wd('POST', s('/timeouts'), { script: 15000 });
  const audio = await wd('POST', s('/execute/async'), {
    args: [],
    script: `const done = arguments[arguments.length - 1];
      const ctx = new AudioContext();
      const timer = setTimeout(() => done({ state: ctx.state, error: 'resume() did not finish within 5 s' }), 5000);
      ctx.resume().then(() => { clearTimeout(timer); const state = ctx.state; ctx.close(); done({ state }); },
                        (e) => { clearTimeout(timer); done({ state: ctx.state, error: String(e) }); });`,
  });
  check('audio: an AudioContext can start in this browser', audio.state === 'running', audio);
  if (audio.state !== 'running') throw new Error('No working audio output; the remaining checks would only time out.');

  // 1. Playground: engine, worklet limiter, A/B
  await go('/playground');
  await waitFor('playground', () => text('#audio-play'));
  await click('#audio-play');
  const status = await waitFor('engine status', async () => {
    const t = await text('[role=status]');
    return t && t.includes('Limiter:') ? t : null;
  });
  check('playground: engine starts and reports a brick-wall limiter', status.includes('brick-wall'), status);
  await exec("document.querySelectorAll('[aria-label=Monitor] button')[1].click()");
  await sleep(300);
  check('playground: switch to path B', (await text('[role=status]')).includes('path B'), await text('[role=status]'));
  await sleep(800);
  check('playground: spectrum is drawn while playing', (await canvasInk()) > 1000, await canvasInk());
  check('playground: no Blazor error', !(await blazorError()));
  const fonts = await exec(`return ['16px Inter', '16px Sora', '16px "JetBrains Mono"'].map((f) => document.fonts.check(f) && [...document.fonts].some((x) => f.replace(/"/g, '').endsWith(x.family.replace(/"/g, '')) && x.status === 'loaded'));`);
  check('fonts: Inter, Sora and JetBrains Mono load from the app', fonts.every(Boolean), fonts);
  await click('#audio-play');

  // 2. Listening setup persists in IndexedDB
  await go('/setup');
  await waitFor('setup', () => text('#setup-save'));
  await exec("document.querySelectorAll('input[type=radio]')[2].click()");
  await click('#setup-save');
  await waitFor('chip after save', async () => ((await text('.listening')) ?? '').includes('level set'));
  await go('/explore');
  const chip = await waitFor('chip after reload', async () => {
    const t = await text('.listening');
    return t && t.includes('level set') ? t : null;
  });
  check('setup: saved and still there after a full page load', chip.includes('Laptop speakers'), chip);

  // 3. EQ playground: nodes, play, keyboard on a node reaches .NET, add band
  await go('/explore/eq');
  const nodes = await waitFor('EQ nodes', async () => {
    const n = await exec("return document.querySelectorAll('.hr-plot__node').length");
    return n > 0 ? n : null;
  });
  check('eq: plot shows one node per band', nodes === 4, nodes);
  check('eq: play is enabled after setup', !(await exec("return document.getElementById('eq-play').disabled")));
  await click('#eq-play');
  await sleep(1000);
  check('eq: spectrum and curve are drawn', (await canvasInk()) > 1000, await canvasInk());
  const eqMeter = await waitFor('meter level', async () => { const t = await meterText(); return t && t.startsWith('RMS') ? t : null; }, 5000).catch(() => meterText());
  check('eq: output meter shows a level while playing', String(eqMeter).startsWith('RMS'), eqMeter);

  await exec("document.querySelectorAll('.hr-plot__node')[1].focus()");
  await keys('.hr-plot__node:nth-of-type(2)', ''); // ArrowUp x4 = +2 dB
  const bandCard = await waitFor('band card update from the plot', async () => {
    const t = await exec("return document.querySelectorAll('.band')[1].textContent");
    return t.includes('+2.0 dB') ? t.replace(/\s+/g, ' ').trim() : null;
  });
  check('eq: keyboard change on a plot node reaches .NET', true, bandCard);
  check('eq: node announces its value',
    (await exec("return document.querySelectorAll('.hr-plot__node')[1].getAttribute('aria-valuetext')")).includes('+2.0 dB'),
    await exec("return document.querySelectorAll('.hr-plot__node')[1].getAttribute('aria-valuetext')"));

  await exec("document.querySelector('#eq-gain').value = '9'; document.querySelector('#eq-gain').dispatchEvent(new Event('input', { bubbles: true }))");
  const nodeAfterSlider = await waitFor('node update from slider', async () => {
    const t = await exec("return document.querySelectorAll('.hr-plot__node')[1].getAttribute('aria-valuetext')");
    return t.includes('+9.0 dB') ? t : null;
  });
  check('eq: slider change in .NET reaches the plot', true, nodeAfterSlider);

  await click('.band.add');
  const afterAdd = await waitFor('fifth node', async () => {
    const n = await exec("return document.querySelectorAll('.hr-plot__node').length");
    return n === 5 ? n : null;
  });
  check('eq: adding a band adds a node', afterAdd === 5, afterAdd);
  check('eq: no Blazor error', !(await blazorError()));
  await look('eq-playground');
  await click('#eq-play');

  // 3b. Own track: pick a file, play it, still there after a reload
  const wav = resolve(OUT, 'smoke-track.wav');
  writeTestWav(wav);
  await go('/explore/eq');
  await waitFor('EQ page', () => exec("return !!document.getElementById('eq-play')"));
  await exec("[...document.querySelectorAll('[aria-label=Source] button')].find((b) => b.textContent.trim() === 'Your track').click()");
  await waitFor('track file input', () => exec("return !!document.getElementById('track-file')"));
  await keys('#track-file', wav);
  const trackName = await waitFor('imported track', () => text('.track[aria-pressed=true] .track-name'));
  check('track: an imported file is listed and selected', trackName === 'smoke-track', trackName);
  await click('#eq-play');
  await sleep(1200);
  const trackMeter = await waitFor('track meter', async () => { const t = await meterText(); return t && t.startsWith('RMS') ? t : null; }, 5000).catch(() => meterText());
  check('track: it plays (output meter shows a level)', String(trackMeter).startsWith('RMS'), trackMeter);
  check('track: no Blazor error or audio problem', !(await blazorError()) && !(await exec("return [...document.querySelectorAll('[role=alert]')].some((e) => e.textContent.includes('Audio problem'))")));
  await look('eq-own-track');
  await click('#eq-play');
  await go('/explore/eq');
  const restored = await waitFor('track after reload', () => text('.track[aria-pressed=true] .track-name'));
  check('track: still there and selected after a full page load', restored === 'smoke-track', restored);
  await exec("[...document.querySelectorAll('[aria-label=Source] button')].find((b) => b.textContent.trim() === 'Pink noise').click()");

  // 4. Experiment preset
  await go('/explore/eq?experiment=what-q-does');
  const preset = await waitFor('experiment preset', async () => {
    const t = await exec("const n = document.querySelector('.hr-plot__node'); return n && n.getAttribute('aria-valuetext');");
    return t && t.includes('Q 4.32') ? t : null;
  });
  check('experiment: first step preset is on the plot', true, preset);
  await look('eq-experiment');

  // 5. Tone generator
  await go('/explore/tone');
  await waitFor('tone page', () => exec("return !!document.getElementById('tone-play')"));
  // Baseline once the (still silent) plot exists, so the comparison below means something.
  const inkBefore = await waitFor('tone plot', async () => {
    const ink = await canvasInk();
    return ink > 0 ? ink : null;
  });
  await click('#tone-play');
  await click('#tone-octave-up');
  await sleep(1000);
  check('tone: octave up shows 2 kHz', (await text('.frequency')) === '2 kHz', await text('.frequency'));
  const inkAfter = await canvasInk();
  check('tone: spectrum shows the tone (more than the empty grid)', inkAfter > inkBefore + 300, { inkBefore, inkAfter });
  const toneMeter = await waitFor('tone meter', async () => { const t = await meterText(); return t && t.startsWith('RMS') ? t : null; }, 5000).catch(() => meterText());
  check('tone: output meter shows a level while playing', String(toneMeter).startsWith('RMS'), toneMeter);
  check('tone: button shows Stop while playing', (await exec("return document.getElementById('tone-play').getAttribute('aria-label')")) === 'Stop');
  check('tone: no Blazor error', !(await blazorError()));
  await look('tone-generator');
  await click('#tone-play');

  // 6. Train: question with the spectrum hidden, result reveal, answers stored in IndexedDB
  await go('/train');
  await click('#start-eq-band');
  await waitFor('exercise question', () => text('#check'));
  check('train: the spectrum is hidden while the question is open', (await exec("return document.querySelectorAll('.hr-plot').length")) === 0);
  await look('train-question');
  await click('#exercise-play');
  await exec("document.querySelectorAll('.key')[1].click()");
  await click('#check');
  const verdict = await waitFor('verdict', () => text('#verdict-title'));
  await sleep(1000);
  check('train: the result shows spectra and the applied EQ', (await canvasInk()) > 1000, { verdict, ink: await canvasInk() });
  const markers = await exec("return [...document.querySelectorAll('.hr-plot__marker')].map((m) => m.textContent)");
  check('train: the result marks the right band', markers.some((m) => m.startsWith('Answer')), markers);
  await wd('POST', s('/timeouts'), { script: 10000 });
  const stored = await wd('POST', s('/execute/async'), {
    args: [],
    script: `const done = arguments[arguments.length - 1];
      const open = indexedDB.open('headroom');
      open.onerror = () => done({ error: String(open.error) });
      open.onsuccess = () => {
        const db = open.result, tx = db.transaction(['sessions', 'results']), out = { version: db.version };
        tx.objectStore('sessions').getAll().onsuccess = (e) => { out.sessions = e.target.result.map((x) => ({ answered: x.answered, kind: x.kind })); };
        tx.objectStore('results').count().onsuccess = (e) => { out.results = e.target.result; };
        tx.oncomplete = () => { db.close(); done(out); };
      };`,
  });
  check('train: session and answer are stored in IndexedDB', stored.results === 1 && stored.sessions?.[0]?.answered === 1, stored);
  check('train: no Blazor error', !(await blazorError()));
  await look('train-result');
  await click('#next');
  check('train: next question', (await waitFor('question 2', async () => ((await text('h1')) ?? '').includes('Question 2') && text('h1'))).includes('Question 2'));
  await click('#exercise-play');

  // 7. EQ correction: only the user's EQ is visible, gain is locked on level 1, the reveal shows both EQs
  await go('/train');
  await click('#start-eq-correction');
  const node = await waitFor('correction node', () => exec("const n = document.querySelector('.hr-plot__node'); return n && n.getAttribute('aria-valuetext');"));
  check('correction: the plot shows one band of your own', (await exec("return document.querySelectorAll('.hr-plot__node').length")) === 1, node);
  await click('#exercise-play');
  await exec("document.querySelector('.hr-plot__node').focus()");
  await keys('.hr-plot__node', '\uE013\uE014\uE014'); // ArrowUp (locked), ArrowRight x2
  const moved = await waitFor('node moved', async () => {
    const t = await exec("return document.querySelector('.hr-plot__node').getAttribute('aria-valuetext')");
    return t !== node ? t : null;
  });
  const gainOf = (t) => t.match(/[+−-]?\d+\.\d dB/)?.[0];
  check('correction: frequency moves, the locked gain stays', gainOf(moved) === gainOf(node), { before: node, after: moved });
  await sleep(600);
  check('correction: the plot draws your EQ while the question is open', (await canvasInk()) > 300, await canvasInk());
  await look('correction-question');
  await click('#check');
  const correctionVerdict = await waitFor('correction verdict', () => text('#verdict-title'));
  await sleep(1000);
  check('correction: the result shows the hidden EQ and yours', (await canvasInk()) > 1000, { correctionVerdict, ink: await canvasInk() });
  const correctionStored = await wd('POST', s('/execute/async'), {
    args: [],
    script: `const done = arguments[arguments.length - 1];
      const open = indexedDB.open('headroom');
      open.onerror = () => done({ error: String(open.error) });
      open.onsuccess = () => {
        const db = open.result;
        db.transaction('results').objectStore('results').getAll().onsuccess = (e) => {
          const r = e.target.result.find((x) => x.kind === 'eq-correction');
          db.close();
          done(r ? { hidden: r.hidden.length, answer: r.answer.length, remainingDb: r.remainingDb, points: r.points } : null);
        };
      };`,
  });
  check('correction: the answer with both EQs is stored', correctionStored?.hidden === 1 && correctionStored?.answer === 1, correctionStored);
  check('correction: no Blazor error', !(await blazorError()));
  await look('correction-result');
  await click('#exercise-play');

  // 8. Ring out: a ring builds up after Play. Sweeping the notch must not find it (only a committed
  //    cut counts); three cuts far off end it as missed, and the reveal marks the ring and the cuts.
  await go('/train');
  await click('#start-ring-out');
  await waitFor('notch', () => exec("return !!document.querySelector('.hr-plot__node')"));
  await click('#exercise-play');
  await sleep(4000); // the ring starts 1.5-3.5 s after Play
  await exec("document.querySelector('.hr-plot__node').focus()");
  // Timing budget: the sweep and the cuts below must finish within the ring's 30 s timeout (a few
  // seconds today), or the cuts would land on an already missed question.
  for (const key of ['\uE012', '\uE014']) { // all the way left, then all the way right (1/24 octave per step)
    for (let i = 0; i < 25; i++) await keys('.hr-plot__node', key.repeat(8));
  }
  await sleep(300);
  check('ring out: sweeping the notch across the spectrum answers nothing', !(await text('#verdict-title')), await text('#verdict-title'));
  await exec("const s = document.getElementById('notch-freq'); s.value = '0'; s.dispatchEvent(new Event('input', { bubbles: true }))");
  await waitFor('notch at 20 Hz', () => exec("return document.querySelector('.hr-plot__node').getAttribute('aria-valuetext').includes(' 20 Hz')"));
  for (let i = 0; i < 3; i++) {
    await click('#cut');
    await sleep(150);
  }
  const ringVerdict = await waitFor('ring verdict', () => text('#verdict-title'));
  check('ring out: three cuts off the ring end it as missed', ringVerdict === 'Missed', ringVerdict);
  await sleep(800);
  const ringMarkers = await exec("return [...document.querySelectorAll('.hr-plot__marker')].map((m) => m.textContent)");
  check('ring out: the result marks the ring and the cuts', ringMarkers.some((m) => m.startsWith('Ring')) && ringMarkers.filter((m) => m.startsWith('Cut')).length >= 1, ringMarkers);
  check('ring out: the result shows the spectrum', (await canvasInk()) > 1000, await canvasInk());
  await look('ring-out-result');
  check('ring out: no Blazor error', !(await blazorError()));
  await click('#exercise-play');

  // 9. High-pass: set your HPF with the slider and check it
  await go('/train');
  await click('#start-high-pass');
  await waitFor('hpf node', () => exec("return !!document.querySelector('.hr-plot__node')"));
  check('high-pass: your HPF starts at 20 Hz', (await exec("return document.querySelector('.hr-plot__node').getAttribute('aria-valuetext')")).includes('20 Hz'));
  await click('#exercise-play');
  await exec("const s = document.getElementById('hpf-freq'); s.value = '400'; s.dispatchEvent(new Event('input', { bubbles: true }))");
  const hpfNode = await waitFor('hpf moved', async () => {
    const t = await exec("return document.querySelector('.hr-plot__node').getAttribute('aria-valuetext')");
    return t.includes('20 Hz') ? null : t;
  });
  check('high-pass: the slider moves your HPF on the plot', hpfNode.includes('High-pass 24 dB/oct'), hpfNode);
  await look('high-pass-question');
  await click('#check');
  const hpfVerdict = await waitFor('hpf verdict', () => text('#verdict-title'));
  await sleep(600);
  check('high-pass: the result draws the reference and yours', (await canvasInk()) > 1000, { hpfVerdict, ink: await canvasInk() });
  await look('high-pass-result');
  check('high-pass: no Blazor error', !(await blazorError()));
  await click('#exercise-play');

  await go('/train');
  await waitFor('recent sessions', () => text('.recent'));
  await look('train');

  // 9b. Progress (M4): the answers above are counted from IndexedDB, per exercise
  await go('/progress');
  const totals = await waitFor('progress totals', () => text('#stats-totals'));
  const cards = await exec("return [...document.querySelectorAll('.exercise h2')].map((h) => h.textContent.trim())");
  check('progress: every exercise answered above has its card', ['EQ boost/cut ID', 'EQ correction', 'Ring out', 'High-pass'].every((n) => cards.includes(n)), { totals, cards });
  check('progress: the band chart shows the band that was asked', (await exec("return document.querySelectorAll('#stats-card-eq-band .band').length")) >= 1);
  check('progress: the ring out regions are listed', ((await text('#stats-card-ring-out .regions')) ?? '').includes('Hz'), await text('#stats-card-ring-out .regions'));
  const storage = await waitFor('your data', () => text('#storage'));
  check('progress: "Your data" says whether the browser keeps it and how much it is', / MB\./.test(storage), storage);
  check('progress: no Blazor error', !(await blazorError()));
  await look('progress');

  // 10. German (ADR-0014): switch in the header; the page reloads in German and keeps it after a reload
  const switchLanguage = (code) => exec("const s = document.querySelector('.language select'); s.value = arguments[0]; s.dispatchEvent(new Event('change', { bubbles: true }));", [code]);
  await go('/train');
  await waitFor('language switch', () => exec("return !!document.querySelector('.language select')"));
  await switchLanguage('de');
  const deHeading = await waitFor('German Train page', async () => { const t = await text('h1'); return t && t.includes('Trainiere') ? t : null; });
  check('german: the Train page reloads in German', deHeading.includes('Front of House'), deHeading);
  check('german: <html lang> is de', (await exec('return document.documentElement.lang')) === 'de');
  await go('/explore');
  const deExperiment = await waitFor('German experiments', async () => {
    const names = await exec("return [...document.querySelectorAll('.experiment .name')].map((e) => e.textContent)");
    return names.includes('Was Q bewirkt') ? names : null;
  });
  check('german: the guided experiments come from the German file', deExperiment.includes('Was Q bewirkt'), deExperiment);
  await go('/train/ring-out');
  const deRing = await waitFor('German ring out', async () => { const t = await text('h1'); return t && (t.startsWith('Feedback') || t.startsWith('Ring')) ? t : null; });
  check('german: still German after a full page load', deRing.startsWith('Feedback 1 von'), deRing);
  const deInk = await waitFor('German plot', async () => { const ink = await canvasInk(); return ink > 0 ? ink : null; }, 8000).catch(() => canvasInk());
  check('german: the plot with the notch is drawn', deInk > 0, deInk);
  await look('ring-out-de');
  check('german: no Blazor error', !(await blazorError()));
  await switchLanguage('en');
  // A ring-out session is running here: the switch asks first, since the reload ends it.
  const confirmText = await waitFor('language confirmation', () => text('.language-confirm'));
  check('german: switching during a session asks first', confirmText.includes('«Feedback eliminieren»'), confirmText);
  await click('#language-confirm');
  const enHeading = await waitFor('English again', async () => { const t = await text('h1'); return t && t.startsWith('Ring 1 of') ? t : null; });
  check('german: switching back to English works', true, enHeading);

  await go('/');
  await sleep(500);
  await look('home');

  // 11. Phone width (M4): no page scrolls sideways, and the screens pass axe there too. Firefox
  // windows are at least 500 px wide, so the app runs in a 390 × 844 frame over one of its own pages
  // (same origin, so the listening setup is there).
  await go('/not-found');
  await waitFor('host page', () => text('h1'));
  await exec(`const f = document.createElement('iframe'); f.id = 'phone'; f.title = 'phone';
    f.style.cssText = 'position:fixed;inset:0 auto auto 0;width:390px;height:844px;border:0;z-index:99999;background:#101318';
    document.body.append(f);`);
  const frame = await find('#phone');
  const intoFrame = () => wd('POST', s('/frame'), { id: { [ELEMENT]: frame } });
  const outOfFrame = () => wd('POST', s('/frame/parent'), {});
  const wide = {};
  const phone = async (name) => {
    await sleep(400);
    const over = await overflow();
    if (over.length) wide[name] = over;
    await audit(`phone-${name}`);
    await outOfFrame();
    const png = await wd('GET', s(`/element/${frame}/screenshot`));
    writeFileSync(`${OUT}/phone-${name}.png`, Buffer.from(png, 'base64'));
  };
  const open = async (url) => {
    await exec("document.getElementById('phone').src = arguments[0];", [APP + url]);
    await sleep(300);
    await intoFrame();
  };
  await open('/');
  check('phone: the frame is phone-wide', (await waitFor('frame width', () => exec('return document.documentElement.clientWidth'))) === 390);
  await outOfFrame();
  for (const [name, url, ready] of [
    ['home', '/', 'h1'], ['explore', '/explore', '.experiments'], ['eq', '/explore/eq', '#eq-play'], ['tone', '/explore/tone', '#tone-play'],
    ['train', '/train', '#start-ring-out'], ['progress', '/progress', '#stats-totals'], ['setup', '/setup', '#setup-save'],
  ]) {
    await open(url);
    await waitFor(`${name} at phone width`, () => exec('return !!document.querySelector(arguments[0]);', [ready]));
    await phone(name);
  }
  for (const kind of ['eq-band', 'eq-correction', 'ring-out', 'high-pass']) {
    await open('/train');
    await click(`#start-${kind}`);
    await waitFor(`${kind} question at phone width`, () => exec("return !!document.querySelector('#exercise-play')"));
    await phone(`${kind}-question`);
  }
  check('phone: no page scrolls sideways at 390 px', Object.keys(wide).length === 0, wide);
  check('accessibility: axe finds no WCAG 2.1 A/AA problems', Object.keys(a11y).length === 0, a11y);
} catch (error) {
  check('run completed', false, error.message);
  if (session) {
    await screenshot('failure').catch(() => {});
    const page = await exec(`return {
        url: location.href,
        status: document.querySelector('[role=status]')?.textContent ?? null,
        alerts: [...document.querySelectorAll('[role=alert]')].map((e) => e.textContent.trim()),
        blazorError: getComputedStyle(document.getElementById('blazor-error-ui')).display !== 'none',
      };`).catch((e) => ({ error: e.message }));
    console.log('Page at failure:', JSON.stringify(page));
  }
} finally {
  if (session) await wd('DELETE', s('')).catch(() => {});
}

const failed = results.filter((r) => !r.ok).length;
console.log(`\n${results.length - failed} passed, ${failed} failed`);
process.exit(failed ? 1 : 0);
