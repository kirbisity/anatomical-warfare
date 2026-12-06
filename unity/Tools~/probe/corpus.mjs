// The fights the census and the step dumps run: the oracle corpus' setups (tools/oracle.js MATRIX, PAIRS, STAFF_SMASH, BATTLES and
// runJob :124-195, one seed each), the source's own snapshot cases (tools/snapshot.js: the 2v2, custom100), every level of
// scenarios.js as scenarioWorld builds it, and an animal against a robot (E1). Every setup is the
// source's own (tools/simcases.js); the drivers are runJob's, copied so the world stays in hand. The source is imported only
// after the probe hooks are registered (dynamic imports), so the modules are the hooked ones.
//
// E4a widened it to every fight and situation the physics slices meet, each set up as the source sets it up (its own tools and tests):
// - every story battle (story/battles, as tools/storynorth.js and test/walkfield.test.js make one: storyNorthLife, storyBattleWorld), long
//   enough for the siege ladders of Pyongyang and Ulsan to be raised, climbed and thrown down;
// - every roster warrior (roster.js WARRIORS) against himself, every body.js preset the roster does not list, and every preset that can
//   ride (horses.js canRide) mounted against a yari footman, as test/mounted.test.js sets riders: nets, whips, thrown weapons, flame, belt
//   pistols, robot dogs and their turrets, grappling and shooting in, dive rolls, brush, couched lances;
// - two riders meeting (test/mounted.test.js 'two alike on horseback': knight and Saladin, seed 21);
// - a gun firing down a file (test/artillery.test.js file(5)), a flamethrower's jet (test/flame.test.js douse) and a torch carried lit
//   (test/torch.test.js);
// - every level-mode stage (levelmode/stages.js) as main.js makes it (createLevelWorld) and played as sim.js plays it (stepSim, the AI
//   playing the man: a trailer's autopilot), and a played duel (test/simreplay.test.js playedDuel): the stage, the man played, the view;
// - three of the source's tests' situations no fight above reaches: a man sickened by a stench (test/afflictions.test.js), a belt
//   pistol drawn and fired (test/beltpistol.test.js), a robot dog's leg cut off (test/robodogs.test.js); the first and last heard
//   (`world.ear`, as the audio engine sets it), so the sound log runs;
// - the scenario levels fought 1800 steps, not 300 (BATTLE_STEPS: pride's shoot from step 605, a dive roll, jumps).
// A fight is { key, make() -> world, drive(world) }; each runs in a process of its own in the census (gen-shape.mjs), as the oracle forks one
// per fight.

export async function loadSource() {
  const physics = await import('../../../src/physics.js');
  const ai = await import('../../../src/ai.js');
  const cases = await import('../../../tools/simcases.js');
  const tableduel = await import('../../../src/tableduel.js');
  const snapshot = await import('../../../src/simsnapshot.js');
  const sim = await import('../../../src/sim.js');
  const oracle = await import('../../../tools/oracle.js');
  const scenarios = await import('../../../src/scenarios.js');
  return {
    ...physics, thinkAll: ai.thinkAll, cases, TABLE_DUEL: tableduel.TABLE_DUEL, snapshotWorld: snapshot.snapshotWorld, restoreWorld: snapshot.restoreWorld, worldHash: sim.worldHash, oracle,
    SCENARIOS: scenarios.SCENARIOS, scenarioWorld: scenarios.scenarioWorld,
    // E4a: the setups of the widened corpus.
    sim,
    body: await import('../../../src/body.js'),
    roster: await import('../../../src/roster.js'),
    horses: await import('../../../src/horses.js'),
    cast: await import('../../../src/cast.js'),
    control: await import('../../../src/control.js'),
    flame: await import('../../../src/physics/flame.js'),
    mounted: await import('../../../src/physics/mounted.js'),
    story: { ...(await import('../../../src/story/battles/index.js')), ...(await import('../../../src/story/runner.js')), ...(await import('../../../tools/storynorth.js')) },
    levels: { ...(await import('../../../src/levelmode/level.js')), ...(await import('../../../src/levelmode/presets.js')), ...(await import('../../../src/levelmode/stages.js')), night: await import('../../../src/levelmode/stages/pyongyang-night.js') },
  };
}

const DT = 1 / 60;

/** tools/oracle.js:131-133 fightOut: whole seconds of advance with the think, until a winner. */
function fightOut(S, world, seconds) {
  for (let second = 0; second < seconds && !S.boutWinner(world); second += 1) S.advance(world, 1, (current, dt) => S.thinkAll(current, dt));
}

/** Steps of think then step (tools/snapshot.js fight, tools/oracle.js battle loop :184-190), `steps` of them or to a winner. */
function stepOut(S, world, steps) {
  for (let index = 0; index < steps && !S.boutWinner(world); index += 1) {
    S.thinkAll(world, DT);
    S.step(world, DT);
  }
}

/** Steps of think then step, `steps` of them, on past a winner (as the page goes on running a fight that is over). */
function stepOn(S, world, steps) {
  for (let index = 0; index < steps; index += 1) {
    S.thinkAll(world, DT);
    S.step(world, DT);
  }
}

/**
 * `steps` of sim.js stepSim with the man `player` played by the AI (a trailer's autopilot; the stick and walk mode's keys at rest, its camera
 * overhead: sim.js walkAbout then keeps his own facing), as main.js steps a bout.
 */
function played(S, world, steps, player = 0) {
  const orders = S.control.newOrders();
  for (let index = 0; index < steps; index += 1) {
    const command = S.sim.newCommand();
    command.player = player;
    command.autopilot = true;
    command.stick = { keys: [], axes: { ahead: [1, 0], right: [0, 1] }, running: false, throttle: 0 };
    command.walk = { keys: [], look: [0, 0], running: false };
    S.sim.stepSim(world, command, orders);
  }
}

/**
 * How long a scenario level, a story battle and a level-mode stage are fought (steps; 30 s): what lives later than the first 300 steps
 * (E1's length) shows by then (pride's shoot in flight at steps 605-617 and its clinch and pin; Sekigahara's dive roll at 1440; the
 * Akō rōnin's jumps at 836; Ulsan's ladders raised at 688, climbed at 722, thrown down at 891, climbed over at 1451). Pyongyang's
 * ladders go up only at 9489 (the same kinds as Ulsan's).
 */
const BATTLE_STEPS = 1800;

/**
 * The corpus: { key, make() -> world, drive(world) }, as the oracle fights them. `only`: just the fight of that key (a key of the whole
 * list), built without running any source code first: a process that runs one fight starts as a fresh one would.
 */
export function corpus(S, only = null) {
  const { MATRIX, PAIRS, STAFF_SMASH, BATTLES } = S.oracle;
  const fights = [];
  const seed = 1;
  for (const weapon of MATRIX.weapons) {
    for (const armour of MATRIX.armours) {
      const mine = { style: weapon, outfit: armour };
      const theirs = { style: MATRIX.foe, outfit: armour };
      fights.push({ key: `matrix:${weapon}:${armour}`, make: () => S.cases.kitDuel(mine, theirs, seed, MATRIX.body), drive: (world) => fightOut(S, world, MATRIX.seconds) });
    }
  }
  for (const [a, b] of PAIRS) fights.push({ key: `pair:${a}:${b}`, make: () => S.cases.duel(a, b, seed), drive: (world) => fightOut(S, world, 90) });
  for (const gap of STAFF_SMASH.gaps) {
    for (const parrying of STAFF_SMASH.parrying) {
      fights.push({
        key: `staff:${gap}:${parrying}`,
        make: () => S.cases.duel(STAFF_SMASH.monk, STAFF_SMASH.knight, seed),
        drive: (world) => {
          // tools/oracle.js:156-165, as test/staffflex.test.js sets it.
          const [monk, knight] = world.fighters;
          S.placeFighter(monk, -gap / 2, 0);
          S.placeFighter(knight, gap / 2, 0);
          const think = (current, dt) => { if (parrying) S.thinkAll(current, dt, new Set([monk.id])); };
          S.advance(world, 0.3, think);
          monk.cooldown = 9;
          if (!parrying) knight.cooldown = 9;
          S.throwPunch(world, monk, 'staffSmash', 'head');
          S.advance(world, STAFF_SMASH.seconds, think);
        },
      });
    }
  }
  fights.push({ key: 'team:2v2', make: () => S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7), drive: (world) => stepOut(S, world, 1200) });
  fights.push({ key: 'custom:100', make: () => S.cases.custom(100, 7), drive: (world) => stepOut(S, world, 600) });
  for (const spec of BATTLES) {
    fights.push({
      key: `battle:${spec.key}`,
      table: spec.table,
      make: () => S.cases.scaledBattle(spec.battle, spec.men, seed),
      drive: (world) => stepOut(S, world, Math.round(spec.seconds * 60)),
    });
  }
  // E1: every level as the source builds it (scenarios.js scenarioWorld, seed 1: a battle's cast at full size, a duel level's two
  // fighters), 300 steps (5 s: the armies set up, the first shots and the first contacts); and fixed builds (body.inputs.build:
  // an animal and a robot, roster.js), fought as a pair. (E4a: BATTLE_STEPS.)
  for (const key of Object.keys(S.SCENARIOS)) fights.push({ key: `scenario:${key}`, make: () => S.scenarioWorld(key, seed), drive: (world) => stepOut(S, world, BATTLE_STEPS) });
  fights.push({ key: 'pair:gorilla:humanoid', make: () => S.cases.duel('gorilla', 'humanoid', seed), drive: (world) => fightOut(S, world, 30) });

  // ---- E4a ----
  const { PRESETS } = S.body;
  const preset = (key, extra = {}) => ({ ...structuredClone(PRESETS[key]), ...extra });
  const story = S.story;
  for (const id of Object.keys(story.STORY_BATTLES)) {
    fights.push({
      key: `story:${id}`,
      make: () => {
        const battle = story.STORY_BATTLES[id];
        const life = story.storyNorthLife(battle, { rank: 'soldier', place: 'front' });
        return story.storyBattleWorld(battle.setup(life, seed), life);
      },
      drive: (world) => stepOn(S, world, BATTLE_STEPS),
    });
  }
  for (const warrior of S.roster.WARRIORS) fights.push({ key: `mirror:${warrior.key}`, make: () => S.cases.duel(warrior.key, warrior.key, seed), drive: (world) => stepOn(S, world, 900) });
  const listed = new Set(S.roster.WARRIORS.map((warrior) => warrior.key));
  for (const key of Object.keys(PRESETS)) {
    if (listed.has(key)) continue;
    fights.push({ key: `preset:${key}`, make: () => S.createWorld([{ inputs: preset(key), corner: 'red' }, { inputs: preset(key), corner: 'blue' }], { seed }), drive: (world) => stepOn(S, world, 900) });
  }
  // test/mounted.test.js:15-18: FIELD, a rider `{ ...PRESETS[key], mounted: true }`, a footman PRESETS[key].
  const FIELD = { halfX: 30, halfZ: 20 };
  for (const key of Object.keys(PRESETS)) {
    // (canRide reads his kit, warming the outfits memos: asked only for the whole list, never in a process that runs one fight.)
    if (!only && !S.horses.canRide(PRESETS[key]) && !PRESETS[key].mounted) continue;
    fights.push({ key: `ride:${key}`, make: () => S.createWorld([{ inputs: preset(key, { mounted: true }), corner: 'red' }, { inputs: preset('yari'), corner: 'blue' }], { seed, arena: FIELD }), drive: (world) => stepOn(S, world, 900) });
  }
  fights.push({ key: 'riders:knight:saladin', make: () => S.createWorld([{ inputs: preset('knight', { mounted: true }), corner: 'red' }, { inputs: preset('saladin', { mounted: true }), corner: 'blue' }], { seed: 21, arena: FIELD }), drive: (world) => stepOn(S, world, 1200) });
  // test/artillery.test.js:19-29 file(5): two Ming gunners at a folangji, five ashigaru in a file before it; fought (the gun served and laid by its crew).
  fights.push({
    key: 'artillery:file',
    make: () => {
      const random = S.seededRandom(seed);
      const men = [{ inputs: S.cast.mingSoldier(random, 'dao', 'brigandine'), corner: 'red' }, { inputs: S.cast.mingSoldier(random, 'dao', 'brigandine'), corner: 'red' }];
      for (let k = 0; k < 5; k += 1) men.push({ inputs: S.cast.sengokuWarrior(random, { tint: {} }, 'yari', 'ashigaru'), corner: 'blue' });
      const world = S.createWorld(men, { seed, arena: { halfX: 40, halfZ: 12 }, artillery: [{ kind: 'folangji', at: [-12, 0], facing: [1, 0], crew: [0, 1], load: 'ball' }] });
      S.placeFighter(world.fighters[0], -13, -0.8);
      S.placeFighter(world.fighters[1], -13, 0.8);
      for (let k = 0; k < 5; k += 1) S.placeFighter(world.fighters[2 + k], k * 1.2, 0);
      return world;
    },
    drive: (world) => stepOn(S, world, 900),
  });
  // test/flame.test.js:38-55 douse('swordShield'): a flamethrower 6 m from a man, his valve held open at him 0.6 s, the fire stepped 4 s.
  fights.push({
    key: 'flame:douse',
    make: () => {
      const world = S.createWorld([
        { inputs: S.flame.withTanks({ ...preset('rifle'), style: 'flamethrower' }), corner: 'red' },
        { inputs: preset('swordShield'), corner: 'blue' },
      ], { seed: 3, arena: { halfX: 20, halfZ: 20 } });
      S.placeFighter(world.fighters[0], -3, 0);
      S.placeFighter(world.fighters[1], 3, 0);
      world.fighters[0].aimAt = world.fighters[1].id;
      return world;
    },
    drive: (world) => {
      const [shooter] = world.fighters;
      for (let t = 0; t < 4; t += DT) {
        if (t < 0.6) S.flame.flamePulse(world, shooter, shooter.weapon);
        S.step(world, DT);
      }
    },
  });
  // Level mode (main.js:5180 createLevelWorld; the night of Pyongyang with its own cast, test/pyongyangnight.test.js:127), played.
  const levels = S.levels;
  for (const key of Object.keys(levels.STAGES)) {
    const hero = key === 'pyongyangNight' ? levels.night.NIGHT_CAST.father : 'forger';
    fights.push({ key: `level:${key}`, make: () => levels.createLevelWorld(levels.STAGES[key], levels.levelPreset(hero), { seed: levels.STAGES[key].seed ?? seed }), drive: (world) => played(S, world, BATTLE_STEPS) });
  }
  // test/torch.test.js:33-38 held: the Last Night's torch-bearer and the civilian (createWorld lights the torches: world.flame.torches),
  // fought.
  fights.push({ key: 'torch:pyFather', make: () => S.createWorld([levels.levelPreset('torchSamurai'), levels.levelPreset('pyFather')], { seed: 3 }), drive: (world) => stepOn(S, world, 900) });
  // The listener: `world.ear = { x, y, z, radius }`, which the audio engine sets each frame (audio/log.js:9, simworker.js:41) and the
  // source's tests set (test/afflictions.test.js:29). Under it the sound log runs (audio/log.js) and the world holds what it heard.
  const EAR = () => ({ x: 0, y: 1.6, z: 0, radius: 200 });
  // test/afflictions.test.js:27-45 sickened: a man breathing a stench (`stench`, `steeped`, as levelmode/level.js:254 sets them each
  // step), heard; 10 s in it, 10 s clear of it: his nausea, a gag.
  fights.push({
    key: 'nausea:unskilled',
    make: () => {
      const world = S.createWorld([{ inputs: preset('unskilled'), corner: 'red' }], { seed: 3 });
      world.ear = EAR();
      return world;
    },
    drive: (world) => {
      const [man] = world.fighters;
      for (let index = 0; index < 1200; index += 1) {
        man.stench = index < 600 ? 1 : 0;
        man.steeped = index < 600 ? 0.5 : 0;
        S.thinkAll(world, DT);
        S.step(world, DT);
      }
    },
  });
  // test/beltpistol.test.js:76-80 closeOn(knight): a Kirbisity beta with his wheellock at the belt, 4 m from a plate knight, both thinking:
  // he draws, fires once and lets it fall.
  fights.push({
    key: 'pistol:beta:knight',
    make: () => {
      const beta = { ...S.cast.orderMan(S.seededRandom(seed), 'beta', 'warhammer'), pistol: 'wheellockPistol' };
      const world = S.createWorld([{ inputs: beta, corner: 'red' }, { inputs: preset('knight'), corner: 'blue' }], { seed, arena: { halfX: 40, halfZ: 40 } });
      S.placeFighter(world.fighters[0], 0, 0);
      S.placeFighter(world.fighters[1], 4, 0);
      return world;
    },
    drive: (world) => stepOn(S, world, 600),
  });
  // test/robodogs.test.js:15-21, :42-55: a Vision 60 robot dog and a man, heard; a cut through its left foreleg (harmHorse, as the test
  // strikes it) after 1 s: the leg off (horse.severed, severedDebris), the dog down; fought on.
  fights.push({
    key: 'dog:legSevered',
    make: () => {
      const world = S.createWorld([{ inputs: preset('dogVision60'), corner: 'red' }, { inputs: preset('street'), corner: 'blue' }], { seed, arena: { halfX: 40, halfZ: 40 } });
      world.ear = EAR();
      return world;
    },
    drive: (world) => {
      const horse = world.fighters[0].mount;
      for (let index = 0; index < 600; index += 1) {
        if (index === 60) {
          const event = { time: world.time, kind: 'horseHit', normal: [0, 0, 1], effects: [] };
          S.mounted.harmHorse(world, horse, horse.capsules.find((capsule) => capsule.key === 'lFore'), { blunt: 0, cut: horse.spec.harm.legSever * 1.2, pierce: 0 }, event);
        }
        S.thinkAll(world, DT);
        S.step(world, DT);
      }
    },
  });
  // test/simreplay.test.js:20-52 playedDuel(600): a duel played by a script (the stick, blows, a parry, walk mode), as the page plays one.
  fights.push({
    key: 'played:duel',
    make: () => {
      const inputsOf = (key) => structuredClone(S.roster.WARRIORS.find((warrior) => warrior.key === key).inputs);
      return S.sim.createSim({ mode: 'sandbox', scenario: null, muster: null, entries: [{ inputs: inputsOf('plate'), corner: 'red' }, { inputs: inputsOf('tosei'), corner: 'blue' }], seed: 11, place: 'meadow', general: null });
    },
    drive: (world) => {
      let orders = S.control.newOrders();
      for (let index = 0; index < 600; index += 1) {
        if (index === 60) S.sim.applyAction(world, { kind: 'swing', fighter: 0, move: 'jab', zone: 'head' }, orders);
        if (index === 140) S.sim.applyAction(world, { kind: 'perform', fighter: 0, move: 'parry' }, orders);
        if (index === 200) S.sim.applyAction(world, { kind: 'walking', fighter: 0, on: true }, orders);
        if (index === 260) S.sim.applyAction(world, { kind: 'walking', fighter: 0, on: false }, orders);
        if (index === 300) orders.guard = true;
        if (index === 330) orders.guard = false;
        if (index === 400) orders = S.control.newOrders();
        const command = S.sim.newCommand();
        command.mode = 'sandbox';
        command.player = 0;
        const turn = index / 90;
        command.view = { eye: [Math.cos(turn) * 4, Math.sin(turn) * 4], ahead: [-Math.cos(turn), -Math.sin(turn)], half: 0.6 };
        command.stick = { keys: index % 120 < 50 ? ['w'] : index % 120 < 70 ? ['a', 'w'] : [], axes: { ahead: [1, 0], right: [0, 1] }, running: false, throttle: 0 };
        command.walk = { keys: index % 50 < 30 ? ['w'] : [], look: [1, 0.2], running: false };
        S.sim.stepSim(world, command, orders);
      }
    },
  });
  return only ? fights.filter((fight) => fight.key === only) : fights;
}

/** Runs one fight with TABLE_DUEL.enabled as the oracle sets it (:132, :179), restoring it after. */
export function runFight(S, fight, onWorld) {
  S.TABLE_DUEL.enabled = Boolean(fight.table);
  try {
    const world = fight.make();
    if (onWorld) onWorld(world);
    fight.drive(world);
    return world;
  } finally {
    S.TABLE_DUEL.enabled = false;
  }
}
