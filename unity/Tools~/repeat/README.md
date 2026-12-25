# Hacs.Repeat: is the second battle the first one?

State kept from one battle into the next (a static field, a pool, a cache in the host's kept data) shows as a battle that is fought differently
the second time in a process than the first time in a fresh one. This tool fights the same plan both ways and compares.

It starts battles as the player does (Viewer/Frames/CSharpSim.cs, Viewer/Live/LiveWatch.cs):

- `LiveHostData` is made once and kept for the process (CSharpSim.Data is static);
- each visit to a battle is a new `LiveHost`, and before its first start a throwaway bout of that start is fought on the kept data (`LiveHost.WarmUp`, 120 steps);
- "Fight again" is a new start packet to the same host; back to the menu is a stop and the host dropped;
- ticks are the worker's: 6 steps each, clock-free (the clock reads 0, so the budget never cuts a tick and no pace level is picked).

Only the plain C# simulation and its packets are covered: nothing of the viewer (meshes, materials, pools of Unity objects), no story stage
(`LiveHostData.Stage` is the story module's, not in this project), no real clock (pace levels, the 45 ms budget), one thread.

## Modes

```
plan  [--count N] [--seed S] [--max-steps M] [--small]      the plan, a JSON line a battle (its `entry` is the menu's game entry)
one   --battle I [--runs K]                                 a fresh process: battle I, K times on one host, no warm-up
chain                                                       one process: every battle twice, in order, with the warm-ups
seq   --battles 3,3,7 [--warmup on|off] [--fine A:B]        any sequence; the same index again at once is "Fight again" on the same host
all   --out DIR [--count N] [--seed S] [--max-steps M] [--jobs J] [--small] [--locate N]
```

Each of `one`, `chain`, `seq` takes `--plan FILE` (a plan written before; else it is drawn again from `--count`, `--seed`, `--max-steps`,
`--small`) and `--out FILE` (a trace line a run; else to standard output).

`all` writes `DIR/plan.jsonl`, runs `chain` and each battle's fresh run (`seq --battles I --warmup off`) as child processes, `--jobs` at a time
(default 2), and compares the chain's first run of a battle (after other battles on other grounds) and its second (Fight again) with the fresh
process's. `DIR/report.txt` and `report.json`; exit code 1 on any difference, error or missing run. For the first `--locate` differences (6) it
looks closer by short sequences in new processes: whether the warm-up alone makes the difference, whether the battle twice (or the battle before
twice, then it) makes it again, and then the first tick and the men whose points differ. A chain whose process died is taken up after the battle
it died in, and the report says so.

## What is compared

Every 60 steps and at the end: `WorldHash.Of(world)` (every man's points and last points, his state, the events' count, the steps, the
generator's state) and a hash over every packet the host sent for the bout (kind, length, bytes: what the viewer is given), with the frames'
alone beside it (ready's first four bytes left out: the host's count of its bouts, 2 for a Fight again by design); the hash of the bout's
recording (the packet the host sends as the next start or the stop ends the bout); then the steps, the verdict (`LiveHost.Ended`), the men, and each error packet or exception with its stack.

## What is pinned

- the seed: a bout's seed is its plan line's, the same for every run of it (the player's Fight again takes seed + 1 on purpose);
- the clock: 0 (as a proof's clock-free run);
- the camera: one fixed view with every tick (a watched battle's detail tiers hang on it);
- the played man's hands: a stream drawn from the battle's seed (stick, move keys, the order keys, orders drawn on the ground, fire, the last charge), the same for every run;
- a run ends 120 steps after the verdict, or at `--max-steps` (7200; 3600 for 120 men a side and more).

`HACS_REPEAT_PERTURB=k` moves one point of one man by 1e-9 m at step 120 of the sequence's k-th bout: the tool's own proof that a difference is seen.

## The long run

```
dotnet build -c Release unity/Tools~/repeat
unity/Tools~/repeat/bin/Release/net10.0/Hacs.Repeat.exe all --out repeat-out --count 60 --seed 1225 --jobs 2
```

The default plan (60, seed 1225): 22 battle cards, 30 custom battles over all 23 grounds (9 with a weather; 6 to 500 men, three of about 500),
versus, sandbox, the battle tutorial and the bench, foot and mounted; 40 of the 60 with a played man. Measured here: 126 men 5.4 ms a step
(.NET 10, one thread). Expect 1.5 to 3 hours with `--jobs 2` on a laptop-class PC and under 2 GB a process (two at a time). Small proof:
`all --out D --small --count 4 --max-steps 1200` (half a minute), and the same with `HACS_REPEAT_PERTURB=1` set, which must report battle 0's
second run as different at step 126, man 0.
