// The golden of slice G4-W0 (the dress record, HRPL v7's OUTFIT block: unity/Tools~/dressrecord.mjs, the reader
// unity/Assets/Hacs/Viewer/Frames/DressRecord.cs). Node 22, no change to src/.
//
//   node unity/Tools~/golden/dress.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/dress.json
//   node unity/Tools~/golden/dress.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// What is run: each pilot fight's world as the recorder makes it (replay.mjs `fights`, the same functions), and for each man the
// dress record the recorder writes (dressrecord.mjs dressRecord): his faction, his second weapon, and every leaf of his inputs
// (path, kind, text: a number as "<text> <bits>", golden/run.mjs f64). The Unity test reads each pilot's replay and matches every man's
// block leaf for leaf (key order too: the leaves are in the encoding's order). For the four small pilots the fight is also stepped, and
// the dress events (accessory, severed) are listed as the world pushed them: the frame is the step count they first appear after
// (replay.mjs collect), `fighter` the man it happened to, `piece` dressEventText. The Unity test checks the replay's events against them.
// Deterministic: a rerun writes the same bytes.

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, root } from './run.mjs';
import { DRESS_EVENTS, dressEventText, dressLeaves, dressRecord, dressRecordSource } from '../dressrecord.mjs';
import { PILOTS, fights, loadSource } from '../replay.mjs';
import { load } from './run.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'dress.json');
const STEP_HZ = 60;
const SMALL = new Set(['duel', 'staff', '2v2', 'mounted']);

const S = await loadSource();
const D = await dressRecordSource(load);
const specs = fights(S);

function make() {
  const men = [];
  const events = [];
  for (const key of PILOTS) {
    const { world, think } = specs[key].make();
    world.fighters.forEach((fighter, index) => {
      const record = dressRecord(D, fighter.body);
      men.push({ fight: key, index, name: fighter.body.inputs.name ?? '', faction: record.faction, second: record.second, leaves: dressLeaves(record.inputs, f64) });
    });
    if (!SMALL.has(key)) continue;
    // (frame 0: what the world was made with; frame k: after k steps. The same rule as replay.mjs collect.)
    let seen = 0;
    const collect = (frame) => {
      for (; seen < world.events.length; seen += 1) {
        const event = world.events[seen];
        if (!DRESS_EVENTS.has(event.kind)) continue;
        events.push({ fight: key, frame, kind: event.kind, fighter: event.fighter, piece: dressEventText(event) });
      }
    };
    collect(0);
    for (let step = 1; step <= specs[key].steps; step += 1) {
      think(world, 1 / STEP_HZ);
      S.step(world, 1 / STEP_HZ);
      collect(step);
    }
  }
  return `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/dress.mjs', men, events }, null, 1)}\n`;
}

const text = make();
if (process.argv.includes('--check')) {
  // (Ignoring line endings: the repo checks out CRLF on Windows, as genfile.mjs does.)
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text.replace(/\r\n/g, '\n');
  console.log(`dress.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`dress.json: ${text.length} bytes`);
