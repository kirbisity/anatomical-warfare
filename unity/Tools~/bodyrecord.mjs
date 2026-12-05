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
  return { outfitOf: outfits.outfitOf, glovedFists: outfits.glovedFists, ARMOR_KINDS: kinds.ARMOR_KINDS, LOFT: loft.LOFT, rulesTraits: rules.rulesTraits, crowdShapeKey: crowd.crowdShapeKey, leadOf: muster.leadOf };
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
