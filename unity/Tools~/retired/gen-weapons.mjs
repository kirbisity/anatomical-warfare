// The tables of src/weapons.js as typed C# (slice C6a): node unity/Tools~/gen-weapons.mjs [--check] -> Core/Gear/WeaponsTables.g.cs.
// The rules are gen-tables-lib.mjs's; here only what this module's objects are: which are dictionaries, and the names of the classes that
// must be one class because the source shares objects between them (a gun's `shot` IS the gun table: WEAPONS.adams.shot === ADAMS) or
// spreads one into another (a people's make `{ ...spec, ...make }`, physics.js madeSpec: a make is a partial WeaponSpec).

import { generateModule } from '../gen-tables-lib.mjs';

const SHOTS = ['CROSSBOW', 'PILUM', 'DART', 'NU', 'ADAMS', 'MATCHLOCK', 'FLINTLOCK', 'SNIDER', 'NIAOCHONG', 'NIAOQIANG', 'PLUMB_ARQUEBUS', 'WHEELLOCK_PISTOL',
  'THREE_EYED', 'RIFLE', 'SHOTGUN', 'FLAMER', 'ARM_RIFLE', 'ARM_SHOTGUN', 'TURRET_RIFLE'];

await generateModule({
  generator: 'gen-weapons.mjs',
  module: 'src/weapons.js',
  moduleClass: 'WeaponsTables',
  namespace: 'Hacs.Sim',
  out: 'Gear/WeaponsTables.g.cs',
  dataFile: 'weapons.json',
  summary: 'The tables of src/weapons.js (immutable after Load), in the order the module declares them.',
  names: {
    ...Object.fromEntries(SHOTS.map((name) => [`WeaponsTables.${name}`, 'WeaponShot'])),
    'WeaponsTables.WHIP': 'WeaponRope',
    'WeaponsTables.WEAPONS.*': 'WeaponSpec',
    'WeaponSpec.shot': 'WeaponShot',
    'WeaponSpec.rope': 'WeaponRope',
    'WeaponSpec.makes.*': 'WeaponSpec',
    'WeaponSpec.gripOf': 'WeaponSpec',
    'WeaponSpec.crossGuard.*': 'WeaponGuardPart',
    'WeaponsTables.SHIELDS.*': 'ShieldSpec',
    'WeaponsTables.MATERIALS.*': 'MaterialSpec',
    'WeaponsTables.THROWABLES.*': 'ThrowableSpec',
    'WeaponsTables.BLADES': 'BladesTable',
    'BladesGaps.layers.*': 'BladesGapLayer',
    'BladesGaps.zones.*': 'BladesGapZone',
  },
  maps: [
    'WeaponsTables.WEAPONS', 'WeaponsTables.SHIELDS', 'WeaponsTables.MATERIALS', 'WeaponsTables.THROWABLES',
    // physics.js:391-407 `spec.makes?.[make]`, :384 `SHIELDS[kind]?.makes` (by a people's key); physics/hilt.js:39 Object.values(guard).
    'WeaponSpec.makes', 'ShieldSpec.makes', 'WeaponSpec.crossGuard',
    // physics.js:9748 BLADES.limbs[joint]; the gaps' layers and zones by name (physics/gaps.js).
    'BladesTable.limbs', 'BladesGaps.layers', 'BladesGaps.zones',
  ],
  // A key the state's specs hold that no table does (E1, the subset check of gen-shape.mjs): physics/polegrip.js:53-55 poleGripSpec's
  // `gripOf`, the spec a grip spec was made from.
  samples: { WeaponSpec: { gripOf: {} } },
  derived: {
    WEAPON_KEYS: { type: 'string[]', expr: 'TableRead.KeysOf(Weapons)', doc: 'Object.keys(WEAPONS), computed at load as the module does.' },
  },
});
