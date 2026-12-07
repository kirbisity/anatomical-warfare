// Golden for the AI cluster's functions that C8b part 2's census rerun found free (scratchpad c8b2/FREE.md): node unity/Tools~/golden/ai-think.mjs
// -> Tests/Golden/ai-think.json (a rerun is byte-identical; git status on it is the evidence).
//
// The states are ai-world.mjs's seven committed probe records (C7.4b's 2v2, Sarhu's 60, the wokou level; C7.5c's archers and the port; C7.5b's
// riders at a substep's horses; C7.5d's Qi Jiguang level), each fight run again in a child process under the probe hooks and ai-fns-hooks.mjs
// (hash-checked: it only hands the private functions out) to the record's boundary, where the state must be the record (sha256 of the same text:
// the hooks are inert). There `reads`: every function on the chosen men (all of a small world; every fifth of a large one) and on each with his
// nearest foe: its tagged arguments and its result (f64 numbers by bits). The state must be the record again after them: perceptionOf's calls
// with a man played set world.perceiver for the call and put it back after (none, or a battle's own), so they leave the world as they found it.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { register } from 'node:module';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync } from 'node:zlib';
import { f64, load, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`ai-think golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const PROBES = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~');
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');

// (ai-world.mjs's sites, the same records.)
const SITES = [
  { fight: '2v2', step: 310, phase: 'debris', record: 'c7-4b/2v2/step310/230-before-debris.json' },
  { fight: 'battle-sarhu60', step: 600, phase: 'debris', record: 'c7-4b/battle-sarhu60/step600/230-before-debris.json' },
  { fight: 'scenario-wokou', step: 820, phase: 'lodged', record: 'c7-4b/scenario-wokou/step820/246-before-lodged.json' },
  { fight: 'archers', step: 100, phase: 'arrows', record: 'c7-5c/archers/step100/232-before-arrows.json' },
  { fight: 'port', step: 100, phase: 'thrown', record: 'c7-5c/port/step100/236-before-thrown.json' },
  { fight: 'riders', step: 150, phase: 'horses', substep: 0, record: 'c7-5b/riders/step150/013-sub0-before-horses.json' },
  { fight: 'scenario-qiJiguang', step: 20, phase: 'ladders', record: 'c7-5d-field/scenario-qiJiguang/step20/240-before-ladders.json.gz' },
];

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
  const { MOVES, STYLES } = await load('src/moves.js');
  const battlegeneral = await load('src/battlegeneral.js');
  const doctrine = await load('src/doctrine.js');
  const formation = await load('src/formation.js');
  const command = await load('src/command.js');
  if (!PRIVATE.ai) throw new Error('ai-think: ai.js was loaded without ai-fns-hooks.mjs');
  const P = PRIVATE;
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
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
  const want = sha(recordText(site));
  const LEVEL = site.substep === undefined ? 'step' : 'substep';
  const STOP = new Error('ai-think: done');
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
    if (sha(record()) !== want) throw new Error(`ai-think: ${site.record} is not the state the hooked run reaches`);
    const reads = readers(world);
    if (sha(record()) !== want) throw new Error(`ai-think: ${site.record}: a reader changed the world`);
    result = { reads, calls: writers(world, () => sha(record())) };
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
  if (result === undefined) throw new Error(`ai-think: ${site.record}: the boundary was never reached`);
  return result;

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
  function enc(x) {
    if (x === undefined) return { u: 0 };
    if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
    if (typeof x === 'number') return f64(x);
    if (Array.isArray(x)) return x.map(enc);
    if (x && typeof x === 'object' && world.fighters.includes(x)) return { f: x.id };
    if (x instanceof Set || x instanceof Map) throw new Error('ai-think: a Set or Map in a result (spread it in the call)');
    if (x && typeof x === 'object') return { o: Object.entries(x).map(([key, value]) => [key, enc(value)]) };
    throw new Error(`ai-think: a ${typeof x} in a result`);
  }
  function run(fn) {
    try {
      return { r: enc(fn()) };
    } catch (error) {
      if (process.env.AI_THINK_DEBUG) console.error(error);
      return { threw: error.constructor.name };
    }
  }
  /** perceptionOf with `id` played (world.perceiver set for the call, then put back as it was: none, or a battle's own). */
  function perceivedAs(id) {
    const had = 'perceiver' in world;
    const before = world.perceiver;
    world.perceiver = id;
    try {
      return P.ai.perceptionOf(world);
    } finally {
      if (had) world.perceiver = before;
      else delete world.perceiver;
    }
  }
  /**
   * `call` with `f`'s stroke one aimed at nobody (`punch.target` null: physics.js:3012 writes `target?.id ?? null` for a swing at the
   * air, control.js:937 swingAt with no mark), then his stroke put back as it was. (Review D1: perceptionOf puts that null in `engaged`.)
   */
  function strokeAtNobody(f, call) {
    const had = 'punch' in f;
    const before = f.punch;
    f.punch = { target: null };
    try {
      return call();
    } finally {
      if (had) f.punch = before;
      else delete f.punch;
    }
  }
  function spread(view) {
    return view ? { ...view, engaged: [...view.engaged] } : view;
  }

  /**
   * The writers, after the reads, in sequence on the world as the calls before left it: each row's arguments, result, and the sha256 of
   * the whole probe record after it (as the reads' record is hashed). First the looks through crowdgrid.js crowdNear (C8b part 3's
   * teamSpacing and wayRound): crowdNear leaves its list in the live grid's `found`, which the record holds (a record taken inside a step
   * holds the step's grid live). Then C8b part 4's: each side's doctrine (its memo, world.sideDoctrines), Battle Mode's commanders (none
   * here: no battleMode), and keepGenerals with nobody played, then with the first chosen man played.
   */
  function writers(world, recordSha) {
    const rows = [];
    const call = (fn, a, body) => {
      const row = { fn, a, ...run(body) };
      row.sha = recordSha();
      rows.push(row);
    };
    const F = (f) => (f ? { f: f.id } : null);
    const N = (x) => f64(x);
    const men = chosen(world);
    for (const f of men) {
      const o = foeOf(world, f);
      call('teamSpacing', [F(f), F(o), null], () => P.ai.teamSpacing(world, f, o));
      for (const width of [0.45, 1.2]) call('teamSpacing', [F(f), F(o), N(width)], () => P.ai.teamSpacing(world, f, o, width));
      const line = [o.x[0] - f.x[0], 0, o.x[2] - f.x[2]];
      const size = Math.hypot(line[0], line[2]) || 1;
      const left = [-line[2] / size, 0, line[0] / size];
      for (const g of men) if (g !== f && g.corner === f.corner) call('wayRound', [F(f), F(g), left.map(N)], () => P.ai.wayRound(world, f, g, left));
    }
    for (const corner of new Set(world.fighters.map((m) => m.corner))) call('sideDoctrine', [corner], () => doctrine.sideDoctrine(world, corner));
    call('keepCommanders', [], () => battlegeneral.keepCommanders(world));
    call('keepGenerals', [{ players: [] }], () => P.ai.keepGenerals(world, new Set()));
    if (men.length > 0) call('keepGenerals', [{ players: [men[0].id] }], () => P.ai.keepGenerals(world, new Set([men[0].id])));
    // C8b part 5: the think's next calls, in its order (ai.js:990-992): keepLeaders, keepSides, springAmbush. keepSides again with
    // world.sides emptied (`{}`, its key kept where it stands): the sides made afresh, as at a fight's first think.
    call('keepLeaders', [], () => P.ai.keepLeaders(world));
    call('keepSides', [], () => P.ai.keepSides(world));
    call('keepSides', [{ sides: 'fresh' }], () => {
      world.sides = {};
      return P.ai.keepSides(world);
    });
    call('springAmbush', [], () => P.ai.springAmbush(world));
    // C8b6: the rest of the preamble (ai.js:993-998) in its order, then each again on the state that reaches its work: keepShock with
    // every event of the fight unread (world.shockCursor 0: the recoils, the rage draws, the comrades shaken, the guns' startle),
    // moveFormations with every formation's review due (closeRanks and the reliefs), keepOrders afresh (world.openingHoldUntil deleted);
    // keepBraces with no look yet comes last (below).
    call('keepShock', [N(DT)], () => P.ai.keepShock(world, DT));
    call('keepBraces', [{ players: [] }], () => P.ai.keepBraces(world, new Set()));
    call('moveFormations', [N(DT)], () => formation.moveFormations(world, DT, ai.hurtShare));
    call('moveWings', [N(DT)], () => formation.moveWings(world, DT));
    call('keepOrders', [N(DT)], () => command.keepOrders(world, DT));
    call('keepDoctrine', [], () => doctrine.keepDoctrine(world));
    call('keepShock', [N(DT), { shockCursor: 0 }], () => {
      world.shockCursor = 0;
      return P.ai.keepShock(world, DT);
    });
    call('moveFormations', [N(DT), { review: 'due' }], () => {
      for (const one of Object.values(world.formations ?? {})) one.review = 0;
      return formation.moveFormations(world, DT, ai.hurtShare);
    });
    call('keepOrders', [N(DT), { openingHoldUntil: 'none' }], () => {
      delete world.openingHoldUntil;
      return command.keepOrders(world, DT);
    });
    // C8b6: each chosen man's own writers after his think (ai.js:1375 keepPlace, only for a man in the ranks: a loose man's
    // keepWithLeader and keepWithHisMen are C8d's), and his feet round a man lying in his way (ai.js:4561 roundFallen); the standard
    // taken up (ai.js:1343 takeUpStandard: false but for its taker).
    for (const f of men) {
      call('takeUpStandard', [F(f)], () => P.ai.takeUpStandard(world, f));
      call('roundFallen', [F(f)], () => P.ai.roundFallen(world, f));
      if (f.slot && world.formations?.[f.formation]) call('keepPlace', [F(f)], () => P.ai.keepPlace(world, f));
    }
    // C8b6: keepBraces with no look yet (world.braceLooked deleted), each site's last call: where a horse comes on at a pace, its work
    // asks ai.js:1882 foeOf (C8e's) of each man before it, which the C# reaches through a placeholder until the join, so that row is
    // Inconclusive in AiThinkGoldenTests (listed there), and the C# world after it is not the JS's: no row comes after it to compare.
    call('keepBraces', [{ players: [] }, { braceLooked: 'none' }], () => {
      delete world.braceLooked;
      return P.ai.keepBraces(world, new Set());
    });
    return rows;
  }

  function readers(world) {
    const rows = [];
    const add = (fn, a, call) => rows.push({ fn, a, ...run(call) });
    const F = (f) => (f ? { f: f.id } : null);
    const N = (x) => f64(x);
    const men = chosen(world);
    add('perceptionOf', [{ perceiver: null }], () => spread(P.ai.perceptionOf(world)));
    for (const f of men) {
      const o = foeOf(world, f);
      add('perceptionOf', [{ perceiver: f.id }], () => spread(perceivedAs(f.id)));
      const view = perceivedAs(f.id);
      for (const g of men) add('perceivedBy', [{ perceiver: f.id }, F(g)], () => P.ai.perceivedBy(view, g));
      add('perceivedBy', [{ perceiver: null }, F(o)], () => P.ai.perceivedBy(null, o));
      for (const on of [0, 5]) add('pursuedByOthers', [F(f), F(o), { crowds: [[o.id, N(on)]] }], () => P.ai.pursuedByOthers(world, f, o, new Map([[o.id, on]])));
      add('pursuedByOthers', [F(f), F(o), { crowds: [] }], () => P.ai.pursuedByOthers(world, f, o, new Map()));
      add('brokenArms', [F(f)], () => P.ai.brokenArms(f));
      if (f.mount) add('horseFailing', [{ horse: f.id }], () => P.ai.horseFailing(f.mount));
      add('battleField', [F(f)], () => P.ai.battleField(world, f));
      add('outOfLine', [F(f)], () => ai.outOfLine(f));
      add('inSight', [F(f), F(o)], () => P.ai.inSight(f, o));
      // C8b part 3: the looks at the men round him (ai.js:2035-2305; teamSpacing and wayRound write the live grid's scratch: writers).
      add('heldByMyBrush', [F(f)], () => P.ai.heldByMyBrush(world, f));
      add('uphillStrafe', [F(f), F(o)], () => P.ai.uphillStrafe(f, o));
      for (const width of [0.45, 1.2]) add('lineBlocked', [F(f), F(o), N(width)], () => P.ai.lineBlocked(world, f, o, width));
      add('waitingTurn', [F(f), F(o)], () => P.ai.waitingTurn(world, f, o));
      for (const name of Object.keys(STYLES[f.style]?.attacks ?? {})) {
        if (MOVES[name]?.mode === 'swing') add('swingFouled', [F(f), { move: name }, F(o)], () => ai.swingFouled(world, f, MOVES[name], o));
      }
    }
    // C8b part 4: keepGenerals' inputs (ai.js:1206-1240, :3079-3103; battlegeneral.js:74 isCommander; doctrine.js doctrineOfInputs).
    for (const f of men) {
      const o = foeOf(world, f);
      add('strengthOf', [F(f)], () => ai.strengthOf(f));
      add('stillFighting', [F(f)], () => ai.stillFighting(f));
      add('strengthNow', [F(f)], () => P.ai.strengthNow(f));
      // (fallenFromCommand returns `f.panicked && !f.player` last: undefined for a man neither out, crawling nor broken. Its one caller,
      // ai.js:1257 keepGenerals, tests it as a truth, and the port returns that truth: the read is `Boolean(...)`.)
      add('fallenFromCommand', [F(f)], () => Boolean(P.ai.fallenFromCommand(f)));
      add('isCommander', [F(f)], () => battlegeneral.isCommander(world, f));
      add('doctrineOfInputs', [{ inputs: f.id }], () => doctrine.doctrineOfInputs(f.body?.inputs ?? f.inputs));
      add('successorOf', [f.corner, [N(o.x[0]), N(o.x[2])], null], () => ai.successorOf(world, f.corner, [o.x[0], o.x[2]]));
      add('successorOf', [f.corner, [N(f.x[0]), N(f.x[2])], { passed: [f.id] }], () => ai.successorOf(world, f.corner, [f.x[0], f.x[2]], new Set([f.id])));
    }
    for (const corner of new Set(world.fighters.map((m) => m.corner))) add('generalOf', [corner], () => ai.generalOf(world, corner));
    // C8b6: the readers of ai.js 1297-1518, 3511-3717, 3942-3957 and 934-1101 (standingOf outside a think: no headcount, it counts).
    for (const f of men) {
      add('guardingAgainst', [F(f)], () => P.ai.guardingAgainst(world, f));
      add('generalFear', [F(f)], () => ai.generalFear(world, f));
      add('generalCharging', [F(f)], () => P.ai.generalCharging(world, f));
      add('keepByGeneral', [F(f)], () => P.ai.keepByGeneral(world, f));
      add('rageTarget', [F(f)], () => ai.rageTarget(world, f));
      add('shockFear', [F(f)], () => ai.shockFear(world, f));
      add('knowsNoFear', [F(f)], () => ai.knowsNoFear(world, f));
      add('relentless', [F(f)], () => ai.relentless(f));
      add('standingOf', [f.corner], () => P.ai.standingOf(world, f.corner));
    }
    // The first man played while his stroke is at nobody: `engaged` holds null (a JS Set takes it).
    if (men.length > 0) add('perceptionOf', [{ perceiver: men[0].id, punch: { target: null } }], () => spread(strokeAtNobody(men[0], () => perceivedAs(men[0].id))));
    return rows;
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
  writeGolden('ai-think', { sites });
  const fns = new Set(sites.flatMap((s) => s.reads.map((r) => r.fn)));
  console.log(`ai-think: ${sites.map((s) => `${s.fight} ${s.reads.length} reads, ${s.calls.length} calls`).join('; ')}; ${fns.size} functions read`);
}
