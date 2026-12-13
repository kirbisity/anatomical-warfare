# mac/linear-colour: look colours reach the shaders linear (D61)

Branch `mac/linear-colour` (from mac/units-set a31ebdbc, merged with unity-port/w3h-candidate b51fd205, the same commit as pilot-next).

## What changed

One helper, `Viewer/Render/LookColor.cs`: `ToLinear` (Color, Color32, hex, Vector4, float, Color32[] and List<Color32> to float
colours), `Over` and `Multiples` (an exact linear multiple where the base a tint is over is known), and `Multiple` (a 2.2 power, for
a gain over a base that isn't known). Alpha is never converted.

Call sites routed through it (each one is a vector, a vector array or a vertex colour, which Unity passes through unconverted):

| Where | What |
|---|---|
| Render/BodyRenderer.cs | a man's skin `_Color` (Hacs/Skinned); the ape's coat tint (exact over the coat, `Multiples`) |
| Render/InstanceBatch.cs | every instanced colour: weapon and shield tints, helmet side colours, the classic figures |
| Render/HandsFeetRenderer.cs | skin vector `SkinOf`; the hands' and feet's vertex colours (glove, leather, steel, cloth) |
| Armour/Loft/SplitMeshes.cs | the lofted armour's paint (cloth, steel, lacquer, skin) |
| Render/WeaponMeshes.cs, Render/HelmetMeshes.cs, Kit/MachineParts.cs | baked vertex colours (the bakes write sRGB bytes), now float colours so dark linear values keep precision |
| Render/HorseRenderer.cs | coat vertex colours; `_Gain` (2.2 power: the base is the coat image) |
| Render/HorseTackRenderer.cs | tack vertex colours, mane and tail strips, reins, the trapper, cloth and steel tints, `Iron` |
| Face/HeadRenderer.cs | a painted (crowd) head's vertex skin; `_HairTint`, `_GreyTint` and `_Neutral`, made so tint x neutral x `_Color` comes to the hair's linear value exactly |
| Face/HeadRendererHair.cs | the hair cards' solid parts (ties, ribbons, bands: kind 5), whose vertex colour is their albedo |
| Shaders/HacsHelm.shader | removed `GammaToLinearSpace` on `_MaskTint` and `_MaskInside`: Color properties are already linearised by Unity, so the lacquer was converted twice and drawn too dark |

## Left alone, and why

- **Every `SetColor` / `material.color` / Color-property default** (face `_Color`, armour cords, hair `_HairColor`/`_GreyColor`,
  showcase kits and plants, lights): Unity converts these itself. The test pins this for MaterialPropertyBlock.SetColor (GetVector reads back the
  linear value). A Material keeps the sRGB value and converts it when it uploads it, so its GetVector can't prove that. That is standard Unity behaviour,
  and the Hacs/Helm fix relies on it.
- **The face skin did not change.** It already went through SetColor. Before this change, the face was linear while the body, hands and painted crowd heads
  were not. Now all of them are linear.
- **A photo head's vertex colours** (HeadGeometry marks and shade) are multipliers near 1. They are not colours, so they are kept as they are.
- **The hair cards' data channels** (cover, occlusion, curl in the vertex colour) are not colours.
- **Place, land, plants, sky, env colours** (PlaceView, ArenaView, LandView, PlantField, EnvSteel, Showcase places) are not look colours,
  and the env lanes tuned them in their own space. They are out of this lane's scope.
- **FarBody / CrowdFar colours** are only used to class vertices for merging. A crowd man's colour comes from his `_Color` vector, which is converted.

## Constants that may have been tuned against the bug (needs a look)

1. `HeadRenderer.DrawnHair` (faces lane, owner 2026-12-13): it darkens the roster's black #120d0a to about #070606, because
   "at a daylit face's light it read dark brown". That darkening compensated for the hair tint, which was drawn too light. With the tints now linear, black hair is
   much darker on its own, and DrawnHair still darkens it further (the near-black is now about 0.0002 linear). **Suggest the faces lane reconsider
   DrawnHair's darkening** (probably drop most of it). I left it alone because it is owner-directed, and its test still holds.
2. `HACS_STEEL_ALBEDO 0.30` (Hacs/Armour, Props, Helm) is written as a linear value ("sRGB 0.55-0.6, linear ~0.3"), so it is still right.
   Steel paints of 0.8-0.9 sRGB (0.6-0.8 linear) are still capped to 0.3. Paints between 0.58 and 0.75 sRGB used to be capped and now
   pass through slightly darker. No change.
3. `ShowcaseProfile` F4 "camps' cloth and wood colours times this (their dyes were set by eye in gamma space)" and the Colosseum
   `Kit.Tan` skin tint (HandsFeet `SkinTint`, now applied before the conversion) are showcase tunings. The showcase/fx lanes should check them.
4. Lighting, exposure and tone (EnvPost Exposure/Gain, PlaceRig lights) were not touched. Scenes now read darker overall where
   cloth dominates. If the owner wants the old brightness back, raise exposure. Don't lighten the colours.
5. The silverback's head is a baked helmet piece ("baked look") that stays light grey over the now-black coat. Its colour is the
   bake's, not this conversion's. It needs the helmet/primate owner.

## Tests

- New `Tests/LookColorTests.cs`: the helper's values (#1f1e22, #8a7656, alpha kept, multiples, Over/Multiples exact), the project
  being linear, the property block's own SetColor conversion, weapon and machine vertex colours reaching the mesh linear.
- `MachineTests.ThePrimatesSkinsReachTheShaderLinear`: the silverback's `_Color` is linear #1f1e22 (and every lofted man's is his
  skin's linear); the ape's coat tint is exact over the coat.
- Updated to the correct linear values (not loosened):
  - `WeaponTests.TheUnityMeshesAreTheJsMeshesMirroredInZ_...`: mesh colours are now `GammaToLinear(JS byte)`, alpha the byte.
  - `FaceStudioTests.BlackHairIsDrawnANearNeutralBlack_BrownStaysBrown` and `HairGreysToANeutralWhite_AndPaintsLighterThanTheSkin`:
    tint x neutral x `_Color` (GetVector, the linear value the shader gets) equals the hair's linear value.
- Viewer EditMode (Hacs.Viewer.Tests): 532/532 before the merge, **555/555 after it**, 0 error CS.

## Captures

- Renders: `~/Documents/unix_workspace/aw-logs/lincol/{before,after}/{faces,units}`. The units are `-only primates,england`, 62 cells each, with labelled
  sheets in `units/sheets`. The faces are `neutral,only=british-m2|afghan-m3|chinese-m2`. The "before" was rendered on a31ebdbc without the change. The "after" includes
  the w3h merge, so the faces also gained the hair lane's hair cards.
- Proof: `unity/Docs~/lead/proof/mac-linear-colour/` 1 three skins (british, afghan, silverback), 2 primates, 3 england cloth/armour,
  4 face studio.
- Shift: the parity looks (classic, official) shift too, because their colours go through the same InstanceBatch and vertex paths. D61 asks for every look colour
  to be converted, and the result is closer to the web page, which draws sRGB colours with no conversion. Any classic/official capture compared against old
  pixels will need retaking.
