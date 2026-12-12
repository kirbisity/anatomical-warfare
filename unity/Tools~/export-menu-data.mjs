// Exports the menu's data from the HACS source modules to unity/Assets/Hacs/Menu/Data/ (Node 22).
// Run from anywhere: node unity/Tools~/export-menu-data.mjs
// Every value is read from the live source modules (nothing hand-copied); the output is stable (source key order,
// 2-space indent, LF, trailing newline), so a re-run on the same source is byte-identical.
// No browser globals are stubbed: every module imported here loads in plain Node (the source guards its own).

import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const root = join(here, '..', '..');
const out = join(root, 'unity', 'Assets', 'Hacs', 'Menu', 'Data');
const load = (path) => import(pathToFileURL(join(root, path)).href);

const { UI } = await load('src/i18n/ui.js');
const { NAMES_ZH } = await load('src/i18n/names.js');
const { BATTLE_BRANCHES, OTHER_BRANCH } = await load('src/battlebranches.js');
const { SCENARIOS } = await load('src/scenarios.js');
const { LAST_GATE } = await load('src/lastgate.js');
const { CUSTOM_BATTLE } = await load('src/custombattle.js');
const { EMBLEM_INDEX } = await load('src/emblems-data.js');
const { emblemSpec } = await load('src/emblems.js');
const { UI_ICON_NAMES, uiIconMarkup } = await load('src/uiicons.js');

const write = (name, data) => {
  mkdirSync(out, { recursive: true });
  writeFileSync(join(out, name), `${JSON.stringify(data, null, 2)}\n`, { encoding: 'utf8' });
};

// ---- ui-strings.json: key -> { en, zh } (UI = the merged tables, a later table over an earlier one, as the game reads it)
const uiStrings = {};
for (const [key, entry] of Object.entries(UI)) uiStrings[key] = { en: entry.en ?? '', zh: entry.zh ?? '' };
write('ui-strings.json', uiStrings);

// ---- names.json: English -> zh (NAMES_ZH)
write('names.json', { ...NAMES_ZH });

// ---- catalog.json: the battles as the menu reads them, the wars as battleBranches() needs them
const text = (value, what) => {
  if (typeof value !== 'string') throw new Error(`${what} is not a plain string: ${JSON.stringify(value)}`);
  return value;
};
const battles = {};
for (const [key, scenario] of Object.entries(SCENARIOS)) {
  // blurb and roster: the words of a battle's card tooltip and its info popup (menu.js branchScreen); { en, zh } as the page's pick() reads them
  const both = (value, what) => ({ en: value ? text(value.en, `${key}.${what}.en`) : '', zh: typeof value?.zh === 'string' ? value.zh : '' });
  battles[key] = { title: text(scenario.title, `${key}.title`), place: text(scenario.place, `${key}.place`), blurb: both(scenario.blurb, 'blurb'), roster: both(scenario.roster, 'roster'), hasCast: typeof scenario.cast === 'function' };
}
const war = (branch) => {
  const entry = {
    key: branch.key,
    title: { ...branch.title },
    years: branch.years ? { ...branch.years } : null,
    blurb: { ...branch.blurb },
    battles: [...branch.battles],
    emblems: [...branch.emblems],
  };
  if (branch.poster) entry.poster = branch.poster;
  return entry;
};
write('catalog.json', {
  lastGateTitle: LAST_GATE.title,
  custom: { key: CUSTOM_BATTLE.key, title: text(CUSTOM_BATTLE.title, 'custom title') },
  battles,
  wars: BATTLE_BRANCHES.map(war),
  other: war(OTHER_BRANCH),
});

// ---- emblems.json: the emblem sheet's layout (emblems-data.js; the picture is Emblems/emblems.png, from convert-posters.ps1) and,
// for each emblem key a war names, its cell in the sheet (null: the source draws a plain shield there, which the menu does not port).
const emblems = {};
for (const branch of [...BATTLE_BRANCHES, OTHER_BRANCH]) {
  for (const key of branch.emblems) {
    const spec = emblemSpec(key);
    if (!spec) throw new Error(`war ${branch.key}: emblem ${key} has no spec`);
    emblems[key] = { cell: spec.cell !== null && EMBLEM_INDEX.keys.includes(spec.cell) ? spec.cell : null, colour: spec.colour };
  }
}
write('emblems.json', {
  sheet: { file: EMBLEM_INDEX.file.replace(/\.webp$/, '.png'), cell: EMBLEM_INDEX.cell, columns: EMBLEM_INDEX.columns, width: EMBLEM_INDEX.width, height: EMBLEM_INDEX.height, keys: EMBLEM_INDEX.keys },
  emblems,
});

// ---- icons.json: icon name -> SVG path d (shapes other than paths become paths), plus the book's emblem
const num = (value) => Number(Number(value).toFixed(4));
const attrsOf = (tag) => Object.fromEntries([...tag.matchAll(/([\w-]+)=(?:"([^"]*)"|'([^']*)')/g)].map((m) => [m[1], m[2] ?? m[3]]));
const ellipse = (cx, cy, rx, ry) => `M${num(cx - rx)} ${num(cy)}A${num(rx)} ${num(ry)} 0 1 0 ${num(cx + rx)} ${num(cy)}A${num(rx)} ${num(ry)} 0 1 0 ${num(cx - rx)} ${num(cy)}Z`;
function rect(a) {
  const [x, y, w, h] = [+a.x, +a.y, +a.width, +a.height];
  const r = +(a.rx ?? 0);
  if (!r) return `M${num(x)} ${num(y)}H${num(x + w)}V${num(y + h)}H${num(x)}Z`;
  const arc = (dx, dy) => `A${num(r)} ${num(r)} 0 0 1 ${num(dx)} ${num(dy)}`;
  return `M${num(x + r)} ${num(y)}H${num(x + w - r)}${arc(x + w, y + r)}V${num(y + h - r)}${arc(x + w - r, y + h)}H${num(x + r)}${arc(x, y + h - r)}V${num(y + r)}${arc(x + r, y)}Z`;
}
/** The shapes of an SVG fragment as { d, strokeWidth?, opacity? } (path, circle, ellipse, rect). */
function shapes(markup) {
  const found = [];
  for (const [, tag, rest] of markup.matchAll(/<(path|circle|ellipse|rect)\b([^>]*?)\/?>/g)) {
    const a = attrsOf(rest);
    const d = tag === 'path' ? a.d
      : tag === 'circle' ? ellipse(+a.cx, +a.cy, +a.r, +a.r)
        : tag === 'ellipse' ? ellipse(+a.cx, +a.cy, +a.rx, +a.ry)
          : rect(a);
    const shape = { d };
    if (a['stroke-width']) shape.strokeWidth = +a['stroke-width'];
    if (a.opacity) shape.opacity = +a.opacity;
    found.push(shape);
  }
  return found;
}

const icons = {};
const strokeWidths = {};
for (const name of UI_ICON_NAMES) {
  const list = shapes(uiIconMarkup(name));
  icons[name] = list.map((shape) => shape.d).join(' ');
  const widths = new Set(list.map((shape) => shape.strokeWidth).filter((w) => w !== undefined));
  if (list.some((shape) => shape.strokeWidth === undefined) && widths.size) throw new Error(`icon ${name} mixes stroke widths`);
  if (widths.size > 1) throw new Error(`icon ${name} has several stroke widths`);
  if (widths.size) strokeWidths[name] = [...widths][0];
}

// The emblem: the inline SVG data URI of --device in boxer.css.
const css = readFileSync(join(root, 'boxer.css'), 'utf8');
const device = css.match(/^\s*--device:\s*url\("data:image\/svg\+xml,([^"]+)"\)/m);
if (!device) throw new Error('boxer.css: --device is not an inline SVG data URI');
const svg = decodeURIComponent(device[1]);
const svgAttrs = attrsOf(svg.match(/<svg\b([^>]*)>/)[1]);
const emblem = {
  viewBox: svgAttrs.viewBox,
  stroke: svgAttrs.stroke,
  strokeWidth: +svgAttrs['stroke-width'],
  linecap: svgAttrs['stroke-linecap'],
  shapes: shapes(svg),
};

// The attributes every icon shares: the <svg> tag uiIconMarkup() wraps them in.
const iconSvg = attrsOf(uiIconMarkup(UI_ICON_NAMES[0]).match(/<svg\b([^>]*)>/)[1]);
const style = {
  viewBox: iconSvg.viewBox,
  fill: iconSvg.fill,
  stroke: iconSvg.stroke,
  strokeWidth: +iconSvg['stroke-width'],
  linecap: iconSvg['stroke-linecap'],
  linejoin: iconSvg['stroke-linejoin'],
};

write('icons.json', { style, icons, strokeWidths, emblem });
console.log(`exported ${Object.keys(uiStrings).length} strings, ${Object.keys(NAMES_ZH).length} names, ${Object.keys(battles).length} battles, ${BATTLE_BRANCHES.length} wars, ${UI_ICON_NAMES.length} icons to ${out}`);
