// The leaf atlas of the official look's trees (slice L3): src/env/trees.js envLeafTexture(), a 1536 x 1536 RGBA picture (3 x 3 tiles of 512) that the page paints on a
// canvas, so no Node run can make it: it was taken from the game page itself (Chrome 156.0.8078.129; probe-lite look, __looks.stage('field-cavalry'), the crown material's
// uniforms.uLeaves.value in the scene) and is kept here as a lossless PNG.
//
//   node unity/Tools~/assets/leafatlas.mjs --make <raw.bin>   writes leafatlas/leaf-atlas.png from the page's raw bytes (9,437,184: the DataTexture's image.data as it is)
//   node unity/Tools~/assets/leafatlas.mjs --check            decodes the committed PNG, puts its rows back in the order the page uploads them, and fails unless their SHA-256
//                                                             is the one pinned below
//
// ROW ORDER. The page's DataTexture has flipY false: its row 0 is the bottom of the picture (v = 0). A PNG's first row is the top, and Unity imports it as v = 1, so the PNG holds the
// rows in reverse: the PNG's last row is the page's row 0. Then Unity's Texture2D.GetPixels32() (row 0 at v = 0) is the page's bytes as they are.
// convert.mjs copies the PNG into GameAssets (key env/leaf-atlas); its pixelsSha256 there is over the PNG's own (reversed) rows, top to bottom, as for every picture.

import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { deflateSync, inflateSync } from 'node:zlib';

const HERE = dirname(fileURLToPath(import.meta.url));
export const PNG_PATH = join(HERE, 'leafatlas', 'leaf-atlas.png');
export const SIZE = 1536;
/** SHA-256 of the page's raw RGBA bytes, rows as uploaded (checked on both ends when it was taken). */
export const RAW_SHA256 = '68e9ad7d66222c266c886ce0c94137479aefefaf02eea618676eb5bf8a229a29';
export const BROWSER = 'Chrome 156.0.8078.129';

const sha = (bytes) => createHash('sha256').update(bytes).digest('hex');
const crcTable = Array.from({ length: 256 }, (_, n) => { let c = n; for (let k = 0; k < 8; k += 1) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; return c >>> 0; });
const crc = (bytes) => { let c = 0xffffffff; for (const b of bytes) c = crcTable[(c ^ b) & 255] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; };
function chunk(type, body) {
  const out = Buffer.alloc(12 + body.length);
  out.writeUInt32BE(body.length, 0);
  out.write(type, 4, 'latin1');
  body.copy(out, 8);
  out.writeUInt32BE(crc(out.subarray(4, 8 + body.length)), 8 + body.length);
  return out;
}

/** The PNG of raw page rows (RGBA8, row 0 = v 0): rows reversed, each with the Paeth filter (a leaf atlas is smooth and compresses well). */
export function encode(raw) {
  const stride = SIZE * 4;
  const lines = [];
  const rows = Array.from({ length: SIZE }, (_, y) => raw.subarray((SIZE - 1 - y) * stride, (SIZE - y) * stride));
  for (let y = 0; y < SIZE; y += 1) {
    const line = Buffer.alloc(1 + stride);
    line[0] = 4;
    for (let x = 0; x < stride; x += 1) {
      const left = x >= 4 ? rows[y][x - 4] : 0;
      const up = y ? rows[y - 1][x] : 0;
      const upLeft = y && x >= 4 ? rows[y - 1][x - 4] : 0;
      line[1 + x] = (rows[y][x] - paeth(left, up, upLeft)) & 255;
    }
    lines.push(line);
  }
  const header = Buffer.alloc(13);
  header.writeUInt32BE(SIZE, 0);
  header.writeUInt32BE(SIZE, 4);
  header[8] = 8;
  header[9] = 6;
  return Buffer.concat([Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]), chunk('IHDR', header), chunk('IDAT', deflateSync(Buffer.concat(lines), { level: 9 })), chunk('IEND', Buffer.alloc(0))]);
}

function paeth(left, up, upLeft) {
  const guess = left + up - upLeft;
  const da = Math.abs(guess - left);
  const db = Math.abs(guess - up);
  const dc = Math.abs(guess - upLeft);
  return da <= db && da <= dc ? left : db <= dc ? up : upLeft;
}

/** The page's raw bytes back out of the PNG (rows put back in the page's order). */
export function decode(png) {
  let at = 8;
  const parts = [];
  let header = null;
  while (at < png.length) {
    const length = png.readUInt32BE(at);
    const type = png.toString('latin1', at + 4, at + 8);
    const body = png.subarray(at + 8, at + 8 + length);
    if (type === 'IHDR') header = { width: body.readUInt32BE(0), height: body.readUInt32BE(4), depth: body[8], colorType: body[9], interlace: body[12] };
    else if (type === 'IDAT') parts.push(body);
    at += 12 + length;
  }
  if (!header || header.width !== SIZE || header.height !== SIZE || header.depth !== 8 || header.colorType !== 6 || header.interlace !== 0) throw new Error(`the PNG is not ${SIZE}x${SIZE} RGBA8`);
  const stride = SIZE * 4;
  const data = inflateSync(Buffer.concat(parts));
  const rows = Buffer.alloc(stride * SIZE);
  for (let y = 0; y < SIZE; y += 1) {
    const filter = data[y * (stride + 1)];
    for (let x = 0; x < stride; x += 1) {
      const left = x >= 4 ? rows[y * stride + x - 4] : 0;
      const up = y ? rows[(y - 1) * stride + x] : 0;
      const upLeft = y && x >= 4 ? rows[(y - 1) * stride + x - 4] : 0;
      const predictor = filter === 1 ? left : filter === 2 ? up : filter === 3 ? (left + up) >> 1 : filter === 4 ? paeth(left, up, upLeft) : 0;
      rows[y * stride + x] = (data[y * (stride + 1) + 1 + x] + predictor) & 255;
    }
  }
  const raw = Buffer.alloc(stride * SIZE);
  for (let y = 0; y < SIZE; y += 1) rows.copy(raw, (SIZE - 1 - y) * stride, y * stride, (y + 1) * stride);
  return raw;
}

if (process.argv[1] && process.argv[1].endsWith('leafatlas.mjs')) {
  const make = process.argv.indexOf('--make');
  if (make >= 0) {
    const raw = readFileSync(process.argv[make + 1]);
    if (raw.length !== SIZE * SIZE * 4 || sha(raw) !== RAW_SHA256) throw new Error('the raw file is not the pinned page atlas (size or SHA-256)');
    mkdirSync(dirname(PNG_PATH), { recursive: true });
    writeFileSync(PNG_PATH, encode(raw));
    console.log(`wrote ${PNG_PATH}`);
  } else if (process.argv.includes('--check')) {
    if (!existsSync(PNG_PATH)) { console.error('leafatlas.mjs --check: the PNG is missing'); process.exit(1); }
    const raw = decode(readFileSync(PNG_PATH));
    const ok = sha(raw) === RAW_SHA256;
    console.log(ok ? `leafatlas.mjs --check: the PNG gives the page's bytes (${RAW_SHA256.slice(0, 12)}, ${BROWSER})` : 'leafatlas.mjs --check: FAILED, the PNG does not give the pinned bytes');
    process.exit(ok ? 0 : 1);
  } else {
    console.error('usage: leafatlas.mjs --make <raw.bin> | --check');
    process.exit(1);
  }
}
