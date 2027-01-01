using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace Hacs.Player
{
    /// <summary>
    /// <c>-hacsUi [KEY]</c> (or <c>-hacsWalk ui-KEY</c>, <c>uiduel</c>): the battle screen opened state by state in a battle card (tumu when none is named) and in a duel, a still of
    /// each: watched, its log, command taken, the shapes, the wheel with its line on the ground, an order given, a blow and the lock, the pause's two halves, photo mode, the
    /// language switched, and the end. The states are opened as a player opens them, by the screen's own buttons and keys. Then: <c>uihands-KEY</c>, a mouse and a pad fed by the
    /// Input System's own state events (a click on the man, a stick, an order from the wheel) and a line drawn on the ground by the pointer; <c>uifall</c>, a man of the front rank
    /// played and left standing till he falls and another is woken; <c>uicost</c>, custom500's frame time with the screen in command and without it. <c>uiphone-KEY</c> (with
    /// -hacsTouch -hacsPhone) is the phone's layout, both ways up.
    /// </summary>
    public sealed partial class PlayerProof
    {
        private static BattleHud Hud
        {
            get
            {
                Expect(BattleHud.Running != null, "the battle screen is not up");
                return BattleHud.Running;
            }
        }

        private static void Key(string key)
        {
            LiveWatch live = LiveGameFlow.Running?.Watch;
            Expect(live != null && live.Played, "nobody is played for the key " + key);
            live.Pad.Keys.Press(key, live.Now);
            live.Pad.Keys.Release(key, live.Now);
        }

        private static IEnumerator For(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

        private static IEnumerator Do(Action act, float after)
        {
            act();
            yield return new WaitForSecondsRealtime(after);
        }

        private IEnumerator UiPath(string path) =>
            path == "film" ? WalkFilm() : path == "quiet" ? WalkQuiet() : path == "pick" ? WalkPick() : path.StartsWith("portrait-", StringComparison.Ordinal) ? WalkPortrait(path.Substring(9)) : path == "uipad" ? WalkPad() : path == "uiduel" ? WalkUiDuel() : path == "uifall" ? WalkUiFall() : path == "uicost" ? WalkUiCost()
            : path.StartsWith("uiorders-", StringComparison.Ordinal) ? WalkUiOrders(path.Substring(9))
            : path.StartsWith("uihands-", StringComparison.Ordinal) ? WalkUiHands(path.Substring(8))
            : path.StartsWith("uimouse-", StringComparison.Ordinal) ? WalkUiMouse(path.Substring(8))
            : path.StartsWith("uistill-", StringComparison.Ordinal) ? WalkUiStill(path.Substring(8))
            : path.StartsWith("uitouch-", StringComparison.Ordinal) ? WalkUiTouch(path.Substring(8))
            : path.StartsWith("uiphone-", StringComparison.Ordinal) ? WalkUiPhone(path.Substring(8))
            : path.StartsWith("ui-", StringComparison.Ordinal) ? WalkUi(path.Substring(3))
            : path.StartsWith("men-", StringComparison.Ordinal) ? WalkMen(path.Substring(4))
            : path.StartsWith("generals-", StringComparison.Ordinal) ? WalkGenerals(path.Substring(9))
            : path.StartsWith("blood-", StringComparison.Ordinal) ? WalkBlood(path.Substring(6))
            : path == "away" ? WalkAway() : path == "failstart" ? WalkFailedStart() : path.StartsWith("loadesc-", StringComparison.Ordinal) ? WalkLoadEsc(path.Substring("loadesc-".Length))
            : path.StartsWith("loading-", StringComparison.Ordinal) ? WalkLoading(path.Substring("loading-".Length)) : path == "zhall" ? WalkChineseAll() : path.StartsWith("marks-", StringComparison.Ordinal) ? WalkMarks(path.Substring(6)) : path == "cards" ? WalkCards() : null;

        private IEnumerator WalkUi(string key)
        {
            yield return Step(key + ": the battle watched", LevelRun(key), null);
            yield return Step("watching", For(7f), "01-watch");
            yield return Step("the log", Do(() => Hud.LogOpen = true, 0.6f), "02-log");
            yield return Step("command taken", Command(), "03-command");
            yield return Step("the shapes", Do(() => { Hud.LogOpen = false; Hud.ShapesOpen = true; }, 0.6f), "04-shapes");
            yield return Step("the wheel, a line aimed", Do(() => { Expect(Hud.WheelStart(), "the wheel would not open"); Hud.WheelAim(Vector2.right); }, 0.8f), "05-wheel");
            yield return Step("the line ordered", Ordered("line", () => Hud.WheelGive()), "06-line");
            yield return Step("the wheel, a charge aimed", Do(() => { Expect(Hud.WheelStart(), "the wheel would not open"); Hud.WheelAim(new Vector2(1f, -1f)); }, 0.8f), "07-wheel-charge");
            yield return Step("the charge ordered", Ordered("charge", () => Hud.WheelGive()), "08-charge");
            yield return Step("in Chinese", Do(() => Speak(Lang.Zh), 1.2f), "09-zh");
            yield return Step("the pause, its controls", Do(() => Hud.PauseOpen = true, 0.8f), "10-pause-zh");
            yield return Step("in English again", Do(() => Speak(Lang.En), 1.2f), "11-pause");
            yield return Step("the pause's settings", Do(() => Hud.FillSide(true), 0.8f), "12-settings");
            yield return Step("photo mode", Do(() => { Hud.PauseOpen = false; Hud.Photo = true; }, 0.8f), "13-photo");
            yield return Step("fought to its end", ToEnd(), "14-end");
            yield return Step("the end in Chinese", Do(() => Speak(Lang.Zh), 1.2f), "15-end-zh");
            yield return Step("no side's name left in English", Do(() => { Note(Hud.SidesNamed); Expect(!System.Text.RegularExpressions.Regex.IsMatch(Hud.SidesNamed, "[A-Za-z]"), "a side is named in English"); }, 0.1f), null);
            Speak(Lang.En);
            yield return Home();
        }

        private IEnumerator WalkUiDuel()
        {
            yield return Step("a duel played", DuelRun(), null);
            yield return Step("the duel", For(3f), "01-duel");
            yield return Step("locked on, a blow asked for", Do(() => { Key("tab"); Key(HostPad.ClickKey(FightParts.Head, 0)); }, 0.5f), "02-blow");
            yield return Step("closer", Closer(), "03-fight");
            yield return Step("wounded: the body's figure", Wounded(), "03b-wounded");
            yield return Step("fought to its end", ToEnd(), "04-end");
            yield return Home();
        }

        /// <summary>He stands and takes what comes till a part of him is worse than sound (or the duel is over).</summary>
        private IEnumerator Wounded()
        {
            bool Hurt() { BodyReading body = CSharpSim.Data.Battle?.Body; if (body == null) return false; for (int i = 0; i < 6; i++) if (BodyWords.Step(body.Health[i], body.Broken[i], body.Severed[i]) > 0) return true; return false; }
            yield return Until(() => Hurt() || GameSession.Current.Phase == GamePhase.Ended, 90, "a wound");
            Expect(Hurt(), "the duel ended with him unhurt");
            BodyReading b = CSharpSim.Data.Battle.Body;
            Note("health " + string.Join(" ", Array.ConvertAll(b.Health, h => h.ToString("F2", CultureInfo.InvariantCulture))) + ", bleeding " + b.Bleeding);
        }

        private static void Speak(Lang lang)
        {
            if (Hacs.Viewer.Showcase.LiveTouch.Language() != lang) PlayerPrefs.SetString(LangChoice.StorageKey, LangChoice.ToStored(lang));
        }

        private IEnumerator Command()
        {
            LiveWatch live = LiveGameFlow.Running.Watch;
            // (who commands comes with the first ticks)
            yield return Until(() => live.Shown != null && live.Shown.Hud.Named.Count > 0, 10, "the generals named");
            Hud.TakeCommand();
            Expect(live.Played, "Take command played nobody");
            yield return Until(() => CSharpSim.Data.Battle != null && CSharpSim.Data.Battle.Player == live.Pad.Player, 5, "the sim plays him");
            BattleReading r = CSharpSim.Data.Battle;
            Note("plays man " + r.Player + ", commands " + r.CanCommand + ", arms " + r.Arms.Length + ", sides " + string.Join("+", r.MineNames) + " / " + string.Join("+", r.TheirNames));
            Expect(r.CanCommand, "the general taken does not command: " + r.Barred);
            yield return new WaitForSecondsRealtime(2f);
        }

        private IEnumerator Ordered(string kind, Action give)
        {
            give();
            yield return Until(() => CSharpSim.Data.Battle != null && (CSharpSim.Data.Battle.Standing == kind || kind == "advance" && CSharpSim.Data.Battle.Standing == "charge"), 5, "the order " + kind + " standing");   // (an advance with the enemy near is a charge at once)
            yield return new WaitForSecondsRealtime(2.5f);
        }

        /// <summary><c>-hacsWalk uiorders-KEY</c>: the general holds his men, lets them fall back and frees them again, by the wheel a player uses; after each order how far each arm went, how many have
        /// broken, and whether the general still stands.</summary>
        private IEnumerator WalkUiOrders(string key)
        {
            yield return Step(key + ": the battle watched", LevelRun(key), null);
            yield return Step("command taken", Command(), "01-command");
            yield return Step("advance", Kept("advance", 8f), "02-advance");
            yield return Step("hold", Kept("hold", 12f), "03-hold");
            yield return Step("fall back", Kept("fallback", 12f), "04-fallback");
            yield return Step("free again", Kept("free", 12f), "05-free");
            yield return Home();
        }

        private IEnumerator Kept(string kind, float seconds)
        {
            Expect(!CSharpSim.Data.Battle.PlayerOut, "the general is out of the fight before the order " + kind);
            yield return Ordered(kind, () => { Expect(Hud.WheelStart(), "the wheel would not open"); Hud.WheelTo(kind); Hud.WheelGive(); });
            BattleReading from = CSharpSim.Data.Battle;
            yield return new WaitForSecondsRealtime(seconds);
            BattleReading to = CSharpSim.Data.Battle;
            for (int i = 0; i < Math.Min(from.Arms.Length, to.Arms.Length); i++)
            {
                ArmReading a = from.Arms[i], b = to.Arms[i];
                Note(string.Format(CultureInfo.InvariantCulture, "{0} after {1}, {2:F1} s of the battle: middle {3:F1} {4:F1} to {5:F1} {6:F1}, went {7:F1} m; fit {8} to {9} of {10}, broken {11}, order {12}", b.Key, kind,
                    to.Time - from.Time, a.X, a.Z, b.X, b.Z, Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z)), a.Fit, b.Fit, b.Start, b.Broken, b.Standing));
            }
            Note("the order standing is " + to.Standing + "; the general " + (to.PlayerOut ? "is out of the fight" : "stands"));
        }

        private IEnumerator DuelRun()
        {
            Expect(MenuRouter.StartGame(GameRequest.Versus("plate", "tosei", "colosseum", 7, 0)), "the duel was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 600, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
        }

        private IEnumerator Closer()
        {
            LiveWatch live = LiveGameFlow.Running.Watch;
            live.Pad.Keys.Press("w", live.Now);
            yield return new WaitForSecondsRealtime(2.2f);
            live.Pad.Keys.Release("w", live.Now);
            for (int i = 0; i < 3; i++) { Key(HostPad.ClickKey(i == 1 ? FightParts.Body : FightParts.Head, i - 1)); yield return new WaitForSecondsRealtime(0.45f); }
        }

        private IEnumerator ToEnd()
        {
            Hud.Photo = false;
            Hud.JustWatch();
            LiveWatch live = LiveGameFlow.Running.Watch;
            live.Viewer.Playback.SetSpeed(4f);
            yield return Until(() => GameSession.Current.Phase == GamePhase.Ended || live.Failure != null, 420, "the verdict");
            Expect(live.Failure == null, "the run failed: " + live.Failure);
            Note("verdict '" + GameSession.Current.Outcome + "'");
            yield return new WaitForSecondsRealtime(1.5f);
        }

        // ---- the hands: a mouse and a pad fed by state events -----------------------------------------------------------------------------

        private IEnumerator WalkUiHands(string key)
        {
            yield return Step(key + ": the battle watched", LevelRun(key), null);
            yield return Step("fought a little", For(4f), null);
            yield return Step("command taken", Command(), null);
            yield return Step("a line drawn on the ground", DrawnLine(), "01-drawn-line");
#if ENABLE_INPUT_SYSTEM
            Gamepad pad = null;
            yield return Step("a pad plugged in", Do(() => pad = InputSystem.AddDevice<Gamepad>("walk pad"), 0.3f), null);
            yield return Step("the pad's stick walks him", PadWalks(pad), "02-pad-walk");
            yield return Step("the pad's wheel gives Hold", PadOrders(pad), "03-pad-wheel");
            if (pad != null) InputSystem.RemoveDevice(pad);
            yield return Home();
            yield return Step("a duel played", DuelRun(), null);
            yield return Step("closer", Closer(), null);
            yield return Step("a click on his man strikes", MouseStrikes(), "04-mouse-strike");
#endif
            yield return Home();
        }

        private IEnumerator DrawnLine()
        {
            Expect(Hud.WheelStart(), "the wheel would not open");
            Hud.WheelAim(Vector2.right);
            yield return null;
            yield return null;
            VisualElement field = null;
            foreach (VisualElement root in Roots()) field ??= root.Q("wheel-field");
            Expect(field != null && Shown(field), "no field to draw on");
            Rect box = field.worldBound;
            BattleReading before = CSharpSim.Data.Battle;
            Vector2 from = new Vector2(box.x + box.width * 0.3f, box.y + box.height * 0.62f), to = from + new Vector2(0f, -box.height * 0.1f);
            PointerAt<PointerDownEvent>(field, EventType.MouseDown, from);
            yield return null;
            for (int i = 1; i <= 8; i++) { PointerAt<PointerMoveEvent>(field, EventType.MouseDrag, Vector2.Lerp(from, to, i / 8f)); yield return null; }
            yield return Shot(_walkPath + "-00-drawing");
            PointerAt<PointerUpEvent>(field, EventType.MouseUp, to);
            yield return Until(() => CSharpSim.Data.Battle.OrderSerial > before.OrderSerial, 5, "the drawn order given");
            Expect(CSharpSim.Data.Battle.Standing == "line", "the order standing is " + CSharpSim.Data.Battle.Standing);
            yield return new WaitForSecondsRealtime(6f);
            BattleReading now = CSharpSim.Data.Battle;
            Note(string.Format(CultureInfo.InvariantCulture, "the men's middle {0:F1} {1:F1} before, {2:F1} {3:F1} after 6 s; the general at {4:F1} {5:F1}", before.Arms[0].X, before.Arms[0].Z, now.Arms[0].X, now.Arms[0].Z, now.X, now.Z));
        }

#if ENABLE_INPUT_SYSTEM
        private static void Focus() => Expect(Application.isFocused, "the window has not the focus: the game rightly hears no hand");

        private IEnumerator PadWalks(Gamepad pad)
        {
            Focus();
            BattleReading a = CSharpSim.Data.Battle;
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(0f, 1f) });
            yield return new WaitForSecondsRealtime(2.5f);
            BattleReading b = CSharpSim.Data.Battle;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            double went = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
            Note("went " + went.ToString("F2", CultureInfo.InvariantCulture) + " m in 2.5 s");
            Expect(went > 0.5, "the stick did not move him");
        }

        private IEnumerator PadOrders(Gamepad pad)
        {
            Focus();
            double serial = CSharpSim.Data.Battle.OrderSerial;
            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
            yield return new WaitForSecondsRealtime(0.3f);
            Expect(Hud.WheelOpen, "the trigger did not open the wheel");
            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f, rightStick = new Vector2(-1f, 0f) });
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot(_walkPath + "-03a-pad-aim");
            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return Until(() => CSharpSim.Data.Battle.OrderSerial > serial, 5, "the pad's order given");
            Expect(CSharpSim.Data.Battle.Standing == "hold", "the order standing is " + CSharpSim.Data.Battle.Standing);
        }

        private IEnumerator MouseStrikes()
        {
            Focus();
            Mouse mouse = Mouse.current;
            Expect(mouse != null, "no mouse");
            LiveWatch live = LiveGameFlow.Running.Watch;
            var sim = live.Sim as CSharpSim;
            HostAsk before = sim.LastAsk;
            Camera cam = live.Viewer.ViewCamera;
            Vector3 chest = cam.WorldToScreenPoint(live.Viewer.Drawn.Particle(1 - live.Pad.Player, Hacs.Sim.P.Neck));
            var at = new Vector2(chest.x / cam.pixelWidth * Screen.width, chest.y / cam.pixelHeight * Screen.height);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return Until(() => !ReferenceEquals(sim.LastAsk, before), 3, "the click asked for a blow");
            Note("asked for " + sim.LastAsk.Move + " at the " + sim.LastAsk.Zone);
        }
#endif

        // ---- his fall ---------------------------------------------------------------------------------------------------------------------

        /// <summary>The man of the red side nearest the enemy's middle is played and does nothing until he falls (nothing here harms him): the picture closes, and the next man is woken.</summary>
        private IEnumerator WalkUiFall()
        {
            yield return Step("a battle of forty", LevelRun("custom40"), null);
            yield return Step("fire held by the general", HoldsFire(), null);
            yield return Step("the front man played till he falls", Falls(), "01-falling");
            yield return Step("woken as the next", Wakes(), "02-woken");
            yield return Step("the general played till he falls", GeneralFalls(), "03-general");
            yield return Step("woken with the command", Wakes(), "04-commands");
            yield return Step("he lets them shoot again", LiftsFire(), "05-fire-free");
            yield return Home();
        }

        private IEnumerator HoldsFire()
        {
            yield return Command();
            Expect(CSharpSim.Data.Battle.CanFire, "his side has no shot");
            Key(HostSpec.FireOrderKey);
            yield return Until(() => CSharpSim.Data.Battle.HoldingFire, 5, "the fire held");
        }

        private int _fallen;

        private IEnumerator Falls()
        {
            LiveWatch live = LiveGameFlow.Running.Watch;
            FrameBuffer drawn = live.Viewer.Drawn;
            Vector3 enemy = Vector3.zero;
            int n = 0;
            for (int i = 0; i < drawn.FighterCount; i++) if (live.Shown.Fighter(i).Corner == 1) { enemy += drawn.Particle(i, Hacs.Sim.P.Pelvis); n++; }
            enemy /= Math.Max(1, n);
            float least = float.MaxValue;
            _fallen = -1;
            for (int i = 0; i < drawn.FighterCount; i++)
            {
                if (live.Shown.Fighter(i).Corner != 0 || live.Shown.Hud.IsGeneral(i) || FrameFlags.State(drawn.Flags[i]) != FrameFlags.Up) continue;
                float d = (drawn.Particle(i, Hacs.Sim.P.Pelvis) - enemy).sqrMagnitude;
                if (d < least) { least = d; _fallen = i; }
            }
            Expect(_fallen >= 0, "no man of the front rank");
            // (as waking passes the player on: his side keeps its orders)
            live.Pad.Switch(_fallen, true);
            live.Viewer.Playback.SetSpeed(4f);
            yield return Until(() => CSharpSim.Data.Battle.Player == _fallen && CSharpSim.Data.Battle.PlayerOut || GameSession.Current.Phase == GamePhase.Ended, 240, "his fall");
            live.Viewer.Playback.SetSpeed(1f);
            Expect(GameSession.Current.Phase != GamePhase.Ended, "the battle ended before he fell");
            Note("man " + _fallen + " down at " + CSharpSim.Data.Battle.Time.ToString("F1", CultureInfo.InvariantCulture) + " s, next " + CSharpSim.Data.Battle.WakeAs + ", fire held " + CSharpSim.Data.Battle.HoldingFire);
            yield return new WaitForSecondsRealtime(3f);
        }

        private IEnumerator GeneralFalls()
        {
            LiveWatch live = LiveGameFlow.Running.Watch;
            _fallen = -1;
            for (int i = 0; i < live.Shown.FighterCount; i++) if (live.Shown.Fighter(i).Corner == 0 && live.Shown.Hud.IsGeneral(i)) _fallen = i;
            Expect(_fallen >= 0 && FrameFlags.State(live.Viewer.Drawn.Flags[_fallen]) == FrameFlags.Up, "no general standing");
            live.Pad.Switch(_fallen, true);
            yield return Until(() => CSharpSim.Data.Battle.Player == _fallen, 5, "the general played");
            // (put down by the proof: left to the fight, he outlived three battles of four)
            live.Pad.Keys.ProofFell(_fallen);
            yield return Until(() => CSharpSim.Data.Battle.PlayerOut || GameSession.Current.Phase == GamePhase.Ended, 10, "the general's fall");
            Expect(GameSession.Current.Phase != GamePhase.Ended, "the battle ended before he fell");
            Note("general " + _fallen + " down, next " + CSharpSim.Data.Battle.WakeAs + ", fire held " + CSharpSim.Data.Battle.HoldingFire);
            yield return new WaitForSecondsRealtime(3f);
        }

        private IEnumerator LiftsFire()
        {
            Expect(GameSession.Current.Phase != GamePhase.Ended, "the battle is over: nothing shown");
            Expect(CSharpSim.Data.Battle.CanCommand && CSharpSim.Data.Battle.Player != _fallen, "the woken man has no command");
            Key(HostSpec.FireOrderKey);
            yield return Until(() => !CSharpSim.Data.Battle.HoldingFire, 5, "the fire freed");
        }

        private IEnumerator Wakes()
        {
            LiveWatch live = LiveGameFlow.Running.Watch;
            bool held = CSharpSim.Data.Battle.HoldingFire;
            yield return Until(() => live.Pad.Player != _fallen, 8, "the waking");
            yield return new WaitForSecondsRealtime(1.2f);
            BattleReading r = CSharpSim.Data.Battle;
            Expect(live.Pad.Player >= 0 && r.Player == live.Pad.Player, "woke as " + live.Pad.Player + ", the sim plays " + r.Player);
            Note("woke as " + r.Player + " (commands " + r.CanCommand + ", " + r.Barred + "), fire held " + r.HoldingFire);
            Expect(r.HoldingFire == held, "the fire order did not outlive his waking");
        }

        // ---- what the screen costs ------------------------------------------------------------------------------------------------------------

        /// <summary>custom500 commanded, the screen drawn and not (photo mode) in turns of 4 s, the same fight under both: the frame times side by side, and the screen's own script time.</summary>
        private IEnumerator WalkUiCost()
        {
            yield return Step("custom500 watched", LevelRun("custom500"), null);
            yield return Step("command taken", Command(), "01-command");
            yield return Step("the frame time with the screen and without", CostTurns(), null);
            yield return Home();
        }

        private IEnumerator CostTurns()
        {
            int vsync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            var with = new List<float>();
            var without = new List<float>();
            FrameCost.Reset();
            for (int turn = 0; turn < 10; turn++)
            {
                bool on = turn % 2 == 0;
                Hud.Photo = !on;
                yield return new WaitForSecondsRealtime(0.4f);
                List<float> into = on ? with : without;
                float end = Time.realtimeSinceStartup + 4f;
                while (Time.realtimeSinceStartup < end) { yield return null; into.Add(Time.unscaledDeltaTime * 1000f); }
            }
            Hud.Photo = false;
            QualitySettings.vSyncCount = vsync;
            string text = Times("with", with) + "; " + Times("without", without) + string.Format(CultureInfo.InvariantCulture, "; the screen p95 {0:+0.00;-0.00} ms, mean {1:+0.00;-0.00} ms", At95(with) - At95(without), Mean(with) - Mean(without));
            Line("hud cost at custom500: " + text);
            Line("script time by part, mean/worst ms: " + FrameCost.Summary());
            Note(text);
        }

        private static float Mean(List<float> ms) { float sum = 0; foreach (float m in ms) sum += m; return sum / Math.Max(1, ms.Count); }

        private static float At95(List<float> ms)
        {
            if (ms.Count == 0) return 0;
            var sorted = new List<float>(ms);
            sorted.Sort();
            return sorted[(int)(0.95f * (sorted.Count - 1))];
        }

        private static string Times(string name, List<float> ms) => string.Format(CultureInfo.InvariantCulture, "{0}: {1} frames, mean {2:F2}, p95 {3:F2} ms", name, ms.Count, Mean(ms), At95(ms));

        // ---- the phone ----------------------------------------------------------------------------------------------------------------------------

        private IEnumerator WalkUiPhone(string key)
        {
            yield return Step("touch and a phone's sizes asked", Do(() => Expect(LiveTouch.Wanted && HudPanelScale.Phone, "run with -hacsTouch -hacsPhone"), 0.1f), null);
            yield return Step(key + ": the battle watched", LevelRun(key), null);
            for (int way = 0; way < 2; way++)
            {
                // (upright one unit a pixel, 393 by 852, which a desk's screen has the height for; on its side two)
                bool upright = way == 0;
                string name = upright ? "upright" : "side";
                HudPanelScale.DpiOverride = upright ? 160f : 320f;
                LiveTouch.SafeOverride = upright ? new TouchLayout.Insets { Top = 59, Bottom = 34 } : new TouchLayout.Insets { Left = 59, Right = 59, Bottom = 21 };
                Screen.SetResolution(upright ? 393 : 1704, upright ? 852 : 786, FullScreenMode.Windowed);
                yield return Step(name + ": watched", For(3f), "1-" + name + "-watch");
                yield return Step(name + ": command taken", Command(), "2-" + name + "-command");
                yield return Step(name + ": the wheel on a shape", Do(() => { Expect(Hud.WheelStart(), "the wheel would not open"); Hud.WheelAim(Vector2.right); }, 0.8f), "3-" + name + "-wheel");
                yield return Step(name + ": command, in Chinese", Do(() => { Hud.WheelCancel(); Speak(Lang.Zh); }, 1.2f), "3b-" + name + "-command-zh");
                yield return Step(name + ": the pause, in Chinese", Do(() => Hud.PauseOpen = true, 0.8f), "3c-" + name + "-pause-zh");
                yield return Step(name + ": in English again", Do(() => { Hud.PauseOpen = false; Speak(Lang.En); }, 0.8f), null);
                yield return Step(name + ": the pause", Do(() => { Hud.WheelCancel(); Hud.PauseOpen = true; }, 0.8f), "4-" + name + "-pause");
                Hud.PauseOpen = false;
                Hud.JustWatch();
            }
            yield return Step("fought to its end", ToEnd(), "5-side-end");
            HudPanelScale.DpiOverride = 0f;
            LiveTouch.SafeOverride = null;
            Screen.SetResolution(2560, 1440, FullScreenMode.Windowed);
            yield return Home();
        }
    }
}
