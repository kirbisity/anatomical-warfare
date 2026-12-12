// The tables of src/outfits.js as typed C# (slice C6a): node unity/Tools~/gen-outfits.mjs [--check] -> Core/Gear/OutfitsTables.g.cs.
// The rules are gen-tables-lib.mjs's; here which objects are dictionaries (read by a kit's, a region's or a cover's key) and the names of the
// classes that must be one because the source shares one object between them (a business suit's heels are its women's shoes' heels; a
// knight's decor is on his armour, his helm and his feet) or hands either out in one place (gearTraits: `spec.helmet ?? HELMETS[...]`; a
// layer's `regions?.[region] ?? guard`).

import { generateModule } from '../gen-tables-lib.mjs';

await generateModule({
  generator: 'gen-outfits.mjs',
  module: 'src/outfits.js',
  moduleClass: 'OutfitsTables',
  namespace: 'Hacs.Sim',
  out: 'Gear/OutfitsTables.g.cs',
  dataFile: 'outfits.json',
  summary: 'The tables of src/outfits.js (immutable after Load), in the order the module declares them.',
  names: {
    'OutfitsTables.OUTFITS.*': 'OutfitSpec',
    'OutfitsTables.MOVEMENT.*': 'MovementSpec',
    'OutfitsTables.ARMOUR_METALS.*': 'ArmourMetal',
    'OutfitsTables.HAND_COVERS.*': 'HandCover',
    'OutfitsTables.FOOT_COVERS.*': 'FootCover',
    'OutfitsTables.STEEL_FINISHES.*': 'SteelFinish',
    'OutfitsTables.ARMOUR_DECOR.*': 'ArmourDecorSpec',
    'OutfitsTables.HEADGEAR.*': 'HeadgearSpec',
    'OutfitsTables.FACTIONS.*': 'FactionSpec',
    'OutfitsTables.HELMETS.*': 'HelmetSpec',
    'OutfitsTables.UNDER_ARMOUR.*': 'UnderArmourSpec',
    'OutfitSpec.helmet': 'HelmetSpec',
    'OutfitSpec.designs[]': 'OutfitDesign',
    'OutfitDesign.feet': 'OutfitDesignFeet',
    'OutfitDesign.femaleFeet': 'OutfitDesignFeet',
    'OutfitDesignArmor.decor': 'OutfitDecor',
    'OutfitDesignHead.decor': 'OutfitDecor',
    'OutfitDesignFeet.decor': 'OutfitDecor',
    'OutfitProtection.regions.*': 'OutfitGuard',
    'OutfitGaps.hung.*': 'OutfitGuard',
    'UnderArmourSpec.guard': 'OutfitGuard',
    'UnderArmourSpec.regions.*': 'OutfitGuard',
  },
  maps: [
    'OutfitsTables.OUTFITS', 'OutfitsTables.MOVEMENT', 'OutfitsTables.ARMOUR_METALS', 'OutfitsTables.HAND_COVERS', 'OutfitsTables.FOOT_COVERS',
    'OutfitsTables.CLOTH_COLORS', 'OutfitsTables.STEEL_FINISHES', 'OutfitsTables.ARMOUR_DECOR', 'OutfitsTables.HEADGEAR', 'OutfitsTables.FACTIONS',
    'OutfitsTables.HELMETS', 'OutfitsTables.UNDER_ARMOUR',
    // outfits.js:4384 `regions[region]`; :4401 `layer.regions?.[region]`; a kit's hung pieces and its coverAlso by region (coverage.js).
    'OutfitProtection.regions', 'UnderArmourSpec.regions', 'OutfitGaps.hung', 'OutfitSpec.coverAlso',
  ],
  // Keys the state's objects of these kinds hold that no table does (E1, the subset check of gen-shape.mjs): a set's patch over a kit
  // (outfits.js:3786 setSpec, `{ ...spec, ...patch }`) brings its `metalTo` (OUTFIT_SETS' patches; gearTraits reads `spec.metalTo ?? null`,
  // :4456); gearTraits' `damageDealt` is `{ hand: 1, foot: 1, ...spec.damageDealt }` (:4532).
  // E3: a helm's guard over a kit with no head region carries the kit's `bites` (outfits.js:3865 helmPiece, `{ ...guard, bites }`), the
  // figure brigandineFigures puts on a kit's whole (:808).
  samples: { OutfitSpec: { metalTo: ['steel'] }, OutfitDamageDealt: { foot: 1 }, OutfitGuard: { bites: 0.71 } },
  // E3: the arm slot's piece drawn in place of the kit's sleeves (outfits.js:3840 outfitOf, `armor: { ...drawn.armor, arms: arms.table }`):
  // armPieceOf's table (:4010), the one object gearTraits' `cover.arms` holds too (gen-shape's Cover.arms): OutfitsTypes.cs's ArmTable.
  codeOnly: { 'OutfitDesignArmor.arms': { type: 'ArmTable', why: 'outfits.js:3840 outfitOf, the arm slot piece table' } },
  // E3: paintedLook copies the look's pieces a paint path names, of whatever class (outfits.js:3676): JsWith by the runtime class.
  dispatch: true,
  derived: {
    OUTFIT_KEYS: { type: 'string[]', expr: 'TableRead.KeysOf(Outfits)', doc: 'Object.keys(OUTFITS), computed at load as the module does.' },
    PICKABLE_OUTFIT_KEYS: { type: 'string[]', expr: 'PickableKeys(Outfits, OutfitKeys)', doc: 'the outfits the builders offer, computed at load as the module does (OutfitsTables.cs).' },
    FACTION_KEYS: { type: 'string[]', expr: 'TableRead.KeysOf(Factions)', doc: 'Object.keys(FACTIONS), computed at load as the module does.' },
  },
});
