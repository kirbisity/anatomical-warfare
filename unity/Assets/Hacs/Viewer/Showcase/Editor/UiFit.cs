using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Hacs.Menu.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// (mac/ui-fit) Whether the game's text fits its frames, at a screen's size and display scale. <see cref="Check"/> walks a panel's tree and names
    /// every shown text that does not fit: wider or taller than the box it is laid out in (a label shrunk under its words, a button narrower than its
    /// word), cut by an ancestor that hides its overflow, or off the screen. <see cref="Menus"/> draws each menu screen into a PNG at the sizes asked,
    /// with the check written beside it:
    /// <c>Unity -batchmode -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.UiFit.Menus -uiFitOut DIR -uiFitSizes 1920x1080,2560x1440 -quit</c>
    /// (a graphics device is needed: not -nographics). The menu's panel is ConstantPixelSize at scale 1, so Windows' display scaling does not change
    /// its pixels; the HUD's panels follow the screen's dpi (HudPanelScale), drawn at a given dpi by HudShots' <c>-hudDpi</c>.
    /// The menu is drawn as Menu/Editor/MenuCapture draws it (the runtime's panel calls by reflection, Unity 6000.6.12f1).
    /// </summary>
    public static class UiFit
    {
        private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>A pixel of slack: text a fraction of a pixel over its box is not cut.</summary>
        public const float Slack = 0.75f;

        /// <summary>Every shown text of <paramref name="root"/>'s tree that does not fit, one line each (empty: all fit).</summary>
        public static List<string> Check(VisualElement root)
        {
            var found = new List<string>();
            if (root == null || root.panel == null) return found;
            Rect screen = root.panel.visualTree.worldBound;
            root.Query<TextElement>().ForEach(t =>
            {
                if (string.IsNullOrEmpty(t.text) || !Shown(t)) return;
                // (the home's gradient title: strips of the word, each cut on purpose, its line box taller than its capitals by design)
                for (VisualElement up = t.hierarchy.parent; up != null; up = up.hierarchy.parent) if (up is GradientTitle) return;
                Rect box = t.contentRect;
                if (box.width <= 0 && box.height <= 0) return;
                bool wraps = t.resolvedStyle.whiteSpace == WhiteSpace.Normal || t.resolvedStyle.whiteSpace == WhiteSpace.PreWrap;
                Vector2 need = wraps ? t.MeasureTextSize(t.text, box.width, VisualElement.MeasureMode.AtMost, 0, VisualElement.MeasureMode.Undefined)
                                     : t.MeasureTextSize(t.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                string what = Name(t);
                if (!wraps && need.x > box.width + Slack) found.Add($"{what}: text {need.x:0.#} wide in a box {box.width:0.#} wide");
                if (need.y > box.height + Slack) found.Add($"{what}: text {need.y:0.#} tall in a box {box.height:0.#} tall");
                Rect at = t.worldBound;
                bool inList = false;
                for (VisualElement up = t.hierarchy.parent; up != null; up = up.hierarchy.parent)
                {
                    if (!Hides(up)) continue;
                    // (a list's viewport cuts what is scrolled away: scrolling, not a text too big for its frame)
                    if (up.ClassListContains(ScrollView.viewportUssClassName)) { inList = true; break; }
                    Rect clip = up.worldBound;
                    if (at.xMin < clip.xMin - Slack || at.xMax > clip.xMax + Slack || at.yMin < clip.yMin - Slack || at.yMax > clip.yMax + Slack)
                        found.Add($"{what}: cut by {Name(up)} (the text's box {Show(at)}, the clip {Show(clip)})");
                    break;
                }
                // (a mark over a man off the camera, wholly off the screen, is where its man is: only one partly cut counts)
                bool away = t.resolvedStyle.position == Position.Absolute && !at.Overlaps(screen);
                if (!inList && !away && (at.xMin < screen.xMin - Slack || at.xMax > screen.xMax + Slack || at.yMin < screen.yMin - Slack || at.yMax > screen.yMax + Slack))
                    found.Add($"{what}: off the screen ({Show(at)} on {Show(screen)})");
            });
            return found;
        }

        // (the overflow a style sheet gives is not in resolvedStyle: VisualElement's internal ShouldClip, read by name)
        private static readonly MethodInfo ShouldClip = typeof(VisualElement).GetMethod("ShouldClip", Any, null, Type.EmptyTypes, null)
            ?? throw new MissingMethodException("VisualElement", "ShouldClip");

        private static bool Hides(VisualElement e) => (bool)ShouldClip.Invoke(e, null);

        private static bool Shown(VisualElement e)
        {
            for (; e != null; e = e.hierarchy.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden || e.resolvedStyle.opacity <= 0.01f) return false;
            return true;
        }

        private static string Name(VisualElement e)
        {
            var sb = new StringBuilder();
            sb.Append(e.GetType().Name);
            if (!string.IsNullOrEmpty(e.name)) sb.Append('#').Append(e.name);
            foreach (string c in e.GetClasses()) sb.Append('.').Append(c);
            if (e is TextElement t) sb.Append(" \"").Append(t.text.Length > 40 ? t.text.Substring(0, 40) + "..." : t.text).Append('"');
            return sb.ToString();
        }

        private static string Show(Rect r) => string.Format(CultureInfo.InvariantCulture, "{0:0.#},{1:0.#} {2:0.#}x{3:0.#}", r.x, r.y, r.width, r.height);

        // ---- the menu's screens --------------------------------------------------------------------------------------------------------------------

        public static void Menus()
        {
            string outDir = Argument("-uiFitOut") ?? throw new ArgumentException("-uiFitOut <dir> is required");
            Directory.CreateDirectory(outDir);
            Type utility = typeof(PanelSettings).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility") ?? throw new MissingMemberException("UIElementsRuntimeUtility");
            MethodInfo updatePanels = Method(utility, "UpdatePanels", Type.EmptyTypes);
            MethodInfo repaintPanels = Method(utility, "RepaintPanels", null);
            MethodInfo renderPanel = Method(utility, "RenderPanel", null);
            MethodInfo apply = Method(typeof(PanelSettings), "ApplyPanelSettings", Type.EmptyTypes);
            var report = new StringBuilder();
            int failures = 0;

            foreach (string size in (Argument("-uiFitSizes") ?? "1920x1080,2560x1440").Split(','))
            {
                string[] wh = size.Split('x');
                int width = int.Parse(wh[0]), height = int.Parse(wh[1]);
                // (a fresh scene per size: a panel keeps the render texture it was first drawn into)
                EditorSceneManager.OpenScene("Assets/Hacs/Menu/Scenes/Menu.unity");
                MenuRouter router = UnityEngine.Object.FindAnyObjectByType<MenuRouter>() ?? throw new InvalidOperationException("no MenuRouter");
                var document = router.GetComponent<UIDocument>();
                PanelSettings settings = document.panelSettings;
                var target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
                settings.targetTexture = target;
                apply.Invoke(settings, null);
                router.Open(1);
                router.Backdrop.Seek(4f);
                IPanel panel = document.rootVisualElement.panel;
                MethodInfo repaint = Method(panel.GetType(), "Repaint", Type.EmptyTypes);

                void Shoot(string screen)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        updatePanels.Invoke(null, null);
                        repaintPanels.Invoke(null, new object[] { false });
                        repaintPanels.Invoke(null, new object[] { true });
                        renderPanel.Invoke(null, new object[] { panel, true });
                        renderPanel.Invoke(null, new object[] { panel, false });
                        repaint.Invoke(panel, null);
                    }
                    var shot = new Texture2D(width, height, TextureFormat.RGBA32, false);
                    RenderTexture.active = target;
                    shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    RenderTexture.active = null;
                    string name = screen + "-" + width + "x" + height;
                    File.WriteAllBytes(Path.Combine(outDir, name + ".png"), shot.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(shot);
                    List<string> cut = Check(document.rootVisualElement);
                    failures += cut.Count;
                    report.Append("== ").Append(name).Append(": ").Append(cut.Count).Append(" not fitting\n");
                    foreach (string line in cut) report.Append("  ").Append(line).Append('\n');
                    File.WriteAllText(Path.Combine(outDir, "fit.txt"), report.ToString());
                    Debug.Log("[uifit] " + name + ": " + cut.Count + " not fitting");
                }

                void Open(string method, params object[] args)
                {
                    try { Method(typeof(MenuRouter), method, null).Invoke(router, args); }
                    catch (Exception e) { Debug.LogError("[uifit] " + method + ": " + (e.InnerException ?? e)); }
                    router.Backdrop.Seek(4f);
                }

                Shoot("01-home");
                foreach (var (shot, action) in new[] { ("02-levels", HomeAction.Battle), ("03-versus", HomeAction.Versus), 
                             ("05-settings", HomeAction.Settings), ("06-armour", HomeAction.Armour), ("07-weapons", HomeAction.Weapons), ("08-units", HomeAction.Units) })
                {
                    router.OnHomeChosen(action);
                    router.Backdrop.Seek(4f);
                    Shoot(shot);
                    router.Back();
                }
                object catalog = typeof(MenuRouter).GetField("_catalog", Any)?.GetValue(router);
                IEnumerable<Hacs.Menu.War> wars = catalog?.GetType().GetMethod("Wars", Any)?.Invoke(catalog, null) as IEnumerable<Hacs.Menu.War>;
                Hacs.Menu.War first = null;
                if (wars != null) foreach (Hacs.Menu.War w in wars) { first = w; break; }
                router.OnHomeChosen(HomeAction.Battle);
                if (first != null)
                {
                    Open("OpenWar", first.Key);
                    Shoot("09-war");
                    if (first.BattleKeys.Count > 0) { Open("OpenBattleSetup", first.BattleKeys[0]); Shoot("10-setup"); router.Back(); }
                    router.Back();
                }
                Open("OpenCustomPicker");
                Shoot("11-custom");
                router.Back();
                if (Hacs.Menu.Duels.All.Count > 0) { Open("OpenDuel", Hacs.Menu.Duels.All[0].Key); Shoot("12-duel"); router.Back(); }
                Open("OpenSandbox");
                Shoot("13-sandbox");
                router.Back();
                if (first != null && first.BattleKeys.Count > 0)
                {
                    router.OnHomeChosen(HomeAction.Battle);
                    Open("OpenWar", first.Key);
                    Open("AskSide", Hacs.Menu.GameRequest.Battle(first.BattleKeys[0]), null, null);
                    Shoot("14-side-pick");
                    // (the side pick is an overlay over the root, which Back does not close: left, it lay over the face screen's shot)
                    document.rootVisualElement.Q("side-pick")?.RemoveFromHierarchy();
                    typeof(MenuRouter).GetField("_overlay", Any)?.SetValue(router, null);
                    router.Back();
                    router.Back();
                }
                Type launcher = null;
                foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                    launcher = launcher ?? assembly.GetType("Hacs.Player.FaceMaker.FaceLauncher");
                if (launcher != null)
                {
                    try { launcher.GetMethod("Open", new[] { typeof(MenuRouter) }).Invoke(null, new object[] { router }); }
                    catch (Exception e) { Debug.LogError("[uifit] face: " + (e.InnerException ?? e)); }
                    router.Backdrop.Seek(4f);
                    Shoot("15-face");
                    router.Back();
                }

                settings.targetTexture = null;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
            File.WriteAllText(Path.Combine(outDir, "fit.txt"), report.ToString());
            Debug.Log("[uifit] " + failures + " texts not fitting in all; " + Path.Combine(outDir, "fit.txt"));
        }

        private static MethodInfo Method(Type type, string name, Type[] parameters) =>
            (parameters == null ? type.GetMethod(name, Any) : type.GetMethod(name, Any, null, parameters, null)) ?? throw new MissingMethodException(type.FullName, name);

        internal static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
