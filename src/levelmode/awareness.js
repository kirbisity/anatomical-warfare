// Level mode, awareness: who has noticed whom, and what the men of a stage do about it.
//
// The fight AI (ai.js) knows every enemy always. In a stage nobody does: a man fights only once he has
// seen the player (or been hit), and until then he stands his post or walks his round, relaxed, guard
// down. Awake men of a stage each have a "mind" (world.stage.aware.minds[fighterId]):
//
//   guard (role enemy | boss, corner 'blue')
//     lurk     buried where he lies (`spawn.lurk`: the cesspool's Noname in his heap of filth), on his knees under it, unseen and seeing
//              nothing, until the player comes within `radius` m or into `wake` (a region), or strikes him, or a scene sends him: then
//     rise     he comes up out of it, slowly (`seconds`), the filth sliding off him (world.stage.lurk[spawn id].risen, 0..1, for the drawing),
//              a groan as he starts and a roar as he stands (audio/cries.js `roar`), a `rise` event (drama.js: the camera's moment); then aggro
//     idle     at his post, facing as the spawn says (one with a `torment` lays his whip on his victim meanwhile: below)
//     patrol   walks spawn.patrol (to and fro), a pause at each end
//     track    walks the player's prints (`spawn.track`, AWARE.track), let go a while after the player has left the start; where they end
//              unfound (a hiding place) he looks about, loiters, walks back down them and is gone till they go on, then comes on again
//     aggro    the fight AI has him (ai.js think): targets the player and his followers
//     charge   runs at a man he is aggro on and sees, farther off than his weapon reaches (a stage's `aware.chase`), or at the player a
//              scene sent him at (rouse); then aggro
//     search   lost sight for AWARE.loseSeconds: goes to where he last saw them, looks about
//     return   walks back to his post (the way he came if the straight line is walled), then idle or patrol; a tracker to the prints
//   civilian (role civilian, corner 'grey')    idle | patrol | flee | cower | return
//   captive (role prisoner, corner 'grey')     idle | flee | cower | return; freePrisoner() makes him an ally
//     A prisoner who `kneel`s (on his knees at his post: hands to his face, or chained up at the given points) or `mourn`s (weeps: a sob every
//     few seconds, now and then a wail: audio/cries.js `grief`) neither runs nor cowers: he stays as he is, whatever is fought round him.
//   A guard's `torment` ({ victim: spawn id, moves, zone, every, burst, pause, spare }): while he is unaware he lays a whip on his victim (a
//     kneeling prisoner): a burst of `burst` strokes (from..to), `every` s apart (from..to), then `pause` s (from..to); real strokes, at the victim
//     (physics/whip.js lashes him), until the victim is hurt past `spare` (hurtShare). The lashes are no alarm to anyone. Aware of the player,
//     he stops and fights.
//   ally (role ally, corner 'red')             follow (2-4 m behind the player, along his route) | stayed | aggro
//
// Seeing (the user's algorithm, run from the player outward, about 5 times a second, each man on his own beat):
//   1. Candidates: the men awake within R of the player (a sweep of the sight lines in a circle is
//      a ray to each man in it: the same thing, and cheaper than casting at every angle). R is the
//      section's `vision` (m), else AWARE.radius dimmed by its `light` (0 dark .. 1 bright): 20 to 30 m. A stage may set it by the
//      player's stance instead (its `aware.sightByStance`: a night's few metres, running, walking, still or crawling), and then a man
//      standing in a light (lightAt: a fire's glow, a torch carried near him) is made out farther, up to that range.
//   2. Mutual visibility, cheapest test first: in range; the player inside the man's forward cone
//      (AWARE.cone, full angle, from his yaw; narrower in a helm with a slit); no wall or ledge between
//      the two heads (physics/terrain.js rayBlocked). Only then he is aggro.
//   3. Facing away: only within AWARE.nearSense (2.5 m, all round, no wall between) does he notice him.
//      Farther off he may hear him (AWARE.hear: by his pace and his harness, less through a wall) and
//      turn to look (search): the player can creep up behind him, not run.
//   4. A man the player has not seen (off screen, behind a corner) whose cone holds the player with
//      no wall between is the same test: he is aggro too (the "rear threat": the test is mutual).
// Besides sight: a blow that lands on or is blocked by an unaware man makes him aggro; a clash of arms
// within AWARE.noiseRadius sends an idle man to search where it was; an aggro man shouts, and any
// unaware man within AWARE.shoutRadius with a clear sight line to him is aggro too.
// A stage with `fleeScream` makes the player scream as he runs from a man aggro on him (AWARE.flee): heard, on his face. Any man's
// scream (startScream: the player's in flight, a scene's) is a noise that brings the unaware within AWARE.flee.heard to look.
//
// The hooks: ai.js thinkAll does not think for a man with `fighter.driven` (this module drives him with
// the same intents a player has: goTo, move, running); `fighter.mayTarget` limits whom a follower fights;
// `world.stage.rout` and `world.stage.escape` make a frightened man run along walkable ground.

import { particleAt, soundEvent, soundVoice } from '../audio/log.js';
import { flightScreamSeconds } from '../audio/cries.js';
import { AI, hurtShare, merciless, runStrikeMove, runStrikeReach, strikeOnRun } from '../ai.js';
import { P } from '../body.js';
import { cannotRun, payRun, windedLatch } from '../control.js';
import { placeOnFloor, reachOf, startCrawl, throwPunch } from '../physics.js';
import { runSpeed } from '../physics/gait.js';
import { floorAt, rayBlocked } from '../physics/terrain.js';
import { regionContains, releaseHeld, sealedOut, sectionById, stageTerrain } from './stage.js';

export const AWARE = {
  // How far a man sees (m) ahead of him in full light; at light 0 this share of it. A section's own `vision` overrides; a post's (`spawn.vision`) caps it
  // until he is roused (an archer set to watch a bridge, not the cliff beside it: once he fights he follows his man as far as the light lets him).
  // (The user's numbers: a man facing the player makes him out at 20 to 30 m. 30 x (0.66 + 0.34 x light): 22 m in the drain's dark (light 0.18),
  // 25 m in the cellars and the court (0.3 to 0.55), 27.5 m on the cliff (0.75). It was 25 x (0.35 + 0.65 x light): 12 m in the drain, 21 on the cliff.)
  radius: 30,
  darkest: 0.66,
  // m: all round, at his back too, a man notices a man this close (a footfall on the flags, a breath, a shadow beside him) if no wall is between
  // them: the user's 2 to 3 m behind. (A player crawling is noticed at `crawlSight` of it.)
  nearSense: 2.5,
  // Hearing (heardPlayer): the player's own noise carries `pace` m for each m/s he moves (a walk, 1.2 m/s, 2.6 m: about the near sense, so that
  // walking up behind a man is heard as he is felt; a run, 3.5 m/s, 8 m; a sprint, 6 m/s, 13 m), none under `quiet` m/s (a creep, a man turning
  // on the spot), and at most `most` m. His harness rattles: x(1 + `armour` x its weight as a share of his body's: plate, about 0.35, x1.7; a
  // gambeson, 0.1, x1.2). On his knees (`crawl`) a share of it. A hard landing (a jump down, a fall) is heard `fall` m off for `seconds`. Through
  // a wall or a shut door the sound carries `through` of the way. What is heard is not seen: the man turns and goes to look (search), and with his
  // wider searching cone he sees him, or does not.
  hear: { pace: 2.2, quiet: 0.9, most: 16, armour: 2, crawl: 0.5, fall: 12, seconds: 1.5, through: 0.4 },
  // The cone of sight (full angle, degrees) from his yaw; in a helm with a slit; while searching (he is looking about).
  cone: 120,
  slitCone: 50,
  searchCone: 170,
  // Seconds between a man's looks.
  every: 0.2,
  // The player's sprint (run mode, `fighter.runMode`) is not noticed: while he sprints, and for `sprintGrace` s after, no man not
  // already aggro turns aggro from seeing him, from a clash of arms or from being bumped, and a man searching goes on
  // searching without converting. A man glimpses a sprinter late (he is past before the eye has made him out). Men already aggro keep
  // fighting as he passes, a blow that lands on an unaware man still alarms him, and an aggro man's shout still reaches his friends.
  // The grace is 0.6 s (three of a guard's looks, `every`): long enough that stopping dead beside a guard is not seen as a man
  // appearing out of the air at that instant (he was running a moment ago), short enough that standing there is soon seen.
  sprintUnseen: true,
  sprintGrace: 0.6,
  // The player crawling (his own crawl: control.js toggleCrawl) is low and slow: a man not yet aware of him makes him out only within
  // `crawlSight` of his usual range (and his head is low: a parapet or a cart hides him the sooner, as the sight line says).
  crawlSight: 0.5,
  // Sight by stance (a stage's `aware.sightByStance`, m by sightStanceOf: { run, walk, still, crawl }): a man facing him (inside his cone, the
  // sight line clear) makes him out at the distance for the way he is moving, in place of the light's range and crawlSight (a post's own
  // `vision` still caps it). A night stage says how far (the Pyongyang night: 14 m running, 10 walking, 5 still, 2 crawling). From behind
  // only the near sense and hearing, as anywhere. Null: the light's range, as in every stage before.
  sightByStance: null,
  // Light at a point (lightAt), read by sight by stance: a man in a light is made out farther than his stance's distance in the dark, up to
  // his watcher's whole range (rangeOf: the light's, or the air's, as the night's smoke) as he is fully lit: 0 dark .. 1 lit. Each source
  // lights a man fully at its heart (`strength` of it) and nothing at its `radius` (m), fading by the square of the distance over its
  // reach; sources add, to 1. A stage's fixed lights (`stage.lights`: [{ at: [x, y, z], kind, scale? }] or { at, radius, strength }) and
  // any man carrying one (`fighter.carriesLight`: { kind } or { radius, strength }, at his hand: `hand`, a point of body.js P, P.lHand
  // if not said: a torch in the hand that has no weapon), wherever he goes. The kinds (radius at a scale of 1):
  //   smoulder  a burnt-out house's coals: the ground they light as drawn (townkit/stir.js TK_STIR.bed, 11 m across), a man in it half lit
  //             at its heart, a dull red;
  //   blaze     a house still burning: its flames 2.2 times the coals' light (TK_STIR.blaze.brighter), so its reach as much again: a man
  //             in it lit as by day;
  //   torch     a pine torch held up: a man within 6 m (three strides) of it lit full (a torch lights a few strides round its bearer; the
  //             night watch searched by it).
  light: { smoulder: { radius: 5.5, strength: 0.5 }, blaze: { radius: 12, strength: 1 }, torch: { radius: 6, strength: 1 } },
  // The stances (sightStanceOf), by his state and his speed over the ground (m/s):
  //   crawl  on his hands and knees, or lying, or getting up: a low shape on the ground, whatever his speed, hidden by any rubble;
  //   run    in his run (the player's run mode) or past `runFrom` (2.2 m/s, the walk-run switch: WORLD.heat.runFrom, gait.js): arms and legs
  //          flung, the quickest thing in the dark;
  //   still  under `stillUnder` (0.3 m/s: standing, swaying, turning on the spot; a man's slowest walk is about twice that): only his shape
  //          against the ground or the sky gives him away;
  //   walk   the rest: an upright man moving.
  stance: { stillUnder: 0.3, runFrom: 2.2 },
  // The scream in flight (a stage's `fleeScream: true`): while any guard is aggro on the player (fighting him, or sent at him) and he runs
  // (sightStanceOf 'run') away from the nearest of them (his way over the ground taking him farther off), he screams: the take for his sex
  // (audio/cries.js FLIGHT_SCREAM, its length at his voice's pitch), then a breath (`breath` s, from..to: a gasp to fill the lungs) before
  // the next. It stops at once when he is out or no guard is aggro on him; a scream begun plays out if he only stops running. It costs
  // breath: `stamina` a second over his aerobic (half a sprint's own CONTROL.run cost again: the air the run wants goes into the scream).
  // It is a noise, as any man's scream is (startScream: the other one's at the night's door too): an unaware man within `heard` m goes to
  // look where it was (92 dB at 1 m, CRY_KINDS.flee, falls to ~60 dB at 40 m, a voice raised in the next street: near enough to place and
  // to leave a post for; past it, a cry in the night of a sacked town is no business of his; through a wall `hear.through` of it), heard
  // as it begins and again every `noiseEvery` s while it lasts, where the screamer is then.
  flee: { breath: [0.6, 1.0], stamina: 0.01, heard: 40, noiseEvery: 1 },
  // An aggro man who has not seen a foe for this long (s) searches; within `meleeSense` m he sees (hears) one regardless.
  loseSeconds: 8,
  meleeSense: 2.5,
  // Searching: seconds spent looking about at the place, how fast he goes (share of a walk), the longest he looks for the place (s). His look
  // about (lookAbout): a slow sweep `sweep` rad either side of the way he faced, `turns` times over the look.
  lookSeconds: 4,
  lookAbout: { sweep: 1.5, turns: 1.25 },
  searchSpeed: 0.9,
  searchGiveUp: 12,
  // On a stage whose rounds are walked at a walk's pace (`patrolPace`), a man going to look at a noise goes at this share of it: a brisk
  // walk (the lead's pick, 1.2: he hurries to what he heard, he does not run); and home again at the round's own pace. With no
  // `patrolPace`, `searchSpeed` and `returnSpeed` of the footwork, as before.
  searchBrisk: 1.2,
  // Walking round and home (share of a full walk); the pause at each end of a round (s, from..to); arrival (m).
  patrolSpeed: 0.7,
  // A round walked at a man's own walk (m/s: physics/gait.js, the stride and the pace of a walk, as the player's walk is), in place of
  // `patrolSpeed`'s share of the fight's footwork, a guard's shuffle (0.43 to 0.49 m/s measured in the Last Night's armour). A stage sets
  // it (`aware.patrolPace`: the Last Night's 1.1, a man's ordinary walk at night on snow, a little under the 1.3 to 1.4 m/s of a free
  // walk); null keeps the footwork's, as every stage before.
  patrolPace: null,
  patrolPause: [2, 4],
  returnSpeed: 0.8,
  returnGiveUp: 45,
  arrive: 0.7,
  // A man going somewhere is held up (goStep 'stuck'; a tracker short of a print, trackGo) when `seconds` have not brought him `nearer` m
  // nearer: a wall, a man in his way.
  stuck: { seconds: 3, nearer: 0.3 },
  // A shout reaches allies within this (m) that have a clear sight line to the shouter.
  shoutRadius: 15,
  // Noise: a blow struck or blocked within this (m) of an unaware man, for this long (s), draws him to look: steel on steel and a man's cry carry
  // (it was 6 m; a fight is the loudest thing in a castle). Through a wall, `hear.through` of it.
  noiseRadius: 12,
  noiseSeconds: 1.5,
  // Civilians and prisoners: a fight, or an aggro enemy in sight, within these (m) makes them run.
  fleeRadius: 8,
  seeRadius: 10,
  // How far they run at most (m) and for how long (s) before they crouch where they are; the pause before they get up (s with no fight within calmRadius m).
  fleeMax: 14,
  // A man a scene sends at the player (`rouse`, the hunt) runs at him while he is farther than `chargeTo` m (the fight AI closes at a guarded
  // walk, under a metre a second: a crowd 25 m off would take half a minute to come), then fights; the run is `chargeSpeed` of a full walk.
  chargeTo: 6,
  chargeSpeed: 1.8,
  // The chase (a stage's `aware.chase: true`): a guard aggro on a man he sees (a clear line, within his sight: rangeOf) farther off than his
  // weapon reaches runs at him, as a man a scene sends does, but in his run mode: flat out, as fast as his body runs (physics/gait.js
  // runSpeed: his legs' power for his weight with his kit on, their length, as sound and fresh as they are), and paying for it in breath as
  // the player's run does (control.js CONTROL.run: its cost a second over his aerobic, and its winded latch: winded, he walks and fights).
  // He runs until his man is within his weapon's reach (physics.js reachOf x ai.js AI.chargeInto: where the fight AI's own run in, after the
  // bow, gives way to the fight), and the fight AI has him there; out of it again, he runs again. Lost from sight, he runs on to where he
  // saw him last and looks about there (search), or gives it up after `loseSeconds`. Not a man with a bow or a gun still to shoot (he
  // shoots), a rider, a man held to a pen (a gate's men hold their line), or a man in the middle of a blow (he finishes it first).
  // Why: the fight AI closes at a guarded walk (under a metre a second), so a man seen in the open walks away from four of them; a man
  // who sees another run from him runs after him, and the faster legs win. (Not to `chargeTo`, the hunt's: from 6 m the fight's walk
  // never catches a man running.)
  // On for every stage (the user's call, 2026-12-04); a stage may still turn it off (`aware.chase: false`).
  chase: true,
  // Once caught up (within chaseInto) he fights; he runs again only when his man is `chaseMargin` of that farther off again (beyond
  // reachOf x AI.chargeInto x (1 + chaseMargin)), not the moment he is a hand's breadth out of it: a man backing away at a walk outpaces
  // the fight's guarded walk by a few tenths of a metre a second, so at one edge he would be in and out of his run every second or two
  // (five times in 12 s against a spearman backing off). Half his reach again is a stride or two for a long weapon, closed by a run in
  // well under a second: a fighter closes at a run on a man a few strides off, and walks the last of it in his guard.
  chaseMargin: 0.5,
  // A merciless chaser (ai.js merciless: the night's patrols) runs his man down: caught up, he does not stop at his reach to take up the
  // fight's guarded walk while his man is getting away from him, going from him faster than `mercilessAway` m/s (the fight AI closes at
  // under a metre a second: chargeTo's note; a man going faster leaves it behind, and it was that stop, and the run again past the
  // margin, that had a chaser walk and run by turns behind a fleeing man every few seconds); he runs on, flat out until the blow he has
  // ready will reach and at his man's pace there (runDownPace), and strikes on the run (ai.js strikeOnRun). His man down, or standing, or
  // coming at him, the fight has him; out of his reach again and getting away, he runs again at once (no chaseMargin: the margin is for a
  // man backing off at the edge of the fight, not one fleeing). His run is his body's.
  mercilessAway: 1,
  fleeSeconds: 8,
  calmRadius: 15,
  calmSeconds: 12,
  // Followers: stay this far (m) behind the player along his route, a further `spacing` for each one more; run if farther than runFrom;
  // fight those aggro within allyReach (m) of the player or of him; re-home with the player if within rehome m.
  follow: { min: 2.5, max: 4, spacing: 1.3, runFrom: 9 },
  allyReach: 16,
  rehome: 30,
  // A follower within this many m (less than rehome) who would be left standing on a floor that goes with a section is set down on the route behind the player.
  catchUp: 30,
  // The player's route, remembered for the followers: a point each 0.7 m, so many of them.
  trailStep: 0.7,
  trailMax: 160,
  // A tracker (a spawn's `track`: true, or any of these laid over them): a man set on the player's way by his prints (world.stage.tracks.way:
  // a point each `trailStep` m the player has gone since the stage began, kept whole: some thousand on the Last Night's 684 m). He knows
  // where the player has been, never where he is: he walks the prints in order, and finds the man only by the ordinary watch (sight,
  // hearing, the near sense), then fights, chases or searches as any guard does; the search given up, he goes back to the prints where he
  // left them, or to the point of them nearest him on from there (trackRejoin). Where they end and he has not found the man, he searches
  // round the last of them and loiters, walks back down them and is gone till they go on (trackLook). He goes out of the world and comes
  // back into it only where the player cannot see it happen (`unseen`).
  //   pace    m/s asked of his gait (physics/gait.js, a walk as the player's): a man reading prints in the snow by night walks. What his
  //           body makes of it over the ground is less in heavy kit (the night's samurai: 0.91 of it, measured; the starved father 0.97 of
  //           his): the night asks 1.0 for 0.91 m/s over the ground.
  //   delay   s after the player has left `from` (a region: where he starts; null, the stage's start) before he is let go, held out of the
  //           world till then (`spawn.hold`) or at his post; then to the prints at the point of them nearest him, and on along them;
  //   behind  m along the prints: where they end and he does not find the man (gone into a hiding place) he looks about, loiters, walks
  //           back down them this far (his steps going away) and is gone till they go on this far past where they ended, then comes on
  //           from there; a rest or a retry (levelmode/checkpoints.js) has him gone in the same way, to come on from the rest once the
  //           player is as far past it as he was behind it, and never less than this (so a rest or a retry never puts him nearer, nor
  //           on the way on ahead of the player, as his own place on the prints would be when a hiding place is reached by a side way
  //           and left by it);
  //   round   where they end: a circuit of `points` places `radius` m round the last print, those he can walk to straight, gone round at
  //           his pace (he casts round for where they go on, as a man who has lost a track does);
  //   loiter  s he stays where they end, looking about, after the circuit and a search's look (`lookSeconds`) there;
  //   outOf   m: the prints the player leaves within this of where they stopped (moving about in a cellar, under a pavilion's floor) are
  //           not the prints going on: they neither take a tracker there on, nor count toward the `behind` he must be past before one
  //           gone comes on;
  //   unseen  he goes out of the world (gone) and back into it (come on) only where the player cannot see it happen: farther from him than
  //           `reach` m (the stage's draw range through its haze, `lit` m more in a light's full strength: lightAt), or with no clear
  //           line from the player's eye `eye` m raised (the camera rides over his head) to the tracker's middle or head; where both
  //           are seen he waits, or walks on back down the prints, until one is not. `reach` Infinity: only out of the line of sight;
  //   ahead   prints ahead of the last he has passed that he walks toward, where the line to them is open (he reads the ground a
  //           stride or three ahead of him, not each print in turn);
  //   passBy  m: a print he is level with or past along the way, this near, is passed, though he did not step in it (two strides).
  track: { pace: 1.1, delay: 30, from: null, behind: 30, loiter: 20, round: { points: 4, radius: 3 }, outOf: 3, unseen: { reach: Infinity, lit: 0, eye: 1 }, ahead: 3, passBy: 1.5 },
  // A man buried (`spawn.lurk`) by default: he comes up when the player is within `radius` m on about his floor (`floor` m), over `seconds` s,
  // bowed `lean` rad at the start of it (a man getting up off his knees under a weight).
  lurk: { radius: 4, floor: 2, seconds: 2.6, lean: 0.9 },
  // A weeping prisoner (`spawn.mourn`) by default: a sob every `every` s (from..to), a wail `wail` of the time.
  mourn: { every: [3.5, 7], wail: 0.25 },
  // A whipping (`spawn.torment`) by default: the strokes (moves.js), where on him, the gap between strokes in a burst (s), the burst, the pause
  // after it (s), and how hurt (hurtShare) the victim may be before he is spared.
  torment: { moves: ['overhand', 'forehand'], zone: 'body', every: [1.3, 2.0], burst: [2, 4], pause: [5, 9], spare: 0.55 },
};

/** A share 0..1 from a man and a count, the same every run (a cadence that must not draw on world.random: a sound heard or not must not change the fight). */
const awSteady = (id, n) => {
  const v = Math.sin(id * 12.9898 + n * 78.233) * 43758.5453;
  return v - Math.floor(v);
};
const awBetween = ([low, high], share) => low + (high - low) * share;

const TWO_PI = Math.PI * 2;
const GUARDS = new Set(['enemy', 'boss']);

// ---- Small things ----------------------------------------------------------------

const hipX = (fighter) => fighter.x[P.pelvis * 3];
const hipZ = (fighter) => fighter.x[P.pelvis * 3 + 2];
const eyeY = (fighter) => fighter.x[P.head * 3 + 1];
const flatApart = (a, b) => Math.hypot(hipX(a) - hipX(b), hipZ(a) - hipZ(b));
const upright = (fighter) => fighter.state === 'up' && !fighter.dormant;
const yawToward = (dx, dz) => Math.atan2(-dz, dx);

/** Stand where he is, facing `yaw` (the physics turns a man toward his goTo). */
function stand(fighter, yaw) {
  fighter.goTo = [hipX(fighter) + Math.cos(yaw) * 3, 0, hipZ(fighter) - Math.sin(yaw) * 3];
  fighter.move = 0;
  fighter.running = false;
  fighter.strafe = 0;
  fighter.walkSpeed = null;
}

/** Head for (x, z) at `speed` (share of a full walk), running if asked; or at a walk of `pace` m/s (physics/gait.js), if one is given. */
function head(fighter, x, z, speed, running = false, pace = null) {
  fighter.goTo = [x, 0, z];
  fighter.move = speed;
  fighter.running = running;
  fighter.strafe = 0;
  fighter.walkSpeed = running ? null : pace;
}

/** Whether a man could walk the straight line between two floor points: no wall or ledge at waist height. */
function walkable(terrain, ax, az, ay, bx, bz, by) {
  return !rayBlocked(terrain, [ax, az], [bx, bz], ay + 0.9, by + 0.9);
}

const floorOf = (fighter) => fighter.lift ?? 0;

// ---- The minds ---------------------------------------------------------------------------

/**
 * Give a stage world its awareness: a mind for every man of a spawn, the player's route, the hooks.
 * (createStageWorld does this; the world keeps it in world.stage.aware.)
 */
export function createAwareness(world, config = {}) {
  const run = world.stage;
  const aware = {
    // (The stage's own watch settings, `aware` on its definition: sightByStance, sprintUnseen, any of AWARE's.)
    config: { ...AWARE, ...(run.def?.aware ?? {}), ...config },
    minds: [],
    time: world.time,
    cursor: world.events.length,
    clashes: [],
    trail: [],
    trailAt: 0,
    log: [],
    targetsAt: -1,
    targets: [],
    looks: 0,
    sprintAt: -Infinity,
  };
  run.aware = aware;
  run.civiliansHarmed = false;
  // (A new watch: no scream of his sounding.)
  if (world.fighters[0]) world.fighters[0].screaming = null;
  run.rout = (current, fighter, opponent) => routed(current, fighter, opponent);
  run.escape = (current, fighter, opponent) => escapeFrom(current, fighter, opponent);
  world.fighters.forEach((fighter, index) => {
    const spawn = fighter.spawn;
    if (!spawn) {
      aware.minds.push(null);
      return;
    }
    const post = world.stage.def.sections.flatMap((section) => section.spawns ?? []).find((each) => each.id === spawn.id);
    const kind = GUARDS.has(spawn.role) ? 'guard' : spawn.role === 'civilian' ? 'civilian' : spawn.role === 'prisoner' ? 'captive' : 'ally';
    const mind = {
      id: index,
      kind,
      state: 'idle',
      since: world.time,
      post: [...post.post],
      facing: post.facing ?? 0,
      patrol: post.patrol?.length ? post.patrol : null,
      refuge: post.refuge ?? null,
      // The post's alarm (raiseAlarm), and how far he looks from it (m) if not as far as his section lets him (an archer watching a bridge, not the cliff beside it).
      alarm: post.alarm ?? null,
      vision: post.vision ?? null,
      // A region he lies in wait for (`spawn.ambush`): the player in it, he has him, seen or not (lookGuard).
      ambush: post.ambush ?? null,
      // A prisoner who, freed, goes his own way and not with the player (`spawn.follows: false`: freePrisoner).
      follows: post.follows ?? null,
      // Buried where he lies (`spawn.lurk`), on his knees where he is kept (`kneel`), weeping (`mourn`), whipping a prisoner (`torment`).
      lurk: post.lurk ? { ...aware.config.lurk, ...(post.lurk === true ? {} : post.lurk) } : null,
      kneel: post.kneel ?? null,
      mourn: post.mourn ? { ...aware.config.mourn, ...(post.mourn === true ? {} : post.mourn) } : null,
      torment: post.torment ? { ...aware.config.torment, ...post.torment } : null,
      // On the player's prints (`spawn.track`, AWARE.track): his settings, and his record kept through rests and retries (trackResume).
      track: post.track ? trackSettings(aware.config.track, post.track) : null,
      man: null,
      phase: null,
      beats: 0,
      nextAt: 0,
      leg: 0,
      step: 1,
      pauseUntil: 0,
      next: (index % 5) * (aware.config.every / 5),
      lastSeen: null,
      seenAt: -Infinity,
      trail: [],
      go: null,
      slept: false,
    };
    aware.minds.push(mind);
    if (kind === 'ally') setState(world, aware, mind, fighter, 'follow');
    else if (mind.lurk && kind === 'guard' && fighter.state !== 'out') bury(world, aware, mind, fighter);
    else setState(world, aware, mind, fighter, mind.patrol && kind !== 'captive' ? 'patrol' : 'idle');
  });
  if (aware.minds.some((mind) => mind?.track)) trackResume(world, aware);
  return aware;
}

// ---- Buried, and rising -------------------------------------------------------------------------------

/** What the drawing reads of a buried man: world.stage.lurk[spawn id] = { at: [x, y, z], risen: 0..1, size }. */
function lurkState(world, fighter, mind) {
  world.stage.lurk ??= {};
  return (world.stage.lurk[fighter.spawn.id] ??= { at: [...mind.post], size: mind.lurk.size ?? 1, risen: 0 });
}

/** Down on his knees under the heap (keeping his weapon), not walking (so he is no one's to fight: physics inFight), drawn hidden (`buried`). */
function bury(world, aware, mind, fighter) {
  setState(world, aware, mind, fighter, 'lurk', 'buried');
  startCrawl(world, fighter, 'lies buried', { keep: true });
  fighter.walking = false;
  fighter.buried = true;
  lurkState(world, fighter, mind).risen = 0;
}

/** He comes up out of it at the player (or at whoever struck him): the rise begins. */
function startRise(world, aware, mind, fighter, why) {
  setState(world, aware, mind, fighter, 'rise', why);
  fighter.crawling = false;
  fighter.buried = false;
  fighter.walking = false;
  fighter.kneel = { share: 1, lean: mind.lurk.lean };
  mind.rose = world.time;
  world.events.push({ time: world.time, kind: 'rise', fighter: fighter.id, effects: ['rises out of the filth'] });
  // (Heard: a groan as he starts; the roar is as he stands.)
  soundVoice(world, fighter, 'roar', 0.5);
}

/** Each step of the rise: the knees' share eased off, facing the player; at its end the roar and the fight. */
function stepRise(world, aware, mind, fighter) {
  const me = world.fighters[0];
  const u = Math.min(1, (world.time - mind.rose) / mind.lurk.seconds);
  const eased = u * u * (3 - 2 * u);
  lurkState(world, fighter, mind).risen = eased;
  stand(fighter, yawToward(hipX(me) - hipX(fighter), hipZ(me) - hipZ(fighter)));
  fighter.walking = false;
  if (fighter.state !== 'up') return;
  if (u < 1) {
    fighter.kneel = { share: 1 - eased, lean: mind.lurk.lean * (1 - eased) };
    return;
  }
  fighter.kneel = undefined;
  soundVoice(world, fighter, 'roar', 1);
  mind.state = 'risen';
  alarm(world, aware, mind, fighter, 'rose', me);
}

/** Buried: whether the player has come to him (near, or into his `wake` region). */
function lookLurk(world, aware, mind, fighter) {
  const me = world.fighters[0];
  if (me.state === 'out' || me.dormant || world.stage.ghost) return;
  const lurk = mind.lurk;
  const near = flatApart(fighter, me) <= lurk.radius && Math.abs(floorOf(me) - floorOf(fighter)) <= lurk.floor;
  if (near || (lurk.wake && regionContains(lurk.wake, hipX(me), hipZ(me), floorOf(me)))) startRise(world, aware, mind, fighter, near ? 'near' : 'passing');
}

/** What each man is up to, for a look: [{ id, name, kind, state, since, at, aware: the letter }]. */
export function awarenessReport(world) {
  const aware = world.stage?.aware;
  if (!aware) return [];
  return aware.minds.filter(Boolean).map((mind) => {
    const fighter = world.fighters[mind.id];
    return { id: mind.id, spawn: fighter.spawn.id, name: fighter.body.inputs.name, kind: mind.kind, state: mind.state, since: Number(mind.since.toFixed(2)), dormant: Boolean(fighter.dormant), at: [Number(hipX(fighter).toFixed(2)), Number(hipZ(fighter).toFixed(2))] };
  });
}

/** The state of one man, by fighter id. */
export const mindState = (world, id) => world.stage?.aware?.minds[id]?.state;

const LETTER = { lurk: 'L', rise: 'U', idle: 'I', patrol: 'P', track: 'T', aggro: 'A', charge: 'H', search: 'S', return: 'R', flee: 'F', cower: 'C', follow: 'f', stayed: 's', down: 'x' };
/** The letter for a state, for an overlay. */
export const stateLetter = (state) => LETTER[state] ?? '?';

/** Put a man in a state, and his body to match: driven (relaxed, the awareness steering) or the fight AI's. */
function setState(world, aware, mind, fighter, state, why = '') {
  if (mind.state === state && mind.set) return;
  const before = mind.state;
  mind.state = state;
  mind.since = world.time;
  mind.go = null;
  mind.set = true;
  if (aware.log.length >= 200) aware.log.shift();
  aware.log.push({ time: Number(world.time.toFixed(2)), id: mind.id, from: before, to: state, why });
  // (A whipping's mark is let go: focusAny, set on the victim, is the player's lock's otherwise.)
  if (mind.torment) fighter.focusAny = undefined;
  // (A chase's run mode ends with it: AWARE.chase.)
  if (before === 'charge') {
    fighter.runMode = false;
    mind.chase = undefined;
  }
  if (state === 'aggro') {
    fighter.driven = false;
    fighter.walking = false;
    fighter.goTo = null;
    fighter.move = 0;
    fighter.running = false;
    fighter.focus = undefined;
    // (A merciless man looks for his man again at once, not on his next look: a chase, if it is one, starts with the alarm.)
    if (merciless(fighter)) mind.next = world.time;
    return;
  }
  fighter.driven = true;
  fighter.walking = true;
  fighter.focus = undefined;
  if (state !== 'cower' && fighter.crawling && fighter.state === 'up' && mind.kind !== 'guard') fighter.crawling = false;
}

// ---- Seeing --------------------------------------------------------------------------------

/** How far this man sees (m) ahead: his post's `vision` (until he is `roused`), his section's, or the radius dimmed by its light. */
function rangeOf(aware, world, fighter, roused = false) {
  const own = aware.minds[fighter.id]?.vision;
  if (own && !roused) return own;
  const section = fighter.spawn ? sectionById(world.stage.def, fighter.spawn.section) : null;
  if (section?.vision !== undefined) return section.vision;
  const light = section?.light ?? 1;
  const config = aware.config;
  return config.radius * (config.darkest + (1 - config.darkest) * Math.max(0, Math.min(1, light)));
}

/**
 * Whether `fighter` sees `target` now: in range, the target inside the cone of his sight (full angle
 * `cone` degrees about his yaw), and no wall or ledge between the two heads. `cone` 360 is all round.
 */
export function sees(world, fighter, target, range, cone) {
  const dx = hipX(target) - hipX(fighter);
  const dz = hipZ(target) - hipZ(fighter);
  const apart = Math.hypot(dx, dz);
  if (apart > range) return false;
  if (apart > 0.05 && cone < 360) {
    const ahead = (Math.cos(fighter.yaw) * dx - Math.sin(fighter.yaw) * dz) / apart;
    if (ahead < Math.cos((cone * Math.PI) / 360)) return false;
  }
  return !rayBlocked(world.arena.terrain, [hipX(fighter), hipZ(fighter)], [hipX(target), hipZ(target)], eyeY(fighter), eyeY(target));
}

/** Whether two men have a clear line between their heads, whichever way they face. */
function lineBetween(world, first, second) {
  return !rayBlocked(world.arena.terrain, [hipX(first), hipZ(first)], [hipX(second), hipZ(second)], eyeY(first), eyeY(second));
}

/** The cone (full angle) a guard sees by now. */
function coneOf(aware, fighter, mind) {
  if (mind.state === 'search') return aware.config.searchCone;
  return fighter.body.gear.headLocked ? aware.config.slitCone : aware.config.cone;
}

/** Whom the unaware may notice: the player, and any follower who is fighting. Cached for the step. */
function targetsOf(world, aware) {
  if (aware.targetsAt === world.time) return aware.targets;
  aware.targetsAt = world.time;
  const player = world.fighters[0];
  aware.targets = world.fighters.filter((fighter) => (fighter === player ? fighter.state !== 'out' : upright(fighter) && aware.minds[fighter.id]?.kind === 'ally' && aware.minds[fighter.id].state === 'aggro'));
  return aware.targets;
}

/** Whether the player is sprinting past unnoticed now: in run mode, or within AWARE.sprintGrace s of it (AWARE.sprintUnseen). */
export function sprintUnseen(world, aware = world.stage?.aware) {
  return Boolean(aware?.config.sprintUnseen) && world.time - aware.sprintAt < aware.config.sprintGrace + 1e-9;
}

/** A man's stance as a watcher sees it (AWARE.stance): 'crawl' | 'still' | 'walk' | 'run'. */
export function sightStanceOf(fighter, config = AWARE) {
  if (fighter.crawling || fighter.state !== 'up') return 'crawl';
  const pace = Math.hypot(fighter.rootVelocity?.[0] ?? 0, fighter.rootVelocity?.[1] ?? 0);
  if (fighter.runMode || pace >= config.stance.runFrom) return 'run';
  return pace < config.stance.stillUnder ? 'still' : 'walk';
}

/** The first of the targets this man sees ahead of him or notices close by (any way he faces), or null. A sprinting player is not one of them. */
function spot(world, aware, fighter, mind) {
  const range = rangeOf(aware, world, fighter);
  const cone = coneOf(aware, fighter, mind);
  const player = sprintUnseen(world, aware) ? world.fighters[0] : null;
  for (const target of targetsOf(world, aware)) {
    if (target === fighter || target === player) continue;
    if (makesOut(world, aware, fighter, mind, target, range, cone)) return target;
  }
  return null;
}

// ---- Light ---------------------------------------------------------------------------------

/** A light source's reach (m) and strength (AWARE.light): its own, else its kind's, by its scale. */
function lightOf(source, config) {
  const kind = config.light[source.kind] ?? {};
  return { radius: (source.radius ?? kind.radius ?? 0) * (source.scale ?? 1), strength: source.strength ?? kind.strength ?? 0 };
}

/** The lights as they stand: the stage's fixed ones (`stage.lights`) and every man awake carrying one (`fighter.carriesLight`), at his hand. */
function lightsOf(world, config) {
  const lights = [];
  for (const source of world.stage.def.lights ?? []) lights.push({ at: source.at, ...lightOf(source, config) });
  for (const fighter of world.fighters) {
    const carried = fighter.carriesLight;
    if (!carried || fighter.dormant) continue;
    const hand = P[carried.hand ?? 'lHand'] * 3;
    lights.push({ at: [fighter.x[hand], fighter.x[hand + 1], fighter.x[hand + 2]], ...lightOf(carried, config) });
  }
  return lights;
}

/** The lights now (lightsOf), kept for the rest of the step: worked once a step. */
function lightsNow(world, aware) {
  if (aware.lightsAt === world.time) return aware.lights;
  aware.lightsAt = world.time;
  aware.lights = lightsOf(world, aware.config);
  return aware.lights;
}

/** How lit a point is among `lights` (AWARE.light): 0 dark .. 1 lit, every light within its reach added. */
function litAmong(lights, x, y, z) {
  let light = 0;
  for (const source of lights) {
    const reach = source.radius * source.radius;
    const apart = (x - source.at[0]) ** 2 + (y - source.at[1]) ** 2 + (z - source.at[2]) ** 2;
    if (apart < reach) light += source.strength * (1 - apart / reach);
  }
  return Math.min(1, light);
}

/** How lit a point is now (AWARE.light): 0 dark .. 1 lit, every light within its reach added. 0 off a stage. */
export function lightAt(world, x, y, z, aware = world.stage?.aware) {
  return aware ? litAmong(lightsNow(world, aware), x, y, z) : 0;
}

/**
 * How lit each man is at his hips, as the guards read it (lightAt), for what only looks on (the drawing's draw range:
 * levelmode/terrainview.js): (fighter) => 0..1, the lights worked afresh from the stage and the men as they stand when it is
 * asked. It never fills the step's own list (lightsNow): a frame drawn between two steps would otherwise keep the lights of
 * the step before for the next one, past the men it wakes, puts to sleep or moves before its guards look, and what they saw
 * would hang on when the frames fell. 0 for every man off a stage.
 */
export function lightOnMen(world, aware = world.stage?.aware) {
  if (!aware) return () => 0;
  const lights = lightsOf(world, aware.config);
  return (fighter) => litAmong(lights, hipX(fighter), fighter.x[P.pelvis * 3 + 1], hipZ(fighter));
}

/** Whether this man makes `target` out now, not having him yet: ahead of him in `cone` within `range` (or the stage's sight by stance), or close by any way he faces. */
function makesOut(world, aware, fighter, mind, target, range, cone) {
  const me = world.fighters[0];
  const low = target === me && me.crawling ? aware.config.crawlSight : 1;
  const byStance = aware.config.sightByStance;
  let ahead = range * low;
  if (byStance) {
    // (By stance, the stage's: how far for the way he moves in the dark; lit, farther, to the whole range as he is fully lit: lightAt;
    // under his post's own cap if it has one.)
    const dark = byStance[sightStanceOf(target, aware.config)] ?? range;
    const lit = lightAt(world, hipX(target), target.x[P.pelvis * 3 + 1], hipZ(target), aware);
    ahead = Math.min(dark + Math.max(0, range - dark) * lit, mind.vision ?? Infinity);
  }
  if (sees(world, fighter, target, ahead, cone)) return true;
  return Math.abs(floorOf(target) - floorOf(fighter)) < 1.5 && sees(world, fighter, target, aware.config.nearSense * low, 360);
}

/**
 * How far the player's noise carries now (m, before walls): his pace (AWARE.hear.pace m for each m/s over `quiet`), his harness, his knees; a hard
 * landing a moment ago is louder. Worked out once a step.
 */
function playerNoise(world, aware) {
  if (aware.noiseAt === world.time) return aware.noise;
  aware.noiseAt = world.time;
  const me = world.fighters[0];
  const hear = aware.config.hear;
  let noise = 0;
  if (me && me.state !== 'out' && !me.dormant) {
    const pace = Math.hypot(me.rootVelocity?.[0] ?? 0, me.rootVelocity?.[1] ?? 0);
    const body = me.body;
    const harness = body.bodyMassKg > 0 ? (body.gearKg ?? 0) / body.bodyMassKg : 0;
    if (pace > hear.quiet) noise = Math.min(hear.most, pace * hear.pace * (1 + hear.armour * harness) * (me.crawling ? hear.crawl : 1));
    if (me.landedAt !== undefined && world.time - me.landedAt < hear.seconds) noise = Math.max(noise, hear.fall);
  }
  aware.noise = noise;
  return noise;
}

/**
 * Whether this man hears the player now: within his noise's reach, measured through the air (above or below him as well: a sentry on a
 * wall hears the street under it), a solid between (a wall, a shut door, the floor he stands on) cutting it to `hear.through`.
 */
function heardPlayer(world, aware, fighter) {
  const me = world.fighters[0];
  const noise = playerNoise(world, aware);
  if (!noise) return false;
  const apart = Math.hypot(flatApart(fighter, me), floorOf(me) - floorOf(fighter));
  if (apart > noise) return false;
  return apart <= noise * aware.config.hear.through || lineBetween(world, fighter, me);
}

// ---- Alarm ----------------------------------------------------------------------------------

/** A guard turns aggro: the fight AI has him; he shouts (unless he was himself called, `why` shout). */
function alarm(world, aware, mind, fighter, why, target = null) {
  if (mind.state === 'aggro' || mind.state === 'down' || mind.state === 'rise') return;
  // Buried: he comes up first (stepRise alarms him as he stands).
  if (mind.state === 'lurk') {
    startRise(world, aware, mind, fighter, why);
    return;
  }
  const at = target ?? world.fighters[0];
  setState(world, aware, mind, fighter, 'aggro', why);
  mind.seenAt = world.time;
  mind.lastSeen = { x: hipX(at), z: hipZ(at), y: floorOf(at) };
  mind.trail = [[hipX(fighter), hipZ(fighter), floorOf(fighter)]];
  if (why !== 'shout') shout(world, aware, mind, fighter);
  if (mind.alarm) raiseAlarm(world, aware, mind);
}

/**
 * A post's alarm (`spawn.alarm`, a name shared by the men of one post: the drawbridge's archers, its guards and the knight on the ledge): one of them
 * aggro makes every awake man of it aggro, wherever he stands (a horn, a shout from the walls), and they know where he was seen.
 */
function raiseAlarm(world, aware, mind) {
  for (const other of aware.minds) {
    if (!other || other === mind || other.alarm !== mind.alarm || other.state === 'aggro' || other.state === 'down') continue;
    const friend = world.fighters[other.id];
    if (friend.dormant || !upright(friend)) continue;
    alarm(world, aware, other, friend, 'shout', null);
    other.lastSeen = mind.lastSeen;
  }
}

/**
 * A scene sends a man at the player (levelmode/ending.js: the horde in the chapel, the epilogue's men in the drain, Noname as the player drops in): aggro
 * now, and he hunts (`mind.hunt`: he always knows where the player is, in the ghost walk too, and never gives the chase up). `post`: his post from now on
 * (a man let out of a holding place has none of his own). `way`: points [x, z] he may run by when the straight line to the player is walled (round an
 * altar, through a door), as he may by the player's own route. False for a man who is not a guard or is out.
 */
export function rouse(world, id, { post = null, way = null } = {}) {
  const aware = world.stage?.aware;
  const mind = aware?.minds[id];
  const fighter = world.fighters[id];
  if (!mind || mind.kind !== 'guard' || fighter.state === 'out') return false;
  mind.hunt = true;
  mind.way = way;
  mind.slept = false;
  if (post) mind.post = [...post];
  if (mind.state !== 'aggro') alarm(world, aware, mind, fighter, 'roused');
  return true;
}

/** The shout: unaware men within reach with a clear line to the shouter turn aggro. */
function shout(world, aware, mind, fighter) {
  const config = aware.config;
  for (const other of aware.minds) {
    if (!other || other === mind || other.kind !== 'guard' || other.state === 'aggro' || other.state === 'down') continue;
    const friend = world.fighters[other.id];
    if (!upright(friend) || flatApart(friend, fighter) > config.shoutRadius || Math.abs(floorOf(friend) - floorOf(fighter)) > 4) continue;
    if (lineBetween(world, friend, fighter)) {
      alarm(world, aware, other, friend, 'shout', null);
      other.lastSeen = mind.lastSeen;
    }
  }
}

// ---- The events: blows, harm, noise -------------------------------------------------------------

function readEvents(world, aware) {
  const events = world.events;
  if (aware.cursor > events.length) aware.cursor = events.length;
  const time = world.time;
  for (; aware.cursor < events.length; aware.cursor += 1) {
    const event = events[aware.cursor];
    // Two bodies that run into each other: each knows, if the other is a foe.
    if (event.kind === 'bump' || event.kind === 'crash') {
      for (const [one, two] of [[event.attacker, event.defender], [event.defender, event.attacker]]) {
        const mind = aware.minds[one];
        const other = world.fighters[two];
        if (mind && other && mind.kind === 'guard' && other.corner === 'red' && !world.stage.ghost && !(other === world.fighters[0] && sprintUnseen(world, aware))) alarm(world, aware, mind, world.fighters[one], 'bump', other);
      }
      continue;
    }
    if (event.kind !== 'landed' && event.kind !== 'blocked' && event.kind !== 'shot' && event.kind !== 'arrow') continue;
    const defender = world.fighters[event.defender];
    if (!defender) continue;
    const attacker = world.fighters[event.attacker];
    const mind = aware.minds[defender.id];
    // A whipping (a guard's `torment`) is no alarm to anyone: the place is used to it.
    const tormentor = aware.minds[event.attacker];
    if (tormentor?.torment && tormentor.state !== 'aggro' && tormentor.victim === defender.id) continue;
    // A civilian or prisoner the player's side wounded.
    if (event.kind === 'landed' && defender.corner === 'grey' && attacker?.corner === 'red') world.stage.civiliansHarmed = true;
    if (!mind) {
      aware.clashes.push({ x: hipX(defender), z: hipZ(defender), y: floorOf(defender), time, by: event.attacker });
      continue;
    }
    // Hit, or blocked: the man knows. A guard fights; an ally answers; a civilian runs.
    if (mind.kind === 'guard') alarm(world, aware, mind, defender, 'hit', attacker);
    else if (mind.kind === 'ally') {
      // A comrade struck by the player (friendly fire is real: a blow, a stray arrow) does not turn on him: he flinches as the blow
      // makes him (the physics), is not brought into a fight he has none in, goes on following, and says so (team.js 'Watch it!').
      if (attacker === world.fighters[0]) aware.struckAlly = { id: defender.id, time };
      else engage(world, aware, mind, defender, 'hit');
    }
    else mind.hurtAt = time;
    aware.clashes.push({ x: hipX(defender), z: hipZ(defender), y: floorOf(defender), time, by: event.attacker });
  }
  const keep = time - aware.config.noiseSeconds - 1;
  if (aware.clashes.length && aware.clashes[0].time < keep) aware.clashes = aware.clashes.filter((clash) => clash.time >= keep);
}

/**
 * The latest clash within `radius` m of a man, no older than `seconds`, or null. Heard through the air, above or below him as well; a solid
 * between (a wall, the floor he stands on) cuts it to `hear.through` of the way.
 */
function clashNear(aware, world, fighter, radius, seconds) {
  const x = hipX(fighter);
  const z = hipZ(fighter);
  const y = floorOf(fighter);
  for (let index = aware.clashes.length - 1; index >= 0; index -= 1) {
    const clash = aware.clashes[index];
    if (world.time - clash.time > seconds) return null;
    // (His own noise, a scream of his, is no alarm to him.)
    if (clash.by === fighter.id) continue;
    const apart = Math.hypot(clash.x - x, clash.z - z, clash.y - y);
    // (A noise that carries its own reach, a scream, is heard as far as it carries.)
    const reach = clash.reach ?? radius;
    if (apart >= reach) continue;
    // (Through a wall the noise carries a share of the way: AWARE.hear.through.)
    if (apart < reach * aware.config.hear.through || !rayBlocked(world.arena.terrain, [x, z], [clash.x, clash.z], eyeY(fighter), clash.y + 1.5)) return clash;
  }
  return null;
}

// ---- The scream in flight -----------------------------------------------------------------------------

/** The nearest guard aggro on the player (fighting him, or sent at him), awake and not out; null if none. */
function chaserOf(world, aware) {
  const me = world.fighters[0];
  let nearest = null;
  let nearestApart = Infinity;
  for (const mind of aware.minds) {
    if (!mind || mind.kind !== 'guard' || (mind.state !== 'aggro' && mind.state !== 'charge')) continue;
    const guard = world.fighters[mind.id];
    if (guard.dormant || guard.state === 'out') continue;
    const apart = flatApart(guard, me);
    if (apart < nearestApart) {
      nearest = guard;
      nearestApart = apart;
    }
  }
  return nearest;
}

/** Whether he runs from `from`: at a run (sightStanceOf), his way over the ground taking him farther from him. */
function runsFrom(aware, me, from) {
  if (sightStanceOf(me, aware.config) !== 'run') return false;
  const way = me.rootVelocity ?? [0, 0];
  return way[0] * (hipX(me) - hipX(from)) + way[1] * (hipZ(me) - hipZ(from)) > 0;
}

/**
 * A scream in flight begins (audio/cries.js FLIGHT_SCREAM): heard (a `flee` voice at his head, held and following him: engine.js), on his face
 * (faceexpr.js reads `fighter.screaming`), and a noise in a stage (screamNoises). A scene may start one itself (the other's scream as he runs
 * off through the streets); it is his until `until`, or until `fighter.screaming` is let go. Returns it: { at, until, heardAt }.
 */
export function startScream(world, fighter) {
  fighter.screaming = { at: world.time, until: world.time + flightScreamSeconds(fighter), heardAt: -Infinity };
  soundVoice(world, fighter, 'flee', 1);
  return fighter.screaming;
}

/**
 * Each step: every scream sounding, whoever's (startScream), is a noise where the screamer is (AWARE.flee.heard), as it begins and again
 * every `flee.noiseEvery` s while it lasts: the unaware within it go to look.
 */
function screamNoises(world, aware) {
  const spec = aware.config.flee;
  for (const fighter of world.fighters) {
    const scream = fighter.screaming;
    if (!scream || fighter.dormant || world.time >= scream.until || world.time - (scream.heardAt ?? -Infinity) < spec.noiseEvery) continue;
    scream.heardAt = world.time;
    aware.clashes.push({ x: hipX(fighter), z: hipZ(fighter), y: floorOf(fighter), time: world.time, by: fighter.id, reach: spec.heard });
  }
}

/** Each step of a stage with `fleeScream` (AWARE.flee): his scream begun, kept up, cut short, or a breath drawn before the next. */
function stepFleeScream(world, aware) {
  const me = world.fighters[0];
  const spec = aware.config.flee;
  const time = world.time;
  const dt = Math.max(0, time - (aware.fleeStepAt ?? time));
  aware.fleeStepAt = time;
  const chaser = me.state === 'out' || me.dormant ? null : chaserOf(world, aware);
  const scream = me.screaming;
  if (scream) {
    // Cut short: he is out, or no one is after him now.
    if (!chaser) {
      me.screaming = null;
      return;
    }
    if (time < scream.until) {
      me.stamina = Math.max(Math.min(0, me.stamina), me.stamina - (spec.stamina * dt) / Math.max(0.2, me.body.aerobic));
      return;
    }
    // Done: a breath before the next.
    me.screaming = null;
    aware.screams = (aware.screams ?? 0) + 1;
    aware.fleeNext = time + awBetween(spec.breath, awSteady(me.id, aware.screams));
  }
  if (!chaser || time < (aware.fleeNext ?? -Infinity) || !runsFrom(aware, me, chaser)) return;
  startScream(world, me);
}

// ---- The player's route ----------------------------------------------------------------------------

function keepTrail(world, aware) {
  const player = world.fighters[0];
  if (world.time < aware.trailAt) return;
  aware.trailAt = world.time + 0.1;
  const x = hipX(player);
  const z = hipZ(player);
  // (His whole way, the prints the trackers read: a stage with one.)
  if (world.stage.tracks) trackKeep(world.stage.tracks.way, aware.config.trailStep, x, z, floorOf(player));
  const trail = aware.trail;
  const last = trail[trail.length - 1];
  if (last && Math.hypot(x - last.x, z - last.z) < aware.config.trailStep) return;
  // A jump (a respawn at a rest): the old route leads nowhere.
  if (last && Math.hypot(x - last.x, z - last.z) > 8) trail.length = 0;
  const from = trail[trail.length - 1];
  trail.push({ x, z, y: floorOf(player), s: from ? from.s + Math.hypot(x - from.x, z - from.z) : 0 });
  if (trail.length > aware.config.trailMax) trail.shift();
}

// ---- The tracker: on the player's prints (AWARE.track) -------------------------------------------------------------------

/** A tracker's settings: AWARE.track with a spawn's `track` laid over it (`true`: as they are), its `round` and `unseen` field by field. */
function trackSettings(base, own) {
  const spec = own === true ? {} : own;
  return { ...base, ...spec, round: { ...base.round, ...spec.round }, unseen: { ...base.unseen, ...spec.unseen } };
}

/** The prints: a point each `step` m he has gone ({ x, z, y: the floor, s: m along them from their first }). */
function trackKeep(way, step, x, z, y) {
  const last = way.at(-1);
  if (last && Math.hypot(x - last.x, z - last.z) < step) return;
  way.push({ x, z, y, s: last ? last.s + Math.hypot(x - last.x, z - last.z) : 0 });
}

/** The next print after `from` toward `to` (`step` 1, on along them; -1, back down them), or null past `to`. */
function trackNext(from, to, step) {
  const k = from + step;
  return (step > 0 ? k <= to : k >= to) ? k : null;
}

/** Whether the prints have gone on from point `from`: one after it farther than `outOf` m from it (moving about where they stopped is not going on). */
function trackGoneOn(way, from, outOf) {
  for (let k = from + 1; k < way.length; k += 1) if (Math.hypot(way[k].x - way[from].x, way[k].z - way[from].z) > outOf) return true;
  return false;
}

/** The point of the prints `metres` back along them from point `from` (the first of them if they are shorter). */
function trackBack(way, from, metres) {
  let k = from;
  while (k > 0 && way[from].s - way[k].s < metres) k -= 1;
  return k;
}

/**
 * Whether the player could see a man of this tracker's (`spec.unseen`) standing on the floor at (x, y, z): within `reach` m of him (and `lit` m
 * more as the man is lit: lightAt) with a clear line from the player's eye, `eye` m raised, to the man's middle or his head.
 */
function trackInView(world, aware, spec, x, y, z) {
  const me = world.fighters[0];
  if (me.dormant) return false;
  const { reach, lit, eye } = spec.unseen;
  if (Math.hypot(x - hipX(me), z - hipZ(me)) > reach + lit * lightAt(world, x, y + 1, z, aware)) return false;
  const from = [hipX(me), hipZ(me)];
  return [1, 1.8].some((height) => !rayBlocked(world.arena.terrain, from, [x, z], eyeY(me) + eye, y + height));
}

/** Put him on the prints at point `index`, facing on along them, in the world (out of his hold), on his way along them. */
function trackPut(world, aware, mind, fighter, index) {
  const way = world.stage.tracks.way;
  const point = way[index];
  const next = way[Math.min(index + 1, way.length - 1)];
  const yaw = next === point ? fighter.yaw : yawToward(next.x - point.x, next.z - point.z);
  if (!releaseHeld(world, fighter, { at: [point.x, point.y, point.z], yaw })) placeOnFloor(fighter, point.x, point.z, point.y, yaw);
  mind.man.index = index;
  mind.man.cold = null;
  setState(world, aware, mind, fighter, 'track', 'on the prints');
  mind.phase = 'follow';
}

/**
 * Gone (out of the world, held) where the prints went cold at point `index`: back on them there once the player has gone on `lead` m past
 * the last of them he left within `outOf` of it (trackStep).
 */
function trackAway(world, mind, fighter, index, lead) {
  Object.assign(mind.man, { cold: index, lead, outAt: index, scanned: index });
  // (Counted out of those awake as he goes: releaseHeld counts him in again.)
  if (!fighter.dormant) world.awake = Math.max(0, (world.awake ?? 1) - 1);
  fighter.spawn.held = 'tracks';
  fighter.dormant = true;
}

/**
 * The trackers' minds made anew (createAwareness: the stage's start, a rest, a retry), with their record (world.stage.tracks.men, kept
 * through it all, put back by a retry: tracksRewind). One let go before is gone, to come on from the end of the prints (the rest) once
 * the player has gone on past it as far as he was back from it, and no less than his `behind`. So a rest or a retry never puts him nearer
 * than he was, nor on the way on ahead of the player: his own place on the prints would be, on a hiding place reached by a side way and
 * left by it (the Last Night's cellar, where the player walking out met him coming in).
 */
function trackResume(world, aware) {
  const tracks = (world.stage.tracks ??= { way: [], men: {} });
  for (const mind of aware.minds) {
    if (!mind?.track) continue;
    const fighter = world.fighters[mind.id];
    const man = (tracks.men[fighter.spawn.id] ??= { leftAt: null, released: false, index: 0, cold: null, lead: 0 });
    mind.man = man;
    if (!man.released || !tracks.way.length || fighter.state === 'out') continue;
    const way = tracks.way;
    const end = way.length - 1;
    if (man.cold !== null) trackAway(world, mind, fighter, Math.min(man.cold, end), Math.max(man.lead, mind.track.behind));
    else trackAway(world, mind, fighter, end, Math.max(mind.track.behind, way[end].s - way[Math.min(man.index, end)].s));
  }
}

/**
 * Each step of a stage with trackers: a tracker let go `delay` s after the player has left `from` (out of his hold, or from his post: to the
 * point of the prints nearest him, trackRejoin); one gone where they went cold back on them there once the player is his `lead` on past
 * them (counted from the last print within `outOf` of that point). Either only where the player cannot see it happen (trackInView).
 */
function trackStep(world, aware) {
  const tracks = world.stage.tracks;
  if (!tracks?.way.length) return;
  const me = world.fighters[0];
  const way = tracks.way;
  for (const mind of aware.minds) {
    if (!mind?.track) continue;
    const fighter = world.fighters[mind.id];
    const man = mind.man;
    if (fighter.state === 'out' || (man.released && man.cold === null)) continue;
    if (man.released) {
      const cold = way[man.cold];
      for (; man.scanned < way.length - 1; man.scanned += 1) if (Math.hypot(way[man.scanned + 1].x - cold.x, way[man.scanned + 1].z - cold.z) <= mind.track.outOf) man.outAt = man.scanned + 1;
      if (way.at(-1).s - way[man.outAt].s >= man.lead && !trackInView(world, aware, mind.track, cold.x, cold.y, cold.z)) trackPut(world, aware, mind, fighter, man.cold);
      continue;
    }
    if (man.leftAt === null) {
      if (mind.track.from && regionContains(mind.track.from, hipX(me), hipZ(me), floorOf(me))) continue;
      man.leftAt = world.time;
    }
    const [px, py, pz] = mind.post;
    if (world.time < man.leftAt + mind.track.delay || trackInView(world, aware, mind.track, px, py, pz)) continue;
    man.released = true;
    man.index = 0;
    releaseHeld(world, fighter);
    setState(world, aware, mind, fighter, 'return', 'let go on the prints');
  }
}

/**
 * Back to the prints (let go, or a search given up): to the point of them nearest him from where he left them on (what he has walked of them
 * he does not walk again), by the way he came if the straight line is walled (walkHome); there, on along them.
 */
function trackRejoin(world, aware, mind, fighter) {
  const way = world.stage.tracks.way;
  if (mind.rejoin?.since !== mind.since) {
    let best = Math.min(mind.man.index, way.length - 1);
    let bestApart = Infinity;
    for (let k = best; k < way.length; k += 1) {
      const apart = Math.hypot(way[k].x - hipX(fighter), way[k].z - hipZ(fighter));
      if (apart < bestApart) {
        best = k;
        bestApart = apart;
      }
    }
    mind.rejoin = { since: mind.since, index: best };
  }
  const point = way[mind.rejoin.index];
  const result = walkHome(world, mind, fighter, 1, [point.x, point.y, point.z], mind.track.pace);
  if (result === 'going' && world.time - mind.since < aware.config.returnGiveUp) return;
  mind.man.index = mind.rejoin.index;
  mind.trail = [];
  setState(world, aware, mind, fighter, 'track', 'on the prints');
  mind.phase = 'follow';
}

/**
 * On along the prints (`step` 1) or back down them (-1) from the last he has passed (`man.index`) toward point `to`: a print is passed once he is
 * within a stride of it (AWARE.arrive), or level with it or beyond along the way and within `passBy` m of it (walking a bank's cross-slope a
 * heavy man keeps a little below the prints on it, and is past them without stepping in each), and he walks at his pace toward the farthest
 * of the next `ahead` that he can walk to straight. Held up short of one (AWARE.stuck: a man in his way, a corner), it is passed. False once
 * he is at `to`.
 */
function trackGo(world, mind, fighter, way, to, step) {
  const man = mind.man;
  const fx = hipX(fighter);
  const fz = hipZ(fighter);
  const near = (k) => {
    const point = way[k];
    const apart = Math.hypot(point.x - fx, point.z - fz);
    if (apart < AWARE.arrive) return true;
    const after = trackNext(k, to, step);
    return after !== null && apart < mind.track.passBy && (fx - point.x) * (way[after].x - point.x) + (fz - point.z) * (way[after].z - point.z) > 0;
  };
  let next = trackNext(man.index, to, step);
  while (next !== null && near(next)) {
    man.index = next;
    next = trackNext(next, to, step);
  }
  if (next === null) {
    if (Math.hypot(way[man.index].x - fx, way[man.index].z - fz) < AWARE.arrive) return false;
    next = man.index;
  }
  const gap = Math.hypot(way[next].x - fx, way[next].z - fz);
  if (mind.going?.k !== next) mind.going = { k: next, best: gap, at: world.time };
  else if (gap < mind.going.best - AWARE.stuck.nearer) Object.assign(mind.going, { best: gap, at: world.time });
  else if (world.time - mind.going.at > AWARE.stuck.seconds) {
    mind.going = null;
    if (next === man.index) return false;
    man.index = next;
    return true;
  }
  let aim = next;
  for (let k = trackNext(next, to, step), n = 1; k !== null && n < mind.track.ahead; k = trackNext(k, to, step), n += 1) {
    if (!walkable(world.arena.terrain, fx, fz, floorOf(fighter), way[k].x, way[k].z, way[k].y)) break;
    aim = k;
  }
  head(fighter, way[aim].x, way[aim].z, 1, false, mind.track.pace);
  return true;
}

/** The places of his search round the end of the prints (`round`): those round point `at` he can walk to straight from it, on its floor. */
function trackRound(world, spec, at) {
  const terrain = world.arena.terrain;
  const { points, radius } = spec.round;
  const round = [];
  for (let k = 0; k < points; k += 1) {
    const angle = (k / points) * TWO_PI;
    const x = at.x + Math.cos(angle) * radius;
    const z = at.z + Math.sin(angle) * radius;
    const floor = floorAt(terrain, x, z, at.y + 0.45);
    if (Number.isFinite(floor) && Math.abs(floor - at.y) < 0.45 && walkable(terrain, at.x, at.z, at.y, x, z, floor)) round.push([x, z]);
  }
  return round;
}

/**
 * A tracker on the prints (`track`), each look: on along them to the newest (`follow`). Where they end and he has not found the man (gone up
 * where he cannot follow, or on where the watch does not see him), he searches round the last of them (`round`: a circuit at his pace),
 * looks about and loiters (`loiter`), walks back down them his `behind` (`back`: his steps going away) and on back while the player could
 * see him go, and is gone (trackAway) till they go on. Whenever they go on from where they ended (trackGoneOn) while he is still there, on
 * he goes.
 */
function trackLook(world, aware, mind, fighter) {
  const way = world.stage.tracks.way;
  const spec = mind.track;
  const end = way.length - 1;
  if (mind.phase !== 'follow' && trackGoneOn(way, mind.endAt, spec.outOf)) mind.phase = 'follow';
  if (mind.phase === 'follow') {
    if (trackGo(world, mind, fighter, way, end, 1)) return;
    mind.phase = 'round';
    mind.endAt = end;
    mind.round = trackRound(world, spec, way[end]);
    mind.go = null;
  }
  if (mind.phase === 'round') {
    const place = mind.round[0];
    if (place && goStep(world, mind, fighter, place[0], place[1], 1, false, spec.pace) === 'going') return;
    if (place) {
      mind.round.shift();
      mind.go = null;
      if (mind.round.length) return;
    }
    mind.phase = 'loiter';
    mind.phaseAt = world.time;
    mind.lookYaw = fighter.yaw;
  }
  if (mind.phase === 'loiter') {
    const t = world.time - mind.phaseAt;
    if (t < aware.config.lookSeconds + spec.loiter) {
      lookAbout(fighter, mind.lookYaw, t, aware.config);
      return;
    }
    mind.phase = 'back';
    mind.backTo = trackBack(way, mind.endAt, spec.behind);
  }
  if (trackGo(world, mind, fighter, way, mind.backTo, -1)) return;
  // (There, and the player could see him go: on back down the prints a few strides more, or, at their first, he waits.)
  if (trackInView(world, aware, spec, hipX(fighter), floorOf(fighter), hipZ(fighter))) {
    mind.backTo = trackBack(way, mind.man.index, spec.round.radius);
    stand(fighter, fighter.yaw);
    return;
  }
  stand(fighter, fighter.yaw);
  trackAway(world, mind, fighter, mind.endAt, spec.behind);
}

/** What the trackers have of the player's way now, for a checkpoint to go back to (levelmode/checkpoints.js): null on a stage with none. */
export function tracksMark(world) {
  const tracks = world.stage?.tracks;
  if (!tracks) return null;
  const men = structuredClone(tracks.men);
  // (One not yet let go waits for the player to leave the start again.)
  for (const man of Object.values(men)) if (!man.released) man.leftAt = null;
  return { length: tracks.way.length, men };
}

/** Back to a checkpoint's mark (a retry, as the men are made new: createAwareness next): the prints since it forgotten, the trackers as they were then. */
export function tracksRewind(world, mark) {
  const tracks = world.stage?.tracks;
  if (!tracks || !mark) return;
  tracks.way.length = Math.min(tracks.way.length, mark.length);
  tracks.men = structuredClone(mark.men);
}

// ---- The step -------------------------------------------------------------------------------------------

/**
 * Call every step (updateStage does): reads the new events, keeps the player's route, and lets each man
 * whose turn it is (about 5 times a second, on his own beat) look and decide. Cheap between looks.
 */
export function updateAwareness(world) {
  const aware = world.stage?.aware;
  if (!aware) return;
  const time = world.time;
  if (world.fighters[0]?.runMode) aware.sprintAt = time;
  readEvents(world, aware);
  if (aware.config.chase) payChases(world, aware);
  if (world.stage.def?.fleeScream) stepFleeScream(world, aware);
  screamNoises(world, aware);
  keepTrail(world, aware);
  trackStep(world, aware);
  for (const mind of aware.minds) {
    if (mind?.state === 'rise' && !world.fighters[mind.id].dormant) stepRise(world, aware, mind, world.fighters[mind.id]);
    if (!mind || time < mind.next) continue;
    mind.next = time + aware.config.every;
    look(world, aware, mind, world.fighters[mind.id]);
  }
}

function look(world, aware, mind, fighter) {
  if (fighter.dormant) {
    mind.slept = true;
    return;
  }
  if (mind.slept) {
    mind.slept = false;
    // Left in the middle of a chase, a fright or a hunt: that is over.
    if (mind.state === 'aggro' || mind.state === 'search' || (mind.state === 'charge' && !mind.hunt)) setState(world, aware, mind, fighter, 'return', 'woke');
    else if (mind.state === 'flee' || mind.state === 'cower') setState(world, aware, mind, fighter, 'return', 'woke');
  }
  aware.looks += 1;
  if (fighter.state === 'out') {
    if (mind.state !== 'down') {
      mind.state = 'down';
      mind.since = world.time;
      fighter.driven = false;
    }
    return;
  }
  if (fighter.state !== 'up') {
    // (Off his feet in a chase: no run until he is up again.)
    if (mind.chase !== undefined) fighter.runMode = false;
    return;
  }
  if (mind.kind === 'guard') lookGuard(world, aware, mind, fighter);
  else if (mind.kind === 'ally') lookAlly(world, aware, mind, fighter);
  else lookNeutral(world, aware, mind, fighter);
}

// ---- Walking about --------------------------------------------------------------------------------------

/**
 * Go toward (x, z): 'arrived' within `arrive` m, 'stuck' if AWARE.stuck's seconds have not brought him its metres nearer, else 'going'. (At a
 * walk of `pace` m/s if one is given: head.)
 */
function goStep(world, mind, fighter, x, z, speed, running = false, pace = null) {
  const aim = mind.go;
  const distance = Math.hypot(x - hipX(fighter), z - hipZ(fighter));
  if (!aim || Math.hypot(aim.x - x, aim.z - z) > 0.5) mind.go = { x, z, best: distance, time: world.time };
  else if (distance < aim.best - AWARE.stuck.nearer) {
    aim.best = distance;
    aim.time = world.time;
  }
  if (distance < AWARE.arrive) return 'arrived';
  if (world.time - mind.go.time > AWARE.stuck.seconds) return 'stuck';
  head(fighter, x, z, speed, running, pace);
  return 'going';
}

/** Back to his post, then to his round or to standing. */
function settle(world, aware, mind, fighter) {
  setState(world, aware, mind, fighter, mind.patrol && mind.kind !== 'captive' ? 'patrol' : 'idle', 'home');
  mind.leg = 0;
  mind.step = 1;
  mind.pauseUntil = 0;
}

function doIdle(world, aware, mind, fighter) {
  // Shoved from his post: back to it.
  if (Math.hypot(mind.post[0] - hipX(fighter), mind.post[2] - hipZ(fighter)) > 2) {
    setState(world, aware, mind, fighter, 'return', 'displaced');
    return;
  }
  stand(fighter, mind.facing);
}

function doPatrol(world, aware, mind, fighter) {
  const path = mind.patrol;
  const [x, z] = path[mind.leg];
  if (world.time < mind.pauseUntil) {
    stand(fighter, mind.heading ?? mind.facing);
    return;
  }
  const result = goStep(world, mind, fighter, x, z, aware.config.patrolSpeed, false, aware.config.patrolPace);
  if (result === 'going') return;
  // At the end of a leg (or given it up): stand a while, looking the way he was going; then the next.
  mind.heading = yawToward(x - hipX(fighter), z - hipZ(fighter));
  if (path.length === 1) {
    mind.heading = mind.facing;
  } else {
    if (mind.leg + mind.step < 0 || mind.leg + mind.step >= path.length) mind.step = -mind.step;
    mind.leg += mind.step;
  }
  const [low, high] = aware.config.patrolPause;
  mind.pauseUntil = world.time + low + world.random() * (high - low);
  mind.go = null;
  stand(fighter, mind.heading);
}

/**
 * Walk to a post (his own, or `to`: [x, y, z]) by the straight line if it is open, else back along the way he came (`mind.trail`), at
 * `speed` or a walk of `pace` m/s. Returns 'arrived' | 'going' | 'stuck'.
 */
function walkHome(world, mind, fighter, speed, to = mind.post, pace = null) {
  const terrain = world.arena.terrain;
  const [px, py, pz] = to;
  const fx = hipX(fighter);
  const fz = hipZ(fighter);
  const floor = floorOf(fighter);
  // The way back: the latest point he passed that he can walk to; points reached are forgotten.
  while (mind.trail.length && Math.hypot(mind.trail.at(-1)[0] - fx, mind.trail.at(-1)[1] - fz) < 1.2) mind.trail.pop();
  if (mind.trail.length && !walkable(terrain, fx, fz, floor, px, pz, py)) {
    // The farthest back of the last few that is open.
    let pick = mind.trail.length - 1;
    for (let index = Math.max(0, mind.trail.length - 6); index < mind.trail.length; index += 1) {
      const [tx, tz, ty] = mind.trail[index];
      if (walkable(terrain, fx, fz, floor, tx, tz, ty)) {
        pick = index;
        break;
      }
    }
    mind.trail.length = pick + 1;
    const [tx, tz] = mind.trail[pick];
    const result = goStep(world, mind, fighter, tx, tz, speed, false, pace);
    // Reached it, or could not: on to the next point back.
    if (result !== 'going') mind.trail.pop();
    return 'going';
  }
  return goStep(world, mind, fighter, px, pz, speed, false, pace);
}

function doReturn(world, aware, mind, fighter) {
  // (A tracker let go goes back to the prints, not to a post.)
  if (mind.man?.released) {
    trackRejoin(world, aware, mind, fighter);
    return;
  }
  const result = walkHome(world, mind, fighter, aware.config.returnSpeed, mind.post, aware.config.patrolPace);
  if (result === 'arrived') settle(world, aware, mind, fighter);
  else if (result === 'stuck' || world.time - mind.since > aware.config.returnGiveUp) {
    // Cannot get home: this is his post now.
    mind.post = [hipX(fighter), floorOf(fighter), hipZ(fighter)];
    mind.trail = [];
    settle(world, aware, mind, fighter);
  }
}

// ---- Guards ------------------------------------------------------------------------------------------------

function lookGuard(world, aware, mind, fighter) {
  const config = aware.config;
  // Ghost walk (a designer's debug, the sandbox): the garrison neither sees nor hears him; a hunt already on is given up.
  if (world.stage.ghost && !mind.hunt) {
    if (mind.state === 'aggro' || mind.state === 'search' || mind.state === 'charge') setState(world, aware, mind, fighter, 'return', 'ghost');
    if (mind.state === 'idle') (mind.torment ? doTorment : doIdle)(world, aware, mind, fighter);
    else if (mind.state === 'patrol') doPatrol(world, aware, mind, fighter);
    else if (mind.state === 'track') trackLook(world, aware, mind, fighter);
    else if (mind.state === 'return') doReturn(world, aware, mind, fighter);
    return;
  }
  if (mind.state === 'lurk') {
    lookLurk(world, aware, mind, fighter);
    return;
  }
  if (mind.state === 'rise') return;
  if (mind.hunt) {
    lookHunt(world, aware, mind, fighter);
    return;
  }
  if (mind.state === 'aggro') {
    lookAggro(world, aware, mind, fighter);
    return;
  }
  if (mind.state === 'charge') {
    lookChase(world, aware, mind, fighter);
    return;
  }
  // Lying in wait (`ambush`): the player has stepped into his ground (the cesspool's Noname, as he comes over the pit's edge).
  const me = world.fighters[0];
  if (mind.ambush && me.state !== 'out' && !me.dormant && regionContains(mind.ambush, hipX(me), hipZ(me), floorOf(me))) {
    alarm(world, aware, mind, fighter, 'ambush', me);
    return;
  }
  const seen = spot(world, aware, fighter, mind);
  if (seen) {
    alarm(world, aware, mind, fighter, 'saw', seen);
    return;
  }
  // A clash of arms near, or the player himself heard (his steps, his harness, a fall): he goes to see (unless he is already looking for trouble).
  // (A sprint is heard: it is not seen, sprintUnseen, but a man turns to the sound of it.)
  let noise = mind.state === 'search' ? null : clashNear(aware, world, fighter, config.noiseRadius, config.noiseSeconds);
  if (mind.state !== 'search' && !noise && heardPlayer(world, aware, fighter)) {
    noise = { x: hipX(me), z: hipZ(me), y: floorOf(me), time: world.time };
  }
  if (noise && (mind.heardAt ?? -Infinity) < noise.time) {
    mind.heardAt = noise.time;
    mind.lastSeen = { x: noise.x, z: noise.z, y: noise.y };
    mind.trail = [[hipX(fighter), hipZ(fighter), floorOf(fighter)]];
    setState(world, aware, mind, fighter, 'search', 'noise');
    return;
  }
  if (mind.state === 'idle') (mind.torment ? doTorment : doIdle)(world, aware, mind, fighter);
  else if (mind.state === 'patrol') doPatrol(world, aware, mind, fighter);
  else if (mind.state === 'track') trackLook(world, aware, mind, fighter);
  else if (mind.state === 'return') doReturn(world, aware, mind, fighter);
  else if (mind.state === 'search') doSearch(world, aware, mind, fighter);
}

/**
 * A whipping (`torment`): at his post, facing his victim, he lays the whip on him in bursts (real strokes: throwPunch at the victim, the thong
 * lashing him, physics/whip.js) until the victim is spared (hurt past `spare`, out, or gone); then he only stands his post.
 */
function doTorment(world, aware, mind, fighter) {
  const torment = mind.torment;
  const victim = world.fighters.find((other) => other.spawn?.id === torment.victim);
  if (!victim || victim.state === 'out' || victim.dormant || hurtShare(victim) >= torment.spare || Math.hypot(mind.post[0] - hipX(fighter), mind.post[2] - hipZ(fighter)) > 2) {
    mind.victim = undefined;
    fighter.focusAny = undefined;
    doIdle(world, aware, mind, fighter);
    return;
  }
  mind.victim = victim.id;
  stand(fighter, yawToward(hipX(victim) - hipX(fighter), hipZ(victim) - hipZ(fighter)));
  // (In his stance, the whip in hand: not the walk's guardless carry.)
  fighter.walking = false;
  if (fighter.punch || world.time < mind.nextAt) return;
  fighter.focus = victim.id;
  fighter.focusAny = true;
  const n = (mind.beats += 1);
  const move = torment.moves[Math.floor(awSteady(fighter.id, n) * torment.moves.length) % torment.moves.length];
  if (!throwPunch(world, fighter, move, torment.zone)) {
    mind.nextAt = world.time + 0.5;
    return;
  }
  // (The first stroke begins a burst.)
  mind.left = (mind.left ?? Math.round(awBetween(torment.burst, awSteady(fighter.id, 0.3)))) - 1;
  if (mind.left > 0) mind.nextAt = world.time + awBetween(torment.every, awSteady(fighter.id, n + 0.5));
  else {
    mind.left = Math.round(awBetween(torment.burst, awSteady(fighter.id, n + 0.25)));
    mind.nextAt = world.time + awBetween(torment.pause, awSteady(fighter.id, n + 0.75));
  }
}

/** A man sent at the player (`rouse`): at a run while he is far (`charge`, driven), the fight AI's once he is near (aggro, and knowing where the player is). */
function lookHunt(world, aware, mind, fighter) {
  const me = world.fighters[0];
  const far = flatApart(fighter, me) > aware.config.chargeTo && Math.abs(floorOf(me) - floorOf(fighter)) < 3;
  if (far && !me.dormant) {
    if (mind.state !== 'charge') setState(world, aware, mind, fighter, 'charge', 'sent');
    const [x, z] = huntAim(world, aware, mind, fighter, me);
    head(fighter, x, z, aware.config.chargeSpeed, true);
    return;
  }
  if (mind.state !== 'aggro') setState(world, aware, mind, fighter, 'aggro', 'near');
  lookAggro(world, aware, mind, fighter);
}

/**
 * Where a man running at the player aims: the player if the straight line is open; else, of his `way` points and the player's own route, the one nearest
 * the player that he can run to straight (the nearest first, so a look costs a ray or a few); else the player all the same.
 */
function huntAim(world, aware, mind, fighter, me) {
  const terrain = world.arena.terrain;
  const fx = hipX(fighter);
  const fz = hipZ(fighter);
  const floor = floorOf(fighter);
  const mx = hipX(me);
  const mz = hipZ(me);
  if (walkable(terrain, fx, fz, floor, mx, mz, floorOf(me))) return [mx, mz];
  const candidates = [];
  for (const [x, z] of mind.way ?? []) candidates.push([x, z, floor]);
  const trail = aware.trail;
  for (let k = trail.length - 1, n = 0; k >= 0 && n < 12; k -= 3, n += 1) candidates.push([trail[k].x, trail[k].z, trail[k].y]);
  candidates.sort((a, b) => Math.hypot(a[0] - mx, a[1] - mz) - Math.hypot(b[0] - mx, b[1] - mz));
  for (const [x, z, y] of candidates) {
    if (Math.hypot(x - fx, z - fz) < 0.8) continue;
    if (walkable(terrain, fx, fz, floor, x, z, y)) return [x, z];
  }
  return [mx, mz];
}

/** The foes an aggro man may know of: the player and the allies, awake and on their feet or down. */
function foesOf(world) {
  return world.fighters.filter((other) => other.corner === 'red' && !other.dormant && other.state !== 'out');
}

/** His trail, for the way home: a point each 1.4 m he goes from his post while he fights or chases. */
function markTrail(mind, fighter) {
  const last = mind.trail.at(-1);
  if (!last || Math.hypot(last[0] - hipX(fighter), last[1] - hipZ(fighter)) > 1.4) {
    mind.trail.push([hipX(fighter), hipZ(fighter), floorOf(fighter)]);
    if (mind.trail.length > 90) mind.trail = mind.trail.filter((_, index) => index % 2 === 0 || index === mind.trail.length - 1);
  }
}

function lookAggro(world, aware, mind, fighter) {
  const config = aware.config;
  const terrain = world.arena.terrain;
  markTrail(mind, fighter);
  // Sent at him by a scene: he knows where the man is.
  if (mind.hunt) {
    const me = world.fighters[0];
    mind.seenAt = world.time;
    mind.lastSeen = { x: hipX(me), z: hipZ(me), y: floorOf(me) };
    return;
  }
  const range = rangeOf(aware, world, fighter, true);
  let nearest = null;
  let nearestApart = Infinity;
  let nearestSeen = false;
  for (const foe of foesOf(world)) {
    const apart = flatApart(fighter, foe);
    if (apart > range || apart >= nearestApart) continue;
    // Close enough, he knows where the man is, if there is no wall; else a clear line.
    if (!rayBlocked(terrain, [hipX(fighter), hipZ(fighter)], [hipX(foe), hipZ(foe)], eyeY(fighter), eyeY(foe))) {
      nearest = foe;
      nearestApart = apart;
      nearestSeen = true;
    } else if (apart < config.meleeSense && Math.abs(floorOf(foe) - floorOf(fighter)) < 1.5) {
      nearest = foe;
      nearestApart = apart;
      nearestSeen = false;
    }
  }
  if (nearest) {
    mind.seenAt = world.time;
    mind.lastSeen = { x: hipX(nearest), z: hipZ(nearest), y: floorOf(nearest) };
    // Seen farther off than his weapon reaches (and the margin past it: AWARE.chaseMargin; none for a merciless man after a man getting
    // away, AWARE.mercilessAway), on his own floor, and no blow of his under way: he runs at him (AWARE.chase).
    const margin = runsDown(fighter, nearest, config) ? 0 : config.chaseMargin;
    if (nearestSeen && nearestApart > chaseInto(fighter) * (1 + margin) && Math.abs(floorOf(nearest) - floorOf(fighter)) < 3 && !fighter.punch && !fighter.lowStrike && chases(aware, mind, fighter)) {
      setState(world, aware, mind, fighter, 'charge', 'chase');
      mind.chase = nearest.id;
      mind.tracking = true;
      runAt(world, aware, mind, fighter, nearest, true);
    }
    return;
  }
  // Hurt and broken men are the fight's (fear, crawling); a man is not sent searching on his knees.
  if (fighter.panicked || fighter.crawling || fighter.pain) return;
  if (world.time - mind.seenAt > config.loseSeconds) setState(world, aware, mind, fighter, 'search', 'lost');
}

// ---- The chase ------------------------------------------------------------------------------------------------------

/**
 * Whether this guard gives chase now (AWARE.chase): the stage's switch; fit to run and not winded; no missile to shoot, no horse, no pen;
 * not broken or crawling (a man in fear runs from the fight, ai.js, not at it).
 */
function chases(aware, mind, fighter) {
  if (!aware.config.chase || mind.hunt || mind.winded || fighter.mount || fighter.spawn?.pen || fighter.panicked || fighter.crawling || cannotRun(fighter)) return false;
  const weapon = fighter.weapon;
  return !(weapon?.held && weapon.spec.ranged && !weapon.spent);
}

/** How near (m) a chase brings him before the fight has him: his weapon's reach, as the fight AI's own run in (reachOf x AI.chargeInto). */
const chaseInto = (fighter) => reachOf(fighter) * AI.chargeInto;

/** How fast (m/s) `man` goes from `fighter`: his speed over the ground along the line from him (less than 0 coming at him). */
function goingFrom(fighter, man) {
  const apart = flatApart(fighter, man) || 1e-6;
  const way = man.rootVelocity ?? [0, 0];
  return (way[0] * (hipX(man) - hipX(fighter)) + way[1] * (hipZ(man) - hipZ(fighter))) / apart;
}

/**
 * Whether a merciless chaser runs `man` down rather than let the fight have him (AWARE.mercilessAway): his man on his feet and going
 * from him faster than the fight's walk closes.
 */
function runsDown(fighter, man, config) {
  return merciless(fighter) && man.state === 'up' && !man.crawling && goingFrom(fighter, man) > config.mercilessAway;
}

/**
 * The share of his sprint a merciless chaser runs at (runAt `pace`): flat out until his man is within the reach of the blow he has ready
 * (ai.js runStrikeReach; his weapon's, reachOf, with none), then his man's own pace away from him, so that he keeps there and strikes on
 * the run (ai.js strikeOnRun) rather than run on into his back (a man at a sprint behind another, a metre and more a second faster,
 * bowled him over every time at the first contact). Each look and each step (payChases).
 */
function runDownPace(fighter, man, mind) {
  const reach = (mind.readied && runStrikeReach(fighter, man, mind.readied)) || reachOf(fighter);
  if (flatApart(fighter, man) > reach) return 1;
  return Math.max(0, Math.min(1, goingFrom(fighter, man) / runSpeed(fighter, true)));
}

/** Run at `target` in his run mode (at `pace`, a share of his sprint): by the way round a wall if he sees him (huntAim), else to where he saw him last. */
function runAt(world, aware, mind, fighter, target, seen, pace = 1) {
  const spot = mind.lastSeen;
  const [x, z] = seen ? huntAim(world, aware, mind, fighter, target) : [spot.x, spot.z];
  head(fighter, x, z, pace, true);
  fighter.runMode = true;
}

/**
 * A guard in a chase (AWARE.chase): his man within his reach, the fight; seen, after him at a run; out of sight, on to where he was seen
 * and a look about there (search); winded or unfit to run, the fight AI's walk. A man kept in sight (`tracking`) is seen all round as far
 * as the light lets him (rangeOf, as an aggro man's); once the line is broken he must make him out again as a man not yet aware does
 * (makesOut: ahead of him, by the stage's sight by stance), so a man who gets round a corner and lies still in the dark may be passed.
 */
function lookChase(world, aware, mind, fighter) {
  const config = aware.config;
  markTrail(mind, fighter);
  const target = world.fighters[mind.chase];
  if (!target || target.state === 'out' || target.dormant || !chases(aware, mind, fighter)) {
    setState(world, aware, mind, fighter, 'aggro', mind.winded ? 'winded' : 'chase over');
    return;
  }
  const apart = flatApart(fighter, target);
  const kept = mind.tracking && apart <= rangeOf(aware, world, fighter, true) && lineBetween(world, fighter, target);
  const seen = kept || makesOut(world, aware, fighter, mind, target, rangeOf(aware, world, fighter, true), coneOf(aware, fighter, mind));
  mind.tracking = seen;
  if (seen) {
    mind.seenAt = world.time;
    mind.lastSeen = { x: hipX(target), z: hipZ(target), y: floorOf(target) };
  }
  // (A merciless man after a man getting away from him runs on, striking on the run: payChases, ai.js strikeOnRun.)
  const runningDown = seen && runsDown(fighter, target, config);
  if ((seen && apart <= chaseInto(fighter) && !runningDown) || Math.abs(floorOf(target) - floorOf(fighter)) >= 3) {
    setState(world, aware, mind, fighter, 'aggro', 'caught up');
    return;
  }
  // (There: within `arrive` and what his run carries him between two looks, as a run mode does not brake for a place.)
  const spot = mind.lastSeen;
  const carried = Math.hypot(fighter.rootVelocity?.[0] ?? 0, fighter.rootVelocity?.[1] ?? 0) * config.every;
  const there = Math.hypot(spot.x - hipX(fighter), spot.z - hipZ(fighter)) < config.arrive + carried;
  if (!seen && (there || world.time - mind.seenAt > config.loseSeconds)) {
    // (A look about at the place, begun afresh.)
    mind.looking = null;
    setState(world, aware, mind, fighter, 'search', 'lost');
    return;
  }
  runAt(world, aware, mind, fighter, target, seen, runningDown ? runDownPace(fighter, target, mind) : 1);
}

/**
 * Each step of a stage that chases: a chaser's run mode paid for in breath, as the player's is, and every guard's winded latch (control.js);
 * a merciless chaser's blow on the run at the man he keeps in sight (ai.js strikeOnRun), timed each step, not on his looks.
 */
function payChases(world, aware) {
  const dt = Math.max(0, world.time - (aware.chaseStepAt ?? world.time));
  aware.chaseStepAt = world.time;
  for (const mind of aware.minds) {
    if (!mind || mind.kind !== 'guard') continue;
    const fighter = world.fighters[mind.id];
    if (mind.state === 'charge' && fighter.runMode) {
      payRun(fighter, dt);
      if (merciless(fighter) && mind.tracking && mind.chase !== undefined) {
        // (The blow readied, as a man running at another means to strike him, and made once it will reach; kept between chases.)
        const man = world.fighters[mind.chase];
        mind.readied ??= runStrikeMove(world, fighter);
        const made = mind.readied ? strikeOnRun(world, fighter, man, mind.readied) : null;
        if (made !== false) mind.readied = null;
        if (runsDown(fighter, man, aware.config)) fighter.move = runDownPace(fighter, man, mind);
      }
    }
    mind.winded = windedLatch(fighter, mind.winded);
  }
}

function doSearch(world, aware, mind, fighter) {
  const config = aware.config;
  const spot = mind.lastSeen ?? { x: hipX(fighter), z: hipZ(fighter) };
  if (!mind.looking) {
    const result = goStep(world, mind, fighter, spot.x, spot.z, config.searchSpeed, false, config.patrolPace && config.patrolPace * config.searchBrisk);
    if (result === 'going' && world.time - mind.since < config.searchGiveUp) return;
    mind.looking = { from: world.time, yaw: fighter.yaw };
  }
  const t = world.time - mind.looking.from;
  if (t > config.lookSeconds) {
    mind.looking = null;
    setState(world, aware, mind, fighter, 'return', 'gave up');
    return;
  }
  // Looks about: a slow sweep either side of the way he was facing.
  lookAbout(fighter, mind.looking.yaw, t, config);
}

/** A man looking about where he stands, `t` s into his look (AWARE.lookAbout): a slow sweep either side of `yaw`. */
function lookAbout(fighter, yaw, t, config) {
  stand(fighter, yaw + config.lookAbout.sweep * Math.sin((t / config.lookSeconds) * TWO_PI * config.lookAbout.turns));
}

// ---- Neutral men: civilians and prisoners -----------------------------------------------------------------

/** The flight picked from a point: of the headings round, the free one that goes farthest from `threat`, toward `refuge` or `rear` if given. */
function flight(world, fighter, threat, { refuge = null, rear = null } = {}) {
  const terrain = world.arena.terrain;
  const x = hipX(fighter);
  const z = hipZ(fighter);
  const floor = floorOf(fighter);
  const away = Math.hypot(x - threat[0], z - threat[1]) || 1;
  const awayX = (x - threat[0]) / away;
  const awayZ = (z - threat[1]) / away;
  let best = null;
  let bestScore = -Infinity;
  const toward = (point) => {
    const length = Math.hypot(point[0] - x, point[1] - z) || 1;
    return [(point[0] - x) / length, (point[1] - z) / length];
  };
  const goal = refuge ?? rear;
  const goalWay = goal ? toward(goal) : null;
  for (let index = 0; index < 16; index += 1) {
    const angle = (index / 16) * TWO_PI;
    const dx = Math.cos(angle);
    const dz = Math.sin(angle);
    let run = 0;
    let level = floor;
    let edge = false;
    for (let step = 0.5; step <= 6; step += 0.5) {
      const under = floorAt(terrain, x + dx * step, z + dz * step, level + 0.45);
      if (under === -Infinity || under < level - 0.45) {
        edge = true;
        break;
      }
      level = under;
      run = step;
    }
    // He keeps a stride back from an edge.
    if (edge) run = Math.max(0, run - 1);
    // A wall: shorten the run until the line is clear.
    for (let tries = 0; tries < 4 && run > 0 && rayBlocked(terrain, [x, z], [x + dx * run, z + dz * run], floor + 0.6, level + 0.6); tries += 1) run = Math.floor(run / 2 / 0.5) * 0.5;
    const score = Math.min(run, 5) * 0.6 + (dx * awayX + dz * awayZ) * 4 + (goalWay ? (dx * goalWay[0] + dz * goalWay[1]) * (refuge ? 6 : 3) : 0);
    if (run >= 0.5 && score > bestScore) {
      bestScore = score;
      best = { to: [x + dx * run, z + dz * run], run, score };
    }
  }
  return best;
}

/**
 * A prisoner who kneels or weeps where he is kept: no fight sends him running or cowering. On his knees (`kneel`: physics.js's scene kneel), his
 * hands to his face (`hands: 'face'`) or held up where he is chained (`hands`: two world points), bowed `lean`; a sob or a wail now and then.
 */
function lookStill(world, aware, mind, fighter) {
  if (fighter.crawling) fighter.crawling = false;
  stand(fighter, mind.facing);
  fighter.walking = false;
  const kneel = mind.kneel;
  if (kneel) {
    let hands = Array.isArray(kneel.hands) ? kneel.hands : null;
    if (kneel.hands === 'face') {
      // Before his face, a hand either side of it.
      const x = fighter.x;
      const yaw = fighter.yaw;
      const ahead = [Math.cos(yaw), -Math.sin(yaw)];
      const side = [Math.sin(yaw), Math.cos(yaw)];
      const head = [x[P.head * 3], x[P.head * 3 + 1], x[P.head * 3 + 2]];
      hands = [-1, 1].map((sign) => [head[0] + ahead[0] * 0.13 + side[0] * 0.06 * sign, head[1] - 0.04, head[2] + ahead[1] * 0.13 + side[1] * 0.06 * sign]);
    }
    // (Chained: held up at the rings, or `chained` though his hands are at his face: his shackles are heard.)
    const chained = Array.isArray(kneel.hands) || Boolean(kneel.chained);
    fighter.kneel = { share: 1, lean: kneel.lean ?? 0.35, ...(hands ? { hands } : {}), ...(chained ? { chained } : {}) };
  }
  const mourn = mind.mourn;
  if (!mourn || fighter.state !== 'up') return;
  if (!mind.nextAt) mind.nextAt = world.time + awBetween(mourn.every, awSteady(fighter.id, 0));
  if (world.time < mind.nextAt) return;
  const n = (mind.beats += 1);
  mind.nextAt = world.time + awBetween(mourn.every, awSteady(fighter.id, n));
  const strength = awSteady(fighter.id, n + 0.5) < mourn.wail ? 0.85 : 0.45;
  soundVoice(world, fighter, 'grief', strength);
  // His chains shaken as he sobs.
  if (fighter.kneel?.chained && world.ear) soundEvent(world, 'mech', { at: particleAt(fighter, P.neck), kind: 'shackles', state: 'open', strength, id: `shackles${fighter.id}` });
}

function lookNeutral(world, aware, mind, fighter) {
  if (mind.kneel || mind.mourn) {
    lookStill(world, aware, mind, fighter);
    return;
  }
  const config = aware.config;
  // What frightens him: a fight near, an aggro enemy in sight, a blow on himself.
  let threat = null;
  const clash = clashNear(aware, world, fighter, config.fleeRadius, 2);
  if (clash) threat = [clash.x, clash.z];
  if (!threat) {
    for (const other of aware.minds) {
      if (!other || other.kind !== 'guard' || other.state !== 'aggro') continue;
      const guard = world.fighters[other.id];
      if (upright(guard) && flatApart(guard, fighter) < config.seeRadius && Math.abs(floorOf(guard) - floorOf(fighter)) < 3 && lineBetween(world, fighter, guard)) {
        threat = [hipX(guard), hipZ(guard)];
        break;
      }
    }
  }
  if (!threat && mind.hurtAt !== undefined && world.time - mind.hurtAt < 2) {
    const foe = world.fighters.find((other) => other.corner !== 'grey' && other.punch?.target === fighter.id);
    if (foe) threat = [hipX(foe), hipZ(foe)];
  }
  if (threat) mind.threatAt = world.time;
  mind.threat = threat ?? mind.threat;
  if (threat && mind.state !== 'flee' && mind.state !== 'cower') {
    mind.fled = { from: [hipX(fighter), hipZ(fighter)], time: world.time };
    setState(world, aware, mind, fighter, 'flee', 'fight near');
  }
  switch (mind.state) {
    case 'flee': return doFlee(world, aware, mind, fighter, threat);
    case 'cower': return doCower(world, aware, mind, fighter);
    case 'idle': return doIdle(world, aware, mind, fighter);
    case 'patrol': return doPatrol(world, aware, mind, fighter);
    case 'return': return doReturn(world, aware, mind, fighter);
    default: return undefined;
  }
}

function doFlee(world, aware, mind, fighter, threat) {
  const config = aware.config;
  const from = threat ?? mind.threat ?? [hipX(fighter) - Math.cos(fighter.yaw), hipZ(fighter) + Math.sin(fighter.yaw)];
  const refuge = mind.refuge ? [mind.refuge[0], mind.refuge.at(-1)] : null;
  // At the refuge, or run far enough, or out of breath: down where he is.
  const gone = Math.hypot(hipX(fighter) - mind.fled.from[0], hipZ(fighter) - mind.fled.from[1]);
  const arrived = refuge && Math.hypot(refuge[0] - hipX(fighter), refuge[1] - hipZ(fighter)) < 1.5;
  const way = arrived ? null : flight(world, fighter, from, { refuge });
  if (arrived || !way || way.run < 1.2 || gone > config.fleeMax || world.time - mind.fled.time > config.fleeSeconds) {
    setState(world, aware, mind, fighter, 'cower', arrived ? 'refuge' : !way || way.run < 1.2 ? 'cornered' : 'far enough');
    fighter.crawling || startCrawl(world, fighter, 'cowers');
    stand(fighter, fighter.yaw);
    return;
  }
  head(fighter, way.to[0], way.to[1], 1, true);
}

function doCower(world, aware, mind, fighter) {
  const config = aware.config;
  if (!fighter.crawling) startCrawl(world, fighter, 'cowers');
  stand(fighter, fighter.yaw);
  const fight = clashNear(aware, world, fighter, config.calmRadius, config.calmSeconds) || aware.minds.some((other) => other && other.kind === 'guard' && other.state === 'aggro' && flatApart(world.fighters[other.id], fighter) < config.calmRadius && !world.fighters[other.id].dormant);
  if (fight) mind.threatAt = world.time;
  if (world.time - (mind.threatAt ?? mind.since) > config.calmSeconds) {
    fighter.crawling = false;
    setState(world, aware, mind, fighter, 'return', 'calm');
  }
}

// ---- Followers -------------------------------------------------------------------------------------------------

/**
 * A prisoner freed: he is an ally from now on (corner 'red'), and follows the player. `id`: his spawn id
 * ('captive') or his fighter id. Returns false if there is no such man or he is not a prisoner.
 * One whose spawn says `follows: false` is let out and no more: he stays a neutral (grey), keeps to his cell and hides from a fight (the
 * player who goes alone: Dunnottar's). True all the same: he is freed.
 */
export function freePrisoner(world, id) {
  const aware = world.stage?.aware;
  if (!aware) return false;
  const fighter = typeof id === 'number' ? world.fighters[id] : world.fighters.find((each) => each.spawn?.id === id);
  const mind = fighter && aware.minds[fighter.id];
  if (!mind || mind.kind !== 'captive') return false;
  if (mind.follows === false) {
    if (mind.freed) return false;
    mind.freed = true;
    world.events.push({ time: world.time, kind: 'freed', fighter: fighter.id, effects: ['is freed'] });
    return true;
  }
  fighter.corner = 'red';
  fighter.spawn.role = 'ally';
  if (fighter.crawling) fighter.crawling = false;
  mind.kind = 'ally';
  mind.freed = true;
  mind.set = false;
  fighter.mayTarget = (other) => mayFight(world, aware, mind, fighter, other);
  setState(world, aware, mind, fighter, 'follow', 'freed');
  world.events.push({ time: world.time, kind: 'freed', fighter: fighter.id, effects: ['is freed'] });
  return true;
}

/** Followers, in order. */
const followers = (world, aware) => aware.minds.filter((mind) => mind && mind.kind === 'ally' && !world.fighters[mind.id].dormant && world.fighters[mind.id].state !== 'out');

/** Whom a follower may fight: aggro enemies, and anyone who is striking at him. */
function mayFight(world, aware, mind, fighter, other) {
  const theirs = aware.minds[other.id];
  // The boss is the player's alone: the freed stay out of that fight (the duel with Lord Vaelen is one to one).
  if (other.spawn?.role === 'boss') return false;
  if (theirs) return theirs.state === 'aggro';
  return other.punch?.target === fighter.id;
}

/** Fight, or stop fighting: aggro enemies near the player or near him bring a follower in. */
function engage(world, aware, mind, fighter, why) {
  if (mind.state === 'aggro') return;
  mind.back = mind.state === 'stayed' ? 'stayed' : 'follow';
  setState(world, aware, mind, fighter, 'aggro', why);
  mind.engagedAt = world.time;
}

function lookAlly(world, aware, mind, fighter) {
  const config = aware.config;
  const player = world.fighters[0];
  if (!fighter.mayTarget) fighter.mayTarget = (other) => mayFight(world, aware, mind, fighter, other);
  // Shut out of a boss room as it was sealed (stage.js seals): he waits where he is, at its door, until it opens.
  if (sealedOut(world, fighter)) {
    if (mind.state === 'aggro') setState(world, aware, mind, fighter, 'follow', 'sealed out');
    stand(fighter, fighter.yaw);
    return;
  }
  // Is there a fight to join?
  let fight = false;
  for (const other of aware.minds) {
    if (!other || other.kind !== 'guard' || other.state !== 'aggro') continue;
    const guard = world.fighters[other.id];
    if (!upright(guard) || guard.spawn.role === 'boss') continue;
    if (flatApart(guard, fighter) < config.allyReach || (mind.state !== 'stayed' && flatApart(guard, player) < config.allyReach)) {
      fight = true;
      break;
    }
  }
  if (mind.state === 'aggro') {
    // Not the whole of a fight: he stays in it a moment past the last foe, then goes back to following.
    if (fight || world.time - mind.engagedAt < 1.5 || fighter.panicked || fighter.crawling || fighter.pain) {
      if (fight) mind.engagedAt = world.time;
      return;
    }
    setState(world, aware, mind, fighter, mind.back ?? 'follow', 'quiet');
  } else if (fight) {
    engage(world, aware, mind, fighter, 'fight');
    return;
  }
  // Past the chapel gate (the stage's `followStopsAt`) he stays.
  const stops = world.stage.def.followStopsAt;
  if (mind.state !== 'stayed' && stops && regionContains(stops, hipX(fighter), hipZ(fighter), floorOf(fighter))) {
    setState(world, aware, mind, fighter, 'stayed', 'the gate');
  }
  if (mind.state === 'stayed') {
    stand(fighter, mind.stayYaw ?? (mind.stayYaw = fighter.yaw));
    return;
  }
  follow(world, aware, mind, fighter);
}

/** Keep 2.5 to 4 m behind the player along his route, a little more for each follower after the first. */
function follow(world, aware, mind, fighter) {
  const config = aware.config.follow;
  const player = world.fighters[0];
  const terrain = world.arena.terrain;
  const rank = followers(world, aware).findIndex((each) => each === mind);
  const behind = config.min + Math.max(0, rank) * config.spacing;
  const apart = flatApart(fighter, player);
  const px = hipX(player);
  const pz = hipZ(player);
  const fx = hipX(fighter);
  const fz = hipZ(fighter);
  const floor = floorOf(fighter);
  const open = walkable(terrain, fx, fz, floor, px, pz, floorOf(player));
  // Near enough with the way clear: he stands, looking at the player.
  if (open && apart < behind + (config.max - config.min) && Math.abs(floorOf(player) - floor) < 1.5) {
    if (apart < behind - 0.6) {
      // Too close: a step back from him, so as not to stand in his way.
      const length = apart || 1;
      head(fighter, fx + ((fx - px) / length) * 1.5, fz + ((fz - pz) / length) * 1.5, 0.5);
    } else stand(fighter, yawToward(px - fx, pz - fz));
    return;
  }
  const route = aware.trail;
  if (!route.length) {
    head(fighter, px, pz, 1, apart > config.runFrom);
    return;
  }
  // The route: the point `behind` back from the player's end of it; he walks to the farthest of the next few points he can walk to.
  const goal = route[route.length - 1].s - behind;
  let nearest = 0;
  let best = Infinity;
  for (let index = 0; index < route.length; index += 1) {
    const distance = Math.hypot(route[index].x - fx, route[index].z - fz) + Math.abs(route[index].y - floor) * 2;
    if (distance < best) {
      best = distance;
      nearest = index;
    }
  }
  let target = Math.min(route.length - 1, nearest + 1);
  for (let index = Math.min(route.length - 1, nearest + 8); index > nearest; index -= 1) {
    if (route[index].s <= goal + 1 && walkable(terrain, fx, fz, floor, route[index].x, route[index].z, route[index].y)) {
      target = index;
      break;
    }
  }
  if (open && route[target].s > goal + 1) target = route.length - 1;
  head(fighter, route[target].x, route[target].z, 1, apart > config.runFrom);
}

/**
 * Put the followers beside the player (a respawn at a rest, a gate passed): each a little behind him, on his floor.
 * Returns how many were moved.
 */
export function gatherFollowers(world) {
  const aware = world.stage?.aware;
  if (!aware) return 0;
  const player = world.fighters[0];
  const list = aware.minds.filter((mind) => mind && mind.kind === 'ally' && world.fighters[mind.id].state !== 'out');
  list.forEach((mind, index) => {
    const fighter = world.fighters[mind.id];
    const way = player.yaw + Math.PI + (index % 2 ? 0.5 : -0.5);
    placeOnFloor(fighter, hipX(player) + Math.cos(way) * (2.5 + index), hipZ(player) - Math.sin(way) * (2.5 + index), floorOf(player), player.yaw);
    fighter.dormant = undefined;
    mind.state = 'follow';
    mind.set = false;
    setState(world, aware, mind, fighter, 'follow', 'gathered');
  });
  return list.length;
}

/**
 * Before the sections swap (stage.js apply): followers near the player go with him into whichever section is
 * now active, so that none is left dormant behind. One who stands where the swap takes the floor away (the
 * ledge he was crossing belongs to a section that is going quiet) is set down on the player's route a few
 * metres behind him, as a comrade who ran to catch up (`catchUp`): he would fall into the sea else.
 */
export function rehomeFollowers(world, ids) {
  const aware = world.stage?.aware;
  if (!aware || !ids.length) return;
  const player = world.fighters[0];
  const def = world.stage.def;
  let moved = 0;
  let after = null;
  for (const mind of aware.minds) {
    if (!mind || mind.kind !== 'ally') continue;
    const fighter = world.fighters[mind.id];
    // (One who has stayed at the gate stays in his section: he sleeps with it, and wakes standing, rather than be woken over a floor that is gone.)
    if (fighter.state === 'out' || mind.state === 'stayed' || ids.includes(fighter.spawn.section)) continue;
    const apart = flatApart(fighter, player);
    if (apart >= aware.config.rehome) continue;
    fighter.spawn.section = ids[0];
    // (The terrain the swap will leave: is there still a floor under his feet?)
    after ??= stageTerrain(def, ids, world.stage.mechanisms);
    const standing = floorAt(after, hipX(fighter), hipZ(fighter), floorOf(fighter) + 0.6) > floorOf(fighter) - 0.8;
    if (standing || apart >= aware.config.catchUp) continue;
    const spot = aware.trail.length ? trailBehind(aware, aware.config.follow.min + moved * aware.config.follow.spacing) : null;
    if (!spot) continue;
    placeOnFloor(fighter, spot.x, spot.z, spot.y, player.yaw);
    mind.go = null;
    moved += 1;
  }
}

/** The point on the player's route `behind` m back from where he is: { x, z, y }. */
function trailBehind(aware, behind) {
  const route = aware.trail;
  const goal = route[route.length - 1].s - behind;
  for (let index = route.length - 1; index >= 0; index -= 1) if (route[index].s <= goal) return route[index];
  return route[0];
}

// ---- Fear: the garrison runs for its rear, not off the field -----------------------------------------------------

/** The point an enemy of a section runs toward when broken: its `rear` if the section has one. */
function rearOf(world, fighter) {
  const section = sectionById(world.stage.def, fighter.spawn?.section);
  return section?.rear ? [section.rear[0], section.rear.at(-1)] : null;
}

/** ai.js rout, in a stage: a broken man runs along walkable ground, away from the nearest foe and toward his section's rear. True while it has him. */
function routed(world, fighter, opponent) {
  if (!fighter.spawn || !opponent) return false;
  const apart = flatApart(fighter, opponent);
  if (apart > 14) {
    fighter.move = 0;
    fighter.running = false;
    fighter.goTo = null;
    return true;
  }
  const way = flight(world, fighter, [hipX(opponent), hipZ(opponent)], { rear: rearOf(world, fighter) });
  // Cornered: he fights from where he is (the fight AI's cover-up).
  if (!way || way.run < 1) return false;
  head(fighter, way.to[0], way.to[1], 1, fighter.stamina > 0.15);
  return true;
}

/** ai.js escapePoint, in a stage: [x, 0, z] a stride away from `opponent` along walkable ground, or null. */
function escapeFrom(world, fighter, opponent) {
  const way = flight(world, fighter, [hipX(opponent), hipZ(opponent)], { rear: rearOf(world, fighter) });
  return way ? [way.to[0], 0, way.to[1]] : null;
}
