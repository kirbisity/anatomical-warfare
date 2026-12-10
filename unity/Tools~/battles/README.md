# Battles from the C# simulation (slice G10)

One path from the C# simulation to the battle viewer, for any fight the C# can start:

```
a start (BattleStart: make the world, step it, judge it)
  -> Viewer/Replays/BattleRecorder.cs: the world stepped, judged after each step as the page judges, each step a frame
     through the frame producer (Core/Game/Frames, LiveEncoder), written as HRPL v12 (the file replay.mjs writes)
  -> <battle>/cs.bytes + cs.json
  -> the viewer plays it (RecordedJsFrames), as it plays a JS-recorded replay
```

The record is the file the viewer already plays: header, frames and trailer as `unity/Tools~/hrpl.mjs` writes them. Unjudged and at
replay.mjs's length, the C#'s record of a replay fight is the JS's replay byte for byte (inflated): sarhu60 (1200 steps) and mounted
(900) from their recorded createWorld call, duel-sengoku (900) from the C#'s own createSim (the EditMode test
`Viewer/Tests/CSharpBattleTests.cs`). Judged, a battle runs to its own verdict (PARITY D47: the C# run's own, not step for step the JS's)
and `--tail` seconds on.

## The starts

| Start | How the world is made | How it is stepped |
|---|---|---|
| `--world0 DIR` | the fight's createWorld call recorded by the JS (probe/world0.mjs files: `args-0.json`, `argsrec-0.json`, `lie-0.json`, `world0-0.json`) made again by the C# (`OrcFights.Made`, World0Args), with the fight's set-up | thinkAll then step at 1/60 s (replay.mjs, probe/corpus.mjs stepOut) |
| `--flagship [--seed N]` | C#'s own createSim from content alone (Game/FlagshipDuels) | `--driver sim`: sim.js stepSim, a watched bout (livesim); `--driver replay`: thinkAll then step |
| `--level KEY` | B6a's seam: `SimSetup.CreateSim(SimLevel)` once it makes a level (on this base it stops at sim.js:64); `BattleStarts.Level` is the one place to fill | stepSim |

The judge is `BattleEnd.JudgeBattle` after each step (battleend.js judgeBattle, as main.js:1496 and simworker.js:72 judge after a 60 Hz
tick; never on a stage). It writes the world (contact, the final charge), as the page's does.

## Running

Every command through the machine's queue (`HEAVY_CLASS=light sh heavy.sh ...` for node and dotnet; Unity as a heavy job).

```
# the JS: its replay, its verdict, its world 0 call and every step's worldHash
node unity/Tools~/battles/jsbattle.mjs --fight corpus-scenario-legion --out B/legion [--stride 2]

# the C#: from that call, judged to its verdict; --js says how many steps the two stayed equal
dotnet build -c Release unity/Tools~/battles
unity/Tools~/battles/bin/Release/net10.0/Hacs.Battles.exe record --fight corpus-scenario-legion --world0 B/legion/world0 \
    --js B/legion/js.json --title "..." --tree $(git rev-parse --short HEAD) --out B/legion [--stride 2]

# two records byte for byte (inflated)
Hacs.Battles.exe compare B/sarhu60/cs.bytes unity/Assets/Hacs/Viewer/Replays/sarhu60.bytes

# the viewer: each B/<battle> played to its end in a batch editor (graphics on): clip.mp4, stills of both runs, sheet.jpg, frames.json
Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.CSharpBattles.Run -battles B -captureOut OUT -ffmpeg FFMPEG [-only a,b] [-clipFps 30]
```

Fights: replay.mjs's (`duel`, `staff`, `2v2`, `mounted`, `sarhu60`, the flagship duels) and the census corpus's (`corpus-<key>`, the key's
`:` as `-`: `corpus-scenario-legion` is scenarios.js scenarioWorld('legion', 1); `corpus-battle-sarhu600`).

`cs.json`: fight, title, how it was made and stepped, the tree, the men (red, blue, riders), steps, frames, stride, events, the raw and
gzip sizes, the verdict (winner, how, since, time, the step it came at) or null, whether the world was over, what stopped it (type,
message, the C# site, the step) or null, the steps equal to the JS's (with `--js`), and the time it took (ms a step, the encode's share).

A long battle at stride 1 is ~12 KB a frame inflated for 60 men (36,000 steps: 420 MB); `--stride 2` halves it, the viewer playing
it at its 30 Hz. A move past an i16 delta (32.767 m in a frame) cannot be written: the record stops there and says so.

`record --watch` writes `watch.json`: what a watcher would see go wrong, read off the world after each step without writing to it
(Watch.cs: a man frozen, a man floating, a side that never moves; men who fled are dormant by design and left out). The viewer's
batch run makes a still of the first of each kind (`watch.jpg`). A candidate, not a verdict: each is looked at before it is called a bug.
