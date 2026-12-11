// SRC-1 (PARITY D49 draft): a man in a jump's flight is a pose in a big fight, and floats. The short fight: 36 men in two lines far apart
// (a fight of tier 4: physics.js fightTier, more than WORLD.tiers.coarse = 32), none within WORLD.tiers.engageRange (3 m) of an enemy, so each
// standing man is a proxy (chooseDetail, physics.js:5956 .. 5953). One of them jumps (startJump).
//   - the original (515af919): chooseDetail makes him a proxy again the step after the take-off (nothing of an exchange holds him in full),
//     poseProxy eases his hips to the stance jumpStance sets from the hips themselves (lift = y - desired + tuck), so each beat the hips rise
//     by follow * tuck: ~3.2 m/s, no gravity, and `jump.t > 3` is what ends the flight, 6 m up.
//   - kept in full (world.keepFull, chooseDetail's own hook: what the Unity fix does for a man whose `jump` is set): the flight is the body's
//     own, up and down, a landing.
//   node --test unity/Tools~/battles/src1-float.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';

await import('../probe/register.mjs');
const { loadSource } = await import('../hrpl.mjs');
const S = await loadSource();
const { P, PRESETS } = await import('../../../src/body.js');

function bigFight() {
  const entries = [];
  for (let i = 0; i < 36; i += 1) entries.push({ ...structuredClone(PRESETS.light), corner: i % 2 === 0 ? 'red' : 'blue' });
  const world = S.createWorld(entries, { seed: 1, arena: { halfX: 120, halfZ: 120 } });
  world.fighters.forEach((fighter, i) => S.placeFighter(fighter, (i % 2 === 0 ? -50 : 50) + (i % 3) * 6, (Math.floor(i / 2) - 9) * 10));
  return world;
}

/** Jump the first man and step 3.2 s: the highest his hips go, and the second he came down (null: not by 3.2 s). */
function jumpAndWatch(keepJumper) {
  const world = bigFight();
  const man = world.fighters[0];
  for (let i = 0; i < 30; i += 1) S.step(world, 1 / 60);
  assert.equal(S.fightTier(world), 4, 'a fight of tier 4');
  assert.ok(S.startJump(world, man), 'he jumps');
  let top = 0;
  let landed = null;
  for (let i = 0; i < 192; i += 1) {
    if (keepJumper) world.keepFull = new Set(world.fighters.filter((fighter) => fighter.jump).map((fighter) => fighter.id));
    S.step(world, 1 / 60);
    top = Math.max(top, man.x[P.pelvis * 3 + 1]);
    if (landed === null && !man.jump) landed = (i + 1) / 60;
  }
  console.log('keep', keepJumper, 'top', top.toFixed(2), 'jump over at', landed);
  return { top, landed, detail: man.detail };
}

test('the original: a man who jumps with no enemy near is posed and floats for three seconds, metres up', () => {
  const { top, landed } = jumpAndWatch(false);
  assert.ok(top > 3, `his hips went up to ${top.toFixed(2)} m`);
  assert.ok(landed === null || landed > 2.5, `the flight ended at ${landed} s`);
});

test('kept in full, the same jump is the body\'s own: under 2 m at the top, down and the jump over within two seconds', () => {
  const { top, landed } = jumpAndWatch(true);
  assert.ok(top < 2, `his hips went up to ${top.toFixed(2)} m`);
  assert.ok(landed !== null && landed < 2, `the flight ended at ${landed} s`);
});
