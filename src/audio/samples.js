// Recorded sound effects (src/audio/samples/*.mp3, cut from the user's clips: samples/README.md): a sword on a sword, a blade through
// flesh, a blow on bone, bones breaking, steel on plate, a man in armour walking, a weapon clattering down, a mace's swing, a pistol's
// shot; footsteps on stone, grass, mud and in water (walking and running); hooves on stone and on turf, and a horse's whinny; heels on a
// hard floor, a blow on a helmet, a blow on a wooden shield, punches and the fist's whoosh before them, thunder; a bow and a crossbow, a
// portcullis, a sword on mail and into leather (and variants derived from the takes: a fist on plate, lamellar, a blade's swing); a man's and a woman's
// cries (hurt, scream, moan, fear, dying), an army's charge; a robot's short (an electric shock), a heavy chain run and shaken, a man's and a
// woman's breath (in and out), a menu's tap and its chime; a bow's creak as it is drawn; the banzai, one voice and a crowd. And three ambience loops, the places' beds
// (ambience.js): rain, wind, a town's market; and a fire's crackle, looped at each fire near the ear (ambience.js FIRE_SOUND).
// Each set is a few takes of one sound; a take is picked at random each time.
//
// From the source (the ES-module page, index.html) the files are fetched from src/audio/samples/; the single-file bundle (tools/bundle.js) puts their
// bytes in SAMPLE_EMBED instead. Each is decoded once, when the AudioContext is made. Until a set has decoded, or where it fails, the
// synth plays as before (sfx/sampled.js decides which events a sample plays).
//
// A clip is cut with its transient at its start, but an MP3 decoder may put its priming silence ahead of it: each decoded buffer's own
// first loud sample is found and the clip is started from just before it, so the hit is heard at the instant it is scheduled.

/** The sets: each a list of files (names in samples/, without .mp3). */
export const SAMPLE_SETS = {
  clash: ['clash-1', 'clash-2', 'clash-3', 'clash-4', 'clash-5', 'clash-6', 'clash-7', 'clash-8'],
  slice: ['slice-1', 'slice-2'],
  gore: ['gore-1', 'gore-2', 'gore-3', 'gore-4'],
  bonehit: ['bonehit-1', 'bonehit-2', 'bonehit-3', 'bonehit-4'],
  bones: ['bones-1', 'bones-2', 'bones-3', 'bones-4', 'bones-5', 'bones-6'],
  break: ['break-1', 'break-2', 'break-3'],
  armourstep: Array.from({ length: 14 }, (_, index) => `armourstep-${index + 1}`),
  // Lamellae rattling on a man or a horse that moves (the user's clip of 2026-11-18): a lamellar or scale coat's step, a barded horse's hoof.
  lamellarstep: Array.from({ length: 5 }, (_, index) => `lamellarstep-${index + 1}`),
  // Mail's rings jingling as he walks (the user's clip of 2026-11-18).
  mailstep: Array.from({ length: 8 }, (_, index) => `mailstep-${index + 1}`),
  // The man played's deflect, his big deflect, and a weapon art's mortal blow (the user's clips of 2026-11-18): one take each.
  deflect: ['deflect-1'],
  bigdeflect: ['bigdeflect-1'],
  mortal: ['mortal-1'],
  clatter: ['clatter-1'],
  maceswing: ['maceswing-1'],
  gunshot: ['gunshot-1', 'gunshot-2'],
  'step-stone-walk': ['step-stone-walk-1', 'step-stone-walk-2', 'step-stone-walk-3', 'step-stone-walk-4', 'step-stone-walk-5'],
  'step-stone-run': ['step-stone-run-1', 'step-stone-run-2', 'step-stone-run-3', 'step-stone-run-4'],
  'step-grass-walk': ['step-grass-walk-1', 'step-grass-walk-2', 'step-grass-walk-3'],
  'step-grass-run': ['step-grass-run-1', 'step-grass-run-2'],
  'step-mud': ['step-mud-1', 'step-mud-2', 'step-mud-3'],
  'step-water': ['step-water-1', 'step-water-2', 'step-water-3', 'step-water-4', 'step-water-5', 'step-water-6'],
  'hoof-soft': Array.from({ length: 9 }, (_, index) => `hoof-soft-${index + 1}`),
  'hoof-stone': ['hoof-stone-1', 'hoof-stone-2', 'hoof-stone-3', 'hoof-stone-4'],
  neigh: ['neigh-1'],
  'step-heel': Array.from({ length: 6 }, (_, index) => `step-heel-${index + 1}`),
  helmet: ['helmet-1'],
  woodshield: ['woodshield-1'],
  // A weapon meeting a wooden shaft (a spear's, a polearm's, a staff, a gun's stock; the user's clip of 2026-11-26): a blow
  // knocking into the wood, and a blade drawn along it as it is turned aside.
  hafthit: ['hafthit-1', 'hafthit-2', 'hafthit-3', 'hafthit-4'],
  haftslide: ['haftslide-1', 'haftslide-2', 'haftslide-3'],
  punch: Array.from({ length: 7 }, (_, index) => `punch-${index + 1}`),
  fistswing: Array.from({ length: 5 }, (_, index) => `fistswing-${index + 1}`),
  // Thunder near (the crack and its roll; the 11-10 batch: a crack and roll, and that crack crossfaded into a long low rumble), and far
  // (the rumble alone, and a roll without its crack).
  thunder: ['thunder-1', 'thunder-2', 'thunder-3', 'thunder-4'],
  'thunder-far': ['thunder-far-1', 'thunder-far-2'],
  // (The 11-10 batch's one-shots: a bird's song cut at its gaps into five phrases; a drop of water into a pool.)
  bird: ['bird-1', 'bird-2', 'bird-3', 'bird-4', 'bird-5'],
  drip: ['drip-1'],
  // (The fourth batch: a body falling, a whip's lash, a wooden door's creak and its slam.)
  bodyfall: Array.from({ length: 5 }, (_, index) => `bodyfall-${index + 1}`),
  whip: ['whip-1'],
  'door-creak': ['door-creak-1', 'door-creak-2'],
  'door-slam': ['door-slam-1'],
  // (The fifth batch: a bow and a crossbow loosed, the crossbow's latch and its crank, a portcullis's chain and its slam, a sword on mail,
  // a sword stabbed into leather.)
  bow: ['bow-1'],
  crossbow: ['crossbow-1'],
  'crossbow-latch': ['crossbow-latch-1'],
  'crossbow-crank': ['crossbow-crank-1'],
  'portcullis-chain': ['portcullis-chain-1'],
  'portcullis-slam': ['portcullis-slam-1'],
  mail: ['mail-1', 'mail-2', 'mail-3'],
  stab: ['stab-1', 'stab-2', 'stab-3'],
  // Derived from the takes above (samples/README.md says from what): a fist or a shoulder on plate (the punch's thud under the plate's
  // clank, duller and shorter), a blow on lamellar or scale (the mail's rattle lower over a plate's knock), a blade's swing (the fist's and
  // the mace's whooshes, higher and thinner).
  platepunch: ['platepunch-1', 'platepunch-2', 'platepunch-3', 'platepunch-4'],
  lamellar: ['lamellar-1', 'lamellar-2', 'lamellar-3'],
  bladeswing: ['bladeswing-1', 'bladeswing-2', 'bladeswing-3', 'bladeswing-4'],
  // Steel on a steel shield: the shells' takes already here (a helmet's ring, steel on plate), none new.
  shieldclang: ['helmet-1', 'break-1', 'break-3'],
  // (The sixth batch: an electric shock, a heavy chain run over a wheel and shaken short, a man's and a woman's breath drawn in and let
  // out, a menu's tap and its chime.)
  shock: ['shock-1', 'shock-2', 'shock-3'],
  chain: ['chain-1', 'chain-2', 'chain-3'],
  shackle: ['shackle-1', 'shackle-2', 'shackle-3'],
  'breath-male-in': ['breath-male-in-1', 'breath-male-in-2', 'breath-male-in-3'],
  'breath-male-out': ['breath-male-out-1', 'breath-male-out-2', 'breath-male-out-3'],
  'breath-female-in': ['breath-female-in-1', 'breath-female-in-2', 'breath-female-in-3'],
  'breath-female-out': ['breath-female-out-1', 'breath-female-out-2', 'breath-female-out-3'],
  'ui-tap': ['ui-tap-1', 'ui-tap-2'],
  'ui-chime': ['ui-chime-1'],
  // (The seventh batch: a bow drawn, its wood and string bending: the whole creak, its first part and its tighter last part.)
  bowdraw: ['bowdraw-1', 'bowdraw-2', 'bowdraw-3'],
  // Cries (sfx/voice.js CRY_KINDS; chosen by audio/cries.js): a man's and a woman's, each a set per kind (a few composed of two pieces).
  // (A gag, cut from the user's recordings of 2026-11-24, a man's and a woman's, each with a lower take derived from it: the first sight and smell of filth, and a retch: physics/afflictions.js.)
  ...voiceSets({ male: { hurt: 11, scream: 6, moan: 5, fear: 5, dying: 4, gag: 2 }, female: { hurt: 8, scream: 6, moan: 6, fear: 4, dying: 3, gag: 2 } }),
  // A man's and a woman's scream in flight (the owner's recordings of 2026-12-03, one take each, whole, and a take derived from each, lower):
  // the scream of a man running from the man chasing him (levelmode/awareness.js `fleeScream`; cries.js FLIGHT_SCREAM).
  ...voiceSets({ male: { flee: 2 }, female: { flee: 2 } }),
  // The word to fire (audio/firecall.js), shouted by the commander as his side's shot is let go: a call each in Chinese, Japanese and
  // English (the owner's recordings of 2026-11-28, the music under them taken out).
  // Each as said, drawn out and clipped (its tempo, the pitch kept): no two calls alike.
  'firecall-zh': ['firecall-zh-1', 'firecall-zh-2', 'firecall-zh-3'],
  'firecall-ja': ['firecall-ja-1', 'firecall-ja-2', 'firecall-ja-3'],
  'firecall-en': ['firecall-en-1', 'firecall-en-2', 'firecall-en-3'],
  // A woman's: each call raised to a woman's shout, its formants with it (samples/README.md).
  'firecall-zh-f': ['firecall-zh-f-1'],
  'firecall-ja-f': ['firecall-ja-f-1'],
  'firecall-en-f': ['firecall-en-f-1'],
  // The banzai (the user's clips of 2026-12-02, supplied by the user: samples/README.md): one man's shout and a crowd's, a
  // Japanese side's charge cry (audio/chargecry.js), the one first, the crowd from halfway through it.
  'banzai-solo': ['banzai-solo-1'],
  'banzai-group': ['banzai-group-1'],
  // An army's charge roared: one loop (engine.js plays it under a large side running at the enemy: audio/charge.js).
  charge: ['charge-1'],
  // Explosions (cut from the user's grenade and big-explosion recordings of 10-31): a frag's blast (three), a flashbang's
  // crack (the head of each blast, high-passed: its boom gone), a big explosion's whole roar (the cannon) and its low rumble
  // alone (under a frag).
  grenade: ['grenade-1', 'grenade-2', 'grenade-3'],
  flashbang: ['flashbang-1', 'flashbang-2', 'flashbang-3'],
  'explosion-big': ['explosion-big-1'],
  'explosion-rumble': ['explosion-rumble-1'],
  // The flamethrower (a proof of concept: flamesound.js plays them): the valve's whoosh, the jet's roar and a fire, the last two loops.
  'flame-start': ['flame-start-1'],
  'flame-roar': ['flame-roar-1'],
  'flame-burn': ['flame-burn-1'],
};

/** The cry sets: voice-<sex>-<kind>, each `count` takes. */
function voiceSets(counts) {
  const sets = {};
  for (const [sex, kinds] of Object.entries(counts)) for (const [kind, count] of Object.entries(kinds)) sets[`voice-${sex}-${kind}`] = Array.from({ length: count }, (_, index) => `voice-${sex}-${kind}-${index + 1}`);
  return sets;
}

/**
 * How often a take comes up against the others of its set (1 if not named): the screams cut from the 11-16 recordings (a woman
 * screaming, a man suffering, a man screaming in pain) half as often as the first two recordings' (the user's call, 2026-11-16: more
 * voices, the new screams a little rarer).
 */
export const SAMPLE_WEIGHTS = Object.fromEntries([
  'voice-female-hurt-5', 'voice-female-hurt-6', 'voice-female-scream-4', 'voice-female-scream-5', 'voice-female-scream-6', 'voice-female-fear-3', 'voice-female-dying-3',
  'voice-male-hurt-8', 'voice-male-hurt-9', 'voice-male-hurt-10', 'voice-male-scream-4', 'voice-male-scream-5', 'voice-male-scream-6', 'voice-male-dying-3', 'voice-male-dying-4',
].map((name) => [name, 0.5]));

/** A take of `names` by their weights (SAMPLE_WEIGHTS), not `last` again while there is another: `random` 0..1. */
export function pickTake(names, random, last = null) {
  const pool = names.length > 1 && last ? names.filter((name) => name !== last) : names;
  const total = pool.reduce((sum, name) => sum + (SAMPLE_WEIGHTS[name] ?? 1), 0);
  let left = random * total;
  for (const name of pool) if ((left -= SAMPLE_WEIGHTS[name] ?? 1) < 0) return name;
  return pool[pool.length - 1];
}

/** Every file of every set. */
export const SAMPLE_FILES = [...new Set(Object.values(SAMPLE_SETS).flat())];

/**
 * The ambience loops (samples/loop-*.mp3, ambience.js plays them as beds): each one period of `seconds`, cut seamless (its tail
 * crossfaded into its head), mono. The file carries `lead` s of the period's own tail before it and of its head after it, so an MP3's
 * priming silence and end padding fall outside the period, and a decoder that trims its priming or keeps it only slides the period along
 * the repeated audio: looped from loopStart = lead to loopEnd = lead + seconds, it has no gap and no seam either way.
 */
export const AMBIENCE_LOOPS = {
  rain: { file: 'loop-rain', seconds: 9.24, lead: 0.25 },
  wind: { file: 'loop-wind', seconds: 12.5, lead: 0.25 },
  market: { file: 'loop-market', seconds: 17, lead: 0.25 },
  // (The 11-10 batch: the sea below the cliffs, an arena's crowd, rain on a roof heard under it, a river's stream, a sewer's water,
  // a ventilation's hum.)
  surf: { file: 'loop-surf', seconds: 9, lead: 0.25 },
  crowd: { file: 'loop-crowd', seconds: 16, lead: 0.25 },
  roof: { file: 'loop-roof', seconds: 7, lead: 0.25 },
  flow: { file: 'loop-stream', seconds: 4.5, lead: 0.25 },
  sewer: { file: 'loop-sewer', seconds: 12, lead: 0.25 },
  hum: { file: 'loop-hum', seconds: 4.5, lead: 0.25 },
};

/** A ringing in the ears (engine.js: a blast's deafening, a blow that dazes or staggers the man played), cut as the beds are. */
export const RING_LOOP = { file: 'loop-ring', seconds: 1.8, lead: 0.25 };

/** A far-off battle's clash of weapons (farfield.js plays it in each side's sector, as the beds are cut: one mono period). */
export const DIN_LOOP = { file: 'loop-din', seconds: 10, lead: 0.25 };

/** A fire's crackle (ambience.js plays it at each fire near the ear, by the fire's size): cut and looped as the beds are, mono, one read. */
export const FIRE_LOOP = { file: 'loop-fire', seconds: 6.24, lead: 0.25 };

/** Every loop the bank decodes: the beds, the fire, the far field's din and the ears' ring. */
const ALL_LOOPS = { ...AMBIENCE_LOOPS, fire: FIRE_LOOP, din: DIN_LOOP, ring: RING_LOOP };

/** Every loop's file. */
export const LOOP_FILES = Object.values(ALL_LOOPS).map((loop) => loop.file);

/** The bytes of each file (base64), put here by tools/bundle.js; null from the source, which fetches the files. */
const SAMPLE_EMBED = null;

/** A decoded buffer's start (s): just before its first sample within 24 dB of its peak (the encoder's priming skipped). */
export function transientStart(data, rate) {
  let peak = 0;
  for (let index = 0; index < data.length; index += 1) peak = Math.max(peak, Math.abs(data[index]));
  const bar = peak * 0.063;
  let first = 0;
  while (first < data.length && Math.abs(data[first]) < bar) first += 1;
  return Math.max(0, first / rate - 0.001);
}

/** base64 → ArrayBuffer. */
function sampleBytes(base64) {
  const text = atob(base64);
  const bytes = new Uint8Array(text.length);
  for (let index = 0; index < text.length; index += 1) bytes[index] = text.charCodeAt(index);
  return bytes.buffer;
}

/**
 * The bank for a context: every file decoded in the background. `pick(set)` a random decoded take of a set ({ buffer, offset }) or null;
 * `take(name)` one file's take, or null (the sound board plays each); `loop(name)` an ambience loop ({ buffer, loopStart, loopEnd }) or
 * null; `count()` how many have decoded; `ready` a promise of that count once all have been tried.
 */
export function createSampleBank(ctx, { embed = SAMPLE_EMBED, base = null, fetcher = globalThis.fetch?.bind(globalThis), random = Math.random } = {}) {
  const takes = new Map();
  const lastOf = new Map();
  const loops = new Map();
  async function decode(name) {
    let bytes;
    if (embed?.[name]) bytes = sampleBytes(embed[name]);
    else {
      if (!fetcher) return;
      // (The source page is index.html at the repo's root.)
      const response = await fetcher(new URL(`${name}.mp3`, base ?? new URL('src/audio/samples/', globalThis.document?.baseURI ?? 'http://localhost/')));
      if (!response.ok) throw new Error(`${response.status}`);
      bytes = await response.arrayBuffer();
    }
    return ctx.decodeAudioData(bytes);
  }
  async function load(name) {
    const buffer = await decode(name);
    takes.set(name, { buffer, offset: transientStart(buffer.getChannelData(0), buffer.sampleRate) });
  }
  async function loadLoop(name) {
    const { file, seconds, lead } = ALL_LOOPS[name];
    const buffer = await decode(file);
    // (A file cut short would loop on its padding: refused, and the synth bed plays.)
    if (buffer.duration < lead + seconds + 0.02) throw new Error(`${buffer.duration.toFixed(3)} s, short of its period`);
    loops.set(name, { buffer, loopStart: lead, loopEnd: lead + seconds });
  }
  const warn = (name) => (error) => console.warn(`Anatomical Warfare: the sound ${name} could not be loaded`, error);
  const ready = Promise.all([...SAMPLE_FILES.map((name) => load(name).catch(warn(name))), ...Object.keys(ALL_LOOPS).map((name) => loadLoop(name).catch(warn(name)))]).then(() => takes.size + loops.size);
  return {
    ready,
    count: () => takes.size + loops.size,
    take: (name) => takes.get(name) ?? null,
    loop: (name) => loops.get(name) ?? null,
    pick(set) {
      const names = (SAMPLE_SETS[set] ?? []).filter((name) => takes.has(name));
      if (!names.length) return null;
      // (By weight, and never the same take twice running in a set: a crowd's cries do not repeat back to back.)
      const name = pickTake(names, random(), lastOf.get(set));
      lastOf.set(set, name);
      return takes.get(name);
    },
  };
}

/**
 * A loop ({ buffer, loopStart, loopEnd }: the bank's) played into `out` from `when` on, until stopped: the mono period read twice, half a
 * period apart, one to the left and one to the right, so the bed is wide and round the head; started at a random point of it. Returns
 * { stop(at) }.
 */
export function startLoop(ctx, loop, out, when, random = Math.random) {
  const merger = ctx.createChannelMerger(2);
  merger.connect(out);
  const period = loop.loopEnd - loop.loopStart;
  const first = random() * period;
  const sources = [0, 1].map((channel) => {
    const source = ctx.createBufferSource();
    source.buffer = loop.buffer;
    source.loop = true;
    source.loopStart = loop.loopStart;
    source.loopEnd = loop.loopEnd;
    source.connect(merger, 0, channel);
    source.start(when, loop.loopStart + ((first + (channel * period) / 2) % period));
    return source;
  });
  return {
    stop(at) {
      for (const source of sources) source.stop(at);
    },
  };
}

/** A loop's level: the RMS of its period (first channel). */
export function loopRms(loop) {
  const data = loop.buffer.getChannelData(0);
  const from = Math.floor(loop.loopStart * loop.buffer.sampleRate);
  const to = Math.min(data.length, Math.floor(loop.loopEnd * loop.buffer.sampleRate));
  let sum = 0;
  for (let index = from; index < to; index += 1) sum += data[index] * data[index];
  return Math.sqrt(sum / Math.max(1, to - from));
}
