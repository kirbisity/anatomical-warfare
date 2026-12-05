// The golden of slice P1's drift (what falls and drifts in the air of a place: unity/Assets/Hacs/Viewer/Env/Drift): what the JS page computes on the processor of
// src/env/particles.js, as numbers. Node 22, no change to src/.
//
//   node unity/Tools~/golden/envdrift.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/envdrift.json
//   node unity/Tools~/golden/envdrift.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// What is run, all the source's own code: particles.js envBuildParticles (the seeds of every kind: its `aSeed` arrays, from envRandom(90210)) and envParticlesSet (which kinds are in
// the air, how many of each and in which colours, for a place's drift under a weather). The parts of three.js the build touches are stubs that keep what they are given (this tool
// needs the numbers, not a scene). The scenarios: the place's own weather for the places that have a drift, and the field under rain and under snow (the weather's fall).

import { createHash } from 'node:crypto';
import { join } from 'node:path';
import { root, load } from './run.mjs';
import { CHECK, writeGeneratedFile } from '../genfile.mjs';

class Stub {
  constructor(...args) { this.args = args; this.attributes = {}; this.userData = {}; this.children = []; this.uniforms = null; }
  setAttribute(name, attribute) { this.attributes[name] = attribute; }
  setIndex() {}
  add(child) { this.children.push(child); }
  set() { return this; }
}
class Attribute { constructor(array, size) { this.array = array; this.size = size; } }
class Material { constructor(options) { Object.assign(this, options); } }
class Mesh { constructor(geometry, material) { this.geometry = geometry; this.material = material; this.userData = {}; } }
class Color { set() { return this; } }
const three = {
  Group: Stub, InstancedBufferGeometry: Stub, BufferAttribute: Attribute, InstancedBufferAttribute: Attribute, ShaderMaterial: Material, Mesh,
  Color, DataUtils: { toHalfFloat: (v) => v },
  DoubleSide: 2, AdditiveBlending: 2, NormalBlending: 1, RGBAFormat: 1023, HalfFloatType: 1016,
};
// (any other class the uniforms' construction names, Vector2, Matrix4, a texture: a stub that keeps its arguments)
globalThis.THREE = new Proxy(three, { get: (target, name) => target[name] ?? (typeof name === 'string' && /^[A-Z]/.test(name) ? Stub : undefined) });

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'envdrift.json');
const { ENV, ENV_WEATHER, PLACE_ENV } = await load('src/env/config.js');
const { envBuildParticles, envParticlesSet } = await load('src/env/particles.js');

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const sha = (typed) => createHash('sha256').update(Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength)).digest('hex');
const bits = (x) => { const f = new Float64Array([x]); const u = new BigUint64Array(f.buffer); return `${x} ${u[0].toString(16).padStart(16, '0')}`; };

// The map the build is given: only its two uniforms are kept (`cover`), nothing is read.
const group = envBuildParticles({ cover: null }, null);
const kinds = Object.entries(group.userData.envKinds).map(([name, mesh]) => {
  const seeds = mesh.geometry.attributes.aSeed.array;
  return { name, count: seeds.length / 4, sha: sha(seeds), first: Array.from(seeds.subarray(0, 8)).map((v) => bits(v)), last: Array.from(seeds.subarray(seeds.length - 4)).map((v) => bits(v)), seeds: b64(seeds) };
});

const FALLS = { rain: ENV_WEATHER.rain, snow: ENV_WEATHER.snow };
const scenarios = [];
const wanted = [];
for (const [key, place] of Object.entries(PLACE_ENV)) if (Array.isArray(place.drift)) wanted.push([key, key, place.weather ?? 'clear']);
wanted.push(['field', 'field+rain', 'rain'], ['field', 'field+snow', 'snow']);
for (const [key, name, weatherName] of wanted) {
  const weather = ENV_WEATHER[weatherName] ?? ENV_WEATHER.clear;
  for (const share of [1, 0.5]) {
    const set = envBuildParticles({ cover: null }, null);
    envParticlesSet(set, PLACE_ENV[key].drift, weather, share);
    const kindsOut = Object.entries(set.userData.envKinds).map(([kind, mesh]) => {
      const colours = mesh.material.uniforms.uColours.value;
      return { kind, visible: Boolean(mesh.visible), count: mesh.visible ? mesh.userData.envCount : 0, colourCount: mesh.visible ? mesh.material.uniforms.uColourCount.value : 0 };
    });
    scenarios.push({ place: key, name, weather: weatherName, share, kinds: kindsOut });
  }
}

// What envParticlesSet gives a mesh's colours: the first four of what was wanted, as the hex it was set from (the stub's Color keeps nothing: so read it from the wanted list again).
const colourSets = scenarios.map((s) => {
  const place = PLACE_ENV[s.place];
  const weather = ENV_WEATHER[s.weather] ?? ENV_WEATHER.clear;
  const falling = weather.fall?.kind ?? null;
  const wantedColours = {};
  if (falling) wantedColours[falling] = weather.fall.colours ?? (weather.tint ? [weather.tint] : [0xffffff]);
  for (const entry of place.drift ?? []) {
    if ((falling === 'rain' || falling === 'snow') && entry.kind !== 'leaves') continue;
    wantedColours[entry.kind] ??= entry.colours;
  }
  if (weather.snow > 0.3) wantedColours.spindrift ??= [0xffffff];
  return wantedColours;
});

const golden = {
  version: 1,
  seed: 90210,
  kinds,
  // (colours: the first four of what a kind was wanted in, [{ kind, hex }]: JsonUtility reads no maps)
  scenarios: scenarios.map((s, i) => ({ ...s, colours: Object.entries(colourSets[i]).map(([kind, list]) => ({ kind, hex: list.slice(0, 4) })) })),
  note: 'seeds: base64 of the Float32Array aSeed (4 a particle: x, y, z in the box 0..1, and a random number), kind after kind from one envRandom(90210)',
};
const ok = writeGeneratedFile(OUT, JSON.stringify(golden) + '\n', { generator: 'golden/envdrift.mjs', label: OUT });
if (CHECK && !ok) process.exit(1);
if (!CHECK) console.log(`envdrift: ${kinds.length} kinds, ${scenarios.length} scenarios`);
