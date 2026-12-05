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
