// The music, at moments. A battle's own piece: loud at its opening, then faint under the fight for the rest of it (looped until
// the battle ends); the Noname boss fight while his bar shows; victory and defeat (once); and on the menus (the home screen and the
// screens opened from it) the game's main background piece. The rest of the time there is none: the ambience and the fight are the sound.
//
// The cues (audio/music/manifest.js): the scenes' pieces are supplied recordings fetched from beside the page (`file`), the stings
// embedded as base64 (`data`); each is fetched and decoded the first time it is wanted and kept. A loop plays on between its loop points (its seam is cross-faded in the
// file itself); a change of cue cross-fades one into the next. Under loud action the music ducks.
//
// A stage's place may have a piece of its own (manifest PLACE_MUSIC: a section, or a named region): in it, that piece is the opening's, cross-faded
// in as the player enters and out as he leaves (`musicPlaceAt`, with a margin at its edge).
//
// `musicMoment`, `musicPlaces` and `musicPlaceAt` are pure (Node tests); `createMusic` plays.

import { MUSIC_CUES, PLACE_MUSIC, cueFor } from './music/manifest.js';

/**
 * The music's numbers: the fade of one cue into the next (s); how long a battle's piece plays loud at its opening (s), how loud
 * (`loud`, over the cue's own level: +3 dB), and the faint level it then sinks to over `sink` s and keeps under the fight to its end
 * (`bed`, a share of the cue's level: -13 dB, heard under the steel and the shouting, not over them); the duck's depth.
 */
export const MUSIC = { fade: 2, openingSeconds: 45, loud: 1.41, bed: 0.22, sink: 8, duck: 0.55, placeMargin: 1.5 };
// (`placeMargin`, m: a place's music is entered at its edge but left only this far past it, about two strides, so that a man walking along
// the edge, or standing in a doorway, does not flip the music back and forth.)

/** The games whose battle or run has its scene's piece (a stage and a Battle Mode battle are both 'level'; Last Stand Squad is 'lastgate'). */
const PIECE_GAMES = new Set(['level', 'lastgate']);

/**
 * The moment the game is at, for the music: { moment ('opening' | 'boss' | 'victory' | 'defeat' | null), key (one occurrence of
 * it: an opening is played once per world, and once more each time the player goes into or out of a place with its own piece) }. `info`:
 * { menu (a menu screen shown), game, worldId, worldAge (s), boss (a boss fight on: its room sealed or his bar shown), outcome ('victory' |
 * 'defeat' | null), outcomeAt (when that outcome came, if each is its own: a stage's deaths, one defeat cue for each), place (the scene's
 * place with music of its own he is in: musicPlaceAt) }.
 */
export function musicMoment(info) {
  if (info.outcome) return { moment: info.outcome, key: `${info.worldId}:${info.outcome}${info.outcomeAt != null ? `@${info.outcomeAt}` : ''}` };
  if (info.boss) return { moment: 'boss', key: `${info.worldId}:boss` };
  // A menu screen has the game's main background piece (manifest `menu`), one key for all the menus so it plays on from screen to screen.
  if (info.menu) return { moment: 'menu', key: 'menu' };
  // A battle's piece plays the whole battle: loud at first, then faint (createMusic's maintain). A place's piece is an opening of its own.
  if (PIECE_GAMES.has(info.game)) return { moment: 'opening', key: `${info.worldId}:opening${info.place ? `:${info.place}` : ''}` };
  return { moment: null, key: null };
}

/**
 * A scene's places with music of their own, where they are on its stage: [{ name, region }], `region` the section's bounds (a section of that id) or
 * the stage's named region (`stage.regions[name]`). Empty where the scene has none or there is no stage.
 */
export function musicPlaces(scene, stage) {
  if (!stage) return [];
  return Object.keys(PLACE_MUSIC[scene] ?? {})
    .map((name) => ({ name, region: stage.sections?.find((section) => section.id === name)?.bounds ?? stage.regions?.[name] ?? null }))
    .filter((place) => place.region);
}

/** The points a margin round [x, y, z] reaches: the point and one `margin` off it each way along each axis. */
const marginPoints = ([x, y, z], margin) => [[x, y, z], [x - margin, y, z], [x + margin, y, z], [x, y - margin, z], [x, y + margin, z], [x, y, z - margin], [x, y, z + margin]];

/**
 * The place (of `places`, musicPlaces) the player at `point` [x, y, z] is in for the music, given the one he was in (`held`, a name or null): he
 * stays in the held place while it is within `margin` of him, and only then is a place he stands right in taken (the first, in the
 * manifest's order); else none. `contains(region, x, z, y)`: the stage's test (levelmode/stage.js regionContains), passed in so that this is pure.
 */
export function musicPlaceAt(places, held, point, contains, margin = MUSIC.placeMargin) {
  const kept = held && places.find((place) => place.name === held);
  if (kept && marginPoints(point, margin).some(([x, y, z]) => contains(kept.region, x, z, y))) return held;
  const [x, y, z] = point;
  return places.find((place) => contains(place.region, x, z, y))?.name ?? null;
}

/** base64 → ArrayBuffer. */
function bytesOf(base64) {
  const text = atob(base64);
  const bytes = new Uint8Array(text.length);
  for (let index = 0; index < text.length; index += 1) bytes[index] = text.charCodeAt(index);
  return bytes.buffer;
}

/** A cue's bytes: its file fetched (MUSIC_FILE_BASE before its path, where the page is not beside assets/), or its embedded base64. */
async function bytesOfCue(cue) {
  if (!cue.file) return bytesOf(cue.data);
  const response = await fetch(`${MUSIC_FILE_BASE}${cue.file}`);
  if (!response.ok) throw new Error(`${cue.file}: ${response.status}`);
  return response.arrayBuffer();
}

/** Where the cues' files are, before their paths ('' beside the page; a page put elsewhere sets it: the music board). */
export let MUSIC_FILE_BASE = '';
export function setMusicFileBase(base) {
  MUSIC_FILE_BASE = base;
}

/**
 * The player: `update({ moment, key, scene, duck }, when)` once a tick: the cue for the moment (manifest cueFor) played, looped and
 * cross-faded; `play(id)` a cue now (the bench); `stop()`. `onMissing(moment)`: told when a victory or defeat has no cue (the engine
 * plays a sting instead).
 */
export function createMusic(ctx, out, { onMissing = () => {} } = {}) {
  const decoded = new Map();
  const master = ctx.createGain();
  master.connect(out);
  let current = null;
  let wantedKey = null;
  let finished = new Set();

  function decode(id) {
    if (!decoded.has(id)) {
      const cue = MUSIC_CUES[id];
      decoded.set(id, cue ? bytesOfCue(cue).then((bytes) => ctx.decodeAudioData(bytes)).catch((error) => {
        console.warn(`Anatomical Warfare: the music cue ${id} could not be decoded`, error);
        return null;
      }) : Promise.resolve(null));
    }
    return decoded.get(id);
  }

  /** One copy of a cue from `when`, fading in over `fadeIn` s; returns { source, gain, ends }. */
  function copyOf(track, when, fadeIn) {
    const { buffer, cue } = track;
    const source = ctx.createBufferSource();
    source.buffer = buffer;
    const gain = ctx.createGain();
    const level = cue.gain ?? 1;
    gain.gain.setValueAtTime(fadeIn > 0 ? 0.0001 : level, when);
    if (fadeIn > 0) gain.gain.linearRampToValueAtTime(level, when + fadeIn);
    source.connect(gain);
    gain.connect(track.bus);
    source.onended = () => {
      source.disconnect();
      gain.disconnect();
    };
    // A loop's cross-fade is in the file itself (tools/music-convert.py lays its own end over its start), so the source loops
    // between the manifest's points as it is, and plays on until it is released.
    if (cue.loop) {
      source.loop = true;
      source.loopStart = cue.loopStart ?? 0;
      source.loopEnd = Math.min(buffer.duration, cue.loopEnd ?? buffer.duration);
      source.start(when);
      return { source, gain, ends: Infinity };
    }
    source.start(when);
    const ends = when + buffer.duration;
    source.stop(ends + 0.05);
    return { source, gain, ends };
  }

  /** Fade a track out over `seconds` and let it go. */
  function release(track, when, seconds = MUSIC.fade) {
    if (!track) return;
    track.released = true;
    track.bus.gain.cancelScheduledValues(when);
    track.bus.gain.setValueAtTime(track.bus.gain.value, when);
    track.bus.gain.linearRampToValueAtTime(0.0001, when + seconds);
    for (const copy of track.copies) copy.source.stop(when + seconds + 0.05);
    setTimeout(() => track.bus.disconnect(), (seconds + 0.2) * 1000);
  }

  async function start(id, key, moment, when) {
    const buffer = await decode(id);
    if (!buffer || wantedKey !== key) return;
    const cue = MUSIC_CUES[id];
    const bus = ctx.createGain();
    bus.connect(master);
    const at = Math.max(when, ctx.currentTime);
    const track = { id, key, moment, buffer, cue, bus, copies: [], begun: at, released: false, sunk: false };
    // (A battle's piece opens loud.)
    if (moment === 'opening') bus.gain.setValueAtTime(MUSIC.loud, at);
    release(current, at);
    track.copies.push(copyOf(track, at, current ? MUSIC.fade : 0.5));
    current = track;
  }

  /** Keep the playing cue going: the next copy of a loop laid over the last one's tail, an opening let go after its while. */
  function maintain(when) {
    const track = current;
    if (!track || track.released) return;
    const last = track.copies[track.copies.length - 1];
    // A battle's piece, its opening over, sinks to faint and plays on under the fight; a cue that does not loop is done when it ends.
    if (track.moment === 'opening' && !track.sunk && when - track.begun > MUSIC.openingSeconds) {
      track.sunk = true;
      track.bus.gain.cancelScheduledValues(when);
      track.bus.gain.setValueAtTime(track.bus.gain.value, when);
      track.bus.gain.linearRampToValueAtTime(MUSIC.bed, when + MUSIC.sink);
      return;
    }
    if (!track.cue.loop && when > last.ends) {
      finished.add(track.key);
      current = null;
    }
  }

  return {
    master,
    maintain,
    /** What is playing (the bench, tests): its cue, how many copies of it are laid down, and its level now (its bus, over the cue's own gain). */
    status: () => ({ id: current?.id ?? null, copies: current?.copies.length ?? 0, moment: current?.moment ?? null, level: current?.bus.gain.value ?? null, gain: current?.cue.gain ?? null }),
    update({ moment, key, scene, place = null, duck = 0 }, when) {
      master.gain.setTargetAtTime(1 - MUSIC.duck * Math.max(0, Math.min(1, duck)), when, 0.25);
      if (key !== wantedKey) {
        wantedKey = key;
        const id = moment && !finished.has(key) ? cueFor(scene, moment, place) : null;
        if (!id) {
          if ((moment === 'victory' || moment === 'defeat') && !finished.has(key)) onMissing(moment);
          if (key) finished.add(key);
          release(current, when);
          current = null;
        } else if (current?.id !== id) start(id, key, moment, when);
        else current.key = key;
      }
      maintain(when);
    },
    /** Play a cue now (the bench), whatever the moment. */
    play(id) {
      wantedKey = `bench:${id}:${ctx.currentTime}`;
      return start(id, wantedKey, 'bench', ctx.currentTime);
    },
    stop() {
      wantedKey = null;
      release(current, ctx.currentTime, 0.5);
      current = null;
    },
    forget() {
      finished = new Set();
    },
  };
}
