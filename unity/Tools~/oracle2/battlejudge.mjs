// ORACLE-2 (slice O2-3, part A): the judge in mode `other` for battles (D47's level 2). Two sets of per-seed battle outcome rows (battles.mjs:
// the JS and the C#, or one side at two seed sets, or a tree and a changed one) share no random stream past world 0: per fight, the two sides'
// runs are two samples (the test and its permutations take them unpaired), and the question is whether they come from one law. The runs are
// paired only for the coverage (below): what one side loses at a seed, the other loses too.
//
// The measures of a run: `winner` (red, blue or none: a category, so a draw is not half a win), `down.red` and `down.blue` (each side's men
// not up at the end) and `steps` (the steps to the verdict; the steps asked where no side won). Per fight and counted measure, the
// Wilcoxon-Mann-Whitney rank sum of the candidate's runs (mid-ranks for ties), standardised by its exact permutation mean and variance
// (tie-corrected): z. Per fight, the winner: Pearson's X² of the 2 x k table of wins, as Wilson and Hilferty's normal score (sign-free).
// Pooled per measure over the fights (a change the battles share), two ways: Stouffer's sum of the fights' z over the root of their number,
// each fight one vote (a change in one direction everywhere; the counted measures), and sign-free, the sum of the fights' z squared (the
// winner's X²) as Wilson and Hilferty's normal score (a change whose direction differs by fight: red and blue are roles that differ from
// fight to fight, so signed sums can cancel). The null law is made by permutation, not assumed: in each of 9,999 permutations every fight's
// runs are dealt again to the two sides (the sizes kept), within the fight, from the judge's seeded SHA-256 bit stream (judge.mjs bitStream:
// two runs give the same p), and every test taken again. The multiple-comparison control across fights and measures is Westfall and Young's
// single-step maxT, as judge.mjs's B: a test's adjusted p is the share of permutations whose largest size over all tests (|z|; a sign-free
// score as it is) reaches its own. Family-wise alpha 0.01 (judge.mjs ALPHA_B). Under the permutation every test is exact and conditional on
// the margins (the normal scores only put the tests on one scale): no normal law is assumed anywhere.
//
// A test whose values are all equal across both sides (no spread: a level where no man falls) is not judged, and counted (testsNoSpread).
//
// Coverage. Each fight's runs are paired across the sides: by seed where a seed is on both sides (the JS's and the C#'s run at seed s share
// world 0), the rest in seed order (one side at two seed sets: JS 1-24 against JS 25-48). A run that did not reach its end (outcome other than
// `ends`: a stop, an exception, world 0 not made) is left out with its pair's other run, so the two samples stay paired and a stop that goes
// with the outcome (a severTrunk stop where a man is cut in half) cannot take the evidence from one side only; a run with no pair is left out
// too. Every run left out is named with its seed and why (runsLeftOut). A fight with fewer than MIN_RUNS pairs left is not judged, and named.
//
// Verdict: PASS only when no test's adjusted p is under alpha and the coverage is whole (every fight judged, no run left out); INCOMPLETE when
// a fight is not judged or a run is left out, whatever the tests say (a sample cut by stops proves neither a hold nor a change; the tests that
// moved on what was judged are still named); FAIL names each test that moved, on whole coverage. The first line is the verdict, the counts,
// the fights not judged and the runs left out.
//
//   node unity/Tools~/oracle2/battlejudge.mjs REFERENCE.json CANDIDATE.json [--perms 9999] [--seed oracle2-battles] [--json FILE] [--md FILE]
//   (REFERENCE and CANDIDATE: battles.mjs --side files.) Exit 0 PASS, 1 FAIL, 2 INCOMPLETE or a bad run.

import { readFileSync, writeFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { ALPHA_B, BadRun, bitStream } from './judge.mjs';

export const ALPHA = ALPHA_B;
export const MIN_RUNS = 4;

/** The measures of a run, in the report's order: the winner a category (red, blue, none), the others counted (ranked). */
export const MEASURES = [
  { name: 'winner', kind: 'categorical', of: (row) => row.winner ?? 'none' },
  { name: 'down.red', kind: 'rank', of: (row) => row.down[0] },
  { name: 'down.blue', kind: 'rank', of: (row) => row.down[1] },
  { name: 'steps', kind: 'rank', of: (row) => row.ran },
];

/** Mid-ranks (1-based) of `values`: tied values share the mean of the ranks they span. */
export function midRanks(values) {
  const order = values.map((value, index) => index).sort((a, b) => values[a] - values[b]);
  const ranks = new Array(values.length);
  for (let i = 0; i < order.length;) {
    let j = i;
    while (j + 1 < order.length && values[order[j + 1]] === values[order[i]]) j += 1;
    const rank = (i + j) / 2 + 1;
    for (let k = i; k <= j; k += 1) ranks[order[k]] = rank;
    i = j + 1;
  }
  return ranks;
}

/**
 * The rank-sum test's parts for a reference sample `a` and a candidate `b`: the centred ranks (the reference's first), the standard deviation
 * of the candidate's rank sum under the permutation law (tie-corrected), and z (null where every value is the same: no spread).
 */
export function rankSum(a, b) {
  const values = [...a, ...b];
  const n = values.length;
  const ranks = midRanks(values);
  const centred = ranks.map((rank) => rank - (n + 1) / 2);
  const squares = centred.reduce((sum, value) => sum + value * value, 0);
  const variance = n > 1 ? (a.length * b.length * squares) / (n * (n - 1)) : 0;
  if (!(variance > 1e-12)) return { centred, sd: 0, z: null };
  const sd = Math.sqrt(variance);
  let sum = 0;
  for (let i = a.length; i < n; i += 1) sum += centred[i];
  return { centred, sd, z: sum / sd };
}

/** Pearson's X² of the 2 x k table the candidate's category counts make with the totals (n runs, n1 the reference's, n2 the candidate's). */
function pearson(counts, totals, n, n1, n2) {
  let x2 = 0;
  for (let c = 0; c < totals.length; c += 1) {
    const d = counts[c] - (totals[c] * n2) / n;
    x2 += (d * d * n * n) / (totals[c] * n1 * n2);
  }
  return x2;
}

/**
 * The categorical test's parts for a reference sample `a` and a candidate `b` of categories (the winner: red, blue, none): each run's
 * category code (the reference's first), the totals, Pearson's X² on k - 1 degrees and its normal score z (chiScore; null where every run
 * is one category: no spread). A draw is not half a win: 8 draws against 4 red and 4 blue wins is a change.
 */
export function contingency(a, b) {
  const values = [...a, ...b];
  const n = values.length;
  const categories = [...new Set(values)].sort();
  if (categories.length < 2 || !a.length || !b.length) return { codes: null, totals: null, x2: null, df: 0, z: null };
  const codes = Int32Array.from(values, (value) => categories.indexOf(value));
  const totals = categories.map((_, c) => codes.filter((code) => code === c).length);
  const counts = new Array(categories.length).fill(0);
  for (let i = a.length; i < n; i += 1) counts[codes[i]] += 1;
  const x2 = pearson(counts, totals, n, a.length, b.length);
  return { codes, totals, x2, df: categories.length - 1, z: chiScore(x2, categories.length - 1) };
}

/** Uniform whole numbers in [0, n) from a bit stream (rejection: no bias). */
function intsOf(next) {
  return (n) => {
    if (n <= 1) return 0;
    const bits = Math.ceil(Math.log2(n));
    for (;;) {
      let value = 0;
      for (let bit = 0; bit < bits; bit += 1) value = value * 2 + next();
      if (value < n) return value;
    }
  };
}

const mean = (values) => (values.length ? values.reduce((sum, value) => sum + value, 0) / values.length : null);

/** One side's runs of a fight, summed up: runs, winners, the mean down per side, the mean steps, the runs left out (seed, outcome, why). */
function summary(rows, leftOut) {
  const winners = { red: 0, blue: 0, none: 0 };
  for (const row of rows) winners[row.winner ?? 'none'] += 1;
  return {
    runs: rows.length,
    seeds: rows.map((row) => row.seed),
    winners,
    downRed: mean(rows.map((row) => row.down[0])),
    downBlue: mean(rows.map((row) => row.down[1])),
    steps: mean(rows.map((row) => row.ran)),
    leftOut: leftOut.map(({ row, why }) => ({ seed: row.seed, outcome: row.outcome, stop: row.stop ?? null, why })),
  };
}

const ends = (row) => row.outcome === 'ends' && Array.isArray(row.down);
const bySeed = (x, y) => x.seed - y.seed;
const whyNot = (row) => `${row.outcome}${row.stop ? `: ${row.stop}` : ''}`;

/**
 * A fight's runs paired across the sides (by seed where a seed is on both, the rest in seed order) and the pairs kept where both runs reached
 * their end: { a, b } the kept runs (pair i is a[i], b[i]), and each side's runs left out with why.
 */
export function pairRuns(fight, mine, theirs) {
  for (const [side, rows] of [['reference', mine], ['candidate', theirs]]) {
    const seeds = rows.map((row) => row.seed);
    if (new Set(seeds).size !== seeds.length) throw new BadRun(`${fight}: the ${side} has a seed twice`);
  }
  const theirSeeds = new Map(theirs.map((row) => [row.seed, row]));
  const mySeeds = new Set(mine.map((row) => row.seed));
  const pairs = [];
  const restA = [];
  for (const row of [...mine].sort(bySeed)) {
    if (theirSeeds.has(row.seed)) pairs.push([row, theirSeeds.get(row.seed)]);
    else restA.push(row);
  }
  const restB = [...theirs].filter((row) => !mySeeds.has(row.seed)).sort(bySeed);
  const both = Math.min(restA.length, restB.length);
  for (let i = 0; i < both; i += 1) pairs.push([restA[i], restB[i]]);
  const a = [];
  const b = [];
  const outA = [];
  const outB = [];
  for (const [x, y] of pairs) {
    if (ends(x) && ends(y)) {
      a.push(x);
      b.push(y);
      continue;
    }
    outA.push({ row: x, why: ends(x) ? `its pair (the candidate's seed ${y.seed}) ${whyNot(y)}` : whyNot(x) });
    outB.push({ row: y, why: ends(y) ? `its pair (the reference's seed ${x.seed}) ${whyNot(x)}` : whyNot(y) });
  }
  for (const row of restA.slice(both)) outA.push({ row, why: 'no candidate run to pair it with' });
  for (const row of restB.slice(both)) outB.push({ row, why: 'no reference run to pair it with' });
  return { a, b, outA, outB };
}

const fixed = (value, digits = 2) => (value === null || value === undefined ? '-' : Number.isFinite(value) ? value.toFixed(digits) : String(value));

/**
 * Judge the candidate's rows against the reference's (battles.mjs files, or { rows } alike): the report (verdict, first line, per fight and
 * pooled tests, the permutation law's quantiles).
 */
export function judgeBattles(ref, cand, { perms = 9999, seed = 'oracle2-battles', alpha = ALPHA, minRuns = MIN_RUNS } = {}) {
  const fightOrder = [...new Set([...(ref.fights ?? []), ...(cand.fights ?? []), ...ref.rows.map((row) => row.fight), ...cand.rows.map((row) => row.fight)])];
  const fights = [];
  const notJudgedFights = [];
  const leftOut = { ref: 0, cand: 0 };
  const runsLeftOut = [];
  for (const fight of fightOrder) {
    const mine = ref.rows.filter((row) => row.fight === fight);
    const theirs = cand.rows.filter((row) => row.fight === fight);
    const { a, b, outA, outB } = pairRuns(fight, mine, theirs);
    leftOut.ref += outA.length;
    leftOut.cand += outB.length;
    for (const [side, out] of [['reference', outA], ['candidate', outB]]) {
      for (const { row, why } of out) runsLeftOut.push({ fight, side, seed: row.seed, outcome: row.outcome, why });
    }
    const entry = { fight, ref: summary(a, outA), cand: summary(b, outB), a, b, tests: {} };
    if (a.length < minRuns) {
      notJudgedFights.push({ fight, why: `${a.length} pairs of runs reached their end on both sides (fewer than ${minRuns})` });
      entry.notJudged = true;
    }
    fights.push(entry);
  }
  const judgedFights = fights.filter((entry) => !entry.notJudged);
  if (!judgedFights.length) throw new BadRun(`no fight holds ${minRuns} runs on both sides that reached their end`);
  // The tests: per fight and measure (z: the rank sum's; the winner's, its X² as a normal score), then per measure pooled.
  const tests = [];
  let noSpread = 0;
  for (const entry of judgedFights) {
    for (const measure of MEASURES) {
      const a = entry.a.map(measure.of);
      const b = entry.b.map(measure.of);
      const made = measure.kind === 'categorical' ? contingency(a, b) : rankSum(a, b);
      entry.tests[measure.name] = measure.kind === 'categorical' ? { x2: made.x2, df: made.df, z: made.z, p: null } : { z: made.z, p: null };
      if (made.z === null) {
        noSpread += 1;
        continue;
      }
      tests.push({ id: `${entry.fight} | ${measure.name}`, kind: measure.kind, fight: entry.fight, measure: measure.name, ...made, n1: entry.a.length, entry });
    }
  }
  // Pooled per measure, two ways over the same fights: Stouffer's signed sum (a change every fight shares in one direction; the counted
  // measures), and the sign-free sum of the fights' z squared (the winner's: their X², on the sum of their degrees) (a change whose direction
  // differs by fight: red is a role that differs from fight to fight, so a change that helps armoured men lowers down.red where they are red
  // and down.blue where they are blue, and the signed sums cancel). The sign-free sum enters the maxT family as Wilson and Hilferty's normal
  // score of its mean (one-sided: only a large sum is a change), so the family's one null law (the same permutations) controls both.
  const chiOf = (test, z, x2) => (test.kind === 'categorical' ? x2 : z * z);
  const pooled = MEASURES.flatMap((measure) => {
    const parts = tests.filter((test) => test.measure === measure.name);
    if (!parts.length) return [];
    const k = parts.length;
    const q = parts.reduce((sum, test) => sum + chiOf(test, test.z, test.x2), 0);
    const df = parts.reduce((sum, test) => sum + (test.kind === 'categorical' ? test.df : 1), 0);
    const signFree = { id: `sign-free | ${measure.name}`, kind: 'sign-free', measure: measure.name, parts, fights: k, q, df, z: chiScore(q, df) };
    if (measure.kind === 'categorical') return [signFree];
    return [{ id: `pooled | ${measure.name}`, kind: 'stouffer', measure: measure.name, parts, fights: k, z: parts.reduce((sum, test) => sum + test.z, 0) / Math.sqrt(k) }, signFree];
  });
  // A test's size in the family: |z| for the signed tests, the score itself for the sign-free ones (a small sum is no sign of a change).
  const signed = (test) => test.kind === 'stouffer' || test.kind === 'rank';
  const sizeOf = (test, z) => (signed(test) ? Math.abs(z) : z);
  const all = [...pooled, ...tests];
  // The permutation law: each judged fight's runs dealt again (within the fight), every z again, the largest size kept.
  const next = intsOf(bitStream(seed));
  const maxes = new Float64Array(perms);
  const byFight = new Map(judgedFights.map((entry) => [entry.fight, { n: entry.a.length + entry.b.length, n2: entry.b.length, index: Int32Array.from({ length: entry.a.length + entry.b.length }, (_, i) => i), tests: tests.filter((test) => test.fight === entry.fight) }]));
  const zNow = new Map();
  const chiNow = new Map();
  for (let p = 0; p < perms; p += 1) {
    let most = 0;
    for (const deal of byFight.values()) {
      const { n, n2, index } = deal;
      for (let k = 0; k < n2; k += 1) {
        const j = k + next(n - k);
        const swap = index[k];
        index[k] = index[j];
        index[j] = swap;
      }
      for (const test of deal.tests) {
        if (test.kind === 'categorical') {
          const counts = new Array(test.totals.length).fill(0);
          for (let k = 0; k < n2; k += 1) counts[test.codes[index[k]]] += 1;
          const x2 = pearson(counts, test.totals, n, n - n2, n2);
          const score = chiScore(x2, test.df);
          chiNow.set(test, x2);
          if (score > most) most = score;
          continue;
        }
        let sum = 0;
        for (let k = 0; k < n2; k += 1) sum += test.centred[index[k]];
        const z = sum / test.sd;
        zNow.set(test, z);
        chiNow.set(test, z * z);
        if (Math.abs(z) > most) most = Math.abs(z);
      }
    }
    for (const test of pooled) {
      let sum = 0;
      if (test.kind === 'sign-free') {
        for (const part of test.parts) sum += chiNow.get(part);
        const score = chiScore(sum, test.df);
        if (score > most) most = score;
        continue;
      }
      for (const part of test.parts) sum += zNow.get(part);
      const z = sum / Math.sqrt(test.fights);
      if (Math.abs(z) > most) most = Math.abs(z);
    }
    maxes[p] = most;
  }
  const sorted = Float64Array.from(maxes).sort();
  // (a permuted sum can equal the observed one and differ from it in the last bits: the comparison allows for that)
  const adjusted = (size) => {
    let count = 0;
    for (let p = 0; p < perms; p += 1) if (maxes[p] >= size - 1e-9) count += 1;
    return (count + 1) / (perms + 1);
  };
  // The size a test must pass for its adjusted p to be under `level`: p = (count + 1) / (perms + 1) < level when fewer than
  // level x (perms + 1) - 1 permutations reach it, so above sorted[perms - m], m that many (9,999 at 0.01: above sorted[9900]).
  const critical = (level) => {
    const m = Math.ceil(level * (perms + 1) - 1e-9) - 1;
    return m >= 1 ? sorted[perms - m] : null;
  };
  for (const test of all) test.p = adjusted(sizeOf(test, test.z));
  for (const test of tests) test.entry.tests[test.measure].p = test.p;
  const moved = all.filter((test) => test.p < alpha).sort((x, y) => sizeOf(y, y.z) - sizeOf(x, x.z))
    .map((test) => ({ id: test.id, z: test.z, p: test.p, direction: signed(test) ? (test.z > 0 ? 'up' : 'down') : 'either' }));
  const maxT = all.reduce((most, test) => Math.max(most, sizeOf(test, test.z)), 0);
  const whole = !notJudgedFights.length && !runsLeftOut.length;
  const verdict = !whole ? 'INCOMPLETE' : moved.length ? 'FAIL' : 'PASS';
  const runs = (rows) => rows.length;
  const report = {
    mode: 'other',
    verdict,
    alpha,
    perms,
    seed,
    minRuns,
    tests: all.length + noSpread,
    judged: all.length,
    testsNoSpread: noSpread,
    notJudged: notJudgedFights.length,
    maxT,
    p: adjusted(maxT),
    null95: critical(0.05),
    null99: critical(0.01),
    moved,
    pooled: pooled.map(({ id, kind, measure, fights: count, q, df, z, p }) => ({ id, kind, measure, fights: count, ...(kind === 'sign-free' ? { q, df } : {}), z, p })),
    fightsJudged: judgedFights.length,
    fightsNotJudged: notJudgedFights,
    runs: { ref: runs(ref.rows), cand: runs(cand.rows), leftOut },
    runsLeftOut,
    fights: fights.map(({ fight, ref: r, cand: c, tests: t, notJudged }) => ({ fight, ref: r, cand: c, tests: t, notJudged: Boolean(notJudged) })),
    top: [...all].sort((x, y) => sizeOf(y, y.z) - sizeOf(x, x.z)).slice(0, 10).map(({ id, z, p }) => ({ id, z, p })),
  };
  const pooledText = (kind) => report.pooled.filter((test) => test.kind === kind).map((test) => `${test.measure} ${fixed(test.z)}`).join(', ');
  const movedText = moved.length ? `${moved.length} of ${all.length} tests moved: ${moved.slice(0, 6).map((test) => `${test.id} z ${fixed(test.z)} (p ${fixed(test.p, 4)})`).join('; ')}${moved.length > 6 ? '; ...' : ''}` : `no test of ${all.length} moved`;
  report.first = `${verdict}: mode other, ${judgedFights.length} fights judged${notJudgedFights.length ? ` (${notJudgedFights.length} not: ${notJudgedFights.map((entry) => `${entry.fight} (${entry.why.split(' ')[0]} pairs)`).join(', ')})` : ''}, `
    + `${report.runs.ref - leftOut.ref} reference runs against ${report.runs.cand - leftOut.cand} candidate in pairs; `
    + `left out: ${leftOut.ref} reference and ${leftOut.cand} candidate runs${runsLeftOut.length ? ` (${leftOutText(runsLeftOut)})` : ''}; `
    + `${movedText} at family-wise alpha ${alpha} (maxT over ${perms} within-fight permutations: the largest |z| ${fixed(maxT)}, the null's 99% ${fixed(report.null99)}); `
    + `pooled z: ${pooledText('stouffer')}; sign-free (the sum of z^2 as a normal score): ${pooledText('sign-free')}; ${noSpread} tests with no spread not judged`;
  return report;
}

/**
 * Wilson and Hilferty's normal score of a sum `q` of `df` squared z: (q/df)^(1/3) is near normal, mean 1 - 2/(9 df), variance 2/(9 df), when
 * each z is near N(0, 1); so the score is near N(0, 1) under the null, and large when the fights move, whichever way each.
 */
export const chiScore = (q, df) => (Math.cbrt(q / df) - (1 - 2 / (9 * df))) / Math.sqrt(2 / (9 * df));

/** The runs left out, for the verdict line: each run that did not reach its end (its pair's other run goes with it), grouped by why. */
function leftOutText(runsLeftOut) {
  const groups = new Map();
  for (const run of runsLeftOut) {
    if (run.why.startsWith('its pair')) continue;
    const key = `${run.side} ${run.why.slice(0, 90)}`;
    if (!groups.has(key)) groups.set(key, new Map());
    const fights = groups.get(key);
    if (!fights.has(run.fight)) fights.set(run.fight, []);
    fights.get(run.fight).push(run.seed);
  }
  return [...groups].map(([key, fights]) => `${key} at ${[...fights].map(([fight, seeds]) => `${fight}@${seeds.join(',')}`).join(' ')}`).join('; ');
}

/** The report as text: the verdict line first. */
export function reportLines(report) {
  const lines = [report.first, ''];
  lines.push(`Per fight: the reference's runs against the candidate's (mean down red/blue, wins red/blue/none, mean steps); z of each counted measure (+: the candidate's higher), the winner's X² as a normal score (sign-free), adjusted p.`, '');
  lines.push('| fight | ref runs | cand runs | ref down r/b | cand down r/b | ref wins r/b/- | cand wins r/b/- | ref steps | cand steps | z winner | z down.red | z down.blue | z steps | least p |');
  lines.push('|---|---:|---:|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|');
  for (const entry of report.fights) {
    const { ref: r, cand: c, tests } = entry;
    const z = (name) => (entry.notJudged ? 'n/j' : tests[name]?.z === null || tests[name]?.z === undefined ? '-' : fixed(tests[name].z));
    const least = Object.values(tests).filter((test) => test.p !== null).reduce((most, test) => Math.min(most, test.p), 1);
    const wins = (side) => `${side.winners.red}/${side.winners.blue}/${side.winners.none}`;
    lines.push(`| ${entry.fight} | ${r.runs}${r.leftOut.length ? ` (+${r.leftOut.length})` : ''} | ${c.runs}${c.leftOut.length ? ` (+${c.leftOut.length})` : ''} | ${fixed(r.downRed, 1)}/${fixed(r.downBlue, 1)} | ${fixed(c.downRed, 1)}/${fixed(c.downBlue, 1)} | ${wins(r)} | ${wins(c)} | ${fixed(r.steps, 0)} | ${fixed(c.steps, 0)} | ${z('winner')} | ${z('down.red')} | ${z('down.blue')} | ${z('steps')} | ${entry.notJudged ? '-' : fixed(least, 4)} |`);
  }
  const pooledOf = (kind) => report.pooled.filter((test) => test.kind === kind);
  lines.push('', `Pooled (Stouffer over the fights judged): ${pooledOf('stouffer').map((test) => `${test.measure} z ${fixed(test.z)} over ${test.fights} fights, p ${fixed(test.p, 4)}`).join('; ')}.`);
  lines.push('', `Pooled sign-free (the sum of the fights' z^2, as Wilson and Hilferty's normal score): ${pooledOf('sign-free').map((test) => `${test.measure} sum ${fixed(test.q)} over ${test.df} fights, score ${fixed(test.z)}, p ${fixed(test.p, 4)}`).join('; ')}.`);
  lines.push('', `The largest |z| of all tests ${fixed(report.maxT)} (p ${fixed(report.p, 4)}); the permutation law of the largest |z|: 95% ${fixed(report.null95)}, 99% ${fixed(report.null99)}.`);
  lines.push('', 'The tests furthest out:', '');
  for (const test of report.top) lines.push(`- ${test.id}: z ${fixed(test.z)}, adjusted p ${fixed(test.p, 4)}`);
  if (report.runsLeftOut.length) {
    lines.push('', `Runs left out (not at their end, or paired with one that is not): ${report.runsLeftOut.length}`, '');
    for (const run of report.runsLeftOut) lines.push(`- ${run.fight}@${run.seed} (${run.side}): ${run.why.slice(0, 200)}`);
  }
  for (const entry of report.fightsNotJudged) lines.push(`- not judged: ${entry.fight}: ${entry.why}`);
  return lines;
}

/** The exit code of a verdict: 0 PASS, 1 FAIL, 2 INCOMPLETE (and a bad run). */
export const exitCodeOf = (verdict) => ({ PASS: 0, FAIL: 1 }[verdict] ?? 2);

const argument = (name, fallback) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : fallback;
};

async function main() {
  const valued = new Set(['--perms', '--seed', '--json', '--md']);
  const files = process.argv.slice(2).filter((arg, index, all) => !arg.startsWith('--') && !valued.has(all[index - 1]));
  if (files.length !== 2) {
    console.error('usage: node unity/Tools~/oracle2/battlejudge.mjs REFERENCE.json CANDIDATE.json [--perms 9999] [--seed S] [--json FILE] [--md FILE]');
    process.exitCode = 2;
    return;
  }
  try {
    const read = (file) => JSON.parse(readFileSync(resolve(file), 'utf8'));
    const report = judgeBattles(read(files[0]), read(files[1]), { perms: Number(argument('--perms', 9999)), seed: argument('--seed', 'oracle2-battles') });
    report.reference = files[0];
    report.candidate = files[1];
    const lines = reportLines(report);
    console.log(lines.join('\n'));
    if (argument('--json')) writeFileSync(resolve(argument('--json')), `${JSON.stringify(report, null, 1)}\n`);
    if (argument('--md')) writeFileSync(resolve(argument('--md')), `${lines.join('\n')}\n`);
    process.exitCode = exitCodeOf(report.verdict);
  } catch (error) {
    if (!(error instanceof BadRun)) throw error;
    console.log(`BAD RUN: ${error.message}`);
    process.exitCode = 2;
  }
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) await main();
