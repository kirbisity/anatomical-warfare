// Module load hooks for v8ieee-fights.mjs: as Node loads a module of src/ or tools/, every `a ** b` in its text becomes `__hacsPow(a, b)` (a
// function that logs its arguments and returns `a ** b`), in memory: nothing is written to src/. The other Math functions are logged by
// replacing them on the global Math (v8ieee-fights.mjs); `**` is an operator, so it is rewritten here. The rewrite tokenises the module
// (comments, strings, templates, regular expressions), takes the operands of each `**` from the grammar (left: an update expression, a
// member or call chain, a literal or a parenthesised group; right: unary operators and the same), innermost last, and refuses anything else
// loudly (`new` before a left operand, `**=`, a template with substitutions as an operand). A call evaluates its arguments in the order the
// operator does, and `__hacsPow` computes `a ** b` itself, so the run is the source's: v8ieee-fights.mjs --inert proves it by world hash.

const KEYWORDS = new Set(['return', 'typeof', 'case', 'do', 'else', 'in', 'of', 'new', 'delete', 'void', 'throw', 'instanceof', 'yield', 'await', 'if', 'while', 'for',
  'switch', 'catch', 'with', 'const', 'let', 'var', 'function', 'class', 'export', 'import', 'default', 'extends', 'break', 'continue', 'try', 'finally']);
const PUNCT = ['>>>=', '...', '===', '!==', '**=', '<<=', '>>=', '>>>', '&&=', '||=', '??=', '=>', '==', '!=', '<=', '>=', '&&', '||', '??', '?.', '++', '--', '+=', '-=',
  '*=', '/=', '%=', '&=', '|=', '^=', '<<', '>>', '**'];
const NUMBER = /(?:0[xXoObB][0-9a-fA-F_]+n?|(?:\d[\d_]*\.?[\d_]*|\.\d[\d_]*)(?:[eE][+-]?\d[\d_]*)?n?)/y;
const NAME = /[A-Za-z_$#\u0080-￿][\w$\u0080-￿]*/y;

/** Tokens { type: name|num|str|tmpl|regex|punct, start, end, text }; a template is split at its `${` and `}` (type tmpl). */
export function tokenize(src) {
  const tokens = [];
  const braces = []; // 'brace' | 'tmpl'
  let i = 0;
  const push = (type, start, end) => tokens.push({ type, start, end, text: src.slice(start, end) });
  const template = (start) => { // from just after ` or }: to the closing ` (whole) or ${ (open)
    let j = start;
    while (j < src.length) {
      const c = src[j];
      if (c === '\\') { j += 2; continue; }
      if (c === '`') return { end: j + 1, open: false };
      if (c === '$' && src[j + 1] === '{') return { end: j + 2, open: true };
      j += 1;
    }
    throw new Error('unterminated template');
  };
  while (i < src.length) {
    const c = src[i];
    if (c === ' ' || c === '\t' || c === '\n' || c === '\r' || c === '﻿' || c === ' ') { i += 1; continue; }
    if (c === '/' && src[i + 1] === '/') { const e = src.indexOf('\n', i); i = e < 0 ? src.length : e; continue; }
    if (c === '/' && src[i + 1] === '*') { const e = src.indexOf('*/', i + 2); if (e < 0) throw new Error('unterminated comment'); i = e + 2; continue; }
    if (c === '"' || c === "'") {
      let j = i + 1;
      while (src[j] !== c) { if (src[j] === '\\') j += 1; if (j >= src.length || src[j] === '\n') throw new Error('unterminated string'); j += 1; }
      push('str', i, j + 1); i = j + 1; continue;
    }
    if (c === '`') { const t = template(i + 1); push('tmpl', i, t.end); if (t.open) braces.push('tmpl'); i = t.end; continue; }
    if (c === '}' && braces.length && braces[braces.length - 1] === 'tmpl') { braces.pop(); const t = template(i + 1); push('tmpl', i, t.end); if (t.open) braces.push('tmpl'); i = t.end; continue; }
    if (/[0-9]/.test(c) || (c === '.' && /[0-9]/.test(src[i + 1]))) { NUMBER.lastIndex = i; const m = NUMBER.exec(src); push('num', i, i + m[0].length); i += m[0].length; continue; }
    NAME.lastIndex = i;
    const name = NAME.exec(src);
    if (name) { push('name', i, i + name[0].length); i += name[0].length; continue; }
    if (c === '/') {
      const prev = tokens[tokens.length - 1];
      const regexHere = !prev || (prev.type === 'punct' && ![')', ']', '}', '++', '--'].includes(prev.text)) || (prev.type === 'name' && KEYWORDS.has(prev.text))
        || (prev.type === 'tmpl' && prev.text.endsWith('${'));
      if (regexHere) {
        let j = i + 1;
        let inClass = false;
        while (j < src.length) {
          const d = src[j];
          if (d === '\\') { j += 2; continue; }
          if (d === '\n') throw new Error(`unterminated regex at ${i}`);
          if (d === '[') inClass = true;
          else if (d === ']') inClass = false;
          else if (d === '/' && !inClass) break;
          j += 1;
        }
        j += 1;
        while (/[a-z]/.test(src[j] ?? '')) j += 1;
        push('regex', i, j); i = j; continue;
      }
    }
    let p = PUNCT.find((q) => src.startsWith(q, i));
    if (p === '?.' && /[0-9]/.test(src[i + 2] ?? '')) p = undefined; // a ? .5 : b
    const text = p ?? c;
    if (text === '{') braces.push('brace');
    if (text === '}') braces.pop();
    push('punct', i, i + text.length); i += text.length;
  }
  return tokens;
}

function matches(tokens) {
  const match = new Int32Array(tokens.length).fill(-1);
  const stack = [];
  for (let i = 0; i < tokens.length; i += 1) {
    const t = tokens[i];
    if (t.type !== 'punct') continue;
    if (t.text === '(' || t.text === '[' || t.text === '{') stack.push(i);
    else if (t.text === ')' || t.text === ']' || t.text === '}') { const o = stack.pop(); match[o] = i; match[i] = o; }
  }
  return match;
}

const closer = (t) => t.type === 'punct' && (t.text === ')' || t.text === ']');
const atom = (t) => (t.type === 'name' && (!KEYWORDS.has(t.text) || t.text === 'this' || t.text === 'super')) || t.type === 'num' || t.type === 'str' || t.type === 'regex'
  || (t.type === 'tmpl' && t.text.startsWith('`') && t.text.endsWith('`') && t.text.length > 1 && !t.text.endsWith('${'));

/** The token index where the left operand of the `**` at `op` starts. */
function leftStart(tokens, match, op, where) {
  let j = op - 1;
  let start = -1;
  for (;;) {
    const t = tokens[j];
    if (t.type === 'punct' && (t.text === '++' || t.text === '--') && start < 0) { j -= 1; continue; } // postfix
    if (closer(t)) {
      const open = match[j];
      start = open;
      const p = tokens[open - 1];
      if (p && ((p.type === 'name' && !KEYWORDS.has(p.text)) || closer(p))) { j = open - 1; continue; } // a call or an index: its callee or object next
      if (p && p.type === 'punct' && p.text === '?.') { j = open - 2; continue; }
      break;
    }
    if (atom(t)) {
      start = j;
      const p = tokens[j - 1];
      if (p && p.type === 'punct' && (p.text === '.' || p.text === '?.')) { j -= 2; continue; }
      break;
    }
    throw new Error(`${where}: the left operand of ** at ${tokens[op].start} ends in ${t.type} "${t.text}"`);
  }
  const before = tokens[start - 1];
  if (before && before.type === 'name' && before.text === 'new') throw new Error(`${where}: new before the left operand of ** at ${tokens[op].start}`);
  if (before && before.type === 'punct' && (before.text === '++' || before.text === '--')) return start - 1; // prefix update
  return start;
}

/** The token index where the right operand of the `**` at `op` ends. */
function rightEnd(tokens, match, op, where) {
  let k = op + 1;
  while (tokens[k].type === 'punct' && ['-', '+', '!', '~', '++', '--'].includes(tokens[k].text)) k += 1;
  while (tokens[k].type === 'name' && ['typeof', 'void', 'delete', 'await'].includes(tokens[k].text)) k += 1;
  const t = tokens[k];
  if (t.type === 'punct' && (t.text === '(' || t.text === '[' || t.text === '{')) k = match[k];
  else if (!atom(t)) throw new Error(`${where}: the right operand of ** at ${tokens[op].start} starts with ${t.type} "${t.text}"`);
  for (;;) {
    const n = tokens[k + 1];
    if (!n || n.type !== 'punct') break;
    if ((n.text === '.' || n.text === '?.') && tokens[k + 2]?.type === 'name') { k += 2; continue; }
    if (n.text === '?.' && tokens[k + 2]?.type === 'punct' && (tokens[k + 2].text === '(' || tokens[k + 2].text === '[')) { k = match[k + 2]; continue; }
    if (n.text === '(' || n.text === '[') { k = match[k + 1]; continue; }
    if (n.text === '++' || n.text === '--') { k += 1; break; }
    break;
  }
  return k;
}

/**
 * The module's text with every `a ** b` made `__hacsPow(a, b)`, and how many. Each pass tokenises once and rewrites, from the last `**` back,
 * every one whose operands end before the text already rewritten in that pass (so its offsets still hold); a `**` inside another's operand
 * waits for the next pass.
 */
export function rewritePow(src, where = 'module') {
  let text = src;
  let count = 0;
  for (;;) {
    const tokens = tokenize(text);
    if (tokens.some((t) => t.type === 'punct' && t.text === '**=')) throw new Error(`${where}: **= is not rewritten`);
    const match = matches(tokens);
    let limit = Infinity;
    let done = 0;
    for (let op = tokens.length - 1; op >= 0; op -= 1) {
      if (tokens[op].type !== 'punct' || tokens[op].text !== '**') continue;
      const right = tokens[rightEnd(tokens, match, op, where)];
      if (right.end > limit) continue;
      const left = tokens[leftStart(tokens, match, op, where)];
      text = `${text.slice(0, left.start)}__hacsPow(${text.slice(left.start, tokens[op].start)}, ${text.slice(tokens[op].end, right.end)})${text.slice(right.end)}`;
      limit = left.start;
      done += 1;
    }
    if (!done) break;
    count += done;
  }
  return { text: count ? `const __hacsPow = globalThis.__hacsPow;\n${text}` : text, count };
}

let rewritten = null;
let roots = [];
export function initialize(data) {
  roots = data.roots;
  rewritten = data.port; // a MessagePort: each module's count goes back to the main thread
}

export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (!roots.some((r) => url.startsWith(r)) || !url.endsWith('.js')) return result;
  const source = typeof result.source === 'string' ? result.source : Buffer.from(result.source).toString('utf8');
  const { text, count } = rewritePow(source, url);
  if (rewritten) rewritten.postMessage({ url, count });
  return { ...result, source: text, shortCircuit: true };
}
