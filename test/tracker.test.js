// Level mode, the tracker (src/levelmode/awareness.js AWARE.track, a spawn's `track`): a man set on the player's way by his prints, let go a
// while after the player leaves the start, walking it in order at his own pace. He knows where the player has been, never where he is,
// and finds him only by the ordinary watch. Where the prints end and he has not found the man he searches round their end, loiters, walks
// back down them and is gone till they go on a set distance past it, then comes on from there, going and coming only where the player
// cannot see it; a rest or a retry has him gone in the same way, to come on once the player is as far past the rest as he was behind it,
// and no less than that distance.

import { test } from 'node:test';
import assert from 'node:assert/strict';
import { thinkAll } from '../src/ai.js';
import { P, PRESETS } from '../src/body.js';
import { advance } from '../src/physics.js';
import { rampOf, slabOf } from '../src/physics/terrain.js';
import { mindState } from '../src/levelmode/awareness.js';
import { createLevelWorld, levelThink, respawnPlayer, restAtPoint } from '../src/levelmode/level.js';
import { stageThink } from '../src/levelmode/stage.js';

// The night's watch (levelmode/stages/pyongyang-night.js): sight by stance, the chase.
const NIGHT = { sightByStance: { run: 14, walk: 10, still: 5, crawl: 2 }, sprintUnseen: false, chase: true };

/**
 * A flat field, the starved man at the origin facing +x, the tracker `t` (the odachi samurai) held at `post` with `track`; a rest if given.
 * (The field has no haze and no walls: he is out of the player's sight only past a reach, 12 m unless the test says, as the night's 22.)
 */
function field({ track = {}, rest = null, post = [-4, 0, 0], hold = 'tracker', start = [0, 0, 0], facing = 0, solids = [] } = {}) {
  const spawns = [{ id: 't', preset: 'odachi', role: 'enemy', tier: 2, post, facing, track: { unseen: { reach: 12 }, ...track }, ...(hold ? { hold } : {}) }];
  const section = { id: 'a', name: 'A', bounds: [{ at: [0, 0], size: [300, 300] }], terrain: [slabOf([0, 0], [300, 300], 0, { id: 'floor' }), ...solids], portals: [], spawns, items: [], levers: [], gates: [], ladders: [], ...(rest ? { rest } : {}) };
  const stage = { id: 'field', title: 'Field', sea: -8, start: { section: 'a', at: start, facing }, sections: [section], aware: NIGHT };
  return createLevelWorld(stage, structuredClone(PRESETS.starved), { seed: 7 });
}

const hips = (fighter) => [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
const apart = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1]);
const trackerOf = (world) => world.fighters.find((fighter) => fighter.spawn?.id === 't');

/** `seconds` of the stage, the player walking `route` ([x, z] points) at `pace` m/s and then standing still; `each(world)` every 0.1 s. */
function play(world, seconds, { route = [], pace = 1.4, each = null } = {}) {
  const me = world.fighters[0];
  const left = route.map((point) => [...point]);
  const step = (current, dt) => {
    levelThink(current, dt);
    thinkAll(current, dt, new Set([0]));
    while (left.length && apart(hips(me), left[0]) < 0.5) left.shift();
    Object.assign(me, { walking: true, running: false, runMode: false });
    if (left.length) Object.assign(me, { goTo: [left[0][0], 0, left[0][1]], move: 1, walkSpeed: pace });
    else Object.assign(me, { goTo: [hips(me)[0] + Math.cos(me.yaw) * 3, 0, hips(me)[1] - Math.sin(me.yaw) * 3], move: 0, walkSpeed: null });
  };
  for (let t = 0; t < seconds - 1e-9; t += 0.1) {
    advance(world, 0.1, (current, dt) => stageThink(current, dt, step));
    each?.(world);
  }
}

test('a tracker walks the player\'s trail in order at his own pace, aiming only at its prints, never at the player; he finds a man who stops on it', () => {
  const world = field({ track: { delay: 15 } });
  const tracker = trackerOf(world);
  const me = world.fighters[0];
  const states = new Set();
  const corners = [Infinity, Infinity];
  const off = [];
  const at = {};
  play(world, 72, {
    route: [[24, 0], [24, -24], [4, -24]],
    each: (current) => {
      states.add(mindState(current, tracker.id));
      if (tracker.move > 0) {
        // (Wherever he is going, it is a point the player walked: none of his aims is where the player is now.)
        const [x, , z] = tracker.goTo;
        if (!current.stage.tracks.way.some((point) => Math.abs(point.x - x) < 1e-9 && Math.abs(point.z - z) < 1e-9)) off.push([x, z]);
        assert.ok(apart([x, z], hips(me)) > 1, 'not aimed at the player');
      }
      corners[0] = Math.min(corners[0], apart(hips(tracker), [24, 0]));
      corners[1] = Math.min(corners[1], apart(hips(tracker), [24, -24]));
      for (const second of [22, 38]) if (Math.abs(current.time - second) < 0.05) at[second] = hips(tracker);
    },
  });
  assert.deepEqual(off, [], 'every aim a point of the trail');
  assert.ok(!states.has('aggro') && !states.has('charge') && !states.has('search'), `unaware the whole way: ${[...states]}`);
  assert.ok(states.has('track'));
  // He turned both corners where the player did, not across them toward where the player was.
  assert.ok(corners[0] < 1.5 && corners[1] < 1.5, `corners passed at ${corners.map((value) => value.toFixed(2))} m`);
  // At his walk (the spawn's pace, 1.1 m/s by default), not the patrols' footwork or a run.
  const pace = apart(at[22], at[38]) / 16;
  assert.ok(pace > 0.95 && pace < 1.25, `${pace.toFixed(2)} m/s`);
  // The player has stood still at the trail's end in the open since about 49 s: walking up the trail at him, the tracker makes him out
  // by the ordinary watch (5 m standing still, his cone) and turns on him.
  play(world, 20);
  assert.ok(['aggro', 'charge'].includes(mindState(world, tracker.id)) || me.state === 'out', mindState(world, tracker.id));
});

test('prints laid along a bank\'s cross-slope are walked at his pace: he passes those he is level with a little below, as the night\'s gap has them', () => {
  // (A bank as the Last Night's at the town's south gap: rising 0.5 m in each metre across the way; the player up onto it from the flat
  // beside it, along its middle, and down again. Without the rule he stalled on it, a print each three seconds, on and off its edge.)
  const bank = rampOf([11.25, 30], [4.5, 40], 2.25, 0, { bottom: 0 });
  const world = field({ track: { delay: 12 }, post: [16, 0, -4], start: [16, 0, 0], facing: -Math.PI / 2, solids: [bank] });
  const tracker = trackerOf(world);
  const crossed = {};
  play(world, 70, { route: [[16, 14], [12, 14], [12, 46], [16, 48], [16, 90]], each: () => {
    for (const z of [16, 36]) if (crossed[z] === undefined && hips(tracker)[1] > z) crossed[z] = world.time;
  } });
  assert.equal(mindState(world, tracker.id), 'track');
  const pace = 20 / (crossed[36] - crossed[16]);
  assert.ok(pace > 0.8, `${pace.toFixed(2)} m/s along the bank`);
});

test('where the trail ends and he has not found the man, he searches round its end, loiters, walks back and is gone out of the player\'s sight, and comes on when it goes on; in the open he finds him', () => {
  const reach = 12;
  const run = (ghost) => {
    const world = field({ track: { delay: 10, loiter: 6, behind: 10, unseen: { reach } } });
    // (The ghost walk, the designer's: the watch does not see him, so the end of his trail finds no one there.)
    world.stage.ghost = ghost;
    const tracker = trackerOf(world);
    const me = world.fighters[0];
    const states = new Set();
    const sides = new Set();
    let goneAt = null;
    play(world, 80, { route: [[16, 0]], each: (current) => {
      states.add(mindState(current, tracker.id));
      const [dx, dz] = [hips(tracker)[0] - 16, hips(tracker)[1]];
      if (!tracker.dormant && Math.hypot(dx, dz) > 2 && Math.hypot(dx, dz) < 4) sides.add(Math.round(Math.atan2(dz, dx) / (Math.PI / 2)) & 3);
      if (goneAt === null && tracker.dormant && states.has('track')) goneAt = apart(hips(tracker), hips(me));
    } });
    return { world, tracker, me, states, sides, goneAt };
  };
  const unfound = run(true);
  assert.ok(![...unfound.states].some((state) => ['aggro', 'charge', 'search'].includes(state)), `${[...unfound.states]}`);
  // (Round the end of the trail, on three sides of it at least.)
  assert.ok(unfound.sides.size >= 3, `round it on ${unfound.sides.size} sides`);
  // (Gone only out of the player's sight: past the reach the stage gives, there being nothing between them on the field.)
  assert.ok(unfound.goneAt > reach, `gone ${unfound.goneAt?.toFixed(1)} m off`);
  // The player goes on: so does the tracker, from the end of the trail, coming back into the world out of the player's sight.
  let cameAt = null;
  play(unfound.world, 30, { route: [[60, 0]], each: () => {
    if (cameAt === null && !unfound.tracker.dormant) cameAt = apart(hips(unfound.tracker), hips(unfound.me));
  } });
  assert.ok(cameAt > reach, `came on ${cameAt?.toFixed(1)} m off`);
  assert.equal(mindState(unfound.world, unfound.tracker.id), 'track');
  assert.ok(hips(unfound.tracker)[0] > 20, `on along it: x ${hips(unfound.tracker)[0].toFixed(1)}`);
  // (Counted out of those awake while he was gone, and in again: world.awake.)
  assert.equal(unfound.world.awake, unfound.world.fighters.filter((fighter) => !fighter.dormant).length);
  // The same stop, watched: a man standing at the end of his trail is made out.
  const open = run(false);
  assert.ok(open.states.has('aggro') || open.states.has('charge'), `found: ${[...open.states]}`);
});

test('drawn off the trail by a noise, he looks, gives it up and goes back to the trail where he left it, not to his post', () => {
  const world = field({ track: { delay: 10 } });
  const tracker = trackerOf(world);
  play(world, 25, { route: [[80, 0]] });
  assert.equal(mindState(world, tracker.id), 'track');
  const [x] = hips(tracker);
  // A clash of arms 8 m off his line (any noise he hears: AWARE.noiseRadius).
  world.stage.aware.clashes.push({ x, z: 8, y: 0, time: world.time, by: -1 });
  const states = [];
  let home = Infinity;
  play(world, 40, { route: [[120, 0]], each: (current) => {
    if (states.at(-1) !== mindState(current, tracker.id)) states.push(mindState(current, tracker.id));
    home = Math.min(home, apart(hips(tracker), [-4, 0]));
  } });
  assert.match(states.join(' '), /^track search return track/);
  assert.ok(home > 10, 'never back to his post');
  assert.ok(hips(tracker)[0] > x, `on the trail again and on along it: x ${hips(tracker)[0].toFixed(1)} from ${x.toFixed(1)}`);
  assert.ok(Math.abs(hips(tracker)[1]) < 1.5, 'on the trail');
});

test('a rest has him gone till the player is `behind` m on past the hiding place, or as far as he was behind if farther, then on the prints there; a retry the same', () => {
  const behind = 12;
  const rest = { id: 'h', at: [20, 0, 0] };
  // (On the open field only distance takes him out of the player's sight: the stage's reach for it, `unseen`.)
  const track = { delay: 10, behind, unseen: { reach: 10 } };
  const outOf = 3;
  const world = field({ track, rest });
  const tracker = trackerOf(world);
  const way = () => world.stage.tracks.way;
  // Back along the prints from their end to where he stands (m, their own measure).
  const back = () => {
    const nearest = way().reduce((best, point) => (apart([point.x, point.z], hips(tracker)) < apart([best.x, best.z], hips(tracker)) ? point : best));
    return way().at(-1).s - nearest.s;
  };
  /** On to `x` until he is let go again: how far back he is then. */
  const comesOn = (x) => {
    for (let t = 0; t < 30 && tracker.dormant; t += 0.5) play(world, 0.5, { route: [[x, 0]] });
    assert.ok(!tracker.dormant, 'let go again');
    return back();
  };
  play(world, 26, { route: [[20, 0]] });
  assert.ok(back() < behind - 2, `close behind before the rest: ${back().toFixed(1)} m`);
  restAtPoint(world, rest);
  assert.equal(tracker.dormant, true, 'gone');
  const length = way().length;
  // (Counted from the last print he left within `outOf` of the rest: his moving about in the hiding place counts for nothing.)
  const first = comesOn(60);
  assert.ok(first > behind + outOf - 1 && first < behind + outOf + 2, `on again ${first.toFixed(1)} m back`);
  assert.equal(mindState(world, tracker.id), 'track');
  // A death further on: the prints since the rest are forgotten, and he is as the rest left him.
  play(world, 5, { route: [[60, 0]] });
  respawnPlayer(world);
  assert.equal(way().length, length);
  assert.equal(tracker.dormant, true, 'gone again');
  const second = comesOn(60);
  assert.ok(second > behind + outOf - 1 && second < behind + outOf + 2, `after the retry ${second.toFixed(1)} m back`);
  // Farther back than `behind` at a rest, he comes on as far behind as he was: never nearer.
  const far = field({ track, rest });
  const late = trackerOf(far);
  const farBack = () => {
    const nearest = far.stage.tracks.way.reduce((best, point) => (apart([point.x, point.z], hips(late)) < apart([best.x, best.z], hips(late)) ? point : best));
    return far.stage.tracks.way.at(-1).s - nearest.s;
  };
  play(far, 15, { route: [[20, 0]] });
  const was = farBack();
  assert.ok(was > behind + 3, `far back: ${was.toFixed(1)} m`);
  restAtPoint(far, rest);
  assert.equal(late.dormant, true, 'gone');
  for (let t = 0; t < 40 && late.dormant; t += 0.5) play(far, 0.5, { route: [[80, 0]] });
  assert.ok(farBack() > was - 2.5, `on again ${farBack().toFixed(1)} m back, was ${was.toFixed(1)}`);
  // A retry from the start: held again, and let go only once the player is away again and the delay is over.
  const fresh = field({ track: { ...track, delay: 3 } });
  const second2 = trackerOf(fresh);
  play(fresh, 10, { route: [[12, 0]] });
  assert.ok(!second2.dormant);
  respawnPlayer(fresh);
  assert.equal(second2.dormant, true, 'held again');
  play(fresh, 2, { route: [[40, 0]] });
  assert.equal(second2.dormant, true, 'not yet');
  play(fresh, 10, { route: [[40, 0]] });
  assert.ok(!second2.dormant, 'let go again');
});
