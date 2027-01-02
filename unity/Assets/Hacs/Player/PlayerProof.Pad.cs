using System;
using System.Collections;
using System.Collections.Generic;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Menu.Setup;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using PadKey = Hacs.Menu.PadKey;
using UnityEngine;
using UnityEngine.UIElements;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace Hacs.Player
{
    /// <summary>
    /// <c>-hacsWalk uipad</c>: the whole game by the gamepad alone. A pad is plugged in and every press is its own (state events); nothing here calls a screen's code. From the home
    /// screen through every screen there is, each thing on it checked for a way to it, a man placed, a name written, a slider moved, a setting changed and put back, then into a
    /// battle: command, a blow, an order, the pause, its settings, photo mode, and out to the menu, a duel fought to its end, and Quit asked (and declined).
    /// </summary>
    public sealed partial class PlayerProof
    {
#if ENABLE_INPUT_SYSTEM
        private Gamepad _hand;
        private GamepadState _grip;

        private void Feed() => InputSystem.QueueStateEvent(_hand, _grip);

        private IEnumerator Tap(GamepadButton button, float after = 0.12f)
        {
            _grip = _grip.WithButton(button);
            Feed();
            yield return new WaitForSecondsRealtime(0.05f);
            _grip = _grip.WithButton(button, false);
            Feed();
            yield return new WaitForSecondsRealtime(after);
        }

        private IEnumerator Trigger(bool left, float after = 0.2f)
        {
            if (left) _grip.leftTrigger = 1f; else _grip.rightTrigger = 1f;
            Feed();
            yield return new WaitForSecondsRealtime(0.08f);
            _grip.leftTrigger = _grip.rightTrigger = 0f;
            Feed();
            yield return new WaitForSecondsRealtime(after);
        }

        private static PadScreens Pads { get { Expect(PadScreens.Running != null, "the pad's layer is not up"); return PadScreens.Running; } }

        private static string FocusName() => Pads.Focus == null ? "nothing" : string.IsNullOrEmpty(Pads.Focus.name) ? Pads.Focus.GetType().Name : Pads.Focus.name;

        /// <summary>Steps with the cross towards the element till the choice stands on it: the way a hand would.</summary>
        private IEnumerator Steer(Func<VisualElement> find, string what)
        {
            var tried = new Dictionary<string, int>();
            for (int n = 0; n < 90; n++)
            {
                VisualElement to = find();
                Expect(to != null && to.panel != null, "no " + what + " on the screen");
                if (Pads.Focus == to) { Note(n + " steps to " + what); yield break; }
                VisualElement at = Pads.Focus;
                Expect(at != null, "the choice stands on nothing");
                Vector2 way = to.worldBound.center - at.worldBound.center;
                // (the longer way first; one already tried from here twice, the other)
                bool down = Mathf.Abs(way.y) * 1.6f > Mathf.Abs(way.x);
                string here = at.GetHashCode() + (down ? "v" : "h");
                tried.TryGetValue(here, out int times);
                tried[here] = times + 1;
                if (times >= 1) down = !down;
                yield return Tap(down ? way.y > 0 ? GamepadButton.DpadDown : GamepadButton.DpadUp : way.x > 0 ? GamepadButton.DpadRight : GamepadButton.DpadLeft, 0.06f);
            }
            Fail("90 steps did not reach " + what + "; the choice is on " + FocusName());
        }

        private IEnumerator Steer(string name) => Steer(() => Scoped(name), "#" + name);

        private static VisualElement Scoped(string name)
        {
            VisualElement found = null;
            MenuRoot.Query<VisualElement>(name).ForEach(e => { if (found == null && Shown(e)) found = e; });
            return found;
        }

        private IEnumerator Choose(string name)
        {
            yield return Steer(name);
            yield return Tap(GamepadButton.South, 0.5f);
        }

        private IEnumerator On(string scope)
        {
            yield return Until(() => PadScreens.Running != null && PadScreens.Running.ScopeName == scope && PadScreens.Running.Focus != null, 8, "the pad in '" + scope + "' (it is in '" + (PadScreens.Running != null ? PadScreens.Running.ScopeName : "") + "')");
            yield return new WaitForSecondsRealtime(0.4f);
            List<string> cut = Pads.Unreached(out int all);
            Note(all + " things, first " + FocusName() + (cut.Count > 0 ? "; NO WAY TO " + string.Join(", ", cut) : ""));
            Expect(cut.Count == 0, cut.Count + " of " + all + " cannot be reached: " + string.Join(", ", cut));
        }

        private IEnumerator Back(string scope)
        {
            yield return Tap(GamepadButton.East, 0.4f);
            yield return Until(() => Pads.ScopeName == scope, 5, "back on '" + scope + "', not '" + Pads.ScopeName + "'");
        }

        private IEnumerator WalkPad()
        {
            _grip = new GamepadState();
            yield return Step("a pad plugged in", Do(() => { Focus(); _hand = InputSystem.AddDevice<Gamepad>("walk pad"); }, 0.3f), null);
            yield return Step("home", HomeByPad(), "01-home");
            yield return Step("the wars", OneScreen("battle", "levels", null), "02-levels");
            yield return Step("custom battle", OneScreen("custom", "custom-picker", null), "03-picker");
            yield return Step("fighters and placing", PadStart("setup-screen"), "04-setup");
            yield return Step("a man placed, a block drawn", PlacedByPad(), "05-floor");
            yield return Step("back through both", BackTwo(), null);
            yield return Step("Deadliest Warrior", OneScreen("versus", "versus", null), "06-versus");
            yield return Step("the carousel turned, a tab taken", CarouselByPad(), "07-carousel");
            yield return Step("the fighter creator", CreatorByPad(), "08-creator");
            yield return Step("a name written", NameByPad(), "09-board");
            yield return Step("out of it", Outside("home"), null);
            yield return Step("the sandbox", OneScreen("sandbox", "sandbox", "home"), "10-sandbox");
            yield return Step("the armour roster", RosterByPad(), "11-roster");
            yield return Step("settings", OneScreen("settings", "settings", null), "12-settings");
            yield return Step("a button given other work, and back", RebindByPad(), "13-rebind");
            yield return Step("My face", FaceByPad(), "13b-face");
            yield return Step("out of the settings", Back("home"), null);
            yield return Step("in Chinese", Do(() => Speak(Lang.Zh), 1f), "14-home-zh");
            Speak(Lang.En);
            yield return Step("Quit asked and declined", QuitByPad(), "15-quit");
            yield return Step("a battle begun", BattleByPad(), "16-side");
            yield return Step("command taken, walked, struck", FoughtByPad(), "17-fight");
            yield return Step("the wheel", PadOrders(_hand), "18-order");
            yield return Step("the pause and its settings", PauseByPad(), "19-pause");
            yield return Step("photo mode, and out of it", PhotoByPad(), null);
            yield return Step("the battle fought to its end", ToEnd(), null);
            yield return Step("the result, put away and shown again", BattleEndByPad(), "20-end");
            yield return Step("from the result to the menu", MenuFrom("battle-menu"), "20b-menu-again");
            yield return Step("the sandbox: a side made, the fight begun", SandboxByPad(), "21-sandbox-fight");
            yield return Step("left by the pause", LeaveByPad(), null);
            yield return Step("the sandbox again, fought to its end", SandboxAgain(), null);
            yield return Step("a duel's end, and B to the menu", DuelEndByPad(), "22-duel-end");
            yield return Step("the tutorial: its card for a pad", TutorialByPad(), "23-tutorial");
            yield return Step("every step passed over from the pause, to the done card", TutorialThrough(), "24-tutorial-done");
            yield return Step("B to the menu", DoneToMenu(), null);
            if (_hand != null) InputSystem.RemoveDevice(_hand);
            _hand = null;
            yield return null;
            yield return null;
            yield return Step("the pad pulled out: the keys' caps again", Do(() => Expect(!PadDevice.Using, "the hints still show a pad"), 0.3f), null);
            yield return Home();
        }

        private IEnumerator HomeByPad()
        {
            yield return Tap(GamepadButton.DpadDown, 0.3f);
            Expect(PadDevice.Using, "the press was not heard as a pad's");
            yield return On("home");
        }

        private IEnumerator OneScreen(string press, string scope, string back)
        {
            yield return Choose(press);
            // (the wars open on the one kept last)
            if (scope == "levels" && Pads.ScopeName == "war") yield return Tap(GamepadButton.East, 0.5f);
            yield return On(scope);
            if (back != null) yield return Back(back);
        }

        private IEnumerator PadStart(string scope)
        {
            yield return Tap(GamepadButton.Start, 1f);
            yield return On(scope);
        }

        private IEnumerator PlacedByPad()
        {
            MusterSheet sheet = SheetOf(Floor);
            yield return Steer("floor");
            yield return Tap(GamepadButton.South, 0.3f);
            Expect(Pads.InField, "A did not go into the field");
            int before = sheet.Count("red");
            // (on open ground beside his men, then a block drawn by holding A)
            _grip.leftStick = new Vector2(0.75f, 0.2f);
            Feed();
            yield return new WaitForSecondsRealtime(0.8f);
            _grip.leftStick = Vector2.zero;
            Feed();
            yield return Tap(GamepadButton.South, 0.3f);
            int one = sheet.Count("red");
            _grip = _grip.WithButton(GamepadButton.South);
            _grip.leftStick = new Vector2(0.6f, 0.6f);
            Feed();
            yield return new WaitForSecondsRealtime(0.6f);
            _grip.leftStick = Vector2.zero;
            _grip = _grip.WithButton(GamepadButton.South, false);
            Feed();
            yield return new WaitForSecondsRealtime(0.4f);
            int block = sheet.Count("red");
            Note(before + " men, " + one + " after a press, " + block + " after a block");
            Expect(block != before || one != before, "nothing was placed or taken");
        }

        /// <summary>
        /// <c>-hacsWalk editpad</c>: a custom battle's fighter editor by the pad alone: a unit by the setup's Edit, then one man found on the field with the stick; each tab by the shoulder,
        /// his height by the cross, Apply by Menu; then the battle fought, fought again from the pause, left, and opened again as it was kept.
        /// </summary>
        private IEnumerator WalkEditPad()
        {
            _grip = new GamepadState();
            yield return Step("a pad plugged in", Do(() => { Focus(); _hand = InputSystem.AddDevice<Gamepad>("walk pad"); }, 0.3f), null);
            yield return Step("home", HomeByPad(), null);
            yield return Step("the wars", OneScreen("battle", "levels", null), null);
            yield return Step("custom battle", OneScreen("custom", "custom-picker", null), null);
            yield return Step("fighters and placing", PadStart("setup-screen"), "01-setup");
            yield return Step("a unit edited", UnitByPad(), "02-unit");
            yield return Step("one man on the field edited", ManByPad(), "03-man");
            yield return Step("the editor put away by B changes nothing", LeftByPad(), null);
            yield return Step("fought", EditedFoughtByPad(), "04-battle");
            yield return Step("fought again from the pause: the same men", EditedAgainByPad(), "05-again");
            yield return Step("left, and the last custom battle opened by the pad: still as edited", EditedReopenedByPad(), "06-reopened");
            if (_hand != null) InputSystem.RemoveDevice(_hand);
            _hand = null;
            yield return null;
            yield return Home();
        }

        // In the editor: every tab by the right shoulder with a way to all on it, to the body's; the height to its end; Apply.
        private IEnumerator TallerByPad(string still)
        {
            yield return On("creator");
            for (int i = 0; i < 12 && Scoped("height") == null; i++)
            {
                yield return Tap(GamepadButton.RightShoulder, 0.4f);
                List<string> cut = Pads.Unreached(out int all);
                Expect(cut.Count == 0, "a tab of " + all + ": no way to " + string.Join(", ", cut));
            }
            Expect(Scoped("height") is Slider, "the shoulder led to no height");
            float was = ((Slider)Scoped("height")).value;
            yield return Steer("height");
            for (int i = 0; i < 25; i++) yield return Tap(GamepadButton.DpadRight, 0.03f);
            float now = ((Slider)Scoped("height")).value;
            Note("height " + was.ToString("0") + " to " + now.ToString("0"));
            Expect(now > was, "right did not make him taller");
            yield return Shot(_walkPath + "-" + still);
            yield return Tap(GamepadButton.Start, 0.5f);
            yield return Until(() => Pads.ScopeName == "setup-screen", 5, "the setup again after Apply, not '" + Pads.ScopeName + "'");
        }

        private IEnumerator UnitByPad()
        {
            MusterSheet sheet = SheetOf(Floor);
            string unit = Floor.Unit;
            Expect(unit != null, "no unit is picked in the list");
            yield return Choose("edit-chosen");
            yield return TallerByPad("02-editor");
            Expect(sheet.IsRebuilt("red", unit), unit + " is as it was");
        }

        private IEnumerator ManByPad()
        {
            FloorView floor = Floor;
            MusterSheet sheet = SheetOf(floor);
            int at = -1;
            for (int i = 0; i < sheet.Men("red").Count && at < 0; i++) if (!sheet.IsRebuilt("red", sheet.Men("red")[i].Unit, new[] { i })) at = i;
            if (at < 0) at = 0;
            PlacedMan man = sheet.Men("red")[at];
            yield return Steer("floor");
            yield return Tap(GamepadButton.South, 0.3f);
            Expect(Pads.InField, "A did not go into the field");
            // (the cursor taken to him by the stick, slower as it nears)
            Vector2 to = floor.WorldToLocal(FloorPoint(floor, man.X, man.Z)), left = Vector2.zero;
            for (int i = 0; i < 400; i++)
            {
                left = to - Private<Vector2>(floor, "_padAt");
                if (left.magnitude < 2f) break;
                float push = Mathf.Clamp(left.magnitude / 60f, 0.3f, 1f);
                _grip.leftStick = new Vector2(left.x, -left.y).normalized * push;
                Feed();
                yield return null;
            }
            _grip.leftStick = Vector2.zero;
            Feed();
            yield return new WaitForSecondsRealtime(0.15f);
            Expect(left.magnitude < 12f, "the stick left the cursor " + left.magnitude.ToString("0") + " px from him");
            yield return Tap(GamepadButton.South, 0.5f);
            Expect(floor.Picked.HasValue, "A on him picked nobody");
            int picked = floor.Picked.Value.Index;
            string unit = sheet.Men("red")[picked].Unit;
            yield return Choose("edit-him");
            yield return TallerByPad("03-editor");
            Expect(sheet.IsRebuilt("red", unit, new[] { picked }), "the man is as he was");
        }

        private IEnumerator LeftByPad()
        {
            string before = SheetOf(Floor).Save();
            yield return Choose("edit-chosen");
            yield return On("creator");
            for (int i = 0; i < 12 && Pads.ScopeName == "creator"; i++) yield return Tap(GamepadButton.East, 0.4f);
            Expect(Pads.ScopeName == "setup-screen", "B led to '" + Pads.ScopeName + "'");
            Expect(SheetOf(Floor).Save() == before, "the battle is not as it was");
        }

        private IEnumerator EditedFoughtByPad()
        {
            yield return Tap(GamepadButton.Start, 0.6f);
            yield return Playing();
            _edited = RedHeights();
            Note("tallest " + Mathf.Max(_edited).ToString("F2") + " m");
            Expect(Mathf.Max(_edited) > 2f, "no red man has the height he was given");
        }

        private IEnumerator EditedAgainByPad()
        {
            LiveWatch live = LiveGameFlow.Running.Watch;
            int seed = live.Seed;
            yield return Tap(GamepadButton.Start, 0.5f);
            yield return Steer(() => Hud.InPause("hud-restart"), "Restart");
            yield return Tap(GamepadButton.South, 0.5f);
            yield return Until(() => live.Seed != seed && live.Shown != null && live.Shown.FighterCount > 0, 120, "a new bout");
            yield return new WaitForSecondsRealtime(3f);
            SameMen(RedHeights());
        }

        private IEnumerator EditedReopenedByPad()
        {
            yield return LeaveByPad();
            yield return Outside("home");
            yield return OneScreen("battle", "levels", null);
            yield return OneScreen("custom", "custom-picker", null);
            yield return Choose("last-custom");
            yield return On("setup-screen");
            MusterSheet sheet = SheetOf(Floor);
            int built = 0;
            for (int i = 0; i < sheet.Men("red").Count; i++) if (sheet.IsRebuilt("red", sheet.Men("red")[i].Unit, new[] { i })) built++;
            Note(built + " of " + sheet.Count("red") + " men as edited");
            Expect(built > 0, "no man is as he was edited");
        }

        private IEnumerator BackTwo()
        {
            for (int i = 0; i < 6 && Pads.ScopeName != "home"; i++) yield return Tap(GamepadButton.East, 0.6f);
            Expect(Pads.ScopeName == "home", "B did not lead home: " + Pads.ScopeName);
        }

        private IEnumerator CarouselByPad()
        {
            string Name() => Versus.Q("corner-red").Q<Label>("fighter-name").text;
            string was = Name();
            yield return Steer(() => Versus.Q("corner-red").Q("stage"), "the red carousel");
            yield return Tap(GamepadButton.DpadRight, 0.4f);
            string turned = Name();
            Expect(turned != was, "right on the carousel did not turn it");
            yield return Tap(GamepadButton.RightShoulder, 0.5f);
            Note(was + ", then " + turned + ", then " + Name() + " of the next region");
            // (weapon, kit and armour in view without scrolling, at any screen of 1080 lines or more)
            foreach (string side in new[] { "corner-red", "corner-blue" })
            {
                var body = Versus.Q(side).Q<ScrollView>("corner-body");
                Rect seen = body.contentViewport.worldBound;
                Rect kit = Versus.Q(side).Q("kit-panel").worldBound;
                Note(side + ": the kit ends at " + kit.yMax.ToString("0") + " of " + seen.yMax.ToString("0"));
                if (Screen.height >= 1080) Expect(kit.yMax <= seen.yMax + 1f && kit.yMin >= seen.yMin - 1f, side + ": his kit is not all in view");
            }
        }

        private IEnumerator CreatorByPad()
        {
            yield return Tap(GamepadButton.North, 0.8f);
            yield return On("creator");
            for (int i = 0; i < FighterCreator.Steps.Count; i++)
            {
                List<string> cut = Pads.Unreached(out int all);
                Expect(cut.Count == 0, "step " + (i + 1) + ": no way to " + string.Join(", ", cut));
                if (i < FighterCreator.Steps.Count - 1) yield return NextCreatorStep();
            }
            // (B goes back a step at a time: to the first, where his name is)
            for (int i = 1; i < FighterCreator.Steps.Count; i++) yield return Tap(GamepadButton.East, 0.3f);
            Expect(Scoped("creator-name") != null, "B did not lead back to the first step");
        }

        private IEnumerator NameByPad()
        {
            yield return Choose("creator-name");
            yield return On("pad-board");
            yield return Choose("letter-h");
            yield return Choose("letter-u");
            yield return Choose("letter-g");
            yield return Choose("letter-h");
            yield return Tap(GamepadButton.Start, 0.5f);
            string name = (Scoped("creator-name") as TextField)?.value;
            Note("written: " + name);
            Expect(name != null && name.EndsWith("hugh", StringComparison.OrdinalIgnoreCase), "the name is " + name);
        }

        // (the fighter creator alone is ten steps deep, and its screen besides)
        private IEnumerator Outside(string scope)
        {
            for (int i = 0; i < 14 && Pads.ScopeName != scope; i++) yield return Tap(GamepadButton.East, 0.5f);
            Expect(Pads.ScopeName == scope, "B did not lead out: " + Pads.ScopeName);
        }

        private IEnumerator RosterByPad()
        {
            yield return Choose("armour");
            yield return On(Pads.ScopeName);
            yield return Trigger(false);
            string on = FocusName();
            bool opened = false;
            IEnumerator press = Tap(GamepadButton.South, 0.1f);
            while (press.MoveNext()) { yield return press.Current; opened |= MenuRoot.Q("info-pop") != null; }
            for (int i = 0; i < 30; i++) { yield return null; opened |= MenuRoot.Q("info-pop") != null; }
            Note("A on " + on + (opened ? " opened its card" : " opened nothing") + (opened && MenuRoot.Q("info-pop") == null ? ", which closed again" : ""));
            yield return On("info-pop");
            yield return Tap(GamepadButton.East, 0.4f);
            VisualElement groups = MenuRoot.Q("pick-groups");
            yield return Steer(() => groups.Query<Button>().ToList()[1], "the second people");
            yield return Tap(GamepadButton.South, 0.6f);
            Expect(groups.Query<Button>().ToList()[1].ClassListContains(PadMarks.On), "the second people's armour is not open");
            Note("open: " + groups.Query<Button>().ToList()[1].text);
            yield return Steer(() => MenuRoot.Q("pick-entries").Q<Button>(), "an entry of the people opened");
            yield return Tap(GamepadButton.South, 0.6f);
            yield return On("info-pop");
            yield return Tap(GamepadButton.East, 0.4f);
            yield return Outside("home");
        }

        private IEnumerator RebindByPad()
        {
            PadKey was = PadDevice.Book.KeyOf("guard");
            for (int i = 0; i < 5 && Scoped("pad-guard") == null; i++) { yield return Tap(GamepadButton.RightShoulder, 0.4f); yield return On("settings"); }
            yield return Steer("pad-guard");
            yield return Tap(GamepadButton.South, 0.4f);
            yield return Tap(GamepadButton.RightShoulder, 0.5f);
            Expect(PadDevice.Book.KeyOf("guard") == PadKey.RB, "guard is on " + PadDevice.Book.KeyOf("guard"));
            yield return Choose("pad-reset");
            Expect(PadDevice.Book.KeyOf("guard") == was, "the buttons did not go back");
        }

        private IEnumerator QuitByPad()
        {
            Action real = MenuRouter.Quit;
            bool left = false;
            MenuRouter.Quit = () => left = true;
            yield return Tap(GamepadButton.East, 0.4f);
            yield return On("refusal");
            yield return Tap(GamepadButton.East, 0.4f);
            Expect(Pads.ScopeName == "home" && !left, "B on the question did not stay");
            yield return Tap(GamepadButton.East, 0.4f);
            yield return Tap(GamepadButton.South, 0.4f);
            MenuRouter.Quit = real;
            Expect(left, "Quit pressed did not quit");
            yield return Tap(GamepadButton.East, 0.4f);
        }

        private IEnumerator BattleByPad()
        {
            yield return Choose("battle");
            if (Pads.ScopeName == "war") yield return Tap(GamepadButton.East, 0.5f);
            yield return Steer(() => { VisualElement first = null; MenuRoot.Query<Button>().ForEach(b => { if (first == null && b.name != null && b.name.StartsWith("war-", StringComparison.Ordinal)) first = b; }); return first; }, "a war");
            yield return Tap(GamepadButton.South, 0.6f);
            yield return On("war");
            yield return Steer(() => { VisualElement first = null; MenuRoot.Query<Button>().ForEach(b => { if (first == null && b.name != null && b.name.StartsWith("battle-", StringComparison.Ordinal)) first = b; }); return first; }, "a battle");
            yield return Tap(GamepadButton.South, 0.6f);
            yield return On("side-pick");
        }

        private IEnumerator FoughtByPad()
        {
            yield return Tap(GamepadButton.South, 0.5f);
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 600, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            yield return new WaitForSecondsRealtime(3f);
            LiveWatch live = LiveGameFlow.Running.Watch;
            if (!live.Played) yield return Tap(GamepadButton.South, 1f);
            Expect(live.Played, "A did not take command");
            yield return PadWalks(_hand);
            var sim = live.Sim as CSharpSim;
            HostAsk before = sim?.LastAsk;
            yield return Tap(GamepadButton.North, 0.8f);
            Expect(sim == null || !ReferenceEquals(sim.LastAsk, before), "Y asked for no blow");
            if (sim != null) Note("asked for " + sim.LastAsk.Move + " at the " + sim.LastAsk.Zone);
        }

        private IEnumerator PauseByPad()
        {
            yield return Tap(GamepadButton.Start, 0.5f);
            Expect(Hud.PauseOpen, "Menu did not pause");
            yield return On("pause");
            yield return Tap(GamepadButton.RightShoulder, 0.5f);
            yield return On("pause");
            yield return Tap(GamepadButton.East, 0.4f);
            Expect(!Hud.PauseOpen, "B did not go on with the fight");
        }

        private IEnumerator PhotoByPad()
        {
            yield return Tap(GamepadButton.Start, 0.5f);
            yield return Steer(() => Hud.InPause("hud-photo"), "photo mode");
            yield return Tap(GamepadButton.South, 0.6f);
            Expect(Hud.Photo, "photo mode did not open");
            Vector3 was = Camera.main.transform.position;
            _grip.leftStick = new Vector2(0f, 1f);
            Feed();
            yield return new WaitForSecondsRealtime(0.8f);
            _grip.leftStick = Vector2.zero;
            Feed();
            yield return new WaitForSecondsRealtime(0.4f);
            float flown = (Camera.main.transform.position - was).magnitude;
            Note("the camera flew " + flown.ToString("0.0") + " m");
            Expect(flown > 0.8f, "the stick did not fly the camera");
            yield return Shot(_walkPath + "-19b-photo");
            yield return Tap(GamepadButton.East, 0.5f);
            Expect(!Hud.Photo, "a button did not end it");
        }

        private IEnumerator FaceByPad()
        {
            for (int i = 0; i < 5 && Scoped("face-open") == null; i++) yield return Tap(GamepadButton.RightShoulder, 0.4f);
            yield return Choose("face-open");
            yield return On("face-screen");
            // (a slider moved and put back by the X beside it, its group closed and opened, a view by the shoulder)
            SliderInt slider = MenuRoot.Query<SliderInt>().Where(s => s.name != null && s.name.StartsWith("face-slider-", StringComparison.Ordinal) && Shown(s)).First();
            Expect(slider != null, "no slider on the face screen");
            string name = slider.name;
            int was = slider.value;
            yield return Steer(name);
            for (int i = 0; i < 3; i++) yield return Tap(GamepadButton.DpadRight, 0.1f);
            int moved = ((SliderInt)Scoped(name)).value;
            Expect(moved != was, "right did not move " + name);
            yield return Tap(GamepadButton.West, 0.4f);
            Expect(((SliderInt)Scoped(name)).value != moved, "X did not put " + name + " back");
            yield return Tap(GamepadButton.RightShoulder, 0.5f);
            Note(name + ": " + was + ", moved to " + moved + ", then " + ((SliderInt)Scoped(name)).value);
            yield return On("face-screen");
            yield return Back("settings");
        }

        private IEnumerator BattleEndByPad()
        {
            yield return On("end");
            yield return Tap(GamepadButton.East, 0.5f);
            Expect(Hud.ResultClosed, "B did not put the result away");
            yield return Tap(GamepadButton.Start, 0.5f);
            yield return Steer(() => Hud.InPause("hud-result"), "Show the result");
            yield return Tap(GamepadButton.South, 0.6f);
            Expect(!Hud.ResultClosed, "the result did not come back");
            yield return On("end");
        }

        private IEnumerator MenuFrom(string button)
        {
            yield return Steer(() => Pads.Panel(button), button);
            yield return Tap(GamepadButton.South, 0.5f);
            yield return AtHome();
        }

        private IEnumerator AtHome()
        {
            yield return Until(() => AtMenu() && GameSession.Current.Phase == GamePhase.Menu, 90, "back at the menu");
            yield return Until(() => Pads.ScopeName != null && Pads.Focus != null, 10, "the pad on the menu again");
            yield return Outside("home");
        }

        private IEnumerator SandboxByPad()
        {
            yield return Outside("home");
            yield return Choose("sandbox");
            yield return On("sandbox");
            yield return Choose("sandbox-more");
            yield return On("sandbox");
            // (a unit added from the list, one more of it by its +)
            yield return Steer("add-red");
            yield return Tap(GamepadButton.South, 0.4f);
            yield return On("pick-sheet");
            yield return Tap(GamepadButton.RightShoulder, 0.4f);
            yield return Steer(() => MenuRoot.Q("pick-entries").Q<Button>(), "a unit of the second people");
            yield return Tap(GamepadButton.South, 0.5f);
            Expect(Pads.ScopeName == "sandbox", "the list did not close: " + Pads.ScopeName);
            yield return On("sandbox");
            yield return Tap(GamepadButton.Start, 0.5f);
            yield return Playing();
        }

        private IEnumerator Playing()
        {
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 600, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            yield return new WaitForSecondsRealtime(2f);
        }

        private IEnumerator SandboxAgain()
        {
            yield return Outside("home");
            yield return Choose("sandbox");
            yield return On("sandbox");
            yield return Tap(GamepadButton.Start, 0.5f);
            yield return Playing();
            yield return ToEnd();
        }

        private IEnumerator DuelEndByPad()
        {
            yield return On("end");
            yield return Tap(GamepadButton.East, 0.5f);
            // (men on both sides more than one: the battle's result, whose B puts it away)
            if (BattleHud.Running != null && BattleHud.Running.ResultClosed) yield return LeaveByPad();
            yield return AtHome();
        }

        private static Hacs.Player.Tutorial.TutorialOverlay LessonCard
        {
            get
            {
                Expect(Hacs.Player.Tutorial.TutorialOverlay.Running != null, "the tutorial's card is not up");
                return Hacs.Player.Tutorial.TutorialOverlay.Running;
            }
        }

        private IEnumerator TutorialByPad()
        {
            yield return Outside("home");
            yield return Choose("tutorial");
            for (int i = 0; i < 3 && GameSession.Current.Phase == GamePhase.Menu; i++) yield return Tap(GamepadButton.Start, 1f);
            yield return Playing();
            VisualElement card = LessonCard.GetComponent<UIDocument>().rootVisualElement;
            Label how = card.Q<Label>("tutorial-pad-skip");
            Expect(how != null && Shown(how), "the card does not say how a pad passes over a step");
            Note("the card: " + how.text);
            Expect(PadLessons.Of(CSharpSim.Data.Tutorial.Current.Key, Lang.En) != null, "the first step is not said for a pad");
        }

        private IEnumerator TutorialThrough()
        {
            int steps = CSharpSim.Data.Tutorial.Current.Count, passed = 0;
            for (int i = 0; i < steps + 4 && !CSharpSim.Data.Tutorial.Current.Finished; i++)
            {
                int at = CSharpSim.Data.Tutorial.Current.Index;
                yield return Tap(GamepadButton.Start, 0.35f);
                yield return Steer(() => Hud.InPause("hud-skip-step"), "Skip");
                yield return Tap(GamepadButton.South, 0.35f);
                yield return Until(() => CSharpSim.Data.Tutorial.Current.Finished || CSharpSim.Data.Tutorial.Current.Index != at, 10, "the next step after " + at);
                passed++;
            }
            Note(passed + " steps passed over of " + steps);
            Expect(CSharpSim.Data.Tutorial.Current.Finished, "the part did not end");
            yield return On("tutorial-finish");
            Expect(FocusName() == "finish-next", "the choice stands on " + FocusName());
        }

        private IEnumerator DoneToMenu()
        {
            yield return Tap(GamepadButton.East, 0.5f);
            yield return AtHome();
        }

        private IEnumerator LeaveByPad()
        {
            yield return Tap(GamepadButton.Start, 0.5f);
            yield return Steer(() => Hud.InPause("hud-menu"), "Leave");
            yield return Tap(GamepadButton.South, 0.5f);
            yield return Until(() => AtMenu() && GameSession.Current.Phase == GamePhase.Menu, 90, "back at the menu");
            yield return Until(() => Pads.ScopeName != null && Pads.Focus != null, 10, "the pad on the menu again");
        }
#else
        private IEnumerator WalkPad() { yield break; }
        private IEnumerator WalkEditPad() { yield break; }
#endif
    }
}
