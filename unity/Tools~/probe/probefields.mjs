// The probes' dump list from the C# attributes (unity/ENGINE-DESIGN.md 4.4: derived, not kept by hand). Reads
// Assets/Hacs/Sim/Core/Engine/EngineState.cs: the members of `EngineState` (one per hooked module), each module class's fields
// with `[Lives(Lifetime.X)]` (all but Scratch: never dumped), and `MemoTables`' fields with `[Memo("module")]`. EngineFrameTests
// reads the same by reflection and fails when probe-fields.json differs.

import { readFileSync } from 'node:fs';

const camel = (name) => name[0].toLowerCase() + name.slice(1);
const keyOf = (attributes, name) => /\[Js\("([^"]+)"\)\]/.exec(attributes)?.[1] ?? camel(name);

/** The body of `class Name { ... }` (braces balanced). */
function classBody(text, name) {
  const start = new RegExp(`class ${name}\\b[^{]*\\{`).exec(text);
  if (!start) throw new Error(`probe fields: no class ${name}`);
  let depth = 1;
  let at = start.index + start[0].length;
  const from = at;
  while (depth > 0) {
    const c = text[at++];
    if (c === '{') depth += 1;
    else if (c === '}') depth -= 1;
    if (at > text.length) throw new Error(`probe fields: class ${name} not closed`);
  }
  return text.slice(from, at - 1);
}

/** Public instance fields: { attributes, type, name }, in order (comments dropped). */
function fields(body) {
  const code = body.replace(/\/\/[^\n]*/g, '').replace(/\/\*[\s\S]*?\*\//g, '');
  const out = [];
  const pattern = /((?:\[[^\]]*\]\s*)*)public\s+(?!static|const|readonly|sealed|class)([\w.<>,\[\]? ]+?)\s+(\w+)\s*(?:=|;)/g;
  for (let match; (match = pattern.exec(code));) out.push({ attributes: match[1], type: match[2].trim(), name: match[3] });
  return out;
}

export function probeFields(engineStateFile) {
  const text = readFileSync(engineStateFile, 'utf8').replace(/\r\n/g, '\n');
  const engine = {};
  for (const member of fields(classBody(text, 'EngineState'))) {
    const list = [];
    for (const field of fields(classBody(text, member.type))) {
      const lives = /\[Lives\(Lifetime\.(\w+)(?:,\s*Local\s*=\s*"(\w+)")?\)\]/.exec(field.attributes);
      if (!lives) throw new Error(`probe fields: ${member.type}.${field.name} has no [Lives]`);
      if (lives[1] === 'Scratch') continue;
      list.push({ key: keyOf(field.attributes, field.name), field: `${member.type}.${field.name}`, lifetime: lives[1], ...(lives[2] ? { local: lives[2] } : {}) });
    }
    engine[keyOf(member.attributes, member.name)] = list;
  }
  const memo = [];
  for (const field of fields(classBody(text, 'MemoTables'))) {
    const tag = /\[Memo\("(\w+)"\)\]/.exec(field.attributes);
    if (!tag) throw new Error(`probe fields: MemoTables.${field.name} has no [Memo]`);
    memo.push({ key: keyOf(field.attributes, field.name), field: `MemoTables.${field.name}`, module: tag[1] });
  }
  return { version: 1, source: 'unity/Assets/Hacs/Sim/Core/Engine/EngineState.cs ([Lives] but Scratch, [Memo]); written by unity/Tools~/gen-shape.mjs', engine, memo };
}
