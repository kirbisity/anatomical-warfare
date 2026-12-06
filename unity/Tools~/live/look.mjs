// What the page's small views read of the world that the frames and the feel packet do not carry (slice V2): the look packet (0x8e, JSON), before
// the status, sent when there is something to say. Nothing is derived here that the page does not derive, and nothing is written to the world.
//   blows  each new 'landed' or 'blocked' event not on a shield, as render.js showImpact (the sweat off the struck place: its impulse, speed and normal)
//          and main.js 2425-2431 read it (the blood on the blade that drew it: weaponview.js bloodyBlade's cut and pierce, `blade` where the page calls it)
//   me     with a man played: the overdraft's fade and the stamina bar's two parts (physics/overdraft.js fadeOf, staminaBar), his afflictions
//          (physics/afflictions.js nauseaOf, heaveOf, chillOf, staminaCeiling), the men whose stroke at him cannot be deflected (perilmark.js: physics.js
//          undeflectable) and the men to be executed with the share of their moment left (executemark.js: finisher.js executable)

import { P } from '../../../src/body.js';
import { executable } from '../../../src/finisher.js';
import { undeflectable, WORLD } from '../../../src/physics.js';
import { fadeOf, staminaBar } from '../../../src/physics/overdraft.js';
import { chillOf, heaveOf, nauseaOf, staminaCeiling } from '../../../src/physics/afflictions.js';

const round = (value, places = 4) => (Number.isFinite(value) ? Number(value.toFixed(places)) : 0);
const vector = (v) => (Array.isArray(v) && v.length >= 3 ? [round(v[0]), round(v[1]), round(v[2])] : null);

/** One event's record, or null where neither view reads it. */
export function lookBlow(event) {
  if ((event.kind !== 'landed' && event.kind !== 'blocked') || event.target === 'shield' || !event.point) return null;
  const edge = (event.cut ?? 0) + (event.pierce ?? 0);
  return {
    kind: event.kind, time: event.time, attacker: event.attacker ?? -1, defender: event.defender ?? -1, target: event.target ?? '',
    point: vector(event.point), normal: vector(event.normal) ?? [0, 0, 0], impulse: round(event.impulse ?? 0), speed: round(event.speed ?? 0),
    edge: round(edge),
    // (main.js 2425-2431: a landed blow of a weapon whose edge or point went in)
    blade: Boolean(event.kind === 'landed' && event.target && event.weapon && edge > 4),
  };
}

/** The man played, as the fade, the afflictions and the two marks read him and the men about him; null with nobody played. */
export function lookPlayer(world, player) {
  if (!player) return null;
  const up = player.state === 'up';
  const live = player.state !== 'out';
  const bar = staminaBar(player.stamina);
  const peril = [];
  const execute = [];
  for (const man of world.fighters) {
    if (man === player) continue;
    if (up && man.state === 'up' && undeflectable(man, player)) peril.push(man.id);
    if (up && !player.finisher && executable(world, man)) {
      const out = man.body.lengths.headRadius;
      const yaw = man.yaw ?? 0;
      execute.push({
        id: man.id, left: round(Math.max(0, Math.min(1, (man.executableUntil - world.time) / WORLD.deflect.big.open))),
        // (executemark.js: on his face, from the head's centre toward where he faces, at eye height)
        at: [round(man.x[P.head * 3] + Math.cos(yaw) * out * 1.05), round(man.x[P.head * 3 + 1] + out * 0.15), round(man.x[P.head * 3 + 2] - Math.sin(yaw) * out * 1.05)],
      });
    }
  }
  return {
    fade: round(player.player ? fadeOf(player) : 0), fill: round(bar.fill), debt: round(bar.debt),
    sick: round(live ? nauseaOf(player) : 0), heave: round(live ? heaveOf(player, world.time) : 0), chill: round(live ? chillOf(player) : 0),
    cap: round(1 - staminaCeiling(player)), peril, execute,
  };
}
