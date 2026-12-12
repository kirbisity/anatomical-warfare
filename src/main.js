// Page wiring: builder, HUD, controls, and the loop that steps the world and
// draws it. The simulation runs at a fixed step whatever the frame rate.

import './storagekeys.js';
import { isFighterKind, isSetupKind, SETUP_KIND } from './filekinds.js';
import { greyedHair } from './aging.js';
import { getLang, LANG_NAMES, onLangChange, pick, SEP, t, tname, toggleLang, translatePage } from './i18n.js';
import { uiIconHtml } from './uiicons.js';
import { logPart, logWords } from './i18n/names-log.js';
import { buildBody, fighterFile, FRAMES, normaliseInputs, P, PRESETS, SEGMENTS } from './body.js';
import { calorieRange, caloriesForWeight, deriveStats, exerciseHours } from './physiology.js';
import { paintHealth } from './healthbar.js';
import { withTanks } from './physics/flame.js';
import { CUSTOM_STYLE_KEYS, MOVES, STRATEGIES, STYLE_KEYS, STYLES } from './moves.js';
import { armourSpotAt, wearArmour, wearWork } from './physics/armourwear.js';
import { advance, armourPieceAt, capsules, opponentFor, collapseAt, cutOff, dropWeapon, concussionCapacity, createWorld, goToGrips, layWeapon, perform, placeFighter, placeOnFloor, point, reviveFighter, startCrawl, throwPunch, WORLD } from './physics.js';
import { bleedingFast } from './maiming.js';
import { DEFAULT_LOOK, LOOK_OPTIONS } from './face.js';
import { createExpression, expressionNear, stepExpression } from './faceexpr.js';
import { activateLook, activateLookNow, activeLook, DEFAULT_LOOK_ID, drawFrame, OFFICIAL_LOOK_ID, flattenView, loadLook, lookById, lookIdFromSearch, lookList, LOOKS, rememberedLookId, rememberLook } from './looks.js';
import { installLooksBench } from './looksbench.js';
import { rigidMergeSwitch, rigidReport } from './rigidmerge.js';
import { randomCharacter, varyCharacter } from './cast.js';
import { addTestUnits, ratingOf, WARRIORS } from './roster.js';
import { POLITIES, politiesIn, polityOfMan, FACTION_REGIONS, REGION_KEYS } from './factions.js';
import { emblemHtml, factionEmblem, sideFactionOf, sideHue } from './emblems.js';
import { builderCharacters, WEAPON_KINDS, weaponCategoryOf } from './pickgroups.js';
import { installMenus } from './menu.js';
import { readFaceStore } from './faceui/state.js';
import { savedFighters, saveFighter } from './savedsetups.js';
import { LEVEL_PRESETS, levelPreset } from './levelmode/presets.js';
import { introPlaying, playIntro, skipIntro, stepIntro } from './intro.js';
import { breakRun, contextAction, keyThrottle, MOVE_KEYS, moveName, newOrders, swingAt } from './control.js';
import { installFightControls, TOUCH } from './touch.js';
import { nextScreenFrame, screenBox } from './screenbox.js';
import { armedFor, handOffTarget, isCommander } from './battlegeneral.js';
import { battleCounts } from './battlebar.js';
import { installBattleBar } from './battlebarview.js';
import { canCommand, canFinalCharge, chooseGroup, chosenGroup, clearOrders, COMMAND_ORDERS, FINAL_CHARGE_KEY, FIRE_ORDER_KEY, giveFireOrder, giveOrder, hasShot, holdingFire } from './command.js';
import { createFightUiMarks } from './fightui/marker.js';
import { fightUiChoose } from './fightui/index.js';
import { CAMERA_VIEWS, cameraRoom, createFollowCam } from './followcam.js';
import { createCameraRig } from './camerarig.js';
import { BONE } from './rig.js';
import { ADAPTIVE_RESOLUTION, adaptiveSize, createAdaptiveResolution, readDynamicResolution, writeDynamicResolution } from './adaptres.js';
import { sceneryLodOn, sceneryLodStats, setSceneryLod } from './scenerylod.js';
import { createTapper, createWatchCam, focusOn, frameAll, pickMan, stepAuto, stepFree, zoomBy, zoomLimits } from './watchcam.js';
import { createKnightWatch, forgetTutorial, installTutorial, markTutorialDone, TUTORIAL, TUTORIAL_STEPS, tutorialDone, tutorialWanted, YARD_PART } from './tutorial.js';
import { checkButtons } from './uicheck.js';
import { ARMIES, battleOf, crewFighter, SCENARIOS, scenarioFighters } from './scenarios.js';
import { battleTally, clock, howBeaten, notableFacts, tallyRows } from './battletally.js';
import { judgeBattle } from './battleend.js';
import { createGeneralMarks } from './generalmark.js';
import { createSideRings, installRingToggle, ringsBelong, SIDE_RINGS } from './siderings.js';
import { reliefAt, softAt, worksOf } from './physics/fieldworks.js';
import { mudRaise } from './mudview.js';
import { createPerilMarks } from './perilmark.js';
import { createExecuteMarks } from './executemark.js';
import { createYardKit } from './yardkit.js';
import { leadOf, musterLevel } from './muster.js';
import { defaultGeneralIndex } from './sidegeneral.js';
import { CUSTOM_BATTLE, customLevel, customSetup, customUnitsOf, freshSide, settleBattle } from './custombattle.js';
import { BATTLE_STEPS, BATTLE_STEPS_ZH, createBattleRun, createBattleWatch, mistakeWords, newestOrder, restartStepFor, tutorialBattle } from './battletutorial.js';
import { createBattleGuide, flankRoad } from './battleguide.js';
import { runSteps } from './loftbody.js';
import { createLoadProgress, LOAD, runStepsOver, stepsOf } from './loadsteps.js';
import { openShaderPrime, primeLinksDone, primeShaderSteps, SHADER_PRIME } from './shaderprime.js';
import { createLoadScreen } from './loadscreen.js';
import { installMenuBackdrop } from './menubackdrop.js';
import { largeBattleOf, tableOn } from './tableduel.js';
import { CLOTH_COLORS, defaultHeadgear, FACTION_KEYS, FACTIONS, finishOptions, firstDesignOf, HEADGEAR, headgearOptions, OUTFIT_KEYS, outfitOf, outfitSets, OUTFITS, helmChoicesByTier, helmSlotOf, armChoicesByTier, armSlotOf, armSlotOpen, setArmSlot, pickableSets, PICKABLE_OUTFIT_KEYS, randomColors, setHelmSlot, withFinish, wornCard } from './outfits.js';
import { setCardElement } from './setcard.js';
import { openArmourRoster } from './armourrosterview.js';
import { openWeaponRoster } from './weaponrosterview.js';
import { openUnitRoster } from './unitrosterview.js';
import { sheetPortrait } from './portraits.js';
import { withInfo } from './infopop.js';
import { addIcon, dramaCamera, momentFor, momentPlaying, resetDrama, startMoment, timeScale, updateIcons } from './drama.js';
import { beginCrowdBatches, CROWD_VIEW, endCrowdBatches } from './crowdview.js';
import { crowdLod, protectedMen, STAGE_CROWD_VIEW } from './crowdlod.js';
import { createNearFaces, NEAR_FACES, nearFaceStep } from './nearfaces.js';
import { markNearest, nearFacesConfig, poseDue, poseEvery, screenPx, screenScale, viewBudgetOf, viewBudgetSwitch } from './viewbudget.js';
import { updateNets } from './arenaview.js';
import { blastEvent, createBlastScreen, fragmentEvent, updateThrown } from './blastview.js';
import { artilleryFired, artilleryHit, updateArtillery } from './artilleryview.js';
import { DETAIL_MAPS } from './detailmaps.js';
import { setHelmStyle } from './helmstyle.js';
import { applyPictureTier, CROWD_BATCH, fillCrowdBodies, PICTURE_NOW } from './crowdbatch.js';
import { deviceClassOf, PICTURE_TIERS, pictureTierOf, readDeviceSignals } from './deviceclass.js';
import { MOTION_BLUR, MOTION_BLUR_LEVELS, breathDefault, motionBlurDefault, motionBlurLevelOf } from './motionblur.js';
import { holdFighterView, bareCrowdHead, faceCrowdMan, unfaceCrowdMan, warmCrowdFaces, BODY_STYLE, CROWD_BATCH_PAINT, FULL_MODELS, BODY_STYLES, buildFighterView, clearCrowdTemplates, releaseUnusedCrowdTemplates, prefetchSkins, pumpSkinBuilds, setBodyStyle, setSkinQuality, SKIN_BUILD, skinBuildStats, PLACE_ARENAS, createScene, disposeFighterView, groundHeightAt, forgetPlaces, placeCamera, reapplyPlace, render, resize, selectCrowdDraw, selectHorseDraw, selectLooseDraw, setLayer, setPlace, setPlaceSteps, showImpact, updateFighterView, updateProps, updateSpray, warmSevered } from './render.js';
import { buildHorseView, disposeHorseView, updateHorseView, batchFarHorses } from './horseview.js';
import { releaseSkinTextures } from './skintex.js';
import { placeMounted } from './physics/mounted.js';
import { boltedOn, breedOf, canRide, isMounted, mountAll, mountedTeams, mountOf } from './horses.js';
import { awarenessReport, freePrisoner, gatherFollowers } from './levelmode/awareness.js';
import { installFade, paintStamina } from './overdraftview.js';
import { installAfflictions, paintAfflictions } from './afflictview.js';
import { createAwarenessOverlay } from './levelmode/awarenessview.js';
import { travelPlaces } from './levelmode/travel.js';
import { floorAt } from './physics/terrain.js';
import { cameraTerrain, createStageWorld, mechanismsOf, pullLever, regionContains, setMechanism, stagePlayer } from './levelmode/stage.js';
import { attemptCount, attemptLog, attemptStory, bossFightOn, contextFor, createLevelWorld, drainRebuilds, drainUi, dropDown, endingDone, endingOf, interact, interactions, killBoss, killNoname, levelOpponent, restAtPoint, restartFromRest, useItem } from './levelmode/level.js';
import { feetFloor } from './levelmode/items.js';
import { snapshotGear } from './levelmode/checkpoints.js';
import { applySandbox, heroClean, heroLoad, heroSave, sandboxBadge, sandboxPlaces, travelTo } from './levelmode/sandbox.js';
import { installLevelHud } from './levelmode/hud.js';
import { NOTES, STAGE_ONE, closeStory, showDeath, showEnding, showFinale, showNote, showOpening, storyBusy } from './levelmode/story.js';
import { createLevelMarkers } from './levelmode/markers.js';
import { createGuide } from './levelmode/endingview.js';
import { createCutsceneDirector, createTwistDirector } from './levelmode/cutsceneview.js';
import { STAGES } from './levelmode/stages.js';
import { createStageViewSteps, disposeStageView, placeStageSea, updateStageView } from './levelmode/terrainview.js';
import { pinnedRung, QUALITY_MODES, readQuality, writeQuality } from './levelmode/quality.js';
import { stormEnvironment, stormLastStrike, stormLook, stormOnSkyArrived, stormReset, stormSetLook, stormStrikeNow } from './levelmode/storm.js';
import { stageWaters } from './levelmode/water.js';
import { createAudioEngine } from './audio/engine.js';
import { musicPlaceAt, musicPlaces } from './audio/music.js';
import { createHitFeel, hitFeelFromHash, loadHitFeel, saveHitFeel } from './hitfeel.js';
import { createHitFeelView } from './hitfeelview.js';
import { createCombatFx } from './combatfx.js';
import { createArtDrama } from './artdrama.js';
import { createArtDramaView } from './artdramaview.js';
import { createChargeFeel } from './chargefeel.js';
import { createChargeFeelView } from './chargefeelview.js';
import { installMuteButton, installUiSounds } from './audio/controls.js';
import { installSoundBench } from './audio/bench.js';
import { DEFAULT_STAGE_LOOK, STAGE_LOOKS, stageLookNames } from './levelmode/stagelooks.js';
import { stageCameraRoom } from './levelmode/kit.js';
import { createLastGate, createLastGateBoard, drainLastGate, LAST_GATE, lastGateResult } from './lastgate.js';
import { createLastGateView } from './lastgateview.js';
import { loadPhotoFaces, photoFaceRegions, photoFaceStats, photoFacesOn, releaseUnusedPhotoFaces, resetPhotoCasting, setPhotoFaces, setPhotoFill } from './photoface.js';
import { hasOrigin, originOf, REGION_ORIGINS, regionName, regionTone, setShade, settleOrigin, skinShadeOf, toneSpan } from './faceregions.js';
import { shadeGradient, shadeTone, toneShade } from './skintones.js';
import { deflectCue } from './deflectlook.js';
import { deflectsWith } from './physics/deflect.js';
import { bloodyBlade, clearGore, goreInfo, goreTier, machineEvent, severView, spawnBlood, spawnShot, spawnSparks, updateArms, updateArrows, updateBlood, updateDebris, updateShots, updateStumps, updateWhips, woundBlood } from './weaponview.js';
import { placeFlameTanks, updateFlames } from './flameview.js';
import { updateClothWind } from './clothwind.js';
import { wetHold, wetInfo, wetnessOf, wetTier, wetUpdate } from './wetview.js';
import { markOfBlow, marksOf, markSpatter, markTier } from './markview.js';
import { lodgeBlade } from './physics/lodge.js';
import { envAdapt, envInfo, envSetDetail, envSetDevice, envSetEnabled, envSetWeather, envUpdate } from './env/index.js';
import { envDress } from './env/air.js';
import { updateGroundDust } from './grounddust.js';
import { mergeFallen } from './fallenview.js';
import { townfolkFrame, townfolkInfo, townfolkReset } from './townfolkview.js';
import { slaughterFrame, slaughterInfo } from './slaughterview.js';
import { disposeObject } from './toon.js';
import { installStory } from './story/storyview.js';
import { STORY_MUSTER_RADIUS, STORY_PLACES, storyPlaceWeather } from './places/storyplaces.js';
import { createInterlude } from './story/interlude.js';
import { INTERLUDES } from './story/chapters/index.js';
import { tkSetTier, tkTier } from './townkit/place.js';
import { tkWeatherNow } from './townkit/weather.js';
import { createStoryPlaceMark } from './story/placemark.js';
import { mountCameraTuner } from './camtuner.js';
import { mountDeflectTuner } from './deflecttuner.js';
import { memoryStats } from './memstats.js';
import { watchContextLoss } from './contextloss.js';
import { applyAction, createRecorder, createSim, newCommand, simLevel, stepSim, WALK_KEYS, worldHash } from './sim.js';
import { blendDrawn, createDrawnRecord, drawnFits, drawnReader, fillDrawn } from './drawnrecord.js';
import { actSimHost, createSimHost, drainSimHost, makeSimWorker, simWorkerAsked, stopSimHost, tickSimHost } from './simhost.js';
import { drawnOf } from './drawnstate.js';

// The test units, when the address asks for them (roster.js: the roster reads no page itself).
addTestUnits(location.hash);

const STEP = 1 / 60;
const $ = (selector) => document.querySelector(selector);
/** The browser's local storage, or null where it is denied (a sandboxed page may not even look). */
function browserStorage() {
  try {
    return localStorage;
  } catch {
    return null;
  }
}

const state = {
  // Each side's fighters, in order (the first leads); the builder edits one
  // of each side at a time, the one `editing` points to.
  rosters: { red: [normaliseInputs(structuredClone(PRESETS.heavy))], blue: [normaliseInputs(structuredClone(PRESETS.light))] },
  editing: { red: 0, blue: 0 },
  // The character the sandbox's level is played as (levelmode/sandbox.js: kept in this browser, the Forger until another is built).
  levelPlayer: heroLoad(browserStorage()),
  world: null,
  views: [],
  layer: 'skin',
  speed: 1,
  // Which side the player takes in play mode.
  playSide: 'red',
  // Sandbox: a side that stands still (no AI: no guard, no blows, no footwork), a target for testing armour.
  standStill: '',
  paused: false,
  mode: 'watch',
  aimBody: false,
  // The player's orders (control.js): his lock, stick, guard, attacks asked for.
  orders: newOrders(),
  seed: 7,
  eventCursor: 0,
  accumulator: 0,
  finishedAt: null,
  drama: { active: null, icons: [] },
  scenario: null,
  // A battle as the player set it up (muster.js: the armies, their places, the man played), or null for the level's own.
  muster: null,
  // The man played on each side: which of its fighters (the first, unless a setup chose another).
  lead: { red: 0, blue: 0 },
  // Battle Mode: the last hand-off of the man played (keepHandOff): when he fell (`at`, real seconds), the man he woke as
  // (`to`, an id, or null: nobody left, or not yet), when he woke (`woke`, real seconds, null while he is dying), and the
  // fade it began from (`from`: a death in the last wake's fade-out goes on from there). Null until his first fall in the fight.
  handOff: null,
  // The men played as the bout was set up (newBoutSteps): a hand-off changes `lead`, and Restart or Retry go back to these,
  // so the general of the bout begun again is the man the player began as, not the man he last woke as.
  boutLead: null,
  // Battle Mode: every man the player has played this bout (ids: the general he began as and each man he woke as after a fall,
  // keepHandOff), whose kills are his on the strength bar ("by your hand"). Emptied with each new bout and on Restart.
  played: new Set(),
  // How many on each side: 1 to 8, not necessarily the same.
  teamSizes: { red: 1, blue: 1 },
  // The sandbox's place: the ring, the Colosseum, or the subway platform.
  place: 'ring',
  sandboxRosters: null,
  levelRosters: {},
  // Which part of the game is on: 'home' (the fight behind the menus),
  // 'versus', 'level' or 'sandbox'; and what the banner's button does.
  game: 'home',
  next: null,
  // The sandbox's own fighters, sizes and place, kept while elsewhere.
  sandbox: null,
  // A roster's Test bench being fought (testbench.js, testBench): where its men stand and whether its blue side stands still; null otherwise.
  bench: null,
};
const realSeconds = () => performance.now() / 1000;
/** A short name for crowded places: the first name, and its number if it has one ("Dave 2"). */
const shortName = (name) => {
  if (tname(name) !== name) return tname(name);
  const number = name.match(/ (\d+)$/);
  // A rank or title ("Sgt. Cole", "Sir Edric") gives way to the name after it.
  const words = name.split(' ');
  const first = /\.$/.test(words[0]) || ['Sir', 'Officer'].includes(words[0]) ? words[1] ?? words[0] : words[0];
  return `${first}${number ? ` ${number[1]}` : ''}`;
};

// The look (looks.js): ?look= over the one remembered. One that needs nothing loaded is in force before the scene is made; the others are switched to once the page is up.
const startingLookId = lookIdFromSearch(location.search) ?? rememberedLookId() ?? OFFICIAL_LOOK_ID;
activateLookNow(startingLookId);

// The open air (env/): ?env=off draws every place as it was before it; ?weather=<name> (env/config.js ENV_WEATHER:
// clear, cloudy, overcast, rain, mist, snow, dust) puts that weather on every place it draws. Before the scene is made, so the first place has them.
{
  const asked = new URLSearchParams(location.search);
  if (asked.get('env') === 'off') envSetEnabled(null, false);
  if (asked.get('weather')) envSetWeather(null, asked.get('weather'));
}

const scene = createScene($('#stage'));
// The men drawn into the sun's shadow live, for what its maps may leave out (env/index.js envFinerSkip).
scene.shadowMovers = () => state.views;
// The picture lost (the card reset, its memory taken back): said so, with a reload, the fight held (contextloss.js).
watchContextLoss(scene.renderer.domElement, { onLost: () => { state.paused = true; } });
if (activeLook().id !== DEFAULT_LOOK_ID) reapplyPlace(scene);

// The sound (audio/engine.js): on from the first tap; the speaker button in the corner of every screen, the menus' clicks, the bench.
const audio = createAudioEngine();
installMuteButton(audio, $('.arena'));
installUiSounds(audio);
const soundBench = installSoundBench(audio);

// How the player's blows feel (hitfeel.js): kept in this browser, a #hitfeel= in the address over it for the visit.
const hitFeelStorage = (() => {
  try {
    return window.localStorage;
  } catch {
    return null;
  }
})();
const hitFeel = createHitFeel(hitFeelFromHash(loadHitFeel(hitFeelStorage), location.hash));
const hitFeelView = createHitFeelView(scene, { layer: $('#hit-vignette'), dimLayer: $('#hit-dim'), screenLayer: $('#hit-screen'), audio, vibrate: (ms) => navigator.vibrate?.(ms) });
// What a meeting of steel throws into the scene and the streak behind a fast blade (combatfx.js), by the same settings.
const combatFx = createCombatFx(scene, hitFeel.settings);
/** The quality tier the combat's effects are drawn at: the one chosen, or (on auto) the one the frame times have settled on. */
// (A stage's tier is its ladder's rung, adaptres.js; a battle's is the device's, deviceclass.js: a desk's 'high' unless the settings hold another.)
const combatFxTier = () => (state.world?.stage ? (qualityMode === 'auto' ? resolution.tier ?? 'high' : qualityMode) : pictureTier());
// The player's weapon arts made an event of (artdrama.js): toned down for a visitor who asks for less motion.
const artDrama = createArtDrama({ reduced: Boolean(globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches) });
const artDramaView = createArtDramaView(scene, { flash: $('#art-flash'), caption: $('#art-name'), audio, vibrate: (ms) => navigator.vibrate?.(ms) });
// A flashbang's white-out and a near frag's glare over the stage, for the man played (blastview.js).
// The player's mounted charge at his man shown as speed (chargefeel.js): the lens widened, streaks at the edges; no widening for a visitor who asks for less motion.
const chargeFeel = createChargeFeel({ reduced: Boolean(globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches) });
const chargeFeelView = createChargeFeelView(scene, { layer: $('#charge-lines') });
const resetChargeFeel = () => {
  chargeFeel.reset();
  chargeFeelView.reset();
};
const blastScreen = createBlastScreen($('#blast-flash'), { reduced: Boolean(globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches) });

// The tutorial's card (tutorial.js); installed below, once the yard it stages is defined.
let tutorial = { signal() {}, update() {}, setDevice() {}, start() {}, stop() {}, active: false };
// The battle tutorial under way (battletutorial.js; the section below enterTutorial): whether it is, the world's watcher,
// the step to begin again at (a defeat), the ids held still, how long a guide stays up after Try again, the restarts.
const battleTut = { active: false, watch: null, restartKey: null, held: [], guideUntil: null, restarts: 0, lastSeen: null };

// The third-person camera of play mode (followcam.js). Where the camera stands wanted, the rig below keeps it clear of the scenery.
// `cameraWalls`: where it may stand in a place that keeps it inside (the Colosseum's oval, the subway's wall) or in a stage (the cutscene's and the ending's use).
let cameraWalls = null;
const cameraRoomTest = (x, z, y) => !cameraWalls || cameraWalls(x, z, y);
const followCam = createFollowCam(undefined, { reduced: Boolean(globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches) });
// The player's viewpoint (Settings: left, behind or right of him), kept in this browser.
const CAMERA_VIEW_KEY = 'hacs.cameraView';
try { followCam.setView(globalThis.localStorage?.getItem(CAMERA_VIEW_KEY)); } catch { /* the default */ }

// The camera when watching (watchcam.js): framing everyone, or taken over by the viewer's zoom and tap.
let watchCam = createWatchCam();

// Scenery between the camera and the men it watches is never drawn see-through: the camera is moved clear of it instead (camerarig.js).
const cameraRig = createCameraRig();
// A camera held where a picture wants it (boxer.eye): { at, to }, or null for the game's own.
let heldEye = null;

// The marks of the player's blows in the fight (fightui/marker.js): where each goes, its way, how it went.
const fightMarks = createFightUiMarks(scene);
// The crown over each side's general in a battle (generalmark.js; ai.js AI.general).
const generalMarks = createGeneralMarks(scene);
// The side rings round each man's feet in Battle Mode (siderings.js), and the HUD's small toggle for them, by the sound button.
const sideRings = createSideRings(scene);
const ringToggle = installRingToggle($('.arena'));
// In a fight the player plays, the speaker and the rings' toggle go down into the footer (where the controls' pick was,
// now in Settings only): the top keeps only the bars. In the menus and when watching, they are back in the corner.
const cornerButtons = [$('#rings-toggle'), $('#sound-toggle')];
let cornerDocked = false;
function dockCornerButtons(docked) {
  if (docked === cornerDocked) return;
  cornerDocked = docked;
  if (docked) $('#pause').before(...cornerButtons);
  else $('.arena').append(...cornerButtons);
  document.body.classList.toggle('corner-docked', docked);
}
/** The floor the rings sit on, as drawn: the land, the field works' banks, a battle's mud (raised over the field, so it would hide a ring at the field's level) and a level's floors. */
function ringFloor(world) {
  const land = groundHeightAt(scene);
  const terrain = world.arena?.terrain;
  const works = worksOf(world.arena);
  return (x, z, y) => {
    let ground = Math.max(land(x, z), works ? reliefAt(works, x, z) : -Infinity);
    const soft = works ? softAt(works, x, z) : null;
    // (mudview.js draws only a rectangle of mud as a raised surface; an ellipse is painted flat.)
    if (soft?.area.surface === 'mud' && soft.area.shape !== 'ellipse') ground += mudRaise(soft.area, x, z);
    if (!terrain?.grid) return ground;
    const top = floorAt(terrain, x, z, y);
    return top > -Infinity ? Math.max(ground, top) : ground;
  };
}
const perilMarks = createPerilMarks(scene);
const executeMarks = createExecuteMarks(scene);
// The training yard's bow and harness, lit in gold, and the harness's frame (yardkit.js).
// (On the stand, the harness he will wear: the trainee as yardPutOn will make him.)
const yardKit = createYardKit(scene, { harnessOf: () => normaliseInputs(structuredClone({ ...state.rosters.red[0], ...YARD.armoured })) });
// The battle tutorial's guides on the field: the range ring and the road round the flank (battleguide.js).
const battleGuide = createBattleGuide(scene);
// His place in the line in a story battle (story/placemark.js): a ring at his slot, an arrow to it while he is out of it.
const storyPlaceMark = createStoryPlaceMark(scene);
let fightMarksClock = 0;

// The player's stamina overdraft fade over the picture (overdraftview.js).
const fade = installFade($('#fade'));
// The player's nausea and cold over the picture, and the picture swaying with them (afflictview.js).
const afflictionView = installAfflictions($('#sick'), $('#frost'), $('#stage'));

// The fight's controls (touch.js): drawn over the fight in play mode only.
const fightControls = installFightControls($('#fight-ui'), {
  world: () => state.world,
  player: () => player(),
  // (The faction of the side played, for the general's emblem on the player's status: emblems.js.)
  ownFaction: () => battleFactions(state.world)?.[state.playSide] ?? null,
  orders: () => state.orders,
  // (What changes the world between steps goes through the simulation's actions, recorded: sim.js applyAction.)
  act: (action) => act(action),
  now: realSeconds,
  look: (yaw, pitch) => followCam.look(yaw, pitch, realSeconds(), state.orders.lock !== null),
  zoom: (ratio) => followCam.zoom(ratio),
  signal: (kind, detail) => tutorial.signal(kind, detail),
  onDevice: (kind) => tutorial.setDevice(kind),
  project: (at) => {
    const projected = new THREE.Vector3(at[0], at[1], at[2]).project(scene.camera);
    const box = screenBox(scene.renderer.domElement);
    return [box.left + ((projected.x + 1) / 2) * box.width, box.top + ((1 - projected.y) / 2) * box.height, projected.z < 1 && Math.abs(projected.x) < 1.2 && Math.abs(projected.y) < 1.2];
  },
  ray: (x, y) => {
    const box = screenBox(scene.renderer.domElement);
    const through = new THREE.Vector3(((x - box.left) / box.width) * 2 - 1, -((y - box.top) / box.height) * 2 + 1, 0.5).unproject(scene.camera);
    const origin = scene.camera.position;
    const dir = through.sub(origin).normalize();
    return { origin: [origin.x, origin.y, origin.z], dir: [dir.x, dir.y, dir.z] };
  },
  floorAxes: () => floorAxes(),
  marks: () => (state.mode === 'play' ? fightMarks : null),
  clock: () => fightMarksClock,
  order: (kind) => orderSide(kind),
  group: (step) => chooseOrderGroup(step),
  fire: () => toggleFire(),
  finalCharge: () => orderFinalCharge(),
  // Why the man played has no orders, shown on the greyed bar (command.js ordersBarred): his general has fallen (so after a
  // hand-off from him), or he lives and is someone else (an ordinary fighter chosen, or woken as after one).
  barredLine: () => (state.world?.commanders?.[state.playSide] == null ? 'fight.generalFallen' : 'fight.onlyGeneral'),
  // In a stage the man he is on is one near or aware of him, not the nearest of the garrison.
  opponent: (world, me) => (world.stage?.level ? levelOpponent(world, me) : opponentFor(world, me)),
});
// Level mode's own controls on top of the fight's: the context pill, the items, the action bar (levelmode/hud.js).
// The boss's cutscene (levelmode/cutsceneview.js): the page's hooks to the camera, the storm and the flash.
const cutsceneDirector = createCutsceneDirector({
  orbit: () => scene.orbit,
  roomTest: (x, z, y) => cameraRoomTest(x, z, y),
  strike: () => stormStrikeNow(false),
  flash: (strength) => { state.drama.flash = { start: realSeconds(), strength }; },
});
// The plot twist's (levelmode/cutsceneview.js): the dark of the chute, the reveal's camera and bars, the spoken lines.
const twistDirector = createTwistDirector({ orbit: () => scene.orbit, roomTest: (x, z, y) => cameraRoomTest(x, z, y) });
/** Simulated seconds per real second now: a big moment's slow motion, or the cutscene's (the slower of the two; never a stop). */
const paceNow = () => Math.min(timeScale(state.drama, realSeconds()), cutsceneDirector.speed());
// The page's pace: that, held a moment more by a hit-stop of the player's blow (hitfeel.js), and slowed through a weapon art's
// wind-up and held at its contact (artdrama.js). The frame's pace only: never the physics step, never boxer.advance or playFrames.
// (Story mode's finale slows the field he lies on: src/story/scenes/finale.js.)
const fightPace = () => paceNow() * hitFeel.pace(realSeconds()) * artDrama.pace(realSeconds()) * (state.game === 'story' ? story.pace() : 1);
const levelHud = installLevelHud($('#fight-ui'), { world: () => state.world, active: () => Boolean(state.world?.stage?.level) && state.mode === 'play', now: realSeconds, camera: () => scene.camera, act: (action) => act(action) });

// The ring on the floor round the man locked on.
const lockRing = new THREE.Mesh(new THREE.RingGeometry(0.42, 0.5, 40), new THREE.MeshBasicMaterial({ color: 0xffcf4a, transparent: true, opacity: 0.85, depthWrite: false, side: THREE.DoubleSide }));
lockRing.rotation.x = -Math.PI / 2;
lockRing.renderOrder = 2;
lockRing.visible = false;
scene.scene.add(lockRing);

// The way of a charge just ordered: a gold arrow on the floor before him, fading.
const CHARGE_ARROW = { ahead: 2.2, seconds: 1.6 };
const chargeArrow = new THREE.Group();
{
  const shape = new THREE.Shape();
  shape.moveTo(-0.7, -0.09);
  shape.lineTo(0.25, -0.09);
  shape.lineTo(0.25, -0.3);
  shape.lineTo(0.8, 0);
  shape.lineTo(0.25, 0.3);
  shape.lineTo(0.25, 0.09);
  shape.lineTo(-0.7, 0.09);
  const flat = new THREE.Mesh(new THREE.ShapeGeometry(shape), new THREE.MeshBasicMaterial({ color: 0xffcf4a, transparent: true, opacity: 0.85, depthWrite: false, side: THREE.DoubleSide }));
  flat.rotation.x = -Math.PI / 2;
  flat.renderOrder = 2;
  chargeArrow.add(flat);
}
chargeArrow.visible = false;
scene.scene.add(chargeArrow);
let chargeArrowAt = -Infinity;

/** Step the arm his orders go to (command.js chooseGroup: All, Foot, Shot, Horse): +1 or -1, or an arm's key. */
function chooseOrderGroup(step) {
  const me = player();
  if (state.mode !== 'play' || !canCommand(state.world, me)) return;
  act({ kind: 'group', fighter: me.id, step });
}

/** Give the player's side (the arm chosen) an order (command.js): a charge goes the way the camera looks, or at the man he is locked on. */
function orderSide(kind) {
  const me = player();
  if (state.mode !== 'play' || !canCommand(state.world, me)) return;
  const locked = lockedTarget();
  const dir = locked ? [locked.x[P.pelvis * 3] - me.x[P.pelvis * 3], locked.x[P.pelvis * 3 + 2] - me.x[P.pelvis * 3 + 2]] : floorAxes().ahead;
  // (The charge's arrow drawn where the order says it goes: at once, or when the simulation's worker answers.)
  act({ kind: 'order', fighter: me.id, order: kind, dir, group: chosenGroup(state.world, me) }, (command) => {
    if (command?.kind !== 'charge') return;
    chargeArrow.position.set(command.at[0] + command.dir[0] * CHARGE_ARROW.ahead, 0.03, command.at[1] + command.dir[1] * CHARGE_ARROW.ahead);
    chargeArrow.rotation.y = Math.atan2(-command.dir[1], command.dir[0]);
    chargeArrowAt = realSeconds();
  });
}

/** Hold fire, or Fire at will: the other of the two, to his whole side (command.js giveFireOrder; its button, or H). */
function toggleFire() {
  const me = player();
  if (state.mode !== 'play' || !canCommand(state.world, me) || !hasShot(state.world, me)) return;
  act({ kind: 'fire', fighter: me.id, hold: !holdingFire(state.world, me.corner) });
}

/** The last charge: every man of his side at the enemy, once a battle (command.js giveFinalCharge; its button, or '). */
function orderFinalCharge() {
  const me = player();
  if (state.mode !== 'play' || !canFinalCharge(state.world, me)) return;
  act({ kind: 'finalCharge', fighter: me.id });
}

/** The charge's arrow, fading out. */
function placeChargeArrow() {
  const age = realSeconds() - chargeArrowAt;
  chargeArrow.visible = state.mode === 'play' && age < CHARGE_ARROW.seconds;
  if (chargeArrow.visible) chargeArrow.children[0].material.opacity = 0.85 * (1 - age / CHARGE_ARROW.seconds);
}

/** The lock's ring under his man's feet, turning slowly. */
function placeLockRing() {
  const locked = state.mode === 'play' && state.orders.lock !== null ? state.world.fighters[state.orders.lock] : null;
  lockRing.visible = Boolean(locked);
  if (!locked) return;
  lockRing.position.set(locked.x[P.pelvis * 3], 0.025, locked.x[P.pelvis * 3 + 2]);
  lockRing.rotation.z = realSeconds() * 0.8;
}

/** The battle being fought: its level as Battle Mode plays it (scenarios.js battleOf), as set up (muster.js) if it was; null in the sandbox's ring. */
const levelNow = () => {
  if (!state.scenario) return null;
  const level = battleNamed(state.scenario, state.muster);
  return state.muster ? musterLevel(level, state.muster) : level;
};

/** A battle by its key (scenarios.js battleOf); the custom battle's is made of its setup's battle (custombattle.js). */
const battleNamed = (key, setup) => (key === CUSTOM_BATTLE.key ? customLevel(setup.battle) : battleOf(key));

/** The fighter of a side the builder is editing, and replacing it. */
// ('hero' is not a corner: the character the sandbox's level is played as, kept in state.levelPlayer.)
const current = (corner) => (corner === 'hero' ? state.levelPlayer : state.rosters[corner][state.editing[corner]]);
const setCurrent = (corner, inputs) => {
  if (corner === 'hero') state.levelPlayer = inputs;
  else state.rosters[corner][state.editing[corner]] = inputs;
};

/**
 * Fill a side's roster up to its size: the level's crew or, in the ring,
 * the presets, each in the lead's style. Members already there — and any
 * edits to them — are kept, even past the size, so shrinking a side and
 * growing it again brings the same people back.
 */
function ensureRoster(corner, scenario) {
  const roster = state.rosters[corner];
  const lead = roster[0];
  while (roster.length < state.teamSizes[corner]) {
    const index = roster.length - 1;
    const crew = scenario?.crews?.[corner];
    let mate;
    // A level's crew; in the sandbox, the lead again, exactly (the dice re-roll them as anyone).
    if (crew) mate = crewFighter(lead, crew[index % crew.length]);
    else mate = structuredClone(lead);
    // A name already in the fight gets a number.
    const taken = new Set([...state.rosters.red, ...state.rosters.blue].map((fighter) => fighter.name));
    let name = mate.name;
    for (let count = 2; taken.has(name); count += 1) name = `${mate.name.split(' ')[0]} ${count}`;
    roster.push({ ...mate, name });
  }
}

/**
 * A side resized from `before` to `after` fighters, its mix kept in proportion: each of the `before` taking its share of the
 * `after` places (one fighter alone: all of them him), the men there kept as they are and the new places their copies, renamed.
 * Nobody beyond the new size is kept (growing again repeats the mix, not men who were dropped).
 */
function resizeRoster(corner, before, after) {
  const current = state.rosters[corner].slice(0, Math.max(1, before));
  const used = new Set();
  const taken = new Set([...state.rosters.red, ...state.rosters.blue].map((fighter) => fighter.name));
  const roster = [];
  for (let index = 0; index < after; index += 1) {
    const model = current[Math.floor((index * current.length) / after)];
    if (!used.has(model)) {
      used.add(model);
      roster.push(model);
      continue;
    }
    let name = model.name;
    for (let count = 2; taken.has(name); count += 1) name = `${model.name.split(' ')[0]} ${count}`;
    taken.add(name);
    roster.push({ ...structuredClone(model), name });
  }
  state.rosters[corner] = roster;
}

/** A side's fighters for a bout: its roster, as many as the side has. */
function teamFor(corner, scenario) {
  ensureRoster(corner, scenario);
  return state.rosters[corner].slice(0, state.teamSizes[corner]);
}

/** Fresh colours from the fighter's outfit palette (a level's characters keep theirs). */
function shuffleColors(inputs) {
  const outfit = outfitField(inputs);
  const colors = randomColors(outfit.kind);
  if (Object.keys(colors).length) outfit.colors = colors;
}

function newBout() {
  runSteps(newBoutSteps());
}

/** newBout in steps (main.js loadInto spreads them over frames behind the loading screen): the same work in the same order. */
function* newBoutSteps() {
  leaveStage();
  state.seed += 1;
  // Last Stand Squad: a run of its own (lastgate.js), the level and the squad picked on its screens.
  if (state.game === 'lastgate') return yield* newLastGateRunSteps();
  // A scenario is the same world on its own floor, with its own people.
  // (The bout's setup is plain data, sim.js createSim: what a recording keeps to make the same world again.)
  const setup = { mode: state.game, scenario: state.scenario ?? null, muster: state.muster ?? null };
  const scenario = simLevel(setup);
  // Each side: its lead (the one the builder edits) and, in a team fight,
  // the level's crew or, in the ring, fighters from the presets.
  // Who rides is each fighter's own (`inputs.mounted`, set in the builder; those whose kit rides: horses.js canRide).
  const sides = ['red', 'blue'].map((corner) => teamFor(corner, scenario).map((inputs) => ({ inputs, corner })));
  refreshMountButton();
  // Five presets for six places: a name used twice gets a number.
  const names = new Map();
  for (const entry of [...sides[0], ...sides[1]]) {
    const count = (names.get(entry.inputs.name) ?? 0) + 1;
    names.set(entry.inputs.name, count);
    if (count > 1) entry.inputs = { ...entry.inputs, name: `${entry.inputs.name.split(" ")[0]} ${count}` };
  }
  // Horsemen need room to charge and wheel: a place too small for it gives way to the open field (not in the sandbox: there the
  // place chosen is kept, riders and all).
  const mounted = [...sides[0], ...sides[1]].some((entry) => isMounted(entry.inputs));
  const cramped = mounted && state.game !== 'sandbox' && (PLACE_ARENAS[state.place]?.halfX ?? 0) < PLACE_ARENAS.field.halfX * 0.6;
  const place = scenario?.scene ?? (cramped ? 'field' : state.place);
  const arena = scenario?.arena ?? PLACE_ARENAS[place];
  // In a battle the man played is his side's general, drawn up in the middle of his arm (physics.js centreGeneral); the sandbox already stands its lead in the middle.
  const general = scenario && state.game !== 'tutorial' ? { corner: state.playSide, index: state.lead[state.playSide] ?? 0 } : null;
  state.boutLead = { ...state.lead };
  yield 'world';
  // Battle Mode (a set battle or the custom battle, not a level-mode stage): the generals' bump and their guards (battlegeneral.js).
  const battleMode = state.game === 'level' && Boolean(scenario) && !scenario.stage;
  // (The simulation's budget goes by the tier held as the bout is made, detailload.js SIM_BUDGET: the quality held in the
  // settings, else the device's own start, deviceclass.js. Part of the setup, never changed mid-bout: the fight's outcome
  // reads no clock.)
  Object.assign(setup, { entries: [...sides[0], ...sides[1]], seed: state.seed, place, general, battleMode, simQuality: pictureTier() });
  // A roster's Test bench: where its men stand, and whether its blue side holds its ground (sim.js standPosts).
  if (state.bench?.posts) setup.posts = structuredClone(state.bench.posts);
  // (Any battle of more than seventy men is fought as a large one, tableduel.js largeBattleOf: createSim.)
  state.world = createSim(setup, scenario);
  // (boxer.record: the bout's setup and everything that reaches it, step by step, for a replay headless: sim.js createRecorder.)
  state.recorder = state.recordBouts ? { world: state.world, recorder: createRecorder(setup, { orders: () => state.orders, world: state.world, hashEvery: state.recordBouts.hashEvery }) } : null;
  yield* presentWorldSteps(place, arena, scenario);
  if (state.game === 'tutorial') placeYard();
  if (battleTut.active) placeBattle();
  // Behind boxer.simWorker: a bout the worker can fight is stepped there (simhost.js), from the same setup.
  startSimHost(setup, scenario);
}

// ---- The simulation's worker (simhost.js, simworker.js): behind a flag, the bout stepped off the page's thread ---------------
// (The user's call, 2026-11-30.) `?simworker=1` in the address or boxer.simWorker(true); from the next bout made.
const SIM_WORKER_FLAG = { on: simWorkerAsked() };

/**
 * The worker for this bout, if the flag is on and the bout is one the worker can fight: made by newBout from its setup, with
 * no page hooks in its steps (not the training yard or the battle tutorial; story mode and level mode's stages are made
 * elsewhere), not recorded (boxer.record keeps the page's own steps), and not the fight behind the menus.
 */
function startSimHost(setup, scenario) {
  stopSimHost(state.simHost);
  state.simHost = null;
  if (!SIM_WORKER_FLAG.on || state.recorder || !['sandbox', 'level'].includes(state.game) || battleTut.active || scenario?.stage) return;
  const worker = makeSimWorker();
  if (!worker) return;
  const world = state.world;
  state.simHost = createSimHost({
    worker, setup: structuredClone(setup), world, orders: () => state.orders, worldHash,
    onFail: (reason) => {
      // Failed before a step: the page steps the bout itself from the world as made. After: the fight goes on here from the
      // mirror, whose simulation-only state the record never carried (said in the console).
      if (world.steps) console.error(`Anatomical Warfare simulation worker failed mid-fight (${reason}): stepped on the page from the drawn record`);
      else console.warn(`Anatomical Warfare simulation worker not used (${reason}): stepped on the page`);
    },
  });
}

/** The bout's worker host while it steps this world (or is making it), else null: the page steps the bout itself. */
function simHostFor(world) {
  const host = state.simHost;
  if (!host || host.world !== world || host.phase === 'failed') return null;
  return host;
}

/** The world just made, shown: its place built (`scenario`: its weather and camera, or null for the usual ringside view), the views, the HUD, the controls fresh. */
function presentWorld(place, arena, scenario) {
  runSteps(presentWorldSteps(place, arena, scenario));
}

/** presentWorld in steps: the place built a piece at a time (render.js setPlaceSteps), then the rest as one. */
function* presentWorldSteps(place, arena, scenario) {
  yield 'place';
  clearGore(scene);
  yield* setPlaceSteps(scene, place, arena, scenario?.weather);
  fightMarks.reset();
  warmMarks();
  cameraWalls = cameraRoom(place, arena);
  followCam.reset();
  // A level frames its own place; anything else starts from the usual ringside view.
  Object.assign(scene.orbit, scenario?.camera ?? { yaw: -0.5, pitch: 0.2, distance: 5.2 });
  watchCam = createWatchCam();
  cameraNote = '';
  document.body.dataset.place = place;
  $('#place').closest('label').hidden = Boolean(scenario);
  yield 'men';
  rebuildViews({ progressive: true });
  state.eventCursor = 0;
  state.finishedAt = null;
  resetDrama(state.drama);
  resetChargeFeel();
  $('#log').replaceChildren();
  $('#banner').hidden = true;
  renderHud();
  state.orders = newOrders();
  fightControls.reset();
  // (A new fight: no hand-off in it yet; controls a death had put away are back if he plays.)
  if (state.handOff) fightControls.setActive(state.mode === 'play');
  state.handOff = null;
  state.played = new Set();
}

/** Rebuild the fighters' models, for a new bout or a new shading style. */
// A crowd this big (fighters in all) draws everyone but each side's lead
// simply: no skeleton beneath, fewer rings, no soft flesh. The simulation
// is the same for all of them.
const CROWD_DRAWING = 8;

// Crowd templates kept from bout to bout (a restart reuses them), up to this many.
const CROWD_TEMPLATE_CAP = 160;
// Building an army's models is spread over frames, this many ms a frame, so the page never stalls.
const BUILD_BUDGET_MS = 24;

/**
 * Build every fighter's model. A big fight (`progressive`) builds its two
 * leads now and the rest a few each frame (see buildQueuedViews); the
 * simulation waits until all are drawn.
 */
function rebuildViews({ progressive = false } = {}) {
  for (const view of state.views) disposeFighterView(scene, view);
  disposeStoryFallen();
  // The horses (physics/mounted.js), one model each.
  for (const view of state.horseViews ?? []) disposeHorseView(scene, view);
  releaseSkinTextures();
  const crowded = (state.world.horses?.length ?? 0) > 4;
  state.horseViews = (state.world.horses ?? []).map((horse) => buildHorseView(scene, horse, { detail: crowded ? 'low' : 'full' }));
  if ((scene.crowdTemplates?.size ?? 0) > CROWD_TEMPLATE_CAP) clearCrowdTemplates(scene);
  const crowd = state.world.fighters.length > CROWD_DRAWING;
  // (The men's picture for this device before any man is built, as each frame keeps it: a template is baked with the bodies its
  // tier draws, and no frame may have been drawn yet, the menus drawing none.)
  applyPictureTier(scene, state.world.stage ? 'high' : pictureTier(), scene.renderer.domElement.height, FULL_MODELS.on);
  // (In a stage the man played is the one lead: the first man met on the other side is no better drawn than the rest of his garrison.)
  // (On the lower tiers, deviceclass.js PICTURE_TIERS `leads`, only the man played is a model of his own, and nobody while
  // the battle is watched: a full model is fifty to a hundred draw calls wherever it stands, and the men near the camera
  // are given their faces by distance either way, keepNearFaces. keepPlayedFull builds him in full when a man is taken.)
  const bothLeads = state.world.stage || !crowd || PICTURE_TIERS[pictureTier()].leads === 'both';
  const leads = new Set(state.world.stage ? [state.world.fighters[0].id] : bothLeads ? ['red', 'blue'].map((corner) => leadOf(state.world.fighters, corner, state.lead[corner])?.id) : state.mode === 'play' && player() ? [player().id] : []);
  // (Kept: a man the player wakes as after a death joins them, drawn again in full: keepHandOff.)
  state.viewLeads = leads;
  state.nearFaces = createNearFaces();
  state.crowded = crowd;
  const build = (fighter) => {
    const view = buildFighterView(scene, fighter, { simple: crowd && !leads.has(fighter.id) });
    setLayer(view, state.layer);
    return view;
  };
  const order = [...state.world.fighters].sort((a, b) => Number(leads.has(b.id)) - Number(leads.has(a.id)));
  // Built a few a frame (the two leads first, a frame each: each is a full model), or all now.
  const now = progressive && crowd ? [] : order;
  resetPhotoCasting();
  state.views = now.map(build);
  // (The last fight's photo faces are let go; this one's are loaded as its men are built.)
  releaseUnusedPhotoFaces(scene.scene);
  state.viewQueue = order.slice(now.length);
  state.buildView = build;
  showMustering();
}

/** The man played in a crowd drawn as a model of his own, if he is not yet (a side taken after the armies were built, on a tier that builds no lead in full until then). */
function keepPlayedFull() {
  if (!state.crowded || state.mode !== 'play' || state.viewQueue?.length || !state.viewLeads) return;
  const me = player();
  if (!me || state.viewLeads.has(me.id)) return;
  state.viewLeads.add(me.id);
  rebuildFighterView(me.id);
}

/** A few more of an army's models, within this frame's budget; done, the fight goes on. */
function buildQueuedViews() {
  if (!state.viewQueue?.length) return;
  const started = performance.now();
  while (state.viewQueue.length && performance.now() - started < BUILD_BUDGET_MS) state.views.push(state.buildView(state.viewQueue.shift()));
  showMustering();
}

// ---- Last Stand Squad (lastgate.js the run, lastgateview.js its strip and end card) ---------------------------------------

const lastGateView = createLastGateView($('.arena'));
// The best runs, kept in this browser (behind list/add, so a server's board can take its place).
const lastGateBoard = createLastGateBoard(browserStorage(), { today: () => new Date().toISOString() });

/**
 * Into Last Stand Squad at this level, as its hero (lastgate.js LAST_GATE_MODES), with the squad set up on its screens
 * (`setup`: the men and where each stands, the hero's place first; none: the level's own five at their posts): straight
 * into the run, played.
 */
function enterLastGate(heroKey, setup = null) {
  runSteps(enterLastGateSteps(heroKey, setup));
}

function* enterLastGateSteps(heroKey, setup = null) {
  setGame('lastgate', { text: t('fight.playAgain'), textKey: 'fight.playAgain', retry: true, run: () => newBout() });
  state.lastGateHero = heroKey;
  state.lastGateSetup = setup;
  state.scenario = null;
  state.muster = null;
  state.lead = { red: 0, blue: 0 };
  yield* newBoutSteps();
  state.sideAsked = true;
  takeSide('red');
}

/** A new run: the world as lastgate.js makes it, drawn in its misty place, the hero's men at their posts. */
function* newLastGateRunSteps() {
  const setup = state.lastGateSetup;
  yield 'world';
  state.world = createLastGate(state.lastGateHero, { seed: state.seed, ...(setup ? { men: setup.men, places: setup.places } : {}) });
  const arena = state.world.arena;
  const place = LAST_GATE.place;
  yield 'place';
  clearGore(scene);
  yield* setPlaceSteps(scene, place, arena, LAST_GATE.weather);
  fightMarks.reset();
  warmMarks();
  cameraWalls = cameraRoom(place, arena);
  followCam.reset();
  // Behind the gate, looking out into the mist.
  // (A rider further back: his horse fills the frame.)
  Object.assign(scene.orbit, { yaw: Math.PI, pitch: 0.22, distance: state.world.fighters[0].mount ? 7 : 5 });
  watchCam = createWatchCam();
  cameraNote = '';
  document.body.dataset.place = place;
  $('#place').closest('label').hidden = true;
  rebuildViews({ progressive: true });
  state.eventCursor = 0;
  state.finishedAt = null;
  resetDrama(state.drama);
  resetChargeFeel();
  $('#log').replaceChildren();
  $('#banner').hidden = true;
  hideSummary();
  renderHud();
  state.orders = newOrders();
  fightControls.reset();
  lastGateView.start();
}

/** Each frame of a run: men woken drawn afresh, the strip; at its end the card (and the run on the board). */
function lastGateFrame(world) {
  const { rebuilds } = drainLastGate(world);
  for (const id of rebuilds) rebuildFighterView(id);
  const squad = world.fighters.filter((fighter) => fighter.corner === 'red');
  lastGateView.update(world.lastGate, { up: squad.filter((fighter) => fighter.state !== 'out' && !fighter.fled).length, all: squad.length, best: lastGateBoard.best(world.lastGate.mode) });
  if (!world.lastGate.over || state.finishedAt !== null) return;
  state.finishedAt = world.time;
  const result = lastGateResult(world);
  const ranked = lastGateBoard.add(result);
  audioOutcome(world, 'defeat');
  // A moment to see it happen, then the card (unless the run has been left).
  setTimeout(() => {
    if (state.world !== world) return;
    // The poster's hero: his own fighter, in his kit, drawn alone (drawHeroFigure), the poster made round him.
    const inputs = world.fighters[world.lastGate.heroId].body.inputs;
    let hero = null;
    try {
      hero = drawHeroFigure(inputs);
    } catch (error) {
      console.warn('Last Stand Squad: the hero could not be drawn for the poster', error);
    }
    lastGateView.end(result, ranked, { again: () => newBout(), menu: () => goHome(), squad: () => { lastGateView.hide(); menus.lastGate(world.lastGate.mode); }, hero, name: inputs.name });
  }, 1400);
}

const mustering = document.body.appendChild(Object.assign(document.createElement('div'), { id: 'mustering', hidden: true }));
function showMustering() {
  const waiting = state.viewQueue?.length ?? 0;
  // The army all built: the crowd templates none of its men is drawn from are let go (render.js releaseUnusedCrowdTemplates).
  if (!waiting) releaseUnusedCrowdTemplates(scene);
  mustering.hidden = waiting === 0;
  if (waiting) mustering.textContent = t('fight.mustering', { done: state.views.length, total: state.views.length + waiting });
}

// ---- The loading screen (loadscreen.js; the steps: loadsteps.js) ---------------------------------------------------------

const loadScreen = createLoadScreen(document.body);
// The load in hand while the screen is up (one at a time: a second choice made during it is let go). `hold`: the frame
// loop draws and steps nothing meanwhile (the screen covers the picture, and the world is not ready to be stepped);
// `marks`: the fight marks' shader is compiled at its end (warmMarks), after the scene's own.
let loading = null;
// (A page in a hidden tab gets no frames: there the load goes on by timer, and is ready when the tab is looked at again.)
const nextFrame = () => new Promise((done) => (document.hidden ? setTimeout(done, 0) : requestAnimationFrame(() => done())));

/**
 * Into play behind the loading screen, as a menu's button goes (menuGame): the screen is put up at once with `info` (its
 * `title`, `kicker`, `line`: loadscreen.js show) and painted (LOAD.paintFrames), then `work` is done (a generator of steps,
 * main.js's own entries: newBoutSteps and the rest; or a plain function, done as one step) about LOAD.budgetMs a frame;
 * then, if it made a new world, its men are raised (the army a few a frame, as rebuildViews queued them), its shaders
 * prepared (warmShaderSteps) and its first frame drawn behind the screen, and the screen lifts. The work is the same as
 * the entry done at once, in the same order: only when each piece is done changes. `quiet`: no screen, only the paint
 * first (the fight behind the menus, when a menu is put up over it: the menu is seen at once, the fight built after).
 * Resolves to true when the load was done, false when one was already in hand.
 */
async function loadInto(info, work, { quiet = false } = {}) {
  // (A load asked for from inside another's work, a rematch's own run going through the menus' way in: done there and then, under the screen already up.)
  if (loading?.working) {
    if (info && !quiet) loadScreen.retitle(info);
    runSteps(stepsOf(work));
    return true;
  }
  if (loading) return false;
  const load = (loading = { hold: true, marks: false, working: false });
  const progress = createLoadProgress();
  const onStep = (stage) => {
    if (quiet) return;
    loadScreen.progress(LOAD.stages.some((entry) => entry.key === stage) ? progress.enter(stage) : progress.step());
  };
  const before = state.world;
  if (!quiet) loadScreen.show(info ?? {});
  try {
    for (let frame = 0; frame < LOAD.paintFrames; frame += 1) await nextFrame();
    load.working = true;
    await runStepsOver(stepsOf(work), { nextFrame, onStep });
    load.working = false;
    if (!quiet && state.world && state.world !== before) await runStepsOver(readySteps(progress), { nextFrame });
  } catch (error) {
    console.error('Anatomical Warfare: the load failed (the game carries on)', error);
  } finally {
    if (load.marks) fightMarks.warm();
    loading = null;
    loadScreen.hide();
  }
  return true;
}

/** The fight marks' one shader compiled with the scene's lights (fightui/marker.js warm): now, or at the end of a load (it compiles the whole scene at once). */
function warmMarks() {
  if (loading) {
    loading.marks = true;
    return;
  }
  // (Its compile of the whole scene primed, shaderprime.js: the programs it makes, most of a new fight's, linked side by
  // side and read where they are first drawn, not one after another here.)
  const prime = openShaderPrime(scene.renderer, { scenes: [scene.scene] });
  try {
    fightMarks.warm();
  } finally {
    prime?.close();
  }
}

/** The last of a load, behind the screen: the men still queued raised (a few a frame), the shaders prepared, the first frame drawn. */
function* readySteps(progress) {
  const total = state.views.length + (state.viewQueue?.length ?? 0);
  loadScreen.progress(progress.enter('men'));
  while (state.viewQueue?.length) {
    state.views.push(state.buildView(state.viewQueue.shift()));
    loadScreen.progress(progress.count(state.views.length, total));
    yield;
  }
  showMustering();
  loadScreen.progress(progress.enter('shaders'));
  yield;
  // (The passes over the scene: a stage's castle lit and unlit, then everything; the bar goes on across them.)
  const castle = Boolean(state.world.stage && stageView?.warmSteps);
  const passes = castle ? 3 : 1;
  let pass = 0;
  const counted = (done, all) => loadScreen.progress(progress.count(done, all, (pass + done / all) / passes));
  // Each pass's programs first linked side by side (shaderprime.js: every one the frame wants, drawn once with nothing
  // drawn), so the warm after it only looks them up; the last pass's also the programs of what is hidden (the warmers'
  // end, render.js compileHidden, and the fight's marks), which were otherwise linked one by one in the first second of play.
  const passOf = function* passOf() {
    const last = pass === passes - 1;
    yield* primeShaderSteps(scene.renderer, [scene.scene], () => {
      drawEveryShown();
      if (!last) return;
      if (loading.marks) fightMarks.warm(() => drawFrame(scene));
      scene.renderer.compile(scene.scene, scene.camera);
    }, { onWait: counted });
    yield* warmShaderSteps(counted);
    pass += 1;
  };
  // A stage's castle first, every piece of it, with its torches lit and then not (levelmode/kit.js warmSteps): a few materials a frame.
  if (castle) yield* stageView.warmSteps(passOf);
  // (The views posed and everything the frame shows or hides set as it will be, nothing drawn, so the warm sees what play draws.)
  draw(0, { render: false });
  yield;
  yield* passOf();
  if (loading.marks) {
    loading.marks = false;
    fightMarks.warm(() => drawFrame(scene));
  }
  loadScreen.progress(progress.enter('frame'));
  yield;
  // (The frame as the loop would draw it, nothing stepped: a stage's castle builds its own shaders in it, levelmode/kit.js warm.)
  draw(0);
  yield;
}

/**
 * Everything shown now drawn once as the look draws the frame, whatever the camera sees (frustum culling off): in a prime
 * (shaderprime.js), so that each program the frame wants is made and linked alongside the rest, nothing drawn.
 */
function drawEveryShown() {
  const kept = [];
  scene.scene.traverseVisible((object) => {
    if (!object.material || object.isLight) return;
    kept.push([object, object.frustumCulled]);
    object.frustumCulled = false;
  });
  try {
    drawFrame(scene);
  } finally {
    for (const [object, culled] of kept) object.frustumCulled = culled;
  }
}

/**
 * The scene's shader programs built before the first frame, a few materials at a time: everything drawn now is hidden
 * but one batch of materials (their meshes drawn whatever the camera sees, frustum culling off), and the frame is drawn
 * as the look draws it (looks.js drawFrame: its passes and render targets, the shadows), so each program is compiled for
 * the very targets and lights it is drawn with in play. The batch doubles while a draw is quick and halves when one is
 * slow (LOAD.warm), so a frame holds about one budget of compiling. Only meshes with nothing under them are hidden (a
 * light held by a mesh, a torch's, stays in the scene and the lights are as in play). Everything is as it was after.
 * `onCount(done, all)`: the materials prepared so far.
 */
function* warmShaderSteps(onCount) {
  const meshes = [];
  scene.scene.traverseVisible((object) => {
    if (object.material && !object.isLight && !object.children.length) meshes.push(object);
  });
  const batches = new Map();
  for (const mesh of meshes) {
    const key = [].concat(mesh.material).map((material) => material.uuid).join(' ');
    if (!batches.has(key)) batches.set(key, []);
    batches.get(key).push(mesh);
  }
  const groups = [...batches.values()];
  const kept = meshes.map((mesh) => [mesh, mesh.frustumCulled]);
  for (const mesh of meshes) mesh.visible = false;
  try {
    let size = 1;
    let done = 0;
    while (done < groups.length) {
      const batch = groups.slice(done, done + size).flat();
      for (const mesh of batch) Object.assign(mesh, { visible: true, frustumCulled: false });
      const started = performance.now();
      drawFrame(scene);
      const took = performance.now() - started;
      for (const mesh of batch) mesh.visible = false;
      done = Math.min(groups.length, done + size);
      onCount(done, groups.length);
      if (took < LOAD.warm.fastMs) size *= 2;
      else if (took > LOAD.warm.slowMs) size = Math.max(1, size >> 1);
      yield;
    }
  } finally {
    for (const [mesh, culled] of kept) Object.assign(mesh, { visible: true, frustumCulled: culled });
  }
}

// ---- Loop -------------------------------------------------------------------

/**
 * A step's command (sim.js newCommand): everything the step takes from the page, gathered as the step begins: who is played,
 * the camera's view, the modes' holds, the keys as the player's steering, the big battle's detail share.
 */
function boutCommand(world) {
  const command = newCommand();
  command.mode = state.game;
  const me = state.mode === 'play' ? player() : null;
  command.player = me ? me.id : null;
  command.autopilot = Boolean(state.autopilot);
  // (A large battle is handed the view with nobody played too: its far tiers go by what is watched, tableduel.js watchPlace.)
  command.view = me || tableOn(world) ? cameraView() : null;
  // (A large battle's circle of men in full is the simulation's own to shrink, by its cost model: detailload.js. Only a share
  // held for a review is handed in.)
  command.detailShare = detailPinned ?? undefined;
  if (state.game === 'story') {
    command.held = [...story.held()];
    command.scene = story.holding();
  }
  // (A roster's Test bench with a still side: that side, whatever the sandbox's choice.)
  command.standStill = state.scenario ? '' : state.bench ? (state.bench.opponentMode === 'passive' ? 'blue' : '') : state.standStill;
  // The battle tutorial's spearmen's leader, held where he stands while his men wait in their line (placeBattle).
  if (battleTut.active) command.held = [...battleTut.held];
  if (me) {
    // (Shift is a pedal: the run's throttle grows as it is held, control.js keyThrottle.)
    command.stick = { keys: [...fightKeys], axes: floorAxes(), running: state.walkRunning, throttle: keyThrottle(realSeconds() - (state.runHeldSince ?? realSeconds())) };
    command.walk = { keys: [...walkHeld], look: [scene.orbit.target.x - scene.camera.position.x, scene.orbit.target.z - scene.camera.position.z], running: state.walkRunning };
  }
  return command;
}

// The page's own modes inside a step (sim.js thinkStep): the training yard's partner, a story scene's staging of the man played.
const BOUT_HOOKS = {
  // (The knight of the last steps is no one's to hold: he thinks for himself.)
  yardPartner: () => (yard.knight ? null : yardPartner()),
  yardStep: (world, partner) => yardStep(world, partner),
  scene: (world) => story.think(world),
  moved: () => tutorial.signal('move', 1),
};

/** One step of the world (sim.js stepSim) with this moment's command, recorded when the bout is (boxer.record). */
function stepBout(world) {
  const command = boutCommand(world);
  const recorder = state.recorder?.world === world ? state.recorder.recorder : null;
  recorder?.step(command);
  stepSim(world, command, state.orders, BOUT_HOOKS);
  recorder?.stepDone(world);
}

/**
 * One of the player's actions between steps (sim.js applyAction), recorded when the bout is; what it returns, also handed to
 * `then`. A bout in the simulation's worker applies it there before its next steps: then nothing is returned, and `then` is
 * called when the answer comes back.
 */
function act(action, then = null) {
  const host = simHostFor(state.world);
  if (host) return actSimHost(host, action, then);
  const world = state.world;
  const recorder = state.recorder?.world === world ? state.recorder.recorder : null;
  recorder?.action(action);
  const result = applyAction(world, action, state.orders);
  recorder?.actionDone();
  then?.(result);
  return result;
}

/** What the camera takes in on the floor (ai.js AI.perceive): where it stands, the way it looks, half its width (rad), what it looks at. */
function cameraView() {
  const camera = scene.camera;
  const half = Math.atan(Math.tan(THREE.MathUtils.degToRad(camera.fov / 2)) * camera.aspect);
  return { eye: [camera.position.x, camera.position.z], ahead: floorAxes().ahead, half, at: [scene.orbit.target.x, scene.orbit.target.z] };
}

/** The camera's own axes on the floor: the way it looks, and its right. */
function floorAxes() {
  const look = [scene.orbit.target.x - scene.camera.position.x, scene.orbit.target.z - scene.camera.position.z];
  const length = Math.hypot(look[0], look[1]) || 1;
  const ahead = [look[0] / length, look[1] / length];
  return { ahead, right: [-ahead[1], ahead[0]] };
}

// ---- Walk mode: the player walks or runs about, guard down ----------------
// (Steered by sim.js walkAbout from the keys held and the camera's look, both in the step's command: boutCommand.)

const walkHeld = new Set();

/** Into walk mode, or back into the fight (the guard up, the footwork the style's: sim.js setWalking). */
function setWalking(on) {
  const fighter = player();
  if (!fighter) return;
  act({ kind: 'walking', fighter: fighter.id, on });
  if (!on) walkHeld.clear();
}

let last = performance.now();
// A battle is drawn at no more than ratio 1.5, and with fewer pixels when the graphics card cannot keep up (adaptres.js: down to half the screen's
// ratio, a duel to three quarters). On unless turned off in the settings, remembered.
// The device's class (deviceclass.js): a phone, a tablet or a desk by its pointer and its screen (`?device=phone` in the address, or
// boxer.deviceClass('phone'), puts one on by hand). It gives the tier a battle's men are drawn on (PICTURE_TIERS: `pictureTier`),
// the tier the open air starts on and the best it is raised to (env/index.js envSetDevice), and a battle's most pixels and fewest
// rows (the adaptive resolution's own figures, a class's in place of a desk's).
const deviceSignals = readDeviceSignals(window);
let device = deviceClassOf(deviceSignals);
const resolutionConfig = { ...ADAPTIVE_RESOLUTION, battleRatioMost: device.battleRatioMost, minRows: device.minRows };
const resolution = createAdaptiveResolution(resolutionConfig);
envSetDevice(null, device);
// (The detail pictures' size on the card, read as each is decoded: set before the first has loaded.)
DETAIL_MAPS.sideShare = device.detailSide;
DETAIL_MAPS.folds = device.clothFolds ?? DETAIL_MAPS.folds;
/** The tier a battle's men are drawn on now: the quality held in the settings, else the device's own start. */
const pictureTier = () => pictureTierOf(device, qualityMode);
// The view budget's tier (viewbudget.js): a battle's men by the device's picture tier, a stage's by the stage's own (as its blood and marks).
const viewTier = () => (state.world?.stage ? combatFxTier() : pictureTier());
// The camera's shutter and its breath (motionblur.js, drawn by motionblurview.js): each the player's choice in the settings, kept,
// else the device's. Only the page's own frames have them (`live`); a test hook's frames, a capture, a portrait, and a page driven by a
// tool (navigator.webdriver: the posters, the thumbnails, the trailer) are stills.
const motionStore = () => { try { return globalThis.localStorage ?? null; } catch { return null; } };
const reducedMotion = Boolean(globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches);
const motionKept = (key) => { try { return motionStore()?.getItem(key) ?? null; } catch { return null; } };
scene.motion = { level: motionBlurLevelOf(motionKept(MOTION_BLUR.storageKey), device), breathe: motionKept(MOTION_BLUR.breathKey) === null ? breathDefault(device, reducedMotion) : motionKept(MOTION_BLUR.breathKey) === 'on', live: false, hooks: false, held: false, automated: Boolean(globalThis.navigator?.webdriver), dt: 1 / 60, tier: 'high' };
resolution.set(readDynamicResolution(typeof localStorage === 'undefined' ? null : localStorage));
// The quality of a stage's picture (levelmode/quality.js): 'auto' (the frame times pick the rung of the ladder: pixels, then tiers), or one held: 'high', 'low'. Remembered.
let qualityMode = readQuality(typeof localStorage === 'undefined' ? null : localStorage);
// (A held quality is the town kit's tier too, on a phone as on a desk: the controller only tells it of a change, and a held 'high' never changes.)
const holdQuality = (view = null) => {
  tkSetTier(qualityMode === 'auto' ? null : qualityMode);
  return resolution.pin(qualityMode === 'auto' ? null : pinnedRung(qualityMode, Infinity), view);
};
holdQuality();
// The tier a rung gives goes to the stage's drawing (and, there being none yet, to the one made next: enterStage).
// (And to the town kit's places, which drop their near detail on the low tier: townkit/place.js.)
resolution.onTier = (tier) => {
  stageView?.setQuality?.(tier);
  tkSetTier(tier);
};
// The page's first screen (index.html #boot), up until the game draws its first frame.
let bootScreen = document.getElementById('boot');
// Under it, the fight behind the menus is first drawn primed (shaderprime.js: every program its frame wants made and
// linked alongside the rest, nothing drawn), and not drawn again until the links are done; the screen lifts on the first
// frame drawn for real. Its ninety-odd programs were linked one by one in that first frame. (`bootLinks`: the programs
// begun, null before the prime, [] once done or where there is none.)
let bootLinks = null;
function bootLinking() {
  if (!bootLinks) {
    const prime = openShaderPrime(scene.renderer, { scenes: [scene.scene] });
    if (!prime) {
      bootLinks = [];
      return false;
    }
    try {
      draw(0, { render: false });
      drawEveryShown();
    } finally {
      prime.close();
    }
    bootLinks = prime.linked();
    bootLinks.since = performance.now();
  }
  if (!bootLinks.length) return false;
  if (!primeLinksDone(scene.renderer, bootLinks) && performance.now() - bootLinks.since < SHADER_PRIME.waitMs) return true;
  bootLinks = [];
  return false;
}
function frame(now) {
  // The next frame is asked for first: an error in this one must never stop the game.
  requestAnimationFrame(frame);
  // (Trailer capture: boxer.capture(true) hands the clock to boxer.playFrames, one frame per grab.)
  if (state.captureHeld) { last = now; return; }
  // (A load in hand: the loading screen is over the picture and the world is not ready; the load drives its own frames.)
  if (loading?.hold) { last = now; return; }
  // (A menu up: nothing stepped or drawn behind it, menuIdle; only the sound told it is the menu.)
  if (menuIdle()) {
    const dt = Math.min(0.1, (now - last) / 1000);
    last = now;
    bootScreen?.remove();
    bootScreen = null;
    try {
      audio.frame(audioScene(), dt);
    } catch (error) {
      const key = String(error?.stack ?? error);
      if (!frameErrors.has(key)) {
        frameErrors.add(key);
        console.error('Anatomical Warfare menu frame error (the game carries on):', error);
      }
    }
    return;
  }
  const started = performance.now();
  // (The page's boxes are read afresh this frame, once each: screenbox.js. The canvas's first, before this frame has changed
  // anything on the page, while the layout the browser made for the last frame still holds and costs nothing to read.)
  nextScreenFrame();
  screenBox(scene.renderer.domElement);
  const interval = now - last;
  const dt = Math.min(0.1, interval / 1000);
  last = now;
  frameParts.steps = 0;
  frameParts.sim = 0;
  frameParts.worker = 0;
  try {
    resolution.frame(scene, interval, adaptiveSize(state.world?.fighters.length ?? 0, Boolean(state.world?.stage)), { tiered: Boolean(state.world?.stage) });
    // The men's picture by the device's tier and the picture's rows (crowdbatch.js applyPictureTier): a stage (Level Mode) keeps its own.
    applyPictureTier(scene, state.world?.stage ? 'high' : pictureTier(), scene.renderer.domElement.height, FULL_MODELS.on);
    envSetDetail(scene, PICTURE_NOW.reach);
    // The open air's own tier (env/index.js): how much grass, leaf and drift this device draws in time.
    envAdapt(scene, interval, qualityMode);
    // A V7 skin's maps by the stage's tier (render.js setSkinQuality): on 'low', no normal or roughness map.
    setSkinQuality(state.views, state.world?.stage ? resolution.tier ?? 'high' : pictureTier());
    // The water on the fighters by the same tier (wetview.js): no beads on 'low', no runs on 'medium'.
    wetTier(state.world?.stage ? resolution.tier ?? 'high' : pictureTier());
    // The blood's budgets by the tier (bloodview.js): fewer drops, stains and pools on 'medium' and 'low'.
    goreTier(scene, combatFxTier());
    markTier(combatFxTier());
    // A big moment slows the simulation, not the drawing.
    buildQueuedViews();
    keepPlayedFull();
    // While an army is still being drawn, the fight waits for it.
    // (A hit-stop of the player's blow is the frame's pace too, hitfeel.js: the physics step is never changed, and the
    // test hooks, boxer.advance and boxer.playFrames, never have one.)
    if (!state.paused && !state.viewQueue?.length) tick(dt * state.speed * fightPace());
    settleStoryFallen();
    // A stage's section he has jumped into that is not built (a respawn, a fast travel, the chute: levelmode/sectionstream.js): built behind the loading screen first.
    if (stageSectionsMissing()) return;
    // (Under the boot screen, while the first frame's programs link: nothing drawn.)
    if (bootScreen && state.world && bootLinking()) return;
    // (The graphics card's own time for the drawing, where the browser has a timer: the adaptive resolution's measure of the pixels' cost.)
    resolution.gpuBegin(scene.renderer);
    const drawing = performance.now();
    frameParts.render = 0;
    scene.motion.live = true;
    try {
      draw(dt);
    } finally {
      scene.motion.live = false;
      resolution.gpuEnd();
    }
    // (This frame's parts, for the profiling tools: boxer.frameLog.)
    const drawn = performance.now();
    frameLog.push([drawn, interval, frameParts.steps, frameParts.sim, drawn - drawing - frameParts.render, frameParts.render, drawn - started, frameParts.worker]);
    if (frameLog.length > FRAME_LOG_SIZE) frameLog.shift();
    // The page's boot screen (index.html) away once the first frame is drawn under the menu.
    if (bootScreen && state.world) {
      bootScreen.remove();
      bootScreen = null;
    }
    // A fighter drawn in the plain loft while his V7 skin is built: a few ms of it a frame (render.js pumpSkinBuilds).
    pumpSkinBuilds(scene);
    // The sound of what the camera now shows (audio/engine.js: ~30 Hz of it).
    if (state.world) audio.frame(audioScene(), dt);
  } catch (error) {
    // Reported once per kind of error, not sixty times a second.
    const key = String(error?.stack ?? error);
    if (!frameErrors.has(key)) {
      frameErrors.add(key);
      console.error('Anatomical Warfare frame error (the game carries on):', error);
    }
  }
  resolution.worked(performance.now() - started);
}
const frameErrors = new Set();

// ---- Sound: what the ear is told each frame -------------------------------------------------------------------------------------------

// One object, filled again each frame (audio/engine.js reads it): where the ear is, how the camera faces, the place and its weather, the moment for the music.
const audioState = { head: [0, 1.6, 0], outcome: null, waters: { def: null, list: [] }, place: null };
const audioInfo = { world: null, camera: null, head: audioState.head, watching: false, player: null, terrain: null, room: null, place: null, strike: null, ambience: {}, music: {} };

/** The moment the music marks in a stage (levelmode/level.js's messages): his death, the ending; for that world, and a while (he wakes at a rest and goes on). */
function audioOutcome(world, outcome) {
  audioState.outcome = { world, outcome, at: realSeconds() };
}

/**
 * The place of the stage with music of its own (manifest PLACE_MUSIC: Dunnottar's Old Drain) the stage's player is in, held at its edge
 * (music.js musicPlaceAt); null off a stage. Kept per world: a new one starts from where he is.
 */
function musicPlaceNow(world, musicScene) {
  const stage = world.stage;
  if (!stage) return null;
  if (audioState.place?.world !== world || audioState.place.scene !== musicScene) audioState.place = { world, scene: musicScene, places: musicPlaces(musicScene, stage.def), name: null };
  const kept = audioState.place;
  if (!kept.places.length) return null;
  const me = stagePlayer(world);
  kept.name = musicPlaceAt(kept.places, kept.name, [me.x[P.pelvis * 3], me.x[P.pelvis * 3 + 1], me.x[P.pelvis * 3 + 2]], regionContains);
  return kept.name;
}

function audioScene() {
  const world = state.world;
  const me = state.mode === 'play' && !document.body.classList.contains('sheet') ? player() : null;
  const head = audioState.head;
  if (me) {
    // His head: distance is from there; the direction is the camera's.
    head[0] = me.x[P.head * 3];
    head[1] = me.x[P.head * 3 + 1];
    head[2] = me.x[P.head * 3 + 2];
  } else {
    // Nobody played (a battle watched, a duel spectated): what the camera looks at, at a man's height, is the circle's centre (what
    // is heard); the camera itself is the listener (how it sounds: audio/ear.js).
    const target = scene.orbit.target;
    head[0] = target.x;
    head[1] = Math.max(target.y, (world.stage ? target.y : 0) + 1.6);
    head[2] = target.z;
  }
  scene.camera.updateMatrixWorld();
  const stage = world.stage;
  const dunnottar = scene.place === 'dunnottar';
  const look = dunnottar ? STAGE_LOOKS[stormLook()] : null;
  if (stage && audioState.waters.def !== stage.def) audioState.waters = { def: stage.def, list: stageWaters(stage.def) };
  Object.assign(audioInfo, {
    world, camera: scene.camera.matrixWorld.elements, head, watching: !me, player: me,
    terrain: stage ? cameraTerrain(world) : null,
    room: stage ? null : cameraWalls,
    place: scene.place,
    strike: dunnottar ? stormLastStrike() : null,
  });
  Object.assign(audioInfo.ambience, {
    // (Behind the menus, the arena's crowd as when its bout ran there: nothing is drawn, but the menus keep their sound.)
    place: menuIdle() ? 'colosseum' : scene.place,
    // The storm's rain, as hard as its look draws it (a look of no rain to speak of is dry).
    rain: look?.rain ? (look.rain.opacity > 0.12 ? look.rain.share : 0) : 0,
    night: scene.place === 'port' || stormLook() === 'squall' && dunnottar,
    sea: stage?.def.sea,
    fires: stage ? stageView?.sounding?.fires ?? null : null,
    drips: stage ? stageView?.sounding?.drips ?? null : null,
    waters: stage ? audioState.waters.list : null,
  });
  // The music's moment: a menu over the fight (silent), a boss fight on (its room sealed, or his bar up), how the bout or the stage ended (for the man
  // played: watching, no fanfare). A stage's outcome is one occurrence each (`outcomeAt`): each death in a run has its own.
  const winner = state.finishedAt !== null && state.game !== 'home' ? world.verdict?.winner ?? null : null;
  const kept = audioState.outcome?.world === world && realSeconds() - audioState.outcome.at < 15 ? audioState.outcome : null;
  const musicScene = (state.scenario === CUSTOM_BATTLE.key ? levelNow()?.scene : state.scenario) ?? (stage ? stage.def.id ?? scene.place : scene.place);
  Object.assign(audioInfo.music, {
    menu: Boolean(document.body.dataset.overlay),
    game: state.game,
    boss: Boolean(stage?.level && bossFightOn(world)),
    outcome: kept?.outcome ?? (winner && me ? (me.corner === winner ? 'victory' : 'defeat') : null),
    outcomeAt: kept?.at ?? null,
    scene: musicScene,
    place: musicPlaceNow(world, musicScene),
  });
  return audioInfo;
}

// The most a frame may spend simulating (ms). A big battle at its height
// can cost more than real time to simulate; past this budget the frame stops
// and lets the fight run a little slower than real time, rather than trying
// to catch up and stalling the page (each frame longer than the last).
const SIM_BUDGET_MS = 20;

// A large battle's circle of men in full (detailload.js): a share held (boxer.detailLoad(share), for a review); null, the
// simulation's cost model chooses.
let detailPinned = null;

// Profiling (boxer.viewCosts): each man's view update timed, summed by the kind of man he is drawn as. Null: not timed.
let viewCosts = null;
const viewCostKind = (view) => (!view.baked ? 'full' : view.faced ? 'faced' : view.draw?.batched ? 'batched' : view.draw?.far ? 'far' : 'crowd');
function noteViewCost(kind, ms) {
  const entry = (viewCosts[kind] ??= { ms: 0, updates: 0 });
  entry.ms += ms;
  entry.updates += 1;
}

// Each tick's steps and ms (boxer.tickLog: the spread of the simulation's cost over frames, for the profiling tools), the last TICK_LOG_SIZE.
const TICK_LOG_SIZE = 4096;
const tickLog = [];
// Each frame's parts (boxer.frameLog, for tools/mobilebench.mjs): [time, ms since the frame before, steps, simulation ms, views ms (the
// drawing-side work on the page before the picture is submitted), render ms (the scene's own draw: the calls submitted, not the card's time),
// the page's whole work ms, the simulation's worker's ms for the steps that came back this frame (simhost.js; 0 with the bout stepped on the
// page)], the last FRAME_LOG_SIZE; `frameParts` is the frame in hand.
const FRAME_LOG_SIZE = 8192;
const frameLog = [];
const frameParts = { steps: 0, sim: 0, render: 0, worker: 0 };

function tick(seconds, { budget = SIM_BUDGET_MS } = {}) {
  // The training yard begins again when a man in it is out (between frames: never while one is drawn).
  if (state.game === 'tutorial' && yard.restart) newBout();
  // The battle tutorial begun again (a defeat, or a volley loosed too late), between frames as the yard is.
  if (battleTut.active && battleTut.restartKey) newBout();
  // A level-mode card (the opening, a note, the finale) holds the world still behind it.
  if (state.world.stage?.level && storyBusy()) {
    state.accumulator = 0;
    return;
  }
  const started = performance.now();
  let steps = 0;
  // The bout stepped by the simulation's worker (simhost.js, behind boxer.simWorker): what came back applied to the mirror
  // this world is, the frame's seconds and the step's command sent; the page's logic below reads the mirror as it reads its
  // own world.
  const host = simHostFor(state.world);
  if (host) {
    const came = drainSimHost(host);
    if (came) {
      steps = came.steps;
      host.record.world = state.world;
      host.record.remote = true;
      state.before = host.record;
      frameParts.worker += came.ms;
    }
    if (host.phase === 'running') tickSimHost(host, seconds, boutCommand(state.world));
  } else {
    state.accumulator += seconds;
    while (state.accumulator >= STEP) {
      keepBefore(state.world);
      stepBout(state.world);
      state.accumulator -= STEP;
      steps += 1;
      if (performance.now() - started > budget) {
        // Out of time: what is left is dropped, not owed to the next frame.
        state.accumulator = Math.min(state.accumulator, STEP * 0.999);
        break;
      }
    }
  }
  // (Over real time between frames, not the world's: a battle that cannot keep up runs slower than real time.)
  const now = performance.now();
  tickLog.push([now, steps, now - started]);
  frameParts.steps += steps;
  frameParts.sim += now - started;
  if (tickLog.length > TICK_LOG_SIZE) tickLog.shift();
  consumeEvents();
  keepHandOff(state.world);
  if (state.world.stage?.level) drainLevel();
  keepConclude(state.world);
  // Last Stand Squad ends when the hero falls or the squad is down (lastgate.js), not as a battle does.
  if (state.world.lastGate) return lastGateFrame(state.world);
  // Story mode watches its own battle (src/story/storyview.js: his place, its end, a scene) and has no banner.
  if (state.game === 'story') return story.tick(state.world);
  // The intro has one side only, and the tutorial's partner is there to be struck: no bout to win.
  if (state.game === 'intro' || state.game === 'tutorial') return;
  // The battle tutorial decides its own end (its run: the charge done, or a defeat begun again), with no banner over it.
  if (battleTut.active) return;
  // A stage has no banner (levelmode bannerWinner is none there). A duel or a small fight ends with its last man;
  // a battle is decided before that, when a side's fighting strength has gone, or at its time limit (battleend.js).
  // (A bout in the worker is judged there, after its steps, as here: the verdict comes back with the world's discrete changes.)
  const verdict = state.world.stage ? null : host ? state.world.verdict ?? null : judgeBattle(state.world);
  // Behind the menus, one fight follows another.
  if (state.game === 'home' && state.finishedAt !== null && state.world.time > state.finishedAt + 3) state.next.run();
  if (verdict && state.finishedAt === null && !momentPlaying(state.drama, realSeconds())) {
    state.finishedAt = state.world.time;
    $('#banner').hidden = state.game === 'home';
    // A battle (more than one man on a side) ends on its summary, and goes on under it: decided is not over (the
    // player keeps his man, the winners chase; nothing stops: the world runs on, as it does after any bout).
    const battle = ['red', 'blue'].some((corner) => state.world.fighters.filter((fighter) => fighter.corner === corner).length > 1);
    if (battle) return showSummary(state.world, verdict);
    const winner = verdict.winner;
    const team = state.world.fighters.filter((fighter) => fighter.corner === winner);
    // How it ended: the last fighter out on the losing side says.
    const ends = ['severed', 'killed', 'bledOut', 'drowned', 'knockout', 'stopped', 'pinned'];
    const ending = [...state.world.events].reverse().find((event) => ends.includes(event.kind) && state.world.fighters[event.fighter]?.corner !== winner);
    hideSummary();
    bannerRedraw = () => {
      const name = team.length > 1 ? t(winner === 'red' ? 'fight.redTeam' : 'fight.blueTeam') : tname(team[0].body.inputs.name);
      $('#banner-text').textContent = t('fight.wins', { how: t(`fight.end.${ending?.kind ?? 'knockout'}`), name });
    };
    bannerRedraw();
  }
}

// A battle's defeat called but not yet its verdict (battleend.js verdictPending: it runs on, for a rally, `confirmFor` s):
// the footer's Conclude battle makes it the verdict now (sim.js 'conclude'), and the summary follows as for any verdict.
// Gone again if the beaten side rallies, or once the verdict is in.
function keepConclude(world) {
  const button = $('#conclude');
  // (Not behind the menus, nor in the modes that end their own way: story, Last Stand Squad, the tutorials, a stage.)
  const own = world.lastGate || world.stage || battleTut.active || ['home', 'story', 'intro', 'tutorial'].includes(state.game);
  const show = Boolean(world.verdictPending && !world.verdict) && !own && state.finishedAt === null;
  if (button.hidden === show) button.hidden = !show;
}
$('#conclude').addEventListener('click', () => {
  if (!state.world?.verdictPending || state.world.verdict) return;
  act({ kind: 'conclude' });
  $('#conclude').hidden = true;
});

// ---- Battle Mode: the man played falls, and wakes as another (the user's call, 2026-11-28) -------------------------------
// His death is seen for `faint` s with no input, the picture closing in as in a faint (the overdraft's .fade, eased to
// black); then he is the nearest man of his side still on his feet (battlegeneral.js handOffTarget), an ordinary soldier,
// not one the player chose, with no orders (his bar greyed: fightui/command.js), the picture coming back over `wake` s.
// Each later death the same. The general's fall itself, the demotion and the AI successor, are the world's (ai.js
// keepGenerals); here is only who the page plays, which reaches the world as the step's command (boutCommand), recorded.
// With nobody left to wake as, the fight is over for him: the battle ends its own way, the camera where he lies.
const HAND_OFF = { faint: 5, wake: 0.6 };

/** Once a tick, between steps: the man played fallen starts his faint; the faint over, he wakes as the next man. */
function keepHandOff(world) {
  if (!world.battleMode || state.mode !== 'play') return;
  const me = player();
  if (!me) return;
  state.played.add(me.id);
  const handOff = state.handOff;
  // (A fall before any hand-off, or of the man woken as last time.)
  if (!handOff || (handOff.woke !== null && handOff.to === me.id)) {
    if (me.state !== 'out' && !me.fled) return;
    state.handOff = { at: realSeconds(), to: null, woke: null, from: handOffFade() };
    // No input while he dies: the controls away, the keys (and the run held on Shift) and orders let go.
    fightKeys.clear();
    walkHeld.clear();
    state.walkRunning = false;
    state.orders = newOrders();
    fightControls.setActive(false);
    return;
  }
  if (handOff.woke !== null || realSeconds() - handOff.at < HAND_OFF.faint) return;
  handOff.woke = realSeconds();
  const next = handOffTarget(world, me);
  if (!next) return;
  handOff.to = next.id;
  state.lead[state.playSide] = world.fighters.filter((fighter) => fighter.corner === state.playSide).indexOf(next);
  state.orders = newOrders();
  followCam.reset();
  fightControls.setActive(true);
  // In a crowd he was drawn as one of it: now the man played, he is drawn in full.
  if (state.viewLeads && !state.viewLeads.has(next.id)) {
    state.viewLeads.add(next.id);
    rebuildFighterView(next.id);
  }
}

/** The men played as the bout was set up, back in `lead` (Restart, Retry: keepHandOff may have moved the player's side on). */
function leadAsBegun() {
  if (state.boutLead) state.lead = { ...state.boutLead };
}

/** Whether the player's input is off for a death: while he dies, and for good once there is nobody left to wake as. */
function handOffHolds() {
  return Boolean(state.handOff) && (state.handOff.woke === null || state.handOff.to === null);
}

/** The faint's share of the fade (0 clear to 1 dark): eased in over `faint` s (from where it stood), back out over `wake` s once he wakes. */
function handOffFade() {
  const handOff = state.handOff;
  if (!handOff || state.mode !== 'play') return 0;
  if (handOff.woke === null) {
    const share = Math.min(1, (realSeconds() - handOff.at) / HAND_OFF.faint);
    const from = handOff.from ?? 0;
    return from + (1 - from) * share * share * (3 - 2 * share);
  }
  return Math.max(0, 1 - (realSeconds() - handOff.woke) / HAND_OFF.wake);
}

// ---- The end of a battle: what it came to --------------------------------------------------------
// The banner's words, drawn again in the language in force on a switch (src/i18n.js): the duel's line or the battle's summary.
let bannerRedraw = null;
// When a battle is decided (battleend.js: a side's fighting strength gone, or
// the time limit), the banner becomes a short account of it: which side won,
// by its own name, and a line a side of what it lost, in a slim card at the
// top of the screen, clear of the field: the battle goes on under it, and the
// player may fight on, chase the runners or walk the field. A tap opens the
// rest: how the other side lost, the battle's name and length, and for each
// side its men, killed, wounded, taken, crawled away, fled, rallied and still
// standing (battletally.js: the same count the level tool makes; as it stood
// when the battle was decided). Only the rows some side has any of are shown.
// It comes up a moment after the decision (boxer.css: the last blow is seen first).

/** A side's name: its armies' (ARMIES labels, without a muster's year: "The French"), else Red or Blue team. */
function sideName(corner) {
  const own = levelNow()?.sideNames?.[corner];
  // (A side of several factions, a custom battle's allies: each named, joined as the language joins them.)
  if (own) return String(own).split(SEP).map(tname).join(getLang() === 'zh' ? '与' : ' & ');
  const armies = (state.scenario && SCENARIOS[state.scenario]?.armies?.[corner]) || [];
  const name = armies.map((key) => tname(ARMIES[key]?.label?.replace(/, \d{3,4}$/, ''))).filter(Boolean).join(getLang() === 'zh' ? '与' : ' & ');
  return name || t(corner === 'red' ? 'fight.redTeam' : 'fight.blueTeam');
}

/**
 * The corner the player fights for in Battle Mode (his side: ours drawn blue, theirs red, emblems.js sideHue), or null in a
 * battle only watched (each side its own corner's colour).
 */
const usCorner = () => (state.mode === 'play' && state.world?.battleMode ? state.playSide : null);

// Each battle's sides' factions (for their emblems): the custom battle's own, else the faction most of a side's men are of.
const sideFactionsOf = new WeakMap();
function battleFactions(world) {
  if (!world?.battleMode) return null;
  let factions = sideFactionsOf.get(world);
  if (!factions) {
    const level = levelNow();
    factions = Object.fromEntries(['red', 'blue'].map((corner) => [corner, level?.factions?.[corner] ?? sideFactionOf(world.fighters.filter((fighter) => fighter.corner === corner).map((fighter) => fighter.body.inputs))]));
    sideFactionsOf.set(world, factions);
  }
  return factions;
}

/** An element with a class and its text (or children). */
function summaryEl(tag, className, content = '') {
  const el = document.createElement(tag);
  if (className) el.className = className;
  if (typeof content === 'string') el.textContent = content;
  else el.append(...content);
  return el;
}

/**
 * The banner as a battle's summary, at the moment it was decided (the tally is
 * of that moment; the battle goes on under it): the headline and one line a
 * side (killed, wounded, taken, fled), small at the top of the screen; a tap opens how
 * it went, each side's whole tally and a fact or two. A draw at the time limit
 * (verdict.winner null): neither side holds the field.
 */
function showSummary(world, verdict) {
  // (Drawn again, in the language in force, on a switch: src/i18n.js; open or folded as it was.)
  bannerRedraw = () => {
    const open = $('#banner').classList.contains('expanded');
    showSummary(world, verdict);
    $('#banner').classList.toggle('expanded', open);
  };
  const winner = verdict.winner;
  const loser = winner === 'red' ? 'blue' : winner === 'blue' ? 'red' : null;
  const tally = battleTally(world);
  const names = { red: sideName('red'), blue: sideName('blue') };
  const title = state.scenario ? tname(levelNow()?.title) : null;
  $('#banner-eyebrow').textContent = [title, clock(world.time), verdict.how === 'time' ? t('fight.timeUp') : null].filter(Boolean).join(SEP);
  $('#banner-eyebrow').hidden = false;
  // Each side in its colour: ours blue and theirs red with a side played, each its corner's when only watched (emblems.js).
  const us = usCorner();
  const hue = (corner) => sideHue(corner, us);
  if (winner) $('#banner-text').replaceChildren(summaryEl('span', `summary-winner ${hue(winner)}`, names[winner]), t('fight.holdField'));
  else $('#banner-text').replaceChildren(t('fight.drawnField'));
  const won = (corner) => (corner === winner ? ' won' : '');
  // The brief: a line a side, one figure: the men lost (all no longer standing; nothing lost, "unbroken"). How they were
  // lost (killed, wounded, taken, fled) is the drill-down's, the full tally below.
  const brief = summaryEl('div', 'summary-brief', ['red', 'blue'].map((corner) => {
    const lost = tally[corner].lost;
    return summaryEl('div', 'brief-side', [
      summaryEl('span', `brief-name ${hue(corner)}${won(corner)}`, names[corner]),
      summaryEl('span', 'brief-figures', lost > 0 ? `${lost} ${t('fight.brief.lost')}` : t('fight.brief.unbroken')),
    ]);
  }));
  // The tally: each side's figures either side of the labels down the middle, the winner's column the brighter, a nought faint.
  const cells = [summaryEl('span', `tally-side ${hue('red')}${won('red')}`, names.red), summaryEl('span', 'tally-label', ''), summaryEl('span', `tally-side ${hue('blue')}${won('blue')}`, names.blue)];
  const figure = (corner, field) => summaryEl('b', `tally-figure ${hue(corner)}${won(corner)}${tally[corner][field] ? '' : ' nil'}`, String(tally[corner][field]));
  for (const [field, label] of tallyRows(tally)) cells.push(figure('red', field), summaryEl('span', 'tally-label', label), figure('blue', field));
  const verdictLine = loser
    ? summaryEl('div', 'summary-verdict', [summaryEl('span', hue(loser), names[loser]), ` ${howBeaten(tally[loser])}`])
    : summaryEl('div', 'summary-verdict', t('fight.neitherBroke'));
  const full = [verdictLine, summaryEl('div', 'tally', cells)];
  const facts = notableFacts(world);
  if (facts.length) {
    full.push(summaryEl('div', 'summary-facts', facts.map((fact) => summaryEl('span', 'summary-fact', fact.who
      ? [summaryEl('span', 'fact-label', fact.label), summaryEl('b', hue(fact.who.corner), tname(fact.name)), summaryEl('b', '', String(fact.count))]
      : [summaryEl('span', 'fact-label', fact.label), summaryEl('b', '', String(fact.count))]))));
  }
  $('#battle-summary').replaceChildren(brief, summaryEl('div', 'summary-full', full));
  $('#summary-emblems')?.remove();
  $('#banner-text').before(summaryEmblems(world, winner, hue));
  $('#battle-summary').hidden = false;
  $('#banner').classList.add('summary-mode');
  $('#banner').classList.remove('expanded');
}

/**
 * Both sides' emblems over the headline, each ringed in its side's colour (ours blue, theirs red): the winner's large, in a
 * gilt glow between laurels; the loser's small and dimmed; a draw, both alike. In the order of the tally's columns.
 */
function summaryEmblems(world, winner, hue) {
  const factions = battleFactions(world) ?? {};
  const row = summaryEl('div', 'summary-emblems');
  row.id = 'summary-emblems';
  for (const corner of ['red', 'blue']) {
    const fate = winner === corner ? 'won' : winner ? 'lost' : '';
    const emblem = factionEmblem(factions[corner], { ring: hue(corner), className: fate });
    if (!emblem) continue;
    row.append(fate === 'won' ? summaryEl('span', 'laurel', [emblem]) : emblem);
  }
  return row;
}

/** The banner back to a plain one (a duel's). */
function hideSummary() {
  $('#summary-emblems')?.remove();
  if (!$('#banner-eyebrow').hidden) bannerRedraw = null;
  $('#banner').classList.remove('summary-mode', 'expanded');
  $('#banner-eyebrow').hidden = true;
  $('#battle-summary').hidden = true;
}

// ---- Level mode: what the player's systems tell the screen ---------------------------------------

/** A fighter's model built again (his body was made over: an outfit changed, a helm off, a man revived). */
const nearFaceForward = new THREE.Vector3();

/**
 * The crowd men near the camera given faces (nearfaces.js; render.js faceCrowdMan: a photo head on the crowd's body, which
 * takes the battle's expressions), one change a frame: the nearest crowd man in front of the camera within
 * NEAR_FACES.promote given his, the furthest past NEAR_FACES.demote given back to the crowd. Not while an army is still
 * being built, nor in a duel (everyone is drawn in full already).
 */
function keepNearFaces() {
  if (!state.crowded || state.viewQueue?.length || !state.nearFaces) return;
  // (Once an army: the face's programs built while it musters. render.js warmCrowdFaces.)
  if (!state.nearFaces.warmed) {
    state.nearFaces.warmed = true;
    if (NEAR_FACES.on) warmCrowdFaces(scene, state.views);
  }
  const eye = scene.camera.position;
  scene.camera.getWorldDirection(nearFaceForward);
  const near = state.nearFaces.near;
  // (Each man's entry reused frame to frame: nothing made per man per frame.)
  nearMen.length = 0;
  for (const view of state.views) {
    const fighter = view.fighter;
    nearViews[fighter.id] = view;
    // (Built again since, as a helmet's loss or a hand-off does: the face went with the old model.)
    if (near.has(fighter.id) && !view.faced) near.delete(fighter.id);
    drawnNow.particle(fighter.id, P.head, readAt);
    const dx = readAt[0] - eye.x;
    const dy = readAt[1] - eye.y;
    const dz = readAt[2] - eye.z;
    const distance = Math.hypot(dx, dy, dz);
    const man = (nearPool[nearMen.length] ??= { id: 0, distance: 0, ahead: 0, crowd: false, gone: false });
    man.id = fighter.id;
    man.distance = distance;
    man.ahead = distance > 1e-6 ? (dx * nearFaceForward.x + dy * nearFaceForward.y + dz * nearFaceForward.z) / distance : 1;
    man.crowd = Boolean(view.baked) && !view.faceless;
    man.gone = Boolean(fighter.dormant) || Boolean(view.headDetached) || (Boolean(view.culled) && !view.faced);
    nearMen.push(man);
  }
  // (The tier's cap and build rate: viewbudget.js VIEW_BUDGET faces.)
  const change = nearFaceStep(state.nearFaces, nearMen, realSeconds(), nearFacesConfig(viewTier()));
  if (change.demote !== null && nearViews[change.demote]) unfaceCrowdMan(scene, nearViews[change.demote]);
  // (A man who turns out to have no face to give, a closed helm, is marked so and not asked again.)
  if (change.promote !== null && !faceCrowdMan(scene, nearViews[change.promote], state.world.time)) near.delete(change.promote);
}
const nearMen = [];
const nearPool = [];
const nearViews = [];

function rebuildFighterView(id) {
  const fighter = state.world.fighters[id];
  const at = state.views.findIndex((view) => view.fighter.id === id);
  if (!fighter || at < 0) return;
  disposeFighterView(scene, state.views[at]);
  state.views[at] = state.buildView(fighter);
  if (fighter.dormant) {
    state.views[at].group.visible = false;
    state.views[at].stale = true;
  }
}

/** The level's messages since the last step: toasts, a note to read, the death, the second phase. */
function drainLevel() {
  const world = state.world;
  // (A story interlude on this stage: the other one heard going in the dark, story/interlude.js.)
  interlude.frame(world);
  for (const id of drainRebuilds(world)) rebuildFighterView(id);
  for (const message of drainUi(world)) {
    // (The music's moments: audioScene.)
    if (message.type === 'death') audioOutcome(world, 'defeat');
    else if (message.type === 'ending') audioOutcome(world, 'victory');
    if (message.type === 'toast') levelHud.toast(message.text);
    else if (message.type === 'note') showNote(NOTES[message.key] ?? { title: t('fight.aNote'), body: String(message.key) });
    else if (message.type === 'death') showDeath(() => {
      // Behind the dark: wake at the last rest (unless the bout has been left or begun again).
      if (state.world !== world) return;
      act({ kind: 'respawn' });
      for (const id of drainRebuilds(world)) rebuildFighterView(id);
      state.orders = newOrders();
      fightControls.reset();
      followCam.reset();
    }, interlude.deathText(world));
    else if (message.type === 'phase2') levelHud.toast(t('fight.helmOff'));
    else if (message.type === 'bossDown') cutsceneDirector.start(world);
    else if (message.type === 'line') twistDirector.say(world, message.text);
    // (Out of the chute 19 m down: the camera does not swoop after him, it is there.)
    else if (message.type === 'landed') followCam.reset();
    else if (message.type === 'ending') beginEnding(world);
    // (A stage's way out reached: the story interlude's ending, story/interlude.js.)
    else if (message.type === 'goal') interlude.goal(world);
    else if (message.type === 'rested') {
      // From now on the footer's Restart goes back to this rest, not the start.
      labelKeyed($('#restart'), 'fight.lastRest', 'fight.lastRestTitle');
    }
  }
}

// ---- Drawing between steps ---------------------------------------------------
// The world moves in fixed 1/60 s steps. In slow motion a step comes only
// every few frames, so drawing the latest step shows a body that jumps and
// then stands still. Drawing instead the share of the way from the step
// before to the latest that the clock has reached keeps every frame moving.
// Only the picture is blended; the simulation is untouched, so a bout plays
// out the same whether it is watched slowed or not.

/**
 * The world as its next step finds it, kept in the drawn record's `before` (drawnrecord.js: typed arrays reused step to step,
 * where a snapshot of objects was made each step), for drawing to blend from: the record made again for a new world, or one
 * whose loose lists (debris, arrows) outgrew it.
 */
function keepBefore(world) {
  if (state.before?.world !== world || !drawnFits(state.before, world)) {
    state.before = createDrawnRecord(world);
    state.before.world = world;
  }
  fillDrawn(state.before, 'before', world);
}

/** A unit vector between two, `share` of the way, written into `out` (blend then unit, with no arrays made). */
function unitBlend(from, to, share, out) {
  const x = from[0] + (to[0] - from[0]) * share;
  const y = from[1] + (to[1] - from[1]) * share;
  const z = from[2] + (to[2] - from[2]) * share;
  const length = Math.hypot(x, y, z) || 1;
  out[0] = x / length;
  out[1] = y / length;
  out[2] = z / length;
  return out;
}
const smoothProxyKept = [];

// What drawing reads of the men where the clock is (drawnrecord.js drawnReader), for the views moved off the fighters' own fields:
// set each drawing over the record's `before` and the world drawn (the page's own, or the worker's mirror), at the share of the
// last step the clock has gone.
const drawnNow = drawnReader();
const readAt = [0, 0, 0];

// Third person (followcam.js): over his shoulder from behind, or locked on,
// on both men; following a smoothed anchor with critically damped springs.
// The player's drag of the view (touch.js: anywhere off the stick, or the right
// button) is kept a while, then eased back.

/** The follow camera's last answer (followcam.js update). */
let followView = null;
/** The share of the arm's length the walls left it last frame (camerarig.js): the follow camera comes in behind him when it is hemmed in. */
function armRoom() {
  const last = cameraRig.stats().last;
  return last ? last.distance / Math.max(1e-6, last.distance + last.pulled) : 1;
}

/** The man the player has locked on, in play mode. */
const lockedTarget = () => (state.mode === 'play' && state.orders.lock !== null ? state.world.fighters[state.orders.lock] ?? null : null);

/** The follow camera, this frame: behind the man played, or on him and the man he is locked on. */
function followCamera(fighter, dt) {
  const orbit = scene.orbit;
  // (Kept for the arm: the man's chest it is kept clear from, and how he moves.)
  const locked = lockedTarget();
  const view = (followView = followCam.update({
    // (In a jump's gather and flight the view keeps the height he jumped from: the hop is seen, not followed.)
    me: fighter.jump && fighter.jump.phase !== 'land' ? [fighter.x[P.pelvis * 3], fighter.jump.from, fighter.x[P.pelvis * 3 + 2]] : point(fighter.x, P.pelvis),
    facing: fighter.yaw,
    down: fighter.state !== 'up',
    foe: locked ? point(locked.x, P.pelvis) : null,
    running: Boolean(fighter.runMode),
    speed: Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]),
    velocity: [fighter.rootVelocity[0], 0, fighter.rootVelocity[1]],
    room: armRoom(),
    moving: Boolean(fighter.walking || ((state.orders.stick || state.orders.keyStick) && state.orders.lock === null)),
    // (Where the stick or the keys ask him to go: the view looks ahead into it.)
    intent: (state.orders.stick ?? state.orders.keyStick)?.dir ?? null,
    aspect: scene.camera.aspect,
    from: { yaw: orbit.yaw, pitch: orbit.pitch, distance: orbit.distance, target: [orbit.target.x, orbit.target.y, orbit.target.z] },
  }, realSeconds(), dt));
  Object.assign(orbit, { yaw: view.yaw, pitch: view.pitch, distance: view.distance });
  orbit.target.set(...view.target);
  // The battle tutorial stopped on a mistake: the camera up over its guide, so the ring or the road is seen whole (drawBattleGuide).
  const overview = battleTut.active && state.paused ? battleTut.overview : null;
  if (overview) {
    Object.assign(orbit, { yaw: overview.yaw ?? orbit.yaw, pitch: overview.pitch, distance: overview.distance });
    orbit.target.set(...overview.target);
  }
  if (endingCam) endingCamera(dt);
  cutsceneDirector.steer(dt);
  if (state.world.stage?.level) twistDirector.steer(state.world);
  if (state.game === 'story') story.steer(dt);
}

/** The men as the watching camera sees them: where each stands, how high his neck is, whether he is still in the fight (not out, fled or dormant), and whether he is left lying. */
function watchMen(world) {
  // (Where each is read from the drawn record where the clock is, drawnNow.)
  return world.fighters.map((fighter) => ({
    id: fighter.id,
    x: drawnNow.particle(fighter.id, P.pelvis, readAt)[0],
    y: drawnNow.particle(fighter.id, P.neck, readAt)[1],
    z: drawnNow.particle(fighter.id, P.pelvis, readAt)[2],
    up: fighter.state === 'up',
    in: fighter.state !== 'out' && !fighter.fled && !fighter.dormant,
    gone: fighter.state === 'out' && (fighter.outFor ?? 0) > WORLD.goneSeconds,
  }));
}

/**
 * The camera when watching. Auto (watchcam.js stepAuto): springs on the men still fighting, their middle and the room they
 * take (a pair held at the zoom it opened on unless it needs more, a crowd drawn back to fit, up to the level's furthest).
 * Free (the viewer zoomed or tapped a man): it stays where he put it and follows the man he tapped, or the men near where it
 * looks (watchcam.js).
 */
function watchCamera(world, middle, dt) {
  const orbit = scene.orbit;
  const men = watchMen(world);
  if (watchCam.mode === 'free') {
    const spread = Math.max(0, ...world.fighters.map((fighter) => Math.hypot(drawnNow.particle(fighter.id, P.pelvis, readAt)[0] - middle[0], readAt[2] - middle[2])));
    watchCam.spread = spread;
    stepFree(watchCam, orbit, men, dt);
    const { min, max } = zoomLimits(spread);
    orbit.distance = Math.max(min, Math.min(max, orbit.distance));
    return;
  }
  const pair = world.fighters.length <= 2 && !world.horses?.length;
  stepAuto(watchCam, orbit, men, dt, { pair, furthest: levelNow()?.camera?.maxDistance ?? Infinity, lens: { fov: scene.camera.fov, aspect: scene.camera.aspect } });
}

// The camera's small bar: what the camera is doing, and 'Frame all' to go back to the whole field.
const cameraBar = $('#camera-bar');
let cameraNote = '';
function showCameraBar(watching) {
  const show = watching && state.mode !== 'play' && !state.viewQueue?.length && $('#builder').hidden && ['sandbox', 'versus', 'level'].includes(state.game);
  cameraBar.hidden = !show;
  if (!show) return;
  const free = watchCam.mode === 'free';
  const man = free && watchCam.focus !== null ? state.world.fighters[watchCam.focus] : null;
  const note = man ? t('fight.following', { name: shortName(man.body.inputs.name) }) : free ? t('fight.zoomed') : t('fight.autoCamera');
  if (note === cameraNote) return;
  cameraNote = note;
  cameraBar.dataset.mode = free ? 'free' : 'auto';
  $('#camera-note').textContent = note;
  $('#frame-all').hidden = !free;
}

/**
 * A proxy (physics.js poseProxy: a far man of a big battle, posed without dynamics every WORLD.tiers.proxyEvery steps, a ghost `ghostEvery`) drawn
 * the share of the way from the pose he left to the one he was given that the clock has gone since (`since`: the share of a
 * step past the last), a beat behind: posed only every other step, drawn so he stood still on the steps between and moved
 * in jerks. Only the picture: the pose is put back after drawing. Its cost: a lerp of his points (~60 numbers) each frame.
 */
function smoothProxies(world, since) {
  if (!world) return () => {};
  // (Each proxy's own place kept in a reused buffer: smoothProxyKept, as blendWorld's.)
  let kept = 0;
  for (const fighter of world.fighters) {
    if (fighter.detail !== 'proxy' || fighter.dormant || fighter.mount || !fighter.proxyFrom) continue;
    // (Each posed as often as his own beat: physics.js proxyEveryOf.)
    const every = fighter.proxyEvery ?? WORLD.tiers.proxyEvery;
    if (every <= 1) continue;
    const beats = world.steps - fighter.proxyAt;
    if (beats < 0 || beats >= every) continue;
    const share = Math.min(1, (beats + since) / every);
    if (share >= 1) continue;
    const entry = (smoothProxyKept[kept] ??= { fighter: null, now: null, dirs: [null, null], blends: [[0, 0, 0], [0, 0, 0]] });
    kept += 1;
    if (entry.now?.length !== fighter.x.length) entry.now = new fighter.x.constructor(fighter.x.length);
    const now = entry.now;
    now.set(fighter.x);
    entry.fighter = fighter;
    entry.dirs[0] = fighter.weapon?.dir;
    entry.dirs[1] = fighter.offWeapon?.dir;
    const from = fighter.proxyFrom;
    for (let at = 0; at < now.length; at += 1) fighter.x[at] = from[at] + (now[at] - from[at]) * share;
    for (let which = 0; which < 2; which += 1) {
      const weapon = which ? fighter.offWeapon : fighter.weapon;
      const then = fighter.proxyDirs?.[which];
      if (weapon?.dir && then) weapon.dir = unitBlend(then, weapon.dir, share, entry.blends[which]);
    }
  }
  return () => {
    for (let index = 0; index < kept; index += 1) {
      const { fighter, now, dirs } = smoothProxyKept[index];
      fighter.x.set(now);
      if (fighter.weapon && dirs[0]) fighter.weapon.dir = dirs[0];
      if (fighter.offWeapon && dirs[1]) fighter.offWeapon.dir = dirs[1];
    }
  };
}

function draw(dt, { render: drawIt = true } = {}) {
  const since = drawnShare();
  const record = state.before?.world === state.world && drawnFits(state.before, state.world) ? state.before : null;
  // (The record's `now`: the world as it stands, before the blend moves it, for the views that read the record; the worker's
  // record has its own, which the mirror already holds.)
  if (record && !record.remote) fillDrawn(record, 'now', state.world);
  const restore = blendDrawn(record, state.world, since);
  drawnNow.set(record, since, state.world);
  // (The shutter's time is the real frame's, a hit-stop's slowed fight or not: what moved on the screen in it is streaked.)
  scene.motion.dt = dt;
  scene.motion.held = Boolean(state.captureHeld);
  scene.motion.tier = state.world?.stage ? resolution.tier ?? 'high' : pictureTier();
  const restoreProxies = smoothProxies(state.world, since);
  try {
    drawWorld(dt, drawIt);
  } finally {
    restoreProxies();
    restore();
  }
}

/** The share of the last step the clock has gone (1 paused): the page's own accumulator, or what the worker's last tick left. */
function drawnShare() {
  if (state.paused) return 1;
  const host = simHostFor(state.world);
  return host ? host.since : state.accumulator / STEP;
}

// The view budget's frame count (viewbudget.js poseDue: each man's beat), and what it reuses each frame.
let viewFrame = 0;
const viewBudgetSize = new THREE.Vector2();
const viewById = [];
const softMen = [];
const softPool = [];
const hangPool = [];

/**
 * Whether a man is posed this frame (viewbudget.js): every frame if he is the man played, one of those always drawn in full
 * (`safe`), given a face, shown in another layer, cut in two, or back from off screen (`stale`); else on his beat for his size on
 * the screen (`px`, CSS px), no more often than every VIEW_BUDGET fallenEvery frames lying on the ground, and a crowd man the
 * simulation poses as a proxy every other frame at most (his particles move only on his own beat: physics.js proxyEveryOf).
 */
function poseNowFor(view, budget, px, safe) {
  const fighter = view.fighter;
  const proxy = view.baked && fighter.detail === 'proxy';
  if (!viewBudgetSwitch.on) {
    // (As before the budget: a proxy every other frame, everyone else every frame.)
    if (!proxy || view.stale) return true;
    view.restFrame = !view.restFrame;
    return !view.restFrame;
  }
  if (view.stale || view.faced || fighter.player || safe.has(fighter.id) || view.layer !== 'skin' || view.trunkSplit) return true;
  let every = poseEvery(budget, px);
  if (every > 1 && fighter.state !== 'up') every = Math.max(every, budget.fallenEvery);
  if (proxy) every = Math.max(every, 2);
  return poseDue(every, viewFrame, fighter.id);
}

/** Whether a man's head is tall enough on the screen for his expression to be seen (VIEW_BUDGET expressionPx). */
function expressionSeen(fighter, budget, pixels, eye) {
  if (!viewBudgetSwitch.on) return true;
  drawnNow.particle(fighter.id, P.head, readAt);
  const distance = Math.hypot(readAt[0] - eye.x, readAt[1] - eye.y, readAt[2] - eye.z);
  return screenPx(pixels, fighter.body.lengths.headRadius * 2, distance) >= budget.expressionPx;
}

/**
 * The horses, each on its rider's beat (posed the frame he is, resting when he rests or is off screen); a horse without a
 * rider by its own size on the screen. Its mane, tail, skirts, stirrups and reins swung only on the VIEW_BUDGET horseHang
 * nearest horses tall enough on the screen (`settled` on the rest).
 */
/**
 * The men and horses whose own motion the camera's shutter draws (motionblurview.js): the nearest drawn in full, as many of
 * each as the level says (MOTION_BLUR movers); every other thing is streaked by the camera's motion alone. The weapons of a
 * man whose blades trail are not among them: that streak is the trail's (combatfx.js), and a blade streaked twice would smear.
 */
const moverPool = [];
function pickMovers(eye) {
  const most = MOTION_BLUR.levels[scene.motion.level]?.movers ?? 0;
  const movers = (scene.motion.movers ??= []);
  const skip = (scene.motion.moverSkip ??= new Set());
  movers.length = 0;
  skip.clear();
  if (!most || !(scene.motion.live || scene.motion.hooks)) return;
  const nearest = (views, place) => {
    moverPool.length = 0;
    for (const view of views) {
      if (view.disposed || !view.group?.visible) continue;
      const at = place(view);
      if (!at) continue;
      moverPool.push({ view, distance: Math.hypot(at[0] - eye.x, at[1] - eye.y, at[2] - eye.z) });
    }
    moverPool.sort((a, b) => a.distance - b.distance);
    for (let index = 0; index < Math.min(most, moverPool.length); index += 1) {
      const { view } = moverPool[index];
      movers.push(view.group);
      // (A man whose blades trail (combatfx.js: the man played and his man, the trails on) has his weapons drawn sharp, the
      // trail their streak; every other man's weapons streak with the shutter as his body does.)
      const trailed = hitFeel.settings.trail?.on && view.fighter && (view.fighter === trailMen[0] || view.fighter === trailMen[1]);
      const arms = trailed ? view.arms : null;
      for (const piece of [arms?.weapon, arms?.second?.weapon, arms?.pistol?.weapon]) if (piece) skip.add(piece);
    }
  };
  nearest(state.views ?? [], (view) => {
    if (view.baked && !view.faced) return null;
    drawnNow.particle(view.fighter.id, P.pelvis, readAt);
    return readAt;
  });
  nearest(state.horseViews ?? [], (view) => [view.horse.at[0], view.horse.withers ?? 1.5, view.horse.at[1]]);
}

function keepHorseViews(world, budget, pixels, eye, safe, horseDt) {
  const views = state.horseViews ?? [];
  let hung = 0;
  for (const view of views) {
    const horse = view.horse;
    view.posePending = (view.posePending ?? 0) + horseDt;
    const at = horse.at;
    const distance = Math.hypot(at[0] - eye.x, (horse.withers ?? 1.5) - eye.y, at[1] - eye.z);
    const px = screenPx(pixels, horse.withers ?? 1.5, distance);
    let due = true;
    if (viewBudgetSwitch.on && !view.robot) {
      const riderView = horse.rider !== null && horse.rider !== undefined ? viewById[horse.rider] : null;
      const mounted = riderView && riderView.fighter.mount === horse && !riderView.fighter.dormant;
      if (mounted) due = riderView.posedFrame === viewFrame;
      else due = view.stale !== false || poseDue(poseEvery(budget, px), viewFrame, horse.id ?? 0);
      if (mounted && (riderView.culled || riderView.stale)) view.stale = true;
      if (mounted && (riderView.fighter.player || safe.has(riderView.fighter.id))) due = true;
    }
    view.poseNow = due;
    if (!due) continue;
    const candidate = (hangPool[hung] ??= { view: null, distance: 0, soft: false });
    candidate.view = view;
    candidate.distance = px >= budget.horseHangPx ? distance : Infinity;
    hung += 1;
  }
  if (viewBudgetSwitch.on) {
    markNearest(hangPool, hung, budget.horseHang);
    for (let index = 0; index < hung; index += 1) hangPool[index].view.settled = !(hangPool[index].soft && hangPool[index].distance !== Infinity);
  } else for (let index = 0; index < hung; index += 1) hangPool[index].view.settled = false;
  for (const view of views) {
    if (!view.poseNow) continue;
    view.poseNow = false;
    view.stale = false;
    const costFrom = viewCosts ? performance.now() : 0;
    updateHorseView(view, world, view.posePending);
    view.posePending = 0;
    if (viewCosts) noteViewCost('horse', performance.now() - costFrom);
  }
}

/** The men a big battle always draws in full (see protectedMen): who the viewer plays, has locked on, or follows. */
function safeMen(world, followed) {
  const looked = !followed && watchCam.focus !== null ? world.fighters[watchCam.focus] : null;
  return protectedMen({ player: followed, lock: lockedTarget(), opponent: followed ? opponentFor(world, followed) : null, focus: looked, fighters: world.fighters });
}

function drawWorld(dt, drawIt = true) {
  const world = state.world;
  // The moment on screen: between the last two steps, as the bodies are drawn.
  const drawnTime = world.time - STEP + drawnShare() * STEP;
  const pelvisMid = [0, 0, 0];
  // (Read from the drawn record where the clock is, drawnNow: as the bodies are drawn.)
  for (let id = 0; id < world.fighters.length; id += 1) {
    drawnNow.particle(id, P.pelvis, readAt);
    pelvisMid[0] += readAt[0] / world.fighters.length;
    pelvisMid[2] += readAt[2] / world.fighters.length;
  }
  // A design sheet, and the intro, hold their own framing.
  const sheet = document.body.classList.contains('sheet') || state.game === 'intro';
  // Playing: the camera follows his man from behind (third person).
  const followed = state.mode === 'play' && !sheet ? player() : null;
  // Paused, the camera holds where it is (the player's own turn of the view still turns it).
  const cameraDt = state.paused ? 0 : dt;
  if (followed) followCamera(followed, cameraDt);
  else if (!sheet) watchCamera(world, pelvisMid, cameraDt);
  // (Where his man stands, for a place drawn by where the player is: places/pyongyang.js's districts, streamed.)
  scene.focusAt = followed ? [followed.root[0], 0, followed.root[1]] : null;
  // The orbit's look point is each camera's own (the follow camera's, the watching camera's springs, a design sheet's framing): placed as it is.
  // Never under the floor: the orbit rises over what it looks at instead (a drag down, a zoom out, a slope, a fall). (A stage's floors are its terrain's, which the arm below knows.)
  placeCamera(scene, null, { ground: !sheet && !world.stage, dt: cameraDt });
  // Then clear of the scenery: pulled in along its line, round a corner or up and over, never through a wall (camerarig.js), from the man played (a cutscene's or the ending's camera is looking at someone else: from what it looks at).
  // The viewer's own turn of the view only shortens. (The watching camera framing by itself is nobody's hand: the arm may take it round or over
  // what is in the way, sprung, rather than leave it a metre behind a tree trunk the line to the men runs through.)
  // (In a stage, the whole castle's walls, not only the sections awake: a section waking is no jump of the camera. Paused, the camera holds still.)
  const own = followed && !endingCam && !cutsceneDirector.active && !twistDirector.active && !story.filming;
  if (!sheet) cameraRig.update(scene, { terrain: world.stage ? cameraTerrain(world) : null, room: world.stage ? null : cameraWalls, subject: own ? followView.subject : null, free: followed ? followCam.state.wasManual : watchCam.mode === 'free', dt: cameraDt });
  // The push-in is for the camera that frames the fight: the viewer's own zoom is left where he put it.
  if (followed || sheet || watchCam.mode === 'auto') dramaCamera(scene, state.drama, world, realSeconds());
  // (A camera held for a picture: boxer.eye.)
  if (heldEye) {
    scene.camera.position.set(...heldEye.at);
    scene.camera.lookAt(...heldEye.to);
  }
  cutsceneDirector.jolt(scene.camera);
  // His charge on horseback at his man (chargefeel.js): the lens widened (before the blows' narrowing, which zooms the lens it finds) and the streaks; the lens only when it is his own camera.
  const ownLens = Boolean(followed) && !cutsceneDirector.active && !endingCam;
  chargeFeel.update(world, ownLens ? followed : null, state.orders, state.paused ? 0 : dt);
  chargeFeelView.apply(chargeFeel, state.paused ? 0 : dt, { camera: ownLens });
  // The player's blows felt (hitfeel.js): the camera's jolt along the blow, the narrowing, the dark edges, the mist.
  hitFeelView.apply(hitFeel, realSeconds(), state.paused ? 0 : dt);
  // A weapon art's push-in, tilt and shake (the camera only when it is the player's own), its gleam, trail, dust, glare and name.
  // (Its own trail only when the blades' trails are off: combatfx.js draws every fast blade's, an art's among them.)
  artDramaView.apply(artDrama, realSeconds(), state.paused ? 0 : dt, world, { camera: Boolean(followed) && !cutsceneDirector.active && !endingCam, trail: !hitFeel.settings.trail?.on });
  showCameraBar(!followed && !sheet);
  // Crowd weapons, shields and banners are drawn as instanced batches, filled as the views update.
  beginCrowdBatches(scene);
  // The armour's soft swing (horseview.js BARD_SWAY, wardrobe.js PAGODA_SWAY): always on the man played, on both men of a duel,
  // on no one else of a crowd (its cost kept to the one or two men looked at).
  const duel = world.fighters.length <= 2;
  for (const fighter of world.fighters) drawnOf(fighter).softSwing = Boolean(fighter.player) || duel;
  selectHorseDraw(scene, state.horseViews);
  // (The far horses' bodies as copies of one, on the tiers whose far men are: horseview.js batchFarHorses.)
  batchFarHorses(scene, state.horseViews, CROWD_BATCH_PAINT);
  keepNearFaces();
  const safe = safeMen(world, followed);
  selectCrowdDraw(scene, state.views, safe, world.stage ? STAGE_CROWD_VIEW : CROWD_VIEW);
  if (world.stage && stageView) {
    // (Who is not hidden by sight: levelmode/visibility.js.)
    stageView.safe = safe;
    updateStageView(stageView, world, scene.camera);
    // (The castle's shaders are built in the first frame, not as each is first wanted: levelmode/kit.js.)
    stageView.warm?.(() => render(scene));
  }
  if (world.stage) awarenessOverlay?.update(world, scene.camera);
  // Each man posed as often as his size on the screen asks (viewbudget.js), the fight's time since his last pose handed to him.
  const fightDt = dt * (state.paused ? 0 : state.speed);
  const budget = viewBudgetOf(viewTier());
  const pixels = screenScale(scene.renderer.getSize(viewBudgetSize).y, scene.camera.fov);
  const eye = scene.camera.position;
  viewFrame += 1;
  softMen.length = 0;
  for (const view of state.views) {
    viewById[view.fighter.id] = view;
    view.poseNow = false;
    view.rested = false;
    // A dormant man (his section of a stage is not active) is not drawn, and posed afresh when he wakes.
    if (view.fighter.dormant) {
      view.group.visible = false;
      view.stale = true;
      continue;
    }
    // Off screen (a crowd man the camera does not see), behind a wall of the stage from the eye, or past where the haze has taken him (a stage's
    // `drawRange`: levelmode/terrainview.js): not posed or counted, and posed afresh the frame he is back.
    if (world.stage && (stageView?.manHidden?.(view.fighter.id) || stageView?.hazed?.has(view.fighter.id))) {
      view.group.visible = false;
      view.stale = true;
      continue;
    }
    if (view.culled) {
      view.stale = true;
      continue;
    }
    view.group.visible = true;
    const fighter = view.fighter;
    drawnNow.particle(fighter.id, P.pelvis, readAt);
    const distance = Math.hypot(readAt[0] - eye.x, readAt[1] - eye.y, readAt[2] - eye.z);
    view.posePending = (view.posePending ?? 0) + fightDt;
    view.poseNow = poseNowFor(view, budget, screenPx(pixels, fighter.body.heightM ?? 1.8, distance), safe);
    view.rested = !view.poseNow;
    if (!view.poseNow) {
      // (Resting this frame: his weapon, shield and banner drawn where they were, with the body they were posed with.)
      holdFighterView(view);
      continue;
    }
    view.posedDt = view.posePending;
    view.posePending = 0;
    view.posedFrame = viewFrame;
    // A man drawn in full: his hair and cloth stepped only if he is one of the nearest (VIEW_BUDGET soft), settled otherwise.
    if (!view.baked) {
      view.settled = viewBudgetSwitch.on;
      if (viewBudgetSwitch.on) {
        const candidate = (softPool[softMen.length] ??= { view: null, distance: 0, soft: false });
        candidate.view = view;
        candidate.distance = fighter.player || safe.has(fighter.id) ? -1 : screenPx(pixels, fighter.body.heightM ?? 1.8, distance) >= budget.softPx ? distance : Infinity;
        softMen.push(candidate);
      }
    }
  }
  if (softMen.length) {
    markNearest(softMen, softMen.length, budget.soft);
    for (const { view, distance, soft } of softMen) view.settled = !(soft && distance !== Infinity);
  }
  for (const view of state.views) {
    if (!view.poseNow || view.culled || !view.group.visible) continue;
    view.poseNow = false;
    const fighter = view.fighter;
    const posedDt = view.posedDt ?? 0;
    const costFrom = viewCosts ? performance.now() : 0;
    // His face's expression (faceexpr.js), for a man near the camera whose face is drawn (not a baked crowd man, unless he has been given a face: keepNearFaces): read from what
    // he is doing, stepped at the fight's pace; null beyond, where it is not seen (nor where his head is too small on the screen for it: VIEW_BUDGET expressionPx).
    view.expression = (!view.baked || view.faced) && !view.headDetached && expressionNear(fighter, eye) && expressionSeen(fighter, budget, pixels, eye) ? stepExpression((view.expressionState ??= createExpression(fighter.id)), fighter, world, posedDt) : null;
    updateFighterView(view, posedDt, world.time);
    updateArms(scene, view, drawnTime);
    updateStumps(view);
    if (viewCosts) noteViewCost(viewCostKind(view), performance.now() - costFrom);
  }
  // The horses after their riders: a horse is posed on its rider's beat (a rider and his horse posed on different frames part by
  // the stride between them), its hanging parts swung for the nearest few (VIEW_BUDGET horseHang).
  keepHorseViews(world, budget, pixels, eye, safe, dt * (state.paused ? 0 : state.speed * fightPace()));
  // The streak behind a fast blade (combatfx.js): the man played's and his man's, or both men of a duel watched; never a crowd's.
  if (story.filming) {
    trailMen[0] = trailMen[1] = null;
    combatFx.trails(NO_MEN, drawnTime);
  } else {
    trailMen[0] = followed ?? (duel ? world.fighters[0] : null);
    trailMen[1] = followed ? lockedTarget() ?? opponentFor(world, followed) : duel ? world.fighters[1] ?? null : null;
    combatFx.trails(trailMen, drawnTime, combatFxTier());
  }
  pickMovers(eye);
  updateProps(scene, state.views, world);
  updateDebris(scene, world);
  selectLooseDraw(scene);
  // (Before the batches are ended: every arrow is a copy in its kind's batch.)
  updateArrows(scene, world, viewBudgetSwitch.on ? budget.restingArrowsEvery : 1);
  endCrowdBatches(scene);
  // The far men's batches filled from their bones, posed above (crowdbatch.js).
  fillCrowdBodies(scene, CROWD_BATCH_PAINT);
  updateNets(scene, world, dt * (state.paused ? 0 : state.speed));
  updateThrown(scene, world);
  updateArtillery(scene, world);
  blastScreen.update(state.paused ? 0 : dt);
  updateWhips(scene, world);
  updateBlood(scene, world, dt * (state.paused ? 0 : state.speed));
  updateFlames(scene, world, world.stage ? resolution.tier ?? 'high' : 'high');
  // Dust off dry sand and earth where bodies strike and drag across it (grounddust.js).
  updateGroundDust(scene, world, dt * (state.paused ? 0 : state.speed));
  updateClothWind(scene, world);
  // Sweat, rain, stood water and mud on the fighters (wetness.js, wetview.js): drawing only.
  wetUpdate(scene, world, state.views, dt * (state.paused ? 0 : state.speed));
  // The canal town's own people (townfolkview.js): about on an ordinary day, indoors or in their doorways once a fight starts.
  townfolkFrame(scene, world, dt * (state.paused ? 0 : state.speed));
  // Pyongyang's dead the night after the slaughter (slaughterview.js): baked still, shown with the night's dressing.
  slaughterFrame(scene);
  envUpdate(scene, world, state.mode === 'play' ? player() : null);
  updateShots(scene, dt * (state.paused ? 0 : state.speed));
  updateSpray(scene, dt * (state.paused ? 0 : state.speed));
  placeLockRing();
  placeChargeArrow();
  // The marks keep the fight's pace: slowed with it (a slow-motion moment, ¼×), still while it is paused.
  fightMarksClock += dt * (state.paused ? 0 : state.speed * fightPace());
  fightMarks.update(state.mode === 'play' ? world : null, fightMarksClock);
  // (Not over a story scene's figures: nobody there leads a side.)
  generalMarks.update(story.filming ? null : world, { us: usCorner(), factions: battleFactions(world) });
  // (The toggle only where the rings belong; the rings only when it is on.)
  const battleRings = ringsBelong(world, { filming: story.filming });
  ringToggle.show(battleRings);
  dockCornerButtons(document.body.classList.contains('playing') && !document.body.dataset.overlay);
  sideRings.update(world, { shown: battleRings && SIDE_RINGS.on, floor: battleRings ? ringFloor(world) : null, dt, us: usCorner() });
  // The red "!" over a man whose blow at the man played cannot be deflected (perilmark.js).
  perilMarks.update(story.filming || state.mode !== 'play' ? null : world, player(), realSeconds());
  // The red dot on the face of a man broken open by the player's big deflect: his to execute (executemark.js).
  executeMarks.update(story.filming || state.mode !== 'play' ? null : world, player(), realSeconds());
  yardKit.update(state.game === 'tutorial' ? world : null, realSeconds());
  keepBattleGuide();
  storyPlaceMark.update(world, state.game === 'story' ? story.placeMark() : null);
  // A cut-off piece's program (its man's material, unskinned) built while he is new, not on the frame of the cut (render.js warmSevered).
  warmSevered(scene, state.views);
  const submitted = performance.now();
  if (drawIt) render(scene);
  frameParts.render += performance.now() - submitted;
  updateIcons(state.drama, scene, world, canvas, realSeconds());
  renderHud();
  fightControls.update();
  levelHud.update();
  // (Paused, a death's faint waits with the fight: keepHandOff wakes him only between steps.)
  if (state.paused && state.handOff?.woke === null) state.handOff.at += dt;
  fade.update(state.mode === 'play' && state.world ? player() : null, dt, handOffFade());
  afflictionView.update(state.mode === 'play' && state.world ? player() : null, state.world?.time ?? 0);
  cutsceneDirector.frame(state.paused ? 0 : dt);
  twistDirector.frame(state.world);
  tutorial.update();
}

// The men whose blades are trailed this frame (filled again each frame: combatfx.js), and nobody.
const trailMen = [null, null];
const NO_MEN = [];

function consumeEvents() {
  const events = state.world.events;
  const feltBy = state.mode === 'play' && state.game !== 'intro' && state.eventCursor < events.length ? player()?.id ?? null : null;
  // Whose meetings of steel are drawn in full and lit (combatfx.js): the man played's and his man's.
  const fxFor = state.eventCursor < events.length ? { playerId: feltBy, opponentId: feltBy !== null ? (lockedTarget() ?? opponentFor(state.world, player()))?.id ?? null : null, tier: combatFxTier() } : null;
  while (state.eventCursor < events.length) {
    const event = events[state.eventCursor];
    state.eventCursor += 1;
    if ((event.kind === 'landed' || event.kind === 'blocked') && event.target !== 'shield') showImpact(scene, state.views, event);
    // A blow the player's man lands, takes or has blocked: felt (hitfeel.js). Only while he is played (not the fight behind the menus, the intro).
    if (feltBy !== null) hitFeelView.felt(hitFeel.hear(event, feltBy, realSeconds()));
    // Dazed or staggered by a blow, near a knockout: his ears ring and the world goes thick (audio engine `stun`), by how long it holds.
    if (feltBy !== null && event.fighter === feltBy && (event.kind === 'dazed' || event.kind === 'staggered')) {
      const most = event.kind === 'dazed' ? WORLD.daze.maxSeconds : WORLD.stagger.maxSeconds;
      audio.stun?.(0.4 + 0.6 * Math.min(1, event.seconds / most), event.seconds);
    }
    // His weapon art's start and its first contact (artdrama.js).
    if (feltBy !== null) artDramaView.felt(artDrama.hear(event, feltBy, realSeconds()), state.world);
    // A machine struck (gear.machine: a robot) does not bleed: an edge, a point, an arrow or a ball throws sparks off it instead.
    const machine = Boolean(state.world.fighters[event.defender]?.body.gear.machine);
    const wound = machine ? (view, at) => spawnSparks(view, at.point, 10) : woundBlood;
    if (event.weapon && (event.kind === 'landed' || event.kind === 'blocked') && (!machine || (event.cut ?? 0) + (event.pierce ?? 0) >= 1)) wound(scene, event);
    // The mark it leaves on him where it landed (markview.js): a wound, a bruise or a dent, a score on what stopped an edge.
    if (event.kind === 'landed' && !machine && event.point && event.target) {
      const struck = state.views.find((entry) => entry.fighter.id === event.defender);
      if (struck?.frames) markOfBlow(struck.fighter, struck.frames, event, state.world.time);
      // And the blood on the blade that drew it (weaponview.js), and thrown on the man who made the cut if it bled.
      if (event.weapon && (event.cut ?? 0) + (event.pierce ?? 0) > 4) {
        const striker = state.views.find((entry) => entry.fighter.id === event.attacker);
        if (striker) bloodyBlade(striker, event);
        if (striker?.frames && event.bleeds && (event.cut ?? 0) > 20) markSpatter(striker.fighter, striker.frames, event, state.world.time);
      }
    }
    // A missile's mark (an arrow that stuck, a ball, a fragment): a hole where it went in.
    if ((event.kind === 'arrow' || event.kind === 'shot' || event.kind === 'fragment') && !machine && !event.bounced && event.defender !== undefined && event.point && event.target) {
      const struck = state.views.find((entry) => entry.fighter.id === event.defender);
      if (struck?.frames && (event.kind === 'arrow' || (event.harm ?? 1) > 0 || (event.pierce ?? 0) > 0)) markOfBlow(struck.fighter, struck.frames, { ...event, cut: 0, pierce: Math.max(event.pierce ?? 0, event.kind === 'arrow' ? 25 : 50), bleeds: true }, state.world.time);
    }
    // A man in a powered frame (gear.assist) bleeds, and a weapon's blow on him strikes the frame's steel too: a few sparks.
    if (event.weapon && event.kind === 'landed' && state.world.fighters[event.defender]?.body.gear.assist) spawnSparks(scene, event.point, 6);
    // (A robot dog struck, robotdogs.js `machine`: sparks off its shell, not blood.)
    if (event.kind === 'horseHit' && event.cut + event.pierce > 1) (state.world.horses?.[event.horse]?.spec?.machine ? spawnSparks(scene, event.point, 10) : woundBlood(scene, event));
    // Steel on steel (combatfx.js): a clash's few dull sparks, a deflect's burst and its flash on the men (physics/deflect.js),
    // an edge turned off plate, the flash of an execution's point home; each by what met and how hard. The man played
    // deflecting: the screen's cue (deflectlook.js).
    combatFx.contact(event, state.world, fxFor);
    if (event.kind === 'deflect' && state.mode === 'play' && event.fighter === player()?.id) deflectCue($('#deflect-cue'));
    // (A gun's ball, physics/artillery.js: its own blood or grit, its flash at the muzzle with the 'cannon' event: artilleryview.js.)
    if (event.kind === 'shot') (event.gun ? artilleryHit(scene, event) : spawnShot(scene, machine ? { ...event, harm: 0 } : event));
    if (event.kind === 'cannon') artilleryFired(scene, event);
    if (event.kind === 'cannonHit') artilleryHit(scene, { ...event, target: 'works' });
    // A grenade gone off and its fragments' strikes (blastview.js); the white-out and the ringing only for the man played.
    if (event.kind === 'blast') blastEvent(scene, event, { playerId: state.mode === 'play' && state.game !== 'intro' ? player()?.id ?? null : null, screen: blastScreen, audio });
    if (event.kind === 'fragment') fragmentEvent(scene, machine ? { ...event, harm: 0, plate: true } : event);
    if (event.kind === 'arrow') (event.bounced ? spawnSparks(scene, event.point, 7) : wound(scene, event));
    if (event.kind === 'bladeBlock') (event.cut > 1 ? wound : (view, at) => spawnSparks(view, at.point, 18))(scene, event);
    // A helmet knocked off a man drawn as one of a crowd: it is baked into his body, beside the hair it hid, so his own index
    // swaps one for the other (render.js bareCrowdHead: no template baked mid-fight). updateProps throws a copy of it; a man
    // drawn in full has his own lifted off. (Built again only if his template has no second head.)
    if (event.kind === 'accessory' && event.helmet) {
      const view = state.views.find((entry) => entry.fighter.id === event.fighter);
      if (view?.baked && !bareCrowdHead(view)) rebuildFighterView(event.fighter);
    }
    if (event.kind === 'severed') {
      const view = state.views.find((entry) => entry.fighter.id === event.fighter);
      if (view) severView(scene, view, event, state.world.debris[event.debris]);
    }
    // A machine down or cut: its electrics short out, arcs and sparks for a moment (machinefx.js; graphics only).
    machineEvent(scene, event, state.world);
    const moment = momentFor(event);
    if (moment) {
      // Slow motion and the camera's push-in are for one man against
      // another; in a crowd something is always happening, and the icon says enough.
      const crowd = state.world.fighters.length > 2;
      if (!crowd || moment.always) startMoment(state.drama, moment, realSeconds());
      // (A man knocked senseless in a battle is down, not dead: battletally.js counts him wounded unless he dies.)
      addIcon(state.drama, moment, realSeconds());
    }
    logEvent(event);
  }
}

// ---- HUD and log ----------------------------------------------------------

// Battle Mode's strength bar across the top (battlebarview.js), in place of the cards' lists of men.
const battleBar = installBattleBar($('#strength'));

function renderHud() {
  const world = state.world;
  // Battle Mode: the strength bar instead of the lists of men, and only the player's own side's card, on the left whichever
  // colour he plays (boxer.css .hud.battle); the man on it the one he plays now, the GENERAL crown while he commands.
  const battle = Boolean(world?.battleMode);
  $('.hud').classList.toggle('battle', battle);
  document.body.classList.toggle('battle-bar', battle);
  // More than two men on the field: no clock (boxer.css body.crowd-fight), its room given to the order bar; a duel keeps it.
  document.body.classList.toggle('crowd-fight', (world?.fighters?.length ?? 0) > 2);
  for (const corner of ['red', 'blue']) {
    const team = (world?.fighters ?? []).filter((fighter) => fighter.corner === corner);
    if (!team.length) continue;
    const mine = battle && corner === state.playSide;
    const card = $(`#hud-${corner}`);
    card.classList.toggle('mine', mine);
    // (The enemy's card is hidden in a battle: not painted.)
    if (battle && !mine) continue;
    // The card follows the lead; a team fight lists everyone under it.
    const fighter = mine ? player() : team[0];
    const general = card.querySelector('.gen');
    const commands = mine && isCommander(world, fighter);
    if (general.hidden === commands) general.hidden = !commands;
    // (His faction's emblem in our blue ring where the crown was, emblems.js; the crown where his faction is not known.)
    const faction = commands ? battleFactions(world)?.[corner] ?? null : null;
    if (commands && general.dataset.faction !== String(faction)) {
      general.dataset.faction = String(faction);
      general.querySelector('.gen-mark').innerHTML = emblemHtml(faction, { ring: 'blue' }) || uiIconHtml('crown', 'glyph label-glyph');
    }
    // The sandbox shows each lead's fighting rating (roster.js: ∝ inferred K/D; Maximus is 100).
    const rating = state.game === 'sandbox' ? ratingOf(fighter.body.inputs) : null;
    hudText(card.querySelector('.name'), rating ? `${tname(fighter.body.inputs.name)} · ${rating}` : tname(fighter.body.inputs.name));
    paintStamina(card.querySelector('.stamina'), fighter.stamina);
    paintAfflictions(card, fighter);
    const capacity = concussionCapacity(fighter);
    card.querySelector('.brain i').style.width = `${Math.min(100, Math.round((fighter.concussion / capacity) * 100))}%`;
    // Blood lost, against what puts him down: shown once he is bleeding.
    const blood = card.querySelector('.blood');
    blood.hidden = !(fighter.bloodLost > 0);
    blood.querySelector('i').style.width = `${Math.min(100, Math.round(((fighter.bloodLost ?? 0) / collapseAt()) * 100))}%`;
    hudText(card.querySelector('.kd'), fighter.state === 'out' ? t(state.world.fighters.length > 2 ? 'fight.kd.killed' : 'fight.kd.out') : fighter.state === 'down' ? t('fight.kd.down') : fighter.panicked ? t('fight.kd.panic') : fighter.dazed > 0 ? t('fight.kd.dazed') : fighter.stagger > 0 ? t('fight.kd.reeling') : t('fight.kd.count', { n: fighter.knockdowns }));
    const nerve = fighter.aiConfidence ?? 0;
    const mood = nerve > 0.35 ? t('fight.confident') : nerve < -0.35 ? t('fight.wary') : '';
    // The sandbox reads out fear and adrenaline; everywhere else, one health bar says enough.
    const feeling = t('fight.feeling', { fear: Math.round((fighter.fear ?? 0) * 100), adrenaline: Math.round((fighter.adrenaline ?? 0) * 100) });
    hudText(card.querySelector('.speed'), `${fighter.stats.lastHandSpeed.toFixed(1)} m/s${mood}${feeling}`);
    // (The player's own man's with its ghost, how far his health is still falling: paintHealth.)
    paintHealth(card.querySelector('.health'), fighter, Boolean(fighter.player));
    // A great vessel open (a limb lost: maiming.js): the bar pulses and drains.
    card.querySelector('.health').classList.toggle('bleeding', bleedingFast(fighter));
    let roster = card.querySelector('.roster');
    if (!roster) roster = card.appendChild(Object.assign(document.createElement('div'), { className: 'roster' }));
    roster.hidden = team.length < 2 || battle;
    if (battle) continue;
    // (Parsed again only when a man's state has changed: a battle's side of 250 names was parsed every frame.)
    const html = team.map((member) => {
      const status = member.state === 'out' ? 'out' : member.state === 'up' ? 'up' : 'down';
      return `<span class="${status}">${shortName(member.body.inputs.name)}</span>`;
    }).join('');
    if (roster.drawnHtml !== html) {
      roster.innerHTML = html;
      roster.drawnHtml = html;
    }
  }
  if (battle) {
    const theirs = state.playSide === 'red' ? 'blue' : 'red';
    battleBar.update({
      counts: battleCounts(world, state.playSide, state.played),
      mineCorner: state.playSide,
      names: { mine: sideName(state.playSide), theirs: sideName(theirs) },
      playing: state.mode === 'play',
    });
  } else battleBar.hide();
  const time = state.world?.time ?? 0;
  hudText($('#clock'), `${Math.floor(time / 60)}:${String(Math.floor(time % 60)).padStart(2, '0')}`);
}

/**
 * An element's text, written only when it differs: a text written replaces the element's text node even when it is the
 * same, and every change to the page's text makes the next read of a box (or the frame's own drawing) lay the page out again.
 */
function hudText(element, text) {
  if (element.textContent !== text) element.textContent = text;
}

// A fight-log line's drawn mark (uiicons.js), by name.
const logIcon = (name) => uiIconHtml(name, 'glyph log-glyph');
// A general's mark in the log: his side's faction emblem ringed in its colour (ours blue, theirs red), else the crown.
const generalLogMark = (world, id) => {
  const corner = world.fighters[id]?.corner;
  return emblemHtml(battleFactions(world)?.[corner], { ring: sideHue(corner, usCorner()), className: 'log-emblem' }) || logIcon('crown');
};

function logEvent(event) {
  const world = state.world;
  const name = (id) => shortName(world.fighters[id].body.inputs.name);
  // Each line in either language (the Chinese beside the English: same event, same numbers); the physics' own words through
  // logWords (i18n/names-log.js).
  const zh = getLang() === 'zh';
  const L = (english, chinese) => (zh ? chinese : english);
  const fx = (list = event.effects) => list.map((effect) => logWords(effect)).join(zh ? '，' : ', ');
  const what = (words) => logWords(words);
  // A blow by its key ('gyakuKesa'): its name in Chinese; the English line keeps the key, as it always has.
  const blow = (key) => (zh && key ? logWords(moveName(key)?.name ?? key) : key);
  // A rider's horse, or a robot dog by its own name (what it carries is bolted on: robotdogs.js).
  const robot = world.horses?.[event.horse]?.spec?.robot;
  const steed = (event) => (robot && event.rider !== undefined ? `<b>${name(event.rider)}</b>` : event.rider !== undefined ? L(`<b>${name(event.rider)}</b>'s horse`, `<b>${name(event.rider)}</b>的马`) : L('a horse', '一匹马'));
  const Steed = (event) => (zh ? steed(event) : steed(event).replace(/^a /, 'A '));
  const steedGlyph = () => logIcon(robot ? 'robot' : 'horse');
  const who = (id) => `<b>${name(id)}</b>`;
  const tail = (list = event.effects) => ` · <em>${fx(list)}</em>`;
  let text;
  if (event.kind === 'stopped') text = L(`${who(event.fighter)} cannot continue`, `${who(event.fighter)} 无法再战`);
  else if (event.kind === 'knockout') text = `${logIcon('burst')} ${L(`${who(event.fighter)} is out cold`, `${who(event.fighter)} 被打昏`)}${tail()}`;
  else if (event.kind === 'broken') text = `${logIcon('snapped')} ${who(event.fighter)}${tail()}`;
  else if (event.kind === 'heavy') text = L(`${who(event.attacker)} loads up a heavy ${event.punch}`, `${who(event.attacker)} 蓄力一记重${blow(event.punch)}`);
  else if (event.kind === 'art') text = `${logIcon('spark')} ${who(event.attacker)}${tail()}`;
  else if (event.kind === 'focus') return;
  else if (event.kind === 'strategy') text = L(`${who(event.fighter)} switches to ${STRATEGIES[event.strategy]?.label ?? event.strategy}`, `${who(event.fighter)} 改为${what(STRATEGIES[event.strategy]?.label ?? event.strategy)}`);
  else if (event.kind === 'accessory') text = `${logIcon(event.icon)} ${L(`${who(event.fighter)}'s ${event.item} goes flying`, `${who(event.fighter)} 的${what(event.item)}飞了出去`)}`;
  else if (event.kind === 'dazed') text = `${logIcon('down')} ${L(`${who(event.fighter)} is dazed`, `${who(event.fighter)} 被打懵`)}${tail()}`;
  else if (event.kind === 'fell') text = `${L(`${who(event.fighter)} goes over`, `${who(event.fighter)} 倒地`)}${tail()}`;
  else if (event.kind === 'clinch') text = L(`${who(event.attacker)} takes the clinch`, `${who(event.attacker)} 抱住缠斗`);
  else if (event.kind === 'severed') text = `${logIcon('drop')} ${who(event.fighter)}${tail()}`;
  else if (event.kind === 'loosed') return;
  // His arrows (bolts, charges) all spent, or more brought up to him (physics/ranged.js spendMissile).
  else if (event.kind === 'quiverEmpty' || event.kind === 'ammoEmpty' || event.kind === 'resupplied') text = `${logIcon(event.kind === 'resupplied' ? 'crate' : 'bow')} ${who(event.fighter)}${tail()}`;
  else if (event.kind === 'arrow') text = `${logIcon('bow')} ${who(event.attacker)} → ${who(event.defender)}${tail()}`;
  else if (event.kind === 'shot') text = `${logIcon('gun')} ${who(event.attacker)} ${L('fires', '开火')}${event.defender !== undefined ? ` → ${who(event.defender)}` : ''}${tail()}`;
  else if (event.kind === 'generalFell') text = `${generalLogMark(world, event.fighter)} ${L(`${who(event.fighter)}, the ${world.fighters[event.fighter].corner} general, has fallen`, `${L('', world.fighters[event.fighter].corner === 'red' ? '红方' : '蓝方')}主将 ${who(event.fighter)} 阵亡`)}`;
  else if (event.kind === 'newGeneral') text = `${generalLogMark(world, event.fighter)} ${L(`${who(event.fighter)} takes command`, `${who(event.fighter)} 接掌指挥`)}`;
  else if (event.kind === 'panic' || event.kind === 'rally') text = `${logIcon(event.kind === 'panic' ? 'panic' : 'flame')} ${who(event.fighter)} ${fx()}`;
  else if (event.kind === 'staggered') text = `${logIcon('reel')} ${L(`${who(event.fighter)} staggers`, `${who(event.fighter)} 踉跄`)}${tail()}`;
  else if (event.kind === 'killed' || event.kind === 'died') text = `${logIcon('skull')} ${who(event.fighter)}${tail()}`;
  else if (event.kind === 'bledOut') text = `${logIcon('drop')} ${who(event.fighter)}${tail()}`;
  else if (event.kind === 'drowned') text = `${logIcon('wave')} ${who(event.fighter)}${tail()}`;
  else if (event.kind === 'disarmed' || event.kind === 'drew') text = `${logIcon('blade')} ${who(event.fighter)}${tail()}`;
  else if (event.kind === 'clash' || event.kind === 'glance' || event.kind === 'out' || event.kind === 'surge') return;
  else if (event.kind === 'deflect') text = `${logIcon('swords')} ${L(`${who(event.fighter)} deflects ${who(event.attacker)}'s ${event.punch}`, `${who(event.fighter)} 弹反 ${who(event.attacker)} 的${blow(event.punch)}`)} · <em>${fx()}</em>`;
  else if (event.kind === 'parry') text = `${logIcon('swords')} ${L(`${who(event.fighter)} parries ${who(event.attacker)}'s ${event.punch}`, `${who(event.fighter)} 架开 ${who(event.attacker)} 的${blow(event.punch)}`)} · <em>${fx()}${event.answering ? L(', cutting as he does', '，顺势反斩') : ''}</em>`;
  else if (event.kind === 'bladeBlock') text = `${L(`${who(event.attacker)} meets ${who(event.defender)}'s ${event.punch ?? 'strike'} with the blade`, `${who(event.attacker)} 以刃接住 ${who(event.defender)} 的${event.punch ? blow(event.punch) : what('strike')}`)} · <em>${fx() || what('fended off')}</em>`;
  else if (event.kind === 'pickup') text = `${logIcon('blade')} ${who(event.fighter)}${tail()}`;
  else if (event.kind === 'styleSwitch') text = L(`${who(event.fighter)} switches to ${STYLES[event.style].label}`, `${who(event.fighter)} 换成${what(STYLES[event.style].label)}`);
  else if (event.kind === 'pinning') text = L(`${who(event.attacker)} goes to hold ${who(event.defender)} down`, `${who(event.attacker)} 扑上去压制 ${who(event.defender)}`);
  else if (event.kind === 'held') text = `${logIcon('hold')} ${L(`${who(event.fighter)} is held down`, `${who(event.fighter)} 被压住`)}`;
  else if (event.kind === 'pinBroken') text = L(`${who(event.fighter)} breaks the hold`, `${who(event.fighter)} 挣脱压制`);
  else if (event.kind === 'pinned') text = `${logIcon('hold')} ${L(`${who(event.fighter)} held down`, `${who(event.fighter)} 被死死压住`)}${tail()}`;
  else if (event.kind === 'impact') text = `${logIcon('burst')} ${who(event.fighter)}${tail()}`;
  else if (event.kind === 'pain') text = `${logIcon('wince')} ${who(event.fighter)}${tail()}`;
  else if (event.kind === 'unhorsed') text = `${logIcon('horse')} ${who(event.fighter)}${tail()}`;
  else if (event.kind === 'horseDown') text = `${steedGlyph()} ${L(`${Steed(event)} goes down`, `${Steed(event)} 倒下`)}${tail()}`;
  // A robot dog's leg cut off (physics/mounted.js severMountLeg): its stump shorts out.
  else if (event.kind === 'legSevered') text = `${logIcon('snapped')} ${Steed(event)}${tail()}`;
  else if (event.kind === 'horseHit') text = `${event.attacker < 0 ? L(`A ${event.weapon}`, what(event.weapon)) : who(event.attacker)} ${event.punch ? blow(event.punch) : event.weapon === 'stake' ? L('meets', '刺中') : L('hits', '击中')} → ${steed(event)} (${logPart(event.target)}) · ${event.speed === undefined ? '' : `${event.speed.toFixed(1)} m/s · `}${event.energy.toFixed(0)} J${event.effects.length ? tail() : ''}`;
  else if (event.kind === 'horseCrash') text = `${steedGlyph()} ${Steed(event)} · ${event.speed.toFixed(1)} m/s${tail()}`;
  else if (event.kind === 'trampled') text = `${logIcon('horse')} ${who(event.fighter)}${tail()}`;
  // A man's foot on one on the floor (physics.js footDown): logged when it did something.
  else if (event.kind === 'trodden') {
    if (!event.flattened && !event.harmed && !event.fell && !event.effects.includes('stumbles')) return;
    text = `${L(`${who(event.attacker)} treads on ${who(event.defender)}`, `${who(event.attacker)} 踩到 ${who(event.defender)}`)} (${logPart(event.part)})${tail()}`;
  }
  else if (event.kind === 'crash') text = `${logIcon('burst')} ${L(`${who(event.defender)} crashed into${event.attacker === undefined ? '' : ` by ${who(event.attacker)}`}`, `${who(event.defender)} ${event.attacker === undefined ? '撞上' : `被 ${who(event.attacker)} 撞上`}`)} (${logPart(event.target)}) · ${event.speed.toFixed(1)} m/s · ${event.energy.toFixed(0)} J · ${(event.force / 1000).toFixed(1)} kN${event.effects.length ? tail() : ''}`;
  else if (event.kind === 'collision') text = L(`${who(event.attacker)} charges in · ${event.speed.toFixed(1)} m/s · ${event.impulse.toFixed(0)} N·s of momentum`, `${who(event.attacker)} 冲撞 · ${event.speed.toFixed(1)} m/s · 动量 ${event.impulse.toFixed(0)} N·s`);
  // A strike's line needs its numbers; anything else without a line of its own is not logged.
  else if (event.attacker === undefined || event.speed === undefined || event.impulse === undefined || event.force === undefined || !event.effects) return;
  else {
    const where = event.kind === 'blocked' ? L(`blocked by ${event.target.replace(/^[lr]/, '').toLowerCase()}`, `被${logPart(event.target)}挡住`) : `→ ${logPart(event.target)}`;
    const head = event.target === 'head' ? ` · ${L('head Δv', '头部 Δv')} <b>${event.headDeltaV.toFixed(2)}</b> m/s` : '';
    text = `${who(event.attacker)} ${blow(event.punch)} ${where} · ${event.speed.toFixed(1)} m/s · ${event.impulse.toFixed(1)} N·s · ${Math.round(event.force).toLocaleString()} N${head}`;
    if (event.effects.length) text += tail();
  }
  const row = document.createElement('li');
  row.innerHTML = text;
  if (['knockout', 'broken', 'severed', 'legSevered', 'killed', 'bledOut', 'drowned', 'pinned'].includes(event.kind) || event.effects?.some((effect) => effect.startsWith('knockdown'))) row.className = 'big';
  const log = $('#log');
  log.prepend(row);
  while (log.children.length > 5) log.lastChild.remove();
}

// ---- Controls ---------------------------------------------------------------

function segmented(selector, onPick) {
  const group = $(selector);
  group.addEventListener('click', (click) => {
    const button = click.target.closest('button[data-value]');
    if (!button) return;
    for (const other of group.querySelectorAll('button')) other.classList.toggle('on', other === button);
    onPick(button.dataset.value, button);
  });
}

segmented('#layers', (layer) => {
  state.layer = layer;
  for (const view of state.views) setLayer(view, layer);
});
segmented('#corner-tabs', (corner) => { $('.corners').dataset.showing = corner; });
// ---- The look: a selector, ?look=, and what is remembered ---------------------

const lookSelect = $('#look');
// (Named through nameOption: the option's words follow the language, tname.)
lookSelect.append(...LOOKS.map((look) => Object.assign(nameOption(look.placeholder ? `${look.label} (soft)` : look.label, look.id), { title: look.blurb })));
lookSelect.value = activeLook().id;
let lookQueue = Promise.resolve();

/**
 * Switch the whole game to another look: its scripts and scene setup are
 * loaded first (a failure leaves the toon look, with a warning), then the
 * place is lit again and every model rebuilt, a few a frame as at a level's
 * start (an army rebuilt at once stalls the page for seconds). Resolves when
 * the look is in force. Switches are taken in turn.
 */
function switchLook(id, { remember = false } = {}) {
  lookQueue = lookQueue.then(async () => {
    const look = (await loadLook(id, [scene])) ?? lookById(DEFAULT_LOOK_ID);
    activateLook(look);
    lookSelect.value = look.id;
    if (remember) rememberLook(look.id);
    reapplyPlace(scene);
    // The scenery's meshes may have been swapped (scenerylod.js): the camera's rig takes its occluders anew.
    cameraRig.forget();
    // Templates keep the materials of the look they were built in.
    clearCrowdTemplates(scene);
    rebuildViews({ progressive: true });
    return look;
  });
  return lookQueue;
}
lookSelect.addEventListener('change', () => switchLook(lookSelect.value, { remember: true }));

segmented('#speeds', (speed) => { state.speed = Number(speed); });
for (const corner of ['red', 'blue']) {
  const select = $(`#team-${corner}`);
  select.append(...Array.from({ length: 50 }, (_, index) => new Option(String(index + 1), String(index + 1))));
  select.addEventListener('change', () => {
    const before = state.teamSizes[corner];
    state.teamSizes[corner] = Number(select.value);
    resizeRoster(corner, before, state.teamSizes[corner]);
    state.editing[corner] = Math.min(state.editing[corner], state.teamSizes[corner] - 1);
    refreshBuilder();
    newBout();
  });
}
$('#shuffle-all').addEventListener('click', () => {
  for (const corner of ['red', 'blue']) {
    for (const inputs of state.rosters[corner]) shuffleColors(inputs);
    fillCornerForm(corner);
  }
});
// The dice beside a side's size: everyone after its lead, re-rolled as anyone at all.
for (const corner of ['red', 'blue']) {
  document.querySelector(`.dice[data-corner="${corner}"]`).addEventListener('click', () => {
    const roster = state.rosters[corner];
    for (let index = 1; index < roster.length; index += 1) roster[index] = randomCharacter();
    state.rosters[corner] = roster.slice(0, Math.max(1, state.teamSizes[corner]));
    ensureRoster(corner, levelNow());
    refreshBuilder();
    newBout();
  });
}
$('#stand-still').addEventListener('change', (event) => {
  state.standStill = event.target.value;
});
/** The sandbox's Mounted button: everyone on the field who can ride rides, or all of them on foot (each fighter's own choice is in the builder). */
function refreshMountButton() {
  const button = $('#mounted');
  if (!button) return;
  const fighters = ['red', 'blue'].flatMap((corner) => state.rosters[corner]?.slice(0, state.teamSizes[corner]) ?? []);
  const riders = fighters.filter(canRide);
  const riding = riders.filter(isMounted).length;
  button.disabled = riders.length === 0;
  button.dataset.all = String(riders.length > 0 && riding === riders.length);
  button.textContent = riders.length > 0 && riding === riders.length ? t('fight.dismountAll') : t('fight.mountAll');
  button.title = riders.length ? t('fight.mountedCount', { riding, riders: riders.length }) : t('fight.nobodyRides');
}
$('#mounted').addEventListener('click', () => {
  const on = $('#mounted').dataset.all !== 'true';
  for (const corner of ['red', 'blue']) mountAll(state.rosters[corner].slice(0, state.teamSizes[corner]), on);
  refreshBuilder();
  newBout();
});
$('#place').addEventListener('change', (event) => {
  state.place = event.target.value;
  newBout();
});
segmented('#modes', (mode, button) => {
  // Leaving play (or changing sides), the one he played fights with his guard up again.
  if (player()?.walking) setWalking(false);
  state.mode = mode;
  state.playSide = button.dataset.side ?? 'red';
  state.orders = newOrders();
  followCam.reset();
  watchCam = createWatchCam();
  cameraNote = '';
  fightKeys.clear();
  // Orders given while playing are taken back: his side goes its own way.
  act({ kind: 'clearOrders' });
  fightControls.setActive(mode === 'play');
  document.body.classList.toggle('playing', mode === 'play');
});
$('#pause').addEventListener('click', () => {
  // (The battle tutorial stopped on a mistake: only its card's Try again goes on, so the guide is read first.)
  if (battleTut.active && tutorial.run?.mistake) return;
  state.paused = !state.paused;
  labelKeyed($('#pause'), state.paused ? 'fight.play' : 'fight.pause');
});
/**
 * Words that a switch of language must change (src/i18n.js): `key` (and `titleKey`) kept on the element, so translatePage sets
 * them again; set now in the language in force.
 */
function labelKeyed(element, key, titleKey = null) {
  element.dataset.i18n = key;
  element.textContent = t(key);
  if (titleKey) {
    element.dataset.i18nTitle = titleKey;
    element.title = t(titleKey);
  } else {
    delete element.dataset.i18nTitle;
    element.title = '';
  }
}
/** An option (or optgroup, `group`) naming something the data keeps in English: shown in the language in force, renamed on a switch. */
function nameOption(english, value, { prefix = '', suffix = '', group = false } = {}) {
  const node = group ? document.createElement('optgroup') : new Option('', value);
  Object.assign(node.dataset, { name: english, prefix, suffix });
  if (group) node.label = `${prefix}${tname(english)}${suffix}`;
  else node.textContent = `${prefix}${tname(english)}${suffix}`;
  return node;
}
/** Every named option, renamed in the language in force (nameOption). */
function renameOptions() {
  for (const node of document.querySelectorAll('option[data-name], optgroup[data-name]')) {
    const text = `${node.dataset.prefix ?? ''}${tname(node.dataset.name)}${node.dataset.suffix ?? ''}`;
    if (node.tagName === 'OPTGROUP') node.label = text;
    else node.textContent = text;
  }
}
// The language switch (src/i18n.js): it names the other language, in that language; a tap flips the whole page live.
function showLangSwitch() {
  const other = getLang() === 'zh' ? 'en' : 'zh';
  const button = $('#lang-switch');
  button.textContent = other === 'zh' ? LANG_NAMES.zh : 'EN';
  button.lang = other === 'zh' ? 'zh-CN' : 'en';
  button.title = t('common.langSwitch');
}
$('#lang-switch').addEventListener('click', () => toggleLang());
onLangChange(() => {
  translatePage();
  showLangSwitch();
  renameOptions();
  refreshMountButton();
  cameraNote = null;
  if (!$('#banner').hidden) bannerRedraw?.();
  if (!$('#side-pick').hidden) labelSides();
  if (!$('#builder').hidden || !$('#hero-builder').hidden) refreshBuilder();
});
translatePage();
showLangSwitch();
// Restart: the bout from the beginning, running (not left paused).
// (Behind the loading screen: a battle begun again is built again; one from a rest is quick, and the screen is never seen.)
$('#restart').addEventListener('click', () => {
  // In a stage: from the last rest if one was reached (the button says so), else from the start.
  if (state.world.stage?.level) {
    loadInto(stageLoadInfo(), () => restartStage());
    return;
  }
  loadInto(nextLoadInfo(), function* restart() {
    leadAsBegun();
    yield* newBoutSteps();
    state.paused = false;
    labelKeyed($('#pause'), 'fight.pause');
  });
});
// A tap on a battle's summary (not on its buttons) opens its whole tally; another folds it back to the brief.
$('#banner').addEventListener('click', (event) => {
  if (!$('#banner').classList.contains('summary-mode') || event.target.closest('button')) return;
  $('#banner').classList.toggle('expanded');
});
$('#banner-again').addEventListener('click', () => loadInto(nextLoadInfo(), () => (state.next ? state.next.run() : newBoutSteps())));
$('#banner-menu').addEventListener('click', () => goHome());
$('#banner-retry').addEventListener('click', () => loadInto(nextLoadInfo(), function* retry() {
  leadAsBegun();
  yield* newBoutSteps();
}));
$('#open-menu').addEventListener('click', () => goHome());

// The sandbox's tools sit in a panel behind the Sandbox button at the top: a tap opens it, another (or Esc, or a tap outside, or the choice of Watch / Play / Build) closes it.
function setSandboxPanel(open) {
  document.body.classList.toggle('sandbox-open', open);
  $('#sandbox-menu').setAttribute('aria-expanded', String(open));
}
$('#sandbox-menu').addEventListener('click', () => setSandboxPanel(!document.body.classList.contains('sandbox-open')));
document.addEventListener('pointerdown', (press) => {
  if (document.body.classList.contains('sandbox-open') && !press.target.closest('#sandbox-panel, #sandbox-menu, .menu-popup')) setSandboxPanel(false);
});
window.addEventListener('keydown', (press) => { if (press.key === 'Escape') setSandboxPanel(false); });
$('#modes').addEventListener('click', () => setSandboxPanel(false));
$('#open-builder').addEventListener('click', () => setSandboxPanel(false));
// The sandbox's ghost walk: the Dunnottar stage, unseen by its garrison, to walk and look it over. He goes in as the
// sandbox's red lead; the ghost bar under the clock changes the pace (as the sandbox's speeds) and who he is, in place.
// The two ways in with his own character (levelmode/sandbox.js): the ghost walk, or the real run.
function enterSandboxLevel(mode) {
  setSandboxPanel(false);
  enterStage('dunnottar', { sandbox: mode, player: state.levelPlayer });
  boxer.finishBuilding();
  syncGhostBar();
}
$('#ghost-walk').addEventListener('click', () => enterSandboxLevel('ghost'));
// The camera feel panel (camtuner.js): built at once, so that dials kept in this browser are on the camera from the first frame.
mountCameraTuner($('#camera-tuner'));
$('#camera-feel').addEventListener('click', (event) => {
  const tuner = $('#camera-tuner');
  tuner.hidden = !tuner.hidden;
  event.currentTarget.setAttribute('aria-expanded', String(!tuner.hidden));
});
// The deflect feel panel (deflecttuner.js), the same way.
mountDeflectTuner($('#deflect-tuner'));
$('#deflect-feel').addEventListener('click', (event) => {
  const tuner = $('#deflect-tuner');
  tuner.hidden = !tuner.hidden;
  event.currentTarget.setAttribute('aria-expanded', String(!tuner.hidden));
});
$('#real-walk').addEventListener('click', () => enterSandboxLevel('real'));
// The body picker (the game's base-mesh bodies, basebody.js, or V7 before them, to compare): fighters rebuilt in it at once.
$('#body-style').value = BODY_STYLE;
$('#body-style').addEventListener('change', (event) => {
  if (!BODY_STYLES.includes(event.target.value)) return;
  setBodyStyle(event.target.value);
  newBout();
});

// An in-page question (no alert/confirm: a sandboxed page may not have them): `yes` runs when it is said yes to.
function askConfirm(text, yesLabel, yes) {
  const card = $('#confirm-card');
  $('#confirm-text').textContent = text;
  $('#confirm-yes').textContent = yesLabel;
  delete $('#confirm-yes').dataset.i18n;
  card.hidden = false;
  const close = () => { card.hidden = true; $('#confirm-yes').onclick = $('#confirm-no').onclick = null; };
  $('#confirm-yes').onclick = () => { close(); yes(); };
  $('#confirm-no').onclick = close;
  $('#confirm-yes').focus({ preventScroll: true });
}

// His character, built with the same form as a corner's (the fighter code's copy and load too), kept in this browser.
let heroTurn = -0.45;
let heroTimer = null;
/** A custom fighter given the load his style is carried with (`packed`: physics/flame.js withTanks), or his own kit back without it. */
function packForStyle(inputs) {
  const packed = Boolean(STYLES[inputs.style]?.packed);
  if (packed && !inputs.outfit?.packKg) {
    const unpacked = { outfit: structuredClone(inputs.outfit ?? {}), sidearm: inputs.sidearm };
    Object.assign(inputs, withTanks(inputs), { unpacked });
  } else if (!packed && inputs.unpacked) {
    inputs.outfit = inputs.unpacked.outfit;
    if (inputs.unpacked.sidearm === undefined) delete inputs.sidearm;
    else inputs.sidearm = inputs.unpacked.sidearm;
    delete inputs.unpacked;
  }
}
const builderOpen = () => !$('#hero-builder').hidden;
function heroPreviewSoon() {
  if (!builderOpen()) return;
  clearTimeout(heroTimer);
  heroTimer = setTimeout(() => {
    if (!builderOpen()) return;
    try {
      $('#hero-picture').src = drawPortrait(heroClean(state.levelPlayer), heroTurn);
    } catch {
      // No picture; the form still works.
    }
  }, 150);
}
let heroBefore = null;
function openHeroBuilder() {
  setSandboxPanel(false);
  heroBefore = JSON.stringify(state.levelPlayer);
  state.levelPlayer = heroClean(state.levelPlayer);
  $('#hero-builder').hidden = false;
  state.paused = true;
  const inLevel = state.game === 'level' && state.world?.stage?.sandbox;
  labelKeyed($('#hero-apply'), !inLevel ? 'builder.save' : state.world.stage.sandbox === 'ghost' ? 'builder.applyHere' : 'builder.applyRestart');
  $('#hero-note').textContent = '';
  fillCornerForm('hero');
}
function closeHeroBuilder() {
  $('#hero-builder').hidden = true;
  state.paused = false;
  labelKeyed($('#pause'), 'fight.pause');
}
$('#level-character').addEventListener('click', openHeroBuilder);
$('#ghost-character').addEventListener('click', openHeroBuilder);
$('#hero-cancel').addEventListener('click', () => {
  state.levelPlayer = JSON.parse(heroBefore);
  closeHeroBuilder();
});
$('#hero-left').addEventListener('click', () => { heroTurn -= 0.8; heroPreviewSoon(); });
$('#hero-right').addEventListener('click', () => { heroTurn += 0.8; heroPreviewSoon(); });
$('#hero-apply').addEventListener('click', () => {
  state.levelPlayer = heroClean(state.levelPlayer);
  const kept = heroSave(browserStorage(), state.levelPlayer);
  const world = state.world;
  closeHeroBuilder();
  if (state.game !== 'level' || !world?.stage?.sandbox) {
    if (!kept) levelHud.toast(t('fight.notKept'));
    return;
  }
  if (world.stage.sandbox === 'ghost') ghostPlayAs(null, state.levelPlayer);
  else enterSandboxLevel('real');
});
// Switching mode starts the level over from the start.
for (const button of document.querySelectorAll('#ghost-mode [data-mode]')) {
  button.addEventListener('click', () => {
    const mode = button.dataset.mode;
    if (state.world?.stage?.sandbox === mode) return;
    askConfirm(mode === 'real' ? t('fight.confirmReal') : t('fight.confirmGhost'), t('fight.startOver'), () => enterSandboxLevel(mode));
  });
}
// The stage's look (levelmode/stagelooks.js): a name in the ghost bar's Look select, `boxer.stageLook(name)`, or ?stagelook=; kept for next time.
const stageLookKey = 'boxer.stageLook';
const stageLookSelect = $('#ghost-look');
stageLookSelect.append(...stageLookNames().map((name) => new Option(STAGE_LOOKS[name].label, name)));
/** Change the stage's look now (whatever place is open: the choice is kept for the next time the stage opens); returns { look, looks }. */
function chooseStageLook(name, options) {
  const chosen = stormSetLook(name, options);
  if (name !== undefined) {
    try {
      localStorage.setItem(stageLookKey, chosen);
    } catch {
      // Nothing kept.
    }
  }
  stageView?.setEnvironment?.(stormEnvironment(scene.renderer));
  stageView?.bakeShadow?.(scene.renderer, STAGE_LOOKS[chosen]);
  document.body.style.setProperty('--stage-vignette', STAGE_LOOKS[chosen].vignette);
  stageLookSelect.value = chosen;
  return { look: chosen, looks: stageLookNames() };
}
// The quality of the picture (levelmode/quality.js), beside the look: auto, high or low.
const qualitySelect = $('#ghost-quality');
qualitySelect.append(...QUALITY_MODES.map((mode) => new Option(mode, mode)));
qualitySelect.value = qualityMode;
qualitySelect.addEventListener('change', () => {
  boxer.quality(qualitySelect.value);
  qualitySelect.blur();
});
// A look's photographic sky is decoded after the stage may already be up: when it arrives the stone and the puddles reflect it.
stormOnSkyArrived(() => stageView?.setEnvironment?.(stormEnvironment(scene.renderer)));
stageLookSelect.addEventListener('change', () => {
  chooseStageLook(stageLookSelect.value);
  stageLookSelect.blur();
});
/** The look this visitor last chose (or the address's `?stagelook=`), else the default's. The fair-weather looks are for the ghost walk (`sandboxOnly`): the real run keeps the storm. */
function rememberedStageLook(ghost = false) {
  const usable = (name) => STAGE_LOOKS[name] && (ghost || !STAGE_LOOKS[name].sandboxOnly);
  const wanted = new URLSearchParams(location.search).get('stagelook');
  if (usable(wanted)) return wanted;
  try {
    const saved = localStorage.getItem(stageLookKey);
    if (usable(saved)) return saved;
  } catch {
    // Nothing kept.
  }
  return DEFAULT_STAGE_LOOK;
}
const ghostAs = $('#ghost-as');
ghostAs.append(
  Object.assign(document.createElement('optgroup'), { label: t('fight.dunnottar') }),
  Object.assign(document.createElement('optgroup'), { label: t('fight.everyone') }),
);
ghostAs.children[0].dataset.i18nGroup = 'fight.dunnottar';
ghostAs.children[1].dataset.i18nGroup = 'fight.everyone';
ghostAs.children[0].append(...Object.entries(LEVEL_PRESETS).map(([key, preset]) => nameOption(preset.name, `level:${key}`)));
ghostAs.children[1].append(...Object.entries(PRESETS).map(([key, preset]) => nameOption(preset.name, `preset:${key}`)));
onLangChange(() => { for (const group of ghostAs.querySelectorAll('optgroup[data-i18n-group]')) group.label = t(group.dataset.i18nGroup); });
ghostAs.addEventListener('change', () => ghostPlayAs(ghostAs.value));
for (const button of document.querySelectorAll('#ghost-bar [data-speed]')) {
  button.addEventListener('click', () => {
    $(`#speeds button[data-value="${button.dataset.speed}"]`)?.click();
    syncGhostBar();
  });
}

// Fast travel (the ghost walk): jump to any part of the stage; the Go to menu is filled from the stage's own data when it opens.
const ghostGo = $('#ghost-go');
let ghostPlaces = [];
function fillGhostGo() {
  ghostPlaces = state.world?.stage ? sandboxPlaces(travelPlaces(state.world.stage.def), state.world.stage.sandbox) : [];
  ghostGo.replaceChildren(keyedOption('page.goToPick', ''), ...ghostPlaces.map((place, index) => nameOption(place.label, String(index))));
}
ghostGo.addEventListener('change', () => {
  const place = ghostPlaces[Number(ghostGo.value)];
  ghostGo.value = '';
  ghostGo.blur();
  const world = state.world;
  if (!place || !world?.stage?.sandbox) return;
  if (!travelTo(world, place)) return;
  if (world.stage.cheated) levelHud.toast(t('fight.fastTravel'));
  followCam.reset();
});

/** The ghost bar shows the pace now and who he is. */
function syncGhostBar() {
  for (const button of document.querySelectorAll('#ghost-bar [data-speed]')) button.classList.toggle('on', Number(button.dataset.speed) === state.speed);
  for (const button of document.querySelectorAll('#ghost-mode [data-mode]')) button.classList.toggle('on', button.dataset.mode === state.world?.stage?.sandbox);
  const name = state.world?.fighters[0]?.body.inputs.name;
  const match = [...ghostAs.options].find((option) => (option.dataset.name ?? option.text) === name);
  if (match) ghostAs.value = match.value;
}

/** In the ghost walk, he becomes someone else where he stands (made new, whole: a look at the stage as that man). */
function ghostPlayAs(choice, own = null) {
  const world = state.world;
  if (world?.stage?.sandbox !== 'ghost') return;
  const [kind, key] = (choice ?? '').split(':');
  const inputs = own ? heroClean(own) : kind === 'level' ? levelPreset(key) : normaliseInputs(structuredClone(PRESETS[key]));
  const me = world.fighters[0];
  reviveFighter(world, me, inputs, { at: [me.x[P.pelvis * 3], feetFloor(me), me.x[P.pelvis * 3 + 2]], yaw: me.yaw });
  rebuildFighterView(0);
  state.stageOptions = { ...state.stageOptions, player: inputs };
  // (A death wakes him in this body, not the one he began with.)
  world.stage.level.checkpoint.gear = snapshotGear(me);
  state.orders = newOrders();
  fightControls.reset();
  ghostAs.blur();
  syncGhostBar();
}
$('#open-menu').addEventListener('click', () => setSandboxPanel(false));

// The fighter the player controls: his side's lead (the side is chosen with the Play buttons; the man, its first or the one a setup chose).
const player = () => leadOf(state.world.fighters, state.playSide, state.lead[state.playSide]) ?? state.world.fighters[0];
// Keys: punches on the right hand's home row, kicks and knees above and
// below, defences on the left hand.
// The movement keys (w a s d, the arrows) move him the way the camera looks;
// F does the special action, P the weapon art (when charged); Tab locks on; T held guards, tapped dodges; Space jumps; C crawls (or stands).
const KEYS = {
  j: 'jab', k: 'cross', h: 'hook', u: 'uppercut', l: 'roundhouse', o: 'lowKick', i: 'teep', n: 'knee', m: 'elbow', ',': 'upElbow',
  c: 'clinch', r: 'rush', q: 'roll', e: 'parry', z: 'leanBack', x: 'check', b: 'body', y: 'rHook', g: 'collarTie',
};
// Orders to his side, in a battle (command.js): 7 To me, 8 Charge, 9 Hold, 0 Free (1–6 are the attack buttons); [ and ] the arm they go to.
const ORDER_KEYS = Object.fromEntries(COMMAND_ORDERS.map((entry) => [entry.key, entry.kind]));
// The movement keys held in the fight (not walk mode), and when the guard key (T) went down.
const fightKeys = new Set();
let guardKeyDown = null;
const GUARD_KEY = 't';
// The weapon art's key: P (R is the rush and Q the roll; F the special action).
const ART_KEY = 'p';
const LABELS = {
  jab: 'Jab', cross: 'Cross', hook: 'Hook', uppercut: 'Upper', roundhouse: 'Kick', lowKick: 'Low kick', teep: 'Teep', knee: 'Knee',
  elbow: 'Elbow', upElbow: 'Up elbow', clinch: 'Clinch', rush: 'Charge', guard: 'Guard', slip: 'Slip', roll: 'Roll', parry: 'Parry',
  leanBack: 'Lean back', check: 'Check', stepBack: 'Step back', body: 'Body', shoot: 'Shoot', rHook: 'Rear hook', collarTie: 'Collar tie',
  clubR: 'Club', clubL: 'Left club', swipeR: 'Swipe', swipeL: 'Left swipe',
};

/** A move's name on a button: its own label, or its key in words ("hammerOverhead" → "Hammer overhead"). */
function moveLabel(name) {
  if (LABELS[name]) return LABELS[name];
  const words = name.replace(/([A-Z])/g, ' $1').toLowerCase();
  return words[0].toUpperCase() + words.slice(1);
}

function command(name) {
  // Any fighting move puts the guard back up.
  if (player()?.walking) setWalking(false);
  // A defence from a key stops a run; a blow does not: it is made in the run, as a tap on the attack is (control.js runStep).
  if (MOVES[name]?.kind !== 'strike') breakRun(state.orders);
  if (name === 'body') {
    state.aimBody = !state.aimBody;
    document.querySelector('[data-command="body"]')?.classList.toggle('on', state.aimBody);
    return;
  }
  const spec = MOVES[name];
  if (spec?.kind === 'strike') {
    const zone = spec.zones.includes('legs') ? 'legs' : state.aimBody ? 'body' : 'head';
    act({ kind: 'swing', fighter: player().id, move: name, zone });
  } else act({ kind: 'perform', fighter: player().id, move: name });
}

const typing = (target) => Boolean(target.closest?.('input, select, textarea, [contenteditable]'));
window.addEventListener('keydown', (press) => {
  if (state.mode !== 'play' || typing(press.target) || press.repeat || handOffHolds()) return;
  const key = press.key.toLowerCase();
  fightControls.setDevice('mouse');
  if (key === 'v') return setWalking(!player().walking);
  // C: down on his knees to crawl, or up again (not while locked on: control.js toggleCrawl). Space: a jump.
  if (key === 'c') return void fightControls.toggleCrawl();
  // E: step out of the blow's way (the Step out button).
  if (key === 'e') return void fightControls.stepOut();
  if (press.key === ' ') {
    press.preventDefault();
    fightControls.jump();
    return;
  }
  if (player().walking) {
    if (key === 'shift' && !state.walkRunning) { state.walkRunning = true; state.runHeldSince = realSeconds(); }
    if (WALK_KEYS[key]) {
      press.preventDefault();
      walkHeld.add(key);
      return;
    }
  }
  if (key === 'shift' && !state.walkRunning) { state.walkRunning = true; state.runHeldSince = realSeconds(); }
  if (MOVE_KEYS[key]) {
    press.preventDefault();
    fightKeys.add(key);
  } else if (key === GUARD_KEY) {
    // Held, the guard stays up; tapped, a dodge (as the Guard button).
    press.preventDefault();
    state.orders.guard = true;
    guardKeyDown = realSeconds();
  } else if (press.key === 'Tab') {
    press.preventDefault();
    fightControls.toggleLock();
  } else if (key === 'f') {
    // The special action, whatever it is now (the button's label).
    const action = contextAction(state.world, player());
    if (action) {
      (state.orders.actions ??= []).push(action);
      tutorial.signal('action', action);
    }
  } else if (key === '.') {
    // The bow slung for the sidearm, and back (its button's).
    press.preventDefault();
    fightControls.swapWeapon?.();
  } else if (key === '/') {
    // Down from the horse, or up onto one beside him (its button's).
    press.preventDefault();
    fightControls.horse?.();
  } else if (key === ART_KEY) {
    // His weapon's art, whenever it is charged (its own button; F stays the special action's).
    press.preventDefault();
    fightControls.art();
  } else if (key === 'g') {
    // G: the formations opened or closed on the order bar (Line, Wedge, Square, Crescent, Original: their own keys Z, X, B, ;, =).
    press.preventDefault();
    fightControls.toggleFormation();
  } else if (key === FIRE_ORDER_KEY) {
    press.preventDefault();
    toggleFire();
  } else if (key === FINAL_CHARGE_KEY && canFinalCharge(state.world, player())) {
    press.preventDefault();
    orderFinalCharge();
  } else if (ORDER_KEYS[key]) {
    press.preventDefault();
    orderSide(ORDER_KEYS[key]);
  } else if (key === '[' || key === ']') {
    press.preventDefault();
    chooseOrderGroup(key === ']' ? 1 : -1);
  } else if (KEYS[key]) {
    press.preventDefault();
    command(KEYS[key]);
  }
});
// Away from the window, every held key and button is let go.
window.addEventListener('blur', () => {
  walkHeld.clear();
  fightKeys.clear();
  state.walkRunning = false;
  if (state.mode === 'play' && player()) act({ kind: 'stop', fighter: player().id });
  state.orders.keyStick = null;
  state.orders.guard = false;
  guardKeyDown = null;
});
window.addEventListener('keyup', (press) => {
  const key = press.key.toLowerCase();
  walkHeld.delete(key);
  fightKeys.delete(key);
  if (key === 'shift') state.walkRunning = false;
  if (key === GUARD_KEY) {
    state.orders.guard = false;
    // (With a weapon in hand the guard is the deflect, physics/deflect.js: a tap is a deflect, not a dodge.)
    if (guardKeyDown !== null && realSeconds() - guardKeyDown < TOUCH.guardTap && !deflectsWith(player())) {
      (state.orders.evasions ??= []).push(1);
      tutorial.signal('evade');
    }
    guardKeyDown = null;
  }
});

// Orbit: drag to turn, wheel or pinch to zoom. Watching, a zoom or a tap on a
// man takes the camera (watchcam.js): it follows him; a double tap or 'Frame
// all' gives it back.
const canvas = $('#stage');
const pointers = new Map();
const tapper = createTapper();
/** Whether the viewer's gestures move the watching camera (not the follow camera, a design sheet or the intro). */
const viewerCamera = () => state.mode !== 'play' && state.game !== 'intro' && !document.body.classList.contains('sheet');
function zoomView(ratio) {
  if (viewerCamera()) zoomBy(watchCam, scene.orbit, ratio, watchCam.spread ?? 0);
  else scene.orbit.distance = Math.max(1.6, Math.min(12, scene.orbit.distance * ratio));
}
/** The man under a tap, if any: each man's head, pelvis and feet on the screen as a stick figure. */
function manAt(x, y) {
  const box = canvas.getBoundingClientRect();
  const projected = new THREE.Vector3();
  const onScreen = (fighter, particle) => {
    projected.set(fighter.x[particle * 3], fighter.x[particle * 3 + 1], fighter.x[particle * 3 + 2]).project(scene.camera);
    return [box.left + ((projected.x + 1) / 2) * box.width, box.top + ((1 - projected.y) / 2) * box.height, projected.z];
  };
  const shapes = [];
  for (const fighter of state.world.fighters) {
    if (fighter.state === 'out' && (fighter.outFor ?? 0) > WORLD.goneSeconds) continue;
    const points = [P.head, P.pelvis, P.lFoot, P.rFoot].map((particle) => onScreen(fighter, particle));
    if (points.some((point) => point[2] > 1)) continue;
    shapes.push({ id: fighter.id, depth: points[1][2], points: points.map(([px, py]) => [px, py]) });
  }
  return pickMan(shapes, x, y);
}
function tapView(tap) {
  if (!viewerCamera() || !state.world) return;
  if (tap.kind === 'double') return frameAll(watchCam);
  const id = manAt(tap.x, tap.y);
  if (id !== null) focusOn(watchCam, id);
  // A tap on nobody lets go of the man but keeps the zoom.
  else if (watchCam.mode === 'free') focusOn(watchCam, null);
}
canvas.addEventListener('pointerdown', (press) => {
  canvas.setPointerCapture(press.pointerId);
  pointers.set(press.pointerId, [press.clientX, press.clientY]);
  if (pointers.size === 1) tapper.press(press.clientX, press.clientY, realSeconds() * 1000);
  else tapper.cancel();
});
canvas.addEventListener('pointermove', (move) => {
  if (!pointers.has(move.pointerId)) return;
  const [x, y] = pointers.get(move.pointerId);
  // (While he dies the camera is held on him: no turn, no zoom.)
  if (state.mode === 'play' && handOffHolds()) {
    pointers.set(move.pointerId, [move.clientX, move.clientY]);
    return;
  }
  if (pointers.size === 1) {
    tapper.move(move.clientX, move.clientY);
    scene.orbit.yaw -= (move.clientX - x) * 0.008;
    scene.orbit.pitch = Math.max(-0.05, Math.min(1.3, scene.orbit.pitch + (move.clientY - y) * 0.006));
  } else if (pointers.size === 2) {
    const [other] = [...pointers.entries()].filter(([id]) => id !== move.pointerId).map(([, position]) => position);
    const before = Math.hypot(x - other[0], y - other[1]);
    const after = Math.hypot(move.clientX - other[0], move.clientY - other[1]);
    zoomView(before / Math.max(1, after));
  }
  pointers.set(move.pointerId, [move.clientX, move.clientY]);
});
canvas.addEventListener('pointerup', (up) => {
  const alone = pointers.size === 1 && pointers.has(up.pointerId);
  pointers.delete(up.pointerId);
  const tap = alone ? tapper.release(up.clientX, up.clientY, realSeconds() * 1000) : null;
  if (tap) tapView(tap);
});
canvas.addEventListener('pointercancel', (up) => {
  pointers.delete(up.pointerId);
  tapper.cancel();
});
canvas.addEventListener('wheel', (wheel) => {
  wheel.preventDefault();
  if (state.mode === 'play' && handOffHolds()) return;
  // A trackpad's pinch arrives as a wheel with ctrl held, in small steps.
  zoomView(Math.exp(wheel.deltaY * (wheel.ctrlKey ? 0.015 : 0.002)));
}, { passive: false });
$('#frame-all').addEventListener('click', () => frameAll(watchCam));

// ---- Builder ----------------------------------------------------------------

/** His hair as his age shows it: the natural colour (kept, so younger again brings it back) greyed for his years. */
function regreyHair(inputs) {
  const look = { ...DEFAULT_LOOK, ...inputs.look };
  look.hairNatural ??= look.hairColor;
  look.hairColor = greyedHair(look.hairNatural, inputs.age);
  inputs.look = look;
}

const FIELDS = [
  { key: 'sex', label: 'Sex', type: 'select', options: ['male', 'female'], optionKey: 'builder.o' },
  // (On the sex's row, `inline`: two short choices on one line.)
  { key: 'frame', label: 'Frame', type: 'select', options: ['small', 'medium', 'large'], optionKey: 'builder.o', inline: true },
  { key: 'heightCm', label: 'Height', type: 'range', min: 150, max: 210, step: 1, unit: 'cm' },
  { key: 'age', label: 'Age', type: 'range', min: 18, max: 100, step: 1, format: (value) => t('builder.unit.yr', { n: value }) },
  { key: 'exercise', label: 'Exercise', type: 'range', min: 0, max: 1, step: 0.01, format: (value) => t('builder.unit.hoursWeek', { n: Math.round(exerciseHours(value)) }) },
  // Body fat is not set but settles from what goes in and what is burnt. The slider's span is fixed, so moving height or
  // exercise never moves it: the body itself stops at BMI 10 and BMI 100 (physiology.js settleComposition). 600 kcal is a
  // starvation ration; 12,000 is past any athlete's intake (a Tour de France stage, about 8,000; the roster's most, 7,400).
  { key: 'calories', label: 'Calories', type: 'range', min: 600, max: 12000, step: 10, format: (value) => `${Math.round(value).toLocaleString('en')} kcal` },
  // How precisely he places his blows, apart from his body (WORLD.skill).
  { key: 'skill', label: 'Skill', type: 'range', min: 0, max: 1, step: 0.05, format: (value) => `${Math.round((value ?? 0.5) * 100)}%` },
];
const HAIR_COLORS = { black: '#120d0a', 'dark brown': '#2a1a10', brown: '#6b4a2a', blond: '#c9a25e', red: '#8a3a1c', grey: '#8d8d8d' };
// The compact grid: the fighting style first, then the look.
const LOOK_FIELDS = [
  { key: 'style', label: 'Style', options: CUSTOM_STYLE_KEYS, names: Object.fromEntries(CUSTOM_STYLE_KEYS.map((key) => [key, STYLES[key].label])), proper: true, onInputs: true },
  { key: 'hairStyle', label: 'Hair', options: LOOK_OPTIONS.hairStyle, optionKey: 'builder.hair' },
  { key: 'hairColor', label: 'Colour', options: Object.keys(HAIR_COLORS), optionKey: 'builder.c', toValue: (name) => HAIR_COLORS[name], fromValue: (hex) => Object.keys(HAIR_COLORS).find((name) => HAIR_COLORS[name] === hex) ?? 'black' },
  { key: 'facialHair', label: 'Face', options: LOOK_OPTIONS.facialHair, optionKey: 'builder.beard' },
  { key: 'eyeColor', label: 'Eyes', options: LOOK_OPTIONS.eyeColor, optionKey: 'builder.c' },
];

// The outfit: which kind and which of its designs, its colours (the
// design's own unless chosen), headgear, and the fists.
// The pickers offer the design's own colour and every named cloth colour.
const PICKER_COLORS = { design: null, ...CLOTH_COLORS };
const colorName = (hex) => (hex ? Object.keys(PICKER_COLORS).find((name) => PICKER_COLORS[name] === hex) ?? 'design' : 'design');
const outfitField = (inputs) => (inputs.outfit ??= { kind: 'boxing', design: 0 });
// Every outfit's sets by `kind/set`, named (a set no builder offers, Level Mode's own, is shown when worn).
const SET_NAMES = Object.fromEntries(OUTFIT_KEYS.flatMap((kind) => outfitSets(kind).map((set) => [`${kind}/${set.key}`, set.name])));
/** The helmet slot's options: the set's own, none, and every helm offered, by tier (outfits.js helmChoicesByTier), lightest first. */
function fillHelmOptions(select) {
  select.replaceChildren(keyedOption('builder.helmOwn', 'own'), keyedOption('builder.noHelmet', 'none'), ...helmChoicesByTier().map(([tier, group]) => {
    const optgroup = document.createElement('optgroup');
    optgroup.label = t(`builder.tier.${tier}`);
    optgroup.append(...group.map((helm) => nameOption(helm.name, helm.key, { suffix: ` (${helm.kg.toFixed(1)} kg)` })));
    return optgroup;
  }));
}
/** The arm slot's options: the set's own, none, and every arm guard offered, by tier (outfits.js armChoicesByTier), lightest first. */
function fillArmOptions(select) {
  select.replaceChildren(keyedOption('builder.armsOwn', 'own'), keyedOption('builder.noArms', 'none'), ...armChoicesByTier().map(([tier, group]) => {
    const optgroup = document.createElement('optgroup');
    optgroup.label = t(`builder.tier.${tier}`);
    optgroup.append(...group.map((arms) => nameOption(arms.name, arms.key, { suffix: ` (${arms.kg.toFixed(1)} kg)` })));
    return optgroup;
  }));
}
/** An option whose words are a UI key (src/i18n/ui-builder.js): renamed on a switch by translatePage. */
function keyedOption(key, value) {
  const option = new Option(t(key), value);
  option.dataset.i18n = key;
  return option;
}
/** A field's choice: a proper name (a style, a set) in the names catalogue, a word in the builder's own table, or as it is. */
function fieldOption(field, option) {
  if (field.optionKey) return keyedOption(`${field.optionKey}.${option}`, option);
  const english = field.names?.[option] ?? option;
  return field.proper ? nameOption(english, option) : new Option(english, option);
}
/** The set picker's options: every set the builders offer, under its faction. */
function fillSetOptions(select) {
  const sets = pickableSets();
  select.replaceChildren(...FACTION_KEYS.map((faction) => {
    const group = nameOption(FACTIONS[faction].label, '', { group: true });
    group.append(...sets.filter((set) => set.faction === faction).map((set) => nameOption(set.name, `${set.kind}/${set.key}`)));
    return group;
  }).filter((group) => group.children.length));
}
const OUTFIT_FIELDS = [
  {
    // The set worn (outfitsets.js): `kind/set`, offered under the factions (fillSetOptions); its first design put on.
    key: 'set', label: 'Outfit', options: [], names: SET_NAMES, proper: true,
    get: (inputs) => `${outfitOf(inputs).kind}/${outfitOf(inputs).set}`,
    set: (inputs, value) => {
      const [kind, set] = value.split('/');
      const changed = kind !== outfitOf(inputs).kind;
      Object.assign(outfitField(inputs), { kind, design: firstDesignOf(kind, set), colors: changed ? randomColors(kind) : outfitField(inputs).colors });
      if (changed) inputs.accessories = defaultHeadgear(kind);
    },
  },
  {
    // The helmet slot: the set's own helm, none, or another kit's (outfits.js helmChoicesByTier), by tier (fillHelmOptions).
    key: 'helm', label: 'Helmet', options: [], names: null,
    get: (inputs) => helmSlotOf(inputs), set: (inputs, value) => setHelmSlot(inputs, value),
  },
  {
    // The arm slot: the set's own arm guard, none, or another kit's (outfits.js armChoices), by tier (fillArmOptions); shown
    // only for a body whose arms are a piece of their own (armSlotOpen).
    key: 'arms', label: 'Arm guard', options: [], names: null,
    get: (inputs) => armSlotOf(inputs), set: (inputs, value) => setArmSlot(inputs, value),
  },
  {
    // A finish of the set: its colours, crest, lacing; the same stats.
    key: 'design', label: 'Finish', options: ['0', '1', '2'], names: null,
    get: (inputs) => String(outfitField(inputs).design ?? 0), set: (inputs, value) => { outfitField(inputs).design = Number(value); },
  },
  {
    // The metal's finish and its decoration over any finish (outfits.js STEEL_FINISHES, ARMOUR_DECOR), where the kit offers
    // them (filled per outfit: fillCornerForm).
    key: 'steel', label: 'Steel', options: [], names: null,
    get: (inputs) => outfitField(inputs).steel ?? 'own', set: (inputs, value) => { inputs.outfit = withFinish(outfitField(inputs), 'steel', value); },
  },
  {
    key: 'decor', label: 'Decoration', options: [], names: null,
    get: (inputs) => outfitField(inputs).decor ?? 'none', set: (inputs, value) => { inputs.outfit = withFinish(outfitField(inputs), 'decor', value); },
  },
  {
    key: 'top', label: 'Top', options: Object.keys(PICKER_COLORS), optionKey: 'builder.c',
    get: (inputs) => colorName(outfitField(inputs).colors?.top), set: (inputs, value) => { outfitField(inputs).colors = { ...outfitField(inputs).colors, top: PICKER_COLORS[value] ?? undefined }; outfitField(inputs).handColors = true; },
  },
  {
    key: 'bottom', label: 'Legs', options: Object.keys(PICKER_COLORS), optionKey: 'builder.c',
    get: (inputs) => colorName(outfitField(inputs).colors?.bottom), set: (inputs, value) => { outfitField(inputs).colors = { ...outfitField(inputs).colors, bottom: PICKER_COLORS[value] ?? undefined }; outfitField(inputs).handColors = true; },
  },
  {
    // What the outfit offers for the head; filled in per outfit (see fillCornerForm).
    key: 'headgear', label: 'Headgear', options: Object.keys(HEADGEAR).concat('none'),
    get: (inputs) => (inputs.accessories ?? [])[0] ?? 'none',
    set: (inputs, value) => { inputs.accessories = value === 'none' ? [] : [value]; },
  },
  {
    key: 'fists', label: 'Fists', options: ['outfit', 'bare', 'gloved'], optionKey: 'builder.o',
    get: (inputs) => (inputs.gloves === undefined ? 'outfit' : inputs.gloves ? 'gloved' : 'bare'),
    set: (inputs, value) => { if (value === 'outfit') delete inputs.gloves; else inputs.gloves = value === 'gloved'; },
  },
];

/** Which of a side's fighters the form is showing: one entry per fighter on the side. */
function fillMemberPicker(corner) {
  if (corner === 'hero') return;
  const picker = $(`#build-${corner} .member`);
  const size = state.teamSizes[corner];
  picker.closest('label').hidden = size < 2;
  picker.replaceChildren(...state.rosters[corner].slice(0, size).map((fighter, index) => new Option(`${index + 1} · ${tname(fighter.name)}${isMounted(fighter) ? t('unit.mounted') : ''}${index === 0 ? t('builder.lead') : ''}`, String(index))));
  picker.value = String(state.editing[corner]);
}

function buildCornerForm(corner) {
  const form = $(`#build-${corner}`);
  form.querySelector('.member').addEventListener('change', (changed) => {
    state.editing[corner] = Number(changed.target.value);
    fillCornerForm(corner);
  });
  // A faction first, then a character of it (pickgroups.js: the presets and the roster's warriors); the level character
  // also has the Dunnottar cast, the Forger first.
  const presetSelect = form.querySelector('.preset');
  const groupSelect = form.querySelector('.preset-group');
  // The faction chosen's emblem beside its list (emblems.js: an option cannot show a picture).
  const badge = Object.assign(document.createElement('span'), { className: 'preset-emblem' });
  groupSelect.before(badge);
  const showBadge = () => badge.replaceChildren(...[factionEmblem(groupSelect.value)].filter(Boolean));
  const characters = builderCharacters();
  const levelGroup = corner === 'hero' ? [{ group: 'level', option: keyedOption('builder.dunnottarCast', 'level') }] : [];
  // My fighters (savedsetups.js savedFighters: made, copied or saved in Deadliest Warrior or here), first.
  const mineGroup = keyedOption('builder.mine', 'mine');
  // (Two levels, factions.js: each region a group, its factions under it.)
  groupSelect.replaceChildren(mineGroup, ...levelGroup.map((each) => each.option), ...REGION_KEYS.map((region) => {
    const group = nameOption(FACTION_REGIONS[region].label, '', { group: true });
    group.append(...politiesIn(region).filter((faction) => characters.some((character) => character.faction === faction)).map((faction) => nameOption(POLITIES[faction].label, faction)));
    return group;
  }).filter((group) => group.children.length));
  const membersOf = (group) => (group === 'level'
    ? Object.entries(LEVEL_PRESETS).map(([key, preset]) => ({ key: `level:${key}`, name: preset.name }))
    : group === 'mine' ? savedFighters().map(({ name }) => ({ key: `mine:${name}`, name, own: true }))
      : characters.filter((character) => character.faction === group));
  // (A kept fighter's name is the player's own: shown as typed, not looked up among the names catalogue.)
  const fillPresets = (group) => {
    const members = membersOf(group);
    presetSelect.replaceChildren(...(members.length ? members.map((character) => (character.own ? new Option(character.name, character.key) : nameOption(character.name, character.key))) : [Object.assign(keyedOption('builder.mineNone', ''), { disabled: true })]));
  };
  const keptNamed = (key) => savedFighters().find(({ name }) => `mine:${name}` === key)?.fighter ?? null;
  const presetOf = (inputs) => {
    const levelKey = corner === 'hero' ? Object.keys(LEVEL_PRESETS).find((key) => LEVEL_PRESETS[key].name === inputs.name) : null;
    if (levelKey) return `level:${levelKey}`;
    // (Among My fighters only while they are the list shown: a kept fighter may share a roster man's name.)
    const mine = groupSelect.value === 'mine' ? membersOf('mine').find((each) => keptNamed(each.key)?.inputs.name === inputs.name)?.key : null;
    return mine ?? characters.find((character) => character.name === inputs.name)?.key ?? null;
  };
  const groupOf = (key) => (key.startsWith('level:') ? 'level' : key.startsWith('mine:') ? 'mine' : characters.find((character) => character.key === key).faction);
  const applyPreset = (key) => {
    const level = key.startsWith('level:');
    const kept = key.startsWith('mine:') ? keptNamed(key) : null;
    if (key.startsWith('mine:') && !kept) return;
    // (A kept fighter comes as he was kept: his colours and whether he rides his own.)
    const chosen = level ? levelPreset(key.slice(6)) : kept ? normaliseInputs({ ...structuredClone(kept.inputs), look: { ...DEFAULT_LOOK, ...kept.inputs.look }, mounted: kept.mounted }) : normaliseInputs(structuredClone(characters.find((character) => character.key === key).inputs));
    if (kept) {
      setCurrent(corner, chosen);
      fillCornerForm(corner);
      return;
    }
    if (!level) shuffleColors(chosen);
    // The slot keeps its choice to ride (if the new man's kit rides).
    if (corner !== 'hero' && current(corner).mounted) chosen.mounted = true;
    setCurrent(corner, chosen);
    fillCornerForm(corner);
  };
  // Shown as the fighter is (also after a fighter code is loaded); one of his own making keeps the faction last shown.
  form.syncPreset = (inputs) => {
    const key = presetOf(inputs);
    const group = key ? groupOf(key) : groupSelect.value || groupSelect.options[0]?.value;
    groupSelect.value = group;
    fillPresets(group);
    showBadge();
    if (!key) presetSelect.prepend(keyedOption('builder.ownPick', ''));
    presetSelect.value = key ?? '';
  };
  groupSelect.addEventListener('change', () => {
    showBadge();
    const first = membersOf(groupSelect.value)[0];
    if (first) applyPreset(first.key);
    else fillPresets(groupSelect.value);
  });
  // The unit roster as a picker (unitrosterview.js): a unit's build copied into this fighter, as a character picked above is
  // (the slot keeps its choice to ride, if the new man's kit rides).
  const copyUnit = document.createElement('button');
  copyUnit.type = 'button';
  copyUnit.className = 'browse-armour browse-units';
  copyUnit.dataset.i18n = 'roster.units.browse';
  copyUnit.textContent = t('roster.units.browse');
  copyUnit.addEventListener('click', () => openUnitRoster({
    portrait,
    onPick: (entry) => {
      const chosen = normaliseInputs(structuredClone(entry.inputs));
      if (corner !== 'hero' && current(corner).mounted) chosen.mounted = true;
      setCurrent(corner, chosen);
      fillCornerForm(corner);
    },
  }));
  presetSelect.closest('label').after(copyUnit);
  // Save to My fighters: the fighter as built here, kept beside those made in Deadliest Warrior.
  const saveButton = Object.assign(document.createElement('button'), { type: 'button', className: 'save-fighter' });
  labelKeyed(saveButton, 'builder.saveFighter');
  saveButton.addEventListener('click', () => {
    const inputs = current(corner);
    const name = saveFighter({ inputs, title: inputs.name, faction: polityOfMan(inputs) ?? null, mounted: isMounted(inputs) });
    labelKeyed(saveButton, name ? 'builder.savedFighter' : 'muster.set.cantSave');
    setTimeout(() => labelKeyed(saveButton, 'builder.saveFighter'), 2500);
  });
  form.querySelector('.share').append(saveButton);
  presetSelect.addEventListener('change', () => { if (presetSelect.value) applyPreset(presetSelect.value); });
  const fields = form.querySelector('.fields');
  fields.replaceChildren(...FIELDS.map((field) => {
    const row = document.createElement('label');
    row.className = 'field';
    row.innerHTML = `<span data-i18n="builder.f.${field.key}">${t(`builder.f.${field.key}`)}</span>`;
    const input = field.type === 'select' ? document.createElement('select') : document.createElement('input');
    if (field.type === 'select') input.append(...field.options.map((option) => fieldOption(field, option)));
    else Object.assign(input, { type: 'range', min: field.min, max: field.max, step: field.step });
    input.dataset.key = field.key;
    const value = document.createElement('output');
    row.append(input, value);
    input.addEventListener('input', () => {
      current(corner)[field.key] = field.type === 'range' ? Number(input.value) : input.value;
      if (field.key === 'age') regreyHair(current(corner));
      fillCornerForm(corner);
    });
    return row;
  }));
  // An `inline` field joins the row before it (its label, its choice; the two values' outputs stay, empty and hidden).
  for (const [index, field] of FIELDS.entries()) {
    if (!field.inline) continue;
    const row = fields.children[index];
    const before = row.previousElementSibling;
    before.classList.add('pair-row');
    before.append(...row.childNodes);
    row.remove();
  }
  const looks = form.querySelector('.looks');
  looks.replaceChildren(...LOOK_FIELDS.map((field) => {
    const row = document.createElement('label');
    row.className = 'look-field';
    row.innerHTML = `<span data-i18n="builder.f.${field.key}">${t(`builder.f.${field.key}`)}</span>`;
    const select = document.createElement('select');
    select.append(...field.options.map((option) => fieldOption(field, option)));
    select.dataset.look = field.key;
    // The style under its kind of weapon (pickgroups.js): the kind picked first, then the style; a new kind takes its first.
    if (field.key === 'style') {
      row.classList.add('style-pick');
      const kindSelect = document.createElement('select');
      kindSelect.ariaLabel = t('builder.weaponKind');
      kindSelect.dataset.i18nAria = 'builder.weaponKind';
      kindSelect.append(...WEAPON_KINDS.filter((kind) => field.options.some((key) => weaponCategoryOf(key) === kind.key))
        .map((kind) => keyedOption(`builder.kind.${kind.key}`, kind.key)));
      const fillStyles = (kind) => select.replaceChildren(...field.options.filter((key) => weaponCategoryOf(key) === kind).map((key) => fieldOption(field, key)));
      form.syncStyle = (style) => {
        kindSelect.value = weaponCategoryOf(style);
        fillStyles(kindSelect.value);
      };
      kindSelect.addEventListener('change', () => {
        fillStyles(kindSelect.value);
        select.value = select.options[0].value;
        select.dispatchEvent(new Event('change'));
        fillCornerForm(corner);
      });
      const pair = document.createElement('span');
      pair.className = 'pick-pair';
      pair.append(kindSelect, select);
      row.append(pair);
      // The weapon roster as a picker (weaponrosterview.js): a weapon tapped there is fought with in the style shown if it
      // holds it, else the first that does, put on through the style choice as if picked in it.
      const browse = document.createElement('button');
      browse.type = 'button';
      browse.className = 'browse-armour browse-weapons';
      browse.dataset.i18n = 'roster.weapons.browse';
      browse.textContent = t('roster.weapons.browse');
      browse.addEventListener('click', (click) => {
        click.preventDefault();
        const held = STYLES[current(corner).style]?.weapon ?? null;
        openWeaponRoster({
          only: [...new Set(field.options.map((key) => STYLES[key].weapon).filter(Boolean))],
          chosen: held,
          onPick: (entry) => {
            const style = held === entry.key ? current(corner).style : field.options.find((key) => STYLES[key].weapon === entry.key);
            form.syncStyle(style);
            select.value = style;
            select.dispatchEvent(new Event('change'));
            fillCornerForm(corner);
          },
        });
      });
      row.append(browse);
    }
    select.addEventListener('change', () => {
      if (field.onInputs) current(corner)[field.key] = select.value;
      // A style worn on the back (`packed`: the flamethrower's tanks) puts its load on him, and takes it off when he changes style.
      if (field.key === 'style') packForStyle(current(corner));
      else current(corner).look = { ...DEFAULT_LOOK, ...current(corner).look, [field.key]: field.toValue ? field.toValue(select.value) : select.value };
      // The colour picked is his natural colour; the hair shown is that, greyed for his age.
      if (field.key === 'hairColor') {
        current(corner).look.hairNatural = current(corner).look.hairColor;
        regreyHair(current(corner));
      }
    });
    if (!select.parentElement) row.append(select);
    return row;
  }));
  // Where he is from and his skin, after his style: the character creator's choices (menu.js), in the grid's own rows.
  looks.children[0].after(originRow(corner), skinRow(corner));
  // His face shaped bone by bone: the face customizer of Settings (faceui/), the face chosen there put on him.
  looks.append(faceRow(corner));
  // Gear: only shown for a fighter in street clothes.
  const outfit = document.createElement('div');
  outfit.className = 'looks outfit';
  outfit.replaceChildren(...OUTFIT_FIELDS.map((field) => {
    const row = document.createElement('label');
    row.className = 'look-field';
    row.innerHTML = `<span data-i18n="builder.f.${field.key}">${t(`builder.f.${field.key}`)}</span>`;
    const select = document.createElement('select');
    select.append(...field.options.map((option) => fieldOption(field, option)));
    select.dataset.outfit = field.key;
    select.addEventListener('change', () => {
      field.set(current(corner), select.value);
      fillCornerForm(corner);
    });
    row.append(select);
    return row;
  }));
  looks.after(outfit);
  fillSetOptions(outfit.querySelector('[data-outfit="set"]'));
  fillHelmOptions(outfit.querySelector('[data-outfit="helm"]'));
  fillArmOptions(outfit.querySelector('[data-outfit="arms"]'));
  outfit.querySelector('[data-outfit="set"]').closest('label').classList.add('set-row');
  // The set worn: its picture and name, its description and stats in a pop-up (filled by fillCornerForm).
  const card = document.createElement('div');
  card.className = 'set-slot';
  // The armour roster as a picker (armourrosterview.js): a set tapped there is put on through the set choice, as if picked in it.
  const browse = document.createElement('button');
  browse.type = 'button';
  browse.className = 'browse-armour';
  browse.dataset.i18n = 'roster.armour.browse';
  browse.textContent = t('roster.armour.browse');
  browse.addEventListener('click', () => {
    const select = outfit.querySelector('[data-outfit="set"]');
    openArmourRoster({
      portrait: (kind, key) => portrait(`set:${kind}/${key}`, setModel(kind, key)),
      chosen: select.value,
      onPick: (entry) => { select.value = entry.id; select.dispatchEvent(new Event('change')); },
    });
  });
  outfit.append(card, browse);
  form.querySelector('.copy').addEventListener('click', async () => {
    const code = btoa(unescape(encodeURIComponent(JSON.stringify(fighterFile(current(corner))))));
    const box = form.querySelector('.code');
    box.value = code;
    try {
      await navigator.clipboard.writeText(code);
      labelKeyed(form.querySelector('.copy'), 'builder.copied');
    } catch {
      box.select();
    }
  });
  form.querySelector('.load').addEventListener('click', () => {
    try {
      const file = JSON.parse(decodeURIComponent(escape(atob(form.querySelector('.code').value.trim()))));
      if (!isFighterKind(file.kind)) throw new Error('not a fighter file');
      setCurrent(corner, normaliseInputs({ ...file.inputs, look: { ...DEFAULT_LOOK, ...file.inputs.look } }));
      fillCornerForm(corner);
    } catch {
      form.querySelector('.code').value = t('builder.badCode');
    }
  });
  form.querySelector('.mount-check').addEventListener('change', (changed) => {
    current(corner).mounted = changed.target.checked;
    fillMemberPicker(corner);
    fillCornerForm(corner);
    refreshMountButton();
  });
  form.querySelector('.name-input').addEventListener('input', (typed) => {
    current(corner).name = typed.target.value || 'Fighter';
    fillMemberPicker(corner);
  });
  fillCornerForm(corner);
}

// ---- Origin and skin in the builder form (faceregions.js) ----------------------------------------------------
// As in the character creator: the photo faces of his sex by continent, or "from the kit" (no `look.faceRegion`: cast as his kit's
// men are); choosing one resets his skin to its tone. The Skin slider moves his shade (skintones.js) within his origin's range
// (toneSpan), settling the origin shown if it was the kit's. With drawn faces (#faces=off) there is no origin: the whole ladder.
const lookOfCorner = (corner) => (current(corner).look = { ...DEFAULT_LOOK, ...current(corner).look });
/** The origin his kit gives him (shown as "from the kit"), among the faces of his sex. */
const kitOrigin = (inputs, regions) => originOf({ ...inputs, faceRegion: undefined, look: { ...inputs.look, faceRegion: undefined } }, regions, outfitOf(inputs).faceRegion);
function originRow(corner) {
  const row = document.createElement('label');
  row.className = 'look-field';
  row.innerHTML = `<span data-i18n="builder.f.origin">${t('builder.f.origin')}</span>`;
  const select = document.createElement('select');
  select.dataset.look = 'faceRegion';
  select.addEventListener('change', () => {
    const look = lookOfCorner(corner);
    if (select.value) {
      look.faceRegion = select.value;
      setShade(look, toneShade(regionTone(select.value)));
    } else {
      delete look.faceRegion;
      delete look.skinShade;
    }
    fillCornerForm(corner);
  });
  row.append(select);
  return row;
}
function skinRow(corner) {
  const row = document.createElement('label');
  row.className = 'look-field';
  row.innerHTML = `<span data-i18n="builder.f.skin">${t('builder.f.skin')}</span>`;
  const input = Object.assign(document.createElement('input'), { type: 'range', step: 0.05, className: 'tone' });
  input.dataset.look = 'skinShade';
  input.setAttribute('aria-label', t('builder.f.skin'));
  input.dataset.i18nAria = 'builder.f.skin';
  input.addEventListener('input', () => {
    const inputs = current(corner);
    const look = lookOfCorner(corner);
    const regions = photoFaceRegions(inputs.sex);
    if (regions && hasOrigin(inputs) && !look.faceRegion) look.faceRegion = kitOrigin(inputs, regions);
    setShade(look, Number(input.value));
    fillCornerForm(corner);
  });
  row.append(input);
  return row;
}
// ---- His own face in the builder form (faceui/) ----------------------------------------------------------------
// The character creator's Shape the face, for a sandbox fighter: the face customizer (menus.faces, the one Settings opens) over
// the builder, started from his face (else the one kept in this browser), and Use this face puts it on him as `look.faceCustom`
// (with the hair chosen there); Back leaves him as he was. Take off goes back to the face his origin deals him.
function faceRow(corner) {
  const row = document.createElement('div');
  row.className = 'look-field face-pick';
  row.innerHTML = `<span data-i18n="builder.f.faceCustom">${t('builder.f.faceCustom')}</span>`;
  const shape = Object.assign(document.createElement('button'), { type: 'button', className: 'face-shape' });
  const off = Object.assign(document.createElement('button'), { type: 'button', className: 'face-off' });
  shape.addEventListener('click', () => shapeCornerFace(corner));
  off.addEventListener('click', () => {
    delete lookOfCorner(corner).faceCustom;
    fillCornerForm(corner);
  });
  const pair = document.createElement('span');
  pair.className = 'face-pair';
  pair.append(shape, off);
  row.append(pair);
  return row;
}
function fillFaceRow(form, inputs) {
  const own = Boolean(inputs.look?.faceCustom);
  const shape = form.querySelector('.face-shape');
  if (!shape) return;
  labelKeyed(shape, own ? 'face.customOn' : 'face.custom');
  shape.classList.toggle('on', own);
  const off = form.querySelector('.face-off');
  labelKeyed(off, 'builder.faceOff', 'face.customOff');
  off.hidden = !own;
}
function shapeCornerFace(corner) {
  const inputs = current(corner);
  const builder = $(corner === 'hero' ? '#hero-builder' : '#builder');
  builder.hidden = true;
  const back = () => {
    menus.close();
    builder.hidden = false;
    fillCornerForm(corner);
  };
  menus.faces({
    face: inputs.look?.faceCustom ?? readFaceStore()?.face ?? null, sex: inputs.sex, hair: inputs.look?.hairStyle ?? null, onBack: back,
    // (The hair chosen there is his own: not dealt by his people's custom, haircustoms.js.)
    onUse: (face, hair) => {
      Object.assign(lookOfCorner(corner), { faceCustom: face }, hair ? { hairStyle: hair, hairDealt: false } : {});
      back();
    },
  });
}

function fillOriginRows(form, inputs) {
  // (An animal or a machine has no origin and no human skin: both rows hidden, nothing cast from its coat's colour.)
  const person = hasOrigin(inputs);
  form.querySelector('[data-look="skinShade"]').closest('label').hidden = !person;
  const regions = person ? photoFaceRegions(inputs.sex) : null;
  if (!person && inputs.look) delete inputs.look.faceRegion;
  inputs.look = settleOrigin({ ...DEFAULT_LOOK, ...inputs.look }, regions);
  const select = form.querySelector('[data-look="faceRegion"]');
  select.closest('label').hidden = !regions;
  const own = [inputs.look.faceRegion ?? []].flat()[0] ?? null;
  const kit = regions ? kitOrigin(inputs, regions) : null;
  if (regions) {
    select.replaceChildren(new Option(t('builder.fromKit', { region: tname(regionName(kit)) }), ''), ...REGION_ORIGINS.map((group) => {
      const optgroup = nameOption(group.label, '', { group: true });
      optgroup.append(...Object.keys(group.regions).filter((region) => regions.includes(region)).map((region) => nameOption(group.regions[region], region)));
      return optgroup;
    }).filter((optgroup) => optgroup.children.length));
    select.value = own ?? '';
  } else select.replaceChildren();
  const origin = regions ? own ?? kit : null;
  const [low, high] = toneSpan(origin);
  const skin = form.querySelector('[data-look="skinShade"]');
  Object.assign(skin, { min: low, max: high });
  // His own shade once the origin is his, else (cast from his kit) the composite's, which is the origin's tone.
  skin.value = !origin || own ? skinShadeOf(origin, inputs.look) : toneShade(regionTone(origin));
  skin.style.setProperty('--tone-track', shadeGradient(low, high));
  skin.title = shadeTone(Number(skin.value)).replace(/([A-Z])/g, ' $1').toLowerCase();
}

/** A select showing a value; one the list does not offer (the Forger's own style and kit) is added to it. */
function showValue(select, value, names) {
  if (![...select.options].some((option) => option.value === value)) select.append(nameOption(`${names?.[value] ?? OUTFITS[value]?.label ?? STYLES[value]?.label ?? value}`, value));
  select.value = value;
}

function fillCornerForm(corner) {
  const form = $(`#build-${corner}`);
  const inputs = current(corner);
  fillMemberPicker(corner);
  // A level's fighters are tuned, not swapped for a preset.
  form.querySelector('.preset').closest('label').hidden = corner !== 'hero' && Boolean(state.scenario);
  form.syncPreset?.(inputs);
  form.syncStyle?.(inputs.style ?? 'boxing');
  const outfit = form.querySelector('.outfit');
  // The design names follow the outfit chosen.
  const kind = outfitOf(inputs).kind;
  // One design picked per outfit: the choice shows only when there are more.
  const designSelect = outfit.querySelector('[data-outfit="design"]');
  // The finishes of the set worn (its designs).
  const set = outfitSets(kind).find((each) => each.key === outfitOf(inputs).set);
  const offered = OUTFITS[kind].designs.map((design, index) => [design, index]).filter(([design, index]) => set.designs.includes(index) && (!design.levelOnly || index === outfitOf(inputs).design));
  designSelect.replaceChildren(...offered.map(([design, index]) => nameOption(design.label, String(index))));
  designSelect.closest('label').hidden = offered.length < 2;
  // The arm slot, only where the body's arms are a piece of their own.
  outfit.querySelector('[data-outfit="arms"]').closest('label').hidden = !armSlotOpen(kind, outfitOf(inputs).design);
  // Headgear this outfit allows; anything else is taken off.
  const headOptions = headgearOptions(kind);
  if (!headOptions.includes((inputs.accessories ?? [])[0] ?? 'none')) inputs.accessories = [];
  outfit.querySelector('[data-outfit="headgear"]').replaceChildren(...headOptions.map((option) => (option === 'none' ? keyedOption('builder.o.none', option) : nameOption(HEADGEAR[option].label, option))));
  // The steels and decorations this kit offers; none: the pickers hidden.
  for (const [key, choices] of Object.entries(finishOptions(kind))) {
    const select = outfit.querySelector(`[data-outfit="${key}"]`);
    select.replaceChildren(...(choices ?? []).map(([value, label]) => nameOption(label, value)));
    select.closest('label').hidden = !choices;
  }
  for (const field of OUTFIT_FIELDS) showValue(outfit.querySelector(`[data-outfit="${field.key}"]`), field.get(inputs), field.names);
  const slot = outfit.querySelector('.set-slot');
  const shown = `${kind}/${set.key}/${helmSlotOf(inputs)}/${armSlotOf(inputs)}`;
  if (slot.dataset.set !== shown) {
    slot.dataset.set = shown;
    const card = wornCard(inputs, buildBody(inputs).bodyMassKg);
    const picture = () => portrait(`set:${kind}/${set.key}`, setModel(kind, set.key));
    const tile = setCardElement(card, picture, { tile: true, tag: 'button' });
    const pick = withInfo(tile, () => setCardElement(card, picture), t('builder.storyOf', { name: tname(card.name) }));
    pick.classList.add('worn');
    tile.onclick = pick.openInfo;
    slot.replaceChildren(pick);
  }
  form.querySelector('.name-input').value = inputs.name;
  // Mounted is each fighter's own, and only if his kit rides (levels have no horses).
  const rides = canRide(inputs);
  const mount = form.querySelector('.mount-check');
  form.querySelector('.mount-row').hidden = corner === 'hero' || Boolean(state.scenario);
  // (A robot dog is its chassis, never on foot: boltedOn.)
  const bolted = boltedOn(inputs);
  mount.disabled = !rides || bolted;
  mount.checked = isMounted(inputs);
  const horse = mountOf(inputs);
  form.querySelector('.mount-note').textContent = !rides ? t('builder.noRide') : bolted ? tname(breedOf(horse.breed).label) : mount.checked ? (horse.barding === 'bare' ? tname(breedOf(horse.breed).label) : t('builder.barding', { breed: tname(breedOf(horse.breed).label), barding: tname(horse.barding) })) : t('builder.onFoot');
  labelKeyed(form.querySelector('.copy'), 'builder.copyCode');
  for (const field of FIELDS) {
    const input = form.querySelector(`[data-key="${field.key}"]`);
    if (field.type === 'range') inputs[field.key] = Math.min(field.max, Math.max(field.min, inputs[field.key]));
    input.value = inputs[field.key];
    input.nextElementSibling.textContent = field.format ? field.format(inputs[field.key]) : field.unit ? `${inputs[field.key]} ${field.unit}` : '';
  }
  fillOriginRows(form, inputs);
  fillFaceRow(form, inputs);
  const look = { ...DEFAULT_LOOK, ...inputs.look };
  for (const field of LOOK_FIELDS) {
    const value = field.onInputs ? inputs[field.key] ?? 'boxing' : field.key === 'hairColor' ? look.hairNatural ?? look.hairColor : look[field.key];
    showValue(form.querySelector(`[data-look="${field.key}"]`), field.fromValue ? field.fromValue(value) : value, field.names);
  }
  const body = buildBody(inputs);
  const stats = deriveStats(body);
  const kg = (value) => (value > 0 ? `${Math.round(value)} kg` : t('builder.d.cannot'));
  const rows = [
    ['weight', `${stats.weight.toFixed(1)} kg`], ['bodyFat', `${(stats.bodyFat * 100).toFixed(1)}%`], ['bmi', stats.bmi.toFixed(1)],
    ['lean', `${stats.lean.toFixed(1)} kg`], ['resting', `${Math.round(stats.rmr)} kcal`], ['arm', `${Math.round(stats.arm)} cm`],
    ['bone', stats.tScore.toFixed(1)], ['squat', kg(stats.squat)], ['bench', kg(stats.bench)],
    ['grip', `${Math.round(stats.grip)} kg`], ['sprint', Number.isFinite(stats.sprint) ? `${stats.sprint.toFixed(2)} s` : t('builder.d.cannot')], ['impact', `${Math.round(stats.impact)} J`],
    ['reach', `${Math.round(body.reach * 100)} cm`], ['punch', `${Math.round(body.motorForce[7])} N`], ['chin', `${body.chin.toFixed(2)} m/s`],
  ];
  form.querySelector('.derived').innerHTML = rows.map(([label, value]) => `<div><span>${t(`builder.d.${label}`)}</span><b>${value}</b></div>`).join('');
  if (corner === 'hero') heroPreviewSoon();
}

// ---- Levels -------------------------------------------------------------------

/**
 * The builder edits whichever fighters are on: the sandbox's own two, or a
 * level's. A level's are kept as tuned until the page is reloaded, so the
 * tuning survives going back to the ring and returning.
 */
function chooseLevel(key, setup = null) {
  runSteps(chooseLevelSteps(key, setup));
}

function* chooseLevelSteps(key, setup = null) {
  if (!state.scenario) state.sandboxRosters = state.rosters;
  // A battle set up by the player (muster.js): his armies and the man he plays; else the level's own, its first men leading.
  state.muster = key && setup ? setup : null;
  state.lead = { red: 0, blue: 0, ...(state.muster?.lead ? { [state.muster.lead.corner]: state.muster.lead.index } : {}) };
  if (key) {
    const scenario = battleNamed(key, setup);
    // A level with a whole cast is made fresh each visit, at its own sizes (a set-up one is the player's, as he left it).
    if (state.muster) state.levelRosters[key] = { red: structuredClone(state.muster.cast.red), blue: structuredClone(state.muster.cast.blue) };
    else if (scenario.cast) state.levelRosters[key] = scenario.cast(Math.random);
    state.levelRosters[key] ??= Object.fromEntries(scenarioFighters(scenario).map(({ inputs, corner }) => [corner, [inputs]]));
    state.rosters = state.levelRosters[key];
    if (scenario.cast) for (const corner of ['red', 'blue']) state.teamSizes[corner] = state.rosters[corner].length;
    // A battle's man played, where the player chose none (muster.js lead): his side's general (sidegeneral.js), as the AI's is.
    if (scenario.cast && !scenario.stage) for (const corner of ['red', 'blue']) if (state.muster?.lead?.corner !== corner) state.lead[corner] = Math.max(0, defaultGeneralIndex(state.rosters[corner].slice(0, state.teamSizes[corner])));
  } else state.rosters = state.sandboxRosters;
  state.scenario = key;
  refreshBuilder();
  state.paused = false;
  labelKeyed($('#pause'), 'fight.pause');
  yield* newBoutSteps();
}

/** Rosters filled to size, the fighter being edited kept in range, both forms redrawn. */
function refreshBuilder() {
  const scenario = levelNow();
  for (const corner of ['red', 'blue']) {
    ensureRoster(corner, scenario);
    state.editing[corner] = Math.min(state.editing[corner], state.teamSizes[corner] - 1);
    $(`#team-${corner}`).value = String(state.teamSizes[corner]);
    fillCornerForm(corner);
  }
  if (scenario) {
    delete $('#builder h1').dataset.i18n;
    $('#builder h1').textContent = t('builder.titleOf', { title: tname(scenario.title) });
  } else labelKeyed($('#builder h1'), 'builder.title');
}

// ---- Setups: everything in the fight, as JSON to keep and load again ----------

// (The setup file kinds: src/filekinds.js.)

/** The whole fight as set up: the place, both sides' sizes and every fighter on them. */
function setupFile() {
  const side = (corner) => state.rosters[corner].slice(0, state.teamSizes[corner]).map((inputs) => ({
    ...inputs,
    // Whether he rides: his own choice, written only where it is so.
    mounted: isMounted(inputs) ? true : undefined,
    // The weight the body settles at, for reading (and for a level's file); calories are what set it.
    weightKg: Math.round(buildBody(inputs).massKg * 10) / 10,
  }));
  return { kind: SETUP_KIND, version: 1, level: state.scenario, teams: { red: side('red'), blue: side('blue') } };
}

function loadSetup(file) {
  if (!isSetupKind(file?.kind) || !file.teams?.red?.length || !file.teams?.blue?.length) throw new Error('not a setup');
  if (file.level && !SCENARIOS[file.level]) throw new Error(`no level called ${file.level}`);
  if ((file.level ?? null) !== state.scenario) chooseLevel(file.level ?? null);
  const fighter = (entry) => {
    const { weightKg, ...inputs } = entry;
    return normaliseInputs({ ...inputs, look: { ...DEFAULT_LOOK, ...inputs.look } });
  };
  // Each fighter's own Mounted; an older file's side-level one is given to the riders of that side.
  const teams = mountedTeams(file);
  state.rosters = { red: teams.red.map(fighter), blue: teams.blue.map(fighter) };
  if (state.scenario) state.levelRosters[state.scenario] = state.rosters;
  for (const corner of ['red', 'blue']) {
    state.teamSizes[corner] = Math.min(50, state.rosters[corner].length);
    state.editing[corner] = 0;
  }
  refreshBuilder();
  newBout();
  askSide();
}

$('#copy-setup').addEventListener('click', async () => {
  const text = JSON.stringify(setupFile(), null, 2);
  const box = $('#setup-code');
  box.value = text;
  const button = $('#copy-setup');
  try {
    await navigator.clipboard.writeText(text);
    labelKeyed(button, 'builder.copied');
  } catch {
    box.select();
    labelKeyed(button, 'builder.selectCopy');
  }
  setTimeout(() => { labelKeyed(button, 'builder.copySetup'); }, 2500);
});
$('#load-setup').addEventListener('click', () => {
  const box = $('#setup-code');
  try {
    loadSetup(JSON.parse(box.value));
    labelKeyed($('#load-setup'), 'builder.loaded');
  } catch (error) {
    box.value = t('builder.badSetup', { error: error.message });
  }
  setTimeout(() => { labelKeyed($('#load-setup'), 'builder.loadSetup'); }, 2500);
});


$('#open-builder').addEventListener('click', () => {
  $('#builder').hidden = false;
  state.paused = true;
});
$('#close-builder').addEventListener('click', () => {
  $('#builder').hidden = true;
  state.paused = false;
  labelKeyed($('#pause'), 'fight.pause');
  newBout();
});

// ---- The parts of the game: the menus' fights, levels and the sandbox -----------

let goHome = () => {};

/** Show which part of the game is on: the footer keeps only what it uses. */
function setGame(game, next = null) {
  document.body.classList.remove('ghost-walk', 'sandbox-level', 'sandbox-real');
  if (state.game === 'sandbox' && game !== 'sandbox') state.sandbox = { rosters: state.rosters, teamSizes: { ...state.teamSizes }, place: state.place };
  if (game !== 'tutorial') {
    // Out of the yard, however he left it (finished, skipped, the menu): a next visit opens on the home screen.
    if (state.game === 'tutorial') markTutorialDone();
    tutorial.stop();
    delete document.body.dataset.tutorialStep;
    // (Out of the battle tutorial too, however he left it; entering it, it is begun again after this: enterBattleTutorialSteps.)
    leaveBattleTutorial();
  }
  if (game !== 'lastgate') lastGateView.hide();
  if (state.game === 'story' && game !== 'story') story.leave();
  // (Out of level mode, however he left it: a story interlude on its stage is over, and the story goes on: story/interlude.js stop.)
  if (state.game === 'level' && game !== 'level') interlude.stop();
  state.game = game;
  state.next = next;
  state.bench = null;
  labelKeyed($('#restart'), 'fight.restart');
  document.body.dataset.game = game;
  if (next?.textKey || !next?.text) labelKeyed($('#banner-again'), next?.textKey ?? 'fight.nextBout');
  else {
    delete $('#banner-again').dataset.i18n;
    $('#banner-again').textContent = next.text;
  }
  // Retry the same bout, beside a next that is something else (a new opponent); a next that is itself a retry stands alone.
  $('#banner-retry').hidden = !next || Boolean(next.retry);
  $('#builder').hidden = true;
  state.paused = false;
  labelKeyed($('#pause'), 'fight.pause');
  document.body.classList.remove('sheet');
  document.querySelector('#sheet-labels')?.replaceChildren();
}

/** A one-on-one (or any sides) from the menus: given fighters, in a given place. */
function match(setup) {
  runSteps(matchSteps(setup));
}

function* matchSteps({ red, blue, place, game, next, bench = null }) {
  setGame(game, next);
  state.bench = bench;
  state.scenario = null;
  state.muster = null;
  state.lead = { red: 0, blue: 0 };
  state.rosters = { red: red.map((inputs) => normaliseInputs(structuredClone(inputs))), blue: blue.map((inputs) => normaliseInputs(structuredClone(inputs))) };
  state.teamSizes = { red: red.length, blue: blue.length };
  state.editing = { red: 0, blue: 0 };
  state.place = place;
  yield* newBoutSteps();
  // A roster's Test bench is played as its red man at once (no side asked).
  if (bench) {
    state.sideAsked = true;
    takeSide('red');
  } else if (game !== 'home') askSide();
}

/**
 * A roster's Test bench (testbench.js: { player, opponents, posts, opponentMode, place }), fought as a Deadliest
 * Warrior bout is: the player the red man, played at once. `again` makes the next one (Test unit: a new opponent each time,
 * its Retry the same bout); without it the banner's button is the same bout again.
 */
function testBench(bench, again = null) {
  const setup = {
    red: [bench.player], blue: bench.opponents, place: bench.place, game: 'versus', label: t('bench.kicker'),
    bench: { posts: bench.posts ?? null, opponentMode: bench.opponentMode },
    next: again ? { text: t('bench.newOpponent'), run: () => testBench(again(), again) } : { textKey: 'fight.retry', retry: true, run: () => testBench(bench) },
  };
  return loadInto(matchLoadInfo(setup), () => matchSteps(setup));
}

// ---- Choosing a side ------------------------------------------------------------

/**
 * Which side the player takes, or to watch: asked once as a part of the game
 * is entered from the menus (kept for its rematches and next bouts), the
 * fight held still until it is answered.
 */
function askSide() {
  if (state.sideAsked) return;
  state.sideAsked = true;
  const pick = $('#side-pick');
  labelSides();
  pick.hidden = false;
  state.paused = true;
}

/** The side picker's two sides: who leads each, his faction and style (or how many), in the language in force. */
function labelSides() {
  const pick = $('#side-pick');
  for (const corner of ['red', 'blue']) {
    const team = state.world.fighters.filter((fighter) => fighter.corner === corner);
    const lead = leadOf(state.world.fighters, corner, state.lead[corner])?.body.inputs;
    if (!lead) continue;
    const faction = tname(POLITIES[polityOfMan(lead)]?.label ?? '');
    pick.querySelector(`[data-side="${corner}"]`).innerHTML = `<em>${t('fight.playAs')}</em><b>${tname(lead.name)}</b><span>${[faction, team.length > 1 ? t('fight.fighters', { n: team.length }) : tname(STYLES[lead.style]?.label)].filter(Boolean).join(SEP)}</span>`;
  }
}

$('#side-pick').addEventListener('click', (press) => {
  if (press.target.closest('.side-back')) {
    goHome();
    return;
  }
  const side = press.target.closest('button')?.dataset.side;
  if (!side) return;
  takeSide(side);
});

/** Play one side ('red' or 'blue') or watch ('watch'): the fight running again. */
function takeSide(side) {
  $('#side-pick').hidden = true;
  state.paused = false;
  labelKeyed($('#pause'), 'fight.pause');
  // The footer's own buttons do the switching (hidden in a battle, there in the sandbox).
  const button = side === 'watch' ? $('#modes button[data-value="watch"]') : $(`#modes button[data-value="play"]${side === 'blue' ? '[data-side="blue"]' : ':not([data-side])'}`);
  button.click();
  // Battle Mode: the world was made, behind the picker, with the general of the side played before (newBoutSteps: `general`
  // is state.playSide's lead). Taking the other side, it is made again for this one, so the man he plays is its general,
  // bumped and guarded, through the bout's own setup (a recording of it replays the same).
  const world = state.world;
  if (side !== 'watch' && world?.battleMode && !armedFor(world, side, state.lead[side] ?? 0)) {
    loadInto(nextLoadInfo(), function* rearm() {
      yield* newBoutSteps();
      state.paused = false;
    });
  }
}

/**
 * Back at the menus: no world built or drawn behind them (the user's call, 2026-11-30: the bout that ran behind every menu cost
 * a whole fight's simulation and drawing). The world left is let go for an empty one (what reads state.world finds one, with
 * nobody in it), its men's models freed, the scene put on the ring (render.js releaseOldPlaces then lets the Colosseum go and
 * keeps a battle's place as before); the frame loop draws and steps nothing while a menu is up (menuIdle), and the menus'
 * picture is the posters' (menubackdrop.js). The character creator's preview builds its one man when it opens (preview).
 */
function enterMenuIdle() {
  if (state.mode === 'play') $('#modes button[data-value="watch"]').click();
  // Back at the menus: the next part of the game entered asks for a side again.
  state.sideAsked = false;
  $('#side-pick').hidden = true;
  setGame('home');
  leaveStage();
  state.scenario = null;
  state.muster = null;
  state.recorder = null;
  state.world = createWorld([], { seed: state.seed });
  state.before = null;
  state.accumulator = 0;
  clearGore(scene);
  rebuildViews();
  setPlace(scene, 'ring', PLACE_ARENAS.ring);
  document.body.dataset.place = 'ring';
  document.body.classList.remove('sheet');
  state.finishedAt = null;
  state.eventCursor = 0;
  resetDrama(state.drama);
  resetChargeFeel();
  hideSummary();
  $('#banner').hidden = true;
  $('#log').replaceChildren();
  state.paused = true;
  menuBackdrop.update();
}

/** A menu up with nothing behind it to draw: the home and the screens from it, the story's screen; not the creator's preview (the wizard). */
const menuIdle = () => state.game === 'home' && document.body.dataset.overlay !== 'wizard';

// (Behind the creator too: its preview is only its box.)
const menuBackdrop = installMenuBackdrop($('.arena'), { shown: () => state.game === 'home' });

/** Into a battle: the level's own, or as set up (`setup`, muster.js); a setup that chose the man played goes straight to him. */
function enterLevel(key, setup = null) {
  runSteps(enterLevelSteps(key, setup));
}

function* enterLevelSteps(key, setup = null) {
  setGame('level', { text: t('fight.retry'), textKey: 'fight.retry', retry: true, run: () => chooseLevel(key, setup) });
  // (A setup that chose the man played: his side's general from the first, not a world made again once his side is taken.)
  if (setup?.lead) state.playSide = setup.lead.corner;
  yield* chooseLevelSteps(key, setup);
  if (!setup?.lead) {
    askSide();
    return;
  }
  state.sideAsked = true;
  takeSide(setup.lead.corner);
}

// ---- Story mode (src/story/storyview.js): a chapter's battle, the hero played ------------------------------------------

/**
 * A story battle's world (src/story/runner.js: a battle file's setup), shown and played as its hero: the man played is
 * `setup.player`; held still (`paused`) for the cards over it, or fighting.
 */
function enterStoryWorld(setup, { paused = false } = {}) {
  if (state.game !== 'story') setGame('story');
  leaveStage();
  state.scenario = null;
  state.muster = null;
  const corner = setup.fighters[setup.player]?.corner ?? 'red';
  state.playSide = corner;
  state.lead = { red: 0, blue: 0, [corner]: setup.fighters.slice(0, setup.player).filter((entry) => entry.corner === corner).length };
  state.world = createWorld(setup.fighters, setup.options);
  // (A chapter's battle of more than seventy men is fought as a large one: tableduel.js largeBattleOf; its budget the device's tier, detailload.js.)
  state.world.largeBattle = largeBattleOf(state.world);
  state.world.simQuality = pictureTier();
  // (The scene is the view's; a battle's `options.place` may be only its climate's key.)
  const place = setup.view?.scene ?? setup.options.place ?? 'field';
  // (A place that can be walked has its weather by the day: the same in the battle as on the walk before and after it.)
  const { view } = setup;
  const town = view?.roam && STORY_PLACES[view.roam] && !view.weather?.town ? storyPlaceWeather(view.roam, storyDayRoll(view.day ?? state.seed)) : null;
  presentWorld(place, setup.options.arena, town ? { ...view, weather: { ...view.weather, town } } : view ?? null);
  state.sideAsked = true;
  takeSide(corner);
  // (Behind the loading screen its men are raised by the load, a few a frame: loadInto.)
  if (!loading) boxer.finishBuilding();
  state.paused = paused;
  return state.world;
}

/**
 * A story place walked freely (places/storyplaces.js: `key`), before or after its battle: the hero alone in the place's
 * stage world (levelmode/stage.js, as the Dunnottar stage: its floors, stairs and walls; nobody to fight), drawn by the
 * place's own builder, played on foot with the follow camera. `inputs`: the walker (the battle's hero); `weather`: the
 * place's weather for the day (the kit's values: townkit/weather.js); `at`, `facing`: where he starts, else the stage's.
 */
/**
 * The fallen of a battle in the walk after it (enterStoryRoam `after`): how many are drawn, by the town kit's tier
 * (townkit/place.js tkTier), nearest the walker first. Each is a crowd model (render.js, the low-detail path an army
 * is drawn with) posed once as the battle left him and never stepped or posed again: no physics, no per-frame cost.
 * The counts by what each costs: measured in the canal town's walk after the wokou battle (13 to 18 men down of 72
 * after 90 s), a crowd model of a lying man is about 7 draw calls and 16,000 triangles, about 0.13 ms a frame at
 * 1600 x 900 in a headless browser. 32 on the high tier is about 4 ms, every man down in that battle and the
 * nearest of a bigger one; 12 on the low tier (a phone) about 1.5 ms, the men round the walker. `lying`: the
 * states (physics) of a man on the ground.
 */
const STORY_FALLEN = {
  high: 32, low: 12, lying: ['out', 'down', 'ground', 'falling'],
  // The events that put a man on the ground (physics.js): the first of his says when he fell.
  fell: ['knockout', 'floored', 'fell', 'died', 'bled', 'stopped', 'drowned'],
  // What the battle left on the ground and is carried into the walk (physics.js world.debris): dropped weapons, shields, the pieces of broken ones.
  debris: ['weapon', 'shield', 'splinter'],
  // Snow on the fallen and on what they dropped, where snow is falling (through env/air.js envDress, which lays it
  // by depth on what faces up: ENV_SETTLED): the depth of new snow that has come down since each went down or was
  // dropped, the battle's time and then the walk's, and it goes on settling through the walk. Snowfall rates are
  // conventionally light under about 1 cm an hour of new snow, moderate 1 to 2.5, heavy 2.5 to 5 and more (the
  // US National Weather Service's intensity classes, by rate; approximate in cm). `cmPerHour` is the rate of a full
  // fall of the open air's weather (its 'snow', visibility 700 m: moderate by the same service's visibility classes,
  // 400 m to 1 km), scaled by how much of that fall is coming down now (the showers' share, env/index.js `falling`)
  // and by the weather's own snow (its `snow`, 0.85 for a whitening fall). Snow showers between their thick parts
  // (flurries' `least` 0.12) lay about a quarter of a centimetre an hour: light snow. `step`: cm the depths at the
  // walk's start are rounded to, so bodies alike draw together and settle together. `bare`: the bones whose skin takes
  // none: a dead man's face and neck are bare and stay above freezing for hours (a body cools about 1 degree C an hour
  // at first: Henssge's cooling nomogram, approximate for a clothed body in the cold), so the first snow on them
  // melts, where his clothes, his armour and his helmet are cold at once and hold it.
  snow: { cmPerHour: 2.5, step: 0.02, bare: ['head', 'neck'] },
};
let storyFallenViews = [];
let storyFallenStill = null;
function disposeStoryFallen() {
  for (const view of storyFallenViews) disposeFighterView(scene, view);
  storyFallenViews = [];
  storyFallenStill?.dispose();
  storyFallenStill = null;
}

/** New snow coming down where the open air is now, cm a second (STORY_FALLEN.snow); 0 where none falls. */
function storySnowRate() {
  const weather = scene.env?.on ? scene.env.weather : null;
  if (weather?.fall?.kind !== 'snow') return 0;
  return (STORY_FALLEN.snow.cmPerHour * (scene.env.falling ?? 0) * (weather.snow ?? 0)) / 3600;
}

// The depth of new snow come down (cm) since a world began, by its clock: [[time, cm], ...], so that a man who
// fell at any time in a battle has had what came down after.
const storySnowLog = { world: null, marks: [] };
function storySnowSince(time) {
  const marks = storySnowLog.marks;
  if (!marks.length) return 0;
  const last = marks[marks.length - 1][1];
  let at = marks[0][1];
  for (let i = 1; i < marks.length; i += 1) {
    const [t0, d0] = marks[i - 1];
    const [t1, d1] = marks[i];
    if (time <= t0) break;
    at = time >= t1 ? d1 : d0 + ((d1 - d0) * (time - t0)) / Math.max(1e-6, t1 - t0);
  }
  return Math.max(0, last - at);
}

/** Each frame: the log of new snow on the world now, and the snow on the fallen of the walk goes on settling. */
function settleStoryFallen() {
  const world = state.world;
  if (!world) return;
  if (storySnowLog.world !== world) Object.assign(storySnowLog, { world, marks: [[world.time, 0]] });
  const marks = storySnowLog.marks;
  const [lastTime, lastDepth] = marks[marks.length - 1];
  const passed = world.time - lastTime;
  if (passed <= 0) return;
  const added = storySnowRate() * passed;
  if (passed >= 1 || marks.length < 2) marks.push([world.time, lastDepth + added]);
  else marks[marks.length - 1] = [world.time, lastDepth + added];
  for (const depth of storyFallenStill?.laid ?? []) depth.value += added;
}

/** The new snow (cm, rounded to STORY_FALLEN.snow.step) on what went down at `time` on the battle's clock. */
const storyFallenSnow = (time) => Math.round(storySnowSince(time) / STORY_FALLEN.snow.step) * STORY_FALLEN.snow.step;

/** When what each of `debris` was dropped (s, the battle's clock): its owner's first loss of a weapon or shield, else his fall, else the start. */
function storyDroppedAt(world, debris) {
  const owners = new Set(debris.map((each) => each.owner));
  const at = new Map();
  for (const event of world.events ?? []) {
    if (owners.has(event.fighter) && !at.has(event.fighter) && (event.kind === 'disarmed' || STORY_FALLEN.fell.includes(event.kind))) at.set(event.fighter, event.time);
  }
  return at;
}

/** When each of `fighters` went down in `world` (s, the battle's clock): his first falling event, else the start. */
function storyFellAt(world, fighters) {
  const ids = new Set(fighters.map((fighter) => fighter.id));
  const at = new Map();
  for (const event of world.events ?? []) {
    if (ids.has(event.fighter) && !at.has(event.fighter) && STORY_FALLEN.fell.includes(event.kind)) at.set(event.fighter, event.time);
  }
  return at;
}

/** What the battle left on the ground, to be drawn still in the walk (copies: the battle's world goes). */
function storyDebrisOf(world) {
  return (world?.debris ?? []).filter((debris) => !debris.taken && STORY_FALLEN.debris.includes(debris.kind)).map((debris) => structuredClone(debris));
}

/** Those lying on the battle's field now, nearest `at` first (not the man who walks it: he gets up for the walk). */
function storyFallenOf(world, at) {
  if (!world?.fighters?.length || world.stage) return [];
  const hero = leadOf(world.fighters, state.playSide, state.lead?.[state.playSide] ?? 0);
  const pelvis = (fighter) => [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
  return world.fighters
    .filter((fighter) => fighter !== hero && !fighter.mount && STORY_FALLEN.lying.includes(fighter.state))
    .map((fighter) => ({ fighter, away: Math.hypot(pelvis(fighter)[0] - at[0], pelvis(fighter)[1] - at[2]) }))
    .sort((a, b) => a.away - b.away)
    .slice(0, STORY_FALLEN[tkTier()] ?? STORY_FALLEN.low)
    .map((each) => each.fighter);
}

function enterStoryRoam(key, { inputs, weather = null, day = null, after = false, at = null, facing = null } = {}) {
  const entry = STORY_PLACES[key];
  if (!entry) throw new Error(`no story place called ${key}`);
  // (The battle is fought in the place itself, its view's scene the place walked: the fallen lie where they are.)
  const fallen = after ? storyFallenOf(state.world, at ?? entry.after?.at ?? entry.muster) : [];
  const fallenAt = state.world?.time ?? 0;
  const fellAt = after ? storyFellAt(state.world, fallen) : new Map();
  const carried = after ? storyDebrisOf(state.world) : [];
  const droppedAt = after ? storyDroppedAt(state.world, carried) : new Map();
  if (state.game !== 'story') setGame('story');
  leaveStage();
  state.scenario = null;
  state.muster = null;
  state.playSide = 'red';
  state.lead = { red: 0, blue: 0 };
  const stage = entry.stage();
  // (After the battle he is where it was fought, on the muster point; before it, where the place is entered.)
  if (after && !at) {
    at = [...(entry.after?.at ?? entry.muster)];
    facing ??= entry.after?.facing ?? null;
  }
  if (!weather && day !== null) weather = storyPlaceWeather(key, storyDayRoll(day));
  const start = at ? { ...stage.start, at, facing: facing ?? stage.start.facing } : stage.start;
  state.world = createStageWorld({ ...stage, start }, normaliseInputs(structuredClone(inputs)), { seed: state.seed, awareness: false });
  // (After the battle its blood stays on the ground it was shed on.)
  clearGore(scene, { keepBlood: after });
  setPlace(scene, entry.place, PLACE_ARENAS[entry.place], weather ? { town: weather } : null);
  fightMarks.reset();
  warmMarks();
  cameraWalls = stageCameraRoom(() => state.world.arena.terrain);
  followCam.reset();
  // (Behind him as he arrives: the orbit's yaw is the world's, his facing the stage's.)
  Object.assign(scene.orbit, { ...entry.camera, yaw: (start.facing ?? 0) + Math.PI + entry.camera.yaw });
  watchCam = createWatchCam();
  cameraNote = '';
  document.body.dataset.place = entry.place;
  $('#place').closest('label').hidden = true;
  rebuildViews({ progressive: true });
  // Each posed once as the battle left him, then all of them baked where they lie and merged by material (fallenview.js).
  const posed = fallen.map((fighter) => {
    const view = buildFighterView(scene, fighter, { simple: true });
    setLayer(view, state.layer);
    updateFighterView(view, 0, fallenAt);
    return view;
  });
  // What they dropped, drawn once each (weaponview.js updateDebris, into a scene of its own, none of it batched) and merged
  // with them; where snow lies, a scene for each share of it already settled, so that each settles on its own.
  const snowing = (tkWeatherNow().snow ?? 0) > 0;
  const droppedShare = (debris) => (snowing ? storyFallenSnow(droppedAt.get(debris.owner) ?? 0) : null);
  const droppedScenes = new Map();
  for (const debris of carried) {
    const share = droppedShare(debris);
    if (!droppedScenes.has(share)) droppedScenes.set(share, []);
    droppedScenes.get(share).push({ ...debris, resting: false });
  }
  const dropped = [...droppedScenes].map(([share, debris]) => {
    const each = { scene: new THREE.Scene(), steelEnv: scene.steelEnv };
    updateDebris(each, { debris });
    return { view: { group: each.scene }, share };
  });
  // (His head's skin is bare and still warm: STORY_FALLEN.snow `bare`.)
  const bareOf = (view) => ({ skins: [view.skinMesh, view.near?.mesh, view.far?.mesh].filter(Boolean), bones: STORY_FALLEN.snow.bare.map((name) => BONE[name]) });
  const bodies = posed.map((view) => ({ view, share: snowing ? storyFallenSnow(fellAt.get(view.fighter.id) ?? 0) : null, bare: bareOf(view) }));
  bodies.push(...dropped);
  // (Each depth a live one, { value } cm, that the walk's clock adds to: settleStoryFallen. Bodies alike share one.)
  const laid = new Map();
  storyFallenStill = bodies.length ? mergeFallen(scene.scene, bodies, {
    dress: snowing ? (material, snow) => {
      if (!laid.has(snow)) laid.set(snow, { value: snow });
      return envDress(material, { snow: laid.get(snow) });
    } : null,
  }) : null;
  if (storyFallenStill) Object.assign(storyFallenStill, { bodies: posed.length, debris: carried.length, laid: [...laid.values()], time: state.world.time });
  for (const view of posed) disposeFighterView(scene, view);
  for (const { view } of dropped) disposeObject(view.group);
  state.eventCursor = 0;
  state.finishedAt = null;
  resetDrama(state.drama);
  resetChargeFeel();
  $('#log').replaceChildren();
  $('#banner').hidden = true;
  state.orders = newOrders();
  fightControls.reset();
  state.sideAsked = true;
  $('#side-pick').hidden = true;
  $('#modes button[data-value="play"]:not([data-side])').click();
  // (The mode's button puts the one played on guard: here he walks about, at ease, until he fights. walkAbout.)
  state.world.roam = key;
  // (Walked into before the battle: the town's people out on an ordinary day; after it, they stay where it left them.)
  if (!after) townfolkReset(scene);
  setWalking(true);
  state.walkRunning = false;
  renderHud();
  if (!loading) boxer.finishBuilding();
  state.paused = false;
  const { terrain } = state.world.arena;
  return { world: state.world, muster: [entry.muster[0], entry.muster[2]], radius: STORY_MUSTER_RADIUS, floor: (x, z) => Math.max(0, floorAt(terrain, x, z)) };
}

/** A day's number (a battle's seed: runner.js storyBattleSetup) as a roll in [0, 1) for the day's weather. */
const storyDayRoll = (day) => (Math.imul(day >>> 0, 2654435761) >>> 0) / 2 ** 32;

// The story's interludes, played on a stage of level mode (story/interlude.js): the stage built behind the loading screen with the one
// chosen as its player, `onBuilt` before the screen lifts (the interlude's dark is up when it does).
const interlude = createInterlude({
  enter: (key, inputs, onBuilt, info) => loadInto(info, function* () {
    yield* enterStageSteps(key, { player: inputs });
    yield;
    // (The town's dead posed and baked now, behind the screen: some 2 s the first time the night is shown, slaughterview.js.)
    slaughterFrame(scene);
    onBuilt();
  }),
  world: () => state.world,
});

const story = installStory({
  storage: browserStorage,
  stage: enterStoryWorld,
  roam: enterStoryRoam,
  // An interlude (chapters/index.js INTERLUDES): its cards and its stage; `onDone` when its last card is tapped away.
  interlude: (def, options) => interlude.begin(def, options),
  // A story button's answer behind the loading screen (a battle or a place built by it: enterStoryWorld, enterStoryRoam).
  loading: (info, act) => loadInto(info, act),
  world: () => state.world,
  pause: (on) => {
    state.paused = Boolean(on);
    labelKeyed($('#pause'), state.paused ? 'fight.play' : 'fight.pause');
  },
  orbit: () => scene.orbit,
  // The battle's pace (its speed button): the frame's multiple of real time, as the speeds bar sets it (the physics step is
  // never changed: the same fight, sooner). The bar shows it where it has the value.
  speed: (value) => {
    state.speed = Number(value) || 1;
    for (const button of document.querySelectorAll('#speeds button[data-value]')) button.classList.toggle('on', Number(button.dataset.value) === state.speed);
    syncGhostBar();
    return state.speed;
  },
  // Autoplay (tests, shots): the hero left to his own mind, the camera watching; off, he is played again.
  watch: (on) => {
    if (on) $('#modes button[data-value="watch"]').click();
    else if (state.mode !== 'play') takeSide(state.playSide);
  },
  home: () => goHome(),
  closeMenus: () => menus.close(),
  // The horse button's (or `/`): down from his horse or up onto a loose one beside him (the story HUD's loose-horse control).
  horse: () => fightControls.horse?.(),
});

// ---- The tutorial: the training yard ----------------------------------------------
// The player, bareheaded (no hat, no helmet: the sakayaki), with a katana, in the Colosseum's sand, against Sir Edric in full
// plate with a training staff: he stands still to be struck (his plate turns most cuts), swings at the guard and evade steps
// every `TUTORIAL.swingEvery` s (stepping in if the player is out of reach), and at the brawl lets his staff fall and swings
// his fists. A bow is laid out for the bow's steps, a samurai harness on its frame for the armour's (both lit: yardkit.js).
// Last, Edric takes up his sword and fights for real (the AI's own mind, nothing staged): the player can die, and the yard
// starts again at the knight's first step (TUTORIAL.restartFrom).

const YARD = {
  place: 'colosseum',
  trainee: { ...PRESETS.ronin, style: 'katana', name: 'Trainee', skill: 0.5, hero: false, accessories: [], look: { ...PRESETS.ronin.look, hairStyle: 'sakayaki' } },
  partner: { ...PRESETS.knight, style: 'staff' },
  // The trainee once the harness is on him: a tōsei gusoku and its kabuto, the katana in his hands and the wakizashi at his belt.
  armoured: { outfit: { kind: 'samuraiTosei', design: 0 }, accessories: ['crest'], style: 'katana' },
  // The knight of the last steps: Edric with his longsword, trained but no master (`skill`: a tutorial's foe can be beaten).
  knight: { ...PRESETS.knight, style: 'longsword', skill: 0.45 },
  // Where each stands at the start (x, z: m), facing the other; where the bow is laid and the harness stands.
  traineeAt: [-2.6, 0.6],
  partnerAt: [1.4, 0],
  bowAt: [-1.6, 2.6],
  standAt: [-4.2, -1.6],
  // The knight comes on from here (m, x z), a few strides off.
  knightAt: [2.6, 0],
  // His swing: the staff's overhead blow at the head; he steps in from beyond `reach` m. At the brawl, his fists' blow.
  swing: 'naginataCut',
  fist: 'cross',
  reach: 1.9,
};
const yard = { swinging: false, eventCursor: 0, lastAt: null, restart: false, disarm: false, knight: false, executed: false };

const yardPartner = () => state.world?.fighters.find((fighter) => fighter.corner === 'blue') ?? null;
const yardTrainee = () => state.world?.fighters.find((fighter) => fighter.corner === 'red') ?? null;
const yardStepAt = (key) => TUTORIAL_STEPS.findIndex((entry) => entry.key === key);
/** Whether the step of `key` comes at or after the step of `from`. */
const yardFrom = (key, from) => yardStepAt(key) >= 0 && yardStepAt(key) >= yardStepAt(from);

/** Both in their places, facing each other; what the yard watches, from now; the step under way staged again (begun again mid-lesson). */
function placeYard() {
  const [trainee, partner] = [yardTrainee(), yardPartner()];
  if (!trainee || !partner) return;
  placeFighter(trainee, ...YARD.traineeAt);
  placeFighter(partner, ...YARD.partnerAt);
  trainee.yaw = 0;
  partner.yaw = Math.PI;
  state.before = null;
  Object.assign(yard, { eventCursor: 0, lastAt: null, restart: false, knight: false, executed: false, watch: createKnightWatch() });
  const step = tutorial.run?.step?.key;
  if (!step) return;
  // Dead (or the knight dead other than by the execution) in the knight's steps: back to his first, and he comes on again.
  if (yardFrom(step, TUTORIAL.restartFrom)) {
    tutorial.restartAt?.(TUTORIAL.restartFrom);
    return;
  }
  // The lock as it was, from the lock to the let go.
  if (yardStepAt(step) > yardStepAt('lock') && yardStepAt(step) < yardStepAt('unlock')) state.orders.lock = partner.id;
  // The step's own staging, again (a bow laid, the harness stood up, his staff let fall, his sword knocked away).
  yardStage(`step:${step}`);
  const staged = TUTORIAL_STEPS.find((entry) => entry.key === step)?.stage;
  if (staged) yardStage(staged);
  // Begun again after the bow was his: the bow given back into his hands (the step is about the shot or the sidearm, not the
  // bow's finding), his sword left as the bow's step left it.
  if (step === 'shoot' || step === 'sidearm') yardRemake(trainee, { ...state.rosters.red[0], style: 'yumi' }, { keep: false });
}

/** The partner, each step (while he is the yard's, not the knight): at the guard, evade and brawl steps he closes in and swings; otherwise he stands. A man out starts the yard again. */
function yardStep(world, partner) {
  const trainee = yardTrainee();
  if (partner.state === 'out' || trainee.state === 'out') yard.restart = true;
  if (yard.disarm) {
    // His sword knocked to the sand at his feet; no sidearm drawn in its place: he must pick it up.
    yard.disarm = false;
    if (trainee.weapon?.held) {
      trainee.sidearmDrawn = true;
      dropWeapon(world, trainee, 'disarmed', [0, 0.3, 0.6]);
    }
  }
  if (!yard.swinging || partner.state !== 'up') {
    // Between his swinging lessons he walks back to his mark (a bow wants him some way off) and stands there.
    const home = [YARD.partnerAt[0], partner.x[P.pelvis * 3 + 1], YARD.partnerAt[1]];
    const away = Math.hypot(home[0] - partner.x[P.pelvis * 3], home[2] - partner.x[P.pelvis * 3 + 2]);
    const going = partner.state === 'up' && away > 0.4;
    partner.goTo = going ? home : null;
    partner.move = going ? 0.5 : 0;
    return;
  }
  const apart = Math.hypot(trainee.x[P.pelvis * 3] - partner.x[P.pelvis * 3], trainee.x[P.pelvis * 3 + 2] - partner.x[P.pelvis * 3 + 2]);
  partner.focus = trainee.id;
  if (apart > YARD.reach) {
    partner.goTo = point(trainee.x, P.pelvis);
    partner.move = 0.7;
    return;
  }
  partner.move = 0;
  partner.goTo = null;
  if (!partner.punch && world.time >= (yard.swingAt ?? 0) && trainee.state === 'up') {
    throwPunch(world, partner, partner.weapon?.held ? YARD.swing : YARD.fist, 'head');
    yard.swingAt = world.time + TUTORIAL.swingEvery;
  }
}

/** The bow laid on the sand, lit (none if it is laid already, or in his hands or on his back). */
function yardLayBow(world, trainee) {
  if (trainee.weapon?.spec.bow || trainee.stowed?.weapon?.spec.bow) return;
  if (world.debris.some((debris) => debris.offered && !debris.taken)) return;
  layWeapon(world, 'yumi', YARD.bowAt, { offered: true, yaw: 0.4 });
}

/** The harness stood on its frame, lit (once a world). */
function yardStandKit(world, trainee) {
  if (world.kitStands?.length) return;
  // (The yard's sand is flat: the frame stands on the floor his feet are on.)
  world.kitStands = [{ id: 0, x: [YARD.standAt[0], feetFloor(trainee), YARD.standAt[1]], yaw: 0.6, taken: false }];
}

/** A man of the yard made over where he stands (`inputs`: the knight, the trainee in his harness or with his bow again), his model built again. */
function yardRemake(fighter, inputs, { keep = true } = {}) {
  const world = state.world;
  const made = normaliseInputs(structuredClone(inputs));
  reviveFighter(world, fighter, made, { at: [fighter.x[P.pelvis * 3], feetFloor(fighter), fighter.x[P.pelvis * 3 + 2]], yaw: fighter.yaw });
  rebuildFighterView(fighter.id);
  // (A restart rebuilds the yard from the rosters: he stays as he is now made, unless `keep` is false.)
  if (keep) state.rosters[fighter.corner][0] = made;
}

/** The harness put on (control.js doAction 'putOn'): the trainee in the tōsei gusoku, helmet and all, his swords with it. */
function yardPutOn() {
  const trainee = yardTrainee();
  yardRemake(trainee, { ...state.rosters.red[0], ...YARD.armoured });
  trainee.offerWrestle = false;
  // (Put on by skipping ahead to the knight as well: the stand left empty.)
  for (const stand of state.world.kitStands ?? []) stand.taken = true;
}

/** What a step needs of the yard as it begins. */
function yardStage(what) {
  const world = state.world;
  const trainee = yardTrainee();
  const partner = yardPartner();
  if (what.startsWith('step:')) {
    const key = what.slice(5);
    document.body.dataset.tutorialStep = key;
    yard.swinging = key === 'guard' || key === 'evade' || key === 'brawl';
    yard.swingAt = (world?.time ?? 0) + 1;
    if (trainee) trainee.offerWrestle = key === 'brawl';
  } else if (what === 'finished') {
    document.body.dataset.tutorialStep = 'finished';
    yard.swinging = false;
  } else if (what === 'disarm') yard.disarm = true;
  else if (!world || !trainee || !partner) return;
  else if (what === 'bow') yardLayBow(world, trainee);
  else if (what === 'brawl') {
    // His staff let fall; his fists up (STYLES.ringen).
    if (partner.weapon?.held) goToGrips(world, partner);
  } else if (what === 'armour') {
    yardStandKit(world, trainee);
    // (Begun again at the armour, after the brawl: he is bare-handed as he left it.)
    if (trainee.weapon?.held && !isYardArmoured(trainee)) goToGrips(world, trainee);
  } else if (what === 'knight') {
    if (!isYardArmoured(trainee)) yardPutOn();
    // Edric with his sword, a few strides off, coming on: his own mind from now (BOUT_HOOKS.yardPartner: none to hold him).
    yardRemake(partner, YARD.knight);
    placeFighter(partner, ...YARD.knightAt);
    partner.yaw = Math.PI;
    yard.knight = true;
    yard.swinging = false;
    yard.executed = false;
    yard.watch = createKnightWatch();
    state.orders.lock = partner.id;
  }
}

/** Whether the trainee wears the yard's harness. */
function isYardArmoured(trainee) {
  return trainee?.body.inputs.outfit?.kind === YARD.armoured.outfit.kind;
}

/** What the tutorial sees of the yard, each frame. */
function observeYard() {
  const world = state.world;
  const trainee = yardTrainee();
  const partner = yardPartner();
  const at = point(trainee.x, P.pelvis);
  // Walked: his hips' way over the floor, not their sway (a step's worth a frame at most).
  const walked = yard.lastAt && trainee.state === 'up' ? Math.min(0.2, Math.hypot(at[0] - yard.lastAt[0], at[2] - yard.lastAt[2])) : 0;
  yard.lastAt = at;
  const seen = { blocked: 0, landed: 0, evaded: 0, rolled: 0, loosed: 0, arrowHits: 0, hits: 0, deflected: 0, bigDeflected: 0 };
  let putOn = false;
  const blows = [];
  for (; yard.eventCursor < world.events.length; yard.eventCursor += 1) {
    const event = world.events[yard.eventCursor];
    const his = event.fighter === trainee.id;
    const byHim = event.attacker === trainee.id;
    // A jump of his own, come down on his feet.
    if (event.kind === 'land' && his) seen.landed += 1;
    // Met on his guard, his shield, or his blade (a limb on it, or blade on blade).
    if ((event.kind === 'blocked' && event.defender === trainee.id) || (event.kind === 'bladeBlock' && byHim) || (event.kind === 'clash' && his && event.other === undefined)) seen.blocked += 1;
    // Out of a blow's way: a step out, or the dive into a roll (physics.js startEvade, physics/diveroll.js).
    if (event.kind === 'evade' && his) seen.evaded += 1;
    if (event.kind === 'diveRoll' && his) seen.rolled += 1;
    if (event.kind === 'loosed' && byHim) seen.loosed += 1;
    if (event.kind === 'arrow' && byHim && event.defender === partner?.id) seen.arrowHits += 1;
    // Bare-handed: a blow landed on him, or a hold taken.
    if ((event.kind === 'landed' || event.kind === 'clinch') && byHim && event.defender === partner?.id) seen.hits += 1;
    // The knight's blow turned by the trainee's blade; the big one throws him open (physics.js throwDownOpen).
    if (event.kind === 'deflect' && his && event.attacker === partner?.id) {
      seen.deflected += 1;
      if (event.big) seen.bigDeflected += 1;
    }
    if (event.kind === 'executionBlow' && byHim && event.fighter === partner?.id) blows.push(event.time);
    if (event.kind === 'putOn' && his) putOn = true;
  }
  if (putOn) yardPutOn();
  // The knight's steps: he is not the yard's to watch for a man out (yardStep), so here: the player dead, or the knight dead
  // but not by the execution, and the yard begins again at the knight.
  // The knight's steps: he is not the yard's to watch for a man out (yardStep), so here (createKnightWatch): the player dead, or
  // the knight dead but not of the execution, and the yard begins again at the knight; dead of it, the finale is done.
  if (yard.knight && !yard.executed) {
    const verdict = yard.watch.see({ time: world.time, blows, foeOut: partner?.state === 'out', foeUp: partner?.state === 'up', playerOut: trainee.state === 'out' });
    if (verdict === 'executed') yard.executed = true;
    else if (verdict === 'restart') yard.restart = true;
  }
  const apart = partner ? Math.hypot(partner.x[P.pelvis * 3] - at[0], partner.x[P.pelvis * 3 + 2] - at[2]) : Infinity;
  const weapon = trainee.weapon?.held ? trainee.weapon : null;
  return {
    ...seen,
    walked: walked > 0.004 ? walked : 0,
    // (Run: his own run held, on his feet, a stride's worth of ground covered.)
    ran: trainee.running && trainee.state === 'up' && walked > 0.004 ? walked : 0,
    near: apart < TUTORIAL.nearFrom,
    locked: state.orders.lock !== null,
    guarding: state.orders.guard,
    armed: Boolean(weapon),
    bow: Boolean(weapon?.spec.bow),
    sidearm: Boolean(trainee.stowed && weapon && !weapon.spec.ranged),
    unarmed: !weapon,
    armoured: isYardArmoured(trainee),
    executed: yard.executed,
    // (Out of the execution only: a death of something else is the restart's, not the finale's.)
    foeOut: yard.knight && yard.executed && partner?.state === 'out',
  };
}

/** Into the training yard: the player plays the trainee at once (no side to choose), the card on its first step. */
function enterTutorial() {
  runSteps(enterTutorialSteps());
}

function* enterTutorialSteps() {
  state.sideAsked = true;
  $('#side-pick').hidden = true;
  yield* matchSteps({ red: [YARD.trainee], blue: [YARD.partner], place: YARD.place, game: 'tutorial', next: { text: t('fight.again'), textKey: 'fight.again', retry: true, run: enterTutorial } });
  $('#modes button[data-value="play"]:not([data-side])').click();
  // (Its finished card offers the second part, the battle.)
  tutorial.start(YARD_THEN_BATTLE);
}

// ---- The tutorial's second part: the battle (spec goal 18) ------------------------------------------------------------
// A custom battle made by battletutorial.js (tutorialBattle): the player its general on horse, two mounted retainers at
// his back, twelve matchlock ashigaru scattered round him, sixteen ashigaru spearmen across the plain. Fought as Battle
// Mode fights any battle (game 'level', the general's orders, the bar, the strength bar), with the tutorial's card over it.
// What is staged, and only that: Hold fire on and his men told to Hold where they stand at the start; the spearmen drawn
// up in a line by their leader and waiting (he held still) till the fire step, when he leads them on (Advance, which
// turns into their charge near the guns: command.js). The rest is the world's own: the volleys, the spearmen's charge,
// his ride round and the blows. A mistake (battletutorial.js judgeFire, judgeStrike) stops the fight and draws its guide
// on the field (battleguide.js); a defeat, or a volley loosed too late, fights the battle again from the step's start.

const BATTLE_GUIDE_SECONDS = 9;

/** The battle part as the tutorial's card runs it (tutorial.js YARD_PART's shape). */
const BATTLE_PART = {
  key: 'battle', steps: BATTLE_STEPS, zh: BATTLE_STEPS_ZH, createRun: () => createBattleRun(),
  label: 'tutorial.battle', count: 'tutorial.battleCount', welldone: 'tutorial.welldone', finished: 'tutorial.battleFinished',
  mistakeWords: (kind) => mistakeWords(kind, getLang()),
  hooks: {
    stage: (what) => battleStage(what),
    observe: () => observeBattle(),
    again: () => enterBattleTutorial(),
    mistake: (kind) => showBattleMistake(kind),
    retry: (kind) => retryBattleMistake(kind),
  },
};
/** The yard, its finished card offering the battle next. */
const YARD_THEN_BATTLE = { ...YARD_PART, next: { label: 'tutorial.nextBattle', run: () => menuGame.battleTutorial() } };

const battleGeneral = () => (state.world?.commanders ? state.world.fighters[state.world.commanders.red] ?? null : null);
const battleFoeLeader = () => (state.world?.commanders?.blue !== null && state.world?.commanders?.blue !== undefined ? state.world.fighters[state.world.commanders.blue] : null);
// The way from his side to the spearmen's ([x, z], a unit): their middle from his men's.
function battleTowardFoe() {
  const watch = battleTut.watch;
  const from = watch?.shotCentre();
  const to = watch?.enemyCentre();
  if (!from || !to) return [1, 0];
  const length = Math.hypot(to[0] - from[0], to[1] - from[1]) || 1;
  return [(to[0] - from[0]) / length, (to[1] - from[1]) / length];
}

/** Into the battle tutorial: the battle made and fought as the general, the card on its first step. */
function enterBattleTutorial() {
  runSteps(enterBattleTutorialSteps());
}

function* enterBattleTutorialSteps() {
  yield* enterLevelSteps(CUSTOM_BATTLE.key, customSetup(tutorialBattle()));
  // (After setGame, which ends any tutorial under way: this one begins here.)
  Object.assign(battleTut, { active: true, restartKey: null, restarts: 0 });
  // (Its staging gives orders and places men on the page's own world, outside the steps: stepped on the page, not the worker.)
  stopSimHost(state.simHost);
  state.simHost = null;
  placeBattle();
  tutorial.start(BATTLE_PART);
}

/** Out of the battle tutorial (setGame to anything): nothing held, no guide. */
function leaveBattleTutorial() {
  if (!battleTut.active) return;
  Object.assign(battleTut, { active: false, watch: null, restartKey: null, held: [], guideUntil: null });
  battleGuide.hide();
}

/**
 * A world just made for the battle tutorial: Hold fire on and his men holding where they stand, the spearmen in their
 * line and waiting; begun again (a defeat), the run back at the step it starts from, staged as it begins.
 */
function placeBattle() {
  const world = state.world;
  const general = battleGeneral();
  if (!world || !general) return;
  battleTut.watch = createBattleWatch(world, { generalId: general.id });
  battleGuide.hide();
  battleTut.guideUntil = null;
  giveFireOrder(world, general, true);
  battleTut.startSerial = giveOrder(world, general, 'hold')?.serial ?? null;
  battleTut.overview = null;
  const leader = battleFoeLeader();
  if (leader) giveOrder(world, leader, 'line', { dir: [-1, 0] });
  battleTut.held = leader ? [leader.id] : [];
  // Begun again: from where a defeat (or a late volley) sends it, or, the HUD's Restart, from where the step it was on starts,
  // so its staging is done again on the new world (the spearmen let go at the fire, his line stood up after the first step).
  // (Entering the part, the run is not yet made: nothing to begin again.)
  const again = battleTut.restartKey ?? (tutorial.part?.key === 'battle' && tutorial.run?.step ? restartStepFor(tutorial.run.step.key) : null);
  battleTut.restartKey = null;
  if (again) {
    battleTut.restarts += 1;
    tutorial.restartAt(again);
  }
  // A volley loosed too late: the ring still drawn as the spearmen come on again, round his line as it now stands.
  if (battleTut.guideAfter) {
    drawBattleGuide(battleTut.guideAfter);
    battleTut.guideUntil = realSeconds() + BATTLE_GUIDE_SECONDS;
    battleTut.guideAfter = null;
  }
  battleTut.watch.skip();
}

/**
 * His gunners drawn up in a line facing the spearmen (a step begun after the line's: begun again, or skipped to): the
 * order given as he would give it; in a world just made, each man put straight into his place (no waiting while they walk).
 */
function battleLineUp({ place = false } = {}) {
  const world = state.world;
  const general = battleGeneral();
  if (!world || !general) return;
  // (Only where he never drew them up himself: a world just made, or the steps before skipped. A line he drew up and then
  // held, marched or changed is his.)
  const standing = newestOrder(world, 'red');
  if (!place && standing?.serial !== battleTut.startSerial) return;
  const command = giveOrder(world, general, 'line', { dir: battleTowardFoe() });
  if (!command?.places || !place) return;
  for (const [id, [x, z]] of Object.entries(command.places)) placeFighter(world.fighters[Number(id)], x, z);
}

/** What a step needs of the battle as it begins (BATTLE_STEPS `stage`, then 'step:key'; 'finished'). */
function battleStage(what) {
  const world = state.world;
  if (what.startsWith('step:')) {
    document.body.dataset.tutorialStep = what.slice(5);
    // (The fire step skipped: the guns let go for the charge, as opening fire would have.)
    const general = battleGeneral();
    if (what === 'step:charge' && world && general && holdingFire(world, 'red')) giveFireOrder(world, general, false);
    return;
  }
  if (what === 'finished') {
    document.body.dataset.tutorialStep = 'finished';
    battleGuide.hide();
    return;
  }
  if (!world) return;
  // (A world only just made has had no frame yet: its men can be stood in their places at once.)
  const fresh = world.time < 0.5;
  if (what === 'line') battleLineUp({ place: fresh });
  else if (what === 'enemyAdvance') {
    battleLineUp({ place: fresh });
    const general = battleGeneral();
    if (general && !holdingFire(world, 'red')) giveFireOrder(world, general, true);
    // The spearmen come on: their leader let go, and his line told to advance (it becomes their charge near the guns).
    const leader = battleFoeLeader();
    battleTut.held = [];
    if (leader) giveOrder(world, leader, 'advance', { dir: [-1, 0] });
    battleTut.watch?.skip();
  }
}

/** The battle each frame, for the run (battletutorial.js createBattleWatch); a defeat marks it to be fought again. */
function observeBattle() {
  const watch = battleTut.watch;
  const quiet = { order: null, formed: 0, advanced: 0, holding: true, wasHolding: true, nearest: Infinity, range: 0, standing: 1, enemyLeft: 1, strikes: [] };
  if (!watch || battleTut.restartKey) return quiet;
  const seen = watch.see();
  battleTut.lastSeen = { ...seen, strikes: seen.strikes.length };
  // Beaten (he is down, or his guns are): the part begun again at the step it starts from (BATTLE_STEPS restartFrom).
  if (seen.generalOut || seen.shotLeft === 0) {
    battleTut.restartKey = restartStepFor(tutorial.run?.step?.key);
    return quiet;
  }
  return seen;
}

/** A mistake's guide drawn on the field: the range ring round his guns, or the road round the spearmen's flank. */
function drawBattleGuide(kind) {
  const world = state.world;
  const watch = battleTut.watch;
  const general = battleGeneral();
  if (!world || !watch || !general) return;
  const floor = ringFloor(world);
  const ground = (x, z) => floor(x, z, 10);
  const guide = kind === 'earlyFire' || kind === 'lateFire' ? 'range' : 'flank';
  if (guide === 'range') {
    const centre = watch.shotCentre() ?? [general.x[P.pelvis * 3], general.x[P.pelvis * 3 + 2]];
    battleGuide.showRange(centre, watch.range, ground);
    // (Looking down on the ring from high over his line: the spearmen coming at its far side are in the picture.)
    const toward = battleTowardFoe();
    const look = [centre[0] + toward[0] * watch.range * 0.6, centre[1] + toward[1] * watch.range * 0.6];
    // (Seen from the side: his line at one end of the wide screen, the spearmen coming from the other, the ring between.)
    battleTut.overview = { target: [look[0], ground(look[0], look[1]), look[1]], yaw: Math.atan2(toward[0], -toward[1]), pitch: 1.0, distance: watch.range * 2.6 };
    return;
  }
  const centre = watch.enemyCentre();
  if (!centre) return;
  const facing = watch.enemyFacing();
  const left = [-facing[1], facing[0]];
  let half = 2;
  for (const fighter of world.fighters) {
    if (fighter.corner !== 'blue' || fighter.state !== 'up') continue;
    half = Math.max(half, Math.abs((fighter.x[P.pelvis * 3] - centre[0]) * left[0] + (fighter.x[P.pelvis * 3 + 2] - centre[1]) * left[1]));
  }
  const from = general.mount ? general.mount.at : [general.x[P.pelvis * 3], general.x[P.pelvis * 3 + 2]];
  const road = flankRoad(from, centre, facing, half);
  battleGuide.showFlank(road, ground);
  // (Over the whole road, his horse at one end and the spearmen's backs at the other.)
  const xs = road.map((at) => at[0]);
  const zs = road.map((at) => at[1]);
  const middle = [(Math.min(...xs) + Math.max(...xs)) / 2, (Math.min(...zs) + Math.max(...zs)) / 2];
  const extent = Math.max(Math.max(...xs) - Math.min(...xs), Math.max(...zs) - Math.min(...zs), 16);
  // (Seen from the side the road goes round, so it runs across the wide screen and its loop comes nearest, under the card.)
  const side = Math.sign((road[1][0] - centre[0]) * left[0] + (road[1][1] - centre[1]) * left[1]) || 1;
  // (Looked at a little beyond its middle, so the spearmen at the far side sit below the card.)
  const look = [middle[0] - left[0] * side * extent * 0.18, middle[1] - left[1] * side * extent * 0.18];
  battleTut.overview = { target: [look[0], ground(look[0], look[1]), look[1]], yaw: Math.atan2(left[1] * side, left[0] * side), pitch: 1.0, distance: extent * 1.6 };
}

/** A mistake (the run's): the fight stopped, its guide drawn; the card says what went wrong (tutorial.js). */
function showBattleMistake(kind) {
  state.paused = true;
  labelKeyed($('#pause'), 'fight.play');
  drawBattleGuide(kind);
  battleTut.guideUntil = null;
}

/** Try again: the fight goes on with the guide still drawn a while; the fire held again, or the spearmen begun again. */
function retryBattleMistake(kind) {
  state.paused = false;
  battleTut.overview = null;
  labelKeyed($('#pause'), 'fight.pause');
  battleTut.guideUntil = realSeconds() + BATTLE_GUIDE_SECONDS;
  const general = battleGeneral();
  if (kind === 'earlyFire' && general) giveFireOrder(state.world, general, true);
  if (kind === 'lateFire') Object.assign(battleTut, { restartKey: 'fire', guideAfter: kind });
  battleTut.watch?.skip();
}

/** Each frame: the guide pulsing while it is up, put away its while after Try again (or the part left). */
function keepBattleGuide() {
  if (!battleTut.active) {
    if (battleGuide.shown) battleGuide.hide();
    return;
  }
  if (battleTut.guideUntil !== null && realSeconds() > battleTut.guideUntil) {
    battleGuide.hide();
    battleTut.guideUntil = null;
  }
  battleGuide.update(realSeconds());
}

// ---- Level mode: stages -----------------------------------------------------------
// A stage (levelmode/stage.js) is a walkable world of sections; the player walks about in it, third
// person, with the sections around him awake. `boxer.levelMode(key)` opens one (STAGES).

let stageView = null;
// What goes with the stage's drawing: the markers on things to use, the ending's guide; the ending's camera (a push-in on the new Noname); and
// which run is on (a card that comes back after the stage was left, or begun again, is ignored).
let stageMarkers = null;
let stageGuide = null;
let endingCam = null;
let stageRun = 0;
// A development overlay of what each man is doing (boxer.stage().overlay(true)).
let awarenessOverlay = null;

// The castle drawn a section at a time (levelmode/kit.js, sectionstream.js); `?stream=0` in the address keeps every section built, as before.
const STAGE_STREAM = new URLSearchParams(location.search).get('stream') !== '0';

/**
 * Whether the stage's sections he stands in are not built (he was put somewhere new: a respawn at a rest, a fast travel of the ghost
 * walk, the drop of the ending): if so they are built behind the loading screen (a load already in hand builds them at once), and
 * true is returned, the frame not drawn. `now`: build them at once, no screen (the test hooks' frames).
 */
function stageSectionsMissing({ now = false } = {}) {
  const world = state.world;
  const ids = world?.stage && stageView?.missing ? stageView.missing(world) : [];
  if (!ids.length) return false;
  if (now || loading) runSteps(stageView.ensureSteps(ids));
  else loadInto(stageLoadInfo(), () => stageView.ensureSteps(ids));
  return !now;
}

/**
 * Take a stage down when the screen goes to anything else (the menu, a battle, the sandbox): its cards, its drawing, its
 * markers; and the storm is let go (render.js setPlace does that when the place changes, so no rain or fog is left behind).
 */
function leaveStage() {
  if (!stageView && !stageMarkers) return;
  stageRun += 1;
  closeStory();
  levelHud.reset();
  stageMarkers?.dispose();
  stageGuide?.dispose();
  stageMarkers = stageGuide = null;
  endingCam = null;
  cutsceneDirector.cancel();
  twistDirector.cancel();
  if (stageView) disposeStageView(stageView);
  stageView = null;
  awarenessOverlay?.show(false);
}

/**
 * Open a stage in play mode: the player at its start (the operative, or `player`'s inputs: the ghost walk's choice). `ghost`:
 * the sandbox's ghost walk, unseen by the garrison. `opening`: the title card over the storm first (the menu's way in; the
 * world holds still behind it, and play begins when it is tapped away); a replay from the finale skips the lore.
 */
function enterStage(key, options = {}) {
  runSteps(enterStageSteps(key, options));
}

/** enterStage in steps (behind the loading screen: main.js loadInto), the same work in the same order. */
function* enterStageSteps(key, { opening = false, sandbox = null, ghost: asGhost = false, player = null } = {}) {
  if (asGhost && !sandbox) sandbox = 'ghost';
  const stage = STAGES[key];
  if (!stage) throw new Error(`no stage called ${key}`);
  // (Into another stage: a story interlude on the one left is over; its own stage, or a retry of it, leaves it be.)
  interlude.stop(key);
  leaveStage();
  const run = (stageRun += 1);
  setGame('level', { text: t('fight.retry'), textKey: 'fight.retry', retry: true, run: () => enterStage(key, { sandbox, player }) });
  state.stageOptions = { sandbox, player };
  state.scenario = null;
  state.seed += 1;
  yield 'world';
  // The operative (a fixed preset), in his combat stance: the stick within the run threshold fights, past it runs (control.js).
  // (A stage with a night of its own, `stage.seed`, is the same night every time, whatever the running seed: levelmode/level.js createLevelWorld.)
  state.world = createLevelWorld(stage, player ? heroClean(player) : levelPreset('forger'), { seed: state.seed });
  // The sandbox (levelmode/sandbox.js): 'ghost' walk (the garrison never notices him, every door open: levelmode/awareness.js) or the 'real' run with his own character.
  if (sandbox) applySandbox(state.world, sandbox);
  const ghost = sandbox === 'ghost';
  document.body.classList.toggle('sandbox-level', Boolean(sandbox));
  document.body.classList.toggle('ghost-walk', ghost);
  document.body.classList.toggle('sandbox-real', sandbox === 'real');
  if (sandbox) fillGhostGo();
  yield 'place';
  clearGore(scene);
  // (A stage may be set in a place of its own: the storm of Dunnottar, levelmode/storm.js.)
  const place = stage.place ?? 'stage';
  // (And in that place's weather, `townWeather`: the story's Pyongyang by night, places/pyongyang.js PYONGYANG_WEATHER.night.)
  yield* setPlaceSteps(scene, place, PLACE_ARENAS[place], stage.townWeather ? { town: stage.townWeather } : null);
  if (stageView) disposeStageView(stageView);
  // (The castle is built a section at a time while he plays, levelmode/sectionstream.js; `?stream=0` keeps it all built, as it was.)
  stageView = yield* createStageViewSteps(stage, { renderer: scene.renderer, stream: STAGE_STREAM });
  yield;
  stageView.setQuality?.(resolution.tier);
  scene.places[place].add(stageView.group);
  placeStageSea(scene.places[place], stage);
  // Things drawn with the stage and kept up with its own update each frame.
  stageMarkers = createLevelMarkers(stageView.group);
  // (And the way to the privy in the back room, once the boss's cutscene has opened its doors.)
  stageGuide = stage.ending ? createGuide(stageView.group) : null;
  stageView.extras = (world) => {
    stageMarkers?.update(world);
    stageGuide?.update(world);
  };
  if (place === 'dunnottar') {
    stormReset(stage.weather?.seed);
    chooseStageLook(rememberedStageLook(ghost));
  }
  fightMarks.reset();
  warmMarks();
  // The follow camera is held off the stage's walls and roofs (levelmode/kit.js).
  cameraWalls = stageCameraRoom(() => state.world.arena.terrain);
  followCam.reset();
  Object.assign(scene.orbit, { yaw: Math.PI + 0.3, pitch: 0.25, distance: 5.2 });
  watchCam = createWatchCam();
  cameraNote = '';
  document.body.dataset.place = place;
  $('#place').closest('label').hidden = true;
  yield 'men';
  rebuildViews({ progressive: true });
  state.eventCursor = 0;
  state.finishedAt = null;
  resetDrama(state.drama);
  resetChargeFeel();
  $('#log').replaceChildren();
  $('#banner').hidden = true;
  state.orders = newOrders();
  fightControls.reset();
  state.sideAsked = true;
  $('#side-pick').hidden = true;
  $('#modes button[data-value="play"]:not([data-side])').click();
  state.walkRunning = false;
  levelHud.reset();
  renderHud();
  if (opening) showOpening(() => { if (run === stageRun) followCam.reset(); }, stageStory(stage));
}

/** The footer's Restart in a stage: back to the last rest reached (his gear and items from then; what he opened stays open), else the stage from its start. */
function restartStage() {
  const world = state.world;
  const key = world.stage.def.id;
  if (!restartFromRest(world)) {
    enterStage(key, state.stageOptions);
    return;
  }
  closeStory();
  endingCam = null;
  cutsceneDirector.cancel();
  twistDirector.cancel();
  for (const id of drainRebuilds(world)) rebuildFighterView(id);
  state.orders = newOrders();
  fightControls.reset();
  followCam.reset();
  state.paused = false;
  labelKeyed($('#pause'), 'fight.pause');
}

/** The story's text for a stage (its card's title and lore): Stage 1's. */
const stageStory = () => STAGE_ONE;

/**
 * The ending (levelmode/ending.js: the epilogue is over): the player held, the cards over the cesspool, the camera pushing in on the new Noname with
 * each line, then the finale card: return to the menu, or play again from the start.
 */
function beginEnding(world) {
  const run = stageRun;
  const key = world.stage.def.id;
  state.orders = newOrders();
  fightControls.reset();
  endingCam = { k: 0, goal: 0 };
  // Every death was a failed attempt: the story of the night, told from the record, and how many tries it took.
  // (The story a getter: read when shown, it is told in the language in force: src/i18n.js.)
  const attempts = { count: attemptCount(world), get story() { return attemptStory(attemptLog(world)); } };
  // A sandbox run says so on its cards; "Play again" is the same sandbox run, as the same man.
  const badge = sandboxBadge(world);
  const again = world.stage.sandbox ? { sandbox: world.stage.sandbox, player: state.stageOptions.player } : undefined;
  // How far the push-in goes with each line (0: as the camera was; 1: close on him).
  const beats = [0.3, 0.42, 0.52, 0.6, 0.68, 0.74, 0.8, 0.85];
  showEnding({
    civiliansHarmed: world.stage.civiliansHarmed,
    attempts,
    sandbox: badge,
    // (Noname was dead before the drop: he had been killed on the way in, by the old drain.)
    slainBefore: endingOf(world)?.nonameAlive === false,
    outcome: endingOf(world)?.outcome ?? null,
    onLine: (index) => {
      if (run !== stageRun || !endingCam) return;
      endingCam.goal = beats[Math.min(index, beats.length - 1)];
      // The storm breaks above: a last strike on the closing line.
      if (index === beats.length - 2) stormStrikeNow(false);
    },
  }, () => {
    if (run !== stageRun) return;
    endingDone(world);
    showFinale({ onMenu: () => goHome(), onAgain: () => enterStage(key, again), attempts, sandbox: badge });
  });
}

/** The follow camera, pushed in toward the new Noname's helmet as the ending's lines come (a slow ease), from the side the walls leave room for. */
function endingCamera(dt) {
  const me = state.world.fighters[0];
  if (!endingCam || !me) return;
  const orbit = scene.orbit;
  endingCam.k += (endingCam.goal - endingCam.k) * (1 - Math.exp(-dt / 2.4));
  const k = endingCam.k;
  const head = [me.x[P.head * 3], me.x[P.head * 3 + 1], me.x[P.head * 3 + 2]];
  orbit.target.set(orbit.target.x + (head[0] - orbit.target.x) * k, orbit.target.y + (head[1] - orbit.target.y) * k, orbit.target.z + (head[2] - orbit.target.z) * k);
  const wanted = Math.max(1.6, orbit.distance * (1 - 0.45 * k));
  orbit.pitch += (0.12 - orbit.pitch) * Math.min(1, k * 1.5);
  // Swung round toward his front, as far as the walls leave room for (the first turn that gives most of the distance, else the one that gives the most).
  const swing = Math.min(1, k * 2);
  const reach = (yaw) => {
    for (let along = 1; along <= wanted; along += 0.25) {
      const flat = Math.cos(orbit.pitch) * along;
      if (!cameraRoomTest(orbit.target.x + Math.cos(yaw) * flat, orbit.target.z + Math.sin(yaw) * flat, orbit.target.y + Math.sin(orbit.pitch) * along)) return Math.max(1, along - 0.25);
    }
    return wanted;
  };
  let best = null;
  for (const turn of [0.95, -0.95, 0.5, -0.5, 0]) {
    const yaw = orbit.yaw + turn * swing * 0.25;
    const distance = reach(yaw);
    if (!best || distance > best.distance) best = { yaw, distance };
    if (distance >= wanted * 0.85) break;
  }
  orbit.yaw = best.yaw;
  orbit.distance = best.distance;
}

/** The sandbox as it was left: its own fighters, sides and place. */
function enterSandbox() {
  runSteps(enterSandboxSteps());
}

function* enterSandboxSteps() {
  setGame('sandbox');
  const kept = state.sandbox ?? { rosters: { red: [normaliseInputs(structuredClone(PRESETS.heavy))], blue: [normaliseInputs(structuredClone(PRESETS.light))] }, teamSizes: { red: 1, blue: 1 }, place: 'ring' };
  state.scenario = null;
  state.rosters = kept.rosters;
  state.sandboxRosters = kept.rosters;
  state.teamSizes = { ...kept.teamSizes };
  state.place = kept.place;
  state.editing = { red: 0, blue: 0 };
  $('#place').value = kept.place;
  refreshBuilder();
  yield* newBoutSteps();
}

// ---- Portraits: one fighter drawn alone, for the Deadliest Warrior cards ----------

const portraits = new Map();
// A set's portrait: one man of middling build in it, the same for every set (so the kits compare), in its first finish.
const SET_MODEL = { name: 'Model', heightCm: 178, frame: 'medium', age: 30, exercise: 0.6, calories: 3400 };
function setModel(kind, key) {
  return normaliseInputs({ ...structuredClone(PRESETS.amateur), ...SET_MODEL, outfit: { kind, design: firstDesignOf(kind, key) }, accessories: [], mounted: false });
}
let portraitView = null;
let portraitQueue = Promise.resolve();

/** A picture of a fighter in his guard, kept (a data URL): cut from the pre-drawn sheets where he is in them (portraits.js), else drawn off-screen once. */
function portrait(key, inputs) {
  if (portraits.has(key)) return portraits.get(key);
  const drawn = () => (portraitQueue = portraitQueue.then(() => new Promise((done) => setTimeout(() => done(drawPortrait(inputs)), 0))));
  // (A sheet that will not load: drawn live, as a man not in it is.)
  const made = sheetPortrait(key, inputs)?.catch(drawn) ?? drawn();
  portraits.set(key, made);
  return made;
}

// (`frame`: a camera of its own, { distance, pitch, yaw, height }, for close looks at a kit: tools' comparison renders.)
function drawPortrait(inputs, yaw = -0.45, frame = null) {
  if (!portraitView) {
    const canvas = document.createElement('canvas');
    canvas.width = 300;
    canvas.height = 380;
    portraitView = createScene(canvas);
    portraitView.renderer.setPixelRatio(1);
    // Rewritten below as the look asks (flattenView): the baseline it is undone to is this size.
    portraitView.defaults.renderer.pixelRatio = 1;
    resize(portraitView, 300, 380);
    portraitView.places.ring.visible = false;
    portraitView.scene.background = new THREE.Color(0x1a1f2c);
    portraitView.scene.fog = null;
  }
  const { world, fighter } = posedAlone(inputs, yaw, 3);
  // Drawn plainly in the look's renderer settings and colours: its steel map must be in place before the fighter is built.
  flattenView(portraitView);
  const view = buildFighterView(portraitView, fighter);
  setLayer(view, 'skin');
  updateFighterView(view, 0, world.time);
  updateArms(portraitView, view, world.time);
  updateProps(portraitView, [view], world);
  // The flamethrower's tanks on his back (taken off again by the next portrait's world).
  placeFlameTanks(portraitView, world);
  const horse = fighter.mount ? buildHorseView(portraitView, fighter.mount) : null;
  if (horse) updateHorseView(horse, world);
  // A rider framed with his horse (PORTRAIT_RIDER): further off, higher, from his horse's quarter. A robot dog (PORTRAIT_ROBOT_DOG)
  // close and low, by its height; a small primate closer in, by his (none shorter than a man is drawn smaller than one).
  const robotDog = fighter.mount?.spec?.robot;
  const small = Math.min(1, (fighter.body.heightM ?? 1.75) / 1.75);
  Object.assign(portraitView.orbit, robotDog ? PORTRAIT_ROBOT_DOG.orbit : horse ? PORTRAIT_RIDER.orbit : { distance: 2.35 * Math.max(0.45, small), pitch: 0.08, yaw: 0.15 });
  portraitView.orbit.target.set(0, robotDog ? PORTRAIT_ROBOT_DOG.target * fighter.mount.withers : horse ? PORTRAIT_RIDER.target : 1.0 * small, 0);
  if (frame) {
    Object.assign(portraitView.orbit, { distance: frame.distance ?? 2.35, pitch: frame.pitch ?? 0.08, yaw: frame.yaw ?? 0.15 });
    portraitView.orbit.target.set(0, frame.height ?? 1.0, 0);
  }
  placeCamera(portraitView, null);
  flattenView(portraitView);
  render(portraitView);
  const url = portraitView.renderer.domElement.toDataURL('image/png');
  disposeFighterView(portraitView, view);
  if (horse) disposeHorseView(portraitView, horse);
  return url;
}

// A rider's portrait and poster figure take in his horse: the camera this much further off and aimed this high (m), its yaw off his side.
const PORTRAIT_RIDER = { orbit: { distance: 4.9, pitch: 0.1, yaw: 0.55 }, target: 1.45 };
// A robot dog's: a few of its heights off, aimed below its back (`target`, in its heights: robotdogs.js `withers`).
const PORTRAIT_ROBOT_DOG = { orbit: { distance: 2.2, pitch: 0.18, yaw: 0.6 }, target: 0.75 };

/** A fighter alone in a world of his own, in his guard (on his horse, if he rides), facing `yaw`, settled for a moment. */
function posedAlone(inputs, yaw, seed) {
  const world = createWorld([{ inputs: normaliseInputs(structuredClone(inputs)), corner: 'red' }], { seed });
  const fighter = world.fighters[0];
  placeFighter(fighter, 0, 0);
  fighter.yaw = yaw;
  if (fighter.mount) placeMounted(fighter, 0, 0, yaw);
  advance(world, 0.7, null, STEP);
  return { world, fighter };
}

// The Last Gate's poster: the hero alone, drawn from below and lit hard from behind, on a clear background (lastgateview.js composes it).
const HERO_FIGURE = { size: [600, 960], yaw: -0.35, orbit: { distance: 3.15, pitch: -0.12, yaw: 0.2 }, target: 1.05, rider: { orbit: { distance: 5.6, pitch: -0.08, yaw: 0.6 }, target: 1.5 }, rim: 2.6, key: 1.9, hemi: 0.55 };
let heroFigureView = null;

/** A fighter drawn alone in his guard (his kit and weapon), seen from a little below, rim-lit: a canvas clear round him. */
function drawHeroFigure(inputs) {
  const spec = HERO_FIGURE;
  const [width, height] = spec.size;
  if (!heroFigureView) {
    const canvas = document.createElement('canvas');
    canvas.width = width;
    canvas.height = height;
    heroFigureView = createScene(canvas, { alpha: true });
    heroFigureView.renderer.setPixelRatio(1);
    heroFigureView.defaults.renderer.pixelRatio = 1;
    resize(heroFigureView, width, height);
    heroFigureView.places.ring.visible = false;
  }
  const view = heroFigureView;
  view.scene.background = null;
  view.scene.fog = null;
  view.renderer.setClearColor(0x000000, 0);
  const { world, fighter } = posedAlone(inputs, spec.yaw, 5);
  flattenView(view);
  const figure = buildFighterView(view, fighter);
  setLayer(figure, 'skin');
  updateFighterView(figure, 0, world.time);
  updateArms(view, figure, world.time);
  updateProps(view, [figure], world);
  // A rider stands on the poster with his horse (HERO_FIGURE.rider: the camera further off, aimed higher).
  const horse = fighter.mount ? buildHorseView(view, fighter.mount) : null;
  if (horse) updateHorseView(horse, world);
  Object.assign(view.orbit, horse ? spec.rider.orbit : spec.orbit);
  view.orbit.target.set(0, horse ? spec.rider.target : spec.target, 0);
  placeCamera(view, null);
  flattenView(view);
  // The light of a poster: a cold rim from behind him, the key from above in front, little fill.
  view.lights.rim.intensity = spec.rim;
  view.lights.rim.position.set(-3, 4, -5);
  view.lights.key.intensity = spec.key;
  view.lights.hemi.intensity = spec.hemi;
  view.scene.background = null;
  view.renderer.setClearColor(0x000000, 0);
  render(view);
  const out = document.createElement('canvas');
  out.width = width;
  out.height = height;
  out.getContext('2d').drawImage(view.renderer.domElement, 0, 0);
  disposeFighterView(view, figure);
  if (horse) disposeHorseView(view, horse);
  return out;
}

/**
 * The character creator's fighter: standing alone, facing the camera, in the framed box beside the panel (boxer.css: the
 * canvas is drawn only that size while the wizard is up, above the panel on a phone; the only 3D drawn in the menus).
 */
function preview(inputs, event) {
  const place = event === 'boxing' ? 'ring' : 'colosseum';
  state.world = createWorld([{ inputs: normaliseInputs(structuredClone(inputs)), corner: 'red' }], { seed: 3, arena: PLACE_ARENAS[place] });
  clearGore(scene);
  setPlace(scene, place, PLACE_ARENAS[place]);
  const fighter = state.world.fighters[0];
  placeFighter(fighter, 0, 0);
  fighter.handsDown = true;
  fighter.yaw = -0.5;
  advance(state.world, 0.6, null, STEP);
  state.paused = true;
  state.finishedAt = null;
  state.eventCursor = 0;
  resetDrama(state.drama);
  resetChargeFeel();
  rebuildViews();
  // The whole man in the box, head to feet (the camera's 40° sees about 2.5 m at this distance).
  Object.assign(scene.orbit, { distance: 3.5, pitch: 0.08, yaw: 0.15 });
  scene.orbit.target.set(0, 0.95, 0);
  document.body.classList.add('sheet');
  // (The canvas has just taken the box's size: the picture made to fit it at once, not at the next resize.)
  fit();
}


// ---- The intro (intro.js): the legends, staged in the arena ---------------------
// One faction's legends at a time are simulated (standing in guard, no
// thinking) and drawn; those shown before are kept, still and hidden, for the
// line-up at the end, then freed.

// Room for the line-up's arc (the Colosseum's sand is 10.5 × 7 m).
const INTRO_ARENA = { halfX: 9.8, halfZ: 6.5 };
const introKept = [];
const introPoint = new THREE.Vector3();

const introStage = {
  /** Clear whatever was on (the fight behind the menu) for the empty arena; the legends' skins begun ahead, in the skin workers. */
  begin(plan = null) {
    if (state.mode === 'play') $('#modes button[data-value="watch"]').click();
    state.sideAsked = false;
    $('#side-pick').hidden = true;
    for (const id of ['home', 'levels-screen', 'stages-screen', 'versus', 'wizard']) $(`#${id}`).hidden = true;
    setGame('intro');
    state.scenario = null;
    for (const view of state.views) disposeFighterView(scene, view);
    state.views = [];
    state.viewQueue = [];
    state.world = createWorld([], { seed: 3, arena: INTRO_ARENA });
    state.before = null;
    clearGore(scene);
    setPlace(scene, 'colosseum', PLACE_ARENAS.colosseum);
    document.body.dataset.place = 'colosseum';
    state.paused = true;
    state.finishedAt = null;
    state.eventCursor = 0;
    resetDrama(state.drama);
    resetChargeFeel();
    $('#banner').hidden = true;
    $('#log').replaceChildren();
    if (plan?.legends?.length) prefetchSkins(createWorld(plan.legends.map((legend) => ({ inputs: normaliseInputs(structuredClone(legend.inputs)), corner: 'red' })), { seed: 3, arena: INTRO_ARENA }).fighters.map((fighter) => fighter.body));
  },
  /** These legends ({ inputs, x, z, yaw }) in their places, in guard, breathing; the last lot kept, still and hidden. */
  place(legends) {
    for (const view of state.views) {
      view.group.visible = false;
      introKept.push({ view, time: state.world.time });
    }
    state.world = createWorld(legends.map((legend) => ({ inputs: normaliseInputs(structuredClone(legend.inputs)), corner: 'red' })), { seed: 3, arena: INTRO_ARENA });
    state.world.fighters.forEach((fighter, index) => {
      placeFighter(fighter, legends[index].x, legends[index].z);
      fighter.yaw = legends[index].yaw;
    });
    advance(state.world, 0.6, null, STEP);
    state.before = null;
    state.eventCursor = state.world.events.length;
    // Built behind the faction's card (the intro's one still moment): in their own skins at once, most of them made ahead (begin).
    SKIN_BUILD.now = true;
    try {
      state.views = state.world.fighters.map((fighter) => {
        const view = buildFighterView(scene, fighter);
        setLayer(view, state.layer);
        return view;
      });
    } finally {
      SKIN_BUILD.now = false;
    }
    state.paused = false;
  },
  /** Everyone at once, still. */
  lineup() {
    state.paused = true;
    // Drawn again where they stand: a hidden view is not posed.
    for (const { view, time } of introKept) {
      view.group.visible = true;
      updateFighterView(view, 0, time);
      updateArms(scene, view, time);
    }
  },
  camera({ target, yaw, pitch, distance }) {
    Object.assign(scene.orbit, { yaw, pitch, distance });
    scene.orbit.target.set(...target);
    placeCamera(scene, null);
  },
  /**
   * The nearest distance from which all these points fall within `bounds`
   * (of the screen, −1 to 1), the target raised or lowered so they sit in
   * the middle of them: { distance, target }.
   */
  fit(points, { target, yaw, pitch, bounds }) {
    const project = (at) => introPoint.set(...at).project(scene.camera);
    const aim = [...target];
    let distance = 10;
    for (let round = 0; round < 3; round += 1) {
      let near = 0.5;
      // Within the camera's far plane (60 m), or everything is "outside".
      let far = 45;
      for (let pass = 0; pass < 22; pass += 1) {
        distance = (near + far) / 2;
        introStage.camera({ target: aim, yaw, pitch, distance });
        scene.camera.updateMatrixWorld();
        const inside = points.every((at) => {
          project(at);
          return introPoint.z < 1 && introPoint.x >= bounds.left && introPoint.x <= bounds.right && introPoint.y >= bounds.bottom && introPoint.y <= bounds.top;
        });
        if (inside) far = distance;
        else near = distance;
      }
      distance = far;
      introStage.camera({ target: aim, yaw, pitch, distance });
      scene.camera.updateMatrixWorld();
      const heights = points.map((at) => project(at).y);
      const off = (bounds.top + bounds.bottom) / 2 - (Math.max(...heights) + Math.min(...heights)) / 2;
      // Up the screen by `off` is down the world by about this much at this distance.
      aim[1] -= off * distance * Math.tan(THREE.MathUtils.degToRad(scene.camera.fov / 2));
    }
    return { distance, target: aim };
  },
  /** Free everything the intro built. */
  end() {
    for (const { view } of introKept) disposeFighterView(scene, view);
    introKept.length = 0;
  },
};

// ---- Start -------------------------------------------------------------------

function fit() {
  const box = canvas.getBoundingClientRect();
  resize(scene, box.width, box.height);
  // The pad and log sit just above the controls, however many rows they wrap to.
  document.documentElement.style.setProperty('--controls-height', `${$('.controls').getBoundingClientRect().height}px`);
}
window.addEventListener('resize', fit);
// The footer wraps to more rows in some modes (the sandbox's): what sits above it follows.
new ResizeObserver(fit).observe($('.controls'));
// The canvas itself: the creator's framed box and back to the whole screen (boxer.css).
new ResizeObserver(fit).observe(canvas);
buildCornerForm('red');
buildCornerForm('blue');
buildCornerForm('hero');
tutorial = installTutorial($('#fight-ui'), {
  now: realSeconds,
  stage: yardStage,
  observe: observeYard,
  exit: () => goHome(),
  again: () => enterTutorial(),
});
tutorial.setDevice(fightControls.device);
// What the loading screen says is loading (loadscreen.js show): a battle's name, its place and date, its blurb; a bout's
// two men and what it is; a stage's chapter and name.
const levelLoadInfo = (key, setup = null) => {
  const level = key === CUSTOM_BATTLE.key ? { title: setup?.battle ? customLevel(setup.battle).title ?? CUSTOM_BATTLE.title : CUSTOM_BATTLE.title } : battleOf(key);
  return { title: tname(level?.title ?? ''), kicker: level?.place ? tname(pick(level.place)) : '', line: level?.blurb ? pick(level.blurb) : '' };
};
const matchLoadInfo = ({ red, blue, label }) => ({ kicker: label ?? '', title: t('load.versus', { red: tname(red[0]?.name ?? ''), blue: tname(blue[0]?.name ?? '') }) });
const stageLoadInfo = () => ({ kicker: tname(STAGE_ONE.chapter), title: tname(STAGE_ONE.title), line: tname(STAGE_ONE.lore[0]) });
// The sync entries' own runs (a rematch's, a retry's: setGame `next.run`) behind the screen too, as one step each.
const nextLoadInfo = () => (state.scenario ? levelLoadInfo(state.scenario, state.muster) : state.world?.stage ? stageLoadInfo() : { title: t('load.loading') });

// What the menus call (also the tests' way in as the menus go: boxer.menuGame). Each way into play goes behind the loading
// screen (loadInto); behind the menus nothing is built (enterMenuIdle: the posters' picture instead).
const menuGame = {
  intro: (then) => playIntro(introStage, then),
  // (A load in hand is let finish, as before.)
  attract: () => {
    if (!loading) enterMenuIdle();
  },
  match: (setup) => loadInto(matchLoadInfo(setup), () => matchSteps(setup)),
  testBench,
  sandbox: () => loadInto({ title: t('menu.home.sandbox.title') }, enterSandboxSteps),
  level: (key, setup = null) => loadInto(levelLoadInfo(key, setup), () => enterLevelSteps(key, setup)),
  tutorial: () => loadInto({ title: t('menu.levels.yard.title') }, enterTutorialSteps),
  battleTutorial: () => loadInto({ title: t('tutorial.battle') }, enterBattleTutorialSteps),
  preview, portrait, setPortrait: (kind, key) => portrait(`set:${kind}/${key}`, setModel(kind, key)),
  // Level Mode: a stage from its card (levelmode/stages.js): its men all built behind the loading screen, the title card over the storm, the world held still behind it.
  onStage: (key) => loadInto(stageLoadInfo(), () => enterStageSteps(key, { opening: true })),
  // Last Stand Squad: the level and the squad picked, straight into the run; its board for the menu.
  lastGate: (hero, setup = null) => loadInto({ title: tname(LAST_GATE.title) }, () => enterLastGateSteps(hero, setup)),
  lastGateBoard,
  // Story mode (src/story/): its own screen over the fight behind the menus.
  story: () => story.open(),
  stats: (inputs) => deriveStats(buildBody(normaliseInputs(structuredClone(inputs)))),
  calorieRange: (inputs) => calorieRange(inputs, (FRAMES[inputs.frame] ?? FRAMES.medium).lean),
  hours: exerciseHours,
  // Bench and body fat across training 0..1 at these inputs' diet: the Training step's curve.
  trainingCurve: (inputs) => {
    const points = [];
    for (let step = 0; step <= 20; step += 1) {
      const exercise = step / 20;
      const sheet = deriveStats(buildBody(normaliseInputs(structuredClone({ ...inputs, exercise }))));
      points.push({ exercise, bench: Math.max(0, sheet.bench), bodyFat: sheet.bodyFat });
    }
    return points;
  },
  onMenu: (home) => { goHome = home; },
  audio,
  soundBench: () => soundBench.open(),
  hitFeel: { settings: hitFeel.settings, save: () => saveHitFeel(hitFeelStorage, hitFeel.settings) },
  // The picture's quality (levelmode/quality.js), for the settings: the modes, the one held, and holding another.
  quality: { modes: QUALITY_MODES, get: () => qualityMode, set: (mode) => boxer.quality(mode) },
  // The adaptive resolution (adaptres.js), for the settings: on or off, remembered.
  dynamicResolution: { get: () => resolution.enabled, set: (on) => boxer.adaptiveResolution(on) },
  // The camera's shutter and its breath (motionblur.js), for the settings.
  motionBlur: { levels: MOTION_BLUR_LEVELS, get: () => scene.motion.level, set: (level) => boxer.motionBlur(level) },
  cameraBreath: { get: () => scene.motion.breathe, set: (on) => boxer.cameraBreath(on) },
  // The follow camera's viewpoint (followcam.js CAMERA_VIEWS), for the settings.
  cameraView: { views: CAMERA_VIEWS, get: () => followCam.view(), set: (id) => boxer.cameraView(id) },
};
const menus = installMenus(menuGame);
// The sound bench straight from the address (?bench=sound).
if (/[?&]bench=sound\b/.test(location.search)) soundBench.open();
fit();
// The first visit opens straight in the training yard (Skip tutorial in its corner goes to the menu); after, the menu.
// The intro is kept for the home screen's "Watch the intro": half a minute is too long before the first fight.
if (tutorialWanted()) enterTutorial();
else menus.home();
requestAnimationFrame(frame);
// A look that needs its scripts loaded or its scene prepared (or one not found: it warns and stays toon) comes now, over the first bout.
if (activeLook().id !== startingLookId) switchLook(startingLookId);

// ---- Design sheets -------------------------------------------------------------

const SHEETS = {
  faces: {
    field: 'faceShape',
    options: [
      ['shonen', 'A · Shonen', 'angular jaw, pointed chin, sharp slanted eyes'],
      ['shojo', 'B · Shojo', 'soft round cheeks, small chin, big round eyes'],
      ['seinen', 'C · Seinen', 'longer face, squarer jaw, narrow eyes'],
    ],
    rows: [PRESETS.light, PRESETS.contender, PRESETS.heavy],
    // The stance is bladed: the face looks about 0.55 rad round from +x.
    camera: { distance: 1.55, pitch: 0.04, yaw: 0.12, height: 1.4 },
  },
  bodies: {
    field: 'bodyStyle',
    options: [
      ['lofted', '1 · Lofted', 'low-poly rings, lightly smoothed · ~5.9k triangles'],
      ['smoothed', '2 · Smoothed', 'anatomy field, coarse and relaxed · ~8k'],
      ['faceted', '3 · Faceted', 'flat-shaded low poly · ~0.8k'],
      ['sculpt', '4 · Sculpt', 'loft bent by anatomy: ribs, abs, folds · ~14k'],
      ['detail', '5 · Detail', 'loft + bump and occlusion map · ~6k + a map'],
      ['flesh', '6 · Flesh', 'anatomy field, hero close-ups · ~60k, ~1.5 s to build'],
      // Round two (bodystyles.js): skin textures, blended joins, a face that follows the body.
      ['v1', 'V1 · Painted loft', 'loft + albedo and occlusion maps · ~6k'],
      ['v2', 'V2 · Mapped loft', 'loft + albedo, normal, occlusion, roughness · ~6k'],
      ['v3', 'V3 · B baked on A', 'loft + the flesh field baked into its maps · ~6k'],
      ['v4', 'V4 · Sculpted + mapped', 'fine loft + maps · ~14k'],
      ['v5', 'V5 · Flesh-lite', 'coarse flesh field, painted per vertex · ~35k'],
      ['v6', 'V6 · Flesh hero', 'flesh field, painted per vertex · ~65k'],
      ['v7', 'V7 · Flesh-wrapped loft', 'loft wrapped on the flesh field + V2 maps · ~9k'],
    ],
    rows: [PRESETS.heavy, PRESETS.contender],
    // Inside the ropes (the ring edge is 3 m out), so none cross the view.
    camera: { distance: 2.75, pitch: 0.1, yaw: 0.15, height: 0.95 },
  },
  // One build fed for BMI 10 to 100: the extremes of the calorie slider.
  physiques: {
    options: [10, 17, 24, 45, 100].map((bmi) => [{ bmi }, `BMI ${bmi}`, '']),
    rows: [{ ...PRESETS.amateur, exercise: 0.3 }, { ...PRESETS.contender, exercise: 0.3 }],
    camera: { distance: 4.2, pitch: 0.08, yaw: 0.15, height: 0.95 },
  },
};

// One sheet per outfit: its three designs on a man (row 0) and a woman (row 1).
for (const kind of OUTFIT_KEYS) {
  SHEETS[`outfit-${kind}`] = {
    options: OUTFITS[kind].designs.filter((design) => !design.levelOnly).map((design, index) => [{ outfit: { kind, design: index } }, design.label, OUTFITS[kind].label]),
    // Worn by its own characters where it has any (a gown on the lady), else by a man and a woman.
    // Gowns stand wider than trousers.
    spacing: OUTFITS[kind].designs.some((design) => design.bottom?.kind === 'gown') ? 1.1 : undefined,
    rows: Object.values(PRESETS).filter((preset) => preset.outfit?.kind === kind).slice(0, 2).concat([PRESETS.light, PRESETS.contender]).slice(0, 2),
    // Wider for more designs, and above the ropes.
    camera: { distance: 2.9 + 0.7 * Math.max(0, OUTFITS[kind].designs.length - 3), pitch: 0.08 + 0.03 * Math.max(0, OUTFITS[kind].designs.length - 3), yaw: 0.15, height: 0.95 },
  };
}

// Every piece of headgear, on the outfit it goes with.
SHEETS.headgear = {
  options: [['casual', 'headset'], ['sports', 'cap'], ['hiking', 'boonie'], ['yakuza', 'hat'], ['commoner', 'headWrap'], ['knight', 'plume'], ['samurai', 'crest']]
    .map(([kind, item]) => [{ outfit: { kind, design: 0 }, accessories: [item] }, HEADGEAR[item].label, OUTFITS[kind].label]),
  rows: [PRESETS.heavy, PRESETS.contender],
  camera: { distance: 6.2, pitch: 0.12, yaw: 0.15, height: 1.2 },
};

/** The inputs a sheet option builds: a look field, an outfit, or a body fed to a BMI. */
function sheetInputs(sheet, row, value) {
  // A whole character as an option (a lineup of different people).
  if (value.inputs) return normaliseInputs(structuredClone(value.inputs));
  const inputs = normaliseInputs(structuredClone(sheet.rows[row]));
  if (sheet.field) return { ...inputs, look: { ...inputs.look, [sheet.field]: value } };
  if (value.outfit) return { ...inputs, outfit: value.outfit, accessories: value.accessories ?? defaultHeadgear(value.outfit.kind) };
  // (A body option may name its frame too: the same weight on a small frame and a large one, side by side.)
  const framed = value.frame ? { ...inputs, frame: value.frame } : inputs;
  const height = framed.heightCm / 100;
  return { ...framed, calories: Math.round(caloriesForWeight(framed, value.bmi * height * height, FRAMES[framed.frame].lean)) };
}

/** Line up every option of a sheet for one build (`row`), labelled, and frame them. */
function designSheet(kind, row = 0, closeUp = null, turn = 0, pick = null) {
  // `pick`: only these columns (a shortlist to choose from).
  // `kind`: a sheet's name, or a sheet itself ({ options, rows, camera }).
  const named = typeof kind === 'string' ? SHEETS[kind] : kind;
  const sheet = pick ? { ...named, options: pick.map((column) => named.options[column]) } : named;
  const spacing = sheet.spacing ?? { faces: 0.55, bodies: 0.8, physiques: 1.15 }[kind] ?? 0.85;
  const entries = sheet.options.map(([value, label], column) => ({ inputs: { ...sheetInputs(sheet, row, value), name: label }, corner: 'red', column }));
  const middle = (entries.length - 1) / 2;
  state.paused = true;
  state.world = createWorld(entries, { seed: 3 });
  clearGore(scene);
  // Option A on the left as the camera sees it (+z is screen left).
  state.world.fighters.forEach((fighter, index) => {
    placeFighter(fighter, 0, (middle - entries[index].column) * spacing);
    // A sheet stands at ease unless it asks for the guard (the shoulders are judged with the arms up).
    fighter.handsDown = !sheet.guard;
    // Turn the bladed stance so the face, not the hips, points at the camera.
    fighter.yaw = -0.5 + turn;
  });
  advance(state.world, 0.6, null, STEP);
  // A sheet is a still to compare: every body in its own style at once, not the plain loft first.
  SKIN_BUILD.now = true;
  try {
    rebuildViews();
  } finally {
    SKIN_BUILD.now = false;
  }
  // A close-up frames one option from any side: { column, yaw, pitch, distance }.
  const { distance, pitch, yaw, height } = { ...sheet.camera, ...closeUp };
  Object.assign(scene.orbit, { distance, pitch, yaw });
  const focusZ = closeUp ? state.world.fighters[closeUp.column].x[P.pelvis * 3 + 2] : 0;
  $('#banner').hidden = true;
  for (let pass = 0; pass < 3; pass += 1) {
    scene.orbit.target.set(0, height, focusZ);
    draw(0);
  }
  // Labels under each option of the framed row.
  const overlay = document.querySelector('#sheet-labels') ?? document.body.appendChild(Object.assign(document.createElement('div'), { id: 'sheet-labels' }));
  overlay.replaceChildren();
  overlay.hidden = Boolean(closeUp);
  const box = canvas.getBoundingClientRect();
  sheet.options.forEach(([, label, note], column) => {
    if (kind === 'physiques') {
      const stats = deriveStats(state.world.fighters[column].body);
      note = `${stats.weight.toFixed(0)} kg · ${(stats.bodyFat * 100).toFixed(0)}% fat · ${entries[column].inputs.calories} kcal`;
    }
    const fighter = state.world.fighters[column];
    const anchor = new THREE.Vector3(fighter.x[P.pelvis * 3], kind === 'faces' ? fighter.x[P.neck * 3 + 1] - 0.2 : 0.35, fighter.x[P.pelvis * 3 + 2]).project(scene.camera);
    const tag = document.createElement('div');
    tag.className = 'sheet-label';
    tag.innerHTML = `<b>${label}</b><span>${note}</span>`;
    tag.style.left = `${box.left + ((anchor.x + 1) / 2) * box.width}px`;
    tag.style.top = `${box.top + ((1 - anchor.y) / 2) * box.height}px`;
    overlay.append(tag);
  });
  document.body.classList.add('sheet');
  return state.world.fighters.length;
}

/**
 * Test hook: a fight of any inputs, red against blue (each a list of
 * partial inputs over the contender preset), at a distance, paused or not.
 */
function fight(red, blue, { seed = 1, distance = null, paused = false, place = state.place } = {}) {
  const build = ({ preset = 'contender', ...inputs }) => ({ ...structuredClone(PRESETS[preset] ?? LEVEL_PRESETS[preset]), ...inputs });
  const entries = [...red.map((inputs) => ({ inputs: build(inputs), corner: 'red' })), ...blue.map((inputs) => ({ inputs: build(inputs), corner: 'blue' }))];
  document.body.classList.remove('sheet');
  document.querySelector('#sheet-labels')?.replaceChildren();
  state.world = createWorld(entries, { seed, arena: PLACE_ARENAS[place], place });
  clearGore(scene);
  setPlace(scene, place, PLACE_ARENAS[place]);
  if (distance && state.world.fighters.length === 2) {
    placeFighter(state.world.fighters[0], -distance / 2, 0);
    placeFighter(state.world.fighters[1], distance / 2, 0);
  }
  state.eventCursor = 0;
  state.finishedAt = null;
  state.paused = paused;
  resetDrama(state.drama);
  resetChargeFeel();
  watchCam = createWatchCam();
  $('#banner').hidden = true;
  rebuildViews();
  return state.world.fighters.map((fighter) => fighter.style);
}

// Photo faces (photoface.js; #faces=off for the drawn ones): the fighters are drawn again once the faces' manifest is in. The harness turns them on and off.
const redrawWithPhotoFaces = (count) => {
  // The builder forms offer the origins of the faces there are (fillOriginRows): filled before the manifest was in, again now.
  if (count) for (const corner of ['red', 'blue', 'hero']) fillCornerForm(corner);
  if (!count || !state.world) return count;
  clearCrowdTemplates(scene);
  rebuildViews();
  return count;
};
if (photoFacesOn()) loadPhotoFaces().then(redrawWithPhotoFaces);
window.__photoFaces = {
  set: (on) => setPhotoFaces(on).then(() => { clearCrowdTemplates(scene); for (const corner of ['red', 'blue', 'hero']) fillCornerForm(corner); return photoFacesOn(); }),
  stats: photoFaceStats,
  // The faces' fill on their ambient light (photoface.js PHOTO_FACES.fill): for the next heads and the ones in the scene now.
  fill: (value) => setPhotoFill(value, scene.scene),
};

// The looks harness (looksbench.js): staged still-lifes, shots and timings, for comparing looks.
installLooksBench({
  state,
  scene,
  looks: { list: lookList, current: () => activeLook().id, set: switchLook },
  setGame,
  forgetPlaces: () => forgetPlaces(scene),
  chooseLevel,
  fight,
  // The first visit's intro is over the scene until skipped.
  introPlaying,
  skipIntro,
  finishBuilding: () => boxer.finishBuilding(),
  // Exact frames of `dt` s: the world stepped without the time budget, the views updated, nothing drawn.
  exactFrames: (count, dt) => {
    for (let index = 0; index < count; index += 1) {
      tick(dt, { budget: Infinity });
      draw(dt, { render: false });
    }
  },
  draw,
  render: () => render(scene),
  resize: (width, height) => resize(scene, width, height),
  fit,
});

// Test hook: step the world by seconds without the frame clock.
const boxer = window.boxer = {
  state,
  // The menus' own entries (menuGame: match, level, onStage, tutorial...), called as a menu's button calls them.
  menuGame,
  // Story mode's test hooks (src/story/storyview.js): open, begin, answer(i), autoplay(on), endBattle, skipLine, state(), language(l).
  story: story.hooks,
  // Any work behind the loading screen as a story button does it (storyview.js behindLoad): `work` a function or generator.
  loading: (info, work) => loadInto(info, work),
  scene,
  // Last Stand Squad at this level ('samurai', 'knight', 'mongol', 'police': lastgate.js LAST_GATE_MODES), from anywhere
  // (tests, shots); `setup` its squad ({ men, places }), else the level's own five at their posts.
  lastGate: (hero = 'samurai', setup = null) => {
    menus.close();
    enterLastGate(hero, setup);
  },
  // The intro: end it now (true if it was playing), as Skip does; or play it again.
  skipIntro,
  // A fighter's portrait drawn live (never from the sheets), and the man an armour set's portrait shows: tools/portraits.mjs draws the sheets with them.
  drawPortrait: (inputs, yaw, frame) => drawPortrait(inputs, yaw ?? -0.45, frame ?? null),
  setModel,
  playIntro: () => playIntro(introStage, () => goHome()),
  // Cheaper scenery (scenerylod.js) on or off, to compare in the same page; no argument: whether it is on. `sceneryLodStats` says what was swapped in the place shown.
  sceneryLod: (on) => {
    if (on !== undefined) {
      setSceneryLod(scene, on);
      cameraRig.forget();
    }
    return sceneryLodOn();
  },
  sceneryLodStats: () => sceneryLodStats(scene),
  // Whether the detail maps are drawn (detailmaps.js; `#maps=off` in the address draws the armour and the castle as before).
  detailMaps: () => DETAIL_MAPS.on,
  // The helmets' and masks' designs (helmstyle.js): `helmStyle({ helmets: 'now', masks: 'now', kettle: 'b' })` draws the fighters again in them; no argument: the ones in force.
  helmStyle: (style) => {
    if (!style) return setHelmStyle();
    const now = setHelmStyle(style);
    if (state.world) {
      clearCrowdTemplates(scene);
      rebuildViews();
    }
    return now;
  },
  // Fighters waiting for their V7 skin ({ waiting, bodies }); `finishSkins()` builds and swaps them all now (tests, shots).
  skins: () => skinBuildStats(),
  finishSkins: () => pumpSkinBuilds(scene, Infinity),
  // How skins are built (render.js SKIN_BUILD: workers, slice ms, reach), to tune or compare.
  skinBuild: SKIN_BUILD,
  // The body style fighters are drawn in from the next build on (bodystyles.js: 'base' the default, 'v7' and 'lofted' the ones before it); no argument: the one in force.
  bodyStyle: (style) => {
    if (BODY_STYLES.includes(style)) setBodyStyle(style);
    return BODY_STYLE;
  },
  // Trailer capture: a rider and his horse put at (x, z) facing `yaw` (physics/mounted.js placeMounted): the joust's two lanes.
  // Each horse's bard swing now (horseview.js BARD_SWAY: the skirt's offset in the horse's frame, m), or null (tests).
  bardSwing: () => (state.horseViews ?? []).map((view) => view.swaying?.uniform.value.toArray() ?? null),
  placeRider: (id, x, z, yaw) => placeMounted(state.world.fighters[id], x, z, yaw),
  // Trailer capture: the menus shut over a fight started by a hook (fight() leaves them open).
  closeMenus: () => menus.close(),
  // Trailer capture: the page's own loop stops (true) and boxer.playFrames is the only clock; false gives it back.
  capture: (on) => {
    if (on !== undefined) state.captureHeld = Boolean(on);
    return Boolean(state.captureHeld);
  },
  // Trailer capture's extra-high mode: every man drawn as his own full model (no crowd bodies, far bodies, distance cuts of ink, shadow or
  // skin), the views rebuilt now; false: as the game draws. No argument: whether it is on.
  fullModels: (on) => {
    if (on !== undefined) {
      FULL_MODELS.on = Boolean(on);
      crowdLod.enabled = !on;
      CROWD_VIEW.inkDistance = on ? 1e4 : 16;
      STAGE_CROWD_VIEW.inkDistance = on ? 1e4 : 10;
      SKIN_BUILD.farDistance = on ? 1e4 : 30;
      if (state.world) rebuildViews();
      pumpSkinBuilds(scene, Infinity);
    }
    return FULL_MODELS.on;
  },
  // Trailer capture: the fight AI plays the player's man (true) or the player does (false).
  autopilot: (on) => {
    if (on !== undefined) state.autopilot = Boolean(on);
    return Boolean(state.autopilot);
  },
  // Recording (sim.js createRecorder): `record(true)` records every bout made from then on (its setup, then the orders,
  // actions and steps that reach it); `recording()` the bout's recording so far, as JSON-ready data, for tools/replay.js.
  // (`{ hashEvery }`: the world's hash kept every so many steps, 60 unless said: 1 finds the step a replay parts at.)
  record: (on = true, { hashEvery = 60 } = {}) => {
    state.recordBouts = on ? { hashEvery } : null;
    return Boolean(state.recordBouts);
  },
  recording: () => (state.recorder?.world === state.world ? state.recorder.recorder.finish(state.world) : null),
  // The simulation's worker (simhost.js, simworker.js; the user's call, 2026-11-30): `simWorker(true)` steps the bouts made from
  // then on in a thread of their own where they can be (`?simworker=1` in the address does it from the start), false on the page.
  // Returns whether it is asked for and how this bout is stepped ('worker', 'starting', 'page').
  simWorker: (on) => {
    if (on !== undefined) SIM_WORKER_FLAG.on = Boolean(on);
    const host = simHostFor(state.world);
    return { on: SIM_WORKER_FLAG.on, stepped: host ? (host.phase === 'running' ? 'worker' : 'starting') : 'page' };
  },
  // Each tick's [time, steps, ms] (the last 4096); `clear` empties it after reading.
  // Profiling: true starts timing each man's view update by kind (full, faced, crowd, far, batched, horse); false stops and
  // returns the sums ({ kind: { ms, updates, each } }, each the mean ms of one update).
  // The view budget (viewbudget.js): false poses every man every frame as before it (for comparison), true as budgeted. Returns
  // whether it is on, the tier it reads and that tier's table.
  viewBudget: (on) => {
    if (on !== undefined) viewBudgetSwitch.on = Boolean(on);
    return { on: viewBudgetSwitch.on, tier: viewTier(), budget: viewBudgetOf(viewTier()) };
  },
  viewCosts: (on) => {
    const kept = viewCosts;
    viewCosts = on ? {} : null;
    if (!kept) return null;
    for (const entry of Object.values(kept)) entry.each = +(entry.ms / entry.updates).toFixed(4);
    return kept;
  },
  tickLog: (clear) => {
    const kept = tickLog.slice();
    if (clear) tickLog.length = 0;
    return kept;
  },
  // Each frame's [time, interval ms, steps, simulation ms, views ms, render ms, work ms] (the last 8192); `clear` empties it after reading.
  frameLog: (clear) => {
    const kept = frameLog.slice();
    if (clear) frameLog.length = 0;
    return kept;
  },
  // A custom battle made and entered from code, watched (or played as `side`), the same each time for the same `seed` (tools/mobilebench.mjs,
  // shots): `men` a side of each of `factions` on `map` (custombattle.js CUSTOM_BATTLE.maps; a corner's faction, or [its own, ...allies]), each a random army rolled from the seed at `tier`,
  // its `horse` men farthest out on the flanks changed for its first mounted units (a random army has few riders or none).
  // Returns how many stand on each side, how many ride and how many shoot.
  customBattle: ({ map = CUSTOM_BATTLE.first.map, factions = CUSTOM_BATTLE.first.factions, men = 50, horse = 0, tier = CUSTOM_BATTLE.first.tier, seed = 1, side = 'watch' } = {}) => {
    skipIntro();
    menus.close();
    const sides = Object.fromEntries(['red', 'blue'].map((corner, index) => {
      const made = freshSide(map, factions[corner], corner, { men, tier, seed: seed * 2 + index });
      const riders = customUnitsOf(factions[corner]).filter((unit) => unit.mounted);
      const flanks = made.men.map((man, at) => at).filter((at) => !made.men[at].leads).sort((a, b) => Math.abs(made.men[b].at[1]) - Math.abs(made.men[a].at[1]));
      if (riders.length) flanks.slice(0, horse).forEach((at, nth) => { made.men[at] = { ...made.men[at], unit: riders[nth % Math.min(3, riders.length)].id }; });
      return [corner, made];
    }));
    const held = (corner) => [factions[corner]].flat();
    const battle = settleBattle({ map, factions: { red: held('red')[0], blue: held('blue')[0] }, allies: { red: held('red').slice(1), blue: held('blue').slice(1) }, sides, lead: null, tier });
    // (The bout's own seed: newBoutSteps takes the next one.)
    state.seed = seed - 1;
    state.sideAsked = false;
    enterLevel(CUSTOM_BATTLE.key, customSetup(battle));
    if (!$('#side-pick').hidden) $(`#side-pick [data-side="${side}"]`).click();
    boxer.finishBuilding();
    const fighters = state.world.fighters;
    return { men: fighters.length, red: fighters.filter((fighter) => fighter.corner === 'red').length, mounted: fighters.filter((fighter) => isMounted(fighter.body.inputs)).length, shooters: fighters.filter((fighter) => STYLES[fighter.style]?.ranged).length };
  },
  // A large battle's circle of men in full (detailload.js): the share now, the modelled cost a step (smoothed, ms of the
  // reference machine), the step's counts and the quality its budget is read by. `detailLoad(share)` holds a share (1: never
  // shrunk), null lets the cost model choose again.
  detailLoad: (share) => {
    if (share !== undefined) detailPinned = share;
    return { ...state.world.detailLoad, share: state.world.detailShare ?? 1, pinned: detailPinned, on: tableOn(state.world), quality: state.world.simQuality, counts: { ...state.world.stepLoad } };
  },
  // Adaptive resolution (adaptres.js): on or off (off: the full pixel ratio, kept; remembered), and what it is doing now; no argument: just that.
  // The camera's shutter (motionblur.js): 'off', 'subtle' or 'cinematic', kept as the settings keep it; `{ hooks: true }` streaks the
  // frames the test hooks play too (playFrames: for shots and timings of it), which are stills otherwise. Returns what is in force.
  motionBlur: (level, { hooks } = {}) => {
    if (MOTION_BLUR_LEVELS.includes(level)) {
      scene.motion.level = level;
      try { motionStore()?.setItem(MOTION_BLUR.storageKey, level); } catch { /* kept for the session only */ }
    }
    if (hooks !== undefined) scene.motion.hooks = Boolean(hooks);
    return { level: scene.motion.level, hooks: scene.motion.hooks, breathe: scene.motion.breathe, device: motionBlurDefault(device) };
  },
  // The follow camera's viewpoint ('left', 'behind', 'right': followcam.js CAMERA_VIEWS), kept.
  cameraView: (id) => {
    if (id !== undefined) {
      followCam.setView(id);
      try { globalThis.localStorage?.setItem(CAMERA_VIEW_KEY, followCam.view()); } catch { /* kept for the session only */ }
    }
    return followCam.view();
  },
  // The camera's breath (motionblur.js breathOffset): on or off, kept.
  cameraBreath: (on) => {
    if (on !== undefined) {
      scene.motion.breathe = Boolean(on);
      try { motionStore()?.setItem(MOTION_BLUR.breathKey, on ? 'on' : 'off'); } catch { /* kept for the session only */ }
    }
    return scene.motion.breathe;
  },
  adaptiveResolution: (on) => {
    if (on !== undefined) {
      resolution.set(on, scene);
      writeDynamicResolution(typeof localStorage === 'undefined' ? null : localStorage, resolution.enabled);
    }
    return resolution.info(scene);
  },
  // The open air (env/): put a weather on ('clear', 'cloudy', 'overcast', 'rain', 'mist', 'snow', 'dust'; null: each place's own), or with no
  // argument say what is in force ({ on, place, weather, tier, weathers, wind }).
  weather: (name) => {
    if (name !== undefined) envSetWeather(scene, name);
    return envInfo(scene);
  },
  // The water on the fighters (wetness.js, wetview.js), for a review. `wet(amount)`: every man held that wet (0..1) all
  // over; `wet(amount, { level })`: as if he had stood in water to `level` m over the ground's own height 0; `sweat(amount)`
  // and `mud(amount)` likewise; null lets them go, to dry and sweat as the world has it. No argument: each man's state now.
  wet: (amount, { level } = {}) => (amount === undefined ? state.views.map((view) => wetInfo(wetnessOf(view.fighter))) : wetHold(state.views, amount === null ? null : level === undefined ? { water: amount, rain: amount } : { water: amount, level })),
  sweat: (amount) => (amount === undefined ? boxer.wet() : wetHold(state.views, amount === null ? null : { sweat: amount })),
  mud: (amount) => (amount === undefined ? boxer.wet() : wetHold(state.views, amount === null ? null : { mud: amount })),
  // The open air on or off (off: every place as it was before it); no argument: what is in force.
  env: (on) => {
    if (on !== undefined) envSetEnabled(scene, on);
    return envInfo(scene);
  },
  // The device's class (deviceclass.js): what it was taken for and why, the tier its men are drawn on now and with what share of the
  // written reaches; `deviceClass('phone' | 'tablet' | 'desktop')` puts a class on by hand (null: back to the device's own).
  deviceClass: (kind) => {
    if (kind !== undefined) {
      device = deviceClassOf(deviceSignals, kind);
      Object.assign(resolutionConfig, { battleRatioMost: device.battleRatioMost, minRows: device.minRows });
      envSetDevice(scene, device);
      holdQuality(scene);
    }
    return { ...device, signals: deviceSignals, picture: { ...PICTURE_NOW }, tier: pictureTier() };
  },
  // The quality of the stage's picture: 'auto' (a ladder of pixels and tiers walked by the frame times), 'high' (everything, full pixels) or 'low' (the cheapest
  // picture, the fewest pixels); remembered. No argument: what it is doing now ({ mode, tier, ratio, ... }).
  quality: (mode) => {
    if (QUALITY_MODES.includes(mode)) {
      qualityMode = mode;
      writeQuality(typeof localStorage === 'undefined' ? null : localStorage, mode);
      holdQuality(scene);
      qualitySelect.value = mode;
    }
    return { mode: qualityMode, ...resolution.info(scene) };
  },
  // What the stage paints now (levelmode/visibility.js): sections in detail, silhouettes, chunks, decals, hidden men, and each section's state.
  painted: () => stageView?.painted?.() ?? null,
  introPlaying,
  // Move the intro on (its own clock, s) without frames; the shot it is on, null once over.
  introStep: stepIntro,
  designSheet,
  // The camera's rig (camerarig.js): `update`'s last answer, its cost in ms a frame and how much of the place is taken as occluders (`stats(scene)`).
  cameraRig: {
    stats: () => cameraRig.stats(scene),
    arm: cameraRig.arm,
    // Profiling: the arm's cost (ms a frame) over `frames` solves of the camera as it stands, the camera put where it is wanted each time (a view blocked, it is every frame's work).
    bench: (frames = 300) => {
      const world = state.world;
      const options = { terrain: world.stage ? world.arena.terrain : null, room: world.stage ? null : cameraWalls, free: state.mode !== 'play', dt: 1 / 60 };
      const started = performance.now();
      for (let index = 0; index < frames; index += 1) {
        placeCamera(scene, null);
        cameraRig.update(scene, options);
      }
      return (performance.now() - started) / frames;
    },
  },
  // The watching camera's state ({ mode: 'auto' | 'free', focus }) and its two verbs, as a tap and 'Frame all' do them.
  watchCam: () => watchCam,
  // Each man's rigid pieces joined into a few meshes (rigidmerge.js): what each is now; `on` (true/false) turns it on or off first.
  rigidMerge: (on) => {
    if (on !== undefined) rigidMergeSwitch(scene, state.views, on);
    return rigidReport(state.views);
  },
  // The man under a point on the screen (what a tap picks), or null.
  manAt,
  focusOn: (id) => focusOn(watchCam, id),
  frameAll: () => frameAll(watchCam),
  presets: PRESETS,
  fight,
  // Open a level (its key in SCENARIOS), as its menu button does; null for the sandbox.
  level: chooseLevel,
  // Level mode: open a stage (a key of STAGES, levelmode/stages.js) in play mode, walking; returns the sections active at its start.
  levelMode: (key = 'testyard', options = {}) => {
    menus.close();
    enterStage(key, options);
    boxer.finishBuilding();
    return state.world.stage.active;
  },
  // A story interlude (story/chapters/index.js INTERLUDES, by id: 'lastNight') begun by itself, as the Story screen's button does;
  // `state()` what it is doing, `pick(who)` its choice made ('father' | 'daughter').
  interlude: {
    begin: (id = 'lastNight', { alone = true } = {}) => {
      menus.close();
      const def = INTERLUDES.find((each) => each.id === id);
      if (!def) throw new Error(`no interlude called ${id}`);
      return Boolean(interlude.begin(def, { alone }));
    },
    state: () => interlude.state(),
    pick: (who) => interlude.pick(who),
  },
  // A story place walked freely, outside any chapter (places/storyplaces.js: 'canaltown', 'pyongyang'): `weather` a name of
  // the place's weathers ('damp', 'rain', 'dry'...) or the kit's values. `as`: a preset's name (body.js PRESETS, else Level Mode's LEVEL_PRESETS) to walk as, for pictures; `?place=<key>&weather=<name>` in the address opens one.
  roam: (key = 'canaltown', { weather = null, at = null, facing = null, as = null } = {}) => {
    skipIntro();
    menus.close();
    document.body.classList.remove('sheet');
    const entry = STORY_PLACES[key];
    if (!entry) throw new Error(`no story place called ${key} (${Object.keys(STORY_PLACES).join(', ')})`);
    const { world } = enterStoryRoam(key, { inputs: as && (PRESETS[as] ?? LEVEL_PRESETS[as]) ? PRESETS[as] ?? LEVEL_PRESETS[as] : story.heroInputs(), weather: typeof weather === 'string' && entry.weathers[weather] ? { name: weather, ...entry.weathers[weather] } : weather, at, facing });
    return { place: entry.place, terrain: world.arena.terrain.solids?.length ?? null };
  },
  // The camera held for a picture: its eye `at` [x, y, z] looking `to` [x, y, z], whatever the game's own camera would do;
  // `eye(null)` lets go.
  eye: (at = null, to = null) => {
    heldEye = at && to ? { at, to } : null;
    return heldEye;
  },
  // The weather of the town kit's place now (townkit/weather.js: wet, pool, snow, rain 0..1, mist, fog [near, far]): `placeWeather({ wet: 1, pool: 0.8, rain: 1 })`
  // sets the view's (the place follows it each frame); nothing given, what is drawn now.
  placeWeather: (values = null) => {
    if (values) scene.weather = { ...scene.weather, town: { ...scene.weather?.town, ...values } };
    return values ? scene.weather.town : tkWeatherNow();
  },
  storyPlaces: STORY_PLACES,
  // The canal town's people (townfolkview.js): what each is doing; `seconds` steps them alone that long first (for pictures).
  // Pyongyang's dead by night (slaughterview.js): what is drawn of them.
  slaughter: () => slaughterInfo(scene),
  townfolk: (seconds = 0) => {
    for (let left = seconds; left > 1e-9; left -= 1 / 30) townfolkFrame(scene, state.world, Math.min(1 / 30, left));
    return townfolkInfo(scene);
  },
  storyPlaceWeather,
  // The look of the Dunnottar stage (levelmode/stagelooks.js): `stageLook()` says which (and the names); `stageLook(name)` changes it now; `stageLook(undefined, { still: true })` stops the lightning.
  // A strike now (`stageStrike(true)` holds it at its first crack, for a picture; `stageStrike(null)` lets go).
  stageStrike: (hold = false) => { stormStrikeNow(hold); return true; },
  stageLook: (name, options) => (name === undefined && !options ? { look: stormLook(), looks: stageLookNames() } : chooseStageLook(name, options)),
  // The stage now: its world's `stage` (def, active sections, mechanism states), and the verbs: put a gate or ladder in a state, pull a lever.
  // The player's systems in the stage (levelmode/level.js): the run, what the button offers, and the verbs (for the console and tests).
  // (Named levelRun: `level` above opens a Battle Mode level, and a second `level:` key would shadow it.)
  levelRun: () => {
    const world = state.world;
    return {
      run: world.stage?.level ?? null, world,
      context: () => contextFor(world), near: () => interactions(world).map((entry) => `${entry.id}:${entry.distance.toFixed(2)}`),
      act: () => interact(world), use: (kind) => useItem(world, kind), rest: () => restAtPoint(world, world.stage.def.sections.find((section) => section.rest).rest),
      // Stand the player at a place of the stage ([x, y, z]), facing yaw.
      put: (at, yaw = 0) => { placeOnFloor(world.fighters[0], at[0], at[2], at[1], yaw); return true; },
      // The boss struck down by hand (the ending follows: his door opens; the back room, the horde, the chute: levelmode/ending.js); Noname too (the sewer gone
      // through first); the drop down the privy now (as its button does, while the horde comes); the ending's state.
      killBoss: () => killBoss(world),
      killNoname: () => killNoname(world),
      drop: () => dropDown(world),
      ending: () => endingOf(world),
      // The boss's cutscene as it stands (null when none plays), and a skip.
      cutscene: () => cutsceneDirector.state,
      skipCutscene: () => cutsceneDirector.skip(),
      hurt: (amount = 0.05) => { const me = world.fighters[0]; me.bleed = (me.bleed ?? 0) + amount; return me.bleed; },
    };
  },
  // `awareness()`: what each man is doing (idle, patrol, aggro, search, return, flee, cower, follow, stayed); `free(id)`: a prisoner (spawn id) becomes an ally who follows; `gather()`: the followers to the player's side; `overlay(on)`: a letter over each head.
  stage: () => ({
    run: state.world.stage ?? null, set: (id, to) => setMechanism(state.world, id, to), pull: (id) => pullLever(state.world, id), view: stageView,
    awareness: () => awarenessReport(state.world),
    free: (id) => freePrisoner(state.world, id),
    gather: () => gatherFollowers(state.world),
    overlay: (on = true) => {
      awarenessOverlay ??= createAwarenessOverlay(scene.renderer.domElement);
      awarenessOverlay.show(on);
      return on;
    },
  }),
  // The training yard, as the Levels menu opens it (any menu screen closed); its run (step, progress).
  tutorial: () => {
    menus.close();
    enterTutorial();
  },
  tutorialRun: () => tutorial.run,
  // The battle tutorial (battletutorial.js), as Settings opens it; its run is tutorialRun's, sent to a step by tutorialAt.
  battleTutorial: () => {
    menus.close();
    enterBattleTutorial();
  },
  battleTutorialState: () => ({ active: battleTut.active, step: tutorial.run?.step?.key ?? null, mistake: tutorial.run?.mistake ?? null, guide: battleGuide.shown, restarts: battleTut.restarts, seen: battleTut.lastSeen }),
  // A guide put up as a mistake would (for a review of its look): 'range' or 'flank'.
  battleGuide: (kind) => drawBattleGuide(kind === 'range' ? 'earlyFire' : 'earlyCharge'),
  // The yard's run sent to a step (its staging as it begins: the bow laid, the harness stood, the knight come on), for a review.
  tutorialAt: (key) => tutorial.restartAt?.(key),
  // The yard's gold marks (yardkit.js): where each shows.
  yardKit: () => yardKit.marks.map(({ sprite }) => ({ visible: sprite.visible, at: sprite.position.toArray() })),
  // Whether this visitor has been through the yard; forget it (the next load opens in the yard again).
  tutorialDone,
  forgetTutorial: () => {
    forgetTutorial();
    try {
      localStorage.removeItem(TUTORIAL.storageKey);
    } catch {
      // Nothing kept to forget.
    }
  },
  // Dev tool: every control on the screen now, judged for size, place and whether anything covers it (uicheck.js).
  checkButtons,
  // The sound (audio/engine.js): its state and mixer; the bench (audio/bench.js).
  audio,
  soundBench: () => soundBench.open(),
  preview,
  // The fight's attack controls: 'target' (tap his man himself, the default) or 'buttons' (fightui/index.js); remembered.
  fightUi: (id) => fightUiChoose(id),
  fightMarks,
  // The hit feel (hitfeel.js): its settings (changed in place), what it is doing now; its view (felt(result): a blow's mist, thump, vibration).
  hitFeel,
  hitFeelView,
  // The beats' sparks, light and blade trails (combatfx.js): burst(kind, at, { strength, along }), its ribbons.
  combatFx,
  // The page's pace now (1, or less in a hit-stop or a slow moment), and frames played with it as the page's own loop plays
  // them, hit-stops and all: for shots of the beats, frame by frame (boxer.capture(true) first, as for playFrames, which never
  // has a hit-stop).
  pace: () => fightPace(),
  feelFrames: (count, dt = 1 / 60) => {
    for (let index = 0; index < count; index += 1) {
      buildQueuedViews();
      if (!state.paused && !state.viewQueue?.length) tick(dt * state.speed * fightPace(), { budget: Infinity });
      stageSectionsMissing({ now: true });
      draw(dt);
      pumpSkinBuilds(scene);
    }
  },
  // The weapon arts' drama (artdrama.js): what it is doing now; its view.
  artDrama,
  artDramaView,
  // The mounted charge's feel (chargefeel.js): its level now; its view.
  chargeFeel,
  chargeFeelView,
  throw: (move, zone, who = 0) => throwPunch(state.world, state.world.fighters[who], move, zone),
  // Knock a fighter's weapon out of his hand, sideways.
  disarm: (who = 0) => dropWeapon(state.world, state.world.fighters[who], 'disarmed', [0, 1.2, 2.2]),
  // Send a fighter crawling away, as a badly hurt man in a panic does.
  crawl: (who = 0) => startCrawl(state.world, state.world.fighters[who], 'crawls away'),
  // Crowd drawing by distance (far bodies, off-screen men left out, fewer shadows) on or off, to compare the two in one page; returns whether it is on.
  // The crowd men near the camera built in full (nearfaces.js): its settings, to tune and to compare, and who is built so now.
  nearFaces: () => ({ config: NEAR_FACES, near: [...(state.nearFaces?.near ?? [])], eye: scene.camera.position.toArray(), headAt: P.head * 3 }),
  lod: (on) => {
    if (on !== undefined) crowdLod.enabled = Boolean(on);
    return crowdLod.enabled;
  },
  // The far men drawn in batches (crowdbatch.js) on or off, to compare the two in one page; returns whether it is on.
  crowdBatch: (on) => {
    if (on !== undefined) CROWD_BATCH.on = Boolean(on);
    return CROWD_BATCH.on;
  },
  // What the scene holds in memory (memstats.js): geometry and texture bytes, the biggest, a man's own by tier; three's own counts.
  memory: (options) => ({ ...memoryStats(scene.scene, state.views, options), info: { ...scene.renderer.info.memory, programs: scene.renderer.info.programs?.length ?? 0 }, men: state.world?.fighters.length ?? 0 }),
  // Play `count` real frames of `dt` s each, as the page's own loop would (tests, profiling).
  playFrames: (count, dt = 1 / 60) => {
    for (let index = 0; index < count; index += 1) {
      buildQueuedViews();
      if (!state.paused && !state.viewQueue?.length) tick(dt * state.speed * paceNow(), state.captureHeld ? { budget: Infinity } : undefined);
      stageSectionsMissing({ now: true });
      draw(dt);
      pumpSkinBuilds(scene);
    }
  },
  // Profiling: a level entered as its menu button does, watched (or played as `side`), its armies built.
  enterLevel: (key, side = 'watch') => {
    menus.close();
    enterLevel(key);
    if (!$('#side-pick').hidden) $(`#side-pick [data-side="${side}"]`).click();
    boxer.finishBuilding();
  },
  // Profiling: `frames` frames of 1/60 s, each timed in its three parts (ms, averaged): the
  // simulation (no time budget), the views updated, and the picture drawn (waited for on the GPU).
  bench: (frames = 60) => {
    const gl = scene.renderer.getContext();
    const pixel = new Uint8Array(4);
    const finish = () => gl.readPixels(0, 0, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel);
    const totals = { physics: 0, views: 0, render: 0 };
    finish();
    for (let index = 0; index < frames; index += 1) {
      const started = performance.now();
      tick(STEP, { budget: Infinity });
      const stepped = performance.now();
      draw(STEP, { render: false });
      const updated = performance.now();
      render(scene);
      finish();
      totals.physics += stepped - started;
      totals.views += updated - stepped;
      totals.render += performance.now() - updated;
    }
    const average = (value) => Math.round((value / frames) * 100) / 100;
    const info = scene.renderer.info.render;
    return { physics: average(totals.physics), views: average(totals.views), render: average(totals.render), frame: average(totals.physics + totals.views + totals.render), calls: info.calls, triangles: info.triangles, fighters: state.world.fighters.length, down: state.world.fighters.filter((fighter) => fighter.state !== 'up').length, time: Math.round(state.world.time * 10) / 10 };
  },
  // Finish an army's models now (tests; the page builds them a few a frame).
  finishBuilding: () => {
    while (state.viewQueue?.length) state.views.push(state.buildView(state.viewQueue.shift()));
    showMustering();
  },
  // The fallen kept in the walk after a battle (enterStoryRoam): how many; `show` false hides them (to measure what they cost).
  storyFallen: (show) => {
    if (show !== undefined && storyFallenStill) storyFallenStill.group.visible = Boolean(show);
    return { bodies: storyFallenStill?.bodies ?? 0, draws: storyFallenStill?.draws ?? 0, triangles: storyFallenStill?.triangles ?? 0, debris: storyFallenStill?.debris ?? 0, snow: storyFallenStill?.laid?.map((share) => +share.value.toFixed(3)) ?? [] };
  },
  advance: (seconds) => {
    tick(seconds, { budget: Infinity });
    draw(0);
  },
  // Profiling: a level entered as its menu button does, watched (or played as `side`), its armies built.
  enterLevel: (key, side = 'watch') => {
    menus.close();
    enterLevel(key);
    if (!$('#side-pick').hidden) $(`#side-pick [data-side="${side}"]`).click();
    boxer.finishBuilding();
  },
  // Profiling: `frames` frames of 1/60 s, each timed in its three parts (ms, averaged): the
  // simulation (no time budget), the views updated, and the picture drawn (waited for on the GPU).
  bench: (frames = 60) => {
    const gl = scene.renderer.getContext();
    const pixel = new Uint8Array(4);
    const finish = () => gl.readPixels(0, 0, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel);
    const totals = { physics: 0, views: 0, render: 0 };
    finish();
    for (let index = 0; index < frames; index += 1) {
      const started = performance.now();
      tick(STEP, { budget: Infinity });
      const stepped = performance.now();
      draw(STEP, { render: false });
      const updated = performance.now();
      render(scene);
      finish();
      totals.physics += stepped - started;
      totals.views += updated - stepped;
      totals.render += performance.now() - updated;
    }
    const average = (value) => Math.round((value / frames) * 100) / 100;
    const info = scene.renderer.info.render;
    return { physics: average(totals.physics), views: average(totals.views), render: average(totals.render), frame: average(totals.physics + totals.views + totals.render), calls: info.calls, triangles: info.triangles, fighters: state.world.fighters.length, down: state.world.fighters.filter((fighter) => fighter.state !== 'up').length, time: Math.round(state.world.time * 10) / 10 };
  },
  // Blood (tests, shots): throw `count` drops from a point; let the blood alone run on `seconds` (drops fall, stains, clouds in water).
  blood: {
    spawn: (at, direction = [0, 1, 0], count = 20, speed = 1.5) => spawnBlood(scene, at, direction, count, speed),
    step: (seconds, dt = 1 / 60) => {
      for (let left = seconds; left > 1e-9; left -= dt) updateBlood(scene, state.world, Math.min(dt, left));
    },
    clouds: () => scene.blood?.dye.clouds ?? [],
  },
  // The flamethrower (physics/flame.js, flameview.js; the roster's Sgt. Rourke) against four swords (or `foes`, presets), watched.
  // `#flame` in the address opens it.
  flameDemo: (place = 'field', seed = 1, foes = ['knight', 'samurai', 'swordShield', 'gaziAlp']) => {
    skipIntro();
    menus.close();
    fight([structuredClone(WARRIORS.find((warrior) => warrior.key === 'flamer').inputs)], foes.map((preset) => ({ preset })), { place, seed });
    $('#modes button[data-value="watch"]')?.click();
    return state.world.fighters.map((fighter) => fighter.style);
  },
  // The red marks of strokes that cannot be deflected (perilmark.js): each sprite's state, for tests and shots.
  perilMarks: () => perilMarks.sprites.map((sprite) => ({ visible: sprite.visible, at: sprite.position.toArray() })),
  // The red dots of executions to be had (executemark.js): each sprite's state, for tests and shots.
  executeMarks: () => executeMarks.sprites.map((sprite) => ({ visible: sprite.visible, at: sprite.position.toArray(), opacity: sprite.material.opacity })),
  // A blow's mark put on a man as a landed blow leaves it (markview.js markOfBlow), for shots: on the part `target`, `t` of the
  // way along it, on the side facing `toward` (a point; default the other man of a duel), the edge lying `turn` rad round from
  // across the part, made `age` s ago; `blow`: what the blow did ({ cut, pierce, energy, harm, edgeShare, weapon, bleeds }).
  markBlow: (id, target, blow = {}, { t = 0.5, toward = null, turn = 0, age = 0 } = {}) => {
    const fighter = state.world.fighters[id];
    const view = state.views.find((entry) => entry.fighter.id === id);
    const [a, b] = target === 'head' ? [point(fighter.x, P.head), point(fighter.x, P.neck)] : [point(fighter.x, P[SEGMENTS[target].from]), point(fighter.x, P[SEGMENTS[target].to])];
    const at = target === 'head' ? a : a.map((value, axis) => value + (b[axis] - value) * t);
    const axis = new THREE.Vector3(b[0] - a[0], b[1] - a[1], b[2] - a[2]).normalize();
    const to = new THREE.Vector3(...(toward ?? point(state.world.fighters[id === 0 ? 1 : 0].x, P.neck))).sub(new THREE.Vector3(...at));
    const out = to.addScaledVector(axis, -to.dot(axis)).normalize();
    const radius = target === 'head' ? fighter.body.lengths.headRadius : fighter.body.segments[target].skinRadius * (target === 'trunk' ? 0.78 : 1);
    const edge = new THREE.Vector3().crossVectors(axis, out).applyAxisAngle(out, turn);
    const event = { kind: 'landed', defender: id, target, point: [at[0] + out.x * radius, at[1] + out.y * radius, at[2] + out.z * radius], normal: out.toArray(), edge: edge.toArray(), ...blow };
    return markOfBlow(fighter, view.frames, event, state.world.time - age);
  },
  // A blow's wear put on a man's armour (physics/armourwear.js), for shots and tests: on part `target` at `t` along it, its
  // surface facing `toward` (a world point; the other man's neck), an edge's `edge` J, a point's `pierce` J, a blunt `blunt` J
  // on what is there; `impulse` (N·s) knocks what hangs near. Returns the stage it reached, or null.
  armourBlow: (id, target, { t = 0.5, toward = null, edge = 0, pierce = 0, blunt = 0, impulse = 8 } = {}) => {
    const fighter = state.world.fighters[id];
    const [a, b] = target === 'head' ? [point(fighter.x, P.head), point(fighter.x, P.neck)] : [point(fighter.x, P[SEGMENTS[target].from]), point(fighter.x, P[SEGMENTS[target].to])];
    const at = target === 'head' ? a : a.map((value, axis) => value + (b[axis] - value) * t);
    const axis = new THREE.Vector3(b[0] - a[0], b[1] - a[1], b[2] - a[2]).normalize();
    const to = new THREE.Vector3(...(toward ?? point(state.world.fighters[id === 0 ? 1 : 0].x, P.neck))).sub(new THREE.Vector3(...at));
    const out = (target === 'head' ? to : to.addScaledVector(axis, -to.dot(axis))).normalize();
    const radius = target === 'head' ? fighter.body.lengths.headRadius : fighter.body.segments[target].skinRadius;
    const where = [at[0] + out.x * radius, at[1] + out.y * radius, at[2] + out.z * radius];
    const spot = armourSpotAt(fighter, target, t, out.toArray(), armourPieceAt(fighter.body.gear, target, t), radius);
    const travel = out.clone().negate().toArray();
    fighter.blowAt = { time: state.world.time, point: where, travel, impulse };
    const work = spot ? wearWork(spot.construction, { edge, point: pierce, blunt, travel, up: [0, 1, 0] }) : 0;
    return spot ? wearArmour(state.world, fighter, spot, work, { point: where, velocity: [0, 0, 0], along: travel })?.name ?? null : null;
  },
  // A man's blade put into the other of a duel and held there (physics/lodge.js lodgeBlade: he loses it, and it stays in
  // the wound), for shots and tests: into the part `key` at `t` along it, a thrust of `pierce` J or a cut of `cleaving` J
  // against a section with `left` to give. Returns what holds it ({ depth, hold }) or null if it would not be held.
  lodge: (id = 0, key = 'trunk', { t = 0.6, pierce = 0, cleaving = 0, left = { flesh: 80, bone: 70 } } = {}) => {
    const world = state.world;
    const [striker, victim] = [world.fighters[id], world.fighters[id === 0 ? 1 : 0]];
    const capsule = capsules(victim).find((found) => found.key === key);
    const weapon = striker.weapon;
    if (!capsule || !weapon?.held) return null;
    const [a, b] = [point(victim.x, capsule.a), point(victim.x, capsule.b)];
    const at = a.map((value, axis) => value + (b[axis] - value) * t);
    const hand = new THREE.Vector3(...point(striker.x, P[`${weapon.main}Hand`]));
    const toward = new THREE.Vector3(...at).sub(hand).normalize();
    const contact = new THREE.Vector3(...at).addScaledVector(toward, -capsule.radius);
    // (The blade lies from his hand to where it met him; a thrust came in along it, a cut across it.)
    weapon.dir = toward.toArray();
    const travel = cleaving > pierce ? new THREE.Vector3(0, 1, 0).cross(toward).normalize().toArray() : weapon.dir;
    const event = { effects: [] };
    const held = lodgeBlade(world, striker, victim, weapon, capsule, t, contact.toArray(), { left, cleaving, pierce, distance: Math.min(contact.distanceTo(hand), weapon.spec.length * 0.8), travel, event });
    return held ? event.lodged : null;
  },
  // The marks blows have left on a man (markview.js): how many.
  marks: (id = 1) => marksOf(state.world.fighters[id])?.count ?? 0,
  // The blood on the ground and in the air, in numbers (bloodview.js bloodInfo).
  gore: () => goreInfo(scene),
  // A part cut off a man as a blade does it (physics.js cutOff), by the other of a duel: `where` { joint, side } for a limb or
  // the neck, { joint: 'waist' | 'chest', along, normal, travel } for the trunk (tests, shots of the cut and its blood).
  cut: (id = 1, where = { joint: 'waist' }, joules = 0) => cutOff(state.world, state.world.fighters[id], where, state.world.fighters[id === 0 ? 1 : 0], joules)?.effects,
  // One against one, played (the man played red): `hero` and `foe` presets, at `place` (tests, shots: the deflect, its button and marks).
  duelDemo: (hero = 'samurai', foe = 'kanabo', place = 'meadow', seed = 1, distance = 2.4) => {
    skipIntro();
    menus.close();
    setGame('sandbox');
    fight([{ preset: hero }], [{ preset: foe }], { place, seed, distance });
    $('#modes button[data-value="play"]')?.click();
    return state.world.fighters.map((fighter) => fighter.style);
  },
  // A story battle's setup (src/story/battles: { fighters, options, view }) shown and watched as it is, for its shots
  // (the story's own screens are the engine's: src/story/storyview.js). `await import('./src/story/battles/08-hunriver.js')`
  // in the page, then boxer.storyBattle(battle.setup(life, seed)).
  storyBattle: (setup) => {
    skipIntro();
    menus.close();
    document.body.classList.remove('sheet');
    const entries = setup.fighters.map(({ inputs, corner }) => ({ inputs: normaliseInputs(structuredClone(inputs)), corner }));
    state.world = createWorld(entries, setup.options);
    state.world.largeBattle = largeBattleOf(state.world);
    state.world.simQuality = pictureTier();
    clearGore(scene);
    setPlace(scene, setup.view.scene, setup.options.arena, setup.view.weather);
    Object.assign(scene.orbit, setup.view.camera);
    watchCam = createWatchCam();
    state.eventCursor = 0;
    state.finishedAt = null;
    resetDrama(state.drama);
    resetChargeFeel();
    $('#banner').hidden = true;
    rebuildViews();
    $('#modes button[data-value="watch"]')?.click();
    return state.world.fighters.length;
  },
  // Shots and sparks (tests, shots): fire a shot event ({ from, to, weapon, attacker }); throw sparks at a point; let them run on `seconds`.
  fx: {
    shot: (event) => spawnShot(scene, { attacker: 0, time: state.world.time, point: event.to, normal: [0, 0, 1], harm: 0, ...event }),
    sparks: (at, count) => spawnSparks(scene, at, count),
    // A deflect's look at a point, thrown `toward` (deflectlook.js); with `cue`, the screen's cue too.
    deflect: (at, toward = [1, 0.3, 0], cue = true) => {
      const length = Math.hypot(...toward) || 1;
      combatFx.burst('deflect', at, { strength: 0.6, along: toward.map((part) => part / length) });
      if (cue) deflectCue($('#deflect-cue'));
    },
    step: (seconds, dt = 1 / 60) => {
      for (let left = seconds; left > 1e-9; left -= dt) {
        updateShots(scene, Math.min(dt, left));
        updateBlood(scene, state.world, Math.min(dt, left));
      }
    },
  },
};
// `#flame` in the address: the flamethrower's demo (boxer.flameDemo).
if (/^#(.*&)?flame(&|$)/.test(location.hash)) setTimeout(() => boxer.flameDemo(), 0);
// `?place=canaltown` (a key of places/storyplaces.js) opens that story place to walk; `&weather=rain` (a name of its weathers) sets its day.
{
  const wanted = new URLSearchParams(location.search);
  if (STORY_PLACES[wanted.get('place')]) setTimeout(() => boxer.roam(wanted.get('place'), { weather: wanted.get('weather') }), 0);
}
