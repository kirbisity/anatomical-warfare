// Three.js view of the fight world. Reads the simulation; never writes to it.
// Each fighter is one skinned body over a rig that the physics skeleton
// drives, drawn in four layers: skin, muscle, bone and the physics itself.
// The skin is a soft shell: every vertex is a damped spring about its rest
// place, so a punch leaves a dent that springs back at the tissue's speed.

/* global THREE */
import { buildOyoroiBox, buildOyoroiHanging } from './oyoroi.js';
import { buildJoustKit } from './stechzeug.js';
import { bladeBloodCopy } from './weaponview.js';
import { P, PARTICLES } from './body.js';
import { buildBodyMesh } from './bodymesh.js';
import { dualQuaternionSkinning } from './dqskin.js';
import { CLOTH_SWAY, ClothSwing, swayCloth } from './clothsway.js';
import { hairStyleFor } from './haircustoms.js';
import { tuckHead } from './headtuck.js';
import { fitHeadgear } from './headfit.js';
import { BASE_BODY, NECK_JOIN } from './basebody.js';
import { buildLoftBody, runSteps, TOPS } from './loftbody.js';
import { BODY_STYLE_KEYS, DEFAULT_BODY_STYLE, buildSkinMesh, buildSkinMeshSteps, cachedSkinMesh, readySkinTextures, skinTextureKey, skinTexturesNow, skinTexturesSteps, storeSkinMesh, styleSpec } from './bodystyles.js';
import { bodyCheck } from './skinworker.js';
import { applySkinTextures, skinTextureCache, storeSkinTextures } from './skintex.js';
import { detailMaterial } from './skindetail.js';
import { DETAIL_ARMOUR, DETAIL_MAPS, clothCellOf, detailKindOf, metalClothCell, tileSize } from './detailmaps.js';
import { clothWearOf, wearCloth } from './clothwear.js';
import { armourDecorMaterial, armourDetailMaterial, clothAtlasTexture, clothDetailMaterial, preloadDetailMaps } from './detailtex.js';
import { lookSkinHex } from './skintones.js';
import { buildSkeleton } from './bones.js';
import { Dangle } from './dangle.js';
import { updateArmourWear } from './armourwearview.js';
import { FACTIONS, HEADGEAR, factionOf, glovedFists, headgearOptions, outfitOf } from './outfits.js';
import { WEAPONS } from './weapons.js';
import { applyScenery, applyScenerySteps } from './scenery.js';
import { orbitAboveGround } from './watchcam.js';
import { arenaColosseum, arenaForgetPainted, arenaPaintSteps } from './props/arena.js';
import { harbourPort } from './props/harbour.js';
import { subwayPuddleFilm, subwayStation } from './props/subway.js';
import { PLACE_ARENAS } from './props/arenasize.js';
import { AIR_NOW, CLOTH_WIND, swayGrass } from './clothwind.js';
import { HOSPITALLER_PLAN, hospitallerPlants, hospitallerWalls } from './props/hospitaller.js';
import { coastFarPlaneGuard, coastFort, coastGabions, coastHouses, coastNetRacks, coastPalms, coastPier, coastSampans, coastShip, coastShipMaterials } from './props/coast.js';
import { buildHarness, buildLionPelt, buildRomanKit, buildScaleShirt, netCord } from './arenaview.js';
import { ankleFit, footFit } from './footwear.js';
import { wristFit } from './handform.js';
import { handHold, updateHands } from './handview.js';
import { buildAirPack, buildBackBox, buildBackPrint, buildBanner, buildSigns, signsLocal, buildFootwear, buildHand, buildHeadgear, buildSwinging, dressFor, handKind, roleColors, steelEnvironment, steelMaterial, tattooColor, buildHeadProp } from './wardrobe.js';
import { buildHead, hairCurtain, hairCurtainSoft } from './face.js';
import { EXPRESSION_CHANNELS } from './faceexpr.js';
import { HELM_HEAD_BREADTH, HELM_SPAN } from './helmforms.js';
import { fighterSkin, photoFaceFor, skinScatter } from './photoface.js';
import { capsules, capsuleEnds, halfPoints, point, WORLD } from './physics.js';
import { BONE, BONES, bindPoints, boneFrames, coherentFrames, frameInto, frameMatrix, fromFrame, toFrame } from './rig.js';
import { bakePieces, clusterColors, coverLayers, CROWD_VIEW, crowdBatch, crowdKey, crowdShapeKey, frameAt, HEAD_VARIANT, keptOf, looseKitBatched, looseKitCasts, onlyVariant, simplifyTemplate, stretchedInverses, topologyOf, withoutVariant } from './crowdview.js';
import { chooseDraw, crowdLod, pastLimit } from './crowdlod.js';
import { batchMan, beginCrowdBodies, CROWD_BATCH, disposeCrowdBodies, pieceLookKey, unbatchMan, warmCrowdBody } from './crowdbatch.js';
import { geometryArrays, materialTextures, textureBytes } from './memstats.js';
import { MESH_PACK, packedColours, packedNormals, packedWeights, unpackedComponent } from './meshpack.js';
import { tkTier } from './townkit/place.js';
import { SoftShell } from './soft.js';
import { FatSlosh } from './fatslosh.js';
import { buildRobotBody } from './robotview.js';
import { buildExoFrame } from './exoview.js';
import { disposeMaterialTextures, disposeObject, doubleSided, outlineFor, surface, unskinnedCopy } from './toon.js';
import { townSquare } from './props/town.js';
import { JIANGNAN_PLAN, jiangnanTown } from './props/jiangnan.js';
import { cajamarcaTown } from './props/cajamarca.js';
import { EDO_LAMP, edoMansion } from './props/edomansion.js';
import { CAMERA_NEAR } from './depthrange.js';
import { applyLook, captureViewDefaults, drawFrame, resetForLook, resizeLook } from './looks.js';
import { breathBegin, breathEnd } from './motionblurview.js';
import { prepareScenery, updateSceneryLod } from './scenerylod.js';
import { ruralFieldRail, ruralMeadowProps, ruralSengokuCamps } from './props/rural.js';
import { plainsCamelTrain, plainsRidge, plainsWagonCamp } from './props/plains.js';
import { buildPearlRiver } from './props/pearlriver.js';
import { buildStormPlace, stormRelease } from './levelmode/storm.js';
import { showWorks, updateWorksView } from './worksview.js';
import { worksOf } from './physics/fieldworks.js';
import { buildCanalTown, CANAL_TOWN_LIGHT } from './places/canaltown.js';
import { PLACE_ENV } from './env/config.js';
import { envDress, envDressAll } from './env/air.js';
import { envFbm, envValueNoise } from './env/noise.js';
import { wetDress, wetWarm } from './wetview.js';
import { markDamage } from './markview.js';
import { canPrimeShaders, openShaderPrime } from './shaderprime.js';
import { sweepFigureShade } from './looks/kit.js';
import { COLOSSEUM } from './props/arenasize.js';
import { buildPyongyang, buildPyongyangTown, PYONGYANG_LIGHT } from './places/pyongyang.js';
// (The kit's door to the open air: townkit/air.js puts env/'s registration where the kit's places find it.)
import './townkit/air.js';
import { installShadowCache } from './shadowcache.js';
import { installStillSkeletons } from './submitcost.js';
import { softSwingOf } from './drawnstate.js';
import { rigidForget, rigidMergeWanted, rigidMeshesOf, rigidNextFrame, rigidShow } from './rigidmerge.js';

const LAYERS = ['skin', 'muscle', 'bone', 'physics'];
const CORNER_COLORS = { red: 0xc8262c, blue: 0x2457c5 };
// Skin tones, lightest to deepest. Light tan is a warm, yellow-leaning
// light skin: a shade under light, nowhere near medium.
// porcelain: a pale, cold-toned complexion (powdered, gothic).
export { SKIN_TONES } from './skintones.js';
/** A look's skin colour: its own (`skinColor`: a gorilla's black skin, a robot's dark joints) or its tone's. */
const skinHex = (look) => (look.skinColor ? new THREE.Color(look.skinColor).getHex() : lookSkinHex(look));

// Drawn characters carry slightly large heads; it is what makes them read
// as characters rather than as small-headed mannequins.
// (Less by BASE_BODY.head.smaller, and seated higher by BASE_BODY.head.lift: more neck under the jaw.)
const HEAD_SCALE = BASE_BODY.head.size * (1 - BASE_BODY.head.smaller);
const HEAD_SEAT = BASE_BODY.head.seat - BASE_BODY.head.lift; // head radii the head sits lower than the physics head
const HEAD_SCALES = new THREE.Vector3(HEAD_SCALE, HEAD_SCALE, HEAD_SCALE);
const v3 = (array) => new THREE.Vector3(array[0], array[1], array[2]);

// ---- Scene -----------------------------------------------------------------

export function createScene(canvas, { alpha = false } = {}) {
  // (`alpha`: a view drawn over something else, its background clear: The Last Gate's poster, its hero drawn alone.)
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha });
  // The detail maps' pictures decoded now, ready before the first man or wall that wears them (detailtex.js).
  preloadDetailMaps();
  clothAtlasTexture();
  renderer.setPixelRatio(Math.min(2, window.devicePixelRatio || 1));
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  const scene = new THREE.Scene();
  scene.updateMatrixWorld = updateShownMatrices;
  scene.background = new THREE.Color(0x0b0d14);
  scene.fog = new THREE.Fog(0x0b0d14, 9, 22);
  const camera = new THREE.PerspectiveCamera(40, 1, CAMERA_NEAR, 60);

  const hemi = new THREE.HemisphereLight(0xb8c6e0, 0x3a2e24, 0.62);
  scene.add(hemi);
  const key = new THREE.SpotLight(0xfff2e0, 1.2, 20, 0.62, 0.45, 1.2);
  key.position.set(0.8, 7.5, 1.2);
  key.target.position.set(0, 0, 0);
  key.castShadow = true;
  key.shadow.mapSize.set(1024, 1024);
  key.shadow.camera.near = 3;
  key.shadow.camera.far = 12;
  key.shadow.bias = -0.0006;
  scene.add(key, key.target);
  const rim = new THREE.DirectionalLight(0x6f8cff, 0.35);
  rim.position.set(-4, 3, -5);
  scene.add(rim);
  // The sun, for open-air places: off until one is shown.
  const sun = new THREE.DirectionalLight(0xfff0d6, 0);
  sun.position.set(6, 11, 4);
  sun.castShadow = true;
  sun.shadow.mapSize.set(2048, 2048);
  Object.assign(sun.shadow.camera, { left: -9, right: 9, top: 9, bottom: -9, near: 1, far: 30 });
  sun.shadow.bias = -0.0008;
  scene.add(sun, sun.target);
  const places = { ring: buildRing(), subway: null, colosseum: null };
  // One reflection map for every piece of steel in the scene.
  const steelEnv = steelEnvironment(renderer);
  const warmers = shaderWarmers();
  scene.add(places.ring, warmers);
  const view = { renderer, scene, camera, warmers, warmFrames: WARM_FRAMES, orbit: { yaw: -0.5, pitch: 0.2, distance: 5.2, target: new THREE.Vector3(0, 1.1, 0) }, places, lights: { key, rim, sun, hemi }, place: 'ring', steelEnv };
  // What a look will be undone to: the renderer and rig as built here, and the steel's map (built decoded from sRGB too when a linear look wants it).
  captureViewDefaults(view, (linear) => steelEnvironment(renderer, { linear }));
  // What keeps still is drawn into the sun's shadow once, not every frame (shadowcache.js).
  installShadowCache(view);
  // A skinned body's bones are worked out and sent to the card only on a frame one of them moved (submitcost.js).
  installStillSkeletons();
  // A man's merged pieces wait unseen while their programs link (rigidHold), drawn as pieces meanwhile.
  view.rigidHold = (fighterView) => rigidHold(view, fighterView);
  view.rigidUnhold = (fighterView) => view.rigidHolds?.delete(fighterView);
  return view;
}

/**
 * The scene's matrices brought up to date before a frame is drawn, as three does it, but for what can be drawn only: a
 * thing of the scene that is hidden is not walked (nor anything under it), and is walked on the frame it is shown again,
 * before it is drawn. A battle's scene holds some three thousand objects (twenty a man, the pieces of every place and
 * mark made so far) of which a few hundred are drawn; three composed and multiplied the matrices of them all each frame,
 * about a third of the page's time in a frame's drawing (profiled in a hundred-man battle, 2026-11-30). `force`: all of
 * them, as three's own. A hidden thing whose world matrix is read while it is hidden must say so (`userData.matrixAlways`).
 */
function updateShownMatrices(force) {
  for (const child of this.children) if (force || child.visible || child.userData.matrixAlways) child.updateMatrixWorld(force);
}

/**
 * A crowd man's own matrices, likewise: while nothing of his own is drawn (`userData.matrixIdle`: he is off the screen, or
 * drawn as a copy in a far batch with his own meshes and weapon hidden: selectCrowdDraw), his twenty objects are not
 * walked. His bones are not three's to place (updateFighterView writes each one's world matrix itself), so the batches
 * and everything else that reads them find them as ever.
 */
function updateManMatrices(force) {
  if (this.userData.matrixIdle && !force) return;
  THREE.Object3D.prototype.updateMatrixWorld.call(this, force);
}

/**
 * Where the fight is: the ring, or a scenario's scene round its arena. The
 * scene is built the first time it is needed; lighting goes with it.
 */
export function setPlace(view, place, arena, weather = null) {
  runSteps(setPlaceSteps(view, place, arena, weather));
}

/**
 * setPlace in steps (a generator: main.js loadInto spreads them over frames behind the loading screen): a yield after each
 * big piece (the place built, its open air's parts, the scenery prepared), the same work in the same order.
 */
export function* setPlaceSteps(view, place, arena, weather = null) {
  // Whether the level brought this weather (the open air of env/ honours a level's, and puts its own in place of PLACE_WEATHER's).
  const brought = weather !== null;
  // A place with weather of its own whenever a level brings none (PLACE_WEATHER: the open field's driven grey sky).
  weather ??= PLACE_WEATHER[place] ?? null;
  // A battle's fieldworks (its arena's `works`: stakes, palisades, woods, ditches, mud), over whatever place it is fought in.
  showWorks(view, arena, place);
  // A battle map's floor, much wider than the place's own, has the place built for it (scenery.js sceneryFor
  // pushes the backdrop out); the place's own floor and that one are kept side by side, each shown by turns.
  const home = PLACE_ARENAS[place];
  // (A place that is a whole town or a length of wall, `own`, is built once whatever is fought in it: its ground is its own.)
  const floor = home && !home.own && arena && arena.halfX >= home.halfX * WIDE_FLOOR ? arena : null;
  // A place whose ground is dug for a ditch (the works' ditches: Qi Jiguang's trench in the water town's square) is built for
  // that battle too, apart from the place the other levels there share.
  const dug = !home?.own && arena?.works?.ditches?.length ? arena : null;
  const swapped = swapFloor(view, place, floor ?? dug);
  yield;
  // A place built in parts holds in full what this use of it needs and lets the rest go to its skyline (places/
  // pyongyang.js: its districts; a battle on the walls holds the field and the west gate quarter, the walk every
  // district), whether it was built for this use or kept from another.
  if (view.places[place]?.userData.holdFor) yield* view.places[place].userData.holdFor(arena);
  view.floor = floor;
  if (!swapped && place === view.place && weather === (view.weather ?? null)) return;
  view.weatherBrought = brought;
  const builders = { ring: buildRing, subway: buildSubway, colosseum: buildColosseum, meadow: buildMeadow, stadium: buildStadium, town: buildTown, port: buildPort, sengoku: buildSengoku, canaltown: buildCanalTown, pyongyang: buildPyongyang, pyongyangtown: buildPyongyangTown, plain: buildPlain, field: buildField, coastFort: () => buildCoast({ fort: true }), coastVillage: () => buildCoast({ fort: false }), hospitallerFort: buildHospitallerFort, jiangnan: buildJiangnan, cajamarca: buildCajamarca, edoMansion: buildEdoMansion, mobei: () => buildOpenPlain('mobei', arena), catalaunian: () => buildOpenPlain('catalaunian', arena), carrhae: () => buildOpenPlain('carrhae', arena), sarhu: () => buildOpenPlain('sarhu', arena), agincourt: buildAgincourt, cerignola: buildCerignola, pearlRiver: () => buildPearlRiver({ daySky, paintedTexture, scatterRandom, fieldLitter, buildRain }, arena ?? PLACE_ARENAS.pearlRiver), lastgate: buildLastGateField, stage: buildStageSky, dunnottar: () => buildStormPlace({ buildRain }) };
  if (!view.places[place] && builders[place]) {
    // (A builder with steps of its own, a town's, is built a step at a time: places/pyongyang.js buildPyongyangSteps.)
    const builder = builders[place];
    view.places[place] = builder.steps ? yield* builder.steps(arena) : builder(arena);
    yield;
    // A place the open air draws (env/config.js PLACE_ENV) has what it built itself take that air's haze as the
    // land does (env/air.js envDress; a material is dressed once, and is as it was made with the open air off).
    if (PLACE_ENV[place]) {
      view.places[place].traverse((object) => {
        for (const material of [].concat(object.material ?? [])) envDress(material);
      });
    }
    // A wet or polished surface reflects the sky (the steel's environment), faintly.
    view.places[place].traverse((object) => {
      const share = object.material?.userData?.reflects;
      if (!share) return;
      object.material.envMap = view.steelEnv;
      object.material.envMapIntensity = share;
    });
    view.scene.add(view.places[place]);
    // A place with weather of its own takes the scene's lights to flash (levelmode/storm.js).
    view.places[place].userData.bind?.(view);
  }
  if (view.place === 'dunnottar' && place !== 'dunnottar') stormRelease(view);
  // A place that took something of the view's for itself (the town kit's: the sun's shadow box) gives it back.
  if (view.place !== place) view.places[view.place]?.userData.leave?.(view);
  for (const [key, group] of Object.entries(view.places)) if (group) group.visible = key === place;
  view.place = place;
  releaseOldPlaces(view, place);
  // A level's own weather (scenarios.js `weather`): the same place is clear for the sandbox and for other levels.
  view.weather = weather;
  lightPlace(view, place);
  yield* applyScenerySteps(view, place);
  yield;
  prepareScenery(view);
  yield;
  applyWeather(view);
}

// A floor this many times the place's own width gets a copy of the place built for it.
const WIDE_FLOOR = 1.5;

// The places kept built while hidden (besides the one shown and the ring), the most lately shown first. Each is a whole
// field's scenery and ground: its painted and living ground alone is some 50 to 150 MB of textures on the GPU (measured
// over the story's eight battles: 6 living-grass decals came to 134 MB). Story mode moves through a dozen places (each
// battle's, the scenes' sets, the finale's), and keeping every one hidden in the scene grew the page past 600 MB of
// textures in two passes through it: a phone's browser kills the page at that and reloads it. One kept: a scene played
// on its battle's field, or a retry, goes back to the place just left without building it again.
const PLACES_KEPT = 1;
// MB (geometry and textures on the card) a hidden place may hold and still be kept, by the tier (townkit/place.js tkTier: 'low'
// is a phone or a touch screen): a bigger one is let go as soon as it is left. The story's Pyongyang is some 290 MB (its town's
// geometry 200 MB after meshpack.js, textures 85), and kept hidden it stayed behind every battle after it, a phone's whole
// budget (measured 2026-11-25: a custom battle on the open field held 340 MB of the town it never showed). Building it again
// costs about 7 s (12.7 s the first time, M1 Pro), so a computer keeps it as before. On the low tier the town is built without
// its fine detail (about 90 MB) and is kept too: the budget is for what a phone cannot afford to hold unseen. The others (the
// open fields, the stages) are 30 to 120 MB.
const PLACE_KEPT_MB = { low: 160, high: Infinity };
// The place behind the menus (main.js attract: the Colosseum and its bout) is not kept hidden while a fight or a level is
// on: it was the place kept through every fight (the menu is where every fight is entered from), about 100 MB on the card
// (43 MB of geometry, 50 to 56 MB of textures) and 70 MB on the page (its geometry, its painted stone: props/arena.js
// arenaForgetPainted), never seen until the menu is back. Going back to the menu builds it again behind the menu (main.js
// loadInto, quiet: the menu is up at once as before, the bout behind it about a second later than when it was kept:
// 2 to 3 s from the press instead of 1 to 1.5 s, its longest frame no longer than before; M1 Pro, measured 2026-11-25).
// `keptOn`: the tiers that keep it anyway. (Since 2026-11-30 no bout runs behind the menus: main.js enterMenuIdle puts the
// scene on the ring and the posters are the menus' picture, menubackdrop.js. The Colosseum is built for the creator's
// preview and the yard, and let go the same way once left.)
export const MENU_BACKDROP = { place: 'colosseum', keptOn: [] };
// The places that are one place built twice under two keys (places/pyongyang.js: 'pyongyangtown' is Pyongyang moved so
// that Battle Mode's town fight is about the world's origin, and holds only the west gate quarter in full): one shown,
// the other is let go rather than kept hidden, so the town is never held twice. They cannot share one group: a key is
// a place of its own to the open air and the looks (its light, wind, shift and the air's description of its ground).
const PLACE_TWINS = { pyongyang: 'pyongyangtown', pyongyangtown: 'pyongyang' };

/** What a place holds on the card (MB): its geometry and the textures its materials use, each counted once. */
function placeMb(group) {
  const seen = new Set();
  let bytes = 0;
  group.traverse((object) => {
    for (const [, attribute] of object.geometry ? geometryArrays(object.geometry) : []) {
      if (seen.has(attribute)) continue;
      seen.add(attribute);
      bytes += attribute.count * (attribute.itemSize ?? attribute.stride ?? 1) * (attribute.array?.BYTES_PER_ELEMENT ?? 4);
    }
    for (const material of [].concat(object.material ?? [])) {
      for (const texture of materialTextures(material)) {
        if (seen.has(texture)) continue;
        seen.add(texture);
        bytes += textureBytes(texture);
      }
    }
  });
  return bytes / 1e6;
}

/** Free the hidden places beyond PLACES_KEPT (the longest unseen first): their geometry, materials and textures. */
function releaseOldPlaces(view, shown) {
  view.placeSeen ??= new Map();
  view.placeClock = (view.placeClock ?? 0) + 1;
  view.placeSeen.set(shown, view.placeClock);
  const hidden = Object.keys(view.places).filter((key) => view.places[key] && key !== shown && key !== 'ring');
  // (A copy parked by swapFloor, `place@floor`, was last seen when its place was.)
  const seen = (key) => view.placeSeen.get(key) ?? view.placeSeen.get(key.split('@')[0]) ?? 0;
  hidden.sort((a, b) => seen(b) - seen(a));
  // (Measured once, when it is first hidden: a place does not grow while unseen.)
  const budget = PLACE_KEPT_MB[tkTier()] ?? Infinity;
  const tooBig = (key) => budget < Infinity && (view.places[key].userData.keptMb ??= placeMb(view.places[key])) > budget;
  const backdrop = (key) => key.split('@')[0] === MENU_BACKDROP.place && !MENU_BACKDROP.keptOn.includes(tkTier());
  // (The backdrop's turn in the kept places is not passed on to an older one: the place just left is the one worth keeping.)
  const kept = hidden.slice(0, PLACES_KEPT);
  // (The same town built under another key, moved for another use, is not kept beside it: PLACE_TWINS.)
  const twin = (key) => PLACE_TWINS[shown] === key;
  for (const key of [...kept.filter((key) => backdrop(key) || tooBig(key) || twin(key)), ...hidden.slice(PLACES_KEPT)]) {
    disposePlace(view, view.places[key]);
    view.places[key] = null;
    if (!key.includes('@') && view.floors) delete view.floors[key];
  }
}

/** Take a place out of the scene and free what it holds on the GPU: its geometry and textures. */
function disposePlace(view, group) {
  view.scene.remove(group);
  arenaForgetPainted();
  group.traverse((object) => {
    if (object.userData.shared) return;
    object.geometry?.dispose?.();
    // (Its materials are kept: their compiled programs are shared, toon.js disposeObject.)
    for (const material of [].concat(object.material ?? [])) disposeMaterialTextures(material);
  });
}

/**
 * Show `place` on `floor` (null: its own): the copy built for that floor takes the place's
 * slot, the one it replaces parked under `place@floor` (hidden, with the other places) for
 * the next visit. Returns whether the slot changed.
 */
function swapFloor(view, place, floor) {
  view.floors ??= {};
  const wanted = floor ? `${floor.halfX}x${floor.halfZ}` : 'home';
  const shown = view.floors[place] ?? 'home';
  if (wanted === shown) return false;
  if (view.places[place]) view.places[`${place}@${shown}`] = view.places[place];
  view.places[place] = view.places[`${place}@${wanted}`] ?? null;
  delete view.places[`${place}@${wanted}`];
  view.floors[place] = wanted;
  return true;
}

/**
 * Throw away every place built so far, so the next setPlace builds it anew.
 * The places are painted with Math.random; the looks harness rebuilds them
 * under a seeded generator so that every look is shown the same one.
 */
export function forgetPlaces(view) {
  for (const [key, group] of Object.entries(view.places)) {
    if (!group) continue;
    view.scene.remove(group);
    group.traverse((object) => {
      object.geometry?.dispose?.();
      for (const material of [].concat(object.material ?? [])) disposeMaterialTextures(material);
    });
    view.places[key] = null;
  }
  view.place = null;
  view.floors = {};
}

/** The place already shown, lit and drawn again: after the look changed. */
export function reapplyPlace(view) {
  lightPlace(view, view.place);
  applyScenery(view, view.place);
  prepareScenery(view);
  applyWeather(view);
}

/** A place's sky, fog and light rig, then the look in force on top of them. */
function lightPlace(view, place) {
  // Whatever a look changed in the view is undone first, so every look starts from the same rig.
  resetForLook(view);
  const own = PLACE_LIGHT[place] ?? PLACE_LIGHT.ring;
  const fog = view.weather?.fog;
  const light = fog ? { ...own, fog } : own;
  view.light = light;
  // How far the camera sees: the place's own reach, or (in mist) just past where the fog is opaque, so nothing hidden in it is drawn.
  view.cameraFar = fog ? fog[1] + WEATHER_FAR_MARGIN : own.far ?? CAMERA_FAR;
  if (view.camera.far !== view.cameraFar) {
    view.camera.far = view.cameraFar;
    view.camera.updateProjectionMatrix();
  }
  view.scene.background = new THREE.Color(light.background);
  view.scene.fog = new THREE.Fog(light.background, light.fog[0], light.fog[1]);
  view.lights.key.color.set(light.key);
  view.lights.key.intensity = light.keyIntensity;
  view.lights.rim.color.set(light.rim);
  view.lights.sun.intensity = light.sun ?? 0;
  view.lights.hemi.intensity = light.hemi ?? 0.62;
  view.lights.key.castShadow = !light.sun;
  warmShaders(view);
  // (And, once the warmers are done, whatever is in the scene still hidden: compileHidden.)
  view.compileDue = true;
  applyLook(view, place);
}

// ---- weather ------------------------------------------------------------------
//
// A level may bring its own weather (scenarios.js `weather`): so far, mist,
// and Pier 9's night sea fog (its own `colour`, and `halos` round the lamps).
// `fog` [near, far] replaces the place's haze; the fog takes the look's horizon
// colour (the photograph's, the sky dome's) paled `pale` (0..1) toward a damp
// grey-white, and the horizon takes it too, so the land and the sky meet in
// it without a band. `sky` (0..1) tones the sky itself toward that
// colour, `mistLine` [from, to] (degrees above the horizon) is where a
// photograph's own land fades into it, and `sun` dims the sun through it.
// The mist also saves work: the camera's far plane comes in to just past
// where the fog is opaque, the photograph's ball below the mist line is not
// drawn, and tree cards wholly beyond the fog are left out.

// A place's own weather, where a level brings none: the open field under a low, driven overcast, the photograph's blue sky
// toned most of the way to a cold grey and its sun dimmed through the cloud, the haze closing in on the far side of the
// floor; and its wind (wind.js PLACE_WIND: weather with a fog would otherwise lie still, as mist does) blowing hard.
const PLACE_WEATHER = {
  field: { fog: [34, 130], colour: 0x8c969d, sky: 0.7, sun: 0.6, wind: { speed: 7, gust: 0.55 } },
};

/** The camera's far plane where a place says nothing else (metres). */
const CAMERA_FAR = 60;
/** How far past the fog's opaque distance the camera still sees: the dome and photograph (radius 40, 30) must stay inside it. */
const WEATHER_FAR_MARGIN = 2;
/** How far a tree can stand from the centre and still be seen from the camera, beyond the fog's reach (the camera stands up to ~25 m out). */
const WEATHER_TREE_REACH = 30;
/** Morning mist's own colour, a damp grey-white: what the horizon is paled toward. */
const WEATHER_MIST_COLOUR = new THREE.Color(0xdde2e2);

function applyWeather(view) {
  // A place drawn as open air (env/index.js) has its weather from there: sun, fog and sky are already its own.
  const weather = view.env?.on ? null : view.weather;
  const group = view.places?.[view.place];
  if (!group) return;
  const mist = weather?.sky ?? 0;
  if (weather?.sun) view.lights.sun.intensity *= weather.sun;
  // Dusk or night (a story scene's: `dim`, the share of the sky's light left): the key, rim and sky light cut with the sun.
  if (weather?.dim !== undefined) for (const light of ['key', 'rim', 'hemi']) view.lights[light].intensity *= weather.dim;
  // Mist pales the horizon (the look's own, already the fog's colour) toward a damp grey-white: the fog, the background and the sky's horizon all take it.
  const fog = view.scene.fog;
  if (weather?.fog && fog) {
    // Night fog has a colour of its own (the lamps' light in it), not the horizon's.
    if (weather.colour !== undefined) fog.color.set(weather.colour);
    else fog.color.lerp(WEATHER_MIST_COLOUR, weather.pale ?? 0.5);
    view.scene.background = fog.color.clone();
  }
  // The look's sky dome, toned toward that horizon.
  const dome = view.lookState?.['probe-lite']?.dome;
  if (dome?.visible && mist) {
    const u = dome.material.uniforms;
    u.uHorizon.value.set(fog.color.r, fog.color.g, fog.color.b);
    u.uZenith.value.lerp(u.uHorizon.value, mist);
    u.uHaze.value.lerp(u.uHorizon.value, mist);
    u.uSunColour.value.multiplyScalar(1 - 0.6 * mist);
  }
  for (const child of group.children) {
    // The classic look's painted sky: let the mist (the background) show through it; it is drawn behind everything, so it blends with nothing else.
    if (child.userData.paintedSky) {
      const material = child.material;
      const misty = mist > 0;
      if (material.transparent !== misty) {
        material.transparent = misty;
        material.needsUpdate = true;
      }
      material.opacity = 1 - 0.8 * mist;
    }
    if (!child.visible) continue;
    // The photograph: toned, its land faded into the mist, and the ball cut off below the mist line.
    if (child.userData.sceneryVariant === 'skyball-photo') {
      const ball = child.children[0];
      const u = ball.material.uniforms;
      if (u.uMist) u.uMist.value = mist;
      if (mist) u.uHorizon.value.copy(fog.color);
      if (mist && weather.mistLine) u.uFade.value.set(weather.mistLine[0] * WEATHER_DEG, weather.mistLine[1] * WEATHER_DEG);
      weatherCutBall(ball, mist && weather.mistLine ? weather.mistLine[0] : null);
    }
    // Tree cards beyond the fog: their instances are sorted near to far, so drawing fewer leaves out the farthest.
    child.traverse((object) => {
      // A lamp's halo, seen only in fog.
      if (object.userData.fogHalo) object.visible = !!weather?.halos;
      const reach = object.userData.treeReach;
      if (!object.isInstancedMesh || !reach) return;
      const limit = weather?.fog ? weather.fog[1] + WEATHER_TREE_REACH : Infinity;
      let count = 0;
      while (count < reach.length && reach[count] < limit) count += 1;
      object.count = count;
    });
  }
}

const WEATHER_DEG = Math.PI / 180;

/** Draw the photograph's ball only down to `elevation` degrees (its rows run from the top down), or all of it. */
function weatherCutBall(ball, elevation) {
  const geometry = ball.geometry;
  if (elevation === null) {
    geometry.setDrawRange(0, Infinity);
    return;
  }
  const index = geometry.index;
  const position = geometry.attributes.position;
  const radius = geometry.parameters.radius;
  const lowest = Math.sin(elevation * WEATHER_DEG) * radius;
  let count = 0;
  for (; count < index.count; count += 3) {
    const top = Math.max(position.getY(index.getX(count)), position.getY(index.getX(count + 1)), position.getY(index.getX(count + 2)));
    if (top < lowest) break;
  }
  geometry.setDrawRange(0, count);
}

// Each place's light: sky or dark hall, fog, the overhead key, the rim,
// and the sun for a place open to the sky. `far` is the camera's reach
// there, where it must see further than CAMERA_FAR.
const PLACE_LIGHT = {
  ring: { background: 0x0b0d14, fog: [9, 22], key: 0xfff2e0, keyIntensity: 1.2, rim: 0x6f8cff },
  // Fluorescent tubes behind yellowed diffusers (about 3200 K): warm, a little green off the old tile; the tunnel beyond is black.
  subway: { background: 0x0d0c08, fog: [10, 26], key: 0xffe4b4, keyIntensity: 0.95, rim: 0xc9c08a, hemi: 0.5 },
  colosseum: { background: 0x9cc4e8, fog: [30, 90], key: 0xfff4e0, keyIntensity: 0.2, rim: 0xbcd4ff, sun: 0.85 },
  meadow: { background: 0xa9cbe6, fog: [25, 70], key: 0xfff4e0, keyIntensity: 0.15, rim: 0xc8e0ff, sun: 0.9 },
  // A bright summer noon, a clear sky with high cloud, haze in the distance.
  town: { background: 0xc4dcf2, fog: [40, 130], key: 0xfff4e0, keyIntensity: 0.1, rim: 0xd6e6ff, sun: 1.15 },
  // Autumn morning on an open battlefield: clear, the sun strong, haze on the hills.
  sengoku: { background: 0xc8dcee, fog: [35, 120], key: 0xfff4e0, keyIntensity: 0.1, rim: 0xd6e6ff, sun: 1.1 },
  // The high plain of the Valley of Mexico: thin bright air, a hard sun.
  plain: { background: 0xbcd8f0, fog: [40, 140], key: 0xfff4e0, keyIntensity: 0.1, rim: 0xd6e6ff, sun: 1.0 },
  // The edge of the Gobi in the late afternoon (Mobei: the fighting ran on to dusk, a wind getting up): a pale dusty sky, a warm low sun, haze early.
  mobei: { background: 0xd6d0bc, fog: [45, 150], key: 0xffe0b4, keyIntensity: 0.14, rim: 0xe8d8c0, sun: 0.95 },
  // Champagne in high summer: a mild clear day, soft haze on the far woods.
  catalaunian: { background: 0xbcd6ee, fog: [45, 150], key: 0xfff4e0, keyIntensity: 0.12, rim: 0xd6e6ff, sun: 1.0 },
  // Sarhu in April: a low grey sky, snow not long gone, the light flat and cold.
  sarhu: { background: 0xa8b0b4, fog: [30, 120], key: 0xe4ecf2, keyIntensity: 0.18, rim: 0xbcc8d4, sun: 0.65, hemi: 0.72 },
  // The plain below Harran in June: a hard white sun near overhead, the sky bleached pale, heat haze thick on the distance.
  carrhae: { background: 0xe2e2da, fog: [40, 130], key: 0xfff8ec, keyIntensity: 0.08, rim: 0xf0ece0, sun: 1.2 },
  // A level-mode stage: open sky and a sea below; the stage's own terrain stands in it (levelmode/terrainview.js).
  stage: { background: 0xbcd8f0, fog: [60, 220], key: 0xfff4e0, keyIntensity: 0.1, rim: 0xd6e6ff, sun: 1.0 },
  // Stage 1, Dunnottar: a storm at dusk over a black sea; a bruised purple-grey haze that thickens with distance (levelmode/storm.js).
  dunnottar: { background: 0x3a3646, fog: [45, 360], far: 720, key: 0x8e8aa8, keyIntensity: 0.05, rim: 0x5c6488, sun: 0.75, hemi: 0.58 },
  // An open field for horsemen: a clear day, the haze far off.
  // A wide field under a low, driven sky: overcast and windy, the light flat and cool, the far hills lost in haze.
  field: { background: 0x939ea6, fog: [32, 125], key: 0xdce4ea, keyIntensity: 0.2, rim: 0xb4c0cc, sun: 0.55, hemi: 0.74 },
  // A tropical shore: bright, hazy over the sea.
  coastFort: { background: 0xc6e0f2, fog: [35, 130], key: 0xfff4e0, keyIntensity: 0.1, rim: 0xd6e6ff, sun: 0.95 },
  // The Order's walls at dawn: a clear dry Mediterranean morning, the stone warm in the low sun, a pale haze over the sea.
  hospitallerFort: { background: 0xd2e2ee, fog: [40, 150], key: 0xffeccc, keyIntensity: 0.12, rim: 0xd6e6ff, sun: 0.95 },
  coastVillage: { background: 0xc8dcee, fog: [35, 120], key: 0xfff4e0, keyIntensity: 0.1, rim: 0xd6e6ff, sun: 0.95 },
  // A water town south of the Yangtze: soft bright sky, damp air, the wooded hills 50–80 m out in the haze.
  jiangnan: { background: 0xc6d6e0, fog: [30, 110], far: 112, key: 0xfff4e0, keyIntensity: 0.1, rim: 0xd6e6ff, sun: 1.0 },
  // The story's places built by the town kit (src/places): each brings its own light.
  canaltown: CANAL_TOWN_LIGHT,
  pyongyang: PYONGYANG_LIGHT,
  pyongyangtown: PYONGYANG_LIGHT,
  // A highland valley at 2,700 m late in the afternoon: thin clear air, the haze warm toward evening, the hills 90 m out and more.
  cajamarca: { background: 0xd8d0bc, fog: [60, 190], far: 200, key: 0xffe2b8, keyIntensity: 0.12, rim: 0xffd6a0, sun: 0.95 },
  // Kira's mansion before dawn in January 1703: a winter moon over new snow, cold and blue; the lanterns and the lit screens do the rest.
  edoMansion: { background: 0x0c1324, fog: [26, 110], far: 130, key: 0xb4c4ff, keyIntensity: 0.95, rim: 0x7090d8, hemi: 0.42 },
  // Agincourt: a low grey October sky after rain, the light flat, the woods dark.
  agincourt: { background: 0x9aa0a2, fog: [25, 100], key: 0xe8ecf0, keyIntensity: 0.2, rim: 0xb8c4d0, sun: 0.5, hemi: 0.78 },
  // The Last Gate: a cold grey dawn after rain, the sun a pale disc low in the mist behind the horde, the light flat and blue, the shadows soft.
  lastgate: { background: 0x8e979e, fog: [6, 60], key: 0xc8d4e2, keyIntensity: 0.22, rim: 0xa6b8cc, sun: 0.6, hemi: 0.7 },
  // Cerignola at dusk: the sun low and warm across the slope, a golden haze.
  // The hills north of Canton in late May: a humid, hazy green.
  pearlRiver: { background: 0xc4d0c8, fog: [40, 160], key: 0xfff0d8, keyIntensity: 0.12, rim: 0xe0ead8, sun: 1.0, hemi: 0.6 },
  cerignola: { background: 0xe6c8a0, fog: [30, 120], key: 0xffd8a8, keyIntensity: 0.15, rim: 0xffc890, sun: 0.85, hemi: 0.55 },
  // Night on the quay: moonlight from above, faint; the lamps do the rest.
  // Rain on the quay: a little more moonlight and fill than a clear night, so the wet reads.
  port: { background: 0x0b1020, fog: [16, 54], key: 0xa8bcff, keyIntensity: 1.05, rim: 0x6a88d0, hemi: 0.36 },
  // A dark hall, the ring alone under hard white light.
  stadium: { background: 0x040509, fog: [12, 46], key: 0xfff8ee, keyIntensity: 1.75, rim: 0x5a78ff },
};

// (The table lives with the other places' sizes, props/arenasize.js: plain data the simulation's bouts are set up on.)
export { PLACE_ARENAS } from './props/arenasize.js';

/** The warmers' programs are built for the lights in force by the first frames drawn after they change; the group is drawn only for these. */
const WARM_FRAMES = 3;

/** Draw the warmers for the next few frames (the lights, the look or the place changed). */
function warmShaders(view) {
  view.warmFrames = WARM_FRAMES;
  if (view.warmers) view.warmers.visible = true;
}

/**
 * Shader programs for things that first appear in the middle of a fight —
 * a severed limb (an unskinned body-coloured piece and its ink outline), the first blood and stains, an arrow's vanes, a shot's streak — compiled before the fight instead of on the frame they appear,
 * where a compile stalls the page. (A gun's smoke and flash, sparks and glints are
 * batches of their own, in the scene from the first frame: see battlefx.js.) Each is one zero-area triangle (no pixels), drawn
 * for a few frames whenever the lights change (`warmShaders`: a new place, a look), so its program is built with the scene's lights and never released.
 */
function shaderWarmers() {
  const group = new THREE.Group();
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(new Float32Array(9), 3));
  geometry.setAttribute('normal', new THREE.Float32BufferAttribute([0, 1, 0, 0, 1, 0, 0, 1, 0], 3));
  geometry.setAttribute('color', new THREE.Float32BufferAttribute(new Float32Array(9), 3));
  const severed = new THREE.Mesh(geometry, surface(0xffffff, { vertexColors: true, roughness: 0.55 }));
  // A V7 skin (skinned, with its four maps; a Lambert look's made a standard one) and its ink: swapped in a few seconds into a fight
  // (pumpSkinBuilds), so its program is compiled before, not on that frame.
  const skinnedGeometry = geometry.clone();
  skinnedGeometry.setAttribute('skinIndex', new THREE.Uint16BufferAttribute(new Uint16Array(12), 4));
  skinnedGeometry.setAttribute('skinWeight', new THREE.Float32BufferAttribute([1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0], 4));
  skinnedGeometry.setAttribute('uv', new THREE.Float32BufferAttribute(new Float32Array(6), 2));
  skinnedGeometry.setAttribute('uv2', new THREE.Float32BufferAttribute(new Float32Array(6), 2));
  const warmMaps = { width: 1, height: 1, neutral: 0.88, albedo: new Uint8Array([224, 224, 224, 255]), normal: new Uint8Array([128, 128, 255, 255]), ao: new Uint8Array([255]), rough: new Uint8Array([160]) };
  const skinV7 = new THREE.SkinnedMesh(skinnedGeometry, applySkinTextures(surface(0xffffff, { skinning: true, vertexColors: true, roughness: 0.55 }), warmMaps, { upgrade: true }));
  skinV7.bind(new THREE.Skeleton(BONES.map(() => new THREE.Bone())), new THREE.Matrix4());
  // ...and on the low tier, without its normal and roughness maps (skinForTier).
  const skinV7Low = new THREE.SkinnedMesh(skinnedGeometry, applySkinTextures(surface(0xffffff, { skinning: true, vertexColors: true, roughness: 0.55 }), { ...warmMaps, normal: null, rough: null }, { upgrade: true }));
  skinV7Low.bind(skinV7.skeleton, new THREE.Matrix4());
  // Blood: instanced drops and sparks, and the stains on the floor; an arrow's double-sided vanes.
  const drops = new THREE.InstancedMesh(geometry, new THREE.MeshBasicMaterial({ color: 0x8a0d12 }), 1);
  const stains = new THREE.InstancedMesh(geometry, new THREE.MeshStandardMaterial({ color: 0x5a0a0d, roughness: 0.25, metalness: 0.1, polygonOffset: true, polygonOffsetFactor: -2 }), 1);
  const vane = new THREE.Mesh(geometry, new THREE.MeshBasicMaterial({ color: 0xf0ece4, side: THREE.DoubleSide }));
  const tracer = new THREE.Mesh(geometry, new THREE.MeshBasicMaterial({ color: 0xffe9a8, transparent: true, opacity: 0.85, depthWrite: false }));
  // A retiarius's net: cord drawn as lines.
  const cord = new THREE.LineSegments(geometry, netCord());
  for (const instanced of [drops, stains]) instanced.setMatrixAt(0, new THREE.Matrix4());
  // A fighter's cloth in the cloth atlas (skinParts), where the detail maps are drawn.
  const cloth = new THREE.SkinnedMesh(skinnedGeometry, clothMaterial());
  cloth.bind(skinV7.skeleton, new THREE.Matrix4());
  // (As a fighter's are, the same patches in the same order, each part of the program: lit as the photo head is (the skins:
  // photoface.js), the loose cloth's sway (clothsway.js), the base body's dual-quaternion skinning (dqskin.js), the
  // wetness (wetview.js; these bodies' meshes say which points are skin); and casting a shadow, so that the open air's
  // figure shade is laid on them as on his skin (looks/kit.js sweepFigureShade). Without the first three and the
  // shadow, the swapped skin's program was another, linked on the frame the open air shaded it: 30 to 820 ms on an M1
  // Pro (measured in Pyongyang's roam, 2026-11-25).)
  skinnedGeometry.setAttribute('wetSkin', new THREE.Float32BufferAttribute(new Float32Array(3), 1));
  skinnedGeometry.setAttribute('clothSway', new THREE.Float32BufferAttribute(new Float32Array(3), 1));
  for (const mesh of [skinV7, skinV7Low]) skinScatter(mesh.material);
  const swing = new ClothSwing(BONES.length);
  for (const mesh of [skinV7, skinV7Low, cloth]) {
    swayCloth(mesh.material, swing);
    if (SKIN_DQ.base) dualQuaternionSkinning(mesh.material);
    wetWarm(mesh.material, true);
    mesh.castShadow = true;
  }
  group.add(severed, outlineFor(severed), skinV7, outlineFor(skinV7), skinV7Low, cloth, drops, stains, vane, tracer, cord);
  group.traverse((object) => {
    object.frustumCulled = false;
    object.userData.shared = true;
  });
  // The zero-area triangle, for the warmers added later (warmSevered).
  group.userData.triangle = geometry;
  return group;
}

// The material settings three builds a different program for (r128's WebGLPrograms parameters, as far as the things a fight shows vary in them).
const PROGRAM_MAPS = ['map', 'normalMap', 'roughnessMap', 'metalnessMap', 'aoMap', 'emissiveMap', 'envMap', 'alphaMap', 'bumpMap', 'lightMap', 'specularMap', 'gradientMap'];
const programKey = (material) => [material.type, material.vertexColors, material.side, material.transparent, material.alphaTest > 0, material.flatShading, material.fog, material.skinning, ...PROGRAM_MAPS.map((slot) => (material[slot] ? `${material[slot].encoding}:${material[slot].mapping}` : '')), JSON.stringify(material.defines ?? null), material.customProgramCacheKey?.() ?? '', String(material.onBeforeCompile)].join('|');

/** A material's copy for a warmer: the same program (its shader patch and that patch's key go with it: three's clone leaves them behind), never disposed with the thing it came from. */
function sameProgramCopy(material) {
  const copy = material.clone();
  if (Object.hasOwn(material, 'onBeforeCompile')) copy.onBeforeCompile = material.onBeforeCompile;
  if (Object.hasOwn(material, 'customProgramCacheKey')) copy.customProgramCacheKey = material.customProgramCacheKey;
  return copy;
}

/**
 * Add a warmer (a zero-area triangle, see shaderWarmers) for each of `materials` whose program is of a kind not warmed yet in this view, `copy` making the material
 * the thing will be drawn with; the warmers are drawn the next few frames (WARM_FRAMES) if any was added. Its copy is kept, so its program is never released.
 */
function warmMaterials(view, materials, copy) {
  const group = view.warmers;
  if (!group) return;
  const seen = (view.warmedKinds ??= { materials: new WeakSet(), kinds: new Set() });
  let added = false;
  for (const material of materials) {
    if (!material || seen.materials.has(material) || material.visible === false) continue;
    seen.materials.add(material);
    const warm = copy(material);
    const kind = programKey(warm);
    if (seen.kinds.has(kind)) continue;
    seen.kinds.add(kind);
    const warmer = new THREE.Mesh(group.userData.triangle, warm);
    warmer.frustumCulled = false;
    warmer.castShadow = true;
    warmer.userData.shared = true;
    group.add(warmer);
    added = true;
  }
  if (added) warmShaders(view);
}

/**
 * A piece cut off a man (weaponview.js severView) is his skin's, steel's or detail's material, unskinned (toon.js unskinnedCopy): a program
 * no other thing in the fight uses, built on the frame of the cut, mid-fight (31 ms in a legion battle on an M1 Pro). Once a frame,
 * cheaply (a material seen before is passed over): the unskinned copy of each new one is warmed, so the program is built while the armies
 * muster or a skin is swapped in, not when the blow lands.
 */
export function warmSevered(view, fighterViews) {
  const materials = [];
  for (const fighterView of fighterViews) {
    for (const mesh of [fighterView.skinMesh, fighterView.steelMesh, ...(fighterView.detailMeshes ?? [])]) {
      if (mesh?.isSkinnedMesh && !Array.isArray(mesh.material)) materials.push(mesh.material);
    }
  }
  warmMaterials(view, materials, unskinnedCopy);
  // A blade's look with blood on it (weaponview.js bloodyBlade) is a program of its own, built on the frame of the first wound
  // (180 ms on an M1 Pro); each new weapon of a man drawn in full has it warmed once.
  const blades = [];
  for (const fighterView of fighterViews) {
    const weapon = fighterView.arms?.weapon;
    if (!weapon || fighterView.baked || bladesWarmed.has(weapon)) continue;
    bladesWarmed.add(weapon);
    weapon.traverse((object) => {
      if (object.userData.blade && object.isMesh && !Array.isArray(object.material) && !object.userData.bladeBlood) blades.push(object.material);
    });
  }
  if (blades.length) warmMaterials(view, blades, bladeBloodCopy);
}
// The weapons whose blades' bloody look is warmed (warmSevered).
const bladesWarmed = new WeakSet();

/**
 * What a crowd man wears is baked into his body; knocked off (a helmet, its plume, a pennant), it is drawn alone in its own materials, a program
 * the crowd never otherwise uses (8-16 ms on its frame, mid-fight). The worn things of a template's full model are warmed as it is baked.
 */
function warmWorn(view, roots) {
  const materials = [];
  for (const root of roots) {
    root?.traverse((object) => {
      if (object.isMesh && !object.isSkinnedMesh && !object.isInstancedMesh) materials.push(...[].concat(object.material));
    });
  }
  warmMaterials(view, materials, sameProgramCopy);
}

/**
 * A village green under an open sky: trodden grass, a dirt track, thatched
 * cottages and a wattle fence round the edge, haystacks, a few trees, and
 * low hills beyond.
 */
function buildMeadow() {
  const place = new THREE.Group();
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.95, ...options });
  const grass = paintedTexture(512, 512, (g, w, h) => {
    g.fillStyle = '#5f7f3a';
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 14000; index += 1) {
      const shade = Math.random();
      g.fillStyle = `rgba(${60 + shade * 70},${95 + shade * 70},${30 + shade * 35},${0.25 + Math.random() * 0.3})`;
      g.fillRect(Math.random() * w, Math.random() * h, 1, 2 + Math.random() * 4);
    }
    // A worn track across the green.
    g.fillStyle = 'rgba(120,96,62,0.55)';
    g.beginPath();
    g.ellipse(w / 2, h / 2, w * 0.5, h * 0.12, 0.2, 0, Math.PI * 2);
    g.fill();
  }, [3, 3]);
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(80, 80), lit(0xffffff, { map: grass }));
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  ground.userData.scenery = 'ground';
  place.add(ground);
  // Low hills all round.
  for (let index = 0; index < 14; index += 1) {
    const angle = (index / 14) * Math.PI * 2;
    const hill = new THREE.Mesh(new THREE.SphereGeometry(8 + Math.random() * 6, 16, 8, 0, Math.PI * 2, 0, Math.PI / 2), lit(0x6d8a45));
    hill.scale.y = 0.25 + Math.random() * 0.2;
    hill.position.set(Math.cos(angle) * 40, -0.5, Math.sin(angle) * 40);
    hill.userData.scenery = 'hills';
    place.add(hill);
  }
  // Cottages of wattle and daub under thatch, a wattle fence round the green (gapped), and hay ricks: see src/props/rural.js.
  place.add(ruralMeadowProps({
    cottages: [[-13, -9, 0.3], [-6, -12, -0.1], [9, -11, 0.2], [14, 4, 1.4], [-14, 6, -1.2], [4, 12, 3.0]],
    ricks: [[-10, 2], [11, -4], [-3, 10], [6, -9]],
    fence: { count: 64, rx: 11.5, rz: 9.5, gap: (angle) => Math.sin(angle * 3) > 0.85 },
  }));
  // Trees.
  for (const [x, z, size] of [[-18, -2, 1.2], [18, -8, 1], [-8, 16, 1.4], [16, 12, 1.1], [0, -17, 1.3]]) {
    const trunk = new THREE.Mesh(new THREE.CylinderGeometry(0.25 * size, 0.35 * size, 3 * size, 8), lit(0x5a4128));
    trunk.position.set(x, 1.5 * size, z);
    const crown = new THREE.Mesh(new THREE.SphereGeometry(2.2 * size, 12, 10), lit(0x3f6a2a));
    crown.position.set(x, 4 * size, z);
    crown.castShadow = true;
    trunk.userData.scenery = crown.userData.scenery = 'trees';
    place.add(trunk, crown);
  }
  return place;
}

/**
 * The Colosseum, open to the sky: an oval of raked sand, the podium wall
 * round it with its gates and marble balustrade, the stepped stone tiers of
 * the cavea rising behind, empty between games and worn by use, and the
 * arched travertine outer wall above them.
 */
function buildColosseum() {
  const place = new THREE.Group();
  const { rx, rz } = COLOSSEUM;
  const stone = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.92, ...options });
  const oval = (geometry) => {
    geometry.scale(rx, 1, rz);
    return geometry;
  };
  // Sand, raked and trodden.
  const sand = paintedTexture(512, 512, (g, w, h) => {
    g.fillStyle = '#c9a675';
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 9000; index += 1) {
      const shade = Math.random();
      g.fillStyle = `rgba(${150 + shade * 80},${120 + shade * 70},${80 + shade * 50},${0.12 + Math.random() * 0.2})`;
      g.fillRect(Math.random() * w, Math.random() * h, 1 + Math.random() * 3, 1 + Math.random() * 2);
    }
    g.strokeStyle = 'rgba(140,105,65,0.18)';
    g.lineWidth = 2;
    for (let y = 6; y < h; y += 14) {
      g.beginPath();
      g.moveTo(0, y + Math.random() * 3);
      for (let x = 0; x <= w; x += 32) g.lineTo(x, y + Math.sin(x * 0.05) * 2 + Math.random() * 2);
      g.stroke();
    }
  }, [6, 4]);
  const floorGeometry = new THREE.CircleGeometry(1, 72);
  floorGeometry.rotateX(-Math.PI / 2);
  const floor = new THREE.Mesh(oval(floorGeometry), stone(0xffffff, { map: sand, roughness: 1 }));
  floor.receiveShadow = true;
  floor.userData.scenery = 'ground';
  place.add(floor);
  // The amphitheatre's stone: the podium and its gates, the stepped cavea,
  // the arcaded outer wall and attic, the velarium, and the signs of use:
  // grime, stains, repairs, litter in the stands, a rake by a gate (src/props/arena.js).
  const podiumHeight = 3.2;
  const colosseum = arenaColosseum({ rx, rz, podiumHeight, tiers: COLOSSEUM.tiers, rise: COLOSSEUM.rise, step: COLOSSEUM.step, firstTread: podiumHeight + 0.2 });
  place.add(colosseum.group);
  // The open air (env/config.js PLACE_ENV.colosseum) is told of the sun's own shadow map: the dust in the air is lit
  // where the rim and the awning let the sun through, and stands in shade where they do not.
  place.userData.bind = (view) => {
    const shadow = view.lights.sun.shadow;
    PLACE_ENV.colosseum.sunMap = { matrix: shadow.matrix, texture: () => shadow.map?.texture ?? null };
  };
  // (The sand's own light on what stands over it is the open air's: env/config.js PLACE_ENV.colosseum `ground`.)
  // Ground beyond, under the stands.
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(120, 120), stone(0xb9a07a));
  ground.rotation.x = -Math.PI / 2;
  ground.position.y = -0.02;
  place.add(ground);
  // The stone, the sand and the awning take the open air's haze as the land does (env/air.js envDress): the dust between
  // the eye and the far seats, lit where the sun reaches it. (With the open air off each is as it was made.)
  place.traverse((object) => {
    for (const material of [].concat(object.material ?? [])) envDress(material);
  });
  return place;
}

// Built again whenever the menu is gone back to (MENU_BACKDROP): its painted stone first, a surface a step, so the bout
// behind the menu comes without one long frame.
buildColosseum.steps = function* colosseumSteps() {
  yield* arenaPaintSteps();
  return buildColosseum();
};

/** A canvas texture: tiles, a station name, a warning strip. */
function paintedTexture(width, height, paint, repeat = [1, 1]) {
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  paint(canvas.getContext('2d'), width, height);
  const texture = new THREE.CanvasTexture(canvas);
  texture.wrapS = THREE.RepeatWrapping;
  texture.wrapT = THREE.RepeatWrapping;
  texture.repeat.set(...repeat);
  texture.anisotropy = 4;
  return texture;
}

/**
 * A New York platform at 1:40 a.m.: grimy concrete, the worn yellow edge
 * strip, the wet track bed open below it (no train in: the edge is a drop), painted I-beam
 * columns and girders, stained tile, caged fluorescent tubes under a low
 * ceiling, water leaking through it (src/props/subway.js). The fight's arena
 * is the strip of platform between the wall and the edge (z from −halfZ to
 * +halfZ). A few warm point lights make the pools of light under the tubes.
 */
function buildSubway(arena) {
  const { group: place, layout } = subwayStation(arena);
  place.add(subwayPuddleFilm(layout));
  place.userData.subwayLayout = layout;
  for (const x of [-4.6, 0, 4.6]) {
    const glow = new THREE.PointLight(0xffe0a6, 0.6, 9, 1.6);
    glow.position.set(x, layout.ceiling - 0.6, layout.fixtures[0].z);
    place.add(glow);
  }
  return place;
}

/**
 * A Sengoku battlefield: trampled grass between two camps, each with its
 * white curtain (jin-maku) bearing a crest and its tall nobori banners in
 * the side's colour; a bamboo palisade, pines and the mountains, under a
 * day sky.
 */
/**
 * The plain below the volcanoes: dry grass, maguey and nopal, the snowy
 * cones of Popocatépetl and Iztaccíhuatl far off.
 */
// ---- Scattered detail: many small things in one draw call each ----------

/** A seeded random for scenery, so a place looks the same every time it is built. */
function scatterRandom(seed) {
  let state = seed >>> 0;
  return () => {
    state = (Math.imul(state, 1664525) + 1013904223) >>> 0;
    return state / 4294967296;
  };
}

/** Copies of one mesh at `spots` ([x, z, scale, turn]) as a single instanced draw; small things cast no shadow. */
function scatter(geometry, material, spots, { y = 0 } = {}) {
  const mesh = new THREE.InstancedMesh(geometry, material, spots.length);
  const at = new THREE.Object3D();
  spots.forEach(([x, z, scale = 1, turn = 0], index) => {
    at.position.set(x, y * scale, z);
    at.rotation.set(0, turn, 0);
    at.scale.setScalar(scale);
    at.updateMatrix();
    mesh.setMatrixAt(index, at.matrix);
  });
  mesh.receiveShadow = true;
  return mesh;
}

/** `count` spots over a field `half` m across each way, kept off the fighting floor (`keep` half-sizes). */
function fieldSpots(random, count, half, keep, [smallest, largest] = [0.7, 1.3], allowed = () => true) {
  const spots = [];
  while (spots.length < count) {
    const x = (random() * 2 - 1) * half[0];
    const z = (random() * 2 - 1) * half[1];
    if (Math.abs(x) < keep.halfX + 1 && Math.abs(z) < keep.halfZ + 1) continue;
    if (!allowed(x, z)) continue;
    spots.push([x, z, smallest + random() * (largest - smallest), random() * Math.PI * 2]);
  }
  return spots;
}

/** Grass in tufts and stones lying about an open field. */
function fieldLitter(seed, keep, { grass = 0x7a7a3e, stone = 0x8a8478, tufts = 700, stones = 120, half = [40, 32], allowed = () => true } = {}) {
  const random = scatterRandom(seed);
  const tuft = new THREE.ConeGeometry(0.16, 0.38, 5);
  tuft.translate(0, 0.19, 0);
  const rock = new THREE.DodecahedronGeometry(0.28, 0);
  rock.scale(1, 0.55, 0.8);
  rock.translate(0, 0.08, 0);
  return [
    scatter(tuft, new THREE.MeshStandardMaterial({ color: grass, roughness: 1 }), fieldSpots(random, tufts, half, keep, [0.7, 1.3], allowed)),
    scatter(rock, new THREE.MeshStandardMaterial({ color: stone, roughness: 0.95, flatShading: true }), fieldSpots(random, stones, half, keep, [0.5, 1.8], allowed)),
  ];
}

/** An open field for mounted fights: grass, a low rail round the ground, hills far off. */
function buildField(arena = PLACE_ARENAS.field) {
  const place = new THREE.Group();
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.95, ...options });
  place.add(daySky());
  const grass = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = '#6a8a40';
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 22000; index += 1) {
      const shade = Math.random();
      g.fillStyle = `rgba(${70 + shade * 70},${100 + shade * 70},${35 + shade * 30},${0.2 + Math.random() * 0.3})`;
      g.fillRect(Math.random() * w, Math.random() * h, 1, 2 + Math.random() * 4);
    }
  }, [8, 8]);
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(140 + 2 * arena.halfX, 140 + 2 * arena.halfZ), lit(0xffffff, { map: grass }));
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  ground.userData.scenery = 'ground';
  place.add(ground);
  // Rough grass over it, bowing and swaying in the wind (clothwind.js), and a few stones.
  const litter = fieldLitter(59, arena, { grass: 0x5e7a3a, stone: 0x6e6a62, tufts: 1400, stones: 90, half: [arena.halfX + 12, arena.halfZ + 10] });
  swayGrass(litter[0].material, 0.38);
  // (Tagged, with the track below, so the open air's own grass and worn earth can stand in for them: env/index.js ENV_REPLACES.)
  for (const mesh of litter) mesh.userData.scenery = 'litter';
  place.add(...litter);
  // Hoof-churned earth down the middle of the ground.
  const track = new THREE.Mesh(new THREE.PlaneGeometry(arena.halfX * 1.7, arena.halfZ * 0.9), lit(0x7a6a48, { transparent: true, opacity: 0.35 }));
  track.rotation.x = -Math.PI / 2;
  track.position.y = 0.004;
  track.userData.scenery = 'groundmarks';
  place.add(track);
  // The rail round the ground: post-and-rail, posts every 4 m (src/props/rural.js).
  place.add(ruralFieldRail(arena));
  // Low hills all round, far off.
  for (let index = 0; index < 12; index += 1) {
    const angle = (index / 12) * Math.PI * 2;
    const hill = new THREE.Mesh(new THREE.SphereGeometry(12 + Math.random() * 8, 16, 8, 0, Math.PI * 2, 0, Math.PI / 2), lit(0x6d8a45));
    hill.scale.y = 0.22 + Math.random() * 0.18;
    hill.position.set(Math.cos(angle) * (arena.halfX + 22), -0.5, Math.sin(angle) * (arena.halfZ + 30));
    hill.userData.scenery = 'hills';
    place.add(hill);
  }
  return place;
}

/** The open sky and a sea for a level-mode stage (the sea's height is set by the stage: levelmode/terrainview.js). */
function buildStageSky() {
  const place = new THREE.Group();
  place.add(daySky());
  const sea = new THREE.Mesh(new THREE.PlaneGeometry(900, 900), new THREE.MeshStandardMaterial({ color: 0x35586b, roughness: 0.35, metalness: 0.1 }));
  sea.rotation.x = -Math.PI / 2;
  sea.position.y = -8;
  sea.name = 'stage-sea';
  place.add(sea);
  return place;
}

function buildPlain(arena = PLACE_ARENAS.plain) {
  const place = new THREE.Group();
  // On a floor wider than its own (a battle map's) the ground, hills and plants stand that much further out.
  const outX = Math.max(0, arena.halfX - PLACE_ARENAS.plain.halfX);
  const outZ = Math.max(0, arena.halfZ - PLACE_ARENAS.plain.halfZ);
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.92, ...options });
  place.add(daySky());
  const field = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = '#7a7442';
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 18000; index += 1) {
      const shade = Math.random();
      g.fillStyle = `rgba(${100 + shade * 60},${100 + shade * 50},${50 + shade * 30},${0.2 + Math.random() * 0.3})`;
      g.fillRect(Math.random() * w, Math.random() * h, 1, 2 + Math.random() * 4);
    }
  }, [5, 5]);
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(130 + 2 * outX, 130 + 2 * outZ), lit(0xffffff, { map: field }));
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  ground.userData.scenery = 'ground';
  place.add(ground);
  // The volcanoes, snow on their crowns, and a ring of lower hills.
  [[-20, -55, 20, 22], [12, -58, 17, 18]].forEach(([x, z, radius, tall]) => {
    const cone = new THREE.Mesh(new THREE.ConeGeometry(radius, tall, 14), lit(0x55596a));
    cone.position.set(x, tall / 2 - 1, z);
    const snow = new THREE.Mesh(new THREE.ConeGeometry(radius * 0.32, tall * 0.32, 14), lit(0xf2f4f8));
    snow.position.set(x, tall - 1 - tall * 0.16, z);
    cone.userData.scenery = snow.userData.scenery = 'mountains';
    place.add(cone, snow);
  });
  for (let index = 0; index < 10; index += 1) {
    const angle = (index / 10) * Math.PI * 2;
    const hill = new THREE.Mesh(new THREE.ConeGeometry(9 + Math.random() * 6, 4 + Math.random() * 4, 8), lit(0x5f6448));
    hill.position.set(Math.cos(angle) * (52 + outX), 1.5, Math.sin(angle) * (50 + outZ));
    hill.userData.scenery = 'hills';
    place.add(hill);
  }
  // Maguey (a rosette of spiky leaves) and nopal about the field.
  const agave = lit(0x6a8a6a);
  for (let index = 0; index < 22; index += 1) {
    const angle = Math.random() * Math.PI * 2;
    const reach = 17 + Math.random() * 14;
    const plant = new THREE.Group();
    for (let leaf = 0; leaf < 9; leaf += 1) {
      const blade = new THREE.Mesh(new THREE.ConeGeometry(0.09, 1.2, 4), agave);
      const turn = (leaf / 9) * Math.PI * 2;
      blade.position.set(Math.cos(turn) * 0.25, 0.5, Math.sin(turn) * 0.25);
      blade.rotation.set(Math.sin(turn) * 0.6, 0, -Math.cos(turn) * 0.6);
      plant.add(blade);
    }
    plant.position.set(Math.cos(angle) * (reach + outX), 0, Math.sin(angle) * (reach * 0.8 + outZ));
    plant.scale.setScalar(0.8 + Math.random() * 0.8);
    plant.userData.scenery = 'plants';
    place.add(plant);
  }
  // Dry bunch grass and volcanic stones over the plain.
  // (Tagged, so the open air's own grass and stones stand in for them: scenery.js OPEN_AIR.)
  place.add(...fieldLitter(31, arena, { grass: 0x8a8448, stone: 0x5a524a, tufts: 800, stones: 160, half: [50, 40] }).map((mesh) => Object.assign(mesh, { userData: { ...mesh.userData, scenery: 'litter' } })));
  return place;
}

/**
 * The open plains of the horse-archer battles, one builder for the three:
 * each its ground's colour (`ground`: the base and the speckle's channels,
 * low to high, painted in fine strokes), its far hills (`hills`: how many, how
 * high, their colour and how far out, round the floor; flattened domes),
 * what lies about it (`litter`: tufts and stones, render.js fieldLitter) and
 * what stood at its edge (`props`: src/props/plains.js). Like the plain of
 * Mexico, on a battle map's wider floor everything stands that much further out.
 * - mobei: the northern edge of the Gobi, where Wei Qing met the Chanyu (119
 *   BC): short sparse grass on grey-brown gravel, low bare swells and dark far
 *   ridges; no props (the Han stand on the open Gobi, no wagons).
 * - catalaunian: the plain of Champagne (451): summer grass gone green-gold,
 *   rolling, a few woods far off; the ridge the armies fought for beyond the far side.
 * - sarhu: the hills by the Hun River in Liaodong in April (1619): last year's
 *   grass dead and brown, the ground thawing, pine woods on the hills; the Jiefan ridge beyond the far side.
 * - carrhae: the plain south of Carrhae towards Harran in June (53 BC): pale
 *   sand and gravel, camelthorn in low grey-green tufts, a few bare hills far
 *   off; the Parthian camel train behind their end of the floor.
 */
export const OPEN_PLAINS = {
  mobei: {
    ground: { base: '#857a5e', speckle: [[95, 150], [88, 132], [64, 100]], strokes: 16000, repeat: [6, 6] },
    hills: { count: 12, radius: [14, 24], height: [0.12, 0.26], colour: 0x6e664e, distance: [58, 54] },
    litter: { grass: 0x8e8a5a, stone: 0x5e5850, tufts: 700, stones: 260 },
    props: () => [],
  },
  catalaunian: {
    ground: { base: '#7c8a44', speckle: [[100, 165], [110, 165], [40, 75]], strokes: 22000, repeat: [8, 8] },
    hills: { count: 9, radius: [16, 26], height: [0.14, 0.3], colour: 0x6f8444, distance: [62, 60] },
    litter: { grass: 0x9a9a4e, stone: 0x8a8478, tufts: 900, stones: 60 },
    props: (arena) => [plainsRidge(arena), plainsWagonCamp(arena)],
  },
  sarhu: {
    ground: { base: '#8a7e52', speckle: [[100, 150], [95, 140], [60, 95]], strokes: 20000, repeat: [8, 8] },
    hills: { count: 10, radius: [16, 26], height: [0.18, 0.36], colour: 0x5e6a44, distance: [62, 58] },
    litter: { grass: 0x9a8a5a, stone: 0x6e6a60, tufts: 800, stones: 120 },
    props: (arena) => [plainsRidge(arena)],
  },
  carrhae: {
    ground: { base: '#c2ac84', speckle: [[170, 225], [150, 205], [110, 160]], strokes: 14000, repeat: [5, 5] },
    hills: { count: 7, radius: [12, 20], height: [0.1, 0.2], colour: 0xa8906a, distance: [70, 66] },
    litter: { grass: 0x7e8458, stone: 0x9a8a6e, tufts: 260, stones: 220 },
    props: (arena) => [plainsCamelTrain(arena)],
  },
};

function buildOpenPlain(key, arena = PLACE_ARENAS[key]) {
  const spec = OPEN_PLAINS[key];
  const home = PLACE_ARENAS[key];
  const place = new THREE.Group();
  const outX = Math.max(0, arena.halfX - home.halfX);
  const outZ = Math.max(0, arena.halfZ - home.halfZ);
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.95, ...options });
  place.add(daySky());
  const { base, speckle, strokes, repeat } = spec.ground;
  const texture = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = base;
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < strokes; index += 1) {
      const shade = Math.random();
      const [r, gr, b] = speckle.map(([low, high]) => Math.round(low + shade * (high - low)));
      g.fillStyle = `rgba(${r},${gr},${b},${0.2 + Math.random() * 0.3})`;
      g.fillRect(Math.random() * w, Math.random() * h, 1, 2 + Math.random() * 4);
    }
  }, repeat);
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(150 + 2 * outX, 150 + 2 * outZ), lit(0xffffff, { map: texture }));
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  ground.userData.scenery = 'ground';
  place.add(ground);
  const hills = spec.hills;
  for (let index = 0; index < hills.count; index += 1) {
    const angle = ((index + 0.5) / hills.count) * Math.PI * 2;
    const radius = hills.radius[0] + Math.random() * (hills.radius[1] - hills.radius[0]);
    const hill = new THREE.Mesh(new THREE.SphereGeometry(radius, 16, 8, 0, Math.PI * 2, 0, Math.PI / 2), lit(hills.colour));
    hill.scale.y = hills.height[0] + Math.random() * (hills.height[1] - hills.height[0]);
    hill.position.set(Math.cos(angle) * (hills.distance[0] + outX), -0.5, Math.sin(angle) * (hills.distance[1] + outZ));
    hill.userData.scenery = 'hills';
    place.add(hill);
  }
  const litter = fieldLitter(key.length * 7 + 3, arena, { ...spec.litter, half: [55 + outX, 45 + outZ] });
  // (Tagged as the field's are, so where the place is drawn as open air its own grass and stones stand in: scenery.js OPEN_AIR.)
  for (const mesh of litter) mesh.userData.scenery = 'litter';
  place.add(...litter);
  const props = spec.props(arena);
  if (props.length) place.add(...props);
  return place;
}

/**
 * A sandy shore by the sea: the beach, the water to the horizon, and behind
 * the fighting either a fort of red brick with bastions (Zeelandia) or a
 * coastal village of whitewashed houses under grey tile (Zhejiang).
 */
function buildCoast({ fort }) {
  const place = new THREE.Group();
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.92, ...options });
  place.add(daySky());
  const sandTexture = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = '#a8966a';
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 16000; index += 1) {
      const shade = Math.random();
      g.fillStyle = `rgba(${150 + shade * 40},${132 + shade * 40},${92 + shade * 30},${0.25 + Math.random() * 0.3})`;
      g.fillRect(Math.random() * w, Math.random() * h, 2, 2);
    }
  }, [5, 5]);
  const sand = new THREE.Mesh(new THREE.PlaneGeometry(70, 130), lit(0xffffff, { map: sandTexture }));
  sand.rotation.x = -Math.PI / 2;
  sand.position.x = -10;
  sand.receiveShadow = true;
  sand.userData.scenery = 'ground';
  place.add(sand);
  const sea = new THREE.Mesh(new THREE.PlaneGeometry(140, 140), new THREE.MeshStandardMaterial({ color: 0x2f6a8a, roughness: 0.25, metalness: 0.1 }));
  sea.rotation.x = -Math.PI / 2;
  sea.position.set(95, -0.05, 0);
  place.add(sea);
  let fortTick = null;
  if (fort) {
    // Fort Zeelandia on its rise: brick curtains and bastions, the gate toward the fight, the Company's flag (src/props/coast.js).
    const zeelandia = coastFort();
    zeelandia.group.position.set(-8, 0, -42);
    place.add(zeelandia.group);
    fortTick = zeelandia.tick;
    // Gabions (earth-filled wicker baskets) thrown up before the fort, and palms along the shore.
    const gabions = Array.from({ length: 14 }, (_, index) => [-20 + index * 1.25, -16 - (index % 2) * 0.5, 1, 0]);
    const random = scatterRandom(83);
    // Palms on the open sand: none inside the fort's walls (x −21…5, z −55…−29).
    const palms = [];
    while (palms.length < 18) {
      const spot = [-38 + random() * 52, (random() < 0.5 ? -1 : 1) * (14 + random() * 40), 0.8 + random() * 0.5, random() * 6];
      if (spot[0] > -21 && spot[0] < 5 && spot[1] > -55 && spot[1] < -29) continue;
      palms.push(spot);
    }
    place.add(...coastGabions(gabions), ...coastPalms(palms));
  } else {
    // A fishing village of the Zhejiang coast: whitewashed houses under grey tile, sampans drawn up, nets drying, a pier.
    const houses = Array.from({ length: 9 }, (_, index) => [-30 + (index % 3) * 8, -30 + Math.floor(index / 3) * 9 + (index % 2) * 2]);
    place.add(...coastHouses(houses));
    place.add(...coastSampans(Array.from({ length: 4 }, (_, index) => [24, -12 + index * 7, 0.3])));
    place.add(...coastNetRacks([[14, -22], [17, -24], [14, 22]]));
    place.add(...coastPier({ x0: 23, x1: 39, z: 24, width: 2.6, deck: 0.75 }));
  }
  // The shore: the wet sand the tide left, the surf breaking along it.
  const shoreX = 25;
  const wetSand = new THREE.Mesh(new THREE.PlaneGeometry(5, 130), lit(0x7c6c4c, { roughness: 0.5 }));
  wetSand.rotation.x = -Math.PI / 2;
  wetSand.position.set(shoreX - 2.4, 0.01, 0);
  wetSand.receiveShadow = true;
  const foamMaterial = new THREE.MeshBasicMaterial({ color: 0xf2f6f4, transparent: true, opacity: 0.55, depthWrite: false });
  const surf = [0, 1].map((line) => {
    const foam = new THREE.Mesh(new THREE.PlaneGeometry(0.6 + line * 0.5, 130), foamMaterial);
    foam.rotation.x = -Math.PI / 2;
    foam.position.set(shoreX + 0.4 + line * 2.2, -0.02 + 0.01 * line, 0);
    return foam;
  });
  place.add(wetSand, ...surf);
  const random = scatterRandom(fort ? 61 : 67);
  const keep = PLACE_ARENAS[fort ? 'coastFort' : 'coastVillage'];
  // Rocks and driftwood along the tide line; tufts of beach grass up the sand.
  const rock = new THREE.DodecahedronGeometry(0.45, 0);
  rock.scale(1, 0.6, 0.85);
  const rocks = Array.from({ length: 40 }, () => [shoreX - 6 + random() * 8, (random() * 2 - 1) * 60, 0.4 + random() * 1.6, random() * 6]);
  const log = new THREE.CylinderGeometry(0.12, 0.16, 2.4, 6);
  log.rotateZ(Math.PI / 2);
  log.translate(0, 0.12, 0);
  const driftwood = Array.from({ length: 14 }, () => [shoreX - 5 + random() * 4, (random() * 2 - 1) * 55, 0.6 + random() * 0.8, random() * Math.PI]);
  place.add(
    scatter(rock, lit(0x6a645a, { flatShading: true }), rocks),
    scatter(log, lit(0x8a7a62), driftwood),
    // Beach grass stays on the dry sand, short of the tide line.
    ...fieldLitter(fort ? 71 : 73, keep, { grass: 0x8a9a4a, stone: 0x9a8e74, tufts: 500, stones: 60, half: [40, 48], allowed: (x) => x < shoreX - 5 }),
  );
  // Ships at anchor, rising and rolling on the swell: Dutch fluyts off the fort, junks off the village. Near enough to
  // stand inside the camera's 60 m reach from the fight; shown whole or not at all, the open sea drawn on beyond that
  // reach to the horizon (coastFarPlaneGuard).
  const ships = [];
  const rig = coastShipMaterials(fort);
  for (const [x, z, masts] of fort ? [[38, -24, 3], [44, 15, 3], [50, -5, 2]] : [[40, -18, 2], [46, 12, 2]]) {
    const ship = coastShip({ dutch: fort, masts, materials: rig });
    ship.position.set(x, 0, z);
    ship.rotation.y = 0.4 + x * 0.01;
    ship.userData.phase = x * 0.13;
    ships.push(ship);
    place.add(ship);
  }
  const guard = coastFarPlaneGuard(ships);
  place.add(...guard);
  // The shore joins the open air (env/config.js PLACE_ENV.coastFort, .coastVillage): there the camera sees to the
  // horizon, so the beach runs on inland and along the shore and the sea out to it (drawn only then: under the other
  // looks the painted band stands for the far sea, and stands down here), and the air is told of the sun's own
  // shadow map (joinOpenAir).
  const beyond = [];
  const farSand = new THREE.Mesh(new THREE.PlaneGeometry(9000, 9000), lit(0xa8966a));
  farSand.rotation.x = -Math.PI / 2;
  farSand.position.set(shoreX - 4500, -0.03, 0);
  farSand.receiveShadow = true;
  const farSea = new THREE.Mesh(new THREE.PlaneGeometry(9000, 9000), sea.material);
  farSea.rotation.x = -Math.PI / 2;
  farSea.position.set(shoreX + 4500, -0.06, 0);
  beyond.push(farSand, farSea);
  for (const mesh of beyond) mesh.visible = false;
  place.add(...beyond);
  const shownIn = joinOpenAir(place, fort ? 'coastFort' : 'coastVillage');
  place.userData.tick = (time) => {
    const open = Boolean(shownIn()?.env?.on);
    for (const mesh of beyond) mesh.visible = open;
    guard[1].visible = !open;
    for (const ship of ships) {
      ship.position.y = Math.sin(time * 0.7 + ship.userData.phase) * 0.18;
      ship.rotation.z = Math.sin(time * 0.55 + ship.userData.phase) * 0.03;
    }
    surf[0].material.opacity = 0.45 + 0.15 * Math.sin(time * 0.9);
    fortTick?.(time);
  };
  return place;
}

/**
 * The breach in the Order of St John's walls (Rhodes 1522, Senglea 1565): dry Mediterranean ground before a curtain of pale
 * limestone with its bastion, tower and ditch (props/hospitaller.js), the town's houses behind it, the sea calm and blue off
 * to the side, cypress, olive and garrigue about the country. The fight is in the ditch at the foot of the breach; the
 * breach's stubs are the level's works (scenarios.js breachWorks), standing in the curtain's line.
 */
function buildHospitallerFort(arena = PLACE_ARENAS.hospitallerFort) {
  const place = new THREE.Group();
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.95, ...options });
  place.add(daySky());
  const earth = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = '#a8916a';
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 18000; index += 1) {
      const shade = Math.random();
      g.fillStyle = `rgba(${150 + shade * 50},${128 + shade * 44},${90 + shade * 34},${0.2 + Math.random() * 0.3})`;
      g.fillRect(Math.random() * w, Math.random() * h, 1 + Math.random() * 3, 1 + Math.random() * 3);
    }
  }, [8, 8]);
  const seaZ = -HOSPITALLER_PLAN.reach - 2;
  const span = 150 + HOSPITALLER_PLAN.reach;
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(240, span), lit(0xffffff, { map: earth }));
  ground.rotation.x = -Math.PI / 2;
  ground.position.z = seaZ + span / 2;
  ground.receiveShadow = true;
  ground.userData.scenery = 'ground';
  place.add(ground);
  const sea = new THREE.Mesh(new THREE.PlaneGeometry(400, 200), new THREE.MeshStandardMaterial({ color: 0x24668e, roughness: 0.2, metalness: 0.1 }));
  sea.rotation.x = -Math.PI / 2;
  sea.position.set(0, -0.05, seaZ - 100);
  place.add(sea);
  const walls = hospitallerWalls();
  place.add(walls.group);
  // The town behind the walls: limestone houses under low roofs, a church (hillTown).
  place.add(...hillTown({ at: [-120, 10], seed: 1522 }));
  // The country: none on the fight's floor, in the ditch, under the walls or in the sea.
  const random = scatterRandom(1565);
  const face = HOSPITALLER_PLAN.line;
  const keep = { halfX: Math.max(arena.halfX, 26), halfZ: Math.max(arena.halfZ, 10) + 2 };
  const clear = (x, z) => {
    if (z < seaZ + 3) return false;
    if (Math.abs(x) < keep.halfX && Math.abs(z) < keep.halfZ) return false;
    // The walls, the ditch and the counterscarp's bank; the bastion out at +z.
    if (x > face - 12 && x < face + HOSPITALLER_PLAN.ditch + 10) return false;
    if (x > face - 12 && x < face + HOSPITALLER_PLAN.salient + 4 && Math.abs(z - HOSPITALLER_PLAN.bastion) < 14) return false;
    // The town's ground behind the walls is its own.
    return x > -60 || Math.abs(z) > 60;
  };
  const spots = (count, half, [from, to]) => {
    const out = [];
    let tries = 0;
    while (out.length < count && tries < count * 40) {
      tries += 1;
      const x = (random() * 2 - 1) * half[0];
      const z = (random() * 2 - 1) * half[1];
      if (clear(x, z)) out.push([x, z, from + random() * (to - from), random() * Math.PI * 2]);
    }
    return out;
  };
  const cypress = spots(26, [80, 70], [0.7, 1.2]);
  // A row of cypress along a garden wall out in the country, as they were planted by a chapel or a villa.
  for (let index = 0; index < 7; index += 1) cypress.push([32 + index * 4.2, 24 + (index % 2) * 0.3, 0.9 + random() * 0.2, 0]);
  place.add(...hospitallerPlants({ cypress, olive: spots(40, [90, 70], [0.7, 1.15]), scrub: spots(420, [70, 60], [0.6, 1.5]) }));
  place.add(...fieldLitter(1522, keep, { grass: 0xa49a5c, stone: 0xc8b890, tufts: 500, stones: 140, half: [60, 55], allowed: (x, z) => z > seaZ + 2 }).map((mesh) => Object.assign(mesh, { userData: { ...mesh.userData, scenery: 'litter' } })));
  // Low hills inland, dry and stony.
  for (let index = 0; index < 8; index += 1) {
    const angle = -0.2 + (index / 8) * Math.PI * 1.1;
    const hill = new THREE.Mesh(new THREE.ConeGeometry(14 + random() * 8, 4 + random() * 4, 8), lit(0xa09068));
    hill.position.set(Math.cos(angle) * 85, 1, Math.sin(angle) * 70);
    hill.userData.scenery = 'hills';
    place.add(hill);
  }
  // Under the open air (env/config.js PLACE_ENV.hospitallerFort) the camera sees to the horizon: the land runs on inland and
  // the sea out to it there (drawn only then).
  const farLandPlane = new THREE.Mesh(new THREE.PlaneGeometry(9000, 9000), lit(0xa8916a));
  farLandPlane.rotation.x = -Math.PI / 2;
  farLandPlane.position.set(0, -0.03, seaZ + 4500);
  farLandPlane.receiveShadow = true;
  const farSea = new THREE.Mesh(new THREE.PlaneGeometry(9000, 9000), sea.material);
  farSea.rotation.x = -Math.PI / 2;
  farSea.position.set(0, -0.06, seaZ - 4500);
  const beyond = [farLandPlane, farSea];
  for (const mesh of beyond) mesh.visible = false;
  place.add(...beyond);
  const shownIn = joinOpenAir(place, 'hospitallerFort');
  place.userData.tick = (time) => {
    const open = Boolean(shownIn()?.env?.on);
    for (const mesh of beyond) mesh.visible = open;
    walls.tick(time);
  };
  return place;
}

function buildSengoku(arena = PLACE_ARENAS.sengoku) {
  const place = new THREE.Group();
  // On a floor wider than its own (a battle map's) the ground, mountains and pines stand that much further out.
  const outX = Math.max(0, arena.halfX - PLACE_ARENAS.sengoku.halfX);
  const outZ = Math.max(0, arena.halfZ - PLACE_ARENAS.sengoku.halfZ);
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.92, ...options });
  const shaded = (mesh) => {
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    return mesh;
  };
  place.add(daySky());
  // Grass in autumn, trampled to earth across the middle.
  const field = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = '#7d8a4a';
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 20000; index += 1) {
      const shade = Math.random();
      g.fillStyle = `rgba(${110 + shade * 70},${120 + shade * 60},${50 + shade * 30},${0.2 + Math.random() * 0.3})`;
      g.fillRect(Math.random() * w, Math.random() * h, 1, 2 + Math.random() * 5);
    }
    for (let index = 0; index < 60; index += 1) {
      g.fillStyle = `rgba(110,88,58,${0.12 + Math.random() * 0.2})`;
      g.beginPath();
      g.ellipse(w * (0.2 + Math.random() * 0.6), h * (0.3 + Math.random() * 0.4), 20 + Math.random() * 90, 10 + Math.random() * 40, Math.random() * 3, 0, Math.PI * 2);
      g.fill();
    }
  }, [5, 5]);
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(110 + 2 * outX, 110 + 2 * outZ), lit(0xffffff, { map: field }));
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  ground.userData.scenery = 'ground';
  place.add(ground);
  // Mountains, far off.
  for (let index = 0; index < 12; index += 1) {
    const angle = (index / 12) * Math.PI * 2 + 0.2;
    const mountain = new THREE.Mesh(new THREE.ConeGeometry(10 + Math.random() * 6, 9 + Math.random() * 7, 7), lit(0x6a7a88));
    mountain.position.set(Math.cos(angle) * (46 + outX), 3, Math.sin(angle) * (44 + outZ));
    mountain.userData.scenery = 'mountains';
    place.add(mountain);
  }
  // Pines about the field.
  const needles = lit(0x2a4430);
  const bark = lit(0x4a3626);
  for (let index = 0; index < 18; index += 1) {
    const angle = (index / 18) * Math.PI * 2 + Math.random() * 0.2;
    const reach = 19 + Math.random() * 9;
    const tree = new THREE.Group();
    const trunk = new THREE.Mesh(new THREE.CylinderGeometry(0.18, 0.28, 3.2, 6), bark);
    trunk.position.y = 1.6;
    tree.add(trunk);
    for (let tier = 0; tier < 3; tier += 1) {
      const crown = shaded(new THREE.Mesh(new THREE.ConeGeometry(1.8 - tier * 0.45, 1.6, 7), needles));
      crown.position.y = 3 + tier * 1.05;
      tree.add(crown);
    }
    tree.position.set(Math.cos(angle) * (reach + outX), 0, Math.sin(angle) * (reach * 0.8 + outZ));
    tree.scale.setScalar(0.8 + Math.random() * 0.6);
    tree.userData.scenery = 'trees';
    place.add(tree);
  }
  // Each side's camp: the curtain with its crest, and its banners.
  const crestCurtain = (crest) => paintedTexture(512, 128, (g, w, h) => {
    g.fillStyle = '#efeadc';
    g.fillRect(0, 0, w, h);
    g.fillStyle = 'rgba(30,30,34,0.85)';
    for (const y of [h * 0.08, h * 0.88]) g.fillRect(0, y, w, h * 0.06);
    for (let x = w / 6; x < w; x += w / 3) {
      g.beginPath();
      g.arc(x, h / 2, h * 0.24, 0, Math.PI * 2);
      g.fillStyle = crest;
      g.fill();
      g.fillStyle = '#efeadc';
      g.beginPath();
      g.arc(x, h / 2, h * 0.12, 0, Math.PI * 2);
      g.fill();
    }
  });
  // Nobori: tall narrow banners, the side's colour with a white crest.
  const bannerArt = (colour) => paintedTexture(64, 256, (g, w, h) => {
    g.fillStyle = colour;
    g.fillRect(0, 0, w, h);
    g.fillStyle = '#efeadc';
    g.beginPath();
    g.arc(w / 2, h * 0.18, w * 0.3, 0, Math.PI * 2);
    g.fill();
    g.fillRect(w * 0.42, h * 0.32, w * 0.16, h * 0.6);
  });
  // The curtains, the banners on their poles, and a bamboo palisade along both flanks, gapped (src/props/rural.js).
  // (Not where a level fought here has no camps: its floor's `camps` false, Agincourt in this valley.)
  if (arena.camps !== false) place.add(ruralSengokuCamps({
    sides: [[-1, '#b3161b'], [1, '#1f3f8a']],
    // (Beyond the floor's ends and flanks, whatever its size: 14.5 and 9.5 m on the place's own.)
    curtainX: arena.halfX + 3.5,
    curtainArt: crestCurtain,
    bannerArt,
    banners: (side) => Array.from({ length: 7 }, (_, index) => [side * (arena.halfX + 1.4 + (index % 2) * 0.8), (index - 3) * (arena.halfZ + 2) / 3]),
    palisadeZ: [-(arena.halfZ + 2.5), arena.halfZ + 2.5],
    curtainLength: 2 * arena.halfZ,
    palisadeSpan: arena.halfX,
  }));
  // Autumn grass in tufts and field stones beyond the trampled ground.
  const litter = fieldLitter(47, arena, { grass: 0x8a7a3a, stone: 0x86827a, tufts: 900, stones: 140, half: [45, 38] });
  for (const mesh of litter) mesh.userData.scenery = 'litter';
  place.add(...litter);
  return place;
}

// ---- The battlefields of 1415 and 1503 (their fieldworks are drawn over them: worksview.js) ----

/**
 * Agincourt on 25 October 1415: fresh ploughland under a low grey sky after a night of rain, the woods of
 * Agincourt and Tramecourt closing the field on either hand (drawn from the level's works, as the physics has
 * them), a hamlet's roofs and a church tower beyond, low bare ridges round. The mud of the field itself is the
 * works' (its surface over the ground).
 */
/**
 * A place that draws itself joins the open air (env/config.js PLACE_ENV[key], `own`): when it is shown the air is
 * told of the sun's own shadow map, so its walls and roofs shade the haze and what falls as they shade the ground.
 * What the place already does when it is shown (`userData.bind`) is kept. Returns a function giving the view it
 * was last shown in (null before that), for a place that draws something only in the open air.
 */
function joinOpenAir(place, key, { land = null } = {}) {
  const before = place.userData.bind;
  let shown = null;
  place.userData.bind = (view) => {
    before?.(view);
    shown = view;
    const shadow = view.lights.sun.shadow;
    PLACE_ENV[key].sunMap = { matrix: shadow.matrix, texture: () => shadow.map?.texture ?? null };
  };
  if (land) {
    // The country round it, seen over its roofs and down its streets where the camera sees that far (farLand): in
    // the open air only, where the place's own near hills (tagged `scenery: 'hills'`, made for a camera that saw
    // sixty metres) stand down for it.
    const far = farLand(land);
    far.visible = false;
    place.add(far);
    const near = [];
    place.traverse((object) => {
      if (object.userData.scenery === 'hills' || object.userData.scenery === 'mountains') near.push(object);
    });
    const tick = place.userData.tick;
    place.userData.tick = (...args) => {
      tick?.(...args);
      const open = Boolean(shown?.env?.on);
      far.visible = open;
      for (const object of near) object.visible = !open;
    };
  }
  return () => shown;
}

/**
 * The country round a place that draws itself, as one mesh: level ground from `from` m out (the place's own ground
 * ends before that) rising over `foot` m into hills that stand `height` m at the most by `to` m, their rolls
 * `length` m long (`ridged`: sharp crests, a mountain range; else rounded downs). Coloured by what grows on it:
 * `fields` on the level, `wood` on the slopes, `rock` on the steepest and highest ground, `snow` above the height
 * that names (m; left out: none). It takes the open air's haze as everything of the place does (setPlace), which
 * is what sets the ranges one behind another.
 */
function farLand({ seed, from, to, foot, height, length, ridged = false, fields, wood, rock, snow = null }) {
  const rings = 56;
  const spokes = 220;
  const positions = [];
  const colours = [];
  const tint = new THREE.Color();
  const [low, mid, high, white] = [new THREE.Color(fields), new THREE.Color(wood), new THREE.Color(rock), new THREE.Color(0xf2f4f8)];
  const heightAt = (x, z, r) => {
    const rise = Math.min(1, Math.max(0, (r - from) / foot));
    const eased = rise * rise * (3 - 2 * rise);
    const far = Math.min(1, (r - from) / (to - from));
    const roll = envFbm(x / length, z / length, seed, 5, ridged);
    const small = envFbm(x / (length * 0.18), z / (length * 0.18), seed + 31, 3, false) - 0.5;
    return eased * height * (0.25 + 0.75 * far) * Math.max(0, (ridged ? roll : roll * 1.3 - 0.15) + small * 0.16);
  };
  for (let ring = 0; ring <= rings; ring += 1) {
    // (Rings closer together near the place, where a slope is seen from below.)
    const t = ring / rings;
    const r = from + (to - from) * t * t;
    for (let spoke = 0; spoke <= spokes; spoke += 1) {
      const angle = (spoke / spokes) * Math.PI * 2;
      const x = Math.cos(angle) * r;
      const z = Math.sin(angle) * r;
      const y = heightAt(x, z, r);
      positions.push(x, y - 0.12, z);
      const slope = Math.abs(heightAt(x + 6, z, r) - y) + Math.abs(heightAt(x, z + 6, r) - y);
      const patch = envValueNoise(x / 90, z / 90, seed + 77);
      const wooded = Math.min(1, Math.max(0, y / (height * 0.06)) * (0.55 + 0.6 * patch));
      const bare = Math.min(1, Math.max(0, (slope / 6 - 0.55) * 2.2) + Math.max(0, y / height - 0.55) * 1.6);
      tint.copy(low).lerp(mid, wooded).lerp(high, bare);
      if (snow !== null) tint.lerp(white, Math.min(1, Math.max(0, (y - snow) / (height * 0.08) + (patch - 0.5))));
      // (Fields in strips and patches on the level: a lighter and a darker crop.)
      if (wooded < 0.3) tint.multiplyScalar(0.86 + 0.28 * envValueNoise(x / 38, z / 14, seed + 5));
      colours.push(tint.r, tint.g, tint.b);
    }
  }
  const indices = [];
  for (let ring = 0; ring < rings; ring += 1) {
    for (let spoke = 0; spoke < spokes; spoke += 1) {
      const a = ring * (spokes + 1) + spoke;
      const b = a + spokes + 1;
      indices.push(a, a + 1, b, b, a + 1, b + 1);
    }
  }
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geometry.setAttribute('color', new THREE.Float32BufferAttribute(colours, 3));
  geometry.setIndex(indices);
  geometry.computeVertexNormals();
  const mesh = new THREE.Mesh(geometry, new THREE.MeshStandardMaterial({ color: 0xffffff, vertexColors: true, roughness: 1 }));
  mesh.receiveShadow = true;
  mesh.name = 'far-land';
  return mesh;
}

function buildAgincourt(arena = PLACE_ARENAS.agincourt) {
  const place = new THREE.Group();
  const outX = Math.max(0, arena.halfX - PLACE_ARENAS.agincourt.halfX);
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.95, ...options });
  place.add(greySky());
  const field = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = '#5c4a34';
    g.fillRect(0, 0, w, h);
    // Furrows, and the stubble and weeds of the field's edges.
    for (let row = 0; row < 120; row += 1) {
      g.fillStyle = `rgba(40,30,20,${0.25 + Math.random() * 0.2})`;
      g.fillRect(0, (row / 120) * h, w, 2 + Math.random() * 3);
    }
    for (let index = 0; index < 14000; index += 1) {
      const shade = Math.random();
      g.fillStyle = `rgba(${70 + shade * 50},${60 + shade * 40},${36 + shade * 26},${0.2 + Math.random() * 0.3})`;
      g.fillRect(Math.random() * w, Math.random() * h, 1, 2 + Math.random() * 4);
    }
  }, [10, 10]);
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(140 + 2 * outX, 120), lit(0xffffff, { map: field }));
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  ground.userData.scenery = 'ground';
  place.add(ground);
  // Low bare ridges, far off in the murk.
  for (let index = 0; index < 12; index += 1) {
    const angle = (index / 12) * Math.PI * 2;
    const hill = new THREE.Mesh(new THREE.SphereGeometry(14 + Math.random() * 8, 16, 8, 0, Math.PI * 2, 0, Math.PI / 2), lit(0x5a5e48));
    hill.scale.y = 0.18 + Math.random() * 0.12;
    hill.position.set(Math.cos(angle) * (55 + outX), -0.5, Math.sin(angle) * 50);
    hill.userData.scenery = 'hills';
    place.add(hill);
  }
  // Beyond the French end: the hamlet of Agincourt's roofs and its church tower in the grey.
  const thatch = lit(0x6a5a3c);
  const wall = lit(0xb0a690);
  for (let index = 0; index < 6; index += 1) {
    const house = new THREE.Mesh(new THREE.BoxGeometry(5, 3, 4), wall);
    house.position.set(-arena.halfX - 14 - (index % 3) * 6, 1.5, -10 + index * 4.5);
    const roof = new THREE.Mesh(new THREE.ConeGeometry(4, 2.6, 4), thatch);
    roof.rotation.y = Math.PI / 4;
    roof.position.set(house.position.x, 4.3, house.position.z);
    place.add(house, roof);
  }
  const tower = new THREE.Mesh(new THREE.BoxGeometry(3, 11, 3), lit(0x9a9484));
  tower.position.set(-arena.halfX - 22, 5.5, 6);
  const spire = new THREE.Mesh(new THREE.ConeGeometry(2.3, 5, 4), lit(0x4a4a4e));
  spire.rotation.y = Math.PI / 4;
  spire.position.set(tower.position.x, 13.5, 6);
  place.add(tower, spire);
  // Tufts of stubble and a few stones beyond the plough.
  // (Tagged, so the open air's own grass and stones stand in for them: scenery.js OPEN_AIR.)
  place.add(...fieldLitter(83, arena, { grass: 0x6a6a3a, stone: 0x7a766c, tufts: 500, stones: 80, half: [55, 45] }).map((mesh) => Object.assign(mesh, { userData: { ...mesh.userData, scenery: 'litter' } })));
  return place;
}

/**
 * The Last Gate's field: trodden wet earth before a castle's gate, rain standing in its hollows (the arena's works: lastgate.js),
 * the woods close on either hand, low bare ridges far off in the mist, a cold grey sky. The ground's own texture is the classic
 * look's; the realistic looks draw it over (ground/painted.js `lastgate`: wet earth, worn cobbles by the gate, the puddles' dark rims).
 */
function buildLastGateField(arena = PLACE_ARENAS.lastgate) {
  const place = new THREE.Group();
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.95, ...options });
  place.add(greySky());
  const earth = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = '#463a2e';
    g.fillRect(0, 0, w, h);
    // Trodden earth: dark wet patches, clods, foot-churned streaks.
    for (let index = 0; index < 220; index += 1) {
      g.fillStyle = `rgba(${22 + Math.random() * 20},${20 + Math.random() * 16},${16 + Math.random() * 12},${0.2 + Math.random() * 0.25})`;
      g.beginPath();
      g.ellipse(Math.random() * w, Math.random() * h, 8 + Math.random() * 40, 5 + Math.random() * 24, Math.random() * 3, 0, Math.PI * 2);
      g.fill();
    }
    for (let index = 0; index < 12000; index += 1) {
      const shade = Math.random();
      g.fillStyle = `rgba(${60 + shade * 44},${52 + shade * 36},${40 + shade * 26},${0.2 + Math.random() * 0.3})`;
      g.fillRect(Math.random() * w, Math.random() * h, 1 + Math.random() * 2, 1 + Math.random() * 3);
    }
  }, [12, 12]);
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(140, 120), lit(0xffffff, { map: earth, roughness: 0.8 }));
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  ground.userData.scenery = 'ground';
  place.add(ground);
  for (let index = 0; index < 12; index += 1) {
    const angle = (index / 12) * Math.PI * 2;
    const hill = new THREE.Mesh(new THREE.SphereGeometry(14 + Math.random() * 8, 16, 8, 0, Math.PI * 2, 0, Math.PI / 2), lit(0x4e544a));
    hill.scale.y = 0.18 + Math.random() * 0.12;
    hill.position.set(Math.cos(angle) * 55, -0.5, Math.sin(angle) * 50);
    hill.userData.scenery = 'hills';
    place.add(hill);
  }
  // (Tagged, so the open air's own grass and stones stand in for them: scenery.js OPEN_AIR.)
  place.add(...fieldLitter(97, arena, { grass: 0x5a5a36, stone: 0x6e6a62, tufts: 300, stones: 120, half: [45, 38] }).map((mesh) => Object.assign(mesh, { userData: { ...mesh.userData, scenery: 'litter' } })));
  return place;
}

/**
 * The x ranges the ditches of an arena's works cut through its ground (each ditch along z, straight or wandering: the box
 * round all it digs and lays bare, physics/fieldworks.js; worksview.js draws its strip), from west to east.
 */
function ditchStrips(arena) {
  return (worksOf(arena)?.ditches ?? []).map((ditch) => [...ditch.box.x]).sort((a, b) => a[0] - b[0]);
}

/**
 * Cerignola at dusk on 28 April 1503: an Apulian slope of vineyards and olives, the vines in their rows on
 * stakes behind the Spanish line, the low sun warm over the plain, the town on its hill beyond. The ditch and its
 * bank (the level's works: worksview.js draws their ground) cross the field: the field's own ground is left open
 * over them.
 */
function buildCerignola(arena = PLACE_ARENAS.cerignola) {
  const place = new THREE.Group();
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.93, ...options });
  place.add(daySky());
  const field = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = '#7a6a44';
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 18000; index += 1) {
      const shade = Math.random();
      g.fillStyle = `rgba(${110 + shade * 50},${100 + shade * 46},${56 + shade * 30},${0.2 + Math.random() * 0.3})`;
      g.fillRect(Math.random() * w, Math.random() * h, 1, 2 + Math.random() * 4);
    }
  }, [8, 8]);
  // The field's ground, either side of the ditches' strips (each along z: worksview.js draws the strip itself).
  const reach = 75;
  let from = -reach;
  const cuts = [...ditchStrips(arena), [reach, reach]];
  for (const [start, end] of cuts) {
    if (start - from > 0.01) {
      const ground = new THREE.Mesh(new THREE.PlaneGeometry(start - from, 2 * reach), lit(0xffffff, { map: field }));
      ground.rotation.x = -Math.PI / 2;
      ground.position.x = (start + from) / 2;
      ground.receiveShadow = true;
      ground.userData.scenery = 'ground';
      place.add(ground);
    }
    from = end;
  }
  // The vineyard behind the Spanish: rows of vines on their stakes, from behind the line up the slope.
  // (A vine trained on its stake in April: a leafy head a little over knee height, the row's stakes standing above it.)
  const vine = new THREE.IcosahedronGeometry(0.34, 1);
  vine.scale(1, 0.75, 1.5);
  vine.translate(0, 0.7, 0);
  const vines = [];
  for (let x = arena.halfX * 0.55; x < arena.halfX + 30; x += 2.2) for (let z = -40; z < 40; z += 1.4) if (x > arena.halfX + 1 || Math.abs(z) > arena.halfZ + 1.5) vines.push([x, z, 0.8 + Math.random() * 0.4, Math.random() * 6]);
  const vineyard = scatter(vine, lit(0x44602a), vines);
  const stake = new THREE.CylinderGeometry(0.025, 0.03, 1.5, 5);
  stake.translate(0, 0.75, 0);
  const stakes = scatter(stake, lit(0x6a5a44), vines.map(([x, z]) => [x, z, 1, 0]));
  stakes.userData.onLand = true;
  place.add(stakes);
  // (On the land where it rolls beyond the floor: env/index.js envSettle.)
  vineyard.userData.onLand = true;
  place.add(vineyard);
  // Olive trees about the slope, silver-green.
  const random = scatterRandom(91);
  for (let index = 0; index < 26; index += 1) {
    const angle = random() * Math.PI * 2;
    const distance = 22 + random() * 18;
    const x = Math.cos(angle) * distance;
    const z = Math.sin(angle) * distance * 0.9;
    if (Math.abs(x) < arena.halfX + 2 && Math.abs(z) < arena.halfZ + 2) continue;
    const tree = new THREE.Group();
    const trunk = new THREE.Mesh(new THREE.CylinderGeometry(0.18, 0.32, 1.8, 6), lit(0x5a4a38));
    trunk.position.y = 0.9;
    const crown = new THREE.Mesh(new THREE.IcosahedronGeometry(1.8, 1), lit(0x7a8a6a, { flatShading: true }));
    crown.scale.y = 0.7;
    crown.position.y = 2.4;
    tree.add(trunk, crown);
    tree.position.set(x, 0, z);
    tree.userData.scenery = 'trees';
    place.add(tree);
  }
  // The town of Cerignola on its rise beyond the vines, warm stone in the low sun (hillTown below); low hills round the plain.
  place.add(...hillTown({ at: [arena.halfX + 150, -30], seed: 91 }));
  for (let index = 0; index < 10; index += 1) {
    const angle = (index / 10) * Math.PI * 2;
    const hill = new THREE.Mesh(new THREE.ConeGeometry(12 + Math.random() * 6, 3 + Math.random() * 3, 8), lit(0x8a8a5a));
    hill.position.set(Math.cos(angle) * 62, 1, Math.sin(angle) * 56);
    hill.userData.scenery = 'hills';
    place.add(hill);
  }
  // (Tagged, so the open air's own grass and stones stand in for them: scenery.js OPEN_AIR.)
  place.add(...fieldLitter(97, arena, { grass: 0x8a8a48, stone: 0x9a8e74, tufts: 600, stones: 100, half: [50, 40] }).map((mesh) => Object.assign(mesh, { userData: { ...mesh.userData, scenery: 'litter' } })));
  return place;
}

/**
 * A small southern hill town seen from the fields below it: houses of pale limestone and limewash under low
 * roofs of red clay tile, packed along lanes that climb to a church with its bell tower and a lord's square keep
 * (Cerignola in 1503 was a walled town of a few thousand with a castle: the sizes here are a town house's, 6 to
 * 10 m on a side and two or three floors, by eye). `at` [x, z]: its middle; it covers about 150 by 110 m. Drawn in
 * four draws (walls, roofs, towers, their caps), each piece set down on the land where the place is drawn in the
 * open air (`onLand`: env/index.js envSettle).
 */
function hillTown({ at, seed }) {
  const random = scatterRandom(seed);
  // A wall's face: coursed stone under patchy limewash, small dark windows in two rows, a door.
  const wallTexture = paintedTexture(256, 256, (g, w, h) => {
    g.fillStyle = '#d6c6a2';
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 1400; index += 1) {
      const shade = Math.random();
      g.fillStyle = `rgba(${150 + shade * 80},${135 + shade * 75},${100 + shade * 60},${0.12 + Math.random() * 0.2})`;
      g.fillRect(Math.random() * w, Math.random() * h, 6 + Math.random() * 18, 3 + Math.random() * 5);
    }
    for (let row = 0; row < 2; row += 1) {
      for (let column = 0; column < 3; column += 1) {
        const x = 34 + column * 84 + (Math.random() - 0.5) * 14;
        const y = 44 + row * 96;
        g.fillStyle = '#2a2420';
        g.fillRect(x, y, 20, 34);
        g.fillStyle = 'rgba(90,70,50,0.8)';
        g.fillRect(x - 3, y + 34, 26, 4);
      }
    }
    // Rain streaks under the eaves.
    for (let index = 0; index < 40; index += 1) {
      g.fillStyle = `rgba(90,80,64,${0.05 + Math.random() * 0.1})`;
      g.fillRect(Math.random() * w, 0, 2 + Math.random() * 4, 30 + Math.random() * 90);
    }
  });
  const tileTexture = paintedTexture(128, 128, (g, w, h) => {
    g.fillStyle = '#a8603c';
    g.fillRect(0, 0, w, h);
    for (let row = 0; row < 16; row += 1) {
      for (let column = 0; column < 16; column += 1) {
        const shade = Math.random();
        g.fillStyle = `rgb(${150 + shade * 50},${80 + shade * 36},${50 + shade * 26})`;
        g.fillRect(column * 8 + 1, row * 8, 6, 8);
      }
      g.fillStyle = 'rgba(40,20,12,0.35)';
      g.fillRect(0, row * 8 + 7, w, 1);
    }
  }, [3, 2]);
  const wall = new THREE.MeshStandardMaterial({ color: 0xffffff, map: wallTexture, roughness: 0.95 });
  const tile = new THREE.MeshStandardMaterial({ color: 0xffffff, map: tileTexture, roughness: 0.9 });
  const stone = new THREE.MeshStandardMaterial({ color: 0xc8b890, map: wallTexture, roughness: 0.95 });
  const box = new THREE.BoxGeometry(1, 1, 1);
  box.translate(0, 0.5, 0);
  // A gabled roof one unit square and one high, the ridge along x, a little eave all round.
  const gable = new THREE.BufferGeometry();
  const e = 0.56;
  gable.setAttribute('position', new THREE.Float32BufferAttribute([
    -e, 0, e, e, 0, e, e, 1, 0, -e, 0, e, e, 1, 0, -e, 1, 0,
    e, 0, -e, -e, 0, -e, -e, 1, 0, e, 0, -e, -e, 1, 0, e, 1, 0,
    -e, 0, -e, -e, 0, e, -e, 1, 0, e, 0, e, e, 0, -e, e, 1, 0,
  ], 3));
  gable.setAttribute('uv', new THREE.Float32BufferAttribute([0, 0, 1, 0, 1, 1, 0, 0, 1, 1, 0, 1, 0, 0, 1, 0, 1, 1, 0, 0, 1, 1, 0, 1, 0, 0, 1, 0, 0.5, 1, 0, 0, 1, 0, 0.5, 1], 2));
  gable.computeVertexNormals();
  const houses = [];
  for (let index = 0; index < 64; index += 1) {
    // (Closer packed toward the middle, where the church and the keep stand.)
    const angle = random() * Math.PI * 2;
    const reach = Math.sqrt(random());
    houses.push({ x: at[0] + Math.cos(angle) * reach * 75, z: at[1] + Math.sin(angle) * reach * 55, w: 6 + random() * 5, d: 5 + random() * 4, h: 4.5 + random() * 4.5, turn: Math.round(random() * 3) * (Math.PI / 2) + (random() - 0.5) * 0.3 });
  }
  const frame = new THREE.Object3D();
  const set = (mesh, index, x, y, z, sx, sy, sz, turn) => {
    frame.position.set(x, y, z);
    frame.rotation.set(0, turn, 0);
    frame.scale.set(sx, sy, sz);
    frame.updateMatrix();
    mesh.setMatrixAt(index, frame.matrix);
  };
  const walls = new THREE.InstancedMesh(box, wall, houses.length);
  const roofs = new THREE.InstancedMesh(gable, tile, houses.length);
  houses.forEach((house, index) => {
    // (Sunk a little, so a house on a slope has no gap under its lower side.)
    set(walls, index, house.x, -1.5, house.z, house.w, house.h + 1.5, house.d, house.turn);
    set(roofs, index, house.x, house.h, house.z, house.w, 1.2 + house.d * 0.16, house.d, house.turn);
  });
  // The church's nave and bell tower, and the castle's keep.
  const towers = new THREE.InstancedMesh(box, stone, 3);
  const caps = new THREE.InstancedMesh(gable, tile, 2);
  set(towers, 0, at[0] - 6, -1.5, at[1] + 4, 22, 11.5, 10, 0.1);
  set(towers, 1, at[0] + 8, -1.5, at[1] + 10, 5, 23.5, 5, 0.1);
  set(towers, 2, at[0] + 30, -1.5, at[1] - 18, 12, 19.5, 12, 0.3);
  set(caps, 0, at[0] - 6, 10, at[1] + 4, 22, 4, 10, 0.1);
  set(caps, 1, at[0] + 8, 22, at[1] + 10, 5, 3.5, 5, 0.1);
  const all = [walls, roofs, towers, caps];
  for (const mesh of all) {
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    mesh.userData.onLand = true;
  }
  return all;
}

/** A low overcast sky: a grey dome, lighter toward the horizon, behind everything and out of the fog. */
function greySky() {
  const texture = paintedTexture(512, 256, (g, w, h) => {
    const gradient = g.createLinearGradient(0, 0, 0, h);
    gradient.addColorStop(0, '#6e7478');
    gradient.addColorStop(0.45, '#8a9094');
    gradient.addColorStop(0.5, '#a4a8a8');
    gradient.addColorStop(1, '#a8aca8');
    g.fillStyle = gradient;
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 40; index += 1) {
      const x = Math.random() * w;
      const y = h * (0.1 + Math.random() * 0.35);
      const size = 30 + Math.random() * 60;
      const glow = g.createRadialGradient(x, y, 0, x, y, size);
      glow.addColorStop(0, `rgba(${Math.random() < 0.5 ? '70,74,78' : '150,154,156'},0.35)`);
      glow.addColorStop(1, 'rgba(120,124,126,0)');
      g.fillStyle = glow;
      g.fillRect(x - size, y - size, size * 2, size * 2);
    }
  });
  texture.wrapT = THREE.ClampToEdgeWrapping;
  const sky = new THREE.Mesh(new THREE.SphereGeometry(52, 32, 16), new THREE.MeshBasicMaterial({ map: texture, side: THREE.BackSide, fog: false, depthWrite: false }));
  sky.renderOrder = -1;
  sky.userData.paintedSky = true;
  return sky;
}

/** A day sky: a dome painted from deep blue overhead to pale haze at the horizon, with soft high cloud, behind everything and out of the fog. */
function daySky() {
  // The sky: a dome painted from deep blue overhead to pale haze at the
  // horizon, with soft high cloud; drawn behind everything, out of the fog.
  const skyTexture = paintedTexture(1024, 512, (g, w, h) => {
    const gradient = g.createLinearGradient(0, 0, 0, h);
    gradient.addColorStop(0, '#2e6cc2');
    gradient.addColorStop(0.3, '#4f8fdb');
    gradient.addColorStop(0.44, '#86b6e6');
    gradient.addColorStop(0.5, '#cfe2f3');
    gradient.addColorStop(1, '#dfe9f2');
    g.fillStyle = gradient;
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 18; index += 1) {
      const x = Math.random() * w;
      const y = h * (0.22 + Math.random() * 0.22);
      const size = 25 + Math.random() * 55;
      for (let puff = 0; puff < 9; puff += 1) {
        const glow = g.createRadialGradient(x + (Math.random() - 0.5) * size * 1.6, y + (Math.random() - 0.5) * size * 0.3, 0, x, y, size);
        glow.addColorStop(0, 'rgba(255,255,255,0.22)');
        glow.addColorStop(1, 'rgba(255,255,255,0)');
        g.fillStyle = glow;
        g.fillRect(x - size * 2, y - size, size * 4, size * 2);
      }
    }
  });
  skyTexture.wrapT = THREE.ClampToEdgeWrapping;
  const sky = new THREE.Mesh(new THREE.SphereGeometry(52, 32, 16), new THREE.MeshBasicMaterial({ map: skyTexture, side: THREE.BackSide, fog: false, depthWrite: false }));
  sky.renderOrder = -1;
  // A look that draws its own sky hides this one (looks/kit.js hidePaintedSky).
  sky.userData.paintedSky = true;
  return sky;
}

/**
 * A medieval market square at noon: cobbles, timber-framed houses on every
 * side (jettied upper floors, limewash, steep tiled roofs, chimneys) with
 * streets running off between them, the church tower and spire over the
 * roofs, and the market about the edges — stalls, a well, the cross, the
 * stocks, barrels, crates, a cart, signs and bunting — under a bright sky.
 */
function buildTown() {
  const place = new THREE.Group();
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.92, ...options });
  const halfX = 12.5;
  const halfZ = 10.5;

  place.add(daySky());

  // Cobbles: rounded setts in grey and brown, worn paler down the middle.
  const cobbles = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = '#5c564d';
    g.fillRect(0, 0, w, h);
    for (let row = 0; row < 40; row += 1) {
      for (let column = 0; column < 40; column += 1) {
        const x = (column + (row % 2) * 0.5) * (w / 40) + (Math.random() - 0.5) * 4;
        const y = row * (h / 40) + (Math.random() - 0.5) * 4;
        const tone = 120 + Math.random() * 60;
        g.fillStyle = `rgb(${tone},${tone * 0.95},${tone * 0.86})`;
        g.beginPath();
        g.ellipse(x, y, 10 + Math.random() * 3, 9 + Math.random() * 3, Math.random(), 0, Math.PI * 2);
        g.fill();
        g.fillStyle = 'rgba(255,255,255,0.12)';
        g.beginPath();
        g.ellipse(x - 3, y - 3, 5, 4, 0, 0, Math.PI * 2);
        g.fill();
      }
    }
    for (let index = 0; index < 300; index += 1) {
      g.fillStyle = `rgba(70,60,45,${Math.random() * 0.25})`;
      g.beginPath();
      g.arc(Math.random() * w, Math.random() * h, 4 + Math.random() * 20, 0, Math.PI * 2);
      g.fill();
    }
  }, [6, 6]);
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(90, 90), lit(0xffffff, { map: cobbles, roughness: 0.85 }));
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  ground.userData.scenery = 'ground';
  place.add(ground);

  // The houses, the church, the market: built for real in src/props/town.js.
  townSquare(place, { halfX, halfZ });
  // (Low wooded downs and strip fields beyond the walls.)
  joinOpenAir(place, 'town', { land: { seed: 211, from: 46, to: 3200, foot: 500, height: 150, length: 900, fields: 0x5a6e34, wood: 0x2e4826, rock: 0x6a6a5c } });
  return place;
}

/**
 * A water town in Zhejiang in the 1550s (the wokou raid): a square paved with
 * granite slabs between whitewashed shops and a canal, the far bank's houses
 * standing in the water, a humpbacked bridge, willows, wooded hills behind.
 * Built for real in src/props/jiangnan.js; here the sky and the ground.
 */
function buildJiangnan(arena = null) {
  const place = new THREE.Group();
  place.add(daySky());
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.92, ...options });
  // Granite slabs in long courses, grey with moss in the joints (the realistic looks paint their own over it).
  const slabs = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = '#4a5046';
    g.fillRect(0, 0, w, h);
    const rows = 12;
    for (let row = 0; row < rows; row += 1) {
      let x = Math.random() * -120;
      while (x < w) {
        const length = 140 + Math.random() * 200;
        const tone = 120 + Math.random() * 40;
        g.fillStyle = `rgb(${tone},${tone * 0.99},${tone * 0.94})`;
        g.fillRect(x + 3, row * (h / rows) + 3, length - 6, h / rows - 6);
        x += length;
      }
    }
    for (let index = 0; index < 260; index += 1) {
      g.fillStyle = `rgba(70,96,52,${Math.random() * 0.3})`;
      g.beginPath();
      g.arc(Math.random() * w, Math.random() * h, 3 + Math.random() * 16, 0, Math.PI * 2);
      g.fill();
    }
  }, [12, 12]);
  // The town's floor: everything north of the canal's near edge.
  const { near, far } = JIANGNAN_PLAN.canal;
  const depth = near + 60;
  // In courses of slabs, `x0`..`x1` across and `z0`..`z1` along (the slabs the same size wherever it is cut).
  const paving = (x0, x1, z0, z1) => {
    const map = slabs.clone();
    map.repeat.set((12 * (x1 - x0)) / 150, (12 * (z1 - z0)) / depth);
    map.needsUpdate = true;
    const ground = new THREE.Mesh(new THREE.PlaneGeometry(x1 - x0, z1 - z0), lit(0xffffff, { map, roughness: 0.85 }));
    ground.rotation.x = -Math.PI / 2;
    ground.position.set((x0 + x1) / 2, 0, (z0 + z1) / 2);
    ground.receiveShadow = true;
    ground.userData.scenery = 'ground';
    place.add(ground);
  };
  // Left open where the level dug a ditch across it (worksview.js draws the strip of earth in its place, from the north
  // row's foot to the canal's embankment: the paving goes on beyond its ends).
  let reach = -75;
  for (const [start, end] of [...ditchStrips(arena ?? {}), [75, 75]]) {
    if (start - reach > 0.01) paving(reach, start, near - depth, near);
    if (end > start) paving(start, end, near - depth, JIANGNAN_PLAN.north);
    reach = end;
  }
  // The far bank, behind its houses.
  const bank = new THREE.Mesh(new THREE.PlaneGeometry(150, 50), new THREE.MeshLambertMaterial({ color: 0x5a6a48 }));
  bank.rotation.x = -Math.PI / 2;
  bank.position.set(0, 0.02, far + 25);
  place.add(bank);
  jiangnanTown(place);
  // (Zhejiang's hills behind the town: steep, wooded to the crest, rice in the level between.)
  joinOpenAir(place, 'jiangnan', { land: { seed: 223, from: 78, to: 5200, foot: 380, height: 520, length: 1300, ridged: true, fields: 0x587038, wood: 0x26452a, rock: 0x4a5a44 } });
  return place;
}

/**
 * The walled square of Cajamarca in 1532 (the ambush): built in
 * src/props/cajamarca.js; here the sky.
 */
function buildCajamarca() {
  const place = new THREE.Group();
  place.add(daySky());
  cajamarcaTown(place);
  // (The valley's floor, green in November, and the cordillera's bare ranges round it, 800 to 1,000 m over the town.)
  joinOpenAir(place, 'cajamarca', { land: { seed: 233, from: 60, to: 9000, foot: 900, height: 1000, length: 2600, ridged: true, fields: 0x66783a, wood: 0x6a7044, rock: 0x7a6a54 } });
  return place;
}

/**
 * Kira's mansion at Honjo, Edo, before dawn on 30 January 1703 (the Forty-seven Rōnin): built in src/props/edomansion.js;
 * here the night sky with its winter moon, and the older look's falling snow (the open air brings its own).
 */
function buildEdoMansion() {
  const place = new THREE.Group();
  const night = paintedTexture(1024, 512, (g, w, h) => {
    const gradient = g.createLinearGradient(0, 0, 0, h);
    gradient.addColorStop(0, '#03050c');
    gradient.addColorStop(0.4, '#0e1730');
    gradient.addColorStop(0.5, '#26304a');
    gradient.addColorStop(1, '#0a0d14');
    g.fillStyle = gradient;
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 500; index += 1) {
      g.fillStyle = `rgba(255,255,255,${0.2 + Math.random() * 0.6})`;
      g.fillRect(Math.random() * w, Math.random() * h * 0.44, 1, 1);
    }
    // Thin cloud drifting under the moon (the snow falls from it).
    for (let index = 0; index < 40; index += 1) {
      g.fillStyle = `rgba(90,104,140,${0.05 + Math.random() * 0.08})`;
      g.beginPath();
      g.ellipse(Math.random() * w, h * (0.15 + Math.random() * 0.3), 60 + Math.random() * 140, 10 + Math.random() * 20, 0, 0, Math.PI * 2);
      g.fill();
    }
    const moon = g.createRadialGradient(w * 0.62, h * 0.22, 0, w * 0.62, h * 0.22, 70);
    moon.addColorStop(0, 'rgba(244,246,255,1)');
    moon.addColorStop(0.16, 'rgba(236,240,252,1)');
    moon.addColorStop(0.22, 'rgba(150,170,220,0.4)');
    moon.addColorStop(1, 'rgba(50,70,120,0)');
    g.fillStyle = moon;
    g.fillRect(w * 0.62 - 70, h * 0.22 - 70, 140, 140);
  });
  night.wrapT = THREE.ClampToEdgeWrapping;
  const sky = new THREE.Mesh(new THREE.SphereGeometry(52, 32, 16), new THREE.MeshBasicMaterial({ map: night, side: THREE.BackSide, fog: false, depthWrite: false }));
  sky.userData.paintedSky = true;
  sky.renderOrder = -1;
  place.add(sky);
  edoMansion(place);
  const flakes = place.children.find((child) => child.userData.classicSnow);
  const lamps = place.children.filter((child) => child.userData.edoLamp);
  const shown = joinOpenAir(place, 'edoMansion');
  place.userData.tick = (time) => {
    flakes.visible = !shown()?.env?.on;
    for (const lamp of lamps) lamp.intensity = flakes.visible ? EDO_LAMP.classic : EDO_LAMP.open;
    if (flakes.visible) flakes.userData.tick(time);
  };
  return place;
}

/**
 * A container port at night: wet concrete with painted lines, the quay edge
 * with its bollards over black water, stacks of shipping containers walling
 * the lane, gantry cranes against a starry sky with a moon, and a few
 * sodium lamps throwing dim orange pools.
 */
function buildPort() {
  const place = new THREE.Group();
  const lit = (color, options = {}) => new THREE.MeshStandardMaterial({ color, roughness: 0.85, ...options });
  // The night sky: deep blue to black, stars, a moon low over the water.
  const night = paintedTexture(1024, 512, (g, w, h) => {
    const gradient = g.createLinearGradient(0, 0, 0, h);
    gradient.addColorStop(0, '#02030a');
    gradient.addColorStop(0.42, '#0b1428');
    gradient.addColorStop(0.5, '#1c2640');
    gradient.addColorStop(1, '#05070c');
    g.fillStyle = gradient;
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 700; index += 1) {
      g.fillStyle = `rgba(255,255,255,${0.3 + Math.random() * 0.7})`;
      g.fillRect(Math.random() * w, Math.random() * h * 0.46, Math.random() < 0.1 ? 2 : 1, 1);
    }
    const moon = g.createRadialGradient(w * 0.28, h * 0.3, 0, w * 0.28, h * 0.3, 60);
    moon.addColorStop(0, 'rgba(240,240,225,1)');
    moon.addColorStop(0.18, 'rgba(230,232,220,1)');
    moon.addColorStop(0.24, 'rgba(160,180,220,0.35)');
    moon.addColorStop(1, 'rgba(60,80,130,0)');
    g.fillStyle = moon;
    g.fillRect(w * 0.28 - 60, h * 0.3 - 60, 120, 120);
  });
  night.wrapT = THREE.ClampToEdgeWrapping;
  const sky = new THREE.Mesh(new THREE.SphereGeometry(52, 32, 16), new THREE.MeshBasicMaterial({ map: night, side: THREE.BackSide, fog: false, depthWrite: false }));
  sky.userData.paintedSky = true;
  sky.renderOrder = -1;
  place.add(sky);
  // Concrete apron: stained, damp, with the yard's painted lines.
  const concrete = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = '#4a4c50';
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 4000; index += 1) {
      const tone = 60 + Math.random() * 40;
      g.fillStyle = `rgba(${tone},${tone},${tone + 4},0.25)`;
      g.fillRect(Math.random() * w, Math.random() * h, 2 + Math.random() * 6, 2 + Math.random() * 6);
    }
    for (let index = 0; index < 30; index += 1) {
      g.fillStyle = `rgba(20,22,26,${0.15 + Math.random() * 0.25})`;
      g.beginPath();
      g.ellipse(Math.random() * w, Math.random() * h, 20 + Math.random() * 70, 10 + Math.random() * 40, Math.random() * 3, 0, Math.PI * 2);
      g.fill();
    }
    g.strokeStyle = 'rgba(80,80,90,0.5)';
    g.lineWidth = 2;
    for (let x = 0; x < w; x += 128) {
      g.beginPath();
      g.moveTo(x, 0);
      g.lineTo(x, h);
      g.stroke();
    }
    g.fillStyle = 'rgba(210,180,40,0.55)';
    g.fillRect(0, h * 0.5 - 6, w, 12);
  }, [4, 4]);
  // Wet: the rain leaves the concrete slick, and puddles standing in its low
  // spots smoother still (roughness ×1 dry, ×0.25 in a puddle).
  const puddles = paintedTexture(1024, 1024, (g, w, h) => {
    g.fillStyle = '#ffffff';
    g.fillRect(0, 0, w, h);
    for (let index = 0; index < 26; index += 1) {
      const x = Math.random() * w;
      const y = Math.random() * h;
      const pool = g.createRadialGradient(x, y, 0, x, y, 30 + Math.random() * 60);
      pool.addColorStop(0, 'rgb(64,64,64)');
      pool.addColorStop(0.7, 'rgb(90,90,90)');
      pool.addColorStop(1, 'rgba(255,255,255,0)');
      g.fillStyle = pool;
      g.beginPath();
      g.ellipse(x, y, 40 + Math.random() * 80, 20 + Math.random() * 40, Math.random() * 3, 0, Math.PI * 2);
      g.fill();
    }
  }, [4, 4]);
  const wet = lit(0xffffff, { map: concrete, roughnessMap: puddles, roughness: 0.42, metalness: 0.18 });
  wet.userData.reflects = 0.45;
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(80, 80), wet);
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  ground.userData.scenery = 'ground';
  place.add(ground);
  // The quay edge and the water beyond it (+z).
  const edgeZ = 9;
  const water = new THREE.Mesh(new THREE.PlaneGeometry(120, 60), new THREE.MeshStandardMaterial({ color: 0x050b14, roughness: 0.12, metalness: 0.7 }));
  water.rotation.x = -Math.PI / 2;
  water.position.set(0, -1.6, edgeZ + 30);
  const hole = new THREE.Mesh(new THREE.PlaneGeometry(120, 60), new THREE.MeshBasicMaterial({ color: 0x000000 }));
  hole.rotation.x = -Math.PI / 2;
  hole.position.set(0, -1.7, edgeZ + 30);
  place.add(hole, water);
  // Cut the apron at the quay: a concrete face down to the water.
  ground.geometry = new THREE.PlaneGeometry(80, 40 + edgeZ);
  ground.position.z = edgeZ - (40 + edgeZ) / 2;
  // The quay edge, the ship moored along it, the stacks, the cranes, the
  // sodium lamps, drums and pallets (src/props/harbour.js).
  place.add(harbourPort({ edgeZ }).group);
  // Rain over the yard, slanting a little with the wind off the water.
  const rain = buildRain({ halfX: 16, halfZ: 12, height: 14, count: 1600, slant: [0.6, 0, -0.25] });
  place.add(rain);
  place.userData.tick = (time) => rain.userData.tick(time);
  return place;
}

/**
 * Rain: short streaks in a box, one line mesh drawn twice, the two stacked
 * and falling together, wrapped back up as they leave the bottom — a single
 * transform a frame, nothing per drop.
 */
function buildRain({ halfX, halfZ, height, count, speed = 9, length = 0.5, slant = [0, 0, 0] }) {
  const random = scatterRandom(11);
  const positions = new Float32Array(count * 6);
  const along = Math.hypot(slant[0], speed, slant[2]);
  const step = [(slant[0] / along) * length, -(speed / along) * length, (slant[2] / along) * length];
  for (let drop = 0; drop < count; drop += 1) {
    const x = (random() * 2 - 1) * halfX;
    const y = random() * height;
    const z = (random() * 2 - 1) * halfZ;
    positions.set([x, y, z, x + step[0], y + step[1], z + step[2]], drop * 6);
  }
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.BufferAttribute(positions, 3));
  const material = new THREE.LineBasicMaterial({ color: 0xa8bcd8, transparent: true, opacity: 0.32, depthWrite: false });
  const group = new THREE.Group();
  const layers = [new THREE.LineSegments(geometry, material), new THREE.LineSegments(geometry, material)];
  for (const layer of layers) layer.frustumCulled = false;
  group.add(...layers);
  group.userData.tick = (time) => {
    const fallen = (time * speed) % height;
    const drift = ((time * slant[0]) % (2 * halfX)) - halfX;
    layers[0].position.set(drift, -fallen, (time * slant[2]) % halfZ);
    layers[1].position.set(drift, height - fallen, (time * slant[2]) % halfZ);
  };
  return group;
}

/**
 * A big-fight stadium: the ring in the middle of a dark hall, stands of
 * people rising on every side into the dark, and a rig of lamps over the
 * ring throwing hard light down onto the canvas.
 */
function buildStadium() {
  const place = buildRing();
  // The stands: tiers stepping up and back from a dark floor, on four sides.
  const tierMaterial = new THREE.MeshStandardMaterial({ color: 0x14161e, roughness: 0.95 });
  const crowd = [];
  for (let tier = 0; tier < 14; tier += 1) {
    const inner = 7 + tier * 0.9;
    const height = -1.2 + tier * 0.55;
    for (let side = 0; side < 4; side += 1) {
      const step = new THREE.Mesh(new THREE.BoxGeometry(inner * 2, 0.55, 0.9), tierMaterial);
      const angle = (side * Math.PI) / 2;
      step.position.set(Math.cos(angle) * (inner + 0.45), height, Math.sin(angle) * (inner + 0.45));
      step.rotation.y = -angle + Math.PI / 2;
      place.add(step);
      // People along the step, a seat apart.
      for (let seat = -inner + 0.4; seat < inner - 0.4; seat += 0.55) {
        if (Math.random() < 0.12) continue;
        const along = [Math.cos(angle + Math.PI / 2), Math.sin(angle + Math.PI / 2)];
        crowd.push([Math.cos(angle) * (inner + 0.35) + along[0] * seat, height + 0.55, Math.sin(angle) * (inner + 0.35) + along[1] * seat]);
      }
    }
  }
  // One instanced mesh for the whole crowd: shoulders and heads in the dark.
  const person = new THREE.CylinderGeometry(0.17, 0.2, 0.75, 6);
  person.translate(0, 0.38, 0);
  const people = new THREE.InstancedMesh(person, new THREE.MeshStandardMaterial({ roughness: 0.9 }), crowd.length);
  const placing = new THREE.Object3D();
  const shirt = new THREE.Color();
  crowd.forEach((at, index) => {
    placing.position.set(at[0], at[1], at[2]);
    placing.scale.setScalar(0.85 + Math.random() * 0.3);
    placing.updateMatrix();
    people.setMatrixAt(index, placing.matrix);
    people.setColorAt(index, shirt.setHSL(Math.random(), 0.35, 0.12 + Math.random() * 0.16));
  });
  place.add(people);
  // The lighting rig: a square truss over the ring, lamps glowing, and the
  // beams they throw, faint in the haze.
  const truss = new THREE.MeshStandardMaterial({ color: 0x1c1f28, metalness: 0.6, roughness: 0.4 });
  const lamp = new THREE.MeshBasicMaterial({ color: 0xfff6e6 });
  // Seen only from outside: from inside a beam the camera would be lost in the haze.
  const beam = new THREE.MeshBasicMaterial({ color: 0xfff3dd, transparent: true, opacity: 0.035, depthWrite: false, side: THREE.FrontSide });
  const rigHeight = 8;
  for (let side = 0; side < 4; side += 1) {
    const bar = new THREE.Mesh(new THREE.BoxGeometry(8, 0.25, 0.25), truss);
    const angle = (side * Math.PI) / 2;
    bar.position.set(Math.cos(angle) * 4, rigHeight, Math.sin(angle) * 4);
    bar.rotation.y = -angle + Math.PI / 2;
    place.add(bar);
    for (const offset of [-2.6, -0.9, 0.9, 2.6]) {
      const along = [Math.cos(angle + Math.PI / 2), Math.sin(angle + Math.PI / 2)];
      const x = Math.cos(angle) * 4 + along[0] * offset;
      const z = Math.sin(angle) * 4 + along[1] * offset;
      const glow = new THREE.Mesh(new THREE.CylinderGeometry(0.2, 0.2, 0.12, 12), lamp);
      glow.position.set(x, rigHeight - 0.2, z);
      place.add(glow);
      // A cone from the lamp to the canvas.
      const length = Math.hypot(x, rigHeight, z);
      const cone = new THREE.Mesh(new THREE.ConeGeometry(0.7, length, 16, 1, true), beam);
      cone.position.set(x / 2, rigHeight / 2, z / 2);
      cone.lookAt(0, 0, 0);
      cone.rotateX(-Math.PI / 2);
      place.add(cone);
    }
  }
  return place;
}

function buildRing() {
  const ring = new THREE.Group();
  const half = WORLD.ringHalf + 0.2;
  const canvas = new THREE.Mesh(new THREE.BoxGeometry(half * 2 + 0.6, 0.4, half * 2 + 0.6), new THREE.MeshStandardMaterial({ color: 0x9aa7b8, roughness: 0.92 }));
  canvas.position.y = -0.2;
  canvas.receiveShadow = true;
  ring.add(canvas);
  const logo = new THREE.Mesh(new THREE.CircleGeometry(0.9, 48), new THREE.MeshStandardMaterial({ color: 0x8592a6, roughness: 0.95 }));
  logo.rotation.x = -Math.PI / 2;
  logo.position.y = 0.002;
  logo.receiveShadow = true;
  ring.add(logo);
  const skirt = new THREE.Mesh(new THREE.BoxGeometry(half * 2 + 0.7, 1.1, half * 2 + 0.7), new THREE.MeshStandardMaterial({ color: 0x171a24, roughness: 0.8 }));
  skirt.position.y = -0.95;
  ring.add(skirt);
  const floor = new THREE.Mesh(new THREE.PlaneGeometry(40, 40), new THREE.MeshStandardMaterial({ color: 0x0e1018, roughness: 1 }));
  floor.rotation.x = -Math.PI / 2;
  floor.position.y = -1.5;
  ring.add(floor);

  const corners = [[half, half, 0xd8d8d8], [-half, half, CORNER_COLORS.red], [-half, -half, 0xd8d8d8], [half, -half, CORNER_COLORS.blue]];
  for (const [x, z, color] of corners) {
    const post = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.06, 1.45, 12), new THREE.MeshStandardMaterial({ color: 0x9ea3ad, metalness: 0.6, roughness: 0.35 }));
    post.position.set(x, 0.72, z);
    const pad = new THREE.Mesh(new THREE.BoxGeometry(0.16, 1.05, 0.16), new THREE.MeshStandardMaterial({ color, roughness: 0.6 }));
    pad.position.set(x * 0.985, 0.85, z * 0.985);
    ring.add(post, pad);
  }
  const ropeMaterial = new THREE.MeshStandardMaterial({ color: 0xeeeeee, roughness: 0.5 });
  for (const height of [0.42, 0.82, 1.22]) {
    for (let side = 0; side < 4; side += 1) {
      const [ax, az] = corners[side];
      const [bx, bz] = corners[(side + 1) % 4];
      const length = Math.hypot(bx - ax, bz - az);
      const rope = new THREE.Mesh(new THREE.CylinderGeometry(0.022, 0.022, length, 8), ropeMaterial);
      rope.position.set((ax + bx) / 2, height, (az + bz) / 2);
      rope.rotation.z = Math.PI / 2;
      rope.rotation.y = Math.atan2(-(bz - az), bx - ax);
      rope.castShadow = true;
      ring.add(rope);
    }
  }
  return ring;
}

export function resize(view, width, height) {
  view.renderer.setSize(width, height, false);
  view.camera.aspect = width / Math.max(1, height);
  view.camera.updateProjectionMatrix();
  resizeLook(view, width, height);
}

/** The height of the ground at (x, z) in the place shown: the land a scenery part raised (the foothills), else flat. */
export function groundHeightAt(view) {
  const land = view.places?.[view.place]?.children.find((child) => child.visible && child.userData.heightAt);
  return land ? land.userData.heightAt : () => 0;
}

/**
 * The camera on its orbit round the target, the target eased towards `focus` (`ease` of the way each 60th of a second, at `height` m; `dt`
 * the frame's s, so that it is the same at any frame rate). With `ground`, the orbit is first kept above the ground (watchcam.js
 * orbitAboveGround): never under the floor.
 */
export function placeCamera(view, focus, { ease = 0.06, height = 1.1, ground = false, dt = 1 / 60 } = {}) {
  const orbit = view.orbit;
  if (focus) orbit.target.lerp(new THREE.Vector3(focus[0], height, focus[2]), 1 - (1 - ease) ** (dt * 60));
  if (ground) orbitAboveGround(orbit, groundHeightAt(view));
  const { yaw, pitch, distance, target } = orbit;
  view.camera.position.set(
    target.x + Math.cos(pitch) * Math.cos(yaw) * distance,
    target.y + Math.sin(pitch) * distance,
    target.z + Math.cos(pitch) * Math.sin(yaw) * distance,
  );
  view.camera.lookAt(target);
}

// ---- Fighter view ---------------------------------------------------------

const UP = new THREE.Vector3(0, 1, 0);
const tmpB = new THREE.Vector3();
const ARM_BONES = new Set(['lClavicle', 'lUpperArm', 'lForearm', 'rClavicle', 'rUpperArm', 'rForearm'].map((name) => BONE[name]));

/** Kit and skin colours painted onto the body by where each vertex sits in the bind pose. */
function paintBody(mesh, body, look, corner) {
  const { positions, skinIndex, bindPoints } = mesh;
  const skin = new THREE.Color(skinHex(look));
  const shorts = new THREE.Color(corner);
  const band = new THREE.Color(0xf4f4f4);
  const top = new THREE.Color(corner).multiplyScalar(0.7);
  if (mesh.regions) {
    // A lofted body names each garment piece's role; the outfit's design
    // colours it. Bare skin may carry a tattooed body suit.
    const dress = dressFor(body.inputs, corner);
    const byRegion = roleColors(dress, skin);
    const colors = new Float32Array(positions.length);
    mesh.regions.forEach((region, vertex) => {
      let color = byRegion[region] ?? skin;
      if (region === 'skin' && dress.tattoo) {
        const segment = BONE_SEGMENT[BONES[skinIndex[vertex * 4]]];
        color = tattooColor([positions[vertex * 3], positions[vertex * 3 + 1] - bindPoints[P.pelvis][1], positions[vertex * 3 + 2]], segment, skin) ?? skin;
      }
      colors.set([color.r, color.g, color.b], vertex * 3);
      // A style that paints its skin per vertex (flesh-lite, flesh hero) darkens and tints each skin vertex.
      if (region === 'skin' && mesh.tint) for (let axis = 0; axis < 3; axis += 1) colors[vertex * 3 + axis] *= mesh.tint[vertex * 3 + axis];
    });
    // The garment worn as its wearer's station wears it (clothwear.js): mud, frayed hems, sweat, sun.
    wearCloth(colors, mesh, clothWearOf(body.inputs.outfit), P);
    mesh.skinMask = mesh.regions.map((region) => region === 'skin');
    // Armour of leather or horn (`armor.matte`) is drawn as the body is, not as metal; its gilt still shines.
    const matte = Boolean(dress.armor?.matte);
    mesh.steelMask = mesh.regions.map((region) => (!matte && (region === 'steel' || region === 'steel2')) || region === 'gold' || region === 'mail' || region === 'mail2');
    return colors;
  }
  const hipY = bindPoints[P.pelvis][1];
  const trunk = body.lengths.trunk;
  const legReach = body.lengths.hipSpan / 2 + body.segments.lThigh.skinRadius * 1.7;
  const colors = new Float32Array(positions.length);
  const skinMask = [];
  for (let vertex = 0; vertex < positions.length / 3; vertex += 1) {
    const y = positions[vertex * 3 + 1];
    const z = positions[vertex * 3 + 2];
    const onArm = ARM_BONES.has(skinIndex[vertex * 4]);
    let color = skin;
    if (!onArm && Math.abs(z) < legReach && y > hipY - body.lengths.thigh * 0.42 && y < hipY + trunk * 0.24) {
      color = y > hipY + trunk * 0.17 ? band : shorts;
    }
    if (!onArm && body.inputs.sex === 'female' && y > hipY + trunk * 0.56 && y < hipY + trunk * 0.9) color = top;
    colors.set([color.r, color.g, color.b], vertex * 3);
    skinMask.push(color === skin);
  }
  mesh.skinMask = skinMask;
  return colors;
}

/** Muscle red, paling to tendon near the joints the muscles cross. */
function paintMuscle(mesh) {
  const { positions, bindPoints } = mesh;
  const red = new THREE.Color(0xa3333a);
  const tendon = new THREE.Color(0xe2cdb4);
  const joints = ['lElbow', 'rElbow', 'lKnee', 'rKnee', 'lHand', 'rHand', 'lFoot', 'rFoot'].map((name) => bindPoints[P[name]]);
  const colors = new Float32Array(positions.length);
  const mixed = new THREE.Color();
  for (let vertex = 0; vertex < positions.length / 3; vertex += 1) {
    let nearest = Infinity;
    for (const joint of joints) {
      nearest = Math.min(nearest, Math.hypot(positions[vertex * 3] - joint[0], positions[vertex * 3 + 1] - joint[1], positions[vertex * 3 + 2] - joint[2]));
    }
    mixed.copy(red).lerp(tendon, Math.max(0, Math.min(1, (0.07 - nearest) / 0.05)));
    colors.set([mixed.r, mixed.g, mixed.b], vertex * 3);
  }
  return colors;
}

/** A skinned mesh over the rig's bones from a built body mesh. */
function skinnedMesh(built, bones, colors, { indices = built.indices, material = null, share = null } = {}) {
  // A second mesh over the same vertices (the steel) shares the attributes.
  const geometry = new THREE.BufferGeometry();
  if (share) for (const [name, attribute] of Object.entries(share.attributes)) geometry.setAttribute(name, attribute);
  else {
    geometry.setAttribute('position', new THREE.BufferAttribute(built.positions, 3));
    geometry.setAttribute('normal', new THREE.BufferAttribute(built.normals, 3));
    geometry.setAttribute('color', new THREE.BufferAttribute(colors, 3));
    geometry.setAttribute('skinIndex', new THREE.Uint16BufferAttribute(built.skinIndex, 4));
    geometry.setAttribute('skinWeight', new THREE.Float32BufferAttribute(built.skinWeight, 4));
    // How loose each point of the cloth hangs (clothsway.js); none on a crowd's body.
    if (built.sway) geometry.setAttribute('clothSway', new THREE.BufferAttribute(built.sway, 1));
    // And each point's share of the wind by its cloth's weight (loftbody.js clothDrape).
    if (built.sway && built.air) geometry.setAttribute('clothAir', new THREE.BufferAttribute(built.air, 1));
    // A hung sleeve's bag, which falls to the low side of the arm (clothsway.js; loftbody.js fallOf).
    if (built.sway && built.fall) {
      geometry.setAttribute('clothFallOff', new THREE.BufferAttribute(built.fall.off, 4));
      geometry.setAttribute('clothFallWay', new THREE.BufferAttribute(built.fall.way, 4));
    }
    // Which points are bare skin (paintBody), for the water on them: sweat beads on skin and only damps cloth (wetview.js).
    if (built.skinMask) geometry.setAttribute('wetSkin', new THREE.BufferAttribute(Float32Array.from(built.skinMask, Number), 1));
    // The detail style's coordinates: the bump map's, and the same again for the occlusion map.
    if (built.uvs) {
      geometry.setAttribute('uv', new THREE.BufferAttribute(built.uvs, 2));
      geometry.setAttribute('uv2', new THREE.BufferAttribute(built.uvs, 2));
    }
  }
  geometry.setIndex(new THREE.BufferAttribute(indices, 1));
  const inverses = built.bindFrames.map((frame) => new THREE.Matrix4().fromArray(frameMatrix(frame)).invert());
  const skin = material ?? surface(0xffffff, { skinning: true, vertexColors: true, roughness: 0.55 });
  // The detail style's fine anatomy: the skin's bump and occlusion maps (skindetail.js).
  // A textured style's maps (skintex.js), as far as the look's material takes them (`built.skinMaps`: { textures, upgrade }).
  const dressedSkin = material ? skin : built.skinMaps ? applySkinTextures(skin, built.skinMaps.textures, { upgrade: built.skinMaps.upgrade }) : built.detail ? detailMaterial(skin, built.detail) : skin;
  if (!material && built.skinMaps) {
    dressedSkin.userData.fullMaps = { normalMap: dressedSkin.normalMap, roughnessMap: dressedSkin.roughnessMap, roughness: dressedSkin.roughness };
    skinForTier(dressedSkin);
    // (Lit as the photo head is, so the neck and the face match.)
    skinScatter(dressedSkin);
  }
  // Loose cloth swings behind his bones and in the wind (clothsway.js): one swing for the man, kept with his bones.
  if (built.sway) swayCloth(dressedSkin, (bones.swing ??= new ClothSwing(bones.length)));
  // (A base-mesh body (bodystyles.js 'base') skins by dual quaternions, SKIN_DQ: its joints keep their thickness when they bend.)
  if (built.dualQuaternion && SKIN_DQ.base) dualQuaternionSkinning(dressedSkin);
  const mesh = new THREE.SkinnedMesh(geometry, dressedSkin);
  mesh.bind(new THREE.Skeleton(bones, inverses), new THREE.Matrix4());
  mesh.castShadow = true;
  mesh.frustumCulled = false;
  return mesh;
}

/** Whether the base-mesh bodies skin by dual quaternions (dqskin.js) rather than linear blending (2026-11-11). */
export const SKIN_DQ = { base: true };

/** Ways to build the skin: see bodystyles.js. V7 (a loft wrapped onto the flesh field, with maps) is the default; 'lofted' the old one. */
/**
 * A war mask set out clear of the face it is worn over (menpo.js marks it `warMask`, the pieces on it `maskPiece`): the masks
 * are fitted to the helmets' own head (helmforms.js HELM_HEAD), and a man's face (a photo head's nose, lips and chin, a
 * broad jaw) can stand further forward than that head. At each height the face's front (within MASK_FIT.across of the
 * middle) is measured against the mask's, and the mask and its pieces are drawn out from the head's middle by enough that
 * the face stays MASK_FIT.clear behind it everywhere; nothing moves where the face is already behind it.
 */
function fitMasksToFace(gear, head) {
  const masks = [];
  gear.traverse((object) => { if (object.userData.warMask) masks.push(object); });
  if (!masks.length) return;
  const pieces = [];
  gear.traverse((object) => { if (object.userData.warMask || object.userData.maskPiece) pieces.push(object); });
  head.updateMatrixWorld(true);
  const toHead = new THREE.Matrix4().copy(head.matrixWorld).invert();
  const point = new THREE.Vector3();
  // The front (x) of what is drawn at each height band (y), of the meshes `take` accepts.
  const fronts = (root, take) => {
    const rows = new Map();
    root.traverse((mesh) => {
      if (!mesh.isMesh || !mesh.visible || !take(mesh)) return;
      const position = mesh.geometry.attributes.position;
      const matrix = new THREE.Matrix4().multiplyMatrices(toHead, mesh.matrixWorld);
      for (let index = 0; index < position.count; index += 1) {
        point.fromBufferAttribute(position, index).applyMatrix4(matrix);
        const band = Math.round(point.y / MASK_FIT.band);
        if (Math.abs(point.z) > MASK_FIT.across * Math.max(0.01, Math.abs(point.x)) + MASK_FIT.across * 0.05) continue;
        rows.set(band, Math.max(rows.get(band) ?? -Infinity, point.x));
      }
    });
    return rows;
  };
  const inGear = (mesh) => { for (let object = mesh; object; object = object.parent) if (object === gear) return true; return false; };
  const face = fronts(head, (mesh) => !inGear(mesh));
  const mask = fronts(gear, (mesh) => mesh.userData.warMask);
  let scale = 1;
  for (const [band, front] of mask) {
    if (typeof band !== 'number' || !Number.isInteger(band) || !(front > 0)) continue;
    const behind = face.get(band);
    if (behind === undefined || !Number.isFinite(behind)) continue;
    scale = Math.max(scale, (behind + MASK_FIT.clear * front) / front);
  }
  if (scale > 1) for (const piece of pieces) { piece.scale.x *= scale; piece.position.x *= scale; }
}

// How a war mask is set clear of the face (fitMasksToFace): the height bands it is measured in (in the head's own units), the
// front strip measured (|z| within `across` of the forward distance), and the clearance kept (a share of the mask's reach).
const MASK_FIT = { band: 0.01, across: 0.35, clear: 0.03 };

export const BODY_STYLES = BODY_STYLE_KEYS;
export let BODY_STYLE = DEFAULT_BODY_STYLE;
export function setBodyStyle(style) {
  BODY_STYLE = style;
}

/**
 * `simple`: drawn as a crowd member, whatever his inputs say: one baked
 * body shared with those who look like him (see crowdview.js).
 */
/** Trailer capture's extra-high mode (`boxer.fullModels(true)`): every man his own full model, never a crowd's baked body. */
export const FULL_MODELS = { on: false };

export function buildFighterView(view, fighter, { simple: crowd = false } = {}) {
  if (!FULL_MODELS.on && (crowd || fighter.body.inputs.simple)) {
    view.crowdTemplates ??= new Map();
    const key = crowdKey(fighter);
    if (!view.crowdTemplates.has(key)) view.crowdTemplates.set(key, bakeCrowdTemplate(view, fighter, crowdShapeKey(fighter)));
    const crowdMan = wetDress(crowdView(view, fighter, view.crowdTemplates.get(key)));
    // (The far batch he will be drawn in, made now so that its programs link while his army loads: crowdbatch.js.)
    warmCrowdBody(view, crowdMan, CROWD_BATCH_PAINT);
    return crowdMan;
  }
  // (Sweat, water and mud drawn on everything he is made of: wetview.js, laid before any other sweep of his materials.)
  const man = wetDress(detailedView(view, fighter, false));
  // His rigid pieces that draw alike joined into a few skinned meshes from the next frame drawn (rigidmerge.js).
  rigidMergeWanted(view, man);
  return man;
}

/** `simple`: low detail, no skeleton, no soft flesh (the first of a crowd template, before baking). */
/** A leader who wears his side's standard (a great sashimono) has it in place of the common banner. */
function leaderDress(dress, fighter) {
  if (!fighter.wornStandard) return dress;
  return { ...dress, banner: fighter.wornStandard.colour, greatBanner: true, bannerLook: WEAPONS[fighter.wornStandard.kind]?.flag ?? null };
}

/** A fighter's look, with any its outfit's design sets over it (`face`: a powdered complexion, hair colour, makeup). */
function lookOf(inputs) {
  const face = outfitOf(inputs).look.face;
  const look = face ? { ...(inputs.look ?? {}), ...face } : inputs.look ?? {};
  // A photographed face (photoface.js) gives the body its skin, so the neck meets the face: one colour a fighter, which
  // the head's material, the body's paint, the hands and a crowd's batch all read (fighterSkin).
  const skin = look.skinColor || look.faceColor ? null : fighterSkin(inputs, outfitOf(inputs).faceRegion);
  return skin ? { ...look, skinColor: skin } : look;
}

function detailedView(view, fighter, simple) {
  const body = fighter.body;
  const look = lookOf(body.inputs);
  const corner = CORNER_COLORS[fighter.corner];
  const skinColor = skinHex(look);
  const group = new THREE.Group();
  const layers = Object.fromEntries(LAYERS.map((name) => [name, new THREE.Group()]));
  for (const layer of Object.values(layers)) group.add(layer);

  // The rig: bones whose world matrices are set straight from the physics.
  const bones = BONES.map(() => {
    const bone = new THREE.Bone();
    bone.matrixAutoUpdate = false;
    return bone;
  });
  // The style wanted (V7 by default). A dear one not built yet for a body like his is built in slices over the next frames
  // (pumpSkinBuilds) while he is drawn in the plain loft; then his skin is swapped for it (swapSkin).
  const wanted = simple ? 'lofted' : look.bodyStyle ?? BODY_STYLE;
  const ready = simple ? null : readySkin(body, wanted);
  const later = !simple && !ready && SKIN_BUILD.slicedStyles.includes(wanted) && !SKIN_BUILD.now;
  const bodyStyle = later ? 'lofted' : wanted;
  // A crowd in the base style wears the base mesh's crowd count (basebody.js), placed on its low-detail rings.
  const crowdBase = simple && (look.bodyStyle ?? BODY_STYLE) === 'base';
  const built = simple ? buildLoftBody(body, { lowDetail: true, ...(crowdBase ? { base: true } : {}) }) : ready ?? skinNow(body, bodyStyle);
  const dressLook = dressFor(body.inputs, corner);
  // A machine (`armor.robot`) is drawn in rigid shells over its bones, not a skin: the body mesh is left empty.
  const machine = Boolean(dressLook.armor?.robot);
  // A rigid build (`build.rigid`) has no flesh to jiggle under a blow.
  const rigid = Boolean(body.inputs.build?.rigid);
  // Lacquered lamellar is glossy paint over steel: its colour shows, not only reflections.
  const lacquer = dressLook.armor?.kind === 'lamellar' || dressLook.armor?.kind === 'okegawa' ? { metalness: 0.45, roughness: 0.3 } : {};
  const skin = skinParts(view, fighter, built, bodyStyle, bones, { machine, lacquer, soft: !simple && !rigid });
  const { skinMesh, skinOutline, steelMesh, baseColors, vertexSegment } = skin;
  if (steelMesh) layers.skin.add(steelMesh, skin.steelOutline);
  for (const mesh of [...skin.detailMeshes, ...skin.detailOutlines]) layers.skin.add(mesh);
  layers.skin.add(skinMesh, skinOutline);
  const shells = simple || rigid ? [] : [{ key: 'body', shell: skin.shell }];

  const dress = leaderDress(dressFor(body.inputs, corner), fighter);
  // A design may set the hair (a sumo's topknot).
  // A face may be its own colour (Guan Yu's, the red of a ripe jujube).
  const faceColor = look.faceColor ? new THREE.Color(look.faceColor).getHex() : skinColor;
  // A round-two body style's face follows the body (facemorph.js).
  // (Under a closed helm the face is never seen: not morphed, not drawn.)
  const faceHidden = !simple && CLOSED_HELMS.includes(dress.head?.kind);
  // A photographed face (photoface.js, #faces=photo), unless a machine's or a face no one sees; in a crowd painted per vertex.
  // (Not over a face of its own colour: Guan Yu's stays red.)
  const photoFace = machine || faceHidden || look.faceColor ? null : photoFaceFor(body.inputs, outfitOf(body.inputs).faceRegion);
  // His hair: the design's, his kit's, one dealt from his people's custom, or his own (haircustoms.js).
  const faceLook = { ...look, hairStyle: hairStyleFor(body.inputs, dress.look.hair), faceMorph: Boolean(styleSpec(wanted).face) && !faceHidden, photoFace, photoPainted: simple };
  const headView = buildHead(body, faceLook, faceColor, corner);
  headView.group.matrixAutoUpdate = false;
  if (faceHidden) {
    headView.group.traverse((object) => {
      if (object.isMesh) object.visible = false;
    });
  }
  layers.skin.add(headView.group);
  if (!rigid) shells.push({ key: 'head', shell: headView.shell });

  // Hands and feet ride on the forearm and foot bones: gloves, bare fists,
  // tactical gloves or gauntlets; boots, trainers, heels or sabatons.
  const attachments = [];
  const gloveMaterial = surface(corner, { roughness: 0.32 });
  const hands = handKind(body.inputs, glovedFists(body.inputs));
  const plainSteel = steelMaterial(view.steelEnv, { vertexColors: false, color: roleColors(dress, new THREE.Color(skinColor)).steel, ...lacquer });
  // The decoration chosen over the metal (outfits.js ARMOUR_DECOR): on the gauntlets, sabatons and helmet drawn in this steel,
  // and on any helmet's sheet made from it (helmmaps.js helmMaterial reads `userData.decor`).
  const pieceDecor = dress.armor?.decor ?? dress.head?.decor;
  if (pieceDecor) {
    armourDecorMaterial(plainSteel, pieceDecor, { space: 'local' });
    plainSteel.userData.decor = pieceDecor;
  }
  const garmentColors = { ...roleColors(dress, new THREE.Color(skinColor)), accent: dress.feet.accent };
  for (const side of ['l', 'r']) {
    let hand;
    if (hands === 'gloved') {
      hand = new THREE.Group();
      const fist = new THREE.Mesh(new THREE.SphereGeometry(WORLD.gloveRadius * 1.12, 20, 16), gloveMaterial);
      fist.scale.set(1, 1.15, 0.95);
      const thumb = new THREE.Mesh(new THREE.SphereGeometry(WORLD.gloveRadius * 0.42, 10, 8), gloveMaterial);
      thumb.position.set(0.045, -0.01, side === 'l' ? -0.04 : 0.04);
      const cuff = new THREE.Mesh(new THREE.CylinderGeometry(0.052, 0.058, 0.08, 16), surface(0xf2f2f2));
      cuff.position.y = -0.09;
      for (const piece of [fist, thumb, cuff]) {
        piece.castShadow = true;
        piece.add(outlineFor(piece, 0.004));
      }
      hand.add(fist, thumb, cuff);
      hand.matrixAutoUpdate = false;
    } else {
      // (The hand runs out of the forearm's end as this body was built: handform.js wristFit; in what it is doing: handview.js.)
      const armFrame = built.bindFrames?.[BONE[`${side}Forearm`]];
      const handAt = (built.bindPoints ?? bindPoints(body))[P[`${side}Hand`]];
      const armBone = BONE[`${side}Forearm`];
      const onArm = (vertex) => [0, 1, 2, 3].reduce((sum, k) => sum + (built.skinIndex[vertex * 4 + k] === armBone ? built.skinWeight[vertex * 4 + k] : 0), 0) >= 0.5;
      const wrist = armFrame && built.positions?.length && built.skinIndex ? wristFit(built.positions, armFrame, handAt, body.lengths.wristToFist, body.heightM / 1.8, onArm, (vertex) => !built.regions || built.regions[vertex] === 'skin') : null;
      const { hold, radius, slant } = handHold(fighter, side);
      hand = buildHand(body, side, hands, skinColor, plainSteel, dress.look?.gloves ?? null, { fit: wrist, lowDetail: simple, hold: { hold, radius, slant }, dress });
    }
    layers.skin.add(hand);
    attachments.push({ object: hand, bone: BONE[`${side}Forearm`], at: P[`${side}Hand`] });
    // (The foot meets the shank's end as this body was built: footwear.js ankleFit.)
    const footFrame = built.bindFrames?.[BONE[`${side}Foot`]];
    const fit = footFrame && built.positions?.length ? footFit(dress.feet.kind, (which) => ankleFit(built.positions, built.regions, footFrame, side, which, body.heightM / 1.8)) : null;
    const shoe = buildFootwear(body, dress.feet.kind, garmentColors, skinColor, plainSteel, dress.feet.heels ?? null, dress.feet, { side, fit, lowDetail: simple });
    layers.skin.add(shoe);
    attachments.push({ object: shoe, bone: BONE[`${side}Foot`], at: P[`${side}Foot`] });
  }

  // Worn things: headgear (which hides the hair it encloses), a headset
  // (it can be knocked off), and what swings: a hood, a tie, sumo strings,
  // a tabard.
  const headgear = buildHeadgear(body, dress.head, garmentColors, plainSteel, corner, { lowDetail: simple });
  if (headgear) {
    // A helmet fitted over the game's head (helmforms.js) widened to a broader one (a drawn head, #faces=off; a broad skull).
    const [spanX, spanY, spanZ] = HELM_SPAN[dress.head?.kind] ?? [1, 1, 1];
    const widen = headgear.fitted && headView.breadth > HELM_HEAD_BREADTH ? headView.breadth / HELM_HEAD_BREADTH : 1;
    headgear.group.scale.set(spanX, spanY, spanZ * widen);
    headView.group.add(headgear.group);
    // (Set on this head: at its worn height over his brows, larger where his head would show through it: headfit.js.)
    if (!simple && !faceHidden) fitHeadgear(headView, headgear.group, dress.head.kind, body.lengths.headRadius);
    // (What hangs below it shows: below the foot of its back, a neck guard's or a kabuto's flaring shikoro, not through it.)
    const hidden = headgear.hidesHair ? headView.hideHair({ beard: headgear.showsBeard, below: helmetBackFoot(headgear.group, headView.group) }) : [];
    fitMasksToFace(headgear.group, headView.group);
    // A crowd template is baked with both heads (crowdview.js HEAD_VARIANT): the helmet, and the hair it hides, each marked.
    if (simple) {
      headVariant(headgear.group, 'helmed');
      for (const mesh of hidden) {
        mesh.visible = true;
        mesh.userData.crowdVariant = 'bare';
      }
    }
  }
  const dangles = [];
  // Headgear: worn on the head, and a loose copy for when it is knocked off.
  const allowed = headgearOptions(dress.kind);
  const headProps = (body.inputs.accessories ?? []).filter((kind) => allowed.includes(kind)).map((kind) => {
    const make = () => (kind === 'headset' ? headsetMesh(body) : buildHeadProp(kind, body, dress, garmentColors, plainSteel, corner));
    const worn = make();
    if (!worn) return null;
    headView.group.add(worn);
    if (!simple && kind !== 'headset') fitHeadgear(headView, worn, kind, body.lengths.headRadius);
    // (A prop that encloses the hair, HEADGEAR `hidesHair`, hides it as a helmet does, till it comes off: updateProps.)
    const hid = HEADGEAR[kind]?.hidesHair && !headgear?.hidesHair && !simple ? headView.hideHair({ beard: true }) : null;
    return { kind, worn, loose: make(), hid };
  }).filter(Boolean);
  // (The head and its hair drawn in under what is worn on it, till it comes off: headtuck.js, retuckHead.)
  const headTuck = simple ? null : tuckHead(headView, [headgear?.group, ...headProps.map((prop) => prop.worn)]);
  const collar = new THREE.Group();
  collar.matrixAutoUpdate = false;
  layers.skin.add(collar);
  attachments.push({ object: collar, bone: BONE.chest, at: P.neck });
  const hips = new THREE.Group();
  hips.matrixAutoUpdate = false;
  layers.skin.add(hips);
  attachments.push({ object: hips, bone: BONE.pelvis, at: P.pelvis });
  if (dress.top?.kind === 'hoodie') dangles.push(...buildHood(body, collar, dress.top.color));
  dangles.push(...buildSwinging(body, dress, collar, hips, corner));
  // Long hair down the back hangs from the upper back (unless a helmet hides the hair).
  // Soft (chains of links) for a fighter drawn in full; one rigid sheet for a crowd.
  // (A crowd template hangs it under a helmet too, to be drawn once the helmet is knocked off.)
  if (!headgear?.hidesHair) for (const curtain of headView.curtains ?? []) dangles.push(...(simple ? [hairCurtain(collar, headView.hairMaterial, body.lengths.headRadius, curtain)] : hairCurtainSoft(collar, headView.hairMaterial, body.lengths.headRadius, curtain)));
  else if (simple) for (const curtain of headView.curtains ?? []) headVariant(hairCurtain(collar, headView.hairMaterial, body.lengths.headRadius, curtain).group, 'bare');
  if (dress.armor?.backPrint) collar.add(buildBackPrint(body, dress.armor.backPrint));
  if (dress.armor?.backBox) collar.add(buildBackBox(body, garmentColors));
  // A breathing set on the back (a design's `airPack`: wardrobe.js buildAirPack), under a fire-entry suit its hump.
  if (dress.look.airPack) collar.add(buildAirPack(body, dress.look.airPack, garmentColors, view.steelEnv));
  if (machine) {
    for (const entry of buildRobotBody(body, dress.armor, view.steelEnv)) {
      layers.skin.add(entry.object);
      attachments.push(entry);
    }
  }
  // A powered exoskeleton (a design's `exo`): its frame round the man, on his bones (exoview.js).
  if (dress.look.exo) {
    for (const entry of buildExoFrame(body, dress.look.exo, view.steelEnv)) {
      layers.skin.add(entry.object);
      attachments.push(entry);
    }
  }
  // The scissor's coat of scales, plate by plate over the painted shirt.
  // Maximus's harness: the straps, buckles, plates and belt over the loft.
  // The ō-yoroi: its box on the chest, its shoulder boards and skirt panels hung to swing (fixed in a crowd).
  if (dress.armor?.kind === 'oyoroi') {
    collar.add(buildOyoroiBox(body, dress.armor));
    dangles.push(...buildOyoroiHanging(body, dress.armor, collar, hips, simple));
  }
  if (dress.armor?.kind === 'maximus') {
    collar.add(buildHarness(body, dress.armor, view.steelEnv, steelMaterial, 'chest'));
    hips.add(buildHarness(body, dress.armor, view.steelEnv, steelMaterial, 'hips'));
  }
  // A jousting harness: the tilting targe on the left breast, the queue behind the lance rest.
  if (dress.armor?.joust) collar.add(buildJoustKit(body, dress.armor, plainSteel, { lowDetail: simple }));
  // Commodus's lion skin: the hide, the knotted forelegs, the tail.
  if (dress.armor?.kind === 'commodus') collar.add(buildLionPelt(body, dress.armor));
  // A legionary's apron of studded strips; a centurion's phalerae as well.
  if (dress.armor?.kind === 'segmentata' || dress.armor?.kind === 'centurion') {
    collar.add(buildRomanKit(body, dress.armor, view.steelEnv, steelMaterial, 'chest'));
    hips.add(buildRomanKit(body, dress.armor, view.steelEnv, steelMaterial, 'hips'));
  }
  // The scissor's scales are the scale tile on his coat's shell (detailmaps.js) where the maps are drawn, as every scale coat's
  // are; scale by scale (some 1100 plates, 95 000 triangles a man) only where the shell does not wear the tile.
  if (dress.armor?.kind === 'scissor' && !skin.detailMeshes.some((mesh) => mesh.userData.detailMaps === 'scale')) {
    collar.add(buildScaleShirt(body, dress.armor.color, view.steelEnv, steelMaterial, 'chest'));
    hips.add(buildScaleShirt(body, dress.armor.color, view.steelEnv, steelMaterial, 'hips'));
  }
  // How far what is worn on the chest stands out behind the spine, before it and over the shoulders: a photo head's hair rests
  // on it (hairColliders, hairswing.js).
  const armourShell = dress.armor && !simple ? armourReach(collar) : null;
  const armourBack = armourShell?.back ?? 0;
  if (dress.banner) {
    const banner = buildBanner(body, dress.banner, dress.greatBanner, dress.bannerLook, dress.crest);
    banner.userData.banner = true;
    collar.add(banner);
  }
  // An army's field signs on the chest and back (armythemes.js): cloth, set to his trunk.
  const signs = buildSigns(dress);
  if (signs) {
    signs.userData.signs = true;
    signsLocal(body).decompose(signs.position, signs.quaternion, signs.scale);
    collar.add(signs);
  }

  // Bone layer: the anatomical skeleton, moved rigidly with the rig. The skin view draws none (the body carries its own bony
  // landmarks), so the pieces are built when the bone or muscle view is first shown (ensureSkeleton): until then, empty groups.
  const skeleton = BONES.map(() => new THREE.Group());

  // Every worn thing drawn from both sides (toon.js doubleSided): the helmet, its knocked-off copy, the kit on the hands, feet,
  // chest and hips (gauntlets, sabatons, the ō-yoroi's boards, harness plates, a machine's shells and an exoskeleton's frame).
  doubleSided(headgear?.group);
  for (const prop of headProps) {
    doubleSided(prop.worn);
    doubleSided(prop.loose);
  }
  for (const { object } of attachments) doubleSided(object);
  const physicsLayer = buildPhysicsLayer(fighter, layers);
  if (simple) thinOut(layers.skin, skinMesh);
  view.scene.add(group);
  const fighterView = {
    // (The hilts at his belt: hidden while that weapon is in his hand, updateFighterView.)
    sheathHilts: hips.userData.hilts ?? null,
    fighter, group, layers, bones, built, skinMesh, skinOutline, muscle: null, skeleton, skeletonBuilt: false, attachments, shells, slosh: skin.slosh,
    baseColors, vertexSegment, damageVersion: -1, headProps, dangles, swings: headgear?.swings ?? [], steelMesh, steelOutline: skin.steelOutline, detailMeshes: skin.detailMeshes, detailOutlines: skin.detailOutlines,
    ...physicsLayer, head: headView, layer: 'skin', frames: built.bindFrames, lacquer, rigid, machine, bodyStyle,
    // (Never posed yet: his first pose is taken whole, not turned from the bind pose by at most RIG.maxTurnPerFrame a bone,
    // coherentFrames. A man built facing well away from the bind pose's front, a portrait from behind or a fighter placed
    // facing back, had his trunk's bones held near the bind pose's heading while his limbs took the pose: his chest and
    // shorts drawn inside out, torn across where the trunk's skin met the limbs'.)
    stale: true,
    // The helmet as worn (lifted off and thrown when a blow knocks it off: updateProps), and whether it hid the face.
    helmetWorn: headgear?.group ?? null, headTuck, faceHidden, armourBack, armourShell,
    // (For a crowd template: what its baked helmet does to the head under it, faceCrowdMan.)
    helm: headgear ? { hidesHair: Boolean(headgear.hidesHair), showsBeard: Boolean(headgear.showsBeard), closed: CLOSED_HELMS.includes(dress.head?.kind) } : null,
  };
  if (later) queueSkin(fighterView, wanted);
  return fighterView;
}

/** Every mesh under `root` marked as drawn with one head of a crowd template's two (crowdview.js HEAD_VARIANT). */
function headVariant(root, variant) {
  root.traverse((object) => {
    if (object.isMesh) object.userData.crowdVariant = variant;
  });
}

// ---- The skin, built in slices -------------------------------------------------------------------

/**
 * How a dear body style is brought in (the default V7: a loft wrapped onto the flesh field, ~0.15-0.3 s, and its maps, ~0.5-1 s a
 * composition bucket): a fighter whose skin is not ready is drawn at once in the plain loft and queued; each frame `pumpSkinBuilds`
 * works a few milliseconds (`sliceMs`) on the nearest queued body, and when his mesh and maps are done his skin is swapped for it in
 * one frame. A body built once is kept (bodystyles.js cachedSkinMesh): the same man again (a restart, a mirror bout, another of a
 * cast) is ready at once. `farDistance`: built on this thread (no worker), a man farther than this from the camera waits until he comes
 * nearer (no frame time for the unseen); the workers take every body, the nearest first.
 * `now`: build at once instead (tools, design sheets, tests). `workers`: how many skin workers (skinworker.js) build them where they can be
 * had, so the page's thread only swaps the finished skin in (0: none, all on this thread).
 */
export const SKIN_BUILD = { slicedStyles: ['v7', 'base'], sliceMs: 5, farDistance: 30, now: false, workers: 2 };
/**
 * A textured skin by the picture's quality tier (levelmode/quality.js: a stage's, 'high' anywhere else): on `low` it keeps its colour
 * and occlusion maps and drops the normal and roughness maps (a cheaper pixel, the anatomy still painted); both programs are compiled
 * beforehand (shaderWarmers), so a change of tier is not a stall.
 */
const skinQuality = { tier: 'high' };
export function setSkinQuality(fighterViews, tier) {
  if (skinQuality.tier === tier) return;
  skinQuality.tier = tier;
  for (const fighterView of fighterViews) {
    for (const mesh of [fighterView.skinMesh, ...(fighterView.detailMeshes ?? [])]) if (mesh) skinForTier(mesh.material);
  }
}
function skinForTier(material) {
  const full = material.userData.fullMaps;
  if (!full) return;
  const low = skinQuality.tier === 'low';
  const normalMap = low ? null : full.normalMap;
  const roughnessMap = low ? null : full.roughnessMap;
  if (material.normalMap === normalMap && material.roughnessMap === roughnessMap) return;
  Object.assign(material, { normalMap, roughnessMap, roughness: low && full.roughnessMap ? SKIN_LOW_ROUGHNESS : full.roughness, needsUpdate: true });
}
const SKIN_LOW_ROUGHNESS = 0.62;
// The helmets that close over the whole face (wardrobe.js): the head under them is not drawn.
const CLOSED_HELMS = ['greatHelm', 'stechhelm', 'bascinet', 'proximityHood'];
// Aluminized cloth: an aluminium film (~90% reflective) over fabric; a little less a mirror than polished steel.
const FOIL = { metalness: 0.85, envMapIntensity: 1.2 };

/** A body's skin in a style if it is built and its maps are made: a fighter's own copy (his dents move its points), else null. */
function readySkin(body, style) {
  const cached = cachedSkinMesh(body, style);
  if (!cached || !readySkinTextures(body, style, cached)) return null;
  return { ...cached, positions: cached.positions.slice() };
}

/** A body's skin in a style, built now (and its maps), kept for the next like him. */
function skinNow(body, style) {
  const built = buildSkinMesh(body, style);
  storeSkinMesh(body, style, built);
  skinTexturesNow(body, style, built);
  return { ...built, positions: built.positions.slice() };
}

// How strongly the sky is mirrored in a fabric tile's face (satin, lace: skinParts), of what steel takes.
const FABRIC_SHEEN = 0.9;
// The armour tiles a harness's decoration is drawn over (detailmaps.js DETAIL_ARMOUR): its plate, its fluting, its edges.
const DECOR_TILES = ['plate', 'fluted', 'harnessEdge'];

/**
 * A built skin made into meshes over the rig's bones: the body (toon, or the style's maps), the steel apart, their ink, the colours
 * painted, which segment each vertex is, and the soft shell that dents it.
 */
function skinParts(view, fighter, built, bodyStyle, bones, { machine, lacquer, soft = true }) {
  const { body } = fighter;
  const look = lookOf(body.inputs);
  const corner = CORNER_COLORS[fighter.corner];
  // The skin's maps (cached per composition bucket, so a second fighter like him costs nothing).
  const spec = styleSpec(bodyStyle).tex;
  const maps = spec && built.uvs ? skinTexturesNow(body, bodyStyle, built) : null;
  if (maps) built.skinMaps = { textures: maps, upgrade: Boolean(spec.upgrade) };
  const baseColors = paintBody(built, body, look, corner);
  // Steel is drawn apart, as metal; everything else is the toon body.
  const steelTriangle = (triangle) => built.steelMask?.[built.indices[triangle * 3]] && built.steelMask[built.indices[triangle * 3 + 1]] && built.steelMask[built.indices[triangle * 3 + 2]];
  const triangles = machine ? 0 : built.indices.length / 3;
  const bodyIndices = [];
  const steelIndices = [];
  // Armour drawn with the detail maps (detailmaps.js: its texture coordinates in a kind's band): each kind apart, in its own material.
  const detailIndices = DETAIL_MAPS.on && built.uvs ? {} : null;
  // Cloth drawn with the cloth atlas (its coordinates in a family's cell, detailmaps.js clothUvAt): all of it in one material.
  const clothIndices = [];
  // Cloth of a metal family (aluminized: detailmaps.js CLOTH_FAMILIES `metal`) in a metallic material of its own.
  const foilIndices = [];
  // What is worn over the skin and drawn in the skin's material (leather, lacquered shells, lacing, bindings: a triangle none of
  // whose corners is skin), apart from the skin, where the armour is drawn apart (the detail maps): double-sided, as all armour is.
  const wornIndices = [];
  const wornTriangle = (triangle) => built.skinMask && [0, 1, 2].every((corner) => !built.skinMask[built.indices[triangle * 3 + corner]]);
  for (let triangle = 0; triangle < triangles; triangle += 1) {
    const first = built.indices[triangle * 3];
    const kind = detailIndices ? detailKindOf(built.uvs[first * 2]) : null;
    const cell = detailIndices && !kind ? clothCellOf(built.uvs[first * 2], built.uvs[first * 2 + 1]) : null;
    const cloth = cell !== null;
    const target = kind ? (detailIndices[kind] ??= []) : steelTriangle(triangle) ? steelIndices : cloth ? (metalClothCell(cell) ? foilIndices : clothIndices) : detailIndices && wornTriangle(triangle) ? wornIndices : bodyIndices;
    target.push(first, built.indices[triangle * 3 + 1], built.indices[triangle * 3 + 2]);
  }
  const skinMesh = skinnedMesh(built, bones, baseColors.slice(), { indices: Uint32Array.from(bodyIndices) });
  const steel = doubleSided(steelMaterial(view.steelEnv, { skinning: true, ...lacquer }));
  // The harness's decoration on its steel drawn without a tile (a gorget, the maps off), measured on the body as it stands.
  const steelDecor = outfitOf(body.inputs).look.armor?.decor;
  if (steelDecor) armourDecorMaterial(steel, steelDecor, { space: 'local' });
  let steelMesh = null;
  let steelOutline = null;
  if (steelIndices.length) {
    steelMesh = skinnedMesh(built, bones, null, { indices: Uint32Array.from(steelIndices), material: steel, share: skinMesh.geometry });
    steelOutline = outlineFor(steelMesh);
  }
  const detailMeshes = [];
  const detailOutlines = [];
  if (detailIndices) {
    const dress = dressFor(body.inputs, corner);
    const roles = roleColors(dress, new THREE.Color(skinHex(look)));
    // Leather or horn (`armor.matte`) is not metal: the same maps, no metalness.
    const matte = Boolean(dress.armor?.matte);
    // Laced lamellar's cords: the armour's own `cord`, else its people's (outfits.js FACTIONS `lamellarCord`), else its lace;
    // Japanese kozane keep their lace. Lacquer over iron (a Japanese kit's) is less of a mirror than bright steel.
    const cord = dress.armor?.cord ?? FACTIONS[factionOf(body.inputs)]?.lamellarCord;
    const laces = cord ? [new THREE.Color(cord), new THREE.Color(cord)] : [roles.lace, roles.lace];
    // The other tiles' masks (detailmaps.js DETAIL_ARMOUR `masks`): rivet heads and fittings in the kit's gilt, lacing in its lace.
    // (`fittings`: a corset's, its eyelets in the gilt and its lace in the lace.)
    const masked = { gold: [roles.gold, roles.gold], lace: [roles.lace, roles.lace], fittings: [roles.gold, roles.lace] };
    const cords = { ...Object.fromEntries(Object.entries(DETAIL_ARMOUR).filter(([, spec]) => spec.masks).map(([kind, spec]) => [kind, masked[spec.masks]])), lamellae: laces, kozane: [roles.lace, roles.lace] };
    for (const [kind, indices] of Object.entries(detailIndices)) {
      // A fabric tile (detailmaps.js DETAIL_ARMOUR `fabric`: satin, lace) is cloth, in its role's own colour: its roughness and
      // what little of it is metal (eyelets) are the tile's, and the sky shows faintly in it as it does in any smooth face
      // (FABRIC_SHEEN: satin's sheen is that reflection, drawn out along its floats by the tile's relief).
      const fabric = Boolean(DETAIL_ARMOUR[kind]?.fabric);
      const base = fabric ? new THREE.MeshStandardMaterial({ color: 0xffffff, vertexColors: true, skinning: true, envMap: view.steelEnv, envMapIntensity: FABRIC_SHEEN })
        : matte ? new THREE.MeshStandardMaterial({ color: 0xffffff, vertexColors: true, skinning: true, roughness: 1, metalness: 0 }) : steelMaterial(view.steelEnv, { skinning: true, ...lacquer });
      const metalness = fabric ? 1 : lacquer.metalness ?? (kind === 'kozane' ? 0.5 : 1);
      // (A laced tile's plates each their own tone: armourDetailMaterial `plates`.)
      const laced = DETAIL_ARMOUR[kind]?.masks === 'lace' && DETAIL_ARMOUR[kind].columns ? [DETAIL_ARMOUR[kind].columns, DETAIL_ARMOUR[kind].rows] : null;
      const material = doubleSided(armourDetailMaterial(base, kind, { cords: cords[kind] ?? null, matte: matte && !fabric, metalness, plates: laced }));
      // (The tile's roughness as drawn, not polished as kept steel is.)
      if (fabric) material.roughness = 1;
      // The decoration over a plate harness (outfits.js ARMOUR_DECOR): its bands along the plates' field and fluting, its
      // borders gilt along the edge strips.
      if (dress.armor?.decor && DECOR_TILES.includes(kind)) armourDecorMaterial(material, dress.armor.decor, { tile: tileSize(kind)[0], edge: kind === 'harnessEdge' });
      const mesh = skinnedMesh(built, bones, null, { indices: Uint32Array.from(indices), material, share: skinMesh.geometry });
      mesh.userData.detailMaps = kind;
      detailMeshes.push(mesh);
      detailOutlines.push(outlineFor(mesh));
    }
    if (clothIndices.length) {
      const mesh = skinnedMesh(built, bones, null, { indices: Uint32Array.from(clothIndices), material: doubleSided(clothMaterial()), share: skinMesh.geometry });
      mesh.userData.detailMaps = 'cloth';
      detailMeshes.push(mesh);
      detailOutlines.push(outlineFor(mesh));
    }
    if (foilIndices.length) {
      const mesh = skinnedMesh(built, bones, null, { indices: Uint32Array.from(foilIndices), material: doubleSided(clothMaterial(view.steelEnv)), share: skinMesh.geometry });
      mesh.userData.detailMaps = 'cloth';
      detailMeshes.push(mesh);
      detailOutlines.push(outlineFor(mesh));
    }
    if (wornIndices.length) {
      // (The skin's own material made again, its maps and all, for these faces: the quality tier switches it with the skin's.)
      const mesh = skinnedMesh(built, bones, null, { indices: Uint32Array.from(wornIndices), share: skinMesh.geometry });
      doubleSided(mesh.material);
      mesh.userData.detailMaps = 'worn';
      detailMeshes.push(mesh);
      detailOutlines.push(outlineFor(mesh));
    }
  }
  // Which body segment each skin vertex belongs to, by its strongest bone.
  const vertexSegment = Array.from({ length: built.positions.length / 3 }, (_, vertex) => (built.skinMask[vertex] ? BONE_SEGMENT[BONES[built.skinIndex[vertex * 4]]] : null));
  const skinOutline = outlineFor(skinMesh);
  const shell = soft ? new SoftShell(null, null, body.segments.trunk.fleshFirmness, { mesh: skinMesh, recomputeNormals: false, fixed: built.rigid }) : null;
  // A fat base-style body's belly, breasts and buttocks follow the frame on springs of their own (fatslosh.js), on the shell's points.
  const slosh = shell && built.slosh ? new FatSlosh(built.slosh, shell, built.bindFrames, BONES) : null;
  return { built, baseColors, skinMesh, skinOutline, steelMesh, steelOutline, detailMeshes, detailOutlines, vertexSegment, shell, slosh };
}

/**
 * A fighter's cloth: the look's own skin material (a Lambert one made standard, so the relief shows), wearing the cloth atlas
 * (detailtex.js clothDetailMaterial). One per fighter, as his skin's is (a ghosted man's goes see-through on its own).
 * `metalEnv`: aluminized cloth, drawn as metal (its colour the film's sheen, its roughness the atlas's) lit by that reflection map.
 */
function clothMaterial(metalEnv = null) {
  if (metalEnv) return clothDetailMaterial(steelMaterial(metalEnv, { skinning: true, metalness: FOIL.metalness, envMapIntensity: FOIL.envMapIntensity }));
  const base = surface(0xffffff, { skinning: true, vertexColors: true, roughness: 0.85 });
  const standard = base.isMeshLambertMaterial ? new THREE.MeshStandardMaterial({ color: base.color, vertexColors: true, skinning: true, roughness: 0.85, metalness: 0 }) : base;
  return clothDetailMaterial(standard);
}

// Bodies being built, by the body's key: { body, style, steps, built, phase, views: the fighter views waiting for it }.
const skinBuilds = new Map();
const skinBuildKey = (body, style) => `${style}|${JSON.stringify(body.inputs)}`;

function queueSkin(fighterView, style) {
  const job = skinJob(fighterView.fighter.body, style);
  job.views.add(fighterView);
  fighterView.skinPending = style;
}
function skinJob(body, style) {
  const key = skinBuildKey(body, style);
  let job = skinBuilds.get(key);
  if (!job) {
    job = { body, style, steps: null, built: null, phase: 'mesh', views: new Set(), keep: false };
    skinBuilds.set(key, job);
  }
  return job;
}

/**
 * Bodies that will be drawn soon (the intro's legends, before their chapter comes): their skins built ahead, in the workers, so
 * they are ready when their men are. Nothing is swapped; the body and its maps are kept (cachedSkinMesh) for when they are built.
 */
export function prefetchSkins(bodies, style = BODY_STYLE) {
  if (!SKIN_BUILD.slicedStyles.includes(style)) return 0;
  let queued = 0;
  for (const body of bodies) {
    if (cachedSkinMesh(body, style)) continue;
    skinJob(body, style).keep = true;
    queued += 1;
  }
  return queued;
}

/** How many fighters wait for their skin, and how many bodies are queued. */
export function skinBuildStats() {
  let waiting = 0;
  for (const job of skinBuilds.values()) for (const fighterView of job.views) if (!fighterView.disposed && fighterView.skinPending === job.style) waiting += 1;
  return { waiting, bodies: skinBuilds.size, jobs: [...skinBuilds.values()].map((job) => `${job.style} ${job.phase} ${job.views.size}`), ...skinTimes };
}
// What the slices have cost (ms): the longest frame's share, and the longest swap; how many swaps.
const skinTimes = { longestPump: 0, longestSwap: 0, swaps: 0, longestStep: 0, longestStepIs: '' };
/** One slice of a builder (a generator's next step), timed. */
function stepOf(steps) {
  const started = performance.now();
  const next = steps.next();
  const took = performance.now() - started;
  if (took > skinTimes.longestStep) Object.assign(skinTimes, { longestStep: took, longestStepIs: String(next.done ? 'the last' : next.value) });
  return next;
}

/**
 * Work on the queued skins for about `budgetMs` (Infinity: all of them, now): the body of the waiting man nearest the camera first;
 * a body whose men are all farther than SKIN_BUILD.farDistance waits (unless all are wanted now). Done, each waiting man's skin is
 * swapped. Returns how many were swapped.
 */
export function pumpSkinBuilds(view, budgetMs = SKIN_BUILD.sliceMs) {
  const started = performance.now();
  const all = budgetMs === Infinity;
  let swapped = 0;
  const camera = view.camera.position;
  // The bodies waiting, the nearest man's first (a body no one waits for any more is dropped).
  const order = [];
  for (const [key, job] of skinBuilds) {
    for (const fighterView of job.views) if (fighterView.disposed || fighterView.skinPending !== job.style) job.views.delete(fighterView);
    if (!job.views.size && !job.keep) {
      skinBuilds.delete(key);
      continue;
    }
    // (A body built ahead, no one waiting for it yet: after everyone who is.)
    let nearest = job.views.size ? Infinity : SKIN_BUILD.farDistance * 2;
    for (const fighterView of job.views) {
      const x = fighterView.fighter.x;
      nearest = Math.min(nearest, Math.hypot(x[P.pelvis * 3] - camera.x, x[P.pelvis * 3 + 1] - camera.y, x[P.pelvis * 3 + 2] - camera.z));
    }
    order.push({ key, job, nearest });
  }
  order.sort((a, b) => a.nearest - b.nearest);
  const swap = (key, job) => {
    skinBuilds.delete(key);
    for (const fighterView of job.views) {
      const swapStarted = performance.now();
      if (!swapSkin(view, fighterView, job.style, job.built)) continue;
      swapped += 1;
      skinTimes.swaps += 1;
      skinTimes.longestSwap = Math.max(skinTimes.longestSwap, performance.now() - swapStarted);
    }
  };
  // Ready (built here or by the worker, or by another man's job): swapped, one body a frame (a swap is some milliseconds of its own).
  for (const { key, job } of order) {
    if (job.phase === 'mesh' || job.phase === 'worker') {
      const cached = cachedSkinMesh(job.body, job.style);
      if (cached) Object.assign(job, { built: cached, phase: 'maps', steps: null });
    }
    if (job.phase === 'maps' && readySkinTextures(job.body, job.style, job.built)) job.phase = 'done';
    if (job.phase === 'done' && (all || !swapped)) swap(key, job);
  }
  // The worker takes the rest, nearest first, as many as asked of it (it builds them one after another).
  const workers = all ? null : skinWorkers();
  if (workers) {
    for (const { job, nearest } of order) {
      if (job.phase !== 'mesh' || job.noWorker) continue;
      // To the worker with the least asked of it.
      const worker = workers.reduce((least, next) => (next.load < least.load ? next : least));
      worker.load += 1;
      job.id = (skinWorkerState.next += 1);
      job.phase = 'worker';
      skinWorkerState.asked.set(job.id, { job, worker });
      worker.thread.postMessage({ id: job.id, inputs: job.body.inputs, style: job.style, check: bodyCheck(job.body), known: [...skinTextureCache.map.keys()], detailMaps: DETAIL_MAPS.on, photoHead: NECK_JOIN.photoHead });
    }
  }
  // What no worker takes (none could be made, or the body was refused), or everything now (`all`): built here, a slice at a time.
  for (const { key, job, nearest } of order) {
    if (!skinBuilds.has(key) || job.phase === 'done' || (job.phase === 'worker' && !all)) continue;
    if (nearest > SKIN_BUILD.farDistance && !all) continue;
    if (performance.now() - started >= budgetMs) break;
    if (job.phase === 'worker') Object.assign(job, { phase: 'mesh', noWorker: true });
    while (job.phase !== 'done' && performance.now() - started < budgetMs) {
      if (job.phase === 'mesh') {
        job.steps ??= buildSkinMeshSteps(job.body, job.style);
        const next = stepOf(job.steps);
        if (!next.done) continue;
        Object.assign(job, { built: next.value, steps: null, phase: 'maps' });
        storeSkinMesh(job.body, job.style, job.built);
      } else if (readySkinTextures(job.body, job.style, job.built)) job.phase = 'done';
      else {
        job.steps ??= skinTexturesSteps(job.body, job.style, job.built);
        if (stepOf(job.steps).done) Object.assign(job, { steps: null, phase: 'done' });
      }
    }
    if (job.phase === 'done' && (all || !swapped)) swap(key, job);
  }
  if (!all && skinBuilds.size + swapped) skinTimes.longestPump = Math.max(skinTimes.longestPump, performance.now() - started);
  return swapped;
}

/**
 * The skin workers (skinworker.js, SKIN_BUILD.workers of them), made the first time they are wanted: from the page's own copy of
 * the code when the game is one bundled file (a script element `skin-worker-source`, tools/bundle.js), else from the module beside
 * this one. Null where none can be had (SKIN_BUILD.workers 0, or one failed to start): the skins are then built on this thread, a
 * few milliseconds a frame.
 */
const skinWorkerState = { workers: undefined, next: 0, asked: new Map(), failed: false };
function skinWorkers() {
  if (!SKIN_BUILD.workers || skinWorkerState.failed || typeof Worker === 'undefined' || typeof document === 'undefined') return null;
  if (skinWorkerState.workers !== undefined) return skinWorkerState.workers;
  // It cannot be made, or dies: what any was asked is built here instead.
  const fail = () => {
    skinWorkerState.failed = true;
    for (const worker of skinWorkerState.workers ?? []) worker.thread.terminate();
    skinWorkerState.workers = null;
    for (const { job } of skinWorkerState.asked.values()) Object.assign(job, { phase: 'mesh', noWorker: true });
    skinWorkerState.asked.clear();
  };
  const workers = [];
  try {
    const source = document.getElementById('skin-worker-source')?.textContent;
    const main = document.querySelector('script[type="module"][src]')?.src ?? document.baseURI;
    const url = source ? URL.createObjectURL(new Blob([source], { type: 'text/javascript' })) : new URL('skinworker.js', new URL('.', main));
    const count = Math.max(1, Math.min(SKIN_BUILD.workers, (navigator.hardwareConcurrency ?? 2) - 1));
    for (let index = 0; index < count; index += 1) workers.push({ thread: source ? new Worker(url) : new Worker(url, { type: 'module' }), load: 0 });
  } catch {
    skinWorkerState.workers = workers;
    fail();
    return null;
  }
  for (const worker of workers) {
    worker.thread.onerror = fail;
    worker.thread.onmessage = ({ data }) => {
      const asked = skinWorkerState.asked.get(data.id);
      skinWorkerState.asked.delete(data.id);
      worker.load = Math.max(0, worker.load - 1);
      const job = asked?.job;
      if (!job || job.phase !== 'worker') return;
      if (!data.built) {
        // Refused (his body came out otherwise there) or failed: built here.
        Object.assign(job, { phase: 'mesh', noWorker: true });
        return;
      }
      storeSkinMesh(job.body, job.style, data.built);
      if (data.maps) storeSkinTextures(skinTextureKey(job.body, job.style, data.built), data.maps);
      Object.assign(job, { built: data.built, phase: 'maps' });
      skinTimes.workerMs = Math.max(skinTimes.workerMs ?? 0, data.ms);
    };
  }
  skinWorkerState.workers = workers;
  return workers;
}

/**
 * Swap a fighter's skin for the style now ready, in one frame: his bones, head, kit and soft flesh stay; only the body mesh, its
 * steel, ink and colours are new. Not once a part is cut off (the cut lifted triangles out of the skin drawn): he stays as he is.
 */
function swapSkin(view, fighterView, style, made = null) {
  if (fighterView.skinPending !== style) return false;
  fighterView.skinPending = null;
  if (fighterView.disposed || fighterView.severedBones?.size || fighterView.headDetached || fighterView.trunkSplit) return false;
  const built = readySkin(fighterView.fighter.body, style) ?? (made ? { ...made, positions: made.positions.slice() } : null);
  if (!built) return false;
  // (A skin still held from the swap before is let go first: its old one is dropped now.)
  releaseSkin(view, fighterView);
  const old = [fighterView.skinMesh, fighterView.skinOutline, fighterView.steelMesh, fighterView.steelOutline, ...(fighterView.detailMeshes ?? []), ...(fighterView.detailOutlines ?? [])].filter(Boolean);
  const skin = skinParts(view, fighterView.fighter, built, style, fighterView.bones, { machine: fighterView.machine, lacquer: fighterView.lacquer, soft: !fighterView.rigid });
  const { layers } = fighterView;
  if (skin.steelMesh) layers.skin.add(skin.steelMesh, skin.steelOutline);
  for (const mesh of [...skin.detailMeshes, ...skin.detailOutlines]) layers.skin.add(mesh);
  layers.skin.add(skin.skinMesh, skin.skinOutline);
  Object.assign(fighterView, { built, skinMesh: skin.skinMesh, skinOutline: skin.skinOutline, steelMesh: skin.steelMesh, steelOutline: skin.steelOutline, detailMeshes: skin.detailMeshes, detailOutlines: skin.detailOutlines, baseColors: skin.baseColors, vertexSegment: skin.vertexSegment, bodyStyle: style, damageVersion: -1 });
  const entry = fighterView.shells.find((shell) => shell.key === 'body');
  if (entry && skin.shell) entry.shell = skin.shell;
  fighterView.slosh = skin.slosh;
  // As he was drawn: ghosted or not, his ink, his shadow; and as wet (wetview.js).
  setLayer(fighterView, fighterView.layer);
  wetDress(fighterView);
  // (In the open air the figure shade and the haze are laid on what he wears every few frames (env/index.js envUpdate):
  // laid on the new skin now, before its programs are made, or they were made once without them and again with them a
  // few frames later.)
  if (view.env?.on && view.env.place === view.place) {
    envDressAll(fighterView.group);
    sweepFigureShade(fighterView.group);
  }
  holdSkin(view, fighterView, old, [skin.skinMesh, skin.skinOutline, skin.steelMesh, skin.steelOutline, ...skin.detailMeshes, ...skin.detailOutlines].filter(Boolean));
  return true;
}

// ---- a new skin held unseen while its programs link ---------------------------------------------------------------------
//
// A man's new skin brings programs not built before (its maps, its cloth's sway, the wetness over it: five to seven in a
// duel, a battle or the castle, at one swap a second or so into play), and building them where it is first drawn stalled
// that frame for all of them, one after another (ANGLE on Metal: tens of ms each on a quiet card, a few hundred on a busy
// one). So the new skin is put on with the old one still drawn, and is itself only primed each frame (shaderprime.js: set
// up, not drawn, its programs linking alongside one another) until a frame finds every program it is drawn with done; the
// old one is dropped then, and the new one drawn from the next frame. What he wears and how he is posed is the same in
// either (the bones are one): only which mesh is seen, for the few frames of the links, differs.

/** `maxMs`: the longest a new skin is held before it is shown anyway (a program not done by then is waited for where it is drawn, as before). */
export const SKIN_HOLD = { maxMs: 3000 };

function holdSkin(view, fighterView, old, fresh) {
  if (!canPrimeShaders(view.renderer)) {
    dropSkin(fighterView, old);
    return;
  }
  // (Primed wherever the camera looks, so that the links are begun at once: frustum culling off while held.)
  const kept = fresh.map((mesh) => [mesh, mesh.frustumCulled]);
  for (const mesh of fresh) mesh.frustumCulled = false;
  (view.skinHolds ??= new Map()).set(fighterView, { old, fresh, kept, since: performance.now() });
}

/** The held skin of `fighterView` shown: its old one dropped, its culling as it was. */
function releaseSkin(view, fighterView) {
  const hold = view.skinHolds?.get(fighterView);
  if (!hold) return;
  view.skinHolds.delete(fighterView);
  for (const [mesh, culled] of hold.kept) mesh.frustumCulled = culled;
  if (!fighterView.disposed) dropSkin(fighterView, hold.old);
}

function dropSkin(fighterView, old) {
  for (const mesh of old) fighterView.layers.skin.remove(mesh);
  const holder = new THREE.Group();
  holder.add(...old);
  disposeObject(holder);
}

/** The frame drawn with the held skins primed, not drawn; each one whose programs were all done in it shown from the next frame. */
function drawHoldingSkins(view) {
  const held = new Set();
  for (const hold of view.skinHolds?.values() ?? []) for (const mesh of hold.fresh) held.add(mesh);
  // (Merged pieces held from the frame after they were made: rigidHold.)
  for (const [fighterView, hold] of view.rigidHolds ?? []) {
    fighterView.rigidMerge.held = 'priming';
    for (const mesh of hold.meshes) held.add(mesh);
  }
  const prime = openShaderPrime(view.renderer, { scenes: [view.scene], only: (object) => held.has(object) });
  if (!prime) {
    for (const fighterView of [...(view.skinHolds?.keys() ?? [])]) releaseSkin(view, fighterView);
    for (const fighterView of [...(view.rigidHolds?.keys() ?? [])]) rigidRelease(view, fighterView);
    drawFrame(view);
    return;
  }
  try {
    drawFrame(view);
  } finally {
    prime.close();
  }
  const now = performance.now();
  for (const [fighterView, hold] of [...(view.skinHolds ?? [])]) {
    // (A mesh not drawn at all, hidden or out of the picture, is not waited for: its programs are built where it is first drawn.)
    const done = hold.fresh.every((mesh) => !prime.seen(mesh) || prime.clean(mesh));
    if (done || fighterView.disposed || now - hold.since > SKIN_HOLD.maxMs) releaseSkin(view, fighterView);
  }
  for (const [fighterView, hold] of [...(view.rigidHolds ?? [])]) {
    const done = hold.meshes.every((mesh) => !prime.seen(mesh) || prime.clean(mesh));
    if (done || fighterView.disposed || now - hold.since > SKIN_HOLD.maxMs) rigidRelease(view, fighterView);
  }
}

/**
 * A man's merged pieces just made (rigidmerge.js rigidBuild): not drawn the frame they are made in, then primed each
 * frame (drawHoldingSkins) with his pieces drawn as before, until every program they draw with is done; then drawn in
 * place of the pieces. As a new skin is held, and for the same reason: a program built where it is first drawn stalls
 * that frame. Where programs cannot be linked side by side they are shown at once (built where first drawn, as before).
 */
function rigidHold(view, fighterView) {
  if (!canPrimeShaders(view.renderer)) {
    rigidShow(fighterView);
    return;
  }
  const meshes = rigidMeshesOf(fighterView);
  // (Primed wherever the camera looks, as a held skin is.)
  for (const mesh of meshes) mesh.frustumCulled = false;
  fighterView.rigidMerge.held = 'new';
  (view.rigidHolds ??= new Map()).set(fighterView, { meshes, since: performance.now() });
}

function rigidRelease(view, fighterView) {
  const hold = view.rigidHolds?.get(fighterView);
  if (!hold) return;
  view.rigidHolds.delete(fighterView);
  for (const mesh of hold.meshes) mesh.frustumCulled = true;
  if (!fighterView.disposed) rigidShow(fighterView);
}

/** The physics layer: particles, constraints, motor targets, collision capsules. */
function buildPhysicsLayer(fighter, layers) {
  const particleMaterial = new THREE.MeshBasicMaterial({ color: 0xffd34d });
  const particles = fighter.body.masses.map((mass) => {
    const sphere = new THREE.Mesh(new THREE.SphereGeometry(0.014 + 0.004 * Math.cbrt(mass), 10, 8), particleMaterial);
    layers.physics.add(sphere);
    return sphere;
  });
  const lineCount = fighter.constraints.length + fighter.body.masses.length;
  const lines = new THREE.LineSegments(new THREE.BufferGeometry(), new THREE.LineBasicMaterial({ vertexColors: true, transparent: true, opacity: 0.9 }));
  lines.geometry.setAttribute('position', new THREE.BufferAttribute(new Float32Array(lineCount * 6), 3));
  const colors = new Float32Array(lineCount * 6);
  fighter.constraints.forEach((constraint, index) => {
    const color = constraint.compliance === 0 ? [1, 1, 1] : [0.55, 0.6, 0.7];
    colors.set([...color, ...color], index * 6);
  });
  for (let index = fighter.constraints.length; index < lineCount; index += 1) colors.set([0.3, 1, 0.5, 0.3, 1, 0.5], index * 6);
  lines.geometry.setAttribute('color', new THREE.BufferAttribute(colors, 3));
  lines.frustumCulled = false;
  layers.physics.add(lines);
  const capsuleMaterial = new THREE.MeshBasicMaterial({ color: 0x46e0ff, wireframe: true, transparent: true, opacity: 0.35 });
  const capsuleMeshes = capsules(fighter).map((capsule) => {
    const isSphere = capsule.a === capsule.b;
    const mesh = new THREE.Mesh(isSphere ? new THREE.SphereGeometry(capsule.radius, 12, 8) : new THREE.CylinderGeometry(capsule.radius, capsule.radius, 1, 12, 1, true), capsuleMaterial);
    layers.physics.add(mesh);
    return { capsule, mesh, isSphere };
  });
  const gloveSpheres = ['l', 'r'].map((side) => {
    const mesh = new THREE.Mesh(new THREE.SphereGeometry(WORLD.gloveRadius, 12, 8), capsuleMaterial);
    layers.physics.add(mesh);
    return { index: P[`${side}Hand`], mesh };
  });
  return { particles, lines, capsuleMeshes, gloveSpheres };
}

/**
 * A crowd template: the first of a look built in detail at the bind pose,
 * and everything he wears baked into his skinned body and steel.
 */
function bakeCrowdTemplate(view, fighter, shapeKey = null) {
  const full = detailedView(view, fighter, true);
  view.scene.remove(full.group);
  const { built } = full;
  const frames = built.bindFrames;
  const points = built.bindPoints ?? bindPoints(fighter.body);
  // Head props get knocked off: each fighter wears his own, not baked; a
  // banner is drawn with the side's others (an instanced batch).
  for (const prop of full.headProps) prop.worn.parent?.remove(prop.worn);
  // What can be knocked off him is drawn alone then: its programs built now (warmWorn).
  warmWorn(view, [full.group, ...full.headProps.map((prop) => prop.loose)]);
  full.group.traverse((object) => {
    if (object.userData.banner || object.userData.signs) object.visible = false;
  });
  const seat = fighter.body.lengths.headRadius * HEAD_SEAT;
  const headFrame = frames[BONE.head];
  full.head.group.matrix.copy(frameAt(headFrame, headFrame.origin.map((value, axis) => value - headFrame.y[axis] * seat))).scale(new THREE.Vector3(HEAD_SCALE, HEAD_SCALE, HEAD_SCALE));
  const pieces = [{ root: full.head.group, bone: BONE.head }];
  for (const { object, bone, at } of full.attachments) {
    object.matrix.copy(frameAt(frames[bone], points[at]));
    pieces.push({ root: object, bone });
  }
  const baked = bakePieces(pieces);
  const own = built.positions.length / 3;
  const added = baked.positions.length / 3;
  const join = (Type, first, second) => {
    const joined = new Type(first.length + second.length);
    joined.set(first);
    joined.set(second, first.length);
    return joined;
  };
  // The baked vertices follow the body's own.
  const after = (indices) => indices.map((index) => index + own);
  const bakedSkinIndex = baked.skinIndex.flatMap((bone) => [bone, 0, 0, 0]);
  const bakedSkinWeight = baked.skinIndex.flatMap(() => [1, 0, 0, 0]);
  const template = {
    attributes: {
      position: new THREE.BufferAttribute(join(Float32Array, built.positions, baked.positions), 3),
      normal: new THREE.BufferAttribute(join(Float32Array, built.normals, baked.normals), 3),
      skinIndex: new THREE.Uint16BufferAttribute(join(Uint16Array, built.skinIndex, bakedSkinIndex), 4),
      skinWeight: new THREE.Float32BufferAttribute(join(Float32Array, built.skinWeight, bakedSkinWeight), 4),
    },
    colors: join(Float32Array, full.baseColors, baked.colors),
    bodyIndex: join(Uint32Array, full.skinMesh.geometry.index.array, after(baked.body)),
    steelIndex: join(Uint32Array, full.steelMesh?.geometry.index.array ?? [], after(baked.steel)),
    // Ink round the body and the big one-sided pieces only (see CROWD_VIEW.outlineTriangles).
    bodyOutlineIndex: join(Uint32Array, full.skinMesh.geometry.index.array, after(baked.outlined.body)),
    steelOutlineIndex: join(Uint32Array, full.steelMesh?.geometry.index.array ?? [], after(baked.outlined.steel)),
    vertexSegment: [...full.vertexSegment, ...new Array(added).fill(null)],
    variant: join(Uint8Array, new Uint8Array(own), baked.variant),
    // (Which points were baked on, not the body's own skin and cloth: faceCrowdMan finds the baked head by it.)
    bakedOn: join(Uint8Array, new Uint8Array(own), new Uint8Array(added).fill(1)),
    frames,
    headRadius: fighter.body.lengths.headRadius,
    lacquer: full.lacquer,
    vertices: own + added,
    helm: full.helm,
    // Each index as one GPU attribute, made the first time a man is drawn from it and shared by all who are (crowdView).
    indexAttributes: {},
  };
  disposeFighterView(view, full);
  return shareShape(view, shapeKey, template);
}

/**
 * A template baked, shared where it can be: another colouring of a shape already baked (crowdShapeKey, and the same vertices
 * and triangles: topologyOf) is that shape's vertices, bones, triangles and far body with only its own colours (near, and far
 * by the same merging: clusterColors) and its own steel lacquer. Otherwise its own far body and heads, and it is the shape
 * the next colouring of it shares.
 */
function shareShape(view, shapeKey, template) {
  view.crowdShapes ??= new Map();
  const topology = topologyOf(template);
  const shape = shapeKey === null ? null : view.crowdShapes.get(shapeKey);
  if (shape && shape.topology === topology) {
    // (Its colours cut to the points the shape kept: coverLayers.)
    const colors = shape.kept ? keptOf(template.colors, shape.kept, 3) : template.colors;
    const far = { ...shape.far, colors: clusterColors(shape.far, colors), lacquer: template.lacquer, colorAttribute: null };
    // (And the far batches' coarser body, where the shape has one: farBatchBody.)
    const farther = shape.farther ? { ...shape.farther, colors: clusterColors(shape.farther, colors), lacquer: template.lacquer, colorAttribute: null } : null;
    return { ...shape, colors, lacquer: template.lacquer, colorAttribute: null, users: 0, far, farther };
  }
  template.topology = topology;
  // (Its layers kept inside one another, and what they cover left out: before the far body is made from it.)
  template.kept = CROWD_VIEW.coverLayers ? coverLayers(template) : null;
  template.far = farTemplate(template);
  // The body a far batch draws on the lower tiers (crowdbatch.js CROWD_BATCH.body 'farther'): merged in cells as many times
  // the far body's as a batch stands further off than the far body's own distance, so a cell is as many pixels there as
  // the far body's are where it begins. Made with the template, from the same floats, only where the tier asks.
  template.farther = CROWD_BATCH.body === 'farther' ? farTemplate(template, { cell: CROWD_VIEW.farCell * CROWD_BATCH.fartherCells }) : null;
  splitHeads(template);
  splitHeads(template.far);
  packCrowdBody(template);
  packCrowdBody(template.far);
  if (template.farther) {
    splitHeads(template.farther);
    packCrowdBody(template.farther);
  }
  if (shapeKey !== null && !shape) view.crowdShapes.set(shapeKey, template);
  return template;
}

const TEMPLATE_INDICES = ['bodyIndex', 'steelIndex', 'bodyOutlineIndex', 'steelOutlineIndex'];

/**
 * A template baked with both heads (HEAD_VARIANT): its indices drawn helmed, and apart (`bare`) the triangles a man shows
 * once his helmet is knocked off (bareCrowdHead). A template with no helmet has none.
 */
function splitHeads(template) {
  template.bare = null;
  if (!template.variant?.some((variant) => variant !== HEAD_VARIANT.always)) return;
  template.bare = {};
  for (const name of TEMPLATE_INDICES) {
    template.bare[name] = onlyVariant(template[name], template.variant, HEAD_VARIANT.bare);
    template[name] = withoutVariant(template[name], template.variant, HEAD_VARIANT.bare);
  }
}

/**
 * A crowd body's vertices packed small (meshpack.js), once its far body and its two heads are made from the floats: the
 * normals in three signed bytes, the bones and their weights in a byte each (a skeleton has fewer than 256 bones; the
 * weights still sum to one: packedWeights), and the indices in 16 bits where
 * its vertices fit (its colours and bare-skin marks are packed as they are made: crowdView). On the page and the card
 * alike: unlike a town's, these stay on the page, read again by a limb cut off (weaponview.js liftTriangles), a trunk cut
 * (woundview.js) and the fallen baked after a battle (fallenview.js), which read a packed attribute by its scale.
 * Measured 2026-11-25, the story's Pyongyang (chapter 3, 88 crowd men, each his own template): 64 bytes a vertex and 4 an
 * index were 15 and 2.
 */
function packCrowdBody(body) {
  if (!MESH_PACK.on || body.packed) return;
  body.packed = true;
  const { normal, skinIndex, skinWeight } = body.attributes;
  if (normal && normal.array instanceof Float32Array) body.attributes.normal = packedNormals(normal.array);
  if (skinWeight && skinWeight.array instanceof Float32Array) body.attributes.skinWeight = packedWeights(skinWeight.array);
  if (skinIndex && skinIndex.array.every((bone) => bone < 256)) body.attributes.skinIndex = new THREE.Uint8BufferAttribute(Uint8Array.from(skinIndex.array), 4);
  if (!(body.vertices <= 65536)) return;
  const narrow = (indices) => (indices instanceof Uint16Array ? indices : Uint16Array.from(indices));
  for (const name of TEMPLATE_INDICES) body[name] = narrow(body[name]);
  if (body.bare) for (const name of TEMPLATE_INDICES) body.bare[name] = narrow(body.bare[name]);
}

/** The template's far body (see simplifyTemplate), as GPU attributes shared by every man who uses it. */
function farTemplate(template, options = undefined) {
  const { position, normal, skinIndex, skinWeight, ...rest } = simplifyTemplate(template, options);
  // Far, the steel can be drawn as part of the skin's mesh (one draw call fewer a man), dull in place of shining.
  if (!CROWD_VIEW.farSteelApart) {
    const joined = (a, b) => {
      const both = new Uint32Array(a.length + b.length);
      both.set(a);
      both.set(b, a.length);
      return both;
    };
    rest.bodyIndex = joined(rest.bodyIndex, rest.steelIndex);
    rest.bodyOutlineIndex = joined(rest.bodyOutlineIndex, rest.steelOutlineIndex);
    rest.steelIndex = new Uint32Array(0);
    rest.steelOutlineIndex = new Uint32Array(0);
  }
  return {
    attributes: {
      position: new THREE.BufferAttribute(position, 3),
      normal: new THREE.BufferAttribute(normal, 3),
      skinIndex: new THREE.Uint16BufferAttribute(skinIndex, 4),
      skinWeight: new THREE.Float32BufferAttribute(skinWeight, 4),
    },
    lacquer: template.lacquer,
    indexAttributes: {},
    ...rest,
  };
}

/** A crowd fighter's view: the template's baked body over his own bones. */
function crowdView(view, fighter, template) {
  const body = fighter.body;
  const look = lookOf(body.inputs);
  const corner = CORNER_COLORS[fighter.corner];
  const skinColor = skinHex(look);
  const group = new THREE.Group();
  const layers = Object.fromEntries(LAYERS.map((name) => [name, new THREE.Group()]));
  for (const layer of Object.values(layers)) group.add(layer);
  const bones = BONES.map(() => {
    const bone = new THREE.Bone();
    bone.matrixAutoUpdate = false;
    return bone;
  });
  const frames = boneFrames(bindPoints(body), body);
  const skeleton = new THREE.Skeleton(bones, stretchedInverses(template.frames, frames, body.lengths.headRadius / template.headRadius));
  // His own colours (bruises) and index (a part cut off); the rest is shared.
  const skinMaterial = surface(0xffffff, { skinning: true, vertexColors: true, roughness: 0.55 });
  // (A crowd's steel, its helmets baked in, double-sided as all armour is: toon.js doubleSided.)
  const steelPaint = doubleSided(steelMaterial(view.steelEnv, { skinning: true, ...template.lacquer }));
  // A body of `source` (the template, or its far body) on his skeleton: the skin and the steel, each with its ink.
  const bodyOf = (source) => {
    const geometry = new THREE.BufferGeometry();
    for (const [name, attribute] of Object.entries(source.attributes)) geometry.setAttribute(name, attribute);
    // His colours are his template's, shared with every man of that colouring: nothing paints a crowd man's vertices once
    // built (his wounds and blood are marks laid over them: markview.js), and a cut or a helmet knocked off gives him his
    // own index (setIndex), never a change to the shared one.
    // (In bytes, packedColours: the floats are let go then, as nothing reads a crowd colouring's again but through this.)
    if (!source.colorAttribute) {
      source.colorAttribute = packedColours(source.colors);
      if (source.colorAttribute.array !== source.colors) source.colors = null;
    }
    geometry.setAttribute('color', source.colorAttribute);
    // (Which points are bare skin, shared by the crowd as the rest is: wetview.js. A byte each, read as 0 or 1.)
    geometry.setAttribute('wetSkin', (source.attributes.wetSkin ??= MESH_PACK.on
      ? new THREE.BufferAttribute(Uint8Array.from(source.vertexSegment, (segment) => (segment ? 255 : 0)), 1, true)
      : new THREE.BufferAttribute(Float32Array.from(source.vertexSegment, (segment) => (segment ? 1 : 0)), 1)));
    shareIndex(geometry, source, 'bodyIndex');
    geometry.userData.sharedAttributes = [...Object.keys(source.attributes), 'color'];
    const skinned = (meshGeometry, material) => {
      const mesh = new THREE.SkinnedMesh(meshGeometry, material);
      mesh.bind(skeleton, new THREE.Matrix4());
      mesh.frustumCulled = false;
      return mesh;
    };
    const mesh = skinned(geometry, skinMaterial);
    mesh.castShadow = true;
    // The ink has its own index over the same vertices (and loses a cut-off part with the body).
    const inked = (meshGeometry, index) => {
      const outlineGeometry = new THREE.BufferGeometry();
      for (const [name, attribute] of Object.entries(meshGeometry.attributes)) outlineGeometry.setAttribute(name, attribute);
      shareIndex(outlineGeometry, source, index);
      outlineGeometry.userData.sharedAttributes = Object.keys(meshGeometry.attributes);
      return outlineFor({ isSkinnedMesh: true, geometry: outlineGeometry, skeleton, bindMatrix: new THREE.Matrix4() });
    };
    const outline = inked(geometry, 'bodyOutlineIndex');
    mesh.userData.ink = outline;
    let steel = null;
    let steelOutline = null;
    if (source.steelIndex.length) {
      const steelGeometry = new THREE.BufferGeometry();
      for (const [name, attribute] of Object.entries(geometry.attributes)) steelGeometry.setAttribute(name, attribute);
      shareIndex(steelGeometry, source, 'steelIndex');
      // The colour is his own, but the skin's geometry frees it.
      steelGeometry.userData.sharedAttributes = Object.keys(geometry.attributes);
      steel = skinned(steelGeometry, steelPaint);
      steelOutline = inked(steelGeometry, 'steelOutlineIndex');
      steel.userData.ink = steelOutline;
    }
    return { mesh, outline, steel, steelOutline, baseColors: source.colors, vertexSegment: source.vertexSegment, source };
  };
  const near = bodyOf(template);
  // (Counted, so that a template no man is drawn from any more can be let go: releaseUnusedCrowdTemplates.)
  template.users = (template.users ?? 0) + 1;
  const { mesh: skinMesh, outline: skinOutline, steel: steelMesh } = near;
  layers.skin.add(skinMesh, skinOutline);
  if (steelMesh) layers.skin.add(steelMesh, near.steelOutline);
  // What is his own: the head props he can lose, and anything painted on cloth.
  const headGroup = new THREE.Group();
  headGroup.matrixAutoUpdate = false;
  layers.skin.add(headGroup);
  const dress = leaderDress(dressFor(body.inputs, corner), fighter);
  const garmentColors = { ...roleColors(dress, new THREE.Color(skinColor)), accent: dress.feet.accent };
  const plainSteel = steelMaterial(view.steelEnv, { vertexColors: false, color: garmentColors.steel, ...template.lacquer });
  const allowed = headgearOptions(dress.kind);
  const headProps = (body.inputs.accessories ?? []).filter((kind) => allowed.includes(kind)).map((kind) => {
    const make = () => doubleSided(kind === 'headset' ? headsetMesh(body) : buildHeadProp(kind, body, dress, garmentColors, plainSteel, corner));
    const worn = make();
    if (!worn) return null;
    headGroup.add(worn);
    return { kind, worn, loose: make() };
  }).filter(Boolean);
  const attachments = [];
  let banner = null;
  let signs = null;
  if (dress.armor?.backPrint || dress.banner || dress.badge || dress.sash) {
    const collar = new THREE.Group();
    collar.matrixAutoUpdate = false;
    layers.skin.add(collar);
    attachments.push({ object: collar, bone: BONE.chest, at: P.neck });
    if (dress.armor?.backPrint) collar.add(buildBackPrint(body, dress.armor.backPrint));
    if (dress.banner) {
      // The side's banners are one instanced batch, made at 1.8 m and set
      // to each man's size and back (see buildBanner).
      const crest = dress.greatBanner ? null : dress.crest;
      const batch = crowdBatch(view, `banner:${dress.banner}${dress.greatBanner ? `:great:${dress.bannerLook}` : ''}${crest ? `:${JSON.stringify(crest)}` : ''}`, () => buildBanner({ heightM: 1.8, segments: { trunk: { skinRadius: 0 } } }, dress.banner, dress.greatBanner, dress.bannerLook, crest));
      const scale = body.heightM / 1.8;
      const back = -(body.segments.trunk.skinRadius * 0.62 * 1.32 + 0.05);
      const local = new THREE.Matrix4().makeTranslation(back + 0.05 * scale, 0, 0).multiply(new THREE.Matrix4().makeScale(scale, scale, scale));
      banner = { batch, collar, local, matrix: new THREE.Matrix4() };
    }
    // The side's field signs, likewise one batch (wardrobe.js buildSigns, at unit depth: signsLocal sets them to him).
    if (dress.badge || dress.sash) {
      const batch = crowdBatch(view, `signs:${JSON.stringify([dress.badge, dress.sash])}`, () => buildSigns(dress));
      signs = { batch, collar, local: signsLocal(body), matrix: new THREE.Matrix4() };
    }
  }
  // The bone and physics layers of a crowd man are built when one is shown (ensureCrowdLayers): a man is 45 objects more in the scene, each drawn into nothing and each walked every frame.
  const boneGroups = BONES.map(() => new THREE.Group());
  thinOut(layers.skin, skinMesh);
  // The far body, on the same skeleton: shown instead of the near one beyond CROWD_VIEW.lodDistance (see selectCrowdDraw).
  const far = bodyOf(template.far);
  // A small piece of steel has no ink near, and none far.
  if (far.steelOutline && near.steelOutline && !near.steelOutline.parent) {
    far.steel.userData.ink = null;
    far.steelOutline = null;
  }
  far.mesh.visible = false;
  // (A far body may go without ink: only what there is is added.)
  for (const mesh of [far.mesh, far.outline, far.steel, far.steelOutline]) if (mesh) layers.skin.add(mesh);
  for (const mesh of [far.outline, far.steelOutline, far.steel]) if (mesh) mesh.visible = false;
  // He is at the origin, his bones in world coordinates: nothing in him needs a matrix of its own made each frame.
  for (const holder of [group, ...Object.values(layers)]) holder.matrixAutoUpdate = false;
  view.scene.add(group);
  return {
    fighter, group, layers, bones, built: { bindFrames: template.frames }, skinMesh, skinOutline, muscle: null, skeleton: boneGroups, attachments, shells: [], near, far,
    baseColors: template.colors, vertexSegment: template.vertexSegment, damageVersion: -1, headProps, dangles: [], steelMesh,
    head: { group: headGroup, shell: { dent() {} }, update() {}, hideHair() {} }, layer: 'skin', frames, baked: true, banner, signs, template,
    // (His skin's colour, for the tint of his copy in a far batch: crowdbatch.js.)
    skinColor,
    // Drawn bare-headed (bareCrowdHead): his helmet knocked off.
    bareHead: false,
  };
}

/**
 * A crowd man given a face (main.js keepNearFaces, nearfaces.js: the men near the camera in a battle). His body stays the
 * crowd's baked one; the head baked into it (its skull, ears, hair and beard: what was baked on the head's bone that is not
 * his helmet) is left out of his own index, and a photo head is built in its place on his head's frame, as a man drawn in
 * full has (face.js buildHead: its lids, jaw and the battle's expressions), in the head shape the crowd's has (his set's mix,
 * `photoCrowdShape`: the baked helmet and the neck's join were fitted to that one). Under a baked helmet that hides the hair it has none
 * (main.js gives him back to the crowd when the helmet is knocked off, and he is given a face again bare-headed, with hair). Chosen over building the whole man in full by measurement (tools/headbench/promote.js, a 200-man battle,
 * 2026-11-29): a man built in full stalled the frame 160 to 830 ms as he was built, cost 1.3 ms of every frame after and some
 * 20 MB; see NEAR_FACES for the head's own figures. False (and nothing done) for a man with no photo face, a closed helm, or
 * no head. `time`: the world's, for the face he is given to be the one he has now.
 */
export function faceCrowdMan(view, fighterView, time = 0) {
  if (!fighterView.baked || fighterView.faced || fighterView.headDetached || fighterView.faceless) return false;
  const { fighter, template } = fighterView;
  const body = fighter.body;
  const look = lookOf(body.inputs);
  const dress = leaderDress(dressFor(body.inputs, CORNER_COLORS[fighter.corner]), fighter);
  const photoFace = template.helm?.closed || dress.armor?.robot || look.faceColor ? null : photoFaceFor(body.inputs, outfitOf(body.inputs).faceRegion);
  if (!photoFace) {
    fighterView.faceless = true;
    return false;
  }
  const helmed = Boolean(template.helm) && !fighterView.bareHead;
  const faceLook = { ...look, hairStyle: hairStyleFor(body.inputs, dress.look.hair), faceMorph: Boolean(styleSpec('lofted').face), photoFace, photoPainted: false, photoCrowdShape: true, photoNoHair: helmed && template.helm.hidesHair };
  const head = buildHead(body, faceLook, skinHex(look), CORNER_COLORS[fighter.corner]);
  head.group.matrixAutoUpdate = false;
  // (His hair as it lies: a crowd man's body has none of what a swinging lock rests on, and a rank of them is not worth the chains.)
  if (head.hairSwing) head.hairSwing.enabled = false;
  if (helmed && template.helm.hidesHair) head.hideHair({ beard: template.helm.showsBeard });
  // (Sweat, water and mud on it as on the rest of him: his own wetness, wetview.js.)
  const hairDangles = fighterView.wet?.hairDangles;
  wetDress({ fighter, group: head.group, wet: fighterView.wet, dangles: [] });
  if (fighterView.wet) fighterView.wet.hairDangles = hairDangles;
  const holder = fighterView.head.group;
  holder.add(head.group);
  // The baked head out of what he draws near (his own indices from here: the template's are every other man's). His far body,
  // a few merged points, keeps its head, and his face is not drawn while that body is (updateFighterView).
  const hidden = [];
  for (const { mesh, steel, source } of [fighterView.near]) {
    const own = bakedHeadOf(source);
    for (const part of [mesh, steel]) {
      if (!part) continue;
      for (const geometry of new Set([part.geometry, part.userData.ink?.geometry].filter(Boolean))) {
        const index = geometry.index.array;
        const kept = [];
        const taken = [];
        for (let at = 0; at < index.length; at += 3) (own[index[at]] ? taken : kept).push(index[at], index[at + 1], index[at + 2]);
        if (!taken.length) continue;
        hidden.push({ geometry, taken });
        geometry.setIndex(new THREE.BufferAttribute(new (source.vertices <= 65536 ? Uint16Array : Uint32Array)(kept), 1));
      }
    }
  }
  fighterView.faced = { head, hidden, plain: fighterView.head, shell: { key: 'head', shell: head.shell } };
  fighterView.shells.push(fighterView.faced.shell);
  // (What reads a man's head reads this one; what hangs things on its group still finds the crowd's own.)
  fighterView.head = { ...head, group: holder, get hairSwing() { return null; } };
  // (As he is now, at once: a man lying still is not posed again, updateFighterView, and would keep the face he was built with.)
  for (let settle = 0; settle < 3; settle += 1) head.update(0.5, fighter, time, [], null);
  return true;
}

/**
 * The programs a crowd man's face is drawn with, built now (as an army's models are finished), not on the frame the first man
 * comes near: a battle whose leads wear closed helms has drawn no photo head till then, and that frame stalled a second.
 */
export function warmCrowdFaces(view, fighterViews) {
  // (One man of each template, up to a few: a bare head's hair, a helmeted one's none, a made-up face are programs apart.)
  const seen = new Set();
  for (const fighterView of fighterViews) {
    if (seen.size >= CROWD_FACE_WARM || !fighterView.baked || seen.has(fighterView.template) || !faceCrowdMan(view, fighterView)) continue;
    seen.add(fighterView.template);
    warmWorn(view, [fighterView.faced.head.group]);
    unfaceCrowdMan(view, fighterView);
  }
  return seen.size;
}

// How many templates' faces are warmed as an army is built (warmCrowdFaces): each is a head built and let go, some 20 ms of the muster.
const CROWD_FACE_WARM = 8;

/** A faced crowd man given back to the crowd: his photo head let go, the baked head drawn again (unless it has been cut off). */
export function unfaceCrowdMan(view, fighterView) {
  const faced = fighterView.faced;
  if (!faced) return false;
  faced.head.group.parent?.remove(faced.head.group);
  disposeObject(faced.head.group);
  fighterView.shells.splice(fighterView.shells.indexOf(faced.shell), 1);
  fighterView.head = faced.plain;
  fighterView.faced = null;
  fighterView.expression = null;
  fighterView.expressionShown = false;
  if (fighterView.headDetached) return true;
  for (const { geometry, taken } of faced.hidden) {
    const index = geometry.index.array;
    const whole = new index.constructor(index.length + taken.length);
    whole.set(index);
    whole.set(taken, index.length);
    geometry.setIndex(new THREE.BufferAttribute(whole, 1));
  }
  return true;
}

/**
 * Which of a crowd template's points are its baked head (a byte each, made once a template): baked on (`bakedOn`), on the
 * head's bone, and not the helmet's (HEAD_VARIANT.helmed stays on him).
 */
function bakedHeadOf(source) {
  if (source.bakedHead) return source.bakedHead;
  const own = new Uint8Array(source.vertices);
  const bone = source.attributes.skinIndex.array;
  for (let vertex = 0; vertex < source.vertices; vertex += 1) own[vertex] = source.bakedOn?.[vertex] && bone[vertex * 4] === BONE.head && source.variant?.[vertex] !== HEAD_VARIANT.helmed ? 1 : 0;
  source.bakedHead = own;
  return own;
}

/** One of a template's indices (`name`) set on a geometry as the attribute every man drawn from it shares (crowdView). */
function shareIndex(geometry, source, name) {
  const attribute = (source.indexAttributes[name] ??= new THREE.BufferAttribute(source[name], 1));
  geometry.setIndex(attribute);
  geometry.userData.sharedIndex = attribute;
}

/**
 * A crowd man's helmet knocked off: his own indices (near and far) lose the helmet's triangles and gain the hair, beard
 * and long hair it hid, both baked into his template (splitHeads); nothing baked or built on the frame. False if his
 * template has no second head (drawn again in full then: main.js).
 */
export function bareCrowdHead(fighterView) {
  if (!fighterView.baked) return false;
  if (fighterView.bareHead) return true;
  // (A crowd man with a face of his own, faceCrowdMan, gives it back first: it was built for the helmet, with no hair. Bare-headed
  // he is given one again, main.js keepNearFaces, with his hair.)
  if (fighterView.faced) unfaceCrowdMan(null, fighterView);
  const bodies = [fighterView.near, fighterView.far].filter(Boolean);
  if (!bodies.length || !bodies.every((body) => body.source.bare)) return false;
  // (A head cut off took its helmet with it: nothing to show in its place.)
  const headOn = !fighterView.headDetached;
  for (const { mesh, steel, source } of bodies) {
    for (const [part, own, ink] of [[mesh, 'bodyIndex', 'bodyOutlineIndex'], [steel, 'steelIndex', 'steelOutlineIndex']]) {
      if (!part) continue;
      bareIndex(part.geometry, source, headOn ? source.bare[own] : []);
      const inked = part.userData.ink?.geometry;
      if (inked && inked !== part.geometry) bareIndex(inked, source, headOn ? source.bare[ink] : []);
    }
  }
  fighterView.bareHead = true;
  return true;
}

/** A geometry's index (as he is drawn now: a part cut off stays off) without the helmet, with `bare` added. */
function bareIndex(geometry, source, bare) {
  const kept = withoutVariant(geometry.index.array, source.variant, HEAD_VARIANT.helmed);
  const index = new (source.vertices <= 65536 ? Uint16Array : Uint32Array)(kept.length + bare.length);
  index.set(kept);
  index.set(bare, kept.length);
  geometry.setIndex(new THREE.BufferAttribute(index, 1));
}

// A simple character (a crowd of them) draws its ink outline only round the
// shapes big enough to read at a distance, and casts its shadow from the body
// alone: a rebel's eyelids and finger joints cost as much to draw as his torso.
const SIMPLE_OUTLINE_TRIANGLES = 600;

function thinOut(skinLayer, skinMesh) {
  const triangles = (geometry) => (geometry.index ? geometry.index.count : geometry.attributes.position.count) / 3;
  const drop = [];
  skinLayer.traverse((object) => {
    if (!object.isMesh) return;
    if (object.userData.outline) {
      if (object.parent !== skinMesh && triangles(object.geometry) < SIMPLE_OUTLINE_TRIANGLES) drop.push(object);
      return;
    }
    object.castShadow = object === skinMesh;
  });
  for (const outline of drop) {
    outline.material.dispose();
    outline.parent.remove(outline);
  }
}

/** The muscle layer is built the first time it is shown: it costs a body mesh. */
function ensureMuscle(fighterView) {
  if (fighterView.muscle) return;
  const built = buildBodyMesh(fighterView.fighter.body, 'muscle', 0.016);
  const mesh = skinnedMesh(built, fighterView.bones, paintMuscle(built));
  fighterView.layers.muscle.add(mesh, outlineFor(mesh, 0.003));
  fighterView.muscle = { built, mesh };
}

export function disposeFighterView(view, fighterView) {
  if (fighterView.template && !fighterView.disposed) fighterView.template.users -= 1;
  // (His merged pieces first: the pieces are given back their layer, the merged meshes freed.)
  rigidForget(view, fighterView);
  fighterView.disposed = true;
  view.scene.remove(fighterView.group);
  for (const prop of fighterView.headProps ?? []) {
    if (prop.loose.parent) view.scene.remove(prop.loose);
    disposeObject(prop.loose);
  }
  fighterView.group.traverse((object) => {
    // Shared with the crowd: the template's vertices and merged weapons stay for the others.
    if (!object.geometry || object.userData.shared) return;
    for (const name of object.geometry.userData.sharedAttributes ?? []) object.geometry.deleteAttribute(name);
    // (Still the template's index, not one of his own since: three frees a geometry's index with it.)
    if (object.geometry.index && object.geometry.index === object.geometry.userData.sharedIndex) object.geometry.setIndex(null);
  });
  disposeObject(fighterView.group);
}

/**
 * A template's GPU buffers (near and far): its vertices unless another template kept shares them (`keep`), its colours and indices.
 * (Through a holder geometry, as before. three r128 frees buffers only through a geometry it has drawn, which a holder is not, so in
 * practice the buffers go when the attributes, let go here, are collected: the browser deletes a collected WebGL buffer.)
 */
function releaseTemplate(template, keep = new Set()) {
  for (const body of [template, template.far, template.farther].filter(Boolean)) {
    const holder = new THREE.BufferGeometry();
    if (!keep.has(body.attributes)) {
      for (const [name, attribute] of Object.entries(body.attributes)) holder.setAttribute(name, attribute);
      for (const attribute of Object.values(body.indexAttributes ?? {})) holder.setAttribute(`index:${attribute.id}`, attribute);
    }
    if (body.colorAttribute) holder.setAttribute('color', body.colorAttribute);
    holder.dispose();
  }
}

/** Free the crowd templates and instanced batches, once no view uses them (between bouts). */
export function clearCrowdTemplates(view) {
  for (const template of view.crowdTemplates?.values() ?? []) releaseTemplate(template);
  for (const batch of view.crowdBatches?.values() ?? []) batch.dispose();
  disposeCrowdBodies(view);
  view.crowdTemplates = new Map();
  view.crowdShapes = new Map();
  view.crowdBatches = new Map();
}

/**
 * Free the crowd templates no man is drawn from now (`users` 0), once a new army is built: a battle's men are cast afresh
 * each visit, every man a colouring of his own, so what the last battle baked is rarely met again, and kept (up to 160
 * templates) it was some 150 to 400 MB held from battle to battle (measured 2026-11-25: Sarhu then Pyongyang kept 130). A
 * restart of the same men is built before this runs, so it still finds its templates. Returns how many were let go.
 */
export function releaseUnusedCrowdTemplates(view) {
  const unused = [...(view.crowdTemplates ?? new Map())].filter(([, template]) => !(template.users > 0));
  if (!unused.length) return 0;
  for (const [key] of unused) view.crowdTemplates.delete(key);
  // A shape another kept template still draws from keeps its vertices, its far body and its place as the shape.
  const kept = new Set();
  for (const template of view.crowdTemplates.values()) {
    kept.add(template.attributes).add(template.far.attributes);
    if (template.farther) kept.add(template.farther.attributes);
  }
  for (const [, template] of unused) releaseTemplate(template, kept);
  for (const [key, shape] of view.crowdShapes ?? []) if (!kept.has(shape.attributes)) view.crowdShapes.delete(key);
  return unused.length;
}

/**
 * The armour's reach (m), measured off what is worn on the chest (`collar`, in the chest bone's frame: x forward, y up, its
 * origin at the neck): `back`, the furthest back of its vertices over the upper back (from the neck to 0.3 m below it, within
 * 0.1 m of the middle: where long hair lies); `front`, the furthest forward there (a breastplate's, where braids hang before
 * the shoulders); `shoulder`, the highest over the shoulders (0.06 to 0.22 m out from the middle, within 0.12 m of the
 * shoulder line before and behind: a collar's, a gorget's, a cuirass's shoulder straps, where hair falls on them).
 */
function armourReach(collar) {
  collar.updateWorldMatrix(true, true);
  const inverse = collar.matrixWorld.clone().invert();
  const relative = new THREE.Matrix4();
  const point = new THREE.Vector3();
  const reach = { back: 0, front: 0, shoulder: -Infinity };
  collar.traverse((object) => {
    if (!object.isMesh || object.userData.banner || object.userData.signs) return;
    relative.multiplyMatrices(inverse, object.matrixWorld);
    const position = object.geometry.attributes.position;
    for (let index = 0; index < position.count; index += 1) {
      point.fromBufferAttribute(position, index).applyMatrix4(relative);
      const middle = Math.abs(point.z) < 0.1 && point.y < 0.02 && point.y > -0.3;
      if (middle && point.x < 0) reach.back = Math.max(reach.back, -point.x);
      if (middle && point.x > 0) reach.front = Math.max(reach.front, point.x);
      if (Math.abs(point.z) > 0.06 && Math.abs(point.z) < 0.22 && Math.abs(point.x) < 0.12 && point.y < 0.15) reach.shoulder = Math.max(reach.shoulder, point.y);
    }
  });
  return reach;
}

function dangleColliders(fighterView, points) {
  const body = fighterView.fighter.body;
  const v = (at) => new THREE.Vector3(...at);
  const head = v(points[P.head]);
  // Whatever is worn over the trunk stands off it: hair rests on that.
  const dress = dressFor(body.inputs, 0);
  const cloth = Math.max(TOPS[dress.top?.kind]?.loose ?? 1, dress.armor ? 1.2 : 1);
  // The trunk is wider than deep; the capsule is sized to its depth, so hair
  // falling from the back of the head lies on the back (the shoulders have
  // their own capsule).
  const trunkRadius = body.segments.trunk.skinRadius * 0.8 * cloth;
  const neck = v(points[P.neck]);
  const pelvis = v(points[P.pelvis]);
  // The trunk capsule stops short of the neck, under the collarbones.
  const top = pelvis.clone().lerp(neck, 0.9);
  return [
    { a: head, b: head, radius: body.lengths.headRadius * HEAD_SCALE * 1.02 },
    { a: pelvis, b: top, radius: trunkRadius, part: 'trunk' },
    { a: v(points[P.lShoulder]), b: v(points[P.rShoulder]), radius: body.segments.lUpperArm.skinRadius * 1.25 * cloth, part: 'shoulders' },
    // The upper arms and the legs: a hung shoulder guard rides on the arm, a
    // skirt panel or a cloak on the legs (the shins too, so a knee raised in a
    // step pushes a long skirt forward instead of coming through it).
    ...['l', 'r'].flatMap((side) => [
      { a: v(points[P[`${side}Shoulder`]]), b: v(points[P[`${side}Elbow`]]), radius: body.segments[`${side}UpperArm`].skinRadius * 1.15 * cloth, part: 'arm' },
      { a: v(points[P[`${side}Hip`]]), b: v(points[P[`${side}Knee`]]), radius: body.segments[`${side}Thigh`].skinRadius * 1.15 * (dress.armor ? 1.1 : 1), part: 'leg' },
      { a: v(points[P[`${side}Knee`]]), b: v(points[P[`${side}Foot`]]), radius: body.segments[`${side}Shank`].skinRadius * 1.3 * (dress.armor ? 1.1 : 1), part: 'leg' },
    ]),
  ];
}

/**
 * How low a worn helmet reaches behind the head (the head group's local height of its lowest point behind the ears, a neck
 * guard's flare to its edge): the hair hanging below its rim shows from there down (face.js hideHair, hairmass.js buildHairRim).
 */
function helmetBackFoot(helmet, headGroup) {
  headGroup.updateWorldMatrix(true, true);
  const toHead = headGroup.matrixWorld.clone().invert();
  const relative = new THREE.Matrix4();
  const point = new THREE.Vector3();
  let lowest = Infinity;
  helmet.traverse((mesh) => {
    if (!mesh.isMesh || mesh.userData.outline || !mesh.visible || !mesh.geometry?.attributes.position) return;
    relative.multiplyMatrices(toHead, mesh.matrixWorld);
    const position = mesh.geometry.attributes.position;
    let below = Infinity;
    let behind = false;
    for (let i = 0; i < position.count; i += 1) {
      point.fromBufferAttribute(position, i).applyMatrix4(relative);
      if (point.x < 0) {
        behind = true;
        below = Math.min(below, point.y);
      }
    }
    if (behind) lowest = Math.min(lowest, below);
  });
  return Number.isFinite(lowest) ? lowest : null;
}

// The body hair lies on (hairBodyColliders): not capsules set from his lengths (the cloth's, dangleColliders, size one round
// trunk to its depth and stand its top up into the neck) but his own drawn body, sampled about his bones. Each collider
// holds a small table of how far his drawn surface stands from it each way, read smoothly between its entries
// (hairswing.js), and is one of two kinds (HAIR_FIELDS):
//
//   - about an axis (the neck; the trunk; the upper arms; the forearms, run on past the wrist over the fist and what is
//     worn on it): rows along the axis, columns round it, a capsule whose radius is read from the table, so an oval
//     trunk, the deep nape and a glove at the end of a forearm are each what the table holds, not one radius stretched
//     over all of them;
//   - about an axis from the neck out to each shoulder joint (the shoulder's top and what lies level with it before and
//     behind: `shoulderReach`, m, and `shoulderFacing`, the least cosine between a point's way from the axis and the
//     trunk's way up for the axis to see it; only what lies on its own side of the neck's root, and no round end there:
//     with one, each shoulder's table held at its neck end the neck's column and the other shoulder as a ball some 10 to
//     19 cm about the neck's root, and long hair on the far shoulder lay on that ball, centimetres above the skin, and
//     slid down it outwards to the upper arm);
//   - about a point (the thorax: a point in the chest below the neck's root): rows from below to above, columns round,
//     as a globe's parallels and meridians. From inside the chest the shoulders' tops, the slope up into the neck, the
//     upper back and the chest all face the point squarely, so one table holds them as one surface with no seam along
//     the shoulder. (They were first two more axes, from the neck out to each shoulder: where the slope of the trapezius
//     runs up into the neck neither that axis nor the neck's sees it squarely, a table's entries there were each the
//     mean of points centimetres apart in distance, and the surface stood two and three centimetres in and out of the
//     skin along the very line long hair lies on.)
//
// A table turns with its bone (`u`, from the bone's own frame in the rig, every frame), so between two fits the surface
// moves with the limb; only its shape waits for the next fit.
//
// The fit (hairFit): every `refit` frames, each point of his skinned meshes in the band hair can reach (`region`: from this
// share of the way up the trunk to this share of the way from the neck to the head, the head being the head's own table,
// hairswing.js; his skin and what he wears over it, skinned to his pose on the CPU, so the shoulders of a coat stand out
// when the arms come down) and of the rigid pieces worn on his bones (a cuirass, a collar, shoulder boards, gloves: his
// attachments, not a banner or field sign) is entered in the table of each collider that sees it. A skinned mesh is a
// layer (his skin, his shirt, his coat): each entry of a table is the mean distance of that layer's points about it (each
// point shared between the four entries round it by how near it lies to each) and `proud` of their spread, and the table
// keeps the outermost layer's; a rigid piece raises the entry nearest each of its points to that point (a plate's edge
// stands where it stands). An entry no point reached between two that were is filled from them, and the surface is run on
// one entry past where its points end (so two colliders' surfaces lap over where they meet, and neither ends in a ramp
// down to nothing that hair could sink into). (Each entry was the furthest point near it at first: an oval trunk's side
// was spread round onto its back and the hair stood a hand off the shoulder blades.)
//
// Which collider sees a point: one skinned to an arm, or a piece worn on one, that arm's own (a glove raised by the chin is
// not the neck's); the rest each of the core's that it lies within: the trunk and the neck what lies between their axes'
// ends (they are `open`: no round ends, the thorax closes them), the neck only what lies within `neckMost` head radii
// of its axis (the column of the neck, not the shoulders spreading from its root), the thorax what lies within
// `thoraxReach` (m) of its point and no more than `thoraxBelow` (m) under it (lower, the trunk's sides face its own axis).
// `margin`: m either side of the band its vertices are taken from in the bind pose. `hand`: how far past the hand the
// forearm's axis runs, of its length (the fist, a glove). `trunkFrom`: the share of the way up the trunk its axis begins;
// `thoraxAt`: the share of the way down from the neck to the pelvis the thorax's point lies. `open`: how far (m) past its
// ends an open collider's side runs on, drawn in to nothing (hairswing.js: no edge for hair to catch on). `least`: the
// least share of a point an entry must have been given to count as reached. `proud`: how many of its points' standard
// deviations an entry stands above their mean (the bumps within a step, a shoulder blade's edge, are under it).
// `loose`: the share of a loose cloth's swing its points are entered further out by: of the swing as it is (hairClothStir:
// how far his cloth hangs off his bones now, the most since the last fit, with the wind's bow and the soft swing's
// flutter), by each point's looseness (clothsway.js: at least the soft swing's floor where the garment takes the wind).
// A coat hanging still is where it is drawn, and hair lies on it; a coat swinging stands out by its swing. (Entered by
// the most a swing can ever reach, 2.4 to 6.5 cm on a line infantryman's coat whether it moved or not, hair stood off
// such a coat's shoulders like wings: its resting nodes a median 44 mm from the nearest drawn vertex, 12 of that the
// sheet's own half-depth; measured 2026-11-29, long hair at rest.)
// `centring`: a limb's flesh does not lie round its bone's line (a forearm's stands some 3 cm to one side of the line from
// elbow to wrist, which runs along its edge; the glove at its end is round that line): seen from a line along its edge, a
// round limb is a table running from 1 cm to 7 in a quarter turn, which a few columns read between do not hold (the drawn
// forearm stood up to a centimetre and more out of its collider, and hair lay in the skin). Each row of an arm's or a
// forearm's table is therefore read about its own centre, off the axis in the bone's frame (hairFieldCentre): after a fit
// each row's centre is moved by this share of where its table says the middle of the limb lies, so the next fit's
// table is near enough one radius all round; `firstFits`: a man's first fit is done this many times over, for the centres
// to be found before any hair lies on him.
export const HAIR_FIT = {
  region: [0.12, 0.9], refit: 12, margin: 0.08, hand: 0.25, trunkFrom: 0.12, thoraxAt: 0.2, thoraxReach: 0.34, thoraxBelow: 0.16, neckMost: 0.78,
  open: 0.03, least: 0.15, proud: 0.75, shoulderReach: 0.2, shoulderFacing: -0.5, loose: 1, centring: 0.7, firstFits: 4,
  tables: { neck: [8, 16], thorax: [19, 36], shoulder: [9, 24], trunk: [16, 36], arm: [6, 12], forearm: [7, 8] },
};

// The colliders: the part each is (hairswing.js gives way to the limbs first), its table's kind, the bone whose frame it
// turns with, and whether only the points skinned mostly to that bone feed it (`own`; else the core's).
const HAIR_FIELDS = [
  { part: 'neck', kind: 'neck', bone: 'neck' },
  { part: 'thorax', kind: 'thorax', bone: 'chest' },
  { part: 'shoulder', kind: 'shoulder', bone: 'lClavicle' },
  { part: 'shoulder', kind: 'shoulder', bone: 'rClavicle' },
  { part: 'trunk', kind: 'trunk', bone: 'chest' },
  { part: 'arm', kind: 'arm', bone: 'lUpperArm', own: true },
  { part: 'arm', kind: 'arm', bone: 'rUpperArm', own: true },
  { part: 'forearm', kind: 'forearm', bone: 'lForearm', own: true },
  { part: 'forearm', kind: 'forearm', bone: 'rForearm', own: true },
];

function hairFieldsNew() {
  return HAIR_FIELDS.map(({ part, kind, bone, own }) => {
    const [along, around] = HAIR_FIT.tables[kind];
    const size = along * around;
    return {
      part, kind, bone: BONE[bone], own: Boolean(own), a: new THREE.Vector3(), b: new THREE.Vector3(), u: new THREE.Vector3(1, 0, 0), along, around,
      table: new Float32Array(size), sum: new Float32Array(size), squares: new Float32Array(size), weight: new Float32Array(size), radius: 0,
      // (An arm's rows' centres, off the axis along `u` and across it: HAIR_FIT.centring.)
      centre: own ? new Float32Array(along * 2) : null, off: 0,
      // (About a point, `ball`; with no round ends, `open`.)
      // (The shoulder's is open at the neck alone, `openEnd` at its far end: the upper arm begins round its joint.)
      ball: kind === 'thorax', open: kind === 'trunk' || kind === 'neck' || kind === 'shoulder' ? HAIR_FIT.open : 0, openEnd: kind === 'trunk' || kind === 'neck' ? HAIR_FIT.open : 0,
    };
  });
}

/** Each collider's axis (a point's: from it towards the neck) and the direction its table turns from, for a pose (`points`) and its bones' frames. */
function hairFieldsPlace(fields, points, frames) {
  const at = (index, target) => target.set(points[index][0], points[index][1], points[index][2]);
  for (const field of fields) {
    const name = BONES[field.bone];
    const side = name[0];
    if (field.kind === 'neck') at(P.head, field.b) && at(P.neck, field.a);
    else if (field.kind === 'shoulder') at(P[`${side}Shoulder`], field.b) && at(P.neck, field.a);
    else if (field.kind === 'thorax') at(P.neck, field.b) && at(P.pelvis, field.a).lerp(field.b, 1 - HAIR_FIT.thoraxAt);
    else if (field.kind === 'trunk') at(P.neck, field.b) && at(P.pelvis, field.a).lerp(field.b, HAIR_FIT.trunkFrom);
    else if (field.kind === 'arm') at(P[`${side}Elbow`], field.b) && at(P[`${side}Shoulder`], field.a);
    else {
      at(P[`${side}Elbow`], field.a);
      at(P[`${side}Hand`], field.b);
      field.b.lerp(field.a, -HAIR_FIT.hand);
    }
    const frame = frames?.[field.bone];
    if (frame) field.u.set(frame.x[0], frame.x[1], frame.x[2]);
  }
}

const hairFieldW = new THREE.Vector3();
const hairFieldD = new THREE.Vector3();
const hairFieldU = new THREE.Vector3();
const hairFieldV = new THREE.Vector3();
// Where a point lies in a collider's table (hairFieldSeen): its row and column, not rounded.
const hairFieldAt = { row: 0, column: 0, along: 0 };

/**
 * A point as a collider sees it, into hairFieldAt: how far it lies from the collider's axis (its ends rounded) or point, its
 * row and column in the table (as hairswing.js reads them: rows along the axis, or from below to above a point; columns
 * round the axis from `u` squared to it), and how far along the axis, not held between its ends (`along`).
 */
function hairFieldSeen(field, point) {
  hairFieldW.subVectors(field.b, field.a);
  const span = hairFieldW.lengthSq();
  hairFieldD.subVectors(point, field.a);
  const along = span > 1e-12 ? hairFieldD.dot(hairFieldW) / span : 0;
  hairFieldAt.along = along;
  hairFieldU.copy(field.u).addScaledVector(hairFieldW, -field.u.dot(hairFieldW) / Math.max(1e-12, span)).normalize();
  hairFieldV.crossVectors(hairFieldW, hairFieldU).normalize();
  let distance;
  if (field.ball) {
    distance = hairFieldD.length();
    const up = distance > 1e-9 ? (along * Math.sqrt(span)) / distance : 0;
    hairFieldAt.row = (Math.asin(Math.max(-1, Math.min(1, up))) / Math.PI + 0.5) * (field.along - 1);
  } else {
    const t = Math.max(0, Math.min(1, along));
    hairFieldD.addScaledVector(hairFieldW, -t);
    hairFieldAt.row = t * (field.along - 1);
    if (field.centre) {
      // (From its row's own centre, read between the rows as hairswing.js reads it.)
      const r0 = Math.min(field.along - 2, Math.floor(hairFieldAt.row));
      const fr = hairFieldAt.row - r0;
      hairFieldD.addScaledVector(hairFieldU, -(field.centre[r0 * 2] * (1 - fr) + field.centre[r0 * 2 + 2] * fr));
      hairFieldD.addScaledVector(hairFieldV, -(field.centre[r0 * 2 + 1] * (1 - fr) + field.centre[r0 * 2 + 3] * fr));
    }
    distance = hairFieldD.length();
  }
  hairFieldAt.column = field.around > 1 ? (Math.atan2(hairFieldD.dot(hairFieldV), hairFieldD.dot(hairFieldU)) / (2 * Math.PI) + 1) * field.around : 0;
  return distance;
}

/** A rigid piece's point `distance` from a collider (hairFieldSeen's, just called for it) raises the entry of its table nearest it. */
function hairFieldRaise(field, distance) {
  const { along, around, table } = field;
  const i = Math.min(along - 1, Math.round(hairFieldAt.row)) * around + (Math.round(hairFieldAt.column) % around);
  if (distance > table[i]) table[i] = distance;
}

/** A layer's point `distance` from a collider (hairFieldSeen's, just called for it) shared between the four entries of its table round it. */
function hairFieldShare(field, distance) {
  const { along, around, sum, squares, weight } = field;
  const r0 = Math.min(along - 2, Math.floor(hairFieldAt.row));
  const fr = hairFieldAt.row - r0;
  const c0 = Math.floor(hairFieldAt.column) % around;
  const c1 = (c0 + 1) % around;
  const fc = hairFieldAt.column - Math.floor(hairFieldAt.column);
  for (let r = 0; r < 2; r += 1) {
    for (let c = 0; c < 2; c += 1) {
      const share = (r ? fr : 1 - fr) * (c ? fc : 1 - fc);
      if (share <= 0) continue;
      const i = (r0 + r) * around + (c ? c1 : c0);
      sum[i] += share * distance;
      squares[i] += share * distance * distance;
      weight[i] += share;
    }
  }
}

/** A layer's points (hairFieldShare) taken into the table where they stand further out than what it holds, and cleared for the next. */
function hairFieldLayer(field) {
  const { table, sum, squares, weight } = field;
  for (let i = 0; i < table.length; i += 1) {
    if (weight[i] >= HAIR_FIT.least) {
      const mean = sum[i] / weight[i];
      const reach = mean + HAIR_FIT.proud * Math.sqrt(Math.max(0, squares[i] / weight[i] - mean * mean));
      if (reach > table[i]) table[i] = reach;
    }
    sum[i] = 0;
    squares[i] = 0;
    weight[i] = 0;
  }
}

let hairFieldSpare = new Float32Array(512);

/**
 * A table's gaps closed: an entry no point reached, between two that were (round, else along), is filled from those two;
 * then the surface is run on one entry past where it ends (each entry still empty beside a filled one takes the furthest
 * of those beside it).
 */
function hairFieldClose(field) {
  const { along, around, table } = field;
  if (hairFieldSpare.length < table.length) hairFieldSpare = new Float32Array(table.length);
  const next = hairFieldSpare;
  for (let pass = 0; pass < 2; pass += 1) {
    next.set(table);
    for (let row = 0; row < along; row += 1) {
      for (let column = 0; column < around; column += 1) {
        const i = row * around + column;
        if (table[i] > 0) continue;
        const left = around > 2 ? table[row * around + ((column + around - 1) % around)] : 0;
        const right = around > 2 ? table[row * around + ((column + 1) % around)] : 0;
        const above = row > 0 ? table[i - around] : 0;
        const below = row < along - 1 ? table[i + around] : 0;
        if (pass === 0) {
          if (left > 0 && right > 0) next[i] = (left + right) / 2;
          else if (above > 0 && below > 0) next[i] = (above + below) / 2;
        } else next[i] = Math.max(left, right, above, below);
      }
    }
    table.set(next.subarray(0, table.length));
  }
}

/**
 * An arm's rows' centres moved towards the middle of the limb as its table, just fitted, holds it (HAIR_FIT.centring): a
 * round limb seen from a point `e` off its middle stands e further off on that side and e nearer on the other, so the mean
 * of its reach each way times that way, doubled, is e. A row not reached all round (the armpit's side of the shoulder end)
 * takes the centre of the row beside it. Returns the furthest any centre stands off the axis.
 */
function hairFieldCentre(field) {
  const { along, around, table, centre } = field;
  let most = 0;
  for (let pass = 0; pass < 2; pass += 1) {
    for (let row = 0; row < along; row += 1) {
      let whole = true;
      let eu = 0;
      let ev = 0;
      for (let column = 0; column < around; column += 1) {
        const reach = table[row * around + column];
        if (reach <= 0) whole = false;
        const angle = (column / around) * 2 * Math.PI;
        eu += reach * Math.cos(angle);
        ev += reach * Math.sin(angle);
      }
      if (pass === 0) {
        field.sum[row] = whole ? 1 : 0;
        if (whole) {
          centre[row * 2] += (HAIR_FIT.centring * 2 * eu) / around;
          centre[row * 2 + 1] += (HAIR_FIT.centring * 2 * ev) / around;
        }
      } else if (!field.sum[row]) {
        const beside = row + 1 < along && field.sum[row + 1] ? row + 1 : row > 0 && field.sum[row - 1] ? row - 1 : -1;
        if (beside >= 0) {
          centre[row * 2] = centre[beside * 2];
          centre[row * 2 + 1] = centre[beside * 2 + 1];
        }
      }
      if (pass === 1) most = Math.max(most, Math.hypot(centre[row * 2], centre[row * 2 + 1]));
    }
  }
  field.sum.fill(0, 0, along);
  return most;
}

const hairSkinBase = new THREE.Vector3();
const hairSkinPart = new THREE.Vector3();
const hairSkinBones = [];

/** A skinned mesh's bones as they carry its bind pose now (each bone's world matrix by its inverse bind), into hairSkinBones: once a fit, not once a vertex. */
function hairSkinPose(mesh) {
  const { bones, boneInverses } = mesh.skeleton;
  for (let n = 0; n < bones.length; n += 1) (hairSkinBones[n] ??= new THREE.Matrix4()).multiplyMatrices(bones[n].matrixWorld, boneInverses[n]);
}

/** A skinned vertex where it is drawn now, in the world (three r128's SkinnedMesh.boneTransform, its weights read as packed; hairSkinPose called for its mesh). */
function hairSkinnedAt(mesh, vertex, target) {
  const { geometry } = mesh;
  const { skinIndex, skinWeight } = geometry.attributes;
  hairSkinBase.fromBufferAttribute(geometry.attributes.position, vertex).applyMatrix4(mesh.bindMatrix);
  target.set(0, 0, 0);
  for (let k = 0; k < 4; k += 1) {
    const weight = unpackedComponent(skinWeight, vertex, k);
    if (weight === 0) continue;
    target.addScaledVector(hairSkinPart.copy(hairSkinBase).applyMatrix4(hairSkinBones[unpackedComponent(skinIndex, vertex, k)]), weight);
  }
  return target.applyMatrix4(mesh.bindMatrixInverse).applyMatrix4(mesh.matrixWorld);
}

/**
 * What is kept for a man's fit (HAIR_FIT): his skinned meshes, the band's vertices of each (found once, in the bind pose)
 * with the collider its own bone gives each to (-1: the core's), and his colliders. Made again when his drawn body is
 * swapped for another.
 */
function hairFit(fighterView) {
  const meshes = [];
  fighterView.layers.skin.traverse((object) => {
    if (!object.isSkinnedMesh || object.userData.outline || !object.skeleton || meshes.some((mesh) => mesh.geometry.attributes.position === object.geometry.attributes.position)) return;
    meshes.push(object);
  });
  const body = fighterView.fighter.body;
  const [lowShare, highShare] = HAIR_FIT.region;
  let fit = fighterView.hairFit;
  const same = fit && fit.meshes.length === meshes.length && fit.meshes.every((mesh, i) => mesh === meshes[i] && mesh.geometry.attributes.position === fit.attributes[i]);
  if (same) return fit;
  // (A margin either way for the pose to move them in or out of the band.)
  const bind = fighterView.built?.bindPoints ?? bindPoints(body);
  const low = bind[P.pelvis][1] + (bind[P.neck][1] - bind[P.pelvis][1]) * lowShare - HAIR_FIT.margin;
  const high = bind[P.neck][1] + (bind[P.head][1] - bind[P.neck][1]) * highShare + HAIR_FIT.margin;
  const fields = fit?.fields ?? hairFieldsNew();
  const ownField = new Map(fields.map((field, n) => [field.bone, field.own ? n : -1]));
  const owners = [];
  const bands = meshes.map((mesh) => {
    const position = mesh.geometry.attributes.position;
    const { skinIndex, skinWeight } = mesh.geometry.attributes;
    const list = [];
    const owner = [];
    for (let i = 0; i < position.count; i += 1) {
      const y = position.getY(i);
      if (y <= low || y >= high) continue;
      let most = 0;
      let bone = -1;
      for (let k = 0; k < 4; k += 1) {
        const weight = unpackedComponent(skinWeight, i, k);
        if (weight > most) {
          most = weight;
          bone = unpackedComponent(skinIndex, i, k);
        }
      }
      list.push(i);
      owner.push(ownField.get(bone) ?? -1);
    }
    owners.push(Int8Array.from(owner));
    return Uint32Array.from(list);
  });
  fit = fighterView.hairFit = { meshes, attributes: meshes.map((mesh) => mesh.geometry.attributes.position), bands, owners, fields, fitted: false, age: Infinity, stir: 0, stirSeen: 0 };
  return fit;
}

/** The tables filled for the pose the colliders are placed in (HAIR_FIT). */
function hairFitTables(fighterView, fit, points) {
  const fields = fit.fields;
  for (const field of fields) field.table.fill(0);
  const at = (index, target) => target.set(points[index][0], points[index][1], points[index][2]);
  const [lowShare, highShare] = HAIR_FIT.region;
  const neck = at(P.neck, new THREE.Vector3());
  const up = neck.clone().sub(at(P.pelvis, new THREE.Vector3())).normalize();
  const nowLow = at(P.pelvis, new THREE.Vector3()).lerp(neck, lowShare);
  const nowHigh = neck.clone().lerp(at(P.head, new THREE.Vector3()), highShare);
  const neckMost = HAIR_FIT.neckMost * fighterView.fighter.body.lengths.headRadius;
  const point = new THREE.Vector3();
  const span = new THREE.Vector3();
  const core = fields.filter((field) => !field.own);
  // A point entered in `only`'s table, or in that of each of the core's colliders that sees it; `loose` further out than
  // it is drawn; as one of a layer's, or (`rigid`) raising its entry outright.
  const take = (only, loose, rigid) => {
    if (span.subVectors(point, nowLow).dot(up) < 0 || span.subVectors(point, nowHigh).dot(up) > 0) return;
    for (const coreField of core) {
      const field = only < 0 ? coreField : fields[only];
      const distance = hairFieldSeen(field, point);
      const { along } = hairFieldAt;
      const seen = only >= 0
        || (field.kind === 'thorax' ? distance < HAIR_FIT.thoraxReach && along * hairFieldW.length() > -HAIR_FIT.thoraxBelow
          : field.kind === 'shoulder' ? along >= 0 && distance < HAIR_FIT.shoulderReach && hairFieldD.dot(up) > HAIR_FIT.shoulderFacing * distance
            : along >= 0 && along <= 1 && (field.kind !== 'neck' || distance < neckMost));
      if (seen) {
        if (rigid) hairFieldRaise(field, distance + loose);
        else hairFieldShare(field, distance + loose);
      }
      if (only >= 0) return;
    }
  };
  fit.meshes.forEach((mesh, m) => {
    mesh.updateWorldMatrix(true, false);
    hairSkinPose(mesh);
    // (Loose cloth is drawn moved off where it was cut by its swing and the wind, clothsway.js: as far as its looseness, at
    // least the soft swing's floor for a garment that takes the wind, of how far the swing stands now.)
    const sway = mesh.geometry.attributes.clothSway?.array ?? null;
    const air = mesh.geometry.attributes.clothAir?.array ?? null;
    const band = fit.bands[m];
    const owner = fit.owners[m];
    for (let n = 0; n < band.length; n += 1) {
      const i = band[n];
      hairSkinnedAt(mesh, i, point);
      const loose = sway ? Math.max(Math.abs(sway[i]), air && air[i] > 0 ? CLOTH_SWAY.soft.floor : 0) : 0;
      take(owner[n], loose * fit.stir * HAIR_FIT.loose, false);
    }
    for (const field of fields) hairFieldLayer(field);
  });
  // The rigid pieces, where they are drawn now: what is worn on an arm to that arm's collider alone, what is worn below the
  // waist to none, the rest to the core's.
  for (const { object, bone } of fighterView.attachments ?? []) {
    const name = BONES[bone] ?? '';
    if (/Thigh|Shin|Foot/.test(name)) continue;
    const only = /Forearm|UpperArm/.test(name) ? fields.findIndex((field) => field.bone === bone) : -1;
    object.updateWorldMatrix(true, true);
    object.traverse((mesh) => {
      if (!mesh.isMesh || mesh.isSkinnedMesh || mesh.userData.outline || mesh.userData.banner || !mesh.geometry?.attributes.position) return;
      for (let node = mesh; node && node !== object.parent; node = node.parent) if (node.userData.banner || node.userData.signs || !node.visible) return;
      const position = mesh.geometry.attributes.position;
      for (let i = 0; i < position.count; i += 1) {
        point.fromBufferAttribute(position, i).applyMatrix4(mesh.matrixWorld);
        take(only, 0, true);
      }
    });
  }
  for (const field of fields) {
    hairFieldClose(field);
    let most = 0;
    for (const value of field.table) if (value > most) most = value;
    // (Its furthest reach from the axis itself: its centres stand off it.)
    field.radius = most + (field.centre ? field.off : 0);
    if (field.centre) field.off = hairFieldCentre(field);
  }
}

/**
 * How far (m) his wholly loose cloth hangs off where it was cut, now: the furthest any bone's swing stands (clothsway.js
 * ClothSwing), the wind's bow and flap at its strength now, and the soft swing's flutter where he has it; never more than
 * a swing reaches.
 */
function hairClothStir(fighterView) {
  const swing = fighterView.bones?.swing;
  if (!swing) return 0;
  const hung = swing.uniform.value;
  let far = 0;
  for (let i = 0; i < hung.length; i += 3) far = Math.max(far, Math.hypot(hung[i], hung[i + 1], hung[i + 2]));
  const wind = Math.min(1, AIR_NOW.speed / CLOTH_WIND.fullAt);
  return Math.min(CLOTH_SWAY.reach, far + wind * (CLOTH_SWAY.bow + CLOTH_SWAY.flap) + swing.soft.value * CLOTH_SWAY.soft.flutter.amp);
}

/**
 * What his hair lies on this frame (hairswing.js `update`): the head's sphere first (the cloth's, for what still asks for
 * it), then his colliders, placed for his pose and his bones' frames as they are now, their tables as last fitted.
 */
function hairBodyColliders(fighterView, points, colliders) {
  if (!fighterView.layers?.skin) return colliders;
  const fit = hairFit(fighterView);
  hairFieldsPlace(fit.fields, points, fighterView.frames);
  fit.age += 1;
  fit.stirSeen = Math.max(fit.stirSeen, hairClothStir(fighterView));
  if (!fit.fitted || fit.age >= HAIR_FIT.refit) {
    fit.age = 0;
    fit.stir = fit.stirSeen;
    fit.stirSeen = 0;
    for (let again = fit.fitted ? 1 : HAIR_FIT.firstFits; again > 0; again -= 1) hairFitTables(fighterView, fit, points);
    fit.fitted = true;
  }
  return [colliders[0], ...fit.fields];
}

/**
 * Over-ear headphones, in head coordinates: a band over the crown, a cup over
 * each ear. Returned so the view can hide it once it is knocked off, along
 * with a loose copy for the floor.
 */
function headsetMesh(body) {
  const r = body.lengths.headRadius;
  const shell = surface(0x1b1c22, { roughness: 0.35 });
  const accent = surface(0xd6402e, { roughness: 0.4 });
  {
    const set = new THREE.Group();
    const band = new THREE.Mesh(new THREE.TorusGeometry(1.02 * r, 0.06 * r, 8, 28, Math.PI), shell);
    band.rotation.y = Math.PI / 2;
    band.position.y = 0.05 * r;
    set.add(band);
    for (const side of [1, -1]) {
      const cup = new THREE.Mesh(new THREE.CylinderGeometry(0.36 * r, 0.38 * r, 0.2 * r, 20), shell);
      cup.rotation.x = Math.PI / 2;
      cup.position.set(-0.05 * r, -0.05 * r, side * 0.98 * r);
      const ring = new THREE.Mesh(new THREE.TorusGeometry(0.33 * r, 0.04 * r, 6, 20), accent);
      ring.position.set(-0.05 * r, -0.05 * r, side * 1.09 * r);
      set.add(cup, ring);
    }
    for (const piece of set.children) {
      piece.castShadow = true;
      piece.add(outlineFor(piece, 0.003));
    }
    return set;
  }
}

/**
 * A hoodie's hood, bunched behind the neck, and its two drawstrings: each
 * hangs from the collar and swings with the body's movement.
 */
function buildHood(body, collar, colorHex) {
  const scale = body.heightM / 1.8;
  const cloth = surface(new THREE.Color(colorHex).getHex());
  const lining = surface(new THREE.Color(colorHex).multiplyScalar(0.6).getHex());
  const dangles = [];
  // Collar coordinates: x forward, y up the chest, z to the left.
  // Hung from the back of the collar, clear of the hoodie's own shell.
  const backOfNeck = body.segments.trunk.skinRadius * 0.75 + 0.03 * scale;
  const hood = new Dangle(collar, [-backOfNeck, -0.01 * scale, 0], [-0.35, -1, 0], 0.2 * scale, { sag: 0.5, damping: 0.3 });
  const bag = new THREE.Mesh(new THREE.SphereGeometry(1, 16, 12, 0, Math.PI * 2, 0, Math.PI * 0.62), cloth);
  bag.scale.set(0.06 * scale, 0.13 * scale, 0.14 * scale);
  bag.position.y = -0.08 * scale;
  bag.rotation.z = Math.PI;
  const inside = new THREE.Mesh(new THREE.SphereGeometry(0.95, 14, 10, 0, Math.PI * 2, 0, Math.PI * 0.55), lining);
  inside.scale.copy(bag.scale);
  inside.position.copy(bag.position);
  inside.position.x += 0.012 * scale;
  inside.rotation.z = Math.PI;
  for (const piece of [bag, inside]) {
    piece.castShadow = true;
    piece.add(outlineFor(piece, 0.003));
    hood.group.add(piece);
  }
  dangles.push(hood);
  const cord = surface(0xf0ece4);
  for (const side of [1, -1]) {
    const string = new Dangle(collar, [0.07 * scale, -0.03 * scale, side * 0.035 * scale], [0.25, -1, side * 0.05], 0.17 * scale, { sag: 0.8, damping: 0.15 });
    const strand = new THREE.Mesh(new THREE.CylinderGeometry(0.004 * scale, 0.004 * scale, 0.17 * scale, 5), cord);
    strand.position.y = -0.085 * scale;
    const tip = new THREE.Mesh(new THREE.CylinderGeometry(0.006 * scale, 0.006 * scale, 0.02 * scale, 6), surface(0x8a8a8a));
    tip.position.y = -0.17 * scale;
    string.group.add(strand, tip);
    dangles.push(string);
  }
  return dangles;
}

/** A crowd man's bone and physics layers, made the first time a layer other than the skin is shown. */
function ensureCrowdLayers(fighterView) {
  if (fighterView.particles) return;
  for (const piece of fighterView.skeleton) fighterView.layers.bone.add(piece);
  Object.assign(fighterView, buildPhysicsLayer(fighterView.fighter, fighterView.layers));
}

/**
 * The anatomical skeleton, built the first time the bone or muscle view shows it (the skin view draws none): its pieces fill the
 * empty group of each rig bone, posed where the rig is now, a severed part's bones left hidden and a broken joint's red.
 */
function ensureSkeleton(fighterView) {
  if (fighterView.skeletonBuilt || fighterView.baked) return;
  fighterView.skeletonBuilt = true;
  buildSkeleton(fighterView.fighter.body, fighterView.built.bindFrames, fighterView.skeleton);
  fighterView.skeleton.forEach((piece, index) => {
    piece.matrix.fromArray(frameMatrix(fighterView.frames[index]));
    piece.matrixWorldNeedsUpdate = true;
    fighterView.layers.bone.add(piece);
  });
  for (const bone of fighterView.severedBones ?? []) fighterView.skeleton[bone].visible = false;
  reddenBrokenBones(fighterView);
}

/** Which layers show: skin; muscle (with bone); bone over a ghost; physics over a ghost. */
export function setLayer(fighterView, layer) {
  fighterView.layer = layer;
  if (fighterView.baked && layer !== 'skin') ensureCrowdLayers(fighterView);
  if (layer === 'muscle') ensureMuscle(fighterView);
  if (layer === 'muscle' || layer === 'bone') ensureSkeleton(fighterView);
  const { layers, skinMesh, skinOutline, head, attachments } = fighterView;
  const ghost = layer === 'physics' ? 0.25 : layer === 'bone' ? 0.12 : 1;
  layers.skin.visible = layer !== 'muscle';
  layers.muscle.visible = layer === 'muscle';
  layers.bone.visible = layer === 'muscle' || layer === 'bone';
  layers.physics.visible = layer === 'physics';
  // Ghosting: the body goes see-through and drops its ink; the head and kit hide.
  for (const mesh of [skinMesh, fighterView.steelMesh, ...(fighterView.detailMeshes ?? [])].filter(Boolean)) {
    mesh.material.transparent = ghost < 1;
    mesh.material.opacity = ghost;
    mesh.material.depthWrite = ghost === 1;
  }
  skinMesh.castShadow = ghost === 1;
  skinOutline.visible = ghost === 1;
  head.group.visible = ghost === 1;
  for (const { object } of attachments) object.visible = ghost === 1;
}

// ---- Per-frame update -----------------------------------------------------

/** A face at rest: every expression channel at 0 (faceexpr.js), for a photo head whose man has gone out of range. */
const NEUTRAL_EXPRESSION = Object.freeze(Object.fromEntries(EXPRESSION_CHANNELS.map((channel) => [channel, 0])));

/** His face this frame: the rig's own life (blinks, a wince, panting), and the battle's expression where his head takes it. */
function updateFace(fighterView, fighter, step, time, hairColliders) {
  fighterView.head.update?.(step, fighter, time, hairColliders, fighterView.expression ?? null);
  if (fighterView.head.setExpression && (fighterView.expression || fighterView.expressionShown)) {
    fighterView.head.setExpression(fighterView.expression ?? NEUTRAL_EXPRESSION);
    fighterView.expressionShown = Boolean(fighterView.expression);
  }
}

export function updateFighterView(fighterView, dt, time) {
  // (What a robot dog carries, bolted on its back, is drawn with the robot, not as a man: robotdogview.js.)
  if (fighterView.fighter.body.gear.bolted) {
    fighterView.group.visible = false;
    return;
  }
  // A shed standard lies on the ground now (a loose weapon), not on his back.
  if (fighterView.fighter.wornStandard?.shed && !fighterView.standardShed) {
    fighterView.standardShed = true;
    fighterView.banner = null;
    fighterView.group.traverse((object) => {
      if (object.userData.banner) object.visible = false;
    });
  }
  const fighter = fighterView.fighter;
  // A second weapon drawn from its scabbard (loadout.js): the hilt at his belt goes with it.
  if (fighterView.sheathHilts) for (const hilt of fighterView.sheathHilts) hilt.visible = !(fighter.weapon?.held && fighter.weapon.kind === hilt.userData.sheathHilt);
  // A crowd fighter lying still (out, his body asleep) is drawn as he was:
  // nothing of him has moved since (his hips and head are where they were).
  if (fighterView.baked && fighter.state === 'out') {
    const x = fighter.x;
    const [hip, head] = [P.pelvis * 3, P.head * 3];
    const was = (fighterView.lyingAt ??= [NaN, NaN, NaN, NaN, NaN, NaN]);
    const same = was[0] === x[hip] && was[1] === x[hip + 1] && was[2] === x[hip + 2] && was[3] === x[head] && was[4] === x[head + 1] && was[5] === x[head + 2];
    for (let axis = 0; axis < 3; axis += 1) {
      was[axis] = x[hip + axis];
      was[3 + axis] = x[head + axis];
    }
    if (same) return;
  }
  // (How often a man is posed at all, a crowd's proxies among them, is main.js's to say: viewbudget.js. A frame he rests,
  // holdFighterView keeps what he carries where it was.)
  const points = PARTICLES.map((_, index) => point(fighter.x, index));
  // (Cut through the trunk, woundview.js splitBody: his own bones are posed by the lower part, a second set by the upper.)
  const split = fighter.halves ? fighterView.trunkSplit : null;
  // Left out of the picture for a while (culled): his last pose says nothing about this one, so no turn is held back.
  const frames = coherentFrames(boneFrames(split ? halfPoints(fighter.halves[0]) : points, fighter.body), fighterView.stale ? null : split ? split.lowerFrames : fighterView.frames);
  fighterView.frames = frames;
  fighterView.stale = false;
  // (Each bone's matrix written in place: no arrays made for a hundred men's seventeen bones a frame.)
  const skeletonShown = fighterView.baked ? Boolean(fighterView.particles) : fighterView.skeletonBuilt;
  for (let index = 0; index < frames.length; index += 1) {
    const world = fighterView.bones[index].matrixWorld;
    frameInto(frames[index], world.elements);
    // The bone pieces are in the scene only once the bone layer is built (a crowd man's with his other layers).
    if (!skeletonShown) continue;
    fighterView.skeleton[index].matrix.copy(world);
    fighterView.skeleton[index].matrixWorldNeedsUpdate = true;
  }
  if (split) {
    split.lowerFrames = frames;
    split.upperFrames = coherentFrames(boneFrames(halfPoints(fighter.halves[1]), fighter.body), fighterView.stale ? null : split.upperFrames);
    // What reads his bones after this (his head, what he carries, his stumps) reads each from the part it went with.
    fighterView.frames = frames.map((frame, index) => (split.boneSide[index] ? split.upperFrames[index] : frame));
    split.upperFrames.forEach((frame, index) => split.upperBones[index].matrixWorld.fromArray(frameMatrix(frame)));
    for (const twin of split.twins) twin.castShadow = twin.parent.castShadow;
  }
  // (The soft swing where the man has it: main.js softSwing, the man played and the two of a duel; clothsway.js `soft`.)
  if (fighterView.bones.swing) fighterView.bones.swing.softWanted = softSwingOf(fighter) ? 1 : 0;
  fighterView.bones.swing?.update(frames, dt);
  // Bones whose part was cut off: what skin is left on them shrinks into the joint.
  for (const index of fighterView.severedBones ?? []) {
    const at = fighterView.frames[index].origin;
    (split?.boneSide[index] ? split.upperBones : fighterView.bones)[index].matrixWorld.makeScale(1e-4, 1e-4, 1e-4).setPosition(at[0], at[1], at[2]);
  }
  // (A crowd man's own face, faceCrowdMan, only on his near body: the far one has its head baked in.)
  if (fighterView.faced) fighterView.faced.head.group.visible = !fighterView.far?.mesh.visible;
  const headFrame = fighterView.frames[BONE.head];
  // Seated a little down the neck, as drawn heads are. (A crowd man's head is baked: his group holds only what he can lose.)
  const seat = fighter.body.lengths.headRadius * HEAD_SEAT;
  if (!fighterView.headDetached && !(fighterView.baked && !fighterView.headProps.length && !fighterView.faced)) {
    fighterView.head.group.matrix.fromArray(frameMatrix({ ...headFrame, origin: headFrame.origin.map((value, axis) => value - headFrame.y[axis] * seat) })).scale(HEAD_SCALES);
    fighterView.head.group.matrixWorldNeedsUpdate = true;
  }
  for (const { object, bone, at } of fighterView.attachments) {
    object.matrix.fromArray(frameMatrix({ ...fighterView.frames[bone], origin: points[at] }));
    object.matrixWorldNeedsUpdate = true;
  }
  // Each hand in what it is doing (a crowd man's are baked as he stood: none among his attachments). A man drawn in full but
  // settled by the view budget (main.js: small on the screen, his hand a few pixels) keeps the grip it had: a hand's shape
  // changed is a hand built again (wardrobe.js geometryOf).
  if (!fighterView.settled) updateHands(fighterView, frames);
  if (fighter.damageVersion !== fighterView.damageVersion) paintDamage(fighterView);
  // A baked crowd fighter has no flesh, face or cloth of his own to move (but the face a near one is given: faceCrowdMan).
  if (fighterView.baked) {
    if (fighterView.faced && !fighterView.headDetached && fighterView.faced.head.group.visible) {
      const pace = Math.min(dt, 1 / 30);
      fighterView.faced.shell.shell.update(pace);
      updateFace(fighterView, fighter, pace, time, []);
    }
    addBanner(fighterView);
    if (fighterView.layer === 'physics') updatePhysicsLayer(fighterView);
    return;
  }
  const step = Math.min(dt, 1 / 30);
  // A man drawn in full but not among the nearest few on the screen (main.js, VIEW_BUDGET soft): his flesh, hair, cloth and
  // face keep the hang they had, settled; only his armour's wear, which can drop a piece, goes on.
  if (fighterView.settled) {
    if (!fighterView.headDetached && fighterView.expressionShown && fighterView.head.setExpression) {
      fighterView.head.setExpression(NEUTRAL_EXPRESSION);
      fighterView.expressionShown = false;
    }
    updateArmourWear(fighterView, fighter);
    if (fighterView.layer === 'physics') updatePhysicsLayer(fighterView);
    return;
  }
  // (The fat's masses first: their offsets go into the body's shell with its dents.)
  fighterView.slosh?.update(dt, frames);
  for (const entry of fighterView.shells) entry.shell.update(step);
  // What hanging hair and cloth rest on: the head, and the trunk with
  // whatever is worn over it.
  const colliders = dangleColliders(fighterView, points);
  // Hair rests on a closer fit of the neck, shoulders and trunk, and on the armour worn over them (hairColliders).
  // (Only for hair that swings on it now, hairswing.js: a drawn head's locks hang on the cloth's capsules.)
  const hairColliders = fighterView.head.hairSwing?.enabled && !fighterView.headDetached ? hairBodyColliders(fighterView, points, colliders) : colliders;
  // (The battle's expression, faceexpr.js: stepped by main.js for the men near the camera, `expression`, else null. A drawn head
  // takes it as offsets to its rig; a photo head on the head model (a made face's or a dealt one's, facecustom/solver.js) as
  // weights to its own bones and shapes, once more as neutral when he goes out of range so no far face is left holding a snarl.)
  if (!fighterView.headDetached) updateFace(fighterView, fighter, step, time, hairColliders);
  // (His armour's wear first: a blow near a hung piece knocks it, a cut cord loosens it, a piece cut loose falls.)
  updateArmourWear(fighterView, fighter);
  for (const dangle of fighterView.dangles) dangle.update(step, colliders.slice(1));
  // A helmet's tassel, plume or feathers swing after the head (chinahelmview.js); still while paused (dt 0).
  // (An armour's soft swing, `soft`, only where the man has it: main.js softSwing.)
  if (!fighterView.headDetached) for (const swing of fighterView.swings ?? []) swing.update(step, fighter.hitAt?.[P.head] ?? null, time, softSwingOf(fighter) !== false);
  if (fighterView.layer === 'physics') updatePhysicsLayer(fighterView);
}

const drawFrustum = new THREE.Frustum();
const drawMatrix = new THREE.Matrix4();
const drawSphere = new THREE.Sphere();

const shadowFrusta = [new THREE.Frustum(), new THREE.Frustum()];

/** The lights that cast a shadow now, each as a frustum of what its shadow map holds: how many (in `shadowFrusta`). */
function shadowCasters(view) {
  let count = 0;
  for (const light of [view.lights.sun, view.lights.key]) {
    if (!light.castShadow || light.intensity <= 0) continue;
    light.updateMatrixWorld();
    light.target.updateMatrixWorld();
    light.shadow.updateMatrices(light);
    const { camera } = light.shadow;
    shadowFrusta[count].setFromProjectionMatrix(drawMatrix.multiplyMatrices(camera.projectionMatrix, camera.matrixWorldInverse));
    count += 1;
  }
  return count;
}

/** Whether the sphere meets any of the first `count` shadow frusta. */
function inShadowMap(count) {
  for (let light = 0; light < count; light += 1) if (shadowFrusta[light].intersectsSphere(drawSphere)) return true;
  return false;
}

/**
 * How each baked crowd man is drawn this frame (see crowdlod.js): left out
 * if he is off screen, his far body beyond CROWD_VIEW.lodDistance, no shadow
 * when far or outside the shadow map, ink only near the camera (beyond
 * CROWD_VIEW.inkDistance an outline is a pixel or two, and each costs a draw
 * call, two with its shadow). `safe`: ids of the men always drawn in full
 * (protectedMen). `config`: the distances (CROWD_VIEW, or a stage's: crowdlod.js). Sets `culled` on a view that is not drawn this frame, for
 * the caller to skip his update.
 */
export function selectCrowdDraw(view, fighterViews, safe, config = CROWD_VIEW) {
  const camera = view.camera;
  camera.updateMatrixWorld();
  drawFrustum.setFromProjectionMatrix(drawMatrix.multiplyMatrices(camera.projectionMatrix, camera.matrixWorldInverse));
  const lit = crowdLod.enabled ? shadowCasters(view) : 0;
  drawSphere.radius = config.cullRadius;
  const inkRange = config.inkDistance * config.inkDistance;
  beginCrowdBodies(view);
  for (const fighterView of fighterViews) {
    if (!fighterView.baked) continue;
    const fighter = fighterView.fighter;
    // A dormant man of a stage is not drawn at all (main.js).
    if (fighter.dormant) continue;
    const px = fighter.x[P.pelvis * 3];
    const py = fighter.x[P.pelvis * 3 + 1];
    const pz = fighter.x[P.pelvis * 3 + 2];
    const dx = px - camera.position.x;
    const dy = py - camera.position.y;
    const dz = pz - camera.position.z;
    const draw = (fighterView.draw ??= { culled: false, far: false, shadow: true });
    // Another layer (muscle, bone, physics) shows the full body, ghosted: the view is as built.
    if (!crowdLod.enabled || fighterView.layer !== 'skin' || fighterView.severedBones?.size || fighterView.trunkSplit) {
      Object.assign(draw, { culled: false, far: false, shadow: true });
      unbatchMan(fighterView);
    } else {
      drawSphere.center.set(px, py, pz);
      chooseDraw(draw, {
        distance: Math.sqrt(dx * dx + dy * dy + dz * dz),
        fallen: fighter.state !== 'up',
        safe: safe.has(fighter.id),
        inView: drawFrustum.intersectsSphere(drawSphere),
        inShadow: inShadowMap(lit),
      }, config);
    }
    fighterView.culled = draw.culled;
    fighterView.group.visible = !draw.culled;
    if (draw.culled) continue;
    const ink = dx * dx + dy * dy + dz * dz < inkRange;
    const skinLayer = fighterView.layer === 'skin';
    // Far enough, drawn as one copy of his look's batch (crowdbatch.js), his own meshes hidden: the same bones, posed as ever.
    const batched = crowdLod.enabled && skinLayer && batchMan(view, fighterView, draw, Math.sqrt(dx * dx + dy * dy + dz * dz), safe.has(fighter.id));
    showBody(fighterView.near, !draw.far && !batched, ink, draw.shadow, skinLayer);
    showBody(fighterView.far, draw.far && !batched, ink, draw.shadow, skinLayer);
    // (Batched with his weapon's own group hidden too, weaponview.js drawHeld: nothing of his own is drawn; updateManMatrices.)
    fighterView.group.userData.matrixIdle = batched && CROWD_VIEW.armsShadow === 'withMan';
    if (fighterView.group.updateMatrixWorld !== updateManMatrices) fighterView.group.updateMatrixWorld = updateManMatrices;
  }
}

/**
 * The horses' shadows by distance, where a crowd's weapons cast only with their men (CROWD_VIEW.armsShadow 'withMan': the
 * lower tiers): a horse past CROWD_VIEW.shadowDistance from the camera casts none, as a man there casts none (its body
 * and each piece of its tack were a draw call more in every shadow map, wherever it stood), and casts again `lodMargin`
 * inside it. What casts is found once a horse and switched only when it crosses the line.
 */
export function selectHorseDraw(view, horseViews) {
  const byDistance = CROWD_VIEW.armsShadow === 'withMan' && crowdLod.enabled;
  const eye = view.camera.position;
  for (const horseView of horseViews ?? []) {
    const at = horseView.horse?.at;
    if (!at || !horseView.group) continue;
    const far = byDistance && pastLimit(Math.hypot(at[0] - eye.x, at[1] - eye.z, eye.y - 1), Boolean(horseView.shadowFar), CROWD_VIEW.shadowDistance, CROWD_VIEW.lodMargin);
    if (far === Boolean(horseView.shadowFar)) continue;
    horseView.shadowFar = far;
    if (!horseView.shadowCasters) {
      horseView.shadowCasters = [];
      const found = (object) => object.traverse((mesh) => {
        if (mesh.isMesh && mesh.castShadow) horseView.shadowCasters.push(mesh);
      });
      found(horseView.group);
      if (horseView.base?.mesh && horseView.base.mesh.parent !== horseView.group) found(horseView.base.mesh);
      // (Its legs' pieces are the scene's own, placed each frame from the gait: horseview.js.)
      for (const leg of Object.values(horseView.legs ?? {})) for (const piece of Object.values(leg)) found(piece.holder);
    }
    for (const mesh of horseView.shadowCasters) mesh.castShadow = !far;
  }
}

/**
 * What lies or flies loose on the field (weaponview.js `view.pieces`: a weapon dropped and not yet at rest, a shield, a
 * broken piece; `view.looseHelmets`: a helmet knocked off), likewise on the tiers where a weapon casts only with its man:
 * past CROWD_VIEW.shadowDistance from the camera it casts no shadow (a dropped matchlock is ten pieces, each a draw call
 * more in every shadow map; some ten things lay loose at a hundred-man battle's clash, fifty calls of shadow).
 */
export function selectLooseDraw(view) {
  const byDistance = CROWD_VIEW.armsShadow === 'withMan' && crowdLod.enabled;
  const eye = view.camera.position;
  const one = (object) => {
    if (!object?.isObject3D) return;
    const state = (object.userData.looseShadow ??= { far: false, casters: null });
    const far = byDistance && pastLimit(object.position.distanceTo(eye), state.far, CROWD_VIEW.shadowDistance, CROWD_VIEW.lodMargin);
    if (far === state.far) return;
    state.far = far;
    if (!state.casters) {
      state.casters = [];
      object.traverse((mesh) => {
        if (mesh.isMesh && mesh.castShadow) state.casters.push(mesh);
      });
    }
    for (const mesh of state.casters) mesh.castShadow = !far;
  };
  for (const piece of view.pieces?.values() ?? []) one(piece);
  for (const helmet of view.looseHelmets?.values?.() ?? []) one(helmet.object);
}

/**
 * A far batch's materials (crowdbatch.js), made as a crowd man's are (crowdView): the skin's and the steel's, each given the
 * batch's bones first (`patch`), then the wetness and marks a man's take (drawn dry and unmarked: wetview.js wetWarm), so
 * the program is a man's with only the skinning changed. `shade`: the open air's figure shade and haze on them, as the men
 * have them (env/index.js lays the shade only on what casts a shadow, and a batch casts none), the two together.
 */
export const CROWD_BATCH_PAINT = {
  make(view, template, patch) {
    const skin = surface(0xffffff, { vertexColors: true, roughness: 0.55 });
    const steel = doubleSided(steelMaterial(view.steelEnv, { ...template.lacquer }));
    for (const material of [skin, steel]) {
      patch(material);
      wetWarm(material, true);
    }
    return { skin, steel };
  },
  shade(view, materials) {
    if (!view.env?.on || view.env.place !== view.place) return;
    for (const material of materials) {
      envDress(material, { walk: false });
      sweepFigureShade({ traverse: (visit) => visit({ isMesh: true, castShadow: true, receiveShadow: false, material }) });
    }
  },
};

/** One of a man's two bodies: shown or not, with its ink and its shadow (the ghosted layers set their own, see setLayer). */
function showBody(body, shown, ink, shadow, skinLayer) {
  for (const mesh of [body.mesh, body.steel]) {
    if (!mesh) continue;
    mesh.visible = shown;
    if (skinLayer && mesh.userData.ink) mesh.userData.ink.visible = shown && ink;
  }
  if (skinLayer) body.mesh.castShadow = shadow;
}

/**
 * A man resting this frame (main.js, viewbudget.js: not on his beat): his body keeps last frame's bones, and what is drawn of
 * him in the crowd's batches (his weapon, a second blade, his shield, his banner) is put in them again where it was, with the
 * body it was posed with. (A batch is filled afresh every frame: crowdview.js CrowdBatch.)
 */
export function holdFighterView(fighterView) {
  const arms = fighterView.arms;
  if (arms && fighterView.layers.skin.visible) {
    // (Its shadow with his, as weaponview.js drawHeld puts it: CROWD_VIEW.armsShadow.)
    const shadow = fighterView.draw?.shadow !== false;
    for (const piece of [arms.weapon, arms.second?.weapon, arms.shield]) if (piece?.userData.batch) piece.userData.batch.add(piece.matrix, shadow);
  }
  if (fighterView.baked) addBanner(fighterView);
}

/** A baked crowd fighter's banner, into its side's batch for this frame. */
function addBanner(fighterView) {
  if (!fighterView.layers.skin.visible) return;
  for (const piece of [fighterView.banner, fighterView.signs]) {
    if (piece && piece.collar.visible) piece.batch.add(piece.matrix.multiplyMatrices(piece.collar.matrix, piece.local), fighterView.draw?.shadow !== false);
  }
}

function updatePhysicsLayer(fighterView) {
  const fighter = fighterView.fighter;
  fighterView.particles.forEach((sphere, index) => {
    const p = point(fighter.x, index);
    sphere.position.set(p[0], p[1], p[2]);
  });
  const positions = fighterView.lines.geometry.attributes.position.array;
  let cursor = 0;
  for (const constraint of fighter.constraints) {
    positions.set(point(fighter.x, constraint.i), cursor);
    positions.set(point(fighter.x, constraint.j), cursor + 3);
    cursor += 6;
  }
  // Green: from each particle to where its motor is pulling it.
  for (let index = 0; index < fighter.body.masses.length; index += 1) {
    positions.set(point(fighter.x, index), cursor);
    positions.set(fighter.targets[index] ?? point(fighter.x, index), cursor + 3);
    cursor += 6;
  }
  fighterView.lines.geometry.attributes.position.needsUpdate = true;
  for (const { capsule, mesh, isSphere } of fighterView.capsuleMeshes) {
    const [a, b] = capsuleEnds(fighter, capsule).map(v3);
    if (isSphere) {
      mesh.position.copy(a);
      continue;
    }
    const axis = tmpB.copy(b).sub(a);
    mesh.position.copy(a).addScaledVector(axis, 0.5);
    mesh.quaternion.setFromUnitVectors(UP, axis.clone().normalize());
    mesh.scale.set(1, axis.length(), 1);
  }
  for (const { index, mesh } of fighterView.gloveSpheres) mesh.position.copy(v3(point(fighter.x, index)));
}

// Rig bones to the physics' body segments, for damage.
const BONE_SEGMENT = {
  pelvis: 'trunk', spine: 'trunk', chest: 'trunk', neck: 'head', head: 'head',
  lClavicle: 'trunk', rClavicle: 'trunk', lUpperArm: 'lUpperArm', rUpperArm: 'rUpperArm', lForearm: 'lForearm', rForearm: 'rForearm',
  lThigh: 'lThigh', rThigh: 'rThigh', lShin: 'lShank', rShin: 'rShank', lFoot: 'lShank', rFoot: 'rShank',
};
const JOINT_BONES = {
  lElbow: ['lUpperArm', 'lForearm'], rElbow: ['rUpperArm', 'rForearm'], lKnee: ['lThigh', 'lShin'], rKnee: ['rThigh', 'rShin'],
  lHip: ['lThigh'], rHip: ['rThigh'], neck: ['neck', 'head'],
};
/**
 * His hurt, shown on him: until 2026-11-24 each part's skin was tinted red by its damage and a broken limb fully red
 * (the user's call: real wounds say it now, no colour laid over the part). The marks of the blows themselves are put on
 * as they land (markview.js markOfBlow); here, when his damage changes, whatever of it no mark has answered for (a fall,
 * a crush, fire, a joint broken) leaves its own (markDamage). The skeleton view still shows a broken joint's bones red.
 */
function paintDamage(fighterView) {
  const fighter = fighterView.fighter;
  fighterView.damageVersion = fighter.damageVersion;
  markDamage(fighter, fighterView.frames);
  if (fighterView.skeletonBuilt) reddenBrokenBones(fighterView);
}

/** A broken joint's bones are red in the skeleton (once it is built: ensureSkeleton). */
function reddenBrokenBones(fighterView) {
  for (const joint of fighterView.fighter.broken) {
    for (const bone of JOINT_BONES[joint]) {
      fighterView.skeleton[BONE[bone]].traverse((object) => {
        if (object.isMesh && !object.userData.outline) object.material = fighterView.brokenBone ?? (fighterView.brokenBone = surface(0xe01b1b));
      });
    }
  }
}

/**
 * Props in the world: a worn one shows on its owner's head; once knocked
 * off, a loose copy flies, tumbles and lies where the physics put it.
 */
export function updateProps(view, fighterViews, world) {
  updateWorksView(view, world);
  dropLooseHelmets(view, world);
  // (Each man's view by his id, once a frame: a battle's hundred men each with a worn prop were a hundred searches of a hundred.)
  propOwners.length = 0;
  if (world.props?.length) for (const entry of fighterViews) propOwners[entry.fighter.id] = entry;
  for (const prop of world.props ?? []) {
    if (prop.kind === 'helmet') {
      flyHelmet(view, fighterViews, world, prop);
      continue;
    }
    const owner = propOwners[prop.owner];
    const worn = owner?.headProps?.find((entry) => entry.kind === prop.kind);
    if (!worn) continue;
    worn.worn.visible = prop.attached && owner.layers.skin.visible && !owner.headDetached;
    if (prop.attached) continue;
    if (worn.hid) {
      owner.head.showHair?.();
      worn.hid = null;
    }
    if (!worn.off) {
      worn.off = true;
      retuckHead(owner);
    }
    if (looseKitBatched()) {
      worn.loose.parent?.remove(worn.loose);
      looseHeadProp(view, owner, worn, prop);
      continue;
    }
    if (!worn.loose.parent) {
      worn.loose.scale.setScalar(HEAD_SCALE);
      view.scene.add(worn.loose);
    }
    worn.loose.position.set(...prop.x);
    worn.loose.rotation.set(...prop.turn);
  }
}

const propOwners = [];

/**
 * A head prop knocked off (a crest, a plume, a hat), on the tiers that batch loose kit (CROWD_VIEW.looseKit): a copy in the
 * batch of loose props of its look (crowdbatch.js pieceLookKey; the first made from this one's loose model, which is then not
 * in the scene), sized to its man's head, casting near the camera as a man there does. Lying on the field they were each
 * their own few meshes, every one a draw call, and another in each shadow map wherever they lay.
 */
function looseHeadProp(view, owner, worn, prop) {
  const radius = owner.fighter.body.lengths.headRadius;
  worn.looseKey ??= pieceLookKey(prop.kind, worn.loose);
  const batch = crowdBatch(view, `looseProp:${worn.looseKey}`, () => worn.loose);
  batch.headRadius ??= radius;
  const placed = LOOSE_PROP_PLACE;
  placed.position.set(...prop.x);
  placed.rotation.set(...prop.turn);
  placed.scale.setScalar((HEAD_SCALE * radius) / batch.headRadius);
  placed.updateMatrix();
  batch.add(placed.matrix, looseKitCasts(view.camera, prop.x[0], prop.x[1], prop.x[2]));
}
const LOOSE_PROP_PLACE = new THREE.Object3D();

/**
 * A helmet knocked off (physics.js knockHelmetOff, a `kind: 'helmet'` prop): the worn one is lifted off his head as it
 * was and flies where the physics throws it (the hair or face it hid shows again); a man drawn as one of a crowd has his
 * helmet baked into his body, so a copy is made from the prop's look (`head`) and his body drawn again bare-headed
 * (main.js, on the 'accessory' event).
 */
function flyHelmet(view, fighterViews, world, prop) {
  view.looseHelmets ??= new Map();
  let loose = view.looseHelmets.get(prop);
  // (A copy in its look's batch, and the tier has since turned to draw loose kit each its own: made again as its own.)
  if (loose?.batch && !looseKitBatched()) {
    loose.object.parent?.remove(loose.object);
    view.looseHelmets.delete(prop);
    loose = null;
  }
  if (!loose) {
    const owner = fighterViews.find((entry) => entry.fighter.id === prop.owner);
    loose = owner?.helmetWorn?.parent ? liftHelmet(view, owner) : copyHelmet(view, world.fighters[prop.owner], prop.head, looseKitBatched());
    if (!loose) return;
    view.looseHelmets.set(prop, loose);
  }
  loose.object.position.set(...prop.x);
  // Tumbling from the way it was worn; come to rest, upright on its rim (physics.js moveProps), turned as it lay.
  if (prop.resting) loose.object.quaternion.setFromAxisAngle(UP, loose.yaw + prop.turn[1]);
  else loose.object.quaternion.copy(loose.worn).premultiply(HELMET_SPUN.setFromEuler(HELMET_TURN.set(...prop.turn)));
  if (!loose.batch) return;
  // A copy: where the stand-in stands, casting near the camera as a man there does.
  loose.object.updateMatrix();
  loose.batch.add(loose.object.matrix, looseKitCasts(view.camera, prop.x[0], prop.x[1], prop.x[2]));
}
const HELMET_SPUN = new THREE.Quaternion();
const HELMET_TURN = new THREE.Euler();

/** A man's head drawn out again from under what came off it, and in under what he still wears (headtuck.js). */
function retuckHead(owner) {
  owner.headTuck?.();
  const still = [owner.helmetWorn, ...(owner.headProps ?? []).filter((prop) => !prop.off).map((prop) => prop.worn)];
  owner.headTuck = owner.head?.shell?.rest ? tuckHead(owner.head, still) : null;
}

/** The worn helmet taken off the head, its place, turn and size kept, into the scene; what it hid shown. */
function liftHelmet(view, owner) {
  const object = owner.helmetWorn;
  object.updateWorldMatrix(true, false);
  const worn = new THREE.Quaternion();
  const scale = new THREE.Vector3();
  object.matrixWorld.decompose(new THREE.Vector3(), worn, scale);
  object.parent.remove(object);
  object.matrixAutoUpdate = true;
  object.scale.copy(scale);
  object.visible = true;
  view.scene.add(object);
  owner.helmetWorn = null;
  owner.swings = [];
  retuckHead(owner);
  if (owner.faceHidden) owner.head.group.traverse((part) => {
    if (part.isMesh && !part.userData.outline) part.visible = true;
  });
  owner.head.showHair?.();
  // (Its materials are the man's own steel: the view that drew him frees them.)
  const facing = new THREE.Vector3(1, 0, 0).applyQuaternion(worn);
  return { object, worn, yaw: Math.atan2(-facing.z, facing.x), own: false };
}

/**
 * A helmet made from its look (a crowd man's, baked into his body), as his own was drawn. `batched` (CROWD_VIEW.looseKit
 * 'batch'): a copy in the batch of helmets of its look and colours (crowdview.js CrowdBatch), the first of them made from
 * this one; what stands in the scene is an empty stand-in that carries the copy's place, sized to his head (a helmet is
 * made to the head's radius, every length of it in proportion).
 */
function copyHelmet(view, fighter, head, batched = false) {
  if (!fighter || !head) return null;
  const body = fighter.body;
  const corner = CORNER_COLORS[fighter.corner];
  const dress = dressFor(body.inputs, corner);
  const colors = { ...roleColors(dress, new THREE.Color(skinHex(lookOf(body.inputs)))), accent: dress.feet.accent };
  const make = () => {
    const made = buildHeadgear(body, head, colors, steelMaterial(view.steelEnv, { vertexColors: false, color: colors.steel }), corner, { lowDetail: true });
    if (made) doubleSided(made.group);
    return made;
  };
  const [spanX, spanY, spanZ] = HELM_SPAN[head.kind] ?? [1, 1, 1];
  const yaw = fighter.yaw ?? 0;
  if (batched) {
    const key = `helmet:${JSON.stringify([head, colors, corner])}`;
    let radius = null;
    const batch = crowdBatch(view, key, () => {
      const made = make();
      radius = body.lengths.headRadius;
      return made?.group ?? new THREE.Group();
    });
    batch.headRadius ??= radius ?? body.lengths.headRadius;
    const object = new THREE.Object3D();
    const size = (HEAD_SCALE * body.lengths.headRadius) / batch.headRadius;
    object.scale.set(spanX * size, spanY * size, spanZ * size);
    view.scene.add(object);
    return { object, worn: new THREE.Quaternion().setFromAxisAngle(UP, yaw), yaw, own: false, batch };
  }
  const built = make();
  if (!built) return null;
  built.group.scale.set(spanX * HEAD_SCALE, spanY * HEAD_SCALE, spanZ * HEAD_SCALE);
  view.scene.add(built.group);
  // Upright, turned the way he faced.
  return { object: built.group, worn: new THREE.Quaternion().setFromAxisAngle(UP, yaw), yaw, own: true };
}

/** Helmets of a world gone (a new bout): out of the scene, and what was made for them freed. */
function dropLooseHelmets(view, world) {
  if (!view.looseHelmets?.size) return;
  const live = new Set(world.props ?? []);
  for (const [prop, loose] of view.looseHelmets) {
    if (live.has(prop)) continue;
    loose.object.parent?.remove(loose.object);
    if (loose.own) disposeObject(loose.object);
    view.looseHelmets.delete(prop);
  }
}

/** Show an impact: dent the struck flesh and throw a spray of sweat. */
const SPRAY = { most: 60, geometry: null };

export function showImpact(view, fighterViews, event) {
  const defenderView = fighterViews.find((entry) => entry.fighter.id === event.defender);
  if (!defenderView) return;
  const where = v3(event.point);
  // Rigid shells (`rigid`, no SoftShell) take a blow without a dent: sparks, not sweat.
  if (defenderView.rigid) {
    showSparks(view, where, event);
    return;
  }
  if (event.target === 'head') defenderView.head.shell.dent(where, event.impulse);
  else {
    // Carry the world point back to the bind pose through the struck bone.
    const frames = defenderView.frames;
    let bone = BONE[event.target] ?? BONE.chest;
    if (event.target === 'trunk') {
      const distanceTo = (index) => Math.hypot(...toFrame(frames[index], event.point));
      bone = [BONE.pelvis, BONE.spine, BONE.chest].reduce((best, index) => (distanceTo(index) < distanceTo(best) ? index : best));
    }
    const bind = fromFrame(defenderView.built.bindFrames[bone], toFrame(frames[bone], event.point));
    defenderView.shells.find((entry) => entry.key === 'body')?.shell.dentLocal(v3(bind), event.impulse);
  }
  showSparks(view, where, event, 0xdfe9ff);
}

/** A spray off the struck point: sweat off flesh (pale), sparks off a machine's shells (hot orange). */
function showSparks(view, where, event, color = 0xffb35c) {
  const spray = view.spray ?? (view.spray = []);
  // Every drop is the one sphere, scaled; a melee of a hundred keeps a few at a time.
  const count = Math.min(14, Math.round(event.impulse / 2), SPRAY.most - spray.length);
  SPRAY.geometry ??= new THREE.SphereGeometry(1, 6, 4);
  for (let index = 0; index < count; index += 1) {
    const drop = new THREE.Mesh(SPRAY.geometry, new THREE.MeshBasicMaterial({ color, transparent: true, opacity: 0.85 }));
    drop.scale.setScalar(0.008 + Math.random() * 0.006);
    drop.position.copy(where);
    const direction = v3(event.normal).multiplyScalar(-1).add(new THREE.Vector3(Math.random() - 0.5, Math.random() * 0.8, Math.random() - 0.5));
    drop.userData = { velocity: direction.normalize().multiplyScalar(1.5 + Math.random() * event.speed * 0.35), life: 0.6 };
    view.scene.add(drop);
    spray.push(drop);
  }
}

export function updateSpray(view, dt) {
  if (!view.spray) return;
  view.spray = view.spray.filter((drop) => {
    drop.userData.life -= dt;
    drop.userData.velocity.y -= 9.81 * dt;
    drop.position.addScaledVector(drop.userData.velocity, dt);
    drop.material.opacity = Math.max(0, drop.userData.life / 0.6);
    if (drop.userData.life > 0 && drop.position.y > 0) return true;
    view.scene.remove(drop);
    drop.material.dispose();
    return false;
  });
}

export function render(view) {
  // A place that moves (rain, a ship at anchor) moves with the clock.
  view.places?.[view.place]?.userData.tick?.(performance.now() / 1000);
  updateSceneryLod(view);
  // (A man's merged pieces are posed once a frame, however many times a look draws the scene: rigidmerge.js.)
  rigidNextFrame(view);
  // (The camera's breath on for the drawing only, and off after: motionblurview.js.)
  breathBegin(view, performance.now() / 1000);
  try {
    if (view.skinHolds?.size || view.rigidHolds?.size) drawHoldingSkins(view);
    else drawFrame(view);
  } finally {
    breathEnd(view);
  }
  // The warmers have done their work once drawn a few times; seven calls a frame for nothing after that.
  if (view.warmFrames > 0 && (view.warmFrames -= 1) === 0 && view.warmers) {
    view.warmers.visible = false;
    if (view.compileDue) compileHidden(view);
  }
}

/**
 * The programs of everything in the scene not drawn yet (hidden until wanted: the red marks of a stroke that cannot be deflected,
 * the fight's marks, a tag over a man), built now for the lights in force, the frame the warmers finish (a new place, a look):
 * each built instead the first time it shows stalled that frame 180 to 350 ms on an M1 Pro (ANGLE on Metal links a program
 * slowly), five or six times in a duel's first seconds. A program already built is only looked up. Only after a new place or look
 * (setPlace): a warmer added for a man's new skin needs no look over the whole scene, which in a battle of 500 is tens of ms.
 */
function compileHidden(view) {
  view.compileDue = false;
  // (Primed, shaderprime.js: what it makes is not drawn now, so its programs link side by side while play goes on, and are
  // read when first drawn, done by then; where there is no prime, built one after another here as before.)
  const prime = openShaderPrime(view.renderer, { scenes: [view.scene] });
  try {
    view.renderer.compile(view.scene, view.camera);
  } finally {
    prime?.close();
  }
}
