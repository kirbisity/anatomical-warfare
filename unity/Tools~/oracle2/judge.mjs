// ORACLE-2 (slice O2-1): the judge. A candidate ledger against a reference ledger (ledger.mjs), by the ORACLE-2 design's section 3:
//
// Mode `same` (the two share the random stream: the port against the JS, a fix against its predecessor, a table scaled):
//   1. Identity: every job's ledger equal, entry for entry and number for number: EQUAL (gate PASS). No statistics, no false alarm.
//   2. A, per differing job: the first differing hash (whole second), the first differing event (the "entry"), the first differing move, and
//      (from the dense pass, --dense-ref and --dense-cand) the first differing step and what was going on in it. Sites: a site is an event kind
//      and one of its numeric fields that differs at the entry (landed: pointGoes); a job is in every site its entry moves. For each site of 6
//      or more jobs, a sign test on the field's change (two-sided, alpha 0.001, Bonferroni over those sites), with the median relative size
//      ((candidate - reference) / |reference|, the change itself where the reference is 0). A1: per event kind, the share of differing jobs that
//      hold it before their first difference, beside the share of identical jobs that hold it at all. A2: the first differing steps' labels
//      against every step's (the reference's moves and flags).
//   3. B on all jobs: the readings (readings.mjs) paired job by job, a studentised mean of the differences per (stratum, reading), the signs of
//      whole jobs flipped at random 9,999 times (a seeded SHA-256 stream, so two runs give the same p), the largest |t| over all tests taken in
//      each flip (Westfall and Young's maxT): family-wise alpha 0.01. A test with fewer than 8 non-zero differences is not judged, and counted.
//   4. Gate: PASS only when every differing job's first difference is covered by a declared deviation row (--rows DIR), every site that moved
//      one way is named in a row with its direction and its median size inside the row's range, and every reading B finds moved is in a row's
//      list. With no row, any difference fails.
//   The mode is checked, not believed: if more than half the jobs differ in their first second the two share no stream (exit 2).
// Mode `other` (no shared stream: other seeds, RACE 2): A does not apply; B runs (jobs paired by cell and seed rank) and is reported; the
// verdict is NOT JUDGED until C (the bench, slice O2-3) exists and its mutation matrix is green.
//
// A deviation row (unity/oracle2/deviations/<row>.json, the design's section 6): { row, covers: [predicate], sites: [{ kind, field, direction:
// up|down|any, size: [lo, hi] }], readings: [name or 'stratum | name'] }. A predicate holds when all its conditions hold: state (a man in that
// state as the first differing step began), flag (punch, jump, stagger, crawling, clinch, pin, rise), event (an event of that kind written in
// that step, either side), phase (think or step), entryKind (the first differing event's kind, either side's), entryField (a field that differs in
// that event), entryWithin (the entry is the same kind at the same time, no word changed and every number in it moved by at most this relative
// size), any (true: every job; flagged as too wide). A row may also carry `orc: ["fight@step", ...]`, the recorded ORC steps it moves
// (OrcTests.EveryRecordedStepIsEqualOrStoppedByAPlaceholder reads it; this judge does not).
//
//   node unity/Tools~/oracle2/judge.mjs REFERENCE CANDIDATE --mode same|other [--rows DIR] [--dense-ref FILE --dense-cand FILE] [--json FILE]
//        [--md FILE] [--perms 9999] [--seed oracle2] [--plan-only]
//   (--plan-only: identity and the dense plan only, written to --json as `densePlan`: the `id@second` list for ledger.mjs --dense.)
// The first line of the report is the verdict and the counts. Exit 0 PASS or EQUAL, 1 FAIL, 2 a bad run, 3 NOT JUDGED (mode other: neither a
// pass nor the candidate's fail).

import { createHash } from 'node:crypto';
import { readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { canonical, cellOf, readLedger, REPO } from './ledger.mjs';
import { eachStep, labelsOf, READING_NAMES, readingsOf, setWoundKinds, STEP_LABELS, strataOf } from './readings.mjs';

export const ALPHA_B = 0.01;
export const ALPHA_SIGN = 0.001;
export const SITE_MIN = 6;
export const NONZERO_MIN = 8;

export class BadRun extends Error {}

// ---- Small statistics --------------------------------------------------------------------------------------------------------------------

/** Two-sided sign test: P(a split at least as uneven as plus:minus) under a fair coin. */
export function signTestP(plus, minus) {
  const total = plus + minus;
  if (!total) return 1;
  const low = Math.min(plus, minus);
  // log C(total, k) built up step by step; the tail summed in log space.
  let logC = 0;
  let logSum = -Infinity;
  const ln2 = Math.log(2);
  for (let k = 0; k <= low; k += 1) {
    if (k > 0) logC += Math.log(total - k + 1) - Math.log(k);
    const term = logC - total * ln2;
    logSum = logSum === -Infinity ? term : Math.max(logSum, term) + Math.log1p(Math.exp(-Math.abs(logSum - term)));
  }
  return Math.min(1, 2 * Math.exp(logSum));
}

/** A seeded stream of random bits: SHA-256 of `seed:counter`, 256 bits a block (no home-made generator). */
export function bitStream(seed) {
  let counter = 0;
  let block = null;
  let bit = 256;
  return () => {
    if (bit === 256) {
      block = createHash('sha256').update(`${seed}:${counter}`).digest();
      counter += 1;
      bit = 0;
    }
    const value = (block[bit >> 3] >> (bit & 7)) & 1;
    bit += 1;
    return value;
  };
}

const median = (values) => {
  if (!values.length) return null;
  const sorted = [...values].sort((a, b) => a - b);
  const middle = sorted.length >> 1;
  return sorted.length % 2 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
};

/** The studentised mean of n paired differences with sum S and sum of squares SS (SS is the same under any flip of signs). */
function studentT(n, sum, squares) {
  if (n < 2 || squares === 0) return 0;
  const variance = (squares - (sum * sum) / n) / (n - 1);
  if (variance <= squares * 1e-14) return sum === 0 ? 0 : Math.sign(sum) * Infinity;
  return sum / n / Math.sqrt(variance / n);
}

/**
 * B: the paired sign-flip maxT. `pairs`: [{ strata: [names], d: { reading: number | null } }]. Returns { tests, judged, notJudged, maxT, p,
 * moved (tests with adjusted p under alpha), null95, null99, top }.
 */
export function bTest(pairs, readingNames, { perms = 9999, seed = 'oracle2', alpha = ALPHA_B, minNonZero = NONZERO_MIN } = {}) {
  const tests = new Map();
  pairs.forEach((pair, index) => {
    for (const stratum of pair.strata) {
      for (const reading of readingNames) {
        const d = pair.d[reading];
        if (d === null || d === undefined) continue;
        const id = `${stratum} | ${reading}`;
        let test = tests.get(id);
        if (!test) {
          test = { id, stratum, reading, n: 0, sum: 0, squares: 0, index: [], value: [] };
          tests.set(id, test);
        }
        test.n += 1;
        if (d !== 0) {
          test.sum += d;
          test.squares += d * d;
          test.index.push(index);
          test.value.push(d);
        }
      }
    }
  });
  const all = [...tests.values()];
  const judged = all.filter((test) => test.index.length >= minNonZero);
  for (const test of judged) test.t = studentT(test.n, test.sum, test.squares);
  const observed = judged.reduce((most, test) => Math.max(most, Math.abs(test.t)), 0);
  const next = bitStream(seed);
  const signs = new Int8Array(pairs.length);
  const maxes = new Float64Array(perms);
  let atLeast = 0;
  const packed = judged.map((test) => ({ test, index: Int32Array.from(test.index), value: Float64Array.from(test.value) }));
  for (let p = 0; p < perms; p += 1) {
    for (let j = 0; j < signs.length; j += 1) signs[j] = next() ? 1 : -1;
    let most = 0;
    for (const { test, index, value } of packed) {
      let sum = 0;
      for (let k = 0; k < index.length; k += 1) sum += signs[index[k]] * value[k];
      const t = Math.abs(studentT(test.n, sum, test.squares));
      if (t > most) most = t;
    }
    maxes[p] = most;
    if (most >= observed) atLeast += 1;
  }
  const sortedMaxes = Float64Array.from(maxes).sort();
  // Each test's adjusted p (single-step maxT): the share of flips whose largest |t| reaches its own.
  for (const test of judged) {
    let count = 0;
    const size = Math.abs(test.t);
    for (let p = 0; p < perms; p += 1) if (maxes[p] >= size) count += 1;
    test.p = (count + 1) / (perms + 1);
    test.mean = test.sum / test.n;
  }
  const p = judged.length ? (atLeast + 1) / (perms + 1) : 1;
  const top = [...judged].sort((a, b) => Math.abs(b.t) - Math.abs(a.t)).slice(0, 8).map(({ id, t, p: adjusted, mean, n, index }) => ({ id, t, p: adjusted, mean, n, nonZero: index.length }));
  return {
    tests: all.length,
    judged: judged.length,
    notJudged: all.length - judged.length,
    perms,
    seed,
    maxT: observed,
    p,
    pass: !(p < alpha),
    moved: judged.filter((test) => test.p < alpha).map(({ id, stratum, reading, t, p: adjusted, mean, n }) => ({ id, stratum, reading, t, p: adjusted, mean, n })),
    null95: perms ? sortedMaxes[Math.floor(perms * 0.95)] : null,
    null99: perms ? sortedMaxes[Math.floor(perms * 0.99)] : null,
    top,
  };
}

// ---- A: where two fights part ------------------------------------------------------------------------------------------------------------

/** An event's fields that name a man (an id, not a quantity): a change of them is a word's change, never a site's number. */
const WHO = new Set(['attacker', 'defender', 'fighter', 'other', 'target', 'hiltOf']);
const isNumberArray = (value) => Array.isArray(value) && value.length > 0 && value.every((item) => typeof item === 'number');
const relative = (from, to) => (to - from) / (Math.abs(from) || 1);

/** The fields of two events of one kind that differ: numeric ({ field, rel }), vectors ({ field, rel: norm }) and others (names). */
export function fieldsDiffering(x, y) {
  const numeric = [];
  const vectors = [];
  const other = [];
  for (const field of [...new Set([...Object.keys(x), ...Object.keys(y)])].sort()) {
    const a = x[field];
    const b = y[field];
    if (canonical(a) === canonical(b)) continue;
    if (typeof a === 'number' && typeof b === 'number' && !WHO.has(field)) numeric.push({ field, rel: relative(a, b) });
    else if (isNumberArray(a) && isNumberArray(b) && a.length === b.length) {
      let difference = 0;
      let size = 0;
      for (let i = 0; i < a.length; i += 1) {
        difference += (b[i] - a[i]) ** 2;
        size += a[i] ** 2;
      }
      vectors.push({ field, rel: Math.sqrt(difference) / (Math.sqrt(size) || 1) });
    } else other.push(field);
  }
  return { numeric, vectors, other };
}

/** The first index at which two lists differ (by canonical JSON), or -1; a list ending first differs there. */
function firstDifference(a, b) {
  const n = Math.min(a.length, b.length);
  for (let i = 0; i < n; i += 1) if (canonical(a[i]) !== canonical(b[i])) return i;
  return a.length === b.length ? -1 : n;
}

/** The chain of hashes a job keeps: before the first step, after each advance, at the end. */
const chainOf = (record) => [record.hash0, ...(record.hashes ?? []), record.hashEnd];

/** The advance (the dense pass's `from`) in which hash k of the chain was first written differently. */
function callOfHash(job, k) {
  if (job.type === 'staff') return k <= 1 ? 0 : 1;
  return Math.max(0, k - 1);
}

/** The advance holding step s (0-based): a duel's whole seconds of 60 steps; the staff smash's 0.3 s settled (18 steps), then the watch. */
const callOfStep = (job, s) => (job.type === 'staff' ? (s < 18 ? 0 : 1) : Math.floor(s / 60));

/** A differing job, read: the first differing hash, entry, move, flag and (dense) step. */
function readDifference(id, ref, cand, denseRef, denseCand) {
  const job = ref.job;
  const a = chainOf(ref);
  const b = chainOf(cand);
  let hashAt = -1;
  for (let k = 0; k < Math.max(a.length, b.length); k += 1) if (a[k] !== b[k]) { hashAt = k; break; }
  const at = firstDifference(ref.events, cand.events);
  const x = at >= 0 ? ref.events[at] : undefined;
  const y = at >= 0 ? cand.events[at] : undefined;
  let entry = null;
  if (at >= 0) {
    if (x && y && x.kind === y.kind) entry = { at, kind: x.kind, time: x.time, ...fieldsDiffering(x, y) };
    else if (x && y) entry = { at, kind: x.kind, other: y.kind, time: Math.min(x.time, y.time), sequence: true };
    else entry = { at, kind: (x ?? y).kind, time: (x ?? y).time, ends: x ? 'candidate' : 'reference' };
  }
  const moveAt = firstDifference(ref.moves ?? [], cand.moves ?? []);
  const move = moveAt >= 0 ? { at: moveAt, ref: ref.moves[moveAt] ?? null, cand: cand.moves[moveAt] ?? null } : null;
  // The advance to look into, step by step: from the hashes, else from the entry's time.
  let call = null;
  if (hashAt >= 0 && hashAt < a.length - 1) call = callOfHash(job, hashAt);
  // (An event is stamped with the time its step began, so its step is round(time * 60); a move is sampled after its step, `step` counting it.)
  else if (entry) call = callOfStep(job, Math.round(entry.time * 60));
  else if (move) call = callOfStep(job, Math.max(0, (move.ref ?? move.cand).step - 1));
  let step = null;
  const r = denseRef?.get(id);
  const c = denseCand?.get(id);
  if (r && c && r.from === c.from) {
    const n = Math.min(r.steps.length, c.steps.length);
    for (let i = 0; i < n; i += 1) {
      const p = r.steps[i];
      const q = c.steps[i];
      const phase = p.hashThink !== q.hashThink ? 'think' : p.hash !== q.hash ? 'step' : canonical(p.events) !== canonical(q.events) ? 'events' : null;
      if (!phase) continue;
      step = { i: p.i, t: p.t, phase, men: p.men, events: [...new Set([...p.events, ...q.events].map((event) => event.kind))] };
      break;
    }
    if (!step) step = { notFound: true, from: r.from };
  }
  return { id, job, hashAt, call, entry, move, step };
}

/** The site groups and the sites: a site is (kind, numeric field) at the first differing entry. */
function sitesOf(differences) {
  const groups = new Map();
  const sites = new Map();
  for (const difference of differences) {
    const { entry, move } = difference;
    let label;
    if (entry?.sequence) label = `sequence: ${entry.kind} -> ${entry.other}`;
    else if (entry?.ends) label = `events end: ${entry.kind} in the ${entry.ends === 'candidate' ? 'reference' : 'candidate'} only`;
    else if (entry) {
      const fields = [...entry.numeric.map((item) => item.field), ...entry.vectors.map((item) => `${item.field}[]`), ...entry.other.map((item) => `${item}*`)];
      label = `${entry.kind}: ${fields.join(',')}`;
      for (const { field, rel } of entry.numeric) {
        const key = `${entry.kind}: ${field}`;
        const site = sites.get(key) ?? { site: key, kind: entry.kind, field, jobs: [], rel: [] };
        sites.set(key, site);
        site.jobs.push(difference.id);
        site.rel.push(rel);
      }
    } else if (move) {
      const { ref, cand } = move;
      if (ref && cand && ref.fighter === cand.fighter && ref.from === cand.from && ref.to === cand.to) {
        label = `moves: ${ref.from}->${ref.to}: t`;
        const key = `moves ${ref.from}->${ref.to}: t`;
        const site = sites.get(key) ?? { site: key, kind: `moves ${ref.from}->${ref.to}`, field: 't', jobs: [], rel: [] };
        sites.set(key, site);
        site.jobs.push(difference.id);
        site.rel.push(cand.t - ref.t);
      } else label = `moves: ${ref ? `${ref.from}->${ref.to}` : 'none'} against ${cand ? `${cand.from}->${cand.to}` : 'none'}`;
    } else label = '(the hashes, the end or the out only)';
    difference.group = label;
    groups.set(label, (groups.get(label) ?? 0) + 1);
  }
  const tested = [...sites.values()].filter((site) => site.jobs.length >= SITE_MIN);
  const threshold = ALPHA_SIGN / Math.max(1, tested.length);
  const list = [...sites.values()].map((site) => {
    const plus = site.rel.filter((value) => value > 0).length;
    const minus = site.rel.filter((value) => value < 0).length;
    const isTested = site.jobs.length >= SITE_MIN;
    const p = isTested ? signTestP(plus, minus) : null;
    const oneWay = isTested && p < threshold;
    return { site: site.site, kind: site.kind, field: site.field, jobs: site.jobs.length, plus, minus, p, tested: isTested, oneWay, direction: plus > minus ? 'up' : minus > plus ? 'down' : 'none', medianRel: median(site.rel), minRel: Math.min(...site.rel), maxRel: Math.max(...site.rel), jobIds: site.jobs };
  }).sort((a, b) => b.jobs - a.jobs || a.site.localeCompare(b.site));
  return { groups: [...groups.entries()].sort((a, b) => b[1] - a[1]), sites: list, threshold, tested: tested.length };
}

/** A1: per event kind (and per state change), the share of differing jobs holding it before their first difference, beside the identical jobs'. */
function a1Of(differences, identical, refOf) {
  const before = new Map();
  const anywhere = new Map();
  const add = (map, key) => map.set(key, (map.get(key) ?? 0) + 1);
  for (const difference of differences) {
    const record = refOf(difference.id);
    const at = difference.entry ? difference.entry.at : record.events.length;
    const until = difference.step?.t ?? difference.entry?.time ?? Infinity;
    const kinds = new Set(record.events.slice(0, at).map((event) => event.kind));
    for (const move of record.moves ?? []) if (move.t < until) kinds.add(`state ${move.from}->${move.to}`);
    for (const kind of kinds) add(before, kind);
  }
  for (const id of identical) {
    const record = refOf(id);
    const kinds = new Set(record.events.map((event) => event.kind));
    for (const move of record.moves ?? []) kinds.add(`state ${move.from}->${move.to}`);
    for (const kind of kinds) add(anywhere, kind);
  }
  const kinds = [...new Set([...before.keys(), ...anywhere.keys()])];
  return kinds.map((kind) => ({
    kind,
    differing: differences.length ? (before.get(kind) ?? 0) / differences.length : null,
    identical: identical.length ? (anywhere.get(kind) ?? 0) / identical.length : null,
  })).sort((a, b) => (b.differing ?? 0) - (b.identical ?? 0) - ((a.differing ?? 0) - (a.identical ?? 0)) || a.kind.localeCompare(b.kind));
}

/** A2: the labels of the first differing steps against every step of the reference's paired jobs; the state ledger's first difference. */
function a2Of(differences, refRecords) {
  const all = {};
  let steps = 0;
  for (const record of refRecords) {
    eachStep(record, (step, men) => {
      steps += 1;
      for (const label of labelsOf(men)) all[label] = (all[label] ?? 0) + 1;
    });
  }
  const withStep = differences.filter((difference) => difference.step && !difference.step.notFound);
  const at = {};
  for (const difference of withStep) for (const label of labelsOf(difference.step.men)) at[label] = (at[label] ?? 0) + 1;
  const labels = Object.keys(STEP_LABELS).map((label) => ({
    label,
    name: STEP_LABELS[label],
    atFirst: withStep.length ? (at[label] ?? 0) / withStep.length : null,
    allSteps: steps ? (all[label] ?? 0) / steps : null,
  }));
  const phases = {};
  for (const difference of withStep) phases[difference.step.phase] = (phases[difference.step.phase] ?? 0) + 1;
  const moves = new Map();
  for (const difference of differences) {
    const { move } = difference;
    if (!move) continue;
    const { ref, cand } = move;
    const same = ref && cand && ref.fighter === cand.fighter && ref.from === cand.from && ref.to === cand.to;
    const key = same ? `${ref.from}->${ref.to} at another time` : `${ref ? `${ref.from}->${ref.to}` : 'none'} against ${cand ? `${cand.from}->${cand.to}` : 'none'}`;
    const entry = moves.get(key) ?? { key, n: 0, later: 0, sooner: 0, shifts: [] };
    moves.set(key, entry);
    entry.n += 1;
    if (same) {
      const shift = cand.t - ref.t;
      entry.shifts.push(shift);
      if (shift > 0) entry.later += 1;
      if (shift < 0) entry.sooner += 1;
    }
  }
  return {
    withStep: withStep.length,
    notFound: differences.filter((difference) => difference.step?.notFound).length,
    noDense: differences.filter((difference) => !difference.step).length,
    steps,
    labels,
    phases,
    moves: [...moves.values()].map((entry) => ({ ...entry, median: median(entry.shifts), shifts: undefined })).sort((a, b) => b.n - a.n),
  };
}

// ---- Rows --------------------------------------------------------------------------------------------------------------------------------

export function loadRows(dir) {
  if (!dir) return [];
  return readdirSync(dir).filter((name) => name.endsWith('.json')).sort().map((name) => ({ file: name, ...JSON.parse(readFileSync(join(dir, name), 'utf8')) }));
}

const asList = (value) => (Array.isArray(value) ? value : [value]);

/** Does a cover predicate hold for a differing job? */
export function predicateHolds(predicate, difference) {
  const { step, entry } = difference;
  if (predicate.any === true) return true;
  const conditions = Object.keys(predicate).filter((key) => key !== 'note');
  if (!conditions.length) return false;
  for (const key of conditions) {
    const wanted = predicate[key];
    if (key === 'state') {
      if (!step || step.notFound || !step.men.some((man) => asList(wanted).includes(man.state))) return false;
    } else if (key === 'flag') {
      if (!step || step.notFound || !step.men.some((man) => asList(wanted).some((flag) => Boolean(man[flag])))) return false;
    } else if (key === 'event') {
      if (!step || step.notFound || !step.events.some((kind) => asList(wanted).includes(kind))) return false;
    } else if (key === 'phase') {
      if (!step || step.notFound || !asList(wanted).includes(step.phase)) return false;
    } else if (key === 'entryKind') {
      if (!entry || !(asList(wanted).includes(entry.kind) || (entry.other && asList(wanted).includes(entry.other)))) return false;
    } else if (key === 'entryField') {
      if (!entry || entry.sequence || entry.ends) return false;
      const fields = [...entry.numeric.map((item) => item.field), ...entry.vectors.map((item) => item.field), ...entry.other];
      if (!fields.some((field) => asList(wanted).includes(field))) return false;
    } else if (key === 'entryWithin') {
      if (!entry || entry.sequence || entry.ends || entry.other.length || entry.numeric.some((item) => item.field === 'time')) return false;
      if (entry.numeric.some((item) => Math.abs(item.rel) > wanted) || entry.vectors.some((item) => item.rel > wanted)) return false;
    } else return false; // an unknown condition never holds
  }
  return true;
}

/** How wide a row is, and whether it must go to the owner (a cover of any step, a site with no range). */
export function rowWidth(row) {
  const covers = row.covers ?? [];
  const sites = row.sites ?? [];
  const flags = [];
  if (covers.some((predicate) => predicate.any === true)) flags.push('a cover of any step');
  if (sites.some((site) => !Array.isArray(site.size) || site.size.length !== 2)) flags.push('a site with no size range');
  if (sites.some((site) => site.kind === '*' && site.field === '*' && Array.isArray(site.size) && Math.max(Math.abs(site.size[0]), Math.abs(site.size[1])) > 1e-6)) flags.push('any site, past the 1e-6 a row may state without the owner');
  if ((row.readings ?? []).includes('*')) flags.push('any reading');
  return { row: row.row ?? row.file, covers: covers.length, sites: sites.length, readings: (row.readings ?? []).length, flags };
}

function siteDeclared(site, rows) {
  return rows.some((row) => (row.sites ?? []).some((declared) => (declared.kind === '*' || declared.kind === site.kind)
    && (declared.field === '*' || declared.field === site.field)
    && (!declared.direction || declared.direction === 'any' || declared.direction === site.direction)
    && Array.isArray(declared.size) && site.medianRel >= declared.size[0] && site.medianRel <= declared.size[1]));
}

const readingDeclared = (moved, rows) => rows.some((row) => (row.readings ?? []).some((name) => name === '*' || name === moved.reading || name === moved.id));

// ---- The judge ---------------------------------------------------------------------------------------------------------------------------

/** Pairs: mode same by id (every candidate job must be in the reference); mode other by cell and seed rank. */
function pair(ref, cand, mode) {
  const pairs = [];
  if (mode === 'same') {
    for (const [id, theirs] of cand.jobs) {
      const ours = ref.jobs.get(id);
      if (!ours) throw new BadRun(`the reference holds no job ${id}`);
      pairs.push({ id, ref: ours, cand: theirs });
    }
    return { pairs, refOnly: ref.jobs.size - pairs.length, candOnly: 0 };
  }
  const byCell = (ledger) => {
    const cells = new Map();
    for (const entry of ledger.jobs.values()) {
      const cell = cellOf(entry.record.job);
      if (!cells.has(cell)) cells.set(cell, []);
      cells.get(cell).push(entry);
    }
    for (const list of cells.values()) list.sort((a, b) => a.record.job.seed - b.record.job.seed);
    return cells;
  };
  const ours = byCell(ref);
  const theirs = byCell(cand);
  for (const [cell, list] of theirs) {
    const mine = ours.get(cell) ?? [];
    for (let k = 0; k < Math.min(mine.length, list.length); k += 1) pairs.push({ id: `${cell} #${k + 1}`, ref: mine[k], cand: list[k] });
  }
  return { pairs, refOnly: ref.jobs.size - pairs.length, candOnly: cand.jobs.size - pairs.length };
}

/** Per reading, the jobs whose paired difference is not zero. */
function reachOfReadings(pairs, made) {
  const counts = {};
  for (const { d } of made()) for (const name of READING_NAMES) if (d[name] !== null && d[name] !== 0) counts[name] = (counts[name] ?? 0) + 1;
  return counts;
}

const fixed = (value, digits = 3) => (value === null || value === undefined ? '-' : Number.isFinite(value) ? (Math.abs(value) >= 1e-3 || value === 0 ? value.toFixed(digits) : value.toExponential(2)) : String(value));
const percent = (value) => (value === null || value === undefined ? '-' : `${(100 * value).toFixed(1)}%`);

/** Judge a candidate ledger against a reference: the report object (verdict, counts, A, B, rows, gate) and its text lines. */
export function judge(ref, cand, { mode, rows = [], denseRef = null, denseCand = null, perms = 9999, seed = 'oracle2', planOnly = false }) {
  if (mode !== 'same' && mode !== 'other') throw new BadRun(`--mode same|other, not ${mode}`);
  const { pairs, refOnly, candOnly } = pair(ref, cand, mode);
  if (!pairs.length) throw new BadRun('no job is in both ledgers');
  const report = { mode, pairs: pairs.length, refOnly, candOnly, rows: rows.map(rowWidth) };
  const bPairs = () => pairs.map(({ ref: ours, cand: theirs }) => {
    const a = readingsOf(ours.record);
    const b = readingsOf(theirs.record);
    const d = {};
    for (const name of READING_NAMES) d[name] = a[name] === null || b[name] === null ? null : b[name] - a[name];
    return { strata: strataOf(ours.record.job), d };
  });
  if (mode === 'other') {
    const differencesB = bPairs();
    const b = bTest(differencesB, READING_NAMES, { perms, seed });
    report.reach = { readings: reachOfReadings(pairs, () => differencesB) };
    Object.assign(report, { verdict: 'NOT JUDGED', b, a: 'A does not apply: the two share no random stream' });
    report.first = `NOT JUDGED: mode other, ${pairs.length} jobs paired by cell and seed rank (C, the bench, is slice O2-3's; until its mutation matrix is green no verdict is given); B ${b.pass ? 'passes' : 'FAILS'}: p ${fixed(b.p, 4)}, max|t| ${fixed(b.maxT, 2)}, ${b.judged} tests judged, ${b.notJudged} not (fewer than ${NONZERO_MIN} non-zero differences)`;
    return report;
  }
  // 1. Identity.
  const differing = [];
  const identical = [];
  for (const entry of pairs) {
    const same = entry.ref.text === entry.cand.text || canonical(entry.ref.record) === canonical(entry.cand.record);
    (same ? identical : differing).push(entry);
  }
  report.identical = identical.length;
  report.differing = differing.length;
  if (!differing.length) {
    report.verdict = 'EQUAL';
    report.first = `EQUAL: ${pairs.length} of ${pairs.length} jobs identical, entry for entry and number for number${refOnly ? ` (${refOnly} reference jobs not in the candidate)` : ''}`;
    return report;
  }
  // The mode, checked: two ledgers that part in the first second of most jobs share no stream.
  const early = differing.filter(({ ref: ours, cand: theirs }) => ours.record.hash0 !== theirs.record.hash0 || (ours.record.hashes?.[0] ?? null) !== (theirs.record.hashes?.[0] ?? null)).length;
  report.differInFirstSecond = early;
  if (early > pairs.length / 2) throw new BadRun(`mode same, but ${early} of ${pairs.length} jobs differ in their first second: the two share no random stream (use --mode other)`);
  // 2. A.
  const differences = differing.map(({ id, ref: ours, cand: theirs }) => readDifference(id, ours.record, theirs.record, denseRef, denseCand));
  report.densePlan = differences.filter((difference) => difference.call !== null).map((difference) => `${difference.id}@${difference.call}`);
  if (planOnly) {
    report.verdict = 'PLAN';
    report.first = `PLAN: ${differing.length} of ${pairs.length} jobs differ; the dense pass needs ${report.densePlan.length}`;
    return report;
  }
  const { groups, sites, threshold, tested } = sitesOf(differences);
  report.groups = groups;
  report.sites = sites;
  report.signThreshold = threshold;
  report.sitesTested = tested;
  const refRecord = new Map(pairs.map(({ id, ref: ours }) => [id, ours.record]));
  report.a1 = a1Of(differences, identical.map(({ id }) => id), (id) => refRecord.get(id));
  report.a2 = a2Of(differences, pairs.map(({ ref: ours }) => ours.record));
  // 3. B.
  const differencesB = bPairs();
  report.b = bTest(differencesB, READING_NAMES, { perms, seed });
  // What the change reached: per event kind, the jobs whose count of it differs; per reading, the jobs whose value differs.
  const kinds = {};
  for (const { ref: ours, cand: theirs } of differing) {
    const count = (events) => events.reduce((map, event) => map.set(event.kind, (map.get(event.kind) ?? 0) + 1), new Map());
    const a = count(ours.record.events);
    const b = count(theirs.record.events);
    for (const kind of new Set([...a.keys(), ...b.keys()])) if (a.get(kind) !== b.get(kind)) kinds[kind] = (kinds[kind] ?? 0) + 1;
  }
  report.reach = { kinds, readings: reachOfReadings(pairs, () => differencesB) };
  // 4. The gate.
  const uncovered = differences.filter((difference) => !rows.some((row) => (row.covers ?? []).some((predicate) => predicateHolds(predicate, difference))));
  const oneWay = sites.filter((site) => site.oneWay);
  const undeclaredSites = oneWay.filter((site) => !siteDeclared(site, rows));
  const undeclaredReadings = report.b.moved.filter((moved) => !readingDeclared(moved, rows));
  const pass = rows.length > 0 && !uncovered.length && !undeclaredSites.length && !undeclaredReadings.length;
  report.gate = {
    uncovered: uncovered.map((difference) => difference.id),
    oneWay: oneWay.map((site) => site.site),
    undeclaredSites: undeclaredSites.map((site) => site.site),
    undeclaredReadings: undeclaredReadings.map((moved) => moved.id),
  };
  report.verdict = pass ? 'PASS' : 'FAIL';
  report.differences = differences.map(({ id, hashAt, call, entry, move, step, group }) => ({ id, hashAt, call, group, entry: entry && { at: entry.at, kind: entry.kind, time: entry.time, other: entry.other, ends: entry.ends, numeric: entry.numeric, vectors: entry.vectors, fields: entry.other && !entry.sequence ? entry.other : undefined }, move, step }));
  const why = pass ? `every difference declared by ${rows.length} row(s)` : rows.length ? `${uncovered.length} job(s) not covered, ${undeclaredSites.length} one-way site(s) not declared, ${undeclaredReadings.length} moved reading(s) not declared` : 'no deviation row: any difference fails';
  report.first = `${report.verdict}: ${differing.length} of ${pairs.length} jobs differ; ${oneWay.length} site(s) moved one way of ${sites.length} (${tested} of ${SITE_MIN}+ jobs tested); B ${report.b.pass ? 'passes' : 'FAILS'} (p ${fixed(report.b.p, 4)}, ${report.b.judged} tests judged, ${report.b.notJudged} not); ${why}`;
  return report;
}

// ---- The report as text ------------------------------------------------------------------------------------------------------------------

export function reportLines(report) {
  const lines = [report.first, ''];
  lines.push(`Mode ${report.mode}; ${report.pairs} jobs paired${report.refOnly ? ` (${report.refOnly} reference jobs not in the candidate, left out)` : ''}${report.candOnly ? ` (${report.candOnly} candidate jobs unpaired)` : ''}.`);
  if (report.rows.length) {
    lines.push('', '## Rows', '', '| row | covers | sites | readings | for the owner |', '|---|---|---|---|---|');
    for (const row of report.rows) lines.push(`| ${row.row} | ${row.covers} | ${row.sites} | ${row.readings} | ${row.flags.join('; ') || '-'} |`);
  }
  if (report.verdict === 'EQUAL') return lines;
  if (report.sites) {
    lines.push('', `## A: where the fights part (${report.differing} differing, ${report.identical} identical; ${report.differInFirstSecond} differ in their first second)`, '');
    lines.push('Site groups (the first differing event: its kind and the fields that differ; [] a vector, * a word or flag):', '');
    for (const [label, count] of report.groups.slice(0, 15)) lines.push(`- ${count} ${label}`);
    if (report.groups.length > 15) lines.push(`- ... ${report.groups.length - 15} more groups`);
    lines.push('', `Sites (kind and field; sign test on ${report.sitesTested} sites of ${SITE_MIN}+ jobs at ${ALPHA_SIGN} / ${report.sitesTested} = ${fixed(report.signThreshold, 6)}):`, '');
    lines.push('| site | jobs | up | down | p | one way | median rel | min | max |', '|---|---|---|---|---|---|---|---|---|');
    for (const site of report.sites.slice(0, 30)) lines.push(`| ${site.site} | ${site.jobs} | ${site.plus} | ${site.minus} | ${site.p === null ? '-' : site.p.toExponential(1)} | ${site.oneWay ? `**${site.direction}**` : '-'} | ${fixed(site.medianRel, 4)} | ${fixed(site.minRel, 4)} | ${fixed(site.maxRel, 4)} |`);
    if (report.sites.length > 30) lines.push(`| ... ${report.sites.length - 30} more | | | | | | | | |`);
    lines.push('', 'A1: per kind, the share of differing jobs holding it before their first difference, beside the identical jobs (anywhere):', '');
    lines.push('| kind | differing (before) | identical (anywhere) |', '|---|---|---|');
    for (const row of report.a1.slice(0, 12)) lines.push(`| ${row.kind} | ${percent(row.differing)} | ${percent(row.identical)} |`);
    const a2 = report.a2;
    lines.push('', `A2: the first differing step (dense pass: ${a2.withStep} jobs; ${a2.noDense} without one; ${a2.notFound} not found in the second looked at), against all ${a2.steps} steps of the reference:`, '');
    lines.push('| what was going on as the step began | first differing steps | all steps | ratio |', '|---|---|---|---|');
    for (const row of a2.labels) lines.push(`| ${row.name} | ${percent(row.atFirst)} | ${percent(row.allSteps)} | ${row.atFirst !== null && row.allSteps ? `x${(row.atFirst / row.allSteps).toFixed(1)}` : '-'} |`);
    lines.push('', `Phases: ${Object.entries(a2.phases).map(([phase, count]) => `${phase} ${count}`).join(', ') || '-'}. The state ledger's first difference:`, '');
    for (const entry of a2.moves.slice(0, 6)) lines.push(`- ${entry.n} ${entry.key}${entry.later + entry.sooner ? `: later ${entry.later} / sooner ${entry.sooner}, median ${fixed(entry.median, 3)} s` : ''}`);
  }
  if (report.b) {
    const b = report.b;
    lines.push('', `## B: paired sign-flip maxT (${b.perms} flips, seed ${b.seed})`, '');
    lines.push(`${b.pass ? 'Passes' : 'FAILS'}: p ${fixed(b.p, 4)}; max|t| ${fixed(b.maxT, 2)} against the flips' 95% ${fixed(b.null95, 2)} and 99% ${fixed(b.null99, 2)}; ${b.judged} tests judged, ${b.notJudged} not (fewer than ${NONZERO_MIN} non-zero differences).`, '');
    lines.push('| test | t | adjusted p | mean difference | n | non-zero |', '|---|---|---|---|---|---|');
    for (const test of b.top) lines.push(`| ${test.id} | ${fixed(test.t, 2)} | ${fixed(test.p, 4)} | ${fixed(test.mean, 4)} | ${test.n} | ${test.nonZero} |`);
    if (b.moved.length) lines.push('', `Readings moved (adjusted p < ${ALPHA_B}): ${b.moved.map((moved) => moved.id).join('; ')}`);
  }
  if (report.gate) {
    const gate = report.gate;
    lines.push('', '## The gate', '');
    lines.push(`- Not covered by a row: ${gate.uncovered.length}${gate.uncovered.length ? ` (${gate.uncovered.slice(0, 8).join(', ')}${gate.uncovered.length > 8 ? ', ...' : ''})` : ''}`);
    lines.push(`- Sites moved one way: ${gate.oneWay.join('; ') || 'none'}; not declared: ${gate.undeclaredSites.join('; ') || 'none'}`);
    lines.push(`- Readings B moved, not declared: ${gate.undeclaredReadings.join('; ') || 'none'}`);
  }
  return lines;
}

// ---- Running -----------------------------------------------------------------------------------------------------------------------------

const argument = (name, fallback) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : fallback;
};

function readDense(file) {
  if (!file) return null;
  const { jobs } = readLedger(resolve(file));
  return new Map([...jobs.entries()].map(([id, { record }]) => [id, record]));
}

export async function useOracleWoundKinds(root = REPO) {
  const { WOUND_KINDS } = await import(pathToFileURL(join(root, 'tools/oracle.js')).href);
  setWoundKinds(WOUND_KINDS);
}

async function main() {
  const valued = new Set(['--mode', '--rows', '--json', '--md', '--perms', '--seed', '--dense-ref', '--dense-cand']);
  const files = process.argv.slice(2).filter((arg, index, all) => !arg.startsWith('--') && !valued.has(all[index - 1]));
  if (files.length !== 2) {
    console.error('usage: node unity/Tools~/oracle2/judge.mjs REFERENCE CANDIDATE --mode same|other [--rows DIR] [--dense-ref FILE --dense-cand FILE] [--json FILE] [--md FILE] [--perms 9999] [--seed S] [--plan-only]');
    process.exitCode = 2;
    return;
  }
  try {
    await useOracleWoundKinds();
    const ref = readLedger(resolve(files[0]));
    const cand = readLedger(resolve(files[1]));
    const report = judge(ref, cand, {
      mode: argument('--mode'),
      rows: loadRows(argument('--rows', null)),
      denseRef: readDense(argument('--dense-ref', null)),
      denseCand: readDense(argument('--dense-cand', null)),
      perms: Number(argument('--perms', 9999)),
      seed: argument('--seed', 'oracle2'),
      planOnly: process.argv.includes('--plan-only'),
    });
    report.reference = files[0];
    report.candidate = files[1];
    const lines = reportLines(report);
    console.log(report.verdict === 'PLAN' ? report.first : lines.join('\n'));
    if (argument('--json')) writeFileSync(resolve(argument('--json')), `${JSON.stringify(report, null, 1)}\n`);
    if (argument('--md')) writeFileSync(resolve(argument('--md')), `${lines.join('\n')}\n`);
    process.exitCode = { EQUAL: 0, PASS: 0, PLAN: 0, FAIL: 1, 'NOT JUDGED': 3 }[report.verdict];
  } catch (error) {
    if (!(error instanceof BadRun)) throw error;
    console.log(`BAD RUN: ${error.message}`);
    if (argument('--json')) writeFileSync(resolve(argument('--json')), `${JSON.stringify({ verdict: 'BAD RUN', first: `BAD RUN: ${error.message}` }, null, 1)}\n`);
    process.exitCode = 2;
  }
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) await main();
