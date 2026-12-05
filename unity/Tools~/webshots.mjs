// The web reference for the flagship's A/B (slice F2): the page itself (index.html, the official look probe-lite) playing the
// flagship's fight, duel-field, and photographed from the flagship clip's own cameras.
//
// Usage: (a local server on the repository's root, e.g. on 8934)
//   node unity/Tools~/webshots.mjs --shots <shots.json> --out <dir> [--port 8934] [--debug 9334] [--look probe-lite]
//        [--size 1920x1080] [--edge <msedge.exe>] [--prefix web-] [--settle 150]
// <shots.json>: what ShowcaseClip.Record writes beside its stills (shots.json): [{ name, fight, eye: [x, y, z], aim: [x, y, z], fov }],
// Unity axes (the viewer mirrors three's z), `fight` the fight's seconds, `fov` vertical degrees. Writes <out>/<prefix><name>.png and
// <out>/web-shots.json (each shot's world time, the steps played, the two men's pelvis and the world's hash at that step), and
// <out>/mask-<name>.png: the men alone on magenta from the same camera (abmeasure.mjs --mask: the men against the ground behind them).
//
// How the page is made to play the flagship's fight. It starts its own headless Edge (Node 22's WebSocket, the DevTools protocol;
// nothing installed) and drives the page through its own test hooks:
// - The fight is the recorder's (Tools~/replay.mjs 'duel-field'): createWorld of the roster's plate knight (red) and Tosei samurai
//   (blue) as they stand (roster.js WARRIORS inputs, no preset under them), seed 7, place 'field', on a floor of 40 by 24 m. The page's
//   own fight() (main.js, the looks harness's) builds it: its preset is named as none (so its inputs are the roster's exactly), and the
//   field's floor in the page's table (props/arenasize.js PLACE_ARENAS.field, 45 by 30 m in the game) is set to the recorder's 40 by 24
//   for this page only, as the world and the place drawn are both made from it (no file is changed).
// - The looks harness (looksbench.js) stages it: Math.random seeded, the sandbox, fight(), the views built, `frames` exact steps of
//   1/60 s (the world stepped as the page steps it: sim.js stepSim, every man the fight AI's), frozen. A scene of its own is added to
//   its table (COMPARE_SCENES) for each moment.
// - The camera is held at the shot's eye and aim (boxer.eye), its lens the shot's; the page's own loop draws it `settle` frames (the
//   steel's mirror of the place is taken some frames after the place is lit), then the harness's capture() draws it at the size at a
//   pixel ratio of 1 and hands back the canvas (the HUD is not in it).
// The world's hash (sim.js worldHash) at each moment is written so it can be checked against the recorder's own run of the fight.

import { spawn } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const args = process.argv.slice(2);
const option = (name, fallback) => {
  const at = args.indexOf(`--${name}`);
  return at < 0 ? fallback : args[at + 1];
};
const shotsPath = option('shots', null);
const out = option('out', null);
if (!shotsPath || !out) throw new Error('webshots: --shots <shots.json> and --out <dir> are required');
const port = option('port', '8934');
const debugPort = option('debug', '9334');
const look = option('look', 'probe-lite');
const [width, height] = option('size', '1920x1080').split('x').map(Number);
const edgePath = option('edge', 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe');
const prefix = option('prefix', 'web-');
const settle = Number(option('settle', '150'));
const shots = JSON.parse(readFileSync(shotsPath, 'utf8'));
mkdirSync(out, { recursive: true });

const profile = mkdtempSync(join(tmpdir(), 'webshots-'));
const edge = spawn(edgePath, ['--headless=new', '--enable-automation', `--remote-debugging-port=${debugPort}`, `--user-data-dir=${profile}`, '--no-first-run', '--mute-audio',
  '--ignore-gpu-blocklist', '--enable-gpu', `--window-size=${width},${height}`, 'about:blank'], { stdio: 'ignore' });
const stop = () => {
  edge.kill('SIGKILL');
  try { rmSync(profile, { recursive: true, force: true, maxRetries: 3 }); } catch { /* Edge still letting go of its profile */ }
};
process.on('exit', stop);

async function connect() {
  for (let tries = 0; tries < 80; tries += 1) {
    try {
      return await (await fetch(`http://127.0.0.1:${debugPort}/json/new?about:blank`, { method: 'PUT' })).json();
    } catch {
      await new Promise((resolve) => setTimeout(resolve, 250));
    }
  }
  throw new Error(`no Edge on port ${debugPort}`);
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
  if (message.method === 'Runtime.exceptionThrown') console.error('page exception:', message.params.exceptionDetails.exception?.description ?? message.params.exceptionDetails.text);
  if (message.method === 'Runtime.consoleAPICalled' && (message.params.type === 'error' || message.params.type === 'warning')) {
    console.error(`page ${message.params.type}:`, message.params.args.map((arg) => arg.value ?? arg.description ?? '').join(' ').slice(0, 300));
  }
});
const send = (method, params = {}) => new Promise((resolve) => {
  const id = nextId++;
  waiting.set(id, resolve);
  socket.send(JSON.stringify({ id, method, params }));
});
const evaluate = async (expression) => {
  const answer = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true, timeout: 600000 });
  const thrown = answer.result?.exceptionDetails ?? answer.error;
  if (thrown) throw new Error(thrown.exception?.description ?? thrown.text ?? JSON.stringify(thrown));
  return answer.result?.result?.value;
};
const pause = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

await send('Runtime.enable');
await send('Page.enable');
await send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: false });
await send('Page.navigate', { url: `http://localhost:${port}/index.html?shoot&look=${look}` });
for (let waited = 0; ; waited += 250) {
  await pause(250);
  if (await evaluate('Boolean(window.boxer && window.__looks && document.readyState === "complete")').catch(() => false)) break;
  if (waited > 90000) throw new Error('the page never came up (boxer, __looks)');
}
// The photo faces' manifest (photoface.js), else the men are drawn with the painted faces.
for (let waited = 0; waited < 30000; waited += 250) {
  if (await evaluate('(window.__photoFaces?.stats?.().available ?? 0) > 0').catch(() => false)) break;
  await pause(250);
}
const about = await evaluate(`(async () => {
  await __looks.set(${JSON.stringify(look)});
  const gl = boxer.scene.renderer.getContext();
  const info = gl.getExtension('WEBGL_debug_renderer_info');
  return { look: __looks.current(), renderer: info ? gl.getParameter(info.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER), faces: window.__photoFaces?.stats?.() ?? null, url: location.href };
})()`);
console.log('page:', JSON.stringify(about));

// The fight's scene in the harness's table, and the recorder's floor for the field.
await evaluate(`(async () => {
  const { PLACE_ARENAS } = await import('/src/props/arenasize.js');
  PLACE_ARENAS.field = { halfX: 40, halfZ: 24 };
  const { COMPARE_SCENES } = await import('/src/looksbench.js');
  const { WARRIORS } = await import('/src/roster.js');
  const inputs = (key) => structuredClone(WARRIORS.find((warrior) => warrior.key === key).inputs);
  window.__duelField = (frames, fov) => {
    COMPARE_SCENES['duel-field'] = {
      about: 'The flagship fight (replay.mjs duel-field): the plate knight against the Tosei samurai, seed 7, on the field (40 by 24 m).',
      place: 'field', seed: 7, frames,
      red: [{ preset: '(none: the roster inputs)', ...inputs('plate') }],
      blue: [{ preset: '(none: the roster inputs)', ...inputs('tosei') }],
      camera: { focus: { at: [0, 0], height: 1 }, yaw: 0, pitch: 0, distance: 6, fov },
    };
    return 'duel-field';
  };
  return true;
})()`);

const done = [];
for (const shot of shots) {
  const frames = Math.round(shot.fight * 60);
  // Unity's axes to three's: z mirrored.
  const eye = [shot.eye[0], shot.eye[1], -shot.eye[2]];
  const aim = [shot.aim[0], shot.aim[1], -shot.aim[2]];
  const staged = await evaluate(`(async () => {
    const scene = await __looks.stage(window.__duelField(${frames}, ${shot.fov}));
    boxer.finishSkins();
    boxer.eye(${JSON.stringify(eye)}, ${JSON.stringify(aim)});
    const { worldHash } = await import('/src/sim.js');
    const { P } = await import('/src/body.js');
    const world = boxer.state.world;
    const pelvis = world.fighters.map((fighter) => [0, 1, 2].map((axis) => +fighter.x[P.pelvis * 3 + axis].toFixed(4)));
    return { ...scene, steps: Math.round(world.time * 60), hash: worldHash(world), pelvis, names: world.fighters.map((fighter) => fighter.body.inputs.name), arena: [world.arena.halfX, world.arena.halfZ] };
  })()`);
  // The page's own loop draws the held camera a while (the steel's mirror of the place, the skins swapped in).
  await evaluate('boxer.state.paused = true; true');
  for (let frame = 0; frame < settle; frame += 30) await pause(500);
  // (the faces' photographs in, the skins swapped in)
  for (let waited = 0; waited < 20000; waited += 250) {
    if (await evaluate('boxer.finishSkins(), (window.__photoFaces?.stats?.().pending ?? 0) === 0').catch(() => false)) break;
    await pause(250);
  }
  await pause(500);
  const pictures = await evaluate(`(async () => {
    const camera = boxer.scene.camera;
    camera.position.set(...${JSON.stringify(eye)});
    camera.lookAt(...${JSON.stringify(aim)});
    camera.fov = ${shot.fov};
    camera.updateProjectionMatrix();
    const shot = await __looks.capture('x', { width: ${width}, height: ${height}, save: false });
    // The mask: the men alone (their groups and what their arms hold) on pure magenta, everything else hidden for one draw, nothing lit
    // differently (abmeasure.mjs reads it: the same pixels measured in both pictures).
    const scene = boxer.scene.scene;
    const keep = new Set();
    const hold = (object) => { if (object?.isObject3D) keep.add(object); };
    const look = (value, depth) => {
      if (!value || depth > 2) return;
      if (value.isObject3D) return hold(value);
      if (Array.isArray(value)) value.forEach((item) => look(item, depth + 1));
      else if (typeof value === 'object') Object.values(value).forEach((item) => look(item, depth + 1));
    };
    for (const view of boxer.state.views) { hold(view.group); look(view.arms, 0); }
    const onPath = new Set();
    for (const object of keep) for (let up = object; up; up = up.parent) onPath.add(up);
    const hidden = [];
    const walk = (object) => {
      for (const child of object.children) {
        if (keep.has(child)) continue;
        if (onPath.has(child)) walk(child);
        else if (child.visible) { hidden.push(child); child.visible = false; }
      }
    };
    walk(scene);
    const background = scene.background, renderer = boxer.scene.renderer;
    const clear = renderer.getClearColor(new THREE.Color()), clearAlpha = renderer.getClearAlpha();
    scene.background = new THREE.Color(0xff00ff);
    renderer.setClearColor(0xff00ff, 1);
    const fog = scene.fog;
    scene.fog = null;
    let mask = null;
    try {
      mask = (await __looks.capture('x', { width: ${width}, height: ${height}, save: false })).dataUrl;
    } finally {
      scene.fog = fog;
      scene.background = background;
      renderer.setClearColor(clear, clearAlpha);
      for (const object of hidden) object.visible = true;
    }
    return { picture: shot.dataUrl, mask };
  })()`);
  const file = join(out, `${prefix}${shot.name}.png`);
  writeFileSync(file, Buffer.from(pictures.picture.slice(pictures.picture.indexOf(',') + 1), 'base64'));
  if (pictures.mask) writeFileSync(join(out, `mask-${shot.name}.png`), Buffer.from(pictures.mask.slice(pictures.mask.indexOf(',') + 1), 'base64'));
  const record = { name: shot.name, fight: shot.fight, steps: staged.steps, simTime: staged.simTime, hash: staged.hash, pelvis: staged.pelvis, names: staged.names, arena: staged.arena, eye, aim, fov: shot.fov, file };
  done.push(record);
  console.log(JSON.stringify(record));
}
writeFileSync(join(out, 'web-shots.json'), JSON.stringify({ page: about, shots: done }, null, 1));
socket.close();
process.exit(0);
