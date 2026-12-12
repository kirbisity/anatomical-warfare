# MacBook session brief: graphics, assets and the iPhone build (Anatomical Warfare, Unity port)

You are the second machine on the Unity port of **Anatomical Warfare** (解构战争; formerly HACS, renamed 2026-12-12; never shorten it to "AW"). The Windows session is the hub: it handles the engine, the game logic, the
menus, the gates and the merges. You handle graphics and assets in Unity, and later the iPhone build. You coordinate only
through GitHub (repo `kirbisity/anatomical-warfare`). The old-name repo `kirbisity/historically-accurate-combat-simulator` is now only a
page redirect: never clone or push it. C# code keeps the internal namespace `Hacs.*` on purpose; don't rename it.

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
1. `git clone https://github.com/kirbisity/anatomical-warfare.git`. Check out `unity-port/pilot-next`, the landed base the hub
   keeps current. The hub's next landing (later today) adds the place-look work (`unity-port/l0-place-looks`, already pushed) and
   the rename; pull it when the owner says it landed, and rebase your `mac/*` branch on it.
2. Install Unity **6000.6.12f1** through Unity Hub, with the iOS Build Support module. Signing in to the Hub is the owner's step.
3. Run `git lfs ls-files`. If it shows files, install Git LFS before you pull.
4. Open `unity/` once and let it import. Keep one Unity editor open and tune live. Don't relaunch it for every try.

## The split: the Mac makes how the world looks, Windows makes how it works

The game is built so the two halves meet at one seam: **the simulation decides, the viewer draws.** The viewer reads the sim's
state (bodies, kit ids, places, the fought ground) and never changes it. So the two machines rarely touch the same file.

| | The MacBook (you): how it looks | Windows (the hub): how it works |
|---|---|---|
| Fighters | Every unit's look: bodies, heads, faces as drawn, expressions, armour, clothes, helmets, shields, weapons, horses and tack | The body physics, armour protection values, the face customizer's data and menu, loadouts and rosters as data |
| Battlegrounds | Every place's look: terrain, ground, plants, buildings, sky and light, built in the editor; the baker that turns a built place into sim data | The sim's reader for baked places, the fought rules on them, which battles use which place |
| Screens | The 3D in them: unit previews, the placement view's figures, the world behind menus | Menus, Battle Mode, custom battles with placement, Deadliest Warrior, sandbox, tutorial, settings, saves |
| Other | Lighting, shaders, effects, the phone quality tier, the iPhone build | The engine, AI, content data files, tests and gates, merges, the web game |

**Folders.** One writer per folder.
- **Yours:**
  - in `unity/Assets/Hacs/Viewer/`: `Armour`, `Body`, `Crowd`, `Env`, `Face`, `FaceLife`, `Head`, `Horse`, `Kit`, `Land`,
    `Materials`, `Place`, `Render`, `Resources`, `Shaders`, `Showcase`, `Weapons`, `Editor`, and their tests in `Viewer/Tests`;
  - `unity/Assets/Hacs/GameAssets`, `unity/Assets/ThirdParty` (art), Unity scenes.
- **The hub's:**
  - `Sim/**`, `Menu/**`, `Player/**`, `StreamingAssets/Content/**`;
  - `Viewer/Live`, `Viewer/Playback`, `Viewer/Replays`, `Viewer/Frames`, `Viewer/Audio`, which are how the sim drives the
    viewer and the camera;
  - `unity/dotnet*`, `unity/Tools~`, PARITY.md, and `src/` (the frozen web game).

**At the seam.** Write it in `unity/Docs~/lead/needs/mac-<lane>.md` and the hub does its half. For example:
- a new kit item needs a content entry;
- the baked-place format needs agreeing;
- the placement screen needs a figure renderer.

Never edit the hub's folders to get unblocked. Draw what the sim gives you, and say what's missing.

**Reference photos.** This Mac has a reference photo folder: museum armour, faces, real places. Use it to judge and tune looks.
Don't commit the photos (copyright). Commit only what you make from them, and name the source in the commit.

## Lanes, in order (all looks)
1. **Unit looks: finish every fighter** (GV-UNITS follow-ups). Start from `unity-port/gv-units` (d1fa62c7) and its notes in
   `unity/Docs~/lead/needs/gv-units.md`.
   - **N1, helmets:** 369 of 432 men have no real helmet. Helmets are baked only for replay men; give every outfit its helmet.
   - **N2, horse tack:** 157 of 158 horses have none. The tack key includes a per-horse seed, so custom-battle horses never
     match.
   - **F5, armour:** 140 men draw naked. 30 armour features aren't ported; the biggest are rigid breastplate, lamellar,
     laced scales, robe collar and skirt bands.
   - **F6:** the Templar's heater shield needs its shape and cross.
   - **The rest of the set:** law, machines, optimal, primates and themes.
   - Proof: contact sheets of every unit, front and 3/4, before and after, judged against the reference photos.
2. **Faces and expressions as drawn:** the face customizer's look, and expressions in fights. The customizer's data and screen
   are the hub's.
3. **Battlegrounds: P-BAKE.** Places are built in the editor (Unity Terrain, ready-made assets, the shared world system from the
   L0 lane, `unity-port/l0-place-looks`), then baked into the data the sim reads: height field, solids, surfaces, the fought
   area.
   - Agree the format in `needs/mac-p-bake.md` first; the hub writes the reader.
   - Proof: a built place bakes; a battle on it runs to its end; the drawn ground equals the fought ground within 1 cm.
   - No size cap.
   - L0 notes: authored lands need the `ShowcaseForest.Load` hook set in a player, and its authoring test is held out on
     Windows because of a Steam Audio import error.
4. **Every battleground a flagship:** the flagships' looks spread to every place (the owner's goal: every place flagship).
5. **Light, shaders, effects:** dust, blood within store rules, weather, night.
6. **iPhone build:**
   - IL2CPP export to Xcode;
   - the content pack in StreamingAssets;
   - touch input (agree it with the hub; the input layer is the hub's);
   - a phone quality tier;
   - a measured man limit at 60 fps.

## Which model does what (the director's rule, from the port so far)
| Work | Model | Why |
|---|---|---|
| Judging and tuning looks: contact sheets against the reference photos, materials, lighting, shaders, faces and expressions, a place's final look | **Fable** | Looks come out better with Fable. Judging a picture and deciding what is wrong pays for the strongest model. |
| Building the visual systems: armour features, helmet and tack coverage, the place baker, renderer code, editing meshes and rigs | **Opus** | Engineering with a visual result. Opus builds it well and costs less than Fable. |
| Groundwork: placing ready-made Unity assets in places, filling scenery that only needs to look plausible, porting the next 20 armour features once the first sets the pattern | **Sonnet** | Volume work against a fixed pattern. |
| Running tests, rendering batches of sheets, checking metas, guids and the compile, confirming an iteration really changed what it claimed | **Sonnet** (Haiku for pure runs and counts) | Checking, not judging. |
| Running this Mac session: splitting the lanes, dispatching, reviewing hand-backs | **Opus**, with a Fable pass to approve each lane's look before hand-over | |

Rules:
- Keep Fable on the look loop: see, judge, adjust. Don't spend it on pipelines, plumbing or file wrangling; hand those to Opus.
- No new 3D modelling unless the owner asks; ready-made assets first.
- Watch the Fable weekly limit and tell the owner before it runs short.

## How to work
- **Keep in step:** each time the owner says the hub landed, pull `unity-port/pilot-next` and rebase your `mac/*` branch
  on it. Keep each lane's branch small enough for the hub to review in one sitting: hand over each finished piece.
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
