# Mac lane 1, units set: law, machines, optimal, primates, themes

Branch `mac/units-set` (mac/faces + mac/units-looks). Viewer-only changes (Kit, Body, Render, Shaders, Armour/Loft, Editor/UnitSheets, Tests); no sim, no hub folder touched.
Before sheets: `~/Documents/unix_workspace/aw-logs/uset/before/sheets/`, after: `~/Documents/unix_workspace/aw-logs/uset/after/sheets/`.

## Judged against the references

| Group | Reference | What read worst before |
|---|---|---|
| machines | `machines/robots` (Unitree humanoid, Spot, Vision 60) | The humanoid, mini humanoid and combat bot were drawn as bare skin-coloured human bodies with a robot head; the robot dogs as G1 capsules with a red saddle box and their load (a naked man) drawn sitting inside; the exoframe soldier had no frame. |
| primates | `anatomy/primates` (silverback, chimpanzee, macaque) | Arms and legs in a man's tan skin: the look's own `skinColor` (render.js skinHex) was not read, so a gorilla had human arms under a fur vest. |
| law | `clothing/modern-uniforms` (riot police, proximity suits) | Riot and SWAT/special-forces gear is the units-looks2 lane's. The proximity suit (silver coat, gold visor hood) and the patrol uniforms read right at game distance: left. |
| optimal | (armour photos) | Plate knights and the Order's men read right; the conquistador-plate men's hose is plain grey (a look call, left). |
| themes | per kit | Every theme draws its kit lofted; nothing bare. Left. |

## Done

| Commit | What |
|---|---|
| b55dc1f2 | Machines and apes drawn as themselves. Humanoid robots: 11 procedural shell pieces on the bone frames (Kit/RobotShell, a robotview.js port, built from Kit/MachineParts solids); no man's skin under them. Exo soldier: the exoview.js frame over his kit (Kit/ExoFrame). Robot dogs (Spot, Vision 60, Go2): procedural bodies, hip motors and legs from the horse capsules, Spot's arm and jaw, the Vision 60's turret (Kit/RobotDog, Render/MachineRenderer); the load is no longer drawn as a naked man in a saddle box. Primates: skin from `look.skinColor`; the silverback gets Body/ApeBody (an apebody.js port: rounded primitives blended by smooth minimum, surface nets, 4-bone weights, a coat and saddle tint per vertex; Hacs/Skinned now multiplies by the vertex colour, which is white everywhere else). units.tsv names machine shells, robot dogs and ape bodies. |

Proof: `unity/Docs~/lead/proof/mac-units-set/01..05-*.jpg`. Tests: the full Hacs.Viewer.Tests EditMode run (batch, -nographics) 525/525 passed, 0 error CS; MachineTests 7/7. units.tsv before: humanoid/miniHumanoid/combatBot "lofted armour" (a bare skin body), dogs "G1 capsules", gorilla "lofted armour". After: "machine shells", "robot dog", "ape body", exo "lofted armour + exoframe".

## Left

- Every skin colour reaches Hacs/Skinned as an sRGB value used as linear (BodyRenderer sets the `_Color` vector unconverted; the project is linear), so
  dark coats read lighter than the web's (the silverback's #1f1e22 reads mid grey, the macaque's #8a7656 cream). This is the same for every man and
  the parity captures are tuned on it, so it is left alone here: a decision for the hub/looks lead.
- The ape body is the leads' only: crowd silverbacks keep the man's crowd body in the coat colour. The ape mesh is built per lead on load.
- Chimp, baboon and macaque keep the man's body with fur pieces (the web does the same: only the gorilla has `bodyStyle: 'ape'`).
- Robot LEDs are bright vertex colour only (Hacs/Props has no emission).
- A crowd robot's hands are G1 balls (the hands and feet are drawn for the leads only, as for men).

## Needs for the hub

| Need | Where | Why |
|---|---|---|
| FIGHTER's skin should honour the look's own `skinColor` (render.js skinHex: `look.skinColor` before the tone) | `Sim/Core/Game/Frames/HrplHeaderRecords.cs` LookSkinHex | The record gives a gorilla a man's 'deep' tone; the viewer now reads `look.skinColor` from the dress record itself (MachineLook.SkinOf), but the crowd's far bodies and any other reader of FIGHTER's skin still get the tone. |

## Asset Store candidates (not fetched)

None needed: the machines are built procedurally from stock solids (Kit/MachineParts), as the kit and loft code builds its pieces.
