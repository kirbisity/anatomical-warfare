// The flagship A/B's numbers (slice F2): per picture, its tonality and the men against the ground behind them.
//
// Usage: node unity/Tools~/abmeasure.mjs [--mask <mask.png>] <picture.png> [<picture.png> ...]
// Pictures are 8-bit PNGs (RGB or RGBA, no interlace: what Unity's EncodeToPNG and a canvas' toDataURL write). Per picture it prints:
//   hist    the share of pixels in each tenth of luma (Rec. 709 weights on the display values, 0..1), in %
//   mean    the mean luma
//   crushed the share of pixels with luma under 0.04 (crushed blacks), in %
//   clipped the share over 0.96 (clipped whites), in %
//   sat     the mean saturation (HSV: (max - min) / max)
//   men/gnd with --mask: the mean luma of the men (the mask's opaque pixels, eroded 3 px so a pose a frame apart does not bleed) and of
//           the ground and air behind them (a ring 12 to 60 px round the men, outside the mask grown 6 px); `contrast` is
//           (men - ground) / (men + ground) (Michelson), and `rms` the men's own luma spread (their local contrast, sd).
// The mask: a picture of the men alone on pure magenta (webshots.mjs --mask writes one per shot from the page: the same fight, pose and
// camera), so the same pixels are measured in the web's picture and in Unity's.
// --json prints one JSON line per picture instead of the table.

import { readFileSync } from 'node:fs';
import { inflateSync } from 'node:zlib';

/** Decode an 8-bit, non-interlaced PNG to { width, height, rgba }. */
export function readPng(path) {
  const data = readFileSync(path);
  if (data.readUInt32BE(0) !== 0x89504e47) throw new Error(`${path}: not a PNG`);
  let at = 8, width = 0, height = 0, depth = 0, type = 0, interlace = 0;
  const idat = [];
  while (at < data.length) {
    const length = data.readUInt32BE(at);
    const kind = data.toString('latin1', at + 4, at + 8);
    const body = data.subarray(at + 8, at + 8 + length);
    if (kind === 'IHDR') { width = body.readUInt32BE(0); height = body.readUInt32BE(4); depth = body[8]; type = body[9]; interlace = body[12]; }
    else if (kind === 'IDAT') idat.push(body);
    else if (kind === 'IEND') break;
    at += 12 + length;
  }
  if (depth !== 8 || interlace !== 0 || (type !== 2 && type !== 6)) throw new Error(`${path}: only 8-bit RGB or RGBA, not interlaced (depth ${depth}, type ${type})`);
  const channels = type === 6 ? 4 : 3;
  const raw = inflateSync(Buffer.concat(idat));
  const stride = width * channels;
  const rgba = new Uint8Array(width * height * 4);
  const previous = new Uint8Array(stride);
  const line = new Uint8Array(stride);
  for (let y = 0; y < height; y += 1) {
    const filter = raw[y * (stride + 1)];
    const row = raw.subarray(y * (stride + 1) + 1, (y + 1) * (stride + 1));
    for (let x = 0; x < stride; x += 1) {
      const a = x >= channels ? line[x - channels] : 0;
      const b = previous[x];
      const c = x >= channels ? previous[x - channels] : 0;
      let v = row[x];
      if (filter === 1) v += a;
      else if (filter === 2) v += b;
      else if (filter === 3) v += (a + b) >> 1;
      else if (filter === 4) {
        const p = a + b - c, pa = Math.abs(p - a), pb = Math.abs(p - b), pc = Math.abs(p - c);
        v += pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
      }
      line[x] = v & 255;
    }
    for (let x = 0; x < width; x += 1) {
      const o = (y * width + x) * 4;
      rgba[o] = line[x * channels]; rgba[o + 1] = line[x * channels + 1]; rgba[o + 2] = line[x * channels + 2]; rgba[o + 3] = channels === 4 ? line[x * channels + 3] : 255;
    }
    previous.set(line);
  }
  return { width, height, rgba };
}

const luma = (r, g, b) => (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255;

/** A mask (1 where the men are) from a picture of them on magenta, at the size wanted (nearest sample). */
function maskOf(path, width, height) {
  const m = readPng(path);
  const out = new Uint8Array(width * height);
  for (let y = 0; y < height; y += 1) {
    for (let x = 0; x < width; x += 1) {
      const sx = Math.min(m.width - 1, Math.floor((x * m.width) / width)), sy = Math.min(m.height - 1, Math.floor((y * m.height) / height));
      const o = (sy * m.width + sx) * 4;
      const r = m.rgba[o], g = m.rgba[o + 1], b = m.rgba[o + 2];
      out[y * width + x] = Math.abs(r - 255) + g + Math.abs(b - 255) > 90 ? 1 : 0;
    }
  }
  return out;
}

/** The mask grown (r > 0) or shrunk (r < 0) by |r| px (a square's reach, in two passes). */
function morph(mask, width, height, r) {
  const grow = r > 0, reach = Math.abs(r);
  const pass = (from, horizontal) => {
    const to = new Uint8Array(from.length);
    for (let y = 0; y < height; y += 1) {
      for (let x = 0; x < width; x += 1) {
        let v = grow ? 0 : 1;
        for (let k = -reach; k <= reach && (grow ? v === 0 : v === 1); k += 1) {
          const xx = horizontal ? x + k : x, yy = horizontal ? y : y + k;
          const s = xx < 0 || yy < 0 || xx >= width || yy >= height ? 0 : from[yy * width + xx];
          v = grow ? s : Math.min(v, s);
        }
        to[y * width + x] = v;
      }
    }
    return to;
  };
  return pass(pass(mask, true), false);
}

export function measure(path, maskPath = null) {
  const { width, height, rgba } = readPng(path);
  const hist = new Array(10).fill(0);
  let sum = 0, crushed = 0, clipped = 0, sat = 0;
  const n = width * height;
  const Y = new Float32Array(n);
  for (let i = 0; i < n; i += 1) {
    const r = rgba[i * 4], g = rgba[i * 4 + 1], b = rgba[i * 4 + 2];
    const y = luma(r, g, b);
    Y[i] = y;
    sum += y;
    hist[Math.min(9, Math.floor(y * 10))] += 1;
    if (y < 0.04) crushed += 1;
    if (y > 0.96) clipped += 1;
    const max = Math.max(r, g, b), min = Math.min(r, g, b);
    sat += max > 0 ? (max - min) / max : 0;
  }
  const result = {
    picture: path.replace(/^.*[\\/]/, ''),
    hist: hist.map((count) => +((count / n) * 100).toFixed(1)),
    mean: +(sum / n).toFixed(3),
    crushed: +((crushed / n) * 100).toFixed(2),
    clipped: +((clipped / n) * 100).toFixed(2),
    sat: +(sat / n).toFixed(3),
  };
  if (maskPath) {
    const mask = maskOf(maskPath, width, height);
    const men = morph(mask, width, height, -3);
    const near = morph(mask, width, height, 12);
    const far = morph(mask, width, height, 60);
    let menSum = 0, menSq = 0, menN = 0, gndSum = 0, gndN = 0;
    for (let i = 0; i < n; i += 1) {
      if (men[i]) { menSum += Y[i]; menSq += Y[i] * Y[i]; menN += 1; }
      else if (far[i] && !near[i]) { gndSum += Y[i]; gndN += 1; }
    }
    const lm = menSum / Math.max(1, menN), lg = gndSum / Math.max(1, gndN);
    Object.assign(result, { men: +lm.toFixed(3), ground: +lg.toFixed(3), contrast: +((lm - lg) / Math.max(1e-6, lm + lg)).toFixed(3), rms: +Math.sqrt(Math.max(0, menSq / Math.max(1, menN) - lm * lm)).toFixed(3), menShare: +((menN / n) * 100).toFixed(1) });
  }
  return result;
}

if (process.argv[1] && process.argv[1].replace(/\\/g, '/').endsWith('abmeasure.mjs')) {
  const args = process.argv.slice(2);
  const json = args.includes('--json');
  const at = args.indexOf('--mask');
  const mask = at >= 0 ? args[at + 1] : null;
  const pictures = args.filter((arg, index) => arg !== '--json' && index !== at && index !== at + 1);
  for (const picture of pictures) {
    const r = measure(picture, mask);
    if (json) console.log(JSON.stringify(r));
    else console.log(`${r.picture.padEnd(34)} mean ${r.mean.toFixed(3)} crushed ${String(r.crushed).padStart(5)}% clipped ${String(r.clipped).padStart(5)}% sat ${r.sat.toFixed(3)}${r.men !== undefined ? ` men ${r.men.toFixed(3)} ground ${r.ground.toFixed(3)} contrast ${r.contrast.toFixed(3)} rms ${r.rms.toFixed(3)}` : ''}  hist ${r.hist.join(' ')}`);
  }
}
