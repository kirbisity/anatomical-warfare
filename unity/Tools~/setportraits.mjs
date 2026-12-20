// Bakes unity/Assets/Hacs/GameAssets/portraits/sets.png (every armour set at card size, 300x380, 12 across) and sets.json, from the web page as tools/portraits.mjs bakes card.webp; the header below is that script's, kept for the method.
// Usage: python3 tools/serve.py 8964 &   then   node unity/Tools~/setportraits.mjs <outdir> [--port 8964] [--debug 9364] [--chrome <path>]
// The pre-drawn portraits (src/portraits.js): every Deadliest Warrior man (roster.js WARRIORS, and each faction's look of a shared unit: CARDS), every army rank's sample man
// (scenarios.js ARMIES, portraits.js rankModel) and every armour set's model (outfits.js pickableSets, main.js setModel),
// each drawn alone in his guard as a card draws him live (main.js drawPortrait, 300×380), shrunk and packed into two WebP
// sheets in assets/portraits/: `small.webp` (64×80, everyone) and `card.webp` (300×380, the Deadliest Warrior men: the live drawing's own size, so the big card on a phone is never blown up), and
// where each lies, with each man's print, into src/portraits-data.js.
// Re-run it after a kit, weapon or drawing change, as with the posters: till then a man whose kit or weapons changed is drawn
// live (his print, portraits.js, no longer matches), and a change to the drawing code alone leaves the sheets out of date.
// Usage: python3 tools/serve.py 8964 &   then   node tools/portraits.mjs [--port 8964] [--debug 9364] [--quality 0.8] [--chrome <path>]
// It starts its own Chrome on the debug port and stops it after.

import { spawn } from 'node:child_process';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const args = process.argv.slice(3);
const option = (name, fallback) => {
  const at = args.indexOf(`--${name}`);
  if (at < 0) return fallback;
  return args.splice(at, 2)[1];
};
const port = option('port', '8964');
const debugPort = option('debug', '9364');
const quality = Number(option('quality', '0.8'));
const chromePath = option('chrome', '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome');
// Each sheet's cell (px) and how many cells across (the sheet kept near square, well inside WebP's 16383 px).
const SIZES = { sets: { w: 300, h: 380, columns: 12 } };
const OUT = process.argv[2];
// Drawn this many to a call into the page, so no one call runs long.
const BATCH = 8;

const profile = mkdtempSync(join(tmpdir(), 'portraits-'));
const chrome = spawn(chromePath, ['--headless=new', '--enable-automation', `--remote-debugging-port=${debugPort}`, `--user-data-dir=${profile}`, '--no-first-run', '--mute-audio', '--ignore-gpu-blocklist', '--enable-unsafe-swiftshader', 'about:blank'], { stdio: 'ignore' });
const stop = () => {
  chrome.kill('SIGKILL');
  try {
    rmSync(profile, { recursive: true, force: true, maxRetries: 3 });
  } catch {
    // Chrome still letting go of its profile: the system's temporary folder clears it in time.
  }
};
process.on('exit', stop);

async function connect() {
  for (let tries = 0; tries < 60; tries += 1) {
    try {
      return await (await fetch(`http://127.0.0.1:${debugPort}/json/new?about:blank`, { method: 'PUT' })).json();
    } catch {
      await new Promise((resolve) => setTimeout(resolve, 250));
    }
  }
  throw new Error(`no Chrome on port ${debugPort}`);
}

const target = await connect();
const socket = new WebSocket(target.webSocketDebuggerUrl);
await new Promise((resolve) => socket.addEventListener('open', resolve));
let nextId = 1;
const waiting = new Map();
socket.addEventListener('message', (event) => {
  const message = JSON.parse(event.data);
  if (message.id && waiting.has(message.id)) {
    waiting.get(message.id)(message);
    waiting.delete(message.id);
  }
  if (message.method === 'Runtime.exceptionThrown') console.error('page exception:', message.params.exceptionDetails.exception?.description);
});
const send = (method, params = {}) => new Promise((resolve) => {
  const id = nextId++;
  waiting.set(id, resolve);
  socket.send(JSON.stringify({ id, method, params }));
});
const evaluate = async (expression) => {
  const answer = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true, timeout: 600000 });
  const thrown = answer.result?.exceptionDetails ?? answer.error;
  if (thrown) throw new Error(thrown.exception?.description ?? JSON.stringify(thrown));
  return answer.result?.result?.value;
};

await send('Runtime.enable');
await send('Page.enable');
await send('Page.navigate', { url: `http://127.0.0.1:${port}/index.html` });
for (let waited = 0; waited < 60000; waited += 250) {
  await new Promise((resolve) => setTimeout(resolve, 250));
  if (await evaluate('Boolean(window.boxer && document.readyState === "complete")').catch(() => false)) break;
}
await evaluate('boxer.skipIntro(); true');

// In the page: the men to draw, in sheet order (the warriors first, so the card sheet's are the small sheet's first too),
// each with his print; the sheets as canvases; `__portraitDraw(from, to)` to draw some of them into their cells.
const count = await evaluate(`(async () => {
  const { CARDS, WARRIORS } = await import('/src/roster.js');
  const { ARMIES } = await import('/src/scenarios.js');
  const { pickableSets } = await import('/src/outfits.js');
  const { portraitPrint, rankModel } = await import('/src/portraits.js');
  const sizes = ${JSON.stringify(SIZES)};
  const men = [
    ...pickableSets().map((set) => ({ key: 'set:' + set.kind + '/' + set.key, inputs: boxer.setModel(set.kind, set.key) })),
  ];
  for (const man of men) man.print = portraitPrint(man.inputs);
  const sheets = {};
  for (const [size, { w, h, columns }] of Object.entries(sizes)) {
    const cells = men.length;
    const canvas = document.createElement('canvas');
    canvas.width = w * Math.min(columns, cells);
    canvas.height = h * Math.ceil(cells / columns);
    const context = canvas.getContext('2d');
    // The live portrait's own background behind any cell a man failed to draw in.
    context.fillStyle = '#1a1f2c';
    context.fillRect(0, 0, canvas.width, canvas.height);
    sheets[size] = { canvas, context, keys: [] };
  }
  /** A picture shrunk to w×h, covering it (cut to fit), in halves first so no pixel is skipped on the way down. */
  const shrink = (image, w, h) => {
    let from = image;
    let [fw, fh] = [image.width, image.height];
    while (fw / 2 >= w && fh / 2 >= h) {
      const half = document.createElement('canvas');
      half.width = Math.round(fw / 2);
      half.height = Math.round(fh / 2);
      const context = half.getContext('2d');
      context.imageSmoothingQuality = 'high';
      context.drawImage(from, 0, 0, half.width, half.height);
      [from, fw, fh] = [half, half.width, half.height];
    }
    const scale = Math.max(w / fw, h / fh);
    return { from, sx: (fw - w / scale) / 2, sy: (fh - h / scale) / 2, sw: w / scale, sh: h / scale };
  };
  window.__portraitMen = men;
  window.__portraitSheets = sheets;
  window.__portraitDraw = async (start, end) => {
    const done = [];
    for (const man of men.slice(start, end)) {
      let url;
      try {
        url = boxer.drawPortrait(man.inputs);
      } catch (error) {
        done.push(man.key + ': failed, ' + error.message);
        continue;
      }
      const image = new Image();
      await new Promise((loaded) => { image.onload = loaded; image.src = url; });
      for (const [size, { w, h, columns }] of Object.entries(sizes)) {
        if (size === 'card' && !man.card) continue;
        const sheet = sheets[size];
        const at = sheet.keys.push(man.key) - 1;
        const { from, sx, sy, sw, sh } = shrink(image, w, h);
        sheet.context.imageSmoothingQuality = 'high';
        sheet.context.drawImage(from, sx, sy, sw, sh, (at % columns) * w, Math.floor(at / columns) * h, w, h);
      }
      done.push(man.key);
    }
    return done;
  };
  return men.length;
})()`);

const failed = [];
const started = Date.now();
for (let start = 0; start < count; start += BATCH) {
  const done = await evaluate(`window.__portraitDraw(${start}, ${start + BATCH})`);
  failed.push(...done.filter((line) => line.includes(': failed')));
  console.log(`${Math.min(count, start + BATCH)}/${count} (${((Date.now() - started) / 1000).toFixed(0)} s) ${done.join(', ')}`);
}

// The sheets as WebP and the index: where each man lies, and his print (a man who failed to draw is left out of both).
const { sheets, prints } = await evaluate(`(() => {
  const sheets = Object.fromEntries(Object.entries(window.__portraitSheets).map(([size, { canvas, keys }]) => [size, { data: canvas.toDataURL('image/png').split(',')[1], width: canvas.width, height: canvas.height, keys }]));
  const drawn = new Set(window.__portraitSheets.sets.keys);
  const prints = Object.fromEntries(window.__portraitMen.filter((man) => drawn.has(man.key)).map((man) => [man.key, man.print]));
  return { sheets, prints };
})()`);
const index = {};
for (const [size, { w, h, columns }] of Object.entries(SIZES)) {
  const { data, width, height, keys } = sheets[size];
  const bytes = Buffer.from(data, 'base64');
  writeFileSync(`${OUT}/${size}.png`, bytes);
  index[size] = { file: `${size}.png`, w, h, columns, width, height, keys };
  console.log(`${size}.webp: ${keys.length} men, ${width}×${height}, ${(bytes.length / 1024).toFixed(1)} KB`);
}
index.prints = prints;
writeFileSync(`${OUT}/sets.json`, JSON.stringify(index.sets));
if (failed.length) console.log(`not drawn (left to be drawn live): ${failed.join('; ')}`);
socket.close();
process.exit(0);
