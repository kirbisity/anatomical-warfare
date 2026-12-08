// The Node side of the whole-fight bench (PB0): node --expose-gc unity/Tools~/bench/stepbench.mjs [--fight F]
// Milestone (a)'s five fights as unity/Tools~/replay.mjs makes them (its `fights`, the source loaded as replay.mjs loads it, unhooked), each
// driven as the replay driver drives it: the fight's think (thinkAll; the staff smash's monk left out) then step, at 1/60 s, for the steps
// of the committed fixture (unity/Assets/Hacs/Sim/Tests/Probes~/a12-whole/<fight>/hashes.json). The C# side is unity/bench/StepBench.cs.
//
// Timed: each step's think and step apart (performance.now() around each call). World 0's making (createWorld, the staff smash's set-up)
// and the source's load are before the clock: make() returns the world, then the loop starts. Three warm-up runs, then seven timed runs,
// each from a world made afresh; a fight's number is the median of the seven runs' mean ms a step, think and step each.
// The checksum: worldHash (sim.js:347) at the last step of every run, which must be the fixture's hash after the last step. A fight whose
// hash differs prints no time. One JSON line last, as bench.mjs.

import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { performance } from 'node:perf_hooks';
import { fileURLToPath } from 'node:url';
import { fights, loadSource } from '../replay.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const FIXTURES = join(HERE, '..', '..', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'a12-whole');
const WARMUPS = 3;
const RUNS = 7;
const DT = 1 / 60;
/** Milestone (a)'s five fights, in probes-a12-whole.mjs FIGHTS' order. */
const FIVE = ['duel-sengoku', 'duel-colosseum', 'duel-field', '2v2', 'staff'];

const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};
const median = (list) => [...list].sort((a, b) => a - b)[list.length >> 1];

const S = await loadSource();
const table = fights(S);
const only = argument('--fight');
// --battle F --index FILE: a replay fight with no committed fixture (sarhu60), its last hash from an ORC dense index (orc.mjs --dense-record).
const battle = argument('--battle');
const results = [];
for (const fight of battle ? [battle] : FIVE) {
  if (only && fight !== only) continue;
  const head = battle
    ? (() => { const dense = JSON.parse(readFileSync(argument('--index'), 'utf8')).dense; return { steps: dense.length, dt: DT, hashes: dense.map((line) => line.hash) }; })()
    : JSON.parse(readFileSync(join(FIXTURES, fight, 'hashes.json'), 'utf8'));
  const { steps, dt } = head;
  if (dt !== DT) throw new Error(`stepbench: ${fight}'s fixture steps at ${dt}, not 1/60`);
  if (table[fight].steps !== steps) throw new Error(`stepbench: replay.mjs runs ${fight} ${table[fight].steps} steps, its fixture ${steps}`);
  const want = head.hashes[steps - 1][1];
  const thinks = [];
  const stepsMs = [];
  const ends = new Set();
  let men = 0;
  for (let run = 0; run < WARMUPS + RUNS; run += 1) {
    const { world, think } = table[fight].make();
    men = world.fighters.length;
    globalThis.gc?.();
    let tThink = 0;
    let tStep = 0;
    for (let k = 0; k < steps; k += 1) {
      const a = performance.now();
      think(world, DT);
      const b = performance.now();
      S.step(world, DT);
      const c = performance.now();
      tThink += b - a;
      tStep += c - b;
    }
    ends.add(S.worldHash(world));
    if (run >= WARMUPS) {
      thinks.push(tThink / steps);
      stepsMs.push(tStep / steps);
    }
  }
  const equal = ends.size === 1 && ends.has(want);
  const result = { fight, men, steps, hash: [...ends].join('/'), want, equal };
  if (equal) {
    result.thinkMs = Number(median(thinks).toFixed(4));
    result.stepMs = Number(median(stepsMs).toFixed(4));
    result.thinkRange = [Math.min(...thinks), Math.max(...thinks)].map((x) => Number(x.toFixed(4)));
    result.stepRange = [Math.min(...stepsMs), Math.max(...stepsMs)].map((x) => Number(x.toFixed(4)));
  }
  results.push(result);
  console.error(`${fight}\tmen ${men}\tsteps ${steps}\t${equal ? `think ${result.thinkMs.toFixed(4)} ms\tstep ${result.stepMs.toFixed(4)} ms\tworldHash ${want} at the last step, every run` : `NO TIME: worldHash ${[...ends].join('/')} at the last step, the fixture's ${want}`}`);
}
console.log(JSON.stringify({ version: 1, runtime: 'node', node: process.version, warmups: WARMUPS, runs: RUNS, results }));
