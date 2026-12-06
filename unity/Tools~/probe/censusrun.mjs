// One corpus fight's census (slice E4a: gen-shape.mjs runs each fight in a process of its own, as the oracle forks one per fight, and merges
// the censuses in corpus order). The census walks the probe root `{ world, engine, memo }` (root.mjs), by the fight's size (small: at most
// 8 men; medium: at most 200; big):
// - at the fight's start and end;
// - after every 10th step (small), 60th (medium), 300th (big);
// - at every phase boundary of steps 1 and 301 (small and medium; the substeps' too in a small fight);
// - where a transient list holds something (pendingImpulses before Impulses, crashQueued before CrashQueue): when it holds something new
//   (novelty.mjs), else at most every 10 (small), 60 (medium), 300 (big) steps;
// - where the world first holds something this fight has not shown (novelty.mjs: a key, a kind of value, an event kind or key order). A
//   small fight is looked at after every step and at every step-level phase boundary (a state its think sets and a phase clears, as a
//   shoot in flight), and walked where the new thing shows; a medium one after every step, a big one after every 10th, each walked then
//   at most every 30 (medium) or 150 (big) steps, a novelty waiting for the next.
// A man cut through the trunk is two `halves`, each Object.create(him) (physics.js:9996 trunkHalf): no snapshot holds that (simsnapshot.js:60
// throws; E1 source finding), so a root that holds one is not walked; the fight records how many walks it skipped.

import { pathToFileURL } from 'node:url';
import { Census } from './census.mjs';
import { runFight } from './corpus.mjs';
import { Novelty } from './novelty.mjs';
import { probeRoot } from './root.mjs';

const SIZES = {
  small: { men: 8, every: 10, phaseSteps: [1, 301], substeps: true, lookEvery: 1, depth: 4, novelGap: 0 },
  medium: { men: 200, every: 60, phaseSteps: [1, 301], substeps: false, lookEvery: 1, depth: 3, novelGap: 30 },
  big: { men: Infinity, every: 300, phaseSteps: [], substeps: false, lookEvery: 10, depth: 2, novelGap: 150 },
};

const halved = (root) => [...root.world.fighters, ...(root.engine?.physics?.bodies ?? [])].some((body) => body?.halves?.length);

/** Runs `fight` (corpus.mjs) under the probe hooks; returns { census, ran: { fight, steps, walks, skippedWalks? } }. */
export function censusOf(S, fight, FIELDS) {
  const census = new Census();
  const novelty = new Novelty();
  let current = null;
  const walk = (root) => {
    if (halved(root)) {
      current.skipped += 1;
      return;
    }
    census.walk(root);
    current.walks += 1;
  };
  const look = (world, at) => {
    const { size } = current;
    const body = size.substeps && at === 'end' && current.steps % 60 === 0 ? 6 : 0;
    if (novelty.look(world, { depth: size.depth, bodyDepth: body, fromEvent: current.events })) current.pending = true;
    current.events = world.events.length;
  };
  globalThis.__hacsProbe = (edge, level, phase, world, locals) => {
    if (!current || world !== current.world) return;
    const { size } = current;
    if (edge === 'after' && level === 'step' && phase === 'end') {
      current.steps += 1;
      if (current.steps % size.lookEvery === 0) look(world, 'end');
      const novel = current.pending && current.steps - current.lastNovel >= size.novelGap;
      if (current.steps % size.every === 0 || novel) {
        if (novel) current.lastNovel = current.steps;
        current.pending = false;
        walk(probeRoot(world, 'step', locals(), FIELDS));
      }
      return;
    }
    const boundary = size.phaseSteps.includes(current.steps + 1) && (level === 'step' || size.substeps);
    let transient = false;
    if (edge === 'before') {
      const list = phase === 'impulses' && world.pendingImpulses.length ? 'pendingImpulses' : phase === 'crashQueue' && world.crashQueued?.length ? 'crashQueued' : null;
      if (list && (novelty.lookAt(world, list, 3) || current.steps - (current.lastTransient[list] ?? -Infinity) >= size.every)) {
        current.lastTransient[list] = current.steps;
        transient = true;
      }
    }
    let novel = false;
    if (size.substeps && level === 'step') {
      look(world, phase);
      novel = current.pending;
    }
    if (boundary || transient || novel) {
      current.pending = false;
      walk(probeRoot(world, level, locals?.(), FIELDS));
    }
  };
  try {
    const world = runFight(S, fight, (made) => {
      const men = made.fighters.length;
      const size = men <= SIZES.small.men ? SIZES.small : men <= SIZES.medium.men ? SIZES.medium : SIZES.big;
      current = { world: made, size, steps: 0, skipped: 0, walks: 0, lastNovel: 0, lastTransient: {}, events: 0, pending: false };
      look(made, 'start');
      current.pending = false;
      walk(probeRoot(made, 'between', undefined, FIELDS));
    });
    walk(probeRoot(world, 'between', undefined, FIELDS));
  } finally {
    globalThis.__hacsProbe = undefined;
  }
  return { census, ran: { fight: fight.key, steps: current.steps, walks: current.walks, ...(current.skipped ? { skippedWalks: current.skipped } : {}) } };
}

// As a process of its own (gen-shape.mjs forks one per fight): waits for { fight: key, fields } and answers { census: JSON text, ran, ms }.
if (process.argv[1] && pathToFileURL(process.argv[1]).href === import.meta.url) {
  await import('./register.mjs');
  const { loadSource, corpus } = await import('./corpus.mjs');
  process.once('message', async ({ fight: key, fields }) => {
    const started = Date.now();
    const S = await loadSource();
    const [fight] = corpus(S, key);
    if (!fight) throw new Error(`census: no corpus fight ${key}`);
    const { census, ran } = censusOf(S, fight, fields);
    process.send({ census: JSON.stringify(census.toJSON()), ran, ms: Date.now() - started }, () => process.disconnect());
  });
}
