// Exports how the menu picks its posters to unity/Assets/Hacs/Menu/Data/posters.json (Node 22).
// Run from anywhere: node unity/Tools~/export-posters.mjs
// The source rule is: a key (battle, stage, `custom`, `map-<place>`) -> assets/battles/<key>.webp (battlethumbs.js battleThumbUrl).
// Everything is read from the live source modules and the assets folder; output is stable, so a re-run is byte-identical.

import { mkdirSync, readdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const root = join(here, '..', '..');
const out = join(root, 'unity', 'Assets', 'Hacs', 'Menu', 'Data');
const load = (path) => import(pathToFileURL(join(root, path)).href);

const { MENU_POSTERS, MENU_BACKDROP_PACE } = await load('src/menubackdrop.js');
const { BATTLE_BRANCHES, OTHER_BRANCH } = await load('src/battlebranches.js');
const { battleThumbUrl } = await load('src/battlethumbs.js');

// every poster file, by key (the file name without .webp), in name order
const keys = readdirSync(join(root, 'assets', 'battles')).filter((name) => name.endsWith('.webp')).map((name) => name.slice(0, -5)).sort();
for (const key of keys) if (battleThumbUrl(key) !== `assets/battles/${key}.webp`) throw new Error(`source maps ${key} elsewhere: ${battleThumbUrl(key)}`);

const branchPosters = {};
for (const branch of [...BATTLE_BRANCHES, OTHER_BRANCH]) if (branch?.key) branchPosters[branch.key] = branch.poster ?? null;

const data = {
  // key -> file under Posters/ (the source's rule: assets/battles/<key>.webp, here <key>.png)
  files: Object.fromEntries(keys.map((key) => [key, `${key}.png`])),
  // the backdrop's rotation per screen group (menubackdrop.js MENU_POSTERS), and its pace
  menuPosters: MENU_POSTERS,
  backdropPace: MENU_BACKDROP_PACE,
  // a war card's own fallback poster (battlebranches.js `poster`), by war key
  branchPosters,
};
mkdirSync(out, { recursive: true });
writeFileSync(join(out, 'posters.json'), `${JSON.stringify(data, null, 2)}\n`, { encoding: 'utf8' });
