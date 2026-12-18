# Mac lane 4 (flagship places): the ranking, what each place got, and what it needs

Branch `mac/flagship`. Captures: `~/Documents/unix_workspace/aw-logs/flag/before/` (`bare`: the game as it drew a staged place
before this lane, the viewer's slab; `l0`: slice L0's stage, undressed) and `.../flag/after/`.

## What changed in the game

Before this lane the live game never stood `PlaceStage`: every place the parity look does not draw (24 of 29) showed the viewer's
flat slab in the look's fog. `ShowcaseDirector.StandStage` now stands it for each of them, and for the field and Sarhu while the
dressing is on; the slab and the viewer's own land hide under it, the arena's recorded features stay. A place with a kept tuning
file is stood on its retune too.

## The ranking (how often seen x how bad it looked)

Seen = Battle Mode levels (33) + Duels. Bad = the `bare` capture.

| # | Place | Seen | Before | First pass |
|---|---|---|---|---|
| 1 | mobei | 3 levels | slab in dust fog | Terrain, dust layers, grass; gers and carts |
| 2 | jiangnan | 2 | slab | paved square, canal carved past the floor, white-walled, dark-tiled houses with horse-head gables, hump bridge, sampans |
| 3 | hospitallerFort | 2 | slab | gravelly sand, sea, Rhodes limestone bastion with breach rubble |
| 4 | carrhae | 2 | slab in dust | mud-brick village, trunks |
| 5 | plain | 2 | slab | Terrain, grass, trunks |
| 6 | pearlRiver | 2 | slab | its land, paddy water, Jiangnan village |
| 7 | subway | 1 | green slab | hall: ceiling, columns, track pit, 4 lamps, no cover |
| 8 | stadium | 1 | green slab | ring apron and ropes, four tiered stands, truss, 4 lamps, no cover |
| 9 | port | 1 | green slab | container stacks, gantry cranes, quay, sea, lamp masts, no cover |
| 10 | town | 1 | slab | Maidstone's square: timber-framed houses facing in, church tower, stalls, carts, well |
| 11 | pyongyang | 1 | slab | snow, frozen river, city wall, gate pavilion, hanok |
| 12 | edoMansion | 1 | slab | snow, Kira's mansion, compound wall and gate, lanterns |
| 13 | coastFort | 1 | slab | sand, sea, Zeelandia's bastion (stone, brick top), brick houses, ships |
| 14 | cajamarca | 1 | slab | packed earth square, kallanka halls with trapezoid doors, usnu |
| 15 | catalaunian, agincourt, cerignola | 1 each | slab / L0 land | wagon laager; Village + baggage; masserie and vines |
| 16 | field, sarhu | 4 / 2, viewer-drawn | the web's stylised land | kept as drawn (`ShowcaseDirector.RestageDrawn` off): the stage's grass read paler than the drawn field |
| 17 | sengoku, colosseum | 3 + Duels | already finished (forest, arena) | unchanged |
| 18 | meadow, coastVillage, ring | Custom only | slab / ring | village, fences, haystacks; fishing beach; ring unchanged (tournament) |
| 19 | stage, dunnottar, lastgate, pyongyangtown, canaltown | Story, on hold | slab | yard, ruin, castle gate, hanok square, canal town |

## Cost (pc tier, Tracking shot, UnityStats in the editor)

The dressing is cheap: 5 to 140 renderers, 0.2k to 5.8k triangles a place, SRP Batcher and instancing on, at most 4 unshadowed lamps.
The frame's triangles are the grass: e.g. Maidstone 282 draw calls / 22.6M triangles, Jiangnan 222 / 13.9M, Pyongyang 273 / 6.2M, port
225 / 0.11M, stadium 125 / 0.08M; L0's land places were already 97M at Agincourt (pc). A place without its own land grows 0.4 of a land's
grass, times the family's phone GrassShare on the phone. Phone-tier numbers were not captured (no Unity slot): run
`PlaceStills.ContactSheet -placeTier phone -placePasses after` to get them.

## Open (look)

- Fixed 2026-12-13: the stood ground's blue-violet cast and white glare (the layer tint was sRGB over a linear mean; `PlaceGround.Layers`),
  which was also the dust places' wall; the halls' darkness (`HallExposure` +1 EV, lamps by height). The -1 EV is gone (`StageExposure` 0).
- Grey stone and paving still read cool under the open sky's ambient (Jiangnan): the Field family's sky ambient, not the ground.
- The meadow's own look ("heavy" weather, warmth -0.27, saturation 1.25) renders almost without red: broken before this lane too.
- Fixed 2026-12-13 (round 3): the stood places' white grass (PlacePlants: sRGB over a linear mean, then SetColor linearised it again; clear texels in the
  mean); mobei's gers and wagon ring, carrhae's village, beehive houses and baggage moved behind the fight where the cameras look (they stood off its ends);
  carrhae's ground a dry steppe (it drew a white salt flat). Proofs 1, 3, 6, 7.
- FX6 the ring's shadow: the ring's override lifts the field's 7-degree sun 33 degrees (proof 8). The men cast hard shadows now; the sky goes cooler
  with the higher sun (the air's sky follows the sun), so the ring reads less golden. Lower ambient was not needed.
- The plain: its own colours (`PlaceDress` plain row) barely move it: the land's near map draws its yellow; wants a look at its map, not its tint.
- Jiangnan: no change this round (both sides already dressed); the cool walls are the sky ambient above.
- Round 4 (2026-12-13): the plain moved to the Field family (plan-table change, proof 10); Town places' ambient keeps 45% of its colour (jiangnan's lavender
  walls; field and pyongyangtown pixel-identical, proofs 11, 11b); everything off the fight's ends moved behind its far side (proofs 12, 12b); the
  men's fog moves half the sun's way from the root's (the plain's orange far ridges, proof 13; the field root unchanged).
- Rounds 5 and 6 (2026-12-13/14): the Night family is built (port the root; subway, stadium, port; proof 15); the stadium's floods aim at the ring
  floor over a concrete floor, the port's sodium masts stand at the fought area's corners (proofs 17, 17b); the stood grass is budgeted (16 m reach,
  fuller near tufts, PC share 0.06: plain 4.79M triangles a frame, pearlRiver 4.24M, meadow 4.56M; proof 16); a weather's warmth is held to +-0.1
  (the meadow's heavy grade no longer teal) and the fog keeps no magenta (the far ridges; proof 18).
- Round 7 (2026-12-14): the stadium's floods at half over a darker floor (proof 19). A second pass (the places whose first pass stood behind the
  cameras): Cajamarca's halls front the square (proof 20), the fishing beach's huts on the far crest (proof 21), Kira's mansion fronts the fight (proof 22).
- Round 8 (2026-12-14): Kira's mansion under snow-laden roofs with lit shoji, verandah and stone lanterns, the far wall and gate in view
  (proof 23); Pyongyang's gate passage open on the hanok street beyond (proof 24; pyongyangtown's pavilion opens too); Zeelandia's town on the far
  side's -x half (proof 25). Left: the shoji read cream rather than amber under the snow weather's cool grade; the lit-panel material is URP Lit with
  _EMISSION, so a player build must keep that variant (it is made at run time). Story places on hold.
- Round 9 (2026-12-14): the shoji amber (proof 26): a saved material, `Places/Resources/PlaceShoji.mat` (`PlaceLookBuilder.BuildShoji`), URP Lit with
  _EMISSION kept (RealtimeEmissive), so a player build holds the variant; `PlaceShojiTests`. Catalaunian: the laager drawn in to 6 m past the far side
  with Attila's camp of tents inside (proof 27). Agincourt: the archers' stakes in two rows along the far side (proof 28).
- Round 10 (2026-12-14): the Hospitaller fort's wall in honey limestone with a weathered foot, cordon, merlons and gardjolas, the town and its
  domed church inside the walls on the far side (proof 29; the church shows over the parapet in the tracking shot's left, the houses only from higher
  up); Pearl River's soil a paddy-bank brown in place of the laterite maroon (proof 30). PC Tracking: hospitallerFort 0.50M triangles, pearlRiver 4.24M.
- iPhone target darker than the Mac (2026-12-14, the iPhone lane's report): the cause was URP Terrain/Lit, not the textures, the sky cap or the probe
  guard. With normal-mapped layers (_NORMALMAP) and no instanced per-pixel normal, URP builds the ground's frame per vertex and sets its vertex ambient to
  zero; on mobile the URP asset's SH evaluation (Auto) is per vertex, so the ground got no ambient (Kira's night snow near-black, the town's square
  dark). Measured on the iPhone target: the layers' means equal the Mac's; dropping the layers' normal maps, or the fix, brings edoMansion and town to
  the Mac's frame; DXT5nm-style normal encoding did not. Fix: `PlaceStage.TerrainMaterial()` turns on `_TERRAIN_INSTANCED_PERPIXEL_NORMAL` (proof 31; the
  PC frames unchanged). Round 11 closed the build risk: the stage draws a copy of `Places/Resources/PlaceTerrain.mat` (`PlaceLookBuilder.BuildTerrain`,
  per-pixel normal and _NORMALMAP on), tested with the iPhone strip.
- Round 11 (2026-12-14): Pearl River's walls white and soil warm (proof 32): the lavender was the open sky's blue fill, which only Town places desaturated;
  `PlaceDress.PaleWalls` now gives a whitewashed village the Town places' 45%. The Hospitaller fort's town and church belfries over the parapet in the
  Tracking shot (proof 33): the wall 16 m further back over a glacis, the town on terraces; the ground a touch warmer.
- Round 12 (2026-12-14): the Hospitaller fort's houses have Maltese fronts (deep-set windows, stone sills, green or brown shutters, a gallarija on
  some) and the curtain stands at 9 m to the bastion's 12, so the town shows over it in both shots (proof 34); the dome is still above the Tracking
  frame. Across the 29-place sheet the weakest were the Last Gate (its Wide shot a white veil), Dunnottar (bare grass, no castle on its headland) and
  the plain (empty grass in both shots). The Last Gate is fixed (proof 35): `PlaceDress.HazeGain` 0.35 thins its open-air mist so the curtain and the
  men read through it. Open: the Last Gate draws 16M triangles in Tracking (its wood's planting, before this round) and sengoku 89M, both over 5M.
- Round 13 (2026-12-14): the triangle budget. Sengoku's wood 89.0M to 4.96M in PC Tracking (Wide 105.9M to 5.65M); the wood battle on its own
  (ShowcaseCapture duel-sengoku, look 5) 83.6M to 4.82M Tracking, 104.7M to 5.66M Wide; the Last Gate 16.2M to 3.89M (proofs 36, 37). How: trees and
  understorey by distance from the cameras (`ForestLook.FullTrees/ThinFrom/ThinFar`), lighter selves made at load by `ShowcaseForest.ThinParts` (one
  needle card in N, grown to keep cover; "id~N" in a model spec), a lighter self casting each crown's shadow, the wood's grass a share by ring
  (`ForestLook.GrassKeep`), roots only near a camera; stood places' trees thinned the same way and their rocks cast only within 16 m. Cost: the wood
  reads thinner and brighter (crowns sparser, more floor showing); its numbers are all ForestLook values, so a look pass can buy density back.
  Dunnottar dressed (proof 38): the red conglomerate stack across the cleft, the roofless tower house, palace quadrangle, chapel and curtain on it, the
  sea below. The plain (proof 39): a farmyard (byre, haystacks, fence), two lone trees, a cart track. The ring (proof 40): stands and a seated
  crowd on three sides and a floor round it, stood by the director for the viewer's own ring.
- Round 14 (2026-12-14): the wood's look back (proof 41, before / round 13 / now). On the PC, trees, young trees and small firs past
  `ForestLook.ImpostorFrom` (22 m from a camera) are impostors: three crossed cards each, their colour and normals baked at load from the wood's own
  Poly Haven models (Hacs/Showcase/Forest's HacsBake pass) and drawn on Hacs/Showcase/ForestImpostor (the same light, wind and a cut shadow). Nearer, every
  needle is kept: the whole model within `FullTrees` (14 m), the asset's far self beyond; ferns and shrubs whole to 18 m; the grass's shares raised.
  Sengoku 9.29M in PC Tracking (Wide 12.9M), the wood battle 8.90M Tracking (12.6M Wide); the phone keeps round 13's numbers (`FullTreesPhone`,
  `GrassKeepPhone`). Dunnottar's wall-heads broken in ragged steps (proof 42).
- Round 14b (2026-12-14), edoMansion 32% brighter on the iPhone target than the Mac (the iPhone lane's w3p sweep, round 8). Three causes, each fixed where it
  starts (proof 43; the 29-place phone sweep on both targets now within 6%, edoMansion 66.5 vs 66.6):
  - The Dust sky's HDRI (kloofendal) has its sun at 117,248, past a half float. On the iPhone (ASTC HDR, half-float shaders) the reflection probe's take of it
    and its blur went infinite and NaN; the take was left out and the place kept a sky-only ambient. `SkyHdrClamp` holds HDR skies at 1,000 on the iPhone
    import only (60,000 still went NaN in the blur). Cost: mobei and carrhae 5-6% brighter on the phone than the Mac, the part of the sun the PC's probe blur
    leaks into its ambient (against `HarmonicsOf`'s own rule that the sun is the direct light's). The hub's call: stop that leak on every target too?
  - The probe's picture is now the director's own half-float cube (`ProbeTarget`), cleared when made, on a new place's first take and after a blown take; a
    take more than 1% NaN counts as blown. Before, the picture (B10G11R11 on the iPhone, half on the Mac) was carried from place to place as the scene's mirror,
    so one bad take spoiled the next places' (the sweep's edoMansion after cajamarca, then mobei, catalaunian, carrhae).
  - With the probe off, URP Terrain/Lit on the iPhone target was lit by a stale green-white ambient under Trilight. `ApplyAmbient` now gives Trilight's own
    harmonics as Custom (cleared first: an equal assignment is not sent on). The Mac draws the same as before.
- Round 15 (2026-12-14):
  - The sun leak, stopped on every target. `SkyHdrClamp` (version 3) now holds every HDR sky at 1,000 on every import, not on the iPhone's
    only. On the PC, mobei's ambient from above went from 4.1 to 3.1 and carrhae's the same. The Dust root light was re-stored (4.278 to
    4.204), and Mist and Field moved under 5%. The visible sky, bloom and steel were checked in the before/after (proof 44): no place had its
    sun disc in frame, and no place lost highlight pixels. Colosseum is unchanged to the pixel. Mobei and carrhae on the Mac's phone are now
    1.0% and 0.6% from the iPhone target.
  - The 29-place phone sweep on both targets: every place within 2.0% (sengoku the most), edoMansion 66.7 vs 66.5, and no NaN.
  - A blown or NaN probe take is now taken again at once, up to `ProbeRetries` (3) times a place, live sliced takes included.
    - Before: the take was left out and nothing was due for seconds. On the iPhone target, edoMansion's one take after colosseum came back
      NaN whole while the next was sound, so the capture drew on the look's colours, 58% dark.
    - The retry count is reset on each new place, so one bad place does not leave the next without a probe.
  - The wood's Wide (proof 45): impostors from 18 m (were 22), and the far grass and small plants thinned.
    - Sengoku PC: Tracking 9.23M to 5.89M, Wide 12.8M to 8.24M.
    - The wood battle measured 7.95M stood.
  - The three weakest places from a fresh contact sheet: the port, the subway and the stadium, the Night family. All three had one cause:
    `Hacs/Showcase/Forest`, the shader the place kit is drawn in, had no additional-light keywords. Only the floor (Terrain) and the men
    (URP Lit) took the lamps, so every container, crane, wall and stand drew black.
    - The shader now has `_ADDITIONAL_LIGHTS(_VERTEX)`, `_ADDITIONAL_LIGHT_SHADOWS` and `_CLUSTER_LIGHT_LOOP` (the phone renderer is
      Forward+).
    - Daylight places are unchanged (nothing else moved in the PC sheet).
    - The subway is now a lit platform (25 to 154 mean). The stadium's ropes and posts take the floods.
  - The port (proof 46):
    - The container stacks stood on the near side, behind the cameras. They are now two rows across the far side and three down each flank,
      none at a mast's foot. The cranes moved back 4 m to the quay.
    - The near masts aim past the fight at the far stacks, with a 110-degree cone and 48 m reach.
    - The containers now read in colour, but dimly at 25-30 m under the night fog. Still the weakest of the three.
- Round 16 (2026-12-15): the hub's Agincourt battle in the Windows player (w4t) showed a washed-out empty field. There were two causes.
  - The battle camera (fixed in `ShowcaseDirector.PlaceShot`).
    - The duel shots framed the first red man and his nearest foe. At Agincourt those two stood 40 m apart.
    - So the tracking shot aimed at the empty ground between the armies from 55 m off: it stood off by the whole field's spread, which is 37 m.
    - The close shot framed one pike's end.
    - Now, in a battle (more than two men), the shots frame the nearest pair of foes. The pair is held until another pair is 1 m nearer.
    - While no pair is within `EngagedGap` (10 m), the shot is the wide view of both armies.
    - The tracking shot now stands off by the men within `LocalReach` (8 m) of that pair. Duels are unchanged.
    - Proof 47.
  - The place, in the sim; not changed here.
    - `Sim/Core/Game/Frames/HrplHeaderRecords.cs:127` `PlaceDrawn` passes only ring, field, sarhu and sengoku.
    - `:219` writes an empty place for any other place.
    - So a live battle's header names no place at Agincourt, Catalaunian, Mobei, Carrhae and the rest. In the viewer, `ArenaView` and
      `PlaceView.Build` draw a bare land, and the director stands no stage and applies no place look.
    - That gives no grass, no dressing and no overcast sky, only the default washed haze.
    - The same fault shows at Mobei, Carrhae and Catalaunian (proof 48).
    - The fix is the hub's: send the level's place in the header for every place the showcase stands, `PlaceLevels.Keys`.
- Round 17 (2026-12-16): in a battle (more than two men) the shots stand clear of the men. Fixed in `ShowcaseDirector`.
  - The problem, at Agincourt: round 16's nearest-foes close shot stood among the archers, with a banner across the lens and a man's arm
    in the frame.
  - The lens stays outside every man's reach plus the near plane: `FootReach` 1.8 m, `MountedReach` 3.2 m, `OverMan` 3.2 m.
    - It is pushed out from the deepest man first.
    - Then it is drawn back from the aim a metre at a time.
    - Only then is it lifted.
  - A man standing in the line of sight turns the shot about the aim (20, 40 or 60 degrees either way), or else lifts it.
  - The close shots stand at least 1.9 m over the ground.
  - Depth of field: the focus stays on the pair's midpoint. Every battle shot stops down to f/8 at the least. The close shots use a 50 mm
    lens.
  - Proofs 49 (Agincourt) and 50 (custom500: no regression; its own close shot also had a man in the lens before).
  - P-PLACE had not reached pilot-next (ed8397b5), so the doubled-obstacles check was not done.
- Round 18 (2026-12-16): the battle camera's main-thread cost. Fixed in `ShowcaseDirector` and the new `ShotGrid`.
  - The cause: round 17's pair search, clearance and line-of-sight checks scanned all the men every frame (about 2 ms a frame at
    custom500, worst 13-57 ms).
  - `ShotGrid` is the viewer's own level grid (up to 64x64 cells, at least 4 m each), built once a frame with no allocation after the
    first. The pair search, the local spread, the clearance and the line of sight now look only at the cells near the pair or the lens.
  - The pair, the spread and the clearance are re-worked every `ShotEvery` (5) frames, or at once on a cut or when the pair is lost; the
    lens eases between. The check that keeps the eased lens out of the men still runs every frame, through the grid.
  - No per-frame allocations in the shot code (the turn angles are a static array).
  - `ShotMeter` times `PlaceShot` and logs "[shotcost]" every 10 s.
  - Mac release player, custom500, 3 runs of 60 s: camera 1.95-2.41 ms mean before, 0.113-0.122 ms after; p50 17.1-18.1 ms before,
    14.4-15.6 after; p95 23.5-25.3 before, 20.9-22.6 after. The sim speed did not change on the Mac (0.33-0.40x before, 0.31-0.33x after).
  - Proof 51: the round 17 framing is kept (Agincourt about 0:10, 0:30 and 0:45; custom500 about 0:20 and 0:40).
- Round 19 (2026-12-16): three look faults from the hub's w4x stills. Fixed in `ShowcaseDirector`, `PlaceLookApplier`, the mote shader.
  - The smear at custom500. The camera's motion blur reads the last frame's view, and the battle lens made large steps: cuts
    (`SetShot`, the live watch's shot changes), the eased swing to a new pair, the clearance's hops, and the pair's line turning.
    - The blur is now off for any frame that is a cut or whose lens step is over `BlurStep` (2 degrees). A battle's blur is
      `BattleBlur` 0.25 and `BattleBlurClamp` 2% of the screen.
    - A new pair more than `CutAway` (8 m) from the aim, a change between the wide and the pair's shots, and a lens target more than
      `EyeCutAway` (10 m) off are cuts.
    - The aim is a spring like the eye. The spread, the clearance's move and the pair's line (`AxisTurn` 25 deg/s) are eased.
      The clearance is kept while it still clears.
    - The lens-step series has no 5-frame period (autocorrelation falls off smoothly).
  - The ashigaru in the lens at custom250. Two causes. The live drama push (`LiveDrama`) ran after the keep-out and pushed the lens
    toward any man's moment; it is off in battles. And in a press the level pushes left the eased lens inside men. Now the lens is
    lifted over the heads of the men whose reach it is in (`LiftOver`), drawn back so it looks down no steeper than `MaxPitch` 35
    degrees, then pushed.
  - The bright dots: the field's motes (8 mm, added, up to 3x white against the sun) landed whole on a pixel when smaller than one.
    `Leaf.shader` now spreads a mote's light by its share of the pixel and caps it at 0.6. The white flecks in the grass are the
    field's flowers, by design.
  - Carrhae washed out. `PlaceLookApplier.Resolve("")` gave the ring hall's data. Its PLACE_LIGHT fog read as an 87 m mist (0.045/m
    extinction) for the volumetric march over the whole frame. An empty place now resolves as the field (`BarePlace`). A bare land
    off the open air is also exposed `BareExposure` (-0.6 stops) down. Mobei, Agincourt and Catalaunian are checked too.
  - Editor proofs, the lens per frame. custom250 (about 5,500 frames): steps over 3 degrees with blur on, 1555 to 0; worst step 177
    to 47 degrees; lens inside a man's reach, 8 frames after (none over 0.5 m). Carrhae (about 6,700 frames): blurred steps over 3
    degrees 831 to 0; lens inside a man's reach 229 frames (149 over 0.5 m, deepest 1.67 m) to 1 (0.10 m).
  - Proofs 52 (custom500), 53 (custom250), 54 (Carrhae, Mobei, Agincourt, Catalaunian).
- Round 20 (2026-12-18): pikes and banner poles in the battle camera's keep-out (the hub's Agincourt 0:31 and a custom500 still).
  - `ShotGrid` now holds each man's long things as segments, from what the viewer draws: the main and off hand's weapon
    (`FrameBuffer.Main`/`Off` tail to tip) where its kind is at least `ShotGrid.LongThing` (1.6 m) long or flies a flag (its kind's name:
    banner, standard, flag, nobori, guidon, pennon). Seen in the runs: longSpear, lance, banner, pike, yari, nagaeYari, pitchfork.
  - The lens keeps `ShaftClear` (0.6 m) plus the near plane from each segment near it, and `ClothClear` (0.6 m) more from a flag's pole.
    The per-frame keep-out (`OutOfMen`) pushes it out from the nearest point, and the clearance found every `ShotEvery` frames must clear
    them too. Only the grid's cells near the lens are read.
  - The line of sight: a long thing of a man other than the pair within `ShaftSight` (0.25 m; more for a flag) of the line, on its near
    part (the lens's side, up to 60% of the way and at least 1.5 m short of the pair), blocks it, so the shot turns.
  - `-hacsShaftsFree` turns it off (the before runs). `[shotcost]` now says how near the lens came to a long thing.
  - Editor proofs, 45 s each, before and after: Agincourt, custom500, Pavia. No frame had a shaft within 0.5 m of the lens in either
    (the hub's moment did not recur in these runs). The nearest: Agincourt 3.17 to 1.75 m, custom500 0.74 to 0.70 m (the clearance),
    Pavia 0.61 to 1.02 m. Camera cost: 0.037 to 0.035 ms, 0.136 to 0.134 ms, 0.047 to 0.049 ms mean.
  - Proof 55.
- Round 21 (2026-12-18): the mouse camera, as the page's (src/main.js 3266-3345, watchcam.js). `MouseCamera` reads the gestures and
  `ShowcaseDirector` applies them.
  - Before, the game had no mouse camera. The left button and the wheel did nothing in play or watching, outside the dev viewer's
    own IMGUI orbit (`ShotKind.Orbit`).
  - A one-pointer drag turns the orbit: yaw -dx * 0.008, pitch +dy * 0.006 (page pixels, y down; Retina counts 2 screen pixels a page
    pixel), pitch held to -0.05..1.3. The wheel zooms by exp(deltaY * 0.002), and with ctrl held (a trackpad pinch) by
    exp(deltaY * 0.015). One notch of the Input System's uniform scroll counts as the page's 100.
  - In play, the drag and wheel go to the follow camera's own `Look` and `Zoom`, which keep the turn a while and ease back. The camera is
    held at 1.6 to 12 m from what it looks at. Input is ignored while the man played is out; Unity has no hand-off yet, so this stands
    in for `handOffHolds`.
  - Watching (a watched duel or battle):
    - A drag or the wheel takes the camera where it stands and pauses the battle's shots.
    - A tap on a man (pickMan's stick figures) follows him. A tap on nobody lets him go. A double tap gives the camera back to the shots.
    - After `IdleSeconds` (6 s) with no input the shots take it back, unless a followed man still stands.
    - Zoom runs from 1.1 m to max(12, the field framed with slack).
    - The shots resume eased from where the mouse left the lens.
  - Click versus drag is P-INPUT's rule, kept in one place (`MouseCamera.IsDrag`, `DragPixels` 14 page px, `TapSeconds` 0.3).
    - A left press let go within 0.3 s and moved 14 px or less is a tap. It never turns the camera, and in play the camera never acts on it.
    - A left move past 14 px is a drag for good and turns the view.
    - The right and middle buttons are the view's only: they turn it from the first move.
    - `ShowcaseDirector.Mouse.Dragging` is there for the left-click attack. A press that starts on the HUD is left to the HUD.
  - Off in batch runs (`MouseInput`), so the proofs and captures are unchanged. `MouseCameraTests` holds the gestures.
  - With the hub's P-INPUT (w5a), `LiveMouse` decides click versus drag and `MouseCamera` reads its numbers (`DragFrom`, `HoldFrom`).
    - In play a tap is LiveMouse's blow, and the camera only turns on a drag.
    - Watching, LiveMouse does nothing and the tap is the camera's.
  - `LiveMouse.OverUi` is the director's `OverUi`. A point counts as over the UI when, under the HUD's or the touch controls' root, it
    is on a button or on an element that draws a background: Keys, Menu, the speeds, the cards. The camera's presses use the same test.
  - The legend's two new rows (J K U Y with a weapon, Click) are in `HudWords` (`keys.armed`, `keys.clickCap`, `keys.click`) with Chinese.
  - With the hub's u-input: the drag test is `LiveMouse.DragFromPx` (the web's 14 CSS px times `DisplayScale`, Screen.dpi / 96) on
    both sides, and the camera's turn rates count page px by the same scale. A 150% display drags past 21 screen px.
- The fought area is never touched: `PlaceStage.Carve` and `PlaceDress.Carve` change heights only past the floor plus
  `PlaceDress.Keep` (EnvLie.Margin + 1 m); `PlaceDressTests.TheStageCarveKeepsTheNearGridsFloor` holds it.
- The dressing (`PlaceKit`, `PlaceDressing`) is look-only: no colliders, no solids, nothing the sim reads; it stands outside
  the floor and its margin (tested), except a hall's ceiling above 3.5 m and floor details under 1.6 m.
- When the baker turns places into authored scenes, `PlaceDress`'s table and `PlaceDressing`'s plans are the look data to carry
  over (they are not in `places/<key>.json`).

## Player-build notes

- ambientCG maps (Grass004, Ground054, Rock030) are not in the player's Poly Haven tables: in a player build the roofs, thatch and
  some ground layers fall back. Either table them or swap for Poly Haven maps (see the asset table).
- Water is URP Lit (a flat sheet); dressing is on `Hacs/Showcase/Forest`.

## Asset Store packs and packages that would clearly help (the owner's step: nothing was downloaded)

The first pass uses only what the project holds: Poly Haven scans (plaster, planks, sandstone, linen, hessian, sand, gravel, mud; the pine, fir,
shrub, fern, grass and rock models), ambientCG Grass004, Ground054, Rock030, and Unity's built-in Terrain. Buildings are PlaceKit's boxes and roofs in
those scans: right in mass, colour and period at fight distance, plain up close. These would lift them, in order of what they buy:

| What | Name, publisher | URL | Size | Price | For |
|---|---|---|---|---|---|
| Package | ProBuilder (Unity) | Package Manager: `com.unity.probuilder` | ~10 MB | free | hand-shaped walls, gates, platforms (D61 names it) |
| Package | Splines (Unity) | `com.unity.splines` | ~2 MB | free | roads, canals, wall runs and fences laid along curves (D61) |
| Package | Terrain Tools 5.3 (Unity) | `com.unity.terrain-tools` | ~30 MB | free | sculpt, erosion, layer-masked detail spraying |
| Trees | European Forests - Realistic Trees (MysticForge) | https://assetstore.unity.com/ (search "European Forests Realistic Trees") | 198 MB | free | broadleaves for Agincourt, the meadow, Mohi, the Last Gate (today every tree is a pine or fir) |
| Towns | Medieval Fantasy Town Village Environment (Infinity PBR) | https://assetstore.unity.com/ (search the name) | 4.3 GB | $65 | Maidstone's timber-framed square, villages behind the fields |
| Castles | Medieval Castle - Modular (Advance Studios) | https://assetstore.unity.com/ (search the name) | 16 MB | free | the Last Gate, Dunnottar, curtain walls |
| Korea | KHS Naganeupseong Walled Town; KCISA Hwaseong Fortress Gates | https://assetstore.unity.com/ (search the names) | 847 MB; small | free | Pyongyang's wall, gate pavilion and hanok |
| Japan | Japanese Village Kit (Edo Factory) | https://assetstore.unity.com/ (search the name) | 470 MB | $10 | Kira's mansion, Edo |
| China | Three Kingdoms City (IGDMaster) | https://assetstore.unity.com/ (search the name) | 778 MB | $48.88 | the Zhejiang water towns |
| Water | Stylized Water 3 (Staggart Creations) | https://assetstore.unity.com/ (search the name) | 59 MB | $50 | the sea, canals, paddies, the frozen river (today: a flat smooth sheet) |
| Port | Realistic Modular Container Port Environment (MoslemAlipour-Studio) | https://assetstore.unity.com/ (search the name) | 2.9 GB | $29 | Yokohama |
| Subway | Modular Subway Station (Ata Khani) | https://assetstore.unity.com/ (search the name) | 817 MB | $14.99 | the New York platform |
| Arena | Boxing Arena - Game Level (Marpa Studio) | https://assetstore.unity.com/ (search the name) | 491 MB | free | Saitama Super Arena |
| CC0 | Poly Haven: thatch, roof tiles, cobblestone, brick, asphalt, snow, sea HDRIs; ambientCG roof tiles and snow | https://polyhaven.com, https://ambientcg.com | ~20 MB a set at 2K | free (CC0) | replaces today's stand-ins (thatch is Grass004 tinted, tiles Rock030 tinted, snow plaster tinted, brick sandstone tinted) |

Sizes and prices as PLAN-PLACES.md section 4 read them on the Asset Store pages on 2026-12-11.
