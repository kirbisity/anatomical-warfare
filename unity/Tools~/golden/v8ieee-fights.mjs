// Every argument the pilot fights feed each Math function JsMath ports (slice M1), for v8ieee.mjs: the pilot fights of replay.mjs (PILOTS and
// duel-field), each made and stepped as replay.mjs --hash plain steps it (think, step, at 60 Hz, its default length), in a process of its own
// (module state such as physics.js stepStamp is per process, as in replay.mjs). Logging is on from the world's making to the last step.
// Math.sin ... Math.hypot are replaced on the global Math by functions that log their arguments and return the original's result; `**` is
// rewritten in memory to such a function (v8ieee-hooks.mjs). Nothing is written to src/.
//
//   node unity/Tools~/golden/v8ieee-fights.mjs <out.bin.gz>      the arguments, each function's distinct ones in first-seen order (fights in
//                                                                REPLAYS order), gzipped: per function u8 name length, name, u8 arity,
//                                                                u32 count, count * arity f64 (little-endian)
//   node unity/Tools~/golden/v8ieee-fights.mjs --inert           each fight's world hash at the end, logged here against replay.mjs --hash
//                                                                plain (unhooked, another process): the logging changes nothing
//   node unity/Tools~/golden/v8ieee-fights.mjs --fight <key> <out.bin>   one fight (the child process), ungzipped, its world hash on stderr

import { execFileSync, spawnSync } from 'node:child_process';
import { readFileSync, rmSync, writeFileSync, mkdtempSync } from 'node:fs';
import { register } from 'node:module';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { MessageChannel } from 'node:worker_threads';
import { gzipSync } from 'node:zlib';
import { root } from './run.mjs';

const SELF = fileURLToPath(import.meta.url);
const TOOLS = join(root, 'unity', 'Tools~');
const NAMES = ['sin', 'cos', 'tan', 'asin', 'acos', 'atan', 'atan2', 'exp', 'log', 'log2', 'log10', 'cbrt', 'tanh', 'pow', 'sqrt', 'fround', 'hypot2', 'hypot3', 'hypot4'];
const ARITY = { atan2: 2, pow: 2, hypot2: 2, hypot3: 3, hypot4: 4 };

/** Distinct argument tuples (by their bits; every NaN one value) in first-seen order. */
class TupleSet {
  constructor(arity) {
    this.arity = arity;
    this.calls = 0;
    this.count = 0;
    this.values = new Float64Array(1024 * arity);
    this.words = new Uint32Array(this.values.buffer);
    this.table = new Int32Array(1 << 12).fill(-1);
  }

  add(a, b, c, d) {
    this.calls += 1;
    const n = this.arity;
    if (this.count * n + n > this.values.length) this.grow();
    const base = this.count * n;
    const v = this.values;
    v[base] = a !== a ? NaN : a;
    if (n > 1) v[base + 1] = b !== b ? NaN : b;
    if (n > 2) v[base + 2] = c !== c ? NaN : c;
    if (n > 3) v[base + 3] = d !== d ? NaN : d;
    const w = this.words;
    let h = 0x9e3779b9;
    for (let i = base * 2; i < (base + n) * 2; i += 1) h = Math.imul(h ^ w[i], 0x85ebca6b) ^ (h >>> 13);
    const mask = this.table.length - 1;
    for (let slot = h & mask; ; slot = (slot + 1) & mask) {
      const at = this.table[slot];
      if (at < 0) {
        this.table[slot] = this.count;
        this.count += 1;
        if (this.count * 2 > this.table.length) this.rehash();
        return;
      }
      let same = true;
      for (let i = 0; i < n * 2; i += 1) if (w[at * n * 2 + i] !== w[base * 2 + i]) { same = false; break; }
      if (same) return;
    }
  }

  grow() {
    const values = new Float64Array(this.values.length * 2);
    values.set(this.values);
    this.values = values;
    this.words = new Uint32Array(values.buffer);
  }

  rehash() {
    const table = new Int32Array(this.table.length * 2).fill(-1);
    const mask = table.length - 1;
    const n = this.arity;
    const w = this.words;
    for (let at = 0; at < this.count; at += 1) {
      let h = 0x9e3779b9;
      for (let i = at * n * 2; i < (at + 1) * n * 2; i += 1) h = Math.imul(h ^ w[i], 0x85ebca6b) ^ (h >>> 13);
      let slot = h & mask;
      while (table[slot] >= 0) slot = (slot + 1) & mask;
      table[slot] = at;
    }
    this.table = table;
  }
}

/** The binary of a set of TupleSets (in NAMES order), ungzipped. */
function encode(sets) {
  const parts = [];
  for (const name of NAMES) {
    const set = sets[name];
    if (!set || set.count === 0) continue;
    const head = Buffer.alloc(1 + name.length + 1 + 4);
    head[0] = name.length;
    head.write(name, 1, 'latin1');
    head[1 + name.length] = set.arity;
    head.writeUInt32LE(set.count, 2 + name.length);
    parts.push(head, Buffer.from(set.values.buffer, 0, set.count * set.arity * 8));
  }
  return Buffer.concat(parts);
}

function decode(raw, into) {
  let at = 0;
  while (at < raw.length) {
    const length = raw[at]; at += 1;
    const name = raw.subarray(at, at + length).toString('latin1'); at += length;
    const arity = raw[at]; at += 1;
    const count = raw.readUInt32LE(at); at += 4;
    const set = (into[name] ??= new TupleSet(arity));
    const values = new Float64Array(raw.buffer.slice(raw.byteOffset + at, raw.byteOffset + at + count * arity * 8));
    for (let i = 0; i < count; i += 1) set.add(values[i * arity], values[i * arity + 1], values[i * arity + 2], values[i * arity + 3]);
    at += count * arity * 8;
  }
}

async function child(key, out) {
  const sets = {};
  for (const name of NAMES) sets[name] = new TupleSet(ARITY[name] ?? 1);
  let on = false;
  const M = Math;
  const original = {};
  for (const name of ['sin', 'cos', 'tan', 'asin', 'acos', 'atan', 'exp', 'log', 'log2', 'log10', 'cbrt', 'tanh', 'sqrt', 'fround']) {
    const f = M[name];
    original[name] = f;
    const set = sets[name];
    M[name] = function (x) { if (on) set.add(+x); return f(x); };
  }
  const atan2 = M.atan2;
  M.atan2 = function (y, x) { if (on) sets.atan2.add(+y, +x); return atan2(y, x); };
  const pow = M.pow;
  M.pow = function (x, y) { if (on) sets.pow.add(+x, +y); return pow(x, y); };
  const hypot = M.hypot;
  let oddHypot = 0;
  M.hypot = function (...args) {
    if (on) {
      if (args.length === 2) sets.hypot2.add(+args[0], +args[1]);
      else if (args.length === 3) sets.hypot3.add(+args[0], +args[1], +args[2]);
      else if (args.length === 4) sets.hypot4.add(+args[0], +args[1], +args[2], +args[3]);
      else oddHypot += 1;
    }
    return hypot(...args);
  };
  globalThis.__hacsPow = (x, y) => { if (on) sets.pow.add(+x, +y); return x ** y; };

  const { port1, port2 } = new MessageChannel();
  const rewritten = [];
  port1.on('message', (m) => rewritten.push(m));
  port1.unref();
  register('./v8ieee-hooks.mjs', import.meta.url, { data: { roots: [pathToFileURL(join(root, 'src')).href + '/', pathToFileURL(join(root, 'tools')).href + '/'], port: port2 }, transferList: [port2] });

  const { loadSource } = await import(pathToFileURL(join(TOOLS, 'probe', 'corpus.mjs')).href);
  const { fights } = await import(pathToFileURL(join(TOOLS, 'replay.mjs')).href);
  const S = await loadSource();
  const spec = fights(S)[key];
  on = true;
  const { world, think } = spec.make();
  for (let step = 0; step < spec.steps; step += 1) {
    think(world, 1 / 60);
    S.step(world, 1 / 60);
  }
  on = false;
  if (oddHypot) throw new Error(`v8ieee-fights: Math.hypot called ${oddHypot} times with other than 2 to 4 arguments`);
  writeFileSync(out, encode(sets));
  const sites = rewritten.reduce((sum, m) => sum + m.count, 0);
  process.stderr.write(`${key}: world hash ${S.worldHash(world)}; ${sites} ** sites rewritten in ${rewritten.filter((m) => m.count).length} modules; `
    + `${NAMES.map((n) => `${n} ${sets[n].count}/${sets[n].calls}`).join(', ')} (distinct/calls)\n`);
}

async function main() {
  const { REPLAYS } = await import(pathToFileURL(join(TOOLS, 'replay.mjs')).href);
  if (process.argv[2] === '--fight') return child(process.argv[3], process.argv[4]);
  const dir = mkdtempSync(join(tmpdir(), 'v8ieee-'));
  try {
    if (process.argv[2] === '--inert') {
      let bad = 0;
      for (const key of REPLAYS) {
        const log = spawnSync(process.execPath, [SELF, '--fight', key, join(dir, 'x.bin')], { stdio: ['ignore', 'ignore', 'pipe'], maxBuffer: 1 << 26 }).stderr.toString();
        const logged = /world hash (\S+);/.exec(log)[1];
        const plain = execFileSync(process.execPath, [join(TOOLS, 'replay.mjs'), '--fight', key, '--hash', 'plain'], { maxBuffer: 1 << 26 }).toString().trim();
        if (logged !== plain) bad += 1;
        console.log(`${key}: ${logged} logged, ${plain} unhooked: ${logged === plain ? 'the same' : 'DIFFERENT'}`);
      }
      process.exit(bad ? 1 : 0);
    }
    const all = {};
    for (const key of REPLAYS) {
      const file = join(dir, `${key}.bin`);
      execFileSync(process.execPath, [SELF, '--fight', key, file], { stdio: ['ignore', 'ignore', 'inherit'], maxBuffer: 1 << 26 });
      decode(readFileSync(file), all);
    }
    writeFileSync(process.argv[2], gzipSync(encode(all), { level: 1 }));
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
}

await main();
