// The tables of src/outfitsets.js as typed C# (slice C4c): node unity/Tools~/gen-outfitsets.mjs [--check] -> Core/Gear/OutfitSetsTables.g.cs.
// The rules are gen-tables-lib.mjs's; here which objects are dictionaries (OUTFIT_SETS by an outfit's key, the blurbs and names by a key) and
// the names of the classes that must be one because the source shares objects between places: BARE_HEAD and CLOTH_HEAD are the head region of
// several sets' patches, and the Cuman and Bayara blurbs are one object each in a set and (maybe) the blurb table.

import { generateModule } from './gen-tables-lib.mjs';

await generateModule({
  generator: 'gen-outfitsets.mjs',
  module: 'src/outfitsets.js',
  moduleClass: 'OutfitSetsTables',
  namespace: 'Hacs.Sim',
  out: 'Gear/OutfitSetsTables.g.cs',
  dataFile: null,
  summary: 'The tables of src/outfitsets.js (immutable after Load), in the order the module declares them.',
  names: {
    'OutfitSetsTables.OUTFIT_SETS.*[]': 'OutfitSet',
    'OutfitSetsTables.OUTFIT_BLURBS.*': 'OutfitBlurb',
    'OutfitSet.blurb': 'OutfitBlurb',
    // A patch's protection by region (head, torso, limb or a part: Thigh, Shank, UpperArm, Forearm), merged region by region (outfits.js setSpec).
    'OutfitSetPatchProtection.regions.*': 'OutfitSetGuard',
  },
  maps: [
    'OutfitSetsTables.OUTFIT_SETS', 'OutfitSetsTables.OUTFIT_BLURBS', 'OutfitSetsTables.HELM_NAMES', 'OutfitSetsTables.ARM_NAMES',
    'OutfitSetPatchProtection.regions',
  ],
});
