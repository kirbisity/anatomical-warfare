using System;
using System.Collections;
using System.Collections.Generic;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Menu.Setup;
using Hacs.Menu.UI;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    // Two walks of the interface: -hacsWalk marks-KEY, a battle's marks (the generals', the rings, the pace, an order not done, what ails him), each its still; and -hacsWalk zhall,
    // every screen of the menu in Chinese, its still and a list of what on it still reads as English.
    public sealed partial class PlayerProof
    {
        private IEnumerator WalkMarks(string key)
        {
            yield return Step(key + ": watched, a mark over each general", LevelRun(key), null);
            yield return Step("the generals' marks", For(6f), "01-generals");
            yield return Step("rings at the feet", Do(() => BattleHud.RingsShown = true, 1f), "02-rings");
            yield return Step("four times the pace, and a quarter", Paces(), "03-pace");
            yield return Step("command taken: its own pace again", CommandAtOwnPace(), "04-command");
            yield return Step("an order that cannot be done says why", RefusedOrder(), "05-refused");
            yield return Step("fought a while", For(25f), "06-fight");
            yield return Step("photo mode: nothing over the picture", Do(() => Hud.Photo = true, 1f), "07-photo");
            yield return Step("the pause's settings", Do(() => { Hud.Photo = false; Hud.PauseOpen = true; Hud.FillSide(true); }, 1f), "08-settings");
            yield return Step("the marks as they were", Do(BattleHud.ReadMarks, 0.2f), null);
            yield return Home();
        }

        private IEnumerator Paces()
        {
            LiveWatch live = LiveGameFlow.Running.Watch;
            Hud.NextSpeed();
            Expect(live.Viewer.Playback.Speed == 4f, "the pace is " + live.Viewer.Playback.Speed);
            yield return new WaitForSecondsRealtime(1f);
            Hud.NextSpeed();
            Expect(live.Viewer.Playback.Speed == 0.25f, "the pace is " + live.Viewer.Playback.Speed);
            yield return new WaitForSecondsRealtime(0.5f);
        }

        private IEnumerator CommandAtOwnPace()
        {
            yield return Command();
            yield return null;
            Expect(LiveGameFlow.Running.Watch.Viewer.Playback.Speed == 1f, "the pace is still " + LiveGameFlow.Running.Watch.Viewer.Playback.Speed);
        }

        /// <summary>The horse told to advance in step, which no horse here does: the screen says why.</summary>
        private IEnumerator RefusedOrder()
        {
            string advance = null;
            for (int i = 0; i < HostSpec.CommandOrderCount; i++) if (HostSpec.CommandOrderKind(i) == "advance") advance = HostSpec.CommandOrderKey(i);
            int before = CSharpSim.Data.Battle.RefusedNumber;
            yield return PressNamed("arm-horse");
            yield return Until(() => CSharpSim.Data.Battle.Group == "horse", 5, "the horse addressed");
            Key(advance);
            yield return Until(() => CSharpSim.Data.Battle.RefusedNumber > before, 5, "the order refused");
            Note(CSharpSim.Data.Battle.Refused);
            yield return new WaitForSecondsRealtime(0.4f);
            VisualElement said = null;
            foreach (VisualElement root in Roots()) said ??= root.Q(className: "refused");
            Expect(said != null && Shown(said), "nothing on the screen says why");
        }

        // ---- the player away, and a fight that will not start --------------------------------------------------------------------------------

        /// <summary>-hacsWalk away: the window loses the focus (said so by this walk, wherever the window really stands): the fight waits; a last charge held across it is not made.</summary>
        private IEnumerator WalkAway()
        {
            System.Func<bool> real = LiveKeyboard.Focused;
            bool here = true;
            LiveKeyboard.Focused = () => here;
            try
            {
                yield return Step("a duel played", DuelRun(), null);
                yield return Step("the focus lost: paused", Do(() => { global::Hacs.Prefs.PlayersRun.Now = true; here = false; }, 0.6f), "01-away");
                Expect(Hud.PauseOpen, "the fight went on without him");
                double at = LiveGameFlow.Running.Watch.Shown.Status.Time;
                yield return Step("back again: still paused", Do(() => here = true, 1f), null);
                Expect(Hud.PauseOpen && LiveGameFlow.Running.Watch.Shown.Status.Time - at < 0.1, "it went on by itself");
                yield return Step("he goes on", Do(() => Hud.PauseOpen = false, 1f), null);
                Expect(LiveGameFlow.Running.Watch.Shown.Status.Time > at + 0.3, "it does not go on");
                global::Hacs.Prefs.PlayersRun.Now = false;
                yield return Home();
                yield return Step("a battle", LevelRun("agincourt"), null);
                yield return Step("command taken", Command(), null);
#if ENABLE_INPUT_SYSTEM
                yield return Step("the last charge held as the focus goes: not made", ChargeAway(() => here = false), "02-no-charge");
                here = true;
#endif
                yield return Home();
            }
            finally { LiveKeyboard.Focused = real; global::Hacs.Prefs.PlayersRun.Now = false; }
        }

#if ENABLE_INPUT_SYSTEM
        private IEnumerator ChargeAway(Action leave)
        {
            var board = UnityEngine.InputSystem.Keyboard.current;
            Expect(board != null, "no keyboard");
            yield return Until(() => CSharpSim.Data.Battle.CanFinalCharge, 30, "the last charge open to him");
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Quote));
            yield return new WaitForSecondsRealtime(0.25f);
            leave();
            yield return new WaitForSecondsRealtime(2f);
            bool made = CSharpSim.Data.Battle.FinalMade;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            Expect(!made, "the last charge went off by itself");
        }
#endif

        /// <summary>-hacsWalk failstart (with -hacsFailStart): the first fight throws as it starts: the menu again, with one line; Esc leaves a fight still loading; the next one starts.</summary>
        private IEnumerator WalkFailedStart()
        {
            Expect(Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsFailStart") >= 0, "run with -hacsFailStart");
            System.Func<bool> real = LiveKeyboard.Focused;
            LiveKeyboard.Focused = () => true;
            global::Hacs.Prefs.PlayersRun.Now = true;
            try
            {
                yield return Step("a fight that fails: the menu says so", Failed(), "01-failed");
                yield return Step("the line put away", PressNamed("overlay-close", MenuRoot), null);
#if ENABLE_INPUT_SYSTEM
                yield return Step("Esc while the next one loads", LeftLoading(), "02-left");
#endif
                yield return Step("and one that starts", DuelRun(), "03-starts");
                yield return Home();
            }
            finally { LiveKeyboard.Focused = real; global::Hacs.Prefs.PlayersRun.Now = false; }
        }

        /// <summary>-hacsWalk loading-KEY: the loading card of a battle, stills at 1, 3 and 6 s of it (the first frame after each; held 8 s where the loading is quicker); then Esc, and the menu stands.</summary>
        private IEnumerator WalkLoading(string key)
        {
            System.Func<bool> real = LiveKeyboard.Focused;
            LiveKeyboard.Focused = () => true;
            try
            {
                yield return Step(key + ": its loading card", LoadingStills(key), null);
#if ENABLE_INPUT_SYSTEM
                if (GameSession.Current.Phase != GamePhase.Loading) { yield return Home(); yield return Step("loading once more", Begun(key), null); }
                yield return Step("Esc: the menu again", EscFromLoading(), "04-menu");
#endif
                yield return Home();
            }
            finally { LiveKeyboard.Focused = real; LiveGameFlow.HoldLoadingUntil = 0f; }
        }

        /// <summary>
        /// -hacsWalk loadesc-KEY-SECONDS (loadesc-custom150-1+4+7): the battle left with Esc that many seconds into its loading card, once for each, the time from the key to the menu
        /// said; then the same battle begun again and let stand, in the same player. "warm" for a second: Esc while the card stands over the first frames, which are drawn off the screen.
        /// </summary>
        private IEnumerator WalkLoadEsc(string path)
        {
            System.Func<bool> real = LiveKeyboard.Focused;
            LiveKeyboard.Focused = () => true;
            try
            {
                int cut = path.LastIndexOf('-');
                if (cut <= 0) throw new InvalidOperationException("loadesc-KEY-SECONDS, as loadesc-custom150-1+4+7: " + path);
                string key = path.Substring(0, cut);
#if ENABLE_INPUT_SYSTEM
                foreach (string part in path.Substring(cut + 1).Split('+'))
                {
                    if (part == "warm")
                    {
                        yield return Step(key + ": Esc over its first frames, the card still up", LeftWarm(key), "08-warm-menu");
                        yield return Home();
                        continue;
                    }
                    double second = double.Parse(part, System.Globalization.CultureInfo.InvariantCulture);
                    yield return Step(key + ": Esc " + part + " s into its card", LeftAt(key, second), null);
                    yield return Home();
                }
#endif
                yield return Step(key + ": begun once more, and it stands", StoodAfter(key), "09-stands");
                yield return Home();
            }
            finally { LiveKeyboard.Focused = real; }
        }

#if ENABLE_INPUT_SYSTEM
        private IEnumerator LeftWarm(string key)
        {
            yield return Begun(key);
            yield return Until(() => GameSession.Current.Phase != GamePhase.Loading, 120, "the fight begun under its card");
            BattleViewer viewer = LiveGameFlow.Running?.Watch?.Viewer;
            Expect(viewer != null && viewer.WarmingUp, "the first frames were over before the key: nothing proved");
            double pressed = Time.realtimeSinceStartupAsDouble;
            var board = UnityEngine.InputSystem.Keyboard.current;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape));
            yield return null;
            yield return null;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return Until(() => AtMenu() && GameSession.Current.Phase == GamePhase.Menu, 20, "the menu (a pause or a question under the card would keep it away)");
            Expect(MenuRoot.Q("refusal") == null, "leaving is no failure, and yet the menu speaks of one");
            Note("the menu " + (Time.realtimeSinceStartupAsDouble - pressed).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " s after the key");
        }

        private IEnumerator LeftAt(string key, double second)
        {
            yield return Begun(key);
            double from = Time.realtimeSinceStartupAsDouble;
            while (Time.realtimeSinceStartupAsDouble - from < second && GameSession.Current.Phase == GamePhase.Loading) yield return null;
            if (GameSession.Current.Phase != GamePhase.Loading) { Note("it stood before " + second.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " s: nothing left"); yield break; }
            double pressed = Time.realtimeSinceStartupAsDouble;
            yield return EscFromLoading();
            Note("Esc at " + (pressed - from).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " s, the menu " + (Time.realtimeSinceStartupAsDouble - pressed).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " s after the key");
        }
#endif

        private IEnumerator StoodAfter(string key)
        {
            yield return Begun(key);
            yield return Until(() => GameSession.Current.Phase == GamePhase.Playing, 120, "the battle standing");
            yield return For(3f);
        }

        private IEnumerator Begun(string key)
        {
            Expect(MenuRouter.StartGame(BigBattle.Of(key)), "the battle '" + key + "' was refused");
            yield return Until(() => LiveGameFlow.Running != null, 60, "the live scene");
        }

        private IEnumerator LoadingStills(string key)
        {
            yield return Begun(key);
            double from = Time.realtimeSinceStartupAsDouble;
            LiveGameFlow.HoldLoadingUntil = Time.realtimeSinceStartup + 8f;
            int taken = 0;
            foreach (int second in new[] { 1, 3, 6 })
            {
                while (Time.realtimeSinceStartupAsDouble - from < second && GameSession.Current.Phase == GamePhase.Loading) yield return null;
                yield return new WaitForEndOfFrame();
                if (GameSession.Current.Phase != GamePhase.Loading) { Note("loaded before the still at " + second + " s"); break; }
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(_dir, _walkPath + "-0" + ++taken + "-loading-" + second + "s.png"));
                Note("still " + second + " s at " + (Time.realtimeSinceStartupAsDouble - from).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " s");
                yield return null;
            }
            Expect(taken > 0, "it had loaded before the first still");
        }

        private IEnumerator Failed()
        {
            Expect(MenuRouter.StartGame(GameRequest.Versus("plate", "tosei", "colosseum", 7, 0)), "the duel was refused");
            yield return Until(() => LiveGameFlow.Running != null, 60, "the live scene");
            yield return Until(() => AtMenu() && GameSession.Current.Phase == GamePhase.Menu && MenuRoot.Q("refusal") != null, 60, "the menu with its line");
            Note(Text("overlay-title") + ": " + Text("overlay-line"));
        }

#if ENABLE_INPUT_SYSTEM
        private IEnumerator LeftLoading()
        {
            Expect(MenuRouter.StartGame(GameRequest.Versus("plate", "tosei", "colosseum", 7, 0)), "the duel was refused");
            yield return Until(() => LiveGameFlow.Running != null, 60, "the live scene");
            yield return EscFromLoading();
        }

        private IEnumerator EscFromLoading()
        {
            Expect(GameSession.Current.Phase == GamePhase.Loading, "it no longer loads: " + GameSession.Current.Phase);
            var board = UnityEngine.InputSystem.Keyboard.current;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape));
            yield return null;
            yield return null;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return Until(() => AtMenu() && GameSession.Current.Phase == GamePhase.Menu, 60, "the menu");
            Expect(MenuRoot.Q("refusal") == null, "leaving is no failure, and yet the menu speaks of one");
        }
#endif

        // ---- every screen in Chinese ------------------------------------------------------------------------------------------------------

        private IEnumerator WalkChineseAll()
        {
            yield return Step("中文 chosen", ChooseLang(true), null);
            yield return Step("home", For(0.5f), null);
            yield return English("01-home");
            yield return Step("the wars", OpenLevels(), null);
            yield return English("02-levels");
            yield return Home();
            foreach ((HomeAction action, string still) in new[]
            {
                (HomeAction.Versus, "03-versus"), (HomeAction.Sandbox, "04-sandbox"), (HomeAction.Armour, "05-armour"), (HomeAction.Weapons, "06-weapons"), (HomeAction.Units, "07-units"),
                (HomeAction.Settings, "08-settings"),
            })
            {
                yield return Step(action.ToString(), Open(action), null);
                yield return English(still);
                if (action == HomeAction.Settings)
                    foreach (string tab in new[] { "picture", "controls", "sound", "feel" })
                    {
                        yield return Step("the settings' " + tab, PressNamed("show-tab-" + tab, MenuRoot), null);
                        yield return English("08-settings-" + tab);
                    }
                yield return Home();
            }
#if ENABLE_INPUT_SYSTEM
            // (the deeper screens by the pad: that it reaches them, and their Chinese, in one)
            _grip = new UnityEngine.InputSystem.LowLevel.GamepadState();
            yield return Step("a pad plugged in", Do(() => { Focus(); _hand = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>("walk pad"); }, 0.3f), null);
            yield return Step("home by the pad", HomeByPad(), null);
            yield return Step("the wars by the pad", OneScreen("battle", "levels", null), null);
            yield return Step("custom battle", OneScreen("custom", "custom-picker", null), null);
            yield return English("09-custom");
            yield return Step("fighters and placing", PadStart("setup-screen"), null);
            yield return English("10-setup");
            yield return Step("back through both", BackTwo(), null);
            yield return Step("Deadliest Warrior", OneScreen("versus", "versus", null), null);
            yield return Step("the fighter creator", CreatorZh(), null);
            for (int i = 0; i < FighterCreator.Steps.Count; i++)
            {
                yield return English("11-creator-" + (i + 1).ToString("00"));
                if (i < FighterCreator.Steps.Count - 1) yield return Step("the creator's step " + (i + 2), NextCreatorStep(), null);
            }
            yield return Step("out of it", Outside("home"), null);
            yield return Step("settings", OneScreen("settings", "settings", null), null);
            yield return Step("my face", FaceZh(), null);
            yield return English("12-face");
            yield return Step("out of the settings", Outside("home"), null);
            if (_hand != null) UnityEngine.InputSystem.InputSystem.RemoveDevice(_hand);
            _hand = null;
            yield return null;
#endif
            yield return Step("English again", ChooseLang(false), null);
            yield return Home();
        }

#if ENABLE_INPUT_SYSTEM
        private IEnumerator CreatorZh()
        {
            yield return Tap(UnityEngine.InputSystem.LowLevel.GamepadButton.North, 0.8f);
            yield return On("creator");
        }

        /// <summary>Menu goes on a step, whatever on it the pad stands on (the shoulders turn the fighters' regions while it stands on them).</summary>
        private IEnumerator NextCreatorStep()
        {
            string was = MenuRoot.Q<Label>("creator-step")?.text;
            yield return Tap(UnityEngine.InputSystem.LowLevel.GamepadButton.Start, 0.5f);
            string now = MenuRoot.Q<Label>("creator-step")?.text;
            Expect(now != null && now != was, "still on " + was);
        }

        private IEnumerator FaceZh()
        {
            for (int i = 0; i < 5 && Scoped("face-open") == null; i++) yield return Tap(UnityEngine.InputSystem.LowLevel.GamepadButton.RightShoulder, 0.4f);
            yield return Choose("face-open");
            yield return On("face-screen");
        }
#endif

        /// <summary>The screen shown, a still of it, and every word on it with no Chinese that is not a number, a unit or a key.</summary>
        private IEnumerator English(string still)
        {
            yield return Step("no English left: " + still, EnglishLeft(), still);
        }

        private IEnumerator EnglishLeft()
        {
            yield return new WaitForSecondsRealtime(0.6f);
            var left = new List<string>();
            foreach (TextElement e in MenuRoot.Query<TextElement>().ToList())
            {
                string text = e.text;
                if (string.IsNullOrWhiteSpace(text) || HasHan(text) || !Shown(e) || left.Contains(text)) continue;
                int run = 0, most = 0;
                foreach (char c in text) { run = c < 128 && char.IsLetter(c) ? run + 1 : 0; most = Math.Max(most, run); }
                if (most >= 4 && text != "English" && text != "Escape") left.Add(text);
            }
            Note(left.Count == 0 ? "all in Chinese" : left.Count + " in English: " + string.Join(" / ", left.GetRange(0, Math.Min(40, left.Count))));
        }
    }
}
