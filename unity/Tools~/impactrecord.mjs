// The IMPACT block of HRPL v12 (slice FX-A): for every recorded event, what the page's hit feel and clash effects read of it that
// the EVENTS table does not hold (src/combatfx.js contact, src/hitfeel.js hitStrength and beatOf, in the page's own words):
//   the meeting's impulse (N s), its edge energy (J: max of cut + pierce and, for a weapon's blow, its energy: hitStrength's `edge`),
//   the harm done, the contact's normal and the blades' slide (the way sparks are thrown), and flags.
// Per event, in the events' order: u8 flags (1 normal given, 2 slide given, 4 steel on steel (steelOnSteel: the event's `parts`, or true
// where it names none), 8 a clash that is a deflect's (`deflect`: it throws no sparks of its own), 16 a big deflect), f32 impulse,
// f32 edge, f32 harm, f32 normal[3], f32 slide[3] (the JS world's axes, as every position of the file: the viewer mirrors z).
// Nothing is derived here: each number is the event's own as the page reads it.

import { HITFEEL } from '../../src/hitfeel.js';

export const IMPACT_BYTES = 1 + 4 * 9;

const finite = (value) => (Number.isFinite(value) ? value : 0);

/** The page's steelOnSteel (combatfx.js), on the event's `parts`. */
export function steelOnSteel(parts) {
  return !parts || parts.every((part) => HITFEEL.sparks.steel.includes(part));
}

/** One event's IMPACT record, from the world's event as the physics logged it. */
export function impactOf(event) {
  const normal = Array.isArray(event.normal) && event.normal.length >= 3 ? event.normal : null;
  const slide = Array.isArray(event.slide) && event.slide.length >= 3 ? event.slide : null;
  const edge = Math.max((event.cut ?? 0) + (event.pierce ?? 0), event.energy && event.weapon ? event.energy : 0);
  const flags = (normal ? 1 : 0) | (slide ? 2 : 0) | (steelOnSteel(event.parts) ? 4 : 0) | (event.deflect ? 8 : 0) | (event.big ? 16 : 0);
  return { flags, impulse: finite(event.impulse), edge: finite(edge), harm: finite(event.harm), normal: normal ?? [0, 0, 0], slide: slide ?? [0, 0, 0] };
}

export function writeImpacts(out, impacts) {
  for (const impact of impacts) {
    out.u8(impact.flags);
    out.f32(impact.impulse);
    out.f32(impact.edge);
    out.f32(impact.harm);
    for (const v of impact.normal) out.f32(finite(v));
    for (const v of impact.slide) out.f32(finite(v));
  }
}
