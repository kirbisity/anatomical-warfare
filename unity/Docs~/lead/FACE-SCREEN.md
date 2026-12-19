# The face customizer: what is built, what the screen and the head still need

Scope decision (the lead, delegated): port the web's full customizer data model, because the owner counts the face customizer as core game. This note is the hand-off for the parts that need the editor. The data and the solver are done and tested under dotnet (branch `d56-face`).

## What exists now (all in `Assets/Hacs/Menu/Setup`, tests in `Tests/FaceSculptTests.cs`)

| File | The web source | What it holds |
| --- | --- | --- |
| `FaceSculpt.cs` | `facecustom/schema.js` | The face: preset, photo, sex, 38 shape sliders + 5 surface sliders (0..255, 128 neutral), makeup, optional hand-set base mix. `AllSliders` (group, kind, EN+ZH title), `Presets` (13, EN+ZH), `Default`, `Normalize`, `ToJson` / `FromJson` (the web's shape and key order, byte for byte), `With` (ethnicity loads a preset), `WithPhoto`, `WithPreset`, `Random`, `Similar`, `BaseWeights`, `SurfaceValues`, `ShapeKey`. |
| `FaceMakeup.cs` | `facecustom/makeup.js` | 13 looks (none + 12), the 30 parts and their ranges, `Normalize` (also the old drawn-head form), `WithLook/Strength/Part/Colour`, `ResetParts`, `Number/Colour(partId)`, `Resolve` (amounts scaled by strength), `ToJson`. |
| `FaceBaseTable.cs` | `facebases.js`, `facebases-data.js`, `facecatalog.js` | The 5 base heads, each of the 29 face sets' shares for a man and a woman, `SetOf(faceId)`, `PickOf(set, female)`, `RegionWeights`. |
| `FaceSolver.cs` | `facecustom/solver.js` (not the expressions) | Landmarks (`LandmarksOf(points, uvs)`, head-model defaults), 22 bones, the 38 blend shapes, macros, coupling, throw, `Drives`, `Compile` (the flow of small steps) giving `Apply(points)` / `Point(p)` / `Marks`. Pure doubles in the head's unit space. |
| `FaceEditor.cs` | `faceui/state.js` | `WithSlider`, `ResetSlider`, `ResetGroup`, `SlidersByGroup`, `ParseText` (returns the face or the error word `empty / tooLarge / notJson / notFace`; the strings are `face.error.*`), the makeup controls, `KeepMakeup`. |
| `CustomFace.cs` (extended) | | `Sculpt` (a `FaceSculpt` or null), `FromSculpt`; `ToJson` writes `"sculpt":"<the web JSON as text>"`, `FromJson` reads it back (text or object). The store, `FaceForFight`, a saved fighter's `look.faceCustom` and the host's `faces` / `face` all carry it with no change, because the host reads flat records (`BodyLook.ReadMade` takes text) and the key is a text. |

All the screen words already exist in `Menu/Data/ui-strings.json` (the web's `face.*`: groups, buttons, error words, makeup). Slider and preset names come from the schema (`Title`, EN+ZH).

## What the screen needs (`[editor]`)

Extend `Player/Face/FaceScreen.cs` (code-built UI Toolkit; today it edits the reduced `CustomFace`) and keep `FaceLauncher` / `MenuRouter.FaceRequested` as the entry. Two passes, as the gap report says:

1. **Sliders and groups.**
   - Read `FaceEditor.SlidersByGroup()`; one foldout per group, title `face.group.<id>` through `Strings`, one row per slider (`SliderRow` already draws a label + slider; widen it to the 0..255 integer range and a per-row Reset calling `FaceEditor.ResetSlider`; a group Reset calling `ResetGroup`).
   - Above them: the preset select (`FaceSculpt.Presets`, writes through `FaceSculpt.With("ethnicity", FaceSculpt.SliderForPreset(id))` or `WithPreset(id, sex)`), the sex toggle (`WithPreset(preset, sex)`), Randomize (`FaceSculpt.Random(() => UnityEngine.Random.value)`; follow with `FaceEditor.KeepMakeup`), Similar faces (a 3 by 3 grid of `Similar(rng, FaceEditor.SimilarCount, FaceEditor.SimilarSpread)` heads; a click replaces the face).
   - The photo face picker: the existing `_faceIds` / `_sets` and `Thumb` are the 232-face picker; make a pick call `FaceSculpt.WithPhoto(id)`.
   - Makeup section: a look select (`FaceMakeup.Looks`, ids and EN/ZH titles), strength 0..100, the seven controls of `FaceEditor.MakeupControls` (colours through the existing `Swatches`), "Reset parts" (`ResetMakeup`).
   - Surface sliders are the `surface` group (skin tone, roughness, luster, normal strength and blend).
   - The three view angles set `FacePreview.Yaw` (front 0, three-quarter about 35, side 90).
   - Keep: on every change set `_face = CustomFace.FromSculpt(sculpt)` (this keeps `FaceId` in step with the sculpt's photo or preset pick, so today's head still draws) and `_store.Keep(...)`. Open with `store.Load().Sculpt ?? FaceSculpt.Default()`. The hair style, hair and eye colour, beard rows stay as they are (they are fields of `CustomFace`, as the web keeps hair beside the face).
2. **Text and file I/O and the fighter hand-offs.**
   - Copy: `GUIUtility.systemCopyBuffer = sculpt.ToJson()`; Paste/Load: `FaceEditor.ParseText(text)`, show `Strings` text of `FaceEditor.ErrorKey(error)` on a failure, `face.loaded` on success. A multi-line text field "Face preset JSON" (`face.codeHolder`) as the web has.
   - Download / Upload: a file in `Application.persistentDataPath` (and the platform's picker where there is one; on Windows an editor `EditorUtility` call is not available in the player, so offer the text field and a "folder" path first). The file is the same text; the 64 KB limit is in `ParseText`.
   - "Copy to a new fighter" (`face.copyFighter`): `FighterCreator.SetFace(CustomFace.FromSculpt(sculpt))` on a creator made by `FighterCreator.Copy`/new (see `MyFighters`); "Use" in the creator Look step: `Menu/UI/Versus/Creator/CreatorStepsLook.cs DrawFaceEditor` edits the reduced face now; give it a "Shape the face" button that opens this screen with the fighter's `Face.Sculpt`, and hand the result to `_creator.SetFace`.
   - "Your fighter wears it" is the existing `Wear` / `CustomFaceStore.Wear`.

## What the head needs (`[editor]`, after the screen)

The record is already in the fight: `entry.face` (`BoutEntry.Face`, a flat map) holds `sculpt` as text. Nothing in `Sim` reads it yet (`HrplFaceRecords.CustomPhotoCast` ignores unknown keys, so a fight with a sculpt is the fight it was). To draw it:

1. Parse `FaceSculpt.FromJson(made["sculpt"].Text)` where `HeadRenderer` meets a made face (`World.MadeFaces`, `FaceRecord`); cache by `FaceSculpt.ShapeKey()`.
2. Head shape: the base heads' shares are `sculpt.BaseWeights()` (replaces `FaceBases.ShapeForCast` for a made face; `HeadLattice` mixes the five bases by weight). Then `FaceSolver.Compile(sculpt, FaceSolver.LandmarksOf(points, uvs))` and `Apply(points)` over the lattice's unit-space points (the web does this in `buildCustomHead`). `Compile` is in doubles; copy to the mesh's float arrays. A head with every slider at 128 is returned unchanged (`Identity`).
3. Paint (F6): `sculpt.SurfaceValues(...)` (normal strength and blend, tone, roughness, luster) and `FaceMakeup.Resolve` feed `HeadPaint` / the head shader. The makeup colour fit against the skin (`makeupColour`, `makeupValues` in the web) is not ported yet: it is the colour maths of the paint, best written beside the shader (`src/facecustom/makeup.js` lines 270 to 380).
4. Not ported: the fight's expressions on a made face (`compileExpressions`, `blendExpressions`, `jawShares`, `gridStretch` in `solver.js`). Unity's `FaceMorph` / `HeadJaw` have their own; reconcile when the head takes the made face.

## What to look at in the editor

Open the face screen from Settings (`MenuRouter.FaceRequested`). First pass: only the data is in; the existing reduced screen still works as before (a face with no `Sculpt` is written exactly as it was, no `sculpt` key).

## Known gaps in this pass

- The web has 43 sliders (38 shape, of which the ethnicity one is a preset select, and 5 surface), not 48.
- `PickOf` uses the web's per-set `picks` table (`facecatalog.js`). A new face set needs a row in `FaceBaseTable` as well as the manifest.
- `Random` takes any `Func<double>`; the tests check it against the web's draws for an LCG, not `UnityEngine.Random`.
