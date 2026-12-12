> **2026-12-12, the owner (PARITY D52):** places are made the Unity way with ready-made assets, on one shared world system, on varied realistic terrain, at a size that suits Unity; matching the web is not required. Where this plan copies the web, D52 wins.

# PLAN-PLACES: every place at flagship level, as look families (research pass, 2026-12-11)

The source is 515af919 and Unity is `unity-port/pilot-next` @ 60579a82 (Unity 6000.6.12f1, URP 17.6.0). This plan follows the owner's 2026-12-11 decision
(KB intent, "Places are made the Unity way"), D33 (scenery uses Unity's own means, keyed by the sim's place id) and D48 (500 men at 60 fps on the laptop;
Windows and iPhone; every place at flagship level). Read only: nothing was downloaded or bought. The asset facts were read on the Asset Store pages on 2026-12-11.

## 1. Every place: 29 keys and 33 levels

There are 29 place keys in the game (`render.js` builders). 20 of them have a `PLACE_ENV` entry in `env/config.js`, which also holds three variants:
`sengoku.summer`, `field.dawn` and `field.spring`. The other 9 draw themselves (`own`): `render.js PLACE_LIGHT`, `places/*.js`, the town kit and
`levelmode/storm.js`. The levels are the 33 in `scenarios.js SCENARIOS`; level mode adds 3 stages and the Last Gate adds 1 place.
In the table, "°" is the sun's elevation and "vis" the haze's visibility. Sources: `PLACE_ENV` and `PLACE_LIGHT`.

| Key | Kind | What the web's data holds | Levels (date, region) and other modes | Family |
|---|---|---|---|---|
| colosseum | arena | own; dust; 54°; vis 1.1 km in a 26 m layer; sand albedo 0.4 | the Colosseum duels (flagship), bouts, custom | F1 |
| carrhae | desert | dust; 52°; vis 4.2 km; pale sand and flint; swells 1.6 m, ridges 260 m; thorn 760, bunch 160 | carrhae (53 BC, Mesopotamia), hattin (1187, Galilee) | F1 |
| mobei | steppe, gravel | dust storm; 22°; vis 1.5 km; gravel and grit; ridges 420 m; bunch 2300, thorn 40 | mobei (119 BC, Gobi), ainJalut (1260, Jezreel), tumu (1449, Huailai; clear) | F1 |
| plain | steppe, dry upland | clear; 38°; vis 34 km; straw bunch grass over pale earth, stones; mountains 620 m | legion (what-if, 1st c.), otumba (1520, Valley of Mexico); story ch.1 | F1 |
| sengoku | forest, hills | mist (200 m in a 16 m layer); 15°; valley in hills of 170-1250 m; 490 stems close (pine, broadleaf, maple), the ride | sekigahara (1600, Mino), nagashino (1575, Mikawa; summer), shiroyama (1877, Kagoshima; summer) | F2 |
| lastgate | forest edge, walls | mist; 9°; close woods (cover 0.85; broadleaf and pine); wet trodden earth; castle gate | the Last Gate (4 modes: Japan, Europe, China, modern) | F2 |
| field | field | clear evening at 7° (34° under other weathers); vis 18 km; pasture; swells 2.4 m; scarp 440 m; woods 0.4 | thirty (1351, Brittany), pavia (1525, Lombardy; fog), mohi (1241, Hungary; spring dawn mist), nanjing (1659; dawn mist) | F3 |
| meadow | field, hills | heavy cloud; 22°; a village green on a down; pond; wooded ridges 520 m | bouts, custom (none of the 33) | F3 |
| catalaunian | field, downs | clear; 44°; chalk downs rolling 3 m; poppies and cornflowers | catalaunian (451, Champagne) | F3 |
| cerignola | field, hills | clear dusk at 8°; slope, vines, olives 560 | cerignola (1503, Apulia) | F3 |
| agincourt | field (wet) | overcast; wet 1; 14°; flat plough between woods; downs far | agincourt (1415, Artois) | F3 |
| sarhu | hills (cold) | the field's land with a level floor; April thaw; dead grass; pine and larch; 7° | sarhu (1619, Liaodong), byeokjegwan (1593, Korea; fog); story ch.4-8 | F3 |
| pearlRiver | hills (subtropical) | clear; 58°; vis 9 km; red laterite; bamboo, banyan, camphor; paddies | canton (1841), sanyuanli (1841; rain storm, paddies) | F3 |
| pyongyang, pyongyangtown | walls, town, snow | own (`places/pyongyang.js`): stone wall, gate pavilion, streets, frozen river; 7 weathers; PY_NIGHT | pyongyang (1593, Joseon); level mode "The Last Night"; story ch.3 | F4 |
| edoMansion | town, snow, night | own; snow 0.35; moon at 34°; ev -2.8; albedo 0.7 | ronin47 (1703, Edo) | F4 |
| town | town | own; morning at 36°; market square; vis 9 km | rebellion (1381, Kent) | F5 |
| jiangnan, canaltown | town, river | own; thin overcast forenoon; canal; the canal town (town kit) | wokou (1554), qiJiguang (1561, Zhejiang); story ch.2 | F5 |
| cajamarca | town (highland) | own; 17° near sunset; vis 60 km; square and halls | cajamarca (1532, Peru) | F5 |
| coastFort, coastVillage | coast | own; sun 11° or 26° over the sea; sand albedo 0.4; brick fort; fishing village | zeelandia (1661, Formosa); coastVillage: custom only | F6 |
| hospitallerFort | walls, coast | own; dawn at 12°; limestone curtain and breach; sea haze | rhodes (1522), malta (1565) | F6 |
| port | coast, night, modern | own; 2:15 a.m.; sea fog; wind 4 m/s | port (modern, Yokohama) | F7 |
| subway, stadium, ring | indoor | halls (`PLACE_LIGHT`, the probe-lite halls) | subway (New York), pride (2002, Saitama); ring: default duel | F7 |
| dunnottar, stage | walls, coast, indoor, storm | storm at dusk over a black sea (stormsky photos); the test yard's sea cliff, hall and vault | level mode "Memories of Dunnottar", the test yard | F7 |

What Unity already carries from this data:
- `Env/Air/EnvConfig.g.cs`: every `PLACE_ENV` key's sun, air, clouds, weather, grade, night and variants, and the wind of all 29 keys.
- `Land/LandData.g.cs`: the 12 terrain places' land; `EnvLie` gives the sim's fought floor. `Env/Plants/PlantTables.g.cs`: 12 planted places, 13 tree kinds.
- No light or weather of the 9 own places is exported yet.

## 2. The flagships in Unity (pilot-next)

- **The parity look** uses the built-in pipeline. It is the default, and every test runs in it.
- **The showcase** uses URP through the "Showcase" quality level and `Showcase/Pipeline/ShowcaseURP.asset`: Forward renderer, HDR, MSAA 4x, a 4096
  sun shadow map with 4 cascades over 110 m, high soft shadows, SRP Batcher on, GPU Resident Drawer off. SSAO is a renderer feature, and
  `ShowcaseVolumetric` adds a render-graph pass that marches the air through the sun's shadow map.
- The colour space is **gamma** (the parity look's). The packages have no Terrain Tools and no VFX Graph; Shader Graph comes in with URP.

| | Forest (Sekigahara's wood) | Colosseum | Pyongyang |
|---|---|---|---|
| State | V1 and V2 are done and approved | proven at d0c091fd (exe installed); V3f's look (b531408f) is kept, but its close-out chain was never run | parked at P1e e55a586e: kits and the far body only, no place set; its battles are drawn on the field at sunrise ("washed out", HANDOFF-6) |
| Sky | Poly Haven `misty_pines` HDRI (Skybox/Panoramic) or the `MistSky` shader | `kloofendal_43d_clear_puresky` HDRI at exposure 1.6 | none yet; its reference is the owner's snow-temple photos |
| Weather | look 5 "Mist": the air march (56 steps, half-res for 60 fps), the canopy gobo, falling leaves | look 6 "Dust": the march with wisps, `ColosseumDust` puffs, the awning gobo | the web's 7 snow weathers (`PYONGYANG_WEATHER`) |
| Post | Volume: ACES, bloom, colour, white balance, SMH, vignette, grain, DoF per shot; SSAO; exposure adaptation; `mist-look.json` | the same stack, `colosseum-look.json` | - |
| Ground | `ForestFloor`: a 300 m grid on the place's heights (`forest_ground_04`, `mud_forest`, `brown_mud_leaves_01`), worn from the record (`Wear`) | `StoneBuilder` sand (`sand_01`, `sandy_gravel_02`) with the same `Wear` | - |
| Vegetation and props | Poly Haven pines, firs, saplings, ferns, shrubs, stumps, roots and rocks, stood where `PlantTables` plants (+260 tall); 240k instanced grass tufts with LOD rings; `SengokuCamps` (Unity Cloth) | the procedural amphitheatre (`ColosseumPlan`, `ColosseumStone`) in Poly Haven stone, plaster, linen and wood; `ColosseumCrowd` | - |

**Reusable as a preset today:**
- The values and overlays: `ShowcaseLook`, `ShowcaseAir`, `ShowcaseLooks.Fill` (post per look) and `ShowcaseTuning` (JSON by path).
- The effects: `ShowcaseVolumetric`, the `MistSky` shader, `ShowcaseGobo`, `ShowcaseLeaves`, `ShowcaseDust`, `ShowcaseSparks`, `ShowcaseForest.Wear`, `PolyHavenTable`.
- The URP twins of the parity Land, Grass, Crowns, Trunks and Rocks, which already draw every `PLACE_ENV` terrain place in URP. That is the web's
  stylised look, the floor each family slice replaces.

**Baked into one scene:**
- `ShowcaseLooks.ForPlace` is a string switch: sengoku gets Mist, colosseum gets Dust, every other place gets GoldenHour.
- `StandForest` is gated on `Place == "sengoku"` and `StandColosseum` on colosseum; `TuningFileFor` names the two JSON files.
- `ForestLook` maps only pine and fir, and each sky is chosen inside its builder.
- `ColosseumPlan`, `ColosseumStone`, `ColosseumCrowd` and `GladiatorKit` belong to the Colosseum; `SengokuCamps` to Sekigahara.
- There is one URP asset, the PC tier; no iPhone tier exists.

## 3. Families (7)

| Family | Root | Keys | Of the 33 levels | Other modes |
|---|---|---|---:|---|
| F1 Sun and dust | Colosseum (Dust) | colosseum, carrhae, mobei, plain | 7 | Colosseum duels, story ch.1 |
| F2 Wood and mist | Sekigahara (Mist) | sengoku, lastgate | 3 | the Last Gate |
| F3 Open field | Sekigahara's sky, ground and grass in the open, plus F1's GoldenHour field | field, meadow, catalaunian, cerignola, agincourt, sarhu, pearlRiver | 11 | story ch.4-8 |
| F4 Snow and walls | Pyongyang (once finished) | pyongyang, pyongyangtown, edoMansion | 2 | The Last Night, story ch.3 |
| F5 Towns and squares | none; Pyongyang's town builder later | town, jiangnan, canaltown, cajamarca | 4 | story ch.2 |
| F6 Coast and stone | none; F1's sand | coastFort, coastVillage, hospitallerFort | 3 | - |
| F7 Night, storm and halls | none; the showcase's Night look (4 torches) | port, subway, stadium, ring, dunnottar, stage | 3 | Dunnottar, the test yard |

**The rule.** A family is tuned once, on its root, and each place moves from it only by what its data says:
- **From the data:** sun and haze, cloud, weather and fall, the grade (as a difference from the root's own numbers, so the root reproduces itself
  exactly), ground colours (tints over the family's scanned layers), albedo, the height field, the tree stands and woods, the drift and the wind.
- **From the family:** the sky's kind and exposure, the sun's colour response, the ambient, the air march, the base post, the scanned materials,
  the vegetation prefabs, the effects and the tier caps.

**Gaps no flagship covers:**
- Water: the sea and shore, canals, paddies, river ice.
- Night with many local lights (lanterns and torches past 4); snow at night (Edo, The Last Night).
- Rain and wet ground (Sanyuanli, the canal town's showers, Dunnottar's storm); a storm sky (the web's stormsky photos exist).
- Broadleaf, Mediterranean and subtropical trees (oak and ash, olive and vine, bamboo, banyan, camphor): the wood has conifers only.
- Buildings: a timber-framed town, Inca halls, Mediterranean bastions, a Dutch brick fort, junks and ships.
- Interiors: the halls, the subway, Dunnottar's vaults.

## 4. Assets

- **Script** means no account; it can go in a fetch manifest with hashes. **Owner** means "Add to My Assets", then Download once in Package Manager;
  an import script then takes the package from the owner's download cache.
- Licences: EULA = Standard Unity Asset Store EULA (every Asset Store row); UCL = Unity Companion License.
- The URP figures are the page's compatibility table: the newest Unity version listed, and whether URP passes. Mobile is noted only where a page says so.

**Common to all families (Unity-shipped and CC0):**

| Candidate | Publisher | Price | URP and mobile | Licence | Fetch |
|---|---|---|---|---|---|
| Terrain Tools 5.3.4 (erosion, sculpt, Toolbox, heightmap import) | Unity | free | editor tool | UCL | script (manifest.json) |
| Shader Graph "Production Ready Shaders" sample: Lit, Rock, Water (ponds, streams), Weather (rain drops and drips, puddles, ripples, snow), Detail, Decals (wetness) | Unity | free | URP and HDRP | UCL | script (Package Manager sample import) |
| URP 3D Sample, `com.unity.template.urp-sample` 17.3.2 for 6000.6: **Oasis** (photoreal sand, water, fog and vegetation graphs) and **Garden** (a shoin-zukuri night garden: SpeedTree plants, Forward+ lights) | Unity | free | URP; page minimums: iPhone 8 (Oasis), iPhone 6S (Garden) | UCL | script (tarball from download.packages.unity.com) |
| VFX Graph (rain, snow, dust); Shuriken as the fallback | Unity | free | URP; needs compute (Metal has it) | UCL | script |
| Poly Haven: HDRIs (goegap, misty_pines, the kloppenheim nights, moonlit_golf, passendorf_snow, frozen_lake, metro_noord, circus_arena, fish_hoek_beach), textures (sand, brown_mud, aerial_mud, cobblestone, clay_roof_tiles, plaster, brick, asphalt_snow), models (namaqualand boulders, cliffs, quiver trees and searsia shrubs; coastal_cliff and coast_rocks; modular_fort_01; island and jacaranda trees) | Poly Haven | free | any pipeline | CC0 | script (api.polyhaven.com) |
| ambientCG (plaster, roof, brick, ground) | ambientCG | free | any pipeline | CC0 | script |
| Unity URP Terrain, Terrain Sample Project | Unity Technologies | free | URP 6000.3; 2.8 GB | EULA | owner (optional reference) |

**Per family.** Each line is the candidate (publisher): price, URP, size.

- **F1 Sun and dust.** Needs a hard-sun HDRI, dune and gravel ground, arid shrubs and rocks, a dust storm and heat haze.
  - Script: Poly Haven goegap, the namaqualand rocks and plants, the existing sands; the URP 3D Sample's Oasis sand and fog graphs.
  - Optional (owner): Desert Cliffs and Rocks (Highpoly Forehead): $40, URP 2022.3, 1.1 GB. Coast & Dunes Environment - Dynamic Nature
    (NatureManufacture): $60, URP 6000.7 (pack lists 6.6+), DOTS instancing, 5.3 GB; it serves F6 too.
- **F2 Wood and mist.** Needs broadleaf trees for the summer variant and the Last Gate (240 broadleaf with the pines), and a castle gate backdrop.
  - Owner, free: European Forests - Realistic Trees (MysticForge): URP 6000.6.8, 51 trees with LODs and adjustable leaf colour, 198 MB.
    Medieval Castle - Modular (Advance Studios): URP 2022.3, 16 MB.
  - Optional: Forest Environment - Dynamic Nature (NatureManufacture): $60, URP 6000.3.9, 3.4 GB.
- **F3 Open field.** Needs wood edges, meadow flowers, plough mud (Agincourt), olives and vines (Cerignola), thaw grass (Sarhu), subtropical trees
  and paddies (Pearl River), and rain (Sanyuanli).
  - European Forests (above). Script: Production Ready Shaders' Weather, Water and Decals; Poly Haven brown_mud, aerial_mud, and the dry_field
    and ludwikowice_farmland HDRIs.
  - Optional: Meadow Environment - Dynamic Nature (NatureManufacture): $60, URP 6000.3.9. Mediterranean Nature Pack (Daelonik Artworks):
    $59.50, URP 2019.4, 2.0 GB, last updated 2023.
  - Gap: bamboo, banyan and camphor; Poly Haven's island and jacaranda trees stand in.
- **F4 Snow and walls.** From P1's scout (`scratchpad\p1\ASSETS.md`):
  - Owner, free: KHS Naganeupseong Walled Town (URP 2022.3, 847 MB; a 2026 review warns that it imports with Unreal-style shaders),
    KCISA Hwaseong Fortress Gates, KCISA Hwaseong Haenggung.
  - Script: Poly Haven snow maps and HDRIs; the Production Ready Shaders snow; the URP 3D Sample's Garden (a lit Japanese night, for Edo).
  - Owner, for Edo: Japanese Village Kit (Edo Factory): $10, URP 6000.0.67, 470 MB.
  - Fallbacks: Snow Layer Shaders: $15, URP 6000.0. Modular Ancient Chinese City Pack: $4.99, URP not stated.
- **F5 Towns and squares.** Needs a timber-framed English square, a Jiangnan grey-brick canal town, Inca stone halls and canal water.
  - Medieval Fantasy Town Village Environment (Infinity PBR): $65, URP only (6000.6.0), LODs, 4.3 GB. The alternative is Townsmith (Hivemind):
    $79.99, URP 2021.3, 3.1 GB.
  - Optional, for Jiangnan: Three Kingdoms City (IGDMaster): $48.88, URP 6000.0.49, 778 MB.
  - Script: Poly Haven and ambientCG cobblestone, plaster, roof and brick. Water: Stylized Water 3 (F6).
  - Gap: Inca halls, to be built with the Colosseum's `StoneBuilder` and scanned stone.
- **F6 Coast and stone.** Needs the sea, surf and shore, a brick fort, limestone bastions and the breach, a fishing village, and ships.
  - Stylized Water 3 (Staggart Creations): $50, URP 6000.3.15, 59 MB. The page says its features can be disabled to scale down to mobile, and that
    it forces "Simple Shading" on mobile. It brings C#.
  - Script: Poly Haven modular_fort_01, the coastal cliffs and rocks, the beach HDRIs. Optional: Coast & Dunes, Mediterranean Nature Pack (above).
  - Rejected: Crest Water 5 ($240) and KWS Water System URP ($79), which are PC-weighted and cost more than needed; WaterWorks (free, last updated 2022).
  - Gap: junks and ships.
- **F7 Night, storm and halls.** Needs a Forward+ night rig with many lights, a moon, baked probe light (APV) in the halls, the halls themselves,
  a sea in fog, and a storm with rain.
  - Modular Subway Station (Ata Khani): $14.99, URP 6000.3.16, 817 MB.
  - Realistic Modular Container Port Environment (MoslemAlipour-Studio): $29, URP 2022.3, 2.9 GB.
  - Owner, free: Boxing Arena - Game Level (Marpa Studio): URP 2022.3, 491 MB.
  - Script: Poly Haven metro_noord, circus_arena, the kloppenheim nights, the coastal cliffs. The web's stormsky photos are already in `GameAssets/stormsky`.

**Not bought, and why:**
- Sky and weather systems would replace the flagships' tuned sky and air, which is what carries over: Enviro 3 ($80), COZY 3 ($50), Weatherade ($60).
  Global Snow & Rain 3 ($59.99) stays as the fallback if rain and snow cover cost too much to build.
- Volumetric fog packs (AERO free, HAZE $35, Volumetric Fog & Mist 2 $69.98): `ShowcaseVolumetric` already does this.

## 5. Slices

The builders follow the intent's rule: Sonnet for assets and presentation, Opus for L0 (it changes the director), Fable for a family's final look
push only if the owner asks. **The owner reviews each family** on contact sheets of three fixed views per place (hero, mid, wide) at both tiers,
beside the root flagship's same views; a 20-30 s 1080p clip of a recorded fight; and a frame-time table (p50 and p99; 500 men on a battle place).
The verdict is per place: approved or redo.

**L0, the look preset system** (Opus; 3 sessions; about 6 h of the Unity slot). New files under `Assets/Hacs/Viewer/Showcase/Places/`:
- `PlaceFamily.cs`, a ScriptableObject: the sky (Procedural, Mist or HDRI id; tint, exposure, turn), the sun's colour and intensity by elevation,
  the ambient, the haze scale, `ShowcaseAir`, the gobo, a VolumeProfile, the effects by fall kind, TerrainLayers by role, the vegetation map
  (`PlantTables` kind to prefabs, LOD and shadow distance), the props kits and the caps per tier.
- `PlaceLookOverride.cs` (per-place deltas); `PlaceLookTable.asset` (the 29 keys to a family and an override).
- `PlaceLookResolver.cs`, pure C#: the place, the level's weather and variant, and the tier, through `EnvPlaces.Day`, to a `ResolvedLook`.
- `PlaceLookApplier.cs`, which replaces `ShowcaseDirector.ApplyLook`'s switch and `ForPlace`.
- `PlaceStage.cs`. It stands a Unity Terrain (384 m) from `LandData`'s height field with the fought floor baked from `EnvLie` (the sim's), keeps
  the far disc for the ridges, and splats from the near map. It plants trees at `Planting`'s positions through the family map, and draws the
  grass with the forest's instanced batches.
- The editor's `PlaceLookBuilder.cs` and `PlaceStills.cs`. The Mist and Dust family assets made from today's values, and Field from GoldenHour.

Also in L0:
- `Tools~/gen-place-looks.mjs` (with `--check`) exports `PLACE_LIGHT`, `CANAL_TOWN_WEATHER`, `PYONGYANG_WEATHER`, `PY_NIGHT`, the storm and every
  level's `weather`, variant and climate into `PlaceLevels.g.cs`.
- `Tools~/fetch-assets.mjs` fetches Poly Haven, ambientCG and the Unity registry from a hashed manifest, and logs each asset to `THIRD-PARTY.md`.
- Two URP assets: PC (today's) and iPhone (2048 shadows, 2 cascades, STP instead of MSAA, SSAO off, a half-resolution 24-step march, grass at 25%).
  A Forward+ renderer, so the GPU Resident Drawer can be tried on the scenery.
- EditMode tests: every key the game names resolves; the sun and haze equal `PLACE_ENV`; sengoku resolves to `ShowcaseLooks.Spec(Mist)`, colosseum
  to Dust and field to GoldenHour, value for value; the terrain matches the lie within 1 cm over the floor.
- Proof: the flagship stills before and after agree within a small pixel tolerance; a contact sheet of all 29 places' first light (sky, land and
  haze, no props) at both tiers.
- Depends on pilot-next, and on the V3f close-out, so that the Dust family takes the kept Colosseum look.

**The family slices.** Each depends on L0, and its files go under `Showcase/Places/Families/<F>/` (the family asset, overrides, layers, vegetation
map, any family script). Unity time is in hours of the one Unity slot.

| Slice | What | Extra dependencies | Owner assets | Unity time | Sessions |
|---|---|---|---|---:|---:|
| F1 Sun and dust | dunes and gravel, arid plants, the Mobei dust storm, heat haze; 4 keys | - | none (CC0) | 4 | 3 |
| F2 Wood and mist | `ShowcaseForest` made general (any place with woods, every tree kind mapped), the summer variant, the Last Gate's wood and gate | - | European Forests, Medieval Castle - Modular | 4 | 2 |
| F3a Open field, temperate | field (with dawn and spring), meadow, catalaunian, agincourt (plough, wet, overcast); the 500-man battles' budget | F2's tree stander | European Forests (Meadow optional) | 6 | 3 |
| F3b Open field, other climates | cerignola (olives and vines at dusk), sarhu (thaw), pearlRiver (subtropical, paddies, Sanyuanli's rain) | F3a; the rain effect | (Mediterranean optional) | 5 | 3 |
| F4a Pyongyang's place set | wall, gate, town, snow, frozen river, the 7 weathers; it resumes P1's step 6 (D33). This is the flagship root, not a copy | roadmap B7 (walls and works); the P1 kit lane | the KHS and KCISA packs (free) | 8 | 4 |
| F4b Snow at night | edoMansion, The Last Night: moonlit snow, lanterns | F4a, F7's night rig | Japanese Village Kit | 4 | 2 |
| F5 Towns and squares | Maidstone, the Jiangnan water town, the canal town, Cajamarca | F4a's town builder, F6's water | Medieval Fantasy Town (Three Kingdoms City optional) | 6 | 4 |
| F6 Coast and stone | the sea and shore, Zeelandia, the fishing village, Rhodes and Malta | F1's sand | Stylized Water 3 | 5 | 3 |
| F7 Night, storm and halls | the night rig (Forward+, moon, APV), ring, stadium, subway, the port in fog, Dunnottar's storm, the test yard | F6's water | Subway Station, Container Port, Boxing Arena | 7 | 4 |
| Q Tiers and budget | 500 men at 60 fps on the laptop on one place per family; the iPhone tier on the owner's Mac | after F3a; again at the end | Mac and iPhone (roadmap M1b) | 4 | 2 |

**Total: 33 sessions (range 26 to 45), about 60 hours of the Unity slot.** The order is L0, F1, F2, F3a, F6, F3b, F7, F4a, F4b, F5, with Q after
F3a and again at the end. F4a waits on B7 and the engine.

**The first two slices to start:**
- **L0**, because everything rests on it; its first session needs no Unity.
- **F1**, which proves that a flagship's tuning carries to new land with CC0 assets only, so it needs no owner step.
- F3a (the owner's Agincourt case, and 11 of the 33 levels) follows as soon as the owner has added European Forests.

## 6. Owner steps (one block)

1. **Free, "Add to My Assets", then Download in Package Manager:** European Forests - Realistic Trees; Medieval Castle - Modular; Boxing Arena -
   Game Level; KHS Naganeupseong Walled Town; KCISA Hwaseong Fortress Gates; KCISA Hwaseong Haenggung. Optional: Unity URP Terrain sample.
2. **Paid, recommended ($168.99 in all):** Stylized Water 3 $50; Medieval Fantasy Town Village Environment $65; Realistic Modular Container Port
   Environment $29; Modular Subway Station $14.99; Japanese Village Kit $10.
3. **Paid, only if a review finds the CC0 path short ($288.37 in all):** Meadow Environment $60; Coast & Dunes $60; Mediterranean Nature Pack $59.50;
   Three Kingdoms City $48.88; Desert Cliffs and Rocks $40; Snow Layer Shaders $15; Modular Ancient Chinese City Pack $4.99.
4. **Two policy calls:**
   - May Asset Store packs that bring C# be used? Stylized Water 3 does. The lead's 2026-12-05 rule was "no Asset Store code".
   - Asset Store files are kept out of git: the EULA allows shipping them in the game but not redistributing them. They are restored from the
     owner's download cache by an import script, as Steam Audio's library is.
5. **For slice Q:** the Mac and an iPhone (as in roadmap M1b).

## 7. Risks and open questions

- **Gamma colour space.** The project renders in gamma for the parity look's sake. Check URP's iPhone features (STP, APV) in gamma before Q;
  moving to linear would retune every look.
- **The 500-man budget.** P1e measured 48.5 ms of render for 510 men in the live editor at 1080p, against a 16.7 ms frame. The place must stay within
  a fixed share (proposed: 5 ms on the laptop). Test the GPU Resident Drawer and Forward+ on the scenery in L0, and measure in Q.
- **Asset size.** NatureManufacture and the town and port packs are 3 to 5 GB, which matters for the iPhone build and the laptop's RAM. Import one pack
  at a time through the memory gate, and cap texture size per tier.
- **The sim's ground stays exact.** The fought floor comes from `EnvLie` and the arena's works; decoration never adds solids. A test holds the
  terrain to the lie.
- **Pyongyang is parked** until the engine is done (2026-12-07). F4 and F5 come last, and Pyongyang's weathers reach other places only after F4a.
