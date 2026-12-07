// Golden data for slice C7.5d's pure helpers (src/physics/fieldworks.js, groundplan.js, stepover.js, brush.js, ladders.js), where the phase
// probes (Tests/Probes~/c7-5d-field) do not reach them or reach them on few inputs: node unity/Tools~/golden/field.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/field.json
//
// - works: the ground of six arenas' works (Agincourt's soft ground, walls and stakes and Qi Jiguang's wandering ditches as scenarios.js
//   makes them, which the C# test loads from the committed probe records; the fieldworks tests' DITCH and palisade, its bending ditch and
//   its rolling ground field, which the C# test builds): at seeded points reliefAt, softAt (the area's index and the share), standingWater,
//   looseFloor, worksSurface, faceOutside at three heights; over seeded pairs faceBetween, climbedDistance, walkingDistance. sinkage on
//   each soft area for a spread of loads and contacts.
// - mud: slogCost and spentPace for a spread of bodies, sinkings and paces; horseFounders for a spread of horses.
// - stepover: stepReach, leapOver, clearStep (on `crossing` and `crossed`), clearHeight, alongCrossing on seeded runs.
// - brush: sweepShare, heldOffAt, brushKeepsOff on seeded motions.
// - groundplan: groundplan.test.js's TOWN: makeGroundPlan's grid (its open bits and Float32 floor), spreadGround from seeds for a man and
//   a horse, groundOpen and clearOnGround at seeded points.
// - ladders: a story wall's ladders (story/ground/walls.js wallWorks, createLadders on a world with no men), each as the source makes it,
//   and ladderPlace and ladderQueuePlace along it.
// - mire: mireStep (the Mire phase) on Agincourt's ground for one man at a time, at the soft places' edges (a share of the place below 1,
//   which no probe record has a mired man on), well inside them and off them: his sinking, footing, stance, feet's floors, wading and
//   wind after the first step and the fortieth.
// - heap: walkfield.js's open set (walkHeapPush, walkHeapPop: module-private, taken from the source text with their module variables)
//   over a fixed sequence of pushes and pops with many equal keys, past its first 1024 entries: the order things come off.
//
// Every number is f64 "<JS text> <bits hex>" (run.mjs); null is null; strings are themselves. The seeded inputs are written too.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`field golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const FW = await load('src/physics/fieldworks.js');
const GP = await load('src/physics/groundplan.js');
const SO = await load('src/physics/stepover.js');
const BR = await load('src/physics/brush.js');
const LD = await load('src/physics/ladders.js');
const { createTerrain, slabOf, wallOf } = await load('src/physics/terrain.js');
const { scenarioWorld } = await load('src/scenarios.js');
const { wallWorks } = await load('src/story/ground/walls.js');

/** mulberry32: the golden's own seeded numbers in [0, 1). */
function seeded(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
const F = (xs) => xs.map(f64);

// ---- works -------------------------------------------------------------------------------------------------------------------------------------
const PROFILE = [[-2.4, 0], [-1.6, -1.2], [-0.5, -1.2], [0.3, 0.7], [1.5, 0.7], [2.6, 0]];
const BENT = [[-1, 0], [-0.5, -0.6], [0, -0.6], [0.5, 0]];
const groundField = () => {
  const nu = 8;
  const heights = [];
  for (let j = 0; j <= 1; j += 1) for (let i = 0; i <= nu; i += 1) heights.push(0.3 * Math.sin((i / nu) * 2 * Math.PI));
  return { at: [0, 0], size: [40, 12], cells: [nu, 1], heights };
};
const ARENAS = [
  { name: 'agincourt', arena: scenarioWorld('agincourt', 1).arena, world: scenarioWorld('agincourt', 1) },
  { name: 'qiJiguang', arena: scenarioWorld('qiJiguang', 1).arena, world: scenarioWorld('qiJiguang', 1) },
  { name: 'ditch', arena: { halfX: 25, halfZ: 12, works: { ditches: [{ from: [4, -12], to: [4, 12], profile: PROFILE }] } } },
  { name: 'fence', arena: { halfX: 20, halfZ: 12, works: { walls: [{ points: [[4, -10], [4, 12]], height: 1.8, kind: 'palisade', gaps: [[14, 15.1]] }] } } },
  { name: 'bent', arena: { halfX: 10, halfZ: 8, works: { ditches: [{ points: [[0, -6, 1, 1], [0.6, 0, 1.5, 2], [0, 6, 1, 1]], profile: BENT }] } } },
  { name: 'field', arena: { halfX: 20, halfZ: 6, works: { ground: [groundField()] } } },
  // A story wall's rampart alone (climbing.test.js `bare`): a sheer face (faceOutside, faceBetween), its points within 6 m of the face.
  { name: 'rampart', arena: { halfX: 15, halfZ: 9, works: { ditches: wallWorks({ x: 1, z: [-9, 9], height: 4.5, ladders: [0] }).works.ditches } }, near: [1.3, 1.2] },
];
const HEIGHTS = [0, 0.8, 2];
const works = [];
const sinkage = [];
for (const [n, { name, arena, world, near: line }] of ARENAS.entries()) {
  const random = seeded(100 + n);
  const compiled = FW.worksOf(arena);
  const hx = arena.halfX;
  const hz = arena.halfZ;
  // (`near`: [x, m]: points within m of the line x = x, where the face is.)
  const at = () => [line ? line[0] + (random() * 2 - 1) * line[1] : (random() * 2 - 1) * hx, (random() * 2 - 1) * hz];
  const points = Array.from({ length: 300 }, at);
  const pairs = Array.from({ length: 150 }, () => {
    const from = at();
    const near = random() < 0.5;
    const to = near ? [from[0] + (random() - 0.5) * 0.6, from[1] + (random() - 0.5) * 0.6] : at();
    return [...from, ...to];
  });
  const soft = (x, z) => {
    const spot = FW.softAt(compiled, x, z);
    return spot ? [compiled.soft.indexOf(spot.area), f64(spot.share)] : null;
  };
  works.push({
    name,
    // (The rampart's ditches as wallWorks makes them, and the field's heights as Math.sin makes them, for the C# test to build: its own sin
    // may differ from V8's in the last bit.)
    ...(name === 'rampart' ? { ditches: arena.works.ditches.map((d) => ({ from: F(d.from), to: F(d.to), profile: d.profile.map(F) })) } : {}),
    ...(name === 'field' ? { groundHeights: F(arena.works.ground[0].heights) } : {}),
    points: points.map(F),
    relief: points.map(([x, z]) => f64(FW.reliefAt(compiled, x, z))),
    soft: points.map(([x, z]) => soft(x, z)),
    water: points.map(([x, z]) => f64(FW.standingWater(FW.softAt(compiled, x, z)))),
    loose: points.map(([x, z]) => f64(FW.looseFloor(compiled, x, z))),
    surface: points.map(([x, z]) => FW.worksSurface(compiled, x, z)),
    heights: F(HEIGHTS),
    face: points.map(([x, z]) => HEIGHTS.map((h) => {
      const out = FW.faceOutside(compiled, x, z, h);
      return out ? F([...out.at, ...out.up]) : null;
    })),
    pairs: pairs.map(F),
    between: pairs.map(([a, b, c, d]) => f64(FW.faceBetween(compiled, [a, b], [c, d]))),
    climbed: pairs.map(([a, b, c, d]) => f64(FW.climbedDistance(compiled, [a, b], [c, d]))),
    walking: pairs.map(([a, b, c, d]) => f64(FW.walkingDistance(world ?? { arena }, [a, b], [c, d]))),
  });
  for (const [index, area] of compiled.soft.entries()) {
    for (const kg of [0, 1, 55.5, 80, 112.25, 140, 400]) {
      for (const contact of [undefined, 0.012, 0.05, 0.3]) sinkage.push({ arena: name, area: index, kg: f64(kg), contact: contact === undefined ? null : f64(contact), value: f64(FW.sinkage(area, kg, contact)) });
    }
  }
}

// ---- mud: a man's slog, a horse's foundering ----------------------------------------------------------------------------------------------------
const mud = { slog: [], spent: [], founders: [] };
{
  const random = seeded(7);
  for (let k = 0; k < 120; k += 1) {
    const body = { massKg: 50 + random() * 70, aerobic: k % 7 === 0 ? 0 : 0.6 + random() * 0.8 };
    const rootVelocity = [(random() - 0.5) * 6, (random() - 0.5) * 6];
    const sunk = k % 9 === 0 ? 0 : random() * 0.3;
    const speed = k % 3 === 0 ? null : random() * 4;
    const fighter = { body, rootVelocity };
    mud.slog.push({ massKg: f64(body.massKg), aerobic: f64(body.aerobic), rootVelocity: F(rootVelocity), sunk: f64(sunk), speed: speed === null ? null : f64(speed), value: f64(speed === null ? FW.slogCost(fighter, sunk) : FW.slogCost(fighter, sunk, speed)) });
    const recovery = random() * 12;
    if (k % 2 === 0) mud.spent.push({ massKg: f64(body.massKg), aerobic: f64(body.aerobic), sunk: f64(sunk), recovery: f64(recovery), value: f64(FW.spentPace(fighter, sunk, recovery)) });
  }
  for (let k = 0; k < 80; k += 1) {
    const horse = { state: k % 11 === 0 ? 'down' : 'up', withers: 1.3 + random() * 0.4, speed: (random() - 0.2) * 14, paces: { walk: 1.6, gallop: 8 + random() * 6 } };
    const sunk = k % 5 === 0 ? 0 : random() * 0.5;
    mud.founders.push({ state: horse.state, withers: f64(horse.withers), speed: f64(horse.speed), walk: f64(horse.paces.walk), gallop: f64(horse.paces.gallop), sunk: f64(sunk), value: f64(FW.horseFounders(horse, sunk)) });
  }
}

// ---- stepover --------------------------------------------------------------------------------------------------------------------------------------
const stepover = { reach: [], leap: [], clear: [], height: [], along: [] };
{
  const random = seeded(11);
  const fighterOf = () => {
    const fighter = { body: { lengths: { thigh: 0.38 + random() * 0.1, shank: 0.36 + random() * 0.1 }, gear: { foot: random() < 0.3 ? 1.2 : 0.5 + random() * 0.5 } }, root: [(random() - 0.5) * 10, (random() - 0.5) * 10] };
    if (random() < 0.5) fighter.mired = { sunk: random() * 0.2, footing: 0.4 + random() * 0.6 };
    return fighter;
  };
  const fighterOut = (fighter) => ({ thigh: f64(fighter.body.lengths.thigh), shank: f64(fighter.body.lengths.shank), foot: f64(fighter.body.gear.foot), footing: fighter.mired ? f64(fighter.mired.footing) : null, root: F(fighter.root) });
  for (let k = 0; k < 60; k += 1) {
    const fighter = fighterOf();
    const legs = k % 4 === 0 ? null : { l: random() * 1.2 - 0.1, r: random() };
    const reach = legs ? SO.stepReach(fighter, legs) : SO.stepReach(fighter);
    stepover.reach.push({ fighter: fighterOut(fighter), legs: legs ? F([legs.l, legs.r]) : null, value: F([reach.rise, reach.span]) });
  }
  for (let k = 0; k < 120; k += 1) {
    const fighter = fighterOf();
    const model = { height: k % 13 === 0 ? 0 : 0.1 + random() * 0.5, v: 2 + random() * 2, cost: random() * 30 };
    const crossing = { from: random() * 3 - 0.5, to: 0, height: random() * 0.6 };
    crossing.to = crossing.from + random() * 1.2;
    const pace = k % 17 === 0 ? 0 : random() * 6;
    const leap = SO.leapOver(fighter, model, crossing, pace);
    stepover.leap.push({ fighter: fighterOut(fighter), model: F([model.height, model.v, model.cost]), crossing: F([crossing.from, crossing.to, crossing.height]), pace: f64(pace), value: leap ? F([leap.rise, leap.up, leap.flight, leap.runUp, leap.cost]) : null });
  }
  const runOf = () => {
    const angle = random() * Math.PI * 2;
    const from = random() * 2 - 0.5;
    return {
      from, to: from + 0.1 + random() * 1.2, height: random() * 0.5, ox: (random() - 0.5) * 4, oz: (random() - 0.5) * 4, dx: Math.cos(angle), dz: Math.sin(angle),
      seen: random() < 0.85, how: ['step', 'pick', 'leap', 'onto'][Math.floor(random() * 4)], reach: { rise: random() * 0.5, span: 0.4 + random() * 0.8 },
    };
  };
  const runOut = (run) => (run ? { numbers: F([run.from, run.to, run.height, run.ox, run.oz, run.dx, run.dz, run.reach.rise, run.reach.span]), seen: run.seen, how: run.how } : null);
  for (let k = 0; k < 300; k += 1) {
    const crossing = random() < 0.8 ? runOf() : null;
    const crossed = random() < 0.4 ? runOf() : null;
    const base = crossing ?? crossed ?? runOf();
    const along = (random() - 0.3) * 3;
    const length = (random() - 0.2) * 1.4;
    const side = (random() - 0.5) * 0.4;
    const from = [base.ox + base.dx * along - base.dz * side, random() * 0.1, base.oz + base.dz * along + base.dx * side];
    const to = [from[0] + base.dx * length, random() * 0.1, from[2] + base.dz * length];
    const stride = k % 3 === 0 ? null : random() * 1.5;
    const clear = stride === null ? SO.clearStep({ crossing, crossed }, from, to) : SO.clearStep({ crossing, crossed }, from, to, stride);
    stepover.clear.push({ crossing: runOut(crossing), crossed: runOut(crossed), from: F(from), to: F(to), stride: stride === null ? null : f64(stride), value: clear ? F([...clear.to, clear.lift, clear.from, clear.until, clear.seconds]) : null });
  }
  for (let k = 0; k < 120; k += 1) {
    const clear = { lift: random() * 0.5, from: random() * 0.8 - 0.1, until: 0 };
    clear.until = clear.from + random() * 0.9;
    const t = k % 10 === 0 ? (k % 20 === 0 ? 0 : 1) : random();
    stepover.height.push({ clear: F([clear.lift, clear.from, clear.until]), t: f64(t), value: f64(SO.clearHeight(clear, t)) });
  }
  for (let k = 0; k < 40; k += 1) {
    const fighter = fighterOf();
    const run = runOf();
    const at = k % 2 ? null : [(random() - 0.5) * 10, (random() - 0.5) * 10];
    stepover.along.push({ root: F(fighter.root), run: F([run.ox, run.oz, run.dx, run.dz]), at: at ? F(at) : null, value: f64(at ? SO.alongCrossing(fighter, run, ...at) : SO.alongCrossing(fighter, run)) });
  }
}

// ---- brush -----------------------------------------------------------------------------------------------------------------------------------------
const brush = { sweep: [], heldOff: [], keepsOff: [] };
{
  const random = seeded(13);
  const v3 = (scale) => [(random() - 0.5) * scale, (random() - 0.5) * scale, (random() - 0.5) * scale];
  for (let k = 0; k < 150; k += 1) {
    const dir = v3(2);
    const blade = k % 5 === 0 ? null : v3(k % 3 === 0 ? 0.6 : 12);
    const against = k % 4 === 0 ? null : v3(6);
    brush.sweep.push({ dir: F(dir), blade: blade ? F(blade) : null, brush: against ? F(against) : null, value: f64(BR.sweepShare({ dir }, blade, against)) });
  }
  for (let k = 0; k < 30; k += 1) {
    const along = random() * 3;
    brush.heldOff.push({ along: f64(along), value: f64(BR.heldOffAt({ caught: { along } })) });
  }
  for (let k = 0; k < 120; k += 1) {
    const bearer = { root: [(random() - 0.5) * 6, (random() - 0.5) * 6] };
    const man = { caught: { by: 0, along: random() * 2.5 }, root: k % 15 === 0 ? [...bearer.root] : [(random() - 0.5) * 6, (random() - 0.5) * 6] };
    const wanted = [(random() - 0.5) * 6, (random() - 0.5) * 6];
    const out = BR.brushKeepsOff({ fighters: [bearer] }, man, wanted);
    brush.keepsOff.push({ bearer: F(bearer.root), man: F(man.root), along: f64(man.caught.along), wanted: F(wanted), same: out === wanted, value: F(out) });
  }
}

// ---- groundplan ------------------------------------------------------------------------------------------------------------------------------------
const groundplan = {};
{
  const terrain = createTerrain([slabOf([0, 0], [30, 20], 0, { bottom: -2 }), wallOf([0, 0], [8, 6], -1, 4), wallOf([-8.2, -6], [12.4, 0.5], -1, 2.6), wallOf([8.2, -6], [12.4, 0.5], -1, 2.6)]);
  const plan = GP.makeGroundPlan(terrain, 15, 10);
  const random = seeded(17);
  const seeds = [0, 1, 2].map(() => Math.floor(random() * plan.nx * plan.nz));
  groundplan.grid = F([plan.cell, plan.nx, plan.nz, plan.x0, plan.z0]);
  groundplan.open = Array.from(plan.open).join('');
  groundplan.floor = Array.from(plan.floor, f64);
  groundplan.seeds = seeds;
  groundplan.man = Array.from(GP.spreadGround(plan, seeds, 1), f64);
  groundplan.horse = Array.from(GP.spreadGround(plan, seeds.slice(0, 1), 2), f64);
  const at = () => [(random() * 2 - 1) * 16, (random() * 2 - 1) * 11];
  groundplan.points = Array.from({ length: 200 }, () => {
    const [x, z] = at();
    return { at: F([x, z]), man: GP.groundOpen(plan, x, z, 1), horse: GP.groundOpen(plan, x, z, 2) };
  });
  groundplan.clear = Array.from({ length: 200 }, (_, k) => {
    const a = at();
    const b = k % 4 === 0 ? [a[0] + (random() - 0.5) * 2, a[1] + (random() - 0.5) * 2] : at();
    return { a: F(a), b: F(b), man: GP.clearOnGround(plan, a, b), horse: GP.clearOnGround(plan, a, b, 2) };
  });
}

// ---- ladders ---------------------------------------------------------------------------------------------------------------------------------------
const ladders = [];
{
  const random = seeded(19);
  const specs = [{ x: 1, z: [-9, 9], height: 4.5, ladders: [0] }, { x: -3, z: [-12, 12], height: 6, base: 0.5, ladders: [-6, 2, 7.5] }];
  for (const spec of specs) {
    const { works } = wallWorks(spec);
    const made = LD.createLadders({ fighters: [] }, { works });
    for (const ladder of made) {
      const place = Array.from({ length: 20 }, (_, k) => {
        const up = k === 0 ? 0 : random() * (ladder.height + 2);
        const lane = k % 3 === 0 ? null : Math.floor(random() * 2);
        return { up: f64(up), lane: lane === null ? null : f64(lane), value: F(lane === null ? LD.ladderPlace(ladder, up) : LD.ladderPlace(ladder, up, lane)) };
      });
      const queue = Array.from({ length: 12 }, (_, k) => {
        const lane = k % 2;
        const depth = Math.floor(random() * 5);
        const up = k % 4 === 3;
        return { lane: f64(lane), depth: f64(depth), up, value: F(LD.ladderQueuePlace(ladder, lane, depth, up)) };
      });
      ladders.push({
        ladder: { index: ladder.index, x: f64(ladder.x), z: f64(ladder.z), base: f64(ladder.base), height: f64(ladder.height), run: f64(ladder.run), u: F(ladder.u), out: F(ladder.out), head: F(ladder.head), foot: F(ladder.foot), footOut: f64(ladder.footOut), attackers: ladder.attackers },
        place,
        queue,
      });
    }
  }
}

// ---- mire: the Mire phase for one man on Agincourt's ground ---------------------------------------------------------------------------------------
const mire = [];
{
  const { arena } = ARENAS[0];
  const compiled = FW.worksOf(arena);
  const BODIES = [{ massKg: 72, heightM: 1.72, aerobic: 1.1 }, { massKg: 118, heightM: 1.8, aerobic: 0.9 }];
  const STEPS = [1, 40];
  const manAt = ([x, z], body, stepping) => ({
    id: 0, corner: 'blue', state: 'up', root: [x, z], rootVelocity: [1.4, 0.3], stamina: 80, lift: 0,
    body: { massKg: body.massKg, heightM: body.heightM, aerobic: body.aerobic, gear: { foot: 1, accel: 1 } },
    weapon: null, mount: null, dormant: false, jump: null, climbing: null, crawling: false, mired: null, wading: null,
    feet: {
      l: { index: 0, planted: [x - 0.12, 0, z + 0.05], step: null },
      r: { index: 1, planted: [x + 0.12, 0, z - 0.05], step: stepping ? { from: [x + 0.12, 0, z - 0.05], to: [x + 0.5, 0, z + 0.1] } : null },
    },
  });
  const opt = (v) => (v === undefined || v === null ? null : f64(v));
  const stateOf = (world, man) => {
    const { l, r } = man.feet;
    const w = man.wading;
    return {
      sunk: f64(man.mired.sunk), footing: f64(man.mired.footing), lift: f64(man.lift),
      floors: [opt(l.floor), opt(r.floor), opt(r.step?.floorFrom), opt(r.step?.floorTo)],
      gear: F([man.body.gear.foot, man.body.gear.accel]),
      wading: w ? { drag: F([w.drag.depth, w.drag.foot, w.drag.accel, w.drag.act, w.drag.viscosity]), act: f64(w.act), base: F([w.base.foot, w.base.accel]), set: F([w.set.foot, w.set.accel]) } : null,
      stamina: f64(man.stamina), smother: f64(world.worksState.smother),
    };
  };
  // (Agincourt's one soft place is the whole field, its `edge` 0.1 m: from its west edge in, a share of 0.15, 0.5 and 0.85 of the place,
  // and 3 edges in, all of it; from its south edge, 0.3 and 0.7; and just off it.)
  const spots = [];
  for (const area of compiled.soft) {
    const x = (area.x[0] + area.x[1]) / 2;
    const z = (area.z[0] + area.z[1]) / 2;
    for (const f of [0.15, 0.5, 0.85, 3]) spots.push([area.x[0] + area.edge * f, z]);
    for (const f of [0.3, 0.7]) spots.push([x, area.z[0] + area.edge * f]);
    spots.push([area.x[0] - 0.5, z]);
  }
  if (spots.length === 0 || FW.softAt(compiled, ...spots[spots.length - 1])) throw new Error('mire: Agincourt has no soft place, or the spot off it is on one');
  for (const [s, spot] of spots.entries()) {
    for (const [b, body] of BODIES.entries()) {
      const stepping = (s + b) % 2 === 1;
      const man = manAt(spot, body, stepping);
      const world = { time: 0, arena, fighters: [man], events: [] };
      const soft = FW.softAt(compiled, spot[0], spot[1]);
      const states = [];
      for (let step = 1; step <= STEPS[STEPS.length - 1]; step += 1) {
        FW.mireStep(world, 1 / 60);
        if (STEPS.includes(step)) states.push(stateOf(world, man));
      }
      mire.push({ at: F(spot), share: soft ? f64(soft.share) : null, body: F([body.massKg, body.heightM, body.aerobic]), stepping, steps: STEPS, states });
    }
  }
}

// ---- heap: walkfield.js's open set, its own code ----------------------------------------------------------------------------------------------------
const heap = { ops: [], pops: [] };
{
  // (From `let walkHeapKeys` to the end of walkHeapPop, compiled alone: the module's variables are the closure's.)
  const text = readFileSync(join(root, 'src/physics/walkfield.js'), 'utf8').replace(/\r\n/g, '\n');
  const start = text.indexOf('let walkHeapKeys');
  const pop = text.indexOf('function walkHeapPop(');
  const end = text.indexOf('\n}\n', pop);
  if (start < 0 || pop < start || end < 0) throw new Error('walkfield.js: the walk heap is not where it was');
  const H = new Function(`"use strict";\n${text.slice(start, end + 2)}\nreturn { push: walkHeapPush, pop: walkHeapPop, top: () => walkHeapTop, size: () => walkHeapSize };`)();
  const random = seeded(23);
  let node = 0;
  const popOne = () => {
    heap.ops.push(null);
    const off = H.pop();
    heap.pops.push([off, f64(H.top())]);
  };
  // (1200 pushes first, past the arrays' 1024; then pushes and pops by turns, a key one of twelve values, so most keys are tied; then drained.)
  for (let k = 0; k < 3600; k += 1) {
    if (k < 1200 || H.size() === 0 || random() < 0.5) {
      const key = Math.floor(random() * 12) / 2;
      heap.ops.push(f64(key));
      H.push(key, node);
      node += 1;
    } else popOne();
  }
  while (H.size() > 0) popOne();
}

writeGolden('field', { works, sinkage, mud, stepover, brush, groundplan, ladders, mire, heap });
