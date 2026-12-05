// What the Unity port's lofted body (slice G2, unity/Assets/Hacs/Viewer/Body) needs of a man to build his skin as src/loftbody.js
// buildLoftBodySteps builds it: the body's own numbers (body.js buildBody: lengths, segments, height, neck), and the few things
// his outfit changes in the skin itself. One record, written by the recorder (replay.mjs, HRPL v2's BODY block) and by the golden
// tool (golden/loftbody.mjs), so the two can never disagree. Node 22, no change to src/.
//
// The outfit's part, each the source's own expression (src/loftbody.js):
//   gloved      :5858  `glovedFists(body.inputs)`: the forearm's skin runs to 0.74 of the forearm (into the glove), else 0.98
//   corset      :5035  `ARMOR_KINDS[look.armor?.kind]?.cinch`: the waist drawn in (LOFT.corset)
//   breastplate :5064-5065 the span of the trunk (t) carried by the chest bone alone (`abdomen`), or none
//   armoured    :5091  `Boolean(look.armor)`: gates the plain loft's painted ribs (:5100)
//   ribs        :5100-5101 the plain loft's painted ribs are wanted (a starved man, not armoured, LOFT.ribBand): NOT drawn by G2,
//                      recorded so the port can say so (its rings and tint need skinrules.js trunkRule, a later slice)
// The crowd's template: men drawn in a crowd (main.js rebuildViews: more than CROWD_DRAWING, 8, fighters, all but each side's lead,
// muster.js leadOf) who look alike share one baked body, stretched to each man's bones (render.js crowdView, crowdview.js
// stretchedInverses). A template is baked per crowdKey, but its points, bones and far body are those of the first template of
// its shape (render.js shareShape: crowdview.js crowdShapeKey, the key without the colours, the corner among them), so the body
// a crowd man is drawn with is the first non-lead man's, in the order they are built (main.js: the leads first, then the
// fighters' order), with his crowdShapeKey. `template` is that man's index (the man's own for a lead, or where nobody is drawn
// as a crowd). (shareShape also checks the two bakes' topologies are one; taken as so: one shape key, one outfit, one hair.)

/** The segments of body.segments the loft reads, in the record's order. */
export const SEGMENTS = ['trunk', 'lUpperArm', 'rUpperArm', 'lForearm', 'rForearm', 'lThigh', 'rThigh', 'lShank', 'rShank'];
/** The lengths of body.lengths the loft and the rig read (rig.js bindPoints, boneFrames), in the record's order. */
export const LENGTHS = ['ankle', 'shank', 'thigh', 'trunk', 'neckToHead', 'hipSpan', 'shoulderSpan', 'upperArm', 'forearmToFist', 'headRadius'];
/** The flag bits. */
export const FLAGS = { female: 1, gloved: 2, corset: 4, armoured: 8, breastplate: 16, ribs: 32 };

/** The modules the record reads (loaded once by the caller: the source is loaded the probes' way in the recorder). */
export async function bodyRecordSource(load) {
  const outfits = await load('src/outfits.js');
  const kinds = await load('src/armourkinds.js');
  const loft = await load('src/loftbody.js');
  const rules = await load('src/skinrules.js');
  const crowd = await load('src/crowdview.js');
  const muster = await load('src/muster.js');
  return { outfitOf: outfits.outfitOf, glovedFists: outfits.glovedFists, ARMOR_KINDS: kinds.ARMOR_KINDS, LOFT: loft.LOFT, rulesTraits: rules.rulesTraits, crowdShapeKey: crowd.crowdShapeKey, crowdKey: crowd.crowdKey, leadOf: muster.leadOf };
}

/** main.js rebuildViews: a fight of more than this many fighters draws all but each side's lead as a crowd. */
export const CROWD_DRAWING = 8;

/** A body's record: { flags, breastplate: [from, to] (0, 0: none), heightM, neckIndex, lengths[10], segments[9][4] }. */
export function bodyRecord(R, body) {
  const look = R.outfitOf(body.inputs).look;
  const kit = R.ARMOR_KINDS[look.armor?.kind];
  const breastplate = look.armor?.kind === 'plate' ? R.LOFT.plateBreastplate : kit?.rigidBreastplate ?? null;
  const armoured = Boolean(look.armor);
  let flags = 0;
  if (body.inputs.sex === 'female') flags |= FLAGS.female;
  if (R.glovedFists(body.inputs)) flags |= FLAGS.gloved;
  if (kit?.cinch) flags |= FLAGS.corset;
  if (armoured) flags |= FLAGS.armoured;
  if (breastplate) flags |= FLAGS.breastplate;
  if (!armoured && R.rulesTraits(body).ribs > R.LOFT.ribBand.from) flags |= FLAGS.ribs;
  return {
    flags,
    breastplate: breastplate ? [breastplate[0], breastplate[1]] : [0, 0],
    heightM: body.heightM,
    neckIndex: body.neckIndex,
    lengths: LENGTHS.map((name) => body.lengths[name]),
    segments: SEGMENTS.map((name) => {
      const segment = body.segments[name];
      return [segment.skinRadius, segment.muscleRadius, segment.tissue.muscle, segment.tissue.fat];
    }),
  };
}

/** Each fighter's crowd template (see above): the index of the fighter whose body he is drawn with. */
export function crowdTemplates(R, fighters) {
  if (fighters.length <= CROWD_DRAWING) return fighters.map((_, index) => index);
  // (main.js:746, the high tier's `both` leads, each side's first man: state.lead { red: 0, blue: 0 }.)
  const leads = new Set(['red', 'blue'].map((corner) => R.leadOf(fighters, corner, 0)?.id));
  const first = new Map();
  return fighters.map((fighter, index) => {
    if (leads.has(fighter.id)) return index;
    const key = R.crowdShapeKey(fighter);
    if (!first.has(key)) first.set(key, index);
    return first.get(key);
  });
}

/**
 * Each fighter's crowd colouring (HRPL v11): the index of the first fighter with his crowdKey (crowdview.js crowdKey: the shape and the colours;
 * render.js buildFighterView bakes one template per key, with the first man's body, and another of the same shape only re-cuts its colours).
 * A lead, or a fight of CROWD_DRAWING or fewer, is drawn in full: his own index. `template` (above) is the same for a shape (crowdShapeKey).
 */
export function crowdColourings(R, fighters) {
  if (fighters.length <= CROWD_DRAWING) return fighters.map((_, index) => index);
  const leads = new Set(['red', 'blue'].map((corner) => R.leadOf(fighters, corner, 0)?.id));
  const first = new Map();
  return fighters.map((fighter, index) => {
    if (leads.has(fighter.id)) return index;
    const key = R.crowdKey(fighter);
    if (!first.has(key)) first.set(key, index);
    return first.get(key);
  });
}

// ---- The base body's record (slice G3: unity/Assets/Hacs/Viewer/Body/BaseBody.cs, HRPL v3's BASE block) ---------------------------------------
//
// What the C# base body needs of a man that the loft's ring makers hold (sculpt.js, skinrules.js: not ported), each the source's own
// expression (src/loftbody.js :6175 addBaseSkin's arguments, :3384-3395, :3450-3495; src/basebody.js):
//   rings        loftbody.js :5131-6118 baseParts: each skin part's [depth, width, offset] at the 65 stops of its span (basebody.js
//                placeBaseBody's ringRows; the span is the baked rig's: gen-basebody.mjs), part by part in the baked order
//   relief       addBaseSkin :3385-3389: how much of the modelled muscle relief each part shows (1 all, 0 none), by part
//   armForms     baseArmForms :3463-3465: muscle and bony heights (m) of the upper arm and the forearm: [upper m, upper j, fore m, fore j]
//   shoulderKeep addBaseSkin :3392
//   starve       basebody.js baseStarvation; waste baseWasting; neckGirth baseNeckGirth; family baseFamilyWeights (7, BASE_BODY.family.builds'
//                order); across, apart baseFrame (:3291); wristToFist body.lengths.wristToFist
// A man drawn in full: baseRecord(B, body). A crowd man's (HRPL v11's crowd BASE block, slice G9a): baseRecord(B, body, true), on the crowd mesh
// (baseRigOf(sex, true), baseLoftOptions(true)): the same scalars, with no family (zeros), apart and across 1, no neck girth, no shoulder keep and no
// arm forms (loftbody.js :4988, :6175: lowDetail passes no rules).

/**
 * src/loftbody.js with one condition changed, loaded from a temporary copy (src/ is not touched): a build asked `base: { measure: true,
 * parts: true }` stops where `measure` stops (loftbody.js :6173, the rings known) but with the base mesh's joints (baseBindJoints) in place,
 * as a real base build has them. `measure` alone (baseRigOf's, for the reference body) leaves them out and builds the rings on the rig's own
 * straight A-pose; a fighter's real rings are on the model's joints (:4988-4994), which no exported function returns. Only :4944 differs.
 */
async function loftWithParts(load) {
  const { readFileSync, writeFileSync, mkdtempSync } = await import('node:fs');
  const { tmpdir } = await import('node:os');
  const { join } = await import('node:path');
  const { pathToFileURL } = await import('node:url');
  const here = (await import('node:url')).fileURLToPath(import.meta.url);
  const src = join(here, '..', '..', '..', 'src');
  let text = readFileSync(join(src, 'loftbody.js'), 'utf8');
  const from = 'const baseRig = base && !base.measure ? baseRigOf(';
  if (!text.includes(from)) throw new Error('src/loftbody.js :4944 has changed');
  text = text.replace(from, 'const baseRig = base && (!base.measure || base.parts) ? baseRigOf(');
  // `base.skipFit`: the base skin as it is placed (loftbody.js :6175), before the clothes are fitted over it (:6176 fitClothToBase moves
  // the skin's points where cloth lies on them: the wardrobe slice's).
  const fit = '    fitClothToBase(mesh, baseParts, armoured);';
  if (!text.includes(fit)) throw new Error('src/loftbody.js :6176 has changed');
  text = text.replace(fit, '    if (!base.skipFit) fitClothToBase(mesh, baseParts, armoured);');
  text = text.replaceAll(/from '\.\//g, `from '${pathToFileURL(src).href}/`);
  const file = join(mkdtempSync(join(tmpdir(), 'hacs-loft-')), 'loftbody-parts.mjs');
  writeFileSync(file, text, 'utf8');
  return import(pathToFileURL(file).href);
}

/** The modules the base record reads. */
export async function baseRecordSource(load) {
  const loft = await load('src/loftbody.js');
  const parts = await loftWithParts(load);
  const base = await load('src/basebody.js');
  const sculpt = await load('src/sculpt.js');
  const rules = await load('src/skinrules.js');
  return { ...loft, buildLoftBodyWithParts: parts.buildLoftBody, BASE_BODY: base.BASE_BODY, baseStarvation: base.baseStarvation, sculptTraits: sculpt.sculptTraits, SCULPT: sculpt.SCULPT, rulesTraits: rules.rulesTraits };
}

/** The base record's scalars, in the order the replay's BASE block and the golden write them (BaseRecord.SetScalars reads them). */
export const baseScalars = (record) => [record.apart, record.across, record.wristToFist, record.starve, record.waste, record.neckGirth, record.shoulderKeep, ...record.family, ...record.relief, ...record.armForms];

/** Which fighters are drawn in full (main.js rebuildViews: all of a fight of 8 or fewer, else each side's lead): the rest are a crowd's. */
export function drawnInFull(R, fighters) {
  if (fighters.length <= CROWD_DRAWING) return fighters.map(() => true);
  const leads = new Set(['red', 'blue'].map((corner) => R.leadOf(fighters, corner, 0)?.id));
  return fighters.map((fighter) => leads.has(fighter.id));
}

/** The rings' stops along a part (basebody.js BASE_BODY.stops). */
const STOPS = 64;
const TRAIT_OF = { trunk: 'trunk', neck: 'trunk', Upper: 'arm', Fore: 'fore', Thigh: 'thigh', Shin: 'shank' };

/** A man's base record: { apart, across, wristToFist, starve, waste, neckGirth, shoulderKeep, family[7], relief[10], armForms[4], rings[10 * 65 * 3] }. */
export function baseRecord(B, body, crowd = false) {
  const sex = body.inputs.sex === 'female' ? 'female' : 'male';
  const rig = B.baseRigOf(sex, crowd);
  const options = B.baseLoftOptions(crowd);
  const { baseParts } = B.buildLoftBodyWithParts(body, { ...options, base: { measure: true, parts: true } });
  // (A crowd's: no family of builds, breadth 1, no rules, no neck girth: loftbody.js :4988 and :6175's arguments for lowDetail.)
  const breadth = !crowd && B.BASE_BODY.family.use ? B.baseFrame(body, rig.height) : { apart: 1, across: 1 };
  const traits = B.sculptTraits(body);
  const smooth = (a, b, x) => { const u = Math.min(1, Math.max(0, (x - a) / (b - a))); return u * u * (3 - 2 * u); };
  const definedBy = (fat) => smooth(B.SCULPT.definedFrom, B.SCULPT.definedTo, fat);
  const relief = rig.names.map((name) => {
    const key = TRAIT_OF[name] ?? TRAIT_OF[name.slice(1)];
    const modelled = definedBy(rig.refTraits[key].fat);
    return modelled <= 0 ? 1 : Math.min(1, definedBy(traits[key].fat) / modelled);
  });
  const rules = B.rulesTraits(body);
  const shoulderKeep = crowd ? 0 : Math.min(1, rules.dev * rules.traits.arm.lean * Math.min(1, Math.max(0, (0.016 - rules.traits.arm.fat) / 0.011)));
  const spec = B.LOFT.armForms;
  const carried = spec.carried[sex];
  const shows = (R, key) => ({ muscle: R.dev * R.traits[key].lean * smooth(0.016, 0.005, R.traits[key].fat), bony: R.traits[key].bony });
  const own = { upper: shows(rules, 'arm'), fore: shows(rules, 'fore') };
  const ref = { upper: shows(rig.refRules, 'arm'), fore: shows(rig.refRules, 'fore') };
  const armForms = crowd ? [0, 0, 0, 0] : ['upper', 'fore'].flatMap((kind) => [spec.muscle * (own[kind].muscle - carried.muscle * ref[kind].muscle), spec.joint * (own[kind].bony - carried.joint * ref[kind].bony)]);
  const rings = rig.names.flatMap((name) => {
    const part = baseParts[name];
    const [from, to] = rig.spans[name];
    return Array.from({ length: STOPS + 1 }, (_, index) => {
      const t = from + ((to - from) * index) / STOPS;
      return [part.depth(t), part.width(t), part.offset(t)];
    }).flat();
  });
  return {
    apart: breadth.apart,
    across: breadth.across,
    wristToFist: body.lengths.wristToFist,
    starve: B.baseStarvation(body),
    waste: B.baseWasting(body),
    neckGirth: crowd ? 0 : B.baseNeckGirth(body),
    shoulderKeep,
    family: crowd ? new Array(7).fill(0) : B.baseFamilyWeights(body, rig.height),
    relief,
    armForms,
    rings,
  };
}

// ---- The crowd's record (slice G9a, HRPL v11): per fighter, the last of his header (after TACK) -----------------------------------------------
//
//   u16 colouring   crowdColourings: the fighter whose crowd BASE block his colouring is cut from (his own for a lead, or where nobody is a crowd)
//   u8 present      1 for the first man of a crowdKey who is drawn in a crowd (colouring his own index, not a lead): then
//   f64 scalars[28], f64 rings[1950]   as the BASE block's (baseScalars of baseRecord(B, body, true))
//
// What a reader that does not want it does: skipCrowd.

/** Where a v11 crowd block ends; `at` its start in `raw` (a Buffer). */
export function skipCrowd(raw, at) {
  at += 2;
  if (!raw[at++]) return at;
  return at + (28 + 1950) * 8;
}

/** Write one fighter's crowd block (`out`: the recorder's Writer); `record` a baseRecord(B, body, true), or null. */
export function writeCrowd(out, colouring, record) {
  out.u16(colouring);
  if (!record) {
    out.u8(0);
    return;
  }
  out.u8(1);
  for (const v of [...baseScalars(record), ...record.rings]) out.f64(v);
}
