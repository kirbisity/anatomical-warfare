// Every place's lie as the JS reads it (slice B6b): node unity/Tools~/probes-b6-placelie.mjs [--check]
//   -> unity/Assets/Hacs/Sim/Tests/Probes~/b6-placelie/place-env.json
// For each key of src/env/config.js PLACE_ENV (the live module, frozen source 515af919), the entry as env/lie.js envLieOf (:76) reads it for
// createWorld's arenaOnItsGround: `own` as a boolean, `terrain.seed` and each layer's `from`, `length`, `height`, `shape` (an absent key null),
// written the way probe/world0.mjs writes a lie-k.json's `entry` (World0Args.LieOf reads both). PlaceLieTablesTests checks every lie of the
// content (Content/Places/PlaceLieTables.g.cs, gen-placelie.mjs) against it: the generator and this probe each read PLACE_ENV on their own,
// so a lie the generator writes wrong, or a place it leaves out, fails the test (B6a pinned the two flagship places by name instead).
// `--check` writes nothing and exits 1 where the committed file differs (genfile.mjs). Node 22.

import { join } from 'node:path';
import { CHECK, writeGeneratedFile } from './genfile.mjs';
import { load, root } from './golden/run.mjs';

const { PLACE_ENV } = await load('src/env/config.js');
const out = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b6-placelie', 'place-env.json');

const places = {};
for (const [place, own] of Object.entries(PLACE_ENV)) {
  const terrain = own?.terrain;
  const layers = terrain?.layers?.map((layer) => ({ from: layer.from ?? null, length: layer.length, height: layer.height, shape: layer.shape ?? null }));
  places[place] = own ? { own: Boolean(own.own), terrain: terrain ? { seed: terrain.seed, layers: layers ?? null } : null } : null;
}
const text = `${JSON.stringify({ version: 1, source: 'unity/Tools~/probes-b6-placelie.mjs: src/env/config.js PLACE_ENV, as env/lie.js envLieOf reads each entry', tables: { places } }, null, 1)}\n`;
if (!writeGeneratedFile(out, text, { generator: 'probes-b6-placelie.mjs', label: 'Tests/Probes~/b6-placelie/place-env.json' })) process.exit(1);
console.log(`probes-b6-placelie${CHECK ? ' --check' : ''}: place-env.json ${CHECK ? 'up to date' : 'written'} (${Object.keys(places).length} places)`);
