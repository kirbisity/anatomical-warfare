// Fetches Steam Audio's native libraries (4.8.1) into unity/Assets/Plugins/SteamAudio/Binaries/ and checks each file's SHA-256 (Node 22).
// Run once per checkout: node unity/Tools~/setup-steam-audio.mjs        (add --check to only verify what is there; it downloads nothing)
// The binaries are not in git (Binaries/ is ignored, bar the .meta files that keep Unity's GUIDs and import settings): this script is the way to have them.
// Without them the Unity project still opens, but the Steam Audio spatializer cannot load (phonon.dll missing).
//
// Source: github.com/ValveSoftware/steam-audio, release v4.8.1, asset steamaudio_unity_4.8.1.zip (138708392 bytes); its pinned SHA-256 is the digest GitHub shows for the asset.
//   Inside it, steamaudio_unity/unity/SteamAudio.unitypackage (a gzipped tar of GUID folders: pathname + asset) holds the binaries; only those under
//   Assets/Plugins/SteamAudio/Binaries/{Windows/x86_64, iOS, macOS} are written (the Windows ones are byte-identical to the ones that used to be committed). Nothing in the asset is run.
// Licence: Apache License 2.0 (free to use, embed and redistribute; the notice is kept). Listed in unity/THIRD-PARTY.md.

import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, renameSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync, inflateRawSync } from 'node:zlib';

const URL_ASSET = 'https://github.com/ValveSoftware/steam-audio/releases/download/v4.8.1/steamaudio_unity_4.8.1.zip';
const ASSET_SHA256 = '9b7e3689561670e6b4b8e0c579a2d951bb4a0589f7d46c23bc9df923d62940f0';
const ASSET_BYTES = 138708392;
const PACKAGE_ENTRY = 'steamaudio_unity/unity/SteamAudio.unitypackage';
const PACKAGE_SHA256 = 'a080b5c967a031e3109c6c922e1c83d21b4ae0fe3e9fa72bce941e20f3e965e2';
const PACKAGE_PREFIX = 'Assets/Plugins/SteamAudio/';
const FILES = [
  { path: 'Binaries/Windows/x86_64/GPUUtilities.dll', bytes: 72192, sha256: 'e858bf4514aca48eab762adcecaeda1edeccdddfbe97feb8e67795329b2f37d2' },
  { path: 'Binaries/Windows/x86_64/TrueAudioNext.dll', bytes: 1772032, sha256: '44e94a5de6345ffb2968fb1781e7edaab3ec3d2c0854f93be0bb581b94c5d48c' },
  { path: 'Binaries/Windows/x86_64/audioplugin_phonon.dll', bytes: 168960, sha256: '90aa3e56f459308c4b39ff16bd87f447e8b9f3af35f23106180d0696dcd0064f' },
  { path: 'Binaries/Windows/x86_64/phonon.dll', bytes: 52938752, sha256: '957e8667d9d5b0e532334ec744c8897c9c09c4ec895d51a4a3faa3c8b033a2af' },
  { path: 'Binaries/iOS/SteamAudioUnityAppController.h', bytes: 754, sha256: '2a48319282a88d87e566d4d7564112405482344238f53c4ba70c3c60f7a600ed' },
  { path: 'Binaries/iOS/SteamAudioUnityAppController.mm', bytes: 1122, sha256: 'f10219f8b185c6327e59d3d9c145a27fbf74558745ce3ae3fbe442cf4190386f' },
  { path: 'Binaries/iOS/libaudioplugin_phonon.a', bytes: 59768, sha256: '45e336e506b005f3c47ce28479882477bc51bb24372a0f3c72405e7c8ec18170' },
  { path: 'Binaries/iOS/libmysofa.a', bytes: 86520, sha256: '069ab72be9a070c82fb8cbaa3ed9a8343d1bdd473a931d3c911e3cea8267add4' },
  { path: 'Binaries/iOS/libpffft.a', bytes: 43664, sha256: 'e3752fa62021e52546bc7e35a6e140839280963af34e2bd2a0a3ebfe836d7163' },
  { path: 'Binaries/iOS/libphonon.a', bytes: 7425864, sha256: '91eb951212102d92de54479bef20509007da02754da1e0b161d9d1d4c58f926e' },
  { path: 'Binaries/macOS/audioplugin_phonon.bundle/Contents/Info.plist', bytes: 1256, sha256: '5b0d079aafeacc7a694e3a5cc1efccdf93c4682c868c40a32010882aeb5cf890' },
  { path: 'Binaries/macOS/audioplugin_phonon.bundle/Contents/MacOS/audioplugin_phonon', bytes: 243760, sha256: 'd2712bc1750d43a607923e7493b8680742a97622a192a8adafc3fe43d5d033bb' },
  { path: 'Binaries/macOS/audioplugin_phonon.bundle/Contents/_CodeSignature/CodeResources', bytes: 2315, sha256: 'a006159ca0dd46d72df853d4b12892fb9bf38798049b71c7d7866c576ad972e8' },
  { path: 'Binaries/macOS/phonon.bundle/Contents/Info.plist', bytes: 1244, sha256: '8689c91851488370c7a92cae604a7e5b9b57484d7084494c4077ca2ceabef12f' },
  { path: 'Binaries/macOS/phonon.bundle/Contents/MacOS/phonon', bytes: 25456384, sha256: '31a8a485037a2a8760f746f05f57a34c2958e615bcb1dbe80f6dba8d2153db44' },
  { path: 'Binaries/macOS/phonon.bundle/Contents/_CodeSignature/CodeResources', bytes: 2315, sha256: 'a006159ca0dd46d72df853d4b12892fb9bf38798049b71c7d7866c576ad972e8' },
];

const here = dirname(fileURLToPath(import.meta.url));
const out = resolve(here, '..', 'Assets', 'Plugins', 'SteamAudio');
const sha = (bytes) => createHash('sha256').update(bytes).digest('hex');
const checkOnly = process.argv.includes('--check');

const good = (file) => {
  const path = join(out, file.path);
  return existsSync(path) && sha(readFileSync(path)) === file.sha256;
};

// The one zip entry wanted, found by the central directory (no zip64: the asset is under 4 GB).
function zipEntry(zip, wanted) {
  let eocd = zip.length - 22;
  while (eocd >= 0 && zip.readUInt32LE(eocd) !== 0x06054b50) eocd -= 1;
  if (eocd < 0) throw new Error('not a zip: no end-of-central-directory record');
  const count = zip.readUInt16LE(eocd + 10);
  let p = zip.readUInt32LE(eocd + 16);
  for (let i = 0; i < count; i += 1) {
    if (zip.readUInt32LE(p) !== 0x02014b50) throw new Error('bad central directory');
    const method = zip.readUInt16LE(p + 10);
    const csize = zip.readUInt32LE(p + 20);
    const nameLen = zip.readUInt16LE(p + 28);
    const extraLen = zip.readUInt16LE(p + 30);
    const commentLen = zip.readUInt16LE(p + 32);
    const local = zip.readUInt32LE(p + 42);
    const name = zip.toString('utf8', p + 46, p + 46 + nameLen);
    if (name === wanted) {
      const dataAt = local + 30 + zip.readUInt16LE(local + 26) + zip.readUInt16LE(local + 28);
      const raw = zip.subarray(dataAt, dataAt + csize);
      if (method === 0) return Buffer.from(raw);
      if (method === 8) return inflateRawSync(raw);
      throw new Error(`zip method ${method} is not handled`);
    }
    p += 46 + nameLen + extraLen + commentLen;
  }
  throw new Error(`${wanted} is not in the asset`);
}

// A unitypackage is a gzipped tar of <guid>/pathname and <guid>/asset; returns Map(pathname -> asset bytes).
function packageAssets(tarGz) {
  const tar = gunzipSync(tarGz);
  const paths = new Map();
  const assets = new Map();
  for (let p = 0; p + 512 <= tar.length;) {
    const header = tar.subarray(p, p + 512);
    if (header.every((b) => b === 0)) break;
    const field = (from, to) => header.toString('utf8', from, to).replace(/\0[\s\S]*$/, '');
    const name = field(0, 100);
    const size = parseInt(field(124, 136).trim() || '0', 8);
    const type = field(156, 157);
    const body = tar.subarray(p + 512, p + 512 + size);
    p += 512 + Math.ceil(size / 512) * 512;
    if (type !== '0' && type !== '') continue;
    const [guid, leaf] = name.replace(/^\.\//, '').split('/');
    if (leaf === 'pathname') paths.set(guid, body.toString('utf8').split('\n')[0].trim());
    else if (leaf === 'asset') assets.set(guid, body);
  }
  const byPath = new Map();
  for (const [guid, path] of paths) if (assets.has(guid)) byPath.set(path, assets.get(guid));
  return byPath;
}

const missing = FILES.filter((file) => !good(file));
for (const file of FILES) if (!missing.includes(file)) console.log(`ok       ${file.path}`);
if (checkOnly) {
  for (const file of missing) console.error(`MISSING or wrong hash: ${file.path}`);
  process.exit(missing.length ? 1 : 0);
}
if (missing.length === 0) process.exit(0);

console.log(`fetching ${URL_ASSET} ...`);
const response = await fetch(URL_ASSET);
if (!response.ok) throw new Error(`${URL_ASSET}: ${response.status}`);
const zip = Buffer.from(await response.arrayBuffer());
const gotZip = sha(zip);
if (gotZip !== ASSET_SHA256) throw new Error(`asset SHA-256 ${gotZip} is not the expected ${ASSET_SHA256} (${zip.length} bytes, expected ${ASSET_BYTES}); nothing written`);
const pkg = zipEntry(zip, PACKAGE_ENTRY);
if (sha(pkg) !== PACKAGE_SHA256) throw new Error(`${PACKAGE_ENTRY}: SHA-256 is not the expected ${PACKAGE_SHA256}; nothing written`);
const assets = packageAssets(pkg);

// Every wanted file is checked before any is written: all or nothing.
const todo = missing.map((file) => {
  const bytes = assets.get(PACKAGE_PREFIX + file.path);
  if (!bytes) throw new Error(`${file.path} is not in the package; nothing written`);
  if (sha(bytes) !== file.sha256) throw new Error(`${file.path}: SHA-256 ${sha(bytes)} is not the expected ${file.sha256}; nothing written`);
  return { file, bytes };
});
for (const { file, bytes } of todo) {
  const path = join(out, file.path);
  if (!resolve(path).startsWith(out + sep)) throw new Error(`${file.path} leaves the plugin folder`);
  mkdirSync(dirname(path), { recursive: true });
  writeFileSync(`${path}.part`, bytes);
  renameSync(`${path}.part`, path);   // (a file is in place whole or not at all)
  console.log(`ok       ${file.path} (${bytes.length} bytes, sha256 checked)`);
}
