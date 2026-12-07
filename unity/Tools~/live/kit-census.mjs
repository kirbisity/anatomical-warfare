// Slice P1c: the kit census of a named battle: what each man wears as the armour pipeline reads it (outfits.js outfitOf, armourkinds.js,
// loftbody.js's own tables), grouped, so the kit work is counted from the page's own data.
//   node unity/Tools~/live/kit-census.mjs <battle> [seed]
import * as sim from '../../../src/sim.js';
import { outfitOf } from '../../../src/outfits.js';
import { ARMOR_KINDS } from '../../../src/armourkinds.js';
import { LOFT } from '../../../src/loftbody.js';
import { namedBattle, BATTLES } from './battles.mjs';

const name = process.argv[2] ?? 'battle-pyongyang';
const made = namedBattle(name, process.argv[3] ? Number(process.argv[3]) : BATTLES[name].seed);
const world = sim.createSim(made.setup);
const groups = new Map();
world.fighters.forEach((fighter, index) => {
  const inputs = fighter.body.inputs;
  const outfit = outfitOf(inputs);
  const look = outfit.look;
  const kit = ARMOR_KINDS[look.armor?.kind] ?? null;
  const topShape = look.top ? LOFT.tops?.[look.top.kind] ?? null : null;
  const what = {
    outfit: outfit.kind, armor: look.armor?.kind ?? null, armorKeys: look.armor ? Object.keys(look.armor).join(',') : '',
    top: look.top?.kind ?? null, collar: Boolean(topShape?.collar), topKeys: topShape ? Object.keys(topShape).join(',') : '',
    topLook: look.top ? Object.keys(look.top).join(',') : '',
    bottom: look.bottom?.kind ?? null, bottomKeys: look.bottom ? Object.keys(look.bottom).join(',') : '', feet: look.feet?.kind ?? null,
    rigid: Boolean(kit?.rigidBreastplate), kitKeys: kit ? Object.keys(kit).join(',') : '',
  };
  const key = JSON.stringify(what);
  if (!groups.has(key)) groups.set(key, { what, men: [], corners: new Set() });
  groups.get(key).men.push(index);
  groups.get(key).corners.add(fighter.corner);
});
for (const { what, men, corners } of groups.values()) console.log(`${men.length} men (${[...corners].join('+')}; first ${men[0]} ${world.fighters[men[0]].body.inputs.name}): ${JSON.stringify(what)}`);
