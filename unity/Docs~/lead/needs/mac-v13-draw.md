# mac/v13-draw: HRPL v13 (K-ERA) as drawn

Branch `mac/v13-draw` (mac/faces @0e52c272 + mac/units-looks @97aeebb3), with the hub's `origin/unity-port/u-v13` (0b02398c) merged in
(merge, not rebase). Everything is wired to the hub's real fields; there are no stubs. Only Mac folders were changed.

## What is drawn

| v13 field | Where | What it does |
|---|---|---|
| `FighterInfo.FaceColor` (ARGB, 0 none) | `Face/FaceRecord.cs` `FaceTint`, `Face/HeadRenderer.cs`, `Face/HeadPaint.cs` | `FaceTint.Apply` copies it onto his cast (`FaceCast.FaceColor`) when the heads are built. `FaceCast.Tone` is the face colour where he has one, otherwise his skin. A full head's `_Color` and a crowd head's painted vertex colours use that tone in place of the skin. The photo's maps (albedo, normal, relief) are unchanged, so its shading stays and only the tone moves. The hair tint is worked out against the tone, so black hair stays black on a red face. |
| `HorseInfo.Stirrups` | `Render/HorseTackRenderer.cs` | A horse whose rider has no stirrups gets a look made without the `stirrupRing`, `stirrupTread` and `stirrupLeather` pieces (`DrawsPart`). Looks are keyed by (model, stirrups). |
| `HorseInfo.Caparison` | `Horse/HorseCoats.Caparison` (no change needed) | 0 draws none, 1 draws one, 255 keeps the derive (bare destrier or warhorse, even seed). The existing code already did this; it is now covered by a test. |
| `EraExpr.HeadSide` | `FaceLife/FaceExpression.cs` (`FaceExprFrame.HeadSide`, `SetEra`), `FaceRig.BruiseSide`, `HeadRendererFace.ReadExpr`, `Shaders/HacsFace.shader` `_BruiseSide` | Read with `IFrameSource.ReadEraExpr` beside each EXPR record. The rig keeps the last nonzero side. The shader gets 0 (the seeded side, as before), +1 (atlas u > 0.5), -1 (u < 0.5) or 2 (front: both sides full, the brow patch centred). |
| `EraExpr.Out` | `FaceRig` (`Out`, `KnockedOutLid` 1, `KnockedOutMouth` 0.15, `DeadLid` 0.5, `DeadMouth` 0.55), `FaceRig.Mix` | Out 1 (knocked out): lids shut, no blink and no gaze wander. Out 2 (dead): eyes half open, jaw slack. Either way the ten expression weights are zeroed, so an unconscious or dead face has no snarl. |

**The side mirroring.** This was measured on the real lattice head, not assumed. His anatomical left is the head atlas's u < 0.5
(`FaceRig.HisLeftU = -1`), because the head's atlas is laid out as a mirror of the photo image. The Unity mesh is the JS's with z negated (the
head's matrix is S M S), which turns the right-handed JS frame into Unity's left-handed one without a mirror, so the same half stays his left
after the flip. headSide 1 therefore maps to `_BruiseSide` -1, and headSide 2 to +1.
`V13DrawTests.HisLeftIsTheAtlasHalfTheShaderIsGiven_BeforeAndAfterTheZFlip` checks both frames. This assumes the hub's "his left" is
anatomical in the sim's own right-handed frame (please confirm).

**PlayerBuild.** `Showcase/Editor/PlayerBuild.cs` now ships `unity/Assets/Hacs/Pack/faces/manifest.json` (`PlayerBuild.FaceManifest`). The file is on
this branch (K-ERA 5, d24f7a1d). If it were missing, the build would log a warning and fall back to the web's `assets/faces/manifest.json`.

## Studio

`FaceStudio.Pose` has `HeadSide` and `OutKind`. The expression list gained `bruised-left`, `bruised-right` and `knocked-out`, and `dead` is now
out 2 (half-open eyes) where it used to shut the lids. `FaceStudio.GuanYu(faceColor)` is chinese-m2, 45, long beard, black hair, with
#b06c48. `FaceCapture.Sheets -sheets v13` shoots him untinted, tinted, bruised left and right, knocked out and dead.

## Needs (hub)

- None blocking.
- The **neck and body** stay in the cast's skin (`info.Skin = cast.Skin` in the hub's reader), so a red face meets a tan neck. The web did
  the same: its body used skinTone and its head used faceColor. If the owner wants the neck blended, the reader (or a v13 field) would need
  to say how far down the colour goes. The Mac could also feather it in the head shader.
- `HisLeftU` assumes `EraExpr.HeadSide` is anatomical in the sim's own right-handed frame. Please confirm.
- LiveTwinTests failed 4 on u-v13 alone: the hello packets first differed at byte 2, the version byte. They are green after w3h.

## HRPL v14 REBUILT (a man remade mid-bout): the Mac seam

- `Render/FighterRebuild.cs`:
  - `RebuildWatch` compares each man's serial once a frame. A newly opened source starts from its own serials.
  - `FighterRebuilder.RebuildFighter(source, i)` and `Watch(source)` remake a man through the path that first built him: `BodyRenderer.Build`
    (body and armour), `HeadRenderer.Build`, `HandsFeetRenderer.Build` (kit), `HorseRenderer.Build` (look and tack) and `HelmetDresser.Forget()`
    (the helmets rebind from the latest record).
  - `FigureRenderer` (weapons and the arms' drawing state) is not rebuilt, so the arms' state carries across.
  - First pass: the renderers build per fight, so a remake rebuilds the fight's set. A per-man rebuild is the refinement.
- `BattleViewer.cs`: three small lines. It makes the rebuilder in `Open` and calls `_rebuilder.Watch(_source)` at the top of `DrawFrame`.
- **Wired** (after merging `origin/unity-port/w3h-candidate` @b51fd205, which contains 53d290f9): `RebuildSeam.SerialOf` is
  `source.RebuiltSerial(fighter)`, and the tests' fake implements `IFrameSource.RebuiltSerial`. The rebuild also remakes the hub's new
  `MachineRenderer` (shells, exoframes, robot dogs). `RebuiltFrame(i)` and `LiveJsFrames.FighterRebuilt` are not used: a serial check each drawn
  frame is enough, because `Fighter(i)` already returns the latest record. A rebuild therefore lands on the first drawn frame after the packet.

## Proof (`unity/Docs~/lead/proof/mac-v13-draw/`)

All face shots use the studio (`FaceCapture.Sheets -sheets v13`, duel place, night look) on chinese-m2, age 45.
1. `1-guanyu-untinted-tinted-34.jpg`: untinted, tinted #b06c48 and tinted three-quarter. The tone moves to the red-brown, and the photo's
   shading, brows, eyes and stubble stay.
2. `2-bruise-his-left-vs-his-right.jpg`: headSide 1 against 2. He faces the camera, so his left is on the viewer's right.
3. `3-knocked-out-vs-dead.jpg`: out 1 has shut lids and a closed mouth. Out 2 has the eyes half open and the jaw slack (teeth show).
4. `4-stirrups-with-vs-remade-without.jpg` (`V13Proof.Stirrups`): the mounted pilot rider (Mace Sipahi), then remade through
   `FighterRebuilder.RebuildFighter` with `Stirrups = false`. The iron under the boot and the leather are gone. From this side the near
   leg hides most of the iron, so the difference is small. The test (`ARiderWithoutStirrupsHasAHorseLookWithoutThem`) counts the vertices.

## Gate

After merging w3h (pilot-next c11ad869), the full Viewer EditMode run (`-testFilter Hacs.Viewer`, -nographics) was **707 / 707 passed**, with 0 error CS.
The hub's V13EraReadTests passed 6 / 6.
