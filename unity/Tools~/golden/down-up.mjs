// Golden for slice C7.5a (src/physics/rising.js, diveroll.js, grappling.js, quadruped.js, afflictions.js): every exported
// function, on the fighters of real probe states. Node 22.
//
//   node unity/Tools~/golden/down-up.mjs                 write Tests/Golden/down-up.json
//   node unity/Tools~/golden/down-up.mjs --records DIR   also write each op's after-record into DIR (for a failing C# op: diff it)
//
// The states are the committed probe records of slice C7.5a (Tests/Probes~/c7-5a, unity/Tools~/probes-c7-5a.mjs): the fight is
// run again under the probe hooks to the record's boundary (before:substep:pins at the step's first substep), the state there is
// checked to be the record (sha256 of the same text), and the source's functions are called on the live world. The C# test loads
// the record and calls the C# functions on the same fighters.
//   pure: functions that change nothing (or only a cache of their own) called in one run per state, in a fixed order.
//   ops:  functions that change the world, each alone in a run of its own (a child process): its result and the sha256 of the
//         probe record of the world after it (the C# test saves its world after the same call and compares the text's hash).
// Numbers are f64 (run.mjs): "<JS text> <bits>". A fighter in a result is its id.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { f64, root, writeGolden } from './run.mjs';

const ME = fileURLToPath(import.meta.url);
const PROBES = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-5a');
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');

/** The states: probes-c7-5a.mjs's records before the Pins phase. */
const SITES = [
  { fight: 'scenario-subway', step: 600 },
  { fight: 'scenario-subway', step: 700 },
  { fight: 'scenario-subway', step: 760 },
  { fight: 'animals', step: 450 },
];
const RECORD = 'before-pins';
const recordOf = (site) => `${site.fight}/step${site.step}/025-sub0-${RECORD}.json`;

/** A value as the golden holds it: numbers f64, typed arrays as arrays, a fighter as its id, undefined left out of objects. */
function enc(value) {
  if (typeof value === 'number') return f64(value);
  if (value === null || typeof value === 'string' || typeof value === 'boolean') return value;
  if (value === undefined) return null;
  if (ArrayBuffer.isView(value) || Array.isArray(value)) return Array.from(value, enc);
  if (value.body && value.x && typeof value.id === 'number') return { fighter: value.id };
  const out = {};
  for (const [key, member] of Object.entries(value)) if (member !== undefined && typeof member !== 'function') out[key] = enc(member);
  return out;
}

// ---- One state (the child process): run to the record's boundary and work there. ----

async function atSite(index, work) {
  await import('../probe/register.mjs');
  const { loadSource } = await import('../probe/corpus.mjs');
  const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
  const { tablePaths, withTables } = await import('../probe/identity.mjs');
  const S = await loadSource();
  const M = {
    rising: await import(pathToFileURL(join(root, 'src/physics/rising.js')).href),
    diveroll: await import(pathToFileURL(join(root, 'src/physics/diveroll.js')).href),
    grappling: await import(pathToFileURL(join(root, 'src/physics/grappling.js')).href),
    quadruped: await import(pathToFileURL(join(root, 'src/physics/quadruped.js')).href),
    afflictions: await import(pathToFileURL(join(root, 'src/physics/afflictions.js')).href),
    config: await import(pathToFileURL(join(root, 'src/physics/config.js')).href),
  };
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const site = SITES[index];
  // (stepdump.mjs's fights: scenarioWorld's level, the animals' duel; think then step, 1/60 s.)
  const world = site.fight === 'animals' ? S.cases.duel('gorilla', 'humanoid', 1) : S.scenarioWorld(site.fight.slice('scenario-'.length), 1);
  const want = sha(readFileSync(join(PROBES, recordOf(site)), 'utf8'));
  const STOP = new Error('down-up: done');
  let step = 0;
  let substep = -1;
  let result;
  globalThis.__hacsProbe = (edge, level, phase, probed, locals) => {
    if (probed !== world) return;
    if (edge === 'before' && level === 'step' && phase === 'begin') step += 1;
    if (level === 'substep' && edge === 'before' && phase === 'horses') substep = locals().substep;
    if (step !== site.step || substep !== 0 || edge !== 'before' || level !== 'substep' || phase !== 'pins') return;
    const record = () => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, level, locals?.(), FIELDS), PATHS)));
    if (sha(record()) !== want) throw new Error(`down-up: ${recordOf(site)} is not the state the run reaches (run probes-c7-5a.mjs --check)`);
    result = work(S, M, world, record);
    throw STOP;
  };
  try {
    for (let at = 0; at < site.step; at += 1) {
      S.thinkAll(world, DT);
      S.step(world, DT);
    }
  } catch (error) {
    if (error !== STOP) throw error;
  } finally {
    globalThis.__hacsProbe = undefined;
  }
  if (result === undefined) throw new Error(`down-up: ${recordOf(site)}: the boundary was never reached`);
  return result;
}

/** The other fighters, in order. */
const others = (world, fighter) => world.fighters.filter((other) => other !== fighter);

/** Every pure function, on every fighter (and every other fighter, where it takes two), in this order. */
function pure(S, M, world) {
  const { rising, diveroll, grappling, quadruped, afflictions } = M;
  const entries = [];
  const add = (fn, args, compute) => entries.push({ fn, ...args, out: enc(compute()) });
  const facts = world.fighters.map((f) => ({ id: f.id, state: f.state, rise: f.rise?.stage ?? null, pin: Boolean(f.pin), clinch: Boolean(f.clinch), rush: Boolean(f.rush), kit: Boolean(f.heat?.kit) }));
  for (const f of world.fighters) {
    const i = f.id;
    // rising.js
    add('riseForces', { fighter: i, strength: f64(1) }, () => rising.riseForces(f, 1));
    add('riseForces', { fighter: i, strength: f64(0.5) }, () => rising.riseForces(f, 0.5));
    add('riseMargins', { fighter: i }, () => rising.riseMargins(f));
    add('riseMargins', { fighter: i, strength: f64(1), lead: 'l' }, () => rising.riseMargins(f, 1, 'l'));
    add('riseMargins', { fighter: i, strength: f64(0.7), lead: 'r' }, () => rising.riseMargins(f, 0.7, 'r'));
    // (stagePace over his own margins: the source's inputs, as updateRise gives them.)
    const margins = rising.riseMargins(f);
    for (const stage of ['push', 'step', 'kneel', 'stand']) add('stagePace', { margin: f64(margins[stage]) }, () => rising.stagePace(margins[stage]));
    if (f.rise && f.rise.stage !== 'stand') for (let part = 0; part < 15; part += 1) add('riseTarget', { fighter: i, index: part }, () => rising.riseTarget(f, part));
    add('liftMargin', { fighter: i, scale: f64(1) }, () => rising.liftMargin(f.body));
    add('liftMargin', { fighter: i, scale: f64(0.6) }, () => rising.liftMargin(f.body, 0.6));
    add('standWobble', { fighter: i }, () => rising.standWobble(f));
    // diveroll.js
    add('tuckFold', { fighter: i }, () => diveroll.tuckFold(f.body));
    add('diveRollBody', { fighter: i }, () => diveroll.diveRollBody(f));
    add('diveRollBody', { fighter: i, legs: { l: f64(1), r: f64(0.5) }, strength: f64(0.8) }, () => diveroll.diveRollBody(f, { legs: { l: 1, r: 0.5 }, strength: 0.8 }));
    const modelArgs = { speed: 4, dir: [0.6, 0.8], centre: [0.1, 1, -0.2], side: -1 };
    add('diveRollModel', { fighter: i, speed: f64(4), dir: enc(modelArgs.dir), centre: enc(modelArgs.centre), side: f64(-1) }, () => diveroll.diveRollModel(f, modelArgs));
    // (stepDiveRollModel: that model stepped to its outcome at 1/120 s, as diveRollOutlook steps it.)
    add('stepDiveRollModel', { fighter: i, speed: f64(4), dir: enc(modelArgs.dir), centre: enc(modelArgs.centre), side: f64(-1), dt: f64(1 / 120) }, () => {
      const model = diveroll.diveRollModel(f, modelArgs);
      const outcomes = [];
      let outcome = null;
      for (let n = 0; n < 600 && !outcome; n += 1) outcomes.push((outcome = diveroll.stepDiveRollModel(model, f, 1 / 120)));
      return { steps: outcomes.length, outcome, model };
    });
    add('diveRollOutlook', { fighter: i, speed: f64(3), side: f64(1) }, () => diveroll.diveRollOutlook(f, 3));
    add('diveRollOutlook', { fighter: i, speed: f64(6), side: f64(-1) }, () => diveroll.diveRollOutlook(f, 6, { side: -1 }));
    add('wantsDiveRoll', { fighter: i }, () => diveroll.wantsDiveRoll(world, f));
    for (const o of others(world, f)) add('wantsDiveRoll', { fighter: i, striker: o.id }, () => diveroll.wantsDiveRoll(world, f, o));
    // grappling.js
    add('grapplingOf', { fighter: i }, () => grappling.grapplingOf(f));
    for (const o of others(world, f)) {
      add('grappleOver', { fighter: i, other: o.id }, () => grappling.grappleOver(f, o));
      add('grappleEdge', { fighter: i, other: o.id }, () => grappling.grappleEdge(f, o));
      add('clinchGrip', { fighter: i, other: o.id }, () => grappling.clinchGrip(f, o));
      add('shoulderThrowOf', { fighter: i, other: o.id }, () => grappling.shoulderThrowOf(f, o));
      add('shootable', { fighter: i, other: o.id }, () => grappling.shootable(f, o));
    }
    add('biteOf', { fighter: i }, () => grappling.biteOf(f));
    add('pinPoints', { fighter: i }, () => grappling.pinPoints(f));
    add('pinnedBy', { fighter: i }, () => grappling.pinnedBy(world, f));
    add('neckLow', { fighter: i }, () => grappling.neckLow(f));
    // quadruped.js
    add('quadBody', { fighter: i }, () => quadruped.quadBody(f.body));
    add('goesOnFours', { fighter: i }, () => quadruped.goesOnFours(f.body));
    add('quadWanted', { fighter: i }, () => quadruped.quadWanted(f));
    add('onFours', { fighter: i }, () => quadruped.onFours(f));
    add('quadBearing', { fighter: i }, () => quadruped.quadBearing(f));
    add('quadRunSpeed', { fighter: i, sprint: false }, () => quadruped.quadRunSpeed(f, false));
    add('quadRunSpeed', { fighter: i, sprint: true }, () => quadruped.quadRunSpeed(f, true));
    add('quadRush', { fighter: i }, () => quadruped.quadRush(f));
    add('handsBase', { fighter: i }, () => quadruped.handsBase(f));
    add('styledCharge', { fighter: i }, () => quadruped.styledCharge(f));
    // afflictions.js
    add('nauseaOf', { fighter: i }, () => afflictions.nauseaOf(f));
    add('staminaCeiling', { fighter: i }, () => afflictions.staminaCeiling(f));
    add('nauseaRecovery', { fighter: i }, () => afflictions.nauseaRecovery(f));
    add('recoverUnder', { fighter: i, gain: f64(0.3) }, () => afflictions.recoverUnder(f, 0.3));
    add('heaveOf', { fighter: i, time: f64(world.time) }, () => afflictions.heaveOf(f, world.time));
    add('chillOf', { fighter: i }, () => afflictions.chillOf(f));
    add('coldStrength', { fighter: i }, () => afflictions.coldStrength(f));
    if (f.heat?.kit) add('tissueInsulation', { fighter: i, area: f64(f.heat.kit.area) }, () => afflictions.tissueInsulation(f.body, f.heat.kit.area));
    add('tissueInsulation', { fighter: i, area: f64(1.5) }, () => afflictions.tissueInsulation(f.body, 1.5));
    add('frozenToDeath', { fighter: i }, () => afflictions.frozenToDeath(f));
  }
  add('groundChills', {}, () => afflictions.groundChills(world));
  return { facts, entries };
}

/**
 * The ops on a state: [name, args, run(S, M, world) -> result]. Who each applies to is read from the state's facts (the pure
 * run's): a rise to update, a man down to start one, and so on; a function whose state no record holds is not here (the
 * report names them).
 */
function opsOf(facts) {
  const ops = [];
  for (const fact of facts) {
    const i = fact.id;
    const others = facts.filter((other) => other.id !== i).map((other) => other.id);
    ops.push({ fn: 'restedToRise', fighter: i, dt: f64(DT), times: 2 });
    if (fact.state !== 'up' && fact.state !== 'out' && !fact.rise) ops.push({ fn: 'beginRise', fighter: i, fromKnees: false });
    if (fact.rise) ops.push({ fn: 'updateRise', fighter: i, dt: f64(DT) });
    if (fact.rise === 'stand') ops.push({ fn: 'riseTarget', fighter: i });
    if (fact.state === 'up') ops.push({ fn: 'startDiveRoll', fighter: i });
    if (fact.state === 'up') ops.push({ fn: 'updateDiveRoll', fighter: i, dt: f64(1 / 120), steps: 6 });
    if (fact.clinch) ops.push({ fn: 'holdClinch', fighter: i });
    ops.push({ fn: 'startPin', fighter: i });
    ops.push({ fn: 'countPin', fighter: i, dt: f64(DT) });
    for (const o of others) {
      ops.push({ fn: 'driveClinch', fighter: i, other: o });
      ops.push({ fn: 'throwFromHold', fighter: i, other: o });
      ops.push({ fn: 'shoulderThrow', fighter: i, other: o });
      ops.push({ fn: 'drive', fighter: i, other: o, direction: enc([0.6, 0.3, -0.8]), share: f64(0.7), reaction: f64(0.5) });
    }
    ops.push({ fn: 'quadPose', fighter: i, dt: f64(DT) });
    ops.push({ fn: 'stepNausea', fighter: i, dt: f64(DT) });
    // (stepCold: with his kit's heat as stepHeat reckons it, a man without one (a machine, stepHeat's early return) has none.)
    if (fact.kit) ops.push({ fn: 'stepCold', fighter: i, made: f64(120), dry: f64(80), dt: f64(DT) });
    // (`air`: the world's climate's, as stepCold passes it.)
    ops.push({ fn: 'groundContact', fighter: i });
  }
  return ops;
}

const num = (text) => Number(text.split(' ')[0]);

/** One op, run on the live world (args as the golden holds them). */
function runOp(S, M, world, op) {
  const { rising, diveroll, grappling, quadruped, afflictions } = M;
  const f = world.fighters[op.fighter];
  const o = op.other === undefined ? null : world.fighters[op.other];
  switch (op.fn) {
    case 'restedToRise': return [rising.restedToRise(f, num(op.dt)), rising.restedToRise(f, num(op.dt))];
    case 'beginRise': return rising.beginRise(f, { fromKnees: op.fromKnees }) ?? null;
    case 'updateRise': return rising.updateRise(f, num(op.dt)) ?? null;
    case 'riseTarget': return Array.from({ length: 15 }, (_, part) => rising.riseTarget(f, part));
    case 'startDiveRoll': return diveroll.startDiveRoll(world, f);
    case 'updateDiveRoll': {
      // Into a roll, then `steps` substeps of it as physics.js drives it: every part's target, then the update.
      const started = diveroll.startDiveRoll(world, f);
      const steps = [];
      for (let n = 0; n < op.steps; n += 1) {
        const targets = Array.from({ length: 15 }, (_, part) => diveroll.diveRollTarget(f, part));
        steps.push({ targets, result: diveroll.updateDiveRoll(world, f, num(op.dt)) ?? null });
      }
      return { started, steps };
    }
    case 'holdClinch': return grappling.holdClinch(world, f) ?? null;
    case 'startPin': return grappling.startPin(world, f);
    case 'countPin': return grappling.countPin(world, f, num(op.dt)) ?? null;
    case 'driveClinch': return grappling.driveClinch(world, f, o) ?? null;
    case 'throwFromHold': return grappling.throwFromHold(world, f, o) ?? null;
    case 'shoulderThrow': return grappling.shoulderThrow(world, f, o);
    case 'drive': return grappling.drive(world, f, o, op.direction.map(num), num(op.share), num(op.reaction)) ?? null;
    case 'quadPose': return quadruped.quadPose(world, f, f.intent, num(op.dt)) ?? null;
    case 'stepNausea': return afflictions.stepNausea(world, f, num(op.dt)) ?? null;
    case 'stepCold': return afflictions.stepCold(world, f, f.heat.kit, num(op.made), num(op.dry), num(op.dt)) ?? null;
    case 'groundContact': return afflictions.groundContact(world, f, world.climate?.air ?? M.config.WORLD.heat.reference.air);
    default: throw new Error(`down-up: no op ${op.fn}`);
  }
}

// ---- The parent: a child per state for the pure functions, a child per op. ----

const child = (args) => JSON.parse(execFileSync(process.execPath, [ME, ...args], { encoding: 'utf8', maxBuffer: 1 << 28, cwd: root }));

if (process.argv.includes('--pure')) {
  const index = Number(process.argv[process.argv.indexOf('--pure') + 1]);
  console.log(JSON.stringify(await atSite(index, (S, M, world) => pure(S, M, world))));
} else if (process.argv.includes('--op')) {
  const index = Number(process.argv[process.argv.indexOf('--op') + 1]);
  const op = JSON.parse(process.argv[process.argv.indexOf('--op') + 2]);
  const records = process.argv.includes('--records') ? process.argv[process.argv.indexOf('--records') + 1] : null;
  console.log(JSON.stringify(await atSite(index, (S, M, world, record) => {
    let out;
    let threw = null;
    try {
      out = enc(runOp(S, M, world, op));
    } catch (error) {
      // (A source function that throws on this state: recorded, and the C# must throw too.)
      threw = String(error?.message ?? error);
    }
    const after = record();
    if (records) {
      const file = join(records, `${SITES[index].fight}-${SITES[index].step}-${op.fn}-${op.fighter}${op.other === undefined ? '' : `-${op.other}`}.json`);
      writeFileSync(file, after);
    }
    return threw === null ? { out, after: sha(after) } : { threw, after: sha(after) };
  })));
} else {
  const records = process.argv.includes('--records') ? process.argv[process.argv.indexOf('--records') + 1] : null;
  if (records) mkdirSync(records, { recursive: true });
  const sites = [];
  const pures = [];
  const ops = [];
  for (let index = 0; index < SITES.length; index += 1) {
    const { facts, entries } = child(['--pure', String(index)]);
    sites.push({ ...SITES[index], record: recordOf(SITES[index]), fighters: facts });
    for (const entry of entries) pures.push({ site: index, ...entry });
    for (const op of opsOf(facts)) {
      const done = child(['--op', String(index), JSON.stringify(op), ...(records ? ['--records', records] : [])]);
      ops.push({ site: index, ...op, ...done });
    }
  }
  writeGolden('down-up', { sites, pure: pures, ops });
  console.log(`down-up: ${sites.length} states, ${pures.length} pure calls, ${ops.length} ops`);
}
