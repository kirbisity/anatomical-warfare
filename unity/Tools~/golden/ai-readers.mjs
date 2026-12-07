// Golden for the AI cluster's world-bound readers that today's engine types carry (slice C8a, census class (b)), on the fighters of real
// fights: node unity/Tools~/golden/ai-readers.mjs -> unity/Assets/Hacs/Sim/Tests/Golden/ai-readers.json (a rerun is byte-identical).
//
// The states are committed probe records (Tests/Probes~: C7.4b's 2v2, Sarhu's 60, the wokou level; C7.5c's archers and the port): each fight
// is run again, in a child process of its own, under the probe hooks (probe/register.mjs) and ai-fns-hooks.mjs (which hands out the private
// readers, the sources hash-checked) to the record's boundary; the state there must be the record (sha256 of the same text), which proves the
// hooks inert: the hooked run reaches the very state the unhooked probes recorded. There every reader is called, on every man (and on pairs of
// men: all of them in a small world, else each with the three after him and three half the field on), and the state must be the record again
// after (the readers write nothing). The C# test loads the record and calls the C# readers on the same men.
// The readers: ai.js readingOf, reactionTime, troopQuality, heldByMine, adrenalineGain, hurtShare, hurtDueShare, quarterOf, disciplineOf,
// lethality, effectiveRange, halfGripTaken, weaponDread, ringBout, chaseReach, attackPlaces, ledNear, runnersSeen, mayRage, atFieldEdge,
// rallyChance, closingSpeed, armourSense; parrykeen.js parryKeen, parryWilling; finisher.js finisherBlade, canFinish, helplessOnFloor, readyToExecute; formation.js
// at, holding, fighting; doctrine.js docAt, docUp; battlegeneral.js spotOf; lastgate.js lgHips, lgAt.
// Numbers are f64 (run.mjs); a reader that throws on a man is {"threw": its error's name}: the C# must throw too.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { register } from 'node:module';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { f64, load, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`ai-readers golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const PROBES = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~');
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');

/** The states: committed probe records (fight as stepdump.mjs makes it, the step, the step phase the record is before). */
const SITES = [
  { fight: '2v2', step: 310, phase: 'debris', record: 'c7-4b/2v2/step310/230-before-debris.json' },
  { fight: 'battle-sarhu60', step: 600, phase: 'debris', record: 'c7-4b/battle-sarhu60/step600/230-before-debris.json' },
  { fight: 'scenario-wokou', step: 820, phase: 'lodged', record: 'c7-4b/scenario-wokou/step820/246-before-lodged.json' },
  { fight: 'archers', step: 100, phase: 'arrows', record: 'c7-5c/archers/step100/232-before-arrows.json' },
  { fight: 'port', step: 100, phase: 'thrown', record: 'c7-5c/port/step100/236-before-thrown.json' },
];

function enc(x) {
  if (x === undefined) return { u: 0 };
  if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
  if (typeof x === 'number') return f64(x);
  if (Array.isArray(x)) return x.map(enc);
  throw new Error(`ai-readers: a ${typeof x} in a result`);
}
const run = (fn) => {
  try {
    return { r: enc(fn()) };
  } catch (error) {
    return { threw: error.constructor.name };
  }
};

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
  const parrykeen = await load('src/parrykeen.js');
  const finisher = await load('src/finisher.js');
  await load('src/formation.js');
  await load('src/doctrine.js');
  await load('src/battlegeneral.js');
  await load('src/lastgate.js');
  for (const module of ['ai', 'formation', 'doctrine', 'battlegeneral', 'lastgate']) if (!PRIVATE[module]) throw new Error(`ai-readers: ${module}.js was loaded without ai-fns-hooks.mjs`);
  const P = PRIVATE;
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  // (stepdump.mjs's fights: think then step, 1/60 s; a battle of the oracle with TABLE_DUEL as it sets it.)
  const battle = site.fight.startsWith('battle-') ? S.oracle.BATTLES.find((spec) => `battle-${spec.key}` === site.fight) : null;
  if (battle) S.TABLE_DUEL.enabled = battle.table;
  const world = battle ? S.cases.scaledBattle(battle.battle, battle.men, 1)
    : site.fight === '2v2' ? S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7)
      : site.fight === 'archers' ? S.cases.duel('steppeArcher', 'steppeArcher', 1)
        : site.fight === 'port' ? S.scenarioWorld('port', 1)
          : S.scenarioWorld(site.fight.slice('scenario-'.length), 1);
  const want = sha(readFileSync(join(PROBES, site.record), 'utf8'));
  const STOP = new Error('ai-readers: done');
  let step = 0;
  let result;
  globalThis.__hacsProbe = (edge, level, phase, probed, locals) => {
    if (probed !== world) return;
    if (edge === 'before' && level === 'step' && phase === 'begin') step += 1;
    if (step !== site.step || edge !== 'before' || level !== 'step' || phase !== site.phase) return;
    globalThis.__hacsProbe = undefined;
    const at = locals?.();
    const record = () => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, level, at, FIELDS), PATHS)));
    if (sha(record()) !== want) throw new Error(`ai-readers: ${site.record} is not the state the hooked run reaches`);
    result = readers(world);
    if (sha(record()) !== want) throw new Error(`ai-readers: ${site.record}: a reader changed the world`);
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
  if (result === undefined) throw new Error(`ai-readers: ${site.record}: the boundary was never reached`);
  return result;

  function readers(world) {
    const men = [];
    for (const f of world.fighters) {
      men.push({
        id: f.id,
        readingOf: run(() => ai.readingOf(f)),
        reactionTime: run(() => ai.reactionTime(f)),
        troopQuality: run(() => ai.troopQuality(world, f)),
        adrenalineGain: run(() => ai.adrenalineGain(f)),
        hurtShare: run(() => ai.hurtShare(f)),
        hurtDueShare: run(() => ai.hurtDueShare(f)),
        disciplineOf: run(() => P.ai.disciplineOf(world, f)),
        lethality: run(() => P.ai.lethality(f)),
        effectiveRange: run(() => ai.effectiveRange(f.weapon)),
        halfGripTaken: run(() => P.ai.halfGripTaken(f.weapon)),
        ringBoutAlone: run(() => P.ai.ringBout(world, f, undefined)),
        chaseReachAlone: run(() => ai.chaseReach(f, undefined)),
        ledNear: run(() => P.ai.ledNear(world, f)),
        runnersSeen: run(() => ai.runnersSeen(world, f)),
        runnersSeenNear: run(() => ai.runnersSeen(world, f, 7)),
        mayRage: run(() => ai.mayRage(f)),
        atFieldEdge: run(() => P.ai.atFieldEdge(world, f)),
        rallyChance: run(() => ai.rallyChance(f)),
        armourSense: run(() => ai.armourSense(f)),
        readyToExecute: run(() => finisher.readyToExecute(f)),
        parryKeen: run(() => parrykeen.parryKeen(f)),
        parryWilling: run(() => parrykeen.parryWilling(f)),
        finisherBlade: run(() => finisher.finisherBlade(f)),
        canFinish: run(() => finisher.canFinish(f)),
        helplessOnFloor: run(() => finisher.helplessOnFloor(f)),
        at: run(() => P.formation.at(f)),
        holding: run(() => P.formation.holding(f)),
        fighting: run(() => P.formation.fighting(f)),
        docAt: run(() => P.doctrine.docAt(f)),
        docUp: run(() => P.doctrine.docUp(f)),
        spotOf: run(() => P.battlegeneral.spotOf(f)),
        lgHips: run(() => P.lastgate.lgHips(f)),
        lgAt: run(() => P.lastgate.lgAt(f)),
      });
    }
    const n = world.fighters.length;
    const pairs = [];
    world.fighters.forEach((f, index) => {
      const others = n <= 12 ? world.fighters.filter((o) => o !== f) : [1, 2, 3, Math.floor(n / 2), Math.floor(n / 2) + 1, Math.floor(n / 2) + 2].map((k) => world.fighters[(index + k) % n]);
      for (const o of others) {
        pairs.push({
          f: f.id,
          o: o.id,
          weaponDread: run(() => ai.weaponDread(f, o)),
          ringBout: run(() => P.ai.ringBout(world, f, o)),
          heldByMine: run(() => P.ai.heldByMine(world, f, o)),
          chaseReach: run(() => ai.chaseReach(f, o)),
          attackPlaces: run(() => ai.attackPlaces(f, o)),
          closingSpeed: run(() => P.ai.closingSpeed(f, o, 2)),
        });
      }
    });
    const corners = [...new Set(world.fighters.map((f) => f.corner)), 'nope'];
    const quarters = corners.map((corner) => ({ corner, ...run(() => ai.quarterOf(world, corner)) }));
    return { men, pairs, quarters };
  }
}

if (process.argv.includes('--site')) {
  console.log(JSON.stringify(await atSite(Number(process.argv[process.argv.indexOf('--site') + 1]))));
} else {
  const sites = [];
  for (let index = 0; index < SITES.length; index += 1) {
    const out = JSON.parse(execFileSync(process.execPath, [ME, '--site', String(index)], { encoding: 'utf8', maxBuffer: 1 << 28, cwd: root }));
    sites.push({ ...SITES[index], sha: sha(readFileSync(join(PROBES, SITES[index].record), 'utf8')), ...out });
  }
  writeGolden('ai-readers', { sites });
  console.log(`ai-readers: ${sites.map((s) => `${s.fight} ${s.men.length} men, ${s.pairs.length} pairs`).join('; ')}`);
}
