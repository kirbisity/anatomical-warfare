// Fetches the Chinese font of the menus (Noto Sans SC, Regular and Bold) into unity/Assets/StreamingAssets/Fonts/ and checks each file's SHA-256 (Node 22).
// Run once per checkout: node unity/Tools~/setup-cjk-font.mjs        (add --check to only verify what is there)
// The font files are not in git (StreamingAssets/Fonts/ is ignored): this script is the way to have them, as Steam Audio's native library is fetched by its own.
// Without them the game still runs: Chinese text shows as blank boxes where the Latin faces have no glyph, and a warning says to run this (CjkFonts.cs).
//
// Source: github.com/notofonts/noto-cjk (the Noto CJK project's own repository), commit 165c01b46ea533872e002e0785ff17e44f6d97d8,
//   Sans/SubsetOTF/SC/NotoSansSC-Regular.otf and NotoSansSC-Bold.otf (the Simplified Chinese subset of Noto Sans CJK; static weights, 8.3 and 8.5 MB), and the repository's LICENSE.
// Licence: SIL Open Font License 1.1 (free to use, embed and redistribute with a game; the font may not be sold by itself, and the licence text goes with it).
//   The licence is saved beside the fonts as OFL.txt, and listed in unity/THIRD-PARTY.md.

import { spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, renameSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const COMMIT = '165c01b46ea533872e002e0785ff17e44f6d97d8';
const BASE = `https://raw.githubusercontent.com/notofonts/noto-cjk/${COMMIT}`;
const FILES = [
  { name: 'NotoSansSC-Regular.otf', url: `${BASE}/Sans/SubsetOTF/SC/NotoSansSC-Regular.otf`, sha256: 'faa6c9df652116dde789d351359f3d7e5d2285a2b2a1f04a2d7244df706d5ea9', bytes: 8331336 },
  { name: 'NotoSansSC-Bold.otf', url: `${BASE}/Sans/SubsetOTF/SC/NotoSansSC-Bold.otf`, sha256: 'c6cb5a93abaa9edc8ee7463b7ebb7f42d618d40e6ed2f7a5371c97b0b64767c0', bytes: 8543168 },
  { name: 'OFL.txt', url: `${BASE}/LICENSE`, sha256: '6a73f9541c2de74158c0e7cf6b0a58ef774f5a780bf191f2d7ec9cc53efe2bf2', bytes: null },
];

const here = dirname(fileURLToPath(import.meta.url));
const out = join(here, '..', 'Assets', 'StreamingAssets', 'Fonts');
const sha = (bytes) => createHash('sha256').update(bytes).digest('hex');
const checkOnly = process.argv.includes('--check');

mkdirSync(out, { recursive: true });
let bad = 0;
for (const file of FILES) {
  const path = join(out, file.name);
  if (existsSync(path) && sha(readFileSync(path)) === file.sha256) {
    console.log(`ok       ${file.name}`);
    continue;
  }
  if (checkOnly) {
    console.error(`MISSING or wrong hash: ${file.name}`);
    bad += 1;
    continue;
  }
  console.log(`fetching ${file.name} ...`);
  const response = await fetch(file.url);
  if (!response.ok) throw new Error(`${file.url}: ${response.status}`);
  const bytes = Buffer.from(await response.arrayBuffer());
  const got = sha(bytes);
  if (got !== file.sha256) throw new Error(`${file.name}: SHA-256 ${got} is not the expected ${file.sha256}; nothing written`);
  writeFileSync(`${path}.part`, bytes);
  renameSync(`${path}.part`, path);   // (a file is in place whole or not at all)
  console.log(`ok       ${file.name} (${bytes.length} bytes, sha256 checked)`);
}
// Then the small faces the game loads (CjkFonts.cs): the full ones cut to the characters the game writes and the common ones (about 0.9 MB each).
// Needs Python 3 with fonttools (pip install fonttools); without it the game loads the full faces, as it did.
if (!checkOnly && !bad) {
  const cut = spawnSync('python', [join(here, 'subset-cjk-font.py')], { stdio: 'inherit' });
  if (cut.status !== 0) console.warn('the subset was not made (python with fonttools is needed: pip install fonttools); the game loads the full fonts');
}
process.exit(bad ? 1 : 0);
