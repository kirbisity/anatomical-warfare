// The menu tests' golden: the war cards as the source's own battleBranches(SCENARIOS) computes them (Node 22).
// Run from anywhere: node unity/Tools~/export-menu-golden.mjs
// Writes unity/Assets/Hacs/Menu/Tests/Golden/wars.json: the cards in order, each with its key, years, battle keys and emblem keys.
// The C# test (CatalogTests.WarCardsMatchTheSource) compares MenuCatalog.Wars() (read from the exported catalog.json) with it, so
// the order, the filtering, the counts, the years and the emblems are checked against the source's function, not against the export.
// Stable output (source order, 2-space indent, LF, trailing newline): a re-run on the same source is byte-identical.

import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const out = join(root, 'unity', 'Assets', 'Hacs', 'Menu', 'Tests', 'Golden');
const load = (path) => import(pathToFileURL(join(root, path)).href);

const { battleBranches } = await load('src/battlebranches.js');
const { SCENARIOS } = await load('src/scenarios.js');

const wars = battleBranches(SCENARIOS).map((branch) => ({
  key: branch.key,
  years: { en: branch.years?.en ?? '', zh: branch.years?.zh ?? '' },
  battles: branch.battles,
  emblems: branch.emblems,
}));

mkdirSync(out, { recursive: true });
const data = { version: 1, source: 'unity/Tools~/export-menu-golden.mjs', wars };
writeFileSync(join(out, 'wars.json'), `${JSON.stringify(data, null, 2)}\n`, { encoding: 'utf8' });
console.log(`${wars.length} wars, ${wars.reduce((n, war) => n + war.battles.length, 0)} battles`);
