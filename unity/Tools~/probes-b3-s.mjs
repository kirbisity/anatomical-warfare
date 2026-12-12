// Call goldens for slice B3-S (physics.js:2183-2278: refreshProps, reclothe, reviveFighter, joinWorld): real calls, each with the engine's
// state as it was entered, its arguments and the state after, for ReviveGoldenTests (C#: load the record, run Revive on the same arguments,
// save, compare the sha256). The modes' own calls: the Last Gate's wakes (lastgate.js:528 lgWakeRebel, inside stepSim), a level's respawn
// (levelmode/checkpoints.js:164 respawnPlayer: the player made new with his gear's shield, then reviveWorld's men at their posts), a loot
// (levelmode/loot.js:74 swapOutfits: reclothe twice), Battle Mode's guards (battlegeneral.js armGenerals: joinWorld, inside createSim); and
// the source's own test's call (test/overdraft.test.js:352) with the shield option's three branches beside it on a fought duel.
//
//   node unity/Tools~/probes-b3-s.mjs            writes unity/Assets/Hacs/Sim/Tests/Probes~/b3-s/
//   node unity/Tools~/probes-b3-s.mjs --check    writes nothing; exit 1 unless every file it would write is there, byte for byte the same
//                                                (the JSON inside each .gz), and no other file is
//
// How a call is taken (probes-a2-hooks.mjs wraps the four functions as physics.js loads, its source hash-checked; slice A2's hook, reused):
// each case takes the first calls of the functions it names, up to its count, never one inside another taken call. For each:
// - `before`: the probe record `{ world, engine, memo, tables }` (probe/root.mjs at the step level, as A2's) as the call is entered, by sha256;
// - `inputs`: the call's inputs (a plain object, not one of the world's) as a probe record of a world holding them alone,
//   `{ fighters: [{ body: { inputs } }] }` (probe/world0.mjs's argsrec), by sha256;
// - `fighter`: the man's index (reclothe, reviveFighter); `options`: at, yaw, shield, corner as given (a number "<JS text> <bits hex>",
//   an absent key absent, undefined {"u":0}); `result`: joinWorld's man by index;
// - `after`: the sha256 of the record as the call returns; `afterValue`, its hash by value (valueHash below; Tests/Level/RecordValues.cs
//   the same), which the test holds the C# to: every row unfolded (keys in their order, numbers as written), the sharing of one object by
//   many places aside. PARITY D16: a reload separates gear's memo sub-objects (NO_PROTECTION, NO_HELMET ...) from the memo, so a body built
//   after a load shares none with the loaded ones, where the live run's do; and a call's inputs, loaded from a record of their own, share
//   nothing with the world they came from (`{ ...fighter.body.inputs, outfit }`). Neither changes a value; the sha256 shows them.
// Records are gzipped (level 9) under <case>/<sha256>.json.gz, one file per distinct record; <case>/index.json lists the calls. Each case
// runs in a process of its own (the source's module state, as a page has it), the cases in order.

import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readdirSync, readFileSync, statSync, unlinkSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync, gzipSync } from 'node:zlib';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b3-s');
const CHECK = process.argv.includes('--check');
const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};
const bitsOf = (x) => {
  const view = new DataView(new ArrayBuffer(8));
  view.setFloat64(0, x);
  return `${String(x)} ${view.getBigUint64(0).toString(16).padStart(16, '0')}`;
};

/** A plain option's value: a number by its bits, an array of numbers, a string, null, undefined {"u":0}. */
const plain = (x) => {
  if (x === undefined) return { u: 0 };
  if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
  if (typeof x === 'number') return bitsOf(x);
  if (Array.isArray(x)) return x.map(plain);
  throw new Error(`probes-b3-s: an option of a kind not written: ${typeof x}`);
};

// ---- the cases ---------------------------------------------------------------------------------------------------------------------------

/** `steps` of sim.js stepSim with the man `player` on autopilot (probe/corpus.mjs played). */
function played(S, world, steps, player = 0) {
  const orders = S.control.newOrders();
  for (let index = 0; index < steps; index += 1) {
    const command = S.sim.newCommand();
    command.player = player;
    command.autopilot = true;
    command.stick = { keys: [], axes: { ahead: [1, 0], right: [0, 1] }, running: false, throttle: 0 };
    command.walk = { keys: [], look: [0, 0], running: false };
    S.sim.stepSim(world, command, orders);
  }
}

function stepOn(S, world, steps) {
  for (let index = 0; index < steps; index += 1) {
    S.thinkAll(world, 1 / 60);
    S.step(world, 1 / 60);
  }
}

/** The cases, in order: each `take`s the first calls of the functions it names (count each); `run(S, X)` makes and drives its world. */
const CASES = [
  {
    // test/overdraft.test.js:352: the duel (heavy against sumo, seed 3) with red the player, revived at once at the origin facing 0.
    key: 'overdraft',
    take: { reviveFighter: 1 },
    run: (S) => {
      const world = S.createWorld([{ inputs: structuredClone(S.body.PRESETS.heavy), corner: 'red' }, { inputs: structuredClone(S.body.PRESETS.sumo), corner: 'blue' }], { seed: 3 });
      world.fighters[0].player = true;
      S.reviveFighter(world, world.fighters[0], structuredClone(S.body.PRESETS.heavy), { at: [0, 0, 0], yaw: 0 });
    },
  },
  {
    // A fought duel (sword and shield against the boxer, seed 7, 300 steps): reviveFighter's shield option each way (null: his shield
    // taken off; a kind on a man with none: put on; his own kind: kept; not given, yaw not given: as styled, facing his own way), then
    // reclothe bare-headed as level.js:332 does, with his weapon in hand.
    key: 'duel',
    take: { reviveFighter: 4, reclothe: 1 },
    run: (S) => {
      const world = S.createWorld([{ inputs: structuredClone(S.body.PRESETS.swordShield), corner: 'red' }, { inputs: structuredClone(S.body.PRESETS.heavy), corner: 'blue' }], { seed: 7 });
      stepOn(S, world, 300);
      const [red, blue] = world.fighters;
      S.reviveFighter(world, red, structuredClone(S.body.PRESETS.swordShield), { at: [-1, 0, 0.5], yaw: 0.25, shield: null });
      S.reviveFighter(world, blue, structuredClone(S.body.PRESETS.heavy), { at: [1.2, 0, -0.3], yaw: Math.PI, shield: 'heater' });
      S.reviveFighter(world, red, structuredClone(S.body.PRESETS.swordShield), { at: [-1.5, 0, 0], shield: 'roundShield' });
      stepOn(S, world, 60);
      S.reviveFighter(world, blue, structuredClone(S.body.PRESETS.heavy), { at: [1, 0, 0] });
      stepOn(S, world, 60);
      const inputs = red.body.inputs;
      S.reclothe(world, red, { ...inputs, outfit: { ...inputs.outfit, bareHead: true } });
    },
  },
  {
    // The Last Gate (lastgate.js:400 createLastGate('samurai', seed 1), as the census' corpus makes it) played through stepSim, which wakes
    // the pool's men as fresh rebels (lgWakeRebel: reviveFighter at the mist, facing back).
    key: 'lastgate',
    take: { reviveFighter: 3 },
    run: (S, X) => {
      const world = X.lastgate.createLastGate('samurai', { seed: 1 });
      played(S, world, 900);
    },
  },
  {
    // A level (the test yard, the forger, seed 3: test/levelplayer.test.js's) played 120 steps, then the player respawned at the stage's
    // start (checkpoints.js respawnPlayer: him with his gear's shield, then the men at their posts).
    key: 'respawn',
    take: { reviveFighter: 3 },
    run: (S, X) => {
      const world = S.levels.createLevelWorld(X.testyard, S.levels.levelPreset('forger'), { seed: 3 });
      played(S, world, 120);
      X.checkpoints.respawnPlayer(world);
    },
  },
  {
    // The same level: the nearest foe struck out (physics knockOut, as a blow that fells him), then the player put in his clothes and he in
    // the player's (loot.js swapOutfits: reclothe twice).
    key: 'loot',
    take: { reclothe: 2 },
    run: (S, X) => {
      const world = S.levels.createLevelWorld(X.testyard, S.levels.levelPreset('forger'), { seed: 3 });
      played(S, world, 60);
      const dead = world.fighters.find((f) => f.corner !== world.fighters[0].corner && !f.dormant);
      if (!dead) throw new Error('probes-b3-s: the test yard has no foe');
      // (A blow's event as resolveHit makes one: the attacker, the move, where it landed.)
      const at = Array.from(dead.x.slice(S.body.P.head * 3, S.body.P.head * 3 + 3));
      S.knockOut(world, dead, { attacker: 0, punch: 'jab', point: at, effects: [] }, 'knocked out', 'knockout');
      if (dead.state !== 'out') throw new Error(`probes-b3-s: the foe is ${dead.state}, not out`);
      X.loot.swapOutfits(world, dead);
    },
  },
  {
    // Battle Mode (the census corpus' battle:general: a custom battle, the red general on horse played): createSim arms the generals, each
    // with his guards (battlegeneral.js armGenerals: joinWorld on foot and mounted).
    key: 'guards',
    take: { joinWorld: 3 },
    run: (S) => {
      const fight = S.corpus(S, 'battle:general')[0];
      if (!fight) throw new Error('probes-b3-s: no corpus fight battle:general');
      fight.make();
    },
  },
];

// ---- one case ----------------------------------------------------------------------------------------------------------------------------

async function loadAll() {
  await import('./probe/register.mjs');
  register('./probes-a2-hooks.mjs', import.meta.url, { data: { repoRoot: ROOT } });
  const { probeRoot, readProbeFields } = await import('./probe/root.mjs');
  const { tablePaths, withTables } = await import('./probe/identity.mjs');
  const { corpus, loadSource } = await import('./probe/corpus.mjs');
  const S = { ...(await loadSource()), corpus };
  const X = {
    lastgate: await import('../../src/lastgate.js'),
    checkpoints: await import('../../src/levelmode/checkpoints.js'),
    loot: await import('../../src/levelmode/loot.js'),
    testyard: (await import('../../src/levelmode/stages/testyard.js')).TESTYARD,
  };
  return { S, X, probeRoot, FIELDS: readProbeFields(), PATHS: await tablePaths(), withTables };
}

/** The options of a call as written: each key the call was given (at, yaw, shield; corner, at, yaw), in its order. */
function optionsOf(given) {
  const out = {};
  for (const key of Object.keys(given ?? {})) out[key] = plain(given[key]);
  return out;
}

/**
 * The cast makers (cast.js:288 starvedRebel, :449 soheiMonk), by draw order: each maker's men from one seeded stream (the starved test's
 * own, test/starved.test.js:91: seededRandom(21), 24 men; the sōhei: seededRandom(5), 8 men) as a probe record of a world holding them,
 * `{ fighters: [{ body: { inputs } }, ...] }`, and the stream's next draw after the last (so a draw too many or too few shows).
 */
const CAST = [
  { key: 'starved', maker: 'starvedRebel', seed: 21, count: 24 },
  { key: 'sohei', maker: 'soheiMonk', seed: 5, count: 8 },
];

/** Runs one case in this process; returns { name: text }. */
async function runCase(key) {
  const { S, X, probeRoot, FIELDS, PATHS, withTables } = await loadAll();
  const record = (world) => {
    const root = probeRoot(world, 'step', undefined, FIELDS);
    // (A call made inside thinkEach meets ai.js's headcount live: as probes-a2.mjs, the record holds it null, as at a boundary.)
    if (root.engine.ai?.headcount) root.engine.ai = { ...root.engine.ai, headcount: null };
    return JSON.stringify(S.snapshotWorld(withTables(root, PATHS)));
  };
  if (key === 'cast') {
    const files = {};
    const makers = [];
    for (const { key: name, maker, seed, count } of CAST) {
      const random = S.seededRandom(seed);
      const men = Array.from({ length: count }, () => S.cast[maker](random));
      const text = record({ fighters: men.map((inputs) => ({ body: { inputs } })) });
      const id = sha(text);
      files[`${id}.json.gz`] = text;
      makers.push({ name, maker, seed, count, record: id, next: bitsOf(random()) });
    }
    files['index.json'] = `${JSON.stringify({ version: 1, source: 'unity/Tools~/probes-b3-s.mjs: cast', tables: { makers } }, null, 1)}\n`;
    return files;
  }
  const spec = CASES.find((entry) => entry.key === key);
  if (!spec) throw new Error(`probes-b3-s: no case ${key}`);
  const files = {};
  const calls = [];
  const taken = {};
  let inside = false;
  globalThis.__a2Call = (name, made, args) => {
    if (inside || !(name in spec.take) || (taken[name] ?? 0) >= spec.take[name]) return made(...args);
    taken[name] = (taken[name] ?? 0) + 1;
    const world = args[0];
    const call = { name, step: world.steps };
    const keep = (text) => {
      const id = sha(text);
      files[`${id}.json.gz`] = text;
      return id;
    };
    const before = record(world);
    call.before = keep(before);
    let inputs;
    let given;
    if (name === 'joinWorld') {
      [, inputs, given] = args;
    } else {
      const fighter = args[1];
      call.fighter = world.fighters.indexOf(fighter);
      if (call.fighter < 0) throw new Error(`probes-b3-s: ${name}'s man is not among the world's`);
      [, , inputs, given] = args;
    }
    call.inputs = keep(record({ fighters: [{ body: { inputs } }] }));
    call.inputsShared = sharedWithWorld(world, inputs);
    if (name !== 'reclothe') call.options = optionsOf(given);
    inside = true;
    let result;
    try {
      result = made(...args);
    } finally {
      inside = false;
    }
    if (name === 'joinWorld') call.result = world.fighters.indexOf(result);
    const after = record(world);
    call.after = sha(after);
    call.afterValue = valueHash(after);
    const man = `/o/world/o/fighters/a/${name === 'joinWorld' ? call.result : call.fighter}/o/body/o/inputs`;
    const aliases = aliasesOf(after, call.inputsShared.map((at) => man + at));
    call.afterShared = sha(aliases.join('\n'));
    call.afterAliases = aliases.length;
    // (B3S_AFTER_DIR: each record after its call, as text, to diff against ReviveGoldenTests' HACS_B3S_DUMP; the fixtures are the same.)
    if (process.env.B3S_AFTER_DIR) {
      mkdirSync(process.env.B3S_AFTER_DIR, { recursive: true });
      writeFileSync(join(process.env.B3S_AFTER_DIR, `${key}-${calls.length}-${name}.json`), after);
      writeFileSync(join(process.env.B3S_AFTER_DIR, `${key}-${calls.length}-${name}.aliases.txt`), aliases.join('\n'));
    }
    calls.push(call);
    return result;
  };
  try {
    await spec.run(S, X);
  } finally {
    globalThis.__a2Call = undefined;
  }
  for (const [name, count] of Object.entries(spec.take)) {
    if ((taken[name] ?? 0) !== count) throw new Error(`probes-b3-s: case ${key} took ${taken[name] ?? 0} ${name} calls, written for ${count}`);
  }
  files['index.json'] = `${JSON.stringify({ version: 1, source: `unity/Tools~/probes-b3-s.mjs: ${key}`, tables: { calls } }, null, 1)}\n`;
  return files;
}

// ---- the set -----------------------------------------------------------------------------------------------------------------------------

function filesUnder(dir, under = dir) {
  if (!existsSync(dir)) return [];
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? filesUnder(path, under) : [relative(under, path).replace(/\\/g, '/')];
  }).sort();
}

/** The rows of a record's text (`{"version":1,"root":0,"rows":[...]}`), each as written. */
function rowTexts(text) {
  const start = text.indexOf('"rows":[');
  if (start < 0) throw new Error('probes-b3-s: a record with no rows');
  const rows = [];
  let from = start + 8;
  let depth = 0;
  let inString = false;
  for (let at = from; at < text.length; at += 1) {
    const c = text[at];
    if (inString) {
      if (c === '\\') at += 1;
      else if (c === '"') inString = false;
      continue;
    }
    if (c === '"') inString = true;
    else if (c === '{' || c === '[') depth += 1;
    else if (c === '}' || c === ']') {
      if (depth === 0) {
        rows.push(text.slice(from, at));
        break;
      }
      depth -= 1;
    } else if (c === ',' && depth === 0) {
      rows.push(text.slice(from, at));
      from = at + 1;
    }
  }
  return rows;
}

/**
 * A record's hash by value: each row's text with every reference `{"r":N}` replaced by `{"h":"<row N's hash>"}`, hashed (sha256), from
 * the root (row 0). The rows' graph has no cycle (a record is written depth first, each object once). Tests/Level/RecordValues.cs is the same.
 */
export function valueHash(text) {
  const rows = rowTexts(text);
  const memo = new Array(rows.length);
  const hashOf = (index) => {
    if (memo[index] === null) throw new Error(`probes-b3-s: row ${index} refers to itself through its rows (a cycle)`);
    if (memo[index] === undefined) {
      memo[index] = null;
      memo[index] = sha(rows[index].replace(/\{"r":(\d+)\}/g, (whole, n) => `{"h":"${hashOf(Number(n))}"}`));
    }
    return memo[index];
  };
  return hashOf(0);
}

/**
 * The sharing allowed to differ (PARITY D16: a reload separates a module's constant objects, handed out by reference, from the module; a
 * body or horse made after a load holds the module's, the loaded ones their own copy). An alias is let go where its path and the path of
 * the row it refers to both end so, and the row is the constant's literal (where given). Tests/Level/RecordValues.cs D16 is the same list.
 */
export const D16 = [
  // outfits.js:38 NO_PROTECTION's `bullet`: gearTraits spreads `{ ...NO_PROTECTION, ...spec.protection }`, the bullet object kept.
  { suffix: '/o/protection/o/bullet', text: '{"o":{"head":0,"torso":0,"limb":0}}' },
  // outfits.js:4308 NO_HELMET, a bare head's gear.helmet.
  { suffix: '/o/gear/o/helmet', text: '{"o":{"mass":0,"padding":0,"curve":0}}' },
  // physics/mounted.js:67 GAITS, createHorse :136 `gaits: breed.gaits ?? GAITS`.
  { suffix: '/o/mount/o/gaits', text: null },
];

/**
 * A record's aliases: walking the rows depth first from the root (each row's references in its text's order), a reference to a row met
 * before is an alias, `<its path> -> <the row's first path>`; a path is the JSON path through the rows' text (`/o/world/o/fighters/a/0`).
 * Let go: D16's, and any whose either path is at or under one of `exempt` (the call's inputs' objects the JS run shares with its world,
 * and what is below them: the inputs load from a record of their own, which cannot hold that). Sorted (by UTF-16 code unit, as C#'s
 * ordinal). Tests/Level/RecordValues.cs Aliases is the same.
 */
export function aliasesOf(text, exempt) {
  const rows = rowTexts(text);
  const paths = new Array(rows.length);
  const out = [];
  const visit = (index, path) => {
    paths[index] = path;
    // (A value inside a row is a reference where it is `{"r":N}`; the row's own body, `{"o":{...}}`'s object, never is.)
    const walk = (value, at) => {
      if (Array.isArray(value)) {
        value.forEach((item, i) => walk(item, `${at}/${i}`));
        return;
      }
      if (!value || typeof value !== 'object') return;
      const keys = Object.keys(value);
      if (keys.length === 1 && keys[0] === 'r' && typeof value.r === 'number') {
        const target = value.r;
        if (paths[target] === undefined) visit(target, at);
        else {
          const to = paths[target];
          const known = D16.some((d) => at.endsWith(d.suffix) && to.endsWith(d.suffix) && (d.text === null || rows[target] === d.text));
          const under = (p) => exempt.some((top) => p === top || p.startsWith(`${top}/`));
          if (!known && !under(at) && !under(to)) out.push(`${at} -> ${to}`);
        }
        return;
      }
      for (const key of keys) walk(value[key], `${at}/${key}`);
    };
    const row = JSON.parse(rows[index]);
    for (const tag of Object.keys(row)) {
      const body = row[tag];
      if (Array.isArray(body)) body.forEach((item, i) => walk(item, `${path}/${tag}/${i}`));
      else if (body && typeof body === 'object') for (const key of Object.keys(body)) walk(body[key], `${path}/${tag}/${key}`);
    }
  };
  visit(0, '');
  return out.sort();
}

/**
 * The relative paths (as aliasesOf's) of the objects reachable from a call's inputs that are its world's own (===) before the call, not
 * looked into further: what the inputs' own record cannot share with the world.
 */
function sharedWithWorld(world, inputs) {
  const seen = new Set();
  const stack = [world];
  while (stack.length) {
    const value = stack.pop();
    if (!value || typeof value !== 'object' || seen.has(value)) continue;
    seen.add(value);
    if (value instanceof Map) for (const [k, v] of value) stack.push(k, v);
    else if (value instanceof Set) for (const v of value) stack.push(v);
    else if (!ArrayBuffer.isView(value)) for (const v of Object.values(value)) stack.push(v);
  }
  const found = [];
  const walk = (value, at) => {
    if (!value || typeof value !== 'object') return;
    if (seen.has(value)) {
      found.push(at);
      return;
    }
    if (Array.isArray(value)) value.forEach((item, i) => walk(item, `${at}/a/${i}`));
    else for (const key of Object.keys(value)) walk(value[key], `${at}/o/${key}`);
  };
  walk(inputs, '');
  return found;
}

const committedText = (path) => (path.endsWith('.gz') ? gunzipSync(readFileSync(path)).toString('utf8') : readFileSync(path, 'utf8').replace(/\r\n/g, '\n'));

async function main() {
  const one = argument('--case');
  if (one) {
    // (A case in its own process: its files as JSON on stdout.)
    process.stdout.write(JSON.stringify(await runCase(one)));
    return;
  }
  const want = new Map();
  for (const key of [...CASES.map((entry) => entry.key), 'cast']) {
    const text = execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--case', key], { maxBuffer: 1 << 30, encoding: 'utf8', stdio: ['ignore', 'pipe', 'inherit'] });
    for (const [name, content] of Object.entries(JSON.parse(text))) want.set(`${key}/${name}`, content);
  }
  const have = filesUnder(OUT);
  if (CHECK) {
    let same = true;
    for (const [file, content] of want) {
      if (!have.includes(file)) {
        console.error(`probes-b3-s --check: ${file} is missing`);
        same = false;
      } else if (committedText(join(OUT, file)) !== content) {
        console.error(`probes-b3-s --check: ${file} differs`);
        same = false;
      }
    }
    for (const file of have) {
      if (!want.has(file)) {
        console.error(`probes-b3-s --check: ${file} is not the probe's`);
        same = false;
      }
    }
    console.log(same ? `probes-b3-s: up to date (${want.size} files)` : 'probes-b3-s: OUT OF DATE (run node unity/Tools~/probes-b3-s.mjs)');
    process.exitCode = same ? 0 : 1;
    return;
  }
  for (const [file, content] of want) {
    const path = join(OUT, file);
    mkdirSync(dirname(path), { recursive: true });
    if (file.endsWith('.gz')) {
      if (!existsSync(path) || committedText(path) !== content) writeFileSync(path, gzipSync(content, { level: 9 }));
    } else writeFileSync(path, content);
  }
  // (A file of an earlier run the probe no longer makes: removed, one by one.)
  for (const file of have) if (!want.has(file)) unlinkSync(join(OUT, file));
  console.log(`probes-b3-s: ${want.size} files in ${relative(ROOT, OUT)}`);
}

await main();
