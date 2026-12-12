# MacBook session brief: graphics, assets and the iPhone build (HACS Unity port)

You are the second machine on the HACS Unity port. The Windows session is the hub: it handles the engine, the game logic, the
menus, the gates and the merges. You handle graphics and assets in Unity, and later the iPhone build. You coordinate only
through GitHub (repo `kirbisity/historically-accurate-combat-simulator`).

## Read first
- The owner's direction: the KB `knowledge/projects/historically-accurate-combat-simulator/intent.md`, especially "The Unity
  port and its engine" and the decisions of 2026-12-10/11/12.
- `unity/PARITY.md` rows D53 to D58:
  - story mode and Last Stand are on hold;
  - the web is a reference, not an oracle;
  - the first completion;
  - content and places the Unity way;
  - the lean-back fix.
- `unity/Docs~/lead/CONTENT-PACK.md` (content as data) and the skill `at-principle-modularize`.

## Setup (once)
1. Clone the repo. Check out `unity-port/pilot-next`, the landed base the hub keeps current.
2. Install Unity **6000.6.12f1** through Unity Hub, with the iOS Build Support module. Signing in to the Hub is the owner's step.
3. Run `git lfs ls-files`. If it shows files, install Git LFS before you pull.
4. Open `unity/` once and let it import. Keep one Unity editor open and tune live. Don't relaunch it for every try.

## What you own (one writer per folder)
- Yours: `unity/Assets/Hacs/Viewer/**` (Showcase, Place, Kit, Armour, Horse, Head, Face, Crowd, Render, Env), Unity scenes,
  materials, textures, imported assets, and Editor tools under the Viewer.
- The hub's, never edit: `unity/Assets/Hacs/Sim/**`, `Menu/**`, `Player/**`, `unity/dotnet*`, `unity/Tools~`, PARITY.md.
- If a fix needs a sim or content change, write it in `unity/Docs~/lead/needs/mac-<lane>.md` and leave the change to the hub.
- Never edit `src/` (the frozen web source, reference only).

## Lanes, in order
1. **Unit looks (GV-UNITS follow-ups).** Start from `unity-port/gv-units` (d1fa62c7) and its notes in `unity/Docs~/lead/needs/gv-units.md`.
   - **N1:** 369 of 432 men have no real helmet. Helmets are baked only for replay men; bake or build them for every outfit.
   - **N2:** 157 of 158 horses have no tack. The tack key includes a per-horse seed, so custom-battle horses never match.
   - **F5:** 140 men draw naked. 30 armour features aren't ported; the biggest are rigid breastplate, lamellar, laced
     scales, robe collar and skirt bands.
   - **F6:** the Templar's heater shield needs its shape and cross.
   - Then render the rest of the set: law, machines, optimal, primates and themes.
   - Proof: contact sheets before and after, for the owner.
2. **P-BAKE.** Places are built in the editor (Unity Terrain, ready-made assets, the shared world system from the L0 lane), then
   baked into the data the sim reads: height field, solids, surfaces, the fought area.
   - The sim reads only the baked data.
   - Proof: a place built in the editor bakes; a battle on it runs to its end; the drawn ground equals the fought ground
     within 1 cm.
   - No size cap: large scenery comes later.
   - The sim-side reader is the hub's, so agree the data format in `needs/mac-p-bake.md` first.
3. **Place families:** the flagships' looks spread to the other places.
4. **iPhone build:**
   - IL2CPP export to Xcode;
   - the content pack in StreamingAssets;
   - touch input;
   - a phone quality tier;
   - a measured man limit at 60 fps.

## How to work
- **Models:** Sonnet for volume work, Opus for judging and tuning looks. No 3D modelling unless the owner asks; ready-made assets first.
- **Asset purchases:** buying or adding Asset Store packs is the owner's step. Ask, naming the pack and its price.
- **Proof (D54):** the port's own tests and the owner's eyes. No JS-recorded goldens or byte compares.
- **Branches:** push `mac/<lane>` branches, one per lane, each branched from the latest `unity-port/pilot-next`. Never push to
  `pilot-next` or `main`; the hub gates and merges.
- **Commit identity:** `git -c user.name=kirbisity -c user.email=zhuyanlin96@gmail.com commit`, ending each message with
  `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Before each push:**
  - every new file under `unity/Assets` has a `.meta` with a unique guid;
  - Unity compiles with 0 errors;
  - the Viewer EditMode tests pass;
  - no NUnit APIs that Unity's NUnit 3.5 lacks (Assert.Multiple, ClassicAssert, Is.AnyOf).
- **To hand a lane to the hub:** write `unity/Docs~/lead/needs/mac-<lane>.md` (what's done, the proof, the sheets' paths, what's
  left), push, and tell the owner the branch name.
- **Unity's script editor:** VS Code, never Visual Studio.
