// B3-R (PLAN-B3 section 5): the survey of the story's battles. Each story battle (src/story/battles, STORY_BATTLES) is run from its recorded
// createWorld call to its end in C#, at seeds 1 to 4, and what stops it is named: the table is the work list of B3-S2 (the battles) and B3-LJ.
//
// The JS side: ORC's recorder (unity/Tools~/live/orc.mjs, the census corpus' `story:<id>` fight of unity/Tools~/probe/corpus.mjs: a soldier of
// the front rank, tools/storynorth.js storyNorthLife, `battle.setup(life, seed)` then runner.js storyBattleWorld) writes the fight's createWorld
// call (`<fight>/world0/args-0.json`, `argsrec-0.json`, `lie-0.json`) and step 1's think.json. The recorded call holds no more than createWorld
// takes, so this tool writes the set-up that runner.js storyBattleWorld puts after it, `<fight>/story.json`: world.perceiver (setup.player) and
// world.commandMen (storyCommandMen), read from the source's own world.
//
// The C# side: Tests/Story/StorySurveyTests.cs (HACS_STORY_SURVEY=<folder>) makes each world by Sim.CreateWorld of the recorded call, gives it
// the story.json's set-up, thinks and steps it at 1/60 s for 1800 steps (probe/corpus.mjs stepOn: on past a winner, as the corpus runs
// it), and writes <folder>/survey.json: per fight its outcome (ran / stop / throws / not made), the NotPortedException's text and the C# site.
//
//   node unity/Tools~/probes-b3-story.mjs --record DIR [--only a,b] [--seeds 1,2,3,4]   the fights recorded into DIR (fight folders)
//   HACS_STORY_SURVEY=DIR dotnet test unity/dotnet-sim --filter FullyQualifiedName~StorySurveyTests    (through heavy.sh, HEAVY_CLASS=light)
//   node unity/Tools~/probes-b3-story.mjs --table DIR [--out unity/Docs~/lead/needs/b3-s2.md]    DIR/survey.json read, the table written
//
// A fight's name is orc.mjs's: `corpus-story-<id>` at seed 1 and `corpus-story-<id>@<seed>` at the others.

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const ORC = join(HERE, 'live', 'orc.mjs');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/** The battle each id is, from the source (src/story/battles/index.js), in its order. */
async function battleIds() {
  const { STORY_BATTLES } = await import('../../src/story/battles/index.js');
  return Object.keys(STORY_BATTLES);
}

const fightOf = (id, seed) => `corpus-story-${id}${seed === 1 ? '' : `@${seed}`}`;

/** runner.js storyBattleWorld's set-up as the source makes it (probe/corpus.mjs's make): what the recorded createWorld call lacks. */
async function storyOf(id, seed) {
  const { STORY_BATTLES, storyBattleWorld } = await import('../../src/story/runner.js').then(async (runner) => ({ ...(await import('../../src/story/battles/index.js')), ...runner }));
  const { storyNorthLife } = await import('../../tools/storynorth.js');
  const battle = STORY_BATTLES[id];
  const life = storyNorthLife(battle, { rank: 'soldier', place: 'front' });
  const setup = battle.setup(life, seed);
  const world = storyBattleWorld(setup, life);
  return { id, seed, perceiver: world.perceiver, commandMen: world.commandMen ?? null, largeBattle: Boolean(world.largeBattle), men: world.fighters.length, seconds: battle.seconds ?? null };
}

async function record() {
  const dir = argument('--record');
  if (!dir) throw new Error('probes-b3-story: --record DIR');
  const only = argument('--only')?.split(',');
  const seeds = (argument('--seeds') ?? '1,2,3,4').split(',').map(Number);
  mkdirSync(dir, { recursive: true });
  for (const id of await battleIds()) {
    if (only && !only.includes(id)) continue;
    for (const seed of seeds) {
      const fight = fightOf(id, seed);
      try {
        execFileSync(process.execPath, [ORC, '--fight', fight, '--steps', '1', '--dense-record', '--every', '100000', '--out', dir, '--json'], { stdio: ['ignore', 'pipe', 'pipe'], maxBuffer: 1 << 26 });
        writeFileSync(join(dir, fight, 'story.json'), `${JSON.stringify(await storyOf(id, seed), null, 1)}\n`);
        console.error(`probes-b3-story: ${fight} recorded`);
      } catch (error) {
        const told = String(error.stderr ?? '').split(/\r?\n/).find((line) => /Error/.test(line)) ?? String(error.message).split('\n')[0];
        console.error(`probes-b3-story: ${fight}: NOT recorded: ${told.trim()}`);
      }
    }
  }
}

const cell = (text) => String(text ?? '').replace(/\|/g, '\\|').replace(/\r?\n/g, ' ');

function table() {
  const dir = argument('--table');
  const out = argument('--out');
  const rows = JSON.parse(readFileSync(join(dir, 'survey.json'), 'utf8'));
  const stops = new Map();
  for (const row of rows) {
    if (row.outcome === 'ran') continue;
    const key = `${row.stop} @ ${row.site}`;
    if (!stops.has(key)) stops.set(key, []);
    stops.get(key).push(row.fight.replace('corpus-story-', ''));
  }
  const md = [];
  md.push('| Fight | Men | Result | Ran / asked | Winner, down red/blue, s | Stop and its C# site |');
  md.push('|---|---:|---|---:|---|---|');
  for (const row of rows) {
    md.push(`| ${row.fight.replace('corpus-story-', '')} | ${row.men} | ${row.outcome} | ${row.ran} / ${row.asked} | ${row.outcome === 'ran' || row.down ? `${row.winner ?? 'none'}, ${row.down?.join('/')}, ${row.seconds}` : ''} | ${row.stop ? cell(`${row.stopType}: ${row.stop} @ ${row.site} (${row.half})`) : ''} |`);
  }
  md.push('');
  md.push('| Fights | Stop (C# site) | Which |');
  md.push('|---:|---|---|');
  for (const [key, fights] of [...stops.entries()].sort((a, b) => b[1].length - a[1].length)) md.push(`| ${fights.length} | ${cell(key)} | ${cell(fights.join(', '))} |`);
  const text = md.join('\n');
  if (out) writeFileSync(out, text);
  else console.log(text);
}

if (process.argv.includes('--record')) await record();
else if (process.argv.includes('--table')) table();
else throw new Error('probes-b3-story: --record DIR or --table DIR');
