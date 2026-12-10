// ORACLE-2 (slice O2-4a): the x1 job set, fought by ledger.mjs as its own set (`--set x1`), one fresh process a job, in the ledger's schema.
// The 1,056 (tools/oracle.js) hold no horse, no gun or bow, no flame, no leap and no checked kick (REACH.md), and none of FIX-1's Q2, Q3, Q5
// or FIX-2's Q7, Q8a is reached by them. These jobs are made to reach them: each set up as the source's own tests or tools set it up, from the
// source's modules (never a hand-made world), and fought by the source's think and step.
//
// Two kinds of job:
//   pair    { type: 'pair', a, b, seed, set: 'x1' }  two roster men (tools/simcases.js duel), fought as tools/oracle.js fights a pair (90 s,
//           a whole second at a time, the men's corners by the seed's parity): the C# makes them from the roster, as it makes the 1,056's.
//   x1      { type: 'x1', cell, seed, set: 'x1' }    a set piece (CELLS below): its world made by one createWorld call, then its drive.
//           The C# makes the world from that call's recorded arguments (unity/oracle2/x1-world0/<cell>/<seed>/args-0.json and argsrec-0.json,
//           written by `ledger.mjs --set x1 --world0`: the inputs, arena and rules with the table objects among them, World0Args reads them)
//           and drives it with its own copy of the drive (Tests/Oracle/OracleX1.cs).
// id: a pair's as the 1,056's (pair/<a>/<b>/<seed>), a set piece's `<cell>/<seed>`.
//
// A drive is given `ctx`: ctx.createWorld(entries, options) (the source's, its arguments kept for --world0), ctx.note(name, value) (a number
// the drive reads that is not among createWorld's arguments, kept for the C# with them), ctx.begin(world) (the ledger's
// watch armed: world 0's hash), ctx.advance(seconds, think) (ledger.mjs `stepped`: one `advance` of the source, `think` (or none) called
// before each step and the step watched; false once a dense pass has its advance: the drive returns then). Every set piece's record (`out`)
// is tools/oracle.js readBout from fighters[0]'s side against fighters[1], as a pair's is from its first-named man's.
//
// The rows (Must reach, counted by reach.mjs and probe/counts.mjs):
//   kick/checked                          Q2 (D44): kickRebound on a check (physics.js:9286, :9415)
//   pair/muayThai/plate, knee/kits, kick/plate   Q2: kickRebound on rigid armour, a shin past its fracture load
//   knee/kits (pair/murmillo/thraex, pair/doppelsoeldner/murmillo: no knee)   Q3 (D45): a knee with a rebound share above 0 by one of the 14 kit kinds (:9405)
//   pair/jaguar/plate, pair/jaguar/hoplomachus, pair/eagle/plate   Q5 (D46): chip at :10703 or :11003 (an obsidian blade on plate, a shield)
//   works/*-jump (works/agincourt-pair, cerignola-ditch, nagashino-pair: no jump, so no floorBelow)   Q7: floorBelow on fieldworks with a foot at |x| above 1 m (:4765)
//   riders/abreast                        Q8a: friendlyAvoid's in-the-path test (mounted.js:2239)
//   mech/gun, mech/cannon, mech/torch, mech/ladder, mech/flame-douse, pair/mingEliteInfantry/tosei (B8's brush)   probe/mechanisms.mjs
//   riders/knight-saladin, shot/footBow-footSpear, jump/knight   a horse; a shot; a landing

export const SET = 'x1';

const FIELD = { halfX: 30, halfZ: 20 };

/** The roster pairs of x1 and their seeds (each fought as a 1,056 pair is). */
export const X1_PAIRS = [
  { a: 'muayThai', b: 'plate', seeds: 32 },
  { a: 'murmillo', b: 'thraex', seeds: 32 },
  { a: 'doppelsoeldner', b: 'murmillo', seeds: 32 },
  { a: 'jaguar', b: 'plate', seeds: 32 },
  { a: 'jaguar', b: 'hoplomachus', seeds: 32 },
  { a: 'eagle', b: 'plate', seeds: 32 },
  { a: 'mingEliteInfantry', b: 'tosei', seeds: 8 },
];

/**
 * knee/kits's kits by seed: of the eight tried (thraex, murmillo, landsknecht, knight, samurai, footman, hoplomachus, commoner, 4 seeds
 * each), the two whose thigh at the knee end is guarded otherwise than the shank's top (q3.kneeDiffers: hoplomachus 2 of 2 knees' jobs,
 * landsknecht 1 of 1; the rest 0 of 8), the hoplomachus a gladiator.
 */
const KNEE_KITS = ['hoplomachus', 'landsknecht'];

/** Two roster men's entries (tools/simcases.js duel's: a clone of each one's inputs, red then blue). */
const rosterPair = (S, red, blue) => [{ inputs: structuredClone(S.cases.WARRIOR.get(red)), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get(blue)), corner: 'blue' }];
const preset = (S, key, extra = {}) => ({ ...structuredClone(S.body.PRESETS[key]), ...extra });
/** Whole seconds of the source's thinkAll, to `seconds` or a winner (tools/oracle.js fightOut); false if a dense pass stopped it. */
const fightOut = (S, world, ctx, seconds) => {
  for (let second = 0; second < seconds && !S.boutWinner(world); second += 1) if (!ctx.advance(1, (current, dt) => S.thinkAll(current, dt))) return false;
  return true;
};
/** Whole seconds of thinkAll, on past a winner (the mechanism fights' stepOn, a second at a time). */
const thinkOn = (S, ctx, seconds) => {
  for (let second = 0; second < seconds; second += 1) if (!ctx.advance(1, (current, dt) => S.thinkAll(current, dt))) return false;
  return true;
};
/** A man stood on the works' relief at (x, z) (probe/mechanisms.mjs ladder's `at`). */
const onWorks = (S, world, fighter, x, z) => S.placeOnFloor(fighter, x, z, S.fieldworks.reliefAt(S.fieldworks.worksOf(world.arena), x, z), fighter.yaw);

/**
 * The set pieces: { cell, seeds, seconds (the readings' limit), drive(S, seed, ctx) }. `drive` makes the world (ctx.createWorld), arms the
 * watch (ctx.begin) and fights it; it returns false if a dense pass stopped it.
 */
export const CELLS = [
  {
    // test/styles.test.js:87-97 lowKickInto(true): the contender (Muay Thai) and the light man 0.9 m apart, 0.6 s settled, the light man
    // checks, the contender's low kick at the legs, 0.8 s watched; no think (the test's advance has none). (The light man's inputs a
    // copy of PRESETS.light, not the table object itself: as the table object the C# codec refuses the record, its PRESETS.light not
    // the one the JS hands createWorld: findings/o2-4a.md.)
    cell: 'kick/checked', seeds: 32, seconds: 1.4,
    drive: (S, seed, ctx) => {
      const world = ctx.createWorld([{ ...S.body.PRESETS.contender, style: 'muayThai' }, preset(S, 'light')], { seed });
      S.placeFighter(world.fighters[0], -0.45);
      S.placeFighter(world.fighters[1], 0.45);
      ctx.begin(world);
      if (!ctx.advance(0.6, null)) return false;
      const [kicker, target] = world.fighters;
      S.perform(world, target, 'check');
      S.throwPunch(world, kicker, 'lowKick', 'legs');
      return ctx.advance(0.8, null);
    },
  },
  // Q7: two roster men on a works level's floor (scenarios.js battleOf(level).arena: its works), stood on the relief away from x = 0 and
  // fought. Agincourt's mud lies level over the field (its floor at x is the centre line's but at the field's ends): reach only; Cerignola's
  // ditch (x 2 to 3.5) and bank (x 5 to 6) lie between the two; Nagashino's stream is at |x| under 1.5 and the men stand clear of it.
  ...[
    { cell: 'works/agincourt-pair', level: 'agincourt', red: [-8, 0], blue: [-6, 0] },
    { cell: 'works/cerignola-ditch', level: 'cerignola', red: [-0.5, 0], blue: [4.5, 0] },
    { cell: 'works/nagashino-pair', level: 'nagashino', red: [-8, 0], blue: [-6, 0] },
  ].map(({ cell, level, red, blue }) => ({
    cell, seeds: 16, seconds: 60,
    drive: (S, seed, ctx) => {
      const world = ctx.createWorld(rosterPair(S, 'plate', 'doppelsoeldner'), { seed, arena: S.scenarios.battleOf(level).arena });
      onWorks(S, world, world.fighters[0], ...red);
      onWorks(S, world, world.fighters[1], ...blue);
      ctx.begin(world);
      return fightOut(S, world, ctx, 60);
    },
  })),
  // Q7: floorBelow is read only in a jump (physics.js:4846-4972: a jump's flight and landing), and the works fights above throw none; so
  // tools/jump.js's standing jump (as jump/knight below) on each works level, the jumper stood on the relief at an x the seed sets (Cerignola:
  // across its ditch, x 2 to 3.5, and bank, x 5 to 6), the other man 12 m off.
  ...[
    { cell: 'works/agincourt-jump', level: 'agincourt', x: (seed) => -8 - 0.5 * seed },
    { cell: 'works/cerignola-jump', level: 'cerignola', x: (seed) => 1.4 + 0.6 * seed },
    { cell: 'works/nagashino-jump', level: 'nagashino', x: (seed) => -3 - 0.5 * seed },
  ].map(({ cell, level, x }) => ({
    cell, seeds: 8, seconds: 4,
    drive: (S, seed, ctx) => {
      const world = ctx.createWorld([{ inputs: S.body.normaliseInputs(preset(S, 'knight')), corner: 'red' }, { inputs: S.body.normaliseInputs(preset(S, 'light')), corner: 'blue' }], { seed, arena: S.scenarios.battleOf(level).arena });
      const me = world.fighters[0];
      me.player = true;
      const at = x(seed);
      ctx.note('x', at);
      onWorks(S, world, me, at, 0);
      onWorks(S, world, world.fighters[1], at > 0 ? at - 12 : at + 12, 6);
      ctx.begin(world);
      if (!ctx.advance(1.5, null)) return false;
      S.startJump(world, me);
      return ctx.advance(2.5, null);
    },
  })),
  {
    // Q3 (and Q2): the roster pairs throw no knee (only the muayThai and staff styles have one), so a Muay Thai man (the matrix's body,
    // tools/simcases.js kitted) in a kit of legs harness, the seed's of KNEE_KITS (the gladiators', the landsknecht's, ...), against the
    // matrix's long sword in plate: his knees and kicks meet rigid armour. Fought as a matrix cell is (60 s, to a winner).
    cell: 'knee/kits', seeds: 32, seconds: 60,
    drive: (S, seed, ctx) => {
      const outfit = KNEE_KITS[(seed - 1) % KNEE_KITS.length];
      const world = ctx.createWorld([
        { inputs: S.cases.kitted('plate', { style: 'muayThai', outfit }), corner: 'red' },
        { inputs: S.cases.kitted('plate', { style: 'longsword', outfit: 'knight' }), corner: 'blue' },
      ], { seed });
      ctx.begin(world);
      return fightOut(S, world, ctx, 60);
    },
  },
  {
    // Q2 on rigid armour, set as test/styles.test.js sets a kick (lowKickInto's contender and placing, no check): the contender's low
    // kick at the legs (odd seeds) or roundhouse at the body (even) into a knight's plate (PRESETS.knight, a copy); 0.6 s settled, 0.8 s.
    cell: 'kick/plate', seeds: 16, seconds: 1.4,
    drive: (S, seed, ctx) => {
      const world = ctx.createWorld([{ ...S.body.PRESETS.contender, style: 'muayThai' }, preset(S, 'knight')], { seed });
      S.placeFighter(world.fighters[0], -0.45);
      S.placeFighter(world.fighters[1], 0.45);
      ctx.begin(world);
      if (!ctx.advance(0.6, null)) return false;
      const [kicker] = world.fighters;
      if (seed % 2 === 1) S.throwPunch(world, kicker, 'lowKick', 'legs');
      else S.throwPunch(world, kicker, 'roundhouse', 'body');
      return ctx.advance(0.8, null);
    },
  },
  {
    // Q8a: two knights of one side riding against Saladin on the open field (test/mounted.test.js's FIELD and riders), drawn up by
    // createWorld: the two red riders side by side.
    cell: 'riders/abreast', seeds: 16, seconds: 15,
    drive: (S, seed, ctx) => {
      const world = ctx.createWorld([
        { inputs: preset(S, 'knight', { mounted: true }), corner: 'red' }, { inputs: preset(S, 'knight', { mounted: true }), corner: 'red' },
        { inputs: preset(S, 'saladin', { mounted: true }), corner: 'blue' },
      ], { seed, arena: FIELD });
      ctx.begin(world);
      return thinkOn(S, ctx, 15);
    },
  },
  {
    // The census corpus' rider's duel (probe/corpus.mjs riders:knight:saladin: its seed 21 there), 20 s.
    cell: 'riders/knight-saladin', seeds: 8, seconds: 20,
    drive: (S, seed, ctx) => {
      const world = ctx.createWorld([{ inputs: preset(S, 'knight', { mounted: true }), corner: 'red' }, { inputs: preset(S, 'saladin', { mounted: true }), corner: 'blue' }], { seed, arena: FIELD });
      ctx.begin(world);
      return thinkOn(S, ctx, 20);
    },
  },
  {
    // A bowman (roster footBow) against a spearman (footSpear), 20 m apart, fought 40 s: the bow drawn and shot before they close.
    cell: 'shot/footBow-footSpear', seeds: 16, seconds: 40,
    drive: (S, seed, ctx) => {
      const world = ctx.createWorld(rosterPair(S, 'footBow', 'footSpear'), { seed });
      S.placeFighter(world.fighters[0], -10);
      S.placeFighter(world.fighters[1], 10);
      ctx.begin(world);
      return fightOut(S, world, ctx, 40);
    },
  },
  {
    // tools/jump.js jumper({ preset: 'knight' }) and measureJump: the knight (played: no think) alone with a man 20 m off, settled 1.5 s,
    // a standing jump (startJump), 2.5 s to land.
    cell: 'jump/knight', seeds: 8, seconds: 4,
    drive: (S, seed, ctx) => {
      const world = ctx.createWorld([{ inputs: S.body.normaliseInputs(preset(S, 'knight')), corner: 'red' }, { inputs: S.body.normaliseInputs(preset(S, 'light')), corner: 'blue' }], { seed, arena: { halfX: 30, halfZ: 30 } });
      const me = world.fighters[0];
      me.player = true;
      S.placeFighter(world.fighters[1], 20, 0);
      ctx.begin(world);
      if (!ctx.advance(1.5, null)) return false;
      S.startJump(world, me);
      return ctx.advance(2.5, null);
    },
  },
  // B8's mechanism fights (probe/mechanisms.mjs), the seed given (there: gun 1, cannon 4, torch 3, ladder 3), fought a second at a time.
  {
    // test/gun.test.js:78: the handgun and the contender, both thinking, 10 s.
    cell: 'mech/gun', seeds: 8, seconds: 10,
    drive: (S, seed, ctx) => {
      const world = ctx.createWorld([{ ...S.body.PRESETS.handgun }, { ...S.body.PRESETS.contender }], { seed });
      ctx.begin(world);
      return thinkOn(S, ctx, 10);
    },
  },
  {
    // test/artillery.test.js:62-67: a folangji loaded with canister, its one Ming gunner, nine ashigaru 15 m out; served, laid and fired by
    // its gunner as the step serves it; 10 s.
    cell: 'mech/cannon', seeds: 8, seconds: 10,
    drive: (S, seed, ctx) => {
      const random = S.seededRandom(seed);
      const men = [{ inputs: S.cast.mingSoldier(random, 'dao', 'brigandine'), corner: 'red' }];
      for (let k = 0; k < 9; k += 1) men.push({ inputs: S.cast.sengokuWarrior(random, { tint: {} }, 'yari', 'ashigaru'), corner: 'blue' });
      const world = ctx.createWorld(men, { seed, arena: { halfX: 40, halfZ: 12 }, artillery: [{ kind: 'folangji', at: [-12, 0], facing: [1, 0], crew: [0], load: 'canister' }] });
      S.placeFighter(world.fighters[0], -13, 0);
      for (let k = 0; k < 9; k += 1) S.placeFighter(world.fighters[1 + k], 3, (k - 4) * 0.8);
      ctx.begin(world);
      return thinkOn(S, ctx, 10);
    },
  },
  {
    // test/torch.test.js:33-38: the torch-bearer (his torch lit in his left hand) and the civilian, thinking; after 5 s the torch let fall
    // from his left hand (physics.js dropOffWeapon, test/dual.test.js:103's push), 5 s more.
    cell: 'mech/torch', seeds: 8, seconds: 10,
    drive: (S, seed, ctx) => {
      const world = ctx.createWorld([S.levels.levelPreset('torchSamurai'), S.levels.levelPreset('pyFather')], { seed });
      ctx.begin(world);
      if (!thinkOn(S, ctx, 5)) return false;
      S.dropOffWeapon(world, world.fighters[0], 'disarmed', [0, 1, 1]);
      return thinkOn(S, ctx, 5);
    },
  },
  {
    // test/climbing.test.js:22-49 wallWorld({ attackers: 2 }) and toTheWall: a 4.5 m wall with a ladder at its foot, a dormant defender on
    // the walk, two Ming attackers raising the ladder (8 s once both are at its foot) and climbing it; 15 s, toTheWall before each step.
    cell: 'mech/ladder', seeds: 8, seconds: 15,
    drive: (S, seed, ctx) => {
      const { works, walk } = S.walls.wallWorks({ x: 1, z: [-9, 9], height: 4.5, ladders: [0] });
      ctx.note('walk', walk[0]);
      const random = S.seededRandom(seed);
      const men = [{ inputs: S.cast.sengokuWarrior(random, { tint: {} }, 'yari', 'ashigaru'), corner: 'blue' }];
      for (let k = 0; k < 2; k += 1) men.push({ inputs: S.cast.mingSoldier(random, 'dao'), corner: 'red' });
      const world = ctx.createWorld(men, { seed, arena: { halfX: 15, halfZ: 9, works } });
      onWorks(S, world, world.fighters[0], walk[0] + 2, 6);
      world.fighters[0].dormant = true;
      for (let k = 0; k < 2; k += 1) onWorks(S, world, world.fighters[1 + k], -3 - 1.5 * k, 0.3 * k);
      ctx.begin(world);
      const toTheWall = (current) => {
        const enemy = current.fighters[0];
        for (const man of current.fighters.slice(1)) {
          if (man.climbing || (man.ladderPost && S.ladders.raiseLadder(current, man)) || S.ladders.ladderApproach(current, man, enemy)) continue;
          man.goTo = [4, 0, 0];
          man.move = 1;
        }
      };
      for (let second = 0; second < 15; second += 1) if (!ctx.advance(1, toTheWall)) return false;
      return true;
    },
  },
  {
    // test/flame.test.js:38-55 douse('swordShield') (the census corpus' flame:douse): a flamethrower 6 m from a man, his valve held open
    // at him 0.6 s (flamePulse before each step), the fire then stepped 3.4 s; no think.
    cell: 'mech/flame-douse', seeds: 8, seconds: 4,
    drive: (S, seed, ctx) => {
      const world = ctx.createWorld([
        { inputs: S.flame.withTanks({ ...preset(S, 'rifle'), style: 'flamethrower' }), corner: 'red' },
        { inputs: preset(S, 'swordShield'), corner: 'blue' },
      ], { seed, arena: { halfX: 20, halfZ: 20 } });
      S.placeFighter(world.fighters[0], -3, 0);
      S.placeFighter(world.fighters[1], 3, 0);
      world.fighters[0].aimAt = world.fighters[1].id;
      ctx.begin(world);
      const [shooter] = world.fighters;
      if (!ctx.advance(0.6, (current) => S.flame.flamePulse(current, shooter, shooter.weapon))) return false;
      return ctx.advance(3.4, null);
    },
  },
];

export const CELL = new Map(CELLS.map((cell) => [cell.cell, cell]));

// ---- Reach: per row, its jobs that ran the line and that hold the event that shows it --------------------------------------------------

const effectsOf = (event) => (Array.isArray(event.effects) ? event.effects : []);
const knee = (event) => (event.kind === 'landed' || event.kind === 'blocked') && /knee/i.test(event.punch ?? '') && event.strikerDeltaV !== undefined;
const kinds = (...names) => (events) => events.some((event) => names.includes(event.kind));

/**
 * The rows of the brief's table: `cells` (id prefixes), `line` (reach.mjs points or probe/counts.mjs calls, `calls:<module>:<fn>`: a job
 * counts when one ran), `shows` (the event in the job's record that shows it), `target` (jobs that ran the line), `differs` (the points
 * where the fix's reading answers otherwise: the jobs a fix will move; 6 is the sign test's floor), `also` (shown beside).
 */
export const REACH_ROWS = [
  { key: 'q2-check', row: 'kick/checked: kickRebound on a check (Q2, physics.js:9286, :9415)', cells: ['kick/checked/'], line: ['q2.throughChecked'], differs: ['q2.fixBreaks'], peak: 'q2.fixRatioMax', also: ['q2.checkedImpact', 'q2.shinBroken'], target: 6,
    shows: (events) => events.some((event) => effectsOf(event).includes('checked')), event: "an event with the 'checked' effect" },
  { key: 'q2-rigid', row: 'pair/muayThai/plate, knee/kits, kick/plate: kickRebound on rigid armour, a shin past its fracture load (Q2, :9415)', cells: ['pair/muayThai/plate/', 'knee/kits/', 'kick/plate/'], line: ['q2.throughRigid'], differs: ['q2.fixBreaks'], peak: 'q2.fixRatioMax', also: ['q2.through', 'q2.shinBroken'], target: 6,
    shows: (events) => events.some((event) => effectsOf(event).some((text) => /shin broken on the kick/.test(String(text)))), event: "a kick's 'shin broken on the kick'" },
  { key: 'q3', row: 'knee/kits, and the gladiator and landsknecht pairs: a knee with a rebound share above 0 by one of the 14 kit kinds (Q3, :9405)', cells: ['knee/kits/', 'pair/murmillo/thraex/', 'pair/doppelsoeldner/murmillo/'], line: ['q3.knee'], differs: ['q3.kneeDiffers'], target: 6,
    shows: (events) => events.some(knee), event: 'a knee landed or blocked with strikerDeltaV' },
  { key: 'q5', row: 'mexica obsidian against plate and a shield: chip (Q5, :10703, :11003, :11260)', cells: ['pair/jaguar/', 'pair/eagle/'], line: ['q5.chipArmour', 'q5.chipShield', 'q5.chipClash'], differs: ['q5.chipArmourOff', 'q5.chipShieldOff', 'q5.chipClashOff'], target: 6,
    shows: kinds('chipped'), event: "a 'chipped' event" },
  { key: 'q7', row: "two men on a works level's floor, away from x = 0: floorBelow on works (Q7, :4765)", cells: ['works/'], line: ['q7.worksAway'], differs: ['q7.worksDiffers'], also: ['q7.works'], target: 6,
    shows: (events) => events.length > 0, event: 'a fight on the works (any event)' },
  { key: 'q8a', row: "two riders of one side against one: friendlyAvoid's in-the-path test (Q8a, mounted.js:2239)", cells: ['riders/abreast/'], line: ['q8.ahead'], differs: ['q8.differs'], also: ['horse.step'], target: 6,
    shows: kinds('horseHit', 'unhorsed', 'horseDown', 'horseCrash', 'trampled', 'landed'), event: 'a horse struck, down or a blow landed' },
  { key: 'gun', row: 'mech/gun: ranged.js', cells: ['mech/gun/'], line: ['calls:ranged:fire'], also: ['calls:ranged:bulletHit', 'calls:ranged:gunFlight'], target: 6, shows: kinds('shot'), event: "a 'shot' event" },
  { key: 'cannon', row: 'mech/cannon: artillery.js', cells: ['mech/cannon/'], line: ['calls:artillery:firePiece'], also: ['calls:artillery:ballInBody', 'calls:artillery:gunServe'], target: 6, shows: kinds('cannonHit', 'cannon'), event: 'a cannon event' },
  { key: 'torch', row: 'mech/torch: flame.js (the torch)', cells: ['mech/torch/'], line: ['calls:flame:carryTorchLight'], also: ['calls:flame:torchFire', 'calls:flame:litTorch'], target: 6, shows: kinds('torch', 'alight'), event: 'a torch or alight event' },
  { key: 'ladder', row: 'mech/ladder: ladders.js', cells: ['mech/ladder/'], line: ['calls:ladders:raiseLadder'], also: ['calls:ladders:climbLadder', 'calls:ladders:boardLadder'], target: 6, shows: kinds('ladder'), event: "a 'ladder' event" },
  { key: 'brush', row: 'pair/mingEliteInfantry/tosei: brush.js', cells: ['pair/mingEliteInfantry/tosei/'], line: ['calls:brush:brushTouch'], also: ['calls:brush:tangled', 'calls:brush:holdBrushes'], target: 6, shows: kinds('caught'), event: "a 'caught' event" },
  { key: 'flame', row: 'mech/flame-douse: flame.js (the jet)', cells: ['mech/flame-douse/'], line: ['calls:flame:flamePulse'], also: ['calls:flame:igniteMan', 'calls:flame:burnOnMan'], target: 6, shows: kinds('alight', 'burn', 'burning', 'ignited'), event: 'a man alight' },
  { key: 'horse', row: 'riders/knight-saladin: a horse', cells: ['riders/knight-saladin/'], line: ['horse.step'], target: 6, shows: kinds('horseHit', 'unhorsed', 'horseDown', 'landed'), event: 'a horse struck or down, or a blow landed' },
  { key: 'shot', row: 'shot/footBow-footSpear: a shot', cells: ['shot/footBow-footSpear/'], line: ['calls:ranged:fire'], also: ['calls:ranged:arrowHit', 'calls:ranged:flyArrows'], target: 6, shows: kinds('shot', 'loosed'), event: "a 'shot' or 'loosed' event" },
  { key: 'leap', row: 'jump/knight: a landing', cells: ['jump/knight/'], line: ['leap.land'], target: 6, shows: kinds('land'), event: "a 'land' event" },
];

/** A job's count of a line: a reach point or a call (`calls:<module>:<fn>`). */
const countOf = (reach, name) => (name.startsWith('calls:') ? reach.calls?.[name.slice(6)] : reach.points?.[name]) ?? 0;

/** The rows a job is in. */
export const rowsOf = (id) => REACH_ROWS.filter((row) => row.cells.some((prefix) => id.startsWith(prefix)));

/** Each job's `shows` (in the worker, from its events): { rowKey: true | false }. */
export const showsOf = (id, events) => Object.fromEntries(rowsOf(id).map((row) => [row.key, Boolean(row.shows(events))]));

/** The reach table from each job's reach ({ points, calls, shows }): per row, jobs, ran the line, show the event, would differ. */
export function reachTable(byId) {
  return REACH_ROWS.map((row) => {
    const ids = Object.keys(byId).filter((id) => row.cells.some((prefix) => id.startsWith(prefix)));
    const ran = (names) => ids.filter((id) => names.some((name) => countOf(byId[id], name) > 0)).length;
    const line = ran(row.line);
    const shown = ids.filter((id) => byId[id].shows?.[row.key]).length;
    const differs = row.differs ? ran(row.differs) : null;
    const also = Object.fromEntries((row.also ?? []).map((name) => [name, ran([name])]));
    const peak = row.peak ? Math.max(0, ...ids.map((id) => byId[id].points?.[row.peak] ?? 0)) : null;
    const thin = line < row.target || (row.differs && differs < row.target);
    const said = `${ids.length} jobs; ran the line (${row.line.join(' | ')}) ${line}; hold ${row.event} ${shown}${row.differs ? `; the fix's reading answers otherwise (${row.differs.join(' | ')}) in ${differs}` : ''}${row.peak ? `; ${row.peak} ${peak.toFixed(3)}` : ''}${Object.keys(also).length ? `; ${Object.entries(also).map(([name, count]) => `${name} ${count}`).join(', ')}` : ''}`;
    return { key: row.key, row: row.row, jobs: ids.length, line, shown, differs, peak, also, target: row.target, verdict: ids.length === 0 ? 'none' : thin ? 'thin' : 'ok', said };
  });
}

/** The x1 jobs in their order: the pairs, then the set pieces; seeds 1 to each one's count. */
export function x1Jobs({ only = null } = {}) {
  const jobs = [];
  for (const { a, b, seeds } of X1_PAIRS) for (let seed = 1; seed <= seeds; seed += 1) jobs.push({ type: 'pair', a, b, seed, set: SET });
  for (const { cell, seeds } of CELLS) for (let seed = 1; seed <= seeds; seed += 1) jobs.push({ type: 'x1', cell, seed, set: SET });
  const id = (job) => (job.type === 'pair' ? `pair/${job.a}/${job.b}/${job.seed}` : `${job.cell}/${job.seed}`);
  return only ? jobs.filter((job) => only.some((prefix) => id(job).startsWith(prefix))) : jobs;
}

/** An x1 job from its id (a pair's or a cell's). */
export function x1JobFromId(id) {
  const parts = id.split('/');
  const seed = Number(parts.at(-1));
  if (parts[0] === 'pair' && parts.length === 4) return { type: 'pair', a: parts[1], b: parts[2], seed, set: SET };
  const cell = parts.slice(0, -1).join('/');
  return CELL.has(cell) ? { type: 'x1', cell, seed, set: SET } : null;
}

/** The readings' limit for a set piece (the seconds it is fought). */
export const x1Seconds = (cell) => CELL.get(cell)?.seconds ?? null;

/** The source's modules an x1 drive uses, from the tree at `at(path)` (imported here, after any hooks are registered). */
export async function x1Source(at) {
  const physics = await import(at('src/physics.js'));
  return {
    ...physics,
    thinkAll: (await import(at('src/ai.js'))).thinkAll,
    cases: await import(at('tools/simcases.js')),
    body: await import(at('src/body.js')),
    cast: await import(at('src/cast.js')),
    levels: { ...(await import(at('src/levelmode/presets.js'))) },
    flame: await import(at('src/physics/flame.js')),
    scenarios: await import(at('src/scenarios.js')),
    fieldworks: await import(at('src/physics/fieldworks.js')),
    walls: await import(at('src/story/ground/walls.js')),
    ladders: await import(at('src/physics/ladders.js')),
  };
}
