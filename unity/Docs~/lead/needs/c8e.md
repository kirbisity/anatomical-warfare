# Census needs: slice C8e (the blade: ai.js 1740-2010, 2056-2160, 5206-5697)

Keys the source reads that the generated types have no field for. Until each is generated, C8e reads the key as absent through a named
stand-in (THINK-COMMON rule 8, D19), and a tripwire test fails the day a Fighter field binds it.

| Field path | Source line | JS shape seen | Stand-in, tripwire |
|---|---|---|---|
| world.fighters[].mayTarget | ai.js:1883 (foeOf), :1963 (chooseFocus); set by levelmode (awareness) | a function `(other) => bool` on a man, level mode only; never in any census fight | `AiFns.MayTargetAbsent` (AiFns.BladePending.cs) reads it as absent (true); `AiBladeGoldenTests.TheCensusHasNoMayTarget` |
