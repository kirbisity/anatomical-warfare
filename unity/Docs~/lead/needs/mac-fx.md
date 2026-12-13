# needs/mac-fx.md: lane 5 (light, shaders, effects), branch `mac/fx`

What the Mac's lane 5 needs from the hub, and what it set up. The lane owns the renderer, the post stack, the shadows, the effects and the shaders (global);
per-place lighting is the flagship lane's (`mac/flagship`).

## Rows for the hub

| # | Need | Why | Until then |
|---|---|---|---|
| FX1 | **Settings keys** for the look's quality, motion blur and dynamic resolution, in `Hacs.Prefs.PrefKeys` and the settings screen. The lane reads `anatomical-warfare.quality` (int 0 low, 1 medium, 2 high, or the words), `anatomical-warfare.motionBlur` (int 0/1), `anatomical-warfare.dynamicResolution` (int 0/1). Rename freely: change `QualityRules.QualityKey`, `MotionBlurKey`, `DynamicResolutionKey` (`Viewer/Showcase/Fx/Quality/LookQuality.cs`) to match. | The quality switch must be the player's. | No key: a local default: **High on a PC, Low on an iPhone** (or with `-placeTier phone`); motion blur on; dynamic resolution on the phone only. `-lookQuality low|medium|high` on the command line overrides (captures, benches). |
| FX2 | **Gunshot events in the frames.** The sim logs `shot` (`Physics/Ranged.cs`, `Artillery.cs`: `attacker`, `weapon`, `from` = the muzzle) but the recorded replays carry none and the live packet's kinds table must include it. Wanted per shot: `Kind = "shot"`, `A` = the shooter, `Text` = the weapon kind (`matchlock`, `cannon`, `bow`, ...), `Point` = the muzzle (`from`), and, if cheap, the barrel's way. Misses too, not only hits. | Musket and cannon smoke (`Fx/Smoke/GunSmoke.cs`) is driven by them. | The smoke reads any `shot`/`fired`/`gunshot`/`volley` event; the muzzle is the shooter's main weapon tip in the drawn frame (the event's `Point` if he holds none); the gun from `Text`, else the shooter's main weapon kind. A recorded fight shows no smoke; the proof's volley (fx5) is a labelled demonstration that fires each matchlock man once through the same entry. Re-record `sarhu60` (or a Pyongyang/Sarhu replay with guns) once the event is in. |
| FX3 | (optional) **Cannon shots' impact point** (`to`) and a **ground-hit event** for balls and bullets. | Dirt kicked up where a ball lands. | Not drawn. |

## What the lane set up (first pass)

- **Quality steps** (`Fx/Quality`): `LookQuality` Low / Medium / High → `QualitySpec`: MSAA 1/2/4, render scale 0.8/1/1 (dynamic resolution down to 0.6/0.75/0.8 at 60 fps budget),
  sun shadows 2/3/4 cascades, 2048/2048/4096 map, reach 30-45 / 50-80 / 70-120 m following the battle camera (camera-to-fight distance + the fight's spread + 6 m,
  in 5 m steps), splits that keep the duel (first ~4-10 m) in the first cascade, soft filter low/medium/high; SSAO off/on/on; motion blur off/on/on; volumetric march off/on/on;
  bloom x0.6/0.7/0.75 of the look's (quarter-res on Low, HQ filter on High), vignette at most 0.12/0.16/0.2, grain x0/0.5/0.6; particles x0.4/0.7/1.
  Low also draws with the phone URP asset and the place families' phone caps (`PlaceLookApplier.Tier = Phone`).
  Tonemapping stays the director's Neutral (the F2 A/B chose it over ACES; `-set neutraltone=0` gives ACES).
- **Gun smoke** (`Fx/Smoke`): ParticleSystem, URP Particles/Unlit with soft particles; flash + cloud thrown out of the barrel, dragged, swelling to 2-3 m (a cannon's 7 m), rising and drifting
  downwind 7-15 s (by quality), tinted by the look's sun and sky.
- **Weather** (`Fx/Weather`): rain streaks or snow flakes in a box over the camera from the place's own weather (`FallKind`, `FallShare`, its wind), count by quality; the men's fog
  thickened by it (x1.8 rain, x2.2 snow at full fall). `WeatherFx.Forced` (a capture's or a level's) puts one on any place.
- Already there and kept: ImpactFx (sparks, chips, ground dust, mud), ShowcaseDust (feet and hooves), the blood (BloodSim), SSAO feature, the looks' Volumes, ShowcaseVolumetric.

## Proof

- Before: `~/Documents/unix_workspace/aw-logs/fx/before/`, after: `~/Documents/unix_workspace/aw-logs/fx/after/` (FxCapture: the battle camera, each fight in its place's look).
  Low step: `~/Documents/unix_workspace/aw-logs/fx/after-low/`.
- Proof JPGs (`unity/Docs~/lead/proof/mac-fx/`, each left | right, 1600x450):
  1 sarhu before | after (the demonstration volley's smoke, shadow reach 95 m), 2 field before | after rain, 3 Sekigahara before | after snow,
  4 sarhu Low | High, 5 the volley close-up before | after, 6 the field blow before | Low.
- Tests: `Viewer/Showcase/Fx/Tests/LaneFxTests.cs` (12); the full Viewer EditMode run (-nographics) 660 of 660 passed, 0 error CS. After merging
  w3h-candidate (b51fd205): 703 of 704; the one failure, `PlaceLandTests.TwoPlacesWithOtherNumbersHaveOtherHeightsColoursAndLayers`, is a 180 s timeout under load;
  run alone it passes (2 of 2, 179.6 s, right at the limit: the hub may want a longer TimeoutAttribute).
- Perf (ShowcaseCapture.Bench, sarhu60, 60 men, golden hour, 1600x900, this Mac's editor, 190 frames): **High 32.2 ms** (draw 4.8 + render 27.4, 31 fps),
  **Low 24.2 ms** (draw 5.0 + render 19.2, 41 fps): Low saves about a quarter of the frame. The smoke and weather add particles only (a volley: 144 puffs at High,
  60 at Low; rain 6000/900 drops, snow 3600/540 flakes); not benched separately. No iPhone measure yet (lane 6).

## Found on the way
- **ImpactFx drew nothing in editor captures**: a ParticleSystem never played takes no `Emit` (a probe: 0 particles after Emit on a stopped system, 10 after
  `Simulate(t, restart: true)` or Play+Pause). ImpactFx's systems are now primed when made and after each Clear; GunSmoke's too. `ShowcaseDust` and `ShowcaseSparks`
  have the same pattern and were not touched (ImpactFx supersedes them when attached).
- The `duel-colosseum` replay is not in the Showcase scene's replay list (FxCapture skips it).
- In the ring (`duel`), the men cast no visible sun shadow at the battle camera, before and after this lane: worth a look by the flagship/place lane.
