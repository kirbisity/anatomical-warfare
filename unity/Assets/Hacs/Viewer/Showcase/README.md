# The showcase look (slice S1)

A second, optional look for the battle viewer, in the Universal Render Pipeline: what the same recorded fights look like with modern real-time rendering.
The parity look (the JS page's classic toon look, in the built-in pipeline) stays the project's default and is untouched: no default render pipeline in
GraphicsSettings, and every quality level but "Showcase" has none. The Battle scene and every test run on the built-in pipeline.

## How it fits

- **No change to the viewer's drawing.** `Showcase.unity` is the Battle scene's `BattleViewer`, given URP materials through the calls it already has
  (`Configure`, `ConfigurePlaces`, `ConfigureHorses`). The renderers (`BodyRenderer`, `HorseRenderer`, `WeaponRenderer`, `PlaceView`) draw as ever; the URP
  shaders take the same vertex inputs (the skinning buffer `_Bones`, `_BoneBase`, `_Color` per instance, the weapons' vertex colour and uv).
- **Two hooks in `BattleViewer.cs`**, the only shared-file edit: `Opened` (a fight was opened and lit as the page lights it) and `AfterCameraPlaced` (the
  frame's orbit camera is placed; a cinematic shot moves it). Both are null in the parity look.
- **`ShowcaseDirector`** puts on the "Showcase" quality level (its render pipeline is `Pipeline/ShowcaseURP.asset`), turns off the viewer's own lights for a place
  (key spot, rim, the page's sun and fog), and sets the look's sun, sky, ambient, fog, Volume profile and reflection probe. Keys: L next look, C next shot,
  P post on and off; buttons at the top left.
- **Build it**: `Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.ShowcaseBuilder.Build -quit` (the URP asset and renderer, SSAO,
  the three Volume profiles and skyboxes, the materials, the quality level, the scene). **Capture**: `...ShowcaseCapture.Capture -captureOut DIR [-only NAME] [-noPost 1]`,
  **bench**: `...ShowcaseCapture.Bench -replay FILE [-benchFrames N] [-look N]`; both need a graphics device (no `-nographics`).

## What it turns on

- **Shaders** (`Shaders/`, HLSL, `UniversalFragmentPBR`; ForwardLit, ShadowCaster, DepthOnly and DepthNormals passes, so shadows and SSAO work, GPU skinning kept):
  `Skinned` (skin with a soft wrap that scatters red), `Horse` (coat image x painted colour, a grazing sheen), `Props` (weapons and shields: metals metallic and smooth,
  wood, leather, paint), `Ground` (the painted speckle with a detail normal made of its own light and dark, and broad patchiness), `Instanced` (the ring, the rails, the figures'
  pieces), `Overlay` (the field's track), `SkyHidden` (the page's painted sky ball draws nothing: the sky is the scene's procedural skybox). The four passes are the same in each
  and ShaderLab cannot share a pass, so `Tools~/showcase-shaders.mjs` writes the `.shader` files (`--check` compares them).
- **Light**: a sun with 4 cascades of soft shadows (4096 map, 110 m, split 3.3 / 11 / 33 / 110 m: the duel ring close, the 60 m sarhu field far), a trilight sky ambient,
  exponential-squared fog, a procedural sky with the sun in it, a realtime reflection probe (the metals' reflections).
- **Post** (a URP Volume per look): ACES, bloom, colour adjustments, white balance, shadows-midtones-highlights, vignette, film grain; **SSAO** (renderer feature, depth normals);
  **depth of field** (bokeh, a second Volume the director weights per shot: on the close, over-the-shoulder, tracking and wide shots, off for the orbit camera); 4x MSAA.
- **Looks**: Late afternoon (warm, low gold sun), Overcast morning (soft, cool), Dusk (a red sun near the horizon, violet sky).
- **Cinematic shots**: Orbit (the viewer's own), Low close (a low camera beside the nearest pair), Over the shoulder, Tracking (alongside the pair, with lag), Wide (the armies side on,
  from above and back, middle in focus).
- The project's colour space is gamma (the parity look's); the showcase is tuned in it, so it is not a linear-workflow render.

## Phase 2: where the faces and armour go

When the faces (G5a) and armour (W1 to W3) merge, their URP materials belong here:
- **`Shaders/Skinned.shader`** (written by `Tools~/showcase-shaders.mjs`, its `HacsSurface` body) is the one place a body's surface is defined. Armour roles (steel, mail, lacquer,
  lacing, cloth) come as more of the `HacsSurf` fields' values (`metallic`, `smoothness`, `albedo`, `sheen`): add a per-vertex or per-instance role to `HacsUrp.hlsl`'s `Attributes`
  and branch in `HacsSurface` (PBR steel and brass for the plate, glossy lacquer and silk lacing for the tosei-do).
- The photo faces' skin with a normal map: `HacsSurf.normalWS` is already the shading normal (the Ground shader perturbs it); a tangent-space normal map adds `tangentOS` to `Attributes`.
- Their materials are handed to the viewer in `ShowcaseBuilder.Build` (the `viewer.Configure...` calls), as the parity look's are in `ViewerSceneBuilder`.

## Round 2: everything the viewer draws, and what URP adds

- **Faces, helmets, armour** (`Shaders/Face`, `Helm`, `Armour`): written by `Tools~/showcase-shaders.mjs` OUT OF THE PARITY SHADERS' OWN TEXT (`HacsFace/Helm/Armour.shader`): their Properties, uniforms, helper
  functions, surface function and (the armour's) sway vertex function are cut from the parity files, and only the lighting is URP's (`HacsUrpForward.hlsl`). `--check` fails if a parity
  shader gains a property the twin does not name, or its sway function reads a vertex stream the twin lacks. The generated parts are `Hacs*Surf.g.hlsl` and `HacsArmourSway.g.hlsl`.
- **How the renderers get them**: `ConfigureArmour`, `ConfigureFaces` (existing calls), and `Viewer/ShaderLookup.cs` (new, additive: the helmets, land, plants and tack, which find their shader by
  name, ask it; the director sets `ShaderLookup.Override` in `Begin`, null in the parity look = `Shader.Find`). `PlaceView.StandLand` asks for the land shader before it plants.
- **The open air** (round 3, F1): see below.
- **The switches** (`ShowcaseProfile`, all on; `-off name,name` on the capture and bench): subsurface, sweat, clearcoat, softshadows, ssao, bloom, dof, motionblur, dust, flare, torches.
  What each is: see `ShowcaseProfile.cs`. Notes: URP has no contact-hardening shadow (the soft shadows are its high quality PCF filter over the 4 cascades) and no per-object motion blur (the blur is the camera's).
- **Night look** (look 3): a pale moon, four torches (point lights with shadows, per-pixel additional lights, a 4096 shadow atlas). **Dust** (`ShowcaseDust`, Unity's ParticleSystem with URP's particle shader) puffs
  where a foot or hoof that is down has moved. **Lens flare**: SRP Lens Flare on the sun (a core and ghosts), on in the looks with the sun up.
- **Capture**: `-hero 1 -size 1920x1080` writes the hero shots; **bench**: `-shot N` takes a cinematic shot, `-off` the switches.

## Round 3 (F1): the open air, and the flagship clip

- **The land and the plants in URP** (`Shaders/Land`, `Grass`, `Crowns`, `Trunks`, `Rocks`): written by `Tools~/showcase-shaders.mjs` with ALL of the parity shaders' text kept (the blades' placing and
  sway, the cards and tubes, the colour, the near map's and cover's reads, the instanced buffers), over two libraries made of the parity air's own text: `HacsUrpAir.g.hlsl`
  (`HacsEnv.cginc` with its four lights, `uEnvSunDir`, `uEnvSunColour`, `uEnvSkyLight`, `uEnvBounce`, made the showcase's: URP's main light and its ambient's sky and ground;
  the shadow macros URP's cascades; the haze the parity air's own, its airlight lit by the showcase's sun: URP's exponential fog, the men's, took the far hills whole
  and flat, the air's keeps their green under it, and near the fight the two agree) and `HacsUrpPlants.g.hlsl` (`HacsPlantsEnv.cginc` on URP's clip; in the shadow pass the clip is the light's,
  biased, and the leaf cards face the sun). Each twin has ForwardLit, ShadowCaster (the plants), DepthOnly and DepthNormals. The land and the grass take the sun's cascaded
  soft shadow (the men's, the horses', the trees'); the trees and rocks cast (`PlantField.TreesCast`, an additive hook, off in the parity looks). `--check` fails if the
  parity air library loses what the twins replace.
- **Golden hour** (look 4, `ShowcaseLooks.GoldenHour`): in the open air its sun is the place's own (7 degrees on the field: the sun the near map baked its shade and the
  trees' shadows for, so the cascades and the map agree), warm and strong, the air's haze over the hills lit by it. The open air's rig sets the scene's sun to the air's power each
  frame; the director puts the look's back before each frame renders.
- **The flagship cut** (`ShowcaseCut`): planned from the record's own events (where blades meet: clash, blade block, parry, block, deflection, glance; where a blow lands,
  and the kill), the best four spread over the fight and the decisive one; else the peaks of the hands' speed. Seven shots: a crane up out of the grass, a low tracking
  shot, over each man's shoulder (shallow focus), a push-in on a face under its helmet (three-quarter front from the sun's side, a fill light), the decisive blow at a
  third of its speed, a wide. The fight's time only goes forward through the cut (no stretch shown twice). The cameras follow the men's smoothed track, stay off the
  ground (the near map's height) and inside the floor's rail for the low shots.
- **Sparks** (`ShowcaseSparks`) at each steel event's point (or where the blades come nearest), **dust and grass seeds** (`ShowcaseDust`) where a foot or hoof strikes,
  all stepped by the fight's own time (a slowed shot slows them).
- **The clip**: `...ShowcaseClip.Record -clipOut DIR` writes `flagship.mp4` (H.264, 1920x1080, 30 fps, `UnityEditor.Media.MediaEncoder`), six stills of its frames and the
  same six in the parity official look (`parity-*.png`); a phone's copy under 25 MB: `-size 1280x720 -mbps 8 -name flagship-phone -noStills 1`.
  `...ShowcaseClip.Bench` times the scene live. The flagship replay is `duel-field` (G9a), shown under the key
  `duel` (`ShowcaseAliasSource`): the helmets are baked per fight and man, and duel-field, the duel's same two men, has no bake of its own yet.
- **The flare** is a small glint (a hot core with thin rays, two faint ghosts), not a disc. **Motion blur** is the camera's, a half-turn shutter, off on a cut's first frame.
