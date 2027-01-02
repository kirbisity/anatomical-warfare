// Writes the body records the body-shape tests place the skin on (records.json): the page's own body and base records (unity/Tools~/bodyrecord.mjs) of
// the armour kits' three test builds (Tools~/blender/assets/armour/common/dump_body.mjs VARIANTS). Reads the game's source, changes nothing.
//   node unity/dotnet-body/dump_records.mjs [preset]      (from the repository's root)
import { writeFileSync } from 'node:fs';
import { bodyRecord, bodyRecordSource, baseRecord, baseRecordSource, baseScalars } from '../Tools~/bodyrecord.mjs';

const load = (path) => import(new URL(`../../${path}`, import.meta.url).href);
const { buildBody, PRESETS } = await load('src/body.js');
const R = await bodyRecordSource(load);
const B = await baseRecordSource(load);
const preset = process.argv[2] ?? 'liRusong';
const VARIANTS = { standard: {}, slim: { frame: 'small', calories: -1250, exercise: 0.3 }, heavy: { frame: 'large', calories: 1500 } };
const round = (list) => list.map((v) => +v.toPrecision(9));
const out = {};
for (const [name, change] of Object.entries(VARIANTS)) {
  const base = { ...PRESETS[preset], outfit: { kind: 'mma', design: 0 } };
  if (change.frame) base.frame = change.frame;
  if (change.calories) base.calories += change.calories;
  if (change.exercise) base.exercise = change.exercise;
  const body = buildBody(base);
  const record = bodyRecord(R, body);
  const own = baseRecord(B, body, false);
  const crowd = baseRecord(B, body, true);
  out[name] = { flags: record.flags, heightM: record.heightM, neckIndex: record.neckIndex, lengths: record.lengths, segments: record.segments.flat(), scalars: round(baseScalars(own)), rings: round(own.rings), crowdScalars: round(baseScalars(crowd)), crowdRings: round(crowd.rings) };
}
writeFileSync(new URL('./records.json', import.meta.url), JSON.stringify(out));
