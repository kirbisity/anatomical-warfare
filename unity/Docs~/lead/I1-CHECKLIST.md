# I1 integration checklist (after C7.1 and the C7 wave merge)

The real spec gate for the C7 slices: placeholders swapped for real calls, then every phase-parity probe rerun.

## Swap placeholders (each slice lists its own in a *Pending*/*Seams* file)
- C7.4a `Contacts.Pending.cs`: ~50 (C7.1 point/heldBlades/strokeOf/fistsOf/protectionAt/dropShield/strainGrip; C7.2; C7.3a; C7.3b; C7.4b; C7.5a drive; C7.5b seatMass). `Press.cs` balanceFooting (C7.3a).
- C7.4a constants to replace once typed: IntentCheck (physics.js:4097 writes, :9261 reads), Ear, Stage, PackKg (BodyOutfit.PackKg exists since E3 4e883dd9).
- C7.5b `Mounted.Seams.cs`: C7.1 (heldBlades, bladeFor, strokeOf, afoot, shakenLoose, breakWeapon, strainGrip, placeFighter, point, crowdNear via World as ICrowdWorld), C7.2, C7.3a, C7.3b SET_POINT_MOVE, C7.4a (crash*, closestBetween, wholeVelocity, poiseOf...), C7.4b, C7.5d (horseMire, horseBalks, horseFounders, horseOnWorks, horseOnSolids, steerOnGround, STEPOVER.horse), C6b.3 (twoBoneIK, tiltToward, body inputs as IOutfitInputs). Experiment diff for Horses: scratchpad/c7-5b-horses-experiment.diff (1.4e-16 with two fills).
- C7.2 `SolverPending.cs`: C7.1 (protectionAt, dropWeapon, fitToHands, polegrip stepPoleGrip/slidingHandAlong seams, maiming openArtery/shockOf/feelShock/playerStun), C7.3a (footTarget, swingVelocity, airSpell, fall, reflexShare, heatStrength), C7.3b (onKnees, startCrawl, holdPoseVelocity), C7.4b (stepHalves, staggerInstead, concussionCapacity, chinNow, addDamage, legCapacity, knockOut, knockDown), C7.5a (riseTarget, riseForces, diveRollTarget), C7.5b (stepTurret, turnCarried, seatRider, seatMass), C7.5d (worksOf, floorFor, faceOutside, looseFloor, collideWorks), C6b.3 (twoBoneIK, lockedHead), E4b STYLES stance lean. Private copies of point/pointInto/bladeFor/strokeOf -> delete, call C7.1's.
- turnLimit lives in C7.2 `WeaponPose.TurnLimit`: C7.1 calls it, does not port it again.

## Unowned source (assign to C7.4b unless noted)
- physics.js:11694-11906 (addDamage, injure, legCapacity, partHealth, knockOut, knockDown); blunt.js (bluntPart, guardMeets, faceThrough, guardGives, bendShare); maiming.js callers.
- audio/log.js (soundHit, soundWound, soundDown, shieldCovering, limbStriker): only under world.ear -> a seam that throws if ear is set (no ear in the sim corpus).
- Tables Moves/STYLES (E4b identity).

## Rerun and add
- Every phase-parity test that is Inconclusive/blocked today: C7.4a Contacts (duel 242@1, staff 45@5), Press duel 243; C7.5b Horses (riders 150@0), HorseContacts (riders 206@0, riderfoot 227@0); C7.2 Integrate (duel 97@0).
- New: a Press probe with a non-empty pair list; probes that exercise PushApart/CollideStriker (C7.4a review: a mutation of pushApart passed all tests).
- Whole-step parity and N-step runs (ENGINE-DESIGN 4.4) once C7.3b and C7.4b land.

## Foundation / perf follow-ups
- OrderedSet/OrderedMap: struct enumerator (yield iterator allocates per foreach on the substep path; C7.4a Contacts.cs:586-592, :546-548).
- JsValue Equals/GetHashCode (SameValueZero) -> E4a.
- Float32Array stores: JsMath.Fround(double)->float helper, the one allowed narrowing (C7.2 deliverImpulse uses Convert.ToSingle).
- collideFighters per-substep hips[][]/beyond[] allocations (source's fighters.map): optional scratch reuse after parity.
- C7.4a Press: bind C7.3a's Roots.BalanceFooting(Tables, Fighter) once per world (no closure per call).
- C7.3b: writing intent.check (physics.js:4097) must exist in the census (E4a) or throw CensusGap; C7.3a/C7.4a read IntentCheck as constant false today.
- fighter.walking: constant false in C7.3a is wrong in the lastgate.js story interlude (outside the fight census).
- C7.3a jump/landBruise held as JsValue (JumpState, Sided<double>): retype after E4a; codec save of a JumpState in a JsValue is untested.
- C7.2/C7.3a/C7.5b constant-false census stand-ins: tripwire tests (added per slice) must flip to real reads after E4a.
- Knocks.cs holds physics.js:11413-11533 (applyHeadDamage, daze, stagger): C7.4b must not re-port. C7.1 calls WeaponPose.TurnLimit.
- audio/surface.js surfaceAt is SIM logic (flame.js:328 addFirePatch, :526 burnOnMan call it with no world.ear guard; contradicts ENGINE-DESIGN 2.4): assign an owner (C7.5d field or a small slice). soundVoice/soundEvent stay under ear.
- Corpus has no gun, flamethrower or lit torch in any of 33 scenarios: build probe fights from the source modules (as probes-c7-5b did for riders) so Artillery/Flame do real work; until then only guards + goldens.
- Tables.Moves added by C7.5e; E4b adds MOVES/STYLES by identity: one shape, decided at E4b.
- C7.5e placeholders: C7.1 point/toWorld/protectionAt/dropWeapon/outfitOf (BodyInputs as IOutfitInputs)/crowdNear (World as ICrowdWorld); C7.3a fall/capsules/capsuleEnds; C7.4a closestBetween; C7.4b addDamage/knockOut; C7.5b bringDown/startleHorses; C7.5c screenOnPath/horseOnPath/bulletHit/missileInHorse/bulletReference; C7.5d worksOf/reliefAt; C6b.3 buildBody.
- fighter.goTo undefined vs null (tableduel.js:228 vs artillery.js:221): needs an Undefined flag (E4a).
- E4b Moves shape (C7.5e review): no second field; add "moves.js", _tables.Moves to TableObjects.Modules() (SnapshotTables.cs:38) and probe TABLE_MODULES; resolver special-case MOVES -> Moves.All, STYLES -> Moves.Styles.
- Whole-step harness: NullishEqual for world.fighters[].goTo and tableDuel (keepTable writes undefined, C# null; shape.json nullAndUndefined).
- GUN_PROJECTILES: on probe load with balls in the air, rebuild the memo from balls[].projectile (key pieces[ball.piece].kind + ":" + ball.kind).
- Convention to decide (lead): private source functions made public for goldens (C7.5e ~20) vs internal + InternalsVisibleTo(Hacs.Sim.Tests). Pick one before I1.
- surfaceAt port: surface.js 132 lines + water.js ~40 lines + fieldworks softAt/standingWater/reliefAt/worksOf (C7.5d); flat-fight branch ~12 lines + PLACE_SURFACE (27) + softAt; stage branch -> NotPorted. After C7.5d.
- JsTruth (C7.5a) is the JS truthiness helper: hoist into Foundation, replace the private copies (Weapons.cs:27, HandlingFns.cs:152, Outfits.cs:82, HorsesFns.cs:163).
- C7.5d: a loaded fighter.alongWall.wall must be rebound to the compiled wall (fieldworks.js:678 compares by reference); WorksOf callers pass the world's memo (floorUnder :7615, createWorld :2438, :2270, :6186, :7536); StaminaOf adapter goes when Fighter implements IOverdraftFighter.
- C6b.3: settledBodies transparent memo on world.Memo (C7.1); C7 Intent/Stance implement IPoseIntent/IPoseStance; BodyInputs lacks aerobic (boss presets.js:184), clothing branch body.js:1106 to port when the key lands.
- C7.5a: clinch.locked needs a type that keeps absent keys; SimEvent key orders for throw/throwFailed/sprawl/takedownFailed/takedown/diveRoll; diveRollUp travelled.
- C7.5d: wire WalkField.SeedLoaded(World) (walkGrids identity memo + compiledWorks) into the codec's post-load; rerun the wide Mire probes (scratchpad/c7-5d-wide, HACS_FIELD_PROBE_DIR).
