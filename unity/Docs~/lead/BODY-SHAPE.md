# The drawn man's shape (BodyForm, 25 December)

What was measured, what was mended, and what was left. Code: `Assets/Hacs/Viewer/Body/BodyForm.cs`, called by `BaseBody` (`Shaped`). Tests: `dotnet test unity/dotnet-body`.

## Where the shape comes from

- **Skeleton** (`Sim/Core/Body`, `Rig.BindPoints`): joint places and lengths. Measured sound, not touched: hip 0.530 of height, knee 0.286, shoulder joints 36.8 cm apart, hip joints 18.6 cm (standard man, 1.742 m drawn).
- **Skin of a man drawn in full** (`BaseBody`): a blend of seven modelled builds laid on the skeleton (`Family`), eased into the sim's rings down the limbs. The faults below are here.
- **Lofted clothes** (`Viewer/Armour/Loft`): tubes on the sim's rings, held outside the skin by the fit (`FitLayers`: a piece is never drawn in past the skin under it; covered skin is left out). The straight coat (the "barrel") and the level coat shoulder are the loft's own and are not mended here.
- **Crowd men** (`LoftBody`, low detail): the plain ring loft. Not mended here.
- **Kits** (`*.kit.bytes`): modelled over the page's dump of the standard man (`Tools~/blender/assets/armour/common/dump_body.mjs`), bound to the rig's bones, let out by `KitBodies.GirthOf` (the body record, not the skin). They hide the skin under closed pieces by covers.

## Numbers (bare, at rest; cm; the armour kits' three builds of the Li Rusong preset)

| | standard 75 kg, old | mended | slim 69 kg, old | mended | stout 119 kg, old | mended | a man (about) |
|---|---|---|---|---|---|---|---|
| across the deltoids | 55.6 | 51.4 | 46.3 | 43.8 | 60.5 | 54.5 | 49 to 51 at 75 to 85 kg |
| shoulder top at 23 cm out (m) | 1.391 | 1.378 | 1.354 | 1.294 | 1.405 | 1.393 | falls 5 to 7 cm from the acromion to the edge |
| chest | 101.8 | 101.8 | 93.5 | 93.4 | 121.6 | 120.1 | 98 to 106 |
| waist | 69.3 | 76.2 | 73.8 | 76.5 | 106.3 | 106.3 | 78 to 84 lean |
| thigh, middle (0.70 m) | 52.8 | 52.9 | 50.9 | 51.0 | 72.7 | 72.8 | 53 to 55 |
| lower thigh (0.56 m) | 34.4 | 39.8 | 33.9 | 39.3 | 48.1 | 55.7 | 40 |
| knee (0.50 m) | 33.6 | 36.8 | 32.0 | 35.0 | 44.7 | 48.8 | 37 to 38 |
| calf (0.36 m) | 36.0 | 36.0 | 33.8 | 33.8 | 47.0 | 47.1 | 37 to 38 |
| ankle (0.14 m) | 19.6 | 19.6 | 19.0 | 19.0 | 24.3 | 24.3 | 22 |

The "about" column is the writer's memory of ANSUR II's male means and of athletes' tables, not a copy of a source: check before quoting.

## What BodyForm does

1. Shoulder: the deltoid's side is brought to `DeltoidOverJoint` of height plus the man's own upper-arm radius outside the joint, fading out 20 cm down the arm; the corner between top and side is rounded.
2. Waist: never less round than `WaistOverHeight` of height, let out by 12 % at most.
3. Leg: lower thigh, knee and calf top are filled about the leg's own axis.

No joint and no bind frame moves; the bone weights are made from the points as placed, so they are the old ones bit for bit. Neck, forearm, wrist, calf and foot are untouched.

## Kits

A kit file's `body` says what it was modelled on. `"standard"`: its wearer keeps the old skin (`BodyRecord.KitShape`). `"standard-mended"` (`KitBodies.Mended`): the wearer is mended like any man. The mended dump for modellers: `python unity/dotnet-body/tools/mended_dump.py bodies.json <skins dir> bodies-mended.json`, the skins written by `HACS_BODY_OUT=<dir> dotnet test unity/dotnet-body`.

## Left

- The lofted coat's straight sides and level shoulder (the clothes' loft).
- The crowd's ring-lofted body.
- Neck 3 to 4 cm rounder than a man's (the `-neckSlim` prototype in `BaseBody` exists, off). Ankle 2 cm thin. The small of the back hollow, the seat jutting, on the lean builds.
- Slim man's shoulders: 43.8 cm is his small frame's joint span (31.7 cm), the skeleton's.
