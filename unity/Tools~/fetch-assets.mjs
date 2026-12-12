// The place families' assets (slice L0, PLAN-PLACES section 4), from a manifest of hashes: node unity/Tools~/fetch-assets.mjs [--pin | --check | --packages] [--only id,id]
//   --pin       (network) resolve each asset of unity/Tools~/assets/place-assets.json to its files (Poly Haven's API, ambientCG's zip), download each once and
//               write its SHA-256 into the manifest. An id Poly Haven or ambientCG does not know is reported (exit 2) and left unpinned.
//   (none)      (network) download every pinned file that is missing or differs, refuse one whose SHA-256 is not the manifest's, put it under
//               unity/Assets/ThirdParty/<Source>/<id>/, and add the asset to unity/THIRD-PARTY.md (once).
//   --check     (offline) every pinned file is there with its SHA-256 and in THIRD-PARTY.md; every registry package is in Packages/manifest.json
//               at its version. Exit 1 if not.
//   --packages  add the registry packages to unity/Packages/manifest.json at their versions (Unity resolves them as it next opens).
// CC0 (Poly Haven, ambientCG) and Unity registry packages only: no Asset Store pack and no store C#. Downloads land in a fresh directory of their own
// and are only hashed, unzipped (tar) and moved: nothing downloaded is run. Node 22 (fetch built in).

import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, renameSync, statSync, writeFileSync, copyFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const unity = join(here, '..');
const manifestPath = join(here, 'assets', 'place-assets.json');
const ledgerPath = join(unity, 'THIRD-PARTY.md');
const packagesPath = join(unity, 'Packages', 'manifest.json');
const mode = process.argv.includes('--pin') ? 'pin' : process.argv.includes('--check') ? 'check' : process.argv.includes('--packages') ? 'packages' : 'fetch';
const manifest = JSON.parse(readFileSync(manifestPath, 'utf8'));
// --only a,b: only those ids (the others are left as they are)
const onlyAt = process.argv.indexOf('--only');
const only = onlyAt > 0 ? process.argv[onlyAt + 1].split(',') : null;
const files = manifest.assets.filter((a) => a.source !== 'registry' && (!only || only.includes(a.id)));
const packages = manifest.assets.filter((a) => a.source === 'registry');
const AGENT = { 'User-Agent': 'hacs-fetch-assets' };

const sha256 = (path) => createHash('sha256').update(readFileSync(path)).digest('hex');
const folderOf = (a) => join('Assets', 'ThirdParty', a.source === 'polyhaven' ? 'PolyHaven' : 'AmbientCG', a.id).replace(/\\/g, '/');
const pageOf = (a) => (a.source === 'polyhaven' ? `https://polyhaven.com/a/${a.id}` : `https://ambientcg.com/view?id=${a.id}`);
const saveManifest = () => writeFileSync(manifestPath, `${JSON.stringify(manifest, null, 2)}\n`);

async function download(url, to) {
  const response = await fetch(url, { headers: AGENT });
  if (!response.ok) throw new Error(`${url}: HTTP ${response.status}`);
  writeFileSync(to, Buffer.from(await response.arrayBuffer()));
}

// what an asset is made of: [url, the path under unity/] for each file
async function resolve(a) {
  if (a.source === 'polyhaven') {
    const response = await fetch(`https://api.polyhaven.com/files/${a.id}`, { headers: AGENT });
    if (!response.ok) return null;
    const tree = await response.json();
    const out = [];
    if (a.kind === 'hdri') {
      const hdr = tree.hdri?.[a.res]?.hdr;
      if (!hdr) return null;
      out.push([hdr.url, `${folderOf(a)}/${a.id}_${a.res}.hdr`]);
    } else {
      for (const map of a.maps) {
        const jpg = tree[map]?.[a.res]?.jpg ?? tree[map]?.[a.res]?.png;
        if (!jpg) return null;
        out.push([jpg.url, `${folderOf(a)}/${jpg.url.split('/').pop()}`]);
      }
    }
    return out;
  }
  if (a.source === 'ambientcg') {
    const url = `https://ambientcg.com/get?file=${a.id}_${a.res}.zip`;
    const response = await fetch(url, { method: 'HEAD', headers: AGENT });
    return response.ok ? [[url, `${folderOf(a)}/${a.id}_${a.res}.zip`]] : null;
  }
  throw new Error(`no source ${a.source}`);
}

function ledger(a) {
  let text = existsSync(ledgerPath) ? readFileSync(ledgerPath, 'utf8') : '# Third-party assets\n';
  if (text.includes(`| ${a.id} |`)) return false;
  const head = '\n## The place families (slice L0, `Tools~/fetch-assets.mjs`)\n\nFetched by their SHA-256 from `Tools~/assets/place-assets.json`, as published (CC0 1.0: no attribution required, given here for the record).\n\n| Asset | Kind | URL |\n|---|---|---|\n';
  if (!text.includes('## The place families (slice L0')) text = text.replace(/\s*$/, '\n') + head;
  text = text.replace(/\s*$/, '\n') + `| ${a.id} | ${a.kind === 'hdri' ? `HDRI (${a.res.toUpperCase()})` : `texture (${a.res})`} | ${pageOf(a)} |\n`;
  writeFileSync(ledgerPath, text);
  return true;
}

if (mode === 'pin') {
  const unknown = [];
  const scratch = mkdtempSync(join(tmpdir(), 'hacs-pin-'));
  for (const a of files) {
    if (a.files.length && a.files.every((f) => f.sha256)) continue;
    const found = await resolve(a);
    if (!found) { unknown.push(a.id); continue; }
    a.files = [];
    for (const [url, path] of found) {
      const to = join(scratch, `${a.id}-${a.files.length}`);
      await download(url, to);
      a.files.push({ url, path, sha256: sha256(to), bytes: statSync(to).size });
      console.log(`pinned ${path} (${statSync(to).size} bytes)`);
    }
    saveManifest();
  }
  if (unknown.length) { console.log(`fetch-assets: not known to their source (left unpinned): ${unknown.join(', ')}`); process.exitCode = 2; }
  console.log(`fetch-assets --pin: ${files.filter((a) => a.files.length).length} of ${files.length} assets pinned`);
} else if (mode === 'fetch') {
  const scratch = mkdtempSync(join(tmpdir(), 'hacs-fetch-'));
  let got = 0, kept = 0, unpinned = 0;
  for (const a of files) {
    if (!a.files.length) { unpinned++; continue; }
    for (const f of a.files) {
      const at = join(unity, f.path);
      if (existsSync(at)) {
        // (a file the tree has already, made some other way (converted, or another download): never overwritten)
        if (sha256(at) !== f.sha256) console.log(`kept the tree's own ${f.path}: it differs from the pinned file, and is not overwritten`);
        kept++;
        continue;
      }
      const to = join(scratch, `${a.id}-${got}`);
      await download(f.url, to);
      const hash = sha256(to);
      if (hash !== f.sha256) throw new Error(`${f.url}: SHA-256 ${hash} is not the manifest's ${f.sha256}: refused`);
      mkdirSync(dirname(at), { recursive: true });
      if (f.path.endsWith('.zip')) {
        // (ambientCG's maps come zipped: unpacked beside, the zip itself not kept in the project)
        const unpack = mkdtempSync(join(scratch, 'zip-'));
        // (bsdtar reads a zip; on Windows the system's, not a GNU tar that may come first on the path and takes "C:" for a host)
        const tar = process.platform === 'win32' ? join(process.env.SystemRoot ?? 'C:\\Windows', 'System32', 'tar.exe') : 'tar';
        execFileSync(tar, ['-xf', to, '-C', unpack]);
        // (only the maps the terrain's layers use: the colour and the normal map (OpenGL's), unless the asset names its own)
        const maps = a.maps ?? ['Color', 'NormalGL'];
        for (const name of readdirSync(unpack)) if (/\.(jpg|png)$/i.test(name) && maps.some((m) => name.includes(`_${m}.`))) copyFileSync(join(unpack, name), join(dirname(at), name));
        writeFileSync(`${at}.sha256`, `${f.sha256}\n`);
      } else renameSync(to, at);
      got++;
    }
    if (ledger(a)) console.log(`THIRD-PARTY.md: added ${a.id}`);
  }
  console.log(`fetch-assets: ${got} files fetched, ${kept} already there, ${unpinned} assets unpinned (run --pin)`);
} else if (mode === 'check') {
  const problems = [];
  const text = existsSync(ledgerPath) ? readFileSync(ledgerPath, 'utf8') : '';
  for (const a of files) {
    for (const f of a.files) {
      const at = join(unity, f.path);
      if (f.path.endsWith('.zip')) {
        if (!existsSync(`${at}.sha256`) || readFileSync(`${at}.sha256`, 'utf8').trim() !== f.sha256) problems.push(`${f.path}: not unpacked from the pinned zip`);
      } else if (!existsSync(at)) problems.push(`${f.path}: missing`);
      else if (sha256(at) !== f.sha256) problems.push(`${f.path}: SHA-256 differs from the manifest's`);
    }
    if (a.files.length && !text.includes(`| ${a.id} |`)) problems.push(`${a.id}: not in THIRD-PARTY.md`);
  }
  const deps = existsSync(packagesPath) ? JSON.parse(readFileSync(packagesPath, 'utf8')).dependencies ?? {} : {};
  for (const p of packages) if (deps[p.id] !== p.version) problems.push(`${p.id}: Packages/manifest.json has ${deps[p.id] ?? 'none'}, the manifest ${p.version}`);
  for (const p of problems) console.log(`  ${p}`);
  const pinned = files.filter((a) => a.files.length).length;
  console.log(`fetch-assets --check: ${pinned} of ${files.length} assets pinned, ${packages.length} packages: ${problems.length ? `${problems.length} problem(s)` : 'all there'}`);
  if (problems.length) process.exitCode = 1;
} else {
  const project = JSON.parse(readFileSync(packagesPath, 'utf8'));
  for (const p of packages) project.dependencies[p.id] = p.version;
  project.dependencies = Object.fromEntries(Object.entries(project.dependencies).sort(([a], [b]) => a.localeCompare(b)));
  writeFileSync(packagesPath, `${JSON.stringify(project, null, 2)}\n`);
  console.log(`fetch-assets --packages: ${packages.map((p) => `${p.id}@${p.version}`).join(', ')} in ${relative(unity, packagesPath)}`);
}
