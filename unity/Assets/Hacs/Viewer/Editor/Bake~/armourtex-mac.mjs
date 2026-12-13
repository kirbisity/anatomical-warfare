// The armour tiles the hub's gen-armourtex.mjs leaves out (it bakes only the duel's seven unless --all, and decodes the WebP with Windows' codec),
// baked on the Mac: node unity/Assets/Hacs/Viewer/Editor/Bake~/armourtex-mac.mjs [names...]
//   src/detailmaps-data.js DETAIL_MAP_DATA (each armour tile's albedo, normal and orm as base64 WebP) -> Resources/Armour/tile-<name>-<map>.png,
//   decoded by macOS's own ImageIO (`sips`, no downloads), each with a .meta as gen-armourtex.mjs writes them (repeat wrap, trilinear, 8x aniso;
//   linear for the normal and ORM maps: the committed tile-plate metas with a new guid) and its `mean` and size added to tiles.json.
// No names: every armour tile not already there. A tile already there is never rewritten (the hub's bake owns those). On the duel's seven tiles
// ImageIO's pixels were checked equal to the committed Windows decodes (RGBA, every pixel), 2026-12-12.
import { execFileSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';

const root = join(import.meta.dirname, '..', '..', '..', '..', '..', '..');
const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Resources', 'Armour');
const { DETAIL_MAP_DATA } = await import(pathToFileURL(join(root, 'src', 'detailmaps-data.js')).href);
const asked = process.argv.slice(2);
const names = (asked.length ? asked : Object.keys(DETAIL_MAP_DATA).filter((name) => DETAIL_MAP_DATA[name].kind === 'armour'))
  .filter((name) => !existsSync(join(OUT, `tile-${name}-albedo.png`)));
const template = { albedo: readFileSync(join(OUT, 'tile-plate-albedo.png.meta'), 'utf8'), normal: readFileSync(join(OUT, 'tile-plate-normal.png.meta'), 'utf8'), orm: readFileSync(join(OUT, 'tile-plate-orm.png.meta'), 'utf8') };
const info = JSON.parse(readFileSync(join(OUT, 'tiles.json'), 'utf8'));
const work = mkdtempSync(join(tmpdir(), 'hacs-armourtex-mac-'));
for (const name of names) {
  const data = DETAIL_MAP_DATA[name];
  if (!data || data.kind !== 'armour') throw new Error(`no armour tile ${name}`);
  for (const map of ['albedo', 'normal', 'orm']) {
    const webp = join(work, `tile-${name}-${map}.webp`);
    const png = join(OUT, `tile-${name}-${map}.png`);
    writeFileSync(webp, Buffer.from(data[map], 'base64'));
    execFileSync('sips', ['-s', 'format', 'png', webp, '--out', png], { stdio: 'ignore' });
    writeFileSync(`${png}.meta`, template[map].replace(/^guid: [0-9a-f]{32}$/m, `guid: ${randomBytes(16).toString('hex')}`));
  }
  info.tiles[name] = { size: data.size, mean: data.mean };
  console.log(`tile ${name}`);
}
writeFileSync(join(OUT, 'tiles.json'), `${JSON.stringify(info)}\n`);
rmSync(work, { recursive: true, force: true });
console.log(`${names.length} tiles baked`);
