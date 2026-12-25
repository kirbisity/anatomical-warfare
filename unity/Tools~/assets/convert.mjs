// The asset converter (slice A1): the web game's own pictures, sounds and embedded blobs, as Unity imports them.
//
//   node unity/Tools~/assets/convert.mjs           writes unity/Assets/Hacs/GameAssets/<group>/... and GameAssets/manifest.json
//   node unity/Tools~/assets/convert.mjs --check   re-derives everything in memory (WebP through Windows' codec again) and fails unless
//                                                  every file and the manifest are byte-equal (text: line endings aside), and no stray
//                                                  file lies in a group's folder
//
// What is converted (INVENTORY.md has the whole inventory, and what is left to other slices):
//   JPEG, PNG, MP3, HTML     copied byte for byte (HTML: line endings aside)
//   WebP                     decoded to PNG with WIC (webp2png.ps1), losslessly; the manifest keeps the SHA-256 of the decoded pixels
//   base64 blobs in modules  (skyball-photo-data.js, stormsky-data.js, music/data/*.js): extracted by importing the module in Node,
//                            then written as the file they are (JPEG, MP3)
//   small data exports       (PORTRAIT_INDEX, EMBLEM_INDEX, the music cues, the sample sets, the skies' numbers): JSON beside them
// No downloads; Node 22 only (zlib for reading PNGs back).

import { createHash } from 'node:crypto';
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, unlinkSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative, sep } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { inflateSync } from 'node:zlib';
import { CHECK, writeGeneratedFile } from '../genfile.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const REPO = join(HERE, '..', '..', '..');
const GA = join(REPO, 'unity', 'Assets', 'Hacs', 'GameAssets');
const MANIFEST = join(GA, 'manifest.json');
const FULL = process.argv.includes('--full');

const lf = (text) => text.replace(/\r\n/g, '\n');
const sha = (bytes) => createHash('sha256').update(bytes).digest('hex');
const posix = (path) => path.split(sep).join('/');
const importModule = (path) => import(pathToFileURL(join(REPO, path)).href);

// ---- import settings, by kind of asset (what the JS does with each; INVENTORY.md says where) ---------------------------------------

/** Settings a texture or a sound needs; the AssetPostprocessor (Hacs.GameAssets.Editor) applies them from the manifest. */
const TEXTURE_UI = { srgb: true, wrapU: 'Clamp', wrapV: 'Clamp', filter: 'Bilinear', mipmaps: false, aniso: 0, maxSize: 8192, compression: 'Compressed', readable: false, alphaIsTransparency: false };
const IMPORT = {
  // CSS images (img, background-image): sRGB, no wrap, browser bilinear.
  ui: TEXTURE_UI,
  uiAlpha: { ...TEXTURE_UI, alphaIsTransparency: true },
  // skyball.js skyballPhotoTexture: new THREE.Texture, encoding left Linear (the shader writes the sample as it is), generateMipmaps false,
  // minFilter LinearFilter, wrapS Repeat, wrapT ClampToEdge; flipY at its default (true), which is Unity's own v-up.
  skyPhoto: { srgb: false, wrapU: 'Repeat', wrapV: 'Clamp', filter: 'Bilinear', mipmaps: false, aniso: 1, maxSize: 8192, compression: 'None', readable: false, alphaIsTransparency: false },
  // env/trees.js envLeafTexture: a DataTexture (RGBAFormat, LinearEncoding: no sRGB decode), generateMipmaps, magFilter Linear, minFilter LinearMipmapLinear, wrap at three's default (ClampToEdge),
  // no anisotropy. The alpha is data (the leaf's edge, cut at uCut), so it stays readable for the test that holds it to the page's bytes.
  leaf: { srgb: false, wrapU: 'Clamp', wrapV: 'Clamp', filter: 'Trilinear', mipmaps: true, aniso: 1, maxSize: 2048, compression: 'None', readable: true, alphaIsTransparency: false },
  // levelmode/stagesky.js: drawn on a canvas and read back pixel by pixel (getImageData), so the picture must be readable.
  stormPhoto: { srgb: true, wrapU: 'Repeat', wrapV: 'Clamp', filter: 'Bilinear', mipmaps: false, aniso: 1, maxSize: 8192, compression: 'None', readable: true, alphaIsTransparency: false },
  // Music: decoded as the whole piece and looped (audio/music.js); streamed.
  music: { loadType: 'Streaming', compressionFormat: 'Vorbis', quality: 0.8, preload: false, forceToMono: false, loadInBackground: true },
  // A sting (victory, defeat: 13 s, played once the moment a fight ends) and the boss choir's loop are embedded in the JS, ready at once.
  sting: { loadType: 'DecompressOnLoad', compressionFormat: 'Vorbis', quality: 0.9, preload: true, forceToMono: false, loadInBackground: false },
  // Short samples (audio/samples.js: decoded once into a buffer), the loops too: decompressed on load.
  sample: { loadType: 'DecompressOnLoad', compressionFormat: 'Vorbis', quality: 0.9, preload: true, forceToMono: false, loadInBackground: false },
};

// ---- readers for the formats the manifest describes ---------------------------------------------------------------------------

/** { width, height } of a JPEG, from its first start-of-frame marker. */
function jpegSize(bytes) {
  let at = 2;
  while (at + 9 < bytes.length) {
    if (bytes[at] !== 0xff) { at += 1; continue; }
    const marker = bytes[at + 1];
    if (marker >= 0xc0 && marker <= 0xcf && marker !== 0xc4 && marker !== 0xc8 && marker !== 0xcc) {
      return { width: (bytes[at + 7] << 8) | bytes[at + 8], height: (bytes[at + 5] << 8) | bytes[at + 6] };
    }
    at += 2 + ((bytes[at + 2] << 8) | bytes[at + 3]);
  }
  throw new Error('no JPEG frame header');
}

/** A PNG decoded (8-bit, not interlaced): { width, height, colorType, rgbaSha256 } with the hash over straight RGBA, rows top to bottom. */
function pngInfo(bytes) {
  if (bytes.readUInt32BE(0) !== 0x89504e47) throw new Error('not a PNG');
  let at = 8;
  let header = null;
  let palette = null;
  let trns = null;
  const parts = [];
  while (at < bytes.length) {
    const length = bytes.readUInt32BE(at);
    const type = bytes.toString('latin1', at + 4, at + 8);
    const body = bytes.subarray(at + 8, at + 8 + length);
    if (type === 'IHDR') header = { width: body.readUInt32BE(0), height: body.readUInt32BE(4), depth: body[8], colorType: body[9], interlace: body[12] };
    else if (type === 'PLTE') palette = body;
    else if (type === 'tRNS') trns = body;
    else if (type === 'IDAT') parts.push(body);
    at += 12 + length;
  }
  const { width, height, depth, colorType, interlace } = header;
  const result = { width, height, colorType, rgbaSha256: null };
  if (depth !== 8 || interlace !== 0) return result;
  const channels = { 0: 1, 2: 3, 3: 1, 4: 2, 6: 4 }[colorType];
  const stride = width * channels;
  const raw = inflateSync(Buffer.concat(parts));
  const rows = Buffer.alloc(stride * height);
  for (let y = 0; y < height; y += 1) {
    const filter = raw[y * (stride + 1)];
    const line = raw.subarray(y * (stride + 1) + 1, (y + 1) * (stride + 1));
    for (let x = 0; x < stride; x += 1) {
      const left = x >= channels ? rows[y * stride + x - channels] : 0;
      const up = y ? rows[(y - 1) * stride + x] : 0;
      const upLeft = y && x >= channels ? rows[(y - 1) * stride + x - channels] : 0;
      let predictor = 0;
      if (filter === 1) predictor = left;
      else if (filter === 2) predictor = up;
      else if (filter === 3) predictor = (left + up) >> 1;
      else if (filter === 4) {
        const guess = left + up - upLeft;
        const da = Math.abs(guess - left);
        const db = Math.abs(guess - up);
        const dc = Math.abs(guess - upLeft);
        predictor = da <= db && da <= dc ? left : db <= dc ? up : upLeft;
      }
      rows[y * stride + x] = (line[x] + predictor) & 255;
    }
  }
  const rgba = Buffer.alloc(width * height * 4);
  for (let pixel = 0; pixel < width * height; pixel += 1) {
    const s = pixel * channels;
    const d = pixel * 4;
    if (colorType === 6) { rgba[d] = rows[s]; rgba[d + 1] = rows[s + 1]; rgba[d + 2] = rows[s + 2]; rgba[d + 3] = rows[s + 3]; }
    else if (colorType === 2) { rgba[d] = rows[s]; rgba[d + 1] = rows[s + 1]; rgba[d + 2] = rows[s + 2]; rgba[d + 3] = 255; }
    else if (colorType === 0) { rgba[d] = rgba[d + 1] = rgba[d + 2] = rows[s]; rgba[d + 3] = 255; }
    else if (colorType === 4) { rgba[d] = rgba[d + 1] = rgba[d + 2] = rows[s]; rgba[d + 3] = rows[s + 1]; }
    else { const index = rows[s]; rgba[d] = palette[index * 3]; rgba[d + 1] = palette[index * 3 + 1]; rgba[d + 2] = palette[index * 3 + 2]; rgba[d + 3] = trns && index < trns.length ? trns[index] : 255; }
  }
  result.rgbaSha256 = sha(rgba);
  return result;
}

/** What an MP3's frames say: { sampleRate, channels, frames, seconds, bitrateKbps } (an Info/Xing frame is not counted). */
function mp3Info(bytes) {
  let at = 0;
  if (bytes.toString('latin1', 0, 3) === 'ID3') at = 10 + (((bytes[6] & 127) << 21) | ((bytes[7] & 127) << 14) | ((bytes[8] & 127) << 7) | (bytes[9] & 127));
  const rates = { 3: [44100, 48000, 32000], 2: [22050, 24000, 16000], 0: [11025, 12000, 8000] };
  const bitrates1 = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320];
  const bitrates2 = [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160];
  let frames = 0;
  let sampleRate = 0;
  let channels = 0;
  let bits = 0;
  let samples = 0;
  while (at + 4 <= bytes.length) {
    if (bytes[at] !== 0xff || (bytes[at + 1] & 0xe0) !== 0xe0) {
      // A gap or a tag at the end: look on for the next frame header, at most a little way.
      let found = -1;
      for (let look = at + 1; look < Math.min(bytes.length - 4, at + 4096); look += 1) if (bytes[look] === 0xff && (bytes[look + 1] & 0xe0) === 0xe0 && ((bytes[look + 1] >> 1) & 3) === 1) { found = look; break; }
      if (found < 0) break;
      at = found;
    }
    const version = (bytes[at + 1] >> 3) & 3;
    const layer = (bytes[at + 1] >> 1) & 3;
    const bitrateIndex = bytes[at + 2] >> 4;
    const rateIndex = (bytes[at + 2] >> 2) & 3;
    if (version === 1 || layer !== 1 || bitrateIndex === 0 || bitrateIndex === 15 || rateIndex === 3) break;
    const rate = rates[version][rateIndex];
    const kbps = (version === 3 ? bitrates1 : bitrates2)[bitrateIndex];
    const padding = (bytes[at + 2] >> 1) & 1;
    const perFrame = version === 3 ? 1152 : 576;
    const length = Math.floor(((version === 3 ? 144 : 72) * kbps * 1000) / rate) + padding;
    const side = version === 3 ? (((bytes[at + 3] >> 6) & 3) === 3 ? 17 : 32) : (((bytes[at + 3] >> 6) & 3) === 3 ? 9 : 17);
    const tag = bytes.toString('latin1', at + 4 + side, at + 8 + side);
    if (frames === 0 && samples === 0 && (tag === 'Xing' || tag === 'Info')) { at += length; samples = -1; continue; }
    sampleRate = rate;
    channels = ((bytes[at + 3] >> 6) & 3) === 3 ? 1 : 2;
    bits += kbps;
    frames += 1;
    at += length;
  }
  const perFrame = frames ? (sampleRate >= 32000 ? 1152 : 576) : 1152;
  return { sampleRate, channels, frames, seconds: +((frames * perFrame) / sampleRate).toFixed(4), bitrateKbps: frames ? Math.round(bits / frames) : 0 };
}

// ---- the plan ----------------------------------------------------------------------------------------------------------------------

/** Every asset: { key, group, kind, source, target (relative to GameAssets), format, sourceFormat, import, bytes | webp | text }. */
async function plan() {
  const jobs = [];
  const files = (dir, ext) => readdirSync(join(REPO, dir)).filter((name) => name.endsWith(ext)).sort();
  const add = (job) => jobs.push(job);
  const copy = (path, key, group, kind, format, importKey, target) => add({ key, group, kind, format, sourceFormat: format, source: { path }, target, importKey, bytes: readFileSync(join(REPO, path)) });
  const json = (key, group, target, source, value) => add({ key, group, kind: 'text', format: 'json', sourceFormat: 'js-export', source, target, importKey: null, text: `${JSON.stringify(value, null, 1)}\n` });

  // assets/battles: the posters (webp) and the place maps.
  for (const name of files('assets/battles', '.webp')) {
    add({ key: `battles/${name.slice(0, -5)}`, group: 'battles', kind: 'texture', format: 'png', sourceFormat: 'webp', source: { path: `assets/battles/${name}` }, target: `battles/${name.slice(0, -5)}.png`, importKey: 'ui', webp: true });
  }
  // assets/factions: the emblem sheet, the sources of its cells (the game never loads those).
  add({ key: 'factions/emblems', group: 'factions', kind: 'texture', format: 'png', sourceFormat: 'webp', source: { path: 'assets/factions/emblems.webp' }, target: 'factions/emblems.png', importKey: 'uiAlpha', webp: true });
  for (const name of files('assets/factions/png', '.png')) copy(`assets/factions/png/${name}`, `factions/source/${name.slice(0, -4)}`, 'factions', 'texture', 'png', 'uiAlpha', `factions/source/${name}`);
  const { EMBLEM_INDEX } = await importModule('src/emblems-data.js');
  json('factions/emblems-index', 'factions', 'factions/emblems-index.json', { module: 'src/emblems-data.js', export: 'EMBLEM_INDEX' }, EMBLEM_INDEX);
  // assets/portraits: the two sheets and where each man lies in them.
  for (const size of ['small', 'card']) add({ key: `portraits/${size}`, group: 'portraits', kind: 'texture', format: 'png', sourceFormat: 'webp', source: { path: `assets/portraits/${size}.webp` }, target: `portraits/${size}.png`, importKey: 'ui', webp: true });
  const { PORTRAIT_INDEX } = await importModule('src/portraits-data.js');
  json('portraits/index', 'portraits', 'portraits/index.json', { module: 'src/portraits-data.js', export: 'PORTRAIT_INDEX' }, PORTRAIT_INDEX);
  // assets/music: the scenes' pieces.
  for (const name of files('assets/music', '.mp3')) copy(`assets/music/${name}`, `music/${name.slice(0, -4)}`, 'music', 'audio', 'mp3', 'music', `music/${name}`);
  // The embedded cues (src/audio/music/data/*.js): the two stings and the Dunnottar boss's choir.
  const embedded = [['victory', 'src/audio/music/data/victory.js', 'MUSIC_DATA_VICTORY', 'sting'], ['defeat', 'src/audio/music/data/defeat.js', 'MUSIC_DATA_DEFEAT', 'sting'], ['bossChoir', 'src/audio/music/data/bosschoir.js', 'MUSIC_DATA_BOSS_CHOIR', 'music']];
  for (const [id, module, name, importKey] of embedded) {
    const blob = (await importModule(module))[name];
    add({ key: `music/${id}`, group: 'music', kind: 'audio', format: 'mp3', sourceFormat: 'base64-mp3', source: { module, export: name }, target: `music/${id}.mp3`, importKey, bytes: Buffer.from(blob, 'base64') });
  }
  const { MUSIC_CUES, SCENE_MUSIC, PLACE_MUSIC, BOSS_MUSIC } = await importModule('src/audio/music/manifest.js');
  const cues = {};
  for (const [id, cue] of Object.entries(MUSIC_CUES)) {
    const { file, data, ...rest } = cue;
    cues[id] = { asset: file ? `music/${file.replace(/^assets\/music\//, '').replace(/\.mp3$/, '')}` : `music/${id}`, ...rest };
  }
  json('music/cues', 'music', 'music/cues.json', { module: 'src/audio/music/manifest.js', export: 'MUSIC_CUES, SCENE_MUSIC, PLACE_MUSIC, BOSS_MUSIC' }, { cues, scenes: SCENE_MUSIC, places: PLACE_MUSIC, boss: BOSS_MUSIC });
  // src/audio/samples: the recorded effects, the beds and their loops.
  const samples = await importModule('src/audio/samples.js');
  for (const name of files('src/audio/samples', '.mp3')) copy(`src/audio/samples/${name}`, `samples/${name.slice(0, -4)}`, 'samples', 'audio', 'mp3', 'sample', `samples/${name}`);
  json('samples/index', 'samples', 'samples/index.json', { module: 'src/audio/samples.js', export: 'SAMPLE_SETS, SAMPLE_WEIGHTS, AMBIENCE_LOOPS, FIRE_LOOP, DIN_LOOP, RING_LOOP, SAMPLE_FILES, LOOP_FILES' }, {
    sets: samples.SAMPLE_SETS,
    weights: samples.SAMPLE_WEIGHTS,
    loops: { ...samples.AMBIENCE_LOOPS, fire: samples.FIRE_LOOP, din: samples.DIN_LOOP, ring: samples.RING_LOOP },
    files: samples.SAMPLE_FILES,
    loopFiles: samples.LOOP_FILES,
  });
  // scenery/skyball-photo-data.js: three panoramas, each a horizon band and a sky cap (JPEG), with their ranges.
  const { SKYBALL_PHOTO_DATA } = await importModule('src/scenery/skyball-photo-data.js');
  const skyMeta = {};
  for (const [photo, data] of Object.entries(SKYBALL_PHOTO_DATA)) {
    skyMeta[photo] = { horizon: data.horizon, sunU: data.sunU };
    for (const part of ['band', 'sky']) {
      const { jpeg, ...range } = data[part];
      skyMeta[photo][part] = { ...range, asset: `skyball/${photo}/${part}` };
      add({ key: `skyball/${photo}/${part}`, group: 'skyball', kind: 'texture', format: 'jpeg', sourceFormat: 'base64-jpeg', source: { module: 'src/scenery/skyball-photo-data.js', export: `SKYBALL_PHOTO_DATA.${photo}.${part}.jpeg` }, target: `skyball/${photo}/${part}.jpg`, importKey: 'skyPhoto', bytes: Buffer.from(jpeg, 'base64') });
    }
  }
  json('skyball/photo-meta', 'skyball', 'skyball/photo-meta.json', { module: 'src/scenery/skyball-photo-data.js', export: 'SKYBALL_PHOTO_DATA (without the jpegs)' }, skyMeta);
  // levelmode/stormsky-data.js: six real skies, each the upper hemisphere as one JPEG.
  const { STORM_SKY_DATA } = await importModule('src/levelmode/stormsky-data.js');
  const stormMeta = {};
  for (const [id, data] of Object.entries(STORM_SKY_DATA)) {
    const { jpeg, ...rest } = data;
    stormMeta[id] = { ...rest, asset: `stormsky/${id}` };
    add({ key: `stormsky/${id}`, group: 'stormsky', kind: 'texture', format: 'jpeg', sourceFormat: 'base64-jpeg', source: { module: 'src/levelmode/stormsky-data.js', export: `STORM_SKY_DATA.${id}.jpeg` }, target: `stormsky/${id}.jpg`, importKey: 'stormPhoto', bytes: Buffer.from(jpeg, 'base64') });
  }
  json('stormsky/meta', 'stormsky', 'stormsky/meta.json', { module: 'src/levelmode/stormsky-data.js', export: 'STORM_SKY_DATA (without the jpegs)' }, stormMeta);
  // The leaf atlas of env/trees.js, taken from the page (Tools~/assets/leafatlas.mjs makes and checks the PNG; its rows are the page's reversed, so that Unity's row 0 is the page's).
  {
    const { PNG_PATH, RAW_SHA256, BROWSER } = await import(pathToFileURL(join(HERE, 'leafatlas.mjs')).href);
    add({ key: 'env/leaf-atlas', group: 'env', kind: 'texture', format: 'png', sourceFormat: 'png', source: { path: posix(relative(REPO, PNG_PATH)), module: 'src/env/trees.js', export: 'envLeafTexture() DataTexture image.data', browser: BROWSER, rawRgbaSha256: RAW_SHA256 }, target: 'env/leaf-atlas.png', importKey: 'leaf', bytes: readFileSync(PNG_PATH) });
  }
  // assets/armour.html: the armour explainer the menu links to.
  add({ key: 'docs/armour', group: 'docs', kind: 'text', format: 'html', sourceFormat: 'html', source: { path: 'assets/armour.html' }, target: 'docs/armour.html', importKey: null, text: lf(readFileSync(join(REPO, 'assets/armour.html'), 'utf8')), textFromFile: true });
  return jobs;
}

// ---- WebP through Windows' codec ---------------------------------------------------------------------------------------------------

function decodeWebps(jobs, cache) {
  const todo = jobs.filter((job) => job.webp);
  const out = mkdtempSync(join(tmpdir(), 'hacs-webp-'));
  const results = new Map();
  try {
    const listed = [];
    for (const job of todo) {
      const source = join(REPO, job.source.path);
      job.sourceBytes = readFileSync(source);
      const sourceSha = sha(job.sourceBytes);
      const cached = cache?.get(job.key);
      const target = join(GA, job.target);
      if (cached && cached.sourceSha256 === sourceSha && existsSync(target) && sha(readFileSync(target)) === cached.targetSha256) {
        results.set(job.key, { bytes: readFileSync(target), width: cached.width, height: cached.height, decodedFormat: cached.decodedFormat, pixelsSha256: cached.pixelsSha256 });
      } else listed.push(`${source.replace(/\//g, '\\')}|${join(out, `${listed.length}.png`)}`);
      job.sourceSha256 = sourceSha;
    }
    const pending = todo.filter((job) => !results.has(job.key));
    if (pending.length) {
      const list = join(out, 'list.txt');
      writeFileSync(list, `${listed.join('\n')}\n`);
      const run = spawnSync('powershell.exe', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', join(HERE, 'webp2png.ps1'), '-List', list], { encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 });
      if (run.status !== 0) throw new Error(`webp2png.ps1 failed (${run.status}): ${run.stderr || run.stdout}`);
      const lines = run.stdout.split(/\r?\n/).filter((line) => line.startsWith('{'));
      if (lines.length !== pending.length) throw new Error(`webp2png.ps1 decoded ${lines.length} of ${pending.length}: ${run.stderr}`);
      pending.forEach((job, index) => {
        const line = JSON.parse(lines[index]);
        results.set(job.key, { bytes: readFileSync(join(out, `${index}.png`)), width: line.width, height: line.height, decodedFormat: line.decodedFormat, pixelsSha256: line.pixelsSha256 });
      });
    }
  } finally {
    rmSync(out, { recursive: true, force: true });
  }
  return results;
}

// ---- build and write ------------------------------------------------------------------------------------------------------------------

function readManifest() {
  try {
    return JSON.parse(readFileSync(MANIFEST, 'utf8'));
  } catch {
    return null;
  }
}

async function build() {
  const jobs = await plan();
  const old = FULL || CHECK ? null : readManifest();
  const cache = old ? new Map(old.assets.filter((entry) => entry.sourceFormat === 'webp').map((entry) => [entry.key, entry])) : null;
  const decoded = decodeWebps(jobs, cache);
  const entries = [];
  const outputs = new Map();
  for (const job of jobs) {
    let bytes = job.bytes ?? null;
    const entry = { key: job.key, group: job.group, kind: job.kind, source: job.source, target: `Assets/Hacs/GameAssets/${job.target}`, sourceSha256: '', targetSha256: '', format: job.format, sourceFormat: job.sourceFormat, bytes: 0, width: 0, height: 0, pixelsSha256: '', audio: null, import: job.importKey ? { ...(job.kind === 'audio' ? IMPORT[job.importKey] : IMPORT[job.importKey]) } : null };
    if (job.webp) {
      const result = decoded.get(job.key);
      bytes = result.bytes;
      entry.sourceSha256 = sha(job.sourceBytes);
      entry.decodedFormat = result.decodedFormat;
      entry.pixelsSha256 = result.pixelsSha256;
      const png = pngInfo(bytes);
      if (png.width !== result.width || png.height !== result.height) throw new Error(`${job.key}: the PNG is ${png.width}x${png.height}, the decode ${result.width}x${result.height}`);
      if (png.rgbaSha256 !== result.pixelsSha256) throw new Error(`${job.key}: the PNG's pixels are not the decoded WebP's (round trip broken)`);
      entry.width = png.width;
      entry.height = png.height;
    } else if (job.text !== undefined) {
      bytes = Buffer.from(job.text, 'utf8');
      entry.sourceSha256 = job.textFromFile ? sha(bytes) : sha(bytes);
    } else {
      entry.sourceSha256 = sha(bytes);
    }
    if (job.format === 'png' && !job.webp) {
      const png = pngInfo(bytes);
      entry.width = png.width;
      entry.height = png.height;
      entry.pixelsSha256 = png.rgbaSha256 ?? '';
    } else if (job.format === 'jpeg') {
      Object.assign(entry, jpegSize(bytes));
    } else if (job.format === 'mp3') {
      entry.audio = mp3Info(bytes);
    }
    entry.bytes = bytes.length;
    entry.targetSha256 = sha(bytes);
    if (!entry.pixelsSha256) delete entry.pixelsSha256;
    if (!entry.width) { delete entry.width; delete entry.height; }
    if (!entry.audio) delete entry.audio;
    if (!entry.import) delete entry.import;
    entries.push(entry);
    outputs.set(job.target, { bytes, text: job.kind === 'text' });
  }
  // The stories' own recordings (unity/Tools~/audio/story-sounds.mjs) are in the manifest beside the web's, and no strays of this script's.
  for (const entry of readManifest()?.assets ?? []) if (entry.source.path?.startsWith('unity/Assets/Hacs/GameAssets/samples/')) entries.push(entry);
  entries.sort((a, b) => (a.key < b.key ? -1 : a.key > b.key ? 1 : 0));
  const manifest = {
    version: 1,
    generator: 'unity/Tools~/assets/convert.mjs',
    note: 'Every asset the web game loads that no other slice converts; see unity/Tools~/assets/INVENTORY.md. Keys are the JS own names. Hashes are SHA-256 (text: over LF line endings).',
    count: entries.length,
    assets: entries,
  };
  return { manifest, outputs };
}

function strays(outputs) {
  const known = new Set([...outputs.keys()].map((target) => posix(join(GA, target))));
  const groups = [...new Set([...outputs.keys()].map((target) => target.split('/')[0]))];
  const found = [];
  const walk = (dir) => {
    for (const name of readdirSync(dir)) {
      const path = join(dir, name);
      if (statSync(path).isDirectory()) walk(path);
      else if (!name.endsWith('.meta') && !known.has(posix(path))) found.push(path);
    }
  };
  for (const group of groups) if (existsSync(join(GA, group))) walk(join(GA, group));
  return found;
}

async function main() {
  const { manifest, outputs } = await build();
  let ok = true;
  const generator = 'assets/convert.mjs';
  for (const [target, { bytes, text }] of outputs) {
    const path = join(GA, target);
    if (text) {
      ok = writeGeneratedFile(path, bytes.toString('utf8'), { generator, label: target }) && ok;
    } else {
      const have = existsSync(path) ? readFileSync(path) : null;
      if (CHECK) {
        if (!have || !have.equals(bytes)) { console.error(`convert.mjs --check: ${target} differs or is missing`); ok = false; }
      } else if (!have || !have.equals(bytes)) {
        mkdirSync(dirname(path), { recursive: true });
        writeFileSync(path, bytes);
      }
    }
  }
  ok = writeGeneratedFile(MANIFEST, `${JSON.stringify(manifest, null, 1)}\n`, { generator, label: 'manifest.json' }) && ok;
  const ours = new Set(manifest.assets.filter((entry) => entry.source.path?.startsWith('unity/Assets/Hacs/GameAssets/samples/')).map((entry) => posix(join(REPO, 'unity', entry.target))));
  const stray = strays(outputs).filter((path) => !ours.has(posix(path)));
  if (stray.length) {
    if (CHECK) { for (const path of stray) console.error(`convert.mjs --check: stray file ${relative(REPO, path)}`); ok = false; }
    else for (const path of stray) { unlinkSync(path); const meta = `${path}.meta`; if (existsSync(meta)) unlinkSync(meta); }
  }
  const total = manifest.assets.reduce((sum, entry) => sum + entry.bytes, 0);
  const groups = {};
  for (const entry of manifest.assets) { groups[entry.group] ??= { files: 0, bytes: 0 }; groups[entry.group].files += 1; groups[entry.group].bytes += entry.bytes; }
  console.log(`${manifest.count} assets, ${(total / 1048576).toFixed(1)} MB:`, Object.entries(groups).map(([name, g]) => `${name} ${g.files} (${(g.bytes / 1048576).toFixed(2)} MB)`).join(', '));
  if (CHECK) console.log(ok ? 'convert.mjs --check: up to date' : 'convert.mjs --check: FAILED');
  process.exit(ok ? 0 : 1);
}

main().catch((error) => { console.error(error); process.exit(1); });
