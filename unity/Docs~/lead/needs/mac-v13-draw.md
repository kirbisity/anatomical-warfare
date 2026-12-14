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

**The side, settled with the hub (2026-12-13).** HeadSide is his own side in the sim's frame: the side his l-segments are on. Facing +x, his
left is +z (`Yaw.Rotate`). In a right-handed frame that is the geometric right, and the z flip mirrors only the world.
`V13DrawTests.TheStruckHalfLiesBesideHisLeftArm` puts the head on his bone the way the renderer does, and finds the atlas's u > 0.5 half
toward his left shoulder. So `FaceRig.HisLeftU` is **+1**, and headSide 1 maps to `_BruiseSide` +1.
The first round used -1: I had read "his left" as the right-handed geometric left. The hub's "keep it" answered that first-round claim. The
measurement against his own left arm overrides it. Proof 5 shows the bruise on the near cheek, beside the marked left arm.

**PlayerBuild.** `Showcase/Editor/PlayerBuild.cs` now ships `unity/Assets/Hacs/Pack/faces/manifest.json` (`PlayerBuild.FaceManifest`). The file is on
this branch (K-ERA 5, d24f7a1d). If it were missing, the build would log a warning and fall back to the web's `assets/faces/manifest.json`.

## Studio

`FaceStudio.Pose` has `HeadSide` and `OutKind`. The expression list gained `bruised-left`, `bruised-right` and `knocked-out`, and `dead` is now
out 2 (half-open eyes) where it used to shut the lids. `FaceStudio.GuanYu(faceColor)` is chinese-m2, 45, long beard, black hair, with
#b06c48. `FaceCapture.Sheets -sheets v13` shoots him untinted, tinted, bruised left and right, knocked out and dead.

## Needs (hub)

- None blocking.
- **Neck colour (done, `Body/NeckTint.cs`).** The face colour runs down the bare skin of the neck. It is full at the jaw, 0.8 head radii below
  the head's centre. It fades out at the collar, meaning the highest garment vertex within 0.12 m of the neck's line, or over the top two
  thirds of a bare neck. Cloth is never tinted, and the hands and body keep his skin. It reaches the GPU through `LookColor`:
  - On armour, through `SplitMeshes`' `ToLinear` of the painted colours.
  - On a bare body, through `LookColor.Multiples` over the skin.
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
2. `2-bruise-his-left-vs-his-right.jpg`: headSide 1 against 2 in the studio, re-shot with HisLeftU +1. The studio head has no body, so 5 is the check against his arm.
3. `3-knocked-out-vs-dead.jpg`: out 1 has shut lids and a closed mouth. Out 2 has the eyes half open and the jaw slack (teeth show).
4. `4-stirrups-with-vs-remade-without.jpg` (`V13Proof.Stirrups`): the mounted pilot rider (Mace Sipahi), then remade through
   `FighterRebuilder.RebuildFighter` with `Stirrups = false`. The iron under the boot and the leather are gone. From this side the near
   leg hides most of the iron, so the difference is small. The test (`ARiderWithoutStirrupsHasAHorseLookWithoutThem`) counts the vertices.
5. `5-guanyu-struck-left-beside-left-arm.jpg` (`V13Proof.GuanYu`):
   - The setup: Guan Yu is recorded by the C# sim from the roster, on foot against a knight, with his face read as struck on his left
     (headSide 1, damage 1).
   - The two shots: the camera stands 45 degrees to either side of his face. His left elbow and left hand are ringed in yellow, from their
     particles projected through the camera.
   - Bottom: the faces enlarged. In the left shot the bruise is on the near cheek, on the same side as the left arm. In the right shot only
     the far side's lighter third shows.
6. `6-guanyu-neck-plain-vs-tinted-34.jpg`: the same Guan Yu at three-quarter, untinted against #b06c48.
   - His robe's high collar covers most of the neck.
   - The skin under the ear down to the collar takes the red-brown with the face, with no line at the jaw.
   - Both shots are after the linear-colour merge.
   - The face colour is set on the read record: the C# recorder writes v12, so the v13 reader would carry the colour the same way.

## Gate

The last run came after merging linear-colour (1c35d013) and pilot-next w3i (e5287ef0, merged as 386df072). It was the full Viewer EditMode run (`-testFilter Hacs.Viewer`, -nographics).
- 781 tests: **761 passed, 0 failed**, 0 error CS.
- 20 skipped: these are the hub's own `Assert.Ignore` in `PlaceBakerTests`, which waits for the P-WIRE v2 reader ("not on this branch yet").
- The hub's V13EraReadTests passed 6 / 6.

Earlier runs on this branch: 707 / 707 after w3h, and 718 / 718 after linear-colour.
