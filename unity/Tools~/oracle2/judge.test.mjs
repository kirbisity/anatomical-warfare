// ORACLE-2 (slice O2-1): the judge on small made-up ledgers (node --test unity/Tools~/oracle2/judge.test.mjs). Equal ledgers; one site moved one
// way; a float-level change, with and without its row; a row that covers and rows that do not; the mode checked; and B's false-alarm rate on
// 500 made-up null pairs of ledgers (at alpha 0.01: between 0 and 12 of 500). The made-up numbers come from the judge's own seeded SHA-256 bit
// stream, so the test gives the same result each run.

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { canonical } from './ledger.mjs';
import { BadRun, bitStream, bTest, judge, signTestP } from './judge.mjs';
import { READING_NAMES, readingsOf, setWoundKinds, strataOf } from './readings.mjs';

setWoundKinds({ glance: /glance/, cut: /\bcut\b/, stab: /stabbed/, gap: /into a gap/, fracture: /fracture/, concussion: /knock/ });

/** Uniform numbers in [0, 1) from the judge's bit stream. */
function uniforms(seed) {
  const next = bitStream(seed);
  return () => {
    let value = 0;
    for (let bit = 0; bit < 32; bit += 1) value = value * 2 + next();
    return value / 2 ** 32;
  };
}

const WEAPONS = ['spear', 'katana'];
const ARMOURS = ['knight', 'footman'];

/** A made-up job's ledger record: `blows` landed thrusts with the given pointGoes, an outcome, hashes, moves. */
function record(job, { goes = [0.5], result = 'win', harm = 0.2, hashes = ['a', 'b', 'c'], moves = [], falls = 0 } = {}) {
  const events = [{ kind: 'strategy', time: 0, fighter: 0, strategy: 'press', effects: [] }];
  goes.forEach((pointGoes, index) => events.push({ kind: 'landed', time: 1 + index, attacker: 0, defender: 1, mode: 'thrust', target: 'trunk', punch: 'lunge', energy: 100, pointJoules: 100, pointGoes, harm, cut: 0, pierce: pointGoes * 10, force: 1000, headDeltaV: 0, effects: pointGoes > 0.5 ? ['stabbed'] : [] }));
  for (let fall = 0; fall < falls; fall += 1) events.push({ kind: 'fell', time: 20 + fall, fighter: 1, effects: ['falls'] });
  const out = { result, seconds: result === 'draw' ? null : 30, end: result === 'draw' ? 'none' : 'killed', landed: goes.length, landedOn: 0, wounds: { glance: 0, cut: 0, stab: goes.filter((g) => g > 0.5).length, gap: 0, fracture: 0, concussion: 0 }, disarmedMe: 0, disarmedFoe: 0, deflectsBy: 0, halfSwordMe: 0, halfSwordFoe: 0, severed: 0, weaponBroke: 0 };
  const end = { steps: 1800, stepsFought: 1800, time: 30, over: false, winner: result === 'draw' ? null : 'red', men: [{ id: 0, corner: 'red', state: 'up', stamina: 0.5 }, { id: 1, corner: 'blue', state: 'out', stamina: 0.2 }] };
  return { id: idOf(job), job, out, hash0: 'h0', hashes, hashEnd: hashes.at(-1), end, moves, flags: [{ step: 10, t: 10 / 60, fighter: 0, flag: 'punch', to: 'lunge' }], events };
}

const idOf = (job) => `matrix/${job.weapon}/${job.armour}/${job.seed}`;

function ledger(records) {
  return { head: { schema: 'hacs-oracle2-ledger/1' }, jobs: new Map(records.map((one) => [one.id, { record: one, text: canonical(one) }])) };
}

/** A dense record for a job: one step, the men as given, the hashes `x` and `y`. */
const dense = (records, men, hash) => new Map(records.map((one) => [one.id, { id: one.id, from: 1, steps: [{ i: 60, t: 1, men, hashThink: 'th', hash, events: [] }] }]));
const man = (state, extra = {}) => ({ state, punch: null, jump: false, stagger: false, crawling: false, clinch: false, pin: false, rise: null, ...extra });

function jobs(count) {
  const list = [];
  for (let seed = 1; list.length < count; seed += 1) for (const weapon of WEAPONS) for (const armour of ARMOURS) if (list.length < count) list.push({ type: 'matrix', weapon, armour, seed });
  return list;
}

const OPTIONS = { perms: 999, seed: 'test' };

test('two equal ledgers are EQUAL', () => {
  const made = jobs(12).map((job) => record(job));
  const report = judge(ledger(made), ledger(made.map((one) => structuredClone(one))), { mode: 'same', ...OPTIONS });
  assert.equal(report.verdict, 'EQUAL');
  assert.equal(report.identical, 12);
});

test('one site moved one way: FAIL, the site named, down, at its size', () => {
  const list = jobs(20);
  const ref = list.map((job) => record(job, { goes: [0.4, 0.6], hashes: ['a', 'b', 'c'] }));
  // In 16 of 20 jobs the second blow's point goes 5% less (from its second on the fight parts). (16: the fewest all one way that pass the sign
  // test at 0.001 over the two sites it moves, pointGoes and pierce, is 13.)
  const cand = list.map((job, index) => (index < 16 ? record(job, { goes: [0.4, 0.57], hashes: ['a', 'x', 'y'] }) : record(job, { goes: [0.4, 0.6], hashes: ['a', 'b', 'c'] })));
  const report = judge(ledger(ref), ledger(cand), { mode: 'same', ...OPTIONS });
  assert.equal(report.verdict, 'FAIL');
  assert.equal(report.differing, 16);
  const site = report.sites.find((one) => one.site === 'landed: pointGoes');
  assert.ok(site, 'the site landed: pointGoes');
  assert.equal(site.jobs, 16);
  assert.equal(site.minus, 16);
  assert.equal(site.oneWay, true);
  assert.equal(site.direction, 'down');
  assert.ok(Math.abs(site.medianRel - -0.05) < 1e-9, `median ${site.medianRel}`);
  assert.deepEqual(report.gate.undeclaredSites.includes('landed: pointGoes'), true);
});

test('a site that moves both ways is not one-way', () => {
  const list = jobs(16);
  const ref = list.map((job) => record(job, { goes: [0.4, 0.6] }));
  const cand = list.map((job, index) => record(job, { goes: [0.4, index % 2 ? 0.63 : 0.57], hashes: ['a', 'x', 'y'] }));
  const report = judge(ledger(ref), ledger(cand), { mode: 'same', ...OPTIONS });
  const site = report.sites.find((one) => one.site === 'landed: pointGoes');
  assert.equal(site.plus, 8);
  assert.equal(site.minus, 8);
  assert.equal(site.oneWay, false);
});

test('a float-level change: FAIL with no row; PASS under a row "any site, under 1e-6"; FAIL under a row "under 1e-12"', () => {
  // The first blow's point goes one part in 10^9 less; from there each fight goes its own way (the second blow, either way), as real fights do.
  const list = jobs(12);
  const ref = list.map((job) => record(job, { goes: [0.6, 0.3] }));
  const cand = list.map((job, index) => record(job, { goes: [0.6 * (1 - 1e-9), 0.3 + (index % 2 ? 1 : -1) * 0.01 * (1 + (index >> 1))], hashes: ['a', 'x', 'y'] }));
  const bare = judge(ledger(ref), ledger(cand), { mode: 'same', ...OPTIONS });
  assert.equal(bare.verdict, 'FAIL');
  const site = bare.sites.find((one) => one.site === 'landed: pointGoes');
  assert.ok(site.oneWay && Math.abs(site.medianRel + 1e-9) < 1e-12, `median ${site.medianRel}`);
  const row = { row: 'float', covers: [{ entryWithin: 1e-6 }], sites: [{ kind: '*', field: '*', direction: 'any', size: [-1e-6, 1e-6] }], readings: [] };
  assert.equal(judge(ledger(ref), ledger(cand), { mode: 'same', rows: [row], ...OPTIONS }).verdict, 'PASS');
  const narrow = { row: 'narrow', covers: [{ entryWithin: 1e-12 }], sites: [{ kind: '*', field: '*', direction: 'any', size: [-1e-12, 1e-12] }], readings: [] };
  const report = judge(ledger(ref), ledger(cand), { mode: 'same', rows: [narrow], ...OPTIONS });
  assert.equal(report.verdict, 'FAIL');
  assert.equal(report.gate.uncovered.length, 12);
});

test('a row that covers passes; a row whose cover or whose site does not fit fails', () => {
  const list = jobs(12);
  const ref = list.map((job) => record(job, { harm: 0.2 }));
  const cand = list.map((job) => record(job, { harm: 0.22, hashes: ['a', 'x', 'y'] }));
  const denseRef = dense(ref, [man('up', { punch: 'lunge' }), man('rising', { rise: 'knees' })], 'p');
  const denseCand = dense(cand, [man('up', { punch: 'lunge' }), man('rising', { rise: 'knees' })], 'q');
  const site = { kind: 'landed', field: 'harm', direction: 'up', size: [0.05, 0.2] };
  const options = { mode: 'same', denseRef, denseCand, ...OPTIONS };
  const covering = { row: 'rise', covers: [{ state: 'rising' }], sites: [site], readings: ['blunt.harmShare'] };
  const passed = judge(ledger(ref), ledger(cand), { ...options, rows: [covering] });
  assert.equal(passed.verdict, 'PASS', passed.first);
  // (B sees the harm share move in every job: a row that does not list the reading fails.)
  const noReading = judge(ledger(ref), ledger(cand), { ...options, rows: [{ ...covering, readings: [] }] });
  assert.equal(noReading.verdict, 'FAIL');
  assert.deepEqual(noReading.gate.undeclaredReadings, ['duels | blunt.harmShare']);
  const wrongCover = { row: 'down', covers: [{ state: 'down' }], sites: [site], readings: ['blunt.harmShare'] };
  const uncovered = judge(ledger(ref), ledger(cand), { ...options, rows: [wrongCover] });
  assert.equal(uncovered.verdict, 'FAIL');
  assert.equal(uncovered.gate.uncovered.length, 12);
  const wrongSize = { row: 'rise, too small', covers: [{ state: 'rising' }], sites: [{ ...site, size: [0.2, 0.5] }], readings: ['blunt.harmShare'] };
  const undeclared = judge(ledger(ref), ledger(cand), { ...options, rows: [wrongSize] });
  assert.equal(undeclared.verdict, 'FAIL');
  assert.deepEqual(undeclared.gate.undeclaredSites, ['landed: harm']);
  const wrongWay = { row: 'rise, down', covers: [{ state: 'rising' }], sites: [{ ...site, direction: 'down' }], readings: ['blunt.harmShare'] };
  assert.equal(judge(ledger(ref), ledger(cand), { ...options, rows: [wrongWay] }).verdict, 'FAIL');
});

test('mode same is checked: most jobs parting in their first second is a bad run', () => {
  const list = jobs(10);
  const ref = list.map((job) => record(job));
  const cand = list.map((job) => record(job, { hashes: ['z', 'x', 'y'] }));
  assert.throws(() => judge(ledger(ref), ledger(cand), { mode: 'same', ...OPTIONS }), BadRun);
});

test('the sign test', () => {
  assert.equal(signTestP(5, 5), 1);
  assert.ok(Math.abs(signTestP(0, 6) - 2 / 64) < 1e-12);
  assert.ok(signTestP(270, 0) < 1e-80);
  assert.ok(Math.abs(signTestP(3, 9) - 2 * (1 + 12 + 66 + 220) / 4096) < 1e-12);
});

/** A made-up null ledger: 40 jobs whose blows, outcome and falls are drawn at random (both ledgers of a pair from the same law). */
function nullLedger(random, seedBase) {
  return ledger(jobs(40).map((job) => {
    const blows = Math.floor(random() * 6);
    const goes = Array.from({ length: blows }, () => random());
    const result = random() < 0.45 ? 'win' : random() < 0.8 ? 'loss' : 'draw';
    return record({ ...job, seed: job.seed + seedBase }, { goes, result, harm: random(), falls: Math.floor(random() * 3) });
  }));
}

test('B: a clear shift fails, and on 500 made-up null pairs it alarms between 0 and 12 times at alpha 0.01', () => {
  const random = uniforms('null pairs');
  // A shift: the candidate's blows all go through more.
  const ref = nullLedger(random, 0);
  const shifted = ledger([...ref.jobs.values()].map(({ record: one }) => ({ ...structuredClone(one), events: one.events.map((event) => (event.kind === 'landed' ? { ...event, pointGoes: Math.min(1, event.pointGoes + 0.4), harm: event.harm + 0.5 } : event)) })));
  const report = judge(ref, shifted, { mode: 'other', ...OPTIONS });
  assert.equal(report.verdict, 'NOT JUDGED');
  assert.equal(report.b.pass, false, `B p ${report.b.p}`);
  let alarms = 0;
  for (let pair = 0; pair < 500; pair += 1) {
    const a = nullLedger(random, 0);
    const b = nullLedger(random, 1000);
    const pairs = [...a.jobs.values()].map(({ record: one }, index) => {
      const other = [...b.jobs.values()][index].record;
      const x = readingsOf(one);
      const y = readingsOf(other);
      const d = {};
      for (const name of READING_NAMES) d[name] = x[name] === null || y[name] === null ? null : y[name] - x[name];
      return { strata: strataOf(one.job), d };
    });
    if (!bTest(pairs, READING_NAMES, { perms: 999, seed: `null ${pair}` }).pass) alarms += 1;
  }
  console.log(`B false alarms on 500 null pairs at alpha 0.01: ${alarms}`);
  assert.ok(alarms >= 0 && alarms <= 12, `${alarms} false alarms`);
});
