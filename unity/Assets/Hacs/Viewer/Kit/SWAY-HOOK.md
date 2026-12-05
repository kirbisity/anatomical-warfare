# The sway hook for the body shader (slice G4-W3, for W1's body shader)

W3 delivers the numbers; the vertex shader that moves the loft's loose cloth and hanging mail by them is W1's. Nothing here edits a shader.

## What W3 gives, per man drawn in full

`Kit/ClothSwing.cs`, `new ClothSwing(Rig.BoneCount)` per man, `Update(BoneFrame[] frames, double dt)` once per frame (the frames are `Rig.BoneFrames` + `Rig.CoherentFrames`, JS axes; no allocation after the first call). It is the JS `ClothSwing` to the bit (Float32 state, every store rounded).

| JS uniform (clothsway.js) | C# | shape |
|---|---|---|
| `uClothSwing[17]` (vec3) | `ClothSwing.Swing` | float[51], x y z per bone |
| `uClothHem[17]` (vec3) | `ClothSwing.Hem` | float[51] |
| `uClothClock` | `ClothSwing.Clock` | rad, wrapped at 1000 |
| `uClothSoft` | `ClothSwing.Soft` (set `SoftWanted` 0/1; eased over 0.5 s) | 0..1 |
| `uClothWet` | `ClothSwing.Wet` | 0..1 |
| `uWindTime`, `uWindWay` (vec2), `uWindStrength` | `ClothWind.Time`, `.WayX/.WayZ`, `.Strength` | shared by every man; `ClothWind.Update` once a frame |

Z: the swing is in the JS's world axes. The viewer mirrors z (JS z to Unity -z), so the shader (or the upload) must negate the z of every `Swing`/`Hem` triple and of `uWindWay.y`, as the replay reader does for particles.

## What the shader does with them

The move is `SWAY_MOVE` in `src/clothsway.js` :171-263, run after skinning, on every vertex whose per-vertex `clothSway` attribute is not 0:
the loose share is `|clothSway|`; negative means armour (hem on the second spring, ripple, `clothAir` as its bend); `uClothSoft` lifts cloth to at least `CLOTH_SWAY.soft.floor` loose with the hem spring and a flutter; the wind adds the bow and the flap; a move into the body is mostly kept out (`inward`); soaked cloth keeps `wet.free` of the move. Every number in it is in `ClothSwing.Spec` (a `const` of the same name as in `CLOTH_SWAY`), so the shader's constants come from the C#.

The per-vertex inputs (`clothSway`, `clothAir`, the sleeve-fall pair `clothFallOff` / `clothFallWay`) are the loft's (loftbody.js), already produced by G1's LoftBody; the hook leaves them as they are.

## Translating to HLSL

- `getBoneMatrix(i)` and `bindMatrix` / `bindMatrixInverse` become the skin matrices G1's Skinning already builds; `boneMatX..W` are the four weighted ones.
- `uClothSwing[ int( skinIndex.x ) ]` indexes the 17 bones: upload `Swing` as a `float4[17]` (pad w) or a 51-float array.
- `atan(y, x)` is `atan2` in HLSL; `mix` is `lerp`; `mod` is `fmod` only for a positive left side (as in `clothFallPacked`); `step(0, x)`, `smoothstep`, `clamp`, `pow` as they are.
- `uClothClock` is wrapped at 1000, so its float precision is the JS's.
- The sleeve-fall block is wrapped in `#ifdef USE_SKINNING`; Unity's skinned shader is that case always.

## Tested

`Tests/HandsFeetTests.cs`: swing and hem for both fighters of the duel (every third frame of 900), a wet irregular-step run with a man placed anew, a half-wet run with the soft swing eased out, against `Golden/handsfeet.json` (per frame 1e-9 on the frames, swing/hem within 1e-5; final state of all six arrays), the wind and the shared uniforms for every place.
