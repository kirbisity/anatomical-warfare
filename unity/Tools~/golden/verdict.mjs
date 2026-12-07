// Golden for slice A11a (BF, part a): sim.js:347 worldHash and battleend.js, the battle's verdict, on committed world records:
// node unity/Tools~/golden/verdict.mjs -> Tests/Golden/verdict.json (a rerun is byte-identical; git status on it is the evidence).
//
// Every state is a committed record that a fight run again here reaches (sha256 of the same text, as the record's own tool writes it), so the
// C# loads the very world the JS had. Each fight runs in a child process of its own (a module's state is the process's).
//  1. `hashes`: worldHash on the live world at each record:
//     - B2's frames (Probes~/b2-frames: every chosen frame of the eight replays, replay.mjs fights run as golden/frames.mjs runs them);
//     - the world.json records (stepdump.mjs's duel, snapshotWorld at before:step:begin: Probes~/duel/step2, step300, c7-2's step97, step1210);
//     - ai-think.mjs's seven sites (probe records inside a step: C7.4b's 2v2, Sarhu's 60, the wokou level; C7.5c's archers and the port; C7.5b's
//       riders at a substep's horses; C7.5d's Qi Jiguang level).
//     (ORC's corpus in scratch carries the JS's worldHash at each step's two ends in its index.json, orc.mjs: the C# test reads it there.)
//  2. `verdicts`: battleend.js on B2's frames at the middle (Math.floor(frames / 2)) and the last frame of each replay, as fixed sequences of
//     calls, each on the world as the steps before it left it: `call` (the function, its arguments, its result, and the sha256 of the whole
//     probe record after it: a read must leave it as it was), `time` (world.time set to these bits) and `state` (men's `state` set: a rout made
//     and undone, so the defeat, the rally, the reversal and the verdict are reached on a real battle's men). The sequences:
//       judge     every fight: judgeBattle fresh, the defeat's hold and confirmation waited out, concludeBattle, the chase's quiet;
//       limit     sarhu60: the time limit reached (the momentum's verdict);
//       conclude  sarhu60: the hold waited out, then the player's Conclude;
//       last      the flagship duels (duel-sengoku, duel-colosseum): blue's man put out, so boutWinner calls it (the duel's verdict), then the chase;
//       rout      sarhu60: blue's line cut to its weakest men on the remnant test's own edge (only that compare decides), to 30% (not
//                 collapsing: spent at 25%), then to 3 men (the defeat), its men back (the rally), red's line
//                 cut to 3 (the defeat reversed), the verdict, the chase.
//     Between the writers, the reads (isBattle, battleTimeLimit, momentumOf, lastChargeDue, pursuing per corner) on the state as it stands.
//  3. `battleEnd`: BATTLE_END's numbers by bits (the C# hand-types them: the test checks each).
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync } from 'node:zlib';
import { f64, load, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`verdict golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const PROBES = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~');
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

const FRAMES_INDEX = JSON.parse(readFileSync(join(PROBES, 'b2-frames', 'index.json'), 'utf8'));
const recordAt = (relative) => {
  const bytes = readFileSync(join(PROBES, relative));
  return (relative.endsWith('.gz') ? gunzipSync(bytes) : bytes).toString('utf8');
};

// (ai-think.mjs's sites, the same records.)
const SITES = [
  { fight: '2v2', step: 310, phase: 'debris', record: 'c7-4b/2v2/step310/230-before-debris.json' },
  { fight: 'battle-sarhu60', step: 600, phase: 'debris', record: 'c7-4b/battle-sarhu60/step600/230-before-debris.json' },
  { fight: 'scenario-wokou', step: 820, phase: 'lodged', record: 'c7-4b/scenario-wokou/step820/246-before-lodged.json' },
  { fight: 'archers', step: 100, phase: 'arrows', record: 'c7-5c/archers/step100/232-before-arrows.json' },
  { fight: 'port', step: 100, phase: 'thrown', record: 'c7-5c/port/step100/236-before-thrown.json' },
  { fight: 'riders', step: 150, phase: 'horses', substep: 0, record: 'c7-5b/riders/step150/013-sub0-before-horses.json' },
  { fight: 'scenario-qiJiguang', step: 20, phase: 'ladders', record: 'c7-5d-field/scenario-qiJiguang/step20/240-before-ladders.json.gz' },
];

// (stepdump.mjs's duel: S.cases.duel('plate', 'tosei', 7), thinkAll then step; world.json written at before:step:begin, after the think.)
const WORLD_JSON = [
  { step: 2, record: 'duel/step2/world.json' },
  { step: 97, record: 'c7-2/duel-97/duel/step97/world.json' },
  { step: 300, record: 'duel/step300/world.json' },
  { step: 1210, record: 'c7-2/duel-1210/duel/step1210/world.json' },
];

const SEQUENCES = { all: ['judge'], battle: ['limit', 'conclude', 'rout'], flagship: ['last'] };
const FLAGSHIPS = ['duel-sengoku', 'duel-colosseum'];

/** A result as the golden keeps it: f64 numbers, null, strings, booleans, {u: 0} for undefined, {o: [[key, value]...]} for an object. */
function enc(x) {
  if (x === undefined) return { u: 0 };
  if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
  if (typeof x === 'number') return f64(x);
  if (Array.isArray(x)) return x.map(enc);
  if (typeof x === 'object') return { o: Object.entries(x).map(([key, value]) => [key, enc(value)]) };
  throw new Error(`verdict: a ${typeof x} in a result`);
}

async function probeTools() {
  const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
  const { tablePaths, withTables } = await import('../probe/identity.mjs');
  return { probeRoot, FIELDS: readProbeFields(), PATHS: await tablePaths(), withTables };
}

/** The verdict's sequence `name` on `world` (a B2 frame's): its steps, each with what it did. */
function sequence(name, world, S, BE, record) {
  const steps = [];
  const call = (fn, args, run) => {
    let row;
    try {
      row = { op: 'call', fn, a: args, r: enc(run()) };
    } catch (error) {
      if (process.env.VERDICT_DEBUG) console.error(error);
      row = { op: 'call', fn, a: args, threw: error.constructor.name };
    }
    row.sha = sha(record());
    steps.push(row);
  };
  const reads = () => {
    call('isBattle', [], () => BE.isBattle(world));
    call('battleTimeLimit', [], () => BE.battleTimeLimit(world));
    for (const corner of ['red', 'blue']) call('momentumOf', [corner], () => BE.momentumOf(world, corner));
    for (const corner of ['red', 'blue']) call('lastChargeDue', [corner], () => BE.lastChargeDue(world, corner));
    for (const corner of ['red', 'blue']) call('pursuing', [corner], () => BE.pursuing(world, corner));
  };
  const judge = () => call('judgeBattle', [], () => BE.judgeBattle(world));
  const time = (to) => {
    world.time = to;
    steps.push({ op: 'time', to: f64(to) });
  };
  const wait = (seconds) => time(world.time + seconds);
  const state = (men) => {
    for (const [id, value] of men) world.fighters[id].state = value;
    steps.push({ op: 'state', men });
  };
  /** `corner`'s men still fighting cut to `keep` (the first `keep` of them in world.fighters' order stay): [id, 'out'] each, and the undo. */
  const cut = (corner, keep) => {
    const fighting = world.fighters.filter((fighter) => fighter.corner === corner && S.stillFighting(fighter));
    const gone = fighting.slice(keep);
    return { out: gone.map((fighter) => [fighter.id, 'out']), back: gone.map((fighter) => [fighter.id, fighter.state]) };
  };
  const spec = BE.BATTLE_END;
  /**
   * `corner`'s line cut to the weakest K of its men still fighting, the fewest K that leave it on the remnant test's own edge (sideCollapsed:
   * more than `remnant` of its men fighting and its strength above `spent` of its worth, so not collapsing, while the enemy has `outnumbered`
   * times its strength): there only the remnant compare decides (turned round, it says collapsing). Null when no K does. A margin of 1e-4
   * keeps the choice off the sums' last bits (sideFighting adds in world.fighters' order, this in strength order).
   */
  const remnantEdge = (corner) => {
    const men = world.fighters.filter((fighter) => fighter.corner === corner);
    const fighting = men.filter((fighter) => S.stillFighting(fighter));
    const worth = men.reduce((sum, fighter) => sum + (fighter.aiWorth ?? S.strengthOf(fighter)), 0);
    const theirs = world.fighters.filter((fighter) => fighter.corner !== corner && (fighter.corner === 'red' || fighter.corner === 'blue') && S.stillFighting(fighter))
      .reduce((sum, fighter) => sum + S.strengthOf(fighter), 0);
    const order = fighting.map((fighter) => [fighter, S.strengthOf(fighter)]).sort((a, b) => a[1] - b[1]);
    for (let keep = Math.floor(spec.remnant * men.length) + 1; keep <= order.length; keep += 1) {
      const kept = order.slice(0, keep);
      const strength = kept.reduce((sum, [, value]) => sum + value, 0);
      if (keep > spec.remnant * men.length * 1.0001 && strength > spec.spent * worth * 1.0001 && theirs >= spec.outnumbered * strength * 1.0001) {
        const gone = fighting.filter((fighter) => !kept.some(([man]) => man === fighter));
        return { corner, keep, out: gone.map((fighter) => [fighter.id, 'out']), back: gone.map((fighter) => [fighter.id, fighter.state]) };
      }
    }
    return null;
  };
  reads();
  if (name === 'judge') {
    judge();
    reads();
    wait(spec.holdFor);
    judge();
    reads();
    wait(spec.confirmFor);
    judge();
    reads();
    call('concludeBattle', [], () => BE.concludeBattle(world));
    call('chaseOver', [], () => BE.chaseOver(world));
    wait(spec.quiet);
    call('chaseOver', [], () => BE.chaseOver(world));
    reads();
  } else if (name === 'limit') {
    judge();
    time(BE.battleTimeLimit(world));
    judge();
    reads();
    call('chaseOver', [], () => BE.chaseOver(world));
    wait(spec.quiet);
    call('chaseOver', [], () => BE.chaseOver(world));
    wait(spec.chaseMost);
    call('chaseOver', [], () => BE.chaseOver(world));
  } else if (name === 'conclude') {
    call('concludeBattle', [], () => BE.concludeBattle(world));
    judge();
    const rout = cut('blue', 3);
    state(rout.out);
    judge();
    wait(spec.holdFor);
    judge();
    reads();
    call('concludeBattle', [], () => BE.concludeBattle(world));
    reads();
    call('judgeBattle', [], () => BE.judgeBattle(world));
  } else if (name === 'rout') {
    judge();
    // (the side whose enemy is strong enough to stand three to one against a line above `spent` of its worth: red's or blue's)
    const edge = remnantEdge('red') ?? remnantEdge('blue');
    if (!edge) throw new Error("verdict: rout: no line of either side on the remnant test's edge");
    console.error(`verdict: rout at ${world.time}: ${edge.corner}'s line cut to its weakest ${edge.keep} (the remnant test's edge)`);
    state(edge.out);
    judge();
    reads();
    state(edge.back);
    const men = world.fighters.filter((fighter) => fighter.corner === 'blue').length;
    const thin = cut('blue', Math.ceil(0.3 * men));
    state(thin.out);
    judge();
    reads();
    state(thin.back);
    const blue = cut('blue', 3);
    state(blue.out);
    judge();
    wait(spec.holdFor);
    judge();
    reads();
    state(blue.back);
    wait(1);
    judge();
    reads();
    const red = cut('red', 3);
    state(red.out);
    judge();
    wait(spec.holdFor);
    judge();
    reads();
    wait(spec.confirmFor);
    judge();
    reads();
    call('chaseOver', [], () => BE.chaseOver(world));
    wait(spec.quiet);
    call('chaseOver', [], () => BE.chaseOver(world));
    call('concludeBattle', [], () => BE.concludeBattle(world));
    reads();
  } else if (name === 'last') {
    judge();
    state(world.fighters.filter((fighter) => fighter.corner === 'blue').map((fighter) => [fighter.id, 'out']));
    judge();
    reads();
    call('concludeBattle', [], () => BE.concludeBattle(world));
    call('chaseOver', [], () => BE.chaseOver(world));
    wait(spec.quiet);
    call('chaseOver', [], () => BE.chaseOver(world));
    wait(spec.chaseMost);
    call('chaseOver', [], () => BE.chaseOver(world));
    judge();
  } else throw new Error(`verdict: no sequence ${name}`);
  return steps;
}

/**
 * A replay of B2's frames (frames.mjs's run: make, then think and step at 1/60 s) to `upTo`: at each chosen frame on the way the record's sha256
 * and worldHash (`hashes`); at `upTo`, the sequence `name` (none: hashes only).
 */
async function framesRun(fight, upTo, name) {
  await import('../probe/register.mjs');
  const { loadSource } = await import('../hrpl.mjs');
  const S = await loadSource();
  const { fights } = await import('../replay.mjs');
  const BE = await load('src/battleend.js');
  const { stillFighting, strengthOf } = await load('src/ai.js');
  const { probeRoot, FIELDS, PATHS, withTables } = await probeTools();
  const entry = FRAMES_INDEX.fights.find((candidate) => candidate.fight === fight);
  const spec = fights(S)[fight];
  const { world, think } = spec.make();
  const record = () => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, 'between', undefined, FIELDS), PATHS)));
  const hashes = [];
  let steps = null;
  for (let frame = 0; frame <= upTo; frame += 1) {
    if (frame > 0) {
      think(world, DT);
      S.step(world, DT);
    }
    if (!entry.chosen.includes(frame)) continue;
    const file = `b2-frames/${fight}/frame${frame}.world.json.gz`;
    const text = record();
    if (sha(text) !== sha(recordAt(file))) throw new Error(`verdict: ${file} is not the state the run reaches`);
    hashes.push({ record: file, frame, sha: sha(text), hash: S.worldHash(world) });
    if (frame === upTo && name) steps = sequence(name, world, { ...S, stillFighting, strengthOf }, BE, record);
  }
  return { hashes, steps };
}

/** stepdump.mjs's duel to the last world.json step: each record's sha256 and worldHash after the think of its step. */
async function worldJsonRun() {
  await import('../probe/register.mjs');
  const { loadSource } = await import('../probe/corpus.mjs');
  const S = await loadSource();
  const world = S.cases.duel('plate', 'tosei', 7);
  const last = Math.max(...WORLD_JSON.map((site) => site.step));
  const hashes = [];
  for (let step = 1; step <= last; step += 1) {
    S.thinkAll(world, DT);
    const site = WORLD_JSON.find((candidate) => candidate.step === step);
    if (site) {
      const text = JSON.stringify(S.snapshotWorld(world));
      if (sha(text) !== sha(recordAt(site.record))) throw new Error(`verdict: ${site.record} is not the state the run reaches`);
      hashes.push({ record: site.record, step, sha: sha(text), hash: S.worldHash(world) });
    }
    S.step(world, DT);
  }
  return { hashes };
}

/** One of ai-think.mjs's sites, reached as ai-think reaches it (the probe at the record's boundary): the record's sha256 and worldHash there. */
async function siteRun(index) {
  const site = SITES[index];
  await import('../probe/register.mjs');
  const { loadSource } = await import('../probe/corpus.mjs');
  const { probeRoot, FIELDS, PATHS, withTables } = await probeTools();
  const S = await loadSource();
  const battle = site.fight.startsWith('battle-') ? S.oracle.BATTLES.find((spec) => `battle-${spec.key}` === site.fight) : null;
  if (battle) S.TABLE_DUEL.enabled = battle.table;
  const world = battle ? S.cases.scaledBattle(battle.battle, battle.men, 1)
    : site.fight === '2v2' ? S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7)
      : site.fight === 'archers' ? S.cases.duel('steppeArcher', 'steppeArcher', 1)
        : site.fight === 'port' ? S.scenarioWorld('port', 1)
          : site.fight === 'riders' ? S.createWorld([
            { inputs: { ...structuredClone(S.body.PRESETS.knight), mounted: true }, corner: 'red' },
            { inputs: { ...structuredClone(S.body.PRESETS.saladin), mounted: true }, corner: 'blue' },
          ], { seed: 21, arena: { halfX: 30, halfZ: 20 } })
            : S.scenarioWorld(site.fight.slice('scenario-'.length), 1);
  const want = sha(recordAt(site.record));
  const LEVEL = site.substep === undefined ? 'step' : 'substep';
  const STOP = new Error('verdict: done');
  let step = 0;
  let result;
  globalThis.__hacsProbe = (edge, level, phase, probed, locals) => {
    if (probed !== world) return;
    if (edge === 'before' && level === 'step' && phase === 'begin') step += 1;
    if (step !== site.step || edge !== 'before' || level !== LEVEL || phase !== site.phase) return;
    if (site.substep !== undefined && locals().substep !== site.substep) return;
    globalThis.__hacsProbe = undefined;
    const text = JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, level, locals?.(), FIELDS), PATHS)));
    if (sha(text) !== want) throw new Error(`verdict: ${site.record} is not the state the hooked run reaches`);
    result = { hashes: [{ record: site.record, fight: site.fight, step: site.step, sha: want, hash: S.worldHash(world) }] };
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
    S.TABLE_DUEL.enabled = false;
  }
  if (result === undefined) throw new Error(`verdict: ${site.record}: the boundary was never reached`);
  return result;
}

const child = (args) => JSON.parse(execFileSync(process.execPath, [ME, ...args], { encoding: 'utf8', maxBuffer: 1 << 28, cwd: root }));

if (process.argv.includes('--frames')) {
  const name = argument('--sequence');
  console.log(JSON.stringify(await framesRun(argument('--frames'), Number(argument('--to')), name === '-' ? null : name)));
} else if (process.argv.includes('--world-json')) {
  console.log(JSON.stringify(await worldJsonRun()));
} else if (process.argv.includes('--site')) {
  console.log(JSON.stringify(await siteRun(Number(argument('--site')))));
} else {
  const BE = await load('src/battleend.js');
  const hashes = [];
  const verdicts = [];
  for (const entry of FRAMES_INDEX.fights) {
    const last = entry.frames - 1;
    const middle = Math.floor(entry.frames / 2);
    if (!entry.chosen.includes(middle) || !entry.chosen.includes(last)) throw new Error(`verdict: ${entry.fight}: B2 kept no record at frame ${middle} or ${last}`);
    const battle = entry.fight === 'sarhu60';
    // (The hashes on the way to the last frame, and there the judge sequence; every other sequence in a run of its own, to its frame.)
    const whole = child(['--frames', entry.fight, '--to', String(last), '--sequence', 'judge']);
    hashes.push(...whole.hashes.map((row) => ({ kind: 'frame', fight: entry.fight, ...row })));
    for (const frame of [middle, last]) {
      for (const name of [...SEQUENCES.all, ...(battle ? SEQUENCES.battle : []), ...(FLAGSHIPS.includes(entry.fight) ? SEQUENCES.flagship : [])]) {
        const steps = frame === last && name === 'judge' ? whole.steps : child(['--frames', entry.fight, '--to', String(frame), '--sequence', name]).steps;
        const record = `b2-frames/${entry.fight}/frame${frame}.world.json.gz`;
        verdicts.push({ fight: entry.fight, frame, at: frame === last ? 'last' : 'middle', sequence: name, record, sha: sha(recordAt(record)), steps });
      }
    }
    console.error(`verdict: ${entry.fight} done`);
  }
  hashes.push(...child(['--world-json']).hashes.map((row) => ({ kind: 'world', fight: 'duel', ...row })));
  for (let index = 0; index < SITES.length; index += 1) hashes.push(...child(['--site', String(index)]).hashes.map((row) => ({ kind: 'probe', ...row })));
  const battleEnd = Object.entries(BE.BATTLE_END).map(([key, value]) => [key, f64(value)]);
  writeGolden('verdict', { battleEnd, hashes, verdicts });
  const calls = verdicts.reduce((sum, site) => sum + site.steps.filter((step) => step.op === 'call').length, 0);
  console.log(`verdict: ${hashes.length} world hashes; ${verdicts.length} verdict sequences, ${calls} calls`);
}
