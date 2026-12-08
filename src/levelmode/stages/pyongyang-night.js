// "The Last Night" (最后一夜): the story's interlude before chapter 3, as stage data (levelmode/stage.js describes the format). A starving,
// unarmed Korean civilian, the father or the daughter (the other one drew the patrol off at the door), gets out of occupied Pyongyang on
// the night before the Ming army comes up (about 5 February 1593), past the garrison's samurai walking their rounds in the dark.
//
// The ground is the story's own town (places/pyongyang.js, pyongyang-city.js): its solids are the stage's floors and walls, and the
// place draws it (`place`, `townWeather`: the night's weather, PY_NIGHT), so that nothing of the town is drawn twice and nothing is
// stood on that is not drawn. The place's own bounds are kept but for the one gap (NIGHT_GAP) where the town gives onto the river bank.
//
// The way out, in three stretches with a hiding place between each (a rest point: levelmode/checkpoints.js, where a death wakes him):
//
//   burnt   The burnt quarter   x 15..61, z 8..42: the family's yard (x 15..31, z 10..32, its gate on the broad street) by the burnt
//                               block (its ruin still smoulders, PY_NIGHT_FIRES [42.5, 16]); round the block to Hamgumun (含毬門), the
//                               south wall's gate on the market street (x 61), the only way from the inner city to the river.
//   market  The market street   x 51..71, z 42..99: through the gate, the cellar of a burnt house (hide 1), then south down the market
//                               street, 20 m across and open, where three rounds cross: the street's own and the two lanes' (z 66, 99).
//   river   The river wall      x 5..45, z 99..124 and the bank: hide 2 under the river pavilion's floor, then the lane by the yards to the
//                               town's back alley and the gap at its south-west corner where the west wall comes down to the river; under
//                               the wall's walk, with sentries on it, down the bank to the ice; across the frozen Daedong to the far bank.
//
// Axes as the place's: +x east, +z south; heights are the town's (its streets at y 0, the wall walk 4.2 to 5.5, the ice -2.2).
// Every guard is a samurai of the garrison walking a round (spawn.patrol, levelmode/awareness.js), seeded: the same night every time
// (`seed`), so that a round learnt is a round known.
//
// Difficulty, and why. The aim is horror, not a puzzle of the eye: a good run some 15 minutes, a stretch a few minutes of quiet between
// scares, the patrols judged by their steps more than by sight (the smoke hides a man at 12 to 15 m: PY_NIGHT). The rounds are long and
// walked at a man's ordinary walk (1.1 m/s, `aware.patrolPace`, with the 2 to 4 s pauses at each end): a samurai on the market street
// takes about a minute end to end, and the player hears him come and go. (At the footwork's shuffle they had, 0.45 m/s, a round took four
// and a half minutes and the night was mostly waiting: the owner's "too slow".) Behind him all the way, from a minute after he leaves the
// yard, a tracker on his prints (NIGHT_TRACK): the night does not wait for him either. Each stretch has one place that cannot be gone round, only
// timed (the gate passage, the street's middle, the gap under the wall), and one round that turns a corner into the player's way (the
// burnt block's round at its corners; the lane rounds where they come out on the market street). The bank is the most open ground and the
// last: two sentries above it, one at the ice's edge. The ice itself has no guard: its danger is the cold and the open (the far bank is
// 330 m off, not the 150 m the plan supposed: the place's river is that wide), and a sentry who has seen him from the bank behind.

import { PRESETS } from '../../body.js';
import { WORLD } from '../../physics/config.js';
import { wallLine } from '../../physics/terrain.js';
import { PY_NIGHT, PY_NIGHT_FIRES, PYONGYANG_WEATHER, pyongyangPlan, pyongyangSolids } from '../../places/pyongyang.js';
import { pySlaughterFloor, pySlaughterSolids } from '../../places/pyongyang-slaughter.js';
import { LEVEL_PRESETS } from '../presets.js';

/**
 * Who plays and who walks the rounds, by preset key: the first of each list the game has (body.js PRESETS or levelmode/presets.js).
 * The night's own (branch night-cast: the demon-lacquered samurai with the nodachi, the starved father and daughter) first; until they
 * are in, the nodachi samurai of the roster and the Dunnottar vault's starved prisoners stand in for them.
 */
const NIGHT_CAST_WANTED = {
  father: ['pyFather', 'vaultPrisoner'],
  daughter: ['pyDaughter', 'vaultPrisonerWoman'],
  samurai: ['demonOdachi', 'odachi'],
  torch: ['torchSamurai', 'demonOdachi', 'odachi'],
};
const pnKnown = (key) => Boolean(PRESETS[key] || LEVEL_PRESETS[key]);
export const NIGHT_CAST = Object.fromEntries(Object.entries(NIGHT_CAST_WANTED).map(([who, keys]) => [who, keys.find(pnKnown) ?? keys.at(-1)]));

/** The night's air: the night's own climate (physics/config.js, branch night-mechanics), else the storming's day at Pyongyang (-4 C). */
const NIGHT_CLIMATE = WORLD.heat.climates.pyongyangNight ? 'pyongyangNight' : 'pyongyang';

/**
 * The gap where the town gives onto the river bank (m): between `x` [west, east] in the two bound lines the place keeps across the town's
 * south end (pyongyang.js pyongyangSolids: the town's last row at z 124.5, the river field's north edge at z 130). West: the foot of the
 * west wall's inner bank (x 9, where its slope has come down to 1.6 m); east: the first yard's corner (x 15.1). The ground through it is
 * the bank's slope; the river field beyond is the place's own, walled by the west wall's run down to the ice.
 */
export const NIGHT_GAP = { x: [9, 15], lines: [124.5, 130] };

/** The place's solids with its two south bound lines opened at NIGHT_GAP. (A bound is a wall 0.6 thick from y -20 to 60: pyongyang.js.) */
function pnSolids() {
  const solids = pyongyangSolids();
  const out = [];
  for (const solid of solids) {
    const bound = solid.kind === 'wall' && solid.bottom === -20 && Math.abs(solid.yaw ?? 0) < 1e-6 && NIGHT_GAP.lines.some((z) => Math.abs(solid.at[1] - z) < 0.01);
    if (!bound) {
      // (The ground's fields are under snow, the river's ice too: what a step sounds on and what a man crawling or lying gives his heat
      // to, audio/surface.js and physics/afflictions.js; the stone of the walls, gates and terraces stays stone.)
      out.push(solid.kind === 'field' ? { ...solid, style: 'snow' } : solid);
      continue;
    }
    const [x0, x1] = [solid.at[0] - solid.size[0] / 2, solid.at[0] + solid.size[0] / 2];
    const z = solid.at[1];
    if (x0 < NIGHT_GAP.x[0]) out.push(wallLine([x0, z], [NIGHT_GAP.x[0], z], solid.size[1], solid.bottom, solid.top));
    if (x1 > NIGHT_GAP.x[1]) out.push(wallLine([NIGHT_GAP.x[1], z], [x1, z], solid.size[1], solid.bottom, solid.top));
  }
  // The burnt houses' posts still up, their stubs of wall and their roofs come down (places/pyongyang-slaughter.js pySlaughterSolids):
  // cover from the rounds' sight and in the way, as the town's walls are, the night's dressing being shown; the dead are not solids.
  out.push(...pySlaughterSolids(pyongyangPlan(), PY_NIGHT_FIRES));
  return out;
}

// The rounds that carry a torch (the owner's: "some samurai, they are holding a torch light"; the lead's pick, three of the eight, one a
// stretch): the torch-bearer (levelmode/presets.js torchSamurai) walks it in place of the nodachi man. His light is seen far down a street
// and on the walls round him, so the player can watch him come and go and wait for him; and a man inside it is seen the farther. Each is
// a round whose ground lets him be waited out: long and straight, watched from cover, with the way past it timed, not forced.
const NIGHT_TORCHES = {
  // The broad street: 64 m straight past the family's gate. From the yard his light is seen the whole length; he is let go by east
  // before the lane (x 33) is crossed to. The burnt block's round stays dark: its corners are the stretch's fright.
  broad: 'seen the length of the broad street from the family\'s gate',
  // The market street's own round: its whole 67 m, end to end in over a minute. Seen from the cellar's lane and down the street's
  // west side, he is the one round there that can be timed by eye; the two lanes' rounds still come out of the dark across it.
  street: 'seen up and down the market street from its west side',
  // The ice's edge: 40 m along the bank's foot. From the gap his light is seen on the ice and the bank; the way down to the ice is
  // made while he is at the east end. The wall's sentries above stay dark.
  iceedge: 'seen along the ice\'s edge from the gap',
};

// A samurai of the night's rounds: the cast's samurai, unaware until he sees or hears the player (levelmode/awareness.js). Tier 2: a
// garrison's ordinary man under arms. A round of NIGHT_TORCHES is walked by the torch-bearer.
const pnSamurai = (id, post, facing, patrol = null) => ({ id, preset: NIGHT_TORCHES[id] ? NIGHT_CAST.torch : NIGHT_CAST.samurai, role: 'enemy', tier: 2, post, facing, ...(patrol ? { patrol } : {}) });

// The chase's sight in the smoke (m): PY_NIGHT's visibility (see the sections' `vision`).
const PN_SIGHT = PY_NIGHT.visibility;

// Facings (yaw: 0 faces +x, east; a positive yaw turns toward -z, north).
const PN_EAST = 0;
const PN_NORTH = Math.PI / 2;
const PN_WEST = Math.PI;
const PN_SOUTH = -Math.PI / 2;

// ---- Stretch 1: the burnt quarter ------------------------------------------------------------------------------------

/**
 * Where the night begins: in the family's yard (x 15.3..30.7, z 10.3..31.7), between their house (its back to the yard's south wall) and
 * the gate in the north wall (x 23.5..25.2) onto the broad street, facing the gate. The other one is gone out through it.
 */
export const NIGHT_START = { at: [24.3, 0, 21], facing: PN_NORTH };

/**
 * The other one's flight, heard and not seen (story/interlude.js plays it over a dark screen; level.js startFlight runs it in the step):
 * out of the gate and east along the broad street through the barricade's open gateway (x 87) into the governor's quarter, the way the
 * patrol at the door is drawn. Heard first in the street 16 m east of the gate (x 40, 23 m from the player in the yard), not in the yard
 * itself: every scream is a noise the rounds go to look at (awareness.js screamNoises), and one at his side would bring them to where he
 * stands in the dark; from the street they come at it from the east and follow it east, away from the yard. (Out of the door and the
 * first strides down the street are unseen and unheard in the dark: placed, not walked.) `path` [x, z], 94 m; `speed` m/s, a starving
 * body's run for its life (a fit man sprints 6 to 7, a jog is 2.5 to 3); a scream in flight the whole way (levelmode/awareness.js
 * startScream: the take for the voice's sex, held at the head and heard across the town, fainter as it goes and more of it the open air's
 * echo), `breath` s between two (the flight scream's own, AWARE.flee.breath); `silence` s of nothing once it is out of the path before the
 * runner is held out of the world again. The dark lifts on the player `lift` s into the flight, the screams still going away down the
 * street as he takes over: the line read and a few screams heard, the runner some 35 m along it (x ~74, 50 m from the yard, past the
 * smoke's sight and behind the yard's wall: still unseen). (The user's call, 2026-12-04: the dark held for the whole flight, some 30 s of
 * a black screen and one line, read on a phone as a hang.) Held out of the world before and after (`hold`): never seen.
 */
export const NIGHT_DECOY = { path: [[40, 4], [50, 4], [70, 3], [86, 2], [110, 2], [134, 2]], speed: 4, breath: 0.8, hold: 'decoy', silence: 5, lift: 10 };

// A hiding place's button: to hide, in both languages (its English alone is the kit's 'Hide', an animal's skin, in the names table).
const NIGHT_HIDE = { en: 'Hide', zh: '躲藏' };

// The family's yard (x 15.3..30.7, z 10.3..31.7, NIGHT_START): the tracker is let go a while after the player has left it.
const NIGHT_YARD = { at: [23, 21], size: [15.4, 21.4] };

/**
 * The tracker (levelmode/awareness.js AWARE.track; the owner's "as the player turns around, a samurai can appear to their back, almost like
 * a ghost"): one of the patrol at the door, back at the house once the other one's screams have gone off down the street, who finds the
 * prints in the yard's snow and follows them at a walk through the town, down the bank and over the ice. No
 * torch (the cast's samurai): his steps give him away, and the haze shows him only as near as it shows any man. He knows where the player
 * has been, never where he is, and finds him only as any round does; he walks slower than either of the starved walk, so a player who
 * keeps on keeps his lead, and every wait at a corner for a round to pass spends some of it. Hiding (the Hide button: a rest) sends him off.
 *   from, delay   let go a minute after the player is out of the yard: the time for a man of the patrol the screams drew off (NIGHT_DECOY:
 *                 94 m at 4 m/s and the silence after, about half a minute) to walk back to the house and find the prints;
 *   behind        where the prints go into a hiding place, or after a rest or a retry there, he comes on from it once the player is 40 m
 *                 on (after a rest, as far on as he was behind, if farther): past twice the smoke's sight (PY_NIGHT, 16 m), so he comes on out
 *                 of sight and out of hearing, and near enough that a player who stops to wait out a round has him at his back within the
 *                 minute (44 s at his pace);
 *   pace          asked of his gait, 1.0 m/s: in his kit his body makes 0.91 of it over the ground (measured on the ice: 1.0 asked, 0.91
 *                 made), the lead's pick of about 0.9, under the starved walk (the father's 1.01, the daughter's about 0.95, measured);
 *   unseen        he goes and comes back only where the player cannot see it happen: past 22 m, the night's draw range through the smoke
 *                 for a dark man (levelmode/visibility.js drawnThroughHaze: 20.9 m; a stride more), 6.5 m more in a fire's full light
 *                 (27.4 m lit), or out of the line of sight.
 */
const NIGHT_TRACK = { from: NIGHT_YARD, delay: 60, behind: 40, pace: 1.0, unseen: { reach: 22, lit: 6.5 } };

const PN_BURNT = {
  id: 'burnt',
  name: 'The burnt quarter',
  // The inner city south of the broad street to the south wall, and Hamgumun's passage (to z 42, its south mouth).
  bounds: { at: [52, 14], size: [96, 58] },
  // How far a samurai who has the player keeps him in sight as he chases (m, levelmode/awareness.js rangeOf): the smoke's own visibility
  // (places/pyongyang.js PY_NIGHT: a man lost at 12 to 15 m), so that a man who gets that far ahead in the dark is lost. Before he has
  // him, the night's sight by the player's stance (`aware.sightByStance` below) is the measure.
  vision: PN_SIGHT,
  spawns: [
    // The broad street's round: its south half (z 2, the yards' gates are at z 10.3), from the family's block west of the lane (x 20) to
    // the barricade's gateway (x 84, pyongyang.js PY_BARRICADE): 64 m, a minute and more each way. The family's gate opens onto it.
    pnSamurai('broad', [84, 0, 2], PN_WEST, [[84, 2], [20, 2]]),
    // The burnt block's round (the block x 35.3..50.9, z 10.3..31.7, its ruin smouldering): from Hamgumun's north mouth up the market
    // street, west along the broad street's edge, down the lane (x 33) and east along the lane under the south wall, and back. Every way
    // to the gate goes round this block, so he is met at a corner, never seen coming from far; he turns them close to the family's gate
    // (x 33, 9 m from it) and to the gate's own mouth.
    // (Up the street's east half, x 63.5: its middle is where the dead lie, places/pyongyang-slaughter.js, and he does not walk over them.)
    pnSamurai('block', [63.5, 0, 30], PN_NORTH, [[63.5, 30], [63.5, 8.5], [33, 8.5], [33, 33.8], [52, 33.8]]),
    // The other one, held out of the world but for the dark at the start (story/interlude.js: NIGHT_DECOY).
    // (In the style that covers up and gets away, as the cast's civilians not played: levelmode/presets.js.)
    { id: 'decoyFather', preset: NIGHT_CAST.father, inputs: { style: 'passive' }, role: 'civilian', post: [24.3, 0, 18], facing: PN_NORTH, hold: NIGHT_DECOY.hold },
    { id: 'decoyDaughter', preset: NIGHT_CAST.daughter, inputs: { style: 'passive' }, role: 'civilian', post: [24.3, 0, 18], facing: PN_NORTH, hold: NIGHT_DECOY.hold },
  ],
};

// ---- Stretch 2: the market street --------------------------------------------------------------------------------------

const PN_MARKET = {
  id: 'market',
  name: 'The market street',
  // The middle city from the south wall to the river end of the market street, and the streets either side of it.
  bounds: { at: [52, 77], size: [96, 94] },
  vision: PN_SIGHT,
  // Hide 1: the cellar of the burnt house in the yard west of Hamgumun's mouth (x 35.3..50.9, z 43.3..63.7; its gate x 37.5..40.4 on the
  // lane under the wall), by its ruin (PY_NIGHT_FIRES [47, 48]: the coals over it keep the cold off).
  rest: { id: 'hide1', at: [44.5, 0, 50], name: 'the cellar of the burnt house', label: NIGHT_HIDE },
  spawns: [
    // The market street's own round, its whole length (z 50 to 117), a little east of its middle (x 64: the dead lie down the middle,
    // places/pyongyang-slaughter.js): starts at the river end, so the first stretch of the street is quiet and he is heard coming up it.
    pnSamurai('street', [64, 0, 117], PN_NORTH, [[64, 117], [64, 50]]),
    // The lane at z 66 (z 63.9..68), from the lane at x 33 to the one at x 89: he crosses the street at its first junction.
    pnSamurai('lane66', [33, 0, 66], PN_EAST, [[33, 66], [89, 66]]),
    // The lane at z 99 (z 97..101), the same, from the east: he crosses at the second junction, and passes hide 2's gate (x 40.3).
    pnSamurai('lane99', [89, 0, 99], PN_WEST, [[89, 99], [33, 99]]),
  ],
};

// ---- Stretch 3: the river wall ------------------------------------------------------------------------------------------

const PN_RIVER = {
  id: 'river',
  name: 'The river wall',
  // The town's south-west corner (the lanes and the back alley, the west wall's walk above them), and the bank, the ice and the far bank.
  bounds: [{ at: [17.5, 110], size: [55, 30] }, { at: [-45, 382], size: [210, 516] }],
  vision: PN_SIGHT,
  // Hide 2: under the river pavilion's floor, in its yard (x 35.3..50.9, z 101..121, its gate x 39.5..41.2 on the lane at z 99).
  rest: { id: 'hide2', at: [44, 0, 104.5], name: 'under the river pavilion', label: NIGHT_HIDE },
  spawns: [
    // The west wall's walk (its middle x 3.3, y 4.2: places/pyongyang.js), from over the lane at z 99 to its south end (z 123, where a wall
    // closes it off from the run that goes on to the river): he looks down on the west strip, the back alley's end and the gap.
    pnSamurai('wallwalk', [3.3, 4.2, 99], PN_SOUTH, [[3.3, 99], [3.3, 123]]),
    // The run's walk down to the river (its middle x 3.4 from z 132, past the river field's edge, to the bend at z 151, then east to x 10.4 at z 181, 4.4 to 5.5 up): over
    // the bank. A man close under the wall is hidden from him by its own body (the sight line comes over the walk's edge).
    pnSamurai('riverrun', [10.4, 3.4, 181], PN_NORTH, [[10.4, 181], [9.4, 177], [7.6, 171], [6.1, 165], [4.4, 159], [3.4, 151], [3.4, 132]]),
    // The ice's edge (z 190, the bank 1.6 m under the town), east and west along it from the wall's end (x 14) to the yards' end (x 54).
    pnSamurai('iceedge', [54, -1.6, 190], PN_WEST, [[54, 190], [14, 190]]),
  ],
};

// ---- The town ---------------------------------------------------------------------------------------------------------

// Every solid of the place, always under him (its floors and walls are one, whatever stretch he is in: levelmode/stage.js unions the
// active sections' solids, and this section's bounds hold all of it). Last, so that a stretch is the place a death is put down to.
// Its one man is the tracker: a man of this section is awake wherever the player is, so he follows him from stretch to stretch and onto
// the ice. Held out of the world (in the house) until he is let go, at his post at the house's door (the house x 18..25, z 26..30).
const PN_TOWN = {
  id: 'town',
  name: 'Pyongyang',
  bounds: { at: [0, 255], size: [300, 770] },
  vision: PN_SIGHT,
  terrain: pnSolids(),
  spawns: [{ ...pnSamurai('tracker', [22, 0, 24.5], PN_NORTH), hold: 'tracker', track: NIGHT_TRACK }],
};

/**
 * The night's fires as lights (levelmode/awareness.js lightAt: a man in one is made out farther than in the dark): each burnt house's coals
 * (`smoulder`) or, where it still burns, its flames (`blaze`), by the ruin's size; the light from half a metre over the ground there, the
 * coals' glow in the smoke over the bed (townkit/stir.js TK_STIR.smoulder) and a man's middle as he stands or crawls.
 */
const NIGHT_LIGHTS = (() => {
  const floor = pySlaughterFloor(pyongyangPlan());
  return PY_NIGHT_FIRES.ruins.map((ruin) => ({ at: [ruin.at[0], floor(ruin.at[0], ruin.at[1]) + 0.5, ruin.at[1]], kind: ruin.burning ? 'blaze' : 'smoulder', scale: ruin.scale ?? 1 }));
})();

/** Where the night ends: the far bank (the ice gives out at z 525 and the ground rises out of it to the reeds: places/pyongyang.js river). */
export const NIGHT_GOAL = { area: { at: [-45, 582], size: [210, 114] }, name: 'the far bank' };

/** The way, for a walk by script (tests, shots): legs of [x, z] through each stretch, with the hiding places on it. */
export const NIGHT_ROUTE = [
  { name: 'out of the yard', to: 'burnt', points: [[24.3, 21], [24.3, 12], [24.3, 9.5]] },
  { name: 'round the burnt block', to: 'burnt', points: [[33, 9.5], [33, 20], [33, 33.5], [45, 33.5], [57, 33.5]] },
  { name: 'through Hamgumun', to: 'market', points: [[61, 33.5], [61, 38], [61, 42]] },
  { name: 'to the cellar of the burnt house', to: 'market', points: [[50, 42], [39, 42], [39, 45], [43, 45.5], [44.5, 50]], rest: 'hide1' },
  { name: 'down the market street', to: 'market', points: [[43, 45.5], [39, 45], [39, 42], [53, 42], [53, 60], [53, 80], [53, 99]] },
  { name: 'to the river pavilion', to: 'river', points: [[40.3, 99], [40.3, 102.5], [44, 104.5]], rest: 'hide2' },
  { name: 'the lane and the back alley', to: 'river', points: [[40.3, 102.5], [40.3, 99], [33, 99], [31.6, 103], [31.6, 122.6], [20, 122.6], [12, 122.6]] },
  { name: 'the gap and the bank', to: 'river', points: [[12, 127], [13, 140], [15, 160], [18, 180], [20, 195]] },
  { name: 'the ice', to: 'river', points: [[20, 260], [20, 360], [20, 460], [20, 530]] },
];

export const PYONGYANG_NIGHT = {
  id: 'pyongyangNight',
  title: 'The Last Night',
  // The same night every time (the rounds' pauses are drawn from it): a round learnt is a round known.
  seed: 1593,
  // The render.js place it is laid on, in the night's weather (the open air's 'siegenight'), and drawn by the place alone (no boxes of
  // its own: levelmode/terrainview.js).
  place: 'pyongyang',
  townWeather: { name: 'night', ...PYONGYANG_WEATHER.night },
  drawnBy: 'place',
  climate: NIGHT_CLIMATE,
  // Its frozen ground chills a man crawling or lying on it (physics/afflictions.js AFFLICT.cold.ground): the night's cost of keeping low.
  groundChill: true,
  // The town's streets are no castle of theirs: the garrison has held it six months, but it is a hostile town, not home ground; they
  // may break (ai.js knowsNoFear is not given).
  // (Nothing in his hands and nothing to bind a wound with; on his feet at ease, no fighter's guard: levelmode/level.js `walking`.)
  start: { section: 'burnt', at: NIGHT_START.at, facing: NIGHT_START.facing, items: { bandage: 0, tonic: 0 }, walking: true },
  // The watch by the player's stance (levelmode/awareness.js, branch night-mechanics): a samurai facing him makes him out at 14 m
  // running, 10 walking, 5 standing still, 2 crawling (the owner's numbers, the running one the lead's); a sprint is seen as any run is.
  // A samurai who has him in sight runs him down (AWARE.chase: at his own body's run, against a starved man's): seen in the open is death.
  // The rounds are walked at a man's ordinary walk at night on snow (AWARE.patrolPace, the gait's walk: 1.1 m/s), not the footwork's shuffle.
  aware: { sightByStance: { run: 14, walk: 10, still: 5, crawl: 2 }, sprintUnseen: false, chase: true, patrolPace: 1.1 },
  // In a burnt house's glow he is seen farther than in the dark (NIGHT_LIGHTS: the stance's distance up to the smoke's, as he is lit).
  lights: NIGHT_LIGHTS,
  // Chased and running, he screams (the night-mechanics' flight scream): his voice the player's sex's.
  fleeScream: true,
  // A hiding place reached (a rest: levelmode/checkpoints.js): what is said. Out of the cold a while, the rounds walking on; he is whole
  // again there (the rest's own: warmed, his breath back), and a death wakes him there.
  restText: 'You hide, and get your breath back. Outside, the rounds go on.',
  // The screen of a man with nothing to fight with (levelmode/hud.js LEVEL_HUD.parts): no fighting controls (unarmed and starved, he
  // cannot win a fight, only keep out of one), no run clock (the night is crept through, not raced), no item row (nothing to use: `start`
  // above). What is left: the stick, Crawl, the hiding place's prompt, the menu bar and his bars. Buttons he can never use would only
  // tell him a fight is on offer, and cover the dark he has to read.
  hud: { combat: false, timer: false, items: false },
  // The hiding places' markers (levelmode/markers.js markerLook): the rest's warm glow kept at the ground and faint, a dim
  // patch on the snow at the place's foot. At its own height and strength (1.6 m up, 1.1 m across) it was a lit ball
  // hanging in the dark, the brightest thing in the frame beside the coals. By eye: found from 4 or 5 m, not from across a yard.
  markers: { rest: { lift: 0.06, size: 0.9, dim: 0.5 } },
  // A samurai is not drawn once the smoke has taken him (levelmode/visibility.js drawnThroughHaze, VISIBILITY.haze): he comes out
  // of it as he nears, and where he is lit, farther; his torch's fire and its light are drawn however far off he is.
  drawRange: true,
  goal: NIGHT_GOAL,
  decoy: NIGHT_DECOY,
  sections: [PN_BURNT, PN_MARKET, PN_RIVER, PN_TOWN],
};

