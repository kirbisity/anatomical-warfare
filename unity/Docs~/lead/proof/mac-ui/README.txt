mac/ui-fit (2026-12-18): does every label fit its frame, at 1920x1080, 2560x1440 and Windows 125% / 150%?

How measured
- Menus: Hacs.Viewer.Showcase.Editor.UiFit.Menus -uiFitOut DIR -uiFitSizes 1920x1080,2560x1440 (batch editor, graphics on).
  Every menu screen: home, Battle Mode, Deadliest Warrior, settings, armour, weapons, units, a war, a battle setup, the custom battle, a duel.
  The menu panel is ConstantPixelSize at scale 1. Windows display scaling therefore leaves its pixels unchanged, so 125% / 150% are the same pictures as 100%.
- Battle HUD: BigBattleProof -hacsBattle custom100 -proofSize WxH -hudShots DIR -hudDpi N.
  N = 96 / 120 / 144 is the dpi Windows reports at 100 / 125 / 150%. HudPanelScale's ConstantPixelSize copies get the scale ConstantPhysicalSize gives at that dpi.
- Each still writes fit.txt beside it: UiFit.Check lists every shown text whose measured size exceeds its box (beyond 0.75 px), or that is cut by an ancestor hiding overflow, or that is off the screen.
  Scrolled lists, the home's gradient-title strips (cut on purpose), and off-camera marks wholly off the screen are not counted.

Found
1. Deadliest Warrior (Menu/UI/Versus/VersusScreen.cs), every resolution.
   Back, Watch / Play red / Play blue, the Scene title, the 12 place buttons, Fight and Random fight are laid out 0 px tall.
   Their frames are thin lines, and the words spill below them and over each other: "the button clips and the brim does not align with the text".
   Cause: the root column holds the corners row, whose fighter lists are as tall as the whole roster (flex-basis auto). The column overflows, and flex-shrink (default 1) squeezes the small buttons to nothing.
   Fix (hub-owned, not committed here): hub-proposed-ui-fit.patch.
     VersusScreen.cs:55  _back flexShrink 0
     VersusScreen.cs:61  row flexBasis 0 and minHeight 0 (the corners take what is left; their lists scroll)
     VersusScreen.cs:72  _panel.Root flexShrink 0
     VersusScreen.cs:75  _fight flexShrink 0
     VersusScreen.cs:84  _randomFight flexShrink 0
2. Units roster card (Menu/UI/Rosters/RostersScreen.uss:212, .roster-price).
   "12657 oz silver (PPP) a season" is 217 px of nowrap text in a 210 px column, 7 px over. Fix: white-space: normal (in the same patch).
3. Battle HUD (LiveHud, the Battle Mode HUD, HudPanelScale): no text cut, and the frames sit on their words at all four settings. No change needed.
   Note: at 2560x1440 on 100% the HUD is drawn at 96 dpi (1x), so it is small on a 27" screen. That is a size choice, not a fit fault.

Sheets
- menus-before-after.jpg: before / after at both sizes. "After" is the patch applied locally only.
- versus-zoom-before-after.jpg
- hud-four-settings.jpg

Round 2 (the hub's call): the HUD's size follows the screen's height
- HudPanelScale.Fitted(dpiScale, assetScale, width, height) = min(dpiScale * max(1, height / 1080), assetScale * min(width / 1280, height / 720)).
  - Windows dpi stays on top, as before.
  - The HUD grows with height above 1080p and never shrinks below the dpi's own scale.
  - The cap keeps at least 1280x720 of HUD pixels, which is the room at 1080p 150%.
  - Proportions only, no resolution table.
- A resize now re-applies the scale even when the dpi has not changed.
- Scales before -> after:
  - 1920x1080 at 96 / 120 / 144: 1 / 1.25 / 1.5 (unchanged)
  - 2560x1440 at 96 / 120 / 144: 1 / 1.25 / 1.5 -> 1.333 / 1.667 / 2
  - 3840x2160 at 96 / 144: 1 / 1.5 -> 2 / 3
- Fit check (UiFit via HudShots, custom100, 3 stills each, 8 settings): 0 HUD texts cut.
  One exception: at 2560x1440 at 144, one "BROKEN" body mark over a man at the top edge sat 0.9 px past the screen. That mark follows the man in the world; it is not a HUD frame.
- Sheet: hud-height-scale-before-after.jpg.

Round 3 (the hub's call): exempt the touch controls
- Finding: the touch controls never had a panel of their own.
  - ShowcaseDirector made the LiveTouch GameObject a child of its own object, which carries the HUD's UIDocument. A UIDocument under another's GameObject joins that one's panel.
  - So the controls always drew at the HUD's scale. In the editor this also showed as UIDocument's assertion in LiveTouch.OnEnable.
  - Fix: the LiveTouch object now sits in the director's scene, not under it.
- Finding: the old constant physical size (dpi / 96) cannot be kept literally on a phone.
  - At 460 dpi that is 4.79x, which leaves 533x246 panel units.
  - The buttons come out at 76 pt, run off the screen, and cover the stick. See the middle row of touch-phone-before-after.jpg.
- Rule kept to the hub's intent (finger targets are at least 44 pt, whatever the height rule does):
  - HudPanelScale.ScaleFor(..., leastTarget) = max(the HUD's fitted scale, (1/3 inch * dpi) / leastTarget).
  - LiveTouch passes its smallest control side (LeastTarget, a 48-unit button height).
  - A third of an inch is Apple's 44 pt where the point is largest (a 2x iPad at 264 ppi). On a 3x iPhone at 460 ppi it is 48 pt or more.
  - The rule uses the dpi only; there is no device table.
  - The desktop HUD keeps the round-2 rule unchanged.
- Tests (TouchTargetsAtLeast44Points), measured on the built controls:
  - iPhone 15 (1179x2556 at 460) and iPhone 15 Pro Max (1290x2796 at 460), both orientations: 51 pt (48 units x 3.19 / 3 px per pt).
  - iPad Pro 12.9 (2048x2732 at 264), both orientations: 44 pt or more.
  - The touch scale is never below the HUD's.
- Phone stills: 2556x1179 at 460 dpi, before / literal physical / after. 0 texts not fitting after. Sheet: touch-phone-before-after.jpg.
