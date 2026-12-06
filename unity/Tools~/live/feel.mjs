// What the page's drama (src/drama.js), hit feel (src/hitfeel.js) and art drama (src/artdrama.js) read of a world event (slice LS3): the sidecar sends
// each new event of the world as one of these records (feel packet, 0x8c), and the Unity side (LiveFeel) keeps the three's clocks with them.
// Nothing is derived here that the page does not derive: the moment is drama.js momentFor, the blow's strength hitfeel.js hitStrength.

import { momentFor } from '../../../src/drama.js';
import { hitStrength } from '../../../src/hitfeel.js';
import { MOVES } from '../../../src/moves.js';

export const FEEL_KINDS = new Set(['landed', 'blocked', 'parry', 'deflect', 'execution', 'executionBlow', 'executionThrust', 'nearMiss', 'art', 'bladeBlock', 'clash']);

/** The record of one event for the Unity side, or null if no part of the page's pace and feel reads it. */
export function feelRecord(event) {
  const moment = momentFor(event);
  if (!moment && !FEEL_KINDS.has(event.kind)) return null;
  const record = { kind: event.kind, time: event.time };
  if (moment) record.moment = { kind: moment.kind, fighter: moment.fighter, particle: moment.particle, always: Boolean(moment.always) };
  if (FEEL_KINDS.has(event.kind)) {
    // (a man absent is -1: JSON read as a C# class has no "absent" for a number)
    for (const key of ['attacker', 'defender', 'fighter', 'other']) record[key] = event[key] ?? -1;
    record.punch = event.punch ?? '';
    record.target = event.target ?? '';
    record.big = Boolean(event.big);
    record.harm = event.harm ?? 0;
    record.hit = hitStrength(event);
    record.point = Boolean(event.point);
    // (slice V2: where, for the mist off the struck place and the art's burst: hitfeel.js hear's puff, artdrama.js hear's point)
    if (Array.isArray(event.point)) record.at = event.point;
    record.edge = (event.cut ?? 0) + (event.pierce ?? 0);
    if (Array.isArray(event.normal)) record.normal = event.normal;
    record.plate = Boolean(event.effects?.some((effect) => effect.includes('plate')));
    record.byPlayer = Boolean(event.byPlayer);
    if (event.kind === 'art') {
      const spec = MOVES[event.punch];
      record.windup = spec?.windup ?? 0.3;
      record.duration = spec?.duration ?? 1;
    }
  }
  return record;
}
