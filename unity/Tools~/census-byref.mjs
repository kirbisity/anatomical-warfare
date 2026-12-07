// The by-reference census (slice A4c; ENGINE-ROADMAP.md 4.3 item 2): every object a fight's world holds that IS (===) an object reachable
// from a source module's export, by module and export path in the source's names (`scenarios.js:SCENARIOS.x`, as probe/identity.mjs writes
// a table path), the world paths that hold it and in how many fights. E4b part 2 (A4) registers every module found here with the pack's
// Tables at once, so the probe fixtures are re-recorded once (each identity module added later re-records them all again). Node 22, no
// change to src/: the source is loaded as the probe tools load it (probe/corpus.mjs loadSource), unhooked, so each fight is the source's.
//
//   node unity/Tools~/census-byref.mjs                    the whole corpus -> unity/Tools~/census-byref.json
//   --check            the census made again and compared with the committed file, byte for byte (genfile.mjs; nothing written)
//   --only <key>[,<key>...]   only the fights whose key starts so (a quick look: writes to --out, never over the committed file)
//   --jobs <n>         fights at once (default 3), each in a process of its own, merged in corpus order (a rerun is byte-identical)
//   --out <file>       where to write
//   --root <dir>       the source read from <dir> in place of src/ (a copy: every import that resolves into src/ is resolved into <dir>)
//   --plant <dir>      the proof that it misses nothing: src/ copied to <dir>/src, one by-reference object planted in one module of the
//                      copy (PLANT), the census run on the copy (the object must show, at its export path and its world path, in every
//                      fight), the module put back and the census run again (it must not show, and every fight's result must equal the
//                      census of src/ itself). Prints the verdict; exits 1 on a miss.
//   --hooked           the cross-check against what a probe record holds (writes to --out): the source loaded under the probe hooks
//                      (probe/register.mjs), and the probe root `{ world, engine, memo }` walked (probe/root.mjs) in place of the world,
//                      between steps as above and at every phase boundary of steps 1, 301, 601 ... of a fight of at most 8 men and of step
//                      1 of one of at most 200: the engine state and identity memos a record holds besides the world, and a step's
//                      boundaries. Paths start `root.` (root.world, root.engine, root.memo).
//
// The corpus: the probe corpus (probe/corpus.mjs: the oracle's fights, the scenarios, story battles, roster mirrors, presets, riders, guns,
// fire, level mode, the played duel ...), the replays' setups (replay.mjs REPLAYS: the duel, staff, 2v2, mounted, sarhu60, duel-field and
// the two flagship duels, made as the recorder makes them, then think and step: ORC's replays) and the flagship setups as the live sidecar
// makes them (live/livesim.mjs NAMED: createSim of the plain setup, the place's arena from PLACE_ARENAS, then stepSim). ORC's corpus is
// those replays and five probe corpus fights. And C9's path, a custom battle made through sim.js createSim (SIM).
//
// What is walked:
// - the exports, per fight, before the world is made: every module the fight's process has loaded from src/ and tools/ (the static import
//   graph from loadSource's imports, and for a replay from replay.mjs too; harness modules under unity/Tools~ are followed, not indexed),
//   in the order Node evaluates them (dependencies first, so an object goes to the module that made it before any that re-exports or
//   spreads it); in a module, its exports in declaration order; below an export, depth first: an object's own enumerable data keys in
//   Object.keys order (getters are not called), an array's entries, a Map's keys and values, a Set's entries, a function's own enumerable
//   keys; typed arrays are leaves. Each object's path is the first one met (probe/identity.mjs tablePaths' rule, over every module).
// - the world, as simsnapshot.js snapshotWorld walks it (a plain object's keys, arrays, Maps, Sets; typed arrays and functions are leaves):
//   at the fight's start, after every step (a fight of at most 8 men), every 10th (at most 200) or every 60th (more), and at its end. Every
//   reference to an export's object is counted, not only the first, with its path generalised (an index or a numeric key `[]`, a Map's
//   key `<key>` and value `<>`, a Set's entry `{}`).
// - after the fight, the exports again: an export that now reaches an object it did not before the fight (`added`: filled by the fight),
//   or whose data changed (`mutated`: a digest of every value under it) is listed.
// A step is seen between steps only (no probe hooks): an object a world holds only within a step, between two of its phases, is not seen.

import { fork } from 'node:child_process';
import { cpSync, existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { dirname, join, resolve as resolvePath } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { CHECK, writeGeneratedFile } from './genfile.mjs';
import { TABLE_MODULES } from './probe/identity.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(HERE, 'census-byref.json');
const SRC_URL = new URL('../../src/', import.meta.url).href;
const TOOLS_URL = new URL('../../tools/', import.meta.url).href;
const HARNESS_URL = new URL('./', import.meta.url).href;
const CORPUS_URL = new URL('./probe/corpus.mjs', import.meta.url).href;
const REPLAY_URL = new URL('./replay.mjs', import.meta.url).href;

const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

// ---- The source from a copy (--root) --------------------------------------------------------------------------------------------------

// A resolve hook only: an import that resolves into src/ is resolved into the copy (its text unchanged), and the copy's files are ES
// modules (the copy has no package.json of its own).
const REMAP = `let from, to;
export function initialize(data) { from = data.from; to = data.to; }
export async function resolve(specifier, context, next) {
  const result = await next(specifier, context);
  let url = result.url;
  if (url.startsWith(from)) url = to + url.slice(from.length);
  if (url.startsWith(to)) return { url, format: 'module', shortCircuit: true };
  return result;
}`;

const rootUrl = (root) => `${pathToFileURL(resolvePath(root)).href.replace(/\/$/, '')}/`;

function useRoot(root) {
  if (root) register(`data:text/javascript,${encodeURIComponent(REMAP)}`, { data: { from: SRC_URL, to: rootUrl(root) } });
}

/** The file a module's URL is read from: under src/, the copy's when there is one. */
const fileOf = (url, root) => (root && url.startsWith(SRC_URL) ? join(resolvePath(root), decodeURIComponent(url.slice(SRC_URL.length))) : fileURLToPath(url));

/** A module's name in the source's terms: `physics/mounted.js` under src/, `tools/simcases.js` under tools/; null for a harness module. */
const nameOf = (url) => (url.startsWith(SRC_URL) ? decodeURIComponent(url.slice(SRC_URL.length)) : url.startsWith(TOOLS_URL) ? `tools/${decodeURIComponent(url.slice(TOOLS_URL.length))}` : null);

// ---- The module graph (a process of its own, with --experimental-vm-modules: V8's own parse of each module's imports) ------------------

/**
 * The modules a fight's process loads, in the order Node evaluates them: `base` (loadSource: probe/corpus.mjs's imports, in order) and
 * `replay` (then replay.mjs). Each { name, url }; src/ and tools/ only. A module's static imports are V8's (vm.SourceTextModule
 * dependencySpecifiers, in the order the module requests them); a harness module's own top-level `await import('...')` is followed too.
 */
async function moduleGraph(root) {
  const vm = await import('node:vm');
  const requests = new Map();
  const requestsOf = (url) => {
    if (requests.has(url)) return requests.get(url);
    const text = readFileSync(fileOf(url, root), 'utf8');
    const module = new vm.SourceTextModule(text, { identifier: url });
    const list = module.dependencySpecifiers.filter((specifier) => specifier.startsWith('.')).map((specifier) => new URL(specifier, url).href);
    if (url.startsWith(HARNESS_URL)) for (const match of text.matchAll(/^(?:const|let|await)\b[^\n]*?\bimport\('(\.[^']+)'\)/gm)) list.push(new URL(match[1], url).href);
    requests.set(url, list);
    return list;
  };
  const order = [];
  const done = new Set();
  const visit = (url) => {
    if (done.has(url)) return;
    done.add(url);
    for (const next of requestsOf(url)) visit(next);
    if (nameOf(url)) order.push({ name: nameOf(url), url });
  };
  // probe/corpus.mjs loadSource: its imports in order (each `await import('../../../...')`).
  const corpusText = readFileSync(fileURLToPath(CORPUS_URL), 'utf8');
  const body = corpusText.slice(corpusText.indexOf('export async function loadSource()'), corpusText.indexOf('\n}\n', corpusText.indexOf('export async function loadSource()')));
  const entries = [...body.matchAll(/import\('(\.\.\/[^']+)'\)/g)].map((match) => new URL(match[1], CORPUS_URL).href);
  if (entries.length < 10) throw new Error(`census-byref: probe/corpus.mjs loadSource imports ${entries.length} modules (its text changed?)`);
  visit(CORPUS_URL);
  for (const entry of entries) visit(entry);
  const base = order.slice();
  visit(REPLAY_URL);
  return { base, replay: order.slice() };
}

// ---- Walking the exports ----------------------------------------------------------------------------------------------------------------

const objectLike = (value) => (typeof value === 'object' && value !== null) || typeof value === 'function';
const isPlain = (value) => value !== null && typeof value === 'object' && (Array.isArray(value) || Object.getPrototypeOf(value) === Object.prototype);

/** A module's exports in declaration order: [name, declaredConst]; what no declaration names (export * from) after, by name. */
function exportsOf(namespace, text) {
  const positions = new Map();
  for (const name of Object.keys(namespace)) {
    const escaped = name.replace(/[$]/g, '\\$');
    const declared = new RegExp(`^export\\s+(?:const|let|var|async\\s+function\\*?|function\\*?|class)\\s+${escaped}(?![\\w$])`, 'm').exec(text);
    if (declared) {
      positions.set(name, { at: declared.index, isConst: /^export\s+const\s/.test(declared[0]) });
      continue;
    }
    if (name === 'default') {
      const fallback = /^export\s+default\b/m.exec(text);
      positions.set(name, { at: fallback ? fallback.index : Infinity, isConst: false });
      continue;
    }
    let at = Infinity;
    for (const clause of text.matchAll(/^export\s*\{([^}]*)\}/gm)) {
      const inner = new RegExp(`(?:^|[\\s,])(?:[\\w$]+\\s+as\\s+)?${escaped}\\s*(?:,|$)`).exec(clause[1]);
      if (inner) {
        at = clause.index + inner.index;
        break;
      }
    }
    positions.set(name, { at, isConst: false });
  }
  return Object.keys(namespace)
    .sort((a, b) => positions.get(a).at - positions.get(b).at || (a < b ? -1 : a > b ? 1 : 0))
    .map((name) => [name, positions.get(name).isConst]);
}

/** Every child of an export's object: (child, segment), as tablePaths writes a path (`.key`, `[index]`), with Maps' and Sets' entries too. */
function exportChildren(value, each) {
  if (ArrayBuffer.isView(value)) return;
  if (Array.isArray(value)) {
    for (let at = 0; at < value.length; at += 1) if (objectLike(value[at])) each(value[at], `[${at}]`);
    return;
  }
  if (value instanceof Map) {
    let at = 0;
    for (const [key, entry] of value) {
      const name = typeof key === 'string' ? JSON.stringify(key) : typeof key === 'number' || typeof key === 'boolean' ? String(key) : `#${at}`;
      if (objectLike(key)) each(key, `.<key #${at}>`);
      if (objectLike(entry)) each(entry, `.get(${name})`);
      at += 1;
    }
    return;
  }
  if (value instanceof Set) {
    let at = 0;
    for (const entry of value) {
      if (objectLike(entry)) each(entry, `{${at}}`);
      at += 1;
    }
    return;
  }
  for (const key of Object.keys(value)) {
    const descriptor = Object.getOwnPropertyDescriptor(value, key);
    if (!descriptor || !('value' in descriptor)) continue;
    if (objectLike(descriptor.value)) each(descriptor.value, `.${key}`);
  }
}

/**
 * The export index: Map(object -> node id), each node { parent, segment, module, plain } (plain: reached through plain objects and arrays
 * only, from an `export const` of one: a path probe/identity.mjs tablePaths can write), and `also`: Map(object -> [{ module, parent,
 * segment }]), where a later module's walk met an earlier module's object (its own path to it; once per module).
 */
function indexExports(modules, namespaces, exportLists) {
  const index = new Map();
  const parent = [];
  const segment = [];
  const owner = [];
  const plain = [];
  const also = new Map();
  const exportInfo = [];
  modules.forEach(({ name }, module) => {
    const metHere = new Set();
    const visit = (value, from, step, isPlainPath) => {
      const known = index.get(value);
      if (known !== undefined) {
        if (owner[known] !== module && !metHere.has(value)) {
          metHere.add(value);
          if (!also.has(value)) also.set(value, []);
          also.get(value).push({ module, parent: from, segment: step });
        }
        return;
      }
      const id = parent.length;
      parent.push(from);
      segment.push(step);
      owner.push(module);
      const here = isPlainPath && isPlain(value);
      plain.push(here);
      index.set(value, id);
      exportChildren(value, (child, childStep) => visit(child, id, childStep, here));
    };
    for (const [exported, isConst] of exportLists[module]) {
      const value = namespaces[module][exported];
      exportInfo.push({ module, exported, isConst, plain: isConst && isPlain(value), kind: typeof value === 'function' ? 'function' : objectLike(value) ? (Array.isArray(value) ? 'array' : value instanceof Map ? 'Map' : value instanceof Set ? 'Set' : ArrayBuffer.isView(value) ? value.constructor.name : isPlain(value) ? 'object' : `class ${Object.getPrototypeOf(value)?.constructor?.name ?? 'null'}`) : typeof value });
      if (objectLike(value)) visit(value, -1, `${name}:${exported}`, isConst);
    }
  });
  const pathOf = (id) => {
    const steps = [];
    for (let at = id; at >= 0; at = parent[at]) steps.push(segment[at]);
    return steps.reverse().join('');
  };
  const alsoOf = (value) => (also.get(value) ?? []).map(({ parent: from, segment: step }) => (from < 0 ? step : pathOf(from) + step));
  return { index, pathOf, plain, alsoOf, exportInfo, size: parent.length };
}

// FNV-1a over 32 bits, twice (two seeds), over every value under an export; for `mutated`.
const NUMBER = new Float64Array(1);
const WORDS = new Uint32Array(NUMBER.buffer);
class Digest {
  constructor() {
    this.a = 0x811c9dc5;
    this.b = 0x01000193 ^ 0x5bd1e995;
  }

  word(value) {
    this.a = Math.imul(this.a ^ value, 0x01000193) >>> 0;
    this.b = Math.imul(this.b ^ value, 0x5bd1e995) >>> 0;
  }

  text(value) {
    this.word(value.length);
    for (let at = 0; at < value.length; at += 1) this.word(value.charCodeAt(at));
  }

  number(value) {
    NUMBER[0] = value;
    this.word(WORDS[0]);
    this.word(WORDS[1]);
  }

  value(value) {
    if (typeof value === 'number') {
      this.word(1);
      this.number(value);
    } else if (typeof value === 'string') {
      this.word(2);
      this.text(value);
    } else if (typeof value === 'boolean') this.word(value ? 3 : 4);
    else if (value === null) this.word(5);
    else if (value === undefined) this.word(6);
    else this.word(7);
  }

  get hex() {
    return `${this.a.toString(16).padStart(8, '0')}${this.b.toString(16).padStart(8, '0')}`;
  }
}

/** Per export (`module:EXPORT`): the digest of every value under it (an object met again written as its number) and the objects it reaches that `index` lacks. */
function exportState(modules, namespaces, exportLists, index) {
  const out = new Map();
  modules.forEach(({ name }, module) => {
    for (const [exported] of exportLists[module]) {
      const value = namespaces[module][exported];
      const digest = new Digest();
      const numbers = new Map();
      let added = 0;
      const visit = (current) => {
        if (!objectLike(current)) {
          digest.value(current);
          return;
        }
        if (numbers.has(current)) {
          digest.word(8);
          digest.word(numbers.get(current));
          return;
        }
        numbers.set(current, numbers.size);
        if (!index.has(current)) added += 1;
        if (typeof current === 'function') {
          digest.word(9);
          return;
        }
        if (ArrayBuffer.isView(current)) {
          digest.word(10);
          digest.word(current.length);
          for (let at = 0; at < current.length; at += 1) digest.number(current[at]);
          return;
        }
        if (Array.isArray(current)) {
          digest.word(11);
          digest.word(current.length);
          for (let at = 0; at < current.length; at += 1) visit(current[at]);
          return;
        }
        if (current instanceof Map) {
          digest.word(12);
          digest.word(current.size);
          for (const [key, entry] of current) {
            visit(key);
            visit(entry);
          }
          return;
        }
        if (current instanceof Set) {
          digest.word(13);
          digest.word(current.size);
          for (const entry of current) visit(entry);
          return;
        }
        digest.word(14);
        for (const key of Object.keys(current)) {
          const descriptor = Object.getOwnPropertyDescriptor(current, key);
          if (!descriptor || !('value' in descriptor)) continue;
          digest.text(key);
          visit(descriptor.value);
        }
      };
      visit(value);
      out.set(`${name}:${exported}`, { digest: digest.hex, added });
    }
  });
  return out;
}

// ---- Walking the world ------------------------------------------------------------------------------------------------------------------

/** Every reference the world holds to an object of the index: hit(node, generalised path, isFunction). As snapshotWorld walks a world. */
function walkWorld(world, index, hit, label = 'world') {
  const seen = new Set();
  const steps = [label];
  const visit = (value) => {
    const node = index.get(value);
    if (node !== undefined) hit(node, steps.join(''), typeof value === 'function');
    if (seen.has(value)) return;
    seen.add(value);
    if (typeof value === 'function' || ArrayBuffer.isView(value)) return;
    if (Array.isArray(value)) {
      steps.push('[]');
      for (let at = 0; at < value.length; at += 1) if (objectLike(value[at])) visit(value[at]);
      steps.pop();
      return;
    }
    if (value instanceof Set) {
      steps.push('{}');
      for (const entry of value) if (objectLike(entry)) visit(entry);
      steps.pop();
      return;
    }
    if (value instanceof Map) {
      for (const [key, entry] of value) {
        if (objectLike(key)) {
          steps.push('<key>');
          visit(key);
          steps.pop();
        }
        if (objectLike(entry)) {
          steps.push('<>');
          visit(entry);
          steps.pop();
        }
      }
      return;
    }
    for (const key of Object.keys(value)) {
      const entry = value[key];
      if (!objectLike(entry)) continue;
      steps.push(/^\d+$/.test(key) ? '[]' : `.${key}`);
      visit(entry);
      steps.pop();
    }
  };
  visit(world);
}

// ---- The fights -------------------------------------------------------------------------------------------------------------------------

const DT = 1 / 60;

/**
 * live/livesim.mjs NAMED (its lines 60-81, the same expressions): the flagship duels as the sidecar starts them (createSim of the plain
 * setup: the place's arena is PLACE_ARENAS' own entry, sim.js:78-80), stepped as it steps a watched bout (stepSim with the command it
 * makes: newCommand, mode 'sandbox'; the orders newOrders), as long as the replay of the same duel.
 */
const LIVE = {
  'duel-sengoku': { steps: 900, setup: (S) => ({ mode: 'sandbox', scenario: null, muster: null, entries: [{ inputs: structuredClone(S.cases.WARRIOR.get('plate')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('tosei')), corner: 'blue' }], seed: 7, place: 'sengoku', general: null, battleMode: false, simQuality: 'high' }) },
  'duel-colosseum': { steps: 1140, setup: (S) => ({ mode: 'sandbox', scenario: null, muster: null, entries: [{ inputs: structuredClone(S.cases.WARRIOR.get('murmillo')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('retiarius')), corner: 'blue' }], seed: 152, place: 'colosseum', general: null, battleMode: false, simQuality: 'high' }) },
};

/**
 * C9's path (cast.js, custombattle.js, muster.js through sim.js createSim): a custom battle in Battle Mode as test/battlebar.test.js:11-19
 * customWorld(20) makes it (the same expressions: settleBattle, customSetup, simLevel, the level's cast, createSim; its generals and guards
 * armed), stepped as the page steps a bout (stepSim; newCommand with the setup's mode, newOrders), 600 steps.
 */
const SIM = {
  custom: {
    steps: 600,
    make: async (S) => {
      const { CUSTOM_BATTLE, customSetup, settleBattle } = await import(`${SRC_URL}custombattle.js`);
      const count = 20;
      const block = (unit, x) => Array.from({ length: count }, (_, index) => ({ unit, at: [x + (index % 2) * (x < 0 ? -1.2 : 1.2), (Math.floor(index / 2) - count / 4) * 1.1] }));
      const battle = settleBattle({ map: 'field', factions: { red: 'knights', blue: 'japanese' }, sides: { red: { men: block('plate', -6) }, blue: { men: block('ashigaruSpear', 6) } } });
      const setup = { mode: 'level', scenario: CUSTOM_BATTLE.key, muster: customSetup(battle), seed: 4, place: 'field', general: { corner: 'red', index: 0 }, battleMode: true };
      const level = S.sim.simLevel(setup);
      const cast = level.cast();
      setup.entries = ['red', 'blue'].flatMap((corner) => cast[corner].map((inputs) => ({ inputs, corner })));
      return { world: S.sim.createSim(setup, level), mode: setup.mode };
    },
  },
};

/** Every fight's key, in corpus order: the probe corpus, then `replay:<key>`, `live:<key>` and `sim:<key>`. */
async function fightKeys() {
  const { corpus, loadSource } = await import(CORPUS_URL);
  const S = await loadSource();
  const { REPLAYS } = await import(REPLAY_URL);
  return [...corpus(S).map((fight) => fight.key), ...REPLAYS.map((key) => `replay:${key}`), ...Object.keys(LIVE).map((key) => `live:${key}`), ...Object.keys(SIM).map((key) => `sim:${key}`)];
}

/**
 * The source with a tick between steps: before each think (thinkAll, and advance's own think, which runs whether or not the fight gives
 * one), after each step (step, sim.js stepSim). The same functions are called with the same arguments; a tick only reads the world.
 */
function ticking(S, tick) {
  return {
    ...S,
    thinkAll: (world, ...rest) => {
      tick(world);
      return S.thinkAll(world, ...rest);
    },
    step: (world, ...rest) => {
      const result = S.step(world, ...rest);
      tick(world);
      return result;
    },
    advance: (world, seconds, think = null, ...rest) => S.advance(world, seconds, (current, dt) => {
      tick(current);
      if (think) think(current, dt);
    }, ...rest),
    sim: {
      ...S.sim,
      stepSim: (world, ...rest) => {
        const result = S.sim.stepSim(world, ...rest);
        tick(world);
        return result;
      },
    },
  };
}

/** One fight's census, in this process: { fight, steps, walks, hits: [[path, { fn, held: [...] , also: [...] }]], added, mutated, exportInfo }. */
async function censusOfFight(key, modules, root, hooked) {
  // (--hooked: the probe hooks first, so the modules are the hooked ones, as the probe tools load them)
  if (hooked) await import('./probe/register.mjs');
  const { corpus, loadSource, runFight } = await import(CORPUS_URL);
  const S = await loadSource();
  const { probeRoot, readProbeFields } = hooked ? await import('./probe/root.mjs') : {};
  const FIELDS = hooked ? readProbeFields() : null;
  const isReplay = key.startsWith('replay:');
  const replay = isReplay ? await import(REPLAY_URL) : null;
  const list = isReplay ? modules.replay : modules.base;
  const namespaces = [];
  for (const { url } of list) namespaces.push(await import(url));
  const exportLists = list.map(({ url }, at) => exportsOf(namespaces[at], readFileSync(fileOf(url, root), 'utf8')));
  const exportsIndex = indexExports(list, namespaces, exportLists);
  const before = exportState(list, namespaces, exportLists, exportsIndex.index);

  const hits = new Map();
  const state = { world: null, every: 1, boundaryEvery: 0, inBoundaryStep: false, steps: 0, walks: 0, lastTime: undefined };
  // (unhooked: the world; hooked: the probe root `{ world, engine, memo }` a probe record holds, between steps and at a step's phase boundaries)
  const walk = (level = 'between', locals = undefined) => {
    state.walks += 1;
    walkWorld(hooked ? probeRoot(state.world, level, locals, FIELDS) : state.world, exportsIndex.index, (node, path, fn) => {
      let hit = hits.get(node);
      if (!hit) hits.set(node, (hit = { fn, held: new Set() }));
      hit.held.add(path);
    }, hooked ? 'root' : 'world');
  };
  const tick = (world) => {
    if (world !== state.world || world.time === state.lastTime) return;
    state.lastTime = world.time;
    state.steps += 1;
    state.inBoundaryStep = state.boundaryEvery > 0 && state.steps % state.boundaryEvery === 0;
    if (state.steps % state.every === 0) walk();
  };
  const start = (world) => {
    const men = world.fighters.length;
    state.world = world;
    state.every = men <= 8 ? 1 : men <= 200 ? 10 : 60;
    // (hooked: every phase boundary of steps 1, 301, 601 ... of a small fight, of step 1 of a medium one)
    state.boundaryEvery = !hooked ? 0 : men <= 8 ? 300 : men <= 200 ? Infinity : 0;
    state.inBoundaryStep = hooked && men <= 200;
    state.lastTime = world.time;
    walk();
  };
  if (hooked) {
    globalThis.__hacsProbe = (edge, level, phase, world, locals) => {
      if (world === state.world && state.inBoundaryStep) walk(level, locals?.());
    };
  }
  const T = ticking(S, tick);
  let world;
  if (isReplay) {
    const spec = replay.fights(T)[key.slice('replay:'.length)];
    if (!spec) throw new Error(`census-byref: no replay ${key}`);
    const made = spec.make();
    world = made.world;
    start(world);
    for (let index = 0; index < spec.steps; index += 1) {
      made.think(world, DT);
      T.step(world, DT);
    }
  } else if (key.startsWith('live:')) {
    const live = LIVE[key.slice('live:'.length)];
    world = T.sim.createSim(live.setup(T));
    start(world);
    const command = Object.assign(T.sim.newCommand(), { mode: 'sandbox' });
    const orders = T.control.newOrders();
    for (let index = 0; index < live.steps; index += 1) T.sim.stepSim(world, command, orders);
  } else if (key.startsWith('sim:')) {
    const spec = SIM[key.slice('sim:'.length)];
    const made = await spec.make(T);
    world = made.world;
    start(world);
    const command = Object.assign(T.sim.newCommand(), { mode: made.mode });
    const orders = T.control.newOrders();
    for (let index = 0; index < spec.steps; index += 1) T.sim.stepSim(world, command, orders);
  } else {
    const [fight] = corpus(T, key).filter((candidate) => candidate.key === key);
    if (!fight) throw new Error(`census-byref: no corpus fight ${key}`);
    world = runFight(T, fight, start);
  }
  walk();
  if (hooked) globalThis.__hacsProbe = undefined;

  const after = exportState(list, namespaces, exportLists, exportsIndex.index);
  const added = [];
  const mutated = [];
  for (const [name, then] of before) {
    const now = after.get(name);
    if (now.added > then.added) added.push([name, now.added - then.added]);
    if (now.digest !== then.digest) mutated.push(name);
  }
  // (the objects themselves, for `also`: the index keeps each object's node; a hit's object is found again by its node)
  const objectOf = new Map();
  for (const [value, node] of exportsIndex.index) if (hits.has(node)) objectOf.set(node, value);
  const out = [...hits].sort((a, b) => a[0] - b[0]).map(([node, hit]) => [exportsIndex.pathOf(node), {
    node,
    ...(hit.fn ? { fn: true } : {}),
    ...(exportsIndex.plain[node] ? {} : { outsideTablePaths: true }),
    held: [...hit.held].sort(),
    also: exportsIndex.alsoOf(objectOf.get(node)),
  }]);
  const exportInfo = exportsIndex.exportInfo.map(({ module, exported, isConst, plain, kind }) => [`${list[module].name}:${exported}`, { isConst, plain, kind }]);
  const exportsHeld = [...new Set(out.map(([path]) => path.match(/^[^:]*:[^.[{]*/)[0]))].sort();
  return { fight: key, steps: state.steps, walks: state.walks, men: world.fighters.length, exportNodes: exportsIndex.size, held: exportsHeld, hits: out, added, mutated, exportInfo };
}

// ---- The run: one process per fight, merged in corpus order ----------------------------------------------------------------------------

const SELF = fileURLToPath(import.meta.url);

function forkOne(args, message, execArgv = ['--max-old-space-size=4096']) {
  return new Promise((resolve, reject) => {
    const child = fork(SELF, args, { execArgv, stdio: ['ignore', 'inherit', 'inherit', 'ipc'] });
    let answer = null;
    child.on('message', (reply) => { answer = reply; });
    child.on('error', reject);
    child.on('exit', (code) => (answer && !answer.error ? resolve(answer) : reject(new Error(`census-byref: ${JSON.stringify(message)} ended (exit ${code}) ${answer?.error ?? 'without an answer'}`))));
    child.send(message);
  });
}

/** The census of the fights whose keys start with one of `only` (all with none): the raw results, in corpus order. */
async function runCensus({ root = null, only = null, jobs = 3, exact = false, hooked = false } = {}) {
  const rootArgs = [...(root ? ['--root', root] : []), ...(hooked ? ['--hooked'] : [])];
  const modules = await forkOne(['--graph', ...rootArgs], { graph: true }, ['--experimental-vm-modules', '--no-warnings']);
  const { keys } = await forkOne(['--keys', ...rootArgs], { keys: true });
  const fights = keys.filter((key) => !only || only.some((prefix) => (exact ? key === prefix : key.startsWith(prefix))));
  if (!fights.length) throw new Error(`census-byref: no fight matches ${only}`);
  const army = (key) => (/^(story|battle|scenario|level|custom):|^replay:sarhu/.test(key) ? 0 : 1);
  const order = fights.map((key, at) => at).sort((a, b) => army(fights[a]) - army(fights[b]) || a - b);
  const results = new Array(fights.length);
  let next = 0;
  let finished = 0;
  const started = Date.now();
  const worker = async () => {
    while (next < fights.length) {
      const at = order[next++];
      const answer = await forkOne(['--child', ...rootArgs], { fight: fights[at], modules });
      results[at] = answer.result;
      finished += 1;
      const { result, ms } = answer;
      process.stderr.write(`census-byref: ${result.fight} ${result.men} men, ${result.steps} steps, ${result.walks} walks, ${result.hits.length} objects held, ${(ms / 1000).toFixed(1)} s [${finished}/${fights.length}, ${Math.round((Date.now() - started) / 1000)} s]\n`);
    }
  };
  await Promise.all(Array.from({ length: Math.min(jobs, fights.length) }, worker));
  return { modules, results };
}

/** The census file: modules (by name), their exports and nodes, with fight counts; the exports a fight changes; the fights. */
function merge({ modules, results }) {
  const nodes = new Map();
  const exportInfo = new Map();
  const added = new Map();
  const mutated = new Map();
  for (const result of results) {
    for (const [name, info] of result.exportInfo) if (!exportInfo.has(name)) exportInfo.set(name, info);
    for (const [path, hit] of result.hits) {
      let node = nodes.get(path);
      if (!node) nodes.set(path, (node = { order: hit.node, fights: 0, fn: Boolean(hit.fn), outside: Boolean(hit.outsideTablePaths), held: new Map(), also: new Set(), fightKeys: [] }));
      node.fights += 1;
      node.fightKeys.push(result.fight);
      for (const at of hit.held) node.held.set(at, (node.held.get(at) ?? 0) + 1);
      for (const at of hit.also) node.also.add(at);
    }
    for (const [name, count] of result.added) {
      const entry = added.get(name) ?? { fights: 0, most: 0 };
      entry.fights += 1;
      entry.most = Math.max(entry.most, count);
      added.set(name, entry);
    }
    for (const name of result.mutated) mutated.set(name, (mutated.get(name) ?? 0) + 1);
  }
  const moduleOf = (path) => path.slice(0, path.indexOf(':'));
  const exportOf = (path) => {
    const colon = path.indexOf(':');
    const rest = path.slice(colon + 1);
    const end = rest.search(/[.[{]/);
    return `${path.slice(0, colon)}:${end < 0 ? rest : rest.slice(0, end)}`;
  };
  const evaluated = modules.replay.map((module) => module.name);
  const byModule = new Map();
  // (in the export walk's order: a node's number is the same in every fight's process, the replays' modules coming after the rest)
  for (const [path, node] of [...nodes].sort((a, b) => a[1].order - b[1].order)) {
    const module = moduleOf(path);
    if (!byModule.has(module)) byModule.set(module, new Map());
    const exports = byModule.get(module);
    const exported = exportOf(path);
    if (!exports.has(exported)) exports.set(exported, []);
    exports.get(exported).push([path, node]);
  }
  const fightsOf = (entries) => new Set(entries.flatMap(([, node]) => node.fightKeys)).size;
  const out = {
    version: 1,
    generator: 'unity/Tools~/census-byref.mjs',
    fights: results.length,
    walks: results.reduce((sum, result) => sum + result.walks, 0),
    tableModules: TABLE_MODULES.map((name) => `${name}.js`),
    modules: [...byModule].sort((a, b) => evaluated.indexOf(a[0]) - evaluated.indexOf(b[0])).map(([module, exports]) => {
      const all = [...exports.values()].flat();
      return {
        module,
        source: !module.startsWith('tools/'),
        registered: TABLE_MODULES.includes(module.replace(/\.js$/, '')),
        fights: fightsOf(all),
        nodes: all.length,
        exports: [...exports].map(([exported, entries]) => ({
          export: exported,
          ...(exportInfo.get(exported) ?? {}),
          fights: fightsOf(entries),
          nodes: entries.map(([path, node]) => ({
            path,
            fights: node.fights,
            ...(node.fn ? { fn: true } : {}),
            ...(node.outside ? { outsideTablePaths: true } : {}),
            held: [...node.held].sort((a, b) => b[1] - a[1] || (a[0] < b[0] ? -1 : 1)).map(([at, fights]) => ({ at, fights })),
            ...(node.also.size ? { also: [...node.also].sort() } : {}),
          })),
        })),
      };
    }),
    added: [...added].sort().map(([name, entry]) => ({ export: name, ...entry })),
    mutated: [...mutated].sort().map(([name, fights]) => ({ export: name, fights })),
    ran: results.map(({ fight, men, steps, walks, exportNodes, held }) => ({ fight, men, steps, walks, exportNodes, held })),
  };
  return out;
}

/** What the census must find (ENGINE-ROADMAP 4.3 item 2, A4's list): each a path prefix, the nodes under it held in some fight. */
export const KNOWN = [
  'moves.js:MOVES', 'moves.js:DEFENCES', 'moves.js:STYLES', 'horses.js:HORSES', 'physics/mounted.js:HORSE_SHAPE', 'scenarios.js:SCENARIOS',
  'props/arenasize.js:PLACE_ARENAS', 'physics/setpoint.js:SET_POINT_MOVE', 'physics/config.js:WORLD.walk.stance', 'physics/config.js:WORLD.runMode.stance',
];

function knownCheck(census) {
  const paths = census.modules.flatMap((module) => module.exports.flatMap((entry) => entry.nodes.map((node) => node)));
  return KNOWN.map((prefix) => {
    const under = paths.filter((node) => node.path === prefix || node.path.startsWith(`${prefix}.`) || node.path.startsWith(`${prefix}[`));
    return { prefix, nodes: under.length, fights: under.length ? Math.max(...under.map((node) => node.fights)) : 0 };
  });
}

// ---- The plant (--plant): the proof that the census misses nothing ---------------------------------------------------------------------

/**
 * One by-reference object planted in one module of a copy of src/: physics.js exports A4C_PLANT, and every world it makes holds its
 * inner object two levels down (createWorld wrapped: the original body unchanged, its world given `a4cHeld`). The census must report
 * `physics.js:A4C_PLANT.deep[0]` held at `world.a4cHeld.at[]`.
 */
const PLANT = {
  module: 'physics.js',
  edits: [
    { find: 'export function createWorld(', replace: "export function createWorld(...args) {\n  const world = createWorldUnplanted(...args);\n  world.a4cHeld = { at: [A4C_PLANT.deep[0]] };\n  return world;\n}\n\nfunction createWorldUnplanted(" },
  ],
  append: "\nexport const A4C_PLANT = { deep: [{ mark: 'a4c' }] };\n",
  node: 'physics.js:A4C_PLANT.deep[0]',
  held: 'world.a4cHeld.at[]',
  fights: ['pair:gorilla:humanoid', 'flame:douse', 'played:duel', 'replay:staff', 'live:duel-colosseum'],
};

async function plantProof(dir, jobs) {
  const copy = join(resolvePath(dir), 'src');
  if (resolvePath(copy).startsWith(resolvePath(ROOT, 'src'))) throw new Error('census-byref --plant: the copy must not be src/');
  mkdirSync(copy, { recursive: true });
  cpSync(join(ROOT, 'src'), copy, { recursive: true });
  const file = join(copy, PLANT.module);
  const original = readFileSync(file, 'utf8');
  let planted = original;
  for (const { find, replace } of PLANT.edits) {
    if (planted.split(find).length !== 2) throw new Error(`census-byref --plant: '${find}' is not in ${PLANT.module} exactly once`);
    planted = planted.replace(find, replace);
  }
  planted += PLANT.append;
  writeFileSync(file, planted);
  const verdict = [];
  let ok = true;
  const say = (line, good = true) => {
    verdict.push(`${good ? 'ok  ' : 'MISS'} ${line}`);
    if (!good) ok = false;
  };
  try {
    const withPlant = await runCensus({ root: copy, only: PLANT.fights, jobs, exact: true });
    for (const result of withPlant.results) {
      const hit = result.hits.find(([path]) => path === PLANT.node);
      say(`planted: ${result.fight}: ${PLANT.node} ${hit ? `held at ${hit[1].held.join(', ')}` : 'NOT FOUND'}`, Boolean(hit && hit[1].held.includes(PLANT.held)));
    }
    writeFileSync(file, original);
    const reverted = await runCensus({ root: copy, only: PLANT.fights, jobs, exact: true });
    const real = await runCensus({ root: null, only: PLANT.fights, jobs, exact: true });
    // (the plant's three objects number the export walk's later nodes three on: the comparison is by path)
    const strip = (result, drop) => JSON.stringify({ ...result, held: result.held.filter((name) => !drop || name !== 'physics.js:A4C_PLANT'), hits: result.hits.filter(([path]) => !drop || !path.startsWith('physics.js:A4C_PLANT')).map(([path, hit]) => [path, { ...hit, node: 0 }]), exportInfo: result.exportInfo.filter(([name]) => !drop || name !== 'physics.js:A4C_PLANT'), exportNodes: 0 });
    reverted.results.forEach((result, at) => {
      say(`reverted: ${result.fight}: the plant gone`, !result.hits.some(([path]) => path.startsWith('physics.js:A4C_PLANT')));
      say(`reverted: ${result.fight}: equal to the census of src/ itself`, JSON.stringify(result) === JSON.stringify(real.results[at]));
      say(`planted: ${result.fight}: all else equal to the census of src/ itself`, strip(withPlant.results[at], true) === strip(real.results[at], false));
    });
  } finally {
    writeFileSync(file, original);
  }
  process.stdout.write(`${verdict.join('\n')}\ncensus-byref --plant: ${ok ? 'the planted object was found, and only it' : 'FAILED'}\n`);
  return ok;
}

// ---- Entry ------------------------------------------------------------------------------------------------------------------------------

const root = argument('--root');
const hooked = process.argv.includes('--hooked');

if (process.argv.includes('--child') || process.argv.includes('--graph') || process.argv.includes('--keys')) {
  useRoot(root);
  process.once('message', async (message) => {
    try {
      const started = Date.now();
      let reply;
      if (message.graph) reply = await moduleGraph(root);
      else if (message.keys) reply = { keys: await fightKeys() };
      else reply = { result: await censusOfFight(message.fight, message.modules, root, hooked), ms: Date.now() - started };
      process.send(reply, () => process.disconnect());
    } catch (error) {
      process.send({ error: error.stack ?? String(error) }, () => process.disconnect());
    }
  });
} else if (process.argv[1] && resolvePath(process.argv[1]) === SELF) {
  const jobs = Number(argument('--jobs') ?? 3);
  const plant = argument('--plant');
  if (plant) {
    process.exit((await plantProof(plant, jobs)) ? 0 : 1);
  }
  const only = argument('--only')?.split(',');
  const outFile = argument('--out');
  if ((only || root || hooked) && !outFile && !CHECK) throw new Error('census-byref: --only, --root and --hooked write a partial or other census: give --out <file>');
  if (hooked && root) throw new Error('census-byref: --hooked reads src/ itself (the hooks check its hashes): not with --root');
  const census = merge(await runCensus({ root, only, jobs, hooked }));
  const text = `${JSON.stringify(census, null, 1)}\n`;
  let good = true;
  if (outFile && !CHECK) writeFileSync(outFile, text);
  else good = writeGeneratedFile(OUT, text, { generator: 'census-byref.mjs', label: 'unity/Tools~/census-byref.json' });
  for (const module of census.modules) process.stderr.write(`census-byref: ${module.module}${module.registered ? ' (registered)' : ''}: ${module.fights} fights, ${module.nodes} objects\n`);
  if (!only) {
    for (const { prefix, nodes, fights } of knownCheck(census)) process.stderr.write(`census-byref: known ${prefix}: ${nodes ? `${nodes} objects, in up to ${fights} fights` : 'NOT HELD'}\n`);
  }
  if (!existsSync(OUT) && CHECK) good = false;
  process.exit(good ? 0 : 1);
}
