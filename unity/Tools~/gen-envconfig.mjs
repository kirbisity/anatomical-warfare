// Generates the official look's tables from src/env/config.js and src/looks/probe-lite.js (slice L1): node unity/Tools~/gen-envconfig.mjs [--check]
//   -> unity/Assets/Hacs/Viewer/Env/Air/EnvConfig.g.cs    the ENV constants the air, tone, post, sky, cloud, wind and shadow code reads, the
//                                                          weathers, the places' descriptions (the air's inputs), the probe-lite skies and halls
//   -> unity/Assets/Hacs/Viewer/Shaders/HacsEnvConfig.g.cginc   the constants the GLSL had written into its text (ENV.x.toFixed(...)), as #defines
// Nothing is typed by hand: the live modules are imported (config.js has no imports) and the probe-lite tables are evaluated from the source's text.
// Node 22.

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { CHECK, writeGeneratedFile } from './genfile.mjs';
import { load, root } from './golden/run.mjs';

const { ENV, ENV_WEATHER, PLACE_ENV, ENV_PLACE_PLAIN } = await load('src/env/config.js');
await import('./unity-places.mjs');   // (what Unity's places have otherwise than the web's)
const { PLACE_WIND } = await load('src/wind.js');

const cs = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Env', 'Air', 'EnvConfig.g.cs');
const cginc = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Shaders', 'HacsEnvConfig.g.cginc');

const pascal = (key) => key[0].toUpperCase() + key.slice(1);
const lit = (x) => {
  if (typeof x !== 'number' || !Number.isFinite(x)) throw new Error(`not a finite number: ${x}`);
  const text = String(x);
  return /^-?\d+$/.test(text) ? `${text}.0` : text;
};
const arr = (a) => `new double[] { ${a.map(lit).join(', ')} }`;
const opt = (x) => (x === undefined || x === null ? 'null' : lit(x));
const optArr = (a) => (a === undefined || a === null ? 'null' : arr(a));
const str = (s) => (s === undefined || s === null ? 'null' : JSON.stringify(s));

// ---- ENV's numeric sections, as nested static classes -------------------------------------------------------------------------
const SECTIONS = ['air', 'tone', 'post', 'sky', 'night', 'clouds', 'wind', 'shadow', 'terrain', 'steel'];
const numeric = (v) => typeof v === 'number';
const numericArray = (v) => Array.isArray(v) && v.length > 0 && v.every(numeric);

function emitObject(name, object, indent) {
  const pad = ' '.repeat(indent);
  const lines = [];
  for (const [key, value] of Object.entries(object)) {
    if (numeric(value)) lines.push(`${pad}    public const double ${pascal(key)} = ${lit(value)};`);
    else if (numericArray(value)) lines.push(`${pad}    public static readonly double[] ${pascal(key)} = ${arr(value)};`);
    else if (value && typeof value === 'object' && !Array.isArray(value)) {
      const inner = emitObject(pascal(key), value, indent + 4);
      if (inner) lines.push(inner);
    }
  }
  if (!lines.length) return '';
  return `${pad}public static class ${name}\n${pad}{\n${lines.join('\n')}\n${pad}}`;
}

// ---- weathers and places --------------------------------------------------------------------------------------------------------
function gradeOf(grade) {
  const g = grade ?? {};
  return `new EnvGrade { Ev = ${opt(g.ev)}, Contrast = ${opt(g.contrast)}, Saturation = ${opt(g.saturation)}, White = ${opt(g.white)}, Warmth = ${opt(g.warmth)}, Split = ${opt(g.split)}, Bloom = ${opt(g.bloom)}, BloomFrom = ${opt(g.bloomFrom)} }`;
}

function weatherOf(name, w) {
  const fall = w.fall ?? null;
  return `new EnvWeather { Name = ${str(name)}, Grade = ${gradeOf(w.grade)}, Fine = ${lit(w.fine)}, Cover = ${opt(w.cover)}, Deck = ${opt(w.deck)}, Gloom = ${lit(w.gloom)}, Sun = ${lit(w.sun)}, Visibility = ${opt(w.visibility)}, HazeHeight = ${opt(w.hazeHeight)}, Wind = ${lit(w.wind)}, Gust = ${lit(w.gust)}, Wet = ${lit(w.wet)}, Snow = ${lit(w.snow)}, Tint = ${w.tint === undefined ? 'null' : `0x${w.tint.toString(16)}`}, Glare = ${optArr(w.glare)}, Beam = ${optArr(w.beam)}, Shafts = ${opt(w.shafts)}, FallKind = ${str(fall?.kind)}, FallShare = ${opt(fall?.share)}, FallUnder = ${optArr(fall?.under)}, FallLeast = ${opt(fall?.least)}, FallThick = ${opt(fall?.thick)} }`;
}

/** The weather a place's own day is: config.js envWeatherOf's last line, `{ name, ...ENV_WEATHER[weather], ...weatherHere }`. */
const ownWeather = (place) => ({ ...ENV_WEATHER[place.weather], ...(place.weatherHere ?? {}) });

function placeOf(key, place, { overlays = true } = {}) {
  const night = place.night;
  const nightText = night
    ? `new EnvNight { MoonAzimuth = ${opt(night.moon?.azimuth)}, MoonElevation = ${opt(night.moon?.elevation)}, MoonPhase = ${opt(night.moon?.phase)}, MoonSize = ${opt(night.moon?.size)}, MoonBright = ${opt(night.moon?.bright)}, Light = ${optArr(night.light)}, Fill = ${optArr(night.fill)}, Sky = ${optArr(night.sky)}, Clouds = ${opt(night.clouds)}, Stars = ${opt(night.stars)} }`
    : 'null';
  const days = overlays && place.days ? Object.entries(place.days).map(([name, day]) => `[${str(name)}] = ${placeOf(key, { ...place, ...day }, { overlays: false })}`).join(', ') : '';
  const variants = overlays && place.variants ? Object.entries(place.variants).map(([name, v]) => `[${str(name)}] = ${placeOf(key, { ...place, ...v }, { overlays: false })}`).join(', ') : '';
  const other = overlays && place.other ? placeOf(key, { ...place, ...place.other }, { overlays: false }) : 'null';
  return `new EnvPlace { Key = ${str(key)}, Own = ${place.own ? 'true' : 'false'}, Weather = ${str(place.weather)}, OwnWeather = ${weatherOf(place.weather, ownWeather(place))}, SunAzimuth = ${lit(place.sun.azimuth)}, SunElevation = ${lit(place.sun.elevation)}, AirVisibility = ${lit(place.air.visibility)}, AirHazeHeight = ${lit(place.air.hazeHeight)}, CloudCover = ${lit(place.clouds.cover)}, CloudDeck = ${opt(place.clouds.deck)}, MeterSky = ${opt(place.meter?.sky)}, MeterAlbedo = ${opt(place.meter?.albedo)}, MeterFrame = ${opt(place.meter?.frame)}, GroundAlbedo = ${opt(place.ground?.albedo)}, GroundCast = ${optArr(place.ground?.cast)}, Night = ${nightText}, OtherThan = ${str(place.other?.than)}, Other = ${other}, Days = ${days ? `new Dictionary<string, EnvPlace> { ${days} }` : 'null'}, Variants = ${variants ? `new Dictionary<string, EnvPlace> { ${variants} }` : 'null'} }`;
}

// ---- probe-lite's own tables, evaluated from its text -------------------------------------------------------------------------
const probeText = readFileSync(join(root, 'src', 'looks', 'probe-lite.js'), 'utf8').replace(/\r\n/g, '\n');
function literalOf(name) {
  const start = probeText.indexOf(`const ${name} = {`);
  const end = probeText.indexOf('\n};', start);
  if (start < 0 || end < 0) throw new Error(`probe-lite.js: no const ${name}`);
  return new Function(`return ${probeText.slice(probeText.indexOf('{', start), end + 2)}`)();
}
const SKIES = literalOf('PROBE_LITE_SKIES');
const HALLS = literalOf('PROBE_LITE_HALLS');
const TUNE = literalOf('PROBE_LITE_TUNE');

const skyText = (name, s) => `new ProbeSky { Name = ${str(name)}, Zenith = ${arr(s.zenith)}, Horizon = ${arr(s.horizon)}, Haze = ${arr(s.haze)}, SunColour = ${arr(s.sunColour)}, Ground = ${arr(s.ground)}, GroundHaze = ${s.groundHaze ? 'true' : 'false'} }`;
const hallText = (name, h) => `new ProbeHall { Name = ${str(name)}, HallBase = ${arr(h.hallBase)}, Panel = ${arr(h.panel)}, Probe = ${lit(h.probe)}, KeyGain = ${lit(h.keyGain)}, Bounce = ${arr(h.bounce)} }`;

// ---- the C# file -----------------------------------------------------------------------------------------------------------------------
const sections = SECTIONS.map((s) => emitObject(pascal(s), ENV[s], 4)).filter(Boolean).join('\n\n');
const csText = `// <auto-generated> by unity/Tools~/gen-envconfig.mjs from src/env/config.js and src/looks/probe-lite.js: do not edit. </auto-generated>
using System.Collections.Generic;

namespace Hacs.Viewer.Env
{
    /// <summary>ENV (src/env/config.js): the numbers of the air, the tone curve, the post passes, the sky, the clouds, the wind, the shadows and the land's own scalars.</summary>
    public static class EnvConfig
    {
${sections}
    }

    /// <summary>ENV_WEATHER, ENV_PLACE_PLAIN and PLACE_ENV's air-side fields, and probe-lite's skies, halls and tunables.</summary>
    public static class EnvTables
    {
        public static readonly EnvWeather[] Weathers =
        {
${Object.entries(ENV_WEATHER).map(([name, w]) => `            ${weatherOf(name, w)},`).join('\n')}
        };

        /// <summary>ENV_PLACE_PLAIN's air-side fields: what a place that says nothing of its own has.</summary>
        public static readonly EnvPlace Plain = ${placeOf('plain', { ...ENV_PLACE_PLAIN })};

        public static readonly EnvPlace[] Places =
        {
${Object.entries(PLACE_ENV).map(([key, p]) => `            ${placeOf(key, p)},`).join('\n')}
        };

        /// <summary>wind.js PLACE_WIND: each place's own wind (the unit way it blows as placeWind gives it, its speed m/s and its gustiness).</summary>
        public static readonly EnvWind[] Winds =
        {
${Object.entries(PLACE_WIND).map(([key, w]) => { const length = Math.hypot(w.toward[0], w.toward[1]) || 1; return `            new EnvWind { Key = ${str(key)}, X = ${lit(w.toward[0] / length)}, Z = ${lit(w.toward[1] / length)}, Speed = ${lit(w.speed)}, Gust = ${lit(w.gust)} },`; }).join('\n')}
        };

        public static readonly ProbeSky[] Skies =
        {
${Object.entries(SKIES).map(([name, s]) => `            ${skyText(name, s)},`).join('\n')}
        };

        public static readonly ProbeHall[] Halls =
        {
${Object.entries(HALLS).map(([name, h]) => `            ${hallText(name, h)},`).join('\n')}
        };

        /// <summary>PROBE_LITE_TUNE.</summary>
        public const int CubeSize = ${TUNE.cubeSize};
        public const double ProbeIntensity = ${lit(TUNE.probeIntensity)}, HallProbeIntensity = ${lit(TUNE.hallProbeIntensity)}, SteelEnvIntensity = ${lit(TUNE.steelEnvIntensity)}, SteelRoughnessAdd = ${lit(TUNE.steelRoughnessAdd)}, SunGain = ${lit(TUNE.sunGain)};
        public static readonly double[] SunDirection = ${arr(TUNE.sunDirection)};
    }
}
`;

// ---- the shader constants (what the GLSL's template strings wrote in) ----------------------------------------------------------------------
const A = ENV.air;
const T = ENV.terrain;
const S = ENV.shadow;
const mapSpan = 2 * T.mapHalf;
const coverTexels = (T.mapSize * S.coverFine) / mapSpan;
const spread = Math.log2(S.boughs * coverTexels);
const f = (x) => (Number.isInteger(x) ? `${x}.0` : String(x));
const defs = [
  ['HACS_SKY_MOST', ENV.sky.most],
  ['HACS_HAZE_G', A.hazeForward],
  ['HACS_HAZE_G_NUM', 1 + A.hazeForward * A.hazeForward],
  ['HACS_HAZE_G_TWO', 2 * A.hazeForward],
  ['HACS_AUREOLE', A.aureole],
  ['HACS_SHADE_STEPS', A.shadeSteps[0]],
  ['HACS_SHADE_STEPS_HALF', A.shadeSteps[1]],
  ['HACS_FRAME_STEPS', A.frameSteps],
  ['HACS_WALK_MAX', Math.max(A.shadeSteps[0], A.frameSteps)],
  ['HACS_SHADE_FROM', A.shadeFrom],
  ['HACS_SHADE_BEAM', A.shadeBeam],
  ['HACS_SLANT_MOST', S.slantMost],
  ['HACS_SHADE_CROSSED', A.shadeSpread * coverTexels],
  ['HACS_MAP_SPAN', mapSpan],
  ['HACS_BOUGHS_A', S.boughs * 16],
  ['HACS_BOUGHS_B', S.boughs * 6.1],
  ['HACS_BOUGH_SPREAD_HI', spread + 1],
  ['HACS_BOUGH_SPREAD_LO', spread - 1.5],
  ['HACS_REACH_MOST', S.reachMost],
  ['HACS_REACH_SOFT', S.reachSoft],
  ['HACS_CLOUD_FIELDS', ENV.clouds.fields],
  ['HACS_CLOUD_DEEP', ENV.clouds.deep],
  ['HACS_CLOUD_NEAR_FROM', ENV.clouds.nearFrom],
  ['HACS_CLOUD_NEAR_DETAIL_A', ENV.clouds.nearDetail[0]],
  ['HACS_CLOUD_NEAR_DETAIL_B', ENV.clouds.nearDetail[1]],
  ['HACS_CLOUD_TAPER', ENV.clouds.taper],
  ['HACS_CLOUD_SELF_SHADOW', ENV.clouds.selfShadow],
  ['HACS_CLOUD_LEVELS', ENV.clouds.levels],
  ['HACS_CLOUD_HORIZON_FADE', ENV.clouds.horizonFade],
  ['HACS_WIND_ACROSS', ENV.wind.across],
  ['HACS_WIND_LONG', ENV.wind.long],
  ['HACS_WIND_SHORT', ENV.wind.short],
  ['HACS_WIND_DEPTH', ENV.wind.depth],
  ['HACS_DISC_RADIUS', ENV.sky.discRadius],
  ['HACS_DISC_GAIN', ENV.sky.discGain],
  ['HACS_GLOW_GAIN', ENV.sky.glowGain],
  ['HACS_BLOOM_MOST', ENV.post.bloomMost],
  ['HACS_SHAFT_STEPS', ENV.post.shaftSteps],
  ['HACS_SHAFT_PACE', ENV.post.shaftReach / ENV.post.shaftSteps],
  ['HACS_SHAFT_FROM', ENV.post.shaftFrom],
  ['HACS_SHAFT_FADE', ENV.post.shaftFade],
  ['HACS_SKY_DITHER', ENV.sky.most / 255],
  ['HACS_STEEL_ENV', 1.15],
];
const cgincText = `// <auto-generated> by unity/Tools~/gen-envconfig.mjs from src/env/config.js: do not edit. </auto-generated>
// The constants the GLSL (src/env/air.js, sky.js, post.js) wrote into its text from ENV, as #defines (derived ones worked out as the JS works them).
#ifndef HACS_ENV_CONFIG
#define HACS_ENV_CONFIG
${defs.map(([name, value]) => `#define ${name} ${f(value)}`).join('\n')}
#endif
`;

const a = writeGeneratedFile(cs, csText, { generator: 'gen-envconfig.mjs', label: 'EnvConfig.g.cs' });
const b = writeGeneratedFile(cginc, cgincText, { generator: 'gen-envconfig.mjs', label: 'HacsEnvConfig.g.cginc' });
console.log(`gen-envconfig: EnvConfig.g.cs ${csText.length} bytes, HacsEnvConfig.g.cginc ${cgincText.length} bytes, ${a && b ? 'up to date' : CHECK ? 'DIFFERENT' : 'written'}`);
process.exit(a && b ? 0 : 1);
