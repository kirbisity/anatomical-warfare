// ORACLE-2 (slice O2-1): the mutation suite that proves the judge (the ORACLE-2 design's section 5). Each mutation is a candidate ledger
// (ledger.mjs) judged against a reference (judge.mjs), both run as their own commands; a mutation counts only if it can fail, so the jobs it
// reached are printed, and one that reaches none is written "cannot fail here". It writes:
//   unity/oracle2/MUTATIONS.md     per mutation: jobs reached, the sites with their signs and sizes, B's p, the verdict; level 2's verdict
//                                  (tools/oraclecheck.js on the candidates rebuilt by tools/oracle.js --rebuild) on M1 and M5
//   unity/oracle2/mutations.json   each mutation's pinned verdict, sites moved one way and B's verdict
//   unity/oracle2/REACH.md         per event kind and per reading: how many of the 1,056 jobs hold it, and which mutation moved it
// `--check` runs them all again (no ledger reused) and exits 1 on any other verdict, site or B verdict than mutations.json pins, or on any
// other byte in the three files (every step is deterministic: the ledgers, the dense passes, B's seeded flips).
//
//   node unity/Tools~/oracle2/mutate.mjs [--dir DIR] [--workers 6] [--only M1,M5] [--reuse] [--check]
//   DIR (default: the system temp folder's hacs-oracle2) holds the ledgers (40 MB each at 32 seeds), the dense passes, the judge's reports, and
//   `old37`, the old source for M5 and M9 (`git archive 37c54d48 src tools package.json` unpacked there when missing). --reuse: a ledger
//   already in DIR with the same recipe is not fought again (while working on the judge). --only: those mutations, nothing written to the repo.

import { execFileSync, spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { writeGeneratedFile } from '../genfile.mjs';
import { readLedger } from './ledger.mjs';
import { READINGS, readingsOf } from './readings.mjs';
import { useOracleWoundKinds } from './judge.mjs';

const SELF = fileURLToPath(import.meta.url);
const HERE = dirname(SELF);
const REPO = resolve(HERE, '..', '..', '..');
const CHECK = process.argv.includes('--check');
const argument = (name, fallback) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : fallback;
};
const DIR = resolve(argument('--dir', join(tmpdir(), 'hacs-oracle2')));
const WORKERS = Number(argument('--workers', 6));
const ONLY = argument('--only', null)?.split(',') ?? null;
const REUSE = process.argv.includes('--reuse') && !CHECK;
const OLD = join(DIR, 'old37');
const OLD_COMMIT = '37c54d48';
const ROWS = 'unity/oracle2/mutation-rows';

// ---- The ledgers (recipes) -----------------------------------------------------------------------------------------------------------

const P = (spec) => ({ perturb: spec });
export const LEDGERS = {
  base: { seeds: 32 },
  again: { seeds: 32 },
  reverse: { seeds: 32, reverse: true },
  m1: { seeds: 32, ...P('weapons.js:PUNCTURE.joules*1.05') },
  m2: { seeds: 16, ...P('weapons.js:PUNCTURE.joules*0.95') },
  m3: { seeds: 16, ...P('weapons.js:EDGE_PROOF.joules*0.95') },
  m4: { seeds: 16, ...P('physics/config.js:WORLD.impact.referenceKg*0.95') },
  m4b: { seeds: 16, ...P('physics/config.js:WORLD.rise.pushShare*0.95') },
  m4c: { seeds: 16, ...P('physics/config.js:WORLD.rise.braceStall*0.95') },
  old37: { seeds: 32, root: 'old37' },
  m6: { seeds: 32, seedBase: 1001 },
  m7: { seeds: 32, seedBase: 1001, ...P('weapons.js:PUNCTURE.joules*0.3') },
  m8: { seeds: 16, ...P('weapons.js:PUNCTURE.joules*1.000000001') },
  // O2-4a: the staff's own number, on the 64 staff jobs (the reference jobs), which no mutation above reached
  m13: { seeds: 32, only: 'reference', ...P('weapons.js:WEAPONS.staff.contactSeconds*0.95') },
  // O2-4a: the x1 set (jobs-x1.mjs), its own seeds
  x1base: { set: 'x1' },
  x1again: { set: 'x1' },
  x1reverse: { set: 'x1', reverse: true },
  m10: { set: 'x1', ...P('physics/ballistics.js:BALLISTICS.air.density*0.95') },
  m11: { set: 'x1', ...P('physics/config.js:WORLD.mount.avoid.swerve*0.95') },
  m12: { set: 'x1', ...P('physics/flame.js:FLAME.man.trunk*0.95') },
};

/** An x1 ledger (a set of its own, judged against an x1 reference). */
const X1 = (name) => LEDGERS[name]?.set === 'x1';

// ---- The mutations (the design's section 5; `must`: what the design says it must give) -------------------------------------------------

export const MUTATIONS = [
  { id: 'M0a', what: 'the same tree twice', ref: 'base', cand: 'again', mode: 'same', must: 'EQUAL' },
  { id: 'M0b', what: 'the same tree, the jobs fought in reverse order', ref: 'base', cand: 'reverse', mode: 'same', must: 'EQUAL' },
  { id: 'M1', what: '`weapons.js:PUNCTURE.joules*1.05`', ref: 'base', cand: 'm1', mode: 'same', must: 'FAIL', site: 'landed: pointGoes', direction: 'down', level2: true },
  { id: 'M2', what: '`weapons.js:PUNCTURE.joules*0.95`', ref: 'base', cand: 'm2', mode: 'same', must: 'FAIL', site: 'landed: pointGoes', direction: 'up' },
  { id: 'M3', what: '`weapons.js:EDGE_PROOF.joules*0.95`', ref: 'base', cand: 'm3', mode: 'same', must: 'FAIL', site: 'landed: cut', direction: 'up' },
  { id: 'M4', what: '`physics/config.js:WORLD.impact.referenceKg*0.95` (a landing constant the move touched)', ref: 'base', cand: 'm4', mode: 'same', must: 'cannot fail here',
    note: "The design measured 1 of 496 and called it cannot fail here. Under the identity rule one differing job fails the gate, so it can fail here, but by identity alone: one job is under the sign test's 6 and B's 8. A landing's constant is the corpus's blind spot (REACH.md; the findings)." },
  { id: 'M4b', what: '`physics/config.js:WORLD.rise.pushShare*0.95` (a constant of the rise, in M4\'s place, chosen by reach)', ref: 'base', cand: 'm4b', mode: 'same', must: 'FAIL',
    note: 'Chosen by reach among four constants of WORLD.rise at 16 seeds (jobs reached of 528): pushShare 78, effort 77, brace 45, braceStall 0 (M4c).' },
  { id: 'M4c', what: '`physics/config.js:WORLD.rise.braceStall*0.95` (a constant of the rise the move\'s own comment names)', ref: 'base', cand: 'm4c', mode: 'same', must: 'cannot fail here',
    note: 'The night-r2 move changed how braceStall is read (rising.js handsOff); no job of the corpus reaches the line: a blind spot, listed, not counted as caught.' },
  { id: 'M5', what: `the source move: 515af919 (candidate) against ${OLD_COMMIT} (reference)`, ref: 'old37', cand: 'base', mode: 'same', must: 'FAIL', level2: true },
  { id: 'M5r', what: 'M5 judged with its own declared row (`mutation-rows/m5-move`)', ref: 'old37', cand: 'base', mode: 'same', rows: 'm5-move', dense: 'M5', must: 'PASS' },
  { id: 'M6', what: 'another seed set (1001 to 1032), no change', ref: 'base', cand: 'm6', mode: 'other', must: 'NOT JUDGED', b: 'pass' },
  { id: 'M7', what: '`weapons.js:PUNCTURE.joules*0.3` at seeds 1001 to 1032', ref: 'base', cand: 'm7', mode: 'other', must: 'NOT JUDGED', b: 'fail' },
  { id: 'M8', what: '`weapons.js:PUNCTURE.joules*1.000000001`, no row', ref: 'base', cand: 'm8', mode: 'same', must: 'FAIL', site: 'landed: pointGoes', direction: 'down',
    note: "B's p 0.0103 is at the edge: its largest test (col knight | point.pierce) holds 12 jobs whose fights did not part after the 1e-9 change, all one way (mean -5.7e-9). B has no size floor, so a float-level change that parts few fights can fail B on its own count (at 32 seeds it likely would): a float-level row may have to list readings, or the owner sets a size under which B does not judge." },
  { id: 'M8r', what: 'M8 declared by a row "any site, under 1e-6" (`mutation-rows/m8-float`)', ref: 'base', cand: 'm8', mode: 'same', rows: 'm8-float', dense: 'M8', must: 'PASS' },
  { id: 'M9', what: 'masking: M1 under M5\'s row (M1\'s candidate against the old source, judged with `mutation-rows/m5-move`)', ref: 'old37', cand: 'm1', mode: 'same', rows: 'm5-move', must: 'FAIL', site: 'landed: pointGoes' },
  // O2-4a: the staff's number (the 64 staff jobs), and the x1 set's own: M0 on it, and one number of each mechanism it adds.
  { id: 'M13', what: '`weapons.js:WEAPONS.staff.contactSeconds*0.95` (the 64 staff jobs: the staff contact time, read where it lands; its mass moves the settle before the smash, every job in its first second, which mode same refuses)', ref: 'base', cand: 'm13', mode: 'same', must: 'FAIL' },
  { id: 'M0x', what: 'x1: the same tree twice', ref: 'x1base', cand: 'x1again', mode: 'same', must: 'EQUAL' },
  { id: 'M0xr', what: 'x1: the jobs fought in reverse order', ref: 'x1base', cand: 'x1reverse', mode: 'same', must: 'EQUAL' },
  { id: 'M10', what: '`physics/ballistics.js:BALLISTICS.air.density*0.95` (x1: a ballistic constant)', ref: 'x1base', cand: 'm10', mode: 'same', must: 'FAIL' },
  { id: 'M11', what: "`physics/config.js:WORLD.mount.avoid.swerve*0.95` (x1: WORLD.mount, friendlyAvoid's swerve)", ref: 'x1base', cand: 'm11', mode: 'same', must: 'FAIL' },
  { id: 'M12', what: "`physics/flame.js:FLAME.man.trunk*0.95` (x1: the flame's table, the burn on a man's trunk; FLAME.torch.power is the view's only, flameview.js:559, and FLAME.man.burn, the fuel burnt off, moved no x1 job either, EQUAL 440 of 440)", ref: 'x1base', cand: 'm12', mode: 'same', must: 'FAIL' },
];

// ---- Running the commands ----------------------------------------------------------------------------------------------------------------

function run(args, { allow = [0] } = {}) {
  const started = Date.now();
  const result = spawnSync(process.execPath, args, { cwd: REPO, encoding: 'utf8', maxBuffer: 1 << 28 });
  const seconds = (Date.now() - started) / 1000;
  if (result.error) throw result.error;
  if (!allow.includes(result.status)) throw new Error(`node ${args.join(' ')}: exit ${result.status}\n${result.stdout}\n${result.stderr}`);
  return { status: result.status, stdout: result.stdout, stderr: result.stderr, seconds };
}

const ledgerArgs = (recipe) => [
  ...(recipe.set ? ['--set', recipe.set] : []),
  ...(recipe.root ? ['--root', join(DIR, recipe.root)] : []),
  ...(recipe.perturb ? ['--perturb', recipe.perturb] : []),
];

function ensureOld() {
  if (existsSync(join(OLD, 'src', 'physics.js'))) return;
  mkdirSync(OLD, { recursive: true });
  execFileSync('git', ['archive', '--format=tar', '-o', join(DIR, 'old37.tar'), OLD_COMMIT, 'src', 'tools', 'package.json'], { cwd: REPO });
  execFileSync('tar', ['-x', '-f', 'old37.tar', '-C', 'old37'], { cwd: DIR });
}

const made = new Map();
function ledger(name) {
  if (made.has(name)) return made.get(name);
  const recipe = LEDGERS[name];
  const file = join(DIR, `${name}.ndjson`);
  const done = `${file}.done`;
  const key = JSON.stringify(recipe);
  if (REUSE && existsSync(done) && readFileSync(done, 'utf8') === key) {
    console.log(`  ledger ${name}: reused ${file}`);
  } else {
    if (recipe.root === 'old37') ensureOld();
    const seeds = recipe.set ? [] : ['--seeds', String(recipe.seeds), '--seed-base', String(recipe.seedBase ?? 1)];
    const args = [join(HERE, 'ledger.mjs'), ...seeds, '--workers', String(WORKERS), '--out', file, ...ledgerArgs(recipe), ...(recipe.only ? ['--only', recipe.only] : []), ...(recipe.reverse ? ['--reverse'] : [])];
    if (recipe.root === 'old37') args.push('--against-baseline', 'unity/oracle/baseline-37c54d48-s32.json', '--against-jobs', 'unity/oracle/jobs-37c54d48-s32.json');
    const { stdout, seconds } = run(args);
    const line = stdout.split('\n').find((text) => text.startsWith('ledger: ') && text.includes(' jobs in '));
    console.log(`  ledger ${name}: ${line?.slice(8) ?? ''} (${seconds.toFixed(0)} s)`);
    writeFileSync(done, key);
  }
  made.set(name, file);
  return file;
}

function judgeOne(mutation) {
  const ref = ledger(mutation.ref);
  const cand = ledger(mutation.cand);
  const out = join(DIR, mutation.id);
  const common = [join(HERE, 'judge.mjs'), ref, cand, '--mode', mutation.mode];
  let dense = [];
  if (mutation.mode === 'same') {
    const denseOf = mutation.dense ?? mutation.id;
    const refDense = join(DIR, `${denseOf}.ref.dense.ndjson`);
    const candDense = join(DIR, `${denseOf}.cand.dense.ndjson`);
    if (!mutation.dense) {
      run([...common, '--plan-only', '--json', `${out}.plan.json`]);
      const plan = JSON.parse(readFileSync(`${out}.plan.json`, 'utf8')).densePlan ?? [];
      const planFile = join(DIR, `${denseOf}.dense.plan`);
      const reused = REUSE && existsSync(refDense) && existsSync(candDense) && existsSync(planFile) && readFileSync(planFile, 'utf8') === `${mutation.ref} ${mutation.cand} ${plan.join(',')}`;
      if (plan.length && !reused) {
        const jobs = plan.join(',');
        writeFileSync(planFile, '');
        run([join(HERE, 'ledger.mjs'), '--dense', jobs, '--workers', String(WORKERS), '--out', refDense, ...ledgerArgs(LEDGERS[mutation.ref])]);
        run([join(HERE, 'ledger.mjs'), '--dense', jobs, '--workers', String(WORKERS), '--out', candDense, ...ledgerArgs(LEDGERS[mutation.cand])]);
        writeFileSync(planFile, `${mutation.ref} ${mutation.cand} ${plan.join(',')}`);
      }
    }
    if (existsSync(refDense) && existsSync(candDense)) dense = ['--dense-ref', refDense, '--dense-cand', candDense];
  }
  const rows = mutation.rows ? ['--rows', join(REPO, ROWS, mutation.rows)] : [];
  const { status, seconds } = run([...common, ...dense, ...rows, '--json', `${out}.json`, '--md', `${out}.md`], { allow: [0, 1, 3] });
  const report = JSON.parse(readFileSync(`${out}.json`, 'utf8'));
  report.status = status;
  report.seconds = seconds;
  return report;
}

// ---- Level 2 (tools/oraclecheck.js) on a mutation's two ledgers, each rebuilt by tools/oracle.js --rebuild -----------------------------

function level2(mutation) {
  const rebuilt = (name) => {
    const { jobs } = readLedger(ledger(name));
    const fights = [...jobs.values()].map(({ record }) => ({ job: record.job, out: record.out }));
    const kept = join(DIR, `${mutation.id}.${name}.fights.json`);
    writeFileSync(kept, JSON.stringify({ schema: 'hacs-oracle/1', producer: { engine: 'hacs-js', from: `oracle2 ledger ${name}`, jobs: fights.length }, fights }));
    const metrics = join(DIR, `${mutation.id}.${name}.metrics.json`);
    run(['tools/oracle.js', '--rebuild', kept, '--out', metrics]);
    return metrics;
  };
  const baseline = rebuilt(mutation.ref);
  const candidate = rebuilt(mutation.cand);
  const { stdout, status } = run(['tools/oraclecheck.js', candidate, '--baseline', baseline], { allow: [0, 1] });
  const last = stdout.trim().split('\n').at(-1);
  return { verdict: status === 0 ? 'PASS' : 'FAIL', line: last };
}

// ---- The reports ---------------------------------------------------------------------------------------------------------------------------

const fixed = (value, digits = 3) => (value === null || value === undefined ? '-' : !Number.isFinite(value) ? String(value) : Math.abs(value) >= 1e-3 || value === 0 ? value.toFixed(digits) : value.toExponential(2));
const percent = (value) => (value === null || value === undefined ? '-' : `${(100 * value).toFixed(0)}%`);

function summary(mutation, report) {
  const oneWay = (report.sites ?? []).filter((site) => site.oneWay).map((site) => ({ site: site.site, direction: site.direction, jobs: site.jobs, medianRel: site.medianRel }));
  return {
    verdict: report.verdict,
    jobs: report.pairs,
    reached: report.mode === 'same' ? report.differing ?? 0 : null,
    oneWay,
    b: report.b ? { p: report.b.p, pass: report.b.pass, judged: report.b.judged, notJudged: report.b.notJudged, moved: report.b.moved.map((moved) => moved.id) } : null,
    gate: report.gate ? { uncovered: report.gate.uncovered.length, undeclaredSites: report.gate.undeclaredSites, undeclaredReadings: report.gate.undeclaredReadings } : null,
  };
}

/** The pinned verdict a mutation gives here: a mutation that reached no job cannot fail here, whatever the judge says. */
const pinnedVerdict = (mutation, s) => (mutation.mode === 'same' && s.reached === 0 && mutation.must !== 'EQUAL' ? 'cannot fail here' : s.verdict);

function asDesigned(mutation, s) {
  const verdict = pinnedVerdict(mutation, s);
  const problems = [];
  if (verdict !== mutation.must) problems.push(`${verdict}, the design says ${mutation.must}`);
  if (mutation.site && !s.oneWay.some((site) => site.site === mutation.site && (!mutation.direction || site.direction === mutation.direction)) && !(s.gate?.undeclaredSites ?? []).includes(mutation.site)) {
    problems.push(`${mutation.site}${mutation.direction ? ` ${mutation.direction}` : ''} not moved one way`);
  }
  if (mutation.b && s.b && (mutation.b === 'pass') !== s.b.pass) problems.push(`B ${s.b.pass ? 'passes' : 'fails'}, the design says it ${mutation.b === 'pass' ? 'passes' : 'fails'}`);
  return problems;
}

function mutationsMd(results, level2s, recipes) {
  const lines = [
    '# ORACLE-2: the mutation suite (written by unity/Tools~/oracle2/mutate.mjs; --check fights it again)',
    '',
    'Each mutation is a candidate ledger judged against a reference by judge.mjs (the ORACLE-2 design, section 5). "Reached" is the jobs whose',
    'ledger differs from the reference: a mutation that reaches none cannot fail here and is not counted as caught. Sites: the first differing',
    'event\'s kind and a numeric field of it that moved one way by the sign test (alpha 0.001, Bonferroni), with its median relative size.',
    `B: paired sign-flip maxT on the readings (readings.mjs), 9,999 flips, alpha 0.01. Seeds: ${Object.entries(recipes).map(([name, recipe]) => (recipe.set ? `${name} the ${recipe.set} set's` : `${name} ${recipe.seedBase ?? 1}-${(recipe.seedBase ?? 1) + recipe.seeds - 1}${recipe.only ? ` (${recipe.only})` : ''}`)).join(', ')} (a reference at 32 seeds is paired with a candidate's jobs only).`,
    '',
    '| # | mutation | mode | jobs | reached | sites moved one way (jobs, median rel) | B p (tests judged) | verdict | the design\'s |',
    '|---|---|---|---|---|---|---|---|---|',
  ];
  for (const { mutation, s } of results) {
    const sites = s.oneWay.length ? s.oneWay.slice(0, 4).map((site) => `${site.site} **${site.direction}** (${site.jobs}, ${fixed(site.medianRel, 4)})`).join('; ') + (s.oneWay.length > 4 ? `; +${s.oneWay.length - 4} more` : '') : '-';
    const problems = asDesigned(mutation, s);
    lines.push(`| ${mutation.id} | ${mutation.what} | ${mutation.mode} | ${s.jobs} | ${s.reached ?? 'n/a'} | ${sites} | ${s.b ? `${fixed(s.b.p, 4)} (${s.b.judged})${s.b.pass ? '' : ' **fails**'}` : '-'} | **${pinnedVerdict(mutation, s)}** | ${problems.length ? `differs: ${problems.join('; ')}` : `as designed (${mutation.must})`} |`);
  }
  lines.push('', '## Level 2 on the same candidates', '', 'tools/oraclecheck.js on the candidate\'s fights rebuilt by tools/oracle.js --rebuild, against the reference\'s rebuilt the same way (the battles are not in the ledger, on either side):', '');
  for (const [id, result] of Object.entries(level2s)) lines.push(`- ${id}: **${result.verdict}**: ${result.line}`);
  const notes = results.filter(({ mutation }) => mutation.note);
  if (notes.length) lines.push('', '## Notes', '', ...notes.map(({ mutation }) => `- ${mutation.id}: ${mutation.note}`));
  lines.push('', '## Detail', '');
  for (const { mutation, report } of results) {
    if (report.mode === 'same' && report.verdict !== 'EQUAL') {
      lines.push(`### ${mutation.id}: ${mutation.what}`, '', report.first, '');
      lines.push('| site | jobs | up | down | p | one way | median rel |', '|---|---|---|---|---|---|---|');
      for (const site of (report.sites ?? []).slice(0, 8)) lines.push(`| ${site.site} | ${site.jobs} | ${site.plus} | ${site.minus} | ${site.p === null ? '-' : site.p.toExponential(1)} | ${site.oneWay ? site.direction : '-'} | ${fixed(site.medianRel, 4)} |`);
      lines.push('', `Site groups: ${(report.groups ?? []).slice(0, 5).map(([label, count]) => `${count} ${label}`).join('; ')}`);
      if (report.a1) lines.push('', `A1 (before the first difference, differing / identical): ${report.a1.slice(0, 6).map((row) => `${row.kind} ${percent(row.differing)} / ${percent(row.identical)}`).join('; ')}`);
      if (report.a2?.withStep) lines.push('', `A2 (first differing step, ${report.a2.withStep} jobs, against all steps): ${report.a2.labels.filter((row) => row.atFirst).map((row) => `${row.name} ${percent(row.atFirst)} / ${percent(row.allSteps)}`).join('; ')}; phases ${Object.entries(report.a2.phases).map(([phase, count]) => `${phase} ${count}`).join(', ')}`);
      if (report.a2?.moves?.length) lines.push('', `The state ledger's first difference: ${report.a2.moves.slice(0, 4).map((entry) => `${entry.n} ${entry.key}${entry.later + entry.sooner ? ` (later ${entry.later}, sooner ${entry.sooner})` : ''}`).join('; ')}`);
      if (report.gate) lines.push('', `Gate: ${report.gate.uncovered.length} not covered; one-way sites not declared: ${report.gate.undeclaredSites.join('; ') || 'none'}; readings not declared: ${report.gate.undeclaredReadings.join('; ') || 'none'}`);
      lines.push('');
    }
    if (report.mode === 'other') lines.push(`### ${mutation.id}: ${mutation.what}`, '', report.first, '', `Largest |t|: ${report.b.top.slice(0, 4).map((test) => `${test.id} ${fixed(test.t, 2)} (adjusted p ${fixed(test.p, 4)})`).join('; ')}`, '');
  }
  return `${lines.join('\n')}\n`;
}

async function reachMd(results) {
  await useOracleWoundKinds();
  const { jobs } = readLedger(ledger('base'));
  const kindJobs = {};
  const readingJobs = {};
  for (const { record } of jobs.values()) {
    for (const kind of new Set(record.events.map((event) => event.kind))) kindJobs[kind] = (kindJobs[kind] ?? 0) + 1;
    const vector = readingsOf(record);
    for (const [name, value] of Object.entries(vector)) if (value !== null && value !== 0) readingJobs[name] = (readingJobs[name] ?? 0) + 1;
  }
  const total = jobs.size;
  const counted = results.filter(({ mutation, s }) => mutation.must !== 'EQUAL' && !mutation.rows && s.reached !== 0 && !X1(mutation.ref));
  const kindMoved = (kind) => counted.filter(({ report }) => report.reach?.kinds?.[kind]).map(({ mutation, report }) => `${mutation.id} ${report.reach.kinds[kind]}`);
  const readingReached = (name) => counted.filter(({ report }) => report.mode === 'same' && report.reach?.readings?.[name]).map(({ mutation, report }) => `${mutation.id} ${report.reach.readings[name]}`);
  const readingMoved = (name) => counted.filter(({ report }) => report.b?.moved?.some((moved) => moved.reading === name)).map(({ mutation }) => mutation.id);
  const lines = [
    '# ORACLE-2: what the corpus reaches (written by unity/Tools~/oracle2/mutate.mjs)',
    '',
    `Over the ${total} duel and reference jobs of the base ledger (515af919, seeds 1-32). "Moved by": the mutations (mode same) in whose candidate`,
    'that many jobs hold a different count of the kind. For a reading, "reached by": the jobs whose paired difference is not zero; "moved by B":',
    `the mutations whose B found it moved (adjusted p under 0.01) in some stratum. A kind or reading in under 30 jobs is thin. Mutations: ${counted.map(({ mutation }) => mutation.id).join(', ')}.`,
    '',
    '## Event kinds',
    '',
    '| kind | jobs holding it | moved by (jobs) |',
    '|---|---|---|',
  ];
  const kinds = Object.keys(kindJobs).sort((a, b) => kindJobs[b] - kindJobs[a] || a.localeCompare(b));
  for (const kind of kinds) lines.push(`| ${kind}${kindJobs[kind] < 30 ? ' (thin)' : ''} | ${kindJobs[kind]} | ${kindMoved(kind).join(', ') || '**none**'} |`);
  // (the x1 set's own readings, null on the 1,056, are in its section)
  const s32Readings = READINGS.filter((reading) => !reading.set);
  lines.push('', '## Readings', '', '| reading | mechanism | jobs holding it | reached by (jobs) | moved by B |', '|---|---|---|---|---|');
  for (const reading of s32Readings) {
    const held = readingJobs[reading.name] ?? 0;
    lines.push(`| ${reading.name}${held < 30 ? ' (thin)' : ''} | ${reading.mechanism} | ${held} | ${readingReached(reading.name).join(', ') || '**none**'} | ${readingMoved(reading.name).join(', ') || '-'} |`);
  }
  const unmoved = s32Readings.filter((reading) => !readingMoved(reading.name).length).map((reading) => reading.name);
  const unreached = s32Readings.filter((reading) => !readingReached(reading.name).length).map((reading) => reading.name);
  const kindsUnmoved = kinds.filter((kind) => !kindMoved(kind).length);
  lines.push('', '## Not proved', '');
  lines.push(`- Readings no mutation moved past B (${unmoved.length} of ${s32Readings.length}): ${unmoved.join(', ')}.`);
  lines.push(`- Readings no mutation reached at all (${unreached.length}): ${unreached.join(', ') || 'none'}.`);
  lines.push(`- Event kinds no mutation moved (${kindsUnmoved.length}): ${kindsUnmoved.join(', ') || 'none'}.`);
  lines.push(`- Thin kinds (under 30 jobs): ${kinds.filter((kind) => kindJobs[kind] < 30).join(', ')}.`);
  lines.push('- Not in the corpus at all (the design\'s section 4): a horse, a gun or a bow, an order, morale and rout, a flame, the table duel, a leap, a shield bump, the battles, the player\'s control.');
  lines.push(...x1ReachMd(results));
  return `${lines.join('\n')}\n`;
}

/**
 * O2-4a: the x1 set's section of REACH.md: its jobs' event kinds and readings (over the x1 base ledger, moved by the x1 mutations), and
 * the reach table (`ledger.mjs --set x1 --reach`: per row, the jobs that ran the line and that hold the event that shows it).
 */
function x1ReachMd(results) {
  const { jobs } = readLedger(ledger('x1base'));
  const kindJobs = {};
  const readingJobs = {};
  for (const { record } of jobs.values()) {
    for (const kind of new Set(record.events.map((event) => event.kind))) kindJobs[kind] = (kindJobs[kind] ?? 0) + 1;
    for (const [name, value] of Object.entries(readingsOf(record))) if (value !== null && value !== 0) readingJobs[name] = (readingJobs[name] ?? 0) + 1;
  }
  const counted = results.filter(({ mutation, s }) => mutation.must !== 'EQUAL' && !mutation.rows && s.reached !== 0 && X1(mutation.ref));
  const kindMoved = (kind) => counted.filter(({ report }) => report.reach?.kinds?.[kind]).map(({ mutation, report }) => `${mutation.id} ${report.reach.kinds[kind]}`);
  const readingReached = (name) => counted.filter(({ report }) => report.reach?.readings?.[name]).map(({ mutation, report }) => `${mutation.id} ${report.reach.readings[name]}`);
  const readingMoved = (name) => counted.filter(({ report }) => report.b?.moved?.some((moved) => moved.reading === name)).map(({ mutation }) => mutation.id);
  const lines = ['', '## The x1 set (O2-4a: unity/Tools~/oracle2/jobs-x1.mjs)', '',
    `Over the ${jobs.size} jobs of the x1 base ledger (515af919). Mutations: ${counted.map(({ mutation }) => mutation.id).join(', ') || 'none'}.`, '',
    '### Reach: the lines each row was made for', '',
    'Counted by `ledger.mjs --set x1 --reach` (reach.mjs\'s line counters, probe/counts.mjs\'s calls): a job is counted for a line only when it ran it.', '',
    '| row | jobs | ran the line | hold the event | the fix\'s reading answers otherwise | beside | target |', '|---|---|---|---|---|---|---|'];
  for (const row of reachRows()) {
    lines.push(`| ${row.row}${row.verdict === 'ok' ? '' : ` (**${row.verdict}**)`} | ${row.jobs} | ${row.line} | ${row.shown} | ${row.differs ?? '-'} | ${[...(typeof row.peak === 'number' ? [`peak ${row.peak.toFixed(3)}`] : []), ...Object.entries(row.also).map(([name, count]) => `${name} ${count}`)].join(', ') || '-'} | ${row.target} |`);
  }
  lines.push('', '### Event kinds', '', '| kind | jobs holding it | moved by (jobs) |', '|---|---|---|');
  const kinds = Object.keys(kindJobs).sort((a, b) => kindJobs[b] - kindJobs[a] || a.localeCompare(b));
  for (const kind of kinds) lines.push(`| ${kind}${kindJobs[kind] < 30 ? ' (thin)' : ''} | ${kindJobs[kind]} | ${kindMoved(kind).join(', ') || '**none**'} |`);
  lines.push('', '### Readings', '', '| reading | mechanism | jobs holding it | reached by (jobs) | moved by B |', '|---|---|---|---|---|');
  for (const reading of READINGS) {
    const held = readingJobs[reading.name] ?? 0;
    if (!held && !readingReached(reading.name).length) continue;
    lines.push(`| ${reading.name}${held < 30 ? ' (thin)' : ''} | ${reading.mechanism} | ${held} | ${readingReached(reading.name).join(', ') || '**none**'} | ${readingMoved(reading.name).join(', ') || '-'} |`);
  }
  return lines;
}

/** The x1 reach table: `ledger.mjs --set x1 --reach` into DIR (made again unless --reuse finds it). */
function reachRows() {
  const file = join(DIR, 'x1reach.json');
  if (!(REUSE && existsSync(file))) {
    const { stdout, seconds } = run([join(HERE, 'ledger.mjs'), '--set', 'x1', '--workers', String(WORKERS), '--reach', file]);
    console.log(`  reach x1: ${stdout.split('\n')[0]} (${seconds.toFixed(0)} s)`);
  }
  return JSON.parse(readFileSync(file, 'utf8')).rows;
}

// ---- Main ------------------------------------------------------------------------------------------------------------------------------------

async function main() {
  mkdirSync(DIR, { recursive: true });
  const chosen = MUTATIONS.filter((mutation) => !ONLY || ONLY.includes(mutation.id));
  // A mutation judged with another's dense pass runs after it.
  const results = [];
  for (const mutation of chosen) {
    console.log(`${mutation.id}: ${mutation.what}`);
    const report = judgeOne(mutation);
    const s = summary(mutation, report);
    results.push({ mutation, report, s });
    const problems = asDesigned(mutation, s);
    console.log(`  ${report.first}`);
    console.log(`  reached ${s.reached ?? 'n/a'} of ${s.jobs}; pinned ${pinnedVerdict(mutation, s)}; ${problems.length ? `DIFFERS from the design: ${problems.join('; ')}` : 'as designed'}`);
  }
  const level2s = {};
  for (const { mutation } of results) {
    if (!mutation.level2) continue;
    level2s[mutation.id] = level2(mutation);
    console.log(`level 2 on ${mutation.id}: ${level2s[mutation.id].verdict}: ${level2s[mutation.id].line}`);
  }
  if (ONLY) return;
  const pinned = Object.fromEntries(results.map(({ mutation, s }) => [mutation.id, {
    verdict: pinnedVerdict(mutation, s),
    reached: s.reached,
    jobs: s.jobs,
    sites: s.oneWay.map((site) => `${site.site} ${site.direction}`),
    b: s.b ? (s.b.pass ? 'pass' : 'fail') : null,
    ...(level2s[mutation.id] ? { level2: level2s[mutation.id].verdict } : {}),
  }]));
  let failed = false;
  if (CHECK) {
    const before = JSON.parse(readFileSync(join(REPO, 'unity/oracle2/mutations.json'), 'utf8')).mutations;
    for (const [id, now] of Object.entries(pinned)) {
      const then = before[id];
      if (!then || then.verdict !== now.verdict || JSON.stringify(then.sites) !== JSON.stringify(now.sites) || then.b !== now.b || then.level2 !== now.level2) {
        console.error(`mutate --check: ${id} gives ${JSON.stringify(now)}; pinned ${JSON.stringify(then)}`);
        failed = true;
      }
    }
  }
  const json = `${JSON.stringify({ version: 1, schema: 'hacs-oracle2-mutations/1', source: 'unity/Tools~/oracle2/mutate.mjs', mutations: pinned }, null, 1)}\n`;
  const files = [
    ['unity/oracle2/mutations.json', json],
    ['unity/oracle2/MUTATIONS.md', mutationsMd(results, level2s, LEDGERS)],
    ['unity/oracle2/REACH.md', await reachMd(results)],
  ];
  for (const [file, text] of files) if (!writeGeneratedFile(join(REPO, file), text, { generator: 'oracle2/mutate.mjs', label: file })) failed = true;
  console.log(`mutate: ${results.length} mutations; ${CHECK ? (failed ? 'CHECK FAILED' : 'checked: every verdict as pinned') : 'wrote unity/oracle2/MUTATIONS.md, mutations.json, REACH.md'}`);
  if (failed) process.exitCode = 1;
}

if (process.argv[1] && resolve(process.argv[1]) === SELF) await main();
