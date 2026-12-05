// The Node side of the old-vs-new benchmark: node --expose-gc unity/Tools~/bench/bench.mjs
// Same workloads, names, inputs and checksums as unity/bench/Program.cs: one warm-up run, then the median of 7; one JSON line.
// Add one workload per ported module, in both files.

import { load, privateFunction } from '../golden/run.mjs';

const RUNS = 7;
const DRAWS = 10_000_000;
const HASHES = 1_000_000;

const { seededRandom } = await load('src/physics.js');
const hashOf = privateFunction('src/armythemes.js', 'hashOf');
const keys = Array.from({ length: 1000 }, (_, i) => `piece|${i}|steel|中`);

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
};

const results = [];
for (const [workload, run] of Object.entries(workloads)) {
  run();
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
