// Writes the game's own bodies for the armour's fit and its clipping test: the skin, the clothes under the armour and the armour the game lofts
// now, with their bone weights and bind frames, and the bone frames (src/rig.js) of every test pose. Reads the game's source, changes nothing.
//   node dump_body.mjs <repo root> <out.json> <preset> [outfit kind] [outfit design]
import { pathToFileURL } from 'node:url';
import { writeFileSync } from 'node:fs';

const [, , root, out, preset = 'liRusong', kind = 'mingElite', design = '0'] = process.argv;
const from = (file) => import(pathToFileURL(`${root}/src/${file}`));
const { buildLoftBody, baseLoftOptions } = await from('loftbody.js');
const { buildBody, PRESETS, P } = await from('body.js');
const { BONES, boneFrames } = await from('rig.js');
const { BASE_BODY } = await from('basebody.js');
const { HELM_HEAD } = await from('helmforms.js');
const { vec } = await from('pose.js');

const rad = (deg) => (deg * Math.PI) / 180;
const turn = (v, axis, deg) => {
  const c = Math.cos(rad(deg));
  const s = Math.sin(rad(deg));
  return vec.add(vec.add(vec.scale(v, c), vec.scale(vec.cross(axis, v), s)), vec.scale(axis, vec.dot(axis, v) * (1 - c)));
};
const X = [1, 0, 0];
const Y = [0, 1, 0];
const Z = [0, 0, 1];
// pitch: leaning forward; roll: to the l side; yaw: the front turned to the l side.
const oriented = (v, { pitch = 0, roll = 0, yaw = 0 } = {}) => turn(turn(turn(v, Y, -yaw), Z, -pitch), X, roll);

// Limb directions are given in the frame of what they hang from (x forward, y up, z out to the limb's own side).
const POSES = {
  stand: {},
  guard: { trunk: { pitch: 8, yaw: -12 }, twist: -22, lThigh: [0.5, -1, 0.12], lShin: [-0.12, -1, 0.02], rThigh: [-0.18, -1, 0.22], rShin: [-0.5, -1, 0.1],
    lUpper: [0.55, -0.8, 0.15], lFore: [0.75, 0.75, -0.15], rUpper: [0.2, -1, 0.25], rFore: [0.85, 0.65, -0.35] },
  stride: { trunk: { pitch: 10 }, twist: 12, lThigh: [0.85, -0.75, 0.05], lShin: [-0.45, -1, 0], rThigh: [-0.45, -1, 0.08], rShin: [-0.95, -0.7, 0],
    lUpper: [-0.6, -1, 0.2], lFore: [0.5, -1, 0], rUpper: [0.5, -1, 0.2], rFore: [1, 0.3, -0.2] },
  lunge: { trunk: { pitch: 14 }, twist: -28, lThigh: [1, -0.32, 0.18], lShin: [0, -1, 0], rThigh: [-0.75, -0.8, 0.2], rShin: [-0.95, -0.75, 0.05],
    lUpper: [0.8, -0.5, 0.2], lFore: [1, 0.1, -0.3], rUpper: [1, -0.1, 0.05], rFore: [1, 0.02, -0.1] },
  kneel: { trunk: { pitch: 6 }, lThigh: [1, -0.05, 0.22], lShin: [0.02, -1, 0], rThigh: [0.08, -1, 0.1], rShin: [-1, -0.12, 0],
    lUpper: [0.8, -0.5, 0.25], lFore: [1, 0.6, -0.2], rUpper: [0.2, -1, 0.3], rFore: [1, 0.4, -0.3] },
  overhead: { trunk: { pitch: -8 }, lThigh: [0.35, -1, 0.15], lShin: [-0.2, -1, 0], rThigh: [-0.25, -1, 0.2], rShin: [-0.35, -1, 0],
    lUpper: [0.45, 1, 0.35], lFore: [-0.35, 0.8, -0.55], rUpper: [0.25, 1, 0.4], rFore: [-0.75, 0.45, -0.45] },
  crossed: { trunk: { pitch: 6 }, twist: 18, lUpper: [0.85, -0.42, -0.12], lFore: [0.42, 0.2, -0.9], rUpper: [0.72, -0.78, -0.06], rFore: [0.5, -0.05, -0.85] },
  bend: { trunk: { pitch: 34, roll: 14 }, hips: { pitch: 6 }, twist: 38, lThigh: [0.3, -1, 0.2], lShin: [-0.2, -1, 0], rThigh: [0.15, -1, 0.25], rShin: [-0.25, -1, 0],
    lUpper: [0.6, -0.8, 0.3], lFore: [0.9, 0.2, -0.3], rUpper: [0.8, -0.6, 0.2], rFore: [1, 0.1, -0.2] },
  headleft: { head: { yaw: 60, roll: 18 } },
  headdown: { head: { pitch: 32, yaw: -25 }, trunk: { pitch: 6 } },
  headup: { head: { pitch: -30, yaw: 15, roll: -14 } },
  ride: { trunk: { pitch: 4 }, lThigh: [0.8, -0.55, 0.62], lShin: [-0.22, -1, 0.02], rThigh: [0.8, -0.55, 0.62], rShin: [-0.22, -1, 0.02], astride: true,
    lUpper: [0.45, -1, 0.2], lFore: [1, 0.2, -0.35], rUpper: [0.55, -0.8, 0.35], rFore: [1, 0.35, 0] },
  fallen: { whole: -84, height: 0.16, lThigh: [0.45, -1, 0.35], lShin: [-0.35, -1, 0.1], rThigh: [0.1, -1, 0.3], rShin: [-0.1, -1, 0.05],
    lUpper: [0.05, -0.5, 1], lFore: [0.3, 0.4, 0.9], rUpper: [0.1, -1, 0.6], rFore: [0.2, -1, 0.2], head: { pitch: 8, roll: 10 } },
  // Both hands on one hilt (`hands`: where each is, m from the hips' middle before he turns: forward, up, to the l side): the point at the
  // other's face, the r hand by the cross; and the hilt drawn back by the r shoulder, the point up.
  grip: { trunk: { pitch: 5 }, twist: -8, lThigh: [0.4, -1, 0.1], lShin: [-0.15, -1, 0], rThigh: [-0.15, -1, 0.2], rShin: [-0.4, -1, 0.05], hands: { r: [0.43, 0.15, -0.03], l: [0.27, 0.06, 0.03] } },
  shouldered: { trunk: { pitch: 2 }, twist: 20, lThigh: [0.4, -1, 0.1], lShin: [-0.15, -1, 0], rThigh: [-0.15, -1, 0.2], rShin: [-0.4, -1, 0.05], hands: { r: [0.33, 0.31, -0.15], l: [0.35, 0.12, -0.05] } },
};

function posePoints(body, pose) {
  const L = body.lengths;
  const H = body.heightM;
  const whole = (v) => (pose.whole ? turn(v, Z, -pose.whole) : v);
  const trunk = (v) => whole(oriented(v, pose.trunk));
  const shoulders = (v) => trunk(turn(v, Y, -(pose.twist ?? 0)));
  const hips = (v) => whole(oriented(v, pose.hips ?? { yaw: pose.trunk?.yaw ?? 0 }));
  const points = [];
  const pelvis = [0, 0, 0];
  const neck = trunk([0, L.trunk, 0]);
  points[P.pelvis] = pelvis;
  points[P.neck] = neck;
  points[P.head] = vec.add(neck, vec.scale(vec.normalize(shoulders(oriented([0.055, 1, 0], { pitch: pose.head?.pitch ?? 0, roll: pose.head?.roll ?? 0 }))), L.neckToHead));
  for (const [side, sign] of [['l', 1], ['r', -1]]) {
    const limb = (name, rest, frame) => {
      const d = vec.normalize(pose[`${side}${name}`] ?? rest);
      return frame([d[0], d[1], d[2] * sign]);
    };
    const hip = hips([0, 0, (sign * L.hipSpan) / 2]);
    const knee = vec.add(hip, vec.scale(limb('Thigh', [0.02, -1, 0.06], hips), L.thigh));
    points[P[`${side}Hip`]] = hip;
    points[P[`${side}Knee`]] = knee;
    points[P[`${side}Foot`]] = vec.add(knee, vec.scale(limb('Shin', [-0.03, -1, 0.05], hips), L.shank));
    const shoulder = vec.add(neck, vec.add(trunk([0, -0.025 * H, 0]), shoulders([0, 0, (sign * L.shoulderSpan) / 2])));
    let elbow = vec.add(shoulder, vec.scale(limb('Upper', [-0.05, -1, 0.14], shoulders), L.upperArm));
    points[P[`${side}Shoulder`]] = shoulder;
    let hand = vec.add(elbow, vec.scale(limb('Fore', [0.22, -1, 0.10], shoulders), L.forearmToFist));
    if (pose.hands) {
      // the elbow where the two lengths meet, down and out from the line of the arm
      hand = trunk(pose.hands[side].map((x) => x * H / 1.742));
      const way = vec.sub(hand, shoulder);
      const far = Math.min(vec.length(way), L.upperArm + L.forearmToFist - 0.002);
      const u = vec.normalize(way);
      const along = (far * far + L.upperArm ** 2 - L.forearmToFist ** 2) / (2 * far);
      const hint = [0.5, -0.8, 0.9 * sign];
      const out = vec.normalize(vec.sub(hint, vec.scale(u, vec.dot(hint, u))));
      elbow = vec.add(shoulder, vec.add(vec.scale(u, along), vec.scale(out, Math.sqrt(Math.max(0, L.upperArm ** 2 - along * along)))));
    }
    points[P[`${side}Elbow`]] = elbow;
    points[P[`${side}Hand`]] = hand;
  }
  const floor = pose.height !== undefined ? -pose.height : Math.min(points[P.lFoot][1], points[P.rFoot][1]) - L.ankle;
  return points.map((point) => [point[0], point[1] - floor, point[2]]);
}

const frameRow = (f) => [...f.x, ...f.y, ...f.z, ...f.origin];
function framesOf(body, points, pose) {
  const frames = boneFrames(points, body);
  // The look: the head turned about the neck, the neck by half of it (the rig itself keeps the head to the chest's front).
  const yaw = pose?.head?.yaw ?? 0;
  if (yaw) {
    for (const [name, share] of [['neck', 0.45], ['head', 1]]) {
      const f = frames[BONES.indexOf(name)];
      f.x = turn(f.x, f.y, -yaw * share);
      f.z = turn(f.z, f.y, -yaw * share);
    }
  }
  return frames.map(frameRow);
}

const VARIANTS = {
  standard: {},
  slim: { frame: 'small', calories: -1250, exercise: 0.3 },
  heavy: { frame: 'large', calories: 1500 },
};
const round = (list, places = 6) => Array.from(list, (value) => +value.toFixed(places));
const result = { bones: BONES, poses: Object.keys(POSES), headScale: BASE_BODY.head.size * (1 - BASE_BODY.head.smaller), headSeat: BASE_BODY.head.seat, helmHead: HELM_HEAD, bodies: {} };
for (const [name, change] of Object.entries(VARIANTS)) {
  const base = { ...PRESETS[preset] };
  if (change.frame) base.frame = change.frame;
  if (change.calories) base.calories += change.calories;
  if (change.exercise) base.exercise = change.exercise;
  const meshOf = (outfit, crowd = false) => {
    const m = buildLoftBody(buildBody({ ...base, outfit }), { base: true, ...baseLoftOptions(crowd), hideCovered: false });
    return { positions: round(m.positions), indices: Array.from(m.indices), regions: Array.from(m.regions), bones: Array.from(m.skinIndex), weights: round(m.skinWeight, 4), bind: m.bindFrames.map(frameRow) };
  };
  const body = buildBody({ ...base, outfit: { kind, design: +design } });
  const poses = Object.fromEntries(Object.entries(POSES).map(([key, pose]) => [key, framesOf(body, posePoints(body, pose), pose)]));
  const skin = meshOf({ kind: 'mma', design: 0 });
  // (The skin's own bind: the base mesh's joints, not the rig's plain A-pose.)
  const { bind } = skin;
  result.bodies[name] = {
    bind,
    statureM: body.statureM, heightM: body.heightM, massKg: body.bodyMassKg ?? body.massKg, lengths: body.lengths,
    skin, dressed: meshOf({ kind, design: +design }), ...(name === 'standard' ? { crowd: meshOf({ kind, design: +design }, true) } : {}),
    poses,
  };
  console.log(name, 'stature', body.statureM, 'mass', Math.round(body.bodyMassKg ?? body.massKg));
}
writeFileSync(out, JSON.stringify(result));
