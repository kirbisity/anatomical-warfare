// The live sidecar's headless driver and proof (slice LS1): runs livesim.mjs as Unity will (a child process, packets on its stdio, one tick in
// flight) and checks what comes back. Node 22, no change to src/.
//
//   node unity/Tools~/live/live-check.mjs                   the proofs (exit 1 if one fails), then the duel's bench
//   node unity/Tools~/live/live-check.mjs --seed 5          the random tick sizes drawn from another seed
//   node unity/Tools~/live/live-check.mjs --battle          and a bench of Sekigahara's battle (Battle Mode's setup: 69 men and the horse)
//   node unity/Tools~/live/live-check.mjs --out <dir>       where the stream and the recordings are kept (default: the OS temp dir)
//   node unity/Tools~/live/live-check.mjs --make-session    write the key session (proof 4) to sessions/knight-closes.json, its ticks and its hashes
//   node unity/Tools~/live/live-check.mjs --session <file>  only fight a session file again (sessions/*.json, or one a Unity play run logged):
//                                                           its ticks sent as they were, its recording's hashes against the file's "expect"
//
// The proofs:
//   1. watch: duel-sengoku watched live (nobody played) with tick sizes drawn at random from 0.004 to 0.1 s. The packets put together again
//      (header, table entries, frames, events) make an HRPL file that is byte for byte unity/Assets/Hacs/Viewer/Replays/duel-sengoku.bytes
//      (its first 901 frames: the replay's), gzip and all, and the wounds packets a WNDS file byte for byte its wounds file; the bout's own
//      recording has the world's hash 7bb1a04c at step 900; and the recording fought again headless (tools/replay.js: sim.js
//      replayRecording, in a process of its own) parts nowhere.
//   2. play: the knight played (command.player 0) for 12 s by a script of keys, camera views, orders and actions, as the page's keys make
//      them (main.js, control.js), at random tick sizes; its recording, as it came over the pipe, fought again headless parts nowhere, and
//      ends at the hash the last status gave.
//   3. the sidecar exits when its stdin ends.
//   4. keys (slice LS4): the knight played by the page's own keys, raw (the keys form of a tick: { keys: [{ key, down, t }], view }; pad.mjs makes
//      them into the command, the orders and the actions as main.js and touch.js do), behind the page's own follow camera (src/followcam.js, fed
//      with each tick's player packet, its view sent with the next tick): he walks in on W, locks on with Tab, guards on T held, strikes with
//      J K U L M, steps out on E, taps T, runs on Shift, circles on A. Its recording fought again headless parts nowhere and ends at the hash
//      the last status gave; W walked him the way the camera looked; and the session's ticks (sessions/knight-closes.json, what LS4's Unity test
//      feeds through the Unity path) give again the hashes the file holds.

import { execFileSync, spawn } from 'node:child_process';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync, gzipSync } from 'node:zlib';
import { EVENT_BYTES, IMPACT_BYTES } from '../hrpl.mjs';
import { Cursor, IN, OUT, packetReader, TABLE, textOf, textPacket, tickPacket, Writer, FRAME_FLAG, STATUS_FLAG, WINNER, PLAYER_FLAG } from './protocol.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..', '..');
const REPLAY = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Replays', 'duel-sengoku.bytes');
const WOUNDS = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Showcase', 'Fx', 'Blood', 'Wounds', 'duel-sengoku.wounds.bytes');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};
const SEED = Number(argument('--seed') ?? 1);
const OUT_DIR = resolve(argument('--out') ?? join(tmpdir(), 'hacs-live-check'));
mkdirSync(OUT_DIR, { recursive: true });
/** The replay's frames: its 900 steps and the world as made. */
const REPLAY_FRAMES = 901;
const REPLAY_HASH = '7bb1a04c';
const SESSION = join(HERE, 'sessions', 'knight-closes.json');

/** mulberry32: the tick sizes' draw. */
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

const quantile = (values, q) => {
  if (!values.length) return NaN;
  const sorted = [...values].sort((a, b) => a - b);
  return sorted[Math.min(sorted.length - 1, Math.floor(q * sorted.length))];
};
const fixed = (value, digits = 2) => (Number.isFinite(value) ? value.toFixed(digits) : String(value));

// ---- The sidecar, driven -------------------------------------------------------------------------------------------------------------

class Sidecar {
  constructor(flags = []) {
    this.child = spawn(process.execPath, [join(HERE, 'livesim.mjs'), ...flags], { stdio: ['pipe', 'pipe', 'inherit'] });
    this.queue = [];
    this.waiting = null;
    this.bytesIn = 0;
    this.exited = new Promise((done) => this.child.on('exit', (code, signal) => done({ code, signal })));
    const reader = packetReader((kind, payload) => {
      this.queue.push({ kind, payload: payload.slice(), size: payload.length + 5 });
      this.wake();
    });
    this.child.stdout.on('data', (chunk) => { this.bytesIn += chunk.length; reader.push(chunk); });
    this.child.on('exit', () => this.wake());
  }
  wake() {
    const waiting = this.waiting;
    this.waiting = null;
    waiting?.();
  }
  /** The next packet (waits for it). */
  async next() {
    while (!this.queue.length) {
      if (this.child.exitCode !== null) throw new Error(`live-check: the sidecar exited (${this.child.exitCode})`);
      await new Promise((done) => { this.waiting = done; });
    }
    return this.queue.shift();
  }
  /** Send `bytes`, then gather every packet until one of `until`'s kind (included). An error packet throws. */
  async ask(bytes, until) {
    this.child.stdin.write(Buffer.from(bytes));
    const got = [];
    for (;;) {
      const packet = await this.next();
      if (packet.kind === OUT.error) throw new Error(`live-check: the sidecar said:\n${textOf(packet.payload)}`);
      got.push(packet);
      if (packet.kind === until) return got;
    }
  }
}

const writer = new Writer(1 << 12);
const startBytes = (request) => { writer.reset(); textPacket(writer, IN.start, JSON.stringify(request)); return writer.done().slice(); };
const tickBytes = (tick) => { writer.reset(); tickPacket(writer, tick); return writer.done().slice(); };
const stopBytes = () => { writer.reset(); const at = writer.at; writer.u32(1); writer.u8(IN.stop); return writer.done().slice(at); };

// ---- A bout's packets, kept and put together again ---------------------------------------------------------------------------------

function readStatus(payload) {
  const c = new Cursor(payload);
  const s = { frames: c.u32(), steps: c.u16(), flags: c.u8(), since: c.f32(), ms: c.f32(), simMs: c.f32(), recMs: c.f32(), rss: c.f32(), time: c.f64(), hash: c.u32().toString(16).padStart(8, '0'), winner: c.u8(), how: c.str(), verdictSince: c.f64(), lock: c.i16(), men: [] };
  for (let n = c.u16(), i = 0; i < n; i += 1) s.men.push({ state: c.u8(), flags: c.u8(), knockdowns: c.u8(), health: c.f32(), healthDue: c.f32(), stamina: c.f32(), brain: c.f32(), blood: c.f32(), fear: c.f32(), adrenaline: c.f32(), confidence: c.f32(), handSpeed: c.f32() });
  if (c.left) throw new Error(`live-check: ${c.left} bytes past a status`);
  return s;
}

/** A player packet (PROTOCOL.md 0x8a): the man played, for the follow camera and the HUD. */
function readPlayer(payload) {
  const c = new Cursor(payload);
  const p = { id: c.u16(), flags: c.u8(), more: c.u8(), me: [c.f64(), c.f64(), c.f64()], facing: c.f64(), velocity: [c.f64(), c.f64()], intent: [c.f64(), c.f64()], foe: [c.f64(), c.f64(), c.f64()], action: c.str() };
  if (c.left) throw new Error(`live-check: ${c.left} bytes past a player packet`);
  return p;
}

/** Where a WNDS event record ends (hrpl.mjs writeWoundEvent), the cursor at its start; returns its frame. */
function skipWoundEvent(c) {
  const frame = c.u32();
  const kind = c.str();
  c.at += 2 + 2 + 24;
  c.u8();
  c.str();
  c.at += 7 * 8;
  const vectors = c.u8();
  for (const bit of [1, 2, 4]) if (vectors & bit) c.at += 24;
  if (kind === 'severed') { c.str(); c.str(); c.at += 2; }
  return frame;
}

class Capture {
  constructor() {
    this.ready = null;
    this.header = null;
    this.tables = [[], [], [], []];
    this.frames = [];
    this.events = [];
    this.statuses = [];
    this.recording = null;
    this.players = [];
    this.wounds = { ml: null, lost: [], events: [], pieces: new Map(), at: [] };
    this.bytes = 0;
    this.stream = [];
  }
  /** The packets as they came (framing and all): the stream LS2's reader is tested on. */
  streamBytes() {
    return Buffer.concat(this.stream);
  }
  take(packets) {
    for (const { kind, payload, size } of packets) {
      this.bytes += size;
      const head = Buffer.alloc(5);
      head.writeUInt32LE(payload.length + 1, 0);
      head[4] = kind;
      this.stream.push(head, Buffer.from(payload));
      const c = new Cursor(payload);
      if (kind === OUT.ready) this.ready = { bout: c.u32(), hash: c.u32().toString(16).padStart(8, '0'), fighters: c.u16(), step: c.f64() };
      else if (kind === OUT.header) this.header = { tablesAt: c.u32(), bytes: c.rest() };
      else if (kind === OUT.table) {
        const table = c.u8();
        const index = c.u16();
        const frame = c.u32();
        const list = this.tables[table];
        if (index !== list.length + (table === TABLE.text ? 1 : 0)) throw new Error(`live-check: table ${table} entry ${index} out of order`);
        list.push({ frame, bytes: c.rest() });
      } else if (kind === OUT.frame) {
        const frame = c.u32();
        const flags = c.u8();
        if (frame !== this.frames.length) throw new Error(`live-check: frame ${frame} after ${this.frames.length - 1}`);
        this.frames.push({ flags, bytes: c.rest() });
      } else if (kind === OUT.events) {
        const n = c.u16();
        const records = [];
        for (let i = 0; i < n; i += 1) records.push({ frame: new Cursor(payload, c.at).u32(), bytes: c.take(EVENT_BYTES) });
        for (const record of records) { record.impact = c.take(IMPACT_BYTES); this.events.push(record); }
        if (c.left) throw new Error('live-check: bytes past an events packet');
      } else if (kind === OUT.wounds) this.takeWounds(c);
      else if (kind === OUT.status) this.statuses.push(readStatus(payload));
      else if (kind === OUT.player) this.players.push(readPlayer(payload));
      else if (kind === OUT.banner) this.banner = JSON.parse(textOf(payload));
      else if (kind === OUT.recording) this.recording = textOf(payload);
    }
  }
  takeWounds(c) {
    const w = this.wounds;
    const frame = c.u32();
    const flags = c.u8();
    if (flags & 1) {
      w.ml = [];
      for (let n = c.u16(), i = 0; i < n; i += 1) w.ml.push(c.f64());
      w.lost = w.ml.map(() => []);
    }
    for (let n = c.u16(), i = 0; i < n; i += 1) { const index = c.u16(); w.lost[index].push({ frame, value: c.f64() }); }
    for (let n = c.u16(), i = 0; i < n; i += 1) {
      const from = c.at;
      const at = skipWoundEvent(c);
      w.events.push({ frame: at, bytes: c.bytes.subarray(from, c.at) });
    }
    for (let n = c.u16(), i = 0; i < n; i += 1) {
      const fresh = c.u8();
      let id;
      if (fresh) {
        const from = c.at;
        id = c.u16();
        c.u16(); c.str(); c.str(); c.at += 8 + 24;
        w.pieces.set(id, { first: frame, static: c.bytes.subarray(from, c.at), rows: [] });
      } else id = c.u16();
      w.pieces.get(id).rows.push({ frame, bytes: c.take(56) });
    }
    if (c.left) throw new Error('live-check: bytes past a wounds packet');
  }

  /** The header's key (after "HRPL", the version, the step rate, the stride, the frames, the quantum and the title). */
  get key() {
    const c = new Cursor(this.header.bytes, 22);
    c.str();
    return c.str();
  }

  /** The HRPL file of the bout's first `frames` frames, as replay.mjs writes it (raw, before gzip). */
  hrpl(frames) {
    const { tablesAt, bytes } = this.header;
    const out = new Writer(1 << 20);
    out.bytes(bytes.subarray(0, tablesAt));
    out.view.setUint32(14, frames, true);
    const upTo = (list) => list.filter((entry) => entry.frame < frames);
    for (const table of [TABLE.weapon, TABLE.shield]) {
      const list = upTo(this.tables[table]);
      out.u8(list.length);
      for (const entry of list) out.bytes(entry.bytes);
    }
    out.bytes(bytes.subarray(tablesAt + 2));
    for (let frame = 0; frame < frames; frame += 1) {
      const f = this.frames[frame];
      if (!f) throw new Error(`live-check: no frame ${frame}`);
      if (frame && f.flags & FRAME_FLAG.keyframe) throw new Error(`live-check: frame ${frame} is a keyframe (no HRPL file holds one past frame 0)`);
      out.bytes(f.bytes);
    }
    const events = upTo(this.events);
    out.u32(events.length);
    for (const event of events) out.bytes(event.bytes);
    const kinds = upTo(this.tables[TABLE.kind]);
    out.u8(kinds.length);
    for (const entry of kinds) out.bytes(entry.bytes);
    const texts = upTo(this.tables[TABLE.text]);
    out.u16(texts.length + 1);
    out.u8(0);
    for (const entry of texts) out.bytes(entry.bytes);
    for (const event of events) out.bytes(event.impact);
    return out.done();
  }

  /** The WNDS file of the bout's first `frames` frames, as woundrecord.mjs writes it (raw, before gzip). */
  wnds(key, frames) {
    const w = this.wounds;
    const out = new Writer(1 << 16);
    out.latin1('WNDS');
    out.u16(1);
    out.str(key);
    out.u32(frames);
    out.u16(w.ml.length);
    w.ml.forEach((ml, index) => {
      out.f64(ml);
      const values = new Float64Array(frames);
      let value = 0;
      let next = 0;
      const changes = w.lost[index];
      for (let frame = 0; frame < frames; frame += 1) {
        while (next < changes.length && changes[next].frame === frame) value = changes[next++].value;
        values[frame] = value;
      }
      const bleeds = values.some((v) => v !== 0);
      out.u8(bleeds ? 1 : 0);
      if (bleeds) for (const v of values) out.f64(v);
    });
    const events = w.events.filter((event) => event.frame < frames);
    out.u32(events.length);
    for (const event of events) out.bytes(event.bytes);
    const pieces = [...w.pieces.values()].filter((piece) => piece.first < frames);
    out.u16(pieces.length);
    for (const piece of pieces) {
      out.bytes(piece.static);
      out.u32(piece.first);
      const rows = piece.rows.filter((row) => row.frame < frames);
      out.u32(rows.length);
      for (const row of rows) out.bytes(row.bytes);
    }
    return out.done();
  }

  /** The world's hash after step `step` in the bout's recording (its { h } entries), or null. */
  hashAt(step) {
    const recording = JSON.parse(this.recording);
    let steps = 0;
    for (const entry of recording.stream) {
      if (entry.s) steps += 1;
      else if (entry.h && steps === step) return entry.h;
    }
    return null;
  }
}

/** A recording fought again headless by the source's own tool (tools/replay.js: sim.js replayRecording), in a process of its own. */
function replayHeadless(name, recording) {
  const file = join(OUT_DIR, `${name}.recording.json`);
  writeFileSync(file, recording);
  try {
    const text = String(execFileSync(process.execPath, [join(ROOT, 'tools', 'replay.js'), file], { maxBuffer: 1 << 26 })).trim();
    return { identical: /IDENTICAL$/.test(text), text };
  } catch (error) {
    return { identical: false, text: String(error.stdout ?? error.message).trim() };
  }
}

// ---- The sessions ------------------------------------------------------------------------------------------------------------------

/** Ticks of random sizes until the bout has `frames` frames; `script(time, status)` gives each tick's JSON (or null). */
async function session(sidecar, request, { frames, seed, script = () => null }) {
  const capture = new Capture();
  const random = mulberry(seed);
  const latency = [];
  let sent = performance.now();
  capture.take(await sidecar.ask(startBytes(request), OUT.status));
  latency.push(performance.now() - sent);
  let clock = 0;
  while (capture.frames.length < frames) {
    const dt = 0.004 + random() * 0.096;
    clock += dt;
    const json = script(clock, capture.statuses.at(-1));
    sent = performance.now();
    capture.take(await sidecar.ask(tickBytes({ dt, speed: 1, realNow: clock, json }), OUT.status));
    latency.push(performance.now() - sent);
  }
  capture.take(await sidecar.ask(stopBytes(), OUT.recording));
  capture.latency = latency;
  return capture;
}

/** The play session's script: the knight (fighter 0) played as the page's keys play him (main.js keydown and command(), control.js). */
function playScript() {
  const fired = new Set();
  const once = (name, at, time) => time >= at && !fired.has(name) && fired.add(name);
  return (time) => {
    // The camera circles behind him: its view and its floor axes (JS axes: x forward, z to the left), as main.js cameraView gives them.
    const angle = Math.PI + 0.3 * Math.sin(time * 0.5);
    const eye = [Math.cos(angle) * 4, Math.sin(angle) * 4];
    const ahead = [-Math.cos(angle), -Math.sin(angle)];
    const right = [ahead[1], -ahead[0]];
    const keys = time < 2 ? ['w'] : time < 3.5 ? ['w', 'd'] : time < 5 ? [] : time < 6 ? ['a'] : time < 8 ? ['w'] : time < 9 ? ['s'] : [];
    const json = {
      command: { view: { eye, ahead, half: 0.62, at: [0, 0] }, stick: { keys, axes: { ahead, right }, running: time >= 2 && time < 3.5, throttle: Math.min(1, Math.max(0, time - 2)) } },
    };
    const actions = [];
    const orders = {};
    if (once('lock', 1, time)) orders.lock = 1;
    if (once('guard', 3, time)) orders.guard = true;
    if (once('unguard', 3.6, time)) orders.guard = false;
    // The attack keys: J jab, K cross, H hook (strikes: a swing at the head or, aiming low, the body); E parry (a defence: breakRun first).
    const blows = [[2.2, 'jab', 'head'], [2.9, 'cross', 'head'], [4.1, 'hook', 'body'], [4.8, 'jab', 'head'], [6.4, 'cross', 'body'], [7.2, 'hook', 'head'], [8.6, 'jab', 'head'], [10.1, 'cross', 'head']];
    for (const [at, move, zone] of blows) if (once(`${move}@${at}`, at, time)) actions.push({ kind: 'swing', fighter: 0, move, zone });
    if (once('parry', 5.4, time)) actions.push({ kind: 'breakRun' }, { kind: 'perform', fighter: 0, move: 'parry' });
    if (once('crawl', 9.3, time)) actions.push({ kind: 'crawl', fighter: 0 });
    if (once('stand', 10.6, time)) actions.push({ kind: 'crawl', fighter: 0 });
    if (once('unlock', 11, time)) orders.lock = null;
    if (actions.length) json.actions = actions;
    if (Object.keys(orders).length) json.orders = orders;
    return json;
  };
}

// ---- The key session (proof 4) ------------------------------------------------------------------------------------------------------------

/**
 * The keys pressed, as Unity's keyboard would send them: [t, key, held s] (a press at t, let go at t + held), the times on the player's clock.
 * The knight (fighter 0) closes on the samurai, locks on, guards, strikes, steps out, taps the guard, runs in, circles, guards and strikes again.
 */
const KNIGHT_CLOSES = [
  [0.3, 'w', 2.1], [1.6, 'tab', 0.08], [2.5, 't', 0.8], [3.5, 'j', 0.07], [4.0, 'k', 0.07], [4.6, 'u', 0.08], [5.2, 'e', 0.07], [5.8, 't', 0.1],
  [6.3, 'w', 1.3], [6.35, 'shift', 1.0], [7.8, 'j', 0.07], [8.3, 'l', 0.08], [8.9, 'k', 0.07], [9.5, 'a', 0.8], [10.5, 't', 0.7], [11.4, 'm', 0.07],
  [11.8, 'j', 0.07],
];
const SESSION_SECONDS = 12.5;

/** The key events of a script, in time order: { key, down, t }. */
function keyEvents(script) {
  return script.flatMap(([t, key, held]) => [{ key, down: true, t }, { key, down: false, t: t + held }]).sort((a, b) => a.t - b.t);
}

/** The page's follow camera (src/followcam.js createFollowCam) on the player packets; its view as main.js cameraView makes it, in JS axes. */
async function followCamera() {
  const { createFollowCam, orbitCamera, FOLLOW_CAM } = await import('../../../src/followcam.js');
  const cam = createFollowCam();
  const aspect = 16 / 9;
  const half = Math.atan(Math.tan(((FOLLOW_CAM.fov / 2) * Math.PI) / 180) * aspect);
  let orbit = null;
  return {
    /** One frame: the man played as the last status left him, the frame's real time and seconds (main.js followCamera's input; no walls). */
    update(p, now, dt) {
      const me = p.me;
      const foe = p.flags & PLAYER_FLAG.locked ? p.foe : null;
      const intent = Number.isNaN(p.intent[0]) ? null : p.intent;
      const speed = Math.hypot(p.velocity[0], p.velocity[1]);
      orbit = cam.update({ me, facing: p.facing, down: Boolean(p.flags & PLAYER_FLAG.down), foe, running: Boolean(p.flags & PLAYER_FLAG.running), speed, velocity: [p.velocity[0], 0, p.velocity[1]], room: 1, moving: Boolean(p.flags & PLAYER_FLAG.moving), intent, aspect }, now, dt);
    },
    /** The view a tick carries (main.js cameraView: the camera's floor position, half its width, what it looks at). */
    view() {
      if (!orbit) return null;
      const eye = orbitCamera(orbit);
      return { eye: [eye[0], eye[2]], at: [orbit.target[0], orbit.target[2]], half };
    },
  };
}

/**
 * The knight played from a key script behind the follow camera (proof 4): ticks of random sizes; each carries the keys that came since the last
 * one and the camera's view as the last frame left it; after each answer the camera follows the player packet. Returns the capture and the
 * session (every tick as sent: dt, realNow and its JSON), which a session file keeps.
 */
async function keySession(sidecar, request, { script, seconds, seed }) {
  const capture = new Capture();
  const random = mulberry(seed);
  const camera = await followCamera();
  const events = keyEvents(script);
  const ticks = [];
  capture.take(await sidecar.ask(startBytes(request), OUT.status));
  let clock = 0;
  let next = 0;
  let dt = 0;
  camera.update(capture.players.at(-1), clock, 0);
  while (clock < seconds) {
    dt = 0.004 + random() * 0.096;
    clock += dt;
    const keys = [];
    while (next < events.length && events[next].t <= clock) keys.push(events[next++]);
    const json = { view: camera.view() };
    if (keys.length) json.keys = keys;
    ticks.push({ dt, realNow: clock, json });
    capture.take(await sidecar.ask(tickBytes({ dt, speed: 1, realNow: clock, json }), OUT.status));
    camera.update(capture.players.at(-1), clock, dt);
  }
  capture.take(await sidecar.ask(stopBytes(), OUT.recording));
  return { capture, session: { version: 1, start: request, ticks } };
}

/** A session's ticks sent again as they were (a session file: the committed one, or one a Unity play run logged). */
async function replaySession(sidecar, session) {
  const capture = new Capture();
  capture.take(await sidecar.ask(startBytes(session.start), OUT.status));
  for (const tick of session.ticks) capture.take(await sidecar.ask(tickBytes({ dt: tick.dt, speed: tick.speed ?? 1, realNow: tick.realNow, flags: tick.flags ?? 0, json: tick.json }), OUT.status));
  capture.take(await sidecar.ask(stopBytes(), OUT.recording));
  return capture;
}

/** What a session file expects: its recording's steps, its last hash, and every hash on the way (its { h } entries). */
function expectOf(recording) {
  const parsed = JSON.parse(recording);
  return { steps: parsed.steps, hash: parsed.hash, hashes: parsed.stream.filter((entry) => entry.h).map((entry) => entry.h) };
}

/** W walked him the way the camera looked: over the stretch only W was held, his pelvis's way on the floor against the camera's ahead. */
function walkedAsLooked(capture, session) {
  let along = 0;
  let total = 0;
  let clock = 0;
  for (let i = 0; i < session.ticks.length; i += 1) {
    const tick = session.ticks[i];
    clock = tick.realNow;
    if (clock < 0.6 || clock > 1.5 || !tick.json.view) continue;
    // (the player packets: [0] the start's, [i + 1] after tick i, which the view of tick i steered)
    const [from, to] = [capture.players[i], capture.players[i + 1]];
    const way = [to.me[0] - from.me[0], to.me[2] - from.me[2]];
    const look = [tick.json.view.at[0] - tick.json.view.eye[0], tick.json.view.at[1] - tick.json.view.eye[1]];
    const length = Math.hypot(look[0], look[1]);
    along += (way[0] * look[0] + way[1] * look[1]) / length;
    total += Math.hypot(way[0], way[1]);
  }
  return { along, total, share: along / Math.max(1e-9, total) };
}

function bench(name, capture) {
  const ticks = capture.statuses.slice(1).filter((s) => s.steps > 0);
  const steps = ticks.reduce((sum, s) => sum + s.steps, 0);
  const sim = ticks.reduce((sum, s) => sum + s.simMs, 0);
  const rec = ticks.reduce((sum, s) => sum + s.recMs, 0);
  const perStep = ticks.flatMap((s) => Array(s.steps).fill(s.simMs / s.steps));
  const perFrame = ticks.flatMap((s) => Array(s.steps).fill(s.recMs / s.steps));
  const frameBytes = capture.frames.slice(1).map((f) => f.bytes.length + 10);
  const cut = capture.statuses.filter((s) => s.flags & STATUS_FLAG.cut).length;
  const rss = Math.max(...capture.statuses.map((s) => s.rss));
  console.log(`bench ${name}: ${capture.ready.fighters} men, ${steps} steps in ${ticks.length} ticks (${cut} cut by the budget)`);
  console.log(`  sim ${fixed(sim / steps, 3)} ms a step (p50 ${fixed(quantile(perStep, 0.5), 3)}, p90 ${fixed(quantile(perStep, 0.9), 3)}, p99 ${fixed(quantile(perStep, 0.99), 3)}); recorder ${fixed(rec / steps, 3)} ms a frame (p50 ${fixed(quantile(perFrame, 0.5), 3)}, p90 ${fixed(quantile(perFrame, 0.9), 3)})`);
  console.log(`  tick ${fixed(quantile(ticks.map((s) => s.ms), 0.5))} ms p50, ${fixed(quantile(ticks.map((s) => s.ms), 0.9))} p90, ${fixed(Math.max(...ticks.map((s) => s.ms)))} max; round trip ${fixed(quantile(capture.latency, 0.5))} ms p50, ${fixed(quantile(capture.latency, 0.9))} p90`);
  console.log(`  pipe ${fixed(capture.bytes / 1024, 0)} KB out in all, frame packets ${fixed(quantile(frameBytes, 0.5), 0)} B p50, ${fixed(capture.bytes / Math.max(1, steps), 0)} B a step in all packets (${fixed((capture.bytes / Math.max(1, steps)) * 60 / 1024, 1)} KB/s at 60 steps a second); sidecar RSS ${fixed(rss, 0)} MB at most`);
}

async function battleSetup() {
  const { battleOf } = await import('../../../src/scenarios.js');
  const { seededRandom } = await import('../../../src/physics.js');
  const { normaliseInputs } = await import('../../../src/body.js');
  const level = battleOf('sekigahara');
  const sides = level.cast(seededRandom(1));
  const entries = ['red', 'blue'].flatMap((corner) => sides[corner].map((inputs) => ({ inputs: normaliseInputs(structuredClone(inputs)), corner })));
  return { mode: 'level', scenario: 'sekigahara', muster: null, entries, seed: 1, place: level.scene, general: null, battleMode: true, simQuality: 'high' };
}

// ---- Main ---------------------------------------------------------------------------------------------------------------------------

let failed = 0;
const verdict = (ok, line) => { if (!ok) failed += 1; console.log(`${ok ? 'PASS' : 'FAIL'} ${line}`); };
// (--session: a file's ticks fought again with the sidecar clock-free (livesim.mjs --clock-free, SRC-MOVE-4), so a check beside a heavy job
// gives the file's steps; the proofs and the bench keep the budget, whose cuts the bench counts)
const sidecar = new Sidecar(argument('--session') ? ['--clock-free'] : []);
const hello = await sidecar.next();
if (hello.kind !== OUT.hello) throw new Error('live-check: no hello');
{
  const c = new Cursor(hello.payload);
  console.log(`sidecar: protocol ${c.u16()}, HRPL ${c.u16()}, loaded in ${fixed(c.f64(), 0)} ms, node ${c.str()}, V8 ${c.str()}`);
  const keys = JSON.parse(textOf(c.rest()));
  console.log(`  the page's attack keys (pad.mjs): ${keys.attacks.map((entry) => `${entry.key.toUpperCase()} ${entry.label}`).join(', ')}; guard tap under ${keys.guardTap} s`);
}

// Only a session file fought again (--session): its hashes against its "expect".
if (argument('--session')) {
  const file = resolve(argument('--session'));
  const session = JSON.parse(readFileSync(file, 'utf8'));
  const capture = await replaySession(sidecar, session);
  const got = expectOf(capture.recording);
  writeFileSync(join(OUT_DIR, 'session.recording.json'), capture.recording);
  const replayed = replayHeadless('session', capture.recording);
  verdict(replayed.identical, `session ${file}: ${session.ticks.length} ticks, ${got.steps} steps, hash ${got.hash}; fought again headless: ${replayed.text.split('\n').join(' | ')}`);
  if (session.expect) verdict(got.hash === session.expect.hash && got.steps === session.expect.steps && JSON.stringify(got.hashes) === JSON.stringify(session.expect.hashes), `session: the file expects ${session.expect.steps} steps, hash ${session.expect.hash} (${session.expect.hashes.length} hashes on the way): ${got.hash === session.expect.hash && JSON.stringify(got.hashes) === JSON.stringify(session.expect.hashes) ? 'the same' : 'DIFFERENT'}`);
  sidecar.child.stdin.end();
  await Promise.race([sidecar.exited, new Promise((done) => setTimeout(done, 5000))]);
  process.exit(failed ? 1 : 0);
}

// 1. watch
const watch = await session(sidecar, { fight: 'duel-sengoku' }, { frames: REPLAY_FRAMES + 60, seed: SEED });
writeFileSync(join(OUT_DIR, 'watch.recording.json'), watch.recording);
writeFileSync(join(OUT_DIR, 'watch.stream'), watch.streamBytes());
{
  const raw = watch.hrpl(REPLAY_FRAMES);
  const file = readFileSync(REPLAY);
  const gz = gzipSync(raw, { level: 9 });
  writeFileSync(join(OUT_DIR, 'watch-duel-sengoku.bytes'), gz);
  const sizes = watch.statuses.slice(1).map((s) => s.steps);
  verdict(Buffer.from(raw).equals(gunzipSync(file)) && gz.equals(file), `watch: duel-sengoku live, ${watch.statuses.length - 1} ticks of random size (seed ${SEED}; ${Math.min(...sizes)} to ${Math.max(...sizes)} steps a tick), ${watch.frames.length} frames; the first ${REPLAY_FRAMES} put together are ${raw.length} bytes raw, ${gz.length} gzip: ${gz.equals(file) ? 'byte for byte duel-sengoku.bytes' : 'DIFFERENT from duel-sengoku.bytes'}`);
  const wounds = watch.wnds(watch.key, REPLAY_FRAMES);
  const woundsFile = gunzipSync(readFileSync(WOUNDS));
  verdict(Buffer.from(wounds).equals(woundsFile), `watch: the wounds packets put together are ${wounds.length} bytes raw: ${Buffer.from(wounds).equals(woundsFile) ? 'byte for byte duel-sengoku.wounds.bytes' : 'DIFFERENT from duel-sengoku.wounds.bytes'}`);
  const at900 = watch.hashAt(900);
  verdict(at900 === REPLAY_HASH, `watch: world hash at step 900 (the bout's recording) ${at900}, the replay's ${REPLAY_HASH}`);
  const last = watch.statuses.at(-1);
  console.log(`  verdict: ${['none', 'red', 'blue', 'a draw'][last.winner]} by ${last.how || '-'} since ${fixed(last.verdictSince, 3)} s (judged after each tick, as the page judges); the banner: ${watch.banner ? `"${watch.banner.text}"` : 'none'}`);
  const replayed = replayHeadless('watch', watch.recording);
  verdict(replayed.identical, `watch: its recording fought again headless (tools/replay.js): ${replayed.text.split('\n').join(' | ')}`);
}

// 2. play
const play = await session(sidecar, { fight: 'duel-sengoku', seed: 8, command: { player: 0, stick: { keys: [], axes: { ahead: [1, 0], right: [0, -1] }, running: false, throttle: 0 } } }, { frames: 12 * 60, seed: SEED + 1, script: playScript() });
{
  const recording = JSON.parse(play.recording);
  const counts = { o: 0, a: 0, s: 0, h: 0 };
  for (const entry of recording.stream) for (const key of Object.keys(counts)) if (entry[key] !== undefined) counts[key] += 1;
  const last = play.statuses.at(-1);
  const replayed = replayHeadless('play', play.recording);
  verdict(replayed.identical && recording.hash === last.hash, `play: the knight played ${recording.steps} steps (${counts.o} orders changes, ${counts.a} actions, ${counts.h} hashes on the way); its recording fought again headless: ${replayed.text.split('\n').join(' | ')}; last status hash ${last.hash}`);
  const men = last.men.map((man, index) => `${index}: state ${man.state}, health ${fixed(man.health)}, stamina ${fixed(man.stamina)}, knockdowns ${man.knockdowns}`).join('; ');
  console.log(`  at the end: ${men}; verdict ${['none', 'red', 'blue', 'a draw'][last.winner]} ${last.how}`);
}

// 4. keys
{
  const request = { fight: 'duel-sengoku', seed: 8, command: { player: 0 } };
  const { capture, session } = await keySession(sidecar, request, { script: KNIGHT_CLOSES, seconds: SESSION_SECONDS, seed: SEED + 3 });
  const recording = JSON.parse(capture.recording);
  writeFileSync(join(OUT_DIR, 'keys.recording.json'), capture.recording);
  const counts = { o: 0, a: 0, s: 0 };
  for (const entry of recording.stream) for (const key of Object.keys(counts)) if (entry[key] !== undefined) counts[key] += 1;
  const actions = recording.stream.filter((entry) => entry.a).map((entry) => entry.a.kind + (entry.a.move ? `:${entry.a.move}` : ''));
  const locks = recording.stream.filter((entry) => entry.o && entry.o.lock === 1).length;
  const guards = recording.stream.filter((entry) => entry.o && entry.o.guard === true).length;
  const last = capture.statuses.at(-1);
  const replayed = replayHeadless('keys', capture.recording);
  verdict(replayed.identical && recording.hash === last.hash, `keys: the knight played by ${KNIGHT_CLOSES.length} key presses over ${session.ticks.length} ticks, ${recording.steps} steps (${counts.o} orders changes, of which locked on ${locks > 0 ? 'yes' : 'NO'} and guard up ${guards} times; actions ${actions.join(' ')}); its recording fought again headless: ${replayed.text.split('\n').join(' | ')}; last status hash ${last.hash}`);
  const walked = walkedAsLooked(capture, session);
  verdict(walked.share > 0.9 && walked.total > 0.3, `keys: W walked him the way the camera looked: ${fixed(walked.total)} m on the floor, ${fixed(walked.share * 100, 1)}% of it along the camera's ahead`);
  const men = last.men.map((man, index) => `${index}: state ${man.state}, health ${fixed(man.health)}, stamina ${fixed(man.stamina)}, knockdowns ${man.knockdowns}`).join('; ');
  console.log(`  at the end: ${men}; verdict ${['none', 'red', 'blue', 'a draw'][last.winner]} ${last.how}; lock ${last.lock}`);
  session.expect = expectOf(capture.recording);
  if (process.argv.includes('--make-session')) {
    mkdirSync(dirname(SESSION), { recursive: true });
    writeFileSync(SESSION, `${JSON.stringify(session)}\n`);
    console.log(`  wrote ${SESSION} (${session.ticks.length} ticks, hash ${session.expect.hash})`);
  }
  let file = null;
  try { file = JSON.parse(readFileSync(SESSION, 'utf8')); } catch { file = null; }
  if (!file) verdict(false, `keys: no session file ${SESSION} (write it with --make-session)`);
  else {
    const again = await replaySession(sidecar, file);
    const got = expectOf(again.recording);
    const same = got.hash === file.expect.hash && got.steps === file.expect.steps && JSON.stringify(got.hashes) === JSON.stringify(file.expect.hashes);
    verdict(same, `keys: the session file's ${file.ticks.length} ticks sent again: ${got.steps} steps, hash ${got.hash}, ${got.hashes.length} hashes on the way: ${same ? 'the file\'s own' : `DIFFERENT from the file's (${file.expect.hash})`}`);
  }
}

bench('duel-sengoku watch', watch);
if (process.argv.includes('--battle')) {
  const battle = await session(sidecar, { setup: await battleSetup(), key: 'sekigahara', title: 'Sekigahara (Battle Mode, watched)' }, { frames: 20 * 60, seed: SEED + 2 });
  bench('sekigahara watch', battle);
  const replayed = replayHeadless('sekigahara', battle.recording);
  verdict(replayed.identical, `sekigahara: its recording fought again headless: ${replayed.text.split('\n').join(' | ')}`);
}

// 3. the end of stdin
const ended = performance.now();
sidecar.child.stdin.end();
const exit = await Promise.race([sidecar.exited, new Promise((done) => setTimeout(() => done(null), 5000))]);
verdict(exit && exit.code === 0, `exit: the sidecar ${exit ? `exited (code ${exit.code}) ${fixed(performance.now() - ended, 0)} ms after its stdin ended` : 'did NOT exit within 5 s of its stdin ending'}`);
if (!exit) sidecar.child.kill();
console.log(`(the stream's files and the recordings: ${OUT_DIR})`);
process.exit(failed ? 1 : 0);
