// Phase probes of mounted fights for slice C7.5b (src/physics/mounted.js: the substep phases `horses` and `horseContacts`, the step
// phase `horseTimers`). No stepdump fight is a small mounted one (the scenario levels with horses are 24 to 80 men, ~1 MB a record),
// so the fights are made here as test/mounted.test.js makes its worlds (createWorld on FIELD with PRESETS riders and footmen), and
// recorded through the same probe hooks and root as unity/Tools~/stepdump.mjs (probe/register.mjs, root.mjs, identity.mjs): a record
// is `JSON.stringify(snapshotWorld(withTables(probeRoot(world, level, locals, FIELDS), PATHS)))`, stepdump's own line. Nothing in
// stepdump.mjs or src/ is changed.
//
//   node unity/Tools~/probes-c7-5b.mjs            the committed fixtures, into unity/Assets/Hacs/Sim/Tests/Probes~/c7-5b
//   node unity/Tools~/probes-c7-5b.mjs --check    reruns them in memory and compares byte for byte (exit 1 on a difference)
//   node unity/Tools~/probes-c7-5b.mjs --fight riders --steps 150,206 --out DIR   every horse boundary of those steps, to look at
//
// Fights (each a JS process of its own: the probe hooks and the source's module state are per process):
//   riders     a knight against Saladin, both riding (test/mounted.test.js:376 'two alike on horseback engage', its world at seed 21,
//              with Saladin as :286 meets them), thinkAll then step: they close at a gallop, their horses crash (step 206), both are
//              thrown, and the loose horses bolt away from the nearest man (loseHorse) and then stand.
//   riderfoot  a knight riding at a yari footman (:75's pair, seed 1), thinkAll then step: the footman sets his spear for horse and the
//              charging horse runs onto it (setPointOnHorses, hitHorse) and goes down (step 227).
//   bleeds     test/mounted.test.js:148 'a horse that bleeds out' as the test drives it (no think: the horse held to its goal for 2 s,
//              then `horse.bleed = 1`, then advance): horseTimers bleeds it, and it goes down 'bled out' (bringDown draws world.random).
//
// A record's name is stepdump's: `step<N>/<seq>-[sub<k>-]<edge>-<phase>.json`, <seq> the boundary's place in its step. `index.json`
// lists each phase's pair: { step, substep, phase, before, after, events } (events: world.events.length before the phase).

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { writeGeneratedFile } from './genfile.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const FIXTURES = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-5b');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/** The committed set: [fight, step, phase, substep] (substep -1 for the step phase horseTimers). */
const COMMITTED = [
  // At the gallop, closing: both horses stepped, their avoid and hedge looked at, their stride, bank and the riders' seat spring.
  ['riders', 150, 'horses', 0],
  // The two horses meet (horsesMeet's crash), on the substep it happens.
  ['riders', 206, 'horseContacts', 'crash'],
  // Both riders thrown: the loose horses bolt from the nearest man (loseHorse, steerInside).
  ['riders', 215, 'horseTimers', -1],
  // The charge onto the set spear (setPointOnHorses, hitHorse), on the substep it lands.
  ['riderfoot', 227, 'horseContacts', 'horseHit'],
  // Bleeding (horseTimers' bleed), and the step it goes down bled out (bringDown: world.random, a horseDown event).
  ['bleeds', 'bledOut', 'horseTimers', -1],
];

const FIELD = { halfX: 30, halfZ: 20 };

/** The fights, as test/mounted.test.js makes and drives its worlds. `drive(world, steps)` runs until `steps` steps are taken. */
function fights(S, PRESETS) {
  const rider = (key, extra = {}) => ({ ...structuredClone(PRESETS[key]), mounted: true, ...extra });
  const footman = (key) => structuredClone(PRESETS[key]);
  const world = (red, blue, seed) => S.createWorld([{ inputs: red, corner: 'red' }, { inputs: blue, corner: 'blue' }], { seed, arena: FIELD });
  const thinking = (w, steps) => {
    while (S.stepsTaken() < steps) {
      S.thinkAll(w, 1 / 60);
      S.step(w, 1 / 60);
    }
  };
  return {
    riders: { make: () => world(rider('knight'), rider('saladin'), 21), drive: thinking },
    riderfoot: { make: () => world(rider('knight'), footman('yari'), 1), drive: thinking },
    bleeds: {
      make: () => world(rider('samurai'), footman('yari'), 1),
      // test/mounted.test.js:148-155 (its `ride` :20-27): the yari man out, the horse held to a trot's goal 2 s, then bleeding 1.2 s.
      drive: (w, steps) => {
        const [horse] = w.horses;
        w.fighters[1].state = 'out';
        for (let t = 0; t < 2 && S.stepsTaken() < steps; t += 1 / 60) {
          horse.goal = { heading: 0, speed: 8 };
          horse.goalAt = w.time + 1;
          for (const other of w.horses) other.goalAt = w.time + 1;
          S.advance(w, 1 / 60);
        }
        if (S.stepsTaken() >= steps) return;
        horse.bleed = 1;
        S.advance(w, 1.2);
      },
    },
  };
}

/**
 * One fight in this process: the boundaries `wanted` asks for ({ step: Set of `<edge>:<level>:<phase>@<substep>` or `*` }), written to
 * `dir/<fight>` (or kept in memory when `dir` is null), with the index. Returns { files: Map(name -> text), index, marks }.
 * `marks`: per step, the substeps whose horseContacts added a horseCrash / horseHit event, and the step a horseDown 'bled out' came.
 */
async function dump(fight, wanted, last) {
  await import('./probe/register.mjs');
  const { loadSource } = await import('./probe/corpus.mjs');
  const { probeRoot, readProbeFields } = await import('./probe/root.mjs');
  const { tablePaths, withTables } = await import('./probe/identity.mjs');
  const { PRESETS } = await import('../../src/body.js');
  const S = await loadSource();
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  let step = 0;
  S.stepsTaken = () => step;
  const setup = fights(S, PRESETS)[fight];
  const world = setup.make();
  let substep = -1;
  let seq = 0;
  const files = new Map();
  const records = [];
  const open = new Map();
  const marks = { crash: {}, horseHit: {}, bledOut: null };
  globalThis.__hacsProbe = (edge, level, phase, probed, locals) => {
    if (probed !== world) return;
    if (edge === 'before' && level === 'step' && phase === 'begin') {
      step += 1;
      seq = 0;
    }
    if (level === 'substep' && edge === 'before' && phase === 'horses') substep = locals().substep;
    if (level === 'step') substep = -1;
    const at = `${edge}:${level}:${phase}@${substep}`;
    const pick = wanted.get(step);
    if (pick && (pick.has('*') || pick.has(at))) {
      const name = `step${step}/${String(seq).padStart(3, '0')}-${substep >= 0 ? `sub${substep}-` : ''}${edge}-${phase}.json`;
      files.set(name, JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, level, locals?.(), FIELDS), PATHS))));
      const key = `${step}:${substep}:${phase}`;
      if (edge === 'before') open.set(key, { step, substep, phase, before: name, events: world.events.length });
      else if (open.has(key)) records.push({ ...open.get(key), after: name });
    }
    if (phase === 'horseContacts' && level === 'substep') {
      if (edge === 'before') marks.before = world.events.length;
      else {
        for (const event of world.events.slice(marks.before)) {
          if (event.kind === 'horseCrash') (marks.crash[step] ??= []).push(substep);
          if (event.kind === 'horseHit') (marks.horseHit[step] ??= []).push(substep);
        }
      }
    }
    if (phase === 'horseTimers' && edge === 'after' && marks.bledOut === null && world.events.some((event) => event.kind === 'horseDown' && event.effects[0] === 'bled out')) marks.bledOut = step;
    seq += 1;
  };
  setup.drive(world, last);
  globalThis.__hacsProbe = undefined;
  return { files, records, marks };
}

const uniq = (list) => [...new Set(list)];

/** The boundaries of the committed set for one fight, its marked steps resolved (a first pass finds them). */
async function committed(fight) {
  const entries = COMMITTED.filter(([name]) => name === fight);
  // A first pass, recording nothing, finds the marked substeps and steps.
  const numeric = entries.map(([, step]) => (typeof step === 'number' ? step : 0));
  const scout = await dump(fight, new Map(), Math.max(400, ...numeric));
  const wanted = new Map();
  for (const [, stepSpec, phase, substepSpec] of entries) {
    const step = stepSpec === 'bledOut' ? scout.marks.bledOut : stepSpec;
    if (!step) throw new Error(`probes-c7-5b: ${fight} never reached ${stepSpec}`);
    const level = substepSpec === -1 ? 'step' : 'substep';
    let substep = substepSpec;
    if (substepSpec === 'crash' || substepSpec === 'horseHit') {
      const at = scout.marks[substepSpec][step];
      if (!at?.length) throw new Error(`probes-c7-5b: ${fight} step ${step} has no ${substepSpec} in horseContacts`);
      substep = at[0];
    }
    const set = wanted.get(step) ?? new Set();
    set.add(`before:${level}:${phase}@${substep}`);
    set.add(`after:${level}:${phase}@${substep}`);
    wanted.set(step, set);
  }
  return wanted;
}

/** Run `fight` in a child process (the hooks and module state are per process): its files and index, as JSON on stdout. */
function child(fight, args) {
  const out = execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--child', fight, ...args], { encoding: 'utf8', maxBuffer: 1 << 30 });
  return JSON.parse(out);
}

async function childMain() {
  const at = process.argv.indexOf('--child');
  const fight = process.argv[at + 1];
  let wanted;
  let last;
  if (process.argv.includes('--committed')) {
    wanted = await committed(fight);
    last = Math.max(...wanted.keys());
  } else {
    const steps = argument('--steps').split(',').map(Number);
    wanted = new Map(steps.map((step) => [step, new Set(['*'])]));
    last = Math.max(...steps);
  }
  // The scout ran in this process: a fresh one records (module state, stepStamp, memos start as a fresh process has them).
  if (process.argv.includes('--committed') && !process.argv.includes('--recording')) {
    const spec = [...wanted.entries()].map(([step, set]) => `${step}=${[...set].join('|')}`).join(';');
    process.stdout.write(execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--child', fight, '--record', spec], { encoding: 'utf8', maxBuffer: 1 << 30 }));
    return;
  }
  const { files, records } = await dump(fight, wanted, last);
  process.stdout.write(JSON.stringify({ files: [...files.entries()], records }));
}

async function recordMain() {
  const at = process.argv.indexOf('--child');
  const fight = process.argv[at + 1];
  const spec = argument('--record');
  const wanted = new Map(spec.split(';').map((part) => {
    const [step, list] = part.split('=');
    return [Number(step), new Set(list.split('|'))];
  }));
  const { files, records } = await dump(fight, wanted, Math.max(...wanted.keys()));
  process.stdout.write(JSON.stringify({ files: [...files.entries()], records }));
}

function write(dir, fight, result, check) {
  let ok = true;
  const label = (name) => `Probes~/c7-5b/${fight}/${name}`;
  const expected = new Set(result.files.map(([name]) => name));
  for (const [name, text] of result.files) {
    const file = join(dir, fight, name);
    if (check) {
      if (!existsSync(file) || readFileSync(file, 'utf8') !== text) {
        console.error(`probes-c7-5b --check: ${label(name)} differs`);
        ok = false;
      }
    } else {
      mkdirSync(dirname(file), { recursive: true });
      writeFileSync(file, text);
    }
  }
  const index = `${JSON.stringify({ fight, source: 'unity/Tools~/probes-c7-5b.mjs', records: result.records }, null, 1)}\n`;
  ok = writeGeneratedFile(join(dir, fight, 'index.json'), index, { generator: 'probes-c7-5b.mjs', label: label('index.json') }) && ok;
  if (check && existsSync(join(dir, fight))) {
    // No stale record left behind.
    const listed = readdirSync(join(dir, fight), { recursive: true }).map((name) => name.replace(/\\/g, '/')).filter((name) => name.endsWith('.json'));
    for (const name of listed) {
      if (name !== 'index.json' && !expected.has(name)) {
        console.error(`probes-c7-5b --check: ${label(name)} is not made any more`);
        ok = false;
      }
    }
  }
  return ok;
}

if (process.argv.includes('--record')) await recordMain();
else if (process.argv.includes('--child')) await childMain();
else if (argument('--fight')) {
  const fight = argument('--fight');
  const dir = argument('--out');
  if (!dir) throw new Error('probes-c7-5b: --out <dir>');
  const result = child(fight, ['--steps', argument('--steps') ?? '1']);
  rmSync(join(dir, fight), { recursive: true, force: true });
  write(dir, fight, result, false);
} else {
  const check = process.argv.includes('--check');
  let ok = true;
  for (const fight of uniq(COMMITTED.map(([name]) => name))) {
    const result = child(fight, ['--committed']);
    if (!check) rmSync(join(FIXTURES, fight), { recursive: true, force: true });
    ok = write(FIXTURES, fight, result, check) && ok;
    console.log(`${fight}: ${result.files.length} records, ${result.records.length} phase pairs${check ? '' : ' written'}`);
  }
  if (check) console.log(ok ? 'probes-c7-5b: up to date' : 'probes-c7-5b: OUT OF DATE');
  process.exit(ok ? 0 : 1);
}
