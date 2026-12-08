// Player control's list (slices B1a, B1b): node unity/Tools~/census/control-census.mjs [--check] -> control-census.md beside this script.
// Each top-level declaration of the four control files (runsteer.js, control.js, lowstrike.js, weaponarts.js): what it references (imports
// and the four files' own declarations), whether each import is ported in C# (STATUS below, from greps of unity/Assets/Hacs/Sim/Core), the
// verdict ("free": all it reaches is ported; "step": free, but it reaches the step, perform or throwPunch; else what it waits on), and where
// the declaration itself is in C# (a `// ---- <file>:<line> <name>` header in Core/Game/Control/*.cs or Core/AI/LowStrikeFns.cs; a generated table of *Tables.g.cs;
// else "not ported"; a header naming NotPortedException is a placeholder). --check: the file on disk is what the source and the C# make now.
// (B1a's scratchpad census.mjs at 3700cdf5, made a tool at c59476fb: the finisher, the sound log and BLOCKS were ported since.)
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const root = join(HERE, '..', '..', '..');
const P = 'ported';
const STATUS = {
  P, STYLES: P, MOVES: P, DEFENCES: P, blowSide: P, pointRoomOf: P, moveRange: P, tapAttacks: P,
  aimPoint: P, inRiderArc: P, dropWeapon: P, protectionAt: P, holdGuard: P, hostile: P, inFight: P, legBroken: P, manNear: P,
  nearestAnyone: P, opponentFor: P, point: P, reachOf: P, retryFromKnees: P, startCrawl: P, startJump: P, startPickup: P,
  swapSidearm: P, WORLD: P, startEvade: P, goToGrips: P,
  perform: 'ported (the step: IntentFns.Perform)', throwPunch: 'ported (the step: IntentFns.ThrowPunch)',
  dismount: P, dismountReady: P, horseToMount: P, mountHorse: P, dropAndRoll: P, shootable: P, throwFromHold: P,
  floorAt: P, pushOut: P, feelers: P, vec: P, yawRotate: P, POSE: P, BLADES: P, WEAPONS: P, rigidAt: P, handling: P,
  jogSpeed: P, preferredWalk: P, runSpeed: P, ringHeading: P, askBrace: P, braceWanted: P, canSetForHorse: P,
  bestHarmThrough: P, chooseDefence: P, AI: P, bladeFor: P, stoopShift: P, contactShare: P, FINISHER: P,
  adrenalineGain: P, halfSwordPays: P, surge: P, startThrow: P, throwableOf: P, throwBlocked: P,
  // physics.js:3126 BLOCKS, a Set of three names: private in the core (Physics/Contacts.Blows.cs:483, Wounds.Impacts.cs:19 Blocks(name)), so
  // control keeps its own copy of the constant (ControlFns.Blocks).
  BLOCKS: 'ported (private Blocks(name) in Physics/Contacts.Blows.cs and Wounds.Impacts.cs; ControlFns.Blocks its copy)',
  soundEvent: 'ported (Physics/SoundLog.Writers.cs SoundEvent)',
  executable: P, executionOffered: P, startExecution: P, finishTarget: P, startFinisher: P, updateFinisher: P, stepTowards: P,
  chargeAt: 'not ported (riding.js, C8b)', closeIn: 'not ported (riding.js, C8b)', saddleBlowAt: 'not ported (riding.js, C8b)',
};
const FILES = ['src/runsteer.js', 'src/control.js', 'src/lowstrike.js', 'src/weaponarts.js'];
const LOCAL = { './runsteer.js': 'src/runsteer.js', './lowstrike.js': 'src/lowstrike.js', './weaponarts.js': 'src/weaponarts.js', './control.js': 'src/control.js' };
const mods = {};
for (const file of FILES) {
  const text = readFileSync(join(root, file), 'utf8').replace(/\r\n/g, '\n');
  const imports = {};
  for (const m of text.matchAll(/^import \{([^}]+)\} from '([^']+)';/gm)) for (const name of m[1].split(',').map((s) => s.trim()).filter(Boolean)) imports[name] = m[2];
  const lines = text.split('\n');
  const decls = [];
  lines.forEach((line, i) => {
    const m = line.match(/^(?:export )?(?:async )?function (\w+)\(/) || line.match(/^(?:export )?const (\w+) = /);
    if (m) decls.push({ name: m[1], line: i + 1, table: /^(?:export )?const \w+ = (?!.*=>)/.test(line) });
  });
  decls.forEach((d, k) => { d.body = lines.slice(d.line - 1, (decls[k + 1]?.line ?? lines.length + 1) - 1).join('\n'); });
  mods[file] = { imports, decls };
}
const strip = (body) => body.replace(/\/\/.*$/gm, '').replace(/\/\*[\s\S]*?\*\//g, '').replace(/'(?:[^'\\\n]|\\.)*'/g, "''");
function refs(file, d) {
  const body = strip(d.body.split('\n').slice(1).join('\n') + '\n' + d.body.split('\n')[0].replace(/^[^=(]*(?:function \w+|const \w+ =)/, ''));
  const out = { imports: [], locals: [] };
  // (An object's key, `name:`, is not a reference; `{ name }` shorthand would be, and the four files have none of a function's name.)
  for (const name of Object.keys(mods[file].imports)) if (new RegExp(`(?<![\\w.])${name}\\b(?!\\s*:(?!:))`).test(body)) out.imports.push(name);
  for (const other of mods[file].decls) if (other !== d && new RegExp(`(?<![\\w.'])${other.name}\\b(?!\\s*:(?!:))`).test(body)) out.locals.push(other.name);
  return out;
}
const memo = new Map();
function waits(file, name, seen = new Set()) {
  const key = `${file}:${name}`;
  if (memo.has(key)) return memo.get(key);
  if (seen.has(key)) return new Set();
  seen.add(key);
  const d = mods[file].decls.find((x) => x.name === name);
  const out = new Set();
  if (!d) return out;
  const r = refs(file, d);
  for (const imp of r.imports) {
    const target = LOCAL[mods[file].imports[imp]];
    if (target) for (const w of waits(target, imp, seen)) out.add(w);
    else if (!(STATUS[imp] ?? 'unknown').startsWith('ported')) out.add(`${imp}: ${STATUS[imp] ?? 'unknown'}`);
  }
  for (const l of r.locals) for (const w of waits(file, l, seen)) out.add(w);
  memo.set(key, out);
  return out;
}
function stepCalls(file, name, seen = new Set()) {
  const key = `${file}:${name}`;
  if (seen.has(key)) return new Set();
  seen.add(key);
  const d = mods[file].decls.find((x) => x.name === name);
  const out = new Set();
  if (!d) return out;
  const r = refs(file, d);
  for (const imp of r.imports) {
    if (imp === 'perform' || imp === 'throwPunch') out.add(imp);
    const target = LOCAL[mods[file].imports[imp]];
    if (target) for (const s of stepCalls(target, imp, seen)) out.add(s);
  }
  for (const l of r.locals) for (const s of stepCalls(file, l, seen)) out.add(s);
  return out;
}
// Where each declaration is in C#: the `// ---- file.js:line name` headers of the control port, and the generated tables' summaries.
const CS = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core', 'Game', 'Control');
// (lowstrike.js's port is the core's since D38a: at night-r2 515af919 src/ai.js imports it, so it is Core/AI/LowStrikeFns.cs.)
const AI = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core', 'AI');
const PORTS = [...readdirSync(CS).filter((f) => f.endsWith('.cs')).sort().map((name) => [CS, name]), [AI, 'LowStrikeFns.cs']];
const headers = [];
const generated = new Map();
for (const [dir, name] of PORTS) {
  const text = readFileSync(join(dir, name), 'utf8');
  for (const line of text.split(/\r?\n/)) if (/^\s*\/\/ ---- /.test(line)) headers.push({ line, name });
  for (const m of text.matchAll(/\/\/\/ <summary>(\w+)\.js ([A-Z_]+)\.<\/summary>/g)) generated.set(`src/${m[1]}.js:${m[2]}`, name);
  // (A table generated through a tables module that stands its code in, as weaponarts-tables.mjs does ARTS': `unity/Tools~/<file>-tables.mjs NAME.`)
  for (const m of text.matchAll(/\/\/\/ <summary>unity\/Tools~\/(\w+)-tables\.mjs ([A-Z_]+)\.<\/summary>/g)) generated.set(`src/${m[1]}.js:${m[2]}`, name);
}
function csOf(file, d) {
  const base = file.replace('src/', '').replace('.', '\\.');
  // (`file.js:line name`, or `:line name` after another of the same file's on one header)
  const head = headers.find(({ line }) => new RegExp(`(?:${base})?:${d.line} ${d.name}\\b`).test(line) && line.includes(file.replace('src/', '')));
  if (head) return head.line.includes('NotPorted') ? `placeholder (${head.name})` : head.name;
  const table = generated.get(`${file}:${d.name}`);
  return table ? `${table} (generated)` : 'not ported';
}
let md = '# Player control\'s list: the four control files, declaration by declaration\n\n'
  + 'Made by control-census.mjs (this folder) from src/ and the C# port (Core/Game/Control; lowstrike.js\'s in Core/AI/LowStrikeFns.cs). Verdict: "free", everything it reaches through the '
  + 'four files is ported in the core; "step", free but it reaches the step (perform, throwPunch); otherwise what it waits on. C#: the file of '
  + 'the port (its `// ---- file.js:line name` header), a generated table, a placeholder (its header names NotPortedException: it throws with '
  + 'the owner\'s name), or not ported.\n';
const counts = {};
for (const file of FILES) {
  md += `\n## ${file}\n\n| line | name | kind | references | verdict | C# |\n|---|---|---|---|---|---|\n`;
  for (const d of mods[file].decls) {
    const r = refs(file, d);
    const w = [...waits(file, d.name)];
    const s = [...stepCalls(file, d.name)];
    const verdict = w.length ? `waits: ${w.join('; ')}` : s.length ? `step (${s.join(', ')})` : 'free';
    const cs = csOf(file, d);
    const c = (counts[file] ??= { all: 0, ported: 0, placeholder: 0, waits: 0 });
    c.all += 1;
    if (cs.startsWith('placeholder')) c.placeholder += 1;
    else if (cs !== 'not ported') c.ported += 1;
    if (w.length) c.waits += 1;
    md += `| ${d.line} | ${d.name} | ${d.table ? 'table' : 'function'} | ${[...r.imports, ...r.locals.map((l) => `${l}()`)].join(', ') || '-'} | ${verdict} | ${cs} |\n`;
  }
}
md += '\n## Counts\n\n| file | declarations | ported | placeholders | not ported | waiting on the core |\n|---|---:|---:|---:|---:|---:|\n';
for (const [file, c] of Object.entries(counts)) md += `| ${file} | ${c.all} | ${c.ported} | ${c.placeholder} | ${c.all - c.ported - c.placeholder} | ${c.waits} |\n`;
const target = join(HERE, 'control-census.md');
for (const [file, c] of Object.entries(counts)) console.log(`${file}: ${c.all} declarations, ${c.ported} ported, ${c.placeholder} placeholders, ${c.all - c.ported - c.placeholder} not ported, ${c.waits} waiting on the core`);
if (process.argv.includes('--check')) {
  let now = '';
  try { now = readFileSync(target, 'utf8').replace(/\r\n/g, '\n'); } catch { /* none yet */ }
  if (now !== md) {
    console.log(`control-census: ${target} is OUT OF DATE (run it without --check)`);
    process.exit(1);
  }
  console.log('control-census: up to date');
} else writeFileSync(target, md);
