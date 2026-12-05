// The helmet sheets' pixels for the Unity viewer (slice G4-W2): src/helmmaps-data.js (HELM_MAP_DATA) and src/knighthelms-data.js hold each helmet's
// atlas as base64 WebP (albedo, normal, orm); Unity cannot import WebP, so this decodes them with Windows' own codec (WIC, through
// unity/Tools~/decode-webp-raw.ps1: the Microsoft WebP Image Extension) and writes them as raw RGBA the viewer loads.
//
//   node unity/Tools~/convert-helmsheets.mjs           writes unity/Assets/Hacs/Viewer/Resources/hacs-helmsheets.bytes
//   node unity/Tools~/convert-helmsheets.mjs --check   decodes again and compares with the file (exit 1 if different)
//
// Only the sheets the meshes of helmets.bytes wear are written (SHEETS below: the pilots' men: the knight's sallet, the samurai's menpo, and the Ming, Qing and kettle-hat sheets (G4-W2b)).
// WIC's WebP decoder is not Chrome's libwebp: a pixel may differ from the page's in its last bit (a look difference, not a geometry one).
// File (one gzip stream, mtime 0, little endian): "HHSB" u16 version(1) u16 images; each image: u8 length + UTF-8 sheet name, u8 kind (0 albedo,
// 1 normal, 2 orm), u16 width, u16 height, width*height*4 bytes R, G, B, A (straight alpha, top row first).

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { gzipSync } from 'node:zlib';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
export const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Resources', 'hacs-helmsheets.bytes');
export const SHEETS = ['knightSallet', 'maskMenpo', 'formKettleRidged', 'formTurbanTurkman'];
export const KINDS = ['albedo', 'normal', 'orm'];

/** The sheets as decoded images [{ name, kind, width, height, rgba }] (the order of SHEETS, then KINDS). */
export async function decodeSheets(sheets = SHEETS) {
  // (importing knighthelms.js adds its sheets to HELM_MAP_DATA, as the page's own import does)
  await import(pathToFileURL(join(ROOT, 'src', 'knighthelms.js')).href);
  const { HELM_MAP_DATA } = await import(pathToFileURL(join(ROOT, 'src', 'helmmaps-data.js')).href);
  const dir = mkdtempSync(join(tmpdir(), 'hacs-helm-'));
  try {
    const pairs = [];
    const jobs = [];
    for (const name of sheets) {
      const data = HELM_MAP_DATA[name];
      if (!data) throw new Error(`no helmet sheet ${name}`);
      KINDS.forEach((kind, k) => {
        const webp = join(dir, `${name}-${kind}.webp`);
        const raw = join(dir, `${name}-${kind}.bgra`);
        writeFileSync(webp, Buffer.from(data[kind], 'base64'));
        pairs.push(webp, raw);
        jobs.push({ name, kind: k, raw });
      });
    }
    execFileSync('powershell', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', join(HERE, 'decode-webp-raw.ps1'), ...pairs], { stdio: ['ignore', 'inherit', 'inherit'] });
    return jobs.map((job) => {
      const file = readFileSync(job.raw);
      const width = file.readInt32LE(0);
      const height = file.readInt32LE(4);
      const rgba = Buffer.alloc(width * height * 4);
      for (let p = 0; p < width * height; p += 1) {
        rgba[p * 4] = file[8 + p * 4 + 2];
        rgba[p * 4 + 1] = file[8 + p * 4 + 1];
        rgba[p * 4 + 2] = file[8 + p * 4];
        rgba[p * 4 + 3] = file[8 + p * 4 + 3];
      }
      return { name: job.name, kind: job.kind, width, height, rgba };
    });
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
}

export function encodeSheets(images) {
  const parts = [];
  const header = Buffer.alloc(8);
  header.write('HHSB', 0, 'latin1');
  header.writeUInt16LE(1, 4);
  header.writeUInt16LE(images.length, 6);
  parts.push(header);
  for (const image of images) {
    const name = Buffer.from(image.name, 'utf8');
    const head = Buffer.alloc(1 + name.length + 1 + 2 + 2);
    let at = 0;
    head.writeUInt8(name.length, at); at += 1;
    name.copy(head, at); at += name.length;
    head.writeUInt8(image.kind, at); at += 1;
    head.writeUInt16LE(image.width, at); at += 2;
    head.writeUInt16LE(image.height, at);
    parts.push(head, image.rgba);
  }
  return gzipSync(Buffer.concat(parts), { level: 9 });
}

if (process.argv[1] && pathToFileURL(process.argv[1]).href === import.meta.url) {
  const file = encodeSheets(await decodeSheets());
  if (process.argv.includes('--check')) {
    const same = existsSync(OUT) && readFileSync(OUT).equals(file);
    console.log(`hacs-helmsheets.bytes: ${file.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
    process.exit(same ? 0 : 1);
  }
  mkdirSync(dirname(OUT), { recursive: true });
  writeFileSync(OUT, file);
  console.log(`hacs-helmsheets.bytes: ${file.length} bytes`);
}
