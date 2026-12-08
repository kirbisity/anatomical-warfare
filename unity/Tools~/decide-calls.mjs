// The call list of src/ai.js `decide`, `showOff` and `sparedOnFloor` (ai.js:4584-5205; slice D1; `pushCost`, the range's fourth, is ported on
// the base: AiFns.World.cs, and its one call, slogCost, is not this slice's to write): every call and every function passed
// by name, with its line, the callee's home (ai.js and its think lane by line range, another module, or a local of `decide`), and where it
// stands in the C# (a ported method, or the seam, AI/DecidePending.cs). Reads src/ai.js (its sha256 checked against the frozen source's)
// and the C# under Assets/Hacs/Sim/Core; writes Assets/Hacs/Sim/Tests/Golden/ai-decide-calls.json, which Tests/AiDecideSeamTests.cs holds the
// seam and AiFns.Decide.cs to. `--check` writes nothing and fails if the file on disk differs. No parser: the source is scanned as text
// (comments, strings and the one regex literal blanked), which the totals printed at the end let a reader check against the source.
//
// A callee's C# home is found by name (its PascalCase, or ALIASES below where the port renamed it) as a static method defined under Core
// outside AI/DecidePending.cs and AI/AiFns.Decide.cs; one found nowhere is the seam's. The lanes come from BRIEF-THINK-COMMON.md's table.

import { createHash } from 'node:crypto';
import { readFileSync, writeFileSync, readdirSync, statSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const repo = resolve(here, '..', '..');
const AI_SHA256 = 'bae8a6bb6e8daf4f743088193a11ccd202f0876ae3fbfc305f56cfc374b7fb05';
const OUT = join(repo, 'unity/Assets/Hacs/Sim/Tests/Golden/ai-decide-calls.json');
const CORE = join(repo, 'unity/Assets/Hacs/Sim/Core');
const OWN = ['AI/DecidePending.cs', 'AI/AiFns.Decide.cs'];

// The five lanes' ranges of ai.js (BRIEF-THINK-COMMON.md), and the ranged block nobody ports before target (a). Lines of 515af919 (D38,
// SRC-MOVE-1): 37c54d48's ranges moved by the diff's offsets; checksKick (:1829) falls in C8e's first range; the move's own block
// (merciless, cutDown, strikeHeld, runStrikeMove, strikeOnRun, runStrikeReach: :3959-4027, inserted in C8b6's fourth range) is `move`'s.
const LANES = [
  ['C8b6', [[935, 1102], [1298, 1519], [3526, 3732], [3957, 3958], [4028, 4041], [4624, 4664]]],
  ['C8c', [[2336, 2379], [3206, 3498], [3733, 3956], [4042, 4149]]],
  ['C8d', [[1520, 1740], [2396, 2472], [2497, 2997], [3027, 3093], [4150, 4203], [4494, 4623]]],
  ['C8e', [[1741, 2025], [2071, 2175], [2288, 2302], [5302, 5793]]],
  ['D1', [[4665, 5301]]],
  ['ranged', [[4204, 4493]]],
  ['move', [[3959, 4027]]],
];
const laneOf = (line) => LANES.find(([, ranges]) => ranges.some(([from, to]) => line >= from && line <= to))?.[0] ?? 'none';

// Where the port's name is not the source's in PascalCase, or more than one class holds a method of the name: JS name -> Class.Method.
const ALIASES = {
  point: 'Fighters.Point',
  teamSpacing: 'AiFns.TeamSpacingOf',
  hostile: 'IntentFns.Hostile',
  dropWeapon: 'Arms.DropWeapon',
  blockFor: 'IntentFns.BlockFor',
  bladeFor: 'Arms.BladeFor',
  // (C8j: DownUpPlaceholders.ThrowPunch forwards to it since the physics' merge, so two classes hold a method of the name.)
  throwPunch: 'IntentFns.ThrowPunch',
};
// Who ports what the base lacks, outside ai.js's ranges (PLAN-2 sections 3 and 5; c8b3/FREE.md's owners for the physics).
const MODULE_OWNERS = {
  finisher: 'C8e',
  riding: 'B5',
  command: 'B5',
  doctrine: 'B5',
  movefit: 'unowned',
  parrykeen: 'unowned',
  physics: 'A2',
  'physics/display': 'C7.3b',
  // (515af919: decide calls lowstrike.js updateLowStrike; B1b-2 ports it, SRC-MOVE-3 moves it under Core/AI.)
  lowstrike: 'B1b-2',
};

// The functions the script reads: the ranges' own four.
const OWNED = ['showOff', 'sparedOnFloor', 'decide'];
// Locals of `decide` that are called: bound to a function there (the script checks each is declared in the function).
const LOCALS = { random: 'world.random', spare: 'arrow (ai.js:4675)', openerFit: 'arrow (ai.js:5171)', comboWorth: 'arrow (ai.js:5172)', worth: "senseArmour's result (ai.js:5165)" };
const KEYWORDS = new Set(['if', 'for', 'while', 'switch', 'return', 'function', 'catch', 'typeof', 'new', 'else', 'do', 'await', 'of', 'in']);

const text = readFileSync(join(repo, 'src/ai.js'), 'utf8').replace(/\r\n/g, '\n');
const sha = createHash('sha256').update(text).digest('hex');
if (sha !== AI_SHA256) throw new Error(`decide-calls: src/ai.js has sha256 ${sha}, written for ${AI_SHA256} (the frozen source's)`);
const lines = text.split('\n');

// ---- the source's own names: its top-level functions and what it imports -------------------------------------------------------------
const defined = new Map();
lines.forEach((line, index) => {
  // (A function declared, or a top-level arrow: `const battleField = (world, fighter) => ...`.)
  const found = /^(?:export\s+)?function\s+([A-Za-z_$][\w$]*)\s*\(/.exec(line) ?? /^(?:export\s+)?const\s+([A-Za-z_$][\w$]*)\s*=\s*\([^)]*\)\s*=>/.exec(line);
  if (found) defined.set(found[1], index + 1);
});
const imported = new Map();
for (const found of text.matchAll(/^import\s*\{([^}]*)\}\s*from\s*'\.\/([^']+)\.js';$/gm)) {
  for (const name of found[1].split(',').map((part) => part.trim()).filter(Boolean)) imported.set(name, found[2]);
}

const moduleLines = new Map();
/** The line of `name`'s definition in src/<module>.js. */
function lineIn(module, name) {
  if (!moduleLines.has(module)) moduleLines.set(module, readFileSync(join(repo, 'src', `${module}.js`), 'utf8').replace(/\r\n/g, '\n').split('\n'));
  const at = moduleLines.get(module).findIndex((line) => new RegExp(`^export\\s+(?:function\\s+${name}\\s*\\(|const\\s+${name}\\s*=)`).test(line));
  if (at < 0) throw new Error(`decide-calls: no export ${name} in src/${module}.js`);
  return at + 1;
}

// ---- blank what is not code ------------------------------------------------------------------------------------------------------------
function codeOf(line) {
  let out = '';
  let quote = null;
  for (let i = 0; i < line.length; i++) {
    const c = line[i];
    if (quote) {
      if (c === '\\') { out += '  '; i++; continue; }
      if (c === quote) { quote = null; out += c; continue; }
      out += ' ';
      continue;
    }
    if (c === "'" || c === '"' || c === '`') { quote = c; out += c; continue; }
    if (c === '/' && line[i + 1] === '/') break;
    // (The one regex literal of the ranges: `.match(/Foot|Knee/)`.)
    if (c === '/' && /\(\s*$/.test(out)) {
      const end = line.indexOf('/', i + 1);
      if (end < 0) throw new Error(`decide-calls: an unclosed regex on a line: ${line}`);
      out += ' '.repeat(end - i + 1);
      i = end;
      continue;
    }
    out += c;
  }
  if (quote) throw new Error(`decide-calls: a string runs over a line end: ${line}`);
  return out;
}

function spanOf(name) {
  const from = defined.get(name);
  if (!from) throw new Error(`decide-calls: no function ${name} in src/ai.js`);
  let to = from;
  while (lines[to] !== '}') to++;
  return [from, to + 1];
}

const pascal = (name) => name[0].toUpperCase() + name.slice(1);

// ---- the C# under Core: every static method by name -------------------------------------------------------------------------------------
function walk(dir, out = []) {
  for (const entry of readdirSync(dir).sort()) {
    const path = join(dir, entry);
    if (statSync(path).isDirectory()) walk(path, out);
    else if (entry.endsWith('.cs') && !entry.endsWith('.g.cs')) out.push(path);
  }
  return out;
}
const methods = new Map();
for (const path of walk(CORE)) {
  const rel = path.slice(CORE.length + 1).replace(/\\/g, '/');
  if (OWN.includes(rel)) continue;
  const source = readFileSync(path, 'utf8').replace(/\r\n/g, '\n').split('\n');
  let type = null;
  source.forEach((line, index) => {
    const typeFound = /^\s*(?:public|internal)\s+(?:static\s+)?(?:sealed\s+)?(?:partial\s+)?(?:class|struct)\s+(\w+)/.exec(line);
    if (typeFound && /^ {4}\S/.test(line)) type = typeFound[1];
    const found = /^\s*(public|internal|private)\s+static\s+(?:[\w.<>\[\]?,]+(?:\s+[\w.<>\[\]?,]+)*?)\s+(\w+)\s*\(([^)]*)\)/.exec(line);
    if (!found || !type) return;
    // A method whose body is only a NotPorted throw is a placeholder, not a port.
    const body = source.slice(index, index + 4).join(' ');
    // (The throw is the body's first statement, right after the signature: a port whose first line is a guard that throws NotPorted, as
    // AiFns.Confidence's `if (world == null) throw ...` is, is a port. C8j.)
    const placeholder = /=>\s*throw\b/.test(body) || /^\s*\{?\s*throw\s+(?:new\s+NotPortedException|Waits)\b/.test(body.slice(found.index + found[0].length).replace(/\s+/g, ' '));
    const list = methods.get(found[2]) ?? [];
    list.push({ type, file: rel, line: index + 1, access: found[1], params: found[3].trim(), placeholder });
    methods.set(found[2], list);
  });
}

// ---- the calls --------------------------------------------------------------------------------------------------------------------------
const sites = [];
const members = new Map();
for (const owner of OWNED) {
  const [from, to] = spanOf(owner);
  const declared = new Set();
  for (let number = from; number <= to; number++) {
    const code = codeOf(lines[number - 1]);
    for (const found of code.matchAll(/\b(?:const|let)\s+([A-Za-z_$][\w$]*)\s*=/g)) declared.add(found[1]);
    for (const found of code.matchAll(/(\.\s*)?\b([A-Za-z_$][\w$]*)\b(\s*\()?/g)) {
      const [, dot, name, paren] = found;
      const at = found.index;
      if (KEYWORDS.has(name)) continue;
      if (dot) {
        // A member call (Math.hypot, world.random, vec.sub, an array's method): counted by name, not part of the seam.
        if (paren) {
          const before = /([A-Za-z_$][\w$]*)\s*\??\.\s*$/.exec(code.slice(0, at + dot.length));
          const key = ['Math', 'Object', 'vec', 'world'].includes(before?.[1]) ? `${before[1]}.${name}` : `.${name}`;
          members.set(key, (members.get(key) ?? 0) + 1);
        }
        continue;
      }
      // (A key of an object literal or of a destructuring, `{ name: ...`, is not a reference; a shorthand `{ ride, gunfight }` is.)
      const after = code.slice(at + name.length);
      const isKey = /^\s*:/.test(after) && !/\?[^:]*$/.test(code.slice(0, at));
      if (isKey) continue;
      const isFunction = defined.has(name) || imported.has(name);
      const isLocal = name in LOCALS && number > from;
      if (number === from && name === owner) continue;
      if (!paren && !isFunction) continue;
      if (!paren && isLocal) continue;
      // (A function's name read where a local of the same name is in scope would be the local: none of the four shadows one.)
      if (isFunction && declared.has(name)) throw new Error(`decide-calls: ${name} is both a function and a local of ${owner} (line ${number})`);
      if (paren && !isFunction && !isLocal) {
        if (['Boolean'].includes(name)) { members.set(name, (members.get(name) ?? 0) + 1); continue; }
        throw new Error(`decide-calls: ${name}( at ai.js:${number} is neither a function of ai.js, an import, nor a listed local`);
      }
      if (isLocal && !isFunction) {
        if (!declared.has(name)) throw new Error(`decide-calls: the local ${name} is called at ai.js:${number} before it is declared`);
        sites.push({ line: number, in: owner, name, how: 'call', home: 'local', what: LOCALS[name] });
        continue;
      }
      // Only values that are functions: an imported table (AI, MOVES, P) is not a callee.
      if (!paren && imported.has(name) && !/^[a-z]/.test(name)) continue;
      if (!paren && imported.has(name) && ['vec'].includes(name)) continue;
      // The arguments as written, for a call (to the matching bracket on this line).
      let args = null;
      if (paren) {
        let depth = 0;
        let end = at + found[0].length - 1;
        for (; end < code.length; end++) {
          if ('([{'.includes(code[end])) depth++;
          else if (')]}'.includes(code[end]) && --depth === 0) break;
        }
        if (depth !== 0) throw new Error(`decide-calls: the call of ${name} at ai.js:${number} runs over the line`);
        args = lines[number - 1].slice(at + found[0].length, end).trim();
      }
      sites.push({ line: number, in: owner, name, how: paren ? 'call' : 'passed', args });
    }
  }
}

// ---- each callee's home and its C# ------------------------------------------------------------------------------------------------------
const callees = new Map();
for (const site of sites) {
  if (site.home === 'local') continue;
  if (!callees.has(site.name)) {
    const line = defined.get(site.name);
    const home = line ? { module: 'ai', line, lane: laneOf(line) } : { module: imported.get(site.name), line: lineIn(imported.get(site.name), site.name) };
    const alias = ALIASES[site.name];
    const csName = alias ? alias.split('.')[1] : pascal(site.name);
    // (A private method is nobody's to call from the AI: not a port here.)
    const all = (methods.get(csName) ?? []).filter((method) => method.access !== 'private' && (!alias || method.type === alias.split('.')[0]));
    const found = all.filter((method) => !method.placeholder);
    const types = [...new Set(found.map((method) => method.type))];
    if (types.length > 1) throw new Error(`decide-calls: ${site.name} is ${types.map((type) => `${type}.${csName}`).join(' and ')} in the C#: name the one decide calls in ALIASES`);
    if (alias && !found.length) throw new Error(`decide-calls: ALIASES names ${alias} for ${site.name}, which is not a ported method`);
    const ported = found.length > 0;
    if (!ported && home.module !== 'ai' && !(home.module in MODULE_OWNERS)) throw new Error(`decide-calls: ${site.name} of ${home.module}.js is not ported and has no owner in MODULE_OWNERS`);
    callees.set(site.name, {
      name: site.name,
      ...home,
      ...(home.module === 'ai' ? {} : ported ? {} : { lane: MODULE_OWNERS[home.module] }),
      ported,
      // (A function of this slice's own range not yet in the base is written in AI/AiFns.Decide.cs: showOff, sparedOnFloor.)
      cs: ported ? `${types[0]}.${csName}` : home.lane === 'D1' ? `AiFns.${csName}` : `DecidePending.${csName}`,
      ...(ported ? { signatures: found.map((method) => `${method.type}.${csName}(${method.params}) [${method.file}:${method.line}]`) } : {}),
      calls: 0,
      passed: 0,
      lines: [],
    });
  }
  const callee = callees.get(site.name);
  if (site.how === 'call') callee.calls++;
  else callee.passed++;
  callee.lines.push(site.line);
}
const list = [...callees.values()].sort((a, b) => a.lines[0] - b.lines[0] || a.name.localeCompare(b.name));
const result = {
  version: 1,
  source: 'unity/Tools~/decide-calls.mjs',
  of: 'src/ai.js',
  sha256: AI_SHA256,
  functions: Object.fromEntries(OWNED.map((name) => [name, spanOf(name)])),
  callees: list,
  locals: Object.fromEntries(Object.entries(LOCALS).map(([name, what]) => [name, { what, calls: sites.filter((site) => site.home === 'local' && site.name === name).length }])),
  members: Object.fromEntries([...members.entries()].sort(([a], [b]) => (a < b ? -1 : a > b ? 1 : 0))),
  sites: sites.map((site) => (site.home === 'local' ? { line: site.line, in: site.in, name: site.name, how: site.how, home: 'local' } : { line: site.line, in: site.in, name: site.name, how: site.how, ...(site.args === null ? {} : { args: site.args }) })),
};
const json = `${JSON.stringify(result, null, 1)}\n`;

if (process.argv.includes('--check')) {
  const onDisk = readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n');
  if (onDisk !== json) {
    console.error('decide-calls --check: Tests/Golden/ai-decide-calls.json is stale (run node unity/Tools~/decide-calls.mjs)');
    process.exit(1);
  }
} else {
  writeFileSync(OUT, json);
}

if (process.argv.includes('--table')) {
  for (const callee of list) {
    const home = `${callee.module}.js:${callee.line}${callee.lane ? ` ${callee.lane}` : ''}`;
    console.log(`${callee.name}\t${home}\t${callee.calls}${callee.passed ? `+${callee.passed}p` : ''}\t${callee.lines.join(',')}\t${callee.ported ? callee.signatures.join(' | ') : callee.cs}`);
  }
}
const byHome = {};
for (const callee of list) {
  const key = callee.ported ? 'ported' : callee.lane === 'none' ? 'unowned' : callee.lane;
  const row = (byHome[key] ??= { callees: 0, sites: 0 });
  row.callees++;
  row.sites += callee.calls + callee.passed;
}
console.log(`decide-calls: ${list.length} callees at ${sites.filter((site) => site.home !== 'local').length} sites (${sites.filter((site) => site.how === 'passed').length} passed by name), ${sites.filter((site) => site.home === 'local').length} calls of locals; ported or by owner ${JSON.stringify(byHome)}`);
