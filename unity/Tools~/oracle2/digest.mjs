// ORACLE-2: the C#'s own ledger digest (FIX-1b). After a declared fix (D39) the C# rightly differs from the JS, so the JS digest
// (ledger.mjs --digest, unity/oracle2/ledger-515af919-s32.digest.json) reads a fix and a regression alike. The C# digest pins the judged C#:
//
//   node unity/Tools~/oracle2/digest.mjs --digest-of LEDGER.ndjson --out unity/oracle2/ledger-515af919-s32.cs.digest.json
//        the digest of a ledger file the C# CLI wrote (dotnet run -c Release --project unity/dotnet-sim/oracle -- --ledger FILE), in the
//        JS digest's format: the same `digests` map, the sha256 of each job line as readLedger keeps it
//   node unity/Tools~/oracle2/digest.mjs --set x1 --digest-of LEDGER.ndjson --out unity/oracle2/ledger-515af919-x1.cs.digest.json
//        O2-4a: the same for the x1 set (dotnet ... -- --set x1 --ledger FILE), in the x1 JS digest's form (`set`, no seeds)
//   node unity/Tools~/oracle2/digest.mjs --check-ledger LEDGER.ndjson --digest FILE
//        compares a ledger's lines with a digest (exit 1 on any difference): how a perturbed ledger is shown to fail
//   (the C# CLI's own `--ledger-check --digest-file FILE` fights the 1,056 jobs and compares them the same way)
//
// THE RULE: the C# digest is written only by this tool, after a judge PASS (judge.mjs: the C# ledger against the one before, every
// difference declared), by a commit that names the deviation row(s) (unity/oracle2/deviations) that cause the change. The JS digest stays
// the JS's: ledger.mjs writes it, from the JS source, and a D39 fix never moves it. Neither digest is edited by hand.
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { REPO, SCHEMA, readLedger, sha256 } from './ledger.mjs';
import { writeGeneratedFile } from '../genfile.mjs';

const argument = (name) => { const at = process.argv.indexOf(name); return at >= 0 ? process.argv[at + 1] : null; };
const from = argument('--digest-of');
const checkFile = argument('--check-ledger');
const out = argument('--out');

if (from) {
  const ledger = readLedger(resolve(from));
  if (ledger.head.schema !== SCHEMA) throw new Error(`${from}: a digest is of a ${SCHEMA} ledger, not ${ledger.head.schema}`);
  if (!out) throw new Error('--digest-of needs --out FILE');
  // The C# ledger's head has no seeds: they are the jobs' own (each id ends in its seed).
  const seedsOf = [...ledger.jobs.keys()].map((id) => Number(id.split('/').pop()));
  const seedBase = ledger.head.seedBase ?? Math.min(...seedsOf);
  const seeds = ledger.head.seeds ?? Math.max(...seedsOf) - seedBase + 1;
  const lines = [...ledger.jobs].map(([id, { text }]) => `  ${JSON.stringify(id)}: ${JSON.stringify(sha256(text))}`);
  // O2-4a: `--set x1`: the x1 set's C# digest (its jobs are their own set, not seeds of the 1,056), in the x1 JS digest's form.
  const set = argument('--set');
  if (set !== null && set !== 'x1') throw new Error(`--set ${set}: only x1 (the 1,056 take no --set)`);
  const text = set
    ? `{\n "version": 1,\n "schema": "hacs-oracle2-ledger-digest/1",\n "source": "dotnet run --project unity/dotnet-sim/oracle -- --set x1 --ledger FILE; unity/Tools~/oracle2/digest.mjs --set x1 --digest-of FILE (the C#'s own digest)",\n "ledger": ${JSON.stringify(SCHEMA)},\n "set": "x1",\n "jobs": ${ledger.jobs.size},\n "digests": {\n${lines.join(',\n')}\n }\n}\n`
    : `{\n "version": 1,\n "schema": "hacs-oracle2-ledger-digest/1",\n "source": "dotnet run --project unity/dotnet-sim/oracle -- --ledger FILE; unity/Tools~/oracle2/digest.mjs --digest-of FILE (the C#'s own digest)",\n "ledger": ${JSON.stringify(SCHEMA)},\n "seeds": ${seeds},\n "seedBase": ${seedBase},\n "jobs": ${ledger.jobs.size},\n "digests": {\n${lines.join(',\n')}\n }\n}\n`;
  JSON.parse(text);
  if (!writeGeneratedFile(resolve(REPO, out), text, { generator: 'oracle2/digest.mjs', label: out })) process.exitCode = 1;
  else console.log(`digest: ${out} (${ledger.jobs.size} digests)`);
} else if (checkFile) {
  const file = argument('--digest');
  if (!file) throw new Error('--check-ledger needs --digest FILE');
  const digests = JSON.parse(readFileSync(resolve(file), 'utf8')).digests;
  const ledger = readLedger(resolve(checkFile));
  const differing = [];
  for (const [id, { text }] of ledger.jobs) if (digests[id] !== sha256(text)) differing.push(id);
  for (const id of Object.keys(digests)) if (!ledger.jobs.has(id)) differing.push(`${id} (not in the ledger)`);
  console.log(`digest: ${ledger.jobs.size - differing.length} of ${Object.keys(digests).length} lines' sha256 are the digest's; ${differing.length} differ`);
  for (const id of differing.slice(0, 20)) console.log(`  differs: ${id}`);
  if (differing.length || !ledger.jobs.size) process.exitCode = 1;
} else {
  console.error('digest.mjs --digest-of LEDGER --out FILE | --check-ledger LEDGER --digest FILE');
  process.exitCode = 2;
}
