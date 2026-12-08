// The open air, put together (src/env/): a place that has a description (config.js PLACE_ENV) is drawn from it in the
// realistic look, as one scenery variant ('open-air', listed in scenery.js) that replaces the place's painted
// hills, photograph, card trees and painted ground with the sky, land, grass, trees and drifting air of the other
// env modules, and takes over the light rig, the haze and the wind while it is shown.
//
//   envWanted(view, place)     whether the place is drawn this way now
//   envBuild / envApply        the variant's two halves (scenery.js calls them: build once a place, apply at every
//                              change of light, look or weather)
//   envLeave(view)             hand the scene back (scenery.js, before anything else is applied)
//   envUpdate(view, world)     once a frame: the time, the wind's travel, the cloud over the fighters' sun
//   envSetWeather(view, name)  put a weather on (ENV_WEATHER's names; null: the place's own)
//   envSetEnabled(view, on)    off: every place as it was before this system
//   envAdapt(view, ms, mode)   once a frame: step the env's quality tier to what the device can draw
//
// A place that draws itself (a town, a walled city) joins from its own module, without a line here:
//   envRegisterPlace(name, description)   describe it (config.js: `own: true` and what differs from ENV_PLACE_PLAIN)
//   envRegisterWeather(name, over, values)  a weather of its own, laid over one of ENV_WEATHER's
//   envPlaceWeather(view, place, name)    the weather on that place from now on
// and reads back, each frame, view.env (on, air, weather, wind, falling: 0..1 of the weather's fall coming down at
// the camera now, wet: 0..1 the ground's wetness now) and the shared uniforms (air.js ENV_UNIFORMS).
//
// What a level brings is honoured: a level's own mist (scenarios.js `weather.fog`) becomes the env's mist at the
// same thickness, and a dusk or night scene (`dim`, `colour`, `halos`) is left to the look that already draws it.

/* global THREE */

import { ENV, ENV_PLACE_PLAIN, ENV_WEATHER, PLACE_ENV } from './config.js';
import { envAirState, envAirToUniforms, envDressStanding, envInstallTone, envKeyOf, envSkyAt, envSunWay, envToneExposure, envUniforms } from './air.js';
import { envNoiseAt } from './noise.js';
import { envBuildSky } from './sky.js';
import { shadowCacheAlong } from '../shadowcache.js';
import { envBuildNearMap, envBuildTerrain, envHeightField, envInstallShadow, envSunPast } from './terrain.js';
import { envBuildGrass, envGrassQuality } from './grass.js';
import { worksOf } from '../physics/fieldworks.js';
import { envBuildRocks, envBuildSkyline, envBuildTrees, envPlantRocks, envPlantTrees, envPlantWoodEdges, envRockShadows, envTreeCrown, envTreeShadows, envTreesQuality } from './trees.js';
import { envBeamsLook, envBuildBeams, envBuildParticles, envParticlesFalling, envParticlesPixel, envParticlesSet } from './particles.js';
import { envMeter, envPostAble, envPostDraw, envToneOf } from './post.js';
import { envPressForget, envPressStep } from './press.js';
import { envLieOf } from './lie.js';
import { activeLook } from '../looks.js';
import { FIGURE_SHADE, hidePaintedSky, prefilterFor, setShadowMapSize, shootSurroundings, sweepFigureShade, replaceEnvironment, setRenderer } from '../looks/kit.js';
import { probeLiteProject } from '../looks/probe-lite.js';
import { PLACE_ARENAS, reapplyPlace } from '../render.js';
import { placeWind, setWindOver } from '../wind.js';
import { PHOTO_FACES, setPhotoFill } from '../photoface.js';
import { runSteps } from '../loftbody.js';
import { packForCard } from '../meshpack.js';

// What is chosen for the whole page: `enabled` (false: no place is drawn this way), `weather` a forced ENV_WEATHER
// name or null, `tier` the quality tier in force, and the tier controller's running figures.
const envChosen = { enabled: true, weather: null, tier: 'high', smoothed: 0, slow: 0, fast: 0, wait: 0, sinceUp: Infinity, started: false };

/** The weather on a place now: a { name, ...ENV_WEATHER entry }, or null where the open air stands aside. */
function envWeatherOf(view, place) {
  const own = PLACE_ENV[place];
  if (envChosen.weather) return { name: envChosen.weather, ...ENV_WEATHER[envChosen.weather] };
  const level = view.weatherBrought ? view.weather : null;
  // (The place as the level saw it, config.js `variants`: carried on the weather to envPlaceIn.)
  const variant = level?.variant && own?.variants?.[level.variant] ? { variant: level.variant } : {};
  if (level) {
    // A weather named from ENV_WEATHER (`env`: rain, snow), whatever the level says for the older looks beside it.
    if (level.env && ENV_WEATHER[level.env]) return { name: level.env, ...ENV_WEATHER[level.env], ...variant };
    // Dusk, night and lamp-lit fog are another light altogether: the look draws them as it did.
    if (level.dim !== undefined || level.colour !== undefined || level.halos) return null;
    if (level.fog) {
      // The level's fog was linear from fog[0] to fog[1] m, half gone midway; the haze here is exponential, and is as
      // thick at that midpoint when its visibility is midway x ln 50 / ln 2 (Koschmieder's 2 % against one half).
      const midway = (level.fog[0] + level.fog[1]) / 2;
      return { name: 'mist', ...ENV_WEATHER.mist, visibility: (midway * ENV.air.koschmieder) / Math.LN2, sun: level.sun ?? ENV_WEATHER.mist.sun, ...variant };
    }
  }
  // (The place's own weather, as it is on this place: config.js `weatherHere`.)
  return { name: own.weather, ...ENV_WEATHER[own.weather], ...(own.weatherHere ?? {}), ...variant };
}

/**
 * The place as it stands under a weather. Its description is its own day: the sun, the cloud and the air that go
 * with its own weather. Under any weather but that one (`other.than`), picked by name or brought by a battle, a
 * place whose own day is a mood (an evening, a dawn) stands as `other` says instead, so that a snow shower or
 * a mist looks like itself there and not like the evening with snow in it (config.js). One made object a place,
 * so that the land is made again only when the day changes (envApply).
 */
const envPlacesOther = new WeakMap();
const envPlacesDay = new WeakMap();
function envPlaceIn(place, weather) {
  const base = envPlaceDay(place, weather);
  const variant = weather?.variant && PLACE_ENV[place]?.variants?.[weather.variant];
  if (!variant) return base;
  if (!envPlacesVariant.has(base)) envPlacesVariant.set(base, new Map());
  const made = envPlacesVariant.get(base);
  if (!made.has(weather.variant)) made.set(weather.variant, { ...base, ...variant });
  return made.get(weather.variant);
}

const envPlacesVariant = new WeakMap();
function envPlaceDay(place, weather) {
  const own = PLACE_ENV[place];
  // (A place with a day of its own for this weather, config.js `days`: that day's sun, air and cloud.)
  const day = weather && own?.days?.[weather.name];
  if (day) {
    if (!envPlacesDay.has(own)) envPlacesDay.set(own, new Map());
    const days = envPlacesDay.get(own);
    if (!days.has(weather.name)) days.set(weather.name, { ...own, ...day });
    return days.get(weather.name);
  }
  if (!own?.other || !weather || weather.name === own.other.than) return own;
  if (!envPlacesOther.has(own)) envPlacesOther.set(own, { ...own, ...own.other });
  return envPlacesOther.get(own);
}

/** Whether `place` is drawn as open air now: it has a description, the look is the realistic one, the weather is one this draws. */
export function envWanted(view, place) {
  return !!PLACE_ENV[place] && envChosen.enabled && activeLook().id === 'probe-lite' && envWeatherOf(view, place) !== null;
}

/**
 * Describe a place to the open air at run time: `description` laid over ENV_PLACE_PLAIN (config.js lists what a
 * place that draws itself may say). From then on scenery.js joins it and leaves it as it does the others.
 */
export function envRegisterPlace(name, description) {
  PLACE_ENV[name] = { ...ENV_PLACE_PLAIN, ...description };
  return PLACE_ENV[name];
}

/** A weather of a place's own: `values` laid over the ENV_WEATHER entry `over` (a town's damp morning over 'mist'). */
export function envRegisterWeather(name, over, values) {
  ENV_WEATHER[name] = { ...ENV_WEATHER[over], ...values, over };
  return ENV_WEATHER[name];
}

/** Put a weather on one place from now on (a battle's own day), and show it if the place is shown. Returns the name, or null if either is unknown. */
export function envPlaceWeather(view, place, name) {
  if (!PLACE_ENV[place] || !ENV_WEATHER[name]) return null;
  PLACE_ENV[place].weather = name;
  if (view?.place === place) reapplyPlace(view);
  return name;
}

/** Whether `place` draws itself and only joins the open air (no land, grass or trees are made for it, nothing of it hidden). */
export const envOwnDrawn = (place) => !!PLACE_ENV[place]?.own;

/**
 * What stands on the ground of a place and is kept (fences, houses, banners' poles, camp gear): [{ x, z, halfX,
 * halfZ }], so no grass grows through it and no tree is planted on it. Read off the place as built: meshes that
 * reach the ground, stand at least ENV.terrain.standTall high and are no wider than ENV.terrain.standWide.
 */
function envFootprints(group) {
  const prints = [];
  const box = new THREE.Box3();
  const matrix = new THREE.Matrix4();
  const { standTall, standWide } = ENV.terrain;
  const note = () => {
    if (box.isEmpty() || box.min.y > 0.5 || box.max.y < standTall) return;
    const halfX = (box.max.x - box.min.x) / 2;
    const halfZ = (box.max.z - box.min.z) / 2;
    if (halfX > standWide || halfZ > standWide) return;
    prints.push({ x: (box.max.x + box.min.x) / 2, z: (box.max.z + box.min.z) / 2, halfX, halfZ, top: box.max.y });
  };
  group.updateMatrixWorld(true);
  const visit = (object) => {
    const tags = object.userData;
    if (tags.sceneryVariant || tags.groundStyle || tags.paintedSky || tags.env || tags.scenery) return;
    if (object.isMesh && object.geometry && object.visible) {
      if (!object.geometry.boundingBox) object.geometry.computeBoundingBox();
      if (object.isInstancedMesh) {
        // (A scatter of thousands is litter, not furniture.)
        for (let index = 0; index < Math.min(object.count, 400); index += 1) {
          object.getMatrixAt(index, matrix);
          box.copy(object.geometry.boundingBox).applyMatrix4(matrix.premultiply(object.matrixWorld));
          note();
        }
      } else {
        box.copy(object.geometry.boundingBox).applyMatrix4(object.matrixWorld);
        note();
      }
    }
    for (const child of object.children) visit(child);
  };
  visit(group);
  return prints;
}

/**
 * Set what is marked `userData.onLand` under `root` down on the land (`height`: (x, z) => m; null: back at the
 * heights it was built at). An object is moved whole by the height under its own origin; a scatter (an
 * InstancedMesh) each piece by the height under it.
 */
function envSettle(root, height) {
  const matrix = new THREE.Matrix4();
  const at = new THREE.Vector3();
  root.traverse((object) => {
    if (!object.userData.onLand) return;
    if (object.isInstancedMesh) {
      const was = (object.userData.landWas ??= Float32Array.from({ length: object.count }, (_, index) => object.instanceMatrix.array[index * 16 + 13]));
      object.updateMatrixWorld();
      // (A piece with a ground of its own to sit level on, `landSample` [x, z, half width, half depth] in its mesh's frame: a
      // paddy's water, bunds and rice, all at the highest of that ground's corners, so the paddies step down the land as terraces.)
      const sample = object.userData.landSample;
      const highest = (index) => {
        let top = -Infinity;
        const [x, z, w, d] = sample[index];
        for (const [u, v] of [[0, 0], [-1, -1], [1, -1], [-1, 1], [1, 1]]) {
          at.set(x + u * w, 0, z + v * d).applyMatrix4(object.matrixWorld);
          top = Math.max(top, height(at.x, at.z));
        }
        return top;
      };
      for (let index = 0; index < object.count; index += 1) {
        object.getMatrixAt(index, matrix);
        at.setFromMatrixPosition(matrix).applyMatrix4(object.matrixWorld);
        object.instanceMatrix.array[index * 16 + 13] = was[index] + (height ? (sample ? highest(index) : height(at.x, at.z)) : 0);
      }
      object.instanceMatrix.needsUpdate = true;
      return;
    }
    object.userData.landWas ??= object.position.y;
    object.getWorldPosition(at);
    object.position.y = object.userData.landWas + (height ? height(at.x, at.z) : 0);
  });
}

/** The variant's group for a place: sky, land, grass, trees and the air's drift, built once from its description. */
export function envBuild(options) {
  return runSteps(envBuildSteps(options));
}

/** envBuild in steps (a generator: main.js loadInto spreads them over frames behind the loading screen), the same work. */
export function* envBuildSteps({ place, view, spec }) {
  const group = new THREE.Group();
  group.userData.env = 'open-air';
  yield* envFillSteps(group, place, view, spec, envPlaceIn(place, envWeatherOf(view, place)));
  return group;
}

/** Make a place's open air into `group` from its description as it is now (again, if the place is described again: envApply). */
function envFill(group, place, view, spec, own) {
  runSteps(envFillSteps(group, place, view, spec, own));
}

/** envFill in steps: a yield between its big pieces (the trees planted, the near map, the land, the grass...), the same work in the same order. */
function* envFillSteps(group, place, view, spec, own) {
  const arena = view.floor ?? PLACE_ARENAS[place];
  const sun = envSunWay(envKeyOf(own));
  group.userData.envMap?.dispose();
  group.userData.envMap?.envCover?.dispose();
  group.userData.envMap?.envSkyline?.dispose();
  group.traverse((object) => {
    object.geometry?.dispose();
    object.material?.dispose();
  });
  group.clear();
  group.userData.envOf = own;
  if (own.own) {
    // A place that draws itself: the sky, what falls and drifts over its own ground and under its own roofs, and
    // the sun through its openings.
    const height = own.height ?? (() => 0);
    const map = { value: envBuildNearMap({ place: own, height, sun, keepOut: [0, 0], floor: [arena.halfX, arena.halfZ], shadows: [], footprints: [] }) };
    map.cover = { value: map.value.envCover };
    const parts = { sky: envBuildSky(), particles: envBuildParticles(map, own.cover), beams: envBuildBeams(own.openings ?? [], sun) };
    group.add(parts.sky, parts.particles, parts.beams);
    group.userData.envParts = parts;
    group.userData.envHeight = height;
    group.userData.envMap = map.value;
    group.userData.envCrowns = [0, 1];
    return;
  }
  // The level ground: the scenery's own, and never less than the floor fought on (a battle's is wider than the place's).
  const keepOut = [Math.max(spec.keepOut[0], arena.halfX + 2), Math.max(spec.keepOut[1], arena.halfZ + 2)];
  // (The fought ground on the physics's own field, lie.js: the same triangles the fighters stand on.)
  const height = envHeightField(own.terrain, keepOut, envLieOf(place, arena));
  const footprints = envFootprints(view.places[place]);
  yield;
  const trees = envPlantTrees({ place: own, height, sun, keepOut, footprints });
  // A battle's wood edges (its works' 'wood' walls), drawn in the place's own trees (worksview.js leaves them to the open air).
  trees.push(...envPlantWoodEdges({ place: own, walls: (worksOf(arena)?.walls ?? []).filter((wall) => wall.kind === 'wood'), height, sun }));
  const rocks = envPlantRocks({ place: own, height, sun, keepOut, footprints });
  yield;
  const map = { value: envBuildNearMap({ place: own, height, sun, keepOut, floor: [arena.halfX, arena.halfZ], shadows: envTreeShadows(trees, sun).concat(envRockShadows(rocks, sun)), footprints }) };
  map.cover = { value: map.value.envCover };
  map.value.envSkyline = envBuildSkyline(trees, footprints);
  map.skyline = { value: map.value.envSkyline };
  yield;
  // (Built in the order the object's keys always gave them, a step each.)
  const parts = { sky: envBuildSky() };
  parts.terrain = envBuildTerrain({ place: own, height, sun, map });
  yield;
  parts.grass = envBuildGrass({ place: own, map });
  yield;
  parts.trees = envBuildTrees({ place: own, trees });
  yield;
  parts.rocks = envBuildRocks({ place: own, rocks, height });
  parts.particles = envBuildParticles(map, own.cover);
  parts.beams = envBuildBeams(own.openings ?? [], sun);
  group.add(parts.sky, parts.terrain, parts.grass, parts.trees, parts.rocks, parts.particles, parts.beams);
  // The land, the blades, the trees and the stones are made for this place and this day alone (made again, never read back:
  // the quality tiers draw a share by count, the land's height is a function), so they are packed for the card and let go
  // on the page once sent (meshpack.js): the field's open air was some 20 MB of arrays held twice.
  for (const part of [parts.terrain, parts.grass, parts.trees, parts.rocks]) part.traverse((object) => object.geometry && packForCard(object.geometry));
  group.userData.envParts = parts;
  group.userData.envHeight = height;
  // (The land the camera is kept above: render.js groundHeightAt reads a place's child that carries `heightAt`.)
  group.userData.heightAt = height;
  group.userData.envMap = map.value;
  // Where the near crowns begin and where a point is over most of them (m over the ground): between the two the
  // near map stops telling what shades the air (air.js envSunward). A quarter of them begin below the first.
  const near = trees.filter((tree) => tree.height > 4 && Math.abs(tree.x) < ENV.terrain.mapHalf && Math.abs(tree.z) < ENV.terrain.mapHalf);
  const part = (share, of) => (near.length ? near.map(of).sort((a, b) => a - b)[Math.floor(share * (near.length - 1))] : 0);
  group.userData.envCrowns = [part(0.25, (tree) => tree.height * (envTreeCrown(tree).at - envTreeCrown(tree).tall)), 1 + part(0.5, (tree) => tree.height * (envTreeCrown(tree).at + envTreeCrown(tree).tall))];
}

/** Draw the tier in force: what share of the blades, the leaf cards and the drift, and whether clouds shade the land. */
function envApplyTier(state) {
  const quality = ENV.quality[envChosen.tier];
  const parts = state.group.userData.envParts;
  // (A land that is mostly bare draws a share of the blades, config.js `grass.share`: most of a desert's would stand
  // at no height on bare ground and still be worked through.)
  const sward = state.own.grass?.share ?? 1;
  // (And by the picture's rows, envSetDetail: a small picture has fewer pixels for the same sward, so fewer, wider blades cover it alike.)
  const rows = envChosen.reach ?? 1;
  if (parts.grass) envGrassQuality(parts.grass, quality.grass * sward * rows, quality.far * sward * rows);
  if (parts.trees) envTreesQuality(parts.trees, quality.cards);
  envParticlesSet(parts.particles, state.own.drift, state.weather, quality.particles);
  envAirToUniforms(state.air, state.weather, quality, state.own);
  // Shade in the air: the place's near map for what asks it, and whether each sight line is walked (envUpdate
  // gives the frame its one share where they are not).
  const u = envUniforms();
  const [from, to] = state.group.userData.envCrowns;
  u.uEnvMap.value = state.group.userData.envMap;
  u.uEnvCover.value = state.group.userData.envMap.envCover;
  u.uEnvShade.value.set(ENV.air.shadeBeam, from, to, quality.airShade ? -1 : state.airShare ?? 1);
}

/** Take the scene over for the place: the light, the haze, the far plane, the wind, the weather's share of everything. */
export function envApply({ place, view, spec, group }) {
  const weather = envWeatherOf(view, place);
  const own = envPlaceIn(place, weather);
  envPressForget();
  // (A place described again since this was made, by envRegisterPlace, is made again; so is one whose day has
  // changed with the weather: the sun's place is in the shadows laid on its land.)
  if (group.userData.envOf !== own) envFill(group, place, view, spec, own);
  // What the place has built beyond its floor and marked to stand on the land (`userData.onLand`: a hamlet, a
  // vineyard's rows, a baggage train) is set down on it; back at the height it was built at when the place is left.
  if (!own.own) envSettle(view.places[place], group.userData.envHeight);
  const air = envAirState(own, weather);
  const lights = view.lights;
  const st = view.lookState?.['probe-lite'];

  // The frame ends as a camera's does (post.js), here only (looks.js resets the renderer when the place is lit again).
  const tone = envToneOf(air, weather, own);
  envInstallTone();
  envInstallShadow();
  setRenderer(view, { toneMapping: THREE.CustomToneMapping });
  view.drawOver = envDraw;
  // The faces' fill, for this light (config.js faceFill): the place's own comes back when it is left.
  const fill = view.env?.on ? view.env.fill : PHOTO_FACES.fill;
  setPhotoFill(ENV.tone.faceFill, view.scene);

  // One sky: the look's dome and the painted ones stand down, and the fighters' ambient light is this sky's.
  if (st?.dome) st.dome.visible = false;
  hidePaintedSky(view);
  if (st?.probe) view.scene.remove(st.probe);
  const probe = view.env?.probe ?? new THREE.LightProbe();
  probeLiteProject(probe.sh, (x, y, z, out) => envSkyAt(air, x, y, z, out));
  // (Among walls the floor sees less than all of it, and so does who stands there: the share the meter is told
  // of, config.js `meter.sky`. With the whole sky on them and the camera opened for three quarters of it, skin
  // in the valley's clearing stood a third of a stop over the land round it and washed out.)
  probe.intensity = own.meter?.sky ?? 1;
  view.scene.add(probe);
  // What metal mirrors: this sky over the horizon and this land under it (envSteelSky), where it had mirrored a
  // painted studio sky, white overhead and grey underfoot, that took no account of the place, its cloud, its
  // ground or the camera's exposure; the shared map goes back when the place is left.
  envSteelSwap(view, air, own.meter?.sky ?? 1, view.envSteelShare ?? 1);

  // The sun on the fighters and what stands on the floor: the colour the land is lit with, cut by what the hills
  // take of it at the floor's middle (and, each frame, by the cloud over it: envUpdate). A place that draws itself
  // may name the point instead (config.js `litAt`): its ground's heights hold what it has built (a rampart's body),
  // whose shadow its own shadows already lay, and at a wall's foot those would put the whole place in shade.
  const peak = Math.max(air.sunColour[0], air.sunColour[1], air.sunColour[2], 1e-3);
  lights.sun.visible = true;
  lights.sun.color.setRGB(air.sunColour[0] / peak, air.sunColour[1] / peak, air.sunColour[2] / peak);
  const sunPower = peak * envSunPast(group.userData.envHeight, air.sun, ...(own.litAt ?? [0, 1, 0]));
  lights.sun.intensity = sunPower;
  if (own.own) {
    // A place that draws itself keeps the shadow box where it put it (or has it carried: envUpdate); the sun
    // stands the description's way from whatever it is aimed at.
    const target = lights.sun.target.position;
    const stand = lights.sun.position.distanceTo(target) || 14;
    lights.sun.position.set(air.sun[0], air.sun[1], air.sun[2]).multiplyScalar(stand).add(target);
  } else {
    lights.sun.position.set(air.sun[0], air.sun[1], air.sun[2]).multiplyScalar(14);
    lights.sun.target.position.set(0, 0, 0);
  }
  // The sun's shadow as the look made it, to hand back: its edge (envUpdate sets the sun's width each frame) and its box.
  const shadow = lights.sun.shadow;
  const radius = view.env?.on ? view.env.radius : shadow.radius;
  const box = view.env?.on ? view.env.box : ['left', 'right', 'top', 'bottom', 'near', 'far'].map((side) => shadow.camera[side]);

  // What stands in the place (the men, what they carry and drop) takes the haze as the land does (air.js envDressStanding,
  // in envUpdate's sweep); what the open air cannot dress (a line, a sprite, a shader of its own that reads the
  // renderer's fog, a glow in the display's measure) is hazed by the renderer's fog: exponential-squared is the one it
  // has, set to agree with the haze at ENV.air.fogMatch m, about the far side of a floor.
  const horizon = new THREE.Color(air.horizon[0], air.horizon[1], air.horizon[2]);
  view.scene.background = horizon;
  view.scene.fog = new THREE.FogExp2(horizon.getHex(), Math.sqrt(air.extinction / ENV.air.fogMatch));
  // (A place that draws itself knows how far it reaches; the sky needs no far plane: it is drawn at the camera.)
  if (!own.own || own.far) {
    view.cameraFar = own.far ?? ENV.terrain.reach * 1.25;
    view.camera.far = view.cameraFar;
    view.camera.updateProjectionMatrix();
  }

  // One wind for everything: the place's (or the level's), as the weather drives it, put in force for the cloth
  // and the flames too (wind.js setWindOver), its gusts the same field the grass shows (envGustAt).
  setWindOver(null);
  const reach = own.wind ? Math.hypot(...own.wind.toward) || 1 : 1;
  const base = own.wind ? { x: own.wind.toward[0] / reach, z: own.wind.toward[1] / reach, speed: own.wind.speed, gust: own.wind.gust } : placeWind(place, view.weatherBrought ? view.weather : null);
  const wind = { x: base.x, z: base.z, speed: base.speed * weather.wind, gust: Math.min(1, base.gust + weather.gust) };
  wind.swell = (time) => envGustAt(wind, time, 0, 0);
  setWindOver(place, wind);
  view.clothWindBase = null;
  view.windBase = null;

  // (The ground stays as wet as it was through a change of light or tier under the same weather.)
  const wet = view.env?.place === place && view.env.weather.name === weather.name ? view.env.wet : undefined;
  view.env = { on: true, place, own, group, air, weather, wind, probe, sunPower, tone, shafts: 0, radius, box, fill, wet, falling: 0, time: undefined };
  envUniforms().uEnvOn.value = 1;
  if (!envChosen.started) {
    // A phone or a tablet starts a tier down; the controller raises it if the frames allow. (Where the page has told
    // the device's class, envSetDevice, it has started already, on the class's tier.)
    envChosen.started = true;
    if (typeof matchMedia === 'function' && matchMedia('(pointer: coarse)').matches) envChosen.tier = ENV.adapt.touchStart;
  }
  envApplyTier(view.env);
  envUpdate(view, null);
}

/** Hand the scene back: called before any scenery is applied; the light rig, fog and renderer are reset by the place's own lighting. */
export function envLeave(view) {
  if (!view.env?.on) return;
  view.env.on = false;
  view.drawOver = null;
  if (view.envSteelOurs) {
    // (Where the look has been put back already (looks.js resetForLook, before the next place's scenery) it has
    // taken its own map back from every material; otherwise the map the open air found goes back.)
    if (view.steelEnv === view.envSteelOurs) replaceEnvironment(view, view.envSteelWas);
    view.envSteelOurs.dispose();
    view.envSteelOurs = null;
  }
  FIGURE_SHADE.value[0] = 0;
  FIGURE_SHADE.value[1] = 1;
  FIGURE_SHADE.value[3] = 0;
  if (view.envSunFiner) view.envSunFiner.visible = false;
  envPressForget();
  envUniforms().uEnvOn.value = 0;
  envUniforms().uEnvExposure.value = 1;
  envUniforms().uEnvPlaceSun.value = null;
  envUniforms().uEnvPlaceSunOn.value.x = 0;
  const shadow = view.lights.sun.shadow;
  shadow.radius = view.env.radius;
  ['left', 'right', 'top', 'bottom', 'near', 'far'].forEach((side, at) => { shadow.camera[side] = view.env.box[at]; });
  shadow.camera.updateProjectionMatrix();
  if (view.places?.[view.env.place]) envSettle(view.places[view.env.place], null);
  setPhotoFill(view.env.fill, view.scene);
  view.scene.remove(view.env.probe);
  setWindOver(null);
  view.clothWindBase = null;
  view.windBase = null;
}

/**
 * The map metal mirrors under an air state (an equirectangular picture made into the renderer's prefiltered
 * environment, as steelEnvironment in wardrobe.js makes the painted one): the sky the place's light probe is
 * made of (air.js envSkyAt) over the horizon, its broken cloud laid in by the share of the sky it covers (a
 * rough plate's reflection is spread over tens of degrees: the cloud's mean, not its masses), and the land
 * under the horizon, lit as the land is and as dark as its ground. `open`: the share of the sky the floor sees
 * (a place's meter.sky); what hides the rest (crowns, walls) stands round the floor, low, as dark as the land. `share`: what the cloud
 * leaves of the sun on the land round the fight. ENV.steel says the size.
 */
function envSteelSwap(view, air, open, share) {
  const steel = envSteelSky(view.renderer, air, open, share);
  if (!view.envSteelOurs) view.envSteelWas = view.steelEnv;
  const before = view.envSteelOurs;
  replaceEnvironment(view, steel);
  before?.dispose();
  view.envSteelOurs = steel;
  view.envSteelShare = share;
}

/**
 * Whether the place is to be pictured again for what metal mirrors (ENV.mirror), and the picture taken if so: at
 * the first frames after it is lit, when the cloud's shade over the fight has changed by ENV.steel.again, and when
 * the fight has moved on. Until the first is taken, and on a device that cannot hold light in a target, metal
 * mirrors the worked sky and land of envSteelSky.
 */
function envSteelDue(view, state, cloudOnFight) {
  const tune = ENV.mirror;
  state.mirrorFrames = (state.mirrorFrames ?? 0) + 1;
  if (!envPostAble(view.renderer)) {
    if (Math.abs(cloudOnFight - (view.envSteelShare ?? cloudOnFight)) > ENV.steel.again) envSteelSwap(view, state.air, state.own.meter?.sky ?? 1, cloudOnFight);
    return;
  }
  const at = view.orbit?.target ?? view.camera.position;
  const now = performance.now() / 1000;
  const first = tune.first.includes(state.mirrorFrames);
  const shot = state.mirrorShot;
  const rested = shot && now - shot.when > tune.rest && state.mirrorFrames > tune.first[tune.first.length - 1];
  const moved = rested && Math.hypot(at.x - shot.x, at.z - shot.z) > tune.moved;
  const shaded = rested && Math.abs(cloudOnFight - shot.share) > ENV.steel.again;
  if (!first && !moved && !shaded) return;
  const y = state.group.userData.envHeight(at.x, at.z) + tune.eye;
  envSteelShot(view, at.x, Math.max(y, at.y - 0.5), at.z);
  state.mirrorShot = { x: at.x, z: at.z, share: cloudOnFight, when: now };
  view.envSteelShare = cloudOnFight;
}

/**
 * Picture the place from (x, y, z) (looks/kit.js shootSurroundings), in the light the frame is drawn in before the
 * camera's curve and without the sun's disc, and give it to metal as what it mirrors.
 */
function envSteelShot(view, x, y, z) {
  const renderer = view.renderer;
  const side = ENV.mirror.side[envChosen.tier] ?? ENV.mirror.side.low;
  const exposure = renderer.toneMappingExposure;
  const u = envUniforms();
  // (Under 0 the frame's curve passes light on as it is: air.js envInstallTone.)
  renderer.toneMappingExposure = -1;
  u.uEnvMirrorShot.value = 1;
  const steel = shootSurroundings(view, x, y, z, side);
  u.uEnvMirrorShot.value = 0;
  renderer.toneMappingExposure = exposure;
  if (!view.envSteelOurs) view.envSteelWas = view.steelEnv;
  const before = view.envSteelOurs;
  replaceEnvironment(view, steel);
  before?.dispose();
  view.envSteelOurs = steel;
}

function envSteelSky(renderer, air, open, share) {
  const [width, height] = ENV.steel.size;
  const half = new Uint16Array(width * height * 4);
  const colour = [0, 0, 0];
  const ground = [0, 0, 0];
  const cloud = [0, 1, 2].map((channel) => air.cloudDark[channel] * (1 - ENV.steel.cloudLit) + air.cloudLit[channel] * ENV.steel.cloudLit);
  const covered = air.cover * (1 - air.lid);
  const edge = Math.sqrt(Math.max(0, 1 - open));
  // (The land is lit by the sky and by what the cloud leaves of the sun: `share`, the cloud over the fight.)
  const landLit = [0, 1, 2].map((channel) => {
    const whole = air.skyLight[channel] + air.sunColour[channel] * air.sun[1];
    return whole > 1e-6 ? (air.skyLight[channel] + air.sunColour[channel] * air.sun[1] * share) / whole : 1;
  });
  for (let row = 0; row < height; row += 1) {
    // (three's equirectangular reflection: v = asin(y) / pi + 1/2, u = atan(z, x) / (2 pi) + 1/2.)
    const y = Math.sin(((row + 0.5) / height - 0.5) * Math.PI);
    const level = Math.sqrt(1 - y * y);
    for (let column = 0; column < width; column += 1) {
      const turn = ((column + 0.5) / width - 0.5) * 2 * Math.PI;
      const x = Math.cos(turn) * level;
      const z = Math.sin(turn) * level;
      envSkyAt(air, x, y, z, colour);
      if (y < 0) {
        const down = Math.min(1, -y * 3);
        for (let channel = 0; channel < 3; channel += 1) colour[channel] *= 1 + (landLit[channel] - 1) * down;
      }
      if (y > 0) {
        // (What hides the sky stands round the floor, low: a ring of crowns or walls up to the height that leaves
        // `open` of the sky's light on a level card, sin^2 of its edge's elevation = 1 - open, over which the sky
        // is clear: so metal turned to the side mirrors the wood or the wall, and turned up, the sky.)
        const seen = envEase(edge - 0.05, edge + 0.05, y);
        envSkyAt(air, x, -1, z, ground);
        for (let channel = 0; channel < 3; channel += 1) ground[channel] *= landLit[channel];
        for (let channel = 0; channel < 3; channel += 1) {
          const sky = colour[channel] + (cloud[channel] - colour[channel]) * covered;
          colour[channel] = ground[channel] + (sky - ground[channel]) * seen;
        }
      }
      const at = (row * width + column) * 4;
      for (let channel = 0; channel < 3; channel += 1) half[at + channel] = THREE.DataUtils.toHalfFloat(colour[channel]);
      half[at + 3] = THREE.DataUtils.toHalfFloat(1);
    }
  }
  const texture = new THREE.DataTexture(half, width, height, THREE.RGBAFormat, THREE.HalfFloatType);
  texture.mapping = THREE.EquirectangularReflectionMapping;
  texture.magFilter = texture.minFilter = THREE.LinearFilter;
  texture.needsUpdate = true;
  // (The renderer's own generator, kept: looks/kit.js prefilterFor.)
  const target = prefilterFor(renderer).fromEquirectangular(texture);
  texture.dispose();
  return target.texture;
}

/** The view's frame (looks.js drawFrame asks): through the camera's last passes where the tier has them and the device can. */
function envDraw(view) {
  const state = view.env;
  if (!state?.on) return false;
  const level = ENV.quality[envChosen.tier].post;
  envUniforms().uEnvExposure.value = envMeter(state.tone, state.air, envLookWay.x, envLookWay.z);
  if (level > 0 && envPostDraw(view, state.tone, level, state.shafts, state.airWalk === 'frame')) return true;
  // (Without the last pass the weather's grade rides on the exposure: air.js envToneExposure.)
  view.renderer.toneMappingExposure = envToneExposure(state.tone.exposure, state.weather);
  return false;
}

/** The gust pattern at a point of the ground and a moment (air.js envGust, on the processor): the local speed over the mean. */
function envGustAt(wind, time, x, z) {
  const tune = ENV.wind;
  const px = x - wind.x * wind.speed * time;
  const pz = z - wind.z * wind.speed * time;
  const along = px * wind.x + pz * wind.z;
  const across = (-px * wind.z + pz * wind.x) / tune.across;
  const front = envNoiseAt(along / (tune.long * 16), across / (tune.long * 16), 0);
  const paw = envNoiseAt(along / (tune.short * 16) + 0.31, across / (tune.short * 16) + 0.67, 1);
  return Math.max(0, 1 + tune.depth * wind.gust * ((front * 0.65 + paw * 0.35) - 0.5) * 2);
}

/** The cloud sheet's broad masses (air.js envCloudBroad, on the processor). */
function envCloudBroadAt(sheetX, sheetZ) {
  const fields = envNoiseAt((0.8 * sheetX - 0.6 * sheetZ) * 0.0291 + 0.21, (0.6 * sheetX + 0.8 * sheetZ) * 0.0291 + 0.63, 0);
  return envNoiseAt(sheetX * 0.125, sheetZ * 0.125, 2) + (fields - 0.5) * ENV.clouds.fields;
}

/**
 * How far inside the cloud a sheet point is (air.js envCloudDepth, on the processor): below 0 a gap. Without
 * `grain` the broad masses alone, the fine grain at its mean (what shades a whole floor at once).
 */
function envCloudDepthAt(air, sheetX, sheetZ, grain = false) {
  const broad = envCloudBroadAt(sheetX, sheetZ);
  const fine = grain ? 0.5 + (envNoiseAt(sheetX * 0.53 + 0.37 + broad * 0.12, sheetZ * 0.53 + 0.11 + broad * 0.12, 3) - 0.5) * (air.form[0] / 0.32) : 0.5;
  return broad * 0.68 + fine * 0.32 - (0.74 + (0.26 - 0.74) * air.cover);
}

const envEase = (from, to, value) => {
  const t = Math.min(1, Math.max(0, (value - from) / (to - from)));
  return t * t * (3 - 2 * t);
};

/** How much of the sun the clouds leave at a point (the floor's middle if none is given; air.js envSunShare, on the processor). */
function envCloudShareAt(air, travelX, travelZ, strength, x = 0, y = 0, z = 0) {
  if (strength <= 0) return 1;
  const slant = (ENV.clouds.height - y) / Math.max(air.sun[1], 0.12);
  return 1 - strength * envEase(-0.12, 0.16, envCloudDepthAt(air, (x + air.sun[0] * slant) / ENV.clouds.scale - travelX, (z + air.sun[2] * slant) / ENV.clouds.scale - travelZ));
}

/**
 * The share of the sun on the air before the camera (air.js envAirShare, on the processor): the mean along the
 * first ENV.tone.view m of the way it looks, each stretch by the light it sends the eye. The meter counts the
 * air's light by it, the renderer's fog is coloured by it, and below the high tier it is the whole frame's share.
 */
function envAirShareAt(state, eye, look, travelX, travelZ, strength, extinction) {
  const { mapHalf } = ENV.terrain;
  const air = state.air;
  const cover = state.group.userData.envMap.envCover.image;
  const height = state.group.userData.envHeight;
  const [from, to] = state.group.userData.envCrowns;
  const flat = Math.hypot(air.sun[0], air.sun[2]) || 1;
  const lean = Math.min(ENV.shadow.slantMost, flat / Math.max(air.sun[1], 1e-3)) / flat;
  const depth = extinction * ENV.tone.view;
  const gone = 1 - Math.exp(-depth);
  const steps = ENV.air.shadeSteps[0];
  let sum = 0;
  for (let step = 0; step < steps; step += 1) {
    const u = (step + 0.5) / steps;
    const along = (depth > 1e-3 ? -Math.log(1 - u * gone) / depth : u) * ENV.tone.view;
    const x = eye.x + look.x * along;
    const z = eye.z + look.z * along;
    // (The cloud over a point drawn toward the eye by the share of the light the haze has thrown wide: air.js envAirSunOver.)
    const back = air.strewn ?? 0;
    let share = envCloudShareAt(air, travelX, travelZ, strength, x + (eye.x - x) * back, eye.y + look.y * along * (1 - back), z + (eye.z - z) * back);
    if (Math.abs(x) < mapHalf * 0.98 && Math.abs(z) < mapHalf * 0.98) {
      const above = Math.max(0, eye.y + look.y * along - height(x, z));
      const column = Math.min(cover.width - 1, Math.max(0, Math.floor(((x - air.sun[0] * lean * above) / (2 * mapHalf) + 0.5) * cover.width)));
      const row = Math.min(cover.height - 1, Math.max(0, Math.floor(((z - air.sun[2] * lean * above) / (2 * mapHalf) + 0.5) * cover.height)));
      const at = (row * cover.width + column) * 4;
      const deep = cover.data[at + 1] / 255;
      const past = (1 - Math.min(deep * 2.5, 1) * envEase(0.3, 0.72, 0.5 + (deep - 0.5) * 0.62)) * (cover.data[at + 2] / 255);
      share *= past + (1 - past) * envEase(from, to, above);
    }
    sum += share;
  }
  return sum / steps;
}

/**
 * Carry the sun's shadow box with the camera (a description's `shadowBox`): `half` m each way round the ground
 * ahead of the camera, `depth` m from the sun's stand to it, moved a whole texel at a time along the light's own
 * right and up so a shadow's edge does not crawl as the camera moves.
 */
function envCarryShadow(view, state, box) {
  const sun = view.lights.sun;
  const camera = sun.shadow.camera;
  const [sx, sy, sz] = state.air.sun;
  // (A finer map at the top tier where the place asks: the look's own, 1024, is 8 cm a texel over a box of 84 m.)
  if (box.size) {
    state.shadowSizeWas ??= sun.shadow.mapSize.x;
    setShadowMapSize(sun, envChosen.tier === 'high' ? box.size : Math.min(box.size, state.shadowSizeWas));
  }
  if (camera.right !== box.half || camera.far !== box.depth * 1.5) {
    camera.left = camera.bottom = -box.half;
    camera.right = camera.top = box.half;
    camera.near = box.depth * 0.5;
    camera.far = box.depth * 1.5;
    camera.updateProjectionMatrix();
  }
  const eye = view.camera.position;
  const fx = eye.x + envLookWay.x * box.half * 0.6;
  const fz = eye.z + envLookWay.z * box.half * 0.6;
  const fy = state.group.userData.envHeight(fx, fz);
  // The light's right (level, across the sun's way) and up, as the shadow camera has them.
  const level = Math.hypot(sx, sz) || 1;
  const rx = sz / level;
  const rz = -sx / level;
  const ux = sy * rz;
  const uy = sz * rx - sx * rz;
  const uz = -sy * rx;
  const texel = (2 * box.half) / sun.shadow.mapSize.x;
  const right = fx * rx + fz * rz;
  const up = fx * ux + fy * uy + fz * uz;
  const dr = Math.round(right / texel) * texel - right;
  const du = Math.round(up / texel) * texel - up;
  sun.target.position.set(fx + rx * dr + ux * du, fy + uy * du, fz + rz * dr + uz * du);
  // (And a whole step at a time along the sun's way, so the still shadows drawn once go on fitting it: shadowcache.js.)
  shadowCacheAlong(sun.target.position, state.air.sun);
  sun.position.set(sx, sy, sz).multiplyScalar(box.depth).add(sun.target.position);
  sun.target.updateMatrixWorld();
}

/**
 * The finer map of the sun's shadow (a description's `shadowNear`: { half, size }; terrain.js envInstallFinerShadow):
 * a light of no colour standing where the sun stands, its box `half` m each way round what the camera looks at
 * (the fight; the ground ahead of the camera where it has no such point) and as deep as the sun's own, moved a whole
 * texel at a time. `size` texels a side: at 8 m and 1024 a texel is 16 mm, where the wide map's is 3 to 7 cm. Its edge is the sun's width in its own texels, and it
 * needs next to no bias: the ground is not in a shadow map (only faces turned from the light are drawn into one),
 * so the wide map's 9 cm, which lifted every shadow off the foot that cast it, is here a texel and a half.
 * `near` null: the light is put out and the sun keeps its one map.
 */
function envCarryFiner(view, state, near) {
  let light = view.envSunFiner;
  if (!near) {
    if (light) light.visible = false;
    return;
  }
  const sun = view.lights.sun;
  if (!light) {
    light = view.envSunFiner = new THREE.DirectionalLight(0x000000, 0);
    light.name = 'sun-finer';
    light.castShadow = true;
    // (After the sun in the scene, so after it among the lights that cast: the chunk reads "the light before it".)
    view.scene.add(light, light.target);
    // What casts only where the finer map is read is left out of the wide one (shadowcache.js shadowLiveRender).
    view.shadowSkip = (shadowLight) => envFinerSkip(view, shadowLight);
  }
  light.visible = true;
  // (Its side by the tier, ENV.quality `shadowNear`: a share of the place's own.)
  const size = Math.max(256, Math.round(near.size * (ENV.quality[envChosen.tier].shadowNear ?? 1)));
  if (light.shadow.mapSize.x !== size) setShadowMapSize(light, size);
  const camera = light.shadow.camera;
  const wide = sun.shadow.camera;
  if (camera.right !== near.half || camera.near !== wide.near || camera.far !== wide.far) {
    camera.left = camera.bottom = -near.half;
    camera.right = camera.top = near.half;
    camera.near = wide.near;
    camera.far = wide.far;
    camera.updateProjectionMatrix();
  }
  const [sx, sy, sz] = state.air.sun;
  const eye = view.camera.position;
  const at = view.orbit?.target;
  const fx = at ? at.x : eye.x + envLookWay.x * near.half * 0.6;
  const fz = at ? at.z : eye.z + envLookWay.z * near.half * 0.6;
  const fy = state.group.userData.envHeight(fx, fz);
  const level = Math.hypot(sx, sz) || 1;
  const rx = sz / level;
  const rz = -sx / level;
  const ux = sy * rz;
  const uy = sz * rx - sx * rz;
  const uz = -sy * rx;
  const texel = (2 * near.half) / size;
  const right = fx * rx + fz * rz;
  const up = fx * ux + fy * uy + fz * uz;
  const dr = Math.round(right / texel) * texel - right;
  const du = Math.round(up / texel) * texel - up;
  light.target.position.set(fx + rx * dr + ux * du, fy + uy * du, fz + rz * dr + uz * du);
  shadowCacheAlong(light.target.position, state.air.sun);
  light.position.set(sx, sy, sz).multiplyScalar(sun.position.distanceTo(sun.target.position)).add(light.target.position);
  light.target.updateMatrixWorld();
  const deep = camera.far - camera.near;
  light.shadow.bias = -(ENV.shadow.finerBias * texel) / deep;
  light.shadow.radius = -(deep * ENV.shadow.sunWidth * ENV.shadow.soften) / texel;
}

let envLookWay = null;

// (One list and one point, reused every frame.)
const envSkipped = [];
let envSkipAt = null;

/**
 * The casters to leave out of the sun's wide map this frame: inside the finer map's box (envCarryFiner) a point
 * takes its shadow from the finer map alone (terrain.js envInstallFinerShadow), so a caster whose whole bound
 * stands inside that part, less the wide map's reach (ENV.shadow.wideReach texels), is read from the wide map by no
 * point at all: what lies under it in the map's square is all inside too. A man fighting in the middle of the box
 * is drawn into the finer map only, not into both. The men (the view's `shadowMovers`, main.js) are looked at, each
 * first by his body's particles (one far off is passed over whole), then piece by piece: a piece whose bound three
 * does not keep true (a skin, an instanced mesh, one never culled) stays in. The air's own walk through the wide map
 * (a place's `sunMap`, air.js) loses the shade a man throws into the dust, a few centimetres of haze a few metres
 * long. Null where there is no finer map, or the light is not the sun.
 */
function envFinerSkip(view, light) {
  const finer = view.envSunFiner;
  if (light !== view.lights.sun || !finer?.visible || !finer.castShadow) return null;
  const movers = view.shadowMovers?.();
  envSkipped.length = 0;
  if (!movers?.length) return envSkipped;
  envSkipAt ??= new THREE.Vector3();
  finer.shadow.updateMatrices(finer);
  const into = finer.shadow.camera.matrixWorldInverse;
  const wide = light.shadow.camera;
  const reach = (ENV.shadow.wideReach * (wide.right - wide.left)) / light.shadow.mapSize.x;
  const inner = finer.shadow.camera.right * ENV.shadow.finerBlend[0] - reach;
  if (!(inner > 0)) return envSkipped;
  const at = envSkipAt;
  for (const man of movers) {
    const group = man.group;
    const x = man.fighter?.x;
    if (!group?.visible || !x?.length) continue;
    // One far from the part read is passed over whole (and so left as he is), judged by his first particle: no piece
    // of a man stands ENV.shadow.skipReach m from it but a long weapon's end, which would be kept in anyway.
    at.set(x[0], x[1], x[2]).applyMatrix4(into);
    if (Math.abs(at.x) > inner + ENV.shadow.skipReach || Math.abs(at.y) > inner + ENV.shadow.skipReach) continue;
    // (His skinned body by his particles' sphere, ENV.shadow.skinReach: wholly inside, it is left out whatever its bound says.)
    const bodyInside = envManInside(x, into, inner);
    group.traverseVisible((mesh) => {
      if (mesh.isSkinnedMesh && !mesh.userData.rigidBound && mesh.isMesh && mesh.castShadow && mesh.layers.mask === 1 && bodyInside) {
        envSkipped.push(mesh);
        return;
      }
      // (A merged mesh's bound is kept true each frame; the pieces it draws are drawn by it, not themselves: rigidmerge.js.)
      if (!mesh.isMesh || !mesh.castShadow || !mesh.frustumCulled || (mesh.isSkinnedMesh && !mesh.userData.rigidBound) || mesh.isInstancedMesh || mesh.layers.mask !== 1) return;
      const geometry = mesh.geometry;
      if (!geometry.boundingSphere) geometry.computeBoundingSphere();
      const sphere = geometry.boundingSphere;
      at.copy(sphere.center).applyMatrix4(mesh.matrixWorld).applyMatrix4(into);
      const radius = sphere.radius * mesh.matrixWorld.getMaxScaleOnAxis();
      if (Math.abs(at.x) + radius <= inner && Math.abs(at.y) + radius <= inner) envSkipped.push(mesh);
    });
  }
  return envSkipped;
}

/** Whether a man's particles (`x`), grown by ENV.shadow.skinReach, lie wholly inside `inner` of the finer map (`into`: its view). */
function envManInside(x, into, inner) {
  let cx = 0;
  let cy = 0;
  let cz = 0;
  const count = x.length / 3;
  for (let at = 0; at < x.length; at += 3) {
    cx += x[at];
    cy += x[at + 1];
    cz += x[at + 2];
  }
  cx /= count;
  cy /= count;
  cz /= count;
  let radius = 0;
  for (let at = 0; at < x.length; at += 3) radius = Math.max(radius, Math.hypot(x[at] - cx, x[at + 1] - cy, x[at + 2] - cz));
  radius += ENV.shadow.skinReach;
  const centre = (envManAt ??= new THREE.Vector3()).set(cx, cy, cz).applyMatrix4(into);
  return Math.abs(centre.x) + radius <= inner && Math.abs(centre.y) + radius <= inner;
}
let envManAt = null;

/**
 * Once a frame, before drawing: the time, how far the air and the clouds have travelled, and the cloud over the
 * fighters' sun; `lead` the body the pressed-ground record follows (the player; null: the one nearest the camera).
 */
export function envUpdate(view, world, lead = null) {
  const state = view.env;
  if (!state?.on || state.place !== view.place) return;
  const u = envUniforms();
  // The fight's own clock, so the air stands still when the fight does; with no fight on, the page's.
  const time = world ? world.time : performance.now() / 1000;
  const wind = state.wind;
  u.uEnvTime.value = time;
  u.uEnvWind.value.set(wind.x, wind.z, wind.speed, wind.gust);
  u.uEnvWindTravel.value.set(wind.x * wind.speed * time, wind.z * wind.speed * time);
  const aloft = (wind.speed * ENV.clouds.aloft * time) / ENV.clouds.scale;
  u.uEnvCloudTravel.value.set(wind.x * aloft, wind.z * aloft);
  const sway = wind.speed * envGustAt(wind, time, 0, 0) * ENV.shadow.dappleSway;
  u.uEnvShadeSway.value.set(wind.x * sway, wind.z * sway);
  envLookWay ??= new THREE.Vector3();
  view.camera.getWorldDirection(envLookWay);
  u.uEnvLook.value.set(envLookWay.x, envLookWay.z);
  // The cloud's shade on the fight, at the cloud's own strength. Where the tier draws the cloud's shadow over the
  // land (ENV.quality `cloudShadow`) each surface reads its own; where it does not, the sun on everything is cut by
  // the share over the fight, once a frame (the same shade read at one place: without it the low tier lit a place
  // under heavy cloud as if the sun were out, half again as bright as the tiers above).
  const cloudStrength = ENV.clouds.shadow * (1 - state.air.lid);
  const cloudOnFight = envCloudShareAt(state.air, wind.x * aloft, wind.z * aloft, cloudStrength);
  view.lights.sun.intensity = state.sunPower * cloudOnFight;
  const sunOnAll = ENV.quality[envChosen.tier].cloudShadow ? 1 : cloudOnFight;
  u.uEnvSunColour.value.set(state.air.sunColour[0] * sunOnAll, state.air.sunColour[1] * sunOnAll, state.air.sunColour[2] * sunOnAll);
  // The ground metal mirrors lies in the same cloud's shade: made again when that has moved on (ENV.steel.again).
  envSteelDue(view, state, cloudOnFight);
  const own = state.own;
  const parts = state.group.userData.envParts;
  const eye = view.camera.position;

  // A shower: what falls comes out of thick cloud only, so it comes and goes as the sheet crosses overhead (the
  // same sheet the sky shows and the land is shaded by), the air thickens in it, and the ground wets fast and
  // dries slowly behind it (config.js `fall.under`, ENV.terrain.wetIn).
  const fall = state.weather.fall;
  let falling = fall ? 1 : 0;
  let thick = 1;
  if (fall?.under) {
    const cloud = envCloudDepthAt(state.air, eye.x / ENV.clouds.scale - wind.x * aloft, eye.z / ENV.clouds.scale - wind.z * aloft, true);
    const share = envEase(fall.under[0], fall.under[1], cloud);
    falling = fall.least + (1 - fall.least) * share;
    thick = 1 + (state.air.visibility / fall.thick - 1) * share;
    envParticlesFalling(parts.particles, fall.kind, falling);
  }
  const wetTo = state.weather.wet * (fall?.under && falling < 0.3 ? ENV.terrain.dryTo : 1);
  const passed = Math.max(0, time - (state.time ?? time));
  state.time = time;
  state.wet = state.wet === undefined ? wetTo : state.wet + (wetTo - state.wet) * (1 - Math.exp(-passed / (wetTo > state.wet ? ENV.terrain.wetIn : ENV.terrain.dryOut)));
  state.falling = falling;
  u.uEnvWet.value.x = state.wet;
  u.uEnvFall.value = falling;
  const extinction = state.air.extinction * thick;
  u.uEnvHaze.value.set(extinction * state.air.hazeHue[0], extinction * state.air.hazeHue[1], extinction * state.air.hazeHue[2], u.uEnvHaze.value.w);
  u.uEnvRayleigh.value.w = extinction;
  view.scene.fog.density = Math.sqrt(extinction / ENV.air.fogMatch);
  // Shade in the air before the camera: the light of the fog on what the renderer hazes (envDressAll's leavings), the
  // meter's count of the air's light, and the frame's one share where sight lines are not walked.
  // (The cloud's own strength, not the tier's: a tier that draws no cloud shadow on the land still has the frame's
  // one share of shade in the air.)
  const airShare = envAirShareAt(state, eye, envLookWay, wind.x * aloft, wind.z * aloft, cloudStrength, extinction);
  state.airShare = state.tone.airShare = airShare;
  // (Where each line is walked: in the frame's own pass where it can be drawn through passes, which then takes
  // the shade's light off everything, the renderer's fog with the rest, post.js; else in the materials.)
  const tier = ENV.quality[envChosen.tier];
  state.airWalk = !tier.airShade ? 'none' : tier.post > 0 && envPostAble(view.renderer) ? 'frame' : 'lines';
  u.uEnvShade.value.w = state.airWalk === 'frame' ? 1 : state.airWalk === 'lines' ? -1 : airShare;
  u.uEnvAirShare.value = airShare;
  // A place's own sun map, where it has one drawn by now (a light's map is made at its first frame; `texture`
  // may be a function to ask each frame).
  const sunMap = state.own?.sunMap;
  const sunDrawn = sunMap ? (typeof sunMap.texture === 'function' ? sunMap.texture() : sunMap.texture) : null;
  u.uEnvPlaceSun.value = sunDrawn ?? null;
  if (sunDrawn) u.uEnvPlaceSunBy.value.copy(sunMap.matrix);
  u.uEnvPlaceSunOn.value.set(sunDrawn ? 1 : 0, sunMap?.bias ?? 0.002);
  const fogLight = state.airWalk === 'frame' ? 1 : 1 - ENV.air.shadeBeam * (1 - airShare);
  view.scene.fog.color.setRGB(state.air.horizon[0] * fogLight, state.air.horizon[1] * fogLight, state.air.horizon[2] * fogLight);
  // The shafts: the share of light the air scatters toward the eye over the depth of a view (what falls is part
  // of that air), of the sun there is.
  state.shafts = ENV.post.shafts * (state.weather.shafts ?? 1) * state.weather.sun * (1 - Math.exp(-extinction * ENV.post.shaftPath));

  // The sun's shadow: its box carried where the place asks, and its width in the edge (terrain.js
  // envInstallShadow): texels of blur per unit of the map's depth, of the box as it is now.
  if (own.shadowBox) envCarryShadow(view, state, own.shadowBox);
  // (Every place's, ENV.shadow.near, unless it says otherwise; none under a weather that leaves no shadow to draw.)
  envCarryFiner(view, state, state.weather.sun < ENV.shadow.nearSun ? null : own.shadowNear === undefined ? ENV.shadow.near : own.shadowNear);
  const shadow = view.lights.sun.shadow;
  shadow.radius = -((shadow.camera.far - shadow.camera.near) * ENV.shadow.sunWidth * ENV.shadow.soften) / ((shadow.camera.right - shadow.camera.left) / shadow.mapSize.x);
  // The figures take that shadow too (looks/kit.js FIGURE_SHADE), looked up a little off their surfaces; and they, and all
  // else that stands in the place, the haze (air.js envDressStanding: not the places, the one shown dressed as it was built).
  // Both in one sweep, so a body made since is given one program and not two a few frames apart. (Made before the frame is
  // drawn: a man added this frame is dressed before he is first drawn, and a place's first frame, envApply, sweeps too.)
  state.figureSweep = ((state.figureSweep ?? 0) + 1) % ENV.shadow.figure.every;
  if (state.figureSweep === 1 || view.scene.children.length !== state.figureCount) {
    envDressStanding(view);
    sweepFigureShade(view.scene);
  }
  state.figureCount = view.scene.children.length;
  FIGURE_SHADE.value[0] = 1;
  FIGURE_SHADE.value[1] = ENV.shadow.figure.mirror;
  FIGURE_SHADE.value[2] = (ENV.shadow.figure.off * (shadow.camera.right - shadow.camera.left)) / shadow.mapSize.x;
  // (The sun's maps each by their own texels: a finer map round the fight is not looked up the wide map's distance off.)
  FIGURE_SHADE.value[3] = ENV.shadow.figure.off;
  if (parts.beams) envBeamsLook(parts.beams, eye);
  // What stands on the ground, for the shade at its feet and the grass under them: the fighters nearest the camera.
  const bodies = u.uEnvBodies.value;
  const [foot, hips, chest, head] = ENV.shadow.bodies;
  let filled = 0;
  if (world?.fighters) {
    const near = world.fighters.filter((fighter) => fighter?.x?.length >= 45).map((fighter) => ({ x: fighter.x, far: Math.hypot(fighter.x[24] - eye.x, fighter.x[26] - eye.z) })).sort((a, b) => a.far - b.far);
    for (const { x } of near.slice(0, bodies.length / 5)) {
      // (body.js: the head is particle 0, the neck 1, the hips 8, the feet 13 and 14.)
      bodies[filled++].set(x[39], x[40], x[41], foot);
      bodies[filled++].set(x[42], x[43], x[44], foot);
      bodies[filled++].set(x[24], x[25], x[26], hips);
      bodies[filled++].set(x[3], x[4], x[5], chest);
      bodies[filled++].set(x[0], x[1], x[2], head);
    }
  }
  // Their middle and their reach: past `bodyReach` m from the farthest of them the shade is under a hundredth.
  const middle = u.uEnvBodiesAt.value.set(0, 0, 0, 0);
  for (let at = 0; at < filled; at += 1) middle.set(middle.x + bodies[at].x / filled, middle.y + bodies[at].y / filled, middle.z + bodies[at].z / filled, 0);
  for (let at = 0; at < filled; at += 1) middle.w = Math.max(middle.w, Math.hypot(bodies[at].x - middle.x, bodies[at].y - middle.y, bodies[at].z - middle.z) + ENV.shadow.bodyReach);
  for (; filled < bodies.length; filled += 1) bodies[filled].w = 0;
  // What the bodies near the lead press into the grass and the snow (press.js).
  envPressStep({ world, lead, eye, tier: envChosen.tier, snowing: fall?.kind === 'snow' ? falling : 0, renderer: view.renderer });
  envParticlesPixel(parts.particles, (view.camera.fov * Math.PI) / 180, view.renderer.domElement.height);
}

/** Put a weather on (a name in ENV_WEATHER), or with null go back to each place's own. Returns the name in force, or null. */
export function envSetWeather(view, name) {
  if (name !== null && !ENV_WEATHER[name]) {
    console.warn(`no weather ${name}; the weathers are ${Object.keys(ENV_WEATHER).join(', ')}`);
    return envChosen.weather;
  }
  envChosen.weather = name;
  if (view?.place) reapplyPlace(view);
  return name;
}

/** Every place as it was before this system (false), or drawn as open air where it has a description (true). */
export function envSetEnabled(view, on) {
  envChosen.enabled = !!on;
  if (view?.place) reapplyPlace(view);
  return envChosen.enabled;
}

/** What is in force, for the console and for tests: { on, place, weather, tier, weathers, wind }. */
export function envInfo(view) {
  const state = view?.env;
  return {
    enabled: envChosen.enabled,
    on: !!state?.on,
    place: state?.on ? state.place : null,
    weather: state?.on ? state.weather.name : envChosen.weather,
    forced: envChosen.weather,
    tier: envChosen.tier,
    weathers: Object.keys(ENV_WEATHER),
    wind: state?.on ? { x: state.wind.x, z: state.wind.z, speed: state.wind.speed, gust: state.wind.gust } : null,
    falling: state?.on ? state.falling : 0,
    wet: state?.on ? state.wet : 0,
  };
}

/** Set the tier (a name in ENV.quality) and draw it. */
export function envSetTier(view, tier) {
  if (!ENV.quality[tier] || tier === envChosen.tier) return envChosen.tier;
  envChosen.tier = tier;
  if (view?.env?.on) envApplyTier(view.env);
  return tier;
}

/**
 * The device's class (deviceclass.js: the tier it starts on, the best it is ever given): the open air starts there, and
 * envAdapt never raises it past the best. `view` null before any place is shown.
 */
export function envSetDevice(view, { start, best }) {
  envChosen.started = true;
  envChosen.best = best;
  Object.assign(envChosen, { smoothed: 0, slow: 0, fast: 0 });
  return envSetTier(view, start);
}

/**
 * The share of the tier's grass a small picture draws (deviceclass.js detailReach: the picture's rows over the rows the
 * reaches were written for, 1 on the high tier and on a desk's screen): the blades drawn are that share of the tier's, each
 * wider by one over its square root as a tier's own share is (grass.js envGrassQuality), so the ground is as covered and a
 * blade about as many pixels wide as on the big picture. The grass still runs through the fight; a phone's 585 rows draw
 * 0.54 of the low tier's blades, 130 thousand triangles where there were 240 thousand.
 */
export function envSetDetail(view, reach) {
  if (envChosen.reach === reach) return;
  envChosen.reach = reach;
  if (view?.env?.on) envApplyTier(view.env);
}

/**
 * Once a frame: keep the env's quality tier at what the device draws in time. `ms` the frame's interval, `mode` the
 * quality setting ('auto', or 'high' / 'low' pinning the tier). In auto the tier steps down after frames have run
 * long for ENV.adapt.slowSeconds and up again after they have run short for `fastSeconds`; a step up that had to
 * be taken back doubles the wait before the next.
 */
export function envAdapt(view, ms, mode) {
  if (!view.env?.on) return;
  const tune = ENV.adapt;
  if (mode === 'high' || mode === 'low') {
    envSetTier(view, mode);
    return;
  }
  // A stall (a tab switched away, a place being built) says nothing about the device.
  if (!(ms > 0) || ms > tune.stallMs) return;
  envChosen.smoothed = envChosen.smoothed ? envChosen.smoothed + (ms - envChosen.smoothed) * tune.smoothing : ms;
  const tiers = tune.tiers;
  const at = tiers.indexOf(envChosen.tier);
  const seconds = ms / 1000;
  envChosen.slow = envChosen.smoothed > tune.slowMs ? envChosen.slow + seconds : 0;
  envChosen.fast = envChosen.smoothed < tune.fastMs ? envChosen.fast + seconds : 0;
  if (envChosen.slow > tune.slowSeconds && at < tiers.length - 1) {
    // Stepping down soon after a step up: that step was too much, wait longer before trying it again.
    if (envChosen.wait > 0 && envChosen.sinceUp < tune.fastSeconds) envChosen.wait *= 2;
    envSetTier(view, tiers[at + 1]);
    envChosen.slow = 0;
    envChosen.fast = 0;
  } else if (envChosen.fast > Math.max(tune.fastSeconds, envChosen.wait) && at > Math.max(0, tiers.indexOf(envChosen.best ?? tiers[0]))) {
    envSetTier(view, tiers[at - 1]);
    envChosen.wait = Math.max(envChosen.wait, tune.fastSeconds);
    envChosen.sinceUp = 0;
    envChosen.slow = 0;
    envChosen.fast = 0;
  }
  envChosen.sinceUp += seconds;
}
