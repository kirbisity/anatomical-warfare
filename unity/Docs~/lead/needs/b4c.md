# needs/b4c: the game host starts every mode live from the menu (lane B4c)

Branch `unity-port/b4c` (from 92f97d95). B4c holds Game/Host (`Sim/Core/Game/Host/`), Viewer/Live, Menu, Player.

## What landed
- **Entry keys, one host path.** `Game/Host/GameEntry.cs`: `GameModes` (battle, custom, versus, sandbox, bench, tutorial; lastgate and
  story ON HOLD), `GameEntry` (plain JSON `{ mode, key?, red?, blue?, place?, battle? }`), `GameContent` (the content the modes are made
  from, built once from `LiveHostData`), `GameEntries.Create` (main.js newBoutSteps for each mode, then `SimSetup.CreateSim`).
  `LiveHost` takes a start `{ entry, seed, playAs }` beside `{ fight }` and `{ setup }` (LiveHost.Bout.cs); `LiveHost.Ended` is the
  mode's end (E-MODES' rules, else the verdict).
- **Loading.** `Menu/Core/GameSession.cs`: the run's phases Menu > Loading > Playing > Ended > Menu, plain data (`ToJson`/`FromJson`).
  The menu shows a loading card and loads the live scene async (`MenuRouter.StartGame`); `Viewer/Live/LiveGameFlow.cs` covers the live
  scene with the loading card until the first frame, then marks Playing, Ended (banner up, last moment played out), and Menu on the menu's
  scene. `LiveGameFlow.ReturnAfterEnd` (proof only) goes back by itself.
- **Menu.** Home: Versus, Sandbox, Tutorial, Battle tutorial start their mode with a default request (U-SETUP replaces them). Every
  battle card not a duel is fought live. Custom battle: the kept battle file (PrefKeys.CustomBattle), else the first visit's. Story and
  Last Stand Squad: stubbed, refused by name (`GameSession.Begin`), marked ON HOLD in code.
- **Saves.** The entry, the request and the session are plain JSON; the world saves through `SnapshotCodec` (tested: saved mid-bout,
  loaded, same `WorldHash`). No static in the sim side (EngineArchitectureTests).

## Seams for other lanes
1. **E-MODES (Game/Modes, Game/Tutorial):** implement `Hacs.Game.Host.IGameModeRules` (`Match(entry, content, seed)`: the bout's men,
   place and posts; `Ended(world)`: the mode's own end) and register it on the host's data: `data.Modes.With(GameModes.Tutorial, rules)`
   (likewise Bench; a random fight is a `versus` entry whose Match draws the pair). Until then the host's stand-ins run (GameEntries.StandIn:
   the bench is the unit against the roster's next warrior; the tutorial is the rōnin trainee against the plate knight in the Colosseum,
   none of the yard's steps). Where the registration happens: `CSharpSim` (Viewer/Frames, not B4c's) makes the `LiveHostData`; it needs one
   line after it, or a hook B4c can add to Viewer/Live if the lead prefers.
2. **A mode's own end on the viewer side:** `LiveHost.Ended` is in-process only. A tutorial that ends with no verdict needs a packet (or
   a status flag) so LiveGameFlow sees it; today the viewer ends a run on the banner (the verdict). Proposal: a status byte, PROTOCOL.md.
3. **Showcase (MacBook):** `LiveGame.Begin` hands `duel.Fight` to `WatchLive`; B4c carries an entry in that string (a JSON object; LiveWatch
   starts `{ entry, seed, playAs }` for it, a named fight as before, byte-equal). Cleaner: a `LiveWatch.Entry` set by LiveGame; one line there.
   The HUD's Menu button calls `LiveGame.Menu`, which the session follows (scene load); nothing else is needed.
4. **SimGenerals (done, at review):** `SimGenerals.Of(ai, content, retainer)` is the one owner of the generals call; the custom battle hands it
   `RandomArmy.GuardRetainer`. (`Of(ai, content)` unchanged: no retainer, a custom battle throws as before.)
5. **C-CUT:** `Content/Battles/BattleFiles` is not in the base (92f97d95); the custom entry reads a battle file as the custom battle's own
   JSON (`CustomBattles.SettleBattle(LevelPlain.From(...))`, the format `WriteCustomBattle` keeps). When BattleFiles lands, `GameContent`
   should read through it.
6. **Producers:** only the C# producer reads an entry. The Node sidecar (livesim.mjs) and the twin answer an entry start with an error:
   frozen web (D54), not ported back.
7. Not ported in the entries (D54: cheap web behaviours left out, named): main.js `normaliseInputs` on match men, the cramped-place rule
   for riders (:614), the bench's `posts` (SimSetup throws `standPosts`), the yard's placing (placeYard).

8. **Statics to retire when saves arrive (review note):** `GameSession.Current` (Menu/Core) and `LiveGameFlow.Running` /
   `LiveGameFlow.ReturnAfterEnd` (Viewer/Live) are application statics; the save system should own the session instead.
9. **First Unity compile (review note):** check `LiveBanner.text` (LiveGameFlow) and `LivePlayer.Fighter` (LiveWatch.AdoptPlayer); the
   Unity-side files of this lane were not compiled by the dotnet jobs.

## The proof (the lead runs the one Unity job)
Build the player as for LS7 (Tools~/build/README-PLAYER.txt: `-executeMethod Hacs.Viewer.Showcase.Editor.PlayerBuild.BuildWindows -hacsOut <build>`), then:
```
"<build>/Anatomical Warfare.exe" -hacsProof <out> -hacsModes all -hacsNoVsync -hacsSpeed 4 -logFile <out>/player.log
```
Options: `-hacsModes battle,custom,versus,sandbox,bench,tutorial` (any subset), `-hacsBattle <scenario key>` (default `port`, 4+6 men),
`-hacsSpeed <x>` (the viewer's playback speed, clamped to its speeds; 1 by default).
It checks, writing `<out>/proof.txt` and `proof.ok` or `proof.failed`: the menu up; Story and Last Stand Squad refused at the menu; then
for each mode, opened as the menu opens it (Versus, Sandbox, Tutorial by their home plates; the battle card, custom battle and bench by
`MenuRouter.StartGame` with the request their screen makes): the session goes Loading (the loading card), Playing (first frame) within
240 s, Ended (banner, last moment over) within 900 s (battle, custom) or 400 s (others), and back at the menu's scene within 60 s; the
phases exactly `Loading > Playing > Ended > Menu`; 0 exceptions logged (Application.logMessageReceived: Exception, Assert) in each run and
in all; a still of each mode's start and end (`modes-N-<mode>.png`). Without `-hacsModes` the LS7 duel proof runs as before.

## Tests (dotnet)
- `dotnet test unity/dotnet-sim --filter FullyQualifiedName~GameEntriesTests`: each entry key (battle port, battle rebellion watched,
  custom first battle, versus, sandbox, bench, tutorial) starts through LiveHost, steps 60 ticks (~360 steps) and stops with no error
  packet; a battle file is the battle it holds; on-hold and unknown modes refused by name; entries round-trip; the mode's end is its rules'
  or the verdict; a world saved mid-bout loads to the same hash.
- `dotnet test unity/dotnet --filter FullyQualifiedName~GameSessionTests`: each mode's run Menu > Loading > Playing > Ended > Menu; leaving
  mid-run returns to the menu; on-hold refused; each request's entry JSON; the named duels' start bytes unchanged; the hand-over; the
  session round-trips as JSON.
