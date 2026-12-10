// A process and every process under it, watched while it runs (slice B4: the built player plays from the C# sim, with no node.exe under it).
// Node 22, Windows.
//
//   node unity/Tools~/live/proctree.mjs [--out FILE] [--limit S] -- EXE [ARGS...]
//
// Starts EXE with ARGS and, every half second until it exits (or --limit seconds, 900 by default, then it is killed with its tree), reads the
// machine's processes (one PowerShell kept open: Get-CimInstance Win32_Process, each process' id, parent's id and name) and walks down from
// EXE's id: its children, theirs, and so on. Every process seen under it is listed once (id, name, parent, the second it was first seen), and
// the last line says whether any was node.exe. Exit 0 when none was and EXE exited by itself, 1 when a node.exe appeared under it, 2 when EXE
// had to be killed. (The tree is EXE's descendants: this tool, its parent, is node itself and is not in it.)

import { spawn, spawnSync } from 'node:child_process';
import { writeFileSync } from 'node:fs';
import { basename } from 'node:path';

const argv = process.argv.slice(2);
const dash = argv.indexOf('--');
if (dash < 0 || dash + 1 >= argv.length) {
  console.error('usage: node unity/Tools~/live/proctree.mjs [--out FILE] [--limit S] -- EXE [ARGS...]');
  process.exit(3);
}
const own = argv.slice(0, dash);
const option = (name, or) => (own.includes(name) ? own[own.indexOf(name) + 1] : or);
const out = option('--out', null);
const limit = Number(option('--limit', '900'));
const [exe, ...args] = argv.slice(dash + 1);

const lines = [];
const say = (line) => { lines.push(line); console.log(line); };

// (one PowerShell for the whole watch: a table of the processes, then '--', every half second)
const watcher = spawn('powershell.exe', ['-NoProfile', '-NonInteractive', '-Command',
  'while ($true) { Get-CimInstance Win32_Process -Property ProcessId,ParentProcessId,Name | ForEach-Object { "$($_.ProcessId) $($_.ParentProcessId) $($_.Name)" }; "--"; Start-Sleep -Milliseconds 500 }'],
{ stdio: ['ignore', 'pipe', 'inherit'] });
const began = Date.now();
const child = spawn(exe, args, { stdio: 'ignore' });
const root = child.pid;
say(`proctree: started ${basename(exe)} as process ${root}: ${[exe, ...args].join(' ')}`);
const seen = new Map();
let polls = 0;
let table = [];
let pending = '';
watcher.stdout.setEncoding('utf8');
watcher.stdout.on('data', (chunk) => {
  pending += chunk;
  let at;
  while ((at = pending.indexOf('\n')) >= 0) {
    const line = pending.slice(0, at).trim();
    pending = pending.slice(at + 1);
    if (line !== '--') {
      const [pid, parent, ...name] = line.split(' ');
      if (pid) table.push({ pid: Number(pid), parent: Number(parent), name: name.join(' ') });
      continue;
    }
    polls += 1;
    const under = new Set([root]);
    // (down from the root: a process whose parent is in the tree is in it; the table is walked until it grows no more)
    for (let grew = true; grew;) {
      grew = false;
      for (const p of table) if (!under.has(p.pid) && under.has(p.parent) && p.pid !== p.parent) { under.add(p.pid); grew = true; }
    }
    for (const p of table) {
      if (p.pid === root || !under.has(p.pid) || seen.has(p.pid)) continue;
      const entry = { ...p, at: (Date.now() - began) / 1000 };
      seen.set(p.pid, entry);
      say(`proctree: under ${root}: process ${p.pid} ${p.name} (parent ${p.parent}), first seen at ${entry.at.toFixed(1)} s`);
    }
    table = [];
  }
});

let killed = false;
const timer = setTimeout(() => {
  killed = true;
  say(`proctree: ${basename(exe)} still running after ${limit} s: killed with its tree`);
  spawnSync('taskkill', ['/PID', String(root), '/T', '/F'], { stdio: 'ignore' });
}, limit * 1000);

child.on('exit', (code) => {
  clearTimeout(timer);
  // (one more poll's time, so a process made in its last half second is seen; the watcher then closed)
  setTimeout(() => {
    watcher.kill();
    const nodes = [...seen.values()].filter((p) => p.name.toLowerCase() === 'node.exe');
    say(`proctree: ${basename(exe)} (${root}) exited with ${code} after ${((Date.now() - began) / 1000).toFixed(1)} s; ${polls} looks at the machine's processes; `
      + `${seen.size} processes seen under it${seen.size ? ` (${[...new Set([...seen.values()].map((p) => p.name))].join(', ')})` : ''}`);
    say(nodes.length ? `proctree: NODE.EXE UNDER IT: ${nodes.map((p) => `${p.pid} at ${p.at.toFixed(1)} s`).join(', ')}` : 'proctree: no node.exe under it');
    if (out) writeFileSync(out, `${lines.join('\n')}\n`);
    process.exit(nodes.length ? 1 : killed ? 2 : 0);
  }, 1200);
});
