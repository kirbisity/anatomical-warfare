// The golden of slice LS4's follow camera (unity/Assets/Hacs/Viewer/Live/FollowCam.cs): the page's own third-person camera, src/followcam.js, run on
// fixed runs of frames, with its helpers on fixed inputs. Node 22, no change to src/.
//
//   node unity/Tools~/golden/followcam.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/followcam.json
//   node unity/Tools~/golden/followcam.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// What is run, all the source's own code: createFollowCam (update, look, zoom, reset, setView), spring, behindYaw, runFollowRate, runFollowGoal,
// aheadLead, orbitCamera, framePoint, lockFraming. The runs are made of frames whose input is what main.js followCamera hands the camera (his
// pelvis, his facing, down, the man locked on, running and his speed, his walk's velocity, the arm's room, moving, the stick's intent, the screen's
// aspect), at uneven frame times, with the player's drags (look), zooms and viewpoints between them:
//   walk: a man walking a curve with the keys, turning past the dead band, stopping, the player's drag of the view and its ease back;
//   run: a sprint with a hairpin, a heading back at the camera, his look during a run (the shorter pause);
//   lock: locked on a man close, then walked apart to 16 m (the far framing), the viewpoints left, behind and right, a zoom in and out;
//   down: knocked down mid-walk (the slower anchor, the heading held, no lead), up again;
//   tight: a narrow screen (a phone upright), the arm hemmed in (room) and let out, a jump's held height, the reduced motion of a visitor who asks;
//   reset: a reset mid-run (placed again at once), a dt of 0 and one over the 0.1 s cap.
// Each frame is 27 doubles in (FRAME_IN below) and 9 out (target, yaw, pitch, distance, subject), as base64 Float64 (little-endian).

import { join } from 'node:path';
import { root, load } from './run.mjs';
import { writeGeneratedFile } from '../genfile.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'followcam.json');
const cam = await load('src/followcam.js');
const { createFollowCam, FOLLOW_CAM, CAMERA_VIEWS } = cam;

const b64 = (values) => Buffer.from(Float64Array.from(values).buffer).toString('base64');

/** mulberry32: the runs' uneven frame times and wobbles. */
function mulberry(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/**
 * A frame's 27 doubles: me[3], facing, down, foe[3] (NaN: none), running, speed, velocity[3] (NaN: none, read from the pelvis), room, moving,
 * intent[2] (NaN: none), aspect, now, dt, then what comes before the update: look yaw, look pitch (NaN: no drag), look locked, zoom ratio (NaN:
 * none), view (0 left, 1 behind, 2 right; -1 no change), reset (1), and 0 (spare).
 */
const FRAME_IN = 27;
const NONE = NaN;

/** A run: `frames` made by `make(i, time, rnd)` → { input, look?, zoom?, view?, reset? }; the camera made with `options`. */
function run(name, { frames, seed, options = {}, make }) {
  const rnd = mulberry(seed);
  const follow = createFollowCam(undefined, options);
  const inputs = [];
  const outputs = [];
  let now = 3.25;
  for (let i = 0; i < frames; i += 1) {
    const dt = make.dt ? make.dt(i, rnd) : 1 / 90 + rnd() * (1 / 24);
    now += dt;
    const frame = make(i, now, rnd);
    const input = frame.input;
    if (frame.reset) follow.reset();
    if (frame.view !== undefined) follow.setView(CAMERA_VIEWS[frame.view]);
    if (frame.zoom !== undefined) follow.zoom(frame.zoom);
    if (frame.look) follow.look(frame.look[0], frame.look[1], now, Boolean(frame.look[2]));
    const out = follow.update(input, now, frame.dt ?? dt);
    inputs.push(
      ...input.me, input.facing, input.down ? 1 : 0, ...(input.foe ?? [NONE, NONE, NONE]), input.running ? 1 : 0, input.speed ?? 0,
      ...(input.velocity ?? [NONE, NONE, NONE]), input.room ?? 1, input.moving ? 1 : 0, ...(input.intent ?? [NONE, NONE]), input.aspect ?? 16 / 9,
      now, frame.dt ?? dt, ...(frame.look ? [frame.look[0], frame.look[1], frame.look[2] ? 1 : 0] : [NONE, NONE, 0]), frame.zoom ?? NONE,
      frame.view ?? -1, frame.reset ? 1 : 0, 0,
    );
    outputs.push(...out.target, out.yaw, out.pitch, out.distance, ...out.subject);
  }
  if (inputs.length !== frames * FRAME_IN) throw new Error(`followcam golden: ${name} has ${inputs.length / frames} doubles a frame`);
  return { name, frames, reduced: options.reduced ? 1 : 0, inputs: b64(inputs), outputs: b64(outputs) };
}

/** A man walking at `pace` m/s along a heading turning at `turn` rad/s from `start`. */
function walker({ start = [0, 0.95, 0], heading = 0, pace = 1.4, turn = 0 }) {
  const at = start.slice();
  let way = heading;
  return (dt, { moving = true, speedScale = 1, wobble = 0 } = {}) => {
    way += turn * dt;
    const speed = moving ? pace * speedScale : 0;
    // (he faces (cos yaw, −sin yaw) on the floor: followcam.js behindYaw)
    const v = [Math.cos(way) * speed, 0, -Math.sin(way) * speed];
    at[0] += v[0] * dt;
    at[2] += v[2] * dt;
    return { me: [at[0], at[1] + wobble, at[2]], facing: way, velocity: v, speed };
  };
}

const RUNS = [];

// walk
{
  const w = walker({ heading: 0.4, pace: 1.3, turn: 0 });
  let turn = 0;
  RUNS.push(run('walk', {
    frames: 420, seed: 11,
    make: (i, now, rnd) => {
      turn = i < 60 ? 0 : i < 200 ? 0.9 : i < 260 ? -1.6 : 0;
      const dt = 1 / 60;
      const m = w(dt, { moving: i < 300, wobble: Math.sin(i * 0.7) * 0.02 });
      m.facing += turn * (i - 60) * 0.004;
      const moving = i < 300;
      const frame = { input: { me: m.me, facing: m.facing, down: false, foe: null, running: false, speed: m.speed, velocity: i % 3 === 0 ? null : m.velocity, room: 1, moving, intent: moving ? [Math.cos(m.facing + 0.2), -Math.sin(m.facing + 0.2)] : null, aspect: 16 / 9 } };
      if (i >= 320 && i < 340) frame.look = [0.03 + rnd() * 0.01, -0.01, 0];
      return frame;
    },
  }));
}

// run
{
  const w = walker({ heading: -1.1, pace: 6.2, turn: 0 });
  RUNS.push(run('run', {
    frames: 360, seed: 23,
    make: (i, now, rnd) => {
      const m = w(1 / 50, { moving: true, speedScale: i < 30 ? i / 30 : 1 });
      let facing = m.facing;
      if (i >= 120 && i < 170) facing += Math.PI * Math.min(1, (i - 120) / 25);
      else if (i >= 170 && i < 220) facing += Math.PI;
      else if (i >= 220 && i < 260) facing += 2.6;
      const frame = { input: { me: m.me, facing, down: false, foe: null, running: true, speed: m.speed, velocity: m.velocity, room: 1, moving: true, intent: [Math.cos(facing), -Math.sin(facing)], aspect: 16 / 9 } };
      if (i >= 280 && i < 290) frame.look = [-0.05, 0.02, 0];
      return frame;
    },
  }));
}

// lock
{
  const w = walker({ heading: 2.0, pace: 1.1, turn: 0.3 });
  RUNS.push(run('lock', {
    frames: 480, seed: 37,
    make: (i, now, rnd) => {
      const m = w(1 / 60, { moving: i < 400 });
      const gap = i < 120 ? 1.8 : i < 360 ? 1.8 + (i - 120) * 0.06 : 16.2;
      const foe = [m.me[0] + Math.cos(0.7 + i * 0.002) * gap, 0.9 + Math.sin(i * 0.05) * 0.05, m.me[2] - Math.sin(0.7 + i * 0.002) * gap];
      const frame = { input: { me: m.me, facing: m.facing, down: false, foe: i < 440 ? foe : null, running: false, speed: m.speed, velocity: m.velocity, room: 1, moving: false, intent: null, aspect: 16 / 9 } };
      if (i === 60) frame.view = 1;
      if (i === 180) frame.view = 2;
      if (i === 300) frame.view = 0;
      if (i === 200) frame.zoom = 1.6;
      if (i === 250) frame.zoom = 0.5;
      if (i === 260) frame.zoom = 0.1;
      if (i >= 320 && i < 330) frame.look = [0.04, 0.03, 1];
      return frame;
    },
  }));
}

// down
{
  const w = walker({ heading: 0.1, pace: 1.2, turn: -0.2 });
  RUNS.push(run('down', {
    frames: 300, seed: 41,
    make: (i, now, rnd) => {
      const down = i >= 80 && i < 200;
      const m = w(1 / 60, { moving: !down });
      const me = down ? [m.me[0] + Math.sin(i * 0.3) * 0.2, 0.25 + Math.sin(i * 0.9) * 0.05, m.me[2]] : m.me;
      return { input: { me, facing: m.facing + (down ? Math.sin(i * 0.2) * 1.5 : 0), down, foe: null, running: false, speed: down ? 0 : m.speed, velocity: down ? [0, 0, 0] : m.velocity, room: 1, moving: !down, intent: down ? null : [1, 0], aspect: 16 / 9 } };
    },
  }));
}

// tight
{
  const w = walker({ heading: 3.0, pace: 2.4, turn: 0.5 });
  RUNS.push(run('tight', {
    frames: 300, seed: 53, options: { reduced: true },
    make: (i, now, rnd) => {
      const m = w(1 / 60, { moving: true });
      const room = i < 60 ? 1 : i < 160 ? 0.4 + 0.2 * Math.sin(i * 0.1) : 0.97;
      // (a jump's gather and flight: the anchor's height is the jump's from, main.js followCamera)
      const me = i >= 200 && i < 240 ? [m.me[0], 0.95, m.me[2]] : m.me;
      return { input: { me, facing: m.facing, down: false, foe: null, running: i > 100, speed: m.speed, velocity: m.velocity, room, moving: true, intent: [Math.cos(m.facing - 0.6), -Math.sin(m.facing - 0.6)], aspect: 9 / 19.5 } };
    },
  }));
}

// reset
{
  const w = walker({ heading: 1.0, pace: 5, turn: 0.8 });
  const dts = (i, rnd) => (i === 40 ? 0 : i === 41 ? 0.35 : 1 / 30 + rnd() * 0.01);
  const make = (i, now, rnd) => {
    const m = w(1 / 30, { moving: true });
    const frame = { input: { me: m.me, facing: m.facing, down: false, foe: i >= 100 && i < 130 ? [m.me[0] + 2, 1, m.me[2] + 1] : null, running: true, speed: m.speed, velocity: null, room: 1, moving: true, intent: null } };
    if (i === 60) frame.reset = true;
    return frame;
  };
  make.dt = dts;
  RUNS.push(run('reset', { frames: 160, seed: 61, make }));
}

// ---- the helpers on fixed inputs ---------------------------------------------------------------------------------------------------------
const rnd = mulberry(99);
const springs = [];
for (let i = 0; i < 40; i += 1) {
  const args = [rnd() * 10 - 5, rnd() * 4 - 2, rnd() * 10 - 5, 0.5 + rnd() * 8, i === 0 ? 0 : rnd() * 0.2];
  springs.push(...args, ...cam.spring(...args));
}
const turns = [];
for (let i = 0; i < 40; i += 1) {
  const yaw = rnd() * 12 - 6;
  const facing = rnd() * 12 - 6;
  const speed = rnd() * 8;
  turns.push(yaw, facing, speed, cam.behindYaw(facing), cam.runFollowRate(speed), cam.runFollowGoal(yaw, facing));
}
const leads = [];
for (let i = 0; i < 40; i += 1) {
  const heading = rnd() * 6 - 3;
  const turnRate = rnd() * 10 - 5;
  const intent = i % 4 === 0 ? null : rnd() * 6 - 3;
  const speed = rnd() * 4;
  leads.push(heading, turnRate, intent ?? NONE, speed, cam.aheadLead({ heading, turnRate, intent, speed }));
}
const frames = [];
for (let i = 0; i < 30; i += 1) {
  const orbit = { target: [rnd() * 6 - 3, rnd() * 2, rnd() * 6 - 3], yaw: rnd() * 6 - 3, pitch: rnd() * 1.2 - 0.1, distance: 1 + rnd() * 8 };
  const point = [rnd() * 8 - 4, rnd() * 2, rnd() * 8 - 4];
  const aspect = i % 3 === 0 ? 9 / 19.5 : 16 / 9;
  const eye = cam.orbitCamera(orbit);
  const shot = cam.framePoint(orbit, point, aspect);
  frames.push(...orbit.target, orbit.yaw, orbit.pitch, orbit.distance, ...point, aspect, ...eye, shot.x, shot.y, shot.ahead);
}
const locks = [];
for (let i = 0; i < 40; i += 1) {
  const me = [rnd() * 6 - 3, 0.9 + rnd() * 0.1, rnd() * 6 - 3];
  const gap = [0.5, 1.5, 2.9, 3.1, 6, 9, 11.9, 12.5, 25][i % 9] * (0.9 + rnd() * 0.2);
  const angle = rnd() * 6.28;
  const foe = [me[0] + Math.cos(angle) * gap, 0.85 + rnd() * 0.2, me[2] + Math.sin(angle) * gap];
  const aspect = i % 5 === 0 ? 9 / 19.5 : 16 / 9;
  const zoom = i % 7 === 0 ? 1.7 : 1;
  const view = i % 3;
  const framed = cam.lockFraming({ me, foe, aspect, zoom, view: FOLLOW_CAM.views[CAMERA_VIEWS[view]] });
  locks.push(...me, ...foe, aspect, zoom, view, ...framed.target, framed.yaw, framed.pitch, framed.distance, framed.far);
}

const golden = {
  frameIn: FRAME_IN,
  runs: RUNS,
  springs: b64(springs),
  turns: b64(turns),
  leads: b64(leads),
  frames: b64(frames),
  locks: b64(locks),
};
const text = `${JSON.stringify(golden, null, 1)}\n`;
const ok = writeGeneratedFile(OUT, text, { generator: 'golden/followcam.mjs', label: 'followcam.json' });
if (!ok) process.exit(1);
console.log(`followcam.json: ${RUNS.map((r) => `${r.name} ${r.frames}`).join(', ')} frames; ${springs.length / 7} springs, ${turns.length / 6} turns, ${leads.length / 5} leads, ${frames.length / 16} frame points, ${locks.length / 16} lock framings (${text.length} bytes)`);
