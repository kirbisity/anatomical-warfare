// Generates the places' data the look preset system reads (slice L0): node unity/Tools~/gen-place-looks.mjs [--check]
//   -> unity/Assets/Hacs/Viewer/Showcase/Places/PlaceLevels.g.cs
// What it holds, each read from the source's live modules (nothing typed by hand):
//   - the 29 place keys (render.js `builders`, :228) and each one's PLACE_LIGHT entry (render.js :546, evaluated from its text with the town kits'
//     CANAL_TOWN_LIGHT and PYONGYANG_LIGHT handed in) and PLACE_ARENAS floor (props/arenasize.js);
//   - every level's weather, variant and climate (scenarios.js SCENARIOS: 33) and the modes' places (lastgate.js LAST_GATE, levelmode/stages
//     dunnottar.js DUNNOTTAR and pyongyang-night.js PYONGYANG_NIGHT);
//   - the town kits' weathers (places/canaltown.js CANAL_TOWN_WEATHER, places/pyongyang.js PYONGYANG_WEATHER, PY_NIGHT, its moon and PY_SUN), the canal
//     town's open air as the kit describes it (CT_AIR, a private const: contentlive.mjs's live load), and the storm's looks (levelmode/stagelooks.js);
//   - the open air's verdict on each place alone and each level and mode: the JS's own envWeatherOf, envPlaceIn and envPlaceDay (env/index.js, whose
//     module needs a renderer: their text is compiled alone with PLACE_ENV, ENV_WEATHER and ENV handed in) and air.js envKeyOf and envAirState
//     (imported). The C# resolver's tests hold its sun and haze to these numbers.
// Node 22.

import { readFileSync } from 'node:fs';
import { register } from 'node:module';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { CHECK, writeGeneratedFile } from './genfile.mjs';
import { load, root } from './golden/run.mjs';

// A module loaded with some of its private consts exported too (contentlive.mjs's load hook, for the names asked only: pyongyang.js exports
// some of its consts in a list of its own, which contentlive's export-them-all would export twice). Must be the module's first load.
const HOOK = `
let target = null;
let extra = '';
export async function initialize(data) { target = data.url.toLowerCase(); extra = data.extra; }
export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (url.toLowerCase() !== target) return result;
  const source = typeof result.source === 'string' ? result.source : new TextDecoder().decode(result.source);
  return { ...result, source: source + extra };
}`;
async function withPrivates(path, names) {
  const url = pathToFileURL(join(root, path)).href;
  // (each hook a module of its own: the same text twice is one module, whose second initialize would retarget the first)
  register(`data:text/javascript,${encodeURIComponent(`${HOOK}\n// ${path}`)}`, { data: { url, extra: `\nexport { ${names.join(', ')} };\n` } });
  const module = await import(url);
  for (const name of names) if (!(name in module)) throw new Error(`${path}: ${name} is not reachable after the hook`);
  return module;
}

// The one piece of three.js envAirState calls: `new THREE.Color(hex)` for a dust tint (three r128 Color.setHex: each channel the byte over 255), as golden/envair.mjs has it.
globalThis.THREE = { Color: class { constructor(hex) { this.r = ((hex >> 16) & 255) / 255; this.g = ((hex >> 8) & 255) / 255; this.b = (hex & 255) / 255; } } };

// (the town kits first: their private consts are reached only on a module's first load)
const canal = await withPrivates('src/places/canaltown.js', ['CT_AIR']);
const py = await withPrivates('src/places/pyongyang.js', ['PY_SUN', 'pyMoon']);
const { ENV, ENV_WEATHER, PLACE_ENV, ENV_PLACE_PLAIN } = await load('src/env/config.js');
await import('./unity-places.mjs');   // (what Unity's places have otherwise than the web's)
const { envAirState, envKeyOf } = await load('src/env/air.js');
const { PLACE_ARENAS } = await load('src/props/arenasize.js');
const { STAGE_LOOKS, DEFAULT_STAGE_LOOK } = await load('src/levelmode/stagelooks.js');
const { SCENARIOS } = await load('src/scenarios.js');
const { LAST_GATE } = await load('src/lastgate.js');
const { DUNNOTTAR } = await load('src/levelmode/stages/dunnottar.js');
const { PYONGYANG_NIGHT } = await load('src/levelmode/stages/pyongyang-night.js');

const out = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Showcase', 'Places', 'PlaceLevels.g.cs');
const lf = (text) => text.replace(/\r\n/g, '\n');
const sourceText = (path) => lf(readFileSync(join(root, path), 'utf8'));

// ---- C# literals (as gen-envconfig.mjs writes them) ---------------------------------------------------------------------------------
const lit = (x) => {
  if (typeof x !== 'number' || !Number.isFinite(x)) throw new Error(`not a finite number: ${x}`);
  const text = String(x);
  return /^-?\d+$/.test(text) ? `${text}.0` : text;
};
const arr = (a) => `new double[] { ${a.map(lit).join(', ')} }`;
const opt = (x) => (x === undefined || x === null ? 'null' : lit(x));
const optArr = (a) => (a === undefined || a === null ? 'null' : arr(a));
const str = (s) => (s === undefined || s === null ? 'null' : JSON.stringify(s));
const hex = (n) => {
  if (!Number.isInteger(n) || n < 0 || n > 0xffffff) throw new Error(`not a colour: ${n}`);
  return `0x${n.toString(16).padStart(6, '0')}`;
};
const optHex = (n) => (n === undefined || n === null ? 'null' : hex(n));
const bool = (b) => (b ? 'true' : 'false');
/** Fails on a key the C# shape has no field for: nothing is dropped unseen. */
function only(what, object, keys) {
  for (const key of Object.keys(object ?? {})) if (!keys.includes(key)) throw new Error(`${what}: key "${key}" has no field in PlaceLevels (add it to gen-place-looks.mjs and PlaceLevelTypes.cs)`);
}

// ---- the 29 keys and their light --------------------------------------------------------------------------------------------------
const renderText = sourceText('src/render.js');
const builders = renderText.match(/^\s*const builders = \{(.*)\};$/m);
if (!builders) throw new Error('render.js: no `const builders = { ... };` line');
const KEYS = [...builders[1].matchAll(/(?:^\s*|,\s*)(\w+):/g)].map((m) => m[1]);
const lightStart = renderText.indexOf('const PLACE_LIGHT = {');
const lightEnd = renderText.indexOf('\n};', lightStart);
if (lightStart < 0 || lightEnd < 0) throw new Error('render.js: no `const PLACE_LIGHT = { ... };`');
const PLACE_LIGHT = new Function('CANAL_TOWN_LIGHT', 'PYONGYANG_LIGHT', `"use strict";\nreturn ${renderText.slice(renderText.indexOf('{', lightStart), lightEnd + 2)};`)(canal.CANAL_TOWN_LIGHT, py.PYONGYANG_LIGHT);
for (const key of KEYS) if (!PLACE_LIGHT[key]) throw new Error(`render.js: builder ${key} has no PLACE_LIGHT entry`);
for (const key of KEYS) if (!PLACE_ARENAS[key]) throw new Error(`props/arenasize.js: builder ${key} has no PLACE_ARENAS entry`);

function lightOf(key, l) {
  only(`PLACE_LIGHT.${key}`, l, ['background', 'fog', 'far', 'key', 'keyIntensity', 'rim', 'sun', 'hemi', 'sky']);
  only(`PLACE_LIGHT.${key}.sky`, l.sky, ['zenith', 'haze', 'sunColour', 'ground']);
  return `new PlaceLightEntry { Key = ${str(key)}, Background = ${hex(l.background)}, FogNear = ${lit(l.fog[0])}, FogFar = ${lit(l.fog[1])}, Far = ${opt(l.far)}, KeyColour = ${hex(l.key)}, KeyIntensity = ${lit(l.keyIntensity)}, Rim = ${hex(l.rim)}, Sun = ${opt(l.sun)}, Hemi = ${opt(l.hemi)}, SkyZenith = ${optArr(l.sky?.zenith)}, SkyHaze = ${optArr(l.sky?.haze)}, SkySunColour = ${optArr(l.sky?.sunColour)}, SkyGround = ${optArr(l.sky?.ground)} }`;
}

function arenaOf(key, a) {
  only(`PLACE_ARENAS.${key}`, a, ['halfX', 'halfZ', 'ring', 'own', 'drop']);
  return `new PlaceArenaEntry { Key = ${str(key)}, HalfX = ${lit(a.halfX)}, HalfZ = ${lit(a.halfZ)}, Ring = ${bool(a.ring)}, Own = ${bool(a.own)} }`;
}

// ---- the open air's EnvPlace and EnvWeather (the shapes EnvConfig.g.cs has; gen-envconfig.mjs writes PLACE_ENV's the same way) ---------------
function gradeOf(grade) {
  const g = grade ?? {};
  return `new EnvGrade { Ev = ${opt(g.ev)}, Contrast = ${opt(g.contrast)}, Saturation = ${opt(g.saturation)}, White = ${opt(g.white)}, Warmth = ${opt(g.warmth)}, Split = ${opt(g.split)}, Bloom = ${opt(g.bloom)}, BloomFrom = ${opt(g.bloomFrom)} }`;
}

function weatherOf(name, w) {
  const fall = w.fall ?? null;
  return `new EnvWeather { Name = ${str(name)}, Grade = ${gradeOf(w.grade)}, Fine = ${lit(w.fine)}, Cover = ${opt(w.cover)}, Deck = ${opt(w.deck)}, Gloom = ${lit(w.gloom)}, Sun = ${lit(w.sun)}, Visibility = ${opt(w.visibility)}, HazeHeight = ${opt(w.hazeHeight)}, Wind = ${lit(w.wind)}, Gust = ${lit(w.gust)}, Wet = ${lit(w.wet)}, Snow = ${lit(w.snow)}, Tint = ${w.tint === undefined || w.tint === null ? 'null' : `0x${w.tint.toString(16)}`}, Glare = ${optArr(w.glare)}, Beam = ${optArr(w.beam)}, Shafts = ${opt(w.shafts)}, FallKind = ${str(fall?.kind)}, FallShare = ${opt(fall?.share)}, FallUnder = ${optArr(fall?.under)}, FallLeast = ${opt(fall?.least)}, FallThick = ${opt(fall?.thick)} }`;
}

const ownWeather = (place) => ({ ...ENV_WEATHER[place.weather], ...(place.weatherHere ?? {}) });

function placeOf(key, place, { overlays = true } = {}) {
  const night = place.night;
  const nightText = night
    ? `new EnvNight { MoonAzimuth = ${opt(night.moon?.azimuth)}, MoonElevation = ${opt(night.moon?.elevation)}, MoonPhase = ${opt(night.moon?.phase)}, MoonSize = ${opt(night.moon?.size)}, MoonBright = ${opt(night.moon?.bright)}, Light = ${optArr(night.light)}, Fill = ${optArr(night.fill)}, Sky = ${optArr(night.sky)}, Clouds = ${opt(night.clouds)}, Stars = ${opt(night.stars)} }`
    : 'null';
  const days = overlays && place.days ? Object.entries(place.days).map(([name, day]) => `[${str(name)}] = ${placeOf(key, { ...place, ...day }, { overlays: false })}`).join(', ') : '';
  const variants = overlays && place.variants ? Object.entries(place.variants).map(([name, v]) => `[${str(name)}] = ${placeOf(key, { ...place, ...v }, { overlays: false })}`).join(', ') : '';
  const other = overlays && place.other ? placeOf(key, { ...place, ...place.other }, { overlays: false }) : 'null';
  return `new EnvPlace { Key = ${str(key)}, Own = ${bool(place.own)}, Weather = ${str(place.weather)}, OwnWeather = ${weatherOf(place.weather, ownWeather(place))}, SunAzimuth = ${lit(place.sun.azimuth)}, SunElevation = ${lit(place.sun.elevation)}, AirVisibility = ${lit(place.air.visibility)}, AirHazeHeight = ${lit(place.air.hazeHeight)}, CloudCover = ${lit(place.clouds.cover)}, CloudDeck = ${opt(place.clouds.deck)}, MeterSky = ${opt(place.meter?.sky)}, MeterAlbedo = ${opt(place.meter?.albedo)}, MeterFrame = ${opt(place.meter?.frame)}, GroundAlbedo = ${opt(place.ground?.albedo)}, GroundCast = ${optArr(place.ground?.cast)}, Night = ${nightText}, OtherThan = ${str(place.other?.than)}, Other = ${other}, Days = ${days ? `new Dictionary<string, EnvPlace> { ${days} }` : 'null'}, Variants = ${variants ? `new Dictionary<string, EnvPlace> { ${variants} }` : 'null'} }`;
}

// ---- the canal town joins the open air as its kit has it (townkit/place.js tkKeep :334-345 through townkit/air.js): each weather of its own made
// (env/index.js envRegisterWeather: { ...ENV_WEATHER[over], ...values, over }) and the place described (envRegisterPlace: { ...ENV_PLACE_PLAIN, ...description },
// tkKeep's description being { own: true, ...air.description, weather: air.weathers[air.first] }). Pyongyang's is made inside its builder
// (places/pyongyang.js :2297, a function's local): not reachable here, so its sun alone (PY_SUN) is carried.
const CT_AIR = canal.CT_AIR;
const townWeathers = [];
for (const [name, [over, values]] of Object.entries(CT_AIR.own ?? {})) {
  ENV_WEATHER[name] = { ...ENV_WEATHER[over], ...values, over };
  townWeathers.push(name);
}
PLACE_ENV.canaltown = { ...ENV_PLACE_PLAIN, own: true, ...CT_AIR.description, weather: CT_AIR.weathers[CT_AIR.first] };
const townPlaces = ['canaltown'];

// ---- the open air's verdict, by the JS's own functions ----------------------------------------------------------------------------
const indexText = sourceText('src/env/index.js');
const weatherAt = indexText.indexOf('function envWeatherOf(');
const dayAt = indexText.indexOf('function envPlaceDay(');
const dayEnd = indexText.indexOf('\n}\n', dayAt);
if (weatherAt < 0 || dayAt < weatherAt || dayEnd < 0) throw new Error('env/index.js: envWeatherOf .. envPlaceDay not found in order');
const envChosen = { enabled: true, weather: null };
const { envWeatherOf, envPlaceIn } = new Function('PLACE_ENV', 'ENV_WEATHER', 'ENV', 'envChosen', `"use strict";\n${indexText.slice(weatherAt, dayEnd + 3)}\nreturn { envWeatherOf, envPlaceIn };`)(PLACE_ENV, ENV_WEATHER, ENV, envChosen);

/** The open air under `view` (`weatherBrought`, `weather`) at `place`: what envWanted, envWeatherOf, envPlaceIn and envAirState make of it; null where it stands aside. */
function airOf(place, view) {
  if (!PLACE_ENV[place]) return null;
  const weather = envWeatherOf(view, place);
  if (!weather) return null;
  const day = envPlaceIn(place, weather);
  const key = envKeyOf(day);
  const state = envAirState(day, weather);
  return { weather: weather.name, variant: weather.variant ?? null, azimuth: key.azimuth, elevation: key.elevation, visibility: state.visibility, hazeHeight: state.hazeHeight, way: state.sun, colour: state.sunColour };
}

const airText = (a) => (a === null ? 'null' : `new LevelAir { Weather = ${str(a.weather)}, Variant = ${str(a.variant)}, SunAzimuth = ${lit(a.azimuth)}, SunElevation = ${lit(a.elevation)}, Visibility = ${lit(a.visibility)}, HazeHeight = ${lit(a.hazeHeight)}, SunWay = ${arr(a.way)}, SunColour = ${arr(a.colour)} }`);

// ---- levels and modes --------------------------------------------------------------------------------------------------------------
function levelWeatherOf(what, w) {
  if (!w) return 'null';
  only(what, w, ['fog', 'sky', 'pale', 'sun', 'env', 'variant', 'mistLine', 'colour', 'halos', 'dim', 'wind', 'kind', 'seed']);
  only(`${what}.wind`, w.wind, ['speed', 'gust']);
  return `new LevelWeather { Fog = ${optArr(w.fog)}, MistLine = ${optArr(w.mistLine)}, Sky = ${opt(w.sky)}, Pale = ${opt(w.pale)}, Sun = ${opt(w.sun)}, Dim = ${opt(w.dim)}, WindSpeed = ${opt(w.wind?.speed)}, WindGust = ${opt(w.wind?.gust)}, Env = ${str(w.env)}, Variant = ${str(w.variant)}, Kind = ${str(w.kind)}, Colour = ${optHex(w.colour)}, Seed = ${w.seed === undefined ? 'null' : String(w.seed)}, Halos = ${bool(w.halos)} }`;
}

function townWeatherOf(place, name, w) {
  only(`${place} weather ${name}`, w, ['name', 'wet', 'pool', 'rain', 'snow', 'mist', 'fog', 'lit', 'smoulder', 'rime']);
  return `new TownWeatherEntry { Place = ${str(place)}, Name = ${str(name)}, Wet = ${lit(w.wet)}, Pool = ${lit(w.pool)}, Rain = ${lit(w.rain)}, Snow = ${lit(w.snow)}, Mist = ${arr(w.mist)}, Fog = ${arr(w.fog)}, Lit = ${opt(w.lit)}, Smoulder = ${opt(w.smoulder)}, Rime = ${opt(w.rime)} }`;
}

const levels = Object.entries(SCENARIOS).map(([key, s]) => {
  if (!KEYS.includes(s.scene)) throw new Error(`SCENARIOS.${key}: scene ${s.scene} is not a place key`);
  const air = airOf(s.scene, { weatherBrought: true, weather: s.weather });
  return `new LevelEntry { Key = ${str(key)}, Scene = ${str(s.scene)}, Climate = ${str(s.climate)}, Weather = ${levelWeatherOf(`SCENARIOS.${key}.weather`, s.weather)}, Air = ${airText(air)} }`;
});

const modes = [
  ['lastgate', LAST_GATE],
  ['dunnottar', DUNNOTTAR],
  ['pyongyangNight', PYONGYANG_NIGHT],
].map(([key, m]) => {
  if (!KEYS.includes(m.place)) throw new Error(`mode ${key}: place ${m.place} is not a place key`);
  const town = m.townWeather ? townWeatherOf(m.place, m.townWeather.name, m.townWeather) : 'null';
  const air = airOf(m.place, { weatherBrought: true, weather: m.weather });
  return `new ModeEntry { Key = ${str(key)}, Place = ${str(m.place)}, Weather = ${levelWeatherOf(`mode ${key}.weather`, m.weather)}, TownWeather = ${town}, Air = ${airText(air)} }`;
});

// ---- the night of Pyongyang and the storm -------------------------------------------------------------------------------------
// (places/pyongyang.js :1093: the night's weather is all of PY_NIGHT but where the moon stands and its gaps' shafts; laid over the open air's
// 'snow' as 'siegenight', :2365, made as envRegisterWeather makes it)
const { moon: pyNightMoon, gapShafts: _pyNightGaps, ...pyNightWeather } = py.PY_NIGHT;
const pyNight = { ...ENV_WEATHER.snow, label: 'Night of a young moon, smoke in the streets', ...pyNightWeather, over: 'snow' };
const moon = py.pyMoon(pyNightMoon);

function stageLookOf(name, s) {
  only(`STAGE_LOOKS.${name}.sun`, s.sun, ['az', 'el', 'colour', 'intensity']);
  only(`STAGE_LOOKS.${name}.fog`, s.fog, ['colour', 'near', 'far', 'mist']);
  return `new StageLookEntry { Name = ${str(name)}, Label = ${str(s.label)}, SandboxOnly = ${bool(s.sandboxOnly)}, SunAz = ${lit(s.sun.az)}, SunEl = ${lit(s.sun.el)}, SunIntensity = ${lit(s.sun.intensity)}, SunColour = ${arr(s.sun.colour)}, FogColour = ${hex(s.fog.colour)}, FogNear = ${lit(s.fog.near)}, FogFar = ${lit(s.fog.far)}, MistDensity = ${opt(s.fog.mist?.density)}, MistBase = ${opt(s.fog.mist?.base)}, MistFalloff = ${opt(s.fog.mist?.falloff)}, Exposure = ${lit(s.exposure)}, Wet = ${lit(s.wet ?? 0)}, RainOpacity = ${opt(s.rain?.opacity)}, RainShare = ${opt(s.rain?.share)}, WindSpeed = ${opt(s.wind?.speed)}, WindGust = ${opt(s.wind?.gust)} }`;
}
if (!STAGE_LOOKS[DEFAULT_STAGE_LOOK]) throw new Error(`stagelooks.js: DEFAULT_STAGE_LOOK ${DEFAULT_STAGE_LOOK} is not a look`);

// ---- the file ------------------------------------------------------------------------------------------------------------------
const rows = (items) => items.map((t) => `            ${t},`).join('\n');
const text = `// <auto-generated> by unity/Tools~/gen-place-looks.mjs from src/render.js, src/props/arenasize.js, src/scenarios.js, src/lastgate.js, src/levelmode/, src/places/canaltown.js, src/places/pyongyang.js and src/env/ (the open air's own verdicts): do not edit. </auto-generated>
using System.Collections.Generic;
using Hacs.Viewer.Env;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>What the page knows of each place and each level's weather (PlaceLevelTypes.cs): the look preset system's data (slice L0).</summary>
    public static partial class PlaceLevels
    {
        /// <summary>render.js's place builders (:228), in the source's order: every place the game names.</summary>
        public static readonly string[] Keys = { ${KEYS.map(str).join(', ')} };

        /// <summary>props/arenasize.js PLACE_ARENAS, for each key.</summary>
        public static readonly PlaceArenaEntry[] Arenas =
        {
${rows(KEYS.map((k) => arenaOf(k, PLACE_ARENAS[k])))}
        };

        /// <summary>render.js PLACE_LIGHT, in the table's own order.</summary>
        public static readonly PlaceLightEntry[] Lights =
        {
${rows(Object.entries(PLACE_LIGHT).map(([k, l]) => lightOf(k, l)))}
        };

        /// <summary>scenarios.js SCENARIOS: each level's place, climate and weather, and what the open air makes of them.</summary>
        public static readonly LevelEntry[] Levels =
        {
${rows(levels)}
        };

        /// <summary>The modes' places: the Last Gate (lastgate.js LAST_GATE), Dunnottar (levelmode/stages/dunnottar.js), the Last Night (pyongyang-night.js).</summary>
        public static readonly ModeEntry[] Modes =
        {
${rows(modes)}
        };

        /// <summary>Each key alone, under its own weather: what the open air makes of it (null where the open air does not draw it).</summary>
        public static readonly KeyAir[] Own =
        {
${rows(KEYS.map((k) => `new KeyAir { Key = ${str(k)}, Air = ${airText(airOf(k, { weatherBrought: false }))} }`))}
        };

        /// <summary>The town kits' places as the open air has them once a kit has described itself (townkit/place.js tkKeep): the canal town.</summary>
        public static readonly EnvPlace[] TownPlaces =
        {
${rows(townPlaces.map((k) => placeOf(k, PLACE_ENV[k])))}
        };

        /// <summary>The weathers the town kits make of their own (places/canaltown.js CT_AIR.own, over ENV_WEATHER).</summary>
        public static readonly EnvWeather[] TownWeathers =
        {
${rows(townWeathers.map((name) => weatherOf(name, ENV_WEATHER[name])))}
        };

        /// <summary>places/canaltown.js CANAL_TOWN_WEATHER.</summary>
        public static readonly TownWeatherEntry[] CanalTownWeather =
        {
${rows(Object.entries(canal.CANAL_TOWN_WEATHER).map(([name, w]) => townWeatherOf('canaltown', name, w)))}
        };

        /// <summary>places/pyongyang.js PYONGYANG_WEATHER.</summary>
        public static readonly TownWeatherEntry[] PyongyangWeather =
        {
${rows(Object.entries(py.PYONGYANG_WEATHER).map(([name, w]) => townWeatherOf('pyongyang', name, w)))}
        };

        /// <summary>places/pyongyang.js PY_NIGHT as the open air's weather 'siegenight' (over 'snow'), and where its moon stands.</summary>
        public static readonly EnvWeather PyNight = ${weatherOf('siegenight', pyNight)};
        public static readonly MoonEntry PyNightMoon = new MoonEntry { Bearing = ${lit(pyNightMoon.bearing)}, Elevation = ${lit(pyNightMoon.elevation)}, Azimuth = ${lit(moon.azimuth)} };

        /// <summary>places/pyongyang.js PY_SUN: the low winter sun of the town's day (azimuth rad, elevation degrees).</summary>
        public const double PySunAzimuth = ${lit(py.PY_SUN.azimuth)}, PySunElevation = ${lit(py.PY_SUN.elevation)};

        /// <summary>levelmode/stagelooks.js: Dunnottar's looks and the one a run starts in.</summary>
        public const string DefaultStageLook = ${str(DEFAULT_STAGE_LOOK)};
        public static readonly StageLookEntry[] StageLooks =
        {
${rows(Object.entries(STAGE_LOOKS).map(([name, s]) => stageLookOf(name, s)))}
        };
    }
}
`;

const ok = writeGeneratedFile(out, text, { generator: 'gen-place-looks.mjs', label: 'Showcase/Places/PlaceLevels.g.cs' });
console.log(`gen-place-looks.mjs: ${KEYS.length} keys, ${levels.length} levels, ${modes.length} modes, ${townWeathers.length} town weathers, ${Object.keys(STAGE_LOOKS).length} stage looks${CHECK ? (ok ? ': up to date' : ': OUT OF DATE') : ': written'}`);
if (CHECK && !ok) process.exitCode = 1;
