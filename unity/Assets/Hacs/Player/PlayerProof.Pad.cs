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
            yield return Step("out of the settings", Back("home"), null);
            yield return Step("in Chinese", Do(() => Speak(Lang.Zh), 1f), "14-home-zh");
            Speak(Lang.En);
            yield return Step("Quit asked and declined", QuitByPad(), "15-quit");
            yield return Step("a battle begun", BattleByPad(), "16-side");
            yield return Step("command taken, walked, struck", FoughtByPad(), "17-fight");
            yield return Step("the wheel", PadOrders(_hand), "18-order");
            yield return Step("the pause and its settings", PauseByPad(), "19-pause");
            yield return Step("photo mode, and out of it", PhotoByPad(), null);
            yield return Step("left for the menu", LeaveByPad(), "20-menu-again");
            if (_hand != null) InputSystem.RemoveDevice(_hand);
            _hand = null;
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
                yield return Tap(GamepadButton.RightShoulder, 0.5f);
            }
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

        private IEnumerator Outside(string scope)
        {
            for (int i = 0; i < 8 && Pads.ScopeName != scope; i++) yield return Tap(GamepadButton.East, 0.5f);
            Expect(Pads.ScopeName == scope, "B did not lead out: " + Pads.ScopeName);
        }

        private IEnumerator RosterByPad()
        {
            yield return Choose("armour");
            yield return On(Pads.ScopeName);
            yield return Trigger(false);
            yield return Tap(GamepadButton.South, 0.6f);
            yield return On("info-pop");
            yield return Tap(GamepadButton.East, 0.4f);
            yield return Steer(() => MenuRoot.Q<DropdownField>(), "a filter");
            yield return Tap(GamepadButton.South, 0.4f);
            yield return On("pad-list");
            yield return Tap(GamepadButton.DpadDown, 0.1f);
            yield return Tap(GamepadButton.South, 0.6f);
            Note("filter now " + MenuRoot.Q<DropdownField>()?.value);
            Expect(MenuRoot.Q<DropdownField>().index == 1, "the list's second was not chosen");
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
#endif
    }
}
