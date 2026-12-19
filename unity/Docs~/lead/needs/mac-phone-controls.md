# mac/phone-controls: handover to the Windows hub (2026-12-18)

This branch brings the phone's controls and its upright orientation up to parity with the web game. The web's touch code is on origin/main of anatomical-warfare: src/fightui/*, gesture.js, control.js, target.js, boxer.css and fightui.css. The Mac lane stopped partway through. This note says what is done and what is left.

## Slices

| Slice | State |
|---|---|
| (a) Orientation: upright first, landscape allowed | Done. Commit 9d07c363a. Flagged because it sets PlayerSettings through BuildIos (PlayerBuild.Ios.cs), not in ProjectSettings by hand. |
| (a) The desktop HUD hidden on touch | Done. On touch (`LiveTouch.Wanted`), `LiveHud` hides the key legend, Keys (F1), the speed buttons and, while a man is played, the corner cards. The clock and the footer (Menu, Pause, Restart) are kept clear of the safe area, with buttons 44 pt tall. |
| (c) Tap-to-hit, the web's aimed attack | Done (see below). The tap ring, the zone mark, the target marker (name, health, incoming), the toast (move and outcome) and the idle/awake fade are all drawn. |
| (b) The stick and gestures | Done: `TouchGestures` is a port of gesture.js (stick against look by where the touch starts, tap/drag/hold, double tap, two-finger zoom). The look drives `Follow.Look`, the zoom `Follow.Zoom`, and the stick sends the 8-way keys. The run has no button (the web has none); it starts at deflection 0.6. |
| (c) Both attack schemes, the player's choice remembered | Done: Body (tap the man) or Buttons (the fan of 6), kept in PlayerPrefs (`LiveTouch.Choose`). The Buttons fan sends place keys: an approximation, see the known issues. |
| (d) Guard, Crawl, Lock, Jump, Step out, Action, Art, Sidearm, Horse | Done. `TouchLayout.Place` ports the CSS cascade (boxer.css's phone block, fightui.css narrow/tiny, landscape short-height, Safari's 400 px height). Guard is held; the rest are taps. |
| (e) The touch HUD status | Done: name, tag (down, dazed, reeling, bleeding), health, stamina, adrenaline, low at the left. |
| (e) The battle orders column | Done (f5c6da8da, hub folder Player). On touch, BattleHud shows a top-left column of 52 by 44 buttons with no key hints, and a full-width strength bar upright. Not yet seen in a still. |
| (f) The menus upright | Started. On a phone, `MenuRouter.PhoneScale` (hub folder Menu/UI) draws the menu at the web's CSS px (round(dpi/160)), so 393 by 852 upright brings in the menu's existing `narrow` breakpoint. Not yet checked with UiFit at 393x852 and 852x393 (`-uiFitSizes 393x852,852x393`, needs a GPU). |
| Proof stills | Not made. Wanted under unity/Docs~/lead/proof/mac-phone/: a duel (LivePlay "keys" mode with touch, -hacsPhone, `HudPanelScale.DpiOverride = 460`, `LiveTouch.SafeOverride`) and a battle (HudShots `-hudTouch -hacsPhone -hudDpi 460`), each upright and on its side. |
| iOS build | Not made. Use `PlayerBuild.BuildIos` with `-hacsOut ~/.../aw-builds/ios-phone1`. |

## Why a tap kicked, and the fix

The old `LiveTouch` mapped a tap to a zone by the distance to the nearest bone (`TouchControls.ZoneAt`), then threw a fixed strike for that zone (`TouchControls.StrikeFor`: the head got a Jab, the body a Teep push kick, the legs a LowKick), whatever the weapon. It also fired on pointer-down, so the start of a drag struck too.

The fix:

- The tap is decided on release (`TouchGestures`).
- `TouchAim` projects the foe's figure: particles 0, 1, 8, 13 and 14, in web px, i.e. screen px divided by `HudPanelScale` / DisplayScale.
  - The foe is the lock if there is one. Otherwise, in a duel, the other man; otherwise the nearest standing enemy in front, within 8 m.
- `FightUi.PlaceOnHim` then gives the zone and the side, and `HostPad.ClickKey` turns them into the `click-<zone>-<l|m|r>` key.
- The host picks the move as the desktop click does.
- `LiveMouse.Click` now goes through the same `LiveMouse.KeyAt`/`TouchAim`, so the desktop click and the touch share one path.
- A miss sends nothing: the ring pulses (the "nudge"), as target.js does.
- The old API (TouchZone, ZoneAt, StrikeFor, PartOf, Word) is removed.

## The run stopgap (Shift past 0.6)

`LiveTouch.StickActions(delta, amount)` gives:

- nothing below the dead zone (0.12);
- the 8-way move keys above it;
- from 0.6, also `FightAction.Run`, which is held Shift, so HostPad's keyThrottle ramps over 1.5 s.

Easing back under 0.6 lets Shift go, which ends the run. This approximates control.js (walkFrom 0.3, fullFrom 0.55, runFrom 0.6) until the pad has an analog stick.

## Where U-TOUCHDATA's fields plug in

- **The strike name, `CSharpSim.StrikeOf(id)`**: feed it to `LiveTouch.ShowIncoming(move)` each frame, for the foe the marker stands on. The marker's incoming line is already built and worded (`LiveTouch.MoveWords`). Until then it is only fed from the FeelEvent fallback (`LiveFeel.Heard`).
- **HostPad's last ask (move, zone, side, group, time)**: use it for the toast at press time (its move name now) and for the reticle's colour. `LiveTouch.LastPlace`/`LastKey` hold the tap's own guess today. The outcome stays on `OutcomeOf(FeelEvent)`.
- **The analog stick (a `stick` field on the tick from LiveKeys)**:
  - In `LiveTouch.SetStick(delta, amount)`, write the stick vector into the field and stop sending the 8-way keys and Shift from `StickActions`.
  - Keep `StickActions` for the keyboard-only fallback, or delete it with its test (`TouchPhoneTests.TheStickRunsPastTheWebsThresholdAndStopsUnderIt`).

## Hub-folder commits

- 790104d69 `[hub folder Viewer/Live] LiveFeel.Heard`: an event raised for each feel event as it is heard. The file has non-UTF8 bytes, so edit it in binary mode.
- 62a9e2e5c `[hub folder Menu/Core] HudWords`: the touch.*, fightui.group.* and fightui.outcome.* words, EN and ZH, from ui-fight.js.
- f5c6da8da `[hub folder Player] BattleHud`: the touch orders column.
- c0aec726a `[hub folder Menu/UI] MenuRouter.PhoneScale`: the menu at the web's CSS px on a phone.

## Gate

- Last full run, `^Hacs\.Viewer\.`, EditMode, -nographics: 984 tests, 959 passed, 7 failed, 18 skipped.
- The 7 failures were all from this branch:
  - six were the HudPanelScaleTests touch-target cases, which read the old LiveTouch's element names;
  - one was the iPhone SE Buttons stick sitting on the status.
- Both are fixed in the last commit. The touch tests (HudPanelScaleTests, TouchPhoneTests, IosRound2Tests: 56) now pass 56/56.
- The full gate was not rerun after the fix.

## Tests

- Tests/TouchPhoneTests.cs:
  - the layout at 393x852, 852x393, 375x667 and 1280x720 in both schemes (in the safe area, at least 44 pt, no overlaps, over the footer);
  - the gesture zoning;
  - `TouchAim.Place` on a fixed figure (head, body, legs, sides, three misses, the least figure for a far man);
  - the stick's run;
  - `WebScale`;
  - `FromSafeArea`;
  - `OutcomeOf`/`MoveWords`/`FirstName`.
- IosRound2Tests: the old ZoneAt/StrikeFor tests are removed. The keys test now uses `Tap` and `SetStick`.

## Known issues

- **The Buttons scheme approximates**: its six buttons send place keys (body-m, body-r, head-m, legs-m, body-l, and the push as Teep), not the web's per-style moves list. Exact parity needs a moves list per style and an `ask-<move>` key in HostPad (to ask of the hub).
- **No hold/shove**: the web's long press within airReach 0.9 has no order in the pad yet. `TouchGestureKind.Hold` is recognised but sends nothing.
- **A web layout overlap, fixed here and not on the web**:
  - Buttons upright: Step out moves to bottom 48 (the web's 72 overlapped the fan's outer button by 13 px).
  - On its side at Safari's height: the fan's buttons shrink with the fan (50 px), because the web's 68 px overlapped by up to 10 px.
- `PlaceOnHim`'s px thresholds are in web px, which is why `TouchAim` scales by the panel. On a desk, a DisplayScale other than 1 should be checked.
- The menu on a phone (slice (f)) is unchecked: Versus and Rosters may overflow upright.
- `LivePlayTests`' key-session test can flake when several Unity copies run. Rerun it alone.
