// createWorld's calls as slice C7.1 records them (World0ParityTests reads them): for each call k, its plain arguments (`args-k.json`), the
// objects among them as a probe record (`argsrec-k.json`, with the process' engine state and identity memos as createWorld is entered), the
// content it reads for a place (`lie-k.json`) and the world it returned (`world0-k.json`). probes-c7-1.mjs writes them for its fixtures and the
// census corpus; orc.mjs (A12) for a replay fight recorded densely, so the C# makes the fight's world 0 itself (Tests/Orc/OrcFights.cs).
//
// The listener goes on `globalThis.__hacsWorld0`, which the load hook probes-c7-1-hooks.mjs calls around physics.js createWorld (registered
// after probe/register.mjs, before the source loads). Each file is made at its moment (the arguments' record as createWorld is entered) and
// handed to `write(name, text)`.

/**
 * The listener for `globalThis.__hacsWorld0`, made after the source has loaded. `record(world)`: a probe record's text at Carried (the
 * caller's snapshotWorld of probeRoot, withTables); `label`: the files' `source`, `${label}, createWorld call k`; `write(name, text)`.
 * `calls()`: how many calls have returned.
 */
export async function world0Listener({ record, label, write }) {
  const { kitLevel } = await import('../../../src/armycost.js');
  const { PLACE_ENV } = await import('../../../src/env/config.js');
  let call = 0;
  const listener = (edge, args, made) => {
    const [fighterInputs, options] = args;
    const entries = fighterInputs.map((entry) => ({ inputs: entry.inputs ?? entry, corner: entry.corner ?? null }));
    if (edge === 'before') {
      const given = options ?? {};
      const plain = { options: Object.keys(given) };
      for (const name of ['seed', 'place', 'climate', 'timeLimit', 'general', 'formation', 'artillery']) if (name in given && given[name] !== undefined) plain[name] = given[name];
      plain.corners = entries.map((entry) => entry.corner);
      plain.kitLevels = entries.map((entry) => bitsOf(kitLevel(entry.inputs)));
      const file = { version: 1, source: `${label}, createWorld call ${call}`, tables: plain };
      write(`args-${call}.json`, `${JSON.stringify(file, null, 1)}\n`);
      const world = { fighters: entries.map((entry) => ({ body: { inputs: entry.inputs } })) };
      if (given.arena !== undefined) world.arena = given.arena;
      if (given.rules !== undefined) world.rules = given.rules;
      write(`argsrec-${call}.json`, record(world));
      if (typeof given.place === 'string' && given.place) {
        // The content createWorld reads for a place (arenaOnItsGround: env/lie.js envLieOf reads PLACE_ENV[place]'s own and terrain).
        const own = PLACE_ENV[given.place];
        const terrain = own?.terrain;
        const layers = terrain?.layers?.map((layer) => ({ from: layer.from ?? null, length: layer.length, height: layer.height, shape: layer.shape ?? null }));
        const entry = own ? { own: Boolean(own.own), terrain: terrain ? { seed: terrain.seed, layers: layers ?? null } : null } : null;
        const lie = { version: 1, source: `${label}, createWorld call ${call}`, tables: { place: given.place, entry } };
        write(`lie-${call}.json`, `${JSON.stringify(lie, null, 1)}\n`);
      }
      return;
    }
    write(`world0-${call}.json`, record(made));
    call += 1;
  };
  return { listener, calls: () => call };
}

/** A number as its JS text and its float64 bits: "<text> <bits hex>". */
export function bitsOf(x) {
  const view = new DataView(new ArrayBuffer(8));
  view.setFloat64(0, x);
  return `${String(x)} ${view.getBigUint64(0).toString(16).padStart(16, '0')}`;
}
