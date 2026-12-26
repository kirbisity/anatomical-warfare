using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hacs.Game.Host;
using Hacs.Menu;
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
    /// <c>-hacsWalk uimouse-KEY</c>: the order wheel by the mouse in a PC's window, as a player does it: Ctrl held, the pointer on an order's own face, a click. At two sizes every offered
    /// order is pointed at and asked what the wheel aims at; at the first each is clicked too (a shape picked in the list and Ctrl let go), and the simulation says what stands.
    /// </summary>
    public sealed partial class PlayerProof
    {
#if ENABLE_INPUT_SYSTEM
        private IEnumerator WalkUiMouse(string key)
        {
            yield return Step(key + ": the battle watched", LevelRun(key), null);
            yield return Step("command taken", Command(), null);
            yield return Step("every order aimed at and clicked", MouseOrders(), "01-after");
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Step("1280 by 720: every order aimed at", MouseAims(new List<string>()), "02-small");
            Ctrl(false);
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(1f);
            yield return Home();
        }

        /// <summary>
        /// <c>-hacsWalk uistill-KEY</c>: a battle he leads that has stood still. No battle of sixteen came to it, so the standstill's own clock is put a minute back (HostTick.ProofStill);
        /// what is shown then is the game's: the Conclude button, the pause's, both languages, a click on it, and the end's card.
        /// </summary>
        private IEnumerator WalkUiStill(string key)
        {
            yield return Step(key + ": the battle watched", LevelRun(key), null);
            yield return Step("command taken", Command(), null);
            LiveWatch live = LiveGameFlow.Running.Watch;
            yield return Step("no Conclude while they fight on", Do(() => Expect(ShownNow("hud-conclude") == null, "Conclude is offered already"), 0.1f), null);
            yield return Step("the field has stood still: Conclude", Stood(live), "01-conclude");
            yield return Step("in Chinese", Do(() => Speak(Lang.Zh), 1.2f), "02-conclude-zh");
            yield return Step("the pause, in Chinese", PauseOffers(), "03-pause-zh");
            yield return Step("the pause", Do(() => Speak(Lang.En), 1.2f), "04-pause");
            yield return Step("Conclude clicked", ConcludeClicked(live), "05-end");
            yield return Step("the end in Chinese", Do(() => Speak(Lang.Zh), 1.2f), "06-end-zh");
            Speak(Lang.En);
            yield return Home();
        }

        private static VisualElement ShownNow(string name) =>
            UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Select(d => d.rootVisualElement?.Q(name)).FirstOrDefault(f => f != null && Shown(f));

        private IEnumerator Stood(LiveWatch live)
        {
            live.Pad.Keys.ProofStill = true;
            yield return Until(() => CSharpSim.Data.Battle.StoodStill, 5, "the reading says the field stands still");
            yield return Until(() => ShownNow("hud-conclude") != null, 3, "the Conclude button");
            Expect(!CSharpSim.Data.Battle.Over, "the battle ended by itself while he leads");
            yield return new WaitForSecondsRealtime(0.5f);
        }

        private IEnumerator PauseOffers()
        {
            Hud.PauseOpen = true;
            yield return Until(() => ShownNow("hud-conclude-now") != null, 3, "Conclude in the pause");
            yield return new WaitForSecondsRealtime(0.5f);
        }

        private IEnumerator ConcludeClicked(LiveWatch live)
        {
            Focus();
            Hud.PauseOpen = false;
            yield return Until(() => ShownNow("hud-conclude") != null, 3, "the Conclude button after the pause");
            yield return new WaitForSecondsRealtime(0.4f);
            Vector2 at = MiddleOf(ShownNow("hud-conclude"));
            Point(at);
            yield return new WaitForSecondsRealtime(0.1f);
            Point(at, true);
            yield return new WaitForSecondsRealtime(0.08f);
            Point(at);
            yield return Until(() => CSharpSim.Data.Battle.Over, 5, "the verdict by the click");
            live.Pad.Keys.ProofStill = false;
            BattleReading r = CSharpSim.Data.Battle;
            Note("won by " + r.Winner + ", how " + r.How + ", ground to hold " + (r.HeldGround ?? "nobody's"));
            Expect(r.How == "standstill", "ended as " + r.How);
            yield return Until(() => Hud.EndOpen, 20, "the end's card");
            yield return new WaitForSecondsRealtime(1.5f);
        }

        private static void Ctrl(bool down)
        {
            if (down) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(UnityEngine.InputSystem.Key.LeftCtrl));
            else InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        }

        private static void Point(Vector2 at, bool pressed = false)
        {
            var state = new MouseState { position = new Vector2(at.x, Screen.height - at.y) };
            if (pressed) state = state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);
            InputSystem.QueueStateEvent(Mouse.current, state);
        }

        private static VisualElement WheelField() =>
            UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Select(d => d.rootVisualElement?.Q("wheel-field")).FirstOrDefault(f => f != null && Shown(f));

        private static Vector2 MiddleOf(VisualElement e) => e.worldBound.center * (Screen.width / e.panel.visualTree.layout.width);

        private static VisualElement FaceOf(string order) => WheelField()?.Query<VisualElement>(className: "sector").ToList().FirstOrDefault(s => s.Q<HudIcon>()?.Icon == order);

        /// <summary>The wheel opened by Ctrl and the pointer put on each offered order in turn (<paramref name="offered"/> gets them); left open.</summary>
        private IEnumerator MouseAims(List<string> offered)
        {
            Focus();
            Expect(Mouse.current != null && Keyboard.current != null, "no mouse or no keyboard");
            var wrong = new List<string>();
            yield return WheelByCtrl();
            foreach (VisualElement face in WheelField().Query<VisualElement>(className: "sector").ToList())
            {
                string order = face.Q<HudIcon>()?.Icon;
                if (order == null || face.resolvedStyle.opacity < 0.9f) continue;   // (not offered now)
                offered.Add(order);
                Point(MiddleOf(face));
                yield return new WaitForSecondsRealtime(0.15f);
                if (Hud.WheelAt != order) wrong.Add("the pointer on " + order + " aims at " + (Hud.WheelAt ?? "nothing"));
            }
            Expect(offered.Count > 0, "the wheel offers no order");
            Note(offered.Count + " orders pointed at: " + string.Join(", ", offered));
            Expect(wrong.Count == 0, string.Join("; ", wrong));
        }

        private IEnumerator WheelByCtrl()
        {
            Ctrl(false);
            yield return null;
            yield return null;
            Ctrl(true);
            yield return Until(() => Hud.WheelOpen && WheelField() != null, 3, "the wheel, by Ctrl");
            yield return new WaitForSecondsRealtime(0.25f);
        }

        private IEnumerator MouseOrders()
        {
            var offered = new List<string>();
            yield return MouseAims(offered);
            Hud.WheelCancel();
            Ctrl(false);
            var sim = LiveGameFlow.Running.Watch.Sim as CSharpSim;
            var stood = new List<string>();
            foreach (string order in offered)
            {
                if (order == "formation") continue;
                BattleReading before = CSharpSim.Data.Battle;
                Expect(!before.PlayerOut, "the general is out of the fight before " + order);
                HostAsk asked = sim?.LastAsk;
                yield return WheelByCtrl();
                Vector2 at = MiddleOf(FaceOf(order));
                Point(at);
                yield return new WaitForSecondsRealtime(0.1f);
                Point(at, true);
                yield return new WaitForSecondsRealtime(0.08f);
                Point(at);
                bool Stands(BattleReading r) => order == "fire" ? r.HoldingFire != before.HoldingFire
                    : (r.Standing == order || order == "advance" && r.Standing == "charge") && (order == "free" || r.OrderSerial > before.OrderSerial);   // (an advance with the enemy near is a charge at once)
                yield return Until(() => Stands(CSharpSim.Data.Battle), 4, "the order " + order + ", clicked (it was " + before.Standing + ", the wheel " + (Hud.WheelOpen ? "open" : "closed") + ")");
                Expect(!Hud.WheelOpen, "the wheel is still open after " + order);
                Expect(sim == null || ReferenceEquals(sim.LastAsk, asked), "the click on " + order + " was a blow too");
                Ctrl(false);
                stood.Add(order);
                yield return new WaitForSecondsRealtime(0.5f);
            }
            if (offered.Contains("formation"))
            {
                yield return WheelByCtrl();
                Point(MiddleOf(FaceOf("formation")));
                yield return new WaitForSecondsRealtime(0.3f);
                List<string> shapes = WheelField().Query<Button>(className: "shape-row").ToList().Where(Shown).Select(b => b.name).ToList();
                Expect(shapes.Count > 0, "Formation lists no shape");
                foreach (string row in shapes)
                {
                    BattleReading before = CSharpSim.Data.Battle;
                    string shape = row.Substring("wheel-".Length);
                    if (!Hud.WheelOpen) { yield return WheelByCtrl(); Point(MiddleOf(FaceOf("formation"))); yield return new WaitForSecondsRealtime(0.3f); }
                    Point(MiddleOf(WheelField().Q(row)));
                    yield return new WaitForSecondsRealtime(0.15f);
                    Ctrl(false);
                    yield return Until(() => CSharpSim.Data.Battle.Standing == shape && CSharpSim.Data.Battle.OrderSerial > before.OrderSerial, 4, "the shape " + shape + ", Ctrl let go on it (it was " + before.Standing + ")");
                    stood.Add(shape);
                    yield return new WaitForSecondsRealtime(0.4f);
                }
            }
            Note("given by the mouse and standing: " + string.Join(", ", stood));
        }
#else
        private IEnumerator WalkUiMouse(string key) { yield break; }
        private IEnumerator WalkUiStill(string key) { yield break; }
#endif
    }
}
