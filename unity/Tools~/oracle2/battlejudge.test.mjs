// ORACLE-2 (slice O2-3): the battle judge on made-up rows (node --test unity/Tools~/oracle2/battlejudge.test.mjs). The rank sum by hand, with
// ties; the same law on both sides passes; a shift every fight shares fails on the pooled test, named and in its direction; a change in one
// fight alone fails on that fight's own test; the permutation law is exact (three runs against three, set apart: p = 2/20); runs that stopped
// are left out and counted, and a fight short of runs is not judged; and the false-alarm rate on 200 made-up null pairs at alpha 0.01. The
// made-up numbers come from the judge's own seeded SHA-256 bit stream, so the test gives the same result each run.

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { judgeBattles, midRanks, rankSum } from './battlejudge.mjs';
import { bitStream } from './judge.mjs';

/** Uniform numbers in [0, 1) from the judge's bit stream. */
function uniforms(seed) {
  const next = bitStream(seed);
  return () => {
    let value = 0;
    for (let bit = 0; bit < 32; bit += 1) value = value * 2 + next();
    return value / 2 ** 32;
  };
}

/** A binomial draw: `n` men, each down with `p`. */
const binomial = (random, n, p) => {
  let count = 0;
  for (let i = 0; i < n; i += 1) if (random() < p) count += 1;
  return count;
};

/**
 * Made-up rows: `fights` fights x `seeds` seeds, drawn from one law per fight (each side's men down binomially, red winning with a fight's
 * share and sooner as it does), `shift(fight index, row)` changing a row after it is drawn.
 */
function rows(random, { fights = 10, seeds = 8, seedBase = 1, shift = null, law = null } = {}) {
  const made = [];
  const names = Array.from({ length: fights }, (_, index) => `scenario:f${index}`);
  names.forEach((fight, index) => {
    const { pRed, pBlue, win } = law?.(index) ?? { pRed: 0.05 + 0.02 * (index % 5), pBlue: 0.04 + 0.03 * (index % 3), win: index % 4 === 0 ? 0.3 : 0 };
    for (let seed = seedBase; seed < seedBase + seeds; seed += 1) {
      const won = random() < win;
      const ran = won ? 600 + Math.floor(random() * 1200) : 1800;
      const row = { fight, seed, outcome: 'ends', winner: won ? 'red' : null, down: [binomial(random, 30, pRed), binomial(random, 30, pBlue)], ran, steps: 1800, curve: [] };
      made.push(shift ? shift(index, row) : row);
    }
  });
  return { fights: names, rows: made };
}

const OPTIONS = { perms: 999, seed: 'test' };

test('mid-ranks and the rank sum by hand, with ties', () => {
  assert.deepEqual(midRanks([3, 1, 2]), [3, 1, 2]);
  assert.deepEqual(midRanks([0, 0, 1, 1, 1, 1]), [1.5, 1.5, 4.5, 4.5, 4.5, 4.5]);
  // [1,2,3] against [4,5,6]: W 15, E 10.5, var 3*3/(6*5) * 17.5 = 5.25.
  assert.ok(Math.abs(rankSum([1, 2, 3], [4, 5, 6]).z - 4.5 / Math.sqrt(5.25)) < 1e-12);
  // [0,0,1] against [1,1,1]: W 13.5, E 10.5, the centred squares 12, var 0.3 * 12 = 3.6.
  assert.ok(Math.abs(rankSum([0, 0, 1], [1, 1, 1]).z - 3 / Math.sqrt(3.6)) < 1e-12);
  assert.equal(rankSum([2, 2, 2], [2, 2]).z, null);
});

test('the same law on both sides: PASS; the same values on both: every z 0', () => {
  const random = uniforms('same law');
  const report = judgeBattles(rows(random), rows(random, { seedBase: 101 }), OPTIONS);
  assert.equal(report.verdict, 'PASS', report.first);
  const ref = rows(uniforms('copy'));
  const copy = { ...ref, rows: ref.rows.map((row) => ({ ...row, seed: row.seed + 100 })) };
  const same = judgeBattles(ref, copy, OPTIONS);
  assert.equal(same.verdict, 'PASS');
  assert.ok(same.pooled.every((one) => one.z === 0), JSON.stringify(same.pooled));
});

test('a shift every fight shares (blue loses 25% more men): FAIL on the pooled down.blue, up', () => {
  const random = uniforms('shift');
  const ref = rows(random);
  const cand = rows(random, { seedBase: 101, law: (index) => ({ pRed: 0.05 + 0.02 * (index % 5), pBlue: 1.25 * (0.04 + 0.03 * (index % 3)), win: index % 4 === 0 ? 0.3 : 0 }) });
  const report = judgeBattles(ref, cand, OPTIONS);
  assert.equal(report.verdict, 'FAIL', report.first);
  assert.equal(report.moved[0].id, 'pooled | down.blue');
  assert.equal(report.moved[0].direction, 'up');
  assert.ok(report.first.startsWith('FAIL: mode other, 10 fights judged'), report.first);
});

test('a change in one fight alone (12 seeds a side): FAIL on that fight\'s own test', () => {
  const random = uniforms('one fight');
  const ref = rows(random, { fights: 6, seeds: 12 });
  // f3's red is routed in the candidate: four times the men down.
  const cand = rows(random, { fights: 6, seeds: 12, seedBase: 101, law: (index) => ({ pRed: index === 3 ? 0.4 : 0.05 + 0.02 * (index % 5), pBlue: 0.04 + 0.03 * (index % 3), win: index % 4 === 0 ? 0.3 : 0 }) });
  const report = judgeBattles(ref, cand, OPTIONS);
  assert.equal(report.verdict, 'FAIL', report.first);
  assert.ok(report.moved.some((one) => one.id === 'scenario:f3 | down.red' && one.direction === 'up'), JSON.stringify(report.moved));
  assert.ok(report.moved.every((one) => one.id.includes('down.red')), JSON.stringify(report.moved));
});

test('the permutation law is exact: three runs against three set apart, one measure with spread: p = 2/20', () => {
  const row = (seed, ran) => ({ fight: 'scenario:x', seed, outcome: 'ends', winner: null, down: [0, 0], ran, steps: 1800, curve: [] });
  const ref = { rows: [row(1, 1000), row(2, 1100), row(3, 1200)] };
  const cand = { rows: [row(11, 1300), row(12, 1400), row(13, 1500)] };
  const report = judgeBattles(ref, cand, { perms: 19999, seed: 'exact', minRuns: 3 });
  const steps = report.pooled.find((one) => one.measure === 'steps');
  assert.ok(Math.abs(steps.p - 0.1) < 0.01, `p ${steps.p}`);
  assert.equal(report.notJudged, 3, 'winner, down.red and down.blue have no spread');
  assert.equal(report.verdict, 'PASS');
});

test('runs that stopped are left out and counted; a fight short of runs is not judged', () => {
  const random = uniforms('stops');
  const ref = rows(random, { fights: 4 });
  const cand = rows(random, { fights: 4, seedBase: 101 });
  // f1: two of the candidate's runs stop; f2: five of them (3 left, under 4).
  let f1 = 0;
  let f2 = 0;
  for (const row of cand.rows) {
    if (row.fight === 'scenario:f1' && f1 < 2) { f1 += 1; Object.assign(row, { outcome: 'stop', stop: 'not ported: x', down: [0, 0] }); }
    if (row.fight === 'scenario:f2' && f2 < 5) { f2 += 1; Object.assign(row, { outcome: 'stop', stop: 'not ported: y', down: [0, 0] }); }
  }
  const report = judgeBattles(ref, cand, OPTIONS);
  assert.equal(report.runs.leftOut.cand, 7);
  assert.equal(report.runs.leftOut.ref, 0);
  assert.deepEqual(report.fightsNotJudged.map((one) => one.fight), ['scenario:f2']);
  assert.equal(report.fightsJudged, 3);
  assert.equal(report.fights.find((one) => one.fight === 'scenario:f1').cand.runs, 6);
});

test('false alarms: 200 made-up null pairs at alpha 0.01 alarm between 0 and 8 times', () => {
  const random = uniforms('null pairs');
  let alarms = 0;
  for (let pair = 0; pair < 200; pair += 1) {
    const report = judgeBattles(rows(random), rows(random, { seedBase: 101 }), { perms: 499, seed: `null ${pair}` });
    if (report.verdict !== 'PASS') alarms += 1;
  }
  console.log(`battle judge false alarms on 200 null pairs at alpha 0.01: ${alarms}`);
  // (binomial(200, 0.01): mean 2, P(more than 8) under 0.0002)
  assert.ok(alarms <= 8, `${alarms} false alarms`);
});
