// The golden of slice LS3's camera spring arm (unity/Assets/Hacs/Viewer/Live/CameraArm.cs): the page's own src/cameraarm.js (createArm, roomWorld, joinWorlds)
// and src/occluders.js (createVoxels) run on scripted runs of frames. Node 22, no change to src/.
//
//   node unity/Tools~/golden/cameraarm.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/cameraarm.json
//   node unity/Tools~/golden/cameraarm.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// The runs (closed-form motion and a seeded generator for the frame times; no Math.random):
//   open     no scenery (an empty grid): the wanted camera passes through, and a few frames with no subject (the target is the subject);
//   none     no world at all (the arm returns the wanted camera);
//   posts    a ring of trees and some by the man's way: the arm pulls in at a trunk and lets out, the wanted camera sweeping a full turn;
//   walls    a corridor of two walls under a low roof with a dead end: chooseWay turns, flattens and lifts the view; `free` held for a while;
//   reset    the posts again with a reset (and one on the next frame too) mid-run;
//   oval     the Colosseum's oval (roomWorld, rx 40 rz 30) with a pillar, joined with a slab: the world can say `free` (the blocked sight line's spring), `free` flag both ways;
//   ovalposts the oval joined with posts (which cannot say `free`: joinWorlds has none).
// Each frame is 12 doubles in (target[3], subject[3] (NaN: none), yaw, pitch, distance, dt, free, reset) and 7 out (position[3], yaw, pitch, distance, pulled),
// as base64 Float64 (little-endian); every STATE_EVERY frames the arm's state too (10 doubles and its key). The grid's own queries (reach, touches) are
// listed under `grids`.

import { join } from 'node:path';
import { root, load } from './run.mjs';
import { writeGeneratedFile } from '../genfile.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'cameraarm.json');
const { createArm, roomWorld, joinWorlds } = await load('src/cameraarm.js');
const { createVoxels } = await load('src/occluders.js');

const b64 = (values) => Buffer.from(Float64Array.from(values).buffer).toString('base64');
const FRAME_IN = 12;
const FRAME_OUT = 7;
const STATE_EVERY = 40;
const NONE = NaN;

function mulberry(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

// ---- the worlds: a list of parts, as the C# test rebuilds them
// { type: 'grid', posts: [x, z, r, low, high ...], tris: [9 numbers ...] } | { type: 'ellipse', p: [rx, rz, margin, pillars (x, z, r) ...] } | { type: 'slab', p: [low, high] }

const grid = (posts = [], tris = []) => ({ type: 'grid', posts, tris });
const ellipse = (rx, rz, pillars = []) => ({ type: 'ellipse', p: [rx, rz, 0.4, ...pillars] });
const slab = (low, high) => ({ type: 'slab', p: [low, high] });

/** A rectangle of two triangles from a corner and two edge vectors. */
function rect(out, a, u, v) {
  const b = [a[0] + u[0], a[1] + u[1], a[2] + u[2]];
  const c = [a[0] + u[0] + v[0], a[1] + u[1] + v[1], a[2] + u[2] + v[2]];
  const d = [a[0] + v[0], a[1] + v[1], a[2] + v[2]];
  out.push(...a, ...b, ...c, ...a, ...c, ...d);
}

function buildGrid(part) {
  const voxels = createVoxels();
  for (let i = 0; i < part.posts.length; i += 5) voxels.addPost(...part.posts.slice(i, i + 5));
  for (let i = 0; i < part.tris.length; i += 9) voxels.addTriangle(...part.tris.slice(i, i + 9));
  return voxels;
}

function buildPart(part) {
  if (part.type === 'grid') return buildGrid(part);
  if (part.type === 'slab') return roomWorld((x, z, y) => y > part.p[0] && y < part.p[1]);
  const [rx, rz, margin, ...pillars] = part.p;
  return roomWorld((x, z, y) => {
    if ((x / (rx - margin)) * (x / (rx - margin)) + (z / (rz - margin)) * (z / (rz - margin)) >= 1) return false;
    for (let i = 0; i < pillars.length; i += 3) if ((x - pillars[i]) * (x - pillars[i]) + (z - pillars[i + 1]) * (z - pillars[i + 1]) < pillars[i + 2] * pillars[i + 2]) return false;
    return true;
  });
}

/** The world of a part list: none for no parts, the one part itself, or joinWorlds of them in order. */
function buildWorld(parts) {
  if (parts.length === 0) return undefined;
  const built = parts.map(buildPart);
  return built.length === 1 ? built[0] : joinWorlds(...built);
}

const describePart = (part) => (part.type === 'grid' ? { type: 'grid', posts: b64(part.posts), tris: b64(part.tris), p: '' } : { type: part.type, posts: '', tris: '', p: b64(part.p) });

// ---- the runs

const STATE_KEYS = ['deficit', 'deficitV', 'yaw', 'pitch', 'yawV', 'pitchV', 'wanted', 'slack', 'kept', 'blocked'];

/** A run: `make(i, rnd)` → { me, lag, yaw, pitch, distance, dt?, free?, reset?, noSubject? }. */
function run(name, { frames, seed, parts, make }) {
  const rnd = mulberry(seed);
  const world = buildWorld(parts);
  const arm = createArm();
  const inputs = [];
  const outputs = [];
  const states = [];
  const keys = [];
  let pulled = 0;
  let turned = 0;
  let blockedFrames = 0;
  for (let i = 0; i < frames; i += 1) {
    const f = make(i, rnd);
    const dt = f.dt ?? 1 / 90 + rnd() * (1 / 40);
    const target = f.target;
    const subject = f.noSubject ? undefined : f.me;
    if (f.reset) arm.reset();
    const out = arm.solve({ target, subject, yaw: f.yaw, pitch: f.pitch, distance: f.distance }, world, dt, { free: Boolean(f.free) });
    inputs.push(...target, ...(subject ?? [NONE, NONE, NONE]), f.yaw, f.pitch, f.distance, dt, f.free ? 1 : 0, f.reset ? 1 : 0);
    outputs.push(...out.position, out.yaw, out.pitch, out.distance, out.pulled);
    if (out.pulled > 1e-3) pulled += 1;
    if (arm.state.key !== '0:0') turned += 1;
    if (arm.state.blocked > 0) blockedFrames += 1;
    if (i % STATE_EVERY === STATE_EVERY - 1) {
      states.push(...STATE_KEYS.map((k) => arm.state[k]));
      keys.push(arm.state.key);
    }
  }
  if (inputs.length !== frames * FRAME_IN) throw new Error(`cameraarm golden: ${name} has ${inputs.length / frames} doubles a frame`);
  console.log(`  ${name}: ${frames} frames, ${pulled} pulled, ${turned} on another way, ${blockedFrames} blocked`);
  return { name, frames, world: parts.map(describePart), inputs: b64(inputs), outputs: b64(outputs), states: b64(states), keys };
}

/** The look point lags the man: his place a moment ago, a little higher. */
const lagged = (at, lag = 0.25) => at(-lag);

const RUNS = [];

// open: a man on a circle, the wanted camera behind and swinging, the distance breathing
{
  const at = (t) => [5 * Math.cos(0.5 * t), 1.25, 5 * Math.sin(0.5 * t)];
  RUNS.push(run('open', {
    frames: 360, seed: 3, parts: [grid()],
    make: (i) => {
      const t = i / 60;
      const me = at(t);
      const behind = lagged((d) => at(t + d));
      return { me, target: [behind[0], behind[1] + 0.2, behind[2]], yaw: 0.5 * t + Math.PI + 0.4 * Math.sin(t), pitch: 0.26 + 0.1 * Math.sin(0.7 * t), distance: 4.2 + 1.5 * Math.sin(0.02 * i), dt: 1 / 60, noSubject: i >= 100 && i < 140 };
    },
  }));
}

// none: no world
{
  RUNS.push(run('none', {
    frames: 40, seed: 4, parts: [],
    make: (i) => ({ me: [i * 0.05, 1.25, 0], target: [i * 0.05 - 0.1, 1.45, 0], yaw: 2 + i * 0.01, pitch: 0.3, distance: i < 30 ? 4.2 : 0 }),
  }));
}

// the trees: a ring at 9 m and some by the man's way
function treePosts(rnd) {
  const posts = [];
  for (let k = 0; k < 24; k += 1) {
    const a = (k / 24) * Math.PI * 2 + 0.1;
    posts.push(9 * Math.cos(a), 9 * Math.sin(a), 0.35 + 0.1 * rnd(), 0, 8 + 4 * rnd());
  }
  for (const [x, z] of [[2.5, 1.9], [5.5, -2.3], [-3, 2.6]]) posts.push(x, z, 0.4 + 0.1 * rnd(), 0, 9);
  return posts;
}

function postsRun(name, seed, reset) {
  const rnd = mulberry(seed * 7 + 1);
  const posts = treePosts(rnd);
  const at = (t) => [-6 + 0.9 * t, 1.25, 0.3 * Math.sin(0.8 * t)];
  return run(name, {
    frames: 420, seed, parts: [grid(posts)],
    make: (i) => {
      const t = i / 60;
      const me = at(t);
      const behind = lagged((d) => at(t + d), 0.3);
      return { me, target: [behind[0], behind[1] + 0.2, behind[2]], yaw: 1.2 + 0.0152 * i, pitch: 0.26 + 0.05 * Math.sin(1.3 * t), distance: 4.2, dt: i % 97 === 0 ? 0.13 : i % 53 === 0 ? 0 : undefined, reset: reset && (i === 150 || i === 151) };
    },
  });
}
RUNS.push(postsRun('posts', 5, false));

// walls: a corridor of two walls (z = +-1.6) under a roof (y = 3.2) from x = 0, a dead end at x = 18
{
  const tris = [];
  rect(tris, [-20, 0, 1.6], [40, 0, 0], [0, 3.2, 0]);
  rect(tris, [-20, 0, -1.6], [40, 0, 0], [0, 3.2, 0]);
  rect(tris, [0, 3.2, -1.6], [20, 0, 0], [0, 0, 3.2]);
  rect(tris, [18, 0, -1.6], [0, 0, 3.2], [0, 3.2, 0]);
  const at = (t) => [-8 + 1.1 * t, 1.25, 0.25 * Math.sin(0.9 * t)];
  RUNS.push(run('walls', {
    frames: 480, seed: 6, parts: [grid([], tris)],
    make: (i) => {
      const t = i / 60;
      const me = at(t);
      const behind = lagged((d) => at(t + d), 0.3);
      // the wanted camera: across the corridor, then behind him, then the player's hand on the view
      const yaw = i < 160 ? Math.PI / 2 : i < 300 ? Math.PI / 2 + (i - 160) * 0.0225 : Math.PI + 0.3 * Math.sin(t);
      return { me, target: [behind[0], behind[1] + 0.2, behind[2]], yaw, pitch: 0.26, distance: 4.2 + (i > 380 ? 1.2 : 0), dt: 1 / 60, free: i >= 330 && i < 380 };
    },
  }));
}

// reset: the trees with a reset in the middle
RUNS.push(postsRun('reset', 9, true));

// oval: the Colosseum's oval and a pillar in it, joined with a slab: free is the world's to say
{
  const pillars = [18.2, 20.9, 1.2, -1, 24.5, 1.2];
  const at = (t) => {
    const a = 0.4 + 0.3 * t;
    return [38 * Math.cos(a), 1.25, 28 * Math.sin(a)];
  };
  RUNS.push(run('oval', {
    frames: 420, seed: 8, parts: [ellipse(40, 30, pillars), slab(-0.2, 14)],
    make: (i) => {
      const t = i / 60;
      const me = at(t);
      const behind = lagged((d) => at(t + d), 0.3);
      return { me, target: [behind[0], behind[1] + 0.2, behind[2]], yaw: 0.4 + 0.3 * t + Math.PI * Math.min(1, Math.max(0, (i - 200) / 100)), pitch: 0.3 + (i > 300 ? 0.5 : 0), distance: 4.2 + 2 * Math.sin(0.03 * i), dt: 1 / 60, free: (i >= 120 && i < 170) || (i >= 330 && i < 360) };
    },
  }));
}

// ovalposts: the oval joined with posts (no free)
{
  const rnd = mulberry(77);
  const posts = [];
  for (let k = 0; k < 30; k += 1) posts.push(34 * Math.cos(k * 0.21), 24 * Math.sin(k * 0.21), 0.5 + 0.2 * rnd(), 0, 6);
  const at = (t) => [-33 + 0.9 * t, 1.25, 12 * Math.sin(0.25 * t)];
  RUNS.push(run('ovalposts', {
    frames: 330, seed: 10, parts: [ellipse(40, 30), grid(posts)],
    make: (i) => {
      const t = i / 60;
      const me = at(t);
      const behind = lagged((d) => at(t + d), 0.3);
      return { me, target: [behind[0], behind[1] + 0.2, behind[2]], yaw: 2.9 - 0.011 * i, pitch: 0.26, distance: 4.5, free: i >= 200 && i < 230 };
    },
  }));
}

// ---- the grid's own queries: reach and touches against posts and triangles
const GRIDS = [];
{
  const rnd = mulberry(2024);
  const posts = treePosts(mulberry(36));
  const tris = [];
  rect(tris, [-6, 0, 3], [12, 0, 0], [0, 3.2, 0]);
  rect(tris, [-6, 0, -3], [12, 0, 0], [0, 3.2, 0]);
  rect(tris, [-6, 3.2, -3], [12, 0, 0], [0, 0, 6]);
  rect(tris, [6, 0, -3], [0, 0, 6], [0, 3.2, 0]);
  // a slanted roof and a tiny triangle and a degenerate one (no area)
  tris.push(10, 0, 10, 14, 3, 10, 12, 2, 14, 0.1, 0.1, 0.1, 0.2, 0.1, 0.1, 0.1, 0.2, 0.1, 1, 1, 1, 2, 2, 2, 3, 3, 3);
  for (const part of [grid(posts), grid([], tris), grid(posts, tris)]) {
    const voxels = buildGrid(part);
    const reach = [];
    const touch = [];
    for (let q = 0; q < 400; q += 1) {
      const from = [rnd() * 24 - 12, rnd() * 3, rnd() * 24 - 12];
      const yaw = rnd() * 6.283;
      const pitch = rnd() * 1.2 - 0.4;
      const dir = [Math.cos(pitch) * Math.cos(yaw), Math.sin(pitch), Math.cos(pitch) * Math.sin(yaw)];
      const length = q % 11 === 0 ? 0.3 : 1 + rnd() * 9;
      const radius = [0.3, 0.42, 0.58][q % 3];
      reach.push(...from, ...dir, length, radius, voxels.reach(from, dir, length, radius));
    }
    for (let q = 0; q < 600; q += 1) {
      const x = rnd() * 24 - 12;
      const y = rnd() * 5 - 0.5;
      const z = rnd() * 24 - 12;
      const radius = [0.12, 0.3, 0.42, 0.58][q % 4];
      touch.push(x, y, z, radius, voxels.touches(x, y, z, radius) ? 1 : 0);
    }
    const hits = touch.filter((v, k) => k % 5 === 4 && v === 1).length;
    console.log(`  grid ${GRIDS.length}: ${voxels.occupied} voxels, ${voxels.posts} posts, ${hits} of 600 touches`);
    GRIDS.push({ world: describePart(part), occupied: voxels.occupied, posts: voxels.posts, reach: b64(reach), touches: b64(touch) });
  }
}

const golden = { frameIn: FRAME_IN, frameOut: FRAME_OUT, stateEvery: STATE_EVERY, stateKeys: STATE_KEYS, runs: RUNS, grids: GRIDS };
const text = `${JSON.stringify(golden, null, 1)}\n`;
const ok = writeGeneratedFile(OUT, text, { generator: 'golden/cameraarm.mjs', label: 'cameraarm.json' });
if (!ok) process.exit(1);
console.log(`cameraarm.json: ${RUNS.map((r) => `${r.name} ${r.frames}`).join(', ')} frames; ${GRIDS.length} grids (${text.length} bytes)`);
