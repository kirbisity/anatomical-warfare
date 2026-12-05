// What the Unity port's horse view (slice G7, unity/Assets/Hacs/Viewer/Horse) is given of a horse beyond the capsules and legs G1 recorded:
// HRPL v3's HORSE block of a fighter who rides (static) and the 16 pose channels of each frame. Written from here by the recorder (replay.mjs)
// and read by the golden tool (golden/horses.mjs), so the file and the golden cannot disagree.
//
// STATIC (after the fighter's BODY block, only for a fighter who has a horse):
//   u16 id          horse.id (horseview.js: the idle sway and the seed's hash)
//   str breed, str barding ('' none), str coat    exactly as the JS has them (horseSeed hashes the coat's text, character by character)
//   u8 caparison    0 / 1: horse.caparison as set (horseview.js horseCaparison), 255: unset
//   u8 robot        1: a robot dog (robotdogview.js: drawn as G1's capsules, not here)
//   f32 gallop      horse.paces.gallop (m/s), the pace the nod and the neck's carriage are shares of
//
// FRAME (16 channels a horse after its capsules and legs, each i32 in frame 0 and i16 deltas after, in units of POSE_QUANTUM):
//   0 at x, 1 at z (horse.at, metres), 2 cos yaw, 3 sin yaw (the heading as a unit vector: it wraps, the deltas must not),
//   4 speed (m/s, signed), 5 stride (the gait's phase, cycles), 6 roll, 7 fall (0..1), 8 bank, 9 bob (m), 10 pitch, 11 rock (rad),
//   12 sunk (m), 13 the lame leg + 1 (horseview.js lameLegOf: the leg of the most wounds when the horse is lame, else 0),
//   14 dead (0 / 1), 15 up (horse.state === 'up': 1).
// bob, pitch and rock are poseHorse's own (physics/mounted.js horseMotion, left on the horse by its last pose).

export const POSE_QUANTUM = 0.001;
export const POSE_CHANNELS = 16;
const LEG_KEYS = ['lFore', 'rFore', 'lHind', 'rHind'];

/** The horse's static record. */
export function horseRecord(horse) {
  return {
    id: horse.id ?? 0,
    breed: String(horse.breed ?? ''),
    barding: String(horse.barding ?? ''),
    coat: String(horse.coat ?? ''),
    caparison: horse.caparison === undefined ? 255 : horse.caparison ? 1 : 0,
    robot: horse.spec?.robot ? 1 : 0,
    gallop: horse.paces?.gallop ?? 10,
  };
}

/** horseview.js lameLegOf as an index into the legs' order (lFore rFore lHind rHind), -1 for none. */
function lameLegIndex(horse) {
  if (!horse.lame) return -1;
  let worst = -1;
  let most = -1;
  LEG_KEYS.forEach((key, index) => {
    const harm = horse.wounds?.[key] ?? 0;
    if (harm > most) {
      most = harm;
      worst = index;
    }
  });
  return worst;
}

const q = (value) => Math.round(value / POSE_QUANTUM);

/** The horse's 16 pose channels (integers) now. */
export function horsePose(horse) {
  const yaw = horse.yaw ?? 0;
  return [
    q(horse.at[0]), q(horse.at[1]), q(Math.cos(yaw)), q(Math.sin(yaw)), q(horse.speed ?? 0), q(horse.stride ?? 0), q(horse.roll ?? 0), q(horse.fall ?? 0), q(horse.bank ?? 0),
    q(horse.bob ?? 0), q(horse.pitch ?? 0), q(horse.rock ?? 0), q(horse.sunk ?? 0), lameLegIndex(horse) + 1, horse.dead ? 1 : 0, horse.state === 'up' ? 1 : 0,
  ].map((value) => (value === 0 ? 0 : value));
}
