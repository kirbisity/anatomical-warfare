// Inline the modules and stylesheet into one page for the hosted review copy.
// Usage: node tools/bundle.js [out.html] [--no-minify] [--lite | --custom[=fights|places]]
// The code is minified with esbuild (comments and whitespace gone, names mangled) unless --no-minify is given, which keeps the source as it is for debugging.
// A minified build also writes <out>.map, a source map to the unminified bundle; the page names it in a sourceMappingURL comment but does not carry it.

import { readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { basename } from 'node:path';
import vm from 'node:vm';
import { transformSync } from 'esbuild';
import { CUSTOM_BUDGET, CUSTOM_PAGES, CUSTOM_STUBS, packCode, packedScripts } from './custom.js';
import { FACE_SETS } from '../src/facecatalog.js';

// In load order: a module's top-level code may use only what comes before it. The looks (the kit, one file per look, then the registry) come before toon.js, which asks the registry which look is in force.
const MODULES = ['storagekeys', 'filekinds', 'i18n/ui-common', 'i18n/ui-menu', 'i18n/ui-fight', 'i18n/ui-builder', 'i18n/ui-level', 'i18n/ui-squad', 'i18n/ui-cards', 'i18n/ui-faceui', 'i18n/ui', 'i18n/names-people', 'i18n/names-kit', 'i18n/names-world', 'i18n/names-battles', 'i18n/names-events', 'i18n/names-level', 'i18n/names', 'i18n/names-parts', 'i18n/words', 'i18n', 'i18n/names-log', 'uiicons', 'screenbox', 'meshpack', 'aging', 'outfitsets', 'loadout', 'outfits', 'factions', 'emblems-data', 'emblems', 'armythemes', 'robotdogs', 'horses', 'physiology', 'maiming', 'peoples', 'body', 'stancefit', 'crowdgrid', 'physics/config', 'physics/blunt', 'physics/overdraft', 'physics/afflictions', 'physics/heat', 'physics/terrain', 'physics/groundplan', 'physics/jump', 'joints', 'pose', 'physics/ballistics', 'weapons', 'moves', 'physics/setpoint', 'life', 'formation', 'handling', 'physics/fieldworks', 'audio/surface', 'audio/log', 'physics/arts', 'physics/gaps', 'physics/armourwear', 'physics/footing', 'physics/press', 'physics/stepover', 'physics/wear', 'physics/polegrip', 'physics/effort', 'physics/deflect', 'physics/hilt', 'physics/lodge', 'physics', 'physics/cover', 'physics/walkfield', 'physics/ladders', 'physics/suppression', 'physics/ranged', 'physics/artillery', 'physics/grappling', 'physics/net', 'physics/throwable', 'physics/beltpistol', 'physics/brush', 'physics/whip', 'physics/flame', 'physics/rising', 'physics/diveroll', 'physics/gait', 'physics/quadruped', 'physics/display', 'physics/mounted', 'cast', 'riding', 'doctrine', 'battlegeneral', 'finalcharge', 'command', 'ratings', 'tableduel', 'fearmap', 'movefit', 'parrykeen', 'ai', 'healthbar', 'drawnstate', 'battletally', 'battlebar', 'battlebarview', 'battleend', 'lastgate', 'gesture', 'finisher', 'lowstrike', 'runsteer', 'weaponarts', 'control', 'props/arenasize', 'followcam', 'dialtuner', 'camtuner', 'deflecttuner', 'watchcam', 'cameraarm', 'occluders', 'camerarig', 'scenerylod', 'levelmode/quality', 'deviceclass', 'adaptres', 'detailload', 'rig', 'bodymesh', 'skintones', 'sculpt', 'skinrules', 'skindetail', 'skintex', 'detailmaps', 'basebody-data', 'headrings-data', 'basebody', 'fatslosh', 'armourkinds', 'loftbody', 'coverage', 'fleshbody', 'apebody', 'bodystyles', 'skinworker', 'dqskin', 'motionblur', 'motionblurview', 'looks/kit', 'looks/toon', 'looks/probe-lite', 'looks', 'blooddye', 'clothwear', 'detailmaps-data', 'clothmaps-data', 'drawntiles', 'detailtex', 'helmstyle', 'helmforms', 'helmmaps-data', 'helmmaps', 'knighthelms-data', 'knighthelms', 'burgonetview', 'menpo', 'ground/painted', 'ground/living', 'scenery/skyball-photo-data', 'scenery/skyball', 'scenery/generated', 'scenery/trees', 'shadowcache', 'submitcost', 'env/config', 'env/noise', 'env/noisetexture', 'env/lie', 'env/press', 'env/post', 'env/air', 'env/sky', 'env/terrain', 'env/grass', 'env/trees', 'env/particles', 'env/index', 'scenery', 'toon', 'chinahelms', 'chinahelmview', 'stechzeug', 'netcloth', 'arenaview', 'soft', 'dangle', 'armourwearview', 'bones', 'facecatalog', 'faceregions', 'facebases-data', 'facebases', 'faceheads-data', 'faceheads', 'facecustom/makeup', 'facecustom/schema', 'photohair', 'hairswing', 'hairlocks', 'hairmass', 'haircustoms', 'photoface', 'photohead', 'headgrid-data', 'headlattice', 'facemorph', 'faceexpr', 'facecustom/fallbackhead', 'facecustom/solver', 'facecustom/skin', 'face', 'headtuck', 'headfit', 'footwear', 'handform', 'handmaps', 'wardrobe', 'robotview', 'exoview', 'oyoroi', 'crowdview', 'crowdlod', 'nearfaces', 'viewbudget', 'crowdbatch', 'memstats', 'contextloss', 'fallenview', 'props/town', 'props/rural', 'props/arena', 'props/harbour', 'props/coast', 'props/hospitaller', 'props/subway', 'props/jiangnan', 'props/cajamarca', 'props/edomansion', 'props/plains', 'props/pearlriver', 'fightui/logic', 'fightui/icons', 'fightui/kit', 'fightui/command', 'fightui/buttons', 'fightui/target', 'fightui/index', 'fightui/marker', 'generalmark', 'siderings', 'executemark', 'perilmark', 'depthrange', 'levelmode/kitpaint', 'levelmode/kitshadow', 'levelmode/kitwear', 'levelmode/kittex', 'levelmode/kitgeo', 'levelmode/kitchapel', 'levelmode/kitfilth', 'levelmode/kitprops', 'levelmode/stagelooks', 'levelmode/stormsky-data', 'levelmode/stagesky', 'levelmode/storm', 'levelmode/water', 'levelmode/kitmirror', 'levelmode/kitwater',
  // The town kit and the story's places built with it (their top levels need only the terrain and the kit's shadow).
  'townkit/tex', 'townkit/geo', 'townkit/lay', 'townkit/weather', 'townkit/place', 'townkit/near', 'townkit/air', 'townkit/beams', 'townkit/stir', 'townkit/build', 'townkit/works', 'townkit/hanok', 'townkit/skyline', 'townkit/things', 'places/canaltown', 'places/pyongyang-slaughter',
  // (The story's town wall, above the town that is walled by it: a stage laid on the town, levelmode/stages/pyongyang-night.js, builds its
  // solids as its module loads.)
  'story/ground/walls', 'places/pyongyang-city', 'places/pyongyang', 'places/storyplaces',
  'mudview', 'wetness', 'markview', 'wetview', 'worksview', 'woundview', 'handview', 'shaderprime', 'rigidmerge', 'render', 'battlefx', 'combatfx', 'grounddust', 'machinefx', 'arrowsight', 'bloodview', 'weaponview', 'deflectlook', 'wind', 'clothwind', 'clothsway', 'flameview', 'blastview', 'artilleryview', 'horsebase-data', 'horsebase', 'horsebard', 'horsemesh', 'horsehair', 'robotdogview', 'horseview', 'drama', 'hitfeel', 'hitfeelview', 'chargefeel', 'chargefeelview', 'artdrama', 'artdramaview', 'scenarios', 'battlebranches', 'battlethumbs', 'menubackdrop', 'portraits-data', 'portraits', 'muster', 'armycost', 'sidegeneral', 'eras', 'unitedit', 'savedsetups', 'musterpanel', 'musterview', 'roster', 'pickgroups', 'randomarmy', 'randomfight', 'custombattle', 'squad', 'custombattleview', 'setcard', 'infopop', 'armourroster', 'rosterview', 'armourrosterview', 'stylenotes', 'weaponroster', 'weaponrosterview', 'unitnotes', 'unitroster', 'unitrosterview', 'testbench', 'overdraftview', 'afflictview', 'touch', 'tutorial', 'yardkit', 'battletutorial', 'battleguide', 'intro', 'levelmode/presets', 'levelmode/story', 'audio/synth', 'audio/ear', 'audio/sfx/impact', 'audio/sfx/clash', 'audio/sfx/wound', 'audio/sfx/swing', 'audio/sfx/step', 'audio/sfx/fall', 'audio/sfx/voice', 'audio/sfx/horse', 'audio/sfx/ranged', 'audio/sfx/world', 'audio/sfx/spark', 'audio/sfx/ui', 'audio/sfx/thump', 'audio/sfx/art', 'audio/sfx/beat', 'audio/sfx/sampled', 'audio/samples', 'audio/families', 'audio/cries', 'audio/firecall', 'audio/chargecry', 'audio/acoustics', 'audio/farfield', 'audio/charge', 'audio/flamesound', 'audio/wake', 'audio/ambience', 'audio/music/data/bosschoir', 'audio/music/data/victory', 'audio/music/data/defeat', 'audio/music/manifest', 'audio/music', 'audio/engine', 'audio/controls', 'audio/bench', 'loadsteps', 'loadscreen', 'lastgateview',
  // The face customizer's screen (src/faceui/; its core, src/facecustom/, is listed with the heads above).
  'faceui/core', 'faceui/state', 'faceui/stage', 'faceui/view',
  'menu', 'uicheck', 'looksbench', 'levelmode/stages/testyard-vault', 'levelmode/stages/testyard', 'levelmode/landform', 'levelmode/stages/dnbuild', 'levelmode/stages/dunnottar-sewer', 'levelmode/stages/dunnottar-vault', 'levelmode/stages/dunnottar-chapel', 'levelmode/stages/dunnottar-light', 'levelmode/stages/dunnottar', 'levelmode/stages/pyongyang-night', 'levelmode/stages', 'levelmode/awareness', 'levelmode/stage', 'levelmode/travel', 'levelmode/config', 'levelmode/adapter', 'levelmode/items', 'levelmode/loot', 'levelmode/attempts', 'levelmode/checkpoints', 'levelmode/interact', 'levelmode/cutscene', 'levelmode/ending', 'levelmode/level', 'levelmode/team', 'levelmode/sandbox', 'levelmode/teamview', 'levelmode/hud', 'levelmode/markers', 'levelmode/endingview', 'levelmode/cutsceneview', 'levelmode/torchpool', 'levelmode/visibility', 'levelmode/sectionstream', 'levelmode/kit', 'levelmode/terrainview', 'levelmode/awarenessview',
  // story: (story mode, src/story/; a new chapter or battle file goes in this block, before its index)
  'story/ranks', 'story/deploy', 'story/life', 'story/language',
  'story/chapters/comrades', 'story/chapters/kit', 'story/chapters/family', 'story/chapters/01-suppression', 'story/chapters/02-wokou',
  'story/chapters/03-pyongyang', 'story/chapters/04-byeokjegwan', 'story/chapters/05-ulsan', 'story/chapters/06-liaodong',
  'story/chapters/07-sarhu', 'story/chapters/08-hunriver', 'story/chapters/flashbacks', 'story/chapters/lastnight', 'story/chapters/index',
  'story/battles/01-suppression', 'story/battles/north', 'story/battles/06-liaodong', 'story/battles/07-sarhu', 'story/battles/08-hunriver',
  'story/ground/wallview', 'story/ground/props', 'story/battles/korea', 'story/battles/02-wokou', 'story/battles/03-pyongyang', 'story/battles/04-byeokjegwan', 'story/battles/05-ulsan', 'story/battles/korea-battles',
  'story/battles/index',
  'story/remount', 'story/runner', 'story/scenes/sets', 'story/scenes/finale', 'story/scenes/stage', 'story/interlude', 'story/storyview', 'story/placemark',
  // Pyongyang's dead the night after the slaughter (their poses are laid by the story's scenes, their bakes drawn by the views).
  'slaughter', 'slaughterview',
  // The canal town's people (their top level reads the story's sets).
  'townfolk', 'townfolkview',
  'sim', 'simsnapshot', 'drawnrecord', 'simworker', 'simhost', 'main'];
const args = process.argv.slice(2);
const minify = !args.includes('--no-minify');
// `--lite`: a smaller page (a test build, under 15 MB with nothing beside it): the heaviest baked pictures left out, each where the
// game already draws without them (the `#maps=off` look), least seen first; the sounds, music and photo faces kept. No source map.
const lite = args.includes('--lite');
// `--custom[=fights|places]`: one of the custom pages (tools/custom.js CUSTOM_PAGES; the fights page if none is named), a test bed in
// one packed file under CUSTOM_BUDGET bytes: the modules it never reaches left out (stubbed where kept code imports them), the music gone.
const customArg = args.find((arg) => arg === '--custom' || arg.startsWith('--custom='));
const custom = customArg ? CUSTOM_PAGES[customArg.split('=')[1] ?? 'fights'] : null;
if (customArg && !custom) throw new Error(`${customArg}: no such custom page (${Object.keys(CUSTOM_PAGES).join(', ')})`);
if (lite && custom) throw new Error('--lite and --custom are two different builds: pick one');
const out = args.find((arg) => !arg.startsWith('--')) ?? (lite ? 'dist/anatomical-warfare-lite.html' : custom ? custom.out : 'dist/anatomical-warfare.html');
// The modules in this page, in order: a custom page's excluded modules gone, or in their place their stubs (CUSTOM_STUBS).
const listed = custom ? MODULES.filter((name) => !custom.excluded(name) || CUSTOM_STUBS[name]) : MODULES;
const stubbed = (name) => Boolean(custom?.excluded(name));
// A module imported whole (`import * as name from './x.js'`: story mode's chapters and battles, each exporting the same
// `chapter` or `battle`) is "scoped": its code wrapped in a function of its own, its exports returned as one object under a
// name of its own (SCOPED_PREFIX + its path), so its names never meet another module's in the one scope; the importer's line
// becomes `const name = <that object>;`. A scoped module goes just before the first module importing it, wherever it was listed
// (so a story file added at the end of the list still loads in time).
const SCOPED_PREFIX = 'SCOPED_MODULE_';
const NAMESPACE_IMPORT = /^import \* as ([A-Za-z_$][\w$]*) from '(\.{1,2}\/[\w/-]+)\.js';\n/gm;
const resolveFrom = (name, path) => new URL(`${path}.js`, `file:///src/${name}.js`).pathname.replace(/^\/src\//, '').replace(/\.js$/, '');
const scopedName = (name) => `${SCOPED_PREFIX}${name.replace(/\W/g, '_')}`;
const scoped = new Set();
for (const name of listed) {
  if (stubbed(name)) continue;
  for (const [, , path] of readFileSync(`src/${name}.js`, 'utf8').matchAll(NAMESPACE_IMPORT)) scoped.add(resolveFrom(name, path));
}
const modules = [...listed];
for (const target of scoped) {
  if (!modules.includes(target)) continue;
  const first = modules.findIndex((name) => !stubbed(name) && [...readFileSync(`src/${name}.js`, 'utf8').matchAll(NAMESPACE_IMPORT)].some(([, , path]) => resolveFrom(name, path) === target));
  if (first !== -1 && modules.indexOf(target) > first) {
    modules.splice(modules.indexOf(target), 1);
    modules.splice(first, 0, target);
  }
}
// `--plan`: the page's modules as JSON (in, stubbed, left out), nothing built.
if (args.includes('--plan')) {
  // (Exit once the plan is written out: a pipe takes it 8 KB at a time, and an exit straight after the write cut it there.)
  await new Promise((written) => process.stdout.write(`${JSON.stringify({ modules, stubbed: modules.filter(stubbed), excluded: MODULES.filter((name) => !modules.includes(name)) })}\n`, written));
  process.exit(0);
}
// What a lite page leaves out, by module: its data (the module's one exported const) cut down to what is kept.
const LITE = {
  // The grounds' tiles (13 MB of the 15): the places' painted ground is drawn under them anyway. Of the armour's, the samurai's
  // lacing (kozane, 0.7 MB) too; the rest kept (plate, mail and the others on most armoured men: 1.6 MB).
  'detailmaps-data': (data) => Object.fromEntries(Object.entries(data).filter(([name, tile]) => tile.kind !== 'ground' && !LITE_DROPPED_TILES.includes(name))),
  // The cloth atlas and the helmets' sheets: cloth and helmets drawn as with the maps off (detailtex.js, helmmaps.js).
  'clothmaps-data': () => ({}),
  'helmmaps-data': () => ({}),
  'knighthelms-data': () => ({}),
  // Level mode's storm-sky photographs (its painted storm sky kept: levelmode/stagesky.js), their sizes and colours kept.
  'levelmode/stormsky-data': (data) => Object.fromEntries(Object.entries(data).map(([name, photo]) => [name, { ...photo, jpeg: null }])),
};
const LITE_DROPPED_TILES = ['kozane'];
/** A lite (or custom) page's stand-in for a data module: its exported const, cut down (LITE, CUSTOM_DATA). */
async function cutSource(name, cuts, build) {
  const module = await import(new URL(`../src/${name}.js`, import.meta.url));
  const [[constName, data]] = Object.entries(module);
  return `// (${build} build: ${name}.js cut down by tools/bundle.js.)\nexport const ${constName} = ${JSON.stringify(cuts[name](data))};\n`;
}
const liteSources = new Map();
if (lite) for (const name of Object.keys(LITE)) liteSources.set(name, await cutSource(name, LITE, 'Lite'));
if (custom) for (const name of Object.keys(custom.data)) liteSources.set(name, await cutSource(name, custom.data, 'Custom'));
/** A module's source as this page has it: a custom page's stub or rewrite, a cut-down data module, or the file. */
function sourceOf(name) {
  if (stubbed(name)) return `// (Custom build: ${name}.js left out; its stand-in from tools/custom.js.)\n${CUSTOM_STUBS[name].trimStart()}`;
  const source = liteSources.get(name) ?? readFileSync(`src/${name}.js`, 'utf8');
  return custom?.transforms[name] ? custom.transforms[name](source) : source;
}
const declared = (source) => [...source.matchAll(/^(?:export )?(?:const|let|(?:async )?function\*?|class) +([A-Za-z_$][\w$]*)/gm)].map(([, identifier]) => identifier);

const html = readFileSync('index.html', 'utf8');
const css = readFileSync('boxer.css', 'utf8') + readFileSync('fightui.css', 'utf8') + (custom?.css ?? '');
// The recorded sound effects (src/audio/samples/*.mp3), their bytes put into samples.js, which fetches the files from the source.
const SAMPLE_EMBED_LINE = 'const SAMPLE_EMBED = null;';
function sampleEmbed() {
  const files = readdirSync('src/audio/samples').filter((file) => file.endsWith('.mp3')).sort();
  return `const SAMPLE_EMBED = {\n${files.map((file) => `  '${file.replace(/\.mp3$/, '')}': '${readFileSync(`src/audio/samples/${file}`).toString('base64')}',`).join('\n')}\n};`;
}
// The photo faces' maps and manifest (assets/faces/), as data URLs by file name, put into photoface.js, which otherwise fetches them.
const FACE_EMBED_LINE = 'const PHOTO_FACE_EMBED = null;';
const FACE_TYPES = { jpg: 'image/jpeg', png: 'image/png', json: 'application/json' };
// A custom page (a test bed under its budget) carries only the master sheets' picks, a man and a woman a set (facecatalog.js
// FACE_SETS picks), its manifest cut to them: its fighters are cast from those (photoface.js casts from the faces its
// manifest has). The game's page carries all 232.
const facePicks = () => new Set(Object.values(FACE_SETS).flatMap((set) => Object.values(set.picks ?? {})));
function faceEmbed() {
  // (Every face's maps, its fine relief too: a page decodes only the faces its fighters wear, photoface.js.)
  const kept = custom ? facePicks() : null;
  const faceOf = (file) => /^(\w+-[mw][1-4])-(albedo\.jpg|normal\.jpg)$/.exec(file)?.[1];
  const files = readdirSync('assets/faces').filter((file) => /\.(jpg|png|json)$/.test(file) && (!kept || !faceOf(file) || kept.has(faceOf(file)))).sort();
  const bytesOf = (file) => {
    if (!kept || file !== 'manifest.json') return readFileSync(`assets/faces/${file}`);
    const manifest = JSON.parse(readFileSync(`assets/faces/${file}`, 'utf8'));
    manifest.faces = Object.fromEntries(Object.entries(manifest.faces).filter(([id]) => kept.has(id)));
    return Buffer.from(JSON.stringify(manifest));
  };
  return `const PHOTO_FACE_EMBED = {\n${files.map((file) => `  '${file}': 'data:${FACE_TYPES[file.split('.').pop()]};base64,${bytesOf(file).toString('base64')}',`).join('\n')}\n};`;
}
// The battle pickers' stills (assets/battles/*.webp), as data URLs by battle, put into battlethumbs.js, which otherwise fetches them.
const THUMB_EMBED_LINE = 'const BATTLE_THUMB_EMBED = null;';
function thumbEmbed() {
  const files = readdirSync('assets/battles').filter((file) => file.endsWith('.webp')).sort();
  return `const BATTLE_THUMB_EMBED = {\n${files.map((file) => `  '${file.replace(/\.webp$/, '')}': 'data:image/webp;base64,${readFileSync(`assets/battles/${file}`).toString('base64')}',`).join('\n')}\n};`;
}
// The pre-drawn portraits' sheets (assets/portraits/*.webp), as data URLs by size, put into portraits.js, which otherwise fetches them.
const PORTRAIT_EMBED_LINE = 'const PORTRAIT_SHEET_EMBED = null;';
function portraitEmbed() {
  const files = readdirSync('assets/portraits').filter((file) => file.endsWith('.webp')).sort();
  return `const PORTRAIT_SHEET_EMBED = {\n${files.map((file) => `  '${file.replace(/\.webp$/, '')}': 'data:image/webp;base64,${readFileSync(`assets/portraits/${file}`).toString('base64')}',`).join('\n')}\n};`;
}
// The factions' emblem sheet (assets/factions/emblems.webp), as a data URL, put into emblems.js, which otherwise fetches it.
const EMBLEM_EMBED_LINE = 'const EMBLEM_SHEET_EMBED = null;';
const emblemEmbed = () => `const EMBLEM_SHEET_EMBED = 'data:image/webp;base64,${readFileSync('assets/factions/emblems.webp').toString('base64')}';`;
/** A module's code with its imports and exports taken out (the bundle is one scope). */
function strip(name) {
  let source = sourceOf(name);
  if (name === 'photoface') {
    if (!source.includes(FACE_EMBED_LINE)) throw new Error(`src/photoface.js: no '${FACE_EMBED_LINE}' to fill`);
    source = source.replace(FACE_EMBED_LINE, faceEmbed());
  }
  if (name === 'battlethumbs') {
    if (!source.includes(THUMB_EMBED_LINE)) throw new Error(`src/battlethumbs.js: no '${THUMB_EMBED_LINE}' to fill`);
    source = source.replace(THUMB_EMBED_LINE, thumbEmbed());
  }
  // (A custom page, a test bed kept under its budget, gets none, `{}`: there the cards draw their portraits live, as before the sheets.)
  if (name === 'portraits') {
    if (!source.includes(PORTRAIT_EMBED_LINE)) throw new Error(`src/portraits.js: no '${PORTRAIT_EMBED_LINE}' to fill`);
    source = source.replace(PORTRAIT_EMBED_LINE, custom ? 'const PORTRAIT_SHEET_EMBED = {};' : portraitEmbed());
  }
  // (A custom page gets none, '': each faction shows its drawn shield instead.)
  if (name === 'emblems') {
    if (!source.includes(EMBLEM_EMBED_LINE)) throw new Error(`src/emblems.js: no '${EMBLEM_EMBED_LINE}' to fill`);
    source = source.replace(EMBLEM_EMBED_LINE, custom ? "const EMBLEM_SHEET_EMBED = '';" : emblemEmbed());
  }
  if (name === 'audio/samples') {
    if (!source.includes(SAMPLE_EMBED_LINE)) throw new Error(`src/audio/samples.js: no '${SAMPLE_EMBED_LINE}' to fill`);
    source = source.replace(SAMPLE_EMBED_LINE, sampleEmbed());
  }
  const body = source
    // A module imported whole: its object, made where it was (scoped, above).
    .replace(NAMESPACE_IMPORT, (line, alias, path) => `const ${alias} = ${scopedName(resolveFrom(name, path))};\n`)
    .replace(/^import [^;]+;\n/gm, '')
    // Re-exports (export { x } from './y.js') name what is already in the shared scope.
    .replace(/^export \{[^}]*\} from [^;]+;\n/gm, '')
    .replace(/^export (async function|const|function\*|function|class|let) /gm, '$1 ');
  if (!scoped.has(name) || stubbed(name)) return body;
  const exported = [...source.matchAll(/^export (?:async function|const|function\*|function|class|let) +([A-Za-z_$][\w$]*)/gm)].map(([, identifier]) => identifier);
  return `const ${scopedName(name)} = (() => {\n${body}\nreturn { ${exported.join(', ')} };\n})();\n`;
}
/** The top-level names a module puts in the one scope: a scoped module only its object's, an importer its whole-module aliases too. */
const topNames = (name) => {
  if (scoped.has(name) && !stubbed(name)) return [scopedName(name)];
  const source = sourceOf(name);
  return [...declared(source), ...[...source.matchAll(NAMESPACE_IMPORT)].map(([, alias]) => alias)];
};
const lateImports = [];
const code = modules.map((name) => {
  const source = sourceOf(name);
  const stripped = strip(name);
  // An aliased import (`a as b`) is stripped with the rest, and `b` then names nothing: refuse it.
  if (/^import \{[^}]*\bas\b/m.test(source)) throw new Error(`src/${name}.js: an aliased import, which the bundle cannot keep`);
  if (/^(import|export) /m.test(stripped)) throw new Error(`src/${name}.js: an import or export survived the bundling`);
  // Every local module imported must be on the list, or the page dies at load.
  for (const [, names, path] of source.matchAll(/(?:\{([^}]*)\} )?from '(\.{1,2}\/[\w/-]+)\.js'/g)) {
    const imported = new URL(`${path}.js`, `file:///src/${name}.js`).pathname.replace(/^\/src\//, '').replace(/\.js$/, '');
    if (!MODULES.includes(imported)) throw new Error(`src/${name}.js imports ${imported}.js, which is not in MODULES`);
    if (scoped.has(imported) && names !== undefined) throw new Error(`src/${name}.js imports names from ${imported}.js, which is imported whole elsewhere (scoped): import it whole here too`);
    if (!modules.includes(imported)) throw new Error(`src/${name}.js imports ${imported}.js, which this build leaves out with no stand-in (tools/custom.js CUSTOM_STUBS)`);
    // A stand-in must declare every name imported from it, or the page dies when the name is first used.
    if (stubbed(imported)) {
      const has = declared(sourceOf(imported));
      const lacking = (names ?? '').split(',').map((each) => each.trim()).filter((each) => each && !has.includes(each));
      if (lacking.length) throw new Error(`src/${name}.js imports ${lacking.join(', ')} from ${imported}.js, which the custom build's stand-in for it lacks (tools/custom.js CUSTOM_STUBS)`);
    }
    // The bundle is one scope in list order: a module's top level may use only what is above it (a const below it is still in its temporal dead zone: the page dies at load with a blank screen, though the ES-module page works).
    if (modules.indexOf(imported) > modules.indexOf(name)) lateImports.push(`${name} imports ${imported}`);
  }
  return `// ---- src/${name}.js ----\n${stripped}`;
}).join('\n');

if (process.env.BUNDLE_STRICT_ORDER && lateImports.length) throw new Error(`modules above what they import:\n${lateImports.join('\n')}`);
if (lateImports.length) console.warn(`${lateImports.length} imports point below their module (fine only if used inside functions):\n${lateImports.join('\n')}`);

// One shared scope: two modules declaring the same top-level name would
// stop the page with a SyntaxError, so refuse to write it.
const seen = new Map();
for (const name of modules) {
  for (const identifier of topNames(name)) {
    if (seen.has(identifier)) throw new Error(`${identifier} is declared in both ${seen.get(identifier)} and ${name}`);
    seen.set(identifier, name);
  }
}

// The whole page must at least compile: a name declared twice inside a
// function stops it as surely as one at the top.
try {
  new vm.Script(code);
} catch (error) {
  throw new Error(`the bundled page does not compile: ${error.message}`);
}

const title = html.match(/<title>.*<\/title>/)[0];
const fonts = html.match(/<link rel="stylesheet" href="https:\/\/fonts[^>]+>/)[0];
const markup = html.match(/<main[\s\S]*<\/main>/)[0];
// The boot screen (index.html, between its boot comments): first in the page, before the style and the 30 MB of script, so it is up while they come.
const boot = html.match(/<!-- boot -->[\s\S]*<!-- \/boot -->/)[0];
const three = html.match(/<script src="https:\/\/cdnjs[^>]+><\/script>/)[0];
// The skin worker (src/skinworker.js) runs in a thread of its own: its code and the modules it needs, again, as a classic script the
// page hands to a Worker (render.js skinWorker), in the order of MODULES.
/** A worker's code: its module and every module it imports, again, in the order of MODULES, as one classic script. */
function workerScript(entry, what) {
  const needs = new Set();
  const follow = (name) => {
    if (needs.has(name)) return;
    needs.add(name);
    for (const [, path] of sourceOf(name).matchAll(/from '(\.{1,2}\/[\w/-]+)\.js'/g)) follow(new URL(`${path}.js`, `file:///src/${name}.js`).pathname.replace(/^\/src\//, '').replace(/\.js$/, ''));
  };
  follow(entry);
  const script = modules.filter((name) => needs.has(name)).map((name) => `// ---- src/${name}.js ----\n${strip(name)}`).join('\n');
  try {
    new vm.Script(script);
  } catch (error) {
    throw new Error(`the bundled ${what} does not compile: ${error.message}`);
  }
  return script;
}
const workerCode = workerScript('skinworker', 'skin worker');
// The simulation's worker (src/simworker.js: the fight stepped off the page's thread, simhost.js): the simulation's modules
// again, the same way. A custom page (a test bed under its budget) carries none: there the simulation stays on the page.
const simWorkerCode = custom ? null : workerScript('simworker', 'simulation worker');
/**
 * The code minified. The bundle is one ES module (or the worker's one classic script), so every top-level name is as local as an inner one and may be mangled with the rest; properties are never touched (window.boxer, data keys, THREE's own).
 * Long string literals (the base64 audio and sky pictures) are lifted out first and put back after, so the minifier never reads or rewrites them.
 */
function minified(source, sourcefile) {
  const strings = [];
  const lifted = source.replace(/'[^'\\\n]{2000,}'/g, (literal) => `'@@DATA${strings.push(literal) - 1}@@'`);
  const result = transformSync(lifted, { minify: true, format: 'esm', target: 'es2022', legalComments: 'none', sourcemap: 'external', sourcefile });
  let restored = 0;
  const code = result.code.replace(/(["'`])@@DATA(\d+)@@\1/g, (match, quote, index) => (restored++, strings[index]));
  if (restored !== strings.length) throw new Error(`minifying lost ${strings.length - restored} of ${strings.length} long strings`);
  return { code, map: result.map };
}
let pageCode = code;
let pageWorker = workerCode;
let pageSimWorker = simWorkerCode;
if (minify) {
  const mapName = `${basename(out)}.map`;
  const main = minified(code, 'anatomical-warfare-src.js');
  pageCode = main.code;
  pageWorker = minified(workerCode, 'skin-worker-src.js').code;
  if (simWorkerCode) pageSimWorker = minified(simWorkerCode, 'sim-worker-src.js').code;
  new vm.Script(pageCode);
  if (!lite && !custom) {
    pageCode += `\n//# sourceMappingURL=${mapName}\n`;
    writeFileSync(`${out}.map`, main.map);
  }
}
if (/<\/script/i.test(pageCode + pageWorker + (pageSimWorker ?? ''))) throw new Error('a closing script tag inside the code would end the page\'s script early');
const simWorkerScript = pageSimWorker ? `<script type="text/plain" id="sim-worker-source">\n${pageSimWorker}</script>\n` : '';
// A custom page is opened as a file of its own (not inside the review copy's wrapper): it says its encoding itself. Its code packed (tools/custom.js packCode).
const scripts = custom && minify ? packedScripts(packCode(pageCode, pageWorker)) : `<script type="text/plain" id="skin-worker-source">\n${pageWorker}</script>\n${simWorkerScript}<script type="module">\n${pageCode}</script>\n`;
const page = `<meta charset="utf-8">\n${title}\n${boot}\n${fonts}\n<style>\n${css}</style>\n${markup}\n${three}\n${scripts}`;
const bytes = Buffer.byteLength(page);
if (custom && bytes >= CUSTOM_BUDGET) throw new Error(`the custom page is ${bytes} bytes, over its budget of ${CUSTOM_BUDGET} (tools/custom.js CUSTOM_BUDGET): leave out more (tools/custom.js CUSTOM_PAGES); ${out} not written`);
writeFileSync(out, page);
console.log(`${out}: ${(bytes / 1024).toFixed(0)} KB${custom ? ` (${bytes} bytes of the custom budget's ${CUSTOM_BUDGET})` : ''}`);
