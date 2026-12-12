// Golden data for slice B3-S1 (the functions the story's data holds: src/story/chapters/, deploy.js STORY_DEPLOY_WORDS.ordered), from the
// live source:
//   node unity/Tools~/golden/story-when.mjs [--check]  -> unity/Assets/Hacs/Sim/Tests/Golden/story-when.json
// With --check the file is made again in memory and compared byte for byte with the one on disk (run.mjs).
//
// Every function, under the key gen-story.mjs gives it (`<id><path>`, the nearest object above it with an id; the table's path where there is
// none), asked of every life in `lives` with every outcome in `outcomes` (life-major), as the runner asks a `when` (fn(life, outcome)). Each
// answer is one character of `answers[key]`: t true, f false, x a TypeError thrown (anything else thrown stops this script), o any other
// value, whose JSON.stringify is the next of `values[key]`. The lives: story-chapters.test.js's four for each chapter, and around them the
// cases a card turns on (each grade on the ladder with its merit, promoted this chapter already, comrades dead in this chapter's battle, by
// execution, in an earlier one or not joined yet, flags and family on and off) and rubbish (null, a comrades object, a null comrade, string
// fields). Each life and outcome is its JSON text ("undefined" for undefined), so the C# test asks the same values.

import { load, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`story-when golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const chapters = await load('src/story/chapters/index.js');
const deploy = await load('src/story/deploy.js');
const { STORY_RANKS } = await load('src/story/ranks.js');
const { CHAPTERS, COMRADES } = chapters;

// ---- the functions, keyed as gen-story.mjs keys them ------------------------------------------------------------------------------
const functions = {};
function walk(value, path, at) {
  if (typeof value === 'function') {
    functions[at ? `${at.id}${at.rel}` : path] = value;
    return;
  }
  if (Array.isArray(value)) value.forEach((v, i) => walk(v, `${path}[${i}]`, at && { id: at.id, rel: `${at.rel}[${i}]` }));
  else if (value !== null && typeof value === 'object') {
    const here = typeof value.id === 'string' ? { id: value.id, rel: '' } : at;
    for (const key of Object.keys(value)) walk(value[key], `${path}.${key}`, here && { id: here.id, rel: `${here.rel}.${key}` });
  }
}
walk(deploy.STORY_DEPLOY_WORDS, 'STORY_DEPLOY_WORDS', null);
for (const name of ['CHAPTERS', 'COMRADES', 'FLASHBACKS', 'STORY_FAMILY', 'STORY_HERO', 'INTERLUDES']) walk(chapters[name], name, null);

// ---- the lives ---------------------------------------------------------------------------------------------------------------------
const FLAGS = { keptLetter: true, letterRead: true, married: true, jinExecuted: true, finished: true, drove: true, helpedOldMan: true, waitedForAhe: true, silentForDead: true };
const OTHER_FLAGS = { buriedBrother: true, buriedOnFlats: false, petition: true, watchedJin: true, stayedIn: true, spared: true, killedForHeads: true, letDiggersGo: true, aheWarmedHands: true, toldSonTrade: true, toldSonNone: true, single: true };
const lives = [];
for (const chapter of CHAPTERS) {
  const n = chapter.n;
  const comrades = (alive) => COMRADES.map((each) => ({ id: each.id, name: each.name, alive, bond: 0, rank: 'soldier', diedAt: alive ? null : { chapter: n, how: 'battle' } }));
  // story-chapters.test.js:31 lives(chapter).
  lives.push({ chapter: n, rank: 'soldier', comrades: comrades(true), flags: {}, family: {} });
  lives.push({ chapter: n, rank: 'officer', comrades: comrades(false), flags: FLAGS, family: { wife: true, son: true, daughter: true } });
  lives.push({ chapter: n });
  lives.push({});
  // Each grade, with merit short of it, at it and past it.
  STORY_RANKS.forEach((rank, i) => lives.push({ chapter: n, grade: rank.id, rank: rank.scope, merit: [0, 4, 100][i % 3], promotions: [], comrades: comrades(true), flags: {} }));
  // Promoted in this chapter already; and a scope set alone (an old save).
  lives.push({ chapter: n, grade: 'jiazhang', rank: 'soldier', merit: 100, promotions: [{ chapter: n, rank: 'jiazhang', how: 'merit' }], flags: {} });
  lives.push({ chapter: n, rank: 'squadLeader', merit: 100, flags: OTHER_FLAGS, family: { wife: true } });
  // The comrades each in another state: alive, fallen in this battle, executed in it, fallen in an earlier one; one listed before he joins.
  const states = [null, { chapter: n, how: 'battle' }, { chapter: n, how: 'executed' }, { chapter: n - 1, how: 'battle', year: 1590 }];
  lives.push({ chapter: n, comrades: COMRADES.map((each, i) => ({ id: each.id, alive: states[i % 4] === null, diedAt: states[i % 4] })), flags: { keptLetter: true }, family: { son: true } });
  lives.push({ chapter: n, comrades: COMRADES.map((each, i) => ({ id: each.id, alive: states[(i + 1) % 4] === null, diedAt: states[(i + 1) % 4], joins: 1 })), flags: { married: true }, family: { daughter: true } });
  lives.push({ chapter: n, comrades: COMRADES.map((each, i) => ({ id: each.id, alive: i % 2 === 0, diedAt: i % 2 === 0 ? null : { chapter: 2, how: 'battle' } })), flags: { waitedForAhe: true, letterRead: false }, family: { daughter: true, son: false } });
}
// Rubbish: the readers' own guards (life?.x) and the TypeErrors where there are none.
lives.push(null, undefined, { chapter: 3, comrades: {} }, { chapter: 3, comrades: [null] }, { chapter: '3', comrades: [{ id: 'jin', alive: false, diedAt: { chapter: '3' } }] },
  { chapter: 5, flags: 'flags', family: 'family', rank: 'general' }, { chapter: 4, grade: 'bazong', rank: 'officer', merit: 1e9 }, { chapter: 6, promotions: 'none', merit: 50 },
  { chapter: 7, comrades: [{ id: 'jin', alive: false, diedAt: null }, { id: 'ye', alive: 0 }, { id: 'wang' }] });

const ALL_DEAD = Object.fromEntries(COMRADES.map((each) => [each.id, 'dead']));
const outcomes = [undefined, null, {}, { hero: 'alive', leftPlace: false, comrades: {} }, { hero: 'out' }, { hero: 'alive', leftPlace: true, comrades: ALL_DEAD },
  { hero: 'alive', won: true, comrades: { zhu: 'dead', ye: 'out', jin: 'alive', lou: 'alive' } }, { hero: 'alive', superiorFell: true }, { hero: 'fled', leftPlace: true }, 'out'];

// ---- the answers -------------------------------------------------------------------------------------------------------------------
const answers = {};
const values = {};
for (const [key, fn] of Object.entries(functions)) {
  let text = '';
  const seen = [];
  for (const life of lives) {
    for (const outcome of outcomes) {
      let result;
      try {
        result = fn(life, outcome);
      } catch (error) {
        if (!(error instanceof TypeError)) throw error;
        text += 'x';
        continue;
      }
      if (result === true) text += 't';
      else if (result === false) text += 'f';
      else {
        text += 'o';
        seen.push(JSON.stringify(result) ?? 'undefined');
      }
    }
  }
  answers[key] = text;
  if (seen.length > 0) values[key] = seen;
}

const asText = (value) => JSON.stringify(value) ?? 'undefined';
writeGolden('story-when', { lives: lives.map(asText), outcomes: outcomes.map(asText), answers, values });
console.log(`story-when.json: ${Object.keys(functions).length} functions x ${lives.length} lives x ${outcomes.length} outcomes`);
