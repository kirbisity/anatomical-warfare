# needs/mac-fx.md: lane 5 (light, shaders, effects), branch `mac/fx`

What the Mac's lane 5 needs from the hub, and what it set up. The lane owns the renderer, the post stack, the shadows, the effects and the shaders (global);
per-place lighting is the flagship lane's (`mac/flagship`).

## Rows for the hub

| # | Need | Why | Until then |
|---|---|---|---|
| FX1 | ~~Settings keys~~ **Done (round 2)**: `QualityRules` reads `Hacs.Prefs.PrefKeys.Quality`, `.MotionBlur`, `.DynamicResolution` with the Settings screen's values (`auto`/`high`/`low`, `off`/`subtle`/`cinematic`, `on`/`off`; also `medium` and 0..2). `Hacs.Viewer.Showcase` now references `Hacs.Prefs` (the Viewer gate already lists it for `Hacs.Viewer`). | | `auto`: High on a PC, Low on an iPhone; `-lookQuality` overrides. |
| FX2 | ~~Gunshot events~~ **Done (round 2, U-SHOTS)**: the smoke and flash read `IFrameSource.ShotsAt` (muzzle, weapon), their way toward the shooter's `LandingsAt` point; `sarhu60` re-recorded at v14 (`Fx/Tests/Sarhu60Record.cs`, explicit). | | Old (v12/v13) records: no smoke; the capture's demonstration volley is a fallback only. |
| FX3 | (optional) **Cannon shots' impact point** (`to`) and a **ground-hit event** for balls and bullets. | Dirt kicked up where a ball lands. | Not drawn. |
| FX4 | **Fords for the viewer.** The places' soft ground named `ford` (SoftPresets, BakedPlace floors' `soft` with `SoftNames`) lives in `Hacs.Content`, which the Viewer may not name. Wanted: the soft areas (name, x and z ranges, Unity axes) on `ArenaInfo` or `IFrameSource`, and the water's surface height where the place draws water. | Splashes (`Fx/Water/SplashFx`): `SplashFx.Fords.Add(new Ford(min, max, depth))` is the one call. | Only `SplashFx.Forced` (the capture's proof ford). |
| FX5 | **Fire points** (place lane / flagship): where a place burns (the Last Night's smouldering town, `Smoulder` 1; a fort's braziers): positions and sizes. | `FireFx.AddBlaze(at, size)` draws flame, embers and smoke there. | Torches only (round the fight at a night look or a night place). |
| FX6 | **The ring duel's sun (flagship / place lane).** Root cause of the missing shadow: the ring's look puts the sun at **7 degrees** (intensity 1.75) under a custom ambient of about 2 (sky 0.94/1.10/1.51): the direct light on the floor is 1.75 x sin 7 = 0.21 against an ambient over 1, so a full shadow darkens the floor by about a tenth, in streaks 8x a man's height. Not the shadow settings: 70 m reach, 4 cascades, 4096 map, the camera 5 m from the men (`-diag` in FxCapture logs them). Proof 9: the same frame with the sun lifted to 45 degrees shows hard shadows. The ring is a planned Night-family place still drawn as the Field family; its own key spot (`PlaceView` "Place key", soft shadows) is turned off because the open air is on. | Give the ring a higher sun or its key spot (its family), or less ambient. | |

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
