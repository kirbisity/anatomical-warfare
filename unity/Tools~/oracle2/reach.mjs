// ORACLE-2 (slice O2-4a): which source lines a job ran. probe/counts.mjs counts named functions of the mechanism modules; the lines the
// x1 jobs are made to reach (FIX-1's Q2, Q3, Q5, FIX-2's Q7 and Q8a, a horse, a landing) are inside functions, so this hook counts them
// the same way: the source's text, as Node loads it, gets one counting statement at each anchor (the anchor's text found exactly once in
// its file, else it throws), adding one to `globalThis.__hacsReach['<point>']` when that object is set. A counting statement reads the
// function's own locals and calls only pure functions of the source (fleshStretch, protectionAt, floorUnder): nothing is written but the
// count. Nothing on disk changes (src/ is the source's, imported). Used only by `ledger.mjs --set x1 --reach`, never in a ledger's fight.
//
//   import { registerReach } from './reach.mjs'; registerReach();   then load the source (with probe/counts.mjs registerCounts() beside it)
//
// POINTS: each { key, file, anchor, where: 'after' | 'before', counts: { point: JS condition } }; a point's condition is evaluated where
// the statement stands.

import { register } from 'node:module';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

export const POINTS = [
  // Q2 (D44): physics.js:9286, a low kick or a knee met by the check at the leg.
  {
    file: 'src/physics.js', where: 'after',
    anchor: "  const checked = onLeg && defender.intent.check && capsule.key[0] === 'l';\n",
    counts: { 'q2.checkedImpact': 'checked' },
  },
  // Q2 (D44): physics.js:9415, the shin's bending (`through`): reached, on a check, on rigid armour; would the fix's through break it.
  {
    file: 'src/physics.js', where: 'after',
    anchor: '  const through = fleshStretch(theirs) / fleshStretch(theirs + own);\n',
    counts: {
      'q2.through': 'true',
      'q2.throughChecked': "event.effects.includes('checked')",
      'q2.throughRigid': 'rigid',
      // The fix's bending (fleshStretch(meets.depth) for the struck flesh) past the fracture load where the source's is not: the job differs.
      'q2.fixBreaks': "!attacker.broken.has(`${side}Knee`) && (peakForce * through * covered * bendShare(body, key, null, own) > body.fracture.Shank) !== (peakForce * (fleshStretch(meets.depth) / fleshStretch(theirs + own)) * covered * bendShare(body, key, null, own) > body.fracture.Shank)",
      // (a `Max` key keeps the largest value, not a count: the fix's bending over the fracture load, how near a break it comes)
      'q2.fixRatioMax': 'peakForce * (fleshStretch(meets.depth) / fleshStretch(theirs + own)) * covered * bendShare(body, key, null, own) / body.fracture.Shank',
    },
  },
  {
    file: 'src/physics.js', where: 'after',
    anchor: '    breakJoint(world, attacker, `${side}Knee`, key);\n',
    counts: { 'q2.shinBroken': 'true' },
  },
  // Q3 (D45): physics.js:9405, a knee's own cover (share above 0 here): reached; the thigh's knee end and the shank's top read otherwise.
  {
    file: 'src/physics.js', where: 'after',
    anchor: '  const covered = 1 - (protectionAt(body.gear, `${side}Shank`, knee ? 0 : at).blunt ?? 0);\n',
    counts: {
      'q3.knee': 'knee',
      'q3.kneeDiffers': 'knee && (protectionAt(body.gear, `${side}Thigh`, 1).blunt ?? 0) !== (protectionAt(body.gear, `${side}Shank`, 0).blunt ?? 0)',
    },
  },
  // Q5 (D46): chip's three calls (physics.js:10703, :11003, :11260), each when it runs; `Off`: the blade that met is not fighter.weapon.
  {
    file: 'src/physics.js', where: 'before',
    anchor: '  if (wspec.brittle && (protection.cut ?? 0) >= BLADES.chipsOn && mix.cut + mix.pierce > 0.2) chip(world, attacker);\n',
    counts: {
      'q5.chipArmour': 'wspec.brittle && (protection.cut ?? 0) >= BLADES.chipsOn && mix.cut + mix.pierce > 0.2',
      'q5.chipArmourOff': 'wspec.brittle && (protection.cut ?? 0) >= BLADES.chipsOn && mix.cut + mix.pierce > 0.2 && weapon !== attacker.weapon',
    },
  },
  {
    file: 'src/physics.js', where: 'before',
    anchor: "  if (weaponStrike && defender.shield?.spec.look === 'steel') chip(world, attacker);\n",
    counts: {
      'q5.chipShield': "weaponStrike && defender.shield?.spec.look === 'steel'",
      'q5.chipShieldOff': "weaponStrike && defender.shield?.spec.look === 'steel' && striker.weapon !== attacker.weapon",
    },
  },
  {
    file: 'src/physics.js', where: 'before',
    anchor: '    if (a.spec.brittle && !b.spec.brittle) chip(world, first);\n',
    counts: {
      'q5.chipClash': '(a.spec.brittle && !b.spec.brittle) || (b.spec.brittle && !a.spec.brittle)',
      'q5.chipClashOff': '(a.spec.brittle && !b.spec.brittle && a !== first.weapon) || (b.spec.brittle && !a.spec.brittle && b !== second.weapon)',
    },
  },
  // Q7: physics.js:4765, floorBelow's floor on fieldworks: on works; a foot away from x = 0; the floor there not the centre line's.
  {
    file: 'src/physics.js', where: 'before',
    anchor: '  return floorUnder(fighter.arena, z);\n',
    counts: {
      'q7.works': 'Boolean(fighter.arena?.works)',
      'q7.worksAway': 'Boolean(fighter.arena?.works) && Math.abs(x) > 1',
      'q7.worksDiffers': 'Boolean(fighter.arena?.works) && floorUnder(fighter.arena, z, x, y) !== floorUnder(fighter.arena, z)',
    },
  },
  // Q8a: mounted.js:2239, friendlyAvoid's in-the-path test: reached (a comrade ahead), and where `clear` in metres answers otherwise.
  {
    file: 'src/physics/mounted.js', where: 'before',
    anchor: '    if (along > 0 && Math.abs(side) < spec.clear) speed = ',
    counts: {
      'q8.ahead': 'along > 0',
      'q8.differs': 'along > 0 && (Math.abs(side) < spec.clear) !== (Math.abs(side) < clear)',
    },
  },
  // A horse stepped (mounted.js:376), a man landing a jump (physics.js:4957).
  { file: 'src/physics/mounted.js', where: 'after', anchor: 'export function stepHorse(world, horse, h) {\n', counts: { 'horse.step': 'true' } },
  { file: 'src/physics.js', where: 'after', anchor: 'function landJump(world, fighter, speed, floor) {\n', counts: { 'leap.land': 'true' } },
];

/** One counting statement: each point's condition, counted when true. */
const statement = (counts) => {
  const lines = Object.entries(counts).map(([point, condition]) => (point.endsWith('Max')
    ? `__hacsReach[${JSON.stringify(point)}] = Math.max(__hacsReach[${JSON.stringify(point)}] ?? 0, (${condition}) || 0);`
    : `if (${condition}) __hacsReach[${JSON.stringify(point)}] = (__hacsReach[${JSON.stringify(point)}] ?? 0) + 1;`));
  return `{ const __hacsReach = globalThis.__hacsReach; if (__hacsReach) { ${lines.join(' ')} } }\n`;
};

/** The module's text with its points' statements put in; throws if an anchor is not found exactly once. */
export function reachModule(repoPath, text) {
  let out = text;
  // (a checkout may hold the source with CRLF line ends, git's autocrlf: the anchors are read with the file's own)
  const eol = text.includes('\r\n') ? '\r\n' : '\n';
  for (const point of POINTS.filter((each) => each.file === repoPath)) {
    const anchor = point.anchor.replace(/\n/g, eol);
    const found = out.split(anchor).length - 1;
    if (found !== 1) throw new Error(`oracle2 reach: ${repoPath}: anchor found ${found} times, expected once: ${JSON.stringify(point.anchor.slice(0, 80))}`);
    out = out.replace(anchor, () => (point.where === 'after' ? anchor + statement(point.counts) : statement(point.counts) + anchor));
  }
  return out;
}

/** Every point's key, in POINTS' order. */
export const POINT_KEYS = POINTS.flatMap((point) => Object.keys(point.counts));

// ---- the Node hooks (module.register) ---------------------------------------------------------------------------------------------

let repoRoot = null;
const FILES = new Set(POINTS.map((point) => point.file));

export async function initialize(data) {
  repoRoot = data.repoRoot.replace(/\\/g, '/').replace(/\/$/, '');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.startsWith('file:')) return result;
  const path = decodeURIComponent(new URL(url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
  const root = repoRoot.toLowerCase();
  if (!path.toLowerCase().startsWith(`${root}/`)) return result;
  const repoPath = path.slice(root.length + 1);
  if (!FILES.has(repoPath)) return result;
  const source = typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8');
  return { ...result, source: reachModule(repoPath, source), shortCircuit: true };
}

/** Registers the reach counters (before the source's first import). */
export function registerReach() {
  const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
  register('./reach.mjs', import.meta.url, { data: { repoRoot: root } });
}
