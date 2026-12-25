# Third-party assets

All under `Assets/ThirdParty/PolyHaven/<id>/`, from Poly Haven (https://polyhaven.com), licence CC0 1.0 (public domain; no attribution required, given here for the record).
The models were downloaded as glTF (2K textures) and made ready by `Tools~/polyhaven-prep.mjs` (meshes as `.bytes`, the trees' needles thinned; `_far` files are the trees as they stand far off).
The ground textures were converted from PNG to JPEG. Used by the flagship's wood (`Assets/Hacs/Viewer/Showcase/ShowcaseForest.cs`).

| Asset | Kind | URL |
|---|---|---|
| pine_tree_01 | model | https://polyhaven.com/a/pine_tree_01 |
| fir_tree_01 | model | https://polyhaven.com/a/fir_tree_01 |
| pine_sapling_medium | model | https://polyhaven.com/a/pine_sapling_medium |
| fir_sapling_medium | model | https://polyhaven.com/a/fir_sapling_medium |
| fir_sapling | model | https://polyhaven.com/a/fir_sapling |
| fern_02 | model | https://polyhaven.com/a/fern_02 |
| shrub_02 | model | https://polyhaven.com/a/shrub_02 |
| grass_medium_01 | model | https://polyhaven.com/a/grass_medium_01 |
| grass_medium_02 | model | https://polyhaven.com/a/grass_medium_02 |
| tree_stump_01 | model | https://polyhaven.com/a/tree_stump_01 |
| root_cluster_01 | model | https://polyhaven.com/a/root_cluster_01 |
| pine_roots | model | https://polyhaven.com/a/pine_roots |
| dead_tree_trunk | model | https://polyhaven.com/a/dead_tree_trunk |
| rock_moss_set_01 | model | https://polyhaven.com/a/rock_moss_set_01 |
| forest_ground_04 | texture | https://polyhaven.com/a/forest_ground_04 |
| mud_forest | texture | https://polyhaven.com/a/mud_forest |
| farm_furrows | texture, changed: cut to its furrows and made to tile along them (`Tools~/textures/furrows.py`) | https://polyhaven.com/a/farm_furrows |
| wet_plough | texture, ours: made by `Tools~/textures/wet_plough.py`, no third party (it stands among the scans for the loader's sake) | - |
| snow_02 | texture, changed here: the scan's dents and dark creases taken out of colour and normal, low wind ripples put in the normal | https://polyhaven.com/a/snow_02 |
| snow_03 | texture | https://polyhaven.com/a/snow_03 |
| brown_mud_leaves_01 | texture | https://polyhaven.com/a/brown_mud_leaves_01 |
| misty_pines | HDRI (4K) | https://polyhaven.com/a/misty_pines |

The Colosseum flagship (slice C1, `Assets/Hacs/Viewer/Showcase/Colosseum/`): 2K JPEG maps (colour, normal GL, AO/roughness/metal) and one 4K HDRI, downloaded as they are from Poly Haven (CC0), nothing converted.

| Asset | Kind | URL |
|---|---|---|
| sand_01 | texture | https://polyhaven.com/a/sand_01 |
| aerial_beach_01 | texture | https://polyhaven.com/a/aerial_beach_01 |
| gravelly_sand | texture | https://polyhaven.com/a/gravelly_sand |
| sandy_gravel_02 | texture | https://polyhaven.com/a/sandy_gravel_02 |
| large_sandstone_blocks_01 | texture | https://polyhaven.com/a/large_sandstone_blocks_01 |
| sandstone_blocks_05 | texture | https://polyhaven.com/a/sandstone_blocks_05 |
| white_sandstone_blocks_02 | texture | https://polyhaven.com/a/white_sandstone_blocks_02 |
| sandstone_cracks | texture | https://polyhaven.com/a/sandstone_cracks |
| painted_plaster_wall | texture | https://polyhaven.com/a/painted_plaster_wall |
| rough_plaster_broken | texture | https://polyhaven.com/a/rough_plaster_broken |
| rough_linen | texture | https://polyhaven.com/a/rough_linen |
| hessian_230 | texture | https://polyhaven.com/a/hessian_230 |
| weathered_planks | texture | https://polyhaven.com/a/weathered_planks |
| brown_planks_03 | texture | https://polyhaven.com/a/brown_planks_03 |
| kloofendal_43d_clear_puresky | HDRI (4K) | https://polyhaven.com/a/kloofendal_43d_clear_puresky |
| medieval_red_brick | texture | https://polyhaven.com/a/medieval_red_brick |
| kloofendal_48d_partly_cloudy_puresky | HDRI (4K) | https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky |
| wasteland_clouds_puresky | HDRI (4K) | https://polyhaven.com/a/wasteland_clouds_puresky |

# Third-party code in the Unity port

Code derived from others' work, with the notices its licences ask to be kept. Adopted with the user's approval (PARITY D26, 2026-12-05).

## fdlibm, as ported in V8 (`Assets/Hacs/Sim/Core/Foundation/V8Ieee754.cs`)

A C# port, operation for operation, of V8's `src/base/ieee754.cc` (V8 12.4, as in Node 22.23.5): sin, cos, tan, asin, acos, atan, atan2,
exp, log, log2, log10, cbrt, tanh (with expm1) and pow. V8's file is its port of Sun's fdlibm (log2, cbrt and k_log1p from FreeBSD's msun,
which carries the same notice). Written for the port from the published algorithms and proved bit for bit against Node
(`Tools~/golden/v8ieee.mjs`); no V8 or fdlibm file is copied into the repository. The Viewer's `Armour/Loft/V8Math.cs` calls it.

fdlibm's notice:

```
Copyright (C) 1993-2004 by Sun Microsystems, Inc. All rights reserved.

Developed at SunSoft, a Sun Microsystems, Inc. business.
Permission to use, copy, modify, and distribute this
software is freely granted, provided that this notice
is preserved.
```

V8's notice (BSD-3-Clause), for its changes to that code:

```
Copyright 2016 the V8 project authors. All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are
met:

    * Redistributions of source code must retain the above copyright
      notice, this list of conditions and the following disclaimer.
    * Redistributions in binary form must reproduce the above
      copyright notice, this list of conditions and the following
      disclaimer in the documentation and/or other materials provided
      with the distribution.
    * Neither the name of Google Inc. nor the names of its
      contributors may be used to endorse or promote products derived
      from this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR
A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT
OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

## Math.hypot, as V8 computes it (`Assets/Hacs/Sim/Core/Foundation/JsMath.cs` Hypot)

The algorithm of V8's Torque builtin `MathHypot` (`src/builtins/math.tq`: the arguments divided by the largest, squared and summed with Kahan
compensation), under the V8 BSD-3-Clause notice above.

## Noto Sans SC, the menus' Chinese font (fetched, not stored: `Tools~/setup-cjk-font.mjs`)

Noto Sans CJK, Simplified Chinese subset (`NotoSansSC-Regular.otf`, `NotoSansSC-Bold.otf`), from github.com/notofonts/noto-cjk at commit 165c01b46ea533872e002e0785ff17e44f6d97d8 (`Sans/SubsetOTF/SC/`), Copyright 2014-2021 Adobe (with Reserved Font Name Source) and Google, under the SIL Open Font License 1.1 (the repository's LICENSE, saved beside the fonts as OFL.txt). SHA-256: Regular faa6c9df652116dde789d351359f3d7e5d2285a2b2a1f04a2d7244df706d5ea9, Bold c6cb5a93abaa9edc8ee7463b7ebb7f42d618d40e6ed2f7a5371c97b0b64767c0, LICENSE 6a73f9541c2de74158c0e7cf6b0a58ef774f5a780bf191f2d7ec9cc53efe2bf2. The fonts are ignored by git (`Assets/StreamingAssets/Fonts/`); a build ships them from there, with the licence. The game loads subsets of them (`NotoSansSC-Regular-Subset.otf`, `NotoSansSC-Bold-Subset.otf`, about 0.9 MB each) made from them by `Tools~/subset-cjk-font.py` (fonttools): the characters the game's own text writes plus the 3,755 level-1 characters of GB 2312 and the punctuation blocks; the glyphs are unchanged.
## Steam Audio 4.8.1 (`Assets/Plugins/SteamAudio/`)

The spatializer of the port's sound (D32): occlusion and reflections over the scene's geometry. Valve Corporation, https://github.com/ValveSoftware/steam-audio , licence Apache License 2.0 (https://github.com/ValveSoftware/steam-audio/blob/master/LICENSE.md; free to use, embed and redistribute, with the licence and notices kept; the release's own third-party notices are in its `steamaudio_unity/THIRDPARTY.md`). The scripts and assets in `Plugins/SteamAudio/` (everything but `Binaries/`) are the Unity plugin's, as released; the native libraries are not in git: `node Tools~/setup-steam-audio.mjs` fetches them and checks each hash (`--check` only verifies).

- Release: https://github.com/ValveSoftware/steam-audio/releases/tag/v4.8.1 , asset `steamaudio_unity_4.8.1.zip` (138708392 bytes), SHA-256 `9b7e3689561670e6b4b8e0c579a2d951bb4a0589f7d46c23bc9df923d62940f0`; inside it `steamaudio_unity/unity/SteamAudio.unitypackage`, SHA-256 `a080b5c967a031e3109c6c922e1c83d21b4ae0fe3e9fa72bce941e20f3e965e2`.

| File (under `Assets/Plugins/SteamAudio/`) | Bytes | SHA-256 |
|---|---|---|
| Binaries/Windows/x86_64/phonon.dll | 52938752 | `957e8667d9d5b0e532334ec744c8897c9c09c4ec895d51a4a3faa3c8b033a2af` |
| Binaries/Windows/x86_64/audioplugin_phonon.dll | 168960 | `90aa3e56f459308c4b39ff16bd87f447e8b9f3af35f23106180d0696dcd0064f` |
| Binaries/Windows/x86_64/TrueAudioNext.dll | 1772032 | `44e94a5de6345ffb2968fb1781e7edaab3ec3d2c0854f93be0bb581b94c5d48c` |
| Binaries/Windows/x86_64/GPUUtilities.dll | 72192 | `e858bf4514aca48eab762adcecaeda1edeccdddfbe97feb8e67795329b2f37d2` |
| Binaries/iOS/libphonon.a | 7425864 | `91eb951212102d92de54479bef20509007da02754da1e0b161d9d1d4c58f926e` |
| Binaries/iOS/libaudioplugin_phonon.a | 59768 | `45e336e506b005f3c47ce28479882477bc51bb24372a0f3c72405e7c8ec18170` |
| Binaries/iOS/libmysofa.a | 86520 | `069ab72be9a070c82fb8cbaa3ed9a8343d1bdd473a931d3c911e3cea8267add4` |
| Binaries/iOS/libpffft.a | 43664 | `e3752fa62021e52546bc7e35a6e140839280963af34e2bd2a0a3ebfe836d7163` |
| Binaries/iOS/SteamAudioUnityAppController.h | 754 | `2a48319282a88d87e566d4d7564112405482344238f53c4ba70c3c60f7a600ed` |
| Binaries/iOS/SteamAudioUnityAppController.mm | 1122 | `f10219f8b185c6327e59d3d9c145a27fbf74558745ce3ae3fbe442cf4190386f` |
| Binaries/macOS/phonon.bundle/Contents/MacOS/phonon | 25456384 | `31a8a485037a2a8760f746f05f57a34c2958e615bcb1dbe80f6dba8d2153db44` |
| Binaries/macOS/audioplugin_phonon.bundle/Contents/MacOS/audioplugin_phonon | 243760 | `d2712bc1750d43a607923e7493b8680742a97622a192a8adafc3fe43d5d033bb` |

(The bundles' Info.plist and _CodeSignature/CodeResources files are pinned in the script too.) The Windows files were committed before (D32) and are byte-identical to the release's; the iOS and macOS ones were never in git and are the release's, unchanged. Their `.meta` files stay in git, for the GUIDs and import settings; the iOS and macOS metas are the package's own.

## The place families (slice L0, `Tools~/fetch-assets.mjs`)

Fetched by their SHA-256 from `Tools~/assets/place-assets.json`, as published (CC0 1.0: no attribution required, given here for the record).

| Asset | Kind | URL |
|---|---|---|
| Ground054 | texture (2K-JPG) | https://ambientcg.com/view?id=Ground054 |
| Grass004 | texture (2K-JPG) | https://ambientcg.com/view?id=Grass004 |
| Rock030 | texture (2K-JPG) | https://ambientcg.com/view?id=Rock030 |
