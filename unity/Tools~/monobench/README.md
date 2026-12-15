# monobench: the sim in Unity's own Mono, outside Unity

The sim core (netstandard2.1, C# 9: the same assembly Unity compiles) plus a bench driver, run in the Mono the Windows player uses: the player's
64-bit `mono-2.0-bdwgc.dll` (Boehm GC), with the editor's `unityjit-win32` class libraries. The editor's `mono.exe` is a 32-bit build, so a small
64-bit CoreCLR launcher (`host/`, `MonoHost.exe`) loads the player DLL and runs `launcher.exe` in it (`mono_jit_init_version` + `mono_jit_exec`).
Nothing needs Unity running. `Tools~` is ignored by Unity and the dotnet-sim project does not reference this folder.

    bash unity/Tools~/monobench/run.sh build
    bash unity/Tools~/monobench/run.sh run n=510 camera=1 steps=120 warm=10            # per-phase ms/step (no frame), then the live host's ms/step
    bash unity/Tools~/monobench/run.sh run n=510 camera=1 steps=100 prof=40             # the same with a sampling profile (self, inclusive, callers)
    bash unity/Tools~/monobench/run.sh run n=510 camera=0 steps=600 mode=hash          # live host ticks: world hash and an FNV of every non-status packet, every 100 steps
    MONO32=1 bash unity/Tools~/monobench/run.sh run ...                                 # the editor's 32-bit mono-bdwgc.exe instead (comparison only)
    cp -r unity/Tools~/monobench/out unity/Tools~/monobench/out_base                    # keep a build of the base (out_base is untracked: do not git add it) ...
    OUT=out_base bash unity/Tools~/monobench/run.sh run n=510 camera=1 steps=120        # ... and run it against the change, alternating, for a base against a change

    bash unity/Tools~/monobench/run.sh run mode=micro steps=3000                       # ns per call of JsMath's functions (checksums of the result bits: equal on every runtime)
    cd unity/Tools~/monobench/cli && dotnet build -c Release -o ../cliout               # the same harness on .NET (CoreCLR): cliout/MonoBenchCli.exe <repo root> n=510 camera=1 steps=120
                                                                                          # (its mode=hash output equals Mono's apart from the first line)

`warm` and `steps` are STEPS in the probe run but, in the live run, `warm` is TICKS of 6 steps each (the host's MostSteps) and `steps` is steps: `warm=300` puts the live window at step ~1818, not 300. To compare the probe's phases with the live tick at the same point of the battle, give `pwarm=<steps>` (the probe's warm-up, default `warm`): the live run prints "live window starts at step N"; use `pwarm=N`. `probe=0` skips the probe run (live run only).

`battle=sandbox` makes it the player's `-hacsBattle sandboxN` instead (N gladiators in the Colosseum through the sandbox entry; the default is the custom battle); the probe prints `LargeBattle`/`TableOn` and the live run's GC counts.

`n` is the man count (BigBattleBench's custom file: England against Japan, through the host's start packet); `camera=1` sends the watching camera's view
with each tick as the player does.

The profiler (`Sampler.cs`) is for this setup: the editor's `mprof-report` is a Mac binary, so the log profiler's output cannot be read on Windows.
A thread suspends the main thread about every millisecond, unwinds its stack with `RtlLookupFunctionEntry`/`RtlVirtualUnwind` (Mono registers its JIT code
with the OS), and names addresses with `mono_pmip`. Native runtime frames show as module+offset (`ntdll.dll +0x1cef3` is RtlEnterCriticalSection, the
Boehm allocator's lock: allocations, in other words). It slows the run by a few percent. Samples are tagged by step phase (the probe) or "live host tick".
Tools: Windows x64 only; it reads the editor install at `C:\Program Files\Unity\Hub\Editor\6000.6.12f1` (override with `UNITY_EDITOR_DATA`).
