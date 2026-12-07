// Call goldens for slice A2 (C7.1d: physics.js's hands and grips :480-910, the weapon's intent :1238-1893 but easeRunPose's :1477-1505,
// the rider's reach :2768-2944, the world changing after world 0 :2189-2290): real calls from fights, each with the engine's state as it
// was entered, its arguments, what it returned and the state after, for A2GoldenTests (C#: load the record, run the port on the same
// arguments, save, compare byte for byte).
//
//   node unity/Tools~/probes-a2.mjs                    writes unity/Assets/Hacs/Sim/Tests/Probes~/a2/ for the fights in FIXTURES
//   node unity/Tools~/probes-a2.mjs --check            writes them again into a temporary folder and fails (exit 1) unless byte for byte the
//                                                      same (the JSON inside each record's .gz)
//   node unity/Tools~/probes-a2.mjs --survey <fight> [--steps n]   the calls one fight makes, by function and by the branch they take (no files)
//   node unity/Tools~/probes-a2.mjs --fight <fight> --out <dir> --seen <file>   one fight's calls, in this process (what the modes above run)
//
// How a call is taken (probes-a2-hooks.mjs wraps each function of the slice as physics.js loads, its source hash-checked): the call's
// `sig` (SIGNS below: what its branches turn on, read from its arguments as it is entered) is new to the fixture set (across the fights, in
// order: `--seen` carries the count between the fights' processes) and the function has fewer than CAP calls taken. Then, in the order the
// call runs:
// - `before`: the probe record `{ world, engine, memo, tables }` (probe/root.mjs at the step level, as the intent stage's) as the call is
//   entered. A loose intent among the arguments (the one updateIntent is building, not yet `fighter.intent`: SWAPS) is written in the
//   fighter's `intent` for the record, and his own intent's `bank` (the one thing the slice reads of it: runTrunk) is kept in the call's
//   `swap`; the C# puts it back the same way.
// - `args`: each argument as a path into the record where it is one of the world's objects (`{ "p": "fighters[1].weapon" }`), a table
//   row by its key (`{ "style": "longsword" }`, `{ "move": "jab" }`, `{ "weapon": "katana" }`), else by value; `result` the same, read
//   after the call (paths into the after state).
// - `after`: the sha256 of the record as the call returns (with the same intent written in).
// Encoding of a value (golden/ai-fns.mjs): a number "<JS text> <bits hex>", a string itself, true/false, null, undefined {"u":0}, an array a
// JSON array, an object {"o": {key: value}} in Object.keys order. Records are kept gzipped (level 9; probes-c7-5d-field.mjs) under
// <fight>/<sha256 of the record>.json.gz, one file per distinct record; <fight>/index.json lists the calls.

import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync, gzipSync } from 'node:zlib';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'a2');
const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/**
 * The committed set, in the order calls are taken (a branch taken in an earlier fight is not taken again): `records`, the most distinct
 * records a fight keeps (a call whose record would be one more is passed over, its branch left for a later fight); `only`, the functions a
 * fight is there for (the corpus fights that alone call them: the survey of all 373, scratchpad a2/survey), taken only while none of their
 * calls is. The duels, the 2v2, the staff, the colosseum and the knight's ride first; the battle (Qi Jiguang's) late. (Sarhu at 60 took no
 * call in its 240 steps that the fights before it had not: dropped.)
 */
const FIXTURES = [
  { key: 'duel', records: 14 },
  { key: '2v2', records: 10 },
  { key: 'staff', records: 5 },
  { key: 'colosseum', records: 10 },
  { key: 'ride-knight', records: 10 },
  { key: 'pair:plate:plate', records: 3, only: ['goToGrips', 'halfGuard'] },
  { key: 'mirror:ronin', records: 4, only: ['regrip', 'offBladeIntent'] },
  { key: 'ride:samurai', records: 2, only: ['shareAgain', 'startPickup'] },
  { key: 'matrix:katana:knight', records: 4, only: ['styleForWeapon', 'unloadBlade', 'reloadBlade', 'drawForFinisher', 'restoreAfterFinisher', 'releaseWeapon'] },
  { key: 'mirror:combatBot', records: 2, only: ['useMounted'] },
  { key: 'mirror:maximilian', records: 3, only: ['withinSwing', 'couchedGap', 'couchedNear'] },
  { key: 'ride:bat', records: 3, only: ['pitchedSwing', 'closeCut'] },
  { key: 'scenario:qiJiguang', records: 3, only: ['changeHands', 'quatFromBasis', 'startPickup'] },
  { key: 'artillery:file', records: 1, only: ['shedStandard'] },
];

/** Calls taken per function over the whole set, at most. */
const CAP = 8;
/** In a battle (a record of ~2 MB), at most this many per function. */
const BATTLE_CAP = 2;

/** The intent argument updateIntent is building, for the functions that take it: [the fighter's index, the intent's] in the arguments. */
const SWAPS = { coverArms: [1, 2], weaponIntent: [1, 2], pairedGun: [1, 2], heldOut: [0, 2], offBladeIntent: [1, 2] };

// ---- the fights ------------------------------------------------------------------------------------------------------------------------

function fights(S) {
  const loop = (steps) => (world) => {
    for (let index = 0; index < steps; index += 1) {
      S.thinkAll(world, 1 / 60);
      S.step(world, 1 / 60);
    }
  };
  const corpusFight = (key) => () => {
    const fight = S.corpus(S, key)[0];
    if (!fight) throw new Error(`probes-a2: no corpus fight ${key}`);
    return { make: () => fight.make(), drive: (world) => fight.drive(world), table: Boolean(fight.table) };
  };
  return {
    // stepdump.mjs's: the duel (plate against tosei, seed 7), the 2v2, the staff smash, Sarhu at 60.
    duel: () => ({ make: () => S.cases.duel('plate', 'tosei', 7), drive: loop(900) }),
    '2v2': () => ({ make: () => S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7), drive: loop(900) }),
    staff: corpusFight('staff:1.5:true'),
    sarhu60: () => ({ make: () => S.cases.scaledBattle('sarhu', 60, 1), drive: loop(240) }),
    // The flagship colosseum duel (probes-c7-1.mjs FLAGSHIP): murmillo against retiarius, seed 152, through createSim.
    colosseum: () => ({
      make: () => S.sim.createSim({
        mode: 'sandbox', scenario: null, muster: null,
        entries: [{ inputs: structuredClone(S.cases.WARRIOR.get('murmillo')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('retiarius')), corner: 'blue' }],
        seed: 152, place: 'colosseum', general: null, battleMode: false, simQuality: 'high',
      }),
      drive: loop(900),
    }),
    'ride-knight': corpusFight('ride:knight'),
  };
}

const setupOf = (S, key) => {
  const table = fights(S);
  if (table[key]) return table[key]();
  return { make: () => S.corpus(S, key)[0].make(), drive: (world) => S.corpus(S, key)[0].drive(world), table: Boolean(S.corpus(S, key)[0]?.table) };
};

// ---- what a call's branches turn on (its `sig`) -------------------------------------------------------------------------------------------

const kindOf = (weapon) => (!weapon ? '-' : `${weapon.held ? 'h' : 'd'}${weapon.spec?.ranged ? 'R' : ''}${weapon.spec?.mounted ? 'M' : ''}${weapon.spec?.bow ? 'B' : ''}${weapon.spec?.leadAhead ? 'L' : ''}${weapon.spec?.hands ?? ''}`);
const stroke = (s) => (!s ? '-' : `${s.spec.path}/${s.spec.mode}/${s.load > 0 ? 'load' : s.t < s.spec.windup ? 'wind' : s.t <= s.spec.extendUntil ? 'out' : 'back'}${s.spec.couched ? '/c' : ''}${s.low ? '/low' : ''}`);

/** The body's particle indices (body.js P), for the signs that read a fighter's points: set as the source loads (loadAll). */
let PARTICLE = null;

/**
 * runGait's: whether its foot spread is clamped (`Math.min(1, ...)`, physics.js:1424), which hides the arithmetic before it. The forward
 * is yawRotate([1, 0, 0], yaw) written out (calling yawRotate would move its cached angle before the record is taken).
 */
function spreadClamped(f) {
  const forward = [Math.cos(f.yaw), 0, -Math.sin(f.yaw)];
  const ahead = (index) => (f.x[index * 3] - f.x[PARTICLE.pelvis * 3]) * forward[0] + (f.x[index * 3 + 2] - f.x[PARTICLE.pelvis * 3 + 2]) * forward[2];
  return Math.abs(ahead(PARTICLE.rFoot) - ahead(PARTICLE.lFoot)) >= 0.5 * f.body.heightM;
}

const SIGNS = {
  goToGrips: ([, f]) => `${kindOf(f.weapon)}|${f.state}|${Boolean(f.mount)}|${Boolean(f.offWeapon?.held)}`,
  regrip: ([, key]) => key,
  fitToSaddle: ([, f]) => `${kindOf(f.weapon)}|${Boolean(f.mount)}|${Boolean(f.weapon?.saddled)}`,
  shareAgain: () => '',
  changeHands: ([, f]) => `${f.state}|${f.offWeapon?.kind}`,
  releaseWeapon: ([, f, reason, , weapon]) => `${reason}|${weapon === undefined || weapon === f.weapon ? 'main' : 'off'}|${f.punch?.spec.path}`,
  quatFromBasis: ([x, y, z]) => (x[0] + y[1] + z[2] > 0 ? 't' : x[0] > y[1] && x[0] > z[2] ? 'x' : y[1] > z[2] ? 'y' : 'z'),
  useMounted: ([, f, key]) => `${key}|${kindOf(f.weapon)}`,
  styleForWeapon: ([kind]) => kind,
  unloadBlade: ([, weapon]) => kindOf(weapon),
  reloadBlade: ([, weapon]) => kindOf(weapon),
  drawForFinisher: ([, f, kind]) => `${kind}|${kindOf(f.weapon)}|${kindOf(f.offWeapon)}`,
  restoreAfterFinisher: ([f, keep]) => `${kindOf(f.weapon)}|${kindOf(keep.weapon)}`,
  sidearmKindOf: ([f]) => `${f.body.gear?.sidearm ?? '-'}|${kindOf(f.weapon)}`,
  sidearmSwapReady: ([f]) => `${f.state}|${Boolean(f.punch)}|${Boolean(f.stowed)}|${kindOf(f.weapon)}`,
  swapSidearm: ([, f]) => `${f.state}|${Boolean(f.stowed)}|${kindOf(f.weapon)}`,
  startPickup: ([, f, debris, options]) => `${debris.kind}|${Boolean(options?.swap)}|${kindOf(f.weapon)}|${f.state}|${Boolean(debris.resting)}`,
  putAway: ([, f]) => `${Boolean(f.sidearmDrawn)}`,
  blowComing: ([world, f]) => `${f.defence?.name}|${stroke(world.fighters[f.defence?.from]?.punch)}`,
  guardReading: ([f]) => `${(f.body.skill ?? 0.5) < 0.25}`,
  blowRead: ([, f, punch]) => `${Boolean(f.player)}|${f.blowRead?.punch === punch}|${punch.spec.mode}|${Boolean(punch.spec.art)}`,
  coverArms: ([, f]) => `${f.defence?.name}|${Boolean(f.punch)}|${f.defence?.cover ?? ''}`,
  interceptBlock: ([, f, weapon]) => `${weapon === undefined || weapon === f.weapon ? 'main' : 'off'}|${Boolean((weapon ?? f.weapon)?.gripBase)}`,
  longPoint: ([, punch]) => stroke(punch),
  shieldOnLine: ([world, f]) => `${stroke(world.fighters[f.defence?.from]?.punch)}`,
  carryKind: ([spec]) => `${Boolean(spec.flag)}|${Boolean(spec.longGun)}|${Boolean(spec.bow)}|${Boolean(spec.leadAhead)}|${spec.hands}|${Boolean(spec.ranged)}`,
  carriedTargets: ([, weapon]) => `${kindOf(weapon)}|${weapon.main}`,
  runGait: ([f]) => `${spreadClamped(f)}`,
  runTrunk: ([f, side]) => `${side}|${Boolean(f.desired)}`,
  runHand: ([f, kind, side]) => `${kind}|${side}|${Boolean(f.desired)}`,
  blendStance: ([from, to]) => `${Object.keys(from).join(',')}|${Object.keys(to).join(',')}`,
  halfGripped: ([f, weapon]) => `${weapon === undefined}|${kindOf(weapon ?? f.weapon)}|${Boolean(f.punch?.spec.half)}|${Boolean(f.halfSword)}`,
  halfGuard: ([f]) => `${f.halfSword?.guard}`,
  weaponIntent: ([, f]) => [f.shield ? 'S' : '', f.defence?.name ?? '', kindOf(f.weapon), f.offWeapon?.held ? 'O' : '', stroke(f.punch), f.runPose > 0 ? 'run' : '',
    f.aimAt !== undefined ? 'aim' : '', f.reloading ? 'rl' : '', f.mount ? 'm' : '', f.weapon?.spec.turret ? 'T' : '', f.halfSword ? 'hs' : '', f.net?.held ? 'net' : '',
    f.shieldPose ?? '', f.shieldOpen > 0 ? 'open' : ''].join('|'),
  heldOut: ([f, , , style, s, blocking]) => `${stroke(s)}|${blocking}|${f.runPose > 0}|${Boolean(style.offGuard)}`,
  strokeTargets: ([f, , s]) => `${Boolean(f.mount)}|${stroke(s)}|${Boolean(s.spec.hilt)}|${Boolean(f.lowStrike)}`,
  pitchedSwing: ([f, , , , shift]) => `${Boolean(f.mount)}|${Boolean(shift)}`,
  closeCut: ([f]) => `${Boolean(f.mount)}`,
  withinSwing: ([line, swing]) => (Math.abs(Math.atan2(line[2], line[0])) <= swing ? 'in' : 'out'),
  offBladeIntent: ([, , , , s, blocking]) => `${stroke(s)}|${blocking}`,
  pairedGun: ([, f]) => `${Boolean(f.paired)}|${f.state}|${f.aimAt !== undefined}`,
  refreshProps: () => '',
  reclothe: () => '',
  reviveFighter: () => '',
  joinWorld: () => '',
  shedStandard: ([, f]) => `${Boolean(f.wornStandard)}|${Boolean(f.wornStandard?.shed)}`,
  layWeapon: ([, kind]) => kind,
  nearestOpponent: ([world]) => `${world.fighters.length > 2}`,
  couchedGap: ([world, f, punch]) => `${punch.target === null}|${Boolean(f.weapon?.held)}`,
  couchedNear: ([world, f, punch]) => `${punch.target === null}|${Boolean(f.weapon?.held)}`,
  inRiderArc: ([f, , hand]) => `${Boolean(f.mount)}|${hand === undefined ? 'dflt' : hand}`,
};

// ---- encoding ----------------------------------------------------------------------------------------------------------------------------

const bitsOf = (x) => {
  const view = new DataView(new ArrayBuffer(8));
  view.setFloat64(0, x);
  return `${String(x)} ${view.getBigUint64(0).toString(16).padStart(16, '0')}`;
};

/** Where in the world `value` is (a fighter, his weapon, punch, ...; a loose thing on the floor), or null. */
function pathOf(world, value) {
  if (value === world) return 'world';
  for (let i = 0; i < world.fighters.length; i += 1) {
    const f = world.fighters[i];
    if (value === f) return `fighters[${i}]`;
    const near = [
      ['weapon', f.weapon], ['offWeapon', f.offWeapon], ['punch', f.punch], ['punch.with', f.punch?.with], ['intent', f.intent], ['defence', f.defence],
      ['shield', f.shield], ['stowed', f.stowed], ['stowed.weapon', f.stowed?.weapon], ['stowed.offWeapon', f.stowed?.offWeapon],
      ['paired', f.paired], ['paired.weapon', f.paired?.weapon], ['seenPunch', f.seenPunch], ['mount', f.mount], ['wornStandard', f.wornStandard],
      ['weapon.spec', f.weapon?.spec], ['offWeapon.spec', f.offWeapon?.spec], ['paired.weapon.spec', f.paired?.weapon?.spec],
      ['weapon.saddled', f.weapon?.saddled], ['weapon.saddled.spec', f.weapon?.saddled?.spec], ['punch.spec', f.punch?.spec], ['punch.with.spec', f.punch?.with?.spec],
      ['body', f.body], ['desired', f.desired],
    ];
    for (const [key, held] of near) if (held !== undefined && held !== null && value === held) return `fighters[${i}].${key}`;
  }
  for (let k = 0; k < (world.debris?.length ?? 0); k += 1) if (value === world.debris[k]) return `debris[${k}]`;
  return null;
}

function encoder(S, world) {
  const tableKey = (value) => {
    for (const [key, style] of Object.entries(S.STYLES)) if (style === value) return { style: key };
    for (const [key, move] of Object.entries(S.MOVES)) if (move === value) return { move: key };
    for (const [key, spec] of Object.entries(S.WEAPONS)) if (spec === value) return { weapon: key };
    return null;
  };
  const enc = (x, top = false) => {
    if (x === undefined) return { u: 0 };
    if (x === null) return null;
    if (typeof x === 'number') return bitsOf(x);
    if (typeof x === 'string' || typeof x === 'boolean') return x;
    if (typeof x === 'function') return { fn: x.name || 'anonymous' };
    const path = pathOf(world, x);
    if (path !== null) return { p: path };
    const table = tableKey(x);
    if (table) return table;
    if (Array.isArray(x) || ArrayBuffer.isView(x)) return Array.from(x, (v) => enc(v));
    return { o: Object.fromEntries(Object.keys(x).map((key) => [key, enc(x[key])])) };
  };
  return enc;
}

// ---- one fight -------------------------------------------------------------------------------------------------------------------------

async function loadAll() {
  await import('./probe/register.mjs');
  register('./probes-a2-hooks.mjs', import.meta.url, { data: { repoRoot: ROOT } });
  const { probeRoot, readProbeFields } = await import('./probe/root.mjs');
  const { tablePaths, withTables } = await import('./probe/identity.mjs');
  const { corpus, loadSource } = await import('./probe/corpus.mjs');
  const S = { ...(await loadSource()), corpus };
  PARTICLE = S.body.P;
  const { STYLES, MOVES } = await import('../../src/moves.js');
  const { WEAPONS } = await import('../../src/weapons.js');
  return { S: { ...S, STYLES, MOVES, WEAPONS }, probeRoot, FIELDS: readProbeFields(), PATHS: await tablePaths(), withTables };
}

/** Runs `key`, handing each call of the slice to `onCall(name, made, args, world)` (which must call `made`). */
async function runWith(key, onCall) {
  const loaded = await loadAll();
  const { S } = loaded;
  const setup = setupOf(S, key);
  let world = null;
  globalThis.__a2Call = (name, made, args) => (world ? onCall(name, made, args, world, loaded) : made(...args));
  S.TABLE_DUEL.enabled = Boolean(setup.table);
  try {
    world = setup.make();
    setup.drive(world);
  } finally {
    S.TABLE_DUEL.enabled = false;
    globalThis.__a2Call = undefined;
  }
}

async function survey(key) {
  const counts = {};
  await runWith(key, (name, made, args) => {
    const sig = SIGNS[name](args);
    const entry = (counts[name] ??= { calls: 0, sigs: {} });
    entry.calls += 1;
    entry.sigs[sig] = (entry.sigs[sig] ?? 0) + 1;
    return made(...args);
  });
  console.log(JSON.stringify({ fight: key, counts }));
}

async function recordFight(key, out, seenFile) {
  const seen = existsSync(seenFile) ? JSON.parse(readFileSync(seenFile, 'utf8')) : { sigs: {}, taken: {} };
  const fixture = FIXTURES.find((entry) => entry.key === key) ?? { key, records: 4 };
  const dir = join(out, key.replace(/:/g, '_'));
  mkdirSync(dir, { recursive: true });
  const battle = key === 'sarhu60';
  const taken = {};
  const index = [];
  const kept = new Set();
  await runWith(key, (name, made, args, world, { S, probeRoot, FIELDS, PATHS, withTables }) => {
    const sig = SIGNS[name](args);
    const id = `${name}|${sig}`;
    const wanted = !fixture.only || (fixture.only.includes(name) && !seen.taken[name]);
    const take = wanted && !seen.sigs[id] && (seen.taken[name] ?? 0) < CAP && (!battle || (taken[name] ?? 0) < BATTLE_CAP);
    if (!take) return made(...args);
    // The intent updateIntent is building, written in the fighter's for the records (SWAPS); his own kept aside.
    const [who, swapAt] = SWAPS[name] ?? [];
    const fighter = swapAt !== undefined ? args[who] : null;
    const loose = swapAt !== undefined && args[swapAt] !== fighter.intent ? args[swapAt] : null;
    const own = loose ? fighter.intent : null;
    const record = () => {
      if (loose) fighter.intent = loose;
      try {
        // (A call made inside thinkEach meets ai.js's headcount live: thinkEach's own scratch, null at every boundary, so the census never
        // saw its keys and the C# Headcount has none. No physics.js function can reach that module's local, so the record holds it null,
        // as at a boundary: findings/a2.md.)
        const root = probeRoot(world, 'step', undefined, FIELDS);
        if (root.engine.ai?.headcount) root.engine.ai = { ...root.engine.ai, headcount: null };
        return JSON.stringify(S.snapshotWorld(withTables(root, PATHS)));
      } finally {
        if (loose) fighter.intent = own;
      }
    };
    const before = record();
    const beforeSha = sha(before);
    // (One more record than the fight keeps, or a new record for a function already taken twice: passed over, the branch left for a later
    // call on a record kept, or a later fight. New records go to the functions least taken.)
    if (!kept.has(beforeSha) && (kept.size >= fixture.records || (seen.taken[name] ?? 0) >= 2)) return made(...args);
    seen.sigs[id] = true;
    seen.taken[name] = (seen.taken[name] ?? 0) + 1;
    taken[name] = (taken[name] ?? 0) + 1;
    kept.add(beforeSha);
    const file = join(dir, `${beforeSha}.json.gz`);
    if (!existsSync(file)) writeFileSync(file, gzipSync(before, { level: 9 }));
    // (The arguments and the result by path into the records, so with the loose intent where the records have it: `fighters[i].intent`.)
    const encoded = (value) => {
      if (loose) fighter.intent = loose;
      try {
        return encoder(S, world)(value);
      } finally {
        if (loose) fighter.intent = own;
      }
    };
    const call = { name, sig, step: world.steps, before: beforeSha, args: args.map((arg) => encoded(arg)) };
    if (loose) call.swap = { who, at: swapAt, had: own !== undefined && own !== null, bank: encoder(S, world)(own?.bank) };
    const result = made(...args);
    call.result = encoded(result);
    const after = record();
    call.after = sha(after);
    // (A2_AFTER_DIR: each record after its call, as text, to diff against A2GoldenTests' HACS_A2_DUMP; the fixtures are the same.)
    if (process.env.A2_AFTER_DIR) {
      mkdirSync(process.env.A2_AFTER_DIR, { recursive: true });
      writeFileSync(join(process.env.A2_AFTER_DIR, `${key.replace(/:/g, '_')}-${index.length}-${name}.json`), after);
    }
    index.push(call);
    return result;
  });
  writeFileSync(join(dir, 'index.json'), `${JSON.stringify({ version: 1, source: `unity/Tools~/probes-a2.mjs: ${key}`, tables: { calls: index } }, null, 1)}\n`);
  writeFileSync(seenFile, JSON.stringify(seen));
}

// ---- the set -----------------------------------------------------------------------------------------------------------------------------

function files(dir, under = dir) {
  if (!existsSync(dir)) return [];
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? files(path, under) : [relative(under, path).replace(/\\/g, '/')];
  }).sort();
}

function fixturesInto(dir) {
  const seenFile = join(dir, '..', `${relative(tmpdir(), dir).replace(/[\\/]/g, '_')}-seen.json`);
  rmSync(seenFile, { force: true });
  try {
    for (const { key } of FIXTURES) execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--fight', key, '--out', dir, '--seen', seenFile], { stdio: 'inherit' });
  } finally {
    rmSync(seenFile, { force: true });
  }
}

const textOf = (path) => (path.endsWith('.gz') ? gunzipSync(readFileSync(path)).toString('utf8') : readFileSync(path, 'utf8').replace(/\r\n/g, '\n'));

async function main() {
  const surveyed = argument('--survey');
  if (surveyed) {
    await survey(surveyed);
    return;
  }
  const fight = argument('--fight');
  if (fight) {
    await recordFight(fight, argument('--out'), argument('--seen'));
    return;
  }
  if (process.argv.includes('--check')) {
    const fresh = mkdtempSync(join(tmpdir(), 'probes-a2-'));
    try {
      fixturesInto(fresh);
      const want = files(fresh);
      const have = files(OUT);
      let same = JSON.stringify(want) === JSON.stringify(have);
      if (!same) console.error(`probes-a2 --check: the files differ: made ${want.length}, committed ${have.length}`);
      for (const file of want) {
        if (!have.includes(file)) continue;
        if (textOf(join(fresh, file)) !== textOf(join(OUT, file))) {
          console.error(`probes-a2 --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'probes-a2: up to date' : 'probes-a2: OUT OF DATE (run node unity/Tools~/probes-a2.mjs)');
      process.exitCode = same ? 0 : 1;
    } finally {
      rmSync(fresh, { recursive: true, force: true });
    }
    return;
  }
  const made = mkdtempSync(join(tmpdir(), 'probes-a2-'));
  fixturesInto(made);
  rmSync(OUT, { recursive: true, force: true });
  renameSync(made, OUT);
  console.log(`probes-a2: ${files(OUT).length} files in ${relative(ROOT, OUT)}`);
}

await main();
