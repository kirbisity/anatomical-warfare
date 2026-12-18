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
