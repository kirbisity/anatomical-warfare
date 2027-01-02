// Writes what the C# loft needs to dress a man outside Unity (dressed.json): for each outfit and build, the page's own body record, base record (full and the
// crowd's) and dress record (unity/Tools~/bodyrecord.mjs, dressrecord.mjs; the dress as its replay bytes, base64). Reads the game's source, changes nothing.
//   node unity/dotnet-body/loft/dump_dressed.mjs <out.json> [kind:design ...]      (from the repository's root)
import { writeFileSync } from 'node:fs';
import { bodyRecord, bodyRecordSource, baseRecord, baseRecordSource, baseScalars } from '../../Tools~/bodyrecord.mjs';
import { dressRecord, dressRecordSource, encodeDress } from '../../Tools~/dressrecord.mjs';

const load = (path) => import(new URL(`../../../${path}`, import.meta.url).href);
const { buildBody, PRESETS } = await load('src/body.js');
const R = await bodyRecordSource(load);
const B = await baseRecordSource(load);
const D = await dressRecordSource(load);
const [, , out, ...asked] = process.argv;
const outfits = asked.length ? asked : ['mma:0', 'ashigaru:0', 'wokou:0', 'cantonVillager:0', 'lineInfantry:0', 'legionary:0', 'archer:0', 'commoner:0'];
const VARIANTS = { standard: {}, slim: { frame: 'small', calories: -1250, exercise: 0.3 }, heavy: { frame: 'large', calories: 1500 } };
const round = (list) => list.map((v) => +v.toPrecision(9));
const result = {};
for (const outfit of outfits) {
  const [kind, design] = outfit.split(':');
  for (const [name, change] of Object.entries(VARIANTS)) {
    const base = { ...PRESETS.liRusong, outfit: { kind, design: +design } };
    if (change.frame) base.frame = change.frame;
    if (change.calories) base.calories += change.calories;
    if (change.exercise) base.exercise = change.exercise;
    const body = buildBody(base);
    const record = bodyRecord(R, body);
    const own = baseRecord(B, body, false);
    const crowd = baseRecord(B, body, true);
    result[`${kind}:${design}:${name}`] = {
      flags: record.flags, breastplate: record.breastplate, heightM: record.heightM, neckIndex: record.neckIndex, lengths: record.lengths, segments: record.segments.flat(),
      scalars: round(baseScalars(own)), rings: round(own.rings), crowdScalars: round(baseScalars(crowd)), crowdRings: round(crowd.rings),
      dress: encodeDress(dressRecord(D, body)).toString('base64'),
    };
  }
}
writeFileSync(out, JSON.stringify(result));
console.log(Object.keys(result).length, 'men');
