// The golden of slice L1 (the official look's air, sky, tone and probe-lite rig, unity/Assets/Hacs/Viewer/Env/Air): what the JS page computes on the processor for the
// open air's light, as numbers. Node 22, no change to src/.
//
//   node unity/Tools~/golden/envair.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/envair.json
//   node unity/Tools~/golden/envair.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// What is run, all the source's own code: env/noise.js (the shared noise picture), env/air.js envAirState / envSkyRadiance / envSkyAt, env/post.js envToneOf / envMeter,
// looks/probe-lite.js probeLiteProject, and (from the source's text, as they are not exported) probeLiteSky and probeLiteHall (probe-lite.js) and envGustAt,
// envCloudBroadAt, envCloudDepthAt, envCloudShareAt (env/index.js, which cannot be imported here: it needs THREE at load). The weather and day a place has are chosen as
// env/index.js envWeatherOf and envPlaceDay choose them (a copy of those two, three lines each, below).
// Scenarios: the field's own clear evening, Sarhu's clear dusk (the sarhu60 pilot's: an oracle battle on Sarhu, no level weather), Sarhu's level mist (the level's fog [8, 80]:
// visibility 44 x 3.912 / ln 2, sun 0.7), the field under named overcast, rain and dust (a tint), and Edo (a night: the moon).

import { readFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { join } from 'node:path';
import { root, load } from './run.mjs';
import { writeGeneratedFile } from '../genfile.mjs';

// The one piece of three.js these functions call: envAirState's `new THREE.Color(hex)` for a dust tint (three r128 Color.setHex: no colour management, each channel the byte over 255).
globalThis.THREE = { Color: class { constructor(hex) { this.r = ((hex >> 16) & 255) / 255; this.g = ((hex >> 8) & 255) / 255; this.b = (hex & 255) / 255; } } };

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'envair.json');

const { ENV, ENV_WEATHER, PLACE_ENV } = await load('src/env/config.js');
const { envAirState, envSkyRadiance, envSkyAt, envSunWay } = await load('src/env/air.js');
const { envToneOf, envMeter } = await load('src/env/post.js');
const noise = await load('src/env/noise.js');
const { probeLiteProject, PROBE_LITE_TUNE } = await load('src/looks/probe-lite.js');
const { PLACE_WIND } = await load('src/wind.js');

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f64s = (values) => b64(Float64Array.from(values));
const f32s = (values) => b64(Float32Array.from(values));

// ---- the source's own text, for what it does not export ------------------------------------------------------------------------------
const text = (path) => readFileSync(join(root, path), 'utf8').replace(/\r\n/g, '\n');
const probeText = text('src/looks/probe-lite.js');
const probeFns = new Function(`${probeText.slice(probeText.indexOf('const probeLiteSmooth'), probeText.indexOf('// ---- baking'))}\nreturn { probeLiteSky, probeLiteHall };`)();
const PROBE_LITE_SKIES = new Function(`return ${probeText.slice(probeText.indexOf('{', probeText.indexOf('const PROBE_LITE_SKIES')), probeText.indexOf('\n};', probeText.indexOf('const PROBE_LITE_SKIES')) + 2)}`)();
const PROBE_LITE_HALLS = new Function(`return ${probeText.slice(probeText.indexOf('{', probeText.indexOf('const PROBE_LITE_HALLS')), probeText.indexOf('\n};', probeText.indexOf('const PROBE_LITE_HALLS')) + 2)}`)();
const indexText = text('src/env/index.js');
const helperText = indexText.slice(indexText.indexOf('/** The gust pattern at a point'), indexText.indexOf('/**\n * The share of the sun on the air before the camera (air.js envAirShare'));
const helpers = new Function('ENV', 'envNoiseAt', `${helperText}\nreturn { envGustAt, envCloudBroadAt, envCloudDepthAt, envCloudShareAt, envEase };`)(ENV, noise.envNoiseAt);

// ---- which weather and day (env/index.js envWeatherOf's last line, envPlaceDay's `other` rule) -------------------------------------------------
const ownWeather = (key) => ({ name: PLACE_ENV[key].weather, ...ENV_WEATHER[PLACE_ENV[key].weather], ...(PLACE_ENV[key].weatherHere ?? {}) });
const dayOf = (key, weather) => {
  const own = PLACE_ENV[key];
  const day = weather && own.days?.[weather.name];
  if (day) return { ...own, ...day };
  if (!own.other || !weather || weather.name === own.other.than) return own;
  return { ...own, ...own.other };
};
const named = (name) => ({ name, ...ENV_WEATHER[name] });
// (a level's fog [8, 80] on Sarhu: env/index.js envWeatherOf)
const mist = { name: 'mist', ...ENV_WEATHER.mist, visibility: ((8 + 80) / 2 * ENV.air.koschmieder) / Math.LN2, sun: 0.7 };

const SCENARIOS = [
  { name: 'fieldClear', place: 'field', weather: ownWeather('field') },
  { name: 'sarhuClear', place: 'sarhu', weather: ownWeather('sarhu') },
  { name: 'sarhuMist', place: 'sarhu', weather: mist },
  { name: 'fieldOvercast', place: 'field', weather: named('overcast') },
  { name: 'fieldRain', place: 'field', weather: named('rain') },
  { name: 'fieldDust', place: 'field', weather: named('dust') },
  { name: 'edoNight', place: 'edoMansion', weather: ownWeather('edoMansion') },
];

// ---- directions to read the sky at ----------------------------------------------------------------------------------------------------------
const unit = (x, y, z) => { const n = Math.hypot(x, y, z); return [x / n, y / n, z / n]; };
const DIRECTIONS = [
  [1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, 0, 1], [0, 0, -1], [0.3, 0.5, 0.8], [-0.6, 0.2, 0.4], [0.9, 0.05, -0.3], [-0.2, 0.9, 0.1], [0.5, 0.01, 0.5],
  [0.7, 0.4, -0.6], [-0.8, 0.3, -0.2], [0.1, 0.12, 0.99], [-0.4, 0.7, -0.5], [0.95, 0.3, 0.05], [0, 0.003, 1],
  [0.4, -0.2, 0.6], [-0.7, -0.5, 0.3], [0.2, -0.9, -0.1], [0.6, -0.05, -0.7], [-0.3, -0.3, 0.9], [0.8, -0.6, 0], [0, -1, 0], [-0.5, -0.1, -0.8],
].map((d) => unit(...d));
const LOOKS = Array.from({ length: 12 }, (_, i) => [Math.cos((i / 12) * Math.PI * 2), Math.sin((i / 12) * Math.PI * 2)]).concat([[0, 0]]);

const groupOf = (air) => [
  ...air.sun, air.sunMass, air.sunShare, air.hazeDepth, air.cover, ...air.form, air.gloom, air.lid, ...air.overcast, air.hazeHeight, air.visibility, air.strewn, air.extinction,
  ...air.hazeHue, ...air.rayleigh, ...air.sunColour, ...air.skyLight, ...air.horizon, ...air.bounce, ...air.cloudLit, ...air.cloudDark,
];

function scenario({ name, place: key, weather }) {
  const place = dayOf(key, weather);
  const air = envAirState(place, weather);
  const rgb = [0, 0, 0];
  const radiance = [];
  for (const d of DIRECTIONS.filter((v) => v[1] >= 0)) radiance.push(...envSkyRadiance(air, d[0], d[1], d[2], rgb));
  const skyAt = [];
  for (const d of DIRECTIONS) skyAt.push(...envSkyAt(air, d[0], d[1], d[2], rgb));
  const tone = envToneOf(air, weather, place);
  const toneNumbers = [tone.ground, tone.hazed, tone.stops, tone.skyShare, tone.exposure, tone.contrast, tone.sigma, tone.gain, tone.saturation, tone.warmth, tone.split, tone.bloom, tone.bloomFrom];
  const exposures = [];
  for (const [x, z] of LOOKS) exposures.push(envMeter(tone, air, x, z));
  tone.airShare = 0.6;
  for (const [x, z] of LOOKS.slice(0, 4)) exposures.push(envMeter(tone, air, x, z));
  // the light probe the page makes of this air (index.js envApply): probeLiteProject over envSkyAt
  const probe = { coefficients: Array.from({ length: 9 }, () => ({ x: 0, y: 0, z: 0, set() { this.x = this.y = this.z = 0; } })) };
  probeLiteProject(probe, (x, y, z, out) => envSkyAt(air, x, y, z, out));
  const sh = probe.coefficients.flatMap((c) => [c.x, c.y, c.z]);
  return {
    name, place: key, weather: weather.name,
    // the day's own numbers the C# must reach through its tables
    sunAzimuth: place.night?.moon?.azimuth ?? place.sun.azimuth, sunElevation: place.night?.moon?.elevation ?? place.sun.elevation,
    scalars: f64s(groupOf(air)), nightFlag: air.night ? 1 : 0,
    table: b64(air.table), radiance: f64s(radiance), skyAt: f64s(skyAt), tone: f64s(toneNumbers), exposures: f64s(exposures), sh: f64s(sh),
    probeIntensity: place.meter?.sky ?? 1,
  };
}

function probes() {
  const sunArr = unit(...PROBE_LITE_TUNE.sunDirection);
  const out = [];
  const rgb = [0, 0, 0];
  const project = (radiance) => {
    const probe = { coefficients: Array.from({ length: 9 }, () => ({ x: 0, y: 0, z: 0, set() { this.x = this.y = this.z = 0; } })) };
    probeLiteProject(probe, radiance);
    return probe.coefficients.flatMap((c) => [c.x, c.y, c.z]);
  };
  for (const [name, sky] of Object.entries(PROBE_LITE_SKIES)) {
    const values = [];
    for (const d of DIRECTIONS) values.push(...probeFns.probeLiteSky(sky, d[0], d[1], d[2], sunArr, true, rgb));
    out.push({ kind: 'sky', name, spot: f64s(values), sh: f64s(project((x, y, z, o) => probeFns.probeLiteSky(sky, x, y, z, sunArr, false, o))) });
  }
  for (const [name, hall] of Object.entries(PROBE_LITE_HALLS)) {
    const values = [];
    for (const d of DIRECTIONS) values.push(...probeFns.probeLiteHall(hall, d[0], d[1], d[2], rgb));
    out.push({ kind: 'hall', name, spot: f64s(values), sh: f64s(project((x, y, z, o) => probeFns.probeLiteHall(hall, x, y, z, o))) });
  }
  return out;
}

function noiseGolden() {
  const values = noise.envNoiseValues();
  const picks = [];
  for (let i = 0; i < 64; i += 1) picks.push((i * 1031) % (values.length / 4));
  const texels = picks.flatMap((t) => [0, 1, 2, 3].map((c) => values[t * 4 + c]));
  const bytes = new Uint8Array(values.length);
  for (let i = 0; i < values.length; i += 1) bytes[i] = Math.round(Math.min(1, Math.max(0, values[i])) * 255);
  const reads = [];
  for (let i = 0; i < 48; i += 1) reads.push([Math.sin(i * 12.9898) * 3.7, Math.cos(i * 4.1414) * 2.9, i % 4]);
  const lattice = [];
  for (let i = 0; i < 24; i += 1) {
    const x = Math.sin(i * 3.1) * 40;
    const z = Math.cos(i * 1.7) * 40;
    lattice.push(x, z, noise.envValueNoise(x, z, 23 + i), noise.envValueNoise(x, z, 5, 16), noise.envFbm(x, z, 29 + i, 5, true), noise.envFbm(x, z, 13, 4, false, 16));
  }
  return {
    floatSha256: createHash('sha256').update(Buffer.from(values.buffer, values.byteOffset, values.byteLength)).digest('hex'),
    byteSha256: createHash('sha256').update(bytes).digest('hex'),
    picks, texels: f32s(texels), reads: f64s(reads.flatMap(([u, v, c]) => [u, v, c, noise.envNoiseAt(u, v, c)])), lattice: f64s(lattice),
  };
}

function worldGolden() {
  const out = [];
  for (const [key, weatherName] of [['field', 'clear'], ['sarhu', 'clear'], ['field', 'cloudy']]) {
    const weather = weatherName === 'clear' ? ownWeather(key) : named(weatherName);
    const place = dayOf(key, weather);
    const air = envAirState(place, weather);
    const wind = { x: PLACE_WIND[key].toward[0] / Math.hypot(...PLACE_WIND[key].toward), z: PLACE_WIND[key].toward[1] / Math.hypot(...PLACE_WIND[key].toward), speed: PLACE_WIND[key].speed * weather.wind, gust: Math.min(1, PLACE_WIND[key].gust + weather.gust) };
    const strength = ENV.clouds.shadow * (1 - air.lid);
    const rows = [];
    for (let i = 0; i < 20; i += 1) {
      const time = i * 7.3;
      const aloft = (wind.speed * ENV.clouds.aloft * time) / ENV.clouds.scale;
      const travelX = wind.x * aloft;
      const travelZ = wind.z * aloft;
      const px = Math.sin(i) * 30;
      const pz = Math.cos(i * 2) * 30;
      rows.push(
        time, helpers.envGustAt(wind, time, 0, 0), helpers.envGustAt(wind, time, px, pz),
        helpers.envCloudShareAt(air, travelX, travelZ, strength), helpers.envCloudShareAt(air, travelX, travelZ, strength, px, 1.2, pz),
        helpers.envCloudDepthAt(air, travelX + 0.31, travelZ - 0.2), helpers.envCloudDepthAt(air, travelX + 0.31, travelZ - 0.2, true),
        helpers.envCloudBroadAt(travelX + 0.7, travelZ + 0.1),
      );
    }
    out.push({ place: key, weather: weather.name, wind: f64s([wind.x, wind.z, wind.speed, wind.gust]), strength, rows: f64s(rows) });
  }
  return out;
}

function make() {
  return {
    version: 1,
    source: 'unity/Tools~/golden/envair.mjs',
    skyAcross: ENV.sky.across,
    skyUp: ENV.sky.up,
    directions: f64s(DIRECTIONS.flat()),
    looks: f64s(LOOKS.flat()),
    scenarios: SCENARIOS.map(scenario),
    probes: probes(),
    noise: noiseGolden(),
    world: worldGolden(),
  };
}

const text2 = `${JSON.stringify(make(), null, 1)}\n`;
const ok = writeGeneratedFile(OUT, text2, { generator: 'golden/envair.mjs', label: 'envair.json' });
console.log(`envair.json: ${text2.length} bytes, ${ok ? 'up to date' : 'DIFFERENT or missing'}`);
process.exit(ok ? 0 : 1);
