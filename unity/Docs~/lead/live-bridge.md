# The live bridge: one editor kept open, every Unity job sent to it

Why: a batch Unity pays minutes of start and import and 4-6 GB each time, and this machine holds one Unity process. The bridge keeps one editor open and runs
the jobs in it. Code: `Viewer/Showcase/Editor/LiveBridge.cs` (the queue), `Prefs/EditorArgs.cs` (the args shim), `Tools~/live/bridge.sh` (the client).

## Use

The Unity Hub must be running first (the licence lives in it). Nothing else Unity may be running.

```
bash unity/Tools~/live/bridge.sh start                  # opens the editor minimized, waits until the bridge answers (the first import takes minutes)
bash unity/Tools~/live/bridge.sh ping                   # "ok ping" and idle | busy: ...
bash unity/Tools~/live/bridge.sh send refresh           # AssetDatabase.Refresh + the compile; CS error lines come back in the answer
bash unity/Tools~/live/bridge.sh send exec '{"method":"Hacs.Viewer.Showcase.Editor.UiFit.Menus","args":["-uiFitOut","C:/tmp/fit","-uiFitSizes","1920x1080"]}'
bash unity/Tools~/live/bridge.sh send play '{"args":["-hacsDuel","duel-colosseum","-hacsProof","C:/tmp/proof"]}' -t 1200
bash unity/Tools~/live/bridge.sh send build '{"args":["-hacsOut","C:/tmp/player","-hacsNoSidecar"]}' -t 3600
bash unity/Tools~/live/bridge.sh send look '{"shot":"intosun","size":[960,540]}'
bash unity/Tools~/live/bridge.sh stop                   # clean quit; stop --force kills it if it will not go
```

`send` prints one line (`ok exec ID 5123 ms` or `error ...: reason`) and exits 0 / 1 (failed) / 3 (no answer in `-t` seconds, default 600). Paths in JSON use forward slashes.
The full answer is `unity/Live/res/ID.json`: `ok`, `ms`, `error`, `log` (the editor's log lines while the command ran, first 150 and last 250). `unity/Live/` is git-ignored.

## Commands (files `unity/Live/cmd/ID.json`, oldest first, one at a time)

| op | fields | what |
|---|---|---|
| ping | | answers at once, even while a job runs |
| exec | `method`, `args`, `wait` | runs a static parameterless editor method (what `-executeMethod` runs) with `args` as its command line |
| refresh | | Refresh + compile; errors are the answer's log and make it an error |
| play | `args`, `scene` | Play from the menu scene (or `scene`) with the player's args, muted; ends when Play ends; with `-hacsProof DIR` ok means `DIR/proof.ok` |
| look | the look.json's keys | LiveLook's loop; the answer is its done.txt (do not give an `id`) |
| build | `args` | `PlayerBuild.BuildWindows` (`-hacsOut`, `-hacsNoSidecar`, `-hacsDevelopment`) |
| quit | | the editor quits after the answer is written |

Any command may carry `"timeout": seconds`.

`exec`'s `wait`: `"exit"` ends the job when the tool asks to exit (the async capture tools that register on `EditorApplication.update` and call Exit at the end); `"return"`
when the method has returned and the editor is idle (the sync tools, e.g. UiFit.Menus, BuildWindows); `"auto"` (default) picks by reading the method's IL (does it, or what it calls in its own class, add to
`EditorApplication.update`/`delayCall` or enter Play). If auto picks wrong (a hang to the timeout, or an answer too early), send `wait` explicitly. A tool that asks to exit with a non-zero code is an error either way.

## How the tools see it

- Every tool reads its command line through `Hacs.Prefs.EditorArgs.Get()` (replaces `Environment.GetCommandLineArgs()`: the same array, program name first). The bridge keeps the
  job's args in the process environment variable `HACS_BRIDGE_ARGS`, which survives the domain reloads of Play and compiles, so the player-side readers see them too. Without a bridge job it is the real command line, so batch runs and built players are unchanged.
- Every tool quits through `Hacs.Prefs.EditorArgs.Exit(code)` (replaces `EditorApplication.Exit`): the editor's own exit in a batch run, a code written to `Live/exit.txt` under the bridge.
  New tools: use these two, never the raw calls, or they cannot run under the bridge.
- `static readonly` fields that read the args are read once per domain load: after a job that needed a different value, run `refresh` (or enter Play: Play reloads the domain) to see them again.
- A domain reload in the middle of a command is survived: its state is `Live/state.json`; the command resumes. A restart of the editor fails it (`the editor was restarted while the command ran`).
- `Live/bridge.json` is the editor's heartbeat (every 2 s); `Live/editor.log` is its log.

## Limits

- One command at a time; a command waits while the editor compiles, imports or is in Play.
- Batch-only habits do not work: a tool that needs `-quit` to finish, or that prompts, will wait for the timeout. `wait: "return"` for those.
- A tool that opens a scene and leaves it modified leaves it modified in the kept editor (a dirty-scene dialog can block a later `stop`; `stop --force`).
