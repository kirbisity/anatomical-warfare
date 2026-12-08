// Men in the open air hazed as the place is (env/air.js envDress, envDressAll, envDressStanding, envHazeThrough), and a stage's draw
// range: a man the haze has taken is not drawn (levelmode/visibility.js drawnThroughHaze, hazedMen, a stage's `drawRange`).

import test from 'node:test';
import assert from 'node:assert/strict';
import { P, PRESETS } from '../src/body.js';
import { ENV } from '../src/env/config.js';
import { ENV_UNIFORMS, envDress, envDressAll, envDressStanding, envHazeThrough } from '../src/env/air.js';
import { lightAt, lightOnMen } from '../src/levelmode/awareness.js';
import { createStageWorld } from '../src/levelmode/stage.js';
import { drawnThroughHaze, hazedMen, VISIBILITY } from '../src/levelmode/visibility.js';
import { PYONGYANG_NIGHT } from '../src/levelmode/stages/pyongyang-night.js';
import { slabOf } from '../src/physics/terrain.js';
import { PY_NIGHT } from '../src/places/pyongyang.js';

// The Last Night's haze (places/pyongyang.js PY_NIGHT: 16 m of visibility thinning over 4.5 m), as the open air works it.
const NIGHT = { extinction: ENV.air.koschmieder / PY_NIGHT.visibility, rayleigh: ENV.air.rayleighPerMetre[1], height: PY_NIGHT.hazeHeight };
const EYE = 1.65;

// A stand-in for a three material: its kind, the renderer's fog on, the default hook and key (r128: the hook's own source).
function material(kind = 'isMeshStandardMaterial', extra = {}) {
  const made = { [kind]: true, fog: true, userData: {}, onBeforeCompile() {}, needsUpdate: false, ...extra };
  made.customProgramCacheKey = () => made.onBeforeCompile.toString();
  return made;
}
const node = (object = {}, children = []) => ({ userData: {}, children, ...object });
// A program's sources as r128's standard material has them, at the parts the patches look for.
const SHADER = () => ({
  uniforms: {},
  vertexShader: 'void main() {\n#include <begin_vertex>\n#include <project_vertex>\n#include <fog_vertex>\n}',
  fragmentShader: 'void main() {\n#include <normal_fragment_maps>\n#include <emissivemap_fragment>\n#include <tonemapping_fragment>\n#include <encodings_fragment>\n#include <fog_fragment>\n}',
});
// (The open air's uniforms taken as made: their values are the renderer's, and none is read here.)
ENV_UNIFORMS.uEnvSunDir.value ??= {};
const compiled = (made) => {
  const shader = SHADER();
  made.onBeforeCompile(shader, null);
  return shader.fragmentShader;
};
const HAZE = 'if ( uEnvOn > 0.5 ) gl_FragColor.rgb = envHazeGrain( gl_FragColor.rgb, cameraPosition, vEnvWorld, envGrain( gl_FragCoord.xy ) );\n#include <tonemapping_fragment>';
const count = (text, part) => text.split(part).length - 1;
// (Each time the haze is laid on: its line, wherever it stands.)
const HAZED = 'gl_FragColor.rgb = envHazeGrain(';
/**
 * The share of its own light a material's program shows at `distance` m, 1.3 m up, in the open air: the open air's haze where the
 * program hazes before the curve with the renderer's fog only off the open air, else the renderer's fog (exponential squared,
 * matched to the haze at ENV.air.fogMatch m).
 */
function shownBy(fragment, distance) {
  if (count(fragment, HAZE) === 1 && fragment.includes('if ( uEnvOn < 0.5 ) {\n#include <fog_fragment>\n}')) return envHazeThrough(NIGHT, distance, EYE, 1.3);
  return Math.exp(-(NIGHT.extinction / ENV.air.fogMatch) * distance * distance);
}

test('the night: a man in the open air shows no more of his own colour than a wall beside him (within 3 points)', () => {
  // The wall dressed as a place's own are built (render.js), the man's skin, ink and kit as the open air's sweep finds them.
  const wall = envDress(material('isMeshLambertMaterial'));
  const men = [material(), material('isMeshBasicMaterial'), material('isMeshLambertMaterial')];
  envDressStanding({ scene: node({}, [node({ material: men[0] }, [node({ material: men[1] })]), node({ material: men[2] })]), places: {} });
  for (const man of men) {
    for (const distance of [5, 10, 15, 20]) {
      const [his, its] = [shownBy(compiled(man), distance), shownBy(compiled(wall), distance)];
      assert.ok(Math.abs(his - its) <= 0.03, `${distance} m: the man ${his.toFixed(3)}, the wall ${its.toFixed(3)}`);
    }
  }
});

test('the sweep dresses what stands in the place once; a place kept hidden, a glow, its own haze, an unfogged one or a shader not', () => {
  const man = material();
  const ring = material();
  const shown = material();
  const glow = material('isMeshBasicMaterial', { toneMapped: false });
  const own = material('isMeshStandardMaterial', { userData: { envOwn: true } });
  const shader = { isShaderMaterial: true, fog: true, userData: {}, onBeforeCompile() {}, customProgramCacheKey: () => 'x' };
  const places = { ring: node({ visible: false }, [node({ material: ring })]), pyongyang: node({}, [node({ material: shown })]) };
  const view = { scene: node({}, [places.ring, places.pyongyang, node({ material: [man, glow, own, shader] })]), places };
  envDressStanding(view);
  envDressStanding(view);
  assert.equal(count(compiled(man), HAZED), 1);
  // (Taking the frame's one share of the air's shade, not walking his sight lines: his program reads one picture for the haze, not five.)
  assert.ok(compiled(man).includes('#define ENV_AIR_ONE_SHARE'));
  for (const left of [ring, shown, glow, own]) assert.equal(left.needsUpdate, false);
  // (A copy of a man's material made without his hooks, which carries his userData, is dressed again: the hook is the mark.)
  const copy = material('isMeshStandardMaterial', { userData: { ...man.userData } });
  envDressAll(node({}, [node({ material: copy })]));
  assert.equal(count(compiled(copy), HAZE), 1);
});

test('hazed once: under a patch laid over it that keeps no mark, under snow laid when he lies baked still; a patch\'s own fog left to it', () => {
  const man = envDress(material());
  // (A hook of a patch's own, laid over the dress, that does not keep the one before it: the mark is hidden, the haze is not doubled.)
  const inner = man.onBeforeCompile;
  man.onBeforeCompile = (shader, renderer) => inner(shader, renderer);
  envDress(man);
  assert.equal(count(compiled(man), HAZED), 1);
  const still = material('isMeshStandardMaterial', { onBeforeCompile: envDress(material()).onBeforeCompile });
  envDress(still, { snow: { value: 1 } });
  assert.equal(count(compiled(still), HAZED), 1);
  assert.ok(compiled(still).includes('float envSnow'), 'the snow lies on him');
  const own = material('isMeshStandardMaterial', { onBeforeCompile: (shader) => { shader.fragmentShader = shader.fragmentShader.replace('#include <fog_fragment>', '/* its own fog */'); } });
  envDress(own);
  assert.equal(count(compiled(own), HAZE), 0);
});

test('the haze through a sight line, on the processor: its closed form against the haze summed along the line', () => {
  for (const [distance, from, to] of [[15, EYE, 1.3], [20, EYE, 0], [8, 0.2, 3], [12, EYE, EYE]]) {
    const steps = 4000;
    let depth = 0;
    for (let k = 0; k < steps; k += 1) {
      const y = from + ((to - from) * (k + 0.5)) / steps;
      depth += (NIGHT.rayleigh + NIGHT.extinction * Math.exp(-y / NIGHT.height)) * (distance / steps);
    }
    assert.ok(Math.abs(envHazeThrough(NIGHT, distance, from, to) - Math.exp(-depth)) < 1e-4, `${distance} m`);
  }
});

test('the draw range: a man is drawn while the haze leaves him the share, farther as he is lit, never popping', () => {
  const { share, litGain } = VISIBILITY.haze;
  const drawn = (distance, light = 0, y = 1.7) => drawnThroughHaze({ distance, eyeY: EYE, y, light }, NIGHT);
  // The first distance (to 5 cm) he is no longer drawn at.
  const cut = (light, y = 1.7) => {
    let distance = 0;
    while (drawn(distance, light, y)) distance += 0.05;
    return distance;
  };
  const dark = cut(0);
  const lit = cut(1);
  // (Read at his head, the part of him the haze takes least: 21 m in the night's 16 m of visibility thinning over 4.5 m.)
  assert.ok(dark > 18 && dark < 24, `dark: ${dark}`);
  // (By the light on him, and bounded: fully lit, his own light is 1 + litGain times a dark man's, so the haze needs that many
  // times less of him to hide him: ln(1 + litGain) / extinction metres more.)
  const extinction = NIGHT.rayleigh + NIGHT.extinction * Math.exp(-((EYE + 1.7) / 2) / NIGHT.height);
  assert.ok(Math.abs(lit - dark - Math.log(1 + litGain) / extinction) < 0.5, `${lit} - ${dark}`);
  assert.ok(cut(0.5) > dark && cut(0.5) < lit);
  // Where he stops being drawn the haze has left less than the share of a dark man's light: he does not pop.
  for (const light of [0, 0.5, 1]) assert.ok(envHazeThrough(NIGHT, cut(light), EYE, 1.7) * (1 + litGain * light) < share);
  // Higher up the haze is thinner: a man on a wall's walk is drawn farther than one in the street.
  assert.ok(cut(0, 6) > dark);
});

test('each frame: the man played is never hidden, however far; the nearest enemy is not spared; a torch-bearer is drawn farther', () => {
  assert.ok(PYONGYANG_NIGHT.drawRange, 'the night asks for it');
  // A man standing with his head at 1.7 m, `away` m down the street from the eye.
  const man = (id, away, more = {}) => {
    const x = new Float64Array(P.head * 3 + 3);
    x[P.head * 3 + 1] = 1.7;
    x[P.head * 3 + 2] = away;
    return { id, x, ...more };
  };
  const fighters = [man(0, 40, { player: true }), man(1, 12), man(2, 24), man(3, 24, { torch: true }), man(4, 60, { dormant: true })];
  const lit = (fighter) => (fighter.torch ? 1 : 0);
  assert.deepEqual([...hazedMen(fighters, [0, EYE, 0], NIGHT, lit)], [2]);
  // (No open air, no haze: nobody.)
  assert.equal(hazedMen(fighters, [0, EYE, 0], null, lit).size, 0);
});

test('the drawing reads the light on the men afresh: read between two steps, it leaves what the next step\'s guards see as it is', () => {
  const spawns = [{ id: 'g', preset: 'knight', role: 'enemy', tier: 1, post: [12, 0, 0], facing: Math.PI }, { id: 't', preset: 'unskilled', role: 'civilian', post: [0, 0, 2], facing: 0 }];
  const section = { id: 'a', name: 'A', bounds: [{ at: [0, 0], size: [100, 100] }], terrain: [slabOf([0, 0], [100, 100], 0, { id: 'floor' })], portals: [], spawns, items: [], levers: [], gates: [], ladders: [] };
  const world = createStageWorld({ id: 'field', title: 'Field', sea: -8, start: { section: 'a', at: [0, 0, 0], facing: 0 }, sections: [section], aware: PYONGYANG_NIGHT.aware }, structuredClone(PRESETS.knight), { seed: 7 });
  const bearer = world.fighters.find((fighter) => fighter.spawn?.id === 't');
  bearer.carriesLight = { kind: 'torch' };
  const me = world.fighters[0];
  // A frame drawn while the torch-bearer sleeps; then the step wakes him before its guards look.
  bearer.dormant = true;
  lightOnMen(world)(me);
  bearer.dormant = false;
  assert.ok(lightAt(world, me.x[P.pelvis * 3], me.x[P.pelvis * 3 + 1], me.x[P.pelvis * 3 + 2]) > 0.5, 'the guards see his torch');
});
