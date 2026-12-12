// Golden data for slice B3-S's words (Game/Words/Words.cs GameWords, over WordsTables.g.cs): node unity/Tools~/golden/words.mjs [--check]
// src/i18n/words.js t, pick, tname and getLang run in the source's default language ('en', words.js:10: the simulation's, fixed so;
// delegated 2026-12-11), on every key the modes ask for (gen-words.mjs's) with each placeholder of its English given a var of each kind
// t meets (a string, a number written as JS writes it, a boolean, null, undefined), then with none given, then with no vars at all; and
// fillVars' edges (a name the vars lack, an unknown key); pick of a string, of nothing and of { en, zh }; tname of a
// name, of nothing and of { en, zh }.

import { f64, load, root, writeGolden } from './run.mjs';

const { t, pick, tname, getLang } = await load('src/i18n/words.js');
const { UI } = await load('src/i18n/ui.js');
if (getLang() !== 'en') throw new Error(`golden/words: the language in force is ${getLang()}, not the source's default 'en'`);

// The keys: those gen-words.mjs writes (read from the committed table's Keys(): the generator's own scan, so the two cannot drift apart
// unless its --check fails too).
const { readFileSync } = await import('node:fs');
const { join } = await import('node:path');
const table = readFileSync(join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core', 'Game', 'Words', 'WordsTables.g.cs'), 'utf8');
const keys = [...table.matchAll(/^ {12}("[^"]+"),$/gm)].map((m) => JSON.parse(m[1]));
if (!keys.length) throw new Error('golden/words: no keys in WordsTables.g.cs');

/** A var as the golden writes it: [name, kind, value] ('s' a string, 'n' a number "<JS text> <bits hex>", 'b' a boolean, 'null', 'u' undefined: null). */
const KINDS = [
  ['s', 'Wat the Miller'],
  ['n', 3],
  ['n', 0.1 + 0.2],
  ['n', -0],
  ['n', 1e21],
  ['b', true],
  ['null', null],
  ['u', undefined],
];

const cases = [];
for (const key of keys) {
  const names = [...new Set([...UI[key].en.matchAll(/\{(\w+)\}/g)].map((m) => m[1]))];
  cases.push({ key, vars: null, text: t(key) });
  cases.push({ key, vars: [], text: t(key, {}) });
  KINDS.forEach(([kind, value], at) => {
    const vars = Object.fromEntries(names.map((name) => [name, value]));
    if (!names.length && at > 0) return;
    cases.push({ key, vars: names.map((name) => [name, kind, kind === 'n' ? f64(value) : value === undefined ? null : value]), text: t(key, vars) });
  });
}
// fillVars' edges: a name the vars lack is left as written; an unknown key is the key itself (filled or not).
cases.push({ key: 'level.putOn', vars: [['other', 's', 'x']], text: t('level.putOn', { other: 'x' }) });
cases.push({ key: 'no.such.key', vars: null, text: t('no.such.key') });
cases.push({ key: 'no.such.key', vars: [['n', 'n', f64(1)]], text: t('no.such.key', { n: 1 }) });

const picks = [
  { en: 'Hide', zh: '藏身', text: pick({ en: 'Hide', zh: '藏身' }) },
  { en: '', zh: '空', text: pick({ en: '', zh: '空' }) },
  { en: null, zh: '只有中文', text: pick({ zh: '只有中文' }) },
  { string: 'plain', text: pick('plain') },
  { string: null, text: pick(null) },
];
const names = [
  { name: 'Wang Da', text: tname('Wang Da') },
  { name: 'Knights Templar — mail, surcoat and great helm', text: tname('Knights Templar — mail, surcoat and great helm') },
  { name: null, text: tname(null) },
  { en: 'Hide', zh: '藏身', text: tname({ en: 'Hide', zh: '藏身' }) },
];

writeGolden('words', { lang: getLang(), keys, cases, picks, names });
console.log(`golden/words: ${keys.length} keys, ${cases.length} calls of t`);
