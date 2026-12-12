// physics.js:2553 spacedRoom with the caller's `riding`, and formation.js:539 placeWings over plain riders with a `place(rider, x, z)`
// callback: the two as muster.js:219 and :278 call them (lane B6d, from Content), not only as createWorld does. Writes
// Tests/Golden/worlds-reach.json, which Tests/Level/WorldsReachTests.cs holds Physics/Worlds.cs SpacedRoom and PlaceWings to, by bits.
// - spacedRoom: teams of presets (each man a clone), which of them ride given per man (the caller's `riding`), over orders reaching each
//   branch (none, placed, ambush, layout, perRow, spacing, shootersFront), floors and fronts.
// - placeWings: 1-12 plain riders (`{ i }`), wings orders (both flanks, one, the intervals given), the foot's front and width, floors,
//   either side, with and without a horse's size; each rider's place in call order, and the side it is marked on (`rider.wing.side`).
import { f64, load, writeGolden } from './run.mjs';

const { spacedRoom } = await load('src/physics.js');
const { placeWings } = await load('src/formation.js');
const { PRESETS } = await load('src/body.js');

const TEAMS = [
  { keys: ['heavy', 'light', 'bow', 'longbow', 'pike', 'matchlock', 'sumo', 'veteran'], riders: [0, 0, 0, 0, 0, 0, 0, 0] },
  { keys: ['heavy', 'light', 'bow', 'longbow', 'pike', 'matchlock', 'sumo', 'veteran'], riders: [1, 1, 1, 1, 1, 0, 0, 0] },
  { keys: ['heavy', 'heavy', 'heavy'], riders: [1, 0, 0] },
  { keys: ['bow', 'bow', 'longbow', 'crossbow', 'pike', 'pike'], riders: [0, 0, 0, 0, 0, 0] },
  { keys: [], riders: [] },
];
const ORDERS = [
  null,
  { placed: true },
  { ambush: { signal: 3 } },
  { perRow: 4 },
  { perRow: 20 },
  { spacing: 1.5, rowSpacing: 2.5 },
  { layout: [[0, 0], [1.5, 2], [3, -4]] },
  { shootersFront: 3 },
  { shootersFront: 3, perRow: 3 },
];
const FLOORS = [[20, 12], [8, 5], [60, 40]];

const rooms = [];
for (const team of TEAMS) {
  for (const order of ORDERS) {
    for (const [halfX, halfZ] of FLOORS) {
      for (const front of [3, 10]) {
        const men = team.keys.map((key) => structuredClone(PRESETS[key]));
        const riding = (inputs) => Boolean(team.riders[men.indexOf(inputs)]);
        const room = spacedRoom(men, order ?? undefined, { halfX, halfZ }, front, riding);
        rooms.push({ team: team.keys, riders: team.riders, order, floor: [halfX, halfZ], front, across: f64(room.across), deep: f64(room.deep) });
      }
    }
  }
}

const WINGS_ORDERS = [{}, { side: 1 }, { side: -1, abreast: 2 }, { spacing: 2, out: 4, back: 6, rankBack: 3 }];
const FOOT = [[10, 20], [3, 0], [25, 40]];
const wings = [];
for (const count of [1, 2, 3, 5, 7, 12]) {
  for (const order of WINGS_ORDERS) {
    for (const [front, width] of FOOT) {
      for (const [halfX, halfZ] of [[20, 12], [8, 5]]) {
        for (const sign of [1, -1]) {
          for (const horse of [null, { length: 2.6, width: 0.9 }]) {
            const riders = Array.from({ length: count }, (_, i) => ({ i }));
            const places = [];
            const place = (rider, x, z) => places.push([rider.i, f64(x), f64(z)]);
            if (horse) placeWings(riders, sign, { wings: order }, { front, width }, { halfX, halfZ }, place, horse);
            else placeWings(riders, sign, { wings: order }, { front, width }, { halfX, halfZ }, place);
            wings.push({ count, order, foot: [front, width], floor: [halfX, halfZ], sign, horse, places, sides: riders.map((rider) => rider.wing.side) });
          }
        }
      }
    }
  }
}

writeGolden('worlds-reach', { rooms, wings });
console.log(`golden/worlds-reach: ${rooms.length} rooms, ${wings.length} wing layouts`);
