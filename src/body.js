// Character → body model: bone, muscle and fat per body part, and the
// physical quantities the simulation runs on (particle masses, motor forces,
// collision radii). Every coefficient is a dial with its source beside it.

import { FIGHTER_KIND } from './filekinds.js';
import { ageing } from './aging.js';
import { boneTScore, caloriesForBodyFat, settleComposition, starvation } from './physiology.js';
import { gearTraits, OUTFITS } from './outfits.js';
import { PEOPLES } from './peoples.js';

export const PARTICLES = [
  'head', 'neck', 'lShoulder', 'rShoulder', 'lElbow', 'rElbow', 'lHand', 'rHand',
  'pelvis', 'lHip', 'rHip', 'lKnee', 'rKnee', 'lFoot', 'rFoot',
];
export const P = Object.fromEntries(PARTICLES.map((name, index) => [name, index]));

// Segments carry the tissue; each spans two particles (the head sits on one).
export const SEGMENTS = {
  head: { from: 'neck', to: 'head' },
  trunk: { from: 'pelvis', to: 'neck' },
  lUpperArm: { from: 'lShoulder', to: 'lElbow' },
  rUpperArm: { from: 'rShoulder', to: 'rElbow' },
  lForearm: { from: 'lElbow', to: 'lHand' },
  rForearm: { from: 'rElbow', to: 'rHand' },
  lThigh: { from: 'lHip', to: 'lKnee' },
  rThigh: { from: 'rHip', to: 'rKnee' },
  lShank: { from: 'lKnee', to: 'lFoot' },
  rShank: { from: 'rKnee', to: 'rFoot' },
};

// Share of each tissue carried by each segment. Muscle and bone follow the
// Dempster segment fractions (Winter, Biomechanics of Human Movement); fat
// sits mostly on the trunk and thighs; "other" (organs, skin, blood) mostly
// in the trunk and head. Hands and feet are folded into forearm and shank.
const SHARE = {
  muscle: { head: 0.03, trunk: 0.44, upperArm: 0.032, forearm: 0.024, thigh: 0.13, shank: 0.073 },
  bone: { head: 0.16, trunk: 0.34, upperArm: 0.035, forearm: 0.03, thigh: 0.1, shank: 0.085 },
  fat: { head: 0.02, trunk: 0.57, upperArm: 0.035, forearm: 0.015, thigh: 0.11, shank: 0.04 },
  other: { head: 0.12, trunk: 0.74, upperArm: 0.02, forearm: 0.015, thigh: 0.025, shank: 0.015 },
};
const DENSITY = { muscle: 1060, bone: 1850, fat: 900, other: 1050 };

// Lengths as fractions of standing height (Drillis & Contini 1966); the arms and shoulders are ARM_LENGTHS', by sex.
const LENGTH = {
  ankle: 0.039, shank: 0.246, thigh: 0.245, trunk: 0.27, neckToHead: 0.115,
  hipSpan: 0.1, headRadius: 0.055,
};
// How much higher the head's joint stands over the neck's than that table's neckToHead puts it, a fraction of standing height
// (10 mm on a man of 1.75 m): a longer neck. A build with a neck of its own (the apes) keeps it. The head's segment is as
// heavy as it was and as thick as on the table's length (its radii: the neck's capsule).
const NECK_RISE = 0.0057;
// The rig's stature over the stature given, for the men and women drawn on the base body (no fixed `build`). The remodel stood
// the drawn crown about 18 mm (1%) higher than before on a man of 1.82 m: the drawn head's lift over its seat (basebody.js
// BASE_BODY.head.lift, 8 mm) and the head joint's rise (NECK_RISE, 10 mm), so a man stood taller than the height he is given.
// The whole rig is his own figure 1% smaller, so his crown stands where it stood before the remodel. His mass, bone and
// composition are still those of his given height (the height is his, the overshoot was the drawing's), and so is his shape:
// what goes by mass over his size (the segments' sections, a limb's muscle a metre, the drawing's BMI, fat and lean indices:
// loftbody.js baseFamilyWeights, facemorph.js, sculpt.js) is read at `statureM` and scaled down with the rig, so he is drawn
// and moves as he was, 1% smaller. A fixed build (a robot, an animal) is drawn on its own model and keeps its stature.
const RIG_STATURE = 0.99;
// The arms and shoulders, fractions of standing height, one table per sex.
// - `upperArm`, the shoulder joint to the elbow: the man's is the base model's own (src/basebody-data.js joints, 0.1775).
//   ANSUR II (US Army, 2012; public tables, Penn State OpenLab) measures the arm between surface marks, acromion to radiale:
//   0.1909 of stature for men (4082), 0.1911 for women (1986). The acromion stands above the joint by a margin the survey does
//   not give, so the man's figure is not set from it; the woman's is the man's by the survey's ratio of the sexes (0.1911 /
//   0.1909). (Was her model's own, 0.1623: 8.5% under the man's, where the survey has her 0.1% over.)
// - `elbowToWrist`: ANSUR II's radiale to stylion (the elbow's joint line to the wrist's), 0.1525 of stature for men and
//   0.1482 for women. (Were the models' own elbow to wrist, 0.1422 and 0.1300.)
// - `wristToFist`, the wrist to the fist's middle, the point the game's fist is (and its hand drawn on): ANSUR II's hand length
//   less the fingertip's reach past the centre of a gripped bar (forearm-hand length less forearm-centre of grip length,
//   both from the back of the elbow), 0.0354 of stature for men and 0.0362 for women: a third of the hand's length. (Was the
//   drawn hand's heel to its point, 0.0117: the fist sat 4 to 6 cm short of where the hand's bones put it.)
// - `forearmToFist` is the two.
// - `shoulderSpan` between the shoulder joints, narrower than the models' (male 0.2022, female 0.1914).
// Were Drillis & Contini's 0.186 and 0.19 for both, and 0.2 (x 0.92 for a woman); sized down to the base models on 2026-11-11.
// The arm's reach (upper arm and forearm to the fist, a share of height) the game's blows were timed and its fights spaced
// at: Drillis & Contini's 0.186 + 0.19. A body's `reachScale` is its own reach over this at its height; the tests that place two
// men at a measured distance shorten it by this much. Nothing in the simulation reads it: a blow's timing is the move's own
// (moves.js), and the fist's top speed is set per metre of arm (BODY.topSpeedPerMetre), so a shorter arm is slower at the fist
// by the same share and straightens in about the same time.
export const REACH_REFERENCE = 0.376;
export const ARM_LENGTHS = {
  male: { upperArm: 0.1775, elbowToWrist: 0.1525, wristToFist: 0.0354, shoulderSpan: 0.19 },
  female: { upperArm: 0.1775 * (0.1911 / 0.1909), elbowToWrist: 0.1482, wristToFist: 0.0362, shoulderSpan: 0.17 },
};

export const FRAMES = {
  small: { lean: 0.94, bone: 0.88, width: 0.94 },
  medium: { lean: 1, bone: 1, width: 1 },
  large: { lean: 1.07, bone: 1.12, width: 1.07 },
};

export const BODY = {
  // How much harm everyone takes before it tells — chin, brain strain,
  // fractures, worn-out tissue, cuts through, blood lost — as a share of the
  // figures below. Lower means fists and weapons alike end fights sooner;
  // nothing in the physics (masses, forces, impulses, knockback) changes.
  // 0.47 (was 0.55): every blow told too little, blunt, cut and thrust alike (the user's call, 2026-11-09): each a sixth more.
  toughness: 0.47,
  // The chin's own share (in place of `toughness`): the head speed change that drops a man. At 0.47 it was ~1.35 m/s for an
  // average man, under the ~2-3 m/s an Olympic boxer's punch gives a dummy's head (Walilko et al. 2005), so an average punch
  // knocked a man down and a mace through a padded helmet knocked him out cold. 0.8: ~2.3 m/s, an average punch at the knockdown
  // line, out cold (WORLD.knockout.overChin) from ~4.3 m/s, short of the ~7 m/s of the NFL's concussions (Pellman et al. 2003).
  // Blows still add up (concussionCapacity), and a hook or an uppercut still twists the head more (rotationalFactor). The
  // user's call, 2026-11-10 (the moderate of the two offered; the literature's ~3 m/s the other).
  chinToughness: 0.8,
  // Lean mass that is not skeleton or skeletal muscle: organs, skin, blood.
  // A share of lean (so it shrinks in starvation) plus a little per kg of
  // fat (a bigger body needs bigger organs). Leaves ~32 kg of muscle in a
  // healthy 80 kg man and ~11 kg in a 28 kg starving one.
  organShareOfLean: 0.33,
  armHypertrophy: 0.6, // arm muscle share multiplies by 1 + this × exercise^2.5
  limbWasting: 4, // limb muscle share divides by 1 + this × starvation
  organPerFatKg: 0.08,
  // The skeleton is sized by the frame, not by the muscle on it: ~11 kg for a
  // 1.75 m man of medium frame, scaling with height cubed. A thin fighter
  // carries the same bones as a muscular one of the same height, with less
  // muscle to move them: dead weight, so slower limbs.
  referenceBoneKg: { male: 11, female: 8.6 },
  referenceHeightM: 1.75,
  // Muscle is lost at ~0.5%/yr after thirty and fast fibres faster, so force
  // per kilogram falls too (Janssen 2000; Lexell 1995).
  muscleLossPerYear: 0.005,
  // Stiff joints slow a limb: at worst (joints 0) to this share of its speed.
  jointSpeedFloor: 0.7,
  boneLossPerYear: { male: 0.004, female: 0.008 },
  agingFrom: 30,
  // Peak motor force per kilogram of muscle that drives the particle. Set so
  // a trained heavyweight's straight right reaches ~9–10 m/s and an untrained
  // man's ~6–7 m/s, the ranges reported for boxers and novices.
  forcePerMuscleKg: { arm: 130, trunk: 26, leg: 30, neck: 900 },
  // Muscle force grows with its cross-section, so with mass to the 2/3: a
  // heavier limb's muscle does not keep up with the mass it must move. The
  // reference sizes are where the per-kilogram figures above hold exactly.
  allometryExponent: 2 / 3,
  referenceMuscleKg: { arm: 2.4, leg: 9, trunk: 14 },
  // Hill's force–velocity law: a muscle's force falls as it shortens faster,
  // to nothing at its top speed. That speed scales with fibre length, so with
  // limb length (m/s per metre of limb); trained fast fibres add to it. Short
  // limbs top out sooner — why very small fighters are not the fastest.
  topSpeedPerMetre: { arm: 42, leg: 36 },
  // Bulkier muscle is more pennate: its fibres lie at a steeper angle to the tendon, and only the cos θ share of their
  // shortening goes along it (Kawakami, Abe & Fukunaga 1993, J Appl Physiol 74: 2740: triceps fibres at ~15° in untrained
  // men to 30-53° in bodybuilders, the angle growing with the muscle's thickness). Bulk is muscle kg per metre of limb over
  // the reference (a trained middleweight's arm, its fibres at `pennationDeg`); the angle's sine grows in proportion to it
  // (an ordinary man's arm ~16°, a heavyweight boxer's ~26°, a bodybuilder's ~36°, a sumo's ~49°, no steeper than
  // `pennationMaxDeg`), and the limb's top speed goes as cos θ over the reference's, never above it: a heavyweight's hand
  // loses ~5% of its ceiling, a bodybuilder's ~14%, a sumo's ~30%. The force grows with the muscle's section (allometryExponent)
  // and the limb's mass with its volume, so a heavier man hits harder with hands about as fast: elite boxers' punch speeds
  // differ little across the weight classes, the heavyweights' a few to ~15% slower (Walilko, Viano & Bir 2005, Br J Sports
  // Med 39: 710; tools/speed-curve.js). (Until 2026-12 a cost of 1/(1 + 14 (bulk − 1)²) stood here: a heavyweight's hand
  // ceiling half a middleweight's, a bodybuilder's an eighth, a plate knight 14% heavier at half his own.)
  referenceBulk: { arm: 3.5, leg: 9.5 },
  pennationDeg: 20,
  pennationMaxDeg: 60,
  hillCurvature: 1.0,
  kickForcePerMuscleKg: 95,
  neuralDriveBase: 0.55,
  neuralDriveTrained: 0.55,
  gloveKg: 0.34,
  // Bone fracture forces through a glove and hand wraps for a reference bone
  // density. Bare-bone cadaver figures (zygoma/orbit ~3–4 kN, metacarpals
  // ~2.5–3.5 kN) are raised for padding, so a fracture is a rare event in a
  // bout, as it is in the sport. The long bones through the flesh over them, against a broad blow (a shin, a fist, a
  // shaft: physics.js contactStress 1; a hammer's or a mace's narrow face presses harder, × its contactStress): the
  // forearm's bones near the skin (the parry fracture, ~2.5 kN bare), the humerus and the tibia in more, the femur deep in
  // the thigh's muscle (~7 kN bare across its shaft, Yoganandan; a car's bumper breaks the tibia at ~4.3 kN, Kerrigan et
  // al. 2003). Set over a heavyweight's low kick into the thigh (~7 kN, at toughness): a kick or a sword's flat bruises,
  // a war hammer's or a mace's blow breaks the bone where it lands (the user's call, 2026-11-09).
  fractureN: { face: 5200, hand: 5600, rib: 4800, Forearm: 7000, UpperArm: 11000, Shank: 14000, Thigh: 18000 },
  // A bone's strength on this body, over the reference bone's the figures above are for (a man of 1.75 m, medium frame,
  // young, T-score 0): boneStrength. Its material by its mineral, its section by his frame, sex and height, and the years.
  // - densityPower: bone's strength goes as the square of its density (Carter & Hayes 1977, J Bone Joint Surg 59-A: 954,
  //   compressive strength of bone against apparent density, cortical to trabecular): a T-score of -2.5 (mineral 0.75 of
  //   the young mean, at ~10% a standard deviation) leaves 0.56 of the strength, as whole femurs of the old and
  //   osteoporotic break in a fall at about half the load of the young (Courtney et al. 1995, J Bone Joint Surg 77-A: 387:
  //   3.4 against 7.2 kN). The starved lose mineral fastest (physiology.js boneTScore: anorexia's osteopenia, Grinspoon et
  //   al. 2000, Ann Intern Med 133: 790), so a starving man's bones break at about half a fed man's force.
  // - widthPower: a long bone broken across breaks in bending, by its section modulus over its length. The frame's bone
  //   mass (FRAMES `bone`) is its section's area at a height, and the modulus goes as the area to the 3/2 (the same shape,
  //   wider): a large frame's bones bear ~1.19, a small one's ~0.83. A woman's skeleton at a man's height is lighter
  //   (referenceBoneKg) and its bones narrower: the area's ratio (0.78) is taken as it is, her bones' width at one height
  //   being some 6-8% under his, not the 12% of the unadjusted figures. With height every width grows and the length too:
  //   modulus over length goes as height squared (a man of 1.93 m: 1.22; a woman of 1.55 m: 0.78).
  // - the years: cortical bone itself weakens from the mid-thirties, its strength by ~2-5% a decade and the energy it
  //   takes to break by ~7-12% (Burstein, Reilly & Martens 1976, J Bone Joint Surg 58-A: 82; McCalden et al. 1993, J Bone
  //   Joint Surg 75-A: 1193; Zioupos & Currey 1998, Bone 22: 57: its toughness falls faster than its strength), on top of
  //   the mineral lost (aging.js AGEING.bone, in the T-score). `strengthPerDecade` and `toughnessPerDecade` from `ageFrom`,
  //   to no less than `ageFloor` of a young bone's. A blow breaks a bone by its force against the strength and by the
  //   energy the bone can take up before it goes: an old bone's breaking load under a blow is the mean of the two (the
  //   root of their product), and what injury piles up in before it gives (its toughness) falls with the steeper.
  bone: { densityPower: 2, widthPower: 1.5, ageFrom: 35, strengthPerDecade: 0.04, toughnessPerDecade: 0.09, ageFloor: 0.3 },
};

/**
 * A body's bones against the reference bone's (BODY.bone): `mineral` (its density by the T-score), `section` (the frame,
 * the sex and the height), `strength` (what a slow load breaks it at), `toughness` (the energy it takes up before it
 * breaks) and `impact` (its breaking load under a blow), each 1 for the reference man. A fixed build (an animal, a
 * machine) is its frame and its own `bones`, as it was given.
 */
export function boneStrength(inputs, tScore, frame, build = null) {
  if (build) {
    const given = frame.bone * (build.bones ?? 1);
    return { mineral: 1, section: given, strength: given, toughness: given, impact: given };
  }
  const spec = BODY.bone;
  const mineral = Math.max(0.35, 1 + 0.1 * tScore);
  const sex = inputs.sex === 'female' ? BODY.referenceBoneKg.female / BODY.referenceBoneKg.male : 1;
  const section = frame.bone ** spec.widthPower * sex * (inputs.heightCm / 100 / BODY.referenceHeightM) ** 2;
  const decades = Math.max(0, (inputs.age ?? 27) - spec.ageFrom) / 10;
  const strong = Math.max(spec.ageFloor, 1 - spec.strengthPerDecade * decades);
  const tough = Math.max(spec.ageFloor, 1 - spec.toughnessPerDecade * decades);
  const sound = mineral ** spec.densityPower * section;
  return { mineral, section, strength: sound * strong, toughness: sound * tough, impact: sound * Math.sqrt(strong * tough) };
}

/** Default inputs, also the shape of a fighter file's `inputs`. */
export const DEFAULT_INPUTS = {
  name: 'Fighter', sex: 'male', heightCm: 180, frame: 'medium', age: 27,
  exercise: 0.4, calories: 2800, style: 'boxing',
  // How precisely he places his blows, apart from his body (0..1; 0.5 an ordinary trained man).
  skill: 0.5,
  look: { skinTone: 'medium', hairStyle: 'cleanShort', hairColor: '#20160f', facialHair: 'none', eyeColor: 'brown' },
};

// A preset of a people (peoples.js PEOPLES) gives his height, diet and training as his own difference from them (picked
// for size, fed better, drilled harder), so the whole people moves together, and the soldiers cast for its battles with it.

// `look` is appearance only; nothing in the simulation reads it.
export const PRESETS = {
  heavy: {
    name: 'Marcus "The Wall"', style: 'boxing', sex: 'male', heightCm: 193, frame: 'large', age: 29, exercise: 0.65, calories: 5740,
    look: { skinTone: 'deep', hairStyle: 'cornrows', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  light: {
    name: 'Leo Quickhands', style: 'kickboxing', sex: 'male', heightCm: 172, frame: 'small', age: 24, exercise: 0.81, calories: 4160,
    look: { skinTone: 'light', hairStyle: 'spiky', hairColor: '#6b4a2a', facialHair: 'none', eyeColor: 'blue' },
  },
  amateur: {
    name: 'Dave from Accounts', style: 'boxing', sex: 'male', heightCm: 180, frame: 'medium', age: 34, exercise: 0.1, calories: 2900,
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#a37a45', facialHair: 'stubble', eyeColor: 'green' },
  },
  veteran: {
    name: 'Old Sal', style: 'boxing', sex: 'male', heightCm: 182, frame: 'medium', age: 48, exercise: 0.48, calories: 3800,
    look: { skinTone: 'tan', hairStyle: 'buzz', hairColor: '#8d8d8d', facialHair: 'mustache', eyeColor: 'grey' },
  },
  contender: {
    name: 'Ana Ruiz', style: 'muayThai', sex: 'female', heightCm: 170, frame: 'medium', age: 26, exercise: 0.88, calories: 3810,
    look: { skinTone: 'medium', hairStyle: 'bun', hairColor: '#2a1a10', facialHair: 'none', eyeColor: 'hazel' },
  },
  // A character for every other style, dressed for it.
  street: {
    // A street fighter in a civilian's clothes: a brawler's skill, not his kit's (a civilian's 0.1).
    name: 'Vinnie Russo', style: 'street', sex: 'male', heightCm: 178, frame: 'medium', age: 31, exercise: 0.3, calories: 3100, skill: 0.3,
    outfit: { kind: 'casual', design: 0 },
    look: { skinTone: 'light', hairStyle: 'fade', hairColor: '#2a1a10', facialHair: 'stubble', eyeColor: 'brown' },
  },
  sumo: {
    name: 'Takanohana', style: 'sumo', sex: 'male', heightCm: 185, frame: 'large', age: 27, exercise: 0.7, calories: 7400,
    outfit: { kind: 'sumo', design: 0 },
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  mix: {
    name: 'Kai Moana', style: 'mix', sex: 'male', heightCm: 180, frame: 'medium', age: 26, exercise: 0.72, calories: 4400,
    outfit: { kind: 'sports', design: 0 },
    look: { skinTone: 'tan', hairStyle: 'spiky', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  unskilled: {
    name: 'Wat Tyler', style: 'unskilled', sex: 'male', heightCm: 172, frame: 'medium', age: 35, exercise: 0.5, calories: 3100,
    outfit: { kind: 'commoner', design: 0 }, accessories: ['headWrap'],
    look: { skinTone: 'light', hairStyle: 'midLong', hairColor: '#6b4a2a', facialHair: 'beard', eyeColor: 'green' },
  },
  // A clinch brawler: big, heavy-handed, an MMA veteran who grabs and swings.
  clinchBrawl: {
    name: 'Hank Doyle', style: 'clinchBrawl', sex: 'male', heightCm: 186, frame: 'large', age: 33, exercise: 0.7, calories: 5100,
    outfit: { kind: 'mma', design: 0 },
    look: { skinTone: 'light', hairStyle: 'buzz', hairColor: '#4a3020', facialHair: 'handlebar', eyeColor: 'grey' },
  },
  // Passive: no fight in him; covers up and gets away.
  passive: {
    name: 'Tom Hartley', style: 'passive', sex: 'male', heightCm: 176, frame: 'medium', age: 41, exercise: 0.15, calories: 2600,
    outfit: { kind: 'business', design: 0 },
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#6b4a2a', facialHair: 'none', eyeColor: 'blue' },
  },
  // An archer: the bow, side-on and keeping away; the wakizashi when closed with.
  bow: {
    name: 'Nasu no Yoichi', style: 'bow', sex: 'male', heightCm: 166, frame: 'medium', age: 24, exercise: 0.7, calories: 3390,
    outfit: { kind: 'samurai', design: 2 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  // An ashigaru archer: the yumi (WEAPONS.yumi) from the line, his short sword when closed with (STYLES.archerYumi). Not
  // dealt at random (`undealt`): the casts and battles stay as they were.
  archerYumi: {
    name: 'Sakuzaemon', style: 'archerYumi', sex: 'male', heightCm: 164, frame: 'medium', age: 30, exercise: 0.5, calories: 2730, undealt: true,
    outfit: { kind: 'ashigaru', design: 1 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'stubble', eyeColor: 'brown' },
  },
  // An English archer of Agincourt: the war bow of yew (WEAPONS.longbow, ~60 kg of draw), the padded jack and
  // kettle hat, a falchion at his belt; a boyhood at the butts in his shoulders.
  longbow: {
    name: 'Will Bowyer', style: 'longbow', sex: 'male', heightCm: 172, frame: 'medium', age: 27, exercise: 0.86, calories: 3900,
    outfit: { kind: 'archer', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'midLong', hairColor: '#6b4a2a', facialHair: 'stubble', eyeColor: 'blue' },
  },
  // A Swiss pikeman of the Italian wars: the 5 m pike, a breastplate and a kettle hat, a short sword for the press.
  pike: {
    name: 'Ueli Stauffacher', style: 'pike', sex: 'male', heightCm: 171, frame: 'large', age: 29, exercise: 0.8, calories: 3945,
    outfit: { kind: 'footman', design: 3 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'pageboy', hairColor: '#8a6a3a', facialHair: 'beard', eyeColor: 'grey' },
  },
  // A teppō gunner of the Saika: an ashigaru's kit, the matchlock, a
  // wakizashi (the kit's sidearm) for when they close.
  matchlock: {
    name: 'Suzuki Magoichi', style: 'matchlock', sex: 'male', heightCm: 168, frame: 'medium', age: 31, exercise: 0.6, calories: 3110,
    outfit: { kind: 'ashigaru', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'stubble', eyeColor: 'brown' },
  },
  // Ming soldiers: a garrison spearman in his padded coat and red wrap; a
  // garrison man with the dao; a brigandine man with sword and shield; a
  // brigandine gunner; Liu Ting, the general famed for his heavy blade.
  mingSpear: {
    name: 'Wang Er', style: 'spear', sex: 'male', heightCm: PEOPLES.ming.heightCm + 2, frame: 'medium', age: 26, exercise: PEOPLES.ming.exercise, calories: PEOPLES.ming.calories,
    outfit: { kind: 'mingGarrison', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'stubble', eyeColor: 'brown' },
  },
  // A Ming garrison archer with the Ming composite bow (WEAPONS.chineseBow, STYLES.mingBow). Not dealt at random (`undealt`).
  mingBow: {
    name: 'Wang Wu', style: 'mingBow', sex: 'male', heightCm: PEOPLES.ming.heightCm + 2, frame: 'medium', age: 27, exercise: PEOPLES.ming.exercise + 0.05, calories: PEOPLES.ming.calories + 100, undealt: true,
    outfit: { kind: 'mingGarrison', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'stubble', eyeColor: 'brown' },
  },
  mingDao: {
    name: 'Zhang San', style: 'dao', sex: 'male', heightCm: PEOPLES.ming.heightCm + 3, frame: 'medium', age: 29, exercise: PEOPLES.ming.exercise + 0.05, calories: PEOPLES.ming.calories + 100,
    outfit: { kind: 'mingGarrison', design: 1 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown' },
  },
  swordShield: {
    name: 'Chen Bao', style: 'swordShield', sex: 'male', heightCm: PEOPLES.ming.heightCm + 5, frame: 'medium', age: 30, exercise: PEOPLES.ming.exercise + 0.12, calories: PEOPLES.ming.calories + 600,
    outfit: { kind: 'mingBrigandine', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  mingMatchlock: {
    name: 'Zhao Liu', style: 'matchlock', sex: 'male', heightCm: PEOPLES.ming.heightCm + 2, frame: 'medium', age: 33, exercise: PEOPLES.ming.exercise + 0.05, calories: PEOPLES.ming.calories + 100,
    outfit: { kind: 'mingBrigandine', design: 1 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown' },
  },
  // A wolf-brush man of Qi Jiguang's army: a Yiwu miner, drilled, in his elite infantry's kit, the photograph's olive (the langxian went to the strongest men of a squad).
  langxian: {
    name: 'Feng Da', style: 'langxian', sex: 'male', heightCm: PEOPLES.ming.heightCm + 3, frame: 'medium', age: 27, exercise: PEOPLES.ming.exercise + 0.18, calories: PEOPLES.ming.calories + 400,
    outfit: { kind: 'mingEliteInfantry', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'stubble', eyeColor: 'brown' },
  },
  guandao: {
    name: 'Liu Ting', style: 'guandao', sex: 'male', heightCm: PEOPLES.ming.heightCm + 12, frame: 'medium', age: 40, exercise: PEOPLES.ming.exercise + 0.1, calories: PEOPLES.ming.calories + 500,
    outfit: { kind: 'mingElite', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  // Li Rusong (1549–1598), the Liaodong general who led the Ming relief into Korea (1593) and its cavalry at Byeokjegwan,
  // at 44: a big man of a border family of generals, in his household men's harness on the pick of the border horses,
  // with the horseman's long spear (STYLES.mingLance).
  liRusong: {
    name: 'Li Rusong', style: 'mingLance', sex: 'male', heightCm: PEOPLES.ming.heightCm + 8, frame: 'large', age: 44, exercise: PEOPLES.ming.exercise + 0.15, calories: PEOPLES.ming.calories + 700,
    outfit: { kind: 'mingElite', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  // The Eight Banners of the Later Jin (Sarhu, 1619): a banner archer of the Plain Yellow with the heavy Manchu bow
  // and the saber at his belt; a big man of the Bordered Red with the guandao; Yangguri, the commander of Nurhaci's
  // guard, a Bayara in the heavy coat, with the banners' heavy spear (the bow his to choose). Jurchen hunters and herders fed on meat and grain, at the bow
  // and on horse from boyhood: a little taller and harder than the Ming's men, not giants (PEOPLES.jurchen; `exercise`, `calories`).
  bannerBow: {
    name: 'Hūsun', style: 'manchuBow', sex: 'male', heightCm: PEOPLES.jurchen.heightCm + 4, frame: 'medium', age: 28, exercise: PEOPLES.jurchen.exercise + 0.05, calories: PEOPLES.jurchen.calories + 500,
    outfit: { kind: 'bannerArmour', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'queue', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown' },
  },
  bannerGuandao: {
    name: 'Baturu', style: 'guandao', sex: 'male', heightCm: PEOPLES.jurchen.heightCm + 9, frame: 'large', age: 31, exercise: PEOPLES.jurchen.exercise + 0.07, calories: PEOPLES.jurchen.calories + 900,
    outfit: { kind: 'bannerArmour', design: 5 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'queue', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  bayara: {
    name: 'Yangguri', style: 'bayaraLance', sex: 'male', heightCm: PEOPLES.jurchen.heightCm + 6, frame: 'large', age: 40, exercise: PEOPLES.jurchen.exercise + 0.1, calories: PEOPLES.jurchen.calories + 800,
    outfit: { kind: 'bayara', design: 1 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'queue', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown' },
  },
  // A Bayara who keeps to the heavy Manchu bow (the guard's archers, the bow his before the spear: STYLES.bayaraBow).
  bayaraBow: {
    name: 'Darhan', style: 'bayaraBow', sex: 'male', heightCm: PEOPLES.jurchen.heightCm + 5, frame: 'large', age: 33, exercise: PEOPLES.jurchen.exercise + 0.1, calories: PEOPLES.jurchen.calories + 700,
    outfit: { kind: 'bayara', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'queue', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  // Chen Fake, the Chen-style tai chi master: slight, old, rooted.
  taichi: {
    name: 'Chen Fake', style: 'taichi', sex: 'male', heightCm: 171, frame: 'medium', age: 52, exercise: 0.55, calories: 3290,
    outfit: { kind: 'kungfu', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'cleanShort', hairColor: '#4a4a48', facialHair: 'beard', eyeColor: 'brown' },
  },
  // A Hong Kong martial artist of the 1960s-70s (jeet kune do): 172 cm and lean, ~62 kg, trained daily to the bone.
  martialArtist: {
    name: 'Chan Wai-keung', style: 'jeetKuneDo', sex: 'male', heightCm: 172, frame: 'small', age: 30, exercise: 0.95, calories: 3300, skill: 0.85,
    outfit: { kind: 'kungfu', design: 1 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'cleanShort', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown', faceRegion: 'chinese' },
  },
  // A taekwondo fighter: long legs, light.
  taekwondo: {
    name: 'Kim Min-jun', style: 'taekwondo', sex: 'male', heightCm: 181, frame: 'small', age: 23, exercise: 0.78, calories: 4325,
    outfit: { kind: 'dobok', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'cleanShort', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  // A judoka of the Kodokan: short and thick in the legs (1.72 m, ~79 kg), years on the mat.
  judo: {
    name: 'Saigo Shiro', style: 'judo', sex: 'male', heightCm: 172, frame: 'small', age: 26, exercise: 0.85, calories: 4500,
    outfit: { kind: 'judogi', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'cleanShort', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  // Tanzong, one of the thirteen Shaolin monks of the Tang tale, with the staff.
  staff: {
    name: 'Tanzong', style: 'staff', sex: 'male', heightCm: 172, frame: 'medium', age: 30, exercise: 0.74, calories: 4125,
    outfit: { kind: 'monk', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'bald', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  // "Oni" Kojima Yatarō of the Uesugi, with a kanabo.
  // Short and sturdy, built like the oni his armour shows: a wide frame,
  // a heavy body carrying fat over muscle, and the slower for it.
  kanabo: {
    name: 'Kojima Yatarō', style: 'kanabo', sex: 'male', heightCm: 168, frame: 'large', age: 36, exercise: 0.7, calories: 4885,
    outfit: { kind: 'samuraiTosei', design: 5 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  // Legends of an earlier age, one to a faction: Wanyan Wuzhu, the Jin prince
  // (squat and massive, ~100 kg on 173 cm, an iron pagoda of a man),
  // who led the Iron Pagoda (1140), with the heavy spear and the wolf-tooth mace at his saddle (his kit's sidearm:
  // outfits.js ironPagoda); Subutai, Chinggis Khan's general, in the
  // kheshig's armour; Turgut Alp, one of Osman's companions (c. 1300).
  ironPagoda: {
    name: 'Wanyan Wuzhu', style: 'jinLance', hero: true, sex: 'male', heightCm: 173, frame: 'large', age: 38, exercise: 0.6, calories: 4550, skill: 0.6,
    outfit: { kind: 'ironPagoda', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'queue', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  kheshig: {
    // The Khan's guard rode as heavy archers first: a quick volley, then in with the sabre (his own, carried with the leather lamellar).
    name: 'Subutai', style: 'kheshigBow', hero: true, sex: 'male', heightCm: 168, frame: 'large', age: 44, exercise: 0.65, calories: 4070,
    outfit: { kind: 'steppeMedium', design: 0 }, accessories: [], sidearm: 'saber',
    look: { skinTone: 'lightTan', hairStyle: 'kegul', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown' },
  },
  gaziAlp: {
    name: 'Turgut Alp', style: 'kilijShield', sex: 'male', heightCm: 180, frame: 'large', age: 36, exercise: 0.95, calories: 5250,
    outfit: { kind: 'gaziAlp', design: 0 }, accessories: [],
    look: { skinTone: 'tan', hairStyle: 'buzz', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  // Crossbowmen. Ottone Doria led the Genoese crossbowmen at Crécy (1346);
  // Li Si, a Ming garrison crossbowman (the plain "John Doe" of Chinese
  // names); Li Ling, the Han general whose five thousand foot crossbowmen
  // held off the Xiongnu for days in 99 BC, with the jian at his side.
  crossbow: {
    name: 'Ottone Doria', style: 'crossbow', sex: 'male', heightCm: 171, frame: 'medium', age: 34, exercise: 0.6, calories: 3745,
    outfit: { kind: 'footman', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'pageboy', hairColor: '#2a1a10', facialHair: 'stubble', eyeColor: 'brown' },
  },
  mingCrossbow: {
    name: 'Li Si', style: 'nu', sex: 'male', heightCm: PEOPLES.ming.heightCm + 2, frame: 'medium', age: 29, exercise: PEOPLES.ming.exercise + 0.05, calories: PEOPLES.ming.calories,
    outfit: { kind: 'mingGarrison', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  hanCrossbow: {
    name: 'Li Ling', style: 'nu', sex: 'male', heightCm: 170, frame: 'medium', age: 35, exercise: 0.7, calories: 3795,
    outfit: { kind: 'hanSoldier', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown' },
  },
  // Pei Min (8th century), the Tang general called the Sword Saint: his
  // sword dance was one of the "three wonders" of Xuanzong's court (with Li
  // Bai's poems and Zhang Xu's script), and he fought with the jian on the
  // frontier. The wuxia hero: no armour, tall, strong, very quick.
  // (His build and look the user's, 2026-11-19: leaner, long hair loose, clean-shaven, a fair face of China.)
  wuxia: {
    name: 'Pei Min', style: 'wuxia', sex: 'male', heightCm: 180, frame: 'medium', age: 30, exercise: 0.72, calories: 4400, skill: 1,
    outfit: { kind: 'wuxia', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'long', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown', faceShape: null, faceRegion: 'chinese', skinShade: 1.4 },
  },
  // Takayama Ukon (1552-1615), the Christian daimyō (Justo, baptised at twelve): lord of Takatsuki, a captain of Nobunaga's and
  // Hideyoshi's, who gave up his domain in 1587 rather than his faith, and died in exile in Manila. In the nanban dō gusoku
  // (OUTFITS.samuraiTosei's nanbanDo set), the yari a mounted lord fought with; the katana at his belt. Mid-thirties, a
  // samurai's build.
  nanbanLord: {
    // A big man for a lord fed and trained from boyhood: 174 cm, a large frame, 4300 kcal (was 167 cm, medium, 3720: 72 kg, lighter
    // than the Ōdachi Champion he should match). The user's call, 2026-11-28.
    name: 'Takayama Ukon', style: 'yari', sex: 'male', heightCm: 174, frame: 'large', age: 35, exercise: 0.7, calories: 4300,
    outfit: { kind: 'samuraiTosei', design: 8 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'sakayaki', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown', faceRegion: 'japanese' },
  },
  // Tsukahara Bokuden (1489-1571), the Sword Saint (kensei) of the Kashima school: by the tradition, nineteen duels with live
  // blades and some thirty battles, never wounded but by arrows (the rōnin is Musashi). A big man for his day, lean and hard. No
  // armour, no helmet: a duellist in kosode and hakama, the katana in his hands.
  swordSaint: {
    name: 'Tsukahara Bokuden', style: 'katana', sex: 'male', heightCm: 180, frame: 'medium', age: 28, exercise: 0.78, calories: 3900, skill: 1,
    outfit: { kind: 'kensei', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'sakayaki', hairColor: '#120d0a', facialHair: 'stubble', eyeColor: 'brown', faceRegion: 'japanese' },
  },
  // Guan Yu (d. 220), the Three Kingdoms general of the Romance: "nine chi
  // tall", a face the colour of a ripe jujube (here a ruddy tan, a soldier's
  // weathered face, not the opera's red), a beard two chi long, a green robe
  // over his armour, the Green Dragon Crescent Blade. A legend, like the Iron
  // Pagoda: tall and heavy here, not nine chi.
  guanYu: {
    name: 'Guan Yu', style: 'guanYu', hero: true, sex: 'male', heightCm: 187, frame: 'large', age: 45, exercise: 0.58, calories: 4200,
    outfit: { kind: 'guanYu', design: 0 }, accessories: [],
    look: { skinTone: 'tan', faceColor: '#b06c48', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'longBeard', eyeColor: 'brown' },
  },
  // The steppe of the 1400s: Esen Taishi of the Oirats, who captured the Ming
  // emperor at Tumu (1449); Mandukhai Khatun, who led the Mongols in armour in
  // the 1470s–90s; an Oirat archer and a lancer.
  maceShield: {
    name: 'Esen Taishi', style: 'maceShield', sex: 'male', heightCm: 170, frame: 'large', age: 42, exercise: 0.6, calories: 4095,
    outfit: { kind: 'steppeMedium', design: 2 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'kegul', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  saber: {
    name: 'Mandukhai Khatun', style: 'saberShield', sex: 'female', heightCm: 159, frame: 'large', age: 30, exercise: 0.7, calories: 3290,
    outfit: { kind: 'kheshig', design: 1 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'nativeBraids', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  steppeBow: {
    name: 'Bayar', style: 'steppeBow', sex: 'male', heightCm: 168, frame: 'large', age: 26, exercise: 0.7, calories: 4145,
    outfit: { kind: 'steppeLight', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'kegul', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  saberShield: {
    name: 'Ganbold', style: 'kheshigBow', sex: 'male', heightCm: 168, frame: 'large', age: 29, exercise: 0.65, calories: 4015,
    outfit: { kind: 'kheshig', design: 0 }, accessories: [], sidearm: 'mace',
    look: { skinTone: 'lightTan', hairStyle: 'kegul', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown' },
  },
  // Konchak (fl. 1170s-1200s), khan of the Don Cumans, who took Prince Igor of Novgorod-Seversky on the Kayala in
  // 1185 (the Igor Tale's 'Konchak's men'), at about forty, in his retinue's masked helmet and plated mail: a steppe
  // rider of the Kipchak kurgans' measure (~167 cm, broad and hard from the saddle), the long hair and moustache of the
  // Cuman stone figures; the Rus' named them Polovtsy, the pale ones, and the chroniclers saw many fair or brown-haired.
  cuman: {
    name: 'Konchak', style: 'cumanBow', sex: 'male', heightCm: 177, frame: 'large', age: 40, exercise: 0.92, calories: 5050,
    outfit: { kind: 'cumanHeavy', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'kegul', hairColor: '#4a3020', facialHair: 'mustache', eyeColor: 'brown' },
  },
  // Salah ad-Din Yusuf ibn Ayyub (1137–1193), Kurdish sultan of Egypt and
  // Syria, at fifty, the summer of Hattin (1187): of middle height, spare and
  // hard from a life in the saddle (the Franks' and his own chroniclers'
  // man; ill with fevers in his last years, not yet), his beard full and
  // greying; the sayf, the turs, the kazaghand over his mail.
  saladin: {
    // His standard the Ayyubid yellow, when he leads.
    name: 'Saladin', style: 'saladin', hero: true, sex: 'male', heightCm: 181, frame: 'large', age: 50, exercise: 0.9, calories: 4900, standardColour: '#d8b030',
    outfit: { kind: 'saladin', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'cleanShort', hairColor: '#2e2620', facialHair: 'beard', eyeColor: 'brown' },
  },
  // The Ottomans: Ulubatlı Hasan, the Janissary who raised the banner on the
  // walls of Constantinople (1453); an azap archer; a heavy sipahi on foot.
  yatagan: {
    name: 'Ulubatlı Hasan', style: 'yatagan', sex: 'male', heightCm: 183, frame: 'large', age: 25, exercise: 0.96, calories: 5450,
    outfit: { kind: 'janissary', design: 0 }, accessories: [],
    look: { skinTone: 'tan', hairStyle: 'buzz', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown' },
  },
  azap: {
    name: 'Ali the azap', style: 'steppeBow', sex: 'male', heightCm: 175, frame: 'large', age: 24, exercise: 0.89, calories: 4475,
    outfit: { kind: 'azap', design: 0 }, accessories: [],
    look: { skinTone: 'tan', hairStyle: 'buzz', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  sipahi: {
    name: 'Davud the sipahi', style: 'maceShield', sex: 'male', heightCm: 181, frame: 'large', age: 34, exercise: 0.95, calories: 5350,
    outfit: { kind: 'ottomanHeavy', design: 0 }, accessories: [],
    look: { skinTone: 'tan', hairStyle: 'buzz', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  // A Ming elite with the three-eyed gun.
  threeEyed: {
    name: 'Ma Lin', style: 'threeEyed', sex: 'male', heightCm: PEOPLES.ming.heightCm + 4, frame: 'medium', age: 35, exercise: PEOPLES.ming.exercise + 0.18, calories: PEOPLES.ming.calories + 800,
    outfit: { kind: 'mingElite', design: 1 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown' },
  },
  // The conquest of Mexico: Hernán Cortés with the espada; Bernal Díaz,
  // rodelero and chronicler, with sword and buckler; and two of the Mexica,
  // an eagle warrior with the macuahuitl and a jaguar with the tepoztopilli.
  hidalgo: {
    name: 'Hernán Cortés', style: 'espada', sex: 'male', heightCm: 172, frame: 'medium', age: 35, exercise: 0.82, calories: 3950,
    outfit: { kind: 'conquistadorPlate', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#2a1d14', facialHair: 'beard', eyeColor: 'brown' },
  },
  rodelero: {
    name: 'Bernal Díaz', style: 'espadaRodela', sex: 'male', heightCm: 173, frame: 'large', age: 28, exercise: 0.84, calories: 3875,
    outfit: { kind: 'conquistadorQuilted', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'cleanShort', hairColor: '#2a1d14', facialHair: 'beard', eyeColor: 'brown' },
  },
  macuahuitl: {
    name: 'Cuauhtémoc', style: 'macuahuitl', hero: true, sex: 'male', heightCm: 167, frame: 'medium', age: 25, exercise: 0.77, calories: 4010,
    outfit: { kind: 'mexicaElite', design: 1 }, accessories: [],
    look: { skinTone: 'tan', hairStyle: 'midLong', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  tepoztopilli: {
    name: 'Ocelotl', style: 'tepoztopilli', sex: 'male', heightCm: 166, frame: 'medium', age: 27, exercise: 0.77, calories: 3960,
    outfit: { kind: 'mexicaElite', design: 0 }, accessories: [],
    look: { skinTone: 'tan', hairStyle: 'midLong', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  // Victorians: Lord Ashford with the rapier (a gentleman's fencing sword),
  // his wife with an Adams revolver (1851).
  rapier: {
    name: 'Lord Ashford', style: 'rapier', sex: 'male', heightCm: 178, frame: 'medium', age: 41, exercise: 0.4, calories: 3175,
    outfit: { kind: 'victorianGent', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'sidePart', hairColor: '#5a4a3a', facialHair: 'mustache', eyeColor: 'blue' },
  },
  revolver: {
    // A duellist with her revolver in a lady's gown: practised at the mark, not her kit's civilian 0.1 (skill steadies a shot).
    name: 'Lady Ashford', style: 'revolver', sex: 'female', heightCm: 163, frame: 'small', age: 29, exercise: 0.6, calories: 2550, skill: 0.45,
    outfit: { kind: 'victorianLady', design: 0 }, accessories: ['hairDecor'],
    look: { skinTone: 'light', hairStyle: 'victorianUpdo', hairColor: '#4a2a1a', facialHair: 'none', eyeColor: 'green' },
  },
  // Armed SWAT: an 80 kg officer with a service pistol, in the full kit.
  handgun: {
    name: 'Sgt. Dana Cole', style: 'handgun', sex: 'male', heightCm: 180, frame: 'medium', age: 34, exercise: 0.55, calories: 3720,
    outfit: { kind: 'swat', design: 0 },
    look: { skinTone: 'light', hairStyle: 'fade', hairColor: '#2a1a10', facialHair: 'stubble', eyeColor: 'blue' },
  },
  // The patrol officer: uniform and soft vest, the service pistol, the baton on his belt.
  police: {
    name: 'Officer Mike Kowalski', style: 'handgun', sex: 'male', heightCm: 178, frame: 'medium', age: 38, exercise: 0.45, calories: 3600,
    outfit: { kind: 'police', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#5a4a3a', facialHair: 'mustache', eyeColor: 'blue' },
  },
  // A SWAT breacher with the pump shotgun.
  shotgun: {
    name: 'Cpl. Marcus Hale', style: 'shotgun', sex: 'male', heightCm: 180, frame: 'large', age: 31, exercise: 0.66, calories: 4425,
    outfit: { kind: 'swat', design: 0 }, accessories: [],
    look: { skinTone: 'deep', hairStyle: 'buzz', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  // A special forces operator: the AR-15, a knife in reserve, the plate carrier and its load.
  rifle: {
    name: 'SSgt. Ryan Brooks', style: 'rifle', sex: 'male', heightCm: 178, frame: 'large', age: 32, exercise: 0.59, calories: 3975,
    outfit: { kind: 'specialForces', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#4a3020', facialHair: 'beard', eyeColor: 'green' },
  },
  // A modern infantry rifleman: the M4 (the AR-15 family), the combat uniform, helmet and plate carrier, and one frag
  // grenade (his kit's: outfits.js infantry). A young soldier of ordinary size, fit from the army's training, ~78 kg.
  // A British line infantryman of the 1830s-40s (the 18th Royal Irish and the 26th Cameronians at Canton and Amoy, 1841):
  // a tall man of the ranks, 176 cm (the user's call, 2026-11-26), hardened by drill and the march, on the ration and
  // what his pay bought (~4400 kcal); drilled to the bayonet (0.6). (Stronger and a little more skilled on the user's call, 2026-11-26: was exercise 0.82, 4150 kcal, 0.55.)
  lineInfantry: {
    name: 'Pte. Joseph Wood', style: 'flintlock', sex: 'male', heightCm: 176, frame: 'medium', age: 24, exercise: 0.88, calories: 4400, skill: 0.6,
    outfit: { kind: 'lineInfantry', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#4a3020', facialHair: 'none', eyeColor: 'blue' },
  },
  // A French cuirassier of 1812: taken at 1.76 m and over, the heaviest men of the cavalry, riding and drilling daily.
  cuirassier: {
    name: 'Jean Lefort', style: 'heavySword', sex: 'male', heightCm: 180, frame: 'large', age: 28, exercise: 0.7, calories: 4200,
    outfit: { kind: 'cuirassier', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#2a1a10', facialHair: 'handlebar', eyeColor: 'brown' },
  },
  // A Green Standard soldier of Guangdong, 1841: a southern Han man (peoples.js mingSouth), undernourished: the ration in
  // arrears and pocketed by his officers, opium among the camps (the Lianzhou campaign of 1832 lost, its troops' smoking
  // blamed), too weak, it was said, to draw a bow; the garrison's little drill (0.25).
  greenStandard: {
    name: 'Huang Fu', style: 'matchlock', sex: 'male', heightCm: 168, frame: 'medium', age: 30, exercise: 0.13, calories: 1650, skill: 0.25,
    outfit: { kind: 'greenStandard', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'queue', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown', faceRegion: 'chinese' },
  },
  // One of Feng Zicai's Guangxi braves (萃军), 1885: a southern man of the hills (peoples.js qing1841 brave), fed and
  // paid by his general and drilled by him, the dao for the charge over the wall at Zhennan Pass.
  guangxiBrave: {
    name: 'Wei Ah-sheng', style: 'dao', sex: 'male', heightCm: 167, frame: 'medium', age: 27, exercise: 0.47, calories: 2370, skill: 0.4,
    outfit: { kind: 'greenStandard', design: 4 }, accessories: [],
    look: { skinTone: 'tan', hairStyle: 'queue', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown', faceRegion: 'chinese' },
  },
  infantry: {
    name: 'Spc. Luis Herrera', style: 'rifle', sex: 'male', heightCm: 176, frame: 'medium', age: 23, exercise: 0.62, calories: 3600,
    outfit: { kind: 'infantry', design: 0 }, accessories: [],
    look: { skinTone: 'tan', hairStyle: 'fade', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  baton: {
    name: 'Officer Reyes', style: 'baton', sex: 'male', heightCm: 182, frame: 'medium', age: 33, exercise: 0.6, calories: 4250,
    outfit: { kind: 'swat', design: 0 },
    look: { skinTone: 'tan', hairStyle: 'buzz', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown' },
  },
  // A knight, trained to arms from boyhood and fed to it: strong, lean, ~85 kg.
  knight: {
    name: 'Sir Edric', style: 'longsword', sex: 'male', heightCm: 178, frame: 'large', age: 30, exercise: 0.68, calories: 4425,
    outfit: { kind: 'knight', design: 0 }, accessories: ['plume'],
    look: { skinTone: 'light', hairStyle: 'midLong', hairColor: '#c9a25e', facialHair: 'beard', eyeColor: 'blue' },
  },
  // Maximilian I (1459–1519), King of the Romans and Holy Roman Emperor, the
  // great jouster of his age (his own Freydal records 64 jousts and
  // tourneys), here about thirty, in the Gestech harness of the 1480s–90s
  // (the Stechzeug made for him by Lorenz Helmschmid of Augsburg): tall and
  // strong (his field armours fit a man of ~1.8 m), hunter and athlete, the
  // long brown hair and clean-shaven face of his portraits; on foot with the
  // war lance, the long sword at his side.
  maximilian: {
    name: 'Maximilian I', style: 'lance', hero: true, sex: 'male', heightCm: 182, frame: 'large', age: 30, exercise: 0.7, calories: 4500,
    outfit: { kind: 'tournament', design: 5 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'midLong', hairColor: '#5a3a22', facialHair: 'none', eyeColor: 'brown' },
  },
  // Makara Naotaka of the Asakura, who at Anegawa (1570) fought with a
  // five-shaku ōdachi (the Tarōtachi, ~1.75 m) against the Tokugawa: a big
  // man, as the sword wanted, but not a giant: 172 cm (was 177), still ~14 cm over a Sengoku samurai's mean (~158 cm); calories
  // eased with it (4150, was 4375) to keep the same build (BMI) rather than a heavier short man.
  odachi: {
    // 169 cm, a medium frame, 3900 kcal (was 172 cm, large, 4150): smaller than the Christian Daimyō. The user's call, 2026-11-28.
    name: 'Makara Naotaka', style: 'odachi', sex: 'male', heightCm: 169, frame: 'medium', age: 34, exercise: 0.68, calories: 3900,
    outfit: { kind: 'samuraiTosei', design: 1 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  // A Landsknecht Doppelsöldner with the zweihander (weapons.js zweihander, outfits.js landsknecht): the halberdier's build
  // (the roster's Ulrich Brandt: 172 cm, a working man's frame and fitness), so that the two weapons are the difference between
  // them; red-brown hair and a full beard, as the reenactor's clips show him.
  doppelsoeldner: {
    name: 'Jörg Gruber', style: 'zweihander', sex: 'male', heightCm: 172, frame: 'medium', age: 30, exercise: 0.5, calories: 3050,
    outfit: { kind: 'landsknecht', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#5a3220', facialHair: 'beard', eyeColor: 'blue' },
  },
  // A street thug with a baseball bat; a riot officer behind his shield.
  bat: {
    name: 'Tony Marchetti', style: 'bat', sex: 'male', heightCm: 180, frame: 'medium', age: 27, exercise: 0.45, calories: 3400,
    outfit: { kind: 'thug', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'buzz', hairColor: '#2a1a10', facialHair: 'stubble', eyeColor: 'brown' },
  },
  // A firefighter of an airport crash crew in his aluminized proximity suit and breathing set, his pike pole (the ceiling hook
  // on its 1.8 m pole, fought as a staff) in his hands.
  firefighter: {
    name: 'Lt. Joe Brennan', style: 'staff', sex: 'male', heightCm: 180, frame: 'large', age: 36, exercise: 0.6, calories: 4200,
    outfit: { kind: 'proximity', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#3a2a1c', facialHair: 'mustache', eyeColor: 'blue' },
  },
  riot: {
    name: 'Officer Dale Burke', style: 'riot', sex: 'male', heightCm: 183, frame: 'medium', age: 32, exercise: 0.6, calories: 4300,
    outfit: { kind: 'riot', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'buzz', hairColor: '#6b4a2a', facialHair: 'none', eyeColor: 'blue' },
  },
  // Rome, the early Empire: Gaius Valerius Crispus of the Eighth Legion (his
  // tombstone at Wiesbaden); Marcus Caelius, centurion of the Eighteenth,
  // fallen in the Teutoburg Forest (AD 9) aged 53, his tombstone showing
  // him in his mail, phalerae and torcs. Romans of the legions ran ~1.68 m.
  legionary: {
    name: 'Gaius Valerius Crispus', style: 'legionary', sex: 'male', heightCm: 171, frame: 'medium', age: 28, exercise: 0.75, calories: 4100,
    outfit: { kind: 'legionary', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'caesar', hairColor: '#2a1a10', facialHair: 'none', eyeColor: 'brown' },
  },
  centurion: {
    name: 'Marcus Caelius', style: 'centurion', sex: 'male', heightCm: 172, frame: 'medium', age: 53, exercise: 0.75, calories: 4150,
    outfit: { kind: 'centurion', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'caesar', hairColor: '#5a4a3a', facialHair: 'none', eyeColor: 'brown' },
  },
  // Joan of Arc (1412–31): about 1.58 m, nineteen at Orléans; in a full
  // white harness, bareheaded in the portraits, her hair cropped round; an
  // arming sword. She leads: on a side with a standard she bears it, as she
  // bore her white banner herself.
  joan: {
    name: 'Joan of Arc', style: 'joan', hero: true, sex: 'female', heightCm: 159, frame: 'medium', age: 18, exercise: 0.75, calories: 2735, leads: true, standardColour: '#f1ece0',
    outfit: { kind: 'joan', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'pageboy', hairColor: '#3a2416', facialHair: 'none', eyeColor: 'brown' },
  },
  // Odo de Saint-Amand (d. 1179), Marshal of the Kingdom of Jerusalem and
  // Grand Master of the Temple, taken at Marj Ayyun and dead in Saladin's
  // prison rather than ransomed: a brother-knight of the Order in its prime.
  templar: {
    name: 'Odo de Saint-Amand', style: 'templar', hero: true, sex: 'male', heightCm: 178, frame: 'large', age: 34, exercise: 0.68, calories: 4425,
    outfit: { kind: 'templar', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#3a2a1c', facialHair: 'beard', eyeColor: 'brown' },
  },
  // Minamoto no Tametomo (1139–1170), the great archer of the Hōgen
  // rebellion (1156): at seventeen strong beyond his size (168 cm, about the tallest of samurai of his day), his bow drawn by a
  // strength the chronicles made legend; ō-yoroi, the yumi, and the ōdachi
  // when a man came close.
  tametomo: {
    name: 'Minamoto no Tametomo', style: 'yumi', hero: true, sex: 'male', heightCm: 170, frame: 'large', age: 18, exercise: 0.74, calories: 4045,
    outfit: { kind: 'oyoroi', design: 0 }, accessories: ['crest'],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'stubble', eyeColor: 'brown' },
  },
  samurai: {
    name: 'Takeda Shingen', style: 'katana', sex: 'male', heightCm: 168, frame: 'medium', age: 34, exercise: 0.74, calories: 3875,
    outfit: { kind: 'samurai', design: 1 }, accessories: ['crest'],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown' },
  },
  // Miyamoto Musashi at Ganryūjima (1612, about 28): a rōnin on the road,
  // remembered as tall and strong for his day (about six shaku, ~180 cm), hard-trained
  // all his life (exercise 0.95, a large frame): the strength to swing a sword in each hand;
  // he goes in at a run (charging). He fights with both swords (nitō), the
  // school he founded (Niten Ichi-ryū): the katana in his right hand, the
  // wakizashi in his left.
  ronin: {
    name: 'Miyamoto Musashi', style: 'nito', hero: true, sex: 'male', heightCm: 178, frame: 'large', age: 28, exercise: 0.95, calories: 4400, charging: 2.5,
    outfit: { kind: 'ronin', design: 2 }, accessories: ['kasa'],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'mustache', eyeColor: 'brown' },
  },
  knife: {
    name: 'Ryo Kanda', style: 'knife', sex: 'male', heightCm: 175, frame: 'small', age: 29, exercise: 0.55, calories: 3100,
    outfit: { kind: 'yakuza', design: 0 }, accessories: ['hat'],
    look: { skinTone: 'lightTan', hairStyle: 'cleanShort', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  warhammer: {
    name: 'Gunnar Holt', style: 'warhammer', sex: 'male', heightCm: 190, frame: 'large', age: 36, exercise: 0.65, calories: 4875,
    outfit: { kind: 'knight', design: 0 }, accessories: ['plume'],
    look: { skinTone: 'light', hairStyle: 'long', hairColor: '#8a3a1c', facialHair: 'beard', eyeColor: 'grey' },
  },
  naginata: {
    name: 'Tomoe Gozen', style: 'naginata', sex: 'female', heightCm: 165, frame: 'medium', age: 27, exercise: 0.85, calories: 3975,
    outfit: { kind: 'samurai', design: 3 }, accessories: ['crest'],
    look: { skinTone: 'lightTan', hairStyle: 'long', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  // Musashibō Benkei (d. 1189), the sōhei of Mount Hiei who served
  // Minamoto no Yoshitsune: remembered as huge and immensely strong (the
  // tales make him over two metres; ~190 cm here), the naginata his
  // weapon, a lifetime of temple drill behind it (`skill`), and dead on his
  // feet at the Koromo river bridge, standing.
  sohei: {
    name: 'Musashibō Benkei', style: 'naginata', sex: 'male', heightCm: 190, frame: 'large', age: 30, exercise: 0.92, calories: 6200, skill: 0.95,
    outfit: { kind: 'sohei', design: 0 }, accessories: [],
    // Shaven-headed under the hood, the veil to his eyes.
    look: { skinTone: 'lightTan', hairStyle: 'bald', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  // A peasant up in arms with his hay fork (the rebels are built on him).
  spear: {
    name: 'Hob Miller', style: 'pitchfork', sex: 'male', heightCm: 171, frame: 'medium', age: 30, exercise: 0.5, calories: 3085,
    outfit: { kind: 'commoner', design: 0 }, accessories: ['headWrap'],
    look: { skinTone: 'tan', hairStyle: 'cleanShort', hairColor: '#2a1a10', facialHair: 'stubble', eyeColor: 'hazel' },
  },
  // A starving rebel with a hay fork, in rags torn open over his ribs (outfits.js `rags`). BMI 15 (43 kg at 170 cm, 4.7%
  // fat: the calories that settle there, physiology.js caloriesForWeight): his limbs wasted, his bones thin (T-score −2.2),
  // a third of his strength gone with the fat (aging.js starvation), little wind; next to no drill (`skill`, a levy's). Nothing
  // here makes him weak but his body. Not dealt at random (`undealt`): the casts and battles stay as they were.
  starved: {
    name: 'Starved Rebel', style: 'pitchfork', sex: 'male', heightCm: 171, frame: 'medium', age: 26, exercise: 0.2, calories: 1690, skill: 0.12, undealt: true,
    outfit: { kind: 'rags', design: 0, tear: { seed: 3, amount: 0.85, sleeve: 'l' } }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'midLong', hairColor: '#4a3a2a', facialHair: 'beard', eyeColor: 'grey' },
  },
  // An ashigaru spearman with his yari: Hob Miller's build, a foot soldier's drill.
  yari: {
    name: 'Gonbei', style: 'yari', sex: 'male', heightCm: 164, frame: 'medium', age: 30, exercise: 0.5, calories: 2730,
    outfit: { kind: 'ashigaru', design: 0 }, accessories: [],
    look: { skinTone: 'tan', hairStyle: 'sakayaki', hairColor: '#2a1a10', facialHair: 'stubble', eyeColor: 'hazel' },
  },
  // A gladiator armed as a Greek hoplite: spear, parma, a gladius in reserve
  // (all the arena's men squat and heavy: see below).
  hoplomachus: {
    name: 'Priscus', style: 'hoplomachus', sex: 'male', heightCm: 177, frame: 'large', age: 28, exercise: 0.62, calories: 4520,
    outfit: { kind: 'hoplomachus', design: 0 },
    look: { skinTone: 'tan', hairStyle: 'cleanShort', hairColor: '#1c130c', facialHair: 'beard', eyeColor: 'brown' },
  },  // The other five of the arena's kinds. Gladiators were squat and heavy,
  // fed fat on barley and beans (hordearii): a layer of fat over strong
  // muscle, against shallow cuts; big-framed, ~85–100 kg, not tall.
  // Spartacus, a Thracian, fought as a thraex; Flamma, a secutor, won
  // twenty-one bouts; Verus and his rival Priscus fought to a draw before
  // Titus; Kalendio is the retiarius of the Zliten mosaic; Astacius, a
  // name from the arena's lists, fights in the scissor's tube and scale.
  thraex: {
    name: 'Spartacus', style: 'thraex', sex: 'male', heightCm: 174, frame: 'large', age: 30, exercise: 0.62, calories: 4330,
    outfit: { kind: 'thraex', design: 0 },
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#3a2416', facialHair: 'beard', eyeColor: 'brown' },
  },
  murmillo: {
    name: 'Verus', style: 'murmillo', sex: 'male', heightCm: 176, frame: 'large', age: 29, exercise: 0.6, calories: 4620,
    outfit: { kind: 'murmillo', design: 1 },
    look: { skinTone: 'tan', hairStyle: 'buzz', hairColor: '#1c130c', facialHair: 'stubble', eyeColor: 'brown' },
  },
  secutor: {
    name: 'Flamma', style: 'secutor', sex: 'male', heightCm: 175, frame: 'large', age: 27, exercise: 0.62, calories: 4550,
    outfit: { kind: 'secutor', design: 3 },
    look: { skinTone: 'medium', hairStyle: 'buzz', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  retiarius: {
    name: 'Kalendio', style: 'retiarius', sex: 'male', heightCm: 175, frame: 'large', age: 24, exercise: 0.7, calories: 4400,
    outfit: { kind: 'retiarius', design: 2 },
    look: { skinTone: 'tan', hairStyle: 'midLong', hairColor: '#120d0a', facialHair: 'none', eyeColor: 'brown' },
  },
  // The arena's hero of the screen: a general sold into the arena, fighting
  // as he fought in the legion, sword in hand, no shield; in a dark leather
  // cuirass strapped and buckled, a guard on the left shoulder, a triple
  // belt over hanging leather strips, a blue-grey tunic, leather bracers.
  maximus: {
    name: 'Maximus', style: 'maximus', hero: true, sex: 'male', heightCm: 178, frame: 'large', age: 35, exercise: 0.68, calories: 4610,
    outfit: { kind: 'maximus', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'cleanShort', hairColor: '#1c130c', facialHair: 'beard', eyeColor: 'blue' },
  },
  // Commodus (161–192), the emperor who fought in the arena as Hercules:
  // the lion's skin over his head and back, the club; Herodian's golden
  // hair, strong and practised (he killed beasts by the hundred). Not a
  // barley-fed gladiator: an athlete's body, not a fighter's fat.
  commodus: {
    name: 'Commodus', style: 'commodus', hero: true, sex: 'male', heightCm: 177, frame: 'large', age: 31, exercise: 0.68, calories: 4375,
    outfit: { kind: 'commodus', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#a8803e', facialHair: 'beard', eyeColor: 'brown' },
  },
  // A lorarius of the arena, with the whip (the name a common slave's).
  whip: {
    name: 'Felix the lorarius', style: 'whip', sex: 'male', heightCm: 172, frame: 'medium', age: 33, exercise: 0.6, calories: 3775,
    outfit: { kind: 'lorarius', design: 0 }, accessories: [],
    look: { skinTone: 'tan', hairStyle: 'cleanShort', hairColor: '#2a1a10', facialHair: 'stubble', eyeColor: 'brown' },
  },
  // A hunter of the Upper Palaeolithic (the Gravettian, ~30,000 years ago: Sungir, Dolní Věstonice): tall and robust (the
  // period's men ~176 cm, Holt and Formicola 2008), at work every day of his life on a diet of meat (`exercise`, `calories`);
  // the dark skin and the light eyes the genomes of Europe's hunters give them (Villabruna, Cheddar Man).
  hunter: {
    name: 'Ice Age hunter', style: 'atlatl', sex: 'male', heightCm: 176, frame: 'large', age: 26, exercise: 0.92, calories: 4000,
    outfit: { kind: 'hides', design: 0 }, accessories: [],
    look: { skinTone: 'deep', hairStyle: 'long', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'blue' },
  },

  // A silverback western lowland gorilla, fought upright: ~1.8 m standing
  // and 230 kg, past the top of the wild adult males' usual range (~160-200
  // kg; Smith & Jungers 1997; captive males reach 270 and more), lean (~8%
  // fat). An ape's arms are long and its legs short (arm span ~2.4 m
  // against ~1.0x height in a man; intermembral index ~117): `lengths`,
  // shares of its height, kept as it grew. Its muscle is half its weight
  // (bonobo dissection ~49% against a man's ~36%, Zihlman & McFarland 2000),
  // more of it in the arms than a man's (`muscle`, multiples of a man's
  // share). Ape muscle is ~1.35 times as strong and powerful per kilogram
  // (O'Neill et al. 2017, PNAS, chimpanzees) (`strength`), about two thirds
  // of it fast fibres against a man's third (`fast`: its top speed), its
  // fibres long, so a thick limb is not a slow one (`bulk`: its hand as fast
  // per metre of arm as at 200 kg). All told its arms (punch, shove, grip)
  // are ~5.9 times an ordinary 80 kg man's and ~3.3 times a trained
  // heavyweight's, its legs ~3 times a man's. Its bones are as much
  // stronger as they are thicker (`bones`: a bone's strength goes with its
  // section, ~mass^(2/3): (230/80)^(2/3) ≈ 2; a knuckle-walker's hands
  // carry its weight). Its jaw (`bite`): a silverback's bite is put at ~1300 psi in the popular accounts and at several
  // kilonewtons at the molars from its jaw muscles' section (the sagittal crest anchors them); ~2.5 kN at the canines (a
  // man's whole bite ~0.8 kN), driven in as deep as the canines stand out of the gum (~3 cm of a ~5 cm tooth). It goes on
  // all fours as its build makes it (physics/quadruped.js) and fights as apes do (STYLES.gorilla): displays, charges,
  // clubbing and slapping blows, grabs, bites.
  gorilla: {
    name: 'Kumbuka', style: 'gorilla', sex: 'male', heightCm: 180, frame: 'large', age: 25, exercise: 0.5, calories: 2800, skill: 0.3,
    build: {
      massKg: 230, bodyFat: 0.08, strength: 1.35, fast: 1.15, bulk: 3.1, bones: 2, bite: { forceN: 2500, depth: 0.03 },
      lengths: { thigh: 0.21, shank: 0.2, trunk: 0.36, neckToHead: 0.1, upperArm: 0.29, forearmToFist: 0.3, wristToFist: 0.065, shoulderSpan: 0.25, hipSpan: 0.13 },
      muscle: { upperArm: 1.6, forearm: 1.75, thigh: 0.7, shank: 0.6 },
    },
    outfit: { kind: 'silverback', design: 0 }, accessories: [],
    // Drawn as an ape, not a man in a coat (`bodyStyle` 'ape': apebody.js, the hump, the barrel, the gut, the coat and its saddle).
    look: { bodyStyle: 'ape', skinTone: 'deep', skinColor: '#1f1e22', hairStyle: 'bald', hairColor: '#1a1a1c', facialHair: 'none', eyeColor: 'brown' },
  },
  // Three primates smaller than a gorilla, built as it is (a fixed `build`, shares of the height for
  // the limbs, muscle per kilogram, bones by section). The height is the animal reared up on its hind legs,
  // the way it stands to fight; each goes on all fours as its build makes it (physics/quadruped.js). The coat is the skin's colour
  // (`skinColor`), as the gorilla's. Bones as the gorilla's: a bone's strength goes with its section,
  // ~mass^(2/3) against an 80 kg man's. Bite (`build.bite`; when and where, STYLES `bite`): a jaw's force goes with its
  // muscles' section, ~mass^(2/3), scaled from the silverback's ~2.5 kN at the canines (macaque ~280 N, baboon ~640 N,
  // chimpanzee ~960 N), and goes in as deep as the canines are long. Brain (`brain`): a small brain takes a far harder jolt than a man's before it is
  // concussed: the tolerable acceleration goes as brain mass^(-2/3) (Holbourn 1943; Ommaya et al. 1967, the
  // scaling from the rhesus experiments to men), taken here on the head's speed change over a like contact.
  // A man's brain ~1.35 kg; a rhesus's ~0.09 kg (x6.1), a chacma's ~0.19 kg (x3.7), a chimpanzee's ~0.38 kg
  // (x2.3). (The gorilla, ~0.5 kg, would be x1.9; left as it was, to keep its fights as they were.) No prize
  // fights (`noPrize`): a fixed weight, and no man fights at it.
  //
  // A rhesus macaque, an adult male: head and body ~0.5 m, ~8 kg (males 7.7 kg on average; Napier &
  // Napier, *A Handbook of Living Primates*), reared up ~0.6 m. Limbs near equal (intermembral index ~93),
  // a big head for the body, a narrow chest. Monkey muscle per kilogram is put at the chimpanzee's (~1.35x a
  // man's, O'Neill et al. 2017), its fast fibres high (macaque limb muscle is mostly fast). Bones
  // (8/80)^(2/3) ≈ 0.22 of a man's. Lean (~5% fat, as wild males are).
  macaque: {
    name: 'Rhesus', style: 'macaque', sex: 'male', heightCm: 60, frame: 'medium', age: 25, exercise: 0.6, calories: 2800, skill: 0.25, noPrize: true,
    build: {
      massKg: 8.5, bodyFat: 0.05, strength: 1.35, fast: 1.25, bulk: 1, bones: 0.22, brain: 6.1, bite: { forceN: 280, depth: 0.012 },
      lengths: { thigh: 0.23, shank: 0.22, trunk: 0.33, neckToHead: 0.09, upperArm: 0.2, forearmToFist: 0.24, shoulderSpan: 0.17, hipSpan: 0.11, headRadius: 0.075 },
      muscle: { upperArm: 1.2, forearm: 1.2, thigh: 1.1, shank: 1 },
    },
    outfit: { kind: 'monkeyFur', design: 0 }, accessories: [],
    look: { skinTone: 'light', skinColor: '#8a7656', hairStyle: 'bald', hairColor: '#8a7656', facialHair: 'none', eyeColor: 'brown' },
  },
  // A chacma baboon, an adult male: ~30 kg (males ~31 kg, females half that: the most dimorphic of the
  // monkeys), head and body ~0.8 m, reared up ~1.0 m. Its arms nearly as long as its legs (intermembral
  // ~97), a long muzzle and the longest canines for its size of any primate (~4 cm in a male, longer than a
  // leopard's; Plavcan 2001), slashed in fights with other males and with leopards and dogs, which they kill.
  // Bones (30/80)^(2/3) ≈ 0.52 of a man's.
  baboon: {
    name: 'Chacma', style: 'baboon', sex: 'male', heightCm: 100, frame: 'large', age: 25, exercise: 0.6, calories: 2800, skill: 0.3, noPrize: true,
    build: {
      massKg: 30, bodyFat: 0.05, strength: 1.35, fast: 1.2, bulk: 1.2, bones: 0.52, brain: 3.7, bite: { forceN: 640, depth: 0.035 },
      lengths: { thigh: 0.23, shank: 0.22, trunk: 0.34, neckToHead: 0.09, upperArm: 0.23, forearmToFist: 0.26, shoulderSpan: 0.19, hipSpan: 0.11, headRadius: 0.07 },
      muscle: { upperArm: 1.3, forearm: 1.3, thigh: 1, shank: 0.9 },
    },
    outfit: { kind: 'monkeyFur', design: 1 }, accessories: [],
    look: { skinTone: 'deep', skinColor: '#6e6248', hairStyle: 'bald', hairColor: '#6e6248', facialHair: 'none', eyeColor: 'brown' },
  },
  // A common chimpanzee, an adult male: ~1.2 m reared up, ~55 kg (wild males 40-60 kg), ~6% fat. Its arms
  // long (intermembral ~106, span ~1.1x height), its legs short; muscle ~1.35 times a man's in force and
  // power per kilogram, with more fast fibres (O'Neill et al. 2017, PNAS: the paper the gorilla is built on),
  // more of it in the arms. Not the "five times as strong" of the stories: measured pulls are ~1.5x per
  // kilogram at most. Canines ~2.5 cm in a male. Bones (55/80)^(2/3) ≈ 0.78 of a man's. Fights as Goodall
  // saw chimpanzees attack: rushing in, grabbing, beating with the arms, biting the hands, feet and face.
  chimp: {
    name: 'Bruno', style: 'chimp', sex: 'male', heightCm: 120, frame: 'large', age: 22, exercise: 0.6, calories: 2800, skill: 0.3, noPrize: true,
    build: {
      massKg: 55, bodyFat: 0.06, strength: 1.35, fast: 1.15, bulk: 1.6, bones: 0.78, brain: 2.3, bite: { forceN: 960, depth: 0.022 },
      lengths: { thigh: 0.22, shank: 0.2, trunk: 0.36, neckToHead: 0.1, upperArm: 0.27, forearmToFist: 0.28, shoulderSpan: 0.23, hipSpan: 0.12, headRadius: 0.065 },
      muscle: { upperArm: 1.5, forearm: 1.6, thigh: 0.8, shank: 0.7 },
    },
    outfit: { kind: 'monkeyFur', design: 2 }, accessories: [],
    look: { skinTone: 'deep', skinColor: '#1c1918', hairStyle: 'bald', hairColor: '#1c1918', facialHair: 'none', eyeColor: 'brown' },
  },
  // A humanoid robot after Unitree's H1: 1.80 m, fixed at 70 kg (the H1 is
  // ~47 kg; this one is built heavier), no fat, no diet, no ageing. Its
  // actuators are put at a fit man's strength (the H1's ~75 N·m at the arm,
  // ~360 N·m at the knee, against a man's ~70 and ~250); a battery, not
  // breath, for endurance (`aerobic`). Kickboxes, as Unitree's G1s did.
  humanoid: {
    name: 'H-1 "Unit"', style: 'kickboxing', sex: 'male', heightCm: 180, frame: 'medium', age: 27, exercise: 0.6, calories: 2800, skill: 0.6,
    // Rigid (`rigid`): shells and actuators, no flesh to give under a blow.
    build: { massKg: 70, bodyFat: 0, strength: 1, aerobic: 1.1, rigid: true },
    outfit: { kind: 'humanoid', design: 0 }, accessories: [],
    look: { skinTone: 'deep', skinColor: '#1d1e22', hairStyle: 'bald', hairColor: '#1d1e22', facialHair: 'none', eyeColor: 'brown' },
  },
  // The combat bot: the humanoid built thicker, 1.80 m and 170 kg all told:
  // a 115 kg frame (its motors on that frame's scale) and 55 kg of armour,
  // battery and guns (its kit's `extraMass`); rigid, as the humanoid. An
  // AR-15 in the right forearm, a shotgun in the left (`mounted`), fired
  // together, then fought as a heavy blade and a mace. Its actuators are
  // a heavy machine's, not a man's (`strength` 1.5 per kilogram of its
  // frame: ~1.5 times the torque of a muscle of the same mass, as an
  // industrial arm's geared motors give): its arms ~3.1 times an ordinary
  // man's force and ~1.8 times a trained heavyweight's.
  combatBot: {
    name: 'CB-170 "Warden"', style: 'combatBot', sex: 'male', heightCm: 180, frame: 'large', age: 27, exercise: 0.6, calories: 2800, skill: 0.6,
    // Motors, not pennate muscle: a thick limb is no slower for it (`bulk`).
    build: { massKg: 115, bodyFat: 0, strength: 1.5, aerobic: 1.1, bulk: 2, rigid: true },
    outfit: { kind: 'combatBot', design: 0 }, accessories: [],
    look: { skinTone: 'deep', skinColor: '#1e1f22', hairStyle: 'bald', hairColor: '#1e1f22', facialHair: 'none', eyeColor: 'brown' },
  },
  // A mini humanoid after Unitree's G1: 1.32 m and 35 kg, no fat, rigid, a
  // battery for wind, as the H-1. Its joint motors are the G1's: ~90-120 N·m
  // at the knee against a man's ~250, on legs 0.73 of his length, so its
  // knee pushes ~0.65 of a man's force: what a man's muscle would give at
  // its size (`strength` 1: its leg motors weigh what its leg muscle would).
  // Its arm motors are the small ones (~25 N·m against a man's ~70: ~0.5 of
  // his force at its reach): ~0.7 of a man's share of motor in the arms
  // (`muscle`), the rest in the legs and trunk. Light and short-limbed: its
  // force per kilogram is ~1.3 times the H-1's, so it starts, turns and gets
  // up quickly; with ~a third of a man's mass in its arm, it hits softly.
  // Kickboxes, as Unitree's G1s did. No prize fights (`noPrize`): its 35 kg
  // are fixed, and no man fights at its weight.
  miniHumanoid: {
    name: 'G1 "Sprite"', style: 'kickboxing', sex: 'male', heightCm: 132, frame: 'medium', age: 27, exercise: 0.6, calories: 2800, skill: 0.6, noPrize: true,
    build: { massKg: 35, bodyFat: 0, strength: 1, aerobic: 1.1, rigid: true, muscle: { upperArm: 0.7, forearm: 0.7 } },
    outfit: { kind: 'miniHumanoid', design: 0 }, accessories: [],
    look: { skinTone: 'deep', skinColor: '#1d1e22', hairStyle: 'bald', hairColor: '#1d1e22', facialHair: 'none', eyeColor: 'brown' },
  },
  // A soldier in a powered exoskeleton (after Sarcos's Guardian XO; outfits.js
  // exoKit), its armoured cover: a fit man of 1.80 m, ~83 kg, a regular's
  // drill. Nothing of him is changed by the frame but what the kit says: its
  // mass, its motors, its cover. Fights as a brawler: the frame's hands are
  // steel, and its kicks are a walking machine's.
  exoArmoured: {
    name: 'Pvt. Owen Kade', style: 'street', sex: 'male', heightCm: 180, frame: 'medium', age: 28, exercise: 0.6, calories: 4000,
    outfit: { kind: 'exoArmoured', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'buzz', hairColor: '#3a2416', facialHair: 'stubble', eyeColor: 'grey' },
  },
  // The robot dogs (src/robotdogs.js): each is what it carries on its back, seated on the robot as a rider on his horse
  // (physics/mounted.js; `mounted`, its kit's `horse`), bolted there; that is the fighter the bout counts, out when the
  // robot is down. Its build is the thing itself, rigid, no fat, a machine's battery: a Go2's sensor head and computer
  // (~2 kg), Spot's arm (~8 kg; 0.98 m of reach: its arm's share of a 0.7 m "height"), the SPUR turret and its mount (~9 kg;
  // its pan-and-tilt motors geared to hold the rifle steady: `strength` 4, motor torque per kg against a man's muscle).
  // Neither dealt at random (`undealt`: a mount needs the room a ride is given) nor in a prize fight (`noPrize`).
  dogGo2: {
    name: 'Go2', style: 'dogRam', sex: 'male', heightCm: 40, frame: 'small', age: 27, exercise: 0.6, calories: 2800, skill: 0.6, mounted: true, undealt: true, noPrize: true,
    build: { massKg: 2, bodyFat: 0, strength: 1, aerobic: 1.1, rigid: true },
    outfit: { kind: 'go2Dog', design: 0 }, accessories: [],
    look: { skinTone: 'deep', skinColor: '#2a2b2f', hairStyle: 'bald', hairColor: '#2a2b2f', facialHair: 'none', eyeColor: 'brown' },
  },
  dogSpot: {
    name: 'Spot', style: 'dogGrip', sex: 'male', heightCm: 70, frame: 'small', age: 27, exercise: 0.6, calories: 2800, skill: 0.6, mounted: true, undealt: true, noPrize: true,
    build: { massKg: 8, bodyFat: 0, strength: 1, aerobic: 1.1, rigid: true, lengths: { upperArm: 0.7, forearmToFist: 0.7 } },
    outfit: { kind: 'spotDog', design: 0 }, accessories: [],
    look: { skinTone: 'deep', skinColor: '#1d1e22', hairStyle: 'bald', hairColor: '#1d1e22', facialHair: 'none', eyeColor: 'brown' },
  },
  dogVision60: {
    name: 'Vision 60', style: 'dogTurret', sex: 'male', heightCm: 50, frame: 'small', age: 27, exercise: 0.6, calories: 2800, skill: 0.7, mounted: true, undealt: true, noPrize: true,
    build: { massKg: 9, bodyFat: 0, strength: 4, aerobic: 1.1, rigid: true },
    outfit: { kind: 'vision60Dog', design: 0 }, accessories: [],
    look: { skinTone: 'deep', skinColor: '#2b2f28', hairStyle: 'bald', hairColor: '#2b2f28', facialHair: 'none', eyeColor: 'brown' },
  },
  scissor: {
    name: 'Astacius', style: 'scissor', sex: 'male', heightCm: 176, frame: 'large', age: 31, exercise: 0.6, calories: 4590,
    outfit: { kind: 'scissor', design: 4 },
    look: { skinTone: 'tan', hairStyle: 'buzz', hairColor: '#2a1a10', facialHair: 'beard', eyeColor: 'brown' },
  },
};

// The joints a powered frame's motors drive, by the part its `assist` names.
const ASSISTED = {
  arm: ['lHand', 'rHand', 'lElbow', 'rElbow'],
  trunk: ['lShoulder', 'rShoulder', 'lHip', 'rHip', 'neck'],
  leg: ['lKnee', 'rKnee', 'lFoot', 'rFoot', 'pelvis'],
};

const segmentKind = (key) => key.replace(/^[lr](?=[A-Z])/, '').replace(/^./, (c) => c.toLowerCase());
const clamp = (value, low, high) => Math.min(high, Math.max(low, value));

/**
 * The player's inputs, completed: daily calories and exercise level are what
 * a player sets. Older fighter files set training and body fat instead; they
 * are read as an exercise level and the calories that settle at that fat.
 */
export function normaliseInputs(rawInputs) {
  const inputs = { ...DEFAULT_INPUTS, ...rawInputs, look: { ...DEFAULT_INPUTS.look, ...rawInputs?.look } };
  if (rawInputs?.exercise === undefined) inputs.exercise = rawInputs?.training ?? DEFAULT_INPUTS.exercise;
  // His own skill, else what his kit's men are trained to (OUTFITS[kind].skill), else an ordinary man's.
  // His own skill; else a hero's, the best there is (`hero`: the legends, not the men varied from them);
  // else what his kit's men are trained to (OUTFITS[kind].skill), else an ordinary man's.
  if (rawInputs?.skill === undefined) inputs.skill = rawInputs?.hero ? 1 : OUTFITS[inputs.outfit?.kind]?.skill ?? DEFAULT_INPUTS.skill;
  // A kit that dresses its men's hair one way (OUTFITS[kind].hairStyle: the samurai's sakayaki), for every man in it.
  const kitHair = OUTFITS[inputs.outfit?.kind]?.hairStyle;
  if (kitHair && inputs.sex !== 'female') inputs.look = { ...inputs.look, hairStyle: kitHair };
  if (rawInputs?.calories === undefined) {
    const frame = FRAMES[inputs.frame] ?? FRAMES.medium;
    inputs.calories = Math.round(caloriesForBodyFat(inputs, rawInputs?.bodyFat ?? 0.16, frame.lean));
  }
  // Street clothes from before outfits: the casual outfit, in their colours.
  if (rawInputs?.clothing && !rawInputs.outfit) {
    const { top, topColor, bottomColor } = rawInputs.clothing;
    inputs.outfit = { kind: 'casual', design: top === 'hoodie' ? 2 : 1, colors: { top: topColor, bottom: bottomColor } };
  }
  delete inputs.clothing;
  delete inputs.training;
  delete inputs.bodyFat;
  return inputs;
}

/** Build the full body model from a character's inputs. */
export function buildBody(rawInputs) {
  const inputs = normaliseInputs(rawInputs);
  const frame = FRAMES[inputs.frame] ?? FRAMES.medium;
  const yearsAging = Math.max(0, inputs.age - BODY.agingFrom);

  // A fixed build (`inputs.build`: a robot, an animal) is what it is: its
  // mass and fat given, no diet or bone density settling into them.
  const build = inputs.build ?? null;
  // `statureM`: the height he is given, which his mass, bone and shape are of; `heightM`: the rig's, every length's measure
  // (RIG_STATURE).
  const statureM = inputs.heightCm / 100;
  const rigScale = build ? 1 : RIG_STATURE;
  const heightM = statureM * rigScale;
  // What eating and exercise settle into: lean and fat are outcomes.
  const composition = build ? fixedComposition(build, statureM) : settleComposition(inputs, frame.lean);
  const leanKg = composition.lean;
  const fatKg = composition.fat;
  const massKg = leanKg + fatKg;
  // Downstream reads training (skill, recruitment) and body fat from inputs.
  inputs.training = inputs.exercise;
  inputs.bodyFat = composition.bodyFat;
  const tScore = build ? 0 : boneTScore(inputs, massKg, composition.bodyFat);
  // Bone: the frame's skeleton, denser or more porous by its T-score
  // (each SD is ~10% of bone mineral).
  // A T-score is in standard deviations of mineral density, about 10% each;
  // mineral is half the skeleton's mass, so its weight moves half as much.
  const boneDensity = Math.max(0.35, 1 + 0.1 * tScore) * frame.bone;
  // What a blow breaks them at, over the reference bone's (BODY.bone).
  const bone = boneStrength(inputs, tScore, frame, build);
  const boneKg = BODY.referenceBoneKg[inputs.sex] * (statureM / BODY.referenceHeightM) ** 3 * Math.max(0.6, 1 + 0.05 * tScore) * frame.bone;
  const otherKg = BODY.organShareOfLean * leanKg + BODY.organPerFatKg * fatKg;
  const muscleKg = Math.max(0.05 * leanKg, leanKg - boneKg - otherKg);
  const ffmi = leanKg / (statureM * statureM);
  // What the years (and the feeding) have left (aging.js): strength falls
  // faster than muscle, so each kilo left is weaker too.
  const starving = build ? 0 : starvation(inputs, composition.bodyFat);
  const aged = ageing(inputs, { bodyFat: composition.bodyFat, starving });
  // A build's `strength`: force per kilogram of its muscle (or motor) against a man's.
  const muscleQuality = (aged.strength / aged.muscle ** BODY.allometryExponent) * (build?.strength ?? 1);
  // The same for the stat sheet without starvation, which the sheet weighs on its own (physiology.js STATS.starvationWeakness).
  const unstarved = build ? null : ageing(inputs, { bodyFat: composition.bodyFat });
  const ageQuality = unstarved ? unstarved.strength / unstarved.muscle ** BODY.allometryExponent : 1;

  // A build's own proportions (`lengths`, shares of height) over a man's.
  const lengths = {};
  const own = { ...LENGTH, ...ARM_LENGTHS[inputs.sex === 'female' ? 'female' : 'male'] };
  for (const [key, fraction] of Object.entries(own)) lengths[key] = (build?.lengths?.[key] ?? fraction) * heightM;
  // (The forearm to the fist: the elbow to the wrist and the wrist to the fist, unless a build gives its own.)
  lengths.forearmToFist = (build?.lengths?.forearmToFist ?? own.elbowToWrist + own.wristToFist) * heightM;
  const neckRise = build?.lengths?.neckToHead === undefined ? NECK_RISE * heightM : 0;
  lengths.neckToHead += neckRise;
  lengths.hipSpan *= frame.width;
  lengths.shoulderSpan *= frame.width * (1 + 0.06 * inputs.training);

  // Training grows the arms (and shoulders) disproportionately; starvation
  // strips the limbs before the trunk. Shares are renormalised to sum to the
  // body's muscle.
  const muscleShares = { ...SHARE.muscle };
  // A build's own spread of muscle (`muscle`: multiples of a man's share by part).
  for (const kind of Object.keys(muscleShares)) muscleShares[kind] *= build?.muscle?.[kind] ?? 1;
  for (const kind of ['upperArm', 'forearm']) muscleShares[kind] *= 1 + BODY.armHypertrophy * inputs.exercise ** 2.5;
  for (const kind of ['upperArm', 'forearm', 'thigh', 'shank']) muscleShares[kind] /= 1 + BODY.limbWasting * starving;
  const shareTotal = muscleShares.head + muscleShares.trunk + 2 * (muscleShares.upperArm + muscleShares.forearm + muscleShares.thigh + muscleShares.shank);
  for (const kind of Object.keys(muscleShares)) muscleShares[kind] /= shareTotal;
  const segments = {};
  for (const key of Object.keys(SEGMENTS)) {
    const kind = segmentKind(key);
    const tissue = {
      muscle: muscleKg * muscleShares[kind],
      bone: boneKg * SHARE.bone[kind],
      fat: fatKg * SHARE.fat[kind],
      other: otherKg * SHARE.other[kind],
    };
    const length = kind === 'head' ? lengths.neckToHead : kind === 'trunk' ? lengths.trunk : lengths[kind === 'forearm' ? 'forearmToFist' : kind];
    const volume = (tissueKey) => tissue[tissueKey] / DENSITY[tissueKey];
    // (His own segment's section, at his given stature, drawn RIG_STATURE smaller with the rest of the rig: `rigScale`.)
    const radiusFor = (litres) => rigScale * Math.sqrt(litres / (Math.PI * (kind === 'head' ? length - neckRise : length) / rigScale));
    segments[key] = {
      kind, length, tissue,
      mass: tissue.muscle + tissue.bone + tissue.fat + tissue.other,
      // Concentric layers: bone inside, muscle (with organs) around it, fat outside.
      boneRadius: radiusFor(volume('bone')),
      muscleRadius: radiusFor(volume('bone') + volume('muscle') + volume('other')),
      skinRadius: radiusFor(volume('bone') + volume('muscle') + volume('other') + volume('fat')),
      // Fat makes flesh softer and thicker; muscle makes it firmer. A rigid
      // build (`rigid`: a machine's shells) gives as little as armour does.
      fleshFirmness: build?.rigid ? 1 : clamp(tissue.muscle / (tissue.muscle + tissue.fat * 1.6 + 1e-6), 0.2, 1),
    };
  }
  const arm = (side) => segments[`${side}UpperArm`].tissue.muscle + segments[`${side}Forearm`].tissue.muscle;
  const leg = (side) => segments[`${side}Thigh`].tissue.muscle + segments[`${side}Shank`].tissue.muscle;
  const trunkMuscle = segments.trunk.tissue.muscle;
  const headMass = segments.head.mass;
  // Neck muscle is what couples the head to the body when it is hit.
  const neckIndex = clamp((ffmi - 15) / 9, 0, 1.4) * muscleQuality;

  // What he wears weighs: armour is spread over the body like its own mass,
  // so it is moved by the same muscles and knocked back with the same body.
  const gear = gearTraits(inputs);
  // In heels the ankle stands on the boot, not the floor: the whole body is lifted.
  lengths.ankle += gear.heelLift;
  const gearKg = massKg * gear.extraMass;
  const masses = particleMasses(segments, massKg).map((mass) => mass * (1 + gear.extraMass));
  const force = BODY.forcePerMuscleKg;
  const motorForce = new Array(PARTICLES.length).fill(0);
  // Trained punchers recruit more of their muscle, faster: the larger part of
  // the elite–novice gap in hand speed is skill, not size.
  const neuralDrive = BODY.neuralDriveBase + BODY.neuralDriveTrained * inputs.training;
  const allometric = (muscle, reference) => reference * (muscle / reference) ** BODY.allometryExponent;
  const strikeForce = new Array(PARTICLES.length).fill(0);
  const topSpeed = new Array(PARTICLES.length).fill(Infinity);
  // Fast fibres: training builds them; old age wastes them most (aging.js).
  // A build's `fast`: its share of fast fibres against a man's (an ape's, more).
  const fastFibres = (0.72 + 0.38 * inputs.training) * aged.fast * (build?.fast ?? 1);
  const legLength = lengths.thigh + lengths.shank;
  // The trunk turns the shoulders into a punch: the same cross-section law.
  const trunkForce = allometric(trunkMuscle, BODY.referenceMuscleKg.trunk) * force.trunk * muscleQuality;
  // A limb's muscle bulkier than the reference's has its fibres at a steeper angle (BODY.pennationDeg): its top speed is
  // the cos share of theirs, over the reference limb's. A build's `bulk`: how much more muscle a metre of its limb carries
  // before its fibres steepen. (A metre of his own limb, at his given stature: the rig's is `rigScale` shorter, his muscle
  // no bulkier for it.)
  const pennation = (muscle, length, reference) => {
    const bulk = muscle / (length / rigScale) / (reference * (build?.bulk ?? 1));
    const base = (BODY.pennationDeg * Math.PI) / 180;
    const angle = Math.min((BODY.pennationMaxDeg * Math.PI) / 180, Math.asin(Math.min(1, Math.sin(base) * Math.max(1, bulk))));
    return Math.cos(angle) / Math.cos(base);
  };
  for (const side of ['l', 'r']) {
    const armForce = allometric(arm(side), BODY.referenceMuscleKg.arm) * force.arm * muscleQuality * neuralDrive;
    motorForce[P[`${side}Hand`]] = armForce;
    motorForce[P[`${side}Elbow`]] = armForce * 0.6;
    strikeForce[P[`${side}Hand`]] = armForce;
    strikeForce[P[`${side}Elbow`]] = armForce;
    const kickForce = allometric(leg(side), BODY.referenceMuscleKg.leg) * BODY.kickForcePerMuscleKg * muscleQuality * neuralDrive;
    strikeForce[P[`${side}Foot`]] = kickForce;
    strikeForce[P[`${side}Knee`]] = kickForce * 0.9;
    const armLength = lengths.upperArm + lengths.forearmToFist;
    topSpeed[P[`${side}Hand`]] = BODY.topSpeedPerMetre.arm * armLength * fastFibres * pennation(arm(side), armLength, BODY.referenceBulk.arm);
    topSpeed[P[`${side}Elbow`]] = topSpeed[P[`${side}Hand`]] * 0.85;
    topSpeed[P[`${side}Foot`]] = BODY.topSpeedPerMetre.leg * legLength * fastFibres * pennation(leg(side), legLength, BODY.referenceBulk.leg);
    topSpeed[P[`${side}Knee`]] = topSpeed[P[`${side}Foot`]] * 0.6;
    motorForce[P[`${side}Shoulder`]] = trunkForce;
    motorForce[P[`${side}Hip`]] = trunkForce;
    motorForce[P[`${side}Knee`]] = allometric(leg(side), BODY.referenceMuscleKg.leg) * force.leg * muscleQuality;
    motorForce[P[`${side}Foot`]] = allometric(leg(side), BODY.referenceMuscleKg.leg) * force.leg * 2 * muscleQuality;
  }
  motorForce[P.neck] = trunkForce;
  motorForce[P.pelvis] = allometric(leg('l') + leg('r'), BODY.referenceMuscleKg.leg * 2) * force.leg * 1.5 * muscleQuality;
  motorForce[P.head] = segments.head.tissue.muscle * force.neck * (0.5 + neckIndex);
  // A powered frame's motors (a kit's `assist`: multiples of the wearer's own force by part, outfits.js exoKit) push with his
  // muscles: what he and the frame can move, strike and lift with, together.
  for (const [part, joints] of Object.entries(ASSISTED)) {
    const share = gear.assist?.[part] ?? 1;
    for (const joint of joints) {
      motorForce[P[joint]] *= share;
      strikeForce[P[joint]] *= share;
    }
  }
  // Armour and tight tailoring keep the limbs from swinging as fast; so do stiff, worn joints.
  const jointFreedom = BODY.jointSpeedFloor + (1 - BODY.jointSpeedFloor) * aged.joints;
  for (let index = 0; index < topSpeed.length; index += 1) topSpeed[index] *= gear.swing * jointFreedom;
  // What the muscles themselves can push (getting up off the floor lifts
  // with this: physics/rising.js), before the floor below.
  const muscleForce = [...motorForce];
  // A motor must at least hold its own particle up, or the fighter sags.
  for (let index = 0; index < motorForce.length; index += 1) motorForce[index] = Math.max(motorForce[index], masses[index] * 9.81 * 2.2);

  const limbCarry = 1 + gear.extraMass * (gear.limbsCarry ?? 0);
  const armKg = (side) => segments[`${side}UpperArm`].mass + segments[`${side}Forearm`].mass + BODY.gloveKg;
  const technique = 0.75 + 0.25 * inputs.training;
  // A build may set its own endurance (a machine's battery): `aerobic`; so may a man of uncommon wind (`inputs.aerobic`: a boss who never tires,
  // levelmode/presets.js; his costs over it and his recovery times it, as anyone's: physics.js).
  // A load carried on his back (`outfit.packKg`: a flamethrower's tanks, physics/flame.js withTanks) is wind spent on carrying it: his
  // endurance as his own weight's share of what he carries in all (the work of moving a body goes as its mass).
  const packed = massKg / (massKg + (inputs.outfit?.packKg ?? 0));
  const aerobic = (build?.aerobic ?? inputs.aerobic ?? clamp((0.45 + 0.6 * inputs.training - 1.2 * Math.max(0, inputs.bodyFat - 0.15)) * aged.aerobic, 0.1, 1.1)) * packed;

  return {
    inputs, heightM, statureM, massKg: massKg + gearKg, bodyMassKg: massKg, gearKg, gear, leanKg, muscleKg, boneKg, fatKg, ffmi, boneDensity, bone, muscleQuality, ageQuality, neckIndex, composition, tScore,
    // The years: shares of a young body's (aging.js); joints 1 young; stoop, the back's forward lean (rad).
    aged, joints: aged.joints, stoop: aged.stoop,
    lengths, segments, masses, motorForce, muscleForce, strikeForce, topSpeed, aerobic,
    // A limb's mass behind a blow; with the share of the kit bolted rigidly to it (`limbsCarry`: a powered frame's steel limbs,
    // 1; armour strapped over a limb rides loose on it, 0).
    limbKg: {
      lArm: (segments.lUpperArm.mass + segments.lForearm.mass) * limbCarry + BODY.gloveKg,
      rArm: (segments.rUpperArm.mass + segments.rForearm.mass) * limbCarry + BODY.gloveKg,
      lLeg: (segments.lThigh.mass + segments.lShank.mass) * limbCarry,
      rLeg: (segments.rThigh.mass + segments.rShank.mass) * limbCarry,
    },
    technique,
    // His own skill, as far as his kit lets him use it (a helm bolted to the breast: half; OUTFITS skillFactor); a unit's
    // man his own share of his unit's (`aptitude`, cast.js unitVariation: the unit's `skill` stays what it pays for).
    skill: Math.min(1, (inputs.skill ?? 0.5) * (inputs.aptitude ?? 1)) * gear.skillFactor,
    reach: lengths.upperArm + lengths.forearmToFist,
    reachScale: (lengths.upperArm + lengths.forearmToFist) / (REACH_REFERENCE * heightM),
    headMass,
    // Effective head mass at impact: a strong neck braces the head to the
    // trunk, and a trained fighter tucks the chin and tenses it in time; a
    // fitted helmet moves with the head, so its mass is the head's too
    // (outfits.js HELMETS): the same impulse moves head and helmet less.
    headEffectiveMass: headMass * (1 + 0.9 * neckIndex) * (0.75 + 0.35 * inputs.training) + gear.helmet.mass,
    // Effective striking mass by punch: arm mass, plus trunk mass brought in by
    // rotation, scaled by technique. Lands near Walilko et al. (2005)'s 2.9 kg
    // mean for Olympic boxers' straight punches.
    strikeMass: {
      jab: (armKg('l') * 0.55) * technique,
      cross: (armKg('r') * 0.6 + massKg * 0.012) * technique,
      hook: (armKg('l') * 0.6 + massKg * 0.01) * technique,
      uppercut: (armKg('r') * 0.6 + massKg * 0.01) * technique,
    },
    // Head speed change that drops this fighter, ~3–4.5 m/s ("chin").
    // A build's `brain` (the small primates: PRESETS.macaque): how much more of a speed change its brain takes than a man's.
    chin: 3.1 * (0.8 + 0.25 * neckIndex) * Math.max(0.6, 1 - 0.004 * yearsAging) * BODY.chinToughness * (build?.brain ?? 1),
    // A man's own hand breaking on a punch is the attacker's risk, not his health: it stays.
    // A build's `bones`: its bones' strength against a man's (thicker in section).
    // Each bone's breaking load under a blow on this body (`bone.impact`, boneStrength: his mineral, frame, sex, height and
    // years). (It was the T-score's mineral times the frame alone: 0.72 to 1.32 from the starved to the heaviest, where
    // the bones differ three- and fourfold.)
    fracture: {
      face: BODY.fractureN.face * bone.impact * BODY.toughness,
      // A powered frame's fist takes the blow into its own strut, not his hand inside it (a kit's `fistBones`).
      hand: BODY.fractureN.hand * bone.impact * (gear.fistBones ?? 1),
      rib: BODY.fractureN.rib * bone.impact * BODY.toughness,
      ...Object.fromEntries(['Forearm', 'UpperArm', 'Shank', 'Thigh'].map((long) => [long, BODY.fractureN[long] * bone.impact * BODY.toughness])),
    },
  };
}

/** A fixed build's composition: its mass (`massKg`) and fat share (`bodyFat`) as given. */
function fixedComposition(build, heightM) {
  const bodyFat = build.bodyFat ?? 0;
  // Not fed: no metabolism to report (rmr, tdee 0).
  return { lean: build.massKg * (1 - bodyFat), fat: build.massKg * bodyFat, bodyFat, bmi: build.massKg / (heightM * heightM), rmr: 0, tdee: 0 };
}

function particleMasses(segments, massKg) {
  const masses = new Array(PARTICLES.length).fill(0);
  const trunk = segments.trunk.mass;
  masses[P.head] = segments.head.mass;
  masses[P.neck] = trunk * 0.1;
  masses[P.pelvis] = trunk * 0.36;
  for (const side of ['l', 'r']) {
    const upper = segments[`${side}UpperArm`].mass;
    const fore = segments[`${side}Forearm`].mass;
    const thigh = segments[`${side}Thigh`].mass;
    const shank = segments[`${side}Shank`].mass;
    masses[P[`${side}Shoulder`]] = trunk * 0.12 + upper / 2;
    masses[P[`${side}Elbow`]] = upper / 2 + fore / 2;
    masses[P[`${side}Hand`]] = fore / 2 + BODY.gloveKg;
    masses[P[`${side}Hip`]] = trunk * 0.15 + thigh / 2;
    masses[P[`${side}Knee`]] = thigh / 2 + shank / 2;
    masses[P[`${side}Foot`]] = shank / 2;
  }
  const total = masses.reduce((sum, mass) => sum + mass, 0);
  // Rounding in the tissue shares; keep the body's total mass exact.
  return masses.map((mass) => (mass * (massKg + 2 * BODY.gloveKg)) / total);
}

/** A shareable fighter file: inputs and a version; the body is rebuilt from them. */
export function fighterFile(inputs) {
  return { schemaVersion: 2, kind: FIGHTER_KIND, inputs: normaliseInputs(inputs) };
}
