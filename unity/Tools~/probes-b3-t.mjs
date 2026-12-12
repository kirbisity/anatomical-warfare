// The level worlds the level tables are proven on (slice B3-T): every fight of the census corpus whose world holds the level modules' table
// objects by reference (unity/Tools~/census-byref.json `ran`: a fight holding a `levelmode/` path), at its first step's start, as
// stepdump.mjs records it (`--steps 1 --only before:step:begin`: the probe root `{ world, engine, memo, tables }`, the rows that ARE table
// objects listed with their paths, probe/identity.mjs). LevelTablesTests (Tests/Level) loads each with HACS's pack and checks that every row
// listed at a level module's path binds to the pack's own object, the stage definitions compared by value through every row below them.
//
//   node unity/Tools~/probes-b3-t.mjs           writes unity/Assets/Hacs/Sim/Tests/Probes~/b3-t/<fight>.json.gz and digest.json
//   node unity/Tools~/probes-b3-t.mjs --check   records again into a temporary folder; exit 1 unless every record's text is the same
//
// The fights (probe/corpus.mjs): level:testyard, level:dunnottar, level:pyongyangNight (createLevelWorld as main.js:5180 makes each stage),
// level:bandage (test/levelplayer.test.js's yard: a spread of TESTYARD, so its def is a new object and its parts TESTYARD's) and heard:whipping
// (test/dunnottarbosses.test.js's lasher: Dunnottar at seed 4). The census also lists scenario:pyongyang and story:pyongyang, which hold
// PYONGYANG_NIGHT inside a battle of places/pyongyang.js (B7, parked): left out, as the place is.
// A record is gzipped (level -9; the text is what is compared: gzip's bytes are zlib's); digest.json holds each text's sha256 and size.

import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmdirSync, unlinkSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync, gzipSync } from 'node:zlib';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b3-t');
const CHECK = process.argv.includes('--check');
const FIGHTS = ['level:testyard', 'level:dunnottar', 'level:pyongyangNight', 'level:bandage', 'heard:whipping'];
/** The census fights holding a level module's object that are left out, each with why. */
const WAITING = {
  'scenario:pyongyang': "B7 (parked): a battle on places/pyongyang.js's town, which holds PYONGYANG_NIGHT",
  'story:pyongyang': "B7 (parked): the story's battle on places/pyongyang.js's town, which holds PYONGYANG_NIGHT",
};
const lf = (text) => text.replace(/\r\n/g, '\n');
const sha256 = (text) => createHash('sha256').update(text, 'utf8').digest('hex');
const fileOf = (fight) => `${fight.replace(/:/g, '-')}.json.gz`;

// The census' fights that hold a level module's object must be these and the waiting ones: a new one is recorded here or named as waiting.
const census = JSON.parse(readFileSync(join(HERE, 'census-byref.json'), 'utf8'));
const holding = census.ran.filter((run) => run.held.some((path) => path.startsWith('levelmode/'))).map((run) => run.fight);
const listed = [...FIGHTS, ...Object.keys(WAITING)];
for (const fight of holding) if (!listed.includes(fight)) throw new Error(`probes-b3-t: the census fight ${fight} holds a level module's object: record it or name it waiting`);
for (const fight of listed) if (!holding.includes(fight)) throw new Error(`probes-b3-t: ${fight} holds no level module's object in the census`);

/** Removes a folder stepdump.mjs wrote (its files, then each folder, none recursive). */
function clear(dir) {
  if (!existsSync(dir)) return;
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const path = join(dir, entry.name);
    if (entry.isDirectory()) clear(path);
    else unlinkSync(path);
  }
  rmdirSync(dir);
}

/** The record of `fight` (its text), made in a process of its own by stepdump.mjs. */
function record(fight, scratch) {
  const name = `corpus-${fight.replace(/:/g, '-')}`;
  execFileSync(process.execPath, [join(HERE, 'stepdump.mjs'), '--fight', name, '--steps', '1', '--only', 'before:step:begin', '--out', scratch], { stdio: ['ignore', 'ignore', 'inherit'] });
  const text = lf(readFileSync(join(scratch, name, 'step1', '000-before-begin.json'), 'utf8'));
  clear(join(scratch, name));
  return text;
}

const scratch = mkdtempSync(join(tmpdir(), 'probes-b3-t-'));
const digest = { generator: 'unity/Tools~/probes-b3-t.mjs', boundary: 'step 1, before:step:begin', waiting: WAITING, records: {} };
let differs = 0;
for (const fight of FIGHTS) {
  const text = record(fight, scratch);
  digest.records[fight] = { file: fileOf(fight), sha256: sha256(text), chars: text.length };
  const path = join(OUT, fileOf(fight));
  if (CHECK) {
    const have = existsSync(path) ? lf(gunzipSync(readFileSync(path)).toString('utf8')) : null;
    if (have !== text) {
      console.error(`probes-b3-t --check: ${fileOf(fight)} differs`);
      differs += 1;
    }
  } else {
    mkdirSync(OUT, { recursive: true });
    writeFileSync(path, gzipSync(Buffer.from(text, 'utf8'), { level: 9 }));
  }
  console.log(`${fight}: ${text.length} chars, sha256 ${digest.records[fight].sha256.slice(0, 16)}`);
}
rmdirSync(scratch);
const digestText = `${JSON.stringify(digest, null, 1)}\n`;
const digestPath = join(OUT, 'digest.json');
if (CHECK) {
  if (!existsSync(digestPath) || lf(readFileSync(digestPath, 'utf8')) !== digestText) {
    console.error('probes-b3-t --check: digest.json differs');
    differs += 1;
  }
  console.log(differs ? `probes-b3-t: ${differs} OUT OF DATE` : `probes-b3-t: ${FIGHTS.length} records up to date`);
  if (differs) process.exitCode = 1;
} else {
  writeFileSync(digestPath, digestText);
  console.log(`probes-b3-t: ${FIGHTS.length} records written`);
}
