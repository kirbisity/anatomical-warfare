// ORACLE-2 (slice O2-3): the battle judge on made-up rows (node --test unity/Tools~/oracle2/battlejudge.test.mjs). The rank sum by hand, with
// ties; the same law on both sides passes; a shift every fight shares fails on the pooled test, named and in its direction; opposite shifts
// in half the fights each fail on the sign-free pooled test (Stouffer's signed sum lets them cancel); a change in one
// fight alone fails on that fight's own test; the permutation law is exact (three runs against three, set apart: p = 2/20); runs that stopped
// are left out with their pairs and named, a fight short of pairs is not judged, and either makes the verdict INCOMPLETE (exit 2), so a change
// hidden by stops that go with it (the review's case) never passes; and the false-alarm rate on 200 made-up null pairs at alpha 0.01. The
// winner is a category (draws against wins are a change); the made-up numbers come from the judge's own seeded SHA-256 bit stream, so the
// test gives the same result each run.

import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { contingency, exitCodeOf, judgeBattles, midRanks, rankSum } from './battlejudge.mjs';
import { bitStream } from './judge.mjs';

const JUDGE = join(dirname(fileURLToPath(import.meta.url)), 'battlejudge.mjs');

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
  // (Stouffer's z 0; the sign-free sum of z^2 0, its score as low as it goes)
  assert.ok(same.pooled.every((one) => (one.kind === 'sign-free' ? one.q === 0 : one.z === 0)), JSON.stringify(same.pooled));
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

test('opposite shifts (red down x1.5 in half the fights, x0.5 in the other half, 8 seeds): FAIL every time, on the sign-free down.red', () => {
  // (the review of O2-3: Stouffer alone let the halves cancel, 14 of 40 trials failed and only on per-fight extremes)
  const law = (factor) => (index) => ({ pRed: (0.08 + 0.02 * (index % 5)) * factor(index), pBlue: 0.06 + 0.03 * (index % 3), win: 0 });
  for (let trial = 0; trial < 10; trial += 1) {
    const random = uniforms(`opposite ${trial}`);
    const ref = rows(random, { fights: 32, law: law(() => 1) });
    const cand = rows(random, { fights: 32, seedBase: 101, law: law((index) => (index % 2 ? 0.5 : 1.5)) });
    const report = judgeBattles(ref, cand, { perms: 999, seed: `o${trial}` });
    assert.equal(report.verdict, 'FAIL', report.first);
    assert.ok(report.moved.some((one) => one.id === 'sign-free | down.red' && one.direction === 'either'), JSON.stringify(report.moved));
  }
});

test('the winner is a category: 8 draws against 4 red and 4 blue wins is a change (the ordered code gave z 0)', () => {
  const random = uniforms('winner');
  const ref = rows(random);
  const cand = rows(random, { seedBase: 101 });
  // (every run ends at the steps asked, so the steps cannot tell; the men down from one law on both sides)
  for (const row of [...ref.rows, ...cand.rows]) row.ran = 1800;
  for (const row of cand.rows) row.winner = row.seed % 2 ? 'red' : 'blue';
  for (const row of ref.rows) row.winner = null;
  const report = judgeBattles(ref, cand, OPTIONS);
  assert.equal(report.verdict, 'FAIL', report.first);
  assert.equal(report.moved[0].id, 'sign-free | winner');
  assert.equal(report.moved[0].direction, 'either');
  const one = report.fights[0].tests.winner;
  // 2 x 3 table, n1 = n2 = 8: the candidate's (4, 4, 0) against the totals (4, 4, 8): X² = (4/4 + 4/4 + 16/8) x 256/64 = 16 on 2 degrees.
  assert.ok(Math.abs(one.x2 - 16) < 1e-12 && one.df === 2, JSON.stringify(one));
  assert.ok(Math.abs(contingency([1, 1, 2], [1, 2, 2]).x2 - 2 / 3) < 1e-12);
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
  assert.equal(report.testsNoSpread, 3, 'winner, down.red and down.blue have no spread');
  assert.equal(report.notJudged, 0, 'every fight judged');
  assert.equal(report.verdict, 'PASS');
});

/** The candidate's rows with the first `count` runs of `fight` stopped (seed order). */
function stopped(rows_, fight, count, stop = 'not ported: x') {
  let done = 0;
  for (const row of rows_.rows) {
    if (row.fight === fight && done < count) { done += 1; Object.assign(row, { outcome: 'stop', stop, down: [0, 0] }); }
  }
  return rows_;
}

test('runs that stopped are left out in pairs and named; a fight short of pairs is not judged; the verdict INCOMPLETE', () => {
  const random = uniforms('stops');
  const ref = rows(random, { fights: 4 });
  const cand = rows(random, { fights: 4, seedBase: 101 });
  // f1: two of the candidate's runs stop; f2: five of them (3 pairs left, under 4).
  stopped(cand, 'scenario:f1', 2);
  stopped(cand, 'scenario:f2', 5, 'not ported: y');
  const report = judgeBattles(ref, cand, OPTIONS);
  assert.equal(report.runs.leftOut.cand, 7);
  // (the reference's runs paired with them go too: seeds 1-8 against 101-108 pair in seed order)
  assert.equal(report.runs.leftOut.ref, 7);
  assert.deepEqual(report.fightsNotJudged.map((one) => one.fight), ['scenario:f2']);
  assert.equal(report.notJudged, 1);
  assert.equal(report.fightsJudged, 3);
  assert.equal(report.fights.find((one) => one.fight === 'scenario:f1').cand.runs, 6);
  assert.equal(report.fights.find((one) => one.fight === 'scenario:f1').ref.runs, 6);
  assert.deepEqual(report.runsLeftOut.filter((one) => one.side === 'candidate' && one.fight === 'scenario:f1').map((one) => [one.seed, one.why]),
    [[101, 'stop: not ported: x'], [102, 'stop: not ported: x']]);
  assert.deepEqual(report.runsLeftOut.filter((one) => one.side === 'reference' && one.fight === 'scenario:f1').map((one) => one.seed), [1, 2]);
  assert.equal(report.verdict, 'INCOMPLETE');
  assert.ok(report.first.startsWith('INCOMPLETE: mode other, 3 fights judged (1 not: scenario:f2 (3 pairs))'), report.first);
  assert.ok(report.first.includes('candidate stop: not ported: x at scenario:f1@101,102'), report.first);
  // At one seed set on both sides (the JS and the C#), a run pairs with the other side's run at its seed.
  const same = judgeBattles(rows(uniforms('same seeds')), stopped(rows(uniforms('same seeds b')), 'scenario:f3', 1), OPTIONS);
  assert.deepEqual(same.runsLeftOut.map((one) => [one.side, one.fight, one.seed]), [['reference', 'scenario:f3', 1], ['candidate', 'scenario:f3', 1]]);
});

test('the command line: a candidate with stopped runs is INCOMPLETE, exit 2; whole coverage PASS, exit 0', () => {
  const dir = mkdtempSync(join(tmpdir(), 'battlejudge-'));
  const file = (name, value) => {
    const path = join(dir, name);
    writeFileSync(path, JSON.stringify(value));
    return path;
  };
  const random = uniforms('command line');
  const ref = rows(random);
  const cand = rows(random, { seedBase: 101 });
  const judge = (candidate) => spawnSync(process.execPath, [JUDGE, file('ref.json', ref), file('cand.json', candidate), '--perms', '199'], { encoding: 'utf8' });
  const whole = judge(cand);
  assert.equal(whole.status, 0, whole.stdout);
  assert.ok(whole.stdout.startsWith('PASS: '), whole.stdout);
  const cut = judge(stopped(structuredClone(cand), 'scenario:f4', 1));
  assert.equal(cut.status, 2, cut.stdout);
  assert.ok(cut.stdout.startsWith('INCOMPLETE: '), cut.stdout);
  assert.equal(exitCodeOf('INCOMPLETE'), 2);
});

test('a change hidden by its stops (red down x1.5 every fight, the 4 runs of 8 with the most red down stop): never PASS', () => {
  // (the review of O2-3: left out on the candidate's side alone, this passed in 31 of 40 trials)
  const law = (factor) => (index) => ({ pRed: (0.08 + 0.02 * (index % 5)) * factor, pBlue: 0.06 + 0.03 * (index % 3), win: 0 });
  for (let trial = 0; trial < 10; trial += 1) {
    const random = uniforms(`censor ${trial}`);
    const ref = rows(random, { fights: 32, law: law(1) });
    const cand = rows(random, { fights: 32, seedBase: 101, law: law(1.5) });
    for (const fight of cand.fights) {
      const mine = cand.rows.filter((row) => row.fight === fight).sort((x, y) => y.down[0] - x.down[0]);
      for (const row of mine.slice(0, 4)) Object.assign(row, { outcome: 'stop', stop: 'not ported: x' });
    }
    const report = judgeBattles(ref, cand, { perms: 999, seed: `c${trial}` });
    assert.equal(report.verdict, 'INCOMPLETE', report.first);
    assert.equal(report.runs.leftOut.ref, 128);
    assert.equal(report.runs.leftOut.cand, 128);
  }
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
