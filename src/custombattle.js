// A custom battle: the player's own, in Battle Mode. He picks the ground (one of the places a battle is fought in),
// a faction for each side (factions.js POLITIES), how many of each of its fighters (roster.js CARDS, on foot or, where
// his people rode, on horse) and where each man stands (the setup screen, musterview.js). Nothing here draws or fights:
// a battle is plain data (`battle`: map, factions, each side's men by unit with their places, the man played), kept in
// the browser between visits, and `customLevel(battle)` makes of it a level like any of scenarios.js's, which
// muster.js musterLevel sets up and main.js fights. A side's units are its period armies' ranks (scenarios.js ARMIES) and
// its named fighters; a side not set up by hand is a random army (randomarmy.js): the enemy's, by default, costing what
// the player's side costs (armycost.js). A side may hold more than one faction: its own (`factions`, its emblem and name
// first) and its allies (`allies`), its units theirs together, each man raised for his own faction (his colours, his guards).

import { factionThemes, themedSides } from './armythemes.js';
import { boltedOn, canRide, isMounted } from './horses.js';
import { STYLES } from './moves.js';
import { POLITIES, POLITY_KEYS, polityKey } from './factions.js';
import { cardsOf } from './roster.js';
import { variedMan } from './cast.js';
import { drawUp, intoZone, MUSTER, zoneOf } from './muster.js';
import { armyCost } from './armycost.js';
import { applyUnitEdit, fedRange, manUnitKeyOf } from './unitedit.js';
import { OUTFITS } from './outfits.js';
import { seededRandom } from './physics.js';
import { armyPlaces, entryRanks, FACTION_ARMIES, randomArmy, rankMan, rankUnitId } from './randomarmy.js';
import { ARMIES } from './scenarios.js';
import { SEP, tname } from './i18n/words.js';
import { SUBWAY_ARENA } from './props/arenasize.js';
import { wallWorks } from './story/ground/walls.js';
import { pyongyangPlan } from './places/pyongyang.js';
import { CANAL_TOWN, canalTownPlan } from './places/canaltown.js';

export const CUSTOM_BATTLE = {
  // Its key where a level's would be (main.js state.scenario; the menu's card).
  key: 'custom',
  title: 'Custom Battle',
  storageKey: 'anatomical-warfare.customBattle.v1',
  // The men a side, and both together, at most: on each ground no more than its sides' zones hold at `packing` m² a man
  // (a block's 1 m files by 1.2 m ranks; groundCaps): the meadow a hundred a side, the open field the whole 500. Past
  // seventy men in all it is fought as a large one, as any battle is (tableduel.js TABLE_DUEL `from`, largeBattleOf): the
  // exchanges far from the man played and the camera decided by the table, the men there posed and thought for more cheaply.
  // Never fewer than `least`, the caps every ground had before (the biggest set battle's side, about seventy in all).
  caps: { side: 500, total: 500 },
  least: { side: MUSTER.cap, total: 70 },
  packing: 1.2,
  // The ground: the places a battle is fought in, each with the floor and the camera its set battles have there
  // (scenarios.js, drawn apart: the riders' room to charge and wheel; the town, the water town and the port only as wide
  // as their house fronts, shops and containers leave), `icon` (uiicons.js) for its card where it has no picture.
  maps: {
    field: { label: 'Open field', icon: 'wheat', arena: { halfX: 45, halfZ: 30 }, camera: { yaw: -0.5, pitch: 0.42, distance: 36, maxDistance: 52 } },
    plain: { label: 'The plain', icon: 'hills', arena: { halfX: 30, halfZ: 15 }, camera: { yaw: -0.5, pitch: 0.45, distance: 28, maxDistance: 38 } },
    meadow: { label: 'Meadow', icon: 'flower', arena: { halfX: 12, halfZ: 8 }, camera: { yaw: -0.5, pitch: 0.42, distance: 13, maxDistance: 17 } },
    sengoku: { label: 'Sengoku valley', icon: 'tenshu', arena: { halfX: 30, halfZ: 15 }, camera: { yaw: -0.5, pitch: 0.42, distance: 28, maxDistance: 36 } },
    sarhu: { label: 'Sarhu hills', icon: 'mountain', arena: { halfX: 30.5, halfZ: 15 }, camera: { yaw: -0.5, pitch: 0.42, distance: 28, maxDistance: 36 } },
    town: { label: 'Market town', icon: 'houses', arena: { halfX: 11.5, halfZ: 8.5 }, camera: { yaw: -0.55, pitch: 0.42, distance: 10.5, maxDistance: 10.5 } },
    jiangnan: { label: 'Water town', icon: 'boat', arena: { halfX: 18, halfZ: 9 }, camera: { yaw: -0.5, pitch: 0.42, distance: 19, maxDistance: 24 } },
    cajamarca: { label: 'Cajamarca square', icon: 'sun', arena: { halfX: 16, halfZ: 11 }, camera: { yaw: -0.5, pitch: 0.48, distance: 19, maxDistance: 25 } },
    coastFort: { label: 'Coast fort', icon: 'anchor', arena: { halfX: 17.5, halfZ: 10 }, camera: { yaw: -0.5, pitch: 0.42, distance: 18.5, maxDistance: 23 } },
    port: { label: 'Harbour', icon: 'ship', arena: { halfX: 11, halfZ: 6 }, camera: { yaw: -0.6, pitch: 0.36, distance: 10, maxDistance: 12 } },
    mobei: { label: 'Gobi steppe', icon: 'horse', arena: { halfX: 45, halfZ: 30 }, camera: { yaw: -0.5, pitch: 0.42, distance: 36, maxDistance: 52 } },
    catalaunian: { label: 'Catalaunian plains', icon: 'grass', arena: { halfX: 45, halfZ: 30 }, camera: { yaw: -0.5, pitch: 0.42, distance: 36, maxDistance: 52 } },
    carrhae: { label: 'Desert', icon: 'dunes', arena: { halfX: 45, halfZ: 30 }, camera: { yaw: -0.5, pitch: 0.42, distance: 36, maxDistance: 52 } },
    // The other battles' grounds (each its level's floor, without its works: the stakes and ditches were that day's; render.js PLACE_ARENAS).
    agincourt: { label: 'Agincourt field', icon: 'bow', arena: { halfX: 50, halfZ: 11.5 }, camera: { yaw: -0.5, pitch: 0.42, distance: 30, maxDistance: 46 } },
    cerignola: { label: 'Cerignola slope', icon: 'grapes', arena: { halfX: 32, halfZ: 11 }, camera: { yaw: -0.5, pitch: 0.42, distance: 22, maxDistance: 30 } },
    coastVillage: { label: 'Coast village', icon: 'hut', arena: { halfX: 12, halfZ: 8 }, camera: { yaw: -0.5, pitch: 0.42, distance: 13, maxDistance: 17 } },
    subway: { label: 'Subway', icon: 'train', arena: SUBWAY_ARENA, camera: { yaw: -0.25, pitch: 0.3, distance: 8, maxDistance: 10 } },
    stadium: { label: 'Stadium', icon: 'arena', arena: { halfX: 10, halfZ: 7 }, camera: { yaw: -0.35, pitch: 0.36, distance: 12, maxDistance: 15 } },
    // The ditch before the breach in the Order's walls (Rhodes, Malta), the gap open its whole width without their stubs;
    // Kira's mansion in the snow (the forty-seven rōnin); the Pearl River country by Canton (Canton, Sanyuanli).
    hospitallerFort: { label: 'Breach in the walls', icon: 'castle', arena: { halfX: 15, halfZ: 10 }, camera: { yaw: -0.5, pitch: 0.42, distance: 16, maxDistance: 20 } },
    edoMansion: { label: 'Edo mansion', icon: 'moon', arena: { halfX: 18, halfZ: 10 }, camera: { yaw: -0.5, pitch: 0.5, distance: 17, maxDistance: 22 } },
    pearlRiver: { label: 'Pearl River', icon: 'pagoda', arena: { halfX: 22, halfZ: 11 }, camera: { yaw: -0.5, pitch: 0.42, distance: 20, maxDistance: 27 } },
    // The level strip before the walls of Pyongyang (places/pyongyang.js), the wall itself standing at the floor's east
    // end as chapter 3's battle has it (story/battles/03-pyongyang.js: its height and foot), without that day's ladders:
    // both sides draw up before it (`zones`, facing each other across `middle`), the gate and the wall behind the
    // second. The strip is level for 10 m either side of the road (`halfZ` 9 inside it) the whole way to the wall's foot.
    // (Made on first use: the wall's works come from story/ground/walls.js, which the bundle may set up after this file.)
    get pyongyang() { return (customPyongyangMade ??= customPyongyang()); },
    // The Jiangnan canal town of the wokou chapter (places/canaltown.js): its quay square, the court chapter 2's battle
    // is fought on (story/battles/02-wokou.js), level paving at the ground's own height, so the floor is the place's.
    get canaltown() { return (customCanalTownMade ??= customCanalTown()); },
  },
  // A side drawn up as the level has it: ten or twelve abreast, the bows and guns in front (formation.js), the riders on the flanks;
  // its front 0.45 of the floor's half-length, at most 21 m (0.3 and 14 until 2026-11-27: the sides start half as far apart again).
  // (A side too deep for its ground is drawn up nearer the middle: muster.js drawUp.)
  order: { spacing: 1.2, rowSpacing: 1.5, perRow: 12, shootersFront: 4, frontShare: 0.45, frontMost: 21 },
  // A first visit: England's knights against samurai on the open field. A side made afresh (a first visit's, a new faction's) is a
  // random army of `men` at `tier` (randomarmy.js), rolled from `seed`; the player's side's general the man played, the
  // enemy (the other side) as many men as cost what the player's side costs.
  first: { map: 'field', factions: { red: 'england', blue: 'japanese' }, men: 12, tier: 0.5, seed: 1 },
  // The enemy's budget (the setup screen's cost slider) is the player's side's cost times a scale from `budget[0]` to
  // `budget[1]`, 1 by default: a quarter of his cost up to four times it.
  budget: [0.25, 4],
  // The most allies a side may hold beside its own faction.
  allies: 3,
};

// (Where the place is not on the page, the custom test page's stand-in says so: its ground is not offered.)
if (pyongyangPlan.absent) delete CUSTOM_BATTLE.maps.pyongyang;
if (canalTownPlan.absent) delete CUSTOM_BATTLE.maps.canaltown;

const CUSTOM_CORNERS = ['red', 'blue'];

/** The ground's weathers (`weathers`: the place's own names, its default first; each one's label and icon), or [] where it has none. */
export const customWeathersOf = (map) => CUSTOM_BATTLE.maps[map]?.weathers ?? [];

/** The factions a side may be: those with fighters or a period army, in factions.js order ({ key, label, glyph, region }). */
export function customFactions() {
  return POLITY_KEYS.filter((key) => cardsOf(key).length || FACTION_ARMIES[key]).map((key) => ({ key, label: POLITIES[key].label, glyph: POLITIES[key].glyph, region: POLITIES[key].region }));
}

/** The outfit kinds a faction's men wear (or a side's several factions'): its fighters' kits and its period armies' ranks' (the unit editor's armour choices). */
export function kitKindsOf(faction) {
  const kinds = new Set();
  for (const key of (Array.isArray(faction) ? faction : [faction]).map(polityKey)) {
    for (const card of cardsOf(key)) if (card.inputs.outfit?.kind) kinds.add(card.inputs.outfit.kind);
    for (const entry of FACTION_ARMIES[key] ?? []) for (const { army, rank } of entryRanks(entry)) for (const kind of ARMIES[army].ranks[rank].kinds ?? []) kinds.add(kind);
  }
  return [...kinds];
}

/** A side's factions: its own first, then its allies ([key]). */
export function sideFactions(battle, corner) {
  return [battle.factions[corner], ...(battle.allies?.[corner] ?? [])];
}

// A rank's men are made each from a seed of his own (the unit's, and his place on his side), so a battle's men are the
// same each time it is fought, and not all one man.
const rankSeedOf = (id) => [...id].reduce((hash, char) => (hash * 31 + char.charCodeAt(0)) >>> 0, 17);

/**
 * A faction's units: first each rank of its period armies (randomarmy.js FACTION_ARMIES; scenarios.js ARMIES) in each of
 * its styles, `id` "army.rank.style" (muster.js unitsOf's), `make(index)` the side's `index`th man of it, tagged with his
 * unit (`rankUnit`); then each of its fighters (roster.js cards: in its look, `unit@faction`, where it has one) on foot, and again on his horse where his people rode (a robot
 * bolted to its legs only so), `id` "warrior" or "warrior.horse", `make()` one of them (his own inputs, tagged with his
 * roster key). Each is known again by its tag (`matches`), and says its faction (`faction`), which every man of it is
 * raised for (`polity`: factions.js polityOfMan). Several factions (a side's, [key]): each one's units in turn, a unit two
 * of them share the first's.
 */
export function customUnitsOf(faction) {
  if (Array.isArray(faction)) {
    const seen = new Set();
    return faction.flatMap(customUnitsOf).filter((unit) => !seen.has(unit.id) && seen.add(unit.id));
  }
  faction = polityKey(faction) ?? faction;
  const raised = (inputs) => (POLITIES[faction] ? { ...inputs, polity: faction } : inputs);
  const units = [];
  for (const { army, rank: rankKey } of (FACTION_ARMIES[faction] ?? []).flatMap(entryRanks)) {
    const rank = ARMIES[army].ranks[rankKey];
    for (const style of rank.styles) {
      const id = rankUnitId(army, rankKey, style);
      units.push({
        id, army, rank: rankKey, style, faction,
        label: rank.styles.length > 1 ? `${rank.label} · ${STYLES[style]?.label ?? style}` : rank.label,
        mounted: Boolean(rank.mounted),
        shoots: Boolean(STYLES[style]?.ranged),
        make: (index = 0) => raised(rankMan(army, rankKey, style, seededRandom(rankSeedOf(id) + index))),
        matches: (inputs) => inputs.rankUnit === id,
      });
    }
  }
  for (const warrior of cardsOf(faction)) {
    const rides = canRide(warrior.inputs);
    const bolted = boltedOn(warrior.inputs);
    for (const mounted of [false, true]) {
      if (mounted ? !rides : bolted) continue;
      units.push({
        id: mounted && !bolted ? `${warrior.key}.horse` : warrior.key,
        warrior: warrior.key,
        faction,
        // (A unit in the faction's look was its warrior's own unit before the factions had looks: a battle kept then names it so.)
        ...(warrior.look ? { was: mounted && !bolted ? `${warrior.unit}.horse` : warrior.unit } : {}),
        label: warrior.title,
        mounted,
        shoots: Boolean(STYLES[warrior.inputs.style]?.ranged),
        // (A unit of the card's men: each his own about the card's man, cast.js variedMan, seeded by his place in it.)
        make: (index = 0) => raised(variedMan({ ...structuredClone(warrior.inputs), mounted, rosterKey: warrior.key }, seededRandom(rankSeedOf(warrior.key) + index))),
        matches: (inputs) => inputs.rosterKey === warrior.key && isMounted(inputs) === mounted,
      });
    }
  }
  return units;
}

let customPyongyangMade = null;
let customCanalTownMade = null;

/** The Jiangnan canal town as a custom battle's ground (CUSTOM_BATTLE.maps.canaltown). */
function customCanalTown() {
  return {
    label: 'Jiangnan canal town', icon: 'pagoda',
    // (The square's court, the battle's own: places/canaltown.js CANAL_TOWN.court, kept clear and level by the place.)
    arena: { ...CANAL_TOWN.court },
    camera: { yaw: -0.5, pitch: 0.42, distance: 22, maxDistance: 28 },
    // The place's own weathers (places/canaltown.js CANAL_TOWN_WEATHER and its open air's), its first the default: the
    // morning after rain with mist on the water, showers passing, broken cloud on a dry day.
    weathers: [
      { key: 'damp', label: 'Mist after rain', icon: 'haze' },
      { key: 'rain', label: 'Showers', icon: 'rain' },
      { key: 'dry', label: 'Broken cloud, dry', icon: 'cloud' },
    ],
  };
}
/** The walls of Pyongyang as a custom battle's ground (CUSTOM_BATTLE.maps.pyongyang). */
function customPyongyang() {
  // (The wall's foot and height are the battle's own, story/battles/03-pyongyang.js PYONGYANG_1593.wall: written here
  // because the custom test page carries this file without the story's battles; test/custombattle.test.js holds the two together.)
  const wall = { x: 1, height: 4.5 };
  const halfZ = 9;
  const { works } = wallWorks({ x: wall.x, z: [-halfZ - 0.5, halfZ + 0.5], height: wall.height });
  // (Red's ground from 70 m out to 36, blue's from 30 to 7 m short of the wall's foot: the 6 m between them the two lines' no man's land.)
  const zone = (from, to) => ({ x: [wall.x - from, wall.x - to], z: [-halfZ + 1, halfZ - 1] });
  return {
    label: 'Walls of Pyongyang', icon: 'castle',
    // (The battle's own ground under it, as chapter 3's: the place's field outside the wall, so feet land where it is drawn.)
    arena: { halfX: 70, halfZ, works: { ...works, ground: [pyongyangPlan().outside], placeDraws: true } },
    zones: { red: zone(67, 37), blue: zone(31, 7) },
    middle: wall.x - 34,
    camera: { yaw: -0.9, pitch: 0.38, distance: 22, maxDistance: 30 },
    // The place's own weathers (places/pyongyang.js PYONGYANG_WEATHER and its open air's), the story's first: snow showers
    // under a clear cold sky at half past three; the same day at eight, at half past ten and at a quarter past four;
    // a grey day of light snow; the showers in the hazier sky the gate views had before; and the ground bare of snow, clear.
    weathers: [
      { key: 'snow', label: 'Snow showers, afternoon', icon: 'snowflake' },
      { key: 'dawn', label: 'Clear early morning, gate in shade', icon: 'sun' },
      { key: 'morning', label: 'Snow showers, mid-morning', icon: 'snowflake' },
      { key: 'late', label: 'Late afternoon, low sun', icon: 'sun' },
      { key: 'overcast', label: 'Overcast, light snow', icon: 'cloud' },
      { key: 'hazy', label: 'Snow showers, hazier sky', icon: 'haze' },
      { key: 'bare', label: 'Clear, no snow lying', icon: 'sun' },
    ],
  };
}

/**
 * The units of a side's men loaded from a saved setup whose unit its faction does not have (another faction's, or one
 * the game has since dropped): one unit each, made as its first such man was saved, named by his kit and weapon.
 */
function savedUnits(side, known) {
  const units = new Map();
  for (const man of side?.men ?? []) {
    if (!man.inputs || units.has(man.unit) || known.some((unit) => unit.id === man.unit)) continue;
    const model = man.inputs;
    units.set(man.unit, {
      id: man.unit,
      saved: true,
      label: `${OUTFITS[model.outfit?.kind]?.label ?? model.name}${STYLES[model.style]?.label ? ` · ${STYLES[model.style].label}` : ''}`,
      mounted: isMounted(model),
      shoots: Boolean(STYLES[model.style]?.ranged),
      make: () => structuredClone(model),
      matches: (inputs) => manUnitKeyOf(inputs) === man.unit,
    });
  }
  return [...units.values()];
}

/** The ground a battle is fought on (its map's, else the first's). */
const mapOf = (battle) => CUSTOM_BATTLE.maps[battle.map] ?? CUSTOM_BATTLE.maps[CUSTOM_BATTLE.first.map];

/**
 * The caps on a level's ground: CUSTOM_BATTLE.caps, a side no more than the smaller side's zone holds at `packing` m² a man, and
 * never under `least`.
 */
export function groundCaps(level) {
  const holds = Math.min(...CUSTOM_CORNERS.map((corner) => {
    const zone = zoneOf(level, corner);
    return Math.floor(((zone.x[1] - zone.x[0]) * (zone.z[1] - zone.z[0])) / CUSTOM_BATTLE.packing);
  }));
  const { caps, least } = CUSTOM_BATTLE;
  const side = Math.max(least.side, Math.min(caps.side, holds));
  return { side, total: Math.max(least.total, Math.min(caps.total, 2 * side)) };
}

/** A side's order: CUSTOM_BATTLE.order, its front a share of the floor's half-length (formation.js `front`). */
function customOrder(arena) {
  const { spacing, rowSpacing, perRow, shootersFront, frontShare, frontMost } = CUSTOM_BATTLE.order;
  return { front: Math.max(MUSTER.neutral, Math.min(frontMost, arena.halfX * frontShare)), spacing, rowSpacing, perRow, shootersFront, wings: {} };
}

/**
 * The level a custom battle is (as scenarios.js battleOf's): its place and floor, each side drawn up as CUSTOM_BATTLE.order
 * (for musterview.js's "as the level"), its own units (muster.js unitsOf), caps, sides' names, and `cast(random)` its men;
 * `places` each side's men where he put them.
 */
export function customLevel(battle) {
  const map = mapOf(battle);
  const held = Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, sideFactions(battle, corner)]));
  const units = Object.fromEntries(CUSTOM_CORNERS.map((corner) => {
    const own = customUnitsOf(held[corner]);
    return [corner, [...own, ...savedUnits(battle.sides[corner], own)]];
  }));
  // (A side of several factions is named by all of them, each kept English in the data: "Romans · Goths", SEP between.)
  const labelsOf = (corner) => held[corner].map((faction) => POLITIES[polityKey(faction)]?.label ?? corner);
  const sideNames = Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, labelsOf(corner).join(SEP)]));
  const named = (corner, lang) => labelsOf(corner).map((label) => (lang === 'zh' ? tname(label) : label)).join(lang === 'zh' ? '与' : ' & ');
  const level = {
    title: CUSTOM_BATTLE.title,
    place: map.label,
    blurb: { en: `${named('red', 'en')} against ${named('blue', 'en')}, on the ${map.label.toLowerCase()}.`, zh: `${named('red', 'zh')}对阵${named('blue', 'zh')}，战于${tname(map.label)}。` },
    scene: battle.map in CUSTOM_BATTLE.maps ? battle.map : CUSTOM_BATTLE.first.map,
    arena: { ...map.arena },
    ...(map.zones ? { zones: map.zones } : null),
    ...(map.middle !== undefined ? { middle: map.middle } : null),
    // (A ground with weathers of its own: the one picked, by its name, which the place reads: render.js setPlace.)
    ...(map.weathers ? { weather: { town: { name: battle.weather ?? map.weathers[0].key } } } : null),
    camera: { ...map.camera },
    formation: { red: customOrder(map.arena), blue: customOrder(map.arena) },
    units,
    sideNames,
    // (Each side's faction, for its emblem: emblems.js; and its allies.)
    factions: { ...battle.factions },
    allies: Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, held[corner].slice(1)])),
    custom: true,
    fighters: [],
    // (A battle's own count of guards for a side, kept on it by the battle tutorial: battletutorial.js, battlegeneral.js armGenerals.)
    ...(battle.guards ? { guards: { ...battle.guards } } : null),
  };
  const men = Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, battle.sides[corner].men.filter((man) => man.inputs || units[corner].some((unit) => unit.id === man.unit))]));
  // A man of a side who leads it (`leads`: a random army's general) bears its standard and commands it (physics.js
  // raiseStandards; battlegeneral.js), unless he is the man played: the player's general holds his own weapon. A man loaded
  // from a saved setup is his saved inputs (`inputs`), not his unit made again.
  const madeMan = (corner, man, index) => {
    const inputs = man.inputs ? structuredClone(man.inputs) : units[corner].find((unit) => unit.id === man.unit).make(index);
    const played = battle.lead?.corner === corner && battle.lead.index === index;
    return man.leads && !played ? { ...inputs, leads: true } : inputs;
  };
  // Each unit's edits (unitedit.js: fed, armour, women) over its men, as the setup screen's unit editor left them.
  const madeSide = (corner) => {
    const keyOf = (inputs) => units[corner].find((unit) => unit.matches(inputs))?.id ?? manUnitKeyOf(inputs);
    let made = men[corner].map((man, index) => madeMan(corner, man, index));
    for (const [unit, edit] of Object.entries(battle.sides[corner].edits ?? {})) made = applyUnitEdit(made, unit, edit, keyOf);
    return made;
  };
  // Each side in its faction's colours (armythemes.js), the blue in its alternate where the two would look alike.
  level.caps = groundCaps(level);
  level.themes = factionThemes(held);
  level.cast = () => themedSides(Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, madeSide(corner)])), level.themes);
  level.places = Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, men[corner].map((man) => man.at)]));
  // For the setup screen: each side's general (the man who `leads`), whether the game rolled it, and its units' edits.
  level.leaders = Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, men[corner].findIndex((man) => man.leads)]));
  level.generated = Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, Boolean(battle.sides[corner].generated)]));
  level.edits = Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, structuredClone(battle.sides[corner].edits ?? {})]));
  return level;
}

/** How many of each unit a side has: { [unit id]: count }. */
export function customCounts(side) {
  const counts = {};
  for (const man of side.men) counts[man.unit] = (counts[man.unit] ?? 0) + 1;
  return counts;
}

const isPlainInputs = (value) => Boolean(value) && typeof value === 'object' && !Array.isArray(value) && typeof value.style === 'string';
const unitShare = (value, [least, most] = [0, 1]) => (Number.isFinite(value) ? Math.max(least, Math.min(most, value)) : undefined);

/** A side's unit edits kept to what the editor can set (unitedit.js): fed in fedRange, women 0..1, armour a kit that exists. */
function settledEdits(edits) {
  const kept = {};
  for (const [unit, edit] of Object.entries(edits && typeof edits === 'object' ? edits : {})) {
    const fed = unitShare(edit?.fed, fedRange());
    const women = unitShare(edit?.women);
    const armour = OUTFITS[edit?.armour?.kind] && typeof edit.armour.key === 'string' ? { kind: edit.armour.kind, key: edit.armour.key } : undefined;
    const one = { ...(fed !== undefined ? { fed } : {}), ...(armour ? { armour } : {}), ...(women !== undefined ? { women } : {}) };
    if (Object.keys(one).length) kept[unit] = one;
  }
  return kept;
}

/**
 * A battle kept inside its bounds: a known map and factions (a side's allies known, none twice nor its own, at most
 * CUSTOM_BATTLE.allies), each side's men only of its factions' units, every man in his side's ground, and no more men than
 * the caps (a side over its cap, then the bigger side over the total, loses its last). A man played who is left out for
 * that is his side's general instead, else its first man.
 */
export function settleBattle(battle) {
  const first = CUSTOM_BATTLE.first;
  const factions = new Set(customFactions().map((faction) => faction.key));
  const settled = {
    version: 1,
    map: battle?.map in CUSTOM_BATTLE.maps ? battle.map : first.map,
    weather: null,
    // (An old key, a battle kept before the factions were split by region, is the faction it stands for now: factions.js FACTION_ALIASES.)
    factions: Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, factions.has(polityKey(battle?.factions?.[corner])) ? polityKey(battle.factions[corner]) : first.factions[corner]])),
    allies: {},
    sides: {},
    lead: null,
    // How many random sides the battle has rolled (freshSide's seeds: each roll another army).
    rolls: Number.isInteger(battle?.rolls) && battle.rolls >= 0 ? battle.rolls : 0,
    // The setup screen's sliders: the tier random armies are rolled at, and the enemy's budget as a scale of the player's cost.
    tier: Number.isFinite(battle?.tier) ? Math.max(0, Math.min(1, battle.tier)) : first.tier,
    budgetScale: Number.isFinite(battle?.budgetScale) ? Math.max(CUSTOM_BATTLE.budget[0], Math.min(CUSTOM_BATTLE.budget[1], battle.budgetScale)) : 1,
  };
  for (const corner of CUSTOM_CORNERS) {
    const given = Array.isArray(battle?.allies?.[corner]) ? battle.allies[corner].map(polityKey) : [];
    settled.allies[corner] = [...new Set(given)].filter((key) => factions.has(key) && key !== settled.factions[corner]).slice(0, CUSTOM_BATTLE.allies);
  }
  const weathers = customWeathersOf(settled.map);
  settled.weather = weathers.length ? (weathers.some((weather) => weather.key === battle?.weather) ? battle.weather : weathers[0].key) : null;
  const level = customLevel({ ...settled, sides: { red: { men: [] }, blue: { men: [] } } });
  // (Each side's men kept, by their index in the battle given: the man played found again among them.)
  const keptFrom = {};
  for (const corner of CUSTOM_CORNERS) {
    const known = new Set(level.units[corner].map((unit) => unit.id));
    // (An old unit id, the warrior's own, kept from before the factions had looks: the faction's look of him.)
    const renamed = new Map(level.units[corner].filter((unit) => unit.was).map((unit) => [unit.was, unit.id]));
    const kept = (Array.isArray(battle?.sides?.[corner]?.men) ? battle.sides[corner].men : [])
      .map((man, index) => ({ index, man: man && !known.has(man.unit) && renamed.has(man.unit) ? { ...man, unit: renamed.get(man.unit) } : man }))
      // (A man loaded from a saved setup, `inputs` his own, is kept whatever his unit: it is the setup's.)
      .filter(({ man }) => (known.has(man?.unit) || (typeof man?.unit === 'string' && isPlainInputs(man.inputs))) && Array.isArray(man.at) && man.at.every(Number.isFinite))
      .slice(0, level.caps.side);
    keptFrom[corner] = kept.map(({ index }) => index);
    const men = kept.map(({ man }) => ({ unit: man.unit, at: intoZone(level, corner, man.at), ...(man.leads === true ? { leads: true } : {}), ...(isPlainInputs(man.inputs) ? { inputs: man.inputs } : {}) }));
    const formation = battle?.sides?.[corner]?.formation;
    settled.sides[corner] = { men, formation: formation === 'level' || formation === 'hand' || formation in MUSTER.formations ? formation : 'level' };
    // (A side the game rolled, not set up by hand: the enemy's is rolled again to the player's side's cost when that changes.)
    if (battle?.sides?.[corner]?.generated === true) settled.sides[corner].generated = true;
    const edits = settledEdits(battle?.sides?.[corner]?.edits);
    if (Object.keys(edits).length) settled.sides[corner].edits = edits;
  }
  while (settled.sides.red.men.length + settled.sides.blue.men.length > level.caps.total) {
    const bigger = settled.sides.red.men.length >= settled.sides.blue.men.length ? 'red' : 'blue';
    settled.sides[bigger].men.pop();
  }
  const lead = battle?.lead;
  if (lead && CUSTOM_CORNERS.includes(lead.corner) && Number.isInteger(lead.index) && lead.index >= 0 && lead.index < (battle.sides?.[lead.corner]?.men?.length ?? 0)) {
    const men = settled.sides[lead.corner].men;
    const at = keptFrom[lead.corner].indexOf(lead.index);
    const index = at >= 0 && at < men.length ? at : Math.max(0, men.findIndex((man) => man.leads));
    if (index < men.length) settled.lead = { corner: lead.corner, index };
  }
  return settled;
}

/**
 * A side of `faction` made afresh on `map`: a random army (randomarmy.js) of `men` at `tier`, or with `budget` (silver oz) as
 * many as it buys under the ground's cap, rolled from `seed` (CUSTOM_BATTLE.first's by default), in the standard layout
 * ('hand': each man where it put him), its general (`general`, his index) the man who `leads`; `generated`. Its men are made
 * as the battle makes them (customUnitsOf make), so the men costed against the budget are the men who fight. Several
 * factions (a side's, [key]): a random army of each, the men (or the budget) shared out evenly, one after another, under
 * the first's general (the others' generals in the ranks), the whole side drawn up together.
 */
export function freshSide(map, faction, corner, { men = CUSTOM_BATTLE.first.men, tier = CUSTOM_BATTLE.first.tier, budget = null, seed = CUSTOM_BATTLE.first.seed } = {}) {
  const held = Array.isArray(faction) ? faction : [faction];
  const level = customLevel({ map, factions: { red: held[0], blue: held[0] }, allies: { red: held.slice(1), blue: held.slice(1) }, sides: { red: { men: [] }, blue: { men: [] } } });
  const byId = new Map(level.units[corner].map((unit) => [unit.id, unit]));
  const cast = [];
  const units = [];
  let lead = null;
  held.forEach((each, at) => {
    // (Each army's men made as the side's: the `index`th of this army is the side's `offset + index`th.)
    const offset = cast.length;
    const share = (total) => Math.floor(total / held.length) + (at < total % held.length ? 1 : 0);
    const makeUnit = (id, index) => byId.get(id)?.make(offset + index) ?? null;
    const army = randomArmy(each, { men: budget === null ? share(men) : share(level.caps.side), tier, budget: budget === null ? null : budget / held.length, random: seededRandom(seed + at * 7919), level, corner, front: level.formation[corner].front, makeUnit });
    army.cast.forEach((inputs, index) => {
      if (!byId.has(army.units[index])) return;
      const leads = index === army.lead && lead === null;
      if (leads) lead = cast.length;
      const { leads: _leads, ...own } = inputs;
      cast.push(leads ? inputs : own);
      units.push(army.units[index]);
    });
  });
  const places = armyPlaces(level, corner, cast, { general: lead, front: level.formation[corner].front });
  return {
    men: cast.map((_, index) => ({ unit: units[index], at: places[index], ...(index === lead ? { leads: true } : {}) })),
    formation: 'hand',
    generated: true,
    general: lead,
  };
}

/** The seed of a battle's `roll`th random side of `faction` (or a side's factions) on `corner` (a new army each roll; the same battle, the same armies). */
const sideSeed = (roll, faction, corner) => rankSeedOf(`${[faction].flat().join('+')}.${corner}.${roll}`) + CUSTOM_BATTLE.first.seed;

/**
 * The battle with its enemy (the side the player does not play) rolled again to cost what the player's side now costs,
 * if the game rolled it (`generated`); a side he set up by hand is kept. The setup screen calls it when his own side changes.
 */
export function matchEnemy(battle) {
  const own = playerCorner(battle);
  const enemy = own === 'red' ? 'blue' : 'red';
  // (A player's side of nobody, cleared to be set up again, leaves the enemy as it is until he has men to be matched.)
  if (!battle.sides[enemy]?.generated || !battle.sides[own]?.men?.length) return battle;
  const rolls = (battle.rolls ?? 0) + 1;
  const budget = sideCost({ ...battle, sides: { ...battle.sides, [enemy]: { men: [] } } }, own) * (battle.budgetScale ?? 1);
  const side = freshSide(battle.map, sideFactions(battle, enemy), enemy, { budget, tier: battle.tier ?? CUSTOM_BATTLE.first.tier, seed: sideSeed(rolls, sideFactions(battle, enemy), enemy) });
  return settleBattle({ ...battle, rolls, sides: { ...battle.sides, [enemy]: side } });
}

/** What a side of a battle costs to field (silver oz, armycost.js): its men as the battle makes them. */
export function sideCost(battle, corner) {
  return armyCost(customLevel(battle).cast()[corner]);
}

/**
 * The battle with a side rolled afresh at the battle's tier (the setup screen's Random): the player's side as many men as
 * it has (CUSTOM_BATTLE.first's if none), its general played if the player was playing on it, the enemy matched to it
 * again (matchEnemy); the enemy's to cost what the player's side costs times the budget scale, `generated`.
 */
export function rollSide({ rollMen = null, ...battle }, corner) {
  const own = playerCorner(battle);
  const rolls = (battle.rolls ?? 0) + 1;
  const tier = battle.tier ?? CUSTOM_BATTLE.first.tier;
  const held = sideFactions(battle, corner);
  const seed = sideSeed(rolls, held, corner);
  if (corner !== own) {
    const budget = sideCost({ ...battle, sides: { ...battle.sides, [corner]: { men: [] } } }, own) * (battle.budgetScale ?? 1);
    const side = freshSide(battle.map, held, corner, { budget, tier, seed });
    return settleBattle({ ...battle, rolls, sides: { ...battle.sides, [corner]: side } });
  }
  // (`rollMen`: the size asked for, where the side's mix is not the player's to pick: an army mustered by promotion.)
  const side = freshSide(battle.map, held, corner, { men: rollMen ?? (battle.sides[corner].men.length || CUSTOM_BATTLE.first.men), tier, seed });
  // (The player's own side, rolled: his, not the game's; its general played if he was playing on it or playing nobody, as
  // after Clear all took his man away.)
  delete side.generated;
  const lead = !battle.lead || battle.lead.corner === corner ? (side.general === null ? null : { corner, index: side.general }) : battle.lead;
  return matchEnemy(settleBattle({ ...battle, rolls, lead, sides: { ...battle.sides, [corner]: side } }));
}

/** The side the player plays (the man played's), else red's. */
export function playerCorner(battle) {
  return battle.lead?.corner ?? 'red';
}

/** The battle a first visit opens on: the player's side a random army with its general played, the enemy's costing as much. */
export function firstBattle() {
  const { map, factions } = CUSTOM_BATTLE.first;
  const own = freshSide(map, factions.red, 'red', { seed: sideSeed(0, factions.red, 'red') });
  const half = { map, factions, sides: { red: own, blue: { men: [] } }, lead: own.general === null ? null : { corner: 'red', index: own.general } };
  const enemy = freshSide(map, factions.blue, 'blue', { budget: sideCost(settleBattle(half), 'red'), seed: sideSeed(0, factions.blue, 'blue') });
  return settleBattle({ ...half, sides: { red: own, blue: enemy } });
}

/**
 * The last custom battle set up in this browser (settled), or a first visit's; a storage that cannot be read is no memory.
 * (`storage` is the page's, handed in by the setup screen, custombattleview.js: the battle itself is plain data.)
 */
export function readCustomBattle(storage) {
  try {
    const text = storage?.getItem(CUSTOM_BATTLE.storageKey);
    if (text) return settleBattle(JSON.parse(text));
  } catch {
    // (Private browsing, storage blocked or a garbled entry: start afresh.)
  }
  return firstBattle();
}

/** Keep a custom battle in this browser, for the next visit; false where the browser will not keep it. */
export function writeCustomBattle(battle, storage) {
  try {
    storage.setItem(CUSTOM_BATTLE.storageKey, JSON.stringify(settleBattle(battle)));
    return true;
  } catch {
    return false;
  }
}

/**
 * The battle with its map, its weather or a side's factions changed (`factions[corner]` its own faction, which leaves it no
 * allies unless `allies[corner]` gives them; `allies[corner]` alone keeps its own). A side that keeps none of the factions
 * it had starts afresh (freshSide): the player's (the man played's, else red) with its general played, the enemy's costing
 * what the player's side then costs; a side that keeps some keeps their men (those of a faction it no longer holds go). The
 * player's side changed, a rolled enemy is rolled again to its cost (matchEnemy), as is a rolled enemy whose factions
 * changed; any side moved onto a new map kept in its ground; a new map opens in its first weather.
 */
export function changeBattle(battle, { map = battle.map, factions = {}, allies = {}, weather = map === battle.map ? battle.weather : null } = {}) {
  const was = Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, sideFactions(battle, corner)]));
  const held = Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, [factions[corner] ?? was[corner][0], ...(allies[corner] ?? (factions[corner] ? [] : was[corner].slice(1)))]]));
  const changed = (corner) => held[corner].join() !== was[corner].join();
  const afresh = (corner) => !held[corner].some((key) => was[corner].includes(key));
  const fresh = Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, held[corner][0]]));
  const freshAllies = Object.fromEntries(CUSTOM_CORNERS.map((corner) => [corner, held[corner].slice(1)]));
  const own = playerCorner(battle);
  const enemy = own === 'red' ? 'blue' : 'red';
  const sides = { ...battle.sides };
  let lead = battle.lead;
  let rolls = battle.rolls ?? 0;
  if (afresh(own)) {
    rolls += 1;
    sides[own] = freshSide(map, held[own], own, { tier: battle.tier ?? CUSTOM_BATTLE.first.tier, seed: sideSeed(rolls, held[own], own) });
    lead = battle.lead && sides[own].general !== null ? { corner: own, index: sides[own].general } : null;
  }
  if (afresh(enemy) || (battle.sides[enemy]?.generated && (changed(own) || changed(enemy)))) {
    rolls += 1;
    const budget = sideCost(settleBattle({ map, factions: fresh, allies: freshAllies, sides: { [own]: sides[own], [enemy]: { men: [] } }, lead }), own) * (battle.budgetScale ?? 1);
    sides[enemy] = freshSide(map, held[enemy], enemy, { budget, tier: battle.tier ?? CUSTOM_BATTLE.first.tier, seed: sideSeed(rolls, held[enemy], enemy) });
  }
  const next = settleBattle({ map, weather, factions: fresh, allies: freshAllies, sides, lead, rolls, tier: battle.tier, budgetScale: battle.budgetScale });
  // A floor of another size: each side drawn up again in its own order (places on the old floor mean little on the new).
  if (map !== battle.map) {
    const level = customLevel(next);
    for (const corner of CUSTOM_CORNERS) {
      const side = next.sides[corner];
      const made = side.men.map((man, index) => man.inputs ?? level.units[corner].find((unit) => unit.id === man.unit).make(index));
      // (A side placed by hand, or a random army's: drawn up again in the standard layout, its general centre-back.)
      const leader = next.lead?.corner === corner ? next.lead.index : side.men.findIndex((man) => man.leads);
      const places = side.formation === 'hand'
        ? armyPlaces(level, corner, made, { general: leader >= 0 ? leader : null, front: level.formation[corner].front })
        : drawUp(level, corner, made, side.formation);
      side.men = side.men.map((man, index) => ({ ...man, at: places[index] }));
    }
  }
  return next;
}

/** A battle as the setup screen hands one over to be fought (muster.js musterLevel's setup): its men, every one placed, the man played, and the battle itself (`battle`: main.js makes its level of it). */
export function customSetup(battle) {
  const level = customLevel(battle);
  return { cast: level.cast(), places: level.places, lead: battle.lead, battle };
}
