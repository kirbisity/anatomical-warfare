// Copies the simulation's data tables (data/*.json, written by tools/exportdata.js) to unity/Assets/Hacs/Sim/Data/ (Node 22).
// Run from anywhere: node unity/Tools~/export-sim-data.mjs
// The only transform is line endings: CRLF (a Windows checkout of data/) becomes LF, so the copy is the repository's bytes on
// every machine and a re-run is byte-identical. Files in Sim/Data that data/ no longer has are removed.

import { mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const source = join(root, 'data');
const out = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Data');
const jsonFiles = (dir) => readdirSync(dir).filter((name) => name.endsWith('.json'));

mkdirSync(out, { recursive: true });
const names = jsonFiles(source);
for (const name of names) writeFileSync(join(out, name), readFileSync(join(source, name), 'utf8').replace(/\r\n/g, '\n'), { encoding: 'utf8' });
for (const name of jsonFiles(out)) if (!names.includes(name)) rmSync(join(out, name));
console.log(`${names.length} files -> ${out}`);
