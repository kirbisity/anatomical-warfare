// Module load hooks for the AI cluster's goldens (ai-fns.mjs, ai-readers.mjs; slice C8a; ai-world.mjs, slice C8b; ai-think.mjs, C8b parts 2 to 5 and C8b6): nothing is written to src/. As Node loads one of the
// cluster's modules, the file's content hash (sha256 of the text on disk with LF line ends) is checked against the frozen source's, the text
// Node is handed must begin with that file (a hook registered before these, probe/hooks.mjs, may only have appended to it), and one statement
// is appended that hands the module's private functions to `globalThis.__aiFnsExpose(module, { name: fn, ... })` (read only: the functions
// themselves, nothing replaced or called). With no __aiFnsExpose set the appended code does nothing.

import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';

const textHash = (text) => createHash('sha256').update(text.replace(/\r\n/g, '\n')).digest('hex');

const PATCHES = {
  'src/ai.js': {
    sha256: 'bae8a6bb6e8daf4f743088193a11ccd202f0876ae3fbfc305f56cfc374b7fb05',
    names: ['pickWeighted', 'levelGap', 'trait', 'phaseLength', 'strikesWithHead', 'capKnot', 'standingWeighed', 'lungeReach', 'blowThrough', 'sensedWorth', 'ARMOUR_DRAWS', 'disciplineOf', 'lethality', 'ringBout', 'heldByMine', 'halfGuards', 'halfGripTaken', 'ledNear', 'atFieldEdge', 'closingSpeed', 'chooseStrategy', 'menAround', 'thinkSlot', 'owedBeforeSlot', 'doctrineMiddle', 'appointGeneral', 'nearestTo', 'holdsFire', 'keepElbowRoom', 'strayFromLeader', 'fromMyLeader', 'pickDefence', 'giveUpGuard', 'leavesHeld', 'shootsAt', 'feel', 'switchMix', 'cadenceOf', 'comradeWentIn', 'waitsOnPoint', 'headReach', 'wayBlocked', 'chokeUp', 'fallenSeen', 'knotWeight', 'enrage', 'leaveField', 'comeBack', 'standStill', 'breaks', 'followsRunners', 'leanForLane', 'heldTooLong', 'room', 'crawlTarget', 'pushCost', 'timedBeat', 'breakOff', 'restAfterAttack', 'perceptionOf', 'perceivedBy', 'pursuedByOthers', 'brokenArms', 'horseFailing', 'battleField', 'inSight', 'heldByMyBrush', 'uphillStrafe', 'wayRound', 'teamSpacing', 'lineBlocked', 'waitingTurn', 'strengthNow', 'fallenFromCommand', 'keepGenerals', 'keepLeaders', 'keepSides', 'springAmbush', 'keepShock', 'keepBraces', 'shakeComrades', 'recoilFrom', 'guardingAgainst', 'takeUpStandard', 'keepPlace', 'keepByGeneral', 'generalCharging', 'drawAfterVolley', 'countHeads', 'recountHead', 'standingOf', 'farFromFoes', 'unaware', 'roundFallen'],
  },
  'src/command.js': { sha256: '68ef805d09a1a2ae03c8a02862350eea5cd662395f5f2699f0b3b0e5beaa23c2', names: ['commandApart', 'oneShape', 'crescentShape', 'meanOf', 'turnedToward', 'commandAt', 'startPlaces', 'enemyLine', 'wayToEnemy', 'shutBehind', 'inStateToHear', 'withinReach', 'goToPlace'] },
  'src/formation.js': { sha256: '1928488aedb7966d50380948767d8a37b2c4929d9f33dcb9874baad4bf418ecc', names: ['dot', 'rankOf', 'at', 'holding', 'fighting', 'slotsMiddle', 'ringOf', 'walkingGap', 'shoots', 'shotRanks', 'retireShooters', 'relieveWounded', 'relieveSpent', 'behindInFile', 'aheadInFile', 'swapSlots', 'closeRanks', 'relieveShooters'] },
  'src/finisher.js': { sha256: '004e5638f1cfa813cdb61832cd1655b35f56ecd28f915e462370c67d5fc39dd9', names: ['handFrom', 'swingAcross', 'scaleHarm', 'within', 'logFinisher', 'executionProfile', 'homeSince', 'struckSince', 'brokenOff', 'pinWeightOn'] },
  'src/riding.js': { sha256: '41d80d9a43fe6e57b453513b665e73e6d3fd524ab0f7626098d21f6e72fd4a71', names: ['aheadOf', 'leftwardOf', 'headingOf', 'weightedPick', 'bearing', 'groundVelocity', 'drawPass', 'keepPatience', 'roundOwnFoot', 'wheelPace', 'swordSide', 'markZone'] },
  'src/doctrine.js': { sha256: '9ad91390f906b3c84d4b35f3d4d70ba65927143f7a200700bad888e172bb98f8', names: ['docApart', 'docHeading', 'docAt', 'docUp', 'laneClear', 'inHedge', 'rideTo', 'nearestFoe', 'packedAbout', 'footNear'] },
  'src/lastgate.js': { sha256: '5abc69b3fd77ab44bb42c50c5421b4a72bba24d35e4b51f6f2571fd6da0b9374', names: ['lgMode', 'lgApart', 'lgHips', 'lgAt'] },
  'src/fearmap.js': { sha256: 'd07f142b0fbe2ffa4bc2349121f82319ec498a1469a4096edb65094c034b5f14', names: ['makeFearMap'] },
  'src/battlegeneral.js': { sha256: '931cd949ca3e72e9d03b8e08fc6441366c1468268b2d420ccc0ab3611455d061', names: ['spotOf', 'freshName'] },
};

let repoRoot = null;

export async function initialize(data) {
  repoRoot = data.repoRoot.replace(/\\/g, '/').replace(/\/$/, '');
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!url.startsWith('file:')) return result;
  const path = decodeURIComponent(new URL(url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
  const lower = path.toLowerCase();
  const root = repoRoot.toLowerCase();
  if (!lower.startsWith(`${root}/`)) return result;
  const repoPath = path.slice(root.length + 1);
  const patch = PATCHES[repoPath];
  if (!patch) return result;
  const file = readFileSync(path, 'utf8').replace(/\r\n/g, '\n');
  const hash = textHash(file);
  if (hash !== patch.sha256) throw new Error(`ai-fns hooks: ${repoPath} has sha256 ${hash}, written for ${patch.sha256} (the frozen source's)`);
  const source = (typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8')).replace(/\r\n/g, '\n');
  if (!source.startsWith(file)) throw new Error(`ai-fns hooks: ${repoPath} was changed by another hook, not only appended to`);
  const module = repoPath.replace(/^src\//, '').replace(/\.js$/, '');
  const appended = `\n;{ const __expose = globalThis.__aiFnsExpose; if (__expose) __expose(${JSON.stringify(module)}, { ${patch.names.join(', ')} }); }\n`;
  return { ...result, source: source + appended, shortCircuit: true };
}
