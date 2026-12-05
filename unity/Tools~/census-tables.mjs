// Static key census of the body-cycle tables (slice K1): node unity/Tools~/census-tables.mjs
// -> unity/Tools~/census/tables.json and unity/Tools~/census/summary.txt (deterministic: a rerun is byte-identical, LF).
// Imports the live modules src/{weapons,outfits,loadout,pose,joints,body}.js (shields are weapons.js SHIELDS) and, for every exported
// table (an exported object or array), reports its declaration site, record count, the union of keys (recursively) with the JS types
// seen, how many records have each key (required vs optional), index-like keys, array length range and small string enums.
// Two parts are read from the source TEXT, not the live values, and are labelled so in the output:
//   - "sites": where the declaration is built by a spread, a call, a reference to another name or a computed expression (a tokenizer
//     walk of the declaration; best effort, no regex-literal support), and getters/methods (also seen live as accessors/functions);
//   - "readsNotInTables": HEURISTIC, keys read in the six modules as `.key`/`['key']` on a table, a variable bound from a table, or a
//     conventional record parameter (spec, shield, design, outfit, look, set), that no table has anywhere.
// Records: an exported object whose values are all plain objects is a table of records (mode "records"); an array of plain objects is
// "array-of-records"; an array of scalars/arrays is "array-of-scalars"; any other object is ONE record (mode "single").

import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const outDir = join(dirname(fileURLToPath(import.meta.url)), 'census');
const MODULES = ['weapons', 'outfits', 'loadout', 'pose', 'joints', 'body'].map((n) => `src/${n}.js`);
const lf = (t) => t.replace(/\r\n/g, '\n');
const sources = new Map(MODULES.map((m) => [m, lf(readFileSync(join(root, m), 'utf8'))]));
const MAX_DEPTH = 10;
const isPlain = (v) => v !== null && typeof v === 'object' && !Array.isArray(v) && (Object.getPrototypeOf(v) === Object.prototype || Object.getPrototypeOf(v) === null);
const isIndexKey = (k) => /^(0|[1-9]\d*)$/.test(k) && Number(k) < 2 ** 32 - 1;

// ------------------------------------------------------------------ live census
function typeOf(v) {
  if (v === undefined) return 'undefined';
  if (v === null) return 'null';
  if (typeof v === 'number') {
    if (Number.isNaN(v)) return 'NaN';
    if (v === Infinity) return 'Infinity';
    if (v === -Infinity) return '-Infinity';
    return Object.is(v, -0) ? '-0' : 'number';
  }
  if (typeof v === 'string' || typeof v === 'boolean' || typeof v === 'function') return typeof v;
  if (Array.isArray(v)) return 'array';
  if (v instanceof Set) return 'Set';
  if (v instanceof Map) return 'Map';
  if (ArrayBuffer.isView(v)) return v.constructor.name;
  if (isPlain(v)) return 'object';
  return `instance:${v.constructor?.name ?? '?'}`;
}

class Stat {
  constructor(path) {
    this.path = path; this.types = new Set(); this.records = 0; this.lenMin = Infinity; this.lenMax = -Infinity;
    this.strings = new Set(); this.stringOverflow = false; this.getter = false; this.integers = true; this.numbers = 0;
    this.childKeys = 0; this.childIndexKeys = 0; this.order = 0;
  }
}

function visit(stats, record, path, value, depth, seenInRecord, stack, order) {
  let stat = stats.get(path);
  if (!stat) { stat = new Stat(path); stat.order = order.n++; stats.set(path, stat); }
  if (!seenInRecord.has(path)) { seenInRecord.add(path); stat.records++; }
  const type = typeOf(value);
  stat.types.add(type);
  if (type === 'number' || type === '-0') { stat.numbers++; if (!Number.isInteger(value)) stat.integers = false; }
  if (type === 'string') {
    if (!stat.stringOverflow) { stat.strings.add(value); if (stat.strings.size > 12) { stat.stringOverflow = true; stat.strings.clear(); } }
  }
  if (depth >= MAX_DEPTH || stack.includes(value)) return;
  if (type === 'array') {
    stat.lenMin = Math.min(stat.lenMin, value.length); stat.lenMax = Math.max(stat.lenMax, value.length);
    stack.push(value);
    for (let i = 0; i < value.length; i++) visit(stats, record, `${path}[]`, value[i], depth + 1, seenInRecord, stack, order);
    stack.pop();
  } else if (type === 'object') {
    stack.push(value);
    for (const key of Object.keys(value)) {
      stat.childKeys++; if (isIndexKey(key)) stat.childIndexKeys++;
      const d = Object.getOwnPropertyDescriptor(value, key);
      const child = `${path}.${key}`;
      if (d.get || d.set) {
        let c = stats.get(child);
        if (!c) { c = new Stat(child); c.order = order.n++; stats.set(child, c); }
        c.getter = true;
      }
      visit(stats, record, child, d.get ? d.get.call(value) : d.value, depth + 1, seenInRecord, stack, order);
    }
    stack.pop();
  }
}

function recordsOf(value) {
  if (Array.isArray(value)) {
    if (value.length && value.every(isPlain)) return { mode: 'array-of-records', records: value.map((v, i) => [String(i), v]) };
    return { mode: 'array-of-scalars', records: value.map((v, i) => [String(i), v]) };
  }
  if (isPlain(value)) {
    const entries = Object.entries(value);
    if (entries.length && entries.every(([, v]) => isPlain(v))) return { mode: 'records', records: entries };
    if (entries.length && entries.every(([, v]) => Array.isArray(v))) return { mode: 'map-of-arrays', records: entries };
    return { mode: 'single', records: [['', value]] };
  }
  return { mode: 'other', records: [['', value]] };
}

function censusOf(value) {
  const { mode, records } = recordsOf(value);
  const stats = new Map(); const order = { n: 0 };
  const recordKeysIndexLike = records.length > 0 && mode === 'records' && records.every(([k]) => isIndexKey(k));
  for (const [, rec] of records) {
    const seen = new Set();
    if (mode === 'array-of-scalars') visit(stats, rec, '(element)', rec, 0, seen, [], order);
    else if (mode === 'map-of-arrays') visit(stats, rec, '(value)', rec, 0, seen, [], order);
    else if (mode === 'single') {
      // one record: its own keys are the first level
      for (const key of Object.keys(rec)) {
        const d = Object.getOwnPropertyDescriptor(rec, key);
        if (d.get || d.set) { let c = stats.get(key); if (!c) { c = new Stat(key); c.order = order.n++; stats.set(key, c); } c.getter = true; }
        visit(stats, rec, key, d.get ? d.get.call(rec) : d.value, 1, seen, [rec], order);
      }
    } else {
      for (const key of Object.keys(rec)) {
        const d = Object.getOwnPropertyDescriptor(rec, key);
        if (d.get || d.set) { let c = stats.get(key); if (!c) { c = new Stat(key); c.order = order.n++; stats.set(key, c); } c.getter = true; }
        visit(stats, rec, key, d.get ? d.get.call(rec) : d.value, 1, seen, [rec], order);
      }
    }
  }
  const total = mode === 'single' || mode === 'other' ? 1 : records.length;
  const paths = [...stats.values()].sort((a, b) => a.order - b.order).map((s) => {
    const o = { path: s.path, types: [...s.types].sort(), records: s.records, required: s.records === total };
    if (s.types.has('number') || s.types.has('-0')) o.integerOnly = s.integers;
    if (s.lenMin <= s.lenMax) o.arrayLength = [s.lenMin, s.lenMax];
    if (s.types.has('string')) { if (s.stringOverflow) o.enum = 'more than 12 distinct'; else o.enum = [...s.strings].sort(); }
    if (s.childKeys) o.indexKeys = s.childIndexKeys === s.childKeys ? 'all' : s.childIndexKeys ? 'some' : 'none';
    if (s.getter) o.getter = true;
    return o;
  });
  return { mode, recordCount: mode === 'single' || mode === 'other' ? 1 : records.length, recordNamesIndexLike: recordKeysIndexLike, paths };
}

// ------------------------------------------------------------------ source-text walk (best effort)
function tokenize(text) {
  const tokens = []; let i = 0; let line = 1;
  const n = text.length;
  while (i < n) {
    const c = text[i];
    if (c === '\n') { line++; i++; continue; }
    if (/\s/.test(c)) { i++; continue; }
    if (c === '/' && text[i + 1] === '/') { while (i < n && text[i] !== '\n') i++; continue; }
    if (c === '/' && text[i + 1] === '*') { const e = text.indexOf('*/', i + 2); for (let k = i; k < e; k++) if (text[k] === '\n') line++; i = e + 2; continue; }
    if (c === '"' || c === "'") {
      let j = i + 1; while (j < n && text[j] !== c) { if (text[j] === '\\') j++; j++; }
      tokens.push({ t: 'str', v: text.slice(i + 1, j), line }); i = j + 1; continue;
    }
    if (c === '`') {
      let j = i + 1; let depth = 0;
      while (j < n && !(text[j] === '`' && depth === 0)) {
        if (text[j] === '\\') j++;
        else if (text[j] === '$' && text[j + 1] === '{') { depth++; j++; }
        else if (text[j] === '}' && depth > 0) depth--;
        else if (text[j] === '\n') line++;
        j++;
      }
      tokens.push({ t: 'str', v: '`template`', line }); i = j + 1; continue;
    }
    if (/[A-Za-z_$]/.test(c)) { let j = i; while (j < n && /[\w$]/.test(text[j])) j++; tokens.push({ t: 'id', v: text.slice(i, j), line }); i = j; continue; }
    if (/\d/.test(c) || (c === '.' && /\d/.test(text[i + 1]))) { let j = i; while (j < n && /[\w.]/.test(text[j]) && !(text[j] === '.' && text[j + 1] === '.')) j++; tokens.push({ t: 'num', v: text.slice(i, j), line }); i = j; continue; }
    if (text.startsWith('...', i)) { tokens.push({ t: 'p', v: '...', line }); i += 3; continue; }
    if (text.startsWith('=>', i)) { tokens.push({ t: 'p', v: '=>', line }); i += 2; continue; }
    if (text.startsWith('?.', i) && !/\d/.test(text[i + 2])) { tokens.push({ t: 'p', v: '?.', line }); i += 2; continue; }
    tokens.push({ t: 'p', v: c, line }); i++;
  }
  return tokens;
}
const OPEN = { '{': '}', '[': ']', '(': ')' };
const LITERAL_IDS = new Set(['true', 'false', 'null', 'undefined', 'Infinity', 'NaN']);
const show = (toks) => toks.map((t) => (t.t === 'str' ? JSON.stringify(t.v) : t.v)).join(' ').replace(/\s+([,)\]])/g, '$1').replace(/(\w) ?\. ?(\w)/g, '$1.$2').slice(0, 70);

/** Walks the declaration's value tokens from `start`; returns { sites, end }. A site: { keys: [...], kind, text, line }. */
function walkDecl(tokens, start) {
  const sites = []; let pos = start;
  const skipBalanced = () => { // at an opener
    let depth = 0;
    for (; pos < tokens.length; pos++) {
      const v = tokens[pos].v; const isP = tokens[pos].t === 'p';
      if (isP && OPEN[v]) depth++;
      else if (isP && (v === '}' || v === ']' || v === ')')) { depth--; if (depth === 0) { pos++; return; } }
    }
  };
  const exprEnd = () => { // consume an expression up to a top-level , ; } ] ) ; returns its tokens
    const from = pos; let depth = 0;
    for (; pos < tokens.length; pos++) {
      const tk = tokens[pos];
      if (tk.t === 'p') {
        if (OPEN[tk.v]) depth++;
        else if (tk.v === '}' || tk.v === ']' || tk.v === ')') { if (depth === 0) break; depth--; }
        else if ((tk.v === ',' || tk.v === ';') && depth === 0) break;
      }
    }
    return tokens.slice(from, pos);
  };
  const classify = (toks, keys) => {
    if (!toks.length) return;
    const first = toks[0];
    const arrow = toks.some((t, i) => t.v === '=>' && t.t === 'p') && (first.v === '(' || first.t === 'id');
    if (arrow || first.v === 'function' || (first.v === 'async')) { sites.push({ keys, kind: 'function', text: show(toks), line: first.line }); return; }
    let call = false; let ref = false;
    for (let i = 0; i < toks.length; i++) {
      const t = toks[i];
      if (t.t === 'p' && t.v === '(' && i > 0 && (toks[i - 1].t === 'id' || toks[i - 1].v === ')' || toks[i - 1].v === ']')) call = true;
      if (t.t === 'id' && !LITERAL_IDS.has(t.v) && !(i > 0 && (toks[i - 1].v === '.' || toks[i - 1].v === '?.'))) ref = true;
    }
    if (call) sites.push({ keys, kind: 'call', text: show(toks), line: first.line });
    else if (ref) sites.push({ keys, kind: toks.length <= 3 && toks.every((t) => t.t === 'id' || t.v === '.') ? 'reference' : 'computed', text: show(toks), line: first.line });
  };
  const value = (keys) => {
    const tk = tokens[pos];
    if (tk && tk.t === 'p' && tk.v === '{') { object(keys); const next = tokens[pos]; if (next && next.t === 'p' && next.v !== ',' && next.v !== '}' && next.v !== ']' && next.v !== ';') { /* object followed by an operator */ classifyTail(keys); } return; }
    if (tk && tk.t === 'p' && tk.v === '[') {
      const save = pos; const endProbe = (() => { pos = save; skipBalanced(); return pos; })(); const after = tokens[endProbe];
      pos = save;
      if (after && after.t === 'p' && (after.v === '.' || after.v === '?.' || after.v === '(')) { classify(exprEnd(), keys); return; }
      array(keys); return;
    }
    classify(exprEnd(), keys);
  };
  const classifyTail = (keys) => { const rest = exprEnd(); if (rest.length) sites.push({ keys, kind: 'call', text: `{...} ${show(rest)}`, line: rest[0].line }); };
  const object = (keys) => {
    pos++; // {
    while (pos < tokens.length) {
      const tk = tokens[pos];
      if (tk.t === 'p' && tk.v === '}') { pos++; return; }
      if (tk.t === 'p' && tk.v === ',') { pos++; continue; }
      if (tk.t === 'p' && tk.v === '...') { pos++; const e = exprEnd(); sites.push({ keys, kind: 'spread', text: show(e), line: tk.line }); continue; }
      let name; let computed = false;
      if ((tk.t === 'id' && (tk.v === 'get' || tk.v === 'set') && tokens[pos + 1] && (tokens[pos + 1].t === 'id' || tokens[pos + 1].t === 'str' || tokens[pos + 1].t === 'num') && tokens[pos + 2]?.v === '(')) {
        name = tokens[pos + 1].v; pos += 2; skipBalanced(); skipBalanced(); sites.push({ keys: [...keys, name], kind: `accessor-${tk.v}`, text: tk.v, line: tk.line }); continue;
      }
      if (tk.t === 'p' && tk.v === '[') { const s = pos; skipBalanced(); name = show(tokens.slice(s, pos)); computed = true; }
      else if (tk.t === 'p' && tk.v === '*') { pos++; continue; } else { name = tk.v; pos++; }
      const next = tokens[pos];
      if (next && next.t === 'p' && next.v === ':') { pos++; if (computed) sites.push({ keys: [...keys, name], kind: 'computed-key', text: name, line: tk.line }); value([...keys, name]); }
      else if (next && next.t === 'p' && next.v === '(') { skipBalanced(); if (tokens[pos]?.v === '{') skipBalanced(); sites.push({ keys: [...keys, name], kind: 'function', text: `${name}() method`, line: tk.line }); }
      else sites.push({ keys: [...keys, name], kind: 'reference', text: `${name} (shorthand)`, line: tk.line });
    }
  };
  const array = (keys) => {
    pos++; // [
    while (pos < tokens.length) {
      const tk = tokens[pos];
      if (tk.t === 'p' && tk.v === ']') { pos++; return; }
      if (tk.t === 'p' && tk.v === ',') { pos++; continue; }
      if (tk.t === 'p' && tk.v === '...') { pos++; const e = exprEnd(); sites.push({ keys, kind: 'spread', text: show(e), line: tk.line }); continue; }
      value([...keys, '[]']);
    }
  };
  value([]);
  return { sites, end: pos };
}

// ------------------------------------------------------------------ reads heuristic
const BUILTIN = new Set();
for (const proto of [Array.prototype, Object.prototype, String.prototype, Number.prototype, Function.prototype, Map.prototype, Set.prototype, Float64Array.prototype])
  for (const k of Object.getOwnPropertyNames(proto)) BUILTIN.add(k);
for (const k of ['PI', 'E', 'abs', 'min', 'max', 'sqrt', 'floor', 'ceil', 'round', 'sin', 'cos', 'atan2', 'hypot', 'pow', 'sign', 'fromEntries', 'keys', 'values', 'entries', 'isFinite', 'isInteger', 'EPSILON', 'MAX_VALUE']) BUILTIN.add(k);
const RECORD_PARAMS = new Set(['spec', 'shield', 'design', 'outfit', 'look', 'set']);

function readsOf(file, text, tableNames, knownKeys) {
  const found = new Map(); // key -> [{file,line,expr}]
  const add = (key, line, expr) => { if (knownKeys.has(key) || BUILTIN.has(key) || isIndexKey(key)) return; const l = found.get(key) ?? []; l.push(`${file}:${line} ${expr}`); found.set(key, l); };
  const lines = text.split('\n');
  const bound = new Set(RECORD_PARAMS);
  const tableAlt = [...tableNames].join('|');
  const bindRe = new RegExp(`\\b(?:const|let)\\s+(\\w+)\\s*=\\s*(?:${tableAlt})\\s*(?:\\[|\\.)`, 'g');
  for (const m of text.matchAll(bindRe)) bound.add(m[1]);
  const destructRe = new RegExp(`\\b(?:const|let)\\s*\\{([^}]*)\\}\\s*=\\s*(?:(?:${tableAlt})\\s*[\\[.]|(${[...bound].join('|')})\\b)`, 'g');
  lines.forEach((raw, idx) => {
    const code = raw.replace(/\/\/.*$/, '').replace(/'[^']*'|"[^"]*"/g, (s) => (/^['"]\w+['"]$/.test(s) ? s : '""'));
    const ln = idx + 1;
    for (const m of code.matchAll(new RegExp(`\\b(${tableAlt})\\s*(?:\\[[^\\]]*\\])?\\s*\\??\\.(\\w+)`, 'g'))) add(m[2], ln, m[0].trim());
    for (const m of code.matchAll(new RegExp(`\\b(${[...bound].join('|')})\\s*\\??\\.(\\w+)`, 'g'))) add(m[2], ln, m[0].trim());
    for (const m of code.matchAll(new RegExp(`\\b(${[...bound, ...tableNames].join('|')})\\s*\\??\\.?\\[\\s*'(\\w+)'\\s*\\]`, 'g'))) add(m[2], ln, m[0].trim());
  });
  for (const m of text.matchAll(destructRe)) {
    const ln = text.slice(0, m.index).split('\n').length;
    for (const part of m[1].split(',')) { const key = part.trim().split(/[:=\s]/)[0]; if (/^\w+$/.test(key)) add(key, ln, `{ ${key} } destructured`); }
  }
  return found;
}

// ------------------------------------------------------------------ run
const tables = []; const scalars = []; const privateTables = [];
const allKeyNames = new Set(); const tableNameList = [];
const modules = {};
for (const m of MODULES) modules[m] = await import(pathToFileURL(join(root, m)).href);

for (const m of MODULES) {
  const text = sources.get(m); const lines = text.split('\n');
  const tokens = tokenize(text);
  const exported = Object.keys(modules[m]);
  const located = exported.map((name) => {
    const idx = lines.findIndex((l) => new RegExp(`^export (?:const|let|var|function|class) ${name}\\b`).test(l));
    return { name, line: idx < 0 ? null : idx + 1 };
  });
  located.sort((a, b) => (a.line ?? 1e9) - (b.line ?? 1e9) || (a.name < b.name ? -1 : 1));
  for (const { name, line } of located) {
    const value = modules[m][name];
    if (typeof value === 'function') continue;
    if (value === null || typeof value !== 'object') { scalars.push({ name, file: m, line, type: typeOf(value), value: typeof value === 'number' ? (Object.is(value, -0) ? '-0' : String(value)) : value }); continue; }
    const t = { name, file: m, line };
    Object.assign(t, censusOf(value));
    // source walk
    const flags = []; const siteList = [];
    if (line == null) flags.push('no-declaration-found');
    else {
      let start = tokens.findIndex((tk, i) => tk.line === line && tk.v === name && tokens[i - 1]?.v === 'const' && tokens[i + 1]?.v === '=');
      if (start < 0) flags.push('no-declaration-found');
      else {
        start += 2;
        const first = tokens[start];
        if (!(first.t === 'p' && (first.v === '{' || first.v === '['))) flags.push('declared-by-expression');
        const { sites, end } = walkDecl(tokens, start);
        t.endLine = tokens[Math.min(end, tokens.length) - 1]?.line ?? line;
        const agg = new Map(); const recordLevel = new Map();
        const pathOf = (keys) => keys.map((k, i) => (k === '[]' && i > 0 ? '[]' : `.${k}`)).join('').replace(/^\./, '').replace(/\.\[\]/g, '[]');
        for (const s of sites) {
          let keys = s.keys; let rec = null;
          if (t.mode === 'records' || t.mode === 'array-of-records') { rec = keys[0] === '[]' ? '[]' : keys[0]; keys = keys.slice(1); if (t.mode === 'array-of-records') rec = null; }
          if (t.mode === 'records' && rec != null && keys.length === 0) { // the record itself
            const r = recordLevel.get(rec) ?? new Set(); r.add(s.kind); recordLevel.set(rec, r); continue;
          }
          if (t.mode === 'records' && rec != null && ['spread', 'call', 'computed'].includes(s.kind) && keys.length === 0) continue;
          const id = `${s.kind}\t${pathOf(keys)}`;
          const a = agg.get(id) ?? { path: pathOf(keys) || '(record)', kind: s.kind, count: 0, example: `${rec ? rec + ': ' : ''}${s.text}`, line: s.line };
          a.count++; agg.set(id, a);
        }
        for (const a of agg.values()) siteList.push(a);
        t.recordLevelSites = [...recordLevel.entries()].map(([record, kinds]) => ({ record, kinds: [...kinds].sort() }));
        // a record built at its top by spread/call (the value itself): tokens at keys=[rec]: classify() pushes with keys=[rec]
        const built = sites.filter((s) => (t.mode === 'records' ? s.keys.length === 1 : t.mode === 'single' ? s.keys.length === 0 : false) && ['spread', 'call', 'computed', 'reference'].includes(s.kind));
        void built;
      }
    }
    t.sites = siteList;
    // records built by a spread/call at their own top level
    const own = new Map();
    if (t.mode === 'records') {
      let st = tokens.findIndex((tk, i) => tk.line === line && tk.v === name && tokens[i - 1]?.v === 'const');
      if (st >= 0) {
        const { sites } = walkDecl(tokens, st + 2);
        for (const s of sites) if (s.keys.length === 1 && s.kind !== 'function') { const k = own.get(s.keys[0]) ?? new Set(); k.add(s.kind); own.set(s.keys[0], k); }
        for (const s of sites) if (s.keys.length === 2 && s.kind === 'spread') { const k = own.get(s.keys[0]) ?? new Set(); k.add('spread'); own.set(s.keys[0], k); }
      }
    }
    t.recordsBuiltByExpression = [...own.entries()].map(([record, kinds]) => ({ record, kinds: [...kinds].sort() }));
    t.functionKeys = t.paths.filter((p) => p.types.includes('function')).map((p) => p.path);
    t.getterKeys = t.paths.filter((p) => p.getter).map((p) => p.path);
    t.optionalKeys = t.paths.filter((p) => !p.required).length;
    if (t.functionKeys.length) flags.push('function-valued-keys');
    if (t.getterKeys.length) flags.push('getters');
    if (siteList.some((s) => s.kind === 'spread')) flags.push('spread');
    if (siteList.some((s) => s.kind === 'call')) flags.push('call');
    if (siteList.some((s) => s.kind === 'computed' || s.kind === 'reference')) flags.push('computed-or-reference');
    if (t.recordsBuiltByExpression.length) flags.push('records-built-by-expression');
    if (t.paths.some((p) => p.types.some((x) => ['-0', 'NaN', 'Infinity', '-Infinity'].includes(x)))) flags.push('non-finite-or-negative-zero');
    if (t.paths.some((p) => p.types.includes('undefined'))) flags.push('undefined-values');
    if (t.paths.some((p) => p.types.length > 1 && !(p.types.length === 2 && p.types.includes('null') ))) flags.push('mixed-types');
    if (t.recordNamesIndexLike) flags.push('record-names-index-like');
    if (t.paths.some((p) => p.types.some((x) => /^(Set|Map|instance:|Float|Int|Uint)/.test(x)))) flags.push('non-json-values');
    t.flags = flags;
    for (const p of t.paths) for (const seg of p.path.split(/[.\[\]]+/)) if (seg) allKeyNames.add(seg);
    if (t.mode === 'records') for (const [k] of recordsOf(value).records) allKeyNames.add(k);
    tables.push(t); tableNameList.push(name);
  }
  // unexported top-level const tables
  lines.forEach((l, i) => { const mm = /^const ([A-Za-z_]\w*) = (?:\{|\[)/.exec(l); if (mm && !exported.includes(mm[1])) privateTables.push({ name: mm[1], file: m, line: i + 1 }); });
}

// reads heuristic (after every table's keys are known)
const reads = new Map();
for (const m of MODULES) for (const [k, locs] of readsOf(m, sources.get(m), tableNameList, allKeyNames)) { const l = reads.get(k) ?? []; l.push(...locs); reads.set(k, l); }
const readsNotInTables = [...reads.entries()].sort((a, b) => (a[0] < b[0] ? -1 : 1)).map(([key, locs]) => ({ key, reads: locs.length, first: locs.slice(0, 3) }));

const out = {
  version: 1,
  tool: 'unity/Tools~/census-tables.mjs',
  sourceModules: MODULES,
  notes: [
    'paths: a key path from the record; "[]" is an array element; "(element)" is a scalar array element. records = how many records have the path (once per record).',
    'sites, recordLevelSites, recordsBuiltByExpression: read from the declaration TEXT (tokenizer walk, best effort).',
    'readsNotInTables: HEURISTIC (regex on .key / [\'key\'] on table names, variables bound from tables, and params named spec/shield/design/outfit/look/set); expect false positives.',
  ],
  tables,
  scalars,
  privateTables,
  readsNotInTables,
};
mkdirSync(outDir, { recursive: true });
writeFileSync(join(outDir, 'tables.json'), `${JSON.stringify(out, null, 2)}\n`, 'utf8');

const summary = tables.map((t) => `${t.name} (${t.file}:${t.line}) mode=${t.mode} records=${t.recordCount} keys=${t.paths.length} optional=${t.optionalKeys} functionKeys=${t.functionKeys.length} getters=${t.getterKeys.length} builtByExpr=${t.recordsBuiltByExpression.length} flags=[${t.flags.join(',')}]`);
summary.push(`-- ${tables.length} tables; ${scalars.length} scalars skipped; ${privateTables.length} unexported top-level tables listed in tables.json; ${readsNotInTables.length} keys read but in no table (heuristic)`);
writeFileSync(join(outDir, 'summary.txt'), `${summary.join('\n')}\n`, 'utf8');
console.log(`${tables.length} tables -> ${join(outDir, 'tables.json')}`);
