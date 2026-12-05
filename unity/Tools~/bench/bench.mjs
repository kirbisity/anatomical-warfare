// The Node side of the old-vs-new benchmark: node --expose-gc unity/Tools~/bench/bench.mjs
// Same workloads, names, inputs and checksums as unity/bench/Program.cs: three warm-up runs, then the median of 7; one JSON line.
// Add one workload per ported module, in both files.

import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { load, privateFunction, root } from '../golden/run.mjs';

const WARMUPS = 3;
const RUNS = 7;
const DRAWS = 10_000_000;
const HASHES = 1_000_000;
const NUMBERS = 200_000;

const { seededRandom } = await load('src/physics.js');
const hashOf = privateFunction('src/armythemes.js', 'hashOf');
const keys = Array.from({ length: 1000 }, (_, i) => `piece|${i}|steel|中`);
const texts = Array.from({ length: NUMBERS }, (_, i) => (i % 2 === 0 ? `${i % 1000}.${(i * 7919) % 1000003}` : `0.${(i * 104729) % 1000003}${(i * 7919) % 1000003}${(i * 31) % 1000003}`));
const dataDir = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Data');
const dataFiles = readdirSync(dataDir).filter((name) => name.endsWith('.json'));

const workloads = {
  'foundation.rng': () => {
    const next = seededRandom(1);
    let sum = 0;
    for (let i = 0; i < DRAWS; i += 1) sum += next();
    return String(sum);
  },
  'foundation.fnv': () => {
    let x = 0;
    for (let i = 0; i < HASHES; i += 1) x = (x ^ hashOf(keys[i % keys.length])) >>> 0;
    return String(x);
  },
  'foundation.parse': () => {
    let sum = 0;
    for (let i = 0; i < texts.length; i += 1) sum += Number(texts[i]);
    return String(sum);
  },
  'foundation.toFixed': () => {
    let length = 0;
    for (let i = 0; i < NUMBERS; i += 1) length += (i * 0.37).toFixed(2).length;
    return String(length);
  },
  'foundation.data': () => {
    let chars = 0;
    for (const name of dataFiles) {
      const text = readFileSync(join(dataDir, name), 'utf8');
      JSON.parse(text);
      chars += text.length;
    }
    return String(chars);
  },
};

const results = [];
for (const [workload, run] of Object.entries(workloads)) {
  for (let i = 0; i < WARMUPS; i += 1) run();
  const times = [];
  let checksum;
  for (let i = 0; i < RUNS; i += 1) {
    globalThis.gc();
    const start = process.hrtime.bigint();
    checksum = run();
    times.push(Number(process.hrtime.bigint() - start) / 1e6);
  }
  times.sort((a, b) => a - b);
  results.push({ workload, medianMs: Number(times[RUNS >> 1].toFixed(1)), checksum });
}
console.log(JSON.stringify({ runtime: 'node', results }));
