// Unity's .meta files for the audio module's assets (Assets/Hacs/Viewer/Audio), written where one is missing, so that the first import makes
// no new files in the tree: a folder's, a script's, an assembly definition's, a text asset's. A fresh random GUID each.
//   node unity/Tools~/audio/metas.mjs
import { existsSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { randomBytes } from 'node:crypto';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..', '..', 'Assets', 'Hacs', 'Viewer', 'Audio');
const tail = '  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n';
const metaOf = (path, folder) => {
  const guid = randomBytes(16).toString('hex');
  if (folder) return `fileFormatVersion: 2\nguid: ${guid}\nfolderAsset: yes\nDefaultImporter:\n${tail}`;
  if (path.endsWith('.cs')) return `fileFormatVersion: 2\nguid: ${guid}`;
  if (path.endsWith('.asmdef')) return `fileFormatVersion: 2\nguid: ${guid}\nAssemblyDefinitionImporter:\n${tail}`;
  if (path.endsWith('.json') || path.endsWith('.md') || path.endsWith('.txt')) return `fileFormatVersion: 2\nguid: ${guid}\nTextScriptImporter:\n${tail}`;
  return `fileFormatVersion: 2\nguid: ${guid}\nDefaultImporter:\n${tail}`;
};
let made = 0;
const walk = (dir) => {
  for (const name of readdirSync(dir)) {
    if (name.endsWith('.meta')) continue;
    const path = join(dir, name);
    const folder = statSync(path).isDirectory();
    if (!existsSync(`${path}.meta`)) {
      writeFileSync(`${path}.meta`, metaOf(path, folder));
      made += 1;
    }
    if (folder) walk(path);
  }
};
if (!existsSync(`${ROOT}.meta`)) {
  writeFileSync(`${ROOT}.meta`, metaOf(ROOT, true));
  made += 1;
}
walk(ROOT);
console.log(`metas.mjs: ${made} made`);
