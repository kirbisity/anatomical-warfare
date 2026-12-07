// Golden for the AI cluster's world-bound functions that today's engine types carry and C8a left (slice C8b part 1): readers, the users of
// the world's generator, and the writers, on real fights: node unity/Tools~/golden/ai-world.mjs -> Tests/Golden/ai-world.json (a rerun is
// byte-identical; git status on it is the evidence).
//
// The states are ai-readers.mjs's committed probe records (C7.4b's 2v2, Sarhu's 60, the wokou level; C7.5c's archers and the port), with
// C7.5b's two riders (a substep's horses: the riding functions) and C7.5d's Qi Jiguang level (its formations), each fight run again in a child process under the probe hooks and ai-fns-hooks.mjs (hash-checked: it only hands the private functions out) to
// the record's boundary, where the state must be the record (sha256 of the same text: the hooks are inert). There:
//  1. `reads`: every reader on the chosen men (all of a small world; every fifth of a large one) and on each with his nearest foe; the
//     state must be the record again after (they write nothing).
//  2. `calls`: the generator's users and the writers, in one fixed sequence, each on the world as the calls before it left it: its arguments
//     (tagged: {f: id}, {punch: id} ...), its result, the generator's state before and after (world.rng.state), and for a writer (or a call
//     that throws) the sha256 of the whole probe record after it, as simsnapshot writes it. The C# test replays the sequence on the loaded
//     record and must reach every state by those hashes: the touched objects, key order and all, bit for bit.
// Arguments that are a caller's closures are named ({cb: 'hurtShare'}: ai.js hurtShare; 'stamina', 'up': plain reads), the same in C#.
// A finisher's state is made here ({state: {...}}: no man of these fights is finishing one), its `spare` absent.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { readFileSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync } from 'node:zlib';
import { f64, load, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`ai-world golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const PROBES = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~');
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');

const SITES = [
  { fight: '2v2', step: 310, phase: 'debris', record: 'c7-4b/2v2/step310/230-before-debris.json' },
  { fight: 'battle-sarhu60', step: 600, phase: 'debris', record: 'c7-4b/battle-sarhu60/step600/230-before-debris.json' },
  { fight: 'scenario-wokou', step: 820, phase: 'lodged', record: 'c7-4b/scenario-wokou/step820/246-before-lodged.json' },
  { fight: 'archers', step: 100, phase: 'arrows', record: 'c7-5c/archers/step100/232-before-arrows.json' },
  { fight: 'port', step: 100, phase: 'thrown', record: 'c7-5c/port/step100/236-before-thrown.json' },
  // Two riders at the gallop (C7.5b's riders: the knight and Saladin, seed 21), at a substep's horses: the riding functions' men.
  { fight: 'riders', step: 150, phase: 'horses', substep: 0, record: 'c7-5b/riders/step150/013-sub0-before-horses.json' },
  // A level drawn up in formations (C7.5d's Qi Jiguang, step 20): the formation functions' men.
  { fight: 'scenario-qiJiguang', step: 20, phase: 'ladders', record: 'c7-5d-field/scenario-qiJiguang/step20/240-before-ladders.json.gz' },
];

/**
 * The writers that set a key to `undefined` (ai.js giveUpGuard `guardUntil`, chokeUp `chokeLead`, heldTooLong `holdingShot`) or to null
 * where the record holds it undefined (enrage `hesitant`). The C# snapshot codec writes the first as null when it was loaded with a value
 * and leaves it out when it was absent, the second as undefined (findings/c8b.md): until the codec keeps them, their rows are checked by
 * `nsha` as well.
 */
const CODEC_GAP = new Set(['enrage', 'chokeUp', 'heldTooLong', 'giveUpGuard']);

/** A record's text with every object row's null and undefined keys dropped (the C#'s AiWorldGoldenTests.WithoutNullish). */
function withoutNullish(text) {
  const doc = JSON.parse(text);
  for (const row of doc.rows) {
    if (!row.o) continue;
    for (const key of Object.keys(row.o)) {
      const value = row.o[key];
      if (value === null || (value && typeof value === 'object' && value.u === 1 && Object.keys(value).length === 1)) delete row.o[key];
    }
  }
  return JSON.stringify(doc);
}

/** A committed record's JSON text (a scenario level's is kept gzipped). */
function recordText(site) {
  const bytes = readFileSync(join(PROBES, site.record));
  return (site.record.endsWith('.gz') ? gunzipSync(bytes) : bytes).toString('utf8');
}

async function atSite(index) {
  const site = SITES[index];
  const PRIVATE = {};
  globalThis.__aiFnsExpose = (module, fns) => {
    PRIVATE[module] = fns;
  };
  await import('../probe/register.mjs');
  register('./ai-fns-hooks.mjs', import.meta.url, { data: { repoRoot: root } });
  const { loadSource } = await import('../probe/corpus.mjs');
  const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
  const { tablePaths, withTables } = await import('../probe/identity.mjs');
  const S = await loadSource();
  const ai = await load('src/ai.js');
  const formation = await load('src/formation.js');
  const command = await load('src/command.js');
  const fearmap = await load('src/fearmap.js');
  const riding = await load('src/riding.js');
  await load('src/finisher.js');
  await load('src/doctrine.js');
  await load('src/battlegeneral.js');
  const { STYLES, STRATEGIES } = await load('src/moves.js');
  const { DOCTRINE } = await load('src/doctrine.js');
  for (const module of ['ai', 'command', 'formation', 'finisher', 'fearmap', 'riding', 'doctrine', 'battlegeneral']) if (!PRIVATE[module]) throw new Error(`ai-world: ${module}.js was loaded without ai-fns-hooks.mjs`);
  const P = PRIVATE;
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const battle = site.fight.startsWith('battle-') ? S.oracle.BATTLES.find((spec) => `battle-${spec.key}` === site.fight) : null;
  if (battle) S.TABLE_DUEL.enabled = battle.table;
  const world = battle ? S.cases.scaledBattle(battle.battle, battle.men, 1)
    : site.fight === '2v2' ? S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7)
      : site.fight === 'archers' ? S.cases.duel('steppeArcher', 'steppeArcher', 1)
        : site.fight === 'port' ? S.scenarioWorld('port', 1)
          // (probes-c7-5b.mjs's riders, as test/mounted.test.js:376 makes them.)
          : site.fight === 'riders' ? S.createWorld([
            { inputs: { ...structuredClone(S.body.PRESETS.knight), mounted: true }, corner: 'red' },
            { inputs: { ...structuredClone(S.body.PRESETS.saladin), mounted: true }, corner: 'blue' },
          ], { seed: 21, arena: { halfX: 30, halfZ: 20 } })
            : S.scenarioWorld(site.fight.slice('scenario-'.length), 1);
  const want = sha(recordText(site));
  const LEVEL = site.substep === undefined ? 'step' : 'substep';
  const STOP = new Error('ai-world: done');
  let step = 0;
  let result;
  globalThis.__hacsProbe = (edge, level, phase, probed, locals) => {
    if (probed !== world) return;
    if (edge === 'before' && level === 'step' && phase === 'begin') step += 1;
    if (step !== site.step || edge !== 'before' || level !== LEVEL || phase !== site.phase) return;
    if (site.substep !== undefined && locals().substep !== site.substep) return;
    globalThis.__hacsProbe = undefined;
    const at = locals?.();
    const record = () => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, level, at, FIELDS), PATHS)));
    if (sha(record()) !== want) throw new Error(`ai-world: ${site.record} is not the state the hooked run reaches`);
    const reads = readers(world);
    if (sha(record()) !== want) throw new Error(`ai-world: ${site.record}: a reader changed the world`);
    // (AI_WORLD_DUMP=<site>:<call>:<file> writes that call's record after it, to diff with the C#'s: a debugging aid, off by default.)
    const dump = process.env.AI_WORLD_DUMP?.split(':');
    const hashAfter = (call, gap) => {
      const text = record();
      if (dump && Number(dump[0]) === index && Number(dump[1]) === call) writeFileSync(dump.slice(2).join(':'), text);
      return gap ? { sha: sha(text), nsha: sha(withoutNullish(text)) } : { sha: sha(text) };
    };
    result = { reads, calls: sequence(world, hashAfter) };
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
  if (result === undefined) throw new Error(`ai-world: ${site.record}: the boundary was never reached`);
  return result;

  // ---- the men, their foes, and the arguments' tags -----------------------------------------------------------------------------------

  function chosen(world) {
    const n = world.fighters.length;
    return world.fighters.filter((_, index) => n <= 12 || index % 5 === 0);
  }
  function foeOf(world, f) {
    let best = null;
    let least = Infinity;
    for (const o of world.fighters) {
      if (o === f || o.corner === f.corner || o.corner === 'grey') continue;
      const apart = Math.hypot(o.x[0] - f.x[0], o.x[2] - f.x[2]);
      if (apart < least) [best, least] = [o, apart];
    }
    return best ?? world.fighters[(f.id + 1) % world.fighters.length];
  }
  function hips(f) {
    return [f.x[0], f.x[2]];
  }
  function enc(x) {
    if (x === undefined) return { u: 0 };
    if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
    if (typeof x === 'number') return f64(x);
    if (Array.isArray(x)) return x.map(enc);
    if (x && typeof x === 'object' && world.fighters.includes(x)) return { f: x.id };
    if (x && typeof x === 'object' && Object.values(STRATEGIES).includes(x)) return { strategy: Object.keys(STRATEGIES).find((key) => STRATEGIES[key] === x) };
    if (x && typeof x === 'object') return { o: Object.entries(x).map(([key, value]) => [key, enc(value)]) };
    throw new Error(`ai-world: a ${typeof x} in a result`);
  }
  function run(fn) {
    try {
      return { r: enc(fn()) };
    } catch (error) {
      return { threw: error.constructor.name };
    }
  }

  // ---- 1. the readers -------------------------------------------------------------------------------------------------------------

  function readers(world) {
    const rows = [];
    const add = (fn, a, call) => rows.push({ fn, a, ...run(call) });
    const F = (f) => (f ? { f: f.id } : null);
    const N = (x) => f64(x);
    const corners = [...new Set(world.fighters.map((f) => f.corner))];
    for (const corner of corners) {
      const side = world.fighters.filter((f) => f.corner === corner);
      add('doctrineMiddle', [{ side: corner }], () => P.ai.doctrineMiddle(side));
      add('enemyLine', [corner], () => P.command.enemyLine(world, corner).map((f) => f.id));
      add('fallenSeen', [{ fallen: corner }, { v: [N(0), N(0)] }], () => P.ai.fallenSeen(world, world.sides?.[corner]?.fallen, [0, 0]));
    }
    add('menAround', [null, N(0), N(0), N(5)], () => P.ai.menAround(world, null, 0, 0, 5));
    for (const f of chosen(world)) {
      const o = foeOf(world, f);
      const at3 = [f.x[0], f.x[1], f.x[2]];
      const way = [Math.cos(f.yaw), -Math.sin(f.yaw)];
      add('thinkSlot', [F(f), N(0.25), N(DT)], () => P.ai.thinkSlot(world, f, 0.25, DT));
      add('owedBeforeSlot', [F(f), N(1), N(DT)], () => P.ai.owedBeforeSlot(world, f, 1, DT));
      add('nearestTo', [{ others: f.id }, { v: at3.map(N) }], () => P.ai.nearestTo(world.fighters.filter((m) => m !== f), at3));
      add('strayFromLeader', [F(f), { v: hips(f).map(N) }], () => P.ai.strayFromLeader(world, f, hips(f)));
      add('fromMyLeader', [F(f), F(o)], () => P.ai.fromMyLeader(world, f, o));
      add('leavesHeld', [F(f), F(o)], () => P.ai.leavesHeld(world, f, o));
      add('shootsAt', [F(f)], () => P.ai.shootsAt(f));
      add('outreached', [F(f), F(o)], () => ai.outreached(f, o));
      add('comradeWentIn', [F(f)], () => P.ai.comradeWentIn(world, f));
      add('headReach', [F(f), F(o)], () => P.ai.headReach(f, o));
      for (const far of [2, 30]) add('wayBlocked', [F(f), { v: at3.map(N) }, N(way[0]), N(way[1]), N(far)], () => P.ai.wayBlocked(world, f, at3, way[0], way[1], far));
      add('knotWeight', [F(o), N(f.x[0]), N(f.x[2])], () => P.ai.knotWeight(o, f.x[0], f.x[2]));
      for (const what of ['gun', 'horse']) add('strangeness', [F(f), what], () => ai.strangeness(f, what));
      add('volleyFear', [F(f)], () => ai.volleyFear(world, f));
      add('followRate', [F(f)], () => ai.followRate(world, f));
      add('room', [{ v: hips(f).map(N) }], () => P.ai.room(world, hips(f)));
      for (const pressed of [false, true]) add('crawlTarget', [{ v: at3.map(N) }, { v: way.map(N) }, pressed], () => P.ai.crawlTarget(world, at3, way, pressed));
      for (const metres of [0, 2]) add('pushCost', [F(f), N(metres)], () => P.ai.pushCost(f, metres));
      add('holdsFire', [F(f), { formation: f.formation ?? null }, N(5)], () => P.ai.holdsFire(f, world.formations?.[f.formation], 5));
      add('commandAt', [F(f)], () => P.command.commandAt(f));
      add('wayToEnemy', [f.corner, { v: hips(f).map(N) }], () => P.command.wayToEnemy(world, f.corner, hips(f)));
      add('shutBehind', [{ v: hips(f).map(N) }, { v: way.map(N) }], () => P.command.shutBehind(world, hips(f), way));
      add('inStateToHear', [F(f)], () => P.command.inStateToHear(f));
      add('withinReach', [F(f), F(o)], () => P.command.withinReach(f, o));
      add('withinReach', [F(f), F(o), N(4)], () => P.command.withinReach(f, o, 4));
      add('shoots', [F(f)], () => P.formation.shoots(f));
      add('within', [F(f), F(o), N(2)], () => P.finisher.within(f, o, 2));
      add('homeSince', [F(f), F(o), N(world.time - 3)], () => P.finisher.homeSince(world, f, o, world.time - 3));
      add('struckSince', [F(f), N(world.time - 3)], () => P.finisher.struckSince(world, f, world.time - 3));
      for (const mode of ['thrust', 'swing', 'cut']) add('executionProfile', [F(f), { state: { mode, entry: { zone: 'neck' } } }], () => P.finisher.executionProfile(f, { mode, entry: { zone: 'neck' } }));
      for (const state of finisherStates(world)) add('brokenOff', [F(f), { state: Object.fromEntries(Object.entries(state).map(([key, value]) => [key, typeof value === 'number' ? N(value) : value])) }, F(o)], () => P.finisher.brokenOff(world, f, state, o));
      add('groundVelocity', [F(f)], () => P.riding.groundVelocity(f));
      add('swordSide', [F(f)], () => P.riding.swordSide(f));
      add('markZone', [F(o), F(f)], () => P.riding.markZone(o, f));
      add('markZone', [F(o), null], () => P.riding.markZone(o, null));
      if (f.mount) {
        for (const distance of [3, 40]) add('wheelPace', [{ horse: f.id }, N(distance)], () => P.riding.wheelPace(f.mount, distance));
        for (const distance of [3, 40]) add('chargePace', [{ horse: f.id }, N(distance)], () => riding.chargePace(f.mount, distance));
      }
      add('laneClear', [F(f), { v: hips(f).map(N) }, F(o)], () => P.doctrine.laneClear(world, f, hips(f), o));
      for (const [key, pod] of Object.entries(DOCTRINE.pods)) {
        if (pod.hedge !== undefined) add('inHedge', [F(f), N(pod.hedge), N(pod.hedgeWithin)], () => P.doctrine.inHedge(world, f, pod));
        if (pod.packed !== undefined) add('packedAbout', [F(f), N(pod.packed), N(pod.packWithin)], () => P.doctrine.packedAbout(world, f, pod));
      }
      add('nearestFoe', [F(f)], () => P.doctrine.nearestFoe(world, f));
      add('footNear', [F(f), F(o), N(5)], () => P.doctrine.footNear(world, f, o, 5));
      add('freshName', [f.body.inputs.name ?? null], () => P.battlegeneral.freshName(world, f.body.inputs.name ?? null));
    }
    add('freshName', ['Nobody'], () => P.battlegeneral.freshName(world, 'Nobody'));
    for (const [corner, form] of Object.entries(world.formations ?? {})) {
      const members = form.members.map((id) => world.fighters[id]);
      add('shotRanks', [{ formation: corner }], () => P.formation.shotRanks(world, form));
      for (const front of [0, 2]) add('walkingGap', [corner, { formation: corner }, N(front)], () => P.formation.walkingGap(world, corner, form, front));
      for (const f of members.filter((_, index) => members.length <= 12 || index % 5 === 0)) {
        const o = foeOf(world, f);
        add('slotAt', [{ formation: corner }, F(f)], () => formation.slotAt(form, f.slot));
        add('ringOf', [{ formation: corner }, F(f)], () => P.formation.ringOf(form, f.slot));
        add('volleyCalled', [{ formation: corner }, F(f)], () => formation.volleyCalled(world, form, f));
        add('behindInFile', [{ members: corner }, F(f)], () => P.formation.behindInFile(members, f.slot));
        add('aheadInFile', [{ members: corner }, F(f)], () => P.formation.aheadInFile(members, f.slot));
        add('aheadOfSlot', [F(f), { formation: corner }], () => formation.aheadOfSlot(f, form));
        add('fromSlot', [F(f), { formation: corner }, F(o)], () => formation.fromSlot(f, form, o));
      }
    }
    return rows;
  }

  function finisherStates() {
    return [
      { phase: 'approach', standing: false, started: world.time - 1, tries: 0, thrustAt: null },
      { phase: 'thrust', standing: true, started: world.time - 0.5, tries: 1, thrustAt: null },
      { phase: 'thrust', standing: true, started: world.time - 0.5, tries: 0, thrustAt: world.time },
      { phase: 'kneel', standing: true, started: world.time + 1, tries: 0, thrustAt: null },
    ];
  }

  // ---- 2. the generator's users and the writers, in sequence -------------------------------------------------------------------------

  function sequence(world, recordSha) {
    const rows = [];
    const rng = () => world.rng.state;
    const call = (fn, a, writes, body) => {
      const rb = rng();
      const row = { fn, a, ...run(body), rb, ra: rng() };
      if (writes || row.threw) Object.assign(row, recordSha(rows.length, CODEC_GAP.has(fn)));
      rows.push(row);
    };
    const F = (f) => (f ? { f: f.id } : null);
    const N = (x) => f64(x);
    // (Every man of a small world; every fifteenth of a large one: each writer's record is hashed whole, 1-3 MB a time.)
    const men = world.fighters.filter((_, index) => world.fighters.length <= 12 || index % 15 === 0);
    // The generator's users that write nothing of the world but its generator (and a phase, a ride or a man's `spared`, where named).
    for (const f of men) {
      const o = foeOf(world, f);
      const style = STYLES[f.style];
      const g = world.fighters.find((m) => m !== f && m.punch);
      if (g) {
        for (const [heavy, long, beats] of [[0, false, false], [0.6, false, false], [0, true, false], [0, false, true]]) {
          call('pickDefence', [{ style: f.style }, { punch: g.id }, N(heavy), long, beats, N(0.5)], false, () => P.ai.pickDefence(style, g.punch, world.random, heavy, long, beats, 0.5));
        }
      }
      call('restAfterAttack', [F(f), { style: f.style }], false, () => P.ai.restAfterAttack(f, style, world.random));
      call('breaks', [F(f), N(0.05), N(DT)], false, () => P.ai.breaks(world, f, 0.05, DT));
      call('followsRunners', [F(f), N(1)], false, () => P.ai.followsRunners(world, f, 1));
      call('waitsOnPoint', [F(f), F(o), { cadence: f.id }], true, () => P.ai.waitsOnPoint(world, f, o, f.aiCadence));
      call('grantsQuarter', [o.corner, F(f)], true, () => ai.grantsQuarter(world, o.corner, f));
      const ride = f.ride ?? {};
      call('drawPass', [f.ride ? { ride: f.id } : { newRide: 1 }, N(world.time)], true, () => {
        P.riding.drawPass(world, ride, world.time);
        return [ride.plan.aim, ride.plan.side, ride.plan.pace, ride.holdUntil];
      });
      call('chooseStrategy', [F(f), F(o), N(DT)], true, () => P.ai.chooseStrategy(world, f, o, DT));
      call('switchMix', [F(f), N(30)], true, () => P.ai.switchMix(world, f, 30));
      const plan = STRATEGIES[f.aiStrategy] ?? Object.values(STRATEGIES)[0];
      call('cadenceOf', [F(f), { style: f.style }, { strategy: Object.keys(STRATEGIES).find((key) => STRATEGIES[key] === plan) }, N(0.3)], true, () => P.ai.cadenceOf(world, f, STYLES[f.style], plan, 0.3)); // (his style now: switchMix may have changed it)
    }
    // The writers.
    call('recordStartPlaces', [], true, () => command.recordStartPlaces(world));
    for (const f of men) call('startPlaces', [F(f), { v: [N(1), N(0)] }, { side: f.corner }], false, () => Object.entries(P.command.startPlaces(world, f, [1, 0], world.fighters.filter((m) => m.corner === f.corner))));
    for (let again = 0; again < 2; again += 1) call('keepFearMap', [{ spec: 'standing' }, { cb: 'stamina' }, { cb: 'up' }], true, () => fearMapOf(fearmap.keepFearMap(world, ai.AI.standing, (f) => f.stamina, (f) => f.state === 'up')));
    const map = world.fearMap?.map;
    if (map) for (const f of men) for (const corner of map.corners) call('nearestOnMap', [{ map: 1 }, corner, N(f.x[0]), N(f.x[2]), { cb: 'up' }], false, () => fearmap.nearestOnMap(world, map, corner, f.x[0], f.x[2], (m) => m.state === 'up'));
    for (const [corner, form] of Object.entries(world.formations ?? {})) {
      const members = form.members.map((id) => world.fighters[id]);
      const standing = members.filter((m) => m.state !== 'out');
      call('slotsMiddle', [{ formation: corner }, { standing: corner }], true, () => P.formation.slotsMiddle(form, standing));
      for (const f of members.filter((_, index) => members.length <= 12 || index % 5 === 0)) {
        call('walkToSlot', [F(f), { formation: corner }, F(foeOf(world, f))], true, () => formation.walkToSlot(f, form, foeOf(world, f)));
        call('fallIn', [F(f), { formation: corner }], true, () => formation.fallIn(world, f, form));
      }
      call('retireShooters', [{ members: corner }, { formation: corner }], true, () => P.formation.retireShooters(members, form));
      call('relieveWounded', [{ members: corner }, { cb: 'hurtShare' }], true, () => P.formation.relieveWounded(world, members, (m) => ai.hurtShare(m)));
      call('relieveSpent', [{ members: corner }, { cb: 'hurtShare' }], true, () => P.formation.relieveSpent(world, members, (m) => ai.hurtShare(m)));
      call('closeRanks', [{ members: corner }], true, () => P.formation.closeRanks(world, members));
      call('relieveShooters', [{ members: corner }, { formation: corner }], true, () => P.formation.relieveShooters(world, members, form));
      if (members.length >= 2) call('swapSlots', [F(members[0]), F(members[members.length - 1])], true, () => P.formation.swapSlots(members[0], members[members.length - 1]));
    }
    for (const corner of Object.keys(world.generals ?? {})) {
      const entry = world.generals[corner];
      const man = world.fighters.find((m) => m.corner === corner) ?? null;
      call('appointGeneral', [{ general: corner }, F(man), 'takes command'], true, () => P.ai.appointGeneral(world, entry, man, 'takes command'));
    }
    for (let index = Math.max(0, world.events.length - 40); index < world.events.length; index += 1) {
      const event = world.events[index];
      for (const id of new Set([event.attacker, event.defender, event.fighter].filter((x) => typeof x === 'number'))) {
        const f = world.fighters[id];
        if (!f) continue;
        call('feel', [F(f), { e: index }], true, () => P.ai.feel(world, f, event));
        call('surge', [F(f), { e: index }], true, () => ai.surge(f, event));
      }
    }
    for (const f of men) {
      const o = foeOf(world, f);
      const at3 = [f.x[0], f.x[1], f.x[2]];
      call('keepElbowRoom', [F(f)], true, () => P.ai.keepElbowRoom(world, f));
      call('leanForLane', [F(f), { blocked: 1 }, N(DT)], true, () => P.ai.leanForLane(f, { side: 1 }, DT));
      call('timedBeat', [F(f)], true, () => P.ai.timedBeat(world, f));
      if (o.punch) call('breakOff', [F(f), { punch: o.id }], true, () => P.ai.breakOff(f, o.punch));
      call('goToPlace', [F(f), { v: [N(f.x[0] + 3), N(f.x[2])] }, F(o)], true, () => P.command.goToPlace(f, [f.x[0] + 3, f.x[2]], o));
      call('goToPlace', [F(f), { v: [N(f.x[0] + 0.5), N(f.x[2] + 0.5)] }, F(o)], true, () => P.command.goToPlace(f, [f.x[0] + 0.5, f.x[2] + 0.5], o));
      if (f.stats) call('keepPatience', [F(f), f.ride ? { ride: f.id } : { newRide: 1 }], true, () => P.riding.keepPatience(world, f, f.ride ?? {}));
      call('roundOwnFoot', [F(f), { v: at3.map(N) }, { v: [o.x[0], o.x[1], o.x[2]].map(N) }], true, () => P.riding.roundOwnFoot(world, f, at3, [o.x[0], o.x[1], o.x[2]]));
      if (f.mount) {
        call('rideTo', [F(f), { v: [N(f.mount.at[0] + 10), N(f.mount.at[1])] }, N(6), null], true, () => P.doctrine.rideTo(world, f, [f.mount.at[0] + 10, f.mount.at[1]], 6, null));
        call('rideTo', [F(f), { v: [N(f.mount.at[0] + 0.5), N(f.mount.at[1])] }, N(6), { v: [N(o.x[0]), N(o.x[2])] }], true, () => P.doctrine.rideTo(world, f, [f.mount.at[0] + 0.5, f.mount.at[1]], 6, [o.x[0], o.x[2]]));
        call('holdWing', [F(f), N(world.time)], true, () => riding.holdWing(f, world.time));
      }
      call('pinWeightOn', [F(o)], true, () => P.finisher.pinWeightOn(o));
      call('logFinisher', [F(f), 'finisherAborted', F(o), ['the man is gone']], true, () => P.finisher.logFinisher(world, f, 'finisherAborted', o, ['the man is gone']));
    }
    // The ones that put a man out of the fight or back in it, on the first two chosen: a broken man either comes back or leaves the
    // field (ai.js:3803-3806), so the first comes back and the second leaves.
    men.slice(0, 2).forEach((f, index) => {
      if (index === 0) call('comeBack', [F(f)], true, () => P.ai.comeBack(world, f));
      else call('leaveField', [F(f), 'runs from the field'], true, () => P.ai.leaveField(world, f, 'runs from the field'));
      call('standStill', [F(f)], true, () => P.ai.standStill(f));
    });
    // Last, the writers that set a key to null or undefined where the record may hold it otherwise (CODEC_GAP): the C# codec cannot yet
    // save such a key as the JS does, so each of these rows also has `nsha`, the hash of the record with its null and undefined keys
    // dropped (withoutNullish), and nothing after them is hashed strictly.
    for (const f of men.slice(0, 2)) call('enrage', [F(f), F(foeOf(world, f))], true, () => P.ai.enrage(world, f, foeOf(world, f)));
    for (const f of men) {
      const o = foeOf(world, f);
      call('chokeUp', [F(f), F(o), N(1)], true, () => P.ai.chokeUp(f, o, 1));
      call('chokeUp', [F(f), F(o), N(3)], true, () => P.ai.chokeUp(f, o, 3));
      call('heldTooLong', [F(f), null], true, () => P.ai.heldTooLong(world, f, null));
      call('heldTooLong', [F(f), 'crowd'], true, () => P.ai.heldTooLong(world, f, 'crowd'));
      call('giveUpGuard', [F(f)], true, () => P.ai.giveUpGuard(f));
    }
    return rows;
  }

  function fearMapOf(map) {
    return map ? [map.corners, map.originX, map.originZ, map.nx, map.nz, map.cell] : null;
  }
}

if (process.argv.includes('--site')) {
  console.log(JSON.stringify(await atSite(Number(process.argv[process.argv.indexOf('--site') + 1]))));
} else {
  const sites = [];
  for (let index = 0; index < SITES.length; index += 1) {
    const out = JSON.parse(execFileSync(process.execPath, [ME, '--site', String(index)], { encoding: 'utf8', maxBuffer: 1 << 28, cwd: root }));
    sites.push({ ...SITES[index], sha: sha(recordText(SITES[index])), ...out });
  }
  writeGolden('ai-world', { sites });
  console.log(`ai-world: ${sites.map((s) => `${s.fight} ${s.reads.length} reads, ${s.calls.length} calls`).join('; ')}`);
}
