// Module load hook for the armour sweep golden (arms-guard.mjs, REVIEW-2's F3): nothing is written to src/. As Node loads src/physics.js,
// the file's content hash (sha256 of the text on disk with LF line ends) is checked against the frozen source's, and, in memory:
//  - each exit of kitGuardAt (physics.js:1036) names itself to `globalThis.__hacsGuardExit(name)` as it returns (a comma expression ahead of
//    the returned value, or round each arm of the one conditional return), where that is set; with none set the exits call nothing;
//  - the private wornProtection (physics.js:1086), which the sweep calls as the source's own function, is handed out as
//    `globalThis.__hacsGuard.wornProtection` by a line added after the module's text (a function declaration is hoisted).
// Every text replaced must occur exactly once in kitGuardAt; the hash pins the text it was written for.
//
// The nine exits, in the source's order (each `return` of kitGuardAt; the conditional return by its two arms; the last return by where its
// `own` came from):
//   handCover     :1044  the hand, no region named for it, the kit's hand cover over it
//   namedUndrawn  :1063  a region the kit names, on a part the table draws, nothing drawn at the place (uncovered)
//   footBare      :1066  the foot, no region named, no foot cover drawn (uncovered)
//   unarmoured    :1070  no region named, the part drawn, no armour over the place (uncovered)
//   coveredStuff  :1072  no region named, the armour over the place another stuff than the kit's own (COVERED_STUFF)
//   kitItself     :1076  no region at all, the kit's `deflects` undefined: gear.protection itself
//   kitDeflects   :1076  no region at all: the kit's protection with its `deflects`
//   ownNamed      :1078  the region named for the part (regions[key] or regions[part]; the hand's)
//   ownRegion     :1078  no region named: the kit's region for the bullet's zone (head, torso, limb)

import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';

const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

const PHYSICS_SHA256 = 'f3a76f48515a1ec7987479e030ecc027cfc6545e3f1d70a062c37c08bb2b7ced';

const EXIT = (name) => `globalThis.__hacsGuardExit?.(${JSON.stringify(name)})`;

/** In kitGuardAt's text: each replaced once. */
const REPLACE = [
  ['if (atHand && !named && gear.handCover) return {', `if (atHand && !named && gear.handCover) return ${EXIT('handCover')}, {`],
  ['if (cover[name] && !drawn) return uncovered(gear, part);', `if (cover[name] && !drawn) return ${EXIT('namedUndrawn')}, uncovered(gear, part);`],
  ['if (atFoot && !cover.foot) return uncovered(gear, part);', `if (atFoot && !cover.foot) return ${EXIT('footBare')}, uncovered(gear, part);`],
  ['if (!over) return uncovered(gear, part);', `if (!over) return ${EXIT('unarmoured')}, uncovered(gear, part);`],
  ['if (stuff) return {', `if (stuff) return ${EXIT('coveredStuff')}, {`],
  [
    'if (!own) return gear.deflects === undefined ? gear.protection : { ...gear.protection, deflects: gear.deflects };',
    `if (!own) return gear.deflects === undefined ? (${EXIT('kitItself')}, gear.protection) : (${EXIT('kitDeflects')}, { ...gear.protection, deflects: gear.deflects });`,
  ],
  [
    'return { ...gear.protection, deflects: gear.deflects, bites: undefined, ...own };',
    `return globalThis.__hacsGuardExit?.(named != null ? 'ownNamed' : 'ownRegion'), { ...gear.protection, deflects: gear.deflects, bites: undefined, ...own };`,
  ],
];

let repoRoot = null;

export async function initialize(data) {
  repoRoot = data.repoRoot.replace(/\\/g, '/').replace(/\/$/, '');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.startsWith('file:')) return result;
  const path = decodeURIComponent(new URL(url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
  if (path.toLowerCase() !== `${repoRoot.toLowerCase()}/src/physics.js`) return result;
  const hash = textHash(readFileSync(path, 'utf8'));
  if (hash !== PHYSICS_SHA256) throw new Error(`arms-guard hooks: src/physics.js has sha256 ${hash}, written for ${PHYSICS_SHA256} (the frozen source's)`);
  const source = (typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8')).replace(/\r\n/g, '\n');
  const head = '\nfunction kitGuardAt(gear, capsuleKey, along = null) {\n';
  const start = source.indexOf(head);
  const end = source.indexOf('\n}\n', start);
  if (start < 0 || source.indexOf(head, start + 1) >= 0 || end < 0) throw new Error('arms-guard hooks: kitGuardAt not found once in src/physics.js');
  let body = source.slice(start, end);
  for (const [from, to] of REPLACE) {
    const at = body.indexOf(from);
    if (at < 0 || body.indexOf(from, at + 1) >= 0) throw new Error(`arms-guard hooks: not found once in kitGuardAt: ${from}`);
    body = body.slice(0, at) + to + body.slice(at + from.length);
  }
  const patched = `${source.slice(0, start)}${body}${source.slice(end)}\n;globalThis.__hacsGuard = { wornProtection };\n`;
  return { ...result, source: patched, shortCircuit: true };
}
