# Inventory of the web game's assets (slice A1)

Every picture, sound and embedded blob the web game loads, what loads it and how, and which Unity slice has it. Made by reading the
source (`src/`, `assets/`, `index.html`, three.js r128 as the page loads it); the totals are checked against `GameAssets/manifest.json`
(`node unity/Tools~/assets/convert.mjs` writes it, `--check` re-derives it).

Colour space of the Unity project: Gamma (`m_ActiveColorSpace: 0`). three r128 has no `colorSpace`: a texture is `encoding` Linear unless
the JS sets `sRGBEncoding`; the sRGB flag below is what the JS does, and only matters if the project goes Linear.

## 1. Converted by this slice (A1): 441 assets, 79.2 MB in the working tree

Load them with `Hacs.Assets.GameAssets.Texture("<key>")`, `.Audio("<key>")`, `.Text("<key>")` (keys are listed in manifest.json).

| Group (key prefix) | Source | Files | Format in, out | Size out | What loads it, and how | Unity slice that needs it |
|---|---|---|---|---|---|---|
| `battles/<key>` | `assets/battles/*.webp` (58: 34 battle posters, `custom`, 23 `map-<place>`) | 58 | WebP 480x270 -> PNG (decoded losslessly) | 6.1 MB | `battlethumbs.js`: `<img src="assets/battles/<key>.webp">` on a card, CSS image, sRGB, browser bilinear, no mipmaps | Menu (already has the same PNGs in `Menu/Posters`, byte-identical), battle picker |
| `factions/emblems` | `assets/factions/emblems.webp` | 1 | WebP 768x480 with alpha -> PNG | 0.1 MB | `emblems.js`: CSS `background-image` of a 96 px cell, sRGB | Menu (same PNG as `Menu/Emblems`) |
| `factions/source/<name>` | `assets/factions/png/*.png` (172 px sources of the cells) | 40 | PNG, copied | 2.6 MB | none at run time: `tools/emblems.py` packs them into the sheet. Kept as sources | none |
| `factions/emblems-index` | `src/emblems-data.js` `EMBLEM_INDEX` | 1 | JS export -> JSON | small | `emblems.js`: cell keys, columns | Menu |
| `portraits/small`, `portraits/card` | `assets/portraits/{small,card}.webp` | 2 | WebP 1152x1920 and 3600x4560 (with ICC) -> PNG | 10.5 MB | `portraits.js`: CSS background of a cell (`w`x`h`), sRGB | Menu, armour roster, unit strips, Deadliest Warrior card |
| `portraits/index` | `src/portraits-data.js` `PORTRAIT_INDEX` | 1 | JS export -> JSON | 22 KB | cell size, columns, men in cell order, each man's print | same |
| `music/<piece>` | `assets/music/*.mp3` (18 pieces, 3 to 4 min) | 18 | MP3 128 kbps 44.1 kHz, copied | 55.6 MB | `audio/music.js`: fetched on first use, `decodeAudioData`, looped between `loopStart` and `loopEnd` at `gain` | audio slice |
| `music/victory`, `music/defeat`, `music/bossChoir` | `src/audio/music/data/{victory,defeat,bosschoir}.js` (base64) | 3 | MP3 in a string -> `.mp3` (12.8 s, 13.1 s, 178 s) | 1.6 MB | `audio/music.js bytesOfCue`: `atob`, `decodeAudioData`; the stings are ready the moment a fight ends | audio slice |
| `music/cues` | `src/audio/music/manifest.js` (`MUSIC_CUES`, `SCENE_MUSIC`, `PLACE_MUSIC`, `BOSS_MUSIC`) | 1 | JS export -> JSON | small | which piece, loop points, gain, per scene and place | audio slice |
| `samples/<name>` | `src/audio/samples/*.mp3` (288 effects in 91 sets, 12 loops) | 300 | MP3 (mostly mono 32 kHz), copied | 1.8 MB | `audio/samples.js createSampleBank`: fetched, `decodeAudioData` once when the AudioContext is made; a take is picked at random; loops run from `lead` s to `lead + seconds` | audio slice |
| `samples/index` | `src/audio/samples.js` (`SAMPLE_SETS`, `SAMPLE_WEIGHTS`, loops) | 1 | JS export -> JSON | small | the sets, take weights, loop periods | audio slice |
| `skyball/<photo>/band`, `/sky` | `src/scenery/skyball-photo-data.js` (3 panoramas x band and sky cap, base64 JPEG) | 6 | JPEG 4096x410 bands, sky caps; copied out of base64 | 0.6 MB | `scenery/skyball.js skyballPhotoTexture`: `new THREE.Texture(image)`, Linear encoding (the shader writes the sample as it is), `generateMipmaps=false`, `LinearFilter`, wrapS Repeat, wrapT ClampToEdge, flipY default | scenery / arena slices (the `skyball-photo` variant) |
| `skyball/photo-meta` | same, without the JPEGs | 1 | JSON | small | `horizon`, `sunU`, band and sky elevation ranges | same |
| `stormsky/<id>` | `src/levelmode/stormsky-data.js` (6 skies, base64 JPEG) | 6 | JPEG 2048x512 (upper hemisphere), copied | 0.3 MB | `levelmode/stagesky.js stormSkyImage`: `new Image`, drawn on a canvas, graded pixel by pixel (`getImageData`) -> needs a readable texture | Level Mode (storm, stage skies) |
| `stormsky/meta` | same, without the JPEGs | 1 | JSON | small | `horizon`, `breakU`, `breakEl` | same |
| `docs/armour` | `assets/armour.html` | 1 | HTML, copied (line endings aside) | 42 KB | opened in a new tab by the character creator's armour step | Menu (as a TextAsset) |

Totals by group (files, MB): battles 58 (6.11), docs 1 (0.04), factions 42 (2.69), music 22 (57.17), portraits 3 (10.52),
samples 301 (1.77), skyball 7 (0.62), stormsky 7 (0.27).

Asset files not loaded by the game: `src/audio/samples/README.md` (where the clips came from), `src/story/text/sources.md` (story sources),
`assets/factions/png/*` (the emblem sheet's sources; converted only to keep them with the sheet).

## 2. Owned by other slices (not converted here)

| Source | What | Size | Owner |
|---|---|---|---|
| `assets/faces/**` | 480 files: 465 JPEG (albedo and normal maps of the face bases), 14 PNG (relief maps), 1 JSON | 11 MB | G5a (faces) |
| `src/headgrid-data.js`, `faceheads-data.js`, `facebases-data.js`, `headrings-data.js` | head grids (20 base64 blobs), face heads (1 blob), face bases, head rings | 0.5 MB, 0.9 MB, small, small | G5a |
| `src/detailmaps-data.js` | 83 base64 WebP detail maps (`detailtex.js`: Repeat wrap, anisotropy 8, mipmapped) | 15.3 MB | W1 / W2 (armour) |
| `src/clothmaps-data.js` | 1 base64 WebP cloth atlas (`detailtex.js`: ClampToEdge, anisotropy 8) | 1.2 MB | W1 / W2 |
| `src/helmmaps-data.js` | 52 base64 WebP helmet maps (`helmmaps.js`: anisotropy 8) | 1.2 MB | W1 / W2 |
| `src/knighthelms-data.js` | 9 base64 WebP maps | 0.2 MB | W1 / W2 |
| `src/basebody-data.js`, `src/horsebase-data.js` | typed-array blobs (body and horse base meshes, weights) | 0.8 MB, 54 KB | already converted by `gen-basebody.mjs`, `gen-horsebase.mjs` |

## 3. Embedded text blobs that are not assets

- `src/savedsetups.js`: saved setups packed as LZW in URL-safe base64 (a share code the player pastes).
- `src/levelmode/sandbox.js`: a fighter code, base64 JSON (the builder's Copy code).
- `src/emblems.js`, `portraits.js`, `battlethumbs.js`: `*_EMBED` constants are `null` in the source; `tools/bundle.js` fills them with data URLs in the single-file bundle. The files above are what the source page fetches.
- `src/helmmaps.js`, `detailtex.js`: decode the blobs of section 2 (nothing of their own).

## 4. Textures the code makes at run time (listed, not converted)

Procedural: the port draws these from the same functions (or the Unity renderer makes its own equivalent); nothing to convert.

| Module | Texture | Made as, three r128 |
|---|---|---|
| `env/noisetexture.js` | the env noise picture (`ENV_NOISE_SIZE`^2, `envNoiseValues`) | `DataTexture` RGBA8, RepeatWrapping, LinearFilter mag, LinearMipmapLinear min, mipmaps |
| `env/air.js` | the sky lookup table (`envSkyTexture`) | `DataTexture` RGBA8, Linear, no mipmaps |
| `env/terrain.js` | the land's map (half float RGBA, ClampToEdge, Linear, no mipmaps) and its cover (RGBA8, Linear, mipmapped) | `DataTexture` |
| `env/trees.js` | the leaf picture (mipmapped), the skyline strip (Repeat in s, Linear) | `DataTexture` |
| `env/press.js` | the pressed-ground picture | `DataTexture` RGBA8, Repeat, Linear, no mipmaps |
| `env/index.js`, `env/particles.js` | half-float data textures (cloud and roof fields) | `DataTexture`, `HalfFloatType` |
| `env/post.js` | render targets: HDR colour, depth texture (`UnsignedIntType`), the air buffer (Nearest) | `WebGLRenderTarget` |
| `looks/probe-lite.js` | the steel's environment cube (`CubeTexture` from 6 canvases, mipmapped) and the light probe | canvas -> `CubeTexture`; SH from `probeLiteProject` |
| `ground/living.js` (11), `ground/painted.js` (4) | painted and living ground maps | `CanvasTexture`, `DataTexture` |
| `levelmode/stagesky.js`, `storm.js` | painted stage sky when no photo; the stage's shafts and pools | canvas |
| `levelmode/kit*.js`, `townkit/*`, `props/*`, `places/*`, `scenery/generated.js` | wall, floor, cloth, grime, shadow and sign textures of each place | `CanvasTexture`, `DataTexture` (most of those 117 sites) |
| `face.js`, `photoface.js`, `facecustom/skin.js`, `skintex.js`, `skindetail.js`, `hairmass.js`, `hairlocks.js`, `photohair.js` | face, skin, pore and hair maps | canvas / data textures, built from the face assets of G5a |
| `wardrobe.js`, `oyoroi.js`, `chinahelmview.js`, `weaponview.js`, `handmaps.js`, `worksview.js` | cloth, lacing, metal and weapon maps | canvas textures |
| `battlefx.js`, `bloodview.js`, `flameview.js`, `woundview.js`, `wetview.js`, `mudview.js`, `hitfeelview.js`, `motionblurview.js` | effect sprites, blood and mud decals | canvas / data textures |
| `crowdbatch.js`, `arenaview.js`, `executemark.js`, `generalmark.js`, `perilmark.js`, `battleguide.js`, `levelmode/markers.js` | markers and crowd sprite sheets | canvas textures |

Count: `grep -c "new THREE.(CanvasTexture|DataTexture|Texture|CubeTexture)"` finds 117 sites in 73 modules.

## 5. What the official look loads

The official look is `PROBE_LITE_LOOK` (`looks.js OFFICIAL_LOOK_ID`) with the open air of `env/`. Its pictures are all procedural (section 4:
noise, sky table, terrain, leaves, steel cube). The one file it can load is the `skyball-photo` scenery variant (`scenery.js` preset
`photo-foothills`; `render.js:500` hides the look's dome under it): `skyball/<photo>/band`, `skyball/<photo>/sky` and `skyball/photo-meta`,
for the places mapped in `SKYBALL_PHOTO_PLACES` (meadow, plain, valley). Level Mode's storms add `stormsky/*`. The sounds, menu pictures and
music are the same for every look.
