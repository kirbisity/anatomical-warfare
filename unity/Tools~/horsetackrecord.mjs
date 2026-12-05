// What the Unity port's horse tack view (slice G7b, unity/Assets/Hacs/Viewer/Horse) is given of a horse beyond G7's HORSE block: HRPL v9's TACK block of a
// fighter who rides. Written from here by the recorder (replay.mjs), read by the golden tool and the bake (golden/horsetack.mjs, horsetackbake.mjs) and by
// the C# reader (RecordedJsFrames), so the file and the golden cannot disagree.
//
// TACK (v9, after the fighter's OUTFIT block; only for a fighter who has a horse):
//   str corner                    horse.corner ('red', 'blue' or ''): horsemesh.js `dyed`, the saddle cloth's colour (blue: a blue cloth, else red)
//   u8 finished                   1 if horse.finish is an object (mountOf), else 0 (and nothing below)
//   str style                     finish.style ('fluted', 'etched', 'plain', or '' unset): horseview.js horseModelFor's `style`, read only on a plate bard
//   value steel, lace, cloth, gold   finish.steel, .lace, .cloth, .gold: each u8 tag (0 none, 1 number, 2 string) then f64 or str; what horseview.js
//                                 bardMaterial reads (the steel's tint, a laced bard's lacing, a brigandine's cloth and studs)
// The model's key (horsemesh.js horseModelKey) is [breed, barding, style, coat, seed, caparison, detail, corner, base]; the withers are not in it.

const NONE = 0;
const NUMBER = 1;
const STRING = 2;

/** The static tack record of a horse: what horsemesh.js and horseview.js read of it besides the HORSE block's. */
export function tackRecord(horse) {
  const finish = horse.finish && typeof horse.finish === 'object' ? horse.finish : null;
  return {
    corner: horse.corner === undefined || horse.corner === null ? '' : String(horse.corner),
    finished: finish ? 1 : 0,
    style: finish?.style === undefined || finish.style === null ? '' : String(finish.style),
    values: ['steel', 'lace', 'cloth', 'gold'].map((key) => finish?.[key] ?? null),
  };
}

/** Write a tack record with the replay writer's `u8`, `f64` and `str`. */
export function writeTack(out, tack) {
  out.str(tack.corner);
  out.u8(tack.finished);
  if (!tack.finished) return;
  out.str(tack.style);
  for (const value of tack.values) {
    if (value === null || value === undefined) out.u8(NONE);
    else if (typeof value === 'number') { out.u8(NUMBER); out.f64(value); } else { out.u8(STRING); out.str(String(value)); }
  }
}

/** Read a tack record from a Buffer at `at`; returns { tack, at }. */
export function readTack(raw, at) {
  const u8 = () => raw.readUInt8(at++);
  const str = () => { const n = u8(); const s = raw.toString('utf8', at, at + n); at += n; return s; };
  const tack = { corner: str(), finished: u8(), style: '', values: [null, null, null, null] };
  if (tack.finished) {
    tack.style = str();
    for (let k = 0; k < 4; k += 1) {
      const tag = u8();
      if (tag === NUMBER) { tack.values[k] = raw.readDoubleLE(at); at += 8; } else if (tag === STRING) tack.values[k] = str();
    }
  }
  return { tack, at };
}

/** The offset after a tack record. */
export const skipTack = (raw, at) => readTack(raw, at).at;

/** The horse object the page's horsemesh.js and horseview.js see, from the HORSE block's record (horserecord.mjs) and the tack's. */
export function horseOf(record, tack) {
  const horse = { id: record.id, breed: record.breed, barding: record.barding, coat: record.coat, corner: tack.corner || undefined };
  if (record.caparison !== 255) horse.caparison = Boolean(record.caparison);
  if (tack.finished) {
    horse.finish = { style: tack.style || undefined };
    ['steel', 'lace', 'cloth', 'gold'].forEach((key, k) => { horse.finish[key] = tack.values[k]; });
  }
  return horse;
}
