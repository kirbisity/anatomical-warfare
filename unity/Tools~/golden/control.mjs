// Golden for the player control's plain-value functions (slice B1a): node unity/Tools~/golden/control.mjs [--check]
// -> Assets/Hacs/Sim/Tests/Golden/control.json. Sweeps over fixed inputs, run on the live source: control.js keyStick (every set of the movement keys
// held, both flags, three throttles, two cameras), stickPace and keyThrottle (a grid of throws), attackLayout (every style), attackAt (every style
// over a grid of the pad), moveName (every move, every name, a few unnamed), attackWhere; runsteer.js wantedBend (synthetic feelers), stairBend (a
// grid of stair lines and ways) and runSteer (a fighter over a grid of places and ways on a fixed terrain of a wall, a ramp and a man in the way,
// three steps each, the state carried; a drop never, off the bent heading only, or every way). Every double as f64 ("<JS text> <bits>", run.mjs); `keys` gives each result object's key order.
// Under D35 (unity/PARITY.md) player control is held to behaviour parity: these sweeps are the cheap exact rows the brief keeps; the source's own
// tests are ported beside them (ControlPortedTests.cs). --check writes nothing and exits 1 when the committed golden differs.

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root } from './run.mjs';

const { CONTROL, MOVE_KEYS, MOVE_NAMES, attackAt, attackLayout, attackWhere, keyStick, keyThrottle, moveName, newOrders, stickPace } = await load('src/control.js');
const { RUN_STEER, runSteer, stairBend, wantedBend } = await load('src/runsteer.js');
const { MOVES, STYLES } = await load('src/moves.js');
const { createTerrain, rampOf, slabOf, wallOf } = await load('src/physics/terrain.js');

const n = (x) => f64(x);
const nOrNull = (x) => (x === null || x === undefined ? null : f64(x));
const grid = (from, to, step) => {
  const out = [];
  for (let i = 0; from + i * step <= to + 1e-9; i += 1) out.push(from + i * step);
  return out;
};

// ---- keyStick: every subset of the eight keys (in MOVE_KEYS' order), and one key the map does not have.
const keys = [...Object.keys(MOVE_KEYS), 'q'];
const cameras = [{ ahead: [1, 0], right: [0, 1] }, { ahead: [Math.cos(0.7), Math.sin(0.7)], right: [-Math.sin(0.7), Math.cos(0.7)] }];
const keyStickRows = [];
for (let mask = 0; mask < 1 << keys.length; mask += 1) {
  if (mask & (1 << 8) && mask % 7 !== 0) continue; // ('q' with a few of the sets only)
  const held = keys.filter((_, i) => mask & (1 << i));
  for (let camera = 0; camera < cameras.length; camera += 1) {
    for (const running of [false, true]) {
      for (const throttle of running ? [0, 0.4, 1, 1.7] : [1]) {
        const out = keyStick(new Set(held), cameras[camera], running, throttle);
        keyStickRows.push({ held, camera, running, throttle: n(throttle), out: out && { dir: out.dir.map(n), amount: n(out.amount) } });
      }
    }
  }
}

// ---- stickPace, keyThrottle over a grid (and the table's own thresholds).
const amounts = [-0.1, 0, ...grid(0.01, 1, 0.01), CONTROL.stick.deadZone, CONTROL.stick.fullFrom, CONTROL.stick.runFrom, 1.2, NaN];
const stickPaceRows = amounts.map((amount) => {
  const out = stickPace(amount);
  return { amount: n(amount), out: { pace: n(out.pace), running: out.running, run: n(out.run) } };
});
const keyThrottleRows = [-1, ...grid(0, 3, 0.05), NaN].map((held) => ({ held: n(held), out: n(keyThrottle(held)) }));

// ---- attackLayout over every style (and none), attackAt over the pad.
const styleNames = [...Object.keys(STYLES), 'nonesuch'];
const attackLayoutRows = styleNames.map((style) => ({ style, out: attackLayout(style).map((place) => ({ move: place.move, x: n(place.x), y: n(place.y) })) }));
const padGrid = grid(-1, 1, 0.25);
const attackAtRows = [];
for (const style of styleNames) {
  for (const x of padGrid) {
    for (const y of padGrid) {
      const out = attackAt(style, x, y);
      attackAtRows.push({ style, x: n(x), y: n(y), out: out && { move: out.move, zone: out.zone } });
    }
  }
}

// ---- moveName: every move, every name in MOVE_NAMES, and unnamed keys; '' throws in the source (words[0] is undefined).
const nameKeys = [...new Set([...Object.keys(MOVES), ...Object.keys(MOVE_NAMES), 'someNewMove', 'x', 'ABC', 'aB', ''])];
const moveNameRows = nameKeys.map((key) => {
  try {
    const out = moveName(key);
    return { key, out: { name: out.name, gloss: out.gloss } };
  } catch (error) {
    return { key, throws: error.constructor.name };
  }
});

// ---- attackWhere over its zones and a grid of x.
const attackWhereRows = [];
for (const zone of ['head', 'body', 'legs', 'arms', null]) for (const x of [-1, -0.34, -0.33, 0, 0.33, 0.34, 1, NaN]) attackWhereRows.push({ zone, x: n(x), out: attackWhere(zone, x) });

// ---- wantedBend: synthetic feelers (angle 0 and the fan either side), a wall ahead at angles and distances, walls at the sides.
const fan = [0, ...RUN_STEER.fan, ...RUN_STEER.fan.map((a) => -a)];
const wantedBendRows = [];
let caseIndex = 0;
for (const wayAngle of grid(-3, 3, 0.5)) {
  const way = [Math.cos(wayAngle), Math.sin(wayAngle)];
  for (const normalAngle of [null, ...grid(0, 6, 0.75)]) {
    for (const free of [0.1, 0.4, 0.9, 1.3, 2.5]) {
      for (const within of [undefined, 2.4]) {
        caseIndex += 1;
        const felt = fan.map((angle, i) => {
          if (angle === 0) return { angle, free, normal: normalAngle === null ? null : [Math.cos(normalAngle), Math.sin(normalAngle)], edge: false };
          // The side feelers: by the case, some near a wall, some at an edge, some clear.
          const kind = (caseIndex + i) % 4;
          const sideFree = 0.2 + ((caseIndex * 7 + i * 3) % 10) / 10;
          if (kind === 0) return { angle, free: RUN_STEER.reach, normal: null, edge: false };
          if (kind === 1) return { angle, free: sideFree, normal: [Math.cos(angle + 2.5), Math.sin(angle + 2.5)], edge: false };
          if (kind === 2) return { angle, free: sideFree, normal: null, edge: true };
          return { angle, free: sideFree * 0.5, normal: [-Math.cos(angle), -Math.sin(angle)], edge: false };
        });
        const out = within === undefined ? wantedBend(felt, way, RUN_STEER) : wantedBend(felt, way, RUN_STEER, within);
        wantedBendRows.push({
          way: way.map(n), within: within === undefined ? null : n(within),
          felt: felt.map((f) => ({ angle: n(f.angle), free: n(f.free), normal: f.normal && f.normal.map(n), edge: f.edge })),
          out: { bend: n(out.bend), engaged: n(out.engaged), glide: out.glide && out.glide.map(n), front: n(out.front) },
        });
      }
    }
  }
}

// ---- stairBend over stair lines (and none) and ways.
const stairBendRows = [];
for (const lineAngle of [null, ...grid(-3, 3, 0.6)]) {
  const line = lineAngle === null ? null : { way: [Math.cos(lineAngle), Math.sin(lineAngle)], steep: 0.3 };
  for (const wayAngle of grid(-3.1, 3.1, 0.2)) {
    const way = [Math.cos(wayAngle), Math.sin(wayAngle)];
    stairBendRows.push({ line: line && { way: line.way.map(n), steep: n(line.steep) }, way: way.map(n), out: n(stairBend(line, way)) });
  }
}

// ---- runSteer on a fixed terrain: a floor, a wall along x at z = 0 (x 0..20), a ramp rising along +z beyond it (a stair's line), and a man on his feet in
// the way; the runner over a grid of places, ways and speeds, three steps of 1/60 s each with the state carried (the bend eases in).
const solids = [slabOf([10, -6], [30, 16], 0), wallOf([10, 0], [20, 0.4], 0, 3), rampOf([4, -8], [3, 4], 0, 1.2)];
const terrain = createTerrain(solids);
const other = { state: 'up', root: [9, -2], dormant: undefined, mount: null };
const runSteerRows = [];
for (const x of [2, 4, 6, 9]) {
  for (const z of [-0.8, -1.6, -2.4, -8]) {
    for (const wayAngle of grid(-2.8, 2.8, 0.7)) {
      for (const speed of [0, 3, 7]) {
        for (const drop of ['none', 'bent', 'all']) {
          const way = [Math.cos(wayAngle), Math.sin(wayAngle)];
          const fighter = { root: [x, z], lift: z === -8 ? 0.3 : 0, rootVelocity: [speed * way[0], speed * way[1]], air: false };
          const world = { arena: { terrain }, fighters: [fighter, other] };
          const state = { bend: 0 };
          const steps = [];
          for (let step = 0; step < 3; step += 1) {
            const out = runSteer(world, fighter, state, way, 1 / 60, { drops: (dir) => drop === 'all' || (drop === 'bent' && dir[0] > way[0] + 1e-9) });
            steps.push({ out: out.map(n), bend: n(state.bend), speedCap: nOrNull(state.speedCap) });
          }
          runSteerRows.push({ root: fighter.root.map(n), lift: n(fighter.lift), rootVelocity: fighter.rootVelocity.map(n), way: way.map(n), drop, steps });
        }
      }
    }
  }
}

const data = {
  keys: {
    newOrders: Object.keys(newOrders()),
    keyStick: Object.keys(keyStick(new Set(['w']), cameras[0])),
    stickPace: Object.keys(stickPace(0.5)),
    attackLayout: Object.keys(attackLayout('boxing')[0]),
    attackAt: Object.keys(attackAt('boxing', 0, 0)),
    moveName: Object.keys(moveName('jab')),
    attackWhere: Object.keys(attackWhere('head', 0)),
    wantedBend: Object.keys(wantedBend([{ angle: 0, free: 3, normal: null, edge: false }], [1, 0], RUN_STEER)),
  },
  cameras: cameras.map((camera) => ({ ahead: camera.ahead.map(n), right: camera.right.map(n) })),
  terrain: solids,
  other: { state: other.state, root: other.root.map(n) },
  keyStick: keyStickRows,
  stickPace: stickPaceRows,
  keyThrottle: keyThrottleRows,
  attackLayout: attackLayoutRows,
  attackAt: attackAtRows,
  moveName: moveNameRows,
  attackWhere: attackWhereRows,
  wantedBend: wantedBendRows,
  stairBend: stairBendRows,
  runSteer: runSteerRows,
};

const outFile = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Golden', 'control.json');
const text = `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/control.mjs', tables: data }, null, 2)}\n`;
if (process.argv.includes('--check')) {
  let before = null;
  try {
    before = readFileSync(outFile, 'utf8').replace(/\r\n/g, '\n');
  } catch {}
  if (before !== text) {
    console.error('golden/control.mjs --check: Tests/Golden/control.json is out of date (run node unity/Tools~/golden/control.mjs)');
    process.exit(1);
  }
  console.log('control.json is up to date');
} else {
  const { writeGolden } = await import('./run.mjs');
  writeGolden('control', data);
  const rows = Object.entries(data).filter(([, v]) => Array.isArray(v) && v.length && !('kind' in v[0])).map(([name, v]) => `${name} ${v.length}`);
  console.log(`wrote control.json: ${rows.join(', ')}`);
}
