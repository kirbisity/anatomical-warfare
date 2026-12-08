// src/weaponarts.js ARTS as table data, for gen-control.mjs (slice B1b). ARTS is the live table but for one thing: each situational choice
// (ARTS.choices[own][i]: `{ art, when(s), zone?(s) }`) holds code, its predicate and its zone, which a table cannot carry. Here each is
// `{ art, zoned }`, `zoned` whether the choice has a zone of its own; the code is ported by hand beside it, by the same family and art
// (Core/Game/Control/WeaponArtsFns.cs ChoiceHolds, ChoiceZone), and WeaponArtsPortedTests checks the two lists are the same. A choice with a
// key other than art, when and zone throws here, so a new kind of choice is never dropped in silence.
import { ARTS as LIVE } from '../../src/weaponarts.js';

const choices = {};
for (const [own, list] of Object.entries(LIVE.choices)) {
  choices[own] = list.map((choice, i) => {
    for (const key of Object.keys(choice)) if (!['art', 'when', 'zone'].includes(key)) throw new Error(`weaponarts-tables: ARTS.choices.${own}[${i}] has a key '${key}' this file does not know`);
    if (typeof choice.when !== 'function' || (choice.zone !== undefined && typeof choice.zone !== 'function')) throw new Error(`weaponarts-tables: ARTS.choices.${own}[${i}] is not { art, when(), zone?() }`);
    return { art: choice.art, zoned: typeof choice.zone === 'function' };
  });
}

export const ARTS = { ...LIVE, choices };
