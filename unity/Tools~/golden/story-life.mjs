// Golden data for slice B3-S1 (story mode's life, src/story/life.js), from the live source:
//   node unity/Tools~/golden/story-life.mjs [--check]  -> unity/Assets/Hacs/Sim/Tests/Golden/story-life.json
// With --check the file is made again in memory and compared byte for byte with the one on disk (run.mjs).
//
// The men a life draws, in the order it draws them: each run makes a life (storyNewLife: the hero, from its seed or, with none, from
// storyHash(`hero:${lives}`) ^ the record's length) and enters the eight chapters in turn with chapters/index.js COMRADES (storyEnterChapter:
// each comrade drawn from storyHash(`${seed}:${id}`) as he joins); at each chapter, storyHeroInputs(life) and storyComradeFighter of every
// comrade in the chapter's year. Then the life is ended and begun anew (storyDie, storyBeginAnew: the next man's seed from the record), and
// its save text (JSON.stringify, storySave's) is kept at each end. Each value is `{ json, bits }`: JSON.stringify(value), and the same with
// every number as run.mjs f64 ("<JS text> <bits hex>"), so -0, NaN and the infinities are told apart and every double is exact.
// `luck`: storyLuckText over odds from 1 to past 1e21 (toLocaleString's digits), each with its percent.
// `hashes`: storyHash over texts past the ASCII the data gives it (a surrogate pair, lone surrogates, CJK). life.js does not export it, so
// its own text is read from the live file and evaluated.

import { readFileSync } from 'node:fs';
import { f64, load, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`story-life golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const L = await load('src/story/life.js');
const { CHAPTERS, COMRADES, STORY_FAMILY, STORY_HERO } = await load('src/story/chapters/index.js');

const bitsOf = (key, value) => (typeof value === 'number' ? f64(value) : value);
const both = (value) => ({ json: JSON.stringify(value) ?? null, bits: JSON.stringify(value, bitsOf) ?? null });

// The runs: a seed (null: the life's own hash), and whether the chapters' family and hero are given.
const RUNS = [
  { seed: 1, family: true, hero: true },
  { seed: 7, family: false, hero: false },
  { seed: null, family: true, hero: true },
  { seed: -42, family: true, hero: false },
  { seed: 2654435769, family: false, hero: true },
];

const runs = RUNS.map((run) => {
  const options = { seed: run.seed, ...(run.family ? { family: STORY_FAMILY } : {}), ...(run.hero ? { hero: STORY_HERO } : {}) };
  let life = L.storyNewLife(null, options);
  const made = both(life);
  const chapters = CHAPTERS.map((chapter) => {
    L.storyEnterChapter(life, chapter, { comrades: COMRADES });
    return {
      n: chapter.n,
      hero: both(L.storyHeroInputs(life)).bits,
      comrades: life.comrades.map((comrade) => both(L.storyComradeFighter(comrade, chapter.year)).bits),
    };
  });
  // His later years, greying: an explicit year each (the 16-year floor, his prime, old age).
  const years = [1570, 1590, 1610, 1630, 1660].map((year) => both(L.storyHeroInputs(life, year)).bits);
  const entered = both(life).json;
  // He dies in the last chapter, and a new man begins (no seed: the next life's own).
  L.storyDie(life, { where: { zh: '浑河', en: 'the Hun River' }, kind: 'battle' });
  const dead = both(life).json;
  life = L.storyBeginAnew(life, run.family ? { family: STORY_FAMILY } : {});
  L.storyEnterChapter(life, CHAPTERS[0], { comrades: COMRADES });
  return { seed: run.seed, family: run.family, hero: run.hero, made, chapters, years, entered, dead, anew: both(life).json };
});

const ODDS = [1, 1.5, 2, 3, 7, 48, 99.94, 99.96, 100, 101.5, 1234.5, 99999.5, 1234567, 1e15 + 0.5, 1e21, 2.5e22, NaN];
const luck = ODDS.map((odds) => ({ odds: f64(odds), text: both(L.storyLuckText({ odds, percent: 100 / odds })).json }));

const hashText = readFileSync(new URL('../../../src/story/life.js', import.meta.url), 'utf8').match(/^function storyHash\(text\) \{\r?\n[\s\S]*?\r?\n\}\r?\n/m);
if (!hashText) throw new Error('life.js: function storyHash(text) not found');
const storyHash = new Function(`${hashText[0]}return storyHash;`)();
const TEXTS = ['1:lou', 'a\u{1F600}', '\u{1F600}\u{1F600}:lou', 'x\uD83D', '\uDE00x', '\uD83D\uD83D\uDE00', '\u6D51\u6CB3:1', ''];
const hashes = TEXTS.map((text) => ({ text, hash: storyHash(text) }));

writeGolden('story-life', { runs, luck, hashes });
console.log(`story-life.json: ${runs.length} runs, ${runs.reduce((n, run) => n + run.chapters.reduce((m, c) => m + 1 + c.comrades.length, 0), 0)} men read, ${luck.length} luck texts, ${hashes.length} hashes`);
