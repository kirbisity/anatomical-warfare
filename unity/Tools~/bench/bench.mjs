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
const CONFIG_LOADS = 50;
const CONFIG_READS = 20_000_000;
const CONFIG_PERTURBS = 2000;

const { seededRandom } = await load('src/physics.js');
const hashOf = privateFunction('src/armythemes.js', 'hashOf');
const { WORLD, SPACING } = await load('src/physics/config.js');
const keys = Array.from({ length: 1000 }, (_, i) => `piece|${i}|steel|中`);
const texts = Array.from({ length: NUMBERS }, (_, i) => (i % 2 === 0 ? `${i % 1000}.${(i * 7919) % 1000003}` : `0.${(i * 104729) % 1000003}${(i * 7919) % 1000003}${(i * 31) % 1000003}`));
const dataDir = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Data');
const dataFiles = readdirSync(dataDir).filter((name) => name.endsWith('.json'));

// Config probe: seven leaves of WORLD and SPACING (same expression in unity/bench/Program.cs).
const probe = (w, s, i) => w.gravity + w.substeps * (i & 3) + w.fists.bare.radius + w.fists.gloved.contactSeconds * (i & 7) + w.blindsideAngle + w.skill.edgeTilt[1] + s.foot;
const configFile = join(dataDir, 'physics-config.json');
const lowGravity = structuredClone(WORLD);
lowGravity.gravity *= 0.5;
const { MOVES, strikeTargets, moveRange } = await load('src/moves.js');
const moveList = Object.values(MOVES).filter((move) => move.limb);
const moveBody = { heightM: 1.8, reach: 0.75, lengths: { ankle: 0.08, shank: 0.43, thigh: 0.46, headRadius: 0.1 } };
const moveForm = { ceiling: 1.4, kneeCeiling: 0.8, chamber: 0.6 };

const workloads = {
  // Every move with a limb, at three times (before, at and after its wind-up), for 100 aims; and its range.
  'moves.targets': () => {
    let sum = 0;
    for (let round = 0; round < 100; round += 1) {
      const aim = [0.6 + round * 0.005, 0.3 + round * 0.015, -0.2 + round * 0.004];
      for (let i = 0; i < moveList.length; i += 1) {
        const move = moveList[i];
        const w = move.windup ?? 0;
        for (const t of [0, w, w + 0.1]) {
          const targets = strikeTargets(move, t, aim, moveBody, 0.2, moveForm);
          for (const key of Object.keys(targets)) sum += targets[key][0] + targets[key][1] + targets[key][2];
        }
        sum += moveRange(move, moveBody, null);
      }
    }
    return String(sum);
  },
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
  'config.load': () => {
    let sum = 0;
    for (let i = 0; i < CONFIG_LOADS; i += 1) sum += probe(JSON.parse(readFileSync(configFile, 'utf8')).tables.WORLD, SPACING, i);
    return String(sum);
  },
  'config.read': () => {
    let sum = 0;
    for (let i = 0; i < CONFIG_READS; i += 1) sum += probe((i & 1) === 0 ? WORLD : lowGravity, SPACING, i);
    return String(sum);
  },
  'config.perturb': () => {
    let sum = 0;
    for (let i = 0; i < CONFIG_PERTURBS; i += 1) {
      const copy = structuredClone(WORLD);
      copy.fists.bare.radius *= 1 + (i & 3) / 8;
      sum += probe(copy, SPACING, i);
    }
    return String(sum);
  },
};

// ---- leaf body modules (slice C4a): aging.js, physiology.js, maiming.js, armourkinds.js, coverage.js; the same workloads in unity/bench/LeafBodyBench.cs ----
{
  const { ageing } = await load('src/aging.js');
  const { settleComposition } = await load('src/physiology.js');
  const { bleedingNow, maimFear, openArtery, stepVessels } = await load('src/maiming.js');
  const { ARMOR_KINDS } = await load('src/armourkinds.js');
  const { coverageOf, coveredShare, mostStuff } = await load('src/coverage.js');
  const AGEINGS = 300_000;
  const SETTLES = 20;
  const COVER_REPEATS = 60;
  const WOUNDS = 100_000;
  const LEAF_LOADS = 20;
  const levels = ['wrist', 'elbow', 'shoulder', 'ankle', 'knee', 'hip'];
  const parts = ['trunk', 'upperArm', 'forearm', 'thigh', 'shank'];
  const kinds = [...Object.keys(ARMOR_KINDS), 'plate'];
  let settleRun = 0; // (the source memoises settleComposition: every call here is on inputs not asked for before, so the work is done)
  Object.assign(workloads, {
    'leafbody.load': () => {
      let sum = 0;
      for (let i = 0; i < LEAF_LOADS; i += 1) {
        const maiming = JSON.parse(readFileSync(join(dataDir, 'maiming.json'), 'utf8')).tables.MAIMING;
        const kindTable = JSON.parse(readFileSync(join(dataDir, 'armourkinds.json'), 'utf8')).tables.ARMOR_KINDS;
        sum += Object.keys(kindTable).length + maiming.bloodPerKg;
      }
      return String(sum);
    },
    'leafbody.ageing': () => {
      let sum = 0;
      for (let i = 0; i < AGEINGS; i += 1) {
        const r = ageing({ sex: i % 2 === 0 ? 'male' : 'female', age: 18 + ((i * 37) % 83), exercise: ((i * 13) % 11) / 10 }, { bodyFat: (i % 40) / 100, starving: (i % 7) / 10 });
        sum += r.muscle + r.strength + r.fast + r.joints + r.aerobic + r.bone + r.stoop;
      }
      return String(sum);
    },
    'leafbody.settle': () => {
      settleRun += 1;
      let sum = 0;
      for (let i = 0; i < SETTLES; i += 1) {
        const body = settleComposition({ sex: i % 2 === 0 ? 'male' : 'female', heightCm: 160 + ((i * 7) % 40), age: 20 + ((i * 11) % 50), exercise: (i % 10) / 10, calories: 1800 + ((i * 173) % 3500) + settleRun }, 1);
        sum += body.weight + body.fat;
      }
      return sum.toFixed(3);
    },
    'leafbody.coverage': () => {
      let sum = 0;
      for (let r = 0; r < COVER_REPEATS; r += 1) {
        for (const kind of kinds) {
          for (const side of ['l', 'r']) {
            const cover = coverageOf(kind, { fists: 'gauntlet', hands: 'tekko', feet: 'sabaton', side });
            for (const part of parts) {
              sum += cover[part].length + coveredShare(cover, part) + coveredShare(cover, part, { any: true }) + (mostStuff(cover, part) === 'steel' ? 1 : 0);
            }
          }
        }
      }
      return String(sum);
    },
    'leafbody.maiming': () => {
      let sum = 0;
      for (let i = 0; i < WOUNDS; i += 1) {
        const fighter = { body: { bodyMassKg: 50 + (i % 60), skill: (i % 10) / 10 } };
        openArtery(fighter, levels[i % 6], () => (i % 10) / 10, { ruin: i % 7 === 0 });
        let lost = 0;
        for (let step = 0; step < 20; step += 1) lost += stepVessels(fighter, 0.25);
        fighter.maimShock = 0.5 + (i % 5) / 10;
        fighter.maimShockAt = 0;
        sum += lost + bleedingNow(fighter) + maimFear(fighter, 10);
      }
      return sum.toFixed(4);
    },
  });
}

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
