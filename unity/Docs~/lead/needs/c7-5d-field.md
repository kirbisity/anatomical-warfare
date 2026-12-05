# C7.5d field (fieldworks, ladders, groundplan, walkfield, stepover, brush): census needs

Missing keys (no field on 84892947; a world holding them cannot load, and the phase that writes them cannot save):
- `world.brushTouches`: brush.js:70 `world.brushTouches ??= new Set()`; a Set of strings `${bearer.id}:${man.id}:o|m`
  (brush.js:84). Blocks the Brushes phase (physics.js:5233 guard) on every probe: no loadable world has it.
- `fighter.breathless`: fieldworks.js:893-901, a number (seconds under the mud), deleted when the man breathes.
- `fighter.ladderQueue`: ladders.js:825, `{ladder: index|null, lane: number|null, seen: time, cover: shieldPose|null}`.
- `fighter.brokenOpen`: stepover.js:178 reads it (physics.js throwDownOpen / deflect.js:83 write it), a number of seconds.
- `horse.air`, `horse.clearance`, `horse.lift`: fieldworks.js horseBalks/horseOnWorks and groundplan.js horseOnSolids read them
  (a robot dog's jump, physics/mounted.js); read here as undefined.

JsValue-typed (the census never saw a value; a typed kind is needed to read or write them in C#):
- `world.siegeLadders`: ladders.js:247-258, an array of `{index, x, z, base, height, run, u:[x,z], out:[x,z], head:[x,y,z],
  foot:[x,z], footOut, attackers, piece: Wall, queue: number[][], up, push, raise, tilt, pushedOff, pushedLoaded, raised,
  thrown, climbed, fell}` (the literal in createLadders). Only story battles (03-pyongyang, 05-ulsan) make them.
  Held here as Ladders.cs SiegeLadder, [JsKeys] in the literal's order.
- `fighter.climbing`: ladders.js:397 `{ladder: index, lane, up, top: bool}` (Ladders.cs LadderClimb).
- `fighter.ladderPost`: ladders.js:594 `{ladder: index, at:[x,z]}` (Ladders.cs LadderPost).
- `fighter.caught`: brush.js:95 `{by, blade:'off'|'main', along, t, stroke: Punch|null}` (Brush.cs BrushHold).
- `fighter.holding`: brush.js:96/156, a fighter id, then `undefined` (the key stays).
- `fighter.jump` (truthiness and `.over`; stepover.js:299): C7.3a's JumpState (Feet.JumpOf); StepOver.JumpOver reads its
  Over. leapOver's `{rise, up, flight, runUp, cost}` (StepOver.cs LeapPlan) is never held: startJump keeps only `over`
  (physics.js:4703). `fighter.player` (truthiness): read by stepover.js, fieldworks.js, ladders.js.
- `worksState.broken` (Set of stake ids, numbers: typed `OrderedSet<JsValue>`, whose JsValue compares by reflective
  ValueType.Equals; wanted `OrderedSet<double>`), `worksState.closed` (list of wall pieces `{a,b,u,length,height,kind,cover}`),
  `worksState.closedWalls` (array of Wall), `worksState.closedFor` (the closed array it was built for, by identity):
  fieldworks.js:302-331.
- `GroundWay.at`: groundplan.js wayOnFoot, `[x, y, z]` or null.
- `Horse.hurdle`: fieldworks.js horseBalks, `{distance, height}`.
- `GroundPlan.goalFields`: groundplan.js planGoalField, `Map<number, Float64Array>`; typed `OrderedMap<JsValue,JsValue>`,
  whose JsValue key compares by reflective ValueType.Equals. Wanted: `OrderedMap<double, double[]>`.
- `walkFields[].near` / `.links`: walkfield.js grows them by push; typed double[] (fine as long as the grids are rebuilt as
  arrays; listed for E4's review).

Spec keys the census never saw (story/ground/walls.js:69-72):
- `arena.works.ladders` (the ladders on a wall), `arena.works.walls[].cover`, `.solid`, `.screen`, `.screenHeight`.
  WorksWall lacks them, so the story battles with ladders cannot load.
- `Wall.screenHeight` should be optional: the ladder's piece (ladders.js:253) has none. Ladders.cs:310 (313 at 8502ca3f) makes
  SiegeLadder.Piece a `new Wall { ... }`, whose non-optional ScreenHeight (0) is written where the JS piece has no key: a saved
  ladder's piece has one key more than the JS's until Wall.screenHeight is optional.
- `grid.works.screens[]`: a Wall, or a gap piece `{a, b, gap: true}` (fieldworks.js:278). Held untyped.

SimEvent kinds the census has no key order for (a new event of them is written in declaration order):
- 'smothered' (fieldworks.js:905: time, kind, fighter, attacker, point, effects), 'caught' (brush.js:100: time, kind, fighter,
  attacker, effects), 'freed' (brush.js:157: the same), 'ladder' (ladders.js: time, kind, ladder, up, onto?, attacker?, fighters,
  effects: SimEvent has no `ladder`, `up`, `onto`, `fighters`), 'horseHit' from a stake (fieldworks.js horseOnStakes: check
  its keys against the two orders the census has).

Memo verdicts (ENGINE-DESIGN 1.4):
- `compiledWorks` (fieldworks.js:192 WeakMap by spec): written by no one after compile, but identity matters:
  `fighter.alongWall.wall === wall` (fieldworks.js:678) and walkGrids keys on the walls array. An identity memo:
  MemoTables.CompiledWorks, a ConditionalWeakTable by spec (get-only, not dumped; FieldWorks.WorksOf(memo, arena), so
  floorUnder/createWorld's ports pass the world's memo). A loaded world's is seeded from its walk grids' `works` by
  WalkFieldFns.SeedLoaded (I1 wires it into the load). A world with no walkFields has no compiled works to seed: its works
  compile afresh, and a loaded alongWall.wall is then not the compiled wall (the codec's rebind, I1).
- `walkGrids` (walkfield.js:53 WeakMap by walls array): an identity memo (grids are written into, walkfield.js:188; walkFieldOf
  :304 compares `field.grid !== grid`): MemoTables.WalkGrids, a ConditionalWeakTable by walls array, seeded the same way.
- A loaded world's grid walls are a closedWalls list when worksState.closed is non-empty: worksState.closedWalls is JsValue
  (census), so such a world cannot be seeded or stepped until E4 types it.
