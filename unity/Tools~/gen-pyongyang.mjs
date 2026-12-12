// The place of Pyongyang as the sim reads it (slice B7): node unity/Tools~/gen-pyongyang.mjs [--check] -> Core/Content/Places/PyongyangTables.g.cs.
// Node 22. Read from the LIVE modules (src/places/pyongyang.js, pyongyang-city.js), never typed by hand, with contentlive.mjs's rules:
//   - PYONGYANG_PLACE, PYONGYANG_WEATHER: places/pyongyang.js's tables a world holds objects of by reference (the night level's
//     `townWeather.mist` is PYONGYANG_WEATHER.night.mist, PYONGYANG_PLACE.fog: census-byref.json), taken after the place's plan is made
//     (pyongyang.js:239 pyGrounded sets PYONGYANG_PLACE.start.at[1] and .muster[1] to the ground there when the plan is first made, as it
//     is before any world holds them: the town fight's floor, a stage or a story battle makes the plan first);
//   - PY_TOWN_FIGHT: pyongyang-city.js:41, the town fight's middle, by which pyongyangTownTerrain (pyongyang.js:906) moves the solids;
//   - SOLIDS: pyongyang.js:842 pyongyangSolids()'s result, each solid as it made it (kind, at, size, yaw, ...). The place's plan
//     (pyongyangPlan, :256: its seeded noise, made once, from no input) and the town kit's solid makers it calls are the place's layout;
//     the physics reads only these solids, compiled by createTerrain (Physics/Terrain.cs, ported). Every solid's `id` holds undefined
//     (none is given one): left out of its object and counted in the file's head; any other undefined key throws;
//   - OUTSIDE: pyongyangPlan().outside, the field of ground before the west wall ({ at, size, cells, heights }), which the story's
//     battle (story/battles/03-pyongyang.js:183) and the custom battle's map (custombattle.js:214) give as their works' `ground`.
// `--check`: writes nothing, exits 1 if the file differs.

import { CHECK } from './genfile.mjs';
import { writeContentTables } from './contentlive.mjs';

const place = await import('../../src/places/pyongyang.js');
const city = await import('../../src/places/pyongyang-city.js');

// The plan first (pyongyangSolids makes it): PYONGYANG_PLACE is read as a world after it sees it.
const made = place.pyongyangSolids();
let noIds = 0;
const solids = made.map((solid, index) => {
  const out = {};
  for (const key of Object.keys(solid)) {
    if (solid[key] !== undefined) out[key] = solid[key];
    else if (key === 'id') noIds += 1;
    else throw new Error(`gen-pyongyang: pyongyangSolids()[${index}].${key} holds undefined`);
  }
  return out;
});
const plan = place.pyongyangPlan();
const outside = plan.outside;
for (const key of Object.keys(outside)) if (!['at', 'size', 'cells', 'heights'].includes(key)) throw new Error(`gen-pyongyang: pyongyangPlan().outside has a key ${key} the C# does not read`);

const ok = writeContentTables({
  generator: 'gen-pyongyang.mjs', module: 'src/places/pyongyang.js', cls: 'PyongyangTables', out: 'Content/Places/PyongyangTables.g.cs',
  summary: "Pyongyang as the sim reads it: places/pyongyang.js's PYONGYANG_PLACE and PYONGYANG_WEATHER, PY_TOWN_FIGHT (pyongyang-city.js:41), the place's solids (pyongyangSolids()) and the field before the wall (pyongyangPlan().outside).",
  tables: { PYONGYANG_PLACE: place.PYONGYANG_PLACE, PYONGYANG_WEATHER: place.PYONGYANG_WEATHER, PY_TOWN_FIGHT: city.PY_TOWN_FIGHT, SOLIDS: solids, OUTSIDE: outside },
  skipped: {},
  extraNotes: [
    'SOLIDS is pyongyang.js:842 pyongyangSolids()\'s result and OUTSIDE pyongyangPlan().outside (pyongyang.js:256), each as made (no input, made',
    `once); PYONGYANG_PLACE as it is after the plan is made (pyongyang.js:239 pyGrounded). Solids whose \`id\` holds undefined (left out): ${noIds} of ${solids.length}.`,
  ],
});
if (CHECK && !ok) process.exitCode = 1;
