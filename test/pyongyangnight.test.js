// The Last Night's stage (levelmode/stages/pyongyang-night.js): laid on the story's Pyongyang, its rounds walkable on the town's own
// floors, the gap open and the rest of the town's edge shut, the same night every time, and a samurai who sees the civilian kills him.

import test from 'node:test';
import assert from 'node:assert/strict';
import { thinkAll } from '../src/ai.js';
import { P } from '../src/body.js';
import { createLevelWorld, levelThink } from '../src/levelmode/level.js';
import { levelPreset } from '../src/levelmode/presets.js';
import { checkStage, regionContains, updateStage } from '../src/levelmode/stage.js';
import { AWARE, mindState, updateAwareness } from '../src/levelmode/awareness.js';
import { LEVEL_CONFIG } from '../src/levelmode/config.js';
import { STAGES } from '../src/levelmode/stages.js';
import { NIGHT_CAST, NIGHT_GAP, NIGHT_GOAL, NIGHT_ROUTE, NIGHT_START, PYONGYANG_NIGHT } from '../src/levelmode/stages/pyongyang-night.js';
import { advance, placeOnFloor } from '../src/physics.js';
import { createTerrain, floorAt, rayBlocked } from '../src/physics/terrain.js';
import { setLangNow, tname } from '../src/i18n/words.js';
import { PY_NIGHT_FIRES, pyongyangPlan } from '../src/places/pyongyang.js';
import { PY_SLAUGHTER, PY_SLAUGHTER_SWITCH, pySlaughterSolids } from '../src/places/pyongyang-slaughter.js';

const stage = PYONGYANG_NIGHT;
const terrain = createTerrain(stage.sections.flatMap((section) => section.terrain ?? []));
const spawns = stage.sections.flatMap((section) => section.spawns ?? []);
const guards = spawns.filter((spawn) => spawn.role === 'enemy');
const rounds = guards.filter((spawn) => !spawn.track);
const hips = (fighter) => [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];

/**
 * Whether a straight walk from a to b ([x, z], starting on the floor at `y`) is open: no step over half a metre, no wall at the knee or the
 * chest. Null if it is (the floor at its end in `reached.floor`), else where it snags.
 */
const reached = { floor: 0 };
function walkable(a, b, y) {
  const length = Math.hypot(b[0] - a[0], b[1] - a[1]);
  const count = Math.max(1, Math.ceil(length / 0.4));
  let floor = floorAt(terrain, a[0], a[1], y + 0.6);
  for (let k = 1; k <= count; k += 1) {
    const at = [a[0] + ((b[0] - a[0]) * k) / count, a[1] + ((b[1] - a[1]) * k) / count];
    const next = floorAt(terrain, at[0], at[1], floor + 0.6);
    if (!Number.isFinite(next) || Math.abs(next - floor) > 0.5) return { at, from: floor, to: next };
    const was = [a[0] + ((b[0] - a[0]) * (k - 1)) / count, a[1] + ((b[1] - a[1]) * (k - 1)) / count];
    if (rayBlocked(terrain, was, at, floor + 0.5, next + 0.5) || rayBlocked(terrain, was, at, floor + 1.3, next + 1.3)) return { at, blocked: true };
    floor = next;
  }
  reached.floor = floor;
  return null;
}

test('the stage is sound, registered, and has 6 to 8 samurai of the cast walking rounds, and a ninth on the player\'s prints', () => {
  assert.deepEqual(checkStage(stage), []);
  assert.equal(STAGES.pyongyangNight, stage);
  assert.ok(rounds.length >= 6 && rounds.length <= 8, `${rounds.length} rounds`);
  for (const guard of rounds) {
    assert.ok([NIGHT_CAST.samurai, NIGHT_CAST.torch].includes(guard.preset), `${guard.id}: ${guard.preset}`);
    assert.ok(guard.patrol?.length >= 2, `${guard.id} walks a round`);
  }
  // The tracker (levelmode/awareness.js AWARE.track): the nodachi samurai, no torch, held till he is let go, in the section that is always
  // awake (the town's: its bounds hold every stretch and the ice), let go once the player is out of the yard he starts in.
  const trackers = guards.filter((spawn) => spawn.track);
  assert.equal(trackers.length, 1);
  const [tracker] = trackers;
  assert.equal(tracker.preset, NIGHT_CAST.samurai);
  assert.ok(tracker.hold);
  assert.ok(stage.sections.find((section) => section.id === 'town').spawns.includes(tracker));
  assert.ok(regionContains(tracker.track.from, NIGHT_START.at[0], NIGHT_START.at[2]) && !regionContains(tracker.track.from, 24.3, 9.5), 'from the yard, out at its gate');
  // (He goes and comes only past the night's draw range for a dark man, levelmode/visibility.js drawnThroughHaze: 20.9 m.)
  assert.ok(tracker.track.unseen.reach > 20.9);
  // (Three rounds carry a torch, one a stretch.)
  const torched = stage.sections.map((section) => (section.spawns ?? []).filter((spawn) => spawn.preset === NIGHT_CAST.torch).length);
  assert.equal(NIGHT_CAST.torch, 'torchSamurai');
  assert.deepEqual(torched, [1, 1, 1, 0]);
  // (Seen, he is run down: the chase, levelmode/awareness.js AWARE.chase.)
  assert.deepEqual(stage.aware, { sightByStance: { run: 14, walk: 10, still: 5, crawl: 2 }, sprintUnseen: false, chase: true, patrolPace: 1.1 });
  assert.equal(stage.fleeScream, true);
  assert.equal(stage.place, 'pyongyang');
  assert.equal(stage.townWeather.name, 'night');
  // (Three stretches, a hiding place between each: the second and the third begin at one.)
  assert.deepEqual(stage.sections.filter((section) => section.rest).map((section) => section.rest.id), ['hide1', 'hide2']);
  // (A civilian's screen: no fighting controls, no run clock, no item row: levelmode/hud.js LEVEL_HUD.parts.)
  assert.deepEqual(stage.hud, { combat: false, timer: false, items: false });
});

test('every post stands on the town\'s floor, and every round and the route are walkable on it', () => {
  for (const guard of guards) {
    const [x, y, z] = guard.post;
    assert.ok(Math.abs(floorAt(terrain, x, z, y + 0.6) - y) < 0.3, `${guard.id}'s post at ${guard.post} is on ${floorAt(terrain, x, z, y + 0.6)}`);
    const path = [[x, z], ...(guard.patrol ?? [])];
    let floor = y;
    for (let k = 1; k < path.length; k += 1) {
      const snag = walkable(path[k - 1], path[k], floor);
      assert.equal(snag, null, `${guard.id}: ${path[k - 1]} to ${path[k]}: ${JSON.stringify(snag)}`);
      floor = reached.floor;
    }
  }
  let at = [stage.start.at[0], stage.start.at[2]];
  let floor = stage.start.at[1];
  for (const leg of NIGHT_ROUTE) {
    for (const point of leg.points) {
      const snag = walkable(at, point, floor);
      assert.equal(snag, null, `${leg.name}: ${at} to ${point}: ${JSON.stringify(snag)}`);
      floor = reached.floor;
      at = point;
    }
  }
  assert.ok(regionContains(NIGHT_GOAL.area, ...at), 'the route ends on the far bank');
});

test('the town gives onto the river bank only at the gap', () => {
  const middle = (NIGHT_GAP.x[0] + NIGHT_GAP.x[1]) / 2;
  assert.equal(rayBlocked(terrain, [middle, 122.6], [middle, 135], 1.5, 1.2), false);
  for (const x of [25, 45]) assert.equal(rayBlocked(terrain, [x, 122.6], [x, 135], 1.2, 1.2), true, `shut at x ${x}`);
});

/** The page's step for a stage: the stage keeps up, the level thinks, the fight AI thinks for the rest. */
function thinking(world, dt) {
  updateStage(world);
  levelThink(world, dt);
  thinkAll(world, dt, new Set([0]));
}

test('the rounds walk at a man\'s ordinary walk, about 1.1 m/s, pausing at each end as before; a stage that does not ask keeps the footwork\'s', () => {
  assert.equal(AWARE.patrolPace, null, 'a setting of the stage, not of every stage');
  // (The player on the far bank, out of everyone's way: the river stretch's rounds walk. Its two straight ones, on the wall's walk and the
  // ice's edge; the run down to the river is slower, its seven short legs turning down the wall's slope.)
  const world = createLevelWorld(stage, levelPreset(NIGHT_CAST.father), { seed: stage.seed });
  const me = world.fighters[0];
  placeOnFloor(me, 20, 600, floorAt(world.arena.terrain, 20, 600, 3), 0);
  updateStage(world, true);
  const walking = world.fighters.filter((fighter) => ['wallwalk', 'iceedge'].includes(fighter.spawn?.id) && !fighter.dormant);
  assert.equal(walking.length, 2);
  const went = new Map(walking.map((fighter) => [fighter, { moving: 0, metres: 0, still: 0, at: hips(fighter) }]));
  for (let t = 0; t < 40; t += 0.1) {
    advance(world, 0.1, thinking);
    for (const [fighter, record] of went) {
      const now = hips(fighter);
      const step = Math.hypot(now[0] - record.at[0], now[1] - record.at[1]);
      if (step / 0.1 > 0.2) {
        record.moving += 0.1;
        record.metres += step;
      } else record.still += 0.1;
      record.at = now;
    }
  }
  for (const [fighter, { moving, metres, still }] of went) {
    const pace = metres / moving;
    assert.ok(pace > 0.95 && pace < 1.25, `${fighter.spawn.id} walks ${pace.toFixed(2)} m/s`);
    assert.ok(still > 2, `${fighter.spawn.id} pauses at the ends (${still.toFixed(1)} s still)`);
  }
});

test('the tracker is held while the player is in the yard, and let go a minute after he is out of it', () => {
  // (The watch alone, stepped: who is let go when. The player held where he is put.)
  const world = createLevelWorld(stage, levelPreset(NIGHT_CAST.father), { seed: stage.seed });
  const tracker = world.fighters.find((fighter) => fighter.spawn?.id === 'tracker');
  const watch = (seconds) => {
    for (let t = 0; t < seconds - 1e-9; t += 0.1) {
      world.time += 0.1;
      updateAwareness(world);
    }
  };
  watch(90);
  assert.equal(tracker.dormant, true, 'held while he is in the yard');
  // (Out of the yard and on down the broad street, out of sight of the house's door: he is let go only where the player cannot see it.)
  placeOnFloor(world.fighters[0], 50, 2, 0, 0);
  watch(stage.sections.find((section) => section.id === 'town').spawns[0].track.delay - 1);
  assert.equal(tracker.dormant, true, 'not yet');
  watch(2);
  assert.ok(!tracker.dormant, 'let go');
  assert.equal(mindState(world, tracker.id), 'return', 'to the prints');
});

test('the same night every time: the rounds walk alike whatever seed the page asks for, the stage\'s own (stage.seed) being its night', () => {
  // (As main.js builds it: createLevelWorld with the page's running seed, which a stage with a night of its own does not take.)
  const where = (seed) => {
    const world = createLevelWorld(stage, levelPreset(NIGHT_CAST.father), { seed });
    advance(world, 12, thinking);
    return world.fighters.filter((fighter) => fighter.spawn?.role === 'enemy' && !fighter.dormant).map((fighter) => hips(fighter).map((v) => v.toFixed(3)).join());
  };
  const first = where(1);
  assert.ok(first.length >= 2, 'the first stretch\'s rounds are awake');
  assert.deepEqual(where(99), first);
  assert.deepEqual(where(stage.seed), first);
});

/**
 * The civilian walking east along the broad street toward the round from 44 m (past any stance's distance), and once a round has him,
 * turning and running back west, as a player would. `stage` the night, or the night with a switch off. Where he was made out (m from the
 * man who did), whether he screamed, when he died.
 */
function caughtWalking(night) {
  const world = createLevelWorld(night, levelPreset(NIGHT_CAST.father), { seed: night.seed });
  const me = world.fighters[0];
  placeOnFloor(me, 40, 2, floorAt(world.arena.terrain, 40, 2, 2), 0);
  updateStage(world, true);
  const rounds = world.fighters.filter((fighter) => fighter.spawn?.role === 'enemy');
  let noticed = null;
  let screamed = false;
  const think = (current, dt) => {
    thinking(current, dt);
    if (!noticed) {
      const round = rounds.find((each) => !each.dormant && ['aggro', 'charge'].includes(mindState(current, each.id)));
      if (round) noticed = Math.hypot(hips(round)[0] - hips(me)[0], hips(round)[1] - hips(me)[1]);
    }
    const [x] = hips(me);
    me.walking = true;
    Object.assign(me, noticed === null ? { goTo: [x + 3, 0, 2], move: 0.5, running: false, runMode: false } : { goTo: [x - 3, 0, 2], move: 1, running: true, runMode: true });
    if (me.screaming) screamed = true;
  };
  let out = null;
  for (let t = 0; t < 120 && out === null; t += 0.5) {
    advance(world, 0.5, think);
    if (me.state === 'out') out = world.time;
  }
  return { noticed, screamed, out };
}

test('a civilian walking at a round in the dark is made out at the walk\'s distance, runs, screams, and is run down and killed', () => {
  // (Each of the night's three mechanics is asked for: sight by stance, the scream in flight, the chase. With sight by stance off he is
  // made out at the smoke's 16 m; with the scream off he runs silent; with the chase off the samurai walks and he gets away.)
  const { noticed, screamed, out } = caughtWalking(stage);
  const { walk, still } = stage.aware.sightByStance;
  assert.ok(noticed !== null && noticed <= walk + 0.5 && noticed > still, `made out at ${noticed?.toFixed(1)} m`);
  assert.equal(screamed, true, 'he screams as he runs');
  assert.notEqual(out, null, 'run down and killed within two minutes');
});

test('the night\'s words in Chinese: the hiding places\' button is to hide (躲藏), not the kit\'s animal hide; their names and what is said there', () => {
  const rests = stage.sections.filter((section) => section.rest).map((section) => section.rest);
  setLangNow('zh');
  try {
    for (const rest of rests) {
      assert.equal(tname(rest.label), '躲藏');
      assert.match(tname(rest.name), /[\u4e00-\u9fff]/, rest.name);
    }
    assert.equal(tname('Hide'), '兽皮', 'the kit\'s hide is still a hide');
    assert.match(tname(stage.restText), /[\u4e00-\u9fff]/);
    for (const section of stage.sections.filter((each) => each.id !== 'town')) assert.match(tname(section.name), /[\u4e00-\u9fff]/, section.name);
    assert.match(tname(NIGHT_GOAL.name), /[\u4e00-\u9fff]/);
  } finally {
    setLangNow('en');
  }
  assert.equal(tname(rests[0].label), 'Hide');
});

test('the ruins are cover: their stubs, posts and roof slabs are the stage\'s solids, hiding a man low behind them; the dead are walked through', () => {
  const ruins = pySlaughterSolids(pyongyangPlan(), PY_NIGHT_FIRES);
  assert.ok(ruins.length > 7 * 4, `${ruins.length} solids`);
  const town = stage.sections.find((section) => section.id === 'town').terrain;
  for (const solid of ruins) assert.ok(town.some((each) => each.at[0] === solid.at[0] && each.at[1] === solid.at[1] && each.top === solid.top), 'in the town\'s terrain');
  // A roof slab come down (the highest of the low solids): a line across it at a crawling man's eye is blocked, a standing man's is not.
  const slab = ruins.filter((solid) => solid.size[0] > 2).sort((a, b) => b.top - a.top)[0];
  const [x, z] = slab.at;
  const across = [Math.sin(slab.yaw), Math.cos(slab.yaw)].map((value) => value * 4);
  const from = [x - across[0], z - across[1]];
  const to = [x + across[0], z + across[1]];
  const floor = floorAt(terrain, x, z, 2);
  assert.equal(rayBlocked(terrain, from, to, floor + 0.4, floor + 0.4), true, 'low behind the slab: hidden');
  assert.equal(rayBlocked(terrain, from, to, floor + 1.6, floor + 1.6), false, 'standing: seen over it');
  // (The dead: no solid where any of them lies.)
  for (const one of PY_SLAUGHTER.dead) assert.ok(!ruins.some((solid) => Math.hypot(solid.at[0] - one.at[0], solid.at[1] - one.at[1]) < 0.3), 'a body is no solid');
  // Switched off, the dressing is not drawn and nothing of it stands.
  PY_SLAUGHTER_SWITCH.on = false;
  try {
    assert.deepEqual(pySlaughterSolids(pyongyangPlan(), PY_NIGHT_FIRES), []);
  } finally {
    PY_SLAUGHTER_SWITCH.on = null;
  }
});

test('the moon\'s shafts: every opening is a gap of a yard wall the light passes, the same each time', async () => {
  const { PY_NIGHT, pyGapOpenings, pyongyangPlan } = await import('../src/places/pyongyang.js');
  // (The way to the moon as the place has it: 70 degrees west of south less the town's turn of 25, 16 degrees up.)
  const [turn, up] = [((90 + PY_NIGHT.moon.bearing - 25) * Math.PI) / 180, (PY_NIGHT.moon.elevation * Math.PI) / 180];
  const way = [Math.cos(turn) * Math.cos(up), Math.sin(up), Math.sin(turn) * Math.cos(up)];
  const openings = pyGapOpenings(pyongyangPlan(), way, PY_NIGHT.gapShafts);
  assert.ok(openings.length > 20, `${openings.length} openings`);
  assert.deepEqual(pyGapOpenings(pyongyangPlan(), way, PY_NIGHT.gapShafts), openings);
  for (const { a, b, gain, dust } of openings) {
    // (The light passes the way of a x b: env/particles.js envBuildBeams makes no beam the other way.)
    const cross = [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
    assert.ok(-(cross[0] * way[0] + cross[1] * way[1] + cross[2] * way[2]) > 0);
    const wide = Math.hypot(a[0], a[2]);
    assert.ok(wide >= PY_NIGHT.gapShafts.least - 1e-6 && wide <= PY_NIGHT.gapShafts.gap[1] + 1e-6, `${wide} m wide`);
    assert.equal(gain, PY_NIGHT.gapShafts.gain);
    assert.equal(dust, 0);
  }
});

test('the hiding places\' markers are low and faint on this stage, and a stage that says nothing keeps the rest\'s own', async () => {
  const { MARKERS, markerLook } = await import('../src/levelmode/markers.js');
  const night = markerLook({ def: PYONGYANG_NIGHT }, 'rest');
  assert.ok(night.lift < 0.3 && night.dim < 1);
  assert.deepEqual(markerLook({ def: {} }, 'rest'), { size: MARKERS.size.rest, lift: MARKERS.lift.rest, dim: 1 });
  assert.deepEqual(markerLook({ def: PYONGYANG_NIGHT }, 'work'), { size: MARKERS.size.work, lift: MARKERS.lift.work, dim: 1 });
});
