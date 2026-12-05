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

// ---- Leaf maths (slice C3a): terrain.js, ballistics.js, overdraft.js, press.js; the same as unity/bench/LeafMathsBench.cs (inputs from the same LCG; no transcendental on the paths, so the checksums are bit-equal)
const TERRAIN_QUERIES = 400_000;
const FLIGHTS = 60;
const OVERDRAFT_DRAWS = 3_000_000;
const PRESS_MEN = 40;
const PRESS_STEPS = 400;
const lcg = (seedStart) => {
  let seed = seedStart;
  return () => {
    seed = (seed * 1103515245 + 12345) % 2147483648;
    return seed / 2147483648;
  };
};
const leaf = {
  terrain: await load('src/physics/terrain.js'),
  ballistics: await load('src/physics/ballistics.js'),
  overdraft: await load('src/physics/overdraft.js'),
  press: await load('src/physics/press.js'),
};

Object.assign(workloads, {
  'terrain.query': () => {
    const { createTerrain, slabOf, stairsOf, rampOf, wallOf, ceilingOf, floorAt, pushOut, rayBlocked, sweepReach } = leaf.terrain;
    const terrain = createTerrain([
      slabOf([0, 0], [60, 60], 0),
      stairsOf([4, 4], [6, 3], 12, 0, 0.2),
      rampOf([-10, 6], [8, 4], 0, 1.5),
      slabOf([-9, -10], [6, 4], 2.4, { bottom: 1 }),
      wallOf([12, 0], [0.4, 14], 0, 2.2),
      wallOf([-4, -4], [8, 0.3], 0, 1.0),
      ceilingOf([14, -14], [6, 6], 3),
    ]);
    const random = lcg(777);
    let sum = 0;
    let moved = 0;
    let blocked = 0;
    for (let i = 0; i < TERRAIN_QUERIES; i += 1) {
      const x = (random() - 0.5) * 50;
      const z = (random() - 0.5) * 50;
      const y = random() * 4;
      const floor = floorAt(terrain, x, z, y);
      if (floor > -Infinity) sum += floor;
      if (i % 4 === 0) {
        const at = [x, z];
        if (pushOut(terrain, at, 0.3, y - 0.5, y + 1.2)) {
          moved += 1;
          sum += at[0] + at[1];
        }
      }
      if (i % 8 === 0 && rayBlocked(terrain, [x, z], [z, x], 1.5)) blocked += 1;
      if (i % 16 === 0) sum += sweepReach(terrain, [x, 1.5, z], [0.6, 0, 0.8], 12);
    }
    return `${sum}:${moved}:${blocked}`;
  },
  'ballistics.flight': () => {
    const { rangeTable, atRange, traceFlight } = leaf.ballistics;
    let sum = 0;
    for (let f = 0; f < FLIGHTS; f += 1) {
      const projectile = { kg: 0.0125, velocity: 700 + f * 4, curve: 'g7', bc: 0.55, calibre: 0.00762 };
      const table = rangeTable(projectile);
      sum += table.speed.at(-1) + table.drop.at(-1);
      for (let d = 0; d < 400; d += 7) sum += atRange(projectile, d + 0.5).joules;
      const chords = traceFlight(projectile, [0, 1.4, 0], [projectile.velocity, f, 0.5], { floor: 0 });
      sum += chords.length + chords.at(-1).to[0];
    }
    return String(sum);
  },
  'overdraft.draw': () => {
    const { drawStamina, fatigueScale, overdraftDepth, recoveryShare, staminaBar } = leaf.overdraft;
    const random = lcg(31);
    const man = { player: true, stamina: 1 };
    let sum = 0;
    for (let i = 0; i < OVERDRAFT_DRAWS; i += 1) {
      man.player = (i & 3) !== 0;
      drawStamina(man, random() * 0.02 - 0.004);
      sum += fatigueScale(man.stamina) + overdraftDepth(man.stamina) + recoveryShare(man.stamina) + staminaBar(man.stamina).fill;
      if (man.stamina > 1) man.stamina = 1;
    }
    return `${sum}:${man.stamina}`;
  },
  'press.solve': () => {
    const { recordContact, setDrive, solvePress } = leaf.press;
    const men = [];
    for (let i = 0; i < PRESS_MEN; i += 1) men.push({ id: i, state: 'up', body: { massKg: 70 + (i % 5) * 6 }, knock: [0, 0, 0], press: undefined, rootVelocity: [0, 0], groundSlope: i % 7 === 3 ? [-0.1, 0.02] : undefined });
    const world = { fighters: men };
    const random = lcg(5);
    let sum = 0;
    for (let step = 0; step < PRESS_STEPS; step += 1) {
      for (let i = 0; i + 1 < PRESS_MEN; i += 1) {
        if (random() < 0.9) recordContact(world, men[i + 1], men[i], [1, 0, 0.1 * (random() - 0.5)], 0.02);
        if (i + 2 < PRESS_MEN && random() < 0.3) recordContact(world, men[i + 2], men[i], [0.9, 0, 0.3], 0.01);
      }
      for (let i = 0; i < PRESS_MEN; i += 1) setDrive(men[i], i < PRESS_MEN / 2 ? [1, 0] : [0, 0], 1);
      solvePress(world, 1 / 60, () => 0.8);
      for (let i = 0; i < PRESS_MEN; i += 1) {
        sum += men[i].press.load + men[i].knock[0] + men[i].knock[2];
        men[i].knock[0] *= 0.9;
        men[i].knock[2] *= 0.9;
      }
    }
    return String(sum);
  },
});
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

// ---- body types (slice C6a): the tables of weapons.js, loadout.js, outfits.js, body.js and pose.js, vec, joints.js; the same workloads in unity/bench/BodyTypesBench.cs ----
{
  const { pathToFileURL } = await import('node:url');
  const { vec } = await load('src/pose.js');
  const joints = await load('src/joints.js');
  const LOADS = 10;
  const VEC_ROUNDS = 2_000_000;
  const LIMBS = 40_000;
  const wave = (i, k) => ((i * 7919 + k * 104729) % 1000) / 1000 - 0.5;
  let loadRun = 0; // each load evaluates the modules afresh (a new specifier); their own imports stay cached, as the C# reads only its five
  const fresh = (path) => import(`${pathToFileURL(join(root, path)).href}?bench=${loadRun}`);
  Object.assign(workloads, {
    'bodytypes.load': async () => {
      let sum = 0;
      for (let i = 0; i < LOADS; i += 1) {
        loadRun += 1;
        const weapons = await fresh('src/weapons.js');
        const loadout = await fresh('src/loadout.js');
        const outfits = await fresh('src/outfits.js');
        const body = await fresh('src/body.js');
        const pose = await fresh('src/pose.js');
        sum += Object.keys(weapons.WEAPONS).length + Object.keys(outfits.OUTFITS).length + Object.keys(body.PRESETS).length + Object.keys(loadout.KIT_ARMS).length + weapons.BLADES.bite + Object.keys(pose.POSE).length;
      }
      return String(sum);
    },
    'bodytypes.vec': () => {
      let sum = 0;
      const a = [0.3, -1.2, 0.7];
      const b = [-0.4, 0.9, 1.1];
      for (let i = 0; i < VEC_ROUNDS; i += 1) {
        a[0] = wave(i, 0); a[1] = wave(i, 1); b[2] = wave(i, 2);
        const c = vec.cross(a, b);
        const n = vec.normalize(vec.add(c, vec.scale(vec.sub(a, b), 0.5)));
        sum += vec.dot(n, a) + vec.length(c) + vec.lerp(a, n, 0.25)[1];
      }
      return String(sum);
    },
    'bodytypes.joints': () => {
      let sum = 0;
      const shoulder = joints.shoulderRangeOf(null);
      const blade = [0.2, 0.1, 1];
      for (let i = 0; i < LIMBS; i += 1) {
        const pelvis = [wave(i, 3), 0.95, wave(i, 4)];
        const neck = [pelvis[0] + wave(i, 5) * 0.3, 1.45, pelvis[2] + wave(i, 6) * 0.2];
        const left = [neck[0] + 0.05, 1.4, neck[2] + 0.2];
        const right = [neck[0] - 0.05, 1.4, neck[2] - 0.2];
        const axes = joints.trunkAxes(pelvis, neck, left, right);
        const elbow = [left[0] + wave(i, 7) * 0.6, left[1] - 0.25 + wave(i, 8) * 0.3, left[2] + wave(i, 9) * 0.4];
        const hand = [elbow[0] + wave(i, 10) * 0.6, elbow[1] + wave(i, 11) * 0.5, elbow[2] + wave(i, 12) * 0.5];
        const turn = joints.limbTwist(axes, 'arm', 'l', left, elbow, hand);
        sum += joints.twistExcess('arm', turn, 0.05) + joints.shoulderExcess(axes, shoulder, left, elbow) + joints.wristAngle(elbow, hand, blade);
        if (turn) sum += turn.twist + turn.elevation + turn.bend;
        if (i % 8 === 0) {
          const middle = joints.swivelIntoRange(axes, 'arm', 'l', left, elbow, hand, { bladeDir: blade, margin: 0, samples: 24, shoulder });
          sum += middle[0] + middle[1] + middle[2];
        }
      }
      return sum.toFixed(6);
    },
  });
}

const results = [];
for (const [workload, run] of Object.entries(workloads)) {
  for (let i = 0; i < WARMUPS; i += 1) await run(); // (await: a workload may be async, as bodytypes.load is)
  const times = [];
  let checksum;
  for (let i = 0; i < RUNS; i += 1) {
    globalThis.gc();
    const start = process.hrtime.bigint();
    checksum = await run();
    times.push(Number(process.hrtime.bigint() - start) / 1e6);
  }
  times.sort((a, b) => a - b);
  results.push({ workload, medianMs: Number(times[RUNS >> 1].toFixed(1)), checksum });
}
console.log(JSON.stringify({ runtime: 'node', results }));
