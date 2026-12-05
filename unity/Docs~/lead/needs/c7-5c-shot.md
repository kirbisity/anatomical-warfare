# C7.5c shot (ranged, suppression, cover, net, throwable, beltpistol, whip): census needs

Missing keys (no field on 84892947; a world holding them cannot load, and the code that writes them throws
`NotPortedException("census: <key> ...")` through Physics/ShotShared.cs CensusGap; reads are the source's undefined):
- `world.nets`: net.js:22-23 `world.nets ??= []`, entries `{id, owner, corner, x:[3], v:[3], age, state:'flying'|'wrapped'|'fallen',
  target: id|null}`. Blocks the Nets phase (physics.js:5228) on any fight with a net cast: the retiarius duel (`duel('retiarius',
  'unskilled', 1)`, step 250) cannot load. Held provisionally as Net.cs NetInFlight. castNet throws at the push.
- `world.hangFires`: ranged.js:1117 `(world.hangFires ??= []).push({fighter, weapon: Weapon ref, aimedAt:[3]|null, aimedId, at})`;
  read by goOffHanging (ranged.js:923, from reload). Only under `world.stage` (level mode, damp powder). Provisional type HangFire.
- `world.stage` (`{damp: WORLD.damp-like}`, a level's stage: ranged.js:891, :1100, :1122 read `world.stage?.damp`), `world.ear`
  (audio: every soundEvent/soundHit/soundWound/soundVoice/surfaceAt call of these modules is under it).
- `fighter.supplied`: ranged.js:495-496, a count of loads brought up to the line (resupplyInLine, a formation's man).
- `weapon.turret`, `weapon.turretMark` (mounted.js sets them; ranged.js:367 sightsOn, :1155 fire), `horse.spec.machine`
  (ranged.js:351 missileInHorse: a robot dog's mount).
- `world.arrows[].energy` undefined: ranged.js:439 `const energy = bolt ? bolt.energy : ...`, undefined for a bolt shot with no
  `energy` (a thrown javelin or dart table, if any lacks it); the arrow's `energy` field is a double, so the write throws (CensusGap).
  Also `world.arrows[].length` / `.bounce` are `bolt?.length` / `bolt?.bounce`: undefined for an arrow (check the field is
  `[Js(Undefined)]`; it round-trips on the archers fixture, so it is).

Nullable kinds (the census never saw null there):
- `punch.target`: physics.js:3012 throwPunch writes `target: target?.id ?? null` (a blow at no man, e.g. the man played swinging at
  the air; also `with.target` at :3045), and the source tests `punch.target === null` at whip.js:93 and physics.js:2898, :2912, :3468,
  :3471, :3477, :3536, :3556. The census holds Punch.Target as `double`, so such a punch cannot load (a FormatException at `.target`:
  Tests/ShotCensusTests). Needs `double?` (null, not undefined). Whip.cs StrokeMan (whip.js:93) then tests it: the check is dropped
  there now, as no loadable punch can be without a man.

JsValue-typed (the census never saw a value; a typed kind is needed to read or write them in C#):
- `fighter.net`: `{held}` (the retiarius' net in hand; net.js:21 writes held false).
- `fighter.netted`: net.js:52 `{net: id, t}`; cleared to null (net.js:72).
- `fighter.pain`: whip.js:242 `{t, key}`; stepped by updateTimers (C7.3a).
- `fighter.beltPistol`: beltpistol.js:30 carriedPistol `{kind, left}`, later `fired`, `restUntil` added (beltpistol.js:110-150).
- `fighter.pistolling`: beltpistol.js:79 `{kind, hand, target, t, ready, haft, firedAt, dropped, dir}`.
- `gear.pistol`: a weapon key or null (outfits.js gearTraits).
- `weapon.rope`: whip.js:16-35 makeRope `{x: Float64Array, prev: Float64Array, mass: Float64Array, inverse: Float64Array, linkLength,
  count, lashed: Map<id, time>, stroke: Punch ref|null, strokeLanded: bool}`. A fresh `double[]` held in a JsValue saves as a plain
  array, not a Float64Array: the record cannot round-trip until typed (Whip.cs MakeRope builds it as an OrderedMap record).

SimEvent kinds the census has no key order for (a new event of them is written in declaration order):
- 'quiverEmpty' / 'ammoEmpty' (ranged.js:486: time, kind, fighter, weapon, effects), 'resupplied' (:500: time, kind, fighter,
  effects), 'hangfire' (:1118: time, kind, fighter, effects).
- 'netCast' (net.js:26: time, kind, fighter, effects), 'netted' (:56: time, kind, fighter, attacker, effects), 'freed' (:75: time,
  kind, fighter, effects; also brush.js's, C7.5d).
- 'fragment' (throwable.js:289: time, kind, attacker, defender, weapon, from, to, target, point, normal, harm, effects),
  'thrown' (:147: time, kind, fighter, throwable, effects), 'pin' from a throw (:89: time, kind, fighter, throwable, effects:
  the census' 'pin' order is a clinch pin's).
- 'pain' (whip.js:247: time, kind, fighter, effects); whip 'blocked' (whip.js:183: time, kind, attacker, defender, weapon, target,
  speed, impulse, transferred, force, headDeltaV, point, normal, effects) and 'landed' (:211: time, kind, attacker, defender, weapon,
  mode, punch, target, speed, impulse, force, headDeltaV, harm, cut, energy, point, normal, effects): neither matches an order.
- 'disarmed' from beltpistol.js:106 (time, kind, fighter, weapon, point, effects): the census' orders are
  `time,kind,fighter,weapon,off:u,point,effects` and `time,kind,fighter,point,effects`; this one has no `off` key at all.

Spec / record keys:
- Debris from letFall (beltpistol.js:102-104): `make: null` (the census' debris `make` may never have been null); check
  `loaded`, `charges` on a dropped pistol's debris against the Debris type.

Memo verdicts (ENGINE-DESIGN 1.4):
- `ARROW_PROJECTILES` (ranged.js:562, a Map by `${speed}:${kg}:${bolt}`): transparent (each value made from the tables alone);
  held per world in MemoTables.Shot (Physics/Ranged.cs ShotMemo). An arrow's `projectile` loaded from a probe is a new object,
  not the memo's: identity is not compared anywhere in the source (only fields), so harmless.
- `referenceSegments` (ranged.js:230, `export let`): transparent, ShotMemo.ReferenceSegments.
- `ARROW_PASSING` (ranged.js:750): scratch, empty between arrows; ShotMemo.ArrowPassing.
- The ballistics Projectile of each table projectile (the source's WeakMaps in ballistics.js key by the table object):
  ShotMemo.Flights by reference.
