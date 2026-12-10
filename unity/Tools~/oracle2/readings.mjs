// ORACLE-2 (slice O2-1): the readings. The one place a reading is computed from a ledger (ledger.mjs): one vector a job, the ORACLE-2 design's
// section 4 table, mechanism by mechanism. judge.mjs's B compares these vectors job by job; REACH.md lists, per reading, how many jobs hold it
// and which mutation moved it. A reading is a number or null (not applicable to the job: an outcome for the staff's set piece, a mean over
// no events). Both men's events are counted unless the line says "me" (the row weapon's man, or the pair's first-named: tools/oracle.js).
//
// What the ledger cannot give, said here: a blow begun is read from the ledger's `flags` (a new `punch` on a man, sampled each step), not from
// an event: the sim writes no event when a blow starts.

/** The oracle's wound words (tools/oracle.js WOUND_KINDS): which words a landed blow's effects show. */
let woundKinds = null;
export async function loadWoundKinds(oracleUrl) {
  woundKinds = (await import(oracleUrl)).WOUND_KINDS;
  return woundKinds;
}
export const setWoundKinds = (kinds) => { woundKinds = kinds; };

import { x1Seconds } from './jobs-x1.mjs';

const BLOW_MET = new Set(['landed', 'blocked', 'bladeBlock', 'parry', 'deflect', 'beatenThrough']);
const limitOf = (job) => (job.type === 'matrix' ? 60 : job.type === 'pair' ? 90 : job.type === 'x1' ? x1Seconds(job.cell) : 1.7);
const meOf = (job) => (job.seed % 2 === 1 ? 0 : 1);
const duel = (job) => job.type !== 'staff';

/** One job's facts, gathered once for all its readings. */
function factsOf(record) {
  const { job, events, moves = [], flags = [], end, out } = record;
  const count = {};
  const first = {};
  let thrusts = 0;
  let goesSum = 0;
  let goesArmoured = 0;
  let armoured = 0;
  let through = 0;
  let stopped = 0;
  let swings = 0;
  let swingCut = 0;
  let swingEnergy = 0;
  let cut = 0;
  let pierce = 0;
  let harm = 0;
  let energy = 0;
  let peakForce = 0;
  let peakHead = 0;
  let clashEnergy = 0;
  const wounds = {};
  // (O2-4a: the x1 set's mechanisms) a round or a ball that struck a man: its energy there, and a gun's range (muzzle to the man)
  let shotHits = 0;
  let shotEnergy = 0;
  let shotRanged = 0;
  let shotRange = 0;
  for (const event of events) {
    count[event.kind] = (count[event.kind] ?? 0) + 1;
    if (first[event.kind] === undefined) first[event.kind] = event.time;
    if (event.kind === 'landed' || event.kind === 'blocked') {
      if (event.mode === 'thrust') {
        thrusts += 1;
        const goes = event.pointGoes ?? 0;
        goesSum += goes;
        if (goes > 0) through += 1;
        else stopped += 1;
        if (goes < 1) {
          armoured += 1;
          goesArmoured += goes;
        }
      } else if (event.mode === 'swing') swings += 1;
    }
    if (event.kind === 'landed') {
      cut += event.cut ?? 0;
      pierce += event.pierce ?? 0;
      harm += event.harm ?? 0;
      energy += event.energy ?? 0;
      if (event.mode === 'swing') {
        swingCut += event.cut ?? 0;
        swingEnergy += event.energy ?? 0;
      }
      if (event.target && event.punch !== 'execute') {
        const text = (event.effects ?? []).join('; ');
        for (const [kind, pattern] of Object.entries(woundKinds)) if (pattern.test(text)) wounds[kind] = (wounds[kind] ?? 0) + 1;
      }
    }
    if (event.kind === 'landed' || event.kind === 'crash') peakForce = Math.max(peakForce, event.force ?? 0);
    if (event.kind === 'landed' || event.kind === 'crash' || event.kind === 'impact') peakHead = Math.max(peakHead, event.headDeltaV ?? 0);
    if (event.kind === 'clash') clashEnergy += event.energy ?? 0;
    if (BLOW_MET.has(event.kind) && first.blowMet === undefined) first.blowMet = event.time;
    if ((event.kind === 'shot' && event.defender !== undefined) || event.kind === 'arrow') {
      shotHits += 1;
      shotEnergy += event.energy ?? 0;
      // (a gun's round: `from` its muzzle; a cannon's ball (`gun`) gives where the ball was, an arrow no `from`)
      if (event.kind === 'shot' && !event.gun && Array.isArray(event.from) && Array.isArray(event.point)) {
        shotRanged += 1;
        shotRange += Math.hypot(event.point[0] - event.from[0], event.point[1] - event.from[1], event.point[2] - event.from[2]);
      }
    }
  }
  // The men's states step by step (moves: a change after step `step`), to the end.
  const steps = end.stepsFought ?? end.steps ?? 0;
  const stepsIn = { down: 0, rising: 0 };
  const last = new Map();
  const transitions = {};
  for (const move of moves) {
    const before = last.get(move.fighter) ?? { state: move.from, step: 0 };
    if (stepsIn[before.state] !== undefined) stepsIn[before.state] += move.step - before.step;
    last.set(move.fighter, { state: move.to, step: move.step });
    const key = `${move.from}->${move.to}`;
    transitions[key] = (transitions[key] ?? 0) + 1;
  }
  for (const man of end.men) {
    const before = last.get(man.id);
    if (before && stepsIn[before.state] !== undefined) stepsIn[before.state] += steps - before.step;
  }
  const blowsBegun = flags.filter((flag) => flag.flag === 'punch' && flag.to !== null);
  return { job, out, count, first, thrusts, goesSum, goesArmoured, armoured, through, stopped, swings, swingCut, swingEnergy, cut, pierce, harm, energy, peakForce, peakHead, clashEnergy, wounds, stepsIn, transitions, blowsBegun, seconds: end.time,
    shotHits, shotEnergy, shotRanged, shotRange, burning: flagSpan(flags, 'burning', steps), mired: flagSpan(flags, 'mired', steps) };
}

/**
 * A flag the ledger follows, over the men (ledger.mjs FLAGS: `burning`, `mired`, each false at the start): the steps it was set, the times it
 * was set and the times it was cleared before the end. A flag set at step s holds from the step after s.
 */
function flagSpan(flags, name, steps) {
  const on = new Map();
  let held = 0;
  let set = 0;
  let cleared = 0;
  for (const flag of flags) {
    if (flag.flag !== name) continue;
    const since = on.get(flag.fighter);
    if (flag.to && since === undefined) {
      set += 1;
      on.set(flag.fighter, flag.step);
    } else if (!flag.to && since !== undefined) {
      cleared += 1;
      held += flag.step - since;
      on.delete(flag.fighter);
    }
  }
  for (const since of on.values()) held += steps - since;
  return { steps: held, set, cleared };
}

const n = (kind, mechanism, reads) => ({ name: `n.${kind}`, mechanism, reads: reads ?? `'${kind}' events`, of: (f) => f.count[kind] ?? 0 });
/** O2-4a: a reading of the x1 set's mechanisms (a shot, a horse, a burn, the works): null on a job of no set (the 1,056 hold none of them). */
const x1 = (name, mechanism, reads, of) => ({ name, mechanism, reads, set: 'x1', of: (f) => (f.job.set ? of(f) : null) });
const firstOr = (f, kind) => f.first[kind] ?? limitOf(f.job);
const ratio = (top, bottom) => (bottom > 0 ? top / bottom : null);

/** The readings, in the design's order: { name, mechanism, reads, of(facts) }. */
export const READINGS = [
  // The outcome (the oracle's own; kept so level 2's metrics can still be rebuilt)
  { name: 'outcome.win', mechanism: 'outcome', reads: 'me wins (out.result)', of: (f) => (duel(f.job) ? +(f.out.result === 'win') : null) },
  { name: 'outcome.loss', mechanism: 'outcome', reads: 'me loses', of: (f) => (duel(f.job) ? +(f.out.result === 'loss') : null) },
  { name: 'outcome.draw', mechanism: 'outcome', reads: 'neither man out at the limit', of: (f) => (duel(f.job) ? +(f.out.result === 'draw') : null) },
  { name: 'outcome.landed', mechanism: 'outcome', reads: "blows me lands on the foe (out.landed: not a finisher's)", of: (f) => (duel(f.job) ? f.out.landed : null) },
  { name: 'outcome.landedOn', mechanism: 'outcome', reads: 'blows the foe lands on me (out.landedOn)', of: (f) => (duel(f.job) ? f.out.landedOn : null) },
  // Bleeding and the end
  { name: 'end.secondsToDecide', mechanism: 'end', reads: 'world time when the bout is decided, the limit for a draw', of: (f) => (duel(f.job) ? (f.out.seconds ?? limitOf(f.job)) : null) },
  { name: 'end.killed', mechanism: 'end', reads: "the first man out goes by a 'killed' event (out.end)", of: (f) => (duel(f.job) ? +(f.out.end === 'killed') : null) },
  { name: 'end.knockout', mechanism: 'end', reads: "the first man out goes by a 'knockout' event", of: (f) => (duel(f.job) ? +(f.out.end === 'knockout') : null) },
  { name: 'end.bledOut', mechanism: 'end', reads: "the first man out goes by a 'bledOut' event", of: (f) => (duel(f.job) ? +(f.out.end === 'bledOut') : null) },
  n('killed', 'end'),
  n('bledOut', 'end'),
  n('finisher', 'end'),
  n('finisherAborted', 'end'),
  n('abandoned', 'end'),
  // Point against armour (PUNCTURE)
  { name: 'point.thrusts', mechanism: 'point', reads: "landed or blocked thrusts (mode 'thrust')", of: (f) => f.thrusts },
  { name: 'point.goes', mechanism: 'point', reads: "mean pointGoes (the point's share through the armour) over landed or blocked thrusts", of: (f) => ratio(f.goesSum, f.thrusts) },
  { name: 'point.goesArmoured', mechanism: 'point', reads: 'mean pointGoes over the thrusts it is under 1 (armour in the way)', of: (f) => ratio(f.goesArmoured, f.armoured) },
  { name: 'point.through', mechanism: 'point', reads: 'thrusts whose point went through (pointGoes > 0)', of: (f) => f.through },
  { name: 'point.stopped', mechanism: 'point', reads: 'thrusts the armour stopped (pointGoes 0)', of: (f) => f.stopped },
  { name: 'point.pierce', mechanism: 'point', reads: 'sum of pierce over landed blows', of: (f) => f.pierce },
  { name: 'wounds.stab', mechanism: 'point', reads: "landed blows (both men) whose effects read 'stab' (WOUND_KINDS)", of: (f) => f.wounds.stab ?? 0 },
  { name: 'wounds.gap', mechanism: 'point', reads: "landed blows whose effects read 'gap' (into a gap in the armour)", of: (f) => f.wounds.gap ?? 0 },
  n('lodged', 'point'),
  // Edge against armour (EDGE_PROOF)
  { name: 'edge.swings', mechanism: 'edge', reads: "landed or blocked swings (mode 'swing')", of: (f) => f.swings },
  { name: 'edge.cutPerJoule', mechanism: 'edge', reads: 'sum of cut over sum of energy, landed swings', of: (f) => ratio(f.swingCut, f.swingEnergy) },
  { name: 'edge.cut', mechanism: 'edge', reads: 'sum of cut over landed blows', of: (f) => f.cut },
  { name: 'wounds.cut', mechanism: 'edge', reads: "landed blows whose effects read 'cut'", of: (f) => f.wounds.cut ?? 0 },
  n('severed', 'edge'),
  // Blunt force
  { name: 'blunt.harmShare', mechanism: 'blunt', reads: 'sum of harm over sum of energy, landed blows', of: (f) => ratio(f.harm, f.energy) },
  { name: 'blunt.peakForce', mechanism: 'blunt', reads: 'the hardest force of a landed blow or a crash (N)', of: (f) => f.peakForce },
  { name: 'blunt.headDeltaV', mechanism: 'blunt', reads: "the largest headDeltaV of a landed blow, a crash or an impact (m/s)", of: (f) => f.peakHead },
  { name: 'wounds.fracture', mechanism: 'blunt', reads: "landed blows whose effects read 'fracture'", of: (f) => f.wounds.fracture ?? 0 },
  { name: 'wounds.concussion', mechanism: 'blunt', reads: "landed blows whose effects read 'concussion'", of: (f) => f.wounds.concussion ?? 0 },
  n('broken', 'blunt'),
  n('dazed', 'blunt'),
  n('staggered', 'blunt'),
  n('knockout', 'blunt'),
  n('crash', 'blunt'),
  n('collision', 'blunt'),
  n('armourWear', 'blunt'),
  // The guard
  n('parry', 'guard'),
  n('deflect', 'guard'),
  n('bladeBlock', 'guard'),
  n('blocked', 'guard'),
  n('beatenThrough', 'guard'),
  n('clash', 'guard'),
  n('glance', 'guard'),
  { name: 'guard.clashEnergy', mechanism: 'guard', reads: 'sum of clash energy (J)', of: (f) => f.clashEnergy },
  // Weapon handling
  n('disarmed', 'handling'),
  n('weaponBroke', 'handling'),
  n('halfSword', 'handling'),
  n('drew', 'handling'),
  n('grips', 'handling'),
  n('pickup', 'handling'),
  { name: 'handling.firstDisarm', mechanism: 'handling', reads: 'time of the first disarm, the limit if none', of: (f) => firstOr(f, 'disarmed') },
  // Balance and the ground
  n('fell', 'ground'),
  { name: 'ground.secondsDown', mechanism: 'ground', reads: "seconds a man is 'down' (moves), both men", of: (f) => f.stepsIn.down / 60 },
  { name: 'ground.secondsRising', mechanism: 'ground', reads: "seconds a man is 'rising' (moves), both men", of: (f) => f.stepsIn.rising / 60 },
  { name: 'ground.risesBegun', mechanism: 'ground', reads: 'rises begun (down to rising)', of: (f) => f.transitions['down->rising'] ?? 0 },
  { name: 'ground.risesCompleted', mechanism: 'ground', reads: 'rises completed (rising to up)', of: (f) => f.transitions['rising->up'] ?? 0 },
  { name: 'ground.risesFailed', mechanism: 'ground', reads: 'rises failed (rising to down)', of: (f) => f.transitions['rising->down'] ?? 0 },
  { name: 'ground.firstFall', mechanism: 'ground', reads: "time of the first 'fell', the limit if none", of: (f) => firstOr(f, 'fell') },
  n('crawl', 'ground'),
  n('trod', 'ground'),
  n('trodden', 'ground'),
  n('impact', 'ground'),
  n('bump', 'ground'),
  n('diveRoll', 'ground'),
  // Grappling
  n('clinch', 'grappling'),
  n('throw', 'grappling'),
  n('pinning', 'grappling'),
  n('pinned', 'grappling'),
  n('pinBroken', 'grappling'),
  n('held', 'grappling'),
  // The mind
  n('strategy', 'mind'),
  n('focus', 'mind'),
  n('heavy', 'mind'),
  n('surge', 'mind'),
  n('panic', 'mind'),
  n('rally', 'mind'),
  n('styleSwitch', 'mind'),
  n('accessory', 'handling', "'accessory' events (a piece of kit that comes off)"),
  { name: 'mind.blowsBegun', mechanism: 'mind', reads: "blows begun (a new punch on a man, the ledger's flags)", of: (f) => f.blowsBegun.length },
  { name: 'mind.blowsPerSecond', mechanism: 'mind', reads: 'blows begun over the seconds fought', of: (f) => ratio(f.blowsBegun.length, f.seconds) },
  { name: 'mind.firstBlow', mechanism: 'mind', reads: 'time of the first blow begun, the limit if none', of: (f) => f.blowsBegun[0]?.t ?? limitOf(f.job) },
  { name: 'mind.firstBlowMet', mechanism: 'mind', reads: 'time of the first blow that met something (landed, blocked, bladeBlock, parry, deflect, beatenThrough), the limit if none', of: (f) => f.first.blowMet ?? limitOf(f.job) },
  // The staff's set piece (its own record, tools/oracle.js runJob)
  { name: 'staff.thrown', mechanism: 'staff', reads: 'the smash is thrown (out.thrown)', of: (f) => (duel(f.job) ? null : f.out.thrown) },
  { name: 'staff.landed', mechanism: 'staff', reads: 'the smash lands (out.landed)', of: (f) => (duel(f.job) ? null : f.out.landed) },
  { name: 'staff.speed', mechanism: 'staff', reads: 'speed of the landed smash (out.speed; null if it did not land)', of: (f) => (duel(f.job) ? null : f.out.speed) },
  { name: 'staff.clash', mechanism: 'staff', reads: 'hardest clash of the staff (out.clash, J)', of: (f) => (duel(f.job) ? null : f.out.clash) },
  { name: 'staff.broke', mechanism: 'staff', reads: 'the staff breaks (out.broke)', of: (f) => (duel(f.job) ? null : f.out.broke) },
  // O2-4a: the x1 set's mechanisms (null on the 1,056's jobs)
  x1('shot.fired', 'shot', "rounds and arrows away ('shot' events, a pellet each, and 'loosed')", (f) => (f.count.shot ?? 0) + (f.count.loosed ?? 0)),
  x1('shot.hit', 'shot', "rounds, balls and arrows that struck a man ('shot' with a defender, 'arrow')", (f) => f.shotHits),
  x1('shot.range', 'shot', "mean range of a gun's round that struck a man (muzzle to the point, m)", (f) => ratio(f.shotRange, f.shotRanged)),
  x1('shot.energy', 'shot', 'mean energy at the man of what struck him (J)', (f) => ratio(f.shotEnergy, f.shotHits)),
  x1('horse.fell', 'horse', "horses down ('horseDown')", (f) => f.count.horseDown ?? 0),
  x1('horse.unhorsed', 'horse', "riders unhorsed ('unhorsed')", (f) => f.count.unhorsed ?? 0),
  x1('horse.struck', 'horse', "blows and missiles on a horse ('horseHit')", (f) => f.count.horseHit ?? 0),
  x1('burn.alight', 'burn', "men set alight (the ledger's `burning` flag set)", (f) => f.burning.set),
  x1('burn.seconds', 'burn', 'seconds a man burns, the men together', (f) => f.burning.steps / 60),
  x1('burn.doused', 'burn', 'fires on a man gone out before the end (`burning` cleared)', (f) => f.burning.cleared),
  x1('works.miredSeconds', 'works', "seconds a man stands sunk in the works' soft ground (`mired`: mired.sunk above 0), the men together", (f) => f.mired.steps / 60),
];

export const READING_NAMES = READINGS.map((reading) => reading.name);

/** One job's readings: { name: number | null }. */
export function readingsOf(record) {
  if (!woundKinds) throw new Error('readings: loadWoundKinds or setWoundKinds first (tools/oracle.js WOUND_KINDS)');
  const facts = factsOf(record);
  const vector = {};
  for (const reading of READINGS) {
    const value = reading.of(facts);
    vector[reading.name] = value === null || value === undefined || !Number.isFinite(value) ? null : value;
  }
  return vector;
}

/** The strata B tests each reading in: all duels, a weapon's row, an armour's column, a pair; the staff smash and its cells. */
export function strataOf(job) {
  // (O2-4a: a job of a set of its own, x1, is in that set's stratum and its pair's or its cell's; the 1,056's strata are as they were)
  if (job.set) return [`set ${job.set}`, job.type === 'pair' ? `pair ${job.a}/${job.b}` : `cell ${job.cell}`];
  if (job.type === 'matrix') return ['duels', `row ${job.weapon}`, `col ${job.armour}`];
  if (job.type === 'pair') return ['duels', `pair ${job.a}/${job.b}`];
  return ['staff', `staff ${job.parrying ? 'parrying' : 'standing'}/${job.gap}m`];
}

/** Each man's state and flags at the start of every step, from moves and flags (for A2's base rates): calls visit(step, men). */
export function eachStep(record, visit) {
  const { moves = [], flags = [], end } = record;
  const steps = end.stepsFought ?? end.steps ?? 0;
  const men = end.men.map((man) => ({ id: man.id, state: null, punch: null, jump: false, stagger: false, crawling: false, clinch: false, pin: false, rise: null }));
  const byId = new Map(men.map((man) => [man.id, man]));
  // The state each man began in: the `from` of his first move, else his state at the end.
  for (const man of men) {
    const firstMove = moves.find((move) => move.fighter === man.id);
    man.state = firstMove ? firstMove.from : end.men.find((one) => one.id === man.id).state;
  }
  // (`flags` hold a man's flag changes, each with the value it took; a man's flags begin as at the fight's start: none set, except as the
  // ledger's first entry at step 0 says.)
  let m = 0;
  let g = 0;
  for (let step = 0; step < steps; step += 1) {
    while (m < moves.length && moves[m].step <= step) {
      byId.get(moves[m].fighter).state = moves[m].to;
      m += 1;
    }
    while (g < flags.length && flags[g].step <= step) {
      const man = byId.get(flags[g].fighter);
      man[flags[g].flag] = flags[g].to;
      g += 1;
    }
    visit(step, men);
  }
}

/** A step's labels (A2): what was going on as it began. */
export const STEP_LABELS = {
  rising: 'a man rising',
  down: 'a man down',
  out: 'a man out',
  jump: 'a jump',
  punch: 'a blow in flight',
  stagger: 'a stagger',
  crawling: 'a crawl',
  clinch: 'a clinch',
  pin: 'a pin',
  calm: 'both up, no blow',
};

export function labelsOf(men) {
  const labels = new Set();
  for (const man of men) {
    if (man.state === 'rising') labels.add('rising');
    if (man.state === 'down') labels.add('down');
    if (man.state === 'out' || man.state === 'dead') labels.add('out');
    for (const flag of ['jump', 'punch', 'stagger', 'crawling', 'clinch', 'pin']) if (man[flag]) labels.add(flag);
  }
  if (!labels.size) labels.add('calm');
  return labels;
}
