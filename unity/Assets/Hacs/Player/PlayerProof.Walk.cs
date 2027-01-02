using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Hacs.Menu;
using Hacs.Menu.Setup;
using Hacs.Menu.UI;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Hacs.Player
{
    /// <summary>
    /// (gap items C3, D1, R4, T4) <c>-hacsWalk [custom,dw,rosters,tutorial,sandbox,settings]</c>: the game's main paths walked in the built player by the screens'
    /// own buttons (a NavigationSubmit on each, as the existing proof presses cards) and the placing map's own pointer events, each step a row of
    /// <c>walk.md</c> (path, step, pass or FAIL, its still, a note) with the exceptions and errors logged while it ran. A step that fails is written and the
    /// walk goes on. The player's prefs are written by the walk as by a player: the caller keeps a copy of them and puts it back. Paths not in "all"
    /// (PlayerProof.Check.cs): canal (the canal town's three weathers), hitfeel (the Hit feel rows and a played duel's feel measured), zh (the duels and the
    /// loading card in Chinese), layout (the setup's adds, the battle tutorial's card over the orders), ground-KEY (a custom battle on the ground KEY, picked and watched: its stills). The settings path leaves the quality at Phone Low: walk it last.
    /// </summary>
    public sealed partial class PlayerProof
    {
        private string _walk;
        private string _walkPath;
        private string _walkNote;
        private readonly List<string[]> _walkRows = new List<string[]>();
        private sealed class WalkFail : Exception { public WalkFail(string m) : base(m) { } }

        private static void Fail(string why) => throw new WalkFail(why);
        private static void Expect(bool ok, string why) { if (!ok) throw new WalkFail(why); }
        private void Note(string text) => _walkNote = string.IsNullOrEmpty(_walkNote) ? text : _walkNote + "; " + text;

        private static List<string> WalkPaths(string asked) =>
            asked == "all" ? new List<string> { "custom", "dw", "rosters", "tutorial", "sandbox", "settings" } : new List<string>(asked.Split(','));

        private IEnumerator WalkBody()
        {
            Line("player " + Application.version + " unity " + Application.unityVersion + ", " + Screen.width + "x" + Screen.height + "; the walk: " + _walk);
            LiveGameFlow.ReturnAfterEnd = -1f;
            yield return Until(() => AtMenu(), 60, "the menu");
            yield return new WaitForSecondsRealtime(2f);
            foreach (string path in WalkPaths(_walk))
            {
                _walkPath = path.Trim();
                Line("== path " + _walkPath);
                IEnumerator body = _walkPath == "custom" ? WalkCustom() : _walkPath == "dw" ? WalkVersus() : _walkPath == "rosters" ? WalkRosters()
                    : _walkPath == "tutorial" ? WalkTutorial() : _walkPath == "sandbox" ? WalkSandbox() : _walkPath == "settings" ? WalkSettings()
                    : _walkPath == "canal" ? WalkCanal() : _walkPath == "plants" ? WalkPlants() : _walkPath == "hitfeel" ? WalkHitFeel() : _walkPath == "zh" ? WalkChinese() : _walkPath == "layout" ? WalkLayout() : _walkPath == "face" ? WalkFace() : _walkPath == "flags" ? WalkFlags() : _walkPath == "cloth" ? WalkCloth() : _walkPath.StartsWith("kitduel-", StringComparison.Ordinal) ? WalkKitDuel(_walkPath.Substring(8)) : _walkPath.StartsWith("kitline-", StringComparison.Ordinal) ? WalkKitLine(_walkPath.Substring(8)) : _walkPath.StartsWith("kitcrowd-", StringComparison.Ordinal) ? WalkKitCrowd(_walkPath.Substring(9)) : _walkPath.StartsWith("kitcost-", StringComparison.Ordinal) ? WalkKitCost(_walkPath.Substring(8)) : _walkPath.StartsWith("kits-", StringComparison.Ordinal) ? WalkKits(_walkPath.Substring(5)) : _walkPath.StartsWith("hold-", StringComparison.Ordinal) ? WalkHold(_walkPath.Substring(5)) : _walkPath.StartsWith("level-", StringComparison.Ordinal) ? WalkLevel(_walkPath.Substring(6)) : _walkPath.StartsWith("ground-", StringComparison.Ordinal) ? WalkGround(_walkPath.Substring(7)) : null;
                if (body == null && _walkPath.StartsWith("closemen-", System.StringComparison.Ordinal)) body = WalkCloseMen(_walkPath.Substring(9));
                if (body == null && _walkPath.StartsWith("turns-", System.StringComparison.Ordinal)) body = WalkTurns(_walkPath.Substring(6));
                if (body == null && (_walkPath == "picks" || _walkPath == "picks-zh")) body = WalkPicks(_walkPath.EndsWith("zh", StringComparison.Ordinal));
                if (body == null && _walkPath == "editpad") body = WalkEditPad();
                if (body == null && _walkPath == "stories") body = WalkStories();
                if (body == null && _walkPath == "strikes") body = WalkStrikes();
                if (body == null && _walkPath == "posters") body = WalkPosters();
                if (body == null && _walkPath.StartsWith("limbs-", System.StringComparison.Ordinal)) body = WalkLimbs(_walkPath.Substring(6));
                body ??= UiPath(_walkPath);
                if (body == null) { Row("-", "FAIL", null, "no path " + _walkPath); continue; }
                yield return Guard(body, "the path");
                // (whatever the path left: back to the menu's home for the next)
                yield return Guard(Home(), "back to the menu's home");
            }
            int failed = 0;
            foreach (string[] row in _walkRows) if (row[2] != "pass") failed++;
            Line("the walk: " + _walkRows.Count + " steps, " + failed + " failed; exceptions " + _exceptions + ", errors " + _errors);
        }

        // ---- a step: run, caught, its row written -------------------------------------------------------------------------------------------

        /// <summary>Runs <paramref name="body"/> to its end (its nested enumerators run here, so a throw anywhere in it is this step's), then the still, then the row.</summary>
        private IEnumerator Step(string name, IEnumerator body, string still = null)
        {
            int exceptions = _exceptions, errors = _errors, thrown = _thrown.Count;
            _walkNote = null;
            string result = "pass";
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            double began = Time.realtimeSinceStartupAsDouble;
            while (stack.Count > 0)
            {
                object current;
                try
                {
                    if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                    current = stack.Peek().Current;
                }
                catch (Exception e)
                {
                    result = "FAIL";
                    Note(e is WalkFail ? e.Message : e.GetType().Name + ": " + e.Message.Split('\n')[0]);
                    if (!(e is WalkFail)) Line("  " + name + " threw: " + e);
                    break;
                }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
            if (_exceptions > exceptions)
            {
                result = "FAIL";
                var heard = new List<string>();
                for (int i = thrown; i < _thrown.Count; i++) heard.Add(_thrown[i]);
                Note((_exceptions - exceptions) + " exception(s) logged: " + string.Join(" | ", heard));
            }
            if (_errors > errors) Note((_errors - errors) + " error(s) logged");
            string file = null;
            if (still != null)
            {
                file = _walkPath + "-" + still;
                yield return Shot(file);
                file += ".png";
            }
            Row(name, result, file, _walkNote + string.Format(CultureInfo.InvariantCulture, " ({0:F1} s)", Time.realtimeSinceStartupAsDouble - began));
        }

        /// <summary>Runs <paramref name="body"/> (its nested enumerators here), a throw outside its steps written as a FAIL row of its own and the walk let go on.</summary>
        private IEnumerator Guard(IEnumerator body, string what)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            while (stack.Count > 0)
            {
                object current;
                try
                {
                    if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                    current = stack.Peek().Current;
                }
                catch (Exception e)
                {
                    Row(what, "FAIL", null, "outside a step: " + e.GetType().Name + ": " + e.Message.Split('\n')[0]);
                    Line("  " + what + " threw: " + e);
                    foreach (IEnumerator each in stack) (each as IDisposable)?.Dispose();
                    yield break;
                }
                // (a step runs its own: its throw is its row)
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
        }

        private void Row(string step, string result, string still, string note)
        {
            _walkRows.Add(new[] { _walkPath, step, result, still ?? "", (note ?? "").Replace("|", "/").Replace("\n", " ") });
            Line("  [" + result + "] " + _walkPath + " / " + step + (string.IsNullOrEmpty(note) ? "" : ": " + note));
            var md = new StringBuilder("| path | step | result | still | note |\n|---|---|---|---|---|\n");
            foreach (string[] r in _walkRows) md.Append("| ").Append(string.Join(" | ", r)).Append(" |\n");
            File.WriteAllText(Path.Combine(_dir, "walk.md"), md.ToString());
        }

        // ---- the menu's screens ----------------------------------------------------------------------------------------------------------------

        private static MenuRouter Router => Object.FindAnyObjectByType<MenuRouter>();

        private static bool AtMenu() => SceneManager.GetActiveScene().name == LiveLaunch.MenuScene && Router != null && Router.Backdrop != null;

        private static VisualElement MenuRoot => Router.GetComponent<UIDocument>().rootVisualElement;

        private static Strings Words => Router.Strings;

        /// <summary>Back to the home screen at the menu, from a run or a screen.</summary>
        private IEnumerator Home()
        {
            if (GameSession.Current.Phase != GamePhase.Menu || SceneManager.GetActiveScene().name != LiveLaunch.MenuScene)
            {
                if (LiveGameFlow.Running != null) LiveGameFlow.Running.BackToMenu();
                yield return Until(() => AtMenu() && GameSession.Current.Phase == GamePhase.Menu, 90, "back at the menu");
                yield return new WaitForSecondsRealtime(1f);
            }
            MenuRoot.Q("side-pick")?.RemoveFromHierarchy();
            for (int i = 0; i < 12; i++) Router.Back();
            yield return null;
        }

        private static bool Shown(VisualElement e)
        {
            for (; e != null; e = e.hierarchy.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        private static IEnumerable<VisualElement> Roots()
        {
            foreach (UIDocument doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                if (doc.rootVisualElement != null) yield return doc.rootVisualElement;
        }

        /// <summary>The shown button named <paramref name="name"/> under <paramref name="within"/> (every document's root when null).</summary>
        private static Button Named(string name, VisualElement within = null)
        {
            foreach (VisualElement root in within != null ? new[] { within } : Roots())
                foreach (Button b in root.Query<Button>(name).ToList()) if (Shown(b)) return b;
            // (Menu, Restart, Setup and the language stand in the pause: opened as a player opens it, the button is there from the next frame, and answers at once)
            if (within == null && BattleHud.Running != null && BattleHud.Running.InPause(name) is Button held)
            {
                BattleHud.Running.PauseOpen = true;
                return held;
            }
            return null;
        }

        /// <summary>The shown button whose words are <paramref name="text"/> (exactly, or its first line) under <paramref name="within"/>.</summary>
        private static Button Texted(string text, VisualElement within = null)
        {
            foreach (VisualElement root in within != null ? new[] { within } : Roots())
                foreach (Button b in root.Query<Button>().ToList())
                    if (b.text != null && (b.text == text || b.text.Split('\n')[0] == text) && Shown(b)) return b;
            return null;
        }

        private static string ButtonsOn(VisualElement within)
        {
            var words = new List<string>();
            foreach (Button b in within.Query<Button>().ToList()) if (Shown(b)) words.Add(string.IsNullOrEmpty(b.text) ? "#" + b.name : b.text.Split('\n')[0]);
            return string.Join(", ", words);
        }

        /// <summary>Presses a button as the player's click does (its Clickable answers the submit), then lets a frame or two lay the screen out.</summary>
        private IEnumerator Press(Button b, string what)
        {
            if (b == null) Fail("no button '" + what + "' on screen");
            if (!b.enabledInHierarchy) Fail("the button '" + what + "' is disabled");
            Submit(b);
            yield return null;
            yield return null;
        }

        private IEnumerator PressNamed(string name, VisualElement within = null) => Press(Named(name, within), "#" + name);

        private IEnumerator PressText(string text, VisualElement within = null) => Press(Texted(text, within), text);

        private static T Private<T>(object owner, string field) =>
            (T)owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(owner);

        // ---- pointer events on an element (the placing map) ------------------------------------------------------------------------------------

        private static void PointerAt<T>(VisualElement target, EventType type, Vector2 panel, int button = 0) where T : PointerEventBase<T>, new()
        {
            var system = new Event { type = type, mousePosition = panel, button = button, clickCount = 1 };
            using (T e = PointerEventBase<T>.GetPooled(system))
            {
                e.target = target;
                target.SendEvent(e);
            }
        }

        /// <summary>A press at <paramref name="from"/>, moved in steps to <paramref name="to"/>, let go there (panel coordinates): a tap when the two are one.</summary>
        private IEnumerator Drag(VisualElement target, Vector2 from, Vector2 to)
        {
            PointerAt<PointerDownEvent>(target, EventType.MouseDown, from);
            yield return null;
            for (int i = 1; i <= 6 && from != to; i++)
            {
                PointerAt<PointerMoveEvent>(target, EventType.MouseDrag, Vector2.Lerp(from, to, i / 6f));
                yield return null;
            }
            PointerAt<PointerUpEvent>(target, EventType.MouseUp, to);
            yield return null;
        }

        private static readonly MethodInfo FloorToScreen = typeof(FloorView).GetMethod("ToScreen", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>A floor point (the sheet's metres) in the panel's coordinates, through the map's own drawing.</summary>
        private static Vector2 FloorPoint(FloorView floor, double x, double z) => floor.LocalToWorld((Vector2)FloorToScreen.Invoke(floor, new object[] { x, z }));

        // ---- 1. the custom battle ----------------------------------------------------------------------------------------------------------------

        private IEnumerator WalkCustom()
        {
            yield return Step("Battle Mode opens", OpenLevels(), "01-levels");
            yield return Step("custom battle card opens the picker", Wrap(PressNamed("custom", MenuRoot), () => MenuRoot.Q("custom-picker") != null, "the picker"), "02-picker");
            yield return Step("pick a ground and a faction each side", CustomPicks(), "03-picks");
            yield return Step("Fighters and placing opens the setup", Wrap(PressText(Words.T("battle.placing"), MenuRoot), () => MenuRoot.Q<FloorView>() != null, "the placing map"), "04-setup");
            yield return Step("place: a unit picked, a tap, a box, a drag of a man", Placing(), "05-placed");
            yield return Step("formation buttons draw each side up", Formations(), "06-formation");
            yield return Step("save a side, clear it, load it back, delete the save", SaveLoad(), "07-saves");
            yield return Step("start the battle (watched) and play to the verdict", Fight(), "08-verdict");
            yield return Step("Again: a new bout of the same battle", AgainBattle(), "09-again");
            yield return Step("Menu: back to the menu", MenuFromBattle(), "10-menu");
        }

        private static IEnumerator Wrap(IEnumerator first, Func<bool> then, string what)
        {
            yield return first;
            yield return Until(() => then(), 10, what);
        }

        private IEnumerator OpenLevels()
        {
            Router.OnHomeChosen(HomeAction.Battle);
            yield return null;
            yield return null;
            // (the war kept last opens over the levels by itself: its Back forgets it)
            if (MenuRoot.Q("custom") == null || !Shown(MenuRoot.Q("custom"))) { Note("a kept war opened over the levels; Back"); Router.Back(); yield return null; }
            Expect(MenuRoot.Q("custom") != null && Shown(MenuRoot.Q("custom")), "the levels screen with the custom card");
        }

        private IEnumerator CustomPicks()
        {
            VisualElement picker = MenuRoot.Q("custom-picker");
            var maps = picker.Query<Button>().Where(b => b.name != null && b.name.StartsWith("map-", StringComparison.Ordinal)).ToList();
            Expect(maps.Count > 1, "grounds listed: " + maps.Count);
            yield return Press(maps[1], maps[1].name);
            Note("ground " + maps[1].name + " of " + maps.Count);
            picker = MenuRoot.Q("custom-picker");
            foreach (string corner in new[] { "red", "blue" })
            {
                VisualElement row = picker.Q("factions-" + corner);
                Expect(row != null, "the " + corner + " side's factions");
                var tabs = row.Query<Button>().ToList();
                Expect(tabs.Count > 0, corner + " factions listed");
                Button tab = tabs[Math.Min(tabs.Count - 1, corner == "red" ? 1 : 0)];
                yield return Press(tab, tab.name);
                Note(corner + " " + tab.name);
                picker = MenuRoot.Q("custom-picker");
            }
        }

        private static FloorView Floor => MenuRoot.Q<FloorView>();

        private static MusterSheet SheetOf(FloorView floor) => Private<MusterSheet>(floor, "_sheet");

        private IEnumerator Placing()
        {
            FloorView floor = Floor;
            MusterSheet sheet = SheetOf(floor);
            Expect(sheet != null, "the setup's sheet");
            yield return PressText(SetupWords.Of(Words, "clear"), MenuRoot);
            Expect(sheet.Count("red") == 0, "Clear left " + sheet.Count("red") + " red men");
            // a unit picked: the second of the side's list (its card's name is in a Label under the pill)
            var units = sheet.Units("red");
            Expect(units.Count > 0, "red units listed");
            // (the second card of the group open)
            var cards = MenuRoot.Q("pick-entries").Query<Label>("unit-name").ToList();
            Expect(cards.Count > 0, "unit cards shown");
            Label unitName = cards[Math.Min(1, cards.Count - 1)];
            yield return Press(unitName.GetFirstAncestorOfType<Button>(), "unit card");
            string unit = floor.Unit, called = null;
            foreach (var each in units) if (each.Key == unit) called = Words.Name(each.Name);
            Expect(called == unitName.text, "the map's unit is " + unit + ", the card pressed " + unitName.text);
            SideZone zone = sheet.Zone("red");
            double cx = (zone.MinX + zone.MaxX) / 2, cz = (zone.MinZ + zone.MaxZ) / 2;
            // a tap: one man
            yield return Drag(floor, FloorPoint(floor, cx, cz), FloorPoint(floor, cx, cz));
            Expect(sheet.Count("red") == 1, "a tap put " + sheet.Count("red") + " men (one asked)");
            // a box: men over its ground
            double w = (zone.MaxX - zone.MinX) / 4, d = (zone.MaxZ - zone.MinZ) / 4;
            yield return Drag(floor, FloorPoint(floor, cx - w, cz + d * 0.3), FloorPoint(floor, cx + w, cz + d * 1.4));
            int boxed = sheet.Count("red") - 1;
            Expect(boxed > 1, "a box put " + boxed + " men");
            Note("tap 1 man, box " + boxed + " men");
            // a man dragged: from where he stands to open ground
            PlacedMan first = sheet.Men("red")[0];
            double toX = cx - w * 1.5, toZ = cz - d * 1.2;
            yield return Drag(floor, FloorPoint(floor, first.X, first.Z), FloorPoint(floor, toX, toZ));
            PlacedMan moved = sheet.Men("red")[0];
            bool went = Math.Abs(moved.X - first.X) + Math.Abs(moved.Z - first.Z) > 0.5;
            if (!went) foreach (PlacedMan m in sheet.Men("red")) went |= Math.Abs(m.X - toX) < 0.8 && Math.Abs(m.Z - toZ) < 0.8;
            Expect(went, string.Format(CultureInfo.InvariantCulture, "the man dragged from {0:F1},{1:F1} to {2:F1},{3:F1} did not move", first.X, first.Z, toX, toZ));
            // blue: +5 of its first unit (the card's add buttons)
            Button blueTab = null;
            foreach (Button b in MenuRoot.Query<Button>().ToList()) if (b.text != null && b.text.StartsWith(SetupWords.Of(Words, "blue") + "  ", StringComparison.Ordinal)) blueTab = b;
            if (blueTab != null) yield return Press(blueTab, "the blue tab");
            yield return PressText(SetupWords.Of(Words, "clear"), MenuRoot);
            yield return PressText("+5", MenuRoot);
            Expect(sheet.Count("blue") >= 1, "+5 put " + sheet.Count("blue") + " blue men");
            Note("blue +5: " + sheet.Count("blue"));
            Expect(sheet.CanFight, "both sides have men");
        }

        private IEnumerator Formations()
        {
            MusterSheet sheet = SheetOf(Floor);
            Expect(sheet.Formations.Count > 0, "formations listed");
            var red = new List<PlacedMan>(sheet.Men("blue"));
            FormationOption f = sheet.Formations[sheet.Formations.Count > 1 ? 1 : 0];
            yield return PressText(Words.Name(f.Label), MenuRoot);
            var after = sheet.Men("blue");
            bool changed = after.Count != red.Count;
            for (int i = 0; !changed && i < after.Count; i++) changed |= Math.Abs(after[i].X - red[i].X) + Math.Abs(after[i].Z - red[i].Z) > 0.01;
            Expect(changed, "the formation '" + f.Key + "' moved no man");
            Note("formation " + f.Key + " drew " + after.Count + " men up");
        }

        private IEnumerator SaveLoad()
        {
            MusterSheet sheet = SheetOf(Floor);
            int men = sheet.Count("blue");
            Button saveButton = Texted(SetupWords.Of(Words, "saveSide"), MenuRoot);
            Expect(saveButton != null, "the Save side button");
            VisualElement keepRow = saveButton.parent;
            var field = keepRow.parent.ElementAt(keepRow.parent.IndexOf(keepRow) - 1) as TextField;
            Expect(field != null, "the save name field");
            field.value = "walk-throwaway";
            yield return PressText(SetupWords.Of(Words, "saveSide"), MenuRoot);
            Button kept = null;
            foreach (Button b in MenuRoot.Query<Button>().ToList()) if (b.text != null && b.text.StartsWith("walk-throwaway", StringComparison.Ordinal)) kept = b;
            Expect(kept != null, "the side kept in the list");
            yield return PressText(SetupWords.Of(Words, "clear"), MenuRoot);
            Expect(sheet.Count("blue") == 0, "cleared");
            yield return Press(kept, "the kept side");
            yield return PressText(SetupWords.Of(Words, "load"), MenuRoot);
            Expect(sheet.Count("blue") == men, "loaded " + sheet.Count("blue") + " men, " + men + " saved");
            yield return PressText(SetupWords.Of(Words, "delete"), MenuRoot);
            bool gone = true;
            foreach (Button b in MenuRoot.Query<Button>().ToList()) if (b.text != null && b.text.StartsWith("walk-throwaway", StringComparison.Ordinal)) gone = false;
            Expect(gone, "the save deleted");
            Note("saved, cleared, loaded " + men + " men, deleted");
        }

        private IEnumerator Fight()
        {
            yield return PressText(SetupWords.Of(Words, "watch"), MenuRoot);
            yield return PressText(SetupWords.Of(Words, "fight"), MenuRoot);
            yield return PlayToEnd(600f, 4f);
        }

        /// <summary>The run begun by the last press, loaded, played (watched, at <paramref name="speed"/>) to its verdict; its outcome noted.</summary>
        private IEnumerator PlayToEnd(float limit, float speed)
        {
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Menu, 10, "the run begun");
            yield return Until(() => session.Phase != GamePhase.Loading, 240, "loading");
            Expect(session.Phase == GamePhase.Playing || session.Phase == GamePhase.Ended, "after loading: " + session.Phase + " " + session.Outcome);
            LiveWatch live = LiveGameFlow.Running?.Watch;
            Expect(live != null, "a live watch");
            if (speed != 1f) live.Viewer.Playback.SetSpeed(speed);
            Note(session.Request?.Title + ": " + (live.Shown?.FighterCount ?? -1) + " men");
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot(_walkPath + "-playing-" + _walkRows.Count);
            yield return Until(() => session.Phase != GamePhase.Playing || live.Failure != null, limit, "the verdict");
            Expect(live.Failure == null, "the run failed: " + live.Failure);
            Note("verdict '" + session.Outcome + "' at world " + (live.Shown?.Status?.Time ?? -1).ToString("F1", CultureInfo.InvariantCulture) + " s");
            yield return new WaitForSecondsRealtime(1.5f);
        }

        private IEnumerator AgainBattle()
        {
            LiveWatch live = LiveGameFlow.Running?.Watch;
            Expect(live != null, "still in the live scene");
            int seed = live.Seed;
            yield return PressNamed("battle-again");
            yield return Until(() => live.Seed != seed && live.Shown != null && live.Shown.Status != null && (live.Shown.Banner == null || string.IsNullOrEmpty(live.Shown.Banner.text) && !live.Shown.Banner.battle), 60, "a new bout after Again");
            yield return new WaitForSecondsRealtime(2f);
            Expect(Named("battle-again") == null, "the summary still up after Again");
            Note("new bout seed " + live.Seed + ", session " + GameSession.Current.Phase);
        }

        private IEnumerator MenuFromBattle()
        {
            Button menu = Named("battle-menu") ?? Named("hud-menu") ?? Named("hud-banner-menu");
            yield return Press(menu, "Menu");
            yield return Until(() => AtMenu(), 60, "the menu");
            yield return new WaitForSecondsRealtime(1f);
            Expect(GameSession.Current.Phase == GamePhase.Menu, "session " + GameSession.Current.Phase);
        }

        // ---- 2. Deadliest Warrior ----------------------------------------------------------------------------------------------------------------

        private static VisualElement Versus => MenuRoot.Q("versus");

        private IEnumerator WalkVersus()
        {
            yield return Step("Deadliest Warrior opens", Wrap(Open(HomeAction.Versus), () => Versus != null, "the versus screen"), "01-versus");
            yield return Step("carousel: a region, a faction and a card in the red corner", Carousel(), "02-carousel");
            yield return Step("Random fighter in a corner", Randomise(), "03-random");
            yield return Step("kit: an armour chosen for the blue corner", Kits(), "04-kit");
            yield return Step("armour pop-up", ArmourPopUp(), "05-armour-pop");
            yield return Step("stage: play red, then watch; a place picked", StagePick(), "06-stage");
            for (int i = 0; i < 10; i++) { int at = i; yield return Step("creator step " + (i + 1) + " " + FighterCreator.Steps[i], CreatorStep(at), "07-creator-" + (i + 1).ToString("00", CultureInfo.InvariantCulture)); }
            yield return Step("creator: Shape the face hands off to the face screen and back", ShapeFace(), "08-face-back");
            yield return Step("creator: Save to red keeps the fighter", SaveMade(), "09-saved");
            yield return Step("My fighters: keep the blue corner's fighter", KeepFighter(), "10-kept");
            yield return Step("My fighters: edit the made fighter (Copy into the creator)", EditKept(), "11-edit");
            yield return Step("My fighters: delete the throwaway fighters", DeleteKept(), "12-deleted");
            yield return Step("Fight (watched) to the end", VersusFight(), "13-banner");
            yield return Step("Rematch: a new bout", Rematch(), "14-rematch");
            yield return Step("Menu: back to Deadliest Warrior", VersusBack(), "15-back");
            yield return Step("Random fight starts a bout", RandomFight(), "16-random-fight");
        }

        private IEnumerator Open(HomeAction action)
        {
            Router.OnHomeChosen(action);
            yield return null;
            yield return null;
        }

        private static string Text(string name, VisualElement within = null) => (within ?? MenuRoot).Q<Label>(name)?.text;

        private IEnumerator Carousel()
        {
            VisualElement red = Versus.Q("corner-red");
            string before = Text("fighter-name", red);
            var tabs = red.Query<Button>().Where(b => b.name != null && b.name.StartsWith("region-", StringComparison.Ordinal)).ToList();
            Expect(tabs.Count > 1, "regions in the red corner: " + tabs.Count);
            yield return Press(tabs[tabs.Count - 1], tabs[tabs.Count - 1].name);
            red = Versus.Q("corner-red");
            var factions = red.Query<Button>().Where(b => b.name != null && b.name.StartsWith("faction-", StringComparison.Ordinal)).ToList();
            Expect(factions.Count > 0, "factions in the region");
            yield return Press(factions[factions.Count - 1], factions[factions.Count - 1].name);
            red = Versus.Q("corner-red");
            string mid = Text("fighter-name", red);
            // the carousel's own arrows or cards: any button in the corner whose name says next / card
            Button next = null;
            foreach (Button b in red.Query<Button>().ToList()) if (b.name != null && (b.name.Contains("next") || b.name.StartsWith("card-", StringComparison.Ordinal)) && Shown(b) && next == null) next = b;
            if (next != null) yield return Press(next, next.name);
            string after = Text("fighter-name", Versus.Q("corner-red"));
            Note("'" + before + "' -> region/faction '" + mid + "' -> " + (next != null ? next.name : "no carousel button") + " '" + after + "'");
            Expect(before != mid || mid != after, "the red corner's fighter never changed");
        }

        private IEnumerator Randomise()
        {
            VisualElement blue = Versus.Q("corner-blue");
            var seen = new HashSet<string> { Text("fighter-name", blue) };
            for (int i = 0; i < 4; i++) { yield return PressNamed("random", Versus.Q("corner-blue")); seen.Add(Text("fighter-name", Versus.Q("corner-blue"))); }
            Expect(seen.Count > 1, "Random gave the same fighter 4 times");
            Note(seen.Count + " fighters in 4 draws, now '" + Text("fighter-name", Versus.Q("corner-blue")) + "'");
        }

        private IEnumerator Kits()
        {
            VisualElement kit = Versus.Q("corner-blue").Q("kit-panel");
            Expect(kit != null, "the blue corner's kit panel");
            var armours = kit.Query<Button>().Where(b => b.name != null && b.name.StartsWith("armour-", StringComparison.Ordinal)).ToList();
            if (armours.Count == 0)
            {
                // (the kit's editor may be folded: open whatever button shows it)
                Note("kit buttons: " + ButtonsOn(kit));
                foreach (Button b in kit.Query<Button>().ToList()) if (Shown(b)) { yield return Press(b, b.name); break; }
                kit = Versus.Q("corner-blue").Q("kit-panel");
                armours = kit.Query<Button>().Where(b => b.name != null && b.name.StartsWith("armour-", StringComparison.Ordinal)).ToList();
            }
            if (armours.Count == 1 && armours[0].name == "armour-pick")
            {
                // (many armours: the two-step picker)
                string wore = armours[0].text;
                yield return PickOther("armour-pick", kit);
                Note("wore " + wore + ", now " + Named("armour-pick", kit)?.text);
                yield break;
            }
            Expect(armours.Count > 1, "armours offered: " + armours.Count);
            string em = Text("fighter-em", Versus.Q("corner-blue"));
            Button pick = armours[armours.Count - 1];
            yield return Press(pick, pick.name);
            string after = Text("fighter-em", Versus.Q("corner-blue"));
            Note("wore " + pick.name + "; the corner says '" + em + "' -> '" + after + "'");
        }

        private IEnumerator ArmourPopUp()
        {
            int before = MenuRoot.Query<VisualElement>().ToList().Count;
            yield return PressNamed("armour", Versus.Q("corner-red"));
            yield return new WaitForSecondsRealtime(0.5f);
            int after = MenuRoot.Query<VisualElement>().ToList().Count;
            Expect(after > before, "no pop-up appeared");
            Note("the pop-up added " + (after - before) + " elements");
            yield return Shot(_walkPath + "-05-armour-pop-open");
            ArmourPop.Close();
            yield return null;
        }

        private IEnumerator StagePick()
        {
            VisualElement stage = Versus.Q("versus-stage");
            Expect(stage != null, "the stage panel");
            yield return PressNamed("play-red", stage);
            var places = stage.Query<Button>().Where(b => b.name != null && b.name.StartsWith("place-", StringComparison.Ordinal) && b.name != "place-auto").ToList();
            Expect(places.Count > 0, "places offered");
            yield return Press(places[0], places[0].name);
            yield return PressNamed("watch", stage);
            Note("places " + places.Count + ", picked " + places[0].name);
        }

        private static VisualElement Creator => Versus?.Q("creator");

        private IEnumerator CreatorStep(int step)
        {
            if (step == 0)
            {
                yield return PressNamed("create-fighter", Versus);
                Expect(Creator != null && Shown(Creator), "the creator open");
                TextField name = Creator.Q<TextField>("creator-name");
                Expect(name != null, "the name field");
                name.value = "Walk Throwaway";
                yield return null;
            }
            else yield return PressNamed("creator-next", Creator);
            string title = Text("creator-step", Creator);
            Expect(title != null && title.Contains((step + 1).ToString(CultureInfo.InvariantCulture)), "the creator says '" + title + "' at step " + (step + 1));
            // each step: one of its own choices changed, where it has one
            VisualElement body = Creator.Q("creator-body");
            Button chip = null;
            foreach (Button b in body.Query<Button>().ToList())
                if (Shown(b) && b.name != null && !b.name.StartsWith("browse", StringComparison.Ordinal) && !b.name.StartsWith("save-", StringComparison.Ordinal)
                    && !b.name.StartsWith("group-", StringComparison.Ordinal) && !b.name.StartsWith("part-", StringComparison.Ordinal) && !(b.text ?? "").EndsWith("\u25BE", StringComparison.Ordinal) && b.name != "face-edit" && b.name != "deal-another" && b.enabledInHierarchy) chip = b;
            if (chip != null) { yield return Press(chip, chip.name); Note("pressed " + chip.name); }
            var slider = body.Q<Slider>();
            if (slider != null) { slider.value = Mathf.Lerp(slider.lowValue, slider.highValue, 0.7f); Note("slider " + slider.name); yield return null; }
            Note("'" + Text("creator-title", Creator) + "', " + Text("creator-cost", Creator));
        }

        private IEnumerator ShapeFace()
        {
            yield return PressNamed("creator-dot-look", Creator);
            Button edit = Named("face-edit", Creator);
            Expect(edit != null, "no Shape the face button on the Look step (" + ButtonsOn(Creator.Q("creator-body")) + ")");
            yield return Press(edit, "face-edit");
            yield return Until(() => MenuRoot.Q("face-screen") != null, 10, "the face screen");
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot(_walkPath + "-08-face-screen");
            yield return PressNamed("face-random", MenuRoot.Q("face-screen"));
            yield return new WaitForSecondsRealtime(1f);
            yield return PressNamed("face-use", MenuRoot.Q("face-screen"));
            yield return Until(() => Versus != null, 10, "back at Deadliest Warrior");
            Expect(Creator != null && Shown(Creator), "the creator closed on the way back");
            Note("back on '" + Text("creator-title", Creator) + "'");
        }

        private IEnumerator SaveMade()
        {
            yield return PressNamed("creator-dot-ready", Creator);
            yield return PressNamed("save-red", Creator);
            Expect(!Shown(Creator), "the creator still open: " + Text("creator-note", Creator));
            string red = Text("fighter-name", Versus.Q("corner-red"));
            Expect(red == "Walk Throwaway", "red corner shows '" + red + "'");
            Expect(Named("kept-Walk Throwaway", Versus.Q("corner-red")) != null, "not in My fighters");
        }

        private IEnumerator KeepFighter()
        {
            VisualElement blue = Versus.Q("corner-blue");
            string name = Text("fighter-name", blue);
            var before = new HashSet<string>();
            foreach (Button b in blue.Query<Button>().ToList()) if (b.name != null && b.name.StartsWith("kept-", StringComparison.Ordinal)) before.Add(b.name);
            yield return PressNamed("save-fighter", blue);
            foreach (Button b in Versus.Q("corner-blue").Query<Button>().ToList()) if (b.name != null && b.name.StartsWith("kept-", StringComparison.Ordinal) && !before.Contains(b.name)) _keptBlue = b.name;
            Expect(_keptBlue != null, "no new fighter in My fighters");
            Note("kept '" + name + "': " + Text("saved-note", Versus.Q("corner-blue")));
            Expect(Versus.Q("corner-blue").Query<Button>().Where(b => b.name != null && b.name.StartsWith("kept-", StringComparison.Ordinal)).ToList().Count >= 2, "the list has fewer than 2 kept");
        }

        private IEnumerator EditKept()
        {
            yield return PressNamed("kept-Walk Throwaway", Versus.Q("corner-red"));
            yield return PressNamed("copy-fighter", Versus.Q("corner-red"));
            Expect(Creator != null && Shown(Creator), "Copy did not open the creator");
            TextField name = Creator.Q<TextField>("creator-name");
            Note("the creator opened on '" + name?.value + "'");
            yield return Shot(_walkPath + "-11-edit-open");
            yield return PressNamed("creator-dot-ready", Creator);
            if (name != null) { yield return PressNamed("creator-dot-who", Creator); Creator.Q<TextField>("creator-name").value = "Walk Throwaway 2"; yield return null; yield return PressNamed("creator-dot-ready", Creator); }
            yield return PressNamed("save-red", Creator);
            Expect(Named("kept-Walk Throwaway 2", Versus.Q("corner-red")) != null, "the edited fighter not kept");
        }

        private IEnumerator DeleteKept()
        {
            VisualElement red = Versus.Q("corner-red");
            var made = new List<string>();
            foreach (Button b in red.Query<Button>().ToList()) if (b.name != null && b.name.StartsWith("kept-", StringComparison.Ordinal)) made.Add(b.name);
            Note("kept before: " + string.Join(", ", made));
            // the two made here and the one kept from the blue corner, nothing else (the list was empty before the walk, or the owner's own stay)
            foreach (string each in new[] { "kept-Walk Throwaway 2", "kept-Walk Throwaway" })
            {
                yield return PressNamed(each, Versus.Q("corner-red"));
                yield return PressNamed("delete-fighter", Versus.Q("corner-red"));
                Expect(Named(each, Versus.Q("corner-red")) == null, each + " still listed after Delete");
            }
            if (_keptBlue != null) { yield return PressNamed(_keptBlue, Versus.Q("corner-blue")); yield return PressNamed("delete-fighter", Versus.Q("corner-blue")); }
        }

        private string _keptBlue;

        private IEnumerator VersusFight()
        {
            // (the blue corner's kept fighter is the one KeepFighter made, deleted in DeleteKept: noted here for a run that skips it)
            yield return PressNamed("fight", Versus);
            yield return PlayToEnd(400f, 2f);
            LiveWatch live = LiveGameFlow.Running?.Watch;
            Note("banner '" + live?.Shown?.Banner?.text + "'");
        }

        private IEnumerator Rematch()
        {
            LiveWatch live = LiveGameFlow.Running?.Watch;
            Expect(live != null, "still in the live scene");
            int seed = live.Seed;
            Button again = Named("hud-again");
            Expect(again != null, "no Rematch button (" + ButtonsOnAll() + ")");
            yield return Press(again, "hud-again");
            yield return Until(() => live.Seed != seed && live.Shown != null && (live.Shown.Banner == null || string.IsNullOrEmpty(live.Shown.Banner.text)), 60, "a new bout after Rematch");
            yield return new WaitForSecondsRealtime(2f);
        }

        private static string ButtonsOnAll()
        {
            var all = new List<string>();
            foreach (VisualElement root in Roots()) all.Add(ButtonsOn(root));
            return string.Join(" / ", all);
        }

        private IEnumerator VersusBack()
        {
            Button menu = Named("hud-menu") ?? Named("hud-banner-menu");
            yield return Press(menu, "Menu");
            yield return Until(() => AtMenu(), 60, "the menu");
            yield return Until(() => Versus != null, 5, "Deadliest Warrior again");
            Note("red '" + Text("fighter-name", Versus.Q("corner-red")) + "', blue '" + Text("fighter-name", Versus.Q("corner-blue")) + "'");
        }

        private IEnumerator RandomFight()
        {
            yield return PressNamed("random-fight", Versus);
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Menu, 10, "the run begun");
            yield return Until(() => session.Phase != GamePhase.Loading, 240, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase);
            Note(session.Request?.Title);
            yield return new WaitForSecondsRealtime(3f);
        }

        // ---- 3. the rosters ---------------------------------------------------------------------------------------------------------------------

        private IEnumerator WalkRosters()
        {
            foreach ((HomeAction action, string key) in new[] { (HomeAction.Armour, "armour"), (HomeAction.Weapons, "weapons"), (HomeAction.Units, "units") })
            {
                yield return Step(key + " roster lists its entries", RosterOpen(action), "01-" + key);
                yield return Step(key + " by group", RosterGroups(), "02-" + key + "-group");
                yield return Step(key + " entry's pop-up", RosterPop(), "03-" + key + "-pop");
                yield return Step(key + " Test bench runs", RosterBench(key), "04-" + key + "-bench");
                yield return Home();
            }
        }

        private IEnumerator RosterOpen(HomeAction action)
        {
            yield return Open(action);
            int n = MenuRoot.Query(className: "roster-entry").ToList().Count;
            Expect(n > 0, "no entries");
            Note(n + " entries");
        }

        // The two-step picker's first step: every group opens its own entries.
        private IEnumerator RosterGroups()
        {
            VisualElement view = MenuRoot.Q("pick-view");
            Expect(view != null, "no picker on this roster");
            var groups = view.Q("pick-groups").Query<Button>().ToList();
            Expect(groups.Count > 1, "one group only");
            for (int i = 0; i < groups.Count; i++)
            {
                yield return Press(groups[i], groups[i].name);
                Expect(view.Query(className: "roster-entry").ToList().Count > 0, groups[i].name + " is empty");
            }
            Note(groups.Count + " groups; the last: " + view.Query(className: "roster-entry").ToList().Count + " entries");
        }

        private IEnumerator RosterPop()
        {
            var entries = MenuRoot.Query<Button>(className: "roster-entry").ToList();
            Expect(entries.Count > 0, "no entries");
            yield return Press(entries[Math.Min(2, entries.Count - 1)], entries[Math.Min(2, entries.Count - 1)].name);
            Button test = Named("test", MenuRoot);
            Expect(test != null, "the pop-up has no Test button");
            Note(entries[Math.Min(2, entries.Count - 1)].name);
        }

        private IEnumerator RosterBench(string key)
        {
            yield return PressNamed("test", MenuRoot);
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Menu, 10, "the bench begun");
            yield return Until(() => session.Phase != GamePhase.Loading, 240, "loading the bench");
            Expect(session.Phase == GamePhase.Playing || session.Phase == GamePhase.Ended, "after loading: " + session.Phase + " " + session.Outcome);
            Expect(LiveGameFlow.Running?.Watch?.Failure == null, "failed: " + LiveGameFlow.Running?.Watch?.Failure);
            Note(session.Request?.Title + ", " + (LiveGameFlow.Running?.Watch?.Shown?.FighterCount ?? -1) + " men");
            yield return new WaitForSecondsRealtime(4f);
        }

        // ---- 5. the sandbox and the settings ---------------------------------------------------------------------------------------------

        private IEnumerator WalkSandbox()
        {
            yield return Step("sandbox setup opens", Wrap(Open(HomeAction.Sandbox), () => MenuRoot.Q("sandbox") != null, "the sandbox screen"), "01-setup");
            yield return Step("Fight starts the sandbox", SandboxFight(), "02-running");
            yield return Step("Setup goes back to the sandbox's setup", SandboxSetupBack(), "03-setup-again");
        }

        private IEnumerator SandboxFight()
        {
            yield return PressNamed("fight", MenuRoot.Q("sandbox"));
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Menu, 10, "the run begun");
            yield return Until(() => session.Phase != GamePhase.Loading, 240, "loading");
            Expect(session.Phase == GamePhase.Playing || session.Phase == GamePhase.Ended, "after loading: " + session.Phase + " " + session.Outcome);
            Note(session.Request?.Title + ", " + (LiveGameFlow.Running?.Watch?.Shown?.FighterCount ?? -1) + " men");
            yield return new WaitForSecondsRealtime(4f);
        }

        private IEnumerator SandboxSetupBack()
        {
            yield return PressNamed("hud-setup");
            yield return Until(() => AtMenu() && MenuRoot.Q("sandbox") != null, 60, "the sandbox's setup");
        }

        private IEnumerator WalkSettings()
        {
            yield return Step("settings open", Wrap(Open(HomeAction.Settings), () => MenuRoot.Q("rows") != null, "the settings"), "01-settings");
            foreach (DisplaySetting setting in DisplaySettings.All)
            {
                DisplaySetting s = setting;
                yield return Step("row " + s.Id + " changes its value and keeps it", SettingRow(s), null);
            }
            yield return Step("motion row changes and keeps it", MotionRow(), null);
            yield return Step("language row: 中文 then English", LanguageRow(), "02-zh");
            yield return Step("the settings as left", Reopen(), "03-settings-after");
            yield return Step("Shape your face opens the face screen", FaceFromSettings(), "04-face");
        }

        private static string Held(DisplaySetting s) => PlayerPrefs.HasKey(s.PrefKey) ? PlayerPrefs.GetString(s.PrefKey) : "(none: " + s.Fallback + ")";

        private IEnumerator SettingRow(DisplaySetting s)
        {
            VisualElement row = MenuRoot.Q("row-" + s.Id);
            Expect(row != null, "no row");
            string was = Held(s);
            var options = row.Query<Button>(className: "option").ToList();
            Button off = null;
            foreach (Button b in options) if (!b.ClassListContains("on")) off = b;
            Expect(off != null, "every option is on");
            yield return Press(off, off.text);
            string now = Held(s);
            Expect(now != was, "the kept value stayed " + was);
            // kept: the screen left and opened again shows it on
            Router.Back();
            yield return Open(HomeAction.Settings);
            Button on = null;
            foreach (Button b in MenuRoot.Q("row-" + s.Id).Query<Button>(className: "option").ToList()) if (b.ClassListContains("on")) on = b;
            Expect(on != null && on.text == off.text, "reopened, the row shows '" + on?.text + "' on, not '" + off.text + "'");
            Note(was + " -> " + now + (s == DisplaySettings.Quality ? "; quality level " + QualitySettings.names[QualitySettings.GetQualityLevel()] : ""));
        }

        private IEnumerator MotionRow()
        {
            VisualElement rows = MenuRoot.Q("rows");
            VisualElement row = rows.Q("row-motion");
            int was = PlayerPrefs.GetInt(Hacs.Prefs.PrefKeys.Motion, -1);
            Button off = null;
            foreach (Button b in row.Query<Button>(className: "option").ToList()) if (!b.ClassListContains("on")) off = b;
            Expect(off != null, "no option off");
            yield return Press(off, off.text);
            int now = PlayerPrefs.GetInt(Hacs.Prefs.PrefKeys.Motion, -1);
            Expect(now != was, "motion kept " + now);
            Note(was + " -> " + now);
        }

        private IEnumerator LanguageRow()
        {
            yield return PressText("中文", MenuRoot);
            Expect(Words.Lang == Lang.Zh, "the language is " + Words.Lang);
            yield return Shot(_walkPath + "-02-zh-settings");
            Router.Back();
            yield return null;
            yield return null;
            yield return Shot(_walkPath + "-02-zh-home");
            yield return Open(HomeAction.Settings);
            yield return PressText("English", MenuRoot);
            Expect(Words.Lang == Lang.En, "back to English: " + Words.Lang);
        }

        private IEnumerator Reopen()
        {
            Router.Back();
            yield return Open(HomeAction.Settings);
            var on = new List<string>();
            foreach (Button b in MenuRoot.Q("rows").Query<Button>(className: "option").ToList()) if (b.ClassListContains("on")) on.Add(b.text);
            Note("on: " + string.Join(", ", on));
        }

        private IEnumerator FaceFromSettings()
        {
            yield return PressNamed("face-open", MenuRoot);
            yield return Until(() => MenuRoot.Q("face-screen") != null, 10, "the face screen");
            yield return new WaitForSecondsRealtime(2f);
        }
    }
}
