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
