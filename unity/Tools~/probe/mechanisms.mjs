// The fights the corpora lack (slice B8): one short seeded fight per mechanism that no ORC or probe fight reaches in its first steps, each
// set up as the source's own tests set it up, from the source's modules (never a hand-made world), and fought by thinking and stepping as
// they are. ORC records them (live/orc.mjs: `mech-<key>`, in its CORPUS) and stepdump dumps them for the stage probes (`mech-<key>`).
//
// - gun: test/gun.test.js's pair (:78, the handgun against the contender, both thinking): the first round lands in the 26th step.
// - cannon: test/artillery.test.js's canister (:62-67, a folangji loaded with canister, its one gunner, a rank of nine ashigaru 15 m out),
//   served, laid and fired by its gunner as the step serves it (artillery.js gunServe), not by hand: fired in the first step, again later.
// - torch: test/torch.test.js's pair (:33-38 held, the Last Night's torch-bearer and the civilian, seed 3), thinking; the torch let fall from
//   the bearer's left hand at DROP_TORCH (physics.js dropOffWeapon, as test/dual.test.js:103 loses a second blade), and fought on.
// - ladder: test/climbing.test.js's wall (:22-49 wallWorld, a 4.5 m wall with one ladder lying at its foot, a dormant defender on the walk,
//   two Ming attackers before it) and its think (toTheWall: to the ladder's post, raised, climbed). The raise is at work from the second step;
//   it takes LADDERS.raiseSeconds (8 s) once both men are at its foot, so the ladder stands at step 643 and is climbed from 689: this fight
//   runs 900 steps (LADDER_STEPS).
// - brush: Qi Jiguang's wolf-brush man (roster mingEliteInfantry, physics/brush.js) against the tōsei gusoku samurai (roster tosei), thinking:
//   the samurai's blade is caught in the brush in the 39th step and held, and again later.
// (A flamethrower burning a man is the census corpus' own, `flame:douse`: ORC records it as corpus-flame-douse.)
//
// A fight is { key, make() -> world, drive(world) } (as probe/corpus.mjs's), its drive calling S.thinkAll and S.step (so ORC's recorder
// sees each think). S: probe/corpus.mjs loadSource(), with `S.mech` from mechanismModules() (imported after the probe hooks).

const DT = 1 / 60;

/** How long each fight is fought (steps): every mechanism is at work before step 600. */
export const MECHANISM_STEPS = 600;

/** The ladder's fight: raised by step 643 (8 s of raising once its two men are at its foot), climbed from 689, and on to the walk. */
export const LADDER_STEPS = 900;

/** The step at whose start the torch-bearer lets his torch fall: 5 s of it held and alight, 5 s of it lying. */
export const DROP_TORCH = 300;

/** The modules a mechanism fight needs beyond probe/corpus.mjs's source (imported here, after the probe hooks are registered). */
export async function mechanismModules() {
  return {
    ladders: await import('../../../src/physics/ladders.js'),
    fieldworks: await import('../../../src/physics/fieldworks.js'),
    walls: await import('../../../src/story/ground/walls.js'),
  };
}

/** Steps of think then step, `steps` of them (on past a winner, as the page runs on). */
function stepOn(S, world, steps) {
  for (let index = 0; index < steps; index += 1) {
    S.thinkAll(world, DT);
    S.step(world, DT);
  }
}

/** The fights: { key, make, drive }; `only`, the one of that key. */
export function mechanisms(S, only = null) {
  if (!S.mech) throw new Error('mechanisms: S.mech is not set (mechanismModules())');
  const { ladders, fieldworks, walls } = S.mech;
  const { PRESETS } = S.body;
  const fights = [];
  // test/gun.test.js:78: the handgun and the contender as createWorld takes them; both think.
  fights.push({
    key: 'gun',
    make: () => S.createWorld([{ ...PRESETS.handgun }, { ...PRESETS.contender }], { seed: 1 }),
    drive: (world) => stepOn(S, world, MECHANISM_STEPS),
  });
  // test/artillery.test.js:62-67: a folangji at x = -12 loaded with canister, one Ming gunner at it, nine ashigaru in a rank across the line
  // 15 m out; the gun served, laid on its mark and fired by its gunner (artillery.js gunServe, gunPickMark), the men thinking.
  fights.push({
    key: 'cannon',
    make: () => {
      const random = S.seededRandom(4);
      const men = [{ inputs: S.cast.mingSoldier(random, 'dao', 'brigandine'), corner: 'red' }];
      for (let k = 0; k < 9; k += 1) men.push({ inputs: S.cast.sengokuWarrior(random, { tint: {} }, 'yari', 'ashigaru'), corner: 'blue' });
      const world = S.createWorld(men, { seed: 4, arena: { halfX: 40, halfZ: 12 }, artillery: [{ kind: 'folangji', at: [-12, 0], facing: [1, 0], crew: [0], load: 'canister' }] });
      S.placeFighter(world.fighters[0], -13, 0);
      for (let k = 0; k < 9; k += 1) S.placeFighter(world.fighters[1 + k], 3, (k - 4) * 0.8);
      return world;
    },
    drive: (world) => stepOn(S, world, MECHANISM_STEPS),
  });
  // test/torch.test.js:33-38: the torch-bearer (his torch lit in his left hand: createWorld kindles it) and the civilian, seed 3, thinking;
  // at DROP_TORCH the torch let fall (test/dual.test.js:103's push), then on.
  fights.push({
    key: 'torch',
    make: () => S.createWorld([S.levels.levelPreset('torchSamurai'), S.levels.levelPreset('pyFather')], { seed: 3 }),
    drive: (world) => {
      for (let index = 0; index < MECHANISM_STEPS; index += 1) {
        if (index === DROP_TORCH) S.dropOffWeapon(world, world.fighters[0], 'disarmed', [0, 1, 1]);
        S.thinkAll(world, DT);
        S.step(world, DT);
      }
    },
  });
  // test/climbing.test.js:22-49 wallWorld({ attackers: 2 }) and toTheWall, fought as its test fights it (advance 0.05 s at a time).
  fights.push({
    key: 'ladder',
    make: () => {
      const { works, walk } = walls.wallWorks({ x: 1, z: [-9, 9], height: 4.5, ladders: [0] });
      const random = S.seededRandom(3);
      const attackers = 2;
      const men = [{ inputs: S.cast.sengokuWarrior(random, { tint: {} }, 'yari', 'ashigaru'), corner: 'blue' }];
      for (let k = 0; k < attackers; k += 1) men.push({ inputs: S.cast.mingSoldier(random, 'dao'), corner: 'red' });
      const world = S.createWorld(men, { seed: 3, arena: { halfX: 15, halfZ: 9, works } });
      const at = (fighter, x, z) => S.placeOnFloor(fighter, x, z, fieldworks.reliefAt(fieldworks.worksOf(world.arena), x, z), fighter.yaw);
      at(world.fighters[0], walk[0] + 2, 6);
      world.fighters[0].dormant = true;
      for (let k = 0; k < attackers; k += 1) at(world.fighters[1 + k], -3 - 1.5 * k, 0.3 * k);
      return world;
    },
    drive: (world) => {
      const toTheWall = (current) => {
        const enemy = current.fighters[0];
        for (const man of current.fighters.slice(1)) {
          if (man.climbing || (man.ladderPost && ladders.raiseLadder(current, man)) || ladders.ladderApproach(current, man, enemy)) continue;
          man.goTo = [4, 0, 0];
          man.move = 1;
        }
      };
      for (let index = 0; index < LADDER_STEPS / 3; index += 1) S.advance(world, 0.05, toTheWall);
    },
  });
  // The wolf-brush man (roster.js mingEliteInfantry) against a swordsman, as the oracle pairs two roster men (tools/simcases.js duel).
  fights.push({
    key: 'brush',
    make: () => S.cases.duel('mingEliteInfantry', 'tosei', 1),
    drive: (world) => stepOn(S, world, MECHANISM_STEPS),
  });
  return only ? fights.filter((fight) => fight.key === only) : fights;
}
