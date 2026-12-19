# Mac secondary worker: handover to the Windows hub (2026-12-18)

The owner has relieved the Mac session. Windows now does all Anatomical Warfare (解构战争) development. This file is everything the Mac knew that isn't in the code or the other needs docs.

## 1. Branches

**Not landed yet**, counted against pilot-next 0971866a:

| Branch | Head | What it is |
|---|---|---|
| mac/fx | d9657a63f | r36: blood shader variants warmed in WarmRender, so 0 upload mid-fight. Plus RenderProbe player-loop markers. Notes in needs/mac-fx.md (round 36). |
| mac/hud-legible | 9fcbd4eef | Army counts on a plate (Player/Hud/BattleHud.cs). HudKeepOut clamps badges out of the HUD rects. 7 tests. |
| mac/tutorial-guides | 9fc5e6426 | Viewer/Guides: range ring and line, flank chevron road. Uses the u-tutguide fields. Contains a merge of u-tutguide 6c10d8ec. |
| mac/weather-presets | 6c6838537 | One shared weather system with presets; the custom weather key is mapped. **Contains a merge of cand-w5c 052cf1ac**, so land it after w5c. |
| mac/natural-edges | d4b123263, plus any later push | No rail on the field: a wood edge and hedgerow instead. Per-place edges were in progress when stopped; see its handover note if pushed. |
| mac/phone-controls | being pushed at handover | Portrait, TouchAim/ClickKey aimed taps, Shift-past-0.6 run. Handover note: needs/mac-phone-controls.md. |
| mac/looks-w5 | being pushed at handover | Carrhae blank head, crowd photo heads, horse reins, the start of the Deadliest Warrior fighter audit. Handover note: needs/mac-looks-w5.md. |

**Already landed:** every other mac/* branch (crowdlooks, faces, figure-export, flagship, hair, iphone, iphone-winfix, linear-colour, neck, p-bake, ui-fit, units-looks, units-looks2, units-set, v13-draw).

## 2. Owner directions given in the Mac session (all genuine, owner's own words where quoted)

**Looks**
- The main guide is the local reference photos (`~/Documents/unix_workspace/reference-images/` on the Mac; ask the owner for a copy). Search online freely. Don't copy the web 1:1 (D61). Unity assets are welcome. Each download needs the owner's yes; paid packs are the owner's purchase. Never commit reference photos.
- Use the latest ai-toolkit Unity and Blender skills from `kirbisity/ai-toolkit` origin/main, not only the installed plugin.
- **No fences round battlefields:** "use body of water, trees or others... Make unity native scenes." Physics bounds stay; impassable edges should read as impassable.
- **One weather system:** "reuse weather system for battles, do not create new ones each time." Places only pick presets.

**Phone**
- **Portrait first** (landscape still allowed), and the touch controls must match the web's (src/touch.js, gesture.js, fightui/). This overrules D61 for phone controls.
- Quoted from the first iPhone run: "the control are completely different on web versus phone... horizontal instead of vertical... completely wrong."
- Also from that run:
  - "tapping on the phone is doing a kick instead of attacking";
  - clicking different parts of the enemy should give different attacks, with the web's visualisation;
  - holding the stick should "naturally progress into a run".

**Evaluation**
- The owner judges the port on **Deadliest Warrior at the Colosseum**. The Colosseum on the phone looked "much better" than the web. Sekigahara looked unfinished on the phone: a wall of blocky spectators behind the clearing.
- In the owner's words: "finish the Deadliest Warrior... you don't have to build anything new. Just finish the unit... and finish your control."
- **P-PLACE fixture:** the owner chose to re-record duel-colosseum (asked in the Mac session). You're confirming it in your own session.

**General**
- No sound during development. Unity runs with -mute; never play audio unless the owner asks.
- Keep Claude transcripts (~/.claude/projects); the owner distils skills from them.
- No playable children. Subagents on Opus, with Fable usage kept low.

## 3. The iPhone step

**Status:** the owner now has a signed build of mac/ui-fit (ios-uifit) installed on their iPhone 16 Pro, with the developer profile trusted. It expires after 7 days (free personal team), on 2026-12-25.

**Steps,** on any Mac with Unity 6000.6.12f1 and iOS Build Support, plus Xcode 27.2:
1. Check out the branch and build the Xcode project with `PlayerBuild.BuildIos` (Editor), output under `~/Documents/unix_workspace/aw-builds/<name>/xcode`. It takes about 1 minute plus the import.
2. Compile and sign: `xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Release -destination 'id=<UDID>' -allowProvisioningUpdates DEVELOPMENT_TEAM=<team> CODE_SIGN_STYLE=Automatic -derivedDataPath ../dd build`
   - The owner's free personal team is in Xcode's accounts. The bundle id `com.kirbisity.anatomicalwarfare` was accepted.
   - The IL2CPP compile takes several minutes. The app is about 456 MB.
3. Install: `xcrun devicectl device install app --device <UDID> dd/Build/Products/Release-iphoneos/AnatomicalWarfare.app`. Find the UDID with `xcrun devicectl list devices`.
4. The first launch after a new signing needs the owner to trust the profile in Settings → General → VPN & Device Management. Developer Mode must be on.

Your Unity has no iOS support, so the owner (or a future Mac session) runs this step. Name the branch.

## 4. What the Mac learned

**Machine and test runs**
- **16 GB runs at most 2 Unity copies.** Three or more pushed the load to 35–72. That gave 100–260 ms frames in benchmarks and made LivePlayTests key-session flake (748–749 vs 752 steps) and LiveFramesTests sidecar flake. Both pass when run alone. Benchmark only with the 1-minute load under 4.
- The Mac wrapper `aw-logs/bin/aw-unity` queued Unity runs (three slots), passed -mute, and counted `error CS` lines. A similar wrapper with one slot would suit Windows.
- **Proof stills need graphics,** so not -nographics. In batch mode, an extra overhead camera can render black from a URP render-graph error.

**"Green" was not "right"**
- **Tap-kick:** LiveTouch's target scheme hit-tested bones and sent a fixed FightAction (head Jab, body Teep, legs LowKick, whatever the weapon), on pointer-down. The phone build shipped like that, with the whole gate green.
- **Places:** the staged places never stood in live play, because arena.Place was "" unless PlaceDrawn. This was found by accident.
- **Desktop HUD on the phone:** the first device build showed the key legend and "Keys (F1)".
- **The rule:** play each build on the device it's for before calling it done. Check parity against the web's actual feature list, not against tests.

**Rendering cost**
- At custom500 the Mac is GPU-bound: about 3000 draw calls, 1500 shadow casters, 4 cascades of 4096 soft shadows, and GC of about 7 ms per collection at about 94 a minute.
- The phone needs its own quality settings rather than the PC look scaled down.
- The head bank and shoes-by-shape cuts were neutral on Windows; they were kept for the iPhone. Hair is the largest remaining draw-call group.

**Weather**
- PlaceLookApplier.WeatherKey and PickFrom(LevelPlain) select a preset.
- Pyongyang's siege weathers were hand-ported from places/pyongyang.js lines 2297–2381.
- Under `bare`, the snow still lies on the ground; the dressing doesn't read the snow value. That's a follow-up.

**Tutorial guides**
- One dynamic vertex-colour mesh on Sprites/Default (already in FoundByName), on the ground via LiveWatch.Pad.Ground, lifted 0.12 m.
- The overhead camera move was skipped by the hub's call.

**Figure export (3D printing)**
- mac/figure-export (landed): DrawTap and FigureExport with -figureOut, -figureFight, -figurePair and the rest.
- The outputs are in the Mac's aw-logs/figure: the sallet knight, the half-sword duels, and three Iron Pagoda candidates. They wait on the owner's pick of 1, 2 or 3 via the 3D modeling session.

## 5. Open items that were the Mac's

1. The iPhone device evaluation of Deadliest Warrior at the Colosseum (the branch is yours to name).
2. The Iron Pagoda figure pick (the 3D session relays it). Exporting needs a Unity with graphics; Windows can run FigureExport too.
3. Snow under `bare` (dressing reads the weather's snow).
4. After P-PLACE lands: the flagship doubled-obstacles check.
5. Natural edges per place: this resumes only if the owner wants it after the Deadliest Warrior evaluation.
