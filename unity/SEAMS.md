# Seams: the menu pilot

The team lead owns these boundaries; developers fill in the insides and may not
change a public signature without the lead. Source frozen at HACS `37c54d48`.

## Assemblies

| Assembly | Folder | References | Rule |
|---|---|---|---|
| `Hacs.Menu` | `Assets/Hacs/Menu/Core/` | nothing (`noEngineReferences: true`) | Pure C#. No `UnityEngine`. Tested by `dotnet test` and by Unity. |
| `Hacs.Menu.UI` | `Assets/Hacs/Menu/UI/` | `Hacs.Menu`, UnityEngine, UI Toolkit | Presentation only. All text and data come through `Hacs.Menu`. |
| `Hacs.Menu.Tests` | `Assets/Hacs/Menu/Tests/` | `Hacs.Menu`, NUnit | EditMode tests at the core's boundary. |

The core may never reference the UI assembly (enforced by the asmdef references).

## Core API (`namespace Hacs.Menu`)

```csharp
public enum Lang { En, Zh }

public readonly struct Localized {               // a {en, zh} pair, as pick() reads it
    public Localized(string en, string zh);
    public string En { get; } public string Zh { get; }
    public string Pick(Lang lang);               // zh falls back to en when empty
}

public sealed class Strings {                    // t(), tname(), setLang(), as src/i18n.js
    public static Strings FromJson(string uiJson, string namesJson, Lang lang);
    public Lang Lang { get; }
    public event System.Action LangChanged;
    public void SetLang(Lang lang);
    public string T(string key, System.Collections.Generic.IReadOnlyDictionary<string, string> vars = null); // unknown key -> key
    public string Name(string english);          // tname(): English proper name -> current language
}

public sealed class Battle {                      // one SCENARIOS entry, as the menu reads it
    public string Key { get; } public string Title { get; } public string Place { get; } public bool HasCast { get; }
}

public sealed class War {                         // one BATTLE_BRANCHES entry
    public string Key { get; } public Localized Title { get; } public Localized Years { get; }
    public Localized Blurb { get; } public System.Collections.Generic.IReadOnlyList<string> BattleKeys { get; }
    public System.Collections.Generic.IReadOnlyList<string> Emblems { get; } public string Poster { get; } // may be null
}

public sealed class MenuCatalog {
    public static MenuCatalog FromJson(string catalogJson);
    public System.Collections.Generic.IReadOnlyDictionary<string, Battle> Battles { get; }
    public System.Collections.Generic.IReadOnlyList<War> Wars();   // as battleBranches(): placed wars + "Other battles" if any unplaced
}

public readonly struct PathCommand { public char Op { get; } public float[] Args { get; } } // absolute, normalised
public static class SvgPath {
    public static System.Collections.Generic.IReadOnlyList<PathCommand> Parse(string d); // M L H V C S Q A Z, relative and absolute
}
public static class PathGeometry {
    public static System.Collections.Generic.IReadOnlyList<PathCommand> ToDrawable(System.Collections.Generic.IReadOnlyList<PathCommand> commands); // M L C Q Z only: arcs -> cubics (SVG F.6.5/F.6.6, <= 90 degrees each)
}
public sealed class IconSet {                     // icons.json
    public static IconSet FromJson(string iconsJson);
    public System.Collections.Generic.IEnumerable<string> Names { get; }
    public bool Has(string name);
    public System.Collections.Generic.IReadOnlyList<PathCommand> Commands(string name); // drawable; null if unknown
    public float StrokeWidth(string name);        // 24-unit viewBox; default 1.5
    public Emblem Emblem { get; }                 // ViewBox, Stroke ("#d8b25e"), StrokeWidth, Shapes[{Commands, StrokeWidth?, Opacity?}]
}
```

## Data (converted by script, never by hand)

`Tools~/export-menu-data.mjs` (Node 22, run from the repo root) imports the source modules and writes
`Assets/Hacs/Menu/Data/`: `ui-strings.json`, `names.json`, `catalog.json`, `icons.json` (icon name -> SVG path `d`,
plus the emblem). Re-running it on the frozen source must reproduce the files byte for byte.

As built (S1):
- `SvgPath.Parse` returns ops `M L C Q A Z` only: H/V -> L, S -> C, T -> Q (reflected control point); arc args `rx ry rot large sweep x y`.
- `icons.json`: `{ icons: {name: d}, strokeWidths: {name: w}, emblem: {viewBox, stroke, strokeWidth, shapes: [{d, strokeWidth?, opacity?}]} }`; circles, ellipses and rects are converted to `d`.
- `catalog.json`: `{ lastGateTitle, battles: {key: {title, place, hasCast}}, wars: [...], other: {...} }`; `MenuCatalog.LastGateTitle` exposes the title.
- `Battle` and `War` have internal constructors.
- `Strings.Name()` covers exact lookup and the kit tail only; `personalName` and `tlist` are deferred.

## UI (`namespace Hacs.Menu.UI`)

| Type | Kind | Owns |
|---|---|---|
| `Theme.uss` | USS | The tokens from `boxer.css` L5-41 as USS variables; font assets as `url()` variables (variable fonts at their default instance) |
| `IconElement` | `VisualElement` | Draws an icon from `icons.json` with `Painter2D`, stroke = resolved `color` |
| `CornerBrackets`, `DiamondRule` | `VisualElement` | The gold L-corners and the diamond rule |
| `MenuBackdrop` | `VisualElement` | Poster crossfade, drift and veil, paced by `posters.json` (timeline in Core `BackdropTimeline`); `Seek(seconds)` is deterministic; `SetGroup` picks the screen's posters; no embers |
| `HomeScreen` | UXML + USS + controller | The home screen; raises `Chosen(HomeAction)`; sizes from Core `HomeLayout`, letter-spacing from Core `Tracking` (`<cspace>`). Only Battle navigates (to `LevelsScreen`); the other cards log `[menu] <action>: no screen yet` until their screens exist |
| `ScreenHead` | UXML + USS + helper | The head of every screen but the home (Back, title between `FlankRule`s, line); a screen includes `ScreenHead.uxml` as an `<ui:Instance>` (with `style="width: 100%; max-width: 980px;"`), wraps it, and calls `Bind` and `Layout`; sizes from Core `ScreenLayout` |
| `FlankRule` | `VisualElement` | The half rule beside a title (fading line, lozenge) |
| `LevelsScreen` | UXML + USS + controller | Battle Mode (menu.js `levels()`): custom card, tutorial card (yard/battle switch, Start), war cards with picture, emblems, count; grid from Core `LevelsLayout`, emblems from Core `Emblems`. Raises `Back`, `CustomChosen`, `TutorialStarted(part)`, `WarChosen(key)`; the router logs the last three until their screens exist. A war's own screen (`branchScreen`) is not built yet |
| `Gradients.ScreenGround()` | texture | The ground every screen but the home has over the backdrop (`boxer.css` L2624); the router gives it to a pushed screen unless `ownGround` |
| `MenuRouter` | `MonoBehaviour` | Owns the `UIDocument`, loads data from serialized TextAssets, swaps screens, Back, sets the breakpoint classes (Core `Breakpoints`) |
| `Hacs.Menu.Editor` | Editor asmdef | `MenuSceneBuilder` (builds `Scenes/Menu.unity` and the PanelSettings), `MenuCapture` (`-executeMethod` PNG render) |

Responsive rules (`max-width: 760px` etc.) become classes the router sets on geometry change: `.narrow`, `.short`, `.very-short`.
