// The stories' own recordings (Unity's, not the web game's): every GameAssets/samples/*.mp3 with no file of its name in src/audio/samples.
//
//   node unity/Tools~/audio/story-sounds.mjs      writes their import .meta (a new file's), their manifest and catalog entries and their rows of
//                                                 the takes table. Run after a file is added, changed or taken away, and after cues.mjs --takes
//                                                 (which writes the web's rows alone). Needs ffmpeg. Unity need not be open.
//
// Where each came from, its licence and what was done to it: unity/Docs~/story-sounds.md; the credits: Assets/Hacs/Viewer/Audio/THIRD-PARTY-AUDIO.md.
// None is loaded before a story opens (no preload; SampleBank.StoryFiles, HacsAudioClips.OpenStory). A take stays compressed in memory, as they are
// many; a loop is decompressed, as HacsAudioClips.Period reads its samples.

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const UNITY = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const GA = join(UNITY, 'Assets', 'Hacs', 'GameAssets');
const SAMPLES = join(GA, 'samples');
const WEB = join(UNITY, '..', 'src', 'audio', 'samples');
const AUDIO = join(UNITY, 'Assets', 'Hacs', 'Viewer', 'Audio');
const TAKES = join(AUDIO, 'Play', 'Resources', 'HacsAudioTakes.json');
const CATALOG = join(GA, 'Resources', 'HacsGameAssetsCatalog.asset');
const MANIFEST = join(GA, 'manifest.json');
const RATE = 48000;
const SHORT_BYTES = 32 * 1024; // IosAudioImport.ShortBytes

const read = (path) => readFileSync(path, 'utf8').replace(/\r\n/g, '\n');
const byKey = (a, b) => (a < b ? -1 : a > b ? 1 : 0);

/** The file's frames, counted (as convert.mjs counts them: an Info frame is not). */
function mp3(bytes) {
  const rates = [44100, 48000, 32000];
  const kbps = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320];
  let at = 0, frames = 0, info = null;
  while (at + 4 <= bytes.length) {
    if (bytes[at] !== 0xff || (bytes[at + 1] & 0xfe) !== 0xfa) throw new Error('not an MPEG-1 layer III frame');
    const sampleRate = rates[(bytes[at + 2] >> 2) & 3], bitrateKbps = kbps[bytes[at + 2] >> 4];
    info ??= { sampleRate, channels: (bytes[at + 3] >> 6) === 3 ? 1 : 2, bitrateKbps };
    if (bytes.toString('latin1', at, at + 48).includes('Info')) { at += Math.floor((144000 * bitrateKbps) / sampleRate) + ((bytes[at + 2] >> 1) & 1); continue; }
    at += Math.floor((144000 * bitrateKbps) / sampleRate) + ((bytes[at + 2] >> 1) & 1);
    frames += 1;
  }
  return { sampleRate: info.sampleRate, channels: info.channels, frames, seconds: Math.round((frames * 1152 * 1000) / info.sampleRate) / 1000, bitrateKbps: info.bitrateKbps };
}

/** The take as the live game's bank knows it (cues.mjs makeTakes: its length, its first sample within 24 dB of the peak, a loop's level). */
function take(path, loop) {
  const raw = execFileSync('ffmpeg', ['-v', 'error', '-i', path, '-af', 'pan=mono|c0=c0', '-ar', String(RATE), '-f', 'f32le', 'pipe:1'], { maxBuffer: 1 << 28 });
  const data = new Float32Array(raw.buffer.slice(raw.byteOffset, raw.byteOffset + raw.length));
  const peak = data.reduce((most, value) => Math.max(most, Math.abs(value)), 0);
  const entry = { length: data.length, first: data.findIndex((value) => Math.abs(value) >= peak * 0.063) };
  if (loop) {
    const part = data.subarray(Math.floor(loop.lead * RATE), Math.floor((loop.lead + loop.seconds) * RATE));
    entry.rms = Math.sqrt(part.reduce((sum, value) => sum + value * value, 0) / part.length);
  }
  return entry;
}

const web = new Set(readdirSync(WEB).map((name) => name));
const names = readdirSync(SAMPLES).filter((name) => name.endsWith('.mp3') && !web.has(name)).map((name) => name.slice(0, -4)).sort(byKey);
const loops = Object.fromEntries([...read(join(AUDIO, 'Core', 'SampleBank.cs')).matchAll(/\("[\w]+", "(loop-[\w-]+)", ([\d.]+), ([\d.]+)\)/g)].map(([, file, seconds, lead]) => [file, { seconds: +seconds, lead: +lead }]));

const manifest = JSON.parse(read(MANIFEST));
const takes = JSON.parse(read(TAKES));
const catalog = read(CATALOG);
const [head, body] = catalog.split('  items:\n');
const items = new Map([...body.matchAll(/ {2}- key: (.+)\n {4}asset: (.+)\n/g)].map(([, key, asset]) => [key, asset]));
const own = 'unity/Assets/Hacs/GameAssets/samples/';
for (const entry of manifest.assets.filter((e) => e.source.path?.startsWith(own))) { items.delete(entry.key); delete takes.takes[entry.key.slice(8)]; }
manifest.assets = manifest.assets.filter((e) => !e.source.path?.startsWith(own));

for (const name of names) {
  const path = join(SAMPLES, `${name}.mp3`), bytes = readFileSync(path), loop = loops[name], key = `samples/${name}`, meta = `${path}.meta`;
  if (name.startsWith('loop-') && !loop) throw new Error(`${name}: SampleBank.Loops has no such loop`);
  const hash = createHash('sha256').update(bytes).digest('hex');
  const loadType = loop ? 0 : 1;
  if (!existsSync(meta)) {
    const phone = bytes.length < SHORT_BYTES ? 0 : 1;
    const guid = createHash('md5').update(`hacs story sound ${name}`).digest('hex');
    const settings = (indent, type, override, quality) => [`serializedVersion: 2`, `loadType: ${type}`, `sampleRateSetting: 0`, `sampleRateOverride: ${override}`, `compressionFormat: 1`, `quality: ${quality}`, `conversionMode: 0`, `preloadAudioData: 0`].map((line) => `${indent}${line}\n`).join('');
    writeFileSync(meta, `fileFormatVersion: 2\nguid: ${guid}\nAudioImporter:\n  externalObjects: {}\n  serializedVersion: 8\n  defaultSettings:\n${settings('    ', loadType, 44100, 0.9)}  platformSettingOverrides:\n    iPhone:\n${settings('      ', phone, 0, 0.6)}  forceToMono: 0\n  normalize: 1\n  loadInBackground: 0\n  ambisonic: 0\n  3D: 1\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n`);
  }
  manifest.assets.push({
    key, group: 'samples', kind: 'audio', source: { path: `${own}${name}.mp3` }, target: `Assets/Hacs/GameAssets/samples/${name}.mp3`, sourceSha256: hash, targetSha256: hash, format: 'mp3', sourceFormat: 'mp3', bytes: bytes.length, audio: mp3(bytes),
    import: { loadType: loop ? 'DecompressOnLoad' : 'CompressedInMemory', compressionFormat: 'Vorbis', quality: 0.9, preload: false, forceToMono: false, loadInBackground: false },
  });
  items.set(key, `{fileID: 8300000, guid: ${/guid: (\w+)/.exec(read(meta))[1]}, type: 3}`);
  takes.takes[name] = take(path, loop);
}
manifest.assets.sort((a, b) => byKey(a.key, b.key));
manifest.count = manifest.assets.length;
takes.takes = Object.fromEntries(Object.entries(takes.takes).sort(([a], [b]) => byKey(a, b)));
writeFileSync(MANIFEST, `${JSON.stringify(manifest, null, 1)}\n`);
writeFileSync(TAKES, `${JSON.stringify(takes, null, 1)}\n`);
writeFileSync(CATALOG, `${head}  items:\n${[...items].sort(([a], [b]) => byKey(a, b)).map(([key, asset]) => `  - key: ${key}\n    asset: ${asset}\n`).join('')}`);
console.log(`${names.length} story sounds (${Object.keys(loops).filter((name) => names.includes(name)).length} loops), ${manifest.count} assets, ${Object.keys(takes.takes).length} takes`);
