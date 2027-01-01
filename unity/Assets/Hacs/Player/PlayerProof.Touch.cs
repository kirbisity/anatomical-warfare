using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hacs.Menu;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
#endif

namespace Hacs.Player
{
    /// <summary>
    /// <c>-hacsWalk uitouch-KEY</c> (with -hacsTouch -hacsPhone): a finger put down on every button the fight's screens show, at a phone's sizes both ways up, through the input system
    /// as the player's own is, and who got it: the touch controls, the battle screen and the tutorial's card are panels of their own, one over another. The press is swallowed on its way
    /// in, so that nothing is done by it; it is not asked of the button. Also that no two of them overlap, that each is a finger wide and inside the safe area, and that the ground
    /// between them, the stick and the look, is the touch controls'. <c>uitouch-tutorial</c>: the lessons'.
    /// </summary>
    public sealed partial class PlayerProof
    {
#if ENABLE_INPUT_SYSTEM
        private Touchscreen _glass;
        private int _finger = 1;
        private VisualElement _felt;
        private bool _feeling;
        private readonly HashSet<VisualElement> _listening = new HashSet<VisualElement>(), _quiet = new HashSet<VisualElement>();

        private struct Glass { public string Name; public int Wide, High; public TouchLayout.Insets Safe; }

        private static readonly Glass[] Phones =
        {
            new Glass { Name = "16pro-upright", Wide = 393, High = 852, Safe = new TouchLayout.Insets { Top = 59, Bottom = 34 } },
            new Glass { Name = "16pro-side", Wide = 852, High = 393, Safe = new TouchLayout.Insets { Left = 59, Right = 59, Bottom = 21 } },
            new Glass { Name = "se-upright", Wide = 375, High = 667, Safe = new TouchLayout.Insets { Top = 20 } },
            new Glass { Name = "se-side", Wide = 667, High = 375 },
        };

        private IEnumerator WalkUiTouch(string key)
        {
            yield return Step("touch and a phone's sizes asked", Do(() => Expect(LiveTouch.Wanted && HudPanelScale.Phone, "run with -hacsTouch -hacsPhone"), 0.1f), null);
            _glass = InputSystem.AddDevice<Touchscreen>("walk glass");
            bool lesson = key == "tutorial";
            try
            {
                yield return Step(key + ": begun", lesson ? Lesson() : LevelRun(key), null);
                foreach (Glass phone in Phones)
                {
                    HudPanelScale.DpiOverride = 160f;
                    LiveTouch.SafeOverride = phone.Safe;
                    Screen.SetResolution(phone.Wide, phone.High, FullScreenMode.Windowed);
                    yield return new WaitForSecondsRealtime(1.5f);
                    if (!lesson)
                    {
                        yield return Step(phone.Name + ": watched", Fingers(phone, false), phone.Name + "-1-watched");
                        yield return Step(phone.Name + ": command taken", Command(), null);
                    }
                    LiveTouch touch = UnityEngine.Object.FindAnyObjectByType<LiveTouch>();
                    LiveTouch.EveryPart = true;
                    BattleHud.EveryButton = !lesson;
                    foreach (string scheme in new[] { TouchControls.Target, TouchControls.Buttons })
                    {
                        touch.Build(scheme);
                        yield return new WaitForSecondsRealtime(0.5f);
                        yield return Step(phone.Name + ": played, every button, " + scheme, Fingers(phone, true), phone.Name + "-2-played-" + scheme);
                    }
                    touch.Build(LiveTouch.KeptScheme());
                    LiveTouch.EveryPart = BattleHud.EveryButton = false;
                    yield return Step(phone.Name + ": what happened, open", Then(() => Hud.LogOpen = true, Fingers(phone, true)), phone.Name + "-3-log");
                    Hud.LogOpen = false;
                    if (!lesson) yield return Step(phone.Name + ": the wheel", Then(() => Expect(Hud.WheelStart(), "the wheel would not open"), Wheel(phone)), phone.Name + "-4-wheel");
                    if (!lesson)
                    {
                        yield return Step(phone.Name + ": Charge tapped", OrderTapped("charge"), null);
                        yield return Step(phone.Name + ": Hold slid to from Orders", OrderSlid("hold"), null);
                        yield return Step(phone.Name + ": every order under a finger, called off", OrdersCalledOff(), null);
                    }
                    Hud.WheelCancel();
                    yield return Step(phone.Name + ": the pause", Then(() => Hud.PauseOpen = true, Fingers(phone, false, "pause")), phone.Name + "-5-pause");
                    Hud.PauseOpen = false;
                    if (!lesson) Hud.JustWatch();
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                if (!lesson)
                {
                    yield return Step("fought to its end", ToEnd(), null);
                    yield return Step("the end", Fingers(Phones[Phones.Length - 1], false, "end"), "6-end");
                }
            }
            finally
            {
                LiveTouch.EveryPart = BattleHud.EveryButton = false;
                HudPanelScale.DpiOverride = 0f;
                LiveTouch.SafeOverride = null;
                if (_glass != null) InputSystem.RemoveDevice(_glass);
                _glass = null;
            }
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return Home();
        }

        private IEnumerator Lesson()
        {
            Expect(Hacs.Menu.UI.MenuRouter.StartGame(GameRequest.Tutorial()), "the lesson was refused");
            yield return Until(() => GameSession.Current.Phase == GamePhase.Playing, 120, "the lesson");
            yield return new WaitForSecondsRealtime(1f);
        }

        private static IEnumerator Then(Action first, IEnumerator then)
        {
            first();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return then;
        }

        private static bool Pressed(VisualElement e) =>
            e is Button || e.name != null && e.name.StartsWith("touch-", StringComparison.Ordinal) && e.name != "touch-surface" && e.pickingMode == PickingMode.Position;

        /// <summary>Every shown button of the fight's panels (only those within <paramref name="scope"/>, where a screen of its own is open) touched at its middle.</summary>
        private IEnumerator Fingers(Glass phone, bool played, string scope = null)
        {
            List<UIDocument> panels = UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)
                .Where(d => d.isActiveAndEnabled && d.panelSettings != null && d.rootVisualElement?.panel != null).OrderByDescending(d => d.panelSettings.sortingOrder).ToList();
            var asked = new List<(VisualElement E, Rect At)>();
            foreach (UIDocument panel in panels)
            {
                VisualElement root = panel.rootVisualElement;
                if (_listening.Add(root)) root.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (!_feeling) return;
                    if (_felt == null) _felt = e.target as VisualElement;
                    e.StopImmediatePropagation();
                }, TrickleDown.TrickleDown);
                // (nor is its coming off anything: a finger lifted on the wheel gave the order under it)
                if (_quiet.Add(root))
                {
                    root.RegisterCallback<PointerUpEvent>(e => { if (_feeling) e.StopImmediatePropagation(); }, TrickleDown.TrickleDown);
                    root.RegisterCallback<PointerMoveEvent>(e => { if (_feeling) e.StopImmediatePropagation(); }, TrickleDown.TrickleDown);
                    root.RegisterCallback<PointerCancelEvent>(e => { if (_feeling) e.StopImmediatePropagation(); }, TrickleDown.TrickleDown);
                }
                float scale = Screen.width / root.panel.visualTree.layout.width;
                foreach (VisualElement e in root.Query<VisualElement>().ToList())
                {
                    if (!Pressed(e) || !Shown(e) || !e.enabledInHierarchy || Faint(e) || scope != null && !Under(e, scope)) continue;
                    // (in a list only what is in sight)
                    ScrollView list = e.GetFirstAncestorOfType<ScrollView>();
                    Rect r = e.worldBound;
                    if (list != null && !list.contentViewport.worldBound.Contains(r.center)) continue;
                    asked.Add((e, new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale)));
                }
            }
            Expect(asked.Count > 0, "no button is shown");
            var wrong = new List<string>();
            foreach ((VisualElement e, Rect at) in asked)
            {
                yield return Press(at.center);
                if (_felt != e && !(_felt != null && e.Contains(_felt))) wrong.Add(Say(e) + " got nothing: " + Say(_felt) + " has the finger");
                if (Mathf.Min(at.width, at.height) < TouchLayout.Least - 0.6f) wrong.Add(Say(e) + " is " + at.width.ToString("0") + " by " + at.height.ToString("0"));
                if (at.xMin < phone.Safe.Left - 0.6f || at.xMax > phone.Wide - phone.Safe.Right + 0.6f || at.yMin < phone.Safe.Top - 0.6f || at.yMax > phone.High - phone.Safe.Bottom + 0.6f)
                    wrong.Add(Say(e) + " stands outside the safe area: " + at);
            }
            for (int i = 0; i < asked.Count; i++)
                for (int k = i + 1; k < asked.Count; k++)
                {
                    Rect a = asked[i].At, b = asked[k].At;
                    float wide = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), high = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    // (round ones may share a corner of their boxes)
                    bool round = asked[i].E.name.StartsWith("touch-", StringComparison.Ordinal) && asked[k].E.name.StartsWith("touch-", StringComparison.Ordinal);
                    if (wide > 1f && high > 1f && !(round && Vector2.Distance(a.center, b.center) >= (a.width + b.width) / 2f - 2f)) wrong.Add(Say(asked[i].E) + " and " + Say(asked[k].E) + " overlap by " + wide.ToString("0") + " by " + high.ToString("0"));
                }
            int free = 0;
            if (played && scope == null)
            {
                // (the ground between the buttons: the stick's middle, and a net of points)
                var points = new List<Vector2> { };
                VisualElement stick = panels.Select(p => p.rootVisualElement.Q("touch-stick")).FirstOrDefault(s => s != null);
                if (stick != null) points.Add(stick.worldBound.center);
                for (int x = 1; x < 8; x++)
                    for (int y = 1; y < 8; y++) points.Add(new Vector2(phone.Wide * x / 8f, phone.High * y / 8f));
                foreach (Vector2 p in points)
                {
                    if (asked.Any(a => a.At.Contains(p)) || Hud.LogOpen && OnLog(panels, p)) continue;
                    yield return Press(p);
                    free++;
                    if (_felt == null || _felt.name != "touch-surface") wrong.Add("the ground at " + p + " is " + Say(_felt) + "'s");
                }
            }
            // (the bar at the top has its two names: turned from its side to upright it was a sliver)
            VisualElement bar = panels.Select(p => p.rootVisualElement.Q(className: "strength")).FirstOrDefault(b => b != null && Shown(b));
            if (bar != null && scope == null && bar.worldBound.width < 0.27f * bar.panel.visualTree.layout.width) wrong.Add("the bar at the top is only " + bar.worldBound.width.ToString("0") + " wide");
            Note(asked.Count + " buttons, " + free + " places between them: " + string.Join(", ", asked.Select(a => Say(a.E))));
            Expect(wrong.Count == 0, wrong.Count + " wrong: " + string.Join("; ", wrong));
        }

        // The wheel is one ground of its own, with buttons only for the shapes and the last charge: its sectors and the ground beside it are asked for too.
        private IEnumerator Wheel(Glass phone)
        {
            Expect(Hud.WheelOpen, "the wheel closed again");
            VisualElement field = UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Select(d => d.rootVisualElement?.Q("wheel-field")).FirstOrDefault(f => f != null && Shown(f));
            Expect(field != null, "the wheel is open and not drawn");
            float scale = Screen.width / field.panel.visualTree.layout.width;
            var wrong = new List<string>();
            int sectors = 0;
            foreach (VisualElement sector in field.Query<VisualElement>(className: "sector").ToList())
            {
                sectors++;
                if (!Hud.WheelOpen) { wrong.Add("the wheel closed by itself before sector " + sectors); Hud.WheelStart(); yield return new WaitForSecondsRealtime(0.3f); }
                Rect r = sector.worldBound;
                yield return Press(r.center * scale);
                if (_felt == null || !field.Contains(_felt) && _felt != field) wrong.Add("a sector at " + r.center * scale + " is " + Say(_felt) + "'s");
                if (r.xMin * scale < phone.Safe.Left || r.xMax * scale > phone.Wide - phone.Safe.Right || r.yMin * scale < phone.Safe.Top) wrong.Add("a sector outside the safe area: " + r);
            }
            Expect(sectors > 0, "the wheel has no sectors");
            yield return Press(new Vector2(phone.Wide * 0.5f, phone.Safe.Top + 30f));
            if (_felt != field) wrong.Add("the ground over the wheel is " + Say(_felt) + "'s");
            Note(sectors + " sectors");
            if (field.Query<Button>().ToList().Any(b => Shown(b) && !Faint(b))) yield return Fingers(phone, false, "wheel-field");
            Expect(wrong.Count == 0, wrong.Count + " wrong: " + string.Join("; ", wrong));
        }

        // Not swallowed from here on: the finger is a player's, and the simulation says what stands. Each its own step, so that one red hides no other.
        private static string Standing() => CSharpSim.Data.Battle.Standing + ", order " + CSharpSim.Data.Battle.OrderSerial.ToString("0", CultureInfo.InvariantCulture) + ", wheel " + (Hud.WheelOpen ? "open" : "closed");

        private static VisualElement Seen(string name) =>
            UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Select(d => d.rootVisualElement?.Q(name)).FirstOrDefault(f => f != null && Shown(f));

        private static VisualElement SectorOf(string order) => Seen("wheel-field")?.Query<VisualElement>(className: "sector").ToList().FirstOrDefault(s => s.Q<HudIcon>()?.Icon == order);

        private IEnumerator WheelByFinger()
        {
            Hud.WheelCancel();
            yield return new WaitForSecondsRealtime(0.4f);
            VisualElement drum = Seen("hud-orders");
            Expect(drum != null, "no Orders button");
            yield return Lifted(Middle(drum));
            yield return Until(() => Hud.WheelOpen && Seen("wheel-field") != null, 3, "the wheel, by a finger on Orders");
            yield return new WaitForSecondsRealtime(0.4f);
        }

        private IEnumerator OrderTapped(string order)
        {
            yield return WheelByFinger();
            string was = Standing();
            double serial = CSharpSim.Data.Battle.OrderSerial;
            yield return Lifted(Middle(SectorOf(order)));
            string now = Standing();
            yield return Until(() => CSharpSim.Data.Battle.OrderSerial > serial && CSharpSim.Data.Battle.Standing == order, 4, order + ", tapped (before: " + was + "; just after: " + now + ")");
            Expect(!Hud.WheelOpen, "the wheel is still open");
            Note("before: " + was + "; then: " + Standing());
        }

        private IEnumerator OrderSlid(string order)
        {
            yield return WheelByFinger();
            Vector2 to = Middle(SectorOf(order));
            Hud.WheelCancel();
            yield return new WaitForSecondsRealtime(0.4f);
            string was = Standing();
            double serial = CSharpSim.Data.Battle.OrderSerial;
            yield return Slid(Middle(Seen("hud-orders")), to, TouchPhase.Ended);
            string now = Standing();
            yield return Until(() => CSharpSim.Data.Battle.OrderSerial > serial && CSharpSim.Data.Battle.Standing == order, 4, order + ", slid to (before: " + was + "; just after: " + now + ")");
            Expect(!Hud.WheelOpen, "the wheel is still open");
            Note("before: " + was + "; then: " + Standing());
        }

        private IEnumerator OrdersCalledOff()
        {
            yield return WheelByFinger();
            string stands = CSharpSim.Data.Battle.Standing;
            double serial = CSharpSim.Data.Battle.OrderSerial;
            var wrong = new List<string>();
            var at = new List<(string Order, Vector2 At)>();
            foreach (VisualElement face in Seen("wheel-field").Query<VisualElement>(className: "sector").ToList())
                if (face.Q<HudIcon>()?.Icon is string icon && face.resolvedStyle.opacity >= 0.9f) at.Add((icon, Middle(face)));   // (only what is offered now)
            Expect(at.Count > 0, "the wheel offers no order");
            foreach ((string order, Vector2 place) in at)
            {
                yield return Slid(place, place, TouchPhase.Canceled);
                string aimed = Hud.WheelAt;
                yield return new WaitForSecondsRealtime(0.3f);
                Note(order + " called off: aimed at " + (aimed ?? "nothing") + "; " + Standing());
                if (aimed != order) wrong.Add("a finger on " + order + " aims at " + (aimed ?? "nothing"));
                if (CSharpSim.Data.Battle.OrderSerial != serial || CSharpSim.Data.Battle.Standing != stands) { wrong.Add(order + " called off was given: " + Standing()); serial = CSharpSim.Data.Battle.OrderSerial; stands = CSharpSim.Data.Battle.Standing; }
                if (!Hud.WheelOpen) { wrong.Add("the wheel closed after " + order); yield return WheelByFinger(); }
            }
            Hud.WheelCancel();
            Expect(wrong.Count == 0, wrong.Count + " wrong: " + string.Join("; ", wrong));
        }

        // A finger down at one place, moved to another, and lifted or called off there.
        private IEnumerator Slid(Vector2 from, Vector2 to, TouchPhase end)
        {
            Vector2 On(Vector2 p) => new Vector2(p.x, Screen.height - p.y);
            int id = _finger++;
            InputSystem.QueueStateEvent(_glass, new TouchState { touchId = id, phase = TouchPhase.Began, position = On(from), pressure = 1 });
            yield return new WaitForSecondsRealtime(0.1f);
            if (from != to)
                for (int i = 1; i <= 10; i++)
                {
                    InputSystem.QueueStateEvent(_glass, new TouchState { touchId = id, phase = TouchPhase.Moved, position = On(Vector2.Lerp(from, to, i / 10f)), pressure = 1 });
                    yield return new WaitForSecondsRealtime(0.03f);
                }
            InputSystem.QueueStateEvent(_glass, new TouchState { touchId = id, phase = end, position = On(to) });
            yield return null;
            yield return null;
        }

        private static Vector2 Middle(VisualElement e) => e.worldBound.center * (Screen.width / e.panel.visualTree.layout.width);

        private IEnumerator Lifted(Vector2 at)
        {
            var on = new Vector2(at.x, Screen.height - at.y);
            int id = _finger++;
            InputSystem.QueueStateEvent(_glass, new TouchState { touchId = id, phase = TouchPhase.Began, position = on, pressure = 1 });
            yield return new WaitForSecondsRealtime(0.12f);
            InputSystem.QueueStateEvent(_glass, new TouchState { touchId = id, phase = TouchPhase.Ended, position = on });
            yield return null;
            yield return null;
        }

        private static bool OnLog(List<UIDocument> panels, Vector2 p) => panels.Any(d => d.rootVisualElement.Q(className: "log-panel") is VisualElement log && Shown(log) && log.worldBound.Contains(p));

        // A finger down at a place of the screen (px, from the top left), and off again: cancelled, so that a press seen by nobody here does nothing either.
        private IEnumerator Press(Vector2 at)
        {
            _felt = null;
            _feeling = true;
            var on = new Vector2(at.x, Screen.height - at.y);
            int id = _finger++;
            InputSystem.QueueStateEvent(_glass, new TouchState { touchId = id, phase = TouchPhase.Began, position = on, pressure = 1 });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_glass, new TouchState { touchId = id, phase = TouchPhase.Canceled, position = on });
            yield return null;
            yield return null;
            _feeling = false;
        }

        private static bool Faint(VisualElement e)
        {
            for (; e != null; e = e.hierarchy.parent) if (e.resolvedStyle.opacity < 0.05f) return true;
            return false;
        }

        private static bool Under(VisualElement e, string scope)
        {
            for (; e != null; e = e.hierarchy.parent) if (e.name == scope) return true;
            return false;
        }

        private static string Say(VisualElement e) => e == null ? "nobody" : !string.IsNullOrEmpty(e.name) ? e.name : e.parent != null ? "a part of " + Say(e.parent) : e.GetType().Name;
#else
        private IEnumerator WalkUiTouch(string key) { yield break; }
#endif
    }
}
