using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Player.Tutorial;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// The gamepad on every screen: one layer over all of them. Each frame it takes the panel on top (the pop-up, else the screen; in a fight the pause, the end, the tutorial's
    /// card), finds what can be pressed on it by itself, and moves a gold frame among them by where they lie (<see cref="PadField"/>). A presses, B goes back, the shoulders go
    /// through the tabs, X, Y and Menu do what the screen marked for them (<see cref="PadMarks"/>), the triggers turn a page, the right stick scrolls or turns; a line at the foot
    /// says so with the buttons' pictures. Drop-downs and text are given panels of their own (PadSheets). With the hand on the keys or the mouse none of it is seen.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public sealed partial class PadScreens : MonoBehaviour
    {
        public static PadScreens Running { get; private set; }

        private static readonly Color Gold = new Color(0.847f, 0.698f, 0.369f), Ink = new Color(0.925f, 0.898f, 0.827f), Pit = new Color(0.047f, 0.043f, 0.035f);
        private const float FootHeight = 40f, ScrollSpeed = 1300f, TurnSpeed = 130f, Margin = 34f;

        private readonly PadMemory _memory = new PadMemory();
        private readonly PadSteps _steps = new PadSteps();
        private readonly List<VisualElement> _stops = new List<VisualElement>();
        private readonly List<PadBox> _boxes = new List<PadBox>();
        private readonly List<int> _from = new List<int>();

        private VisualElement _scope, _focus, _host, _frame, _foot;
        private string _scopeKey, _focusKey, _footSaid;
        private PadBox _focusBox;
        private IPadField _field;
        private float _pushed, _turnHeld;
        private bool _slid;
        private int _missed;

        /// <summary>The frame a button was last pressed by the pad: the press is the panel's, and no blow in the fight it opens on.</summary>
        public static int PressedAt { get; set; } = -10;
        private MenuRouter _router;

        /// <summary>What the choice stands on (the proof reads it).</summary>
        public VisualElement Focus => _focus;
        /// <summary>The panel the pad is in, by its name.</summary>
        public string ScopeName => _scopeKey;
        /// <summary>An element of the panel the pad is in, by its name (the proof's way to one); null where it is not there.</summary>
        public VisualElement Panel(string name) => _scope?.Q(name);
        /// <summary>The pad is in a field of its own (the battle's floor).</summary>
        public bool InField => _field != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            if (Running != null || Application.isMobilePlatform) return;
            var made = new GameObject("Gamepad on the screens");
            DontDestroyOnLoad(made);
            made.AddComponent<PadScreens>();
        }

        private void Awake()
        {
            Running = this;
            PadDevice.Changed += Again;
        }

        private void OnDestroy()
        {
            PadDevice.Changed -= Again;
            PadDevice.Still();
            if (Running == this) Running = null;
        }

        private void OnApplicationQuit() => PadDevice.Still();

        private void Again()
        {
            _footSaid = null;
            // (a mouse's arrow over a screen worked by the pad is in the way; back the moment it is moved)
            UnityEngine.Cursor.visible = !PadDevice.Using;
        }

        // ---- each frame ------------------------------------------------------------------------------------------------------------------------

        private void Update()
        {
            FrameBytes.Mark("between the parts");
            Work();
            FrameBytes.Mark("pad screens");
        }

        private void Work()
        {
            PadDevice.Poll();
            VisualElement scope = Scope();
            Keys(scope);
            if (_router != null) _router.KeepFoot(PadDevice.Using && _sheet == null ? FootHeight : 0f);
            if (scope == null || scope.panel == null || !PadDevice.Using && !_byKeys)
            {
                Leave();
                return;
            }
            if (scope != _scope) Enter(scope);
            // (Unity's own pad moves would fight these: nothing here has the focus)
            if (_scope.panel.focusController?.focusedElement is Focusable held) held.Blur();
            if (KeySettingsRows.Waiting) { Hide(); return; }
            Collect();
            Refind();
            if (_field != null) InsideField(); else OnScreen();
            Dress();
        }

        // ---- the keyboard ------------------------------------------------------------------------------------------------------------------------

        private readonly PadReader _keys = new PadReader();
        private int _spent = ~0;
        private bool _byKeys, _wasModal;
        private Vector2 _mouse;

        // What the screens are worked by now: the pad, or the arrows read as one.
        private PadReader Hand => _byKeys ? _keys : PadDevice.Reader;

        // The arrows, Enter, Escape, Tab and the page keys as a pad's: the frame shows from the first arrow and goes when the mouse is moved. In a line of text they are the text's.
        private void Keys(VisualElement scope)
        {
            // (a key counts from its press: one still held from what it did before, a loading left by Escape or a line of text, does nothing here till it is let go)
            PadInput now = PadDevice.KeysHeld();
            _spent &= now.Buttons;
            int down = now.Buttons;
            now.Buttons &= ~_spent;
            bool writes = scope != null && scope.panel != null && scope.panel.focusController?.focusedElement is VisualElement held && (held is TextField || held.GetFirstAncestorOfType<TextField>() != null);
            bool modal = scope != null && scope.ClassListContains(PadMarks.Modal);
            if (scope == null || PadDevice.Using || writes || KeySettingsRows.Waiting)
            {
                _byKeys = _byKeys && !PadDevice.Using && scope != null;
                _keys.Clear();
                _spent = down;
                _wasModal = modal;
                return;
            }
            // (in a fight Escape is the pause's own: BattleHud)
            if (LiveGameFlow.Running != null && _sheet == null) { _spent |= now.Buttons & 1 << (int)PadKey.B; now.Buttons &= ~(1 << (int)PadKey.B); }
            _keys.Step(now, Time.unscaledTimeAsDouble);
            if (_byKeys && PadDevice.MouseStirred(ref _mouse)) _byKeys = false;
            bool arrow = _keys.Pressed(PadKey.Up) || _keys.Pressed(PadKey.Down) || _keys.Pressed(PadKey.Left) || _keys.Pressed(PadKey.Right);
            if (!_byKeys && arrow) { _byKeys = true; PadDevice.MouseStirred(ref _mouse); }
            // (Escape goes back with the mouse in hand too; a pop-up closes itself by it, and what is under it is not to go as well)
            else if (!_byKeys && _keys.Pressed(PadKey.B) && (!modal && !_wasModal || modal && _wasModal && scope.name is "refusal" or "side-pick")) PressBack(scope);
            _wasModal = modal;
        }

        private void PressBack(VisualElement scope)
        {
            VisualElement back = Within(scope, PadMarks.Back);
            if (back != null) Press(back);
        }

        private void Leave()
        {
            if (_scope == null) return;
            LeaveField();
            Hide();
            _scope = _focus = null;
            _scopeKey = null;
        }

        private void Hide()
        {
            if (_frame != null) _frame.style.display = DisplayStyle.None;
            if (_foot != null) _foot.style.display = DisplayStyle.None;
            _footSaid = null;
        }

        /// <summary>The panel the pad is in now; null: none (a fight being played, a screen loading).</summary>
        private VisualElement Scope()
        {
            if (_sheet != null && _sheet.panel != null) return _sheet;
            _sheet = null;
            if (LiveGameFlow.Running != null)
            {
                _router = null;
                VisualElement card = TutorialOverlay.Running != null ? TutorialOverlay.Running.PadPanel : null;
                VisualElement panel = BattleHud.Running != null ? BattleHud.Running.PadPanel : null;
                return panel != null && panel.name == "pause" ? panel : card ?? panel;
            }
            if (_router == null) _router = FindAnyObjectByType<MenuRouter>();
            VisualElement whole = _router != null ? _router.Panel : null;
            if (whole == null || whole.panel == null || _router.Top == null) return null;
            return TopModal(whole) ?? _router.Top;
        }

        // The pop-up on top: the last drawn of those up.
        private static VisualElement TopModal(VisualElement root)
        {
            for (int i = root.hierarchy.childCount - 1; i >= 0; i--)
            {
                VisualElement child = root.hierarchy[i];
                // (no pop-up is inside a button or a list: a roster's ten thousand elements are not gone through each frame)
                if (child is Button || child is ScrollView || child.resolvedStyle.display == DisplayStyle.None) continue;
                VisualElement deeper = TopModal(child);
                if (deeper != null) return deeper;
                if (child.ClassListContains(PadMarks.Modal)) return child;
            }
            return null;
        }

        private void Enter(VisualElement scope)
        {
            LeaveField();
            _scope = scope;
            _scopeKey = NameOf(scope);
            _focus = null;
            _focusKey = _memory.Of(_scopeKey);
            _focusBox = default;
            _steps.Swallow();
            _footSaid = null;
            VisualElement host = scope;
            while (host.hierarchy.parent != null && host.hierarchy.parent != scope.panel.visualTree) host = host.hierarchy.parent;
            if (host != _host || _frame == null || _frame.panel == null) Host(host);
            _frame.BringToFront();
            _foot.BringToFront();
        }

        // The frame and the foot's line, over everything of the panel the scope is in.
        private void Host(VisualElement host)
        {
            _frame?.RemoveFromHierarchy();
            _foot?.RemoveFromHierarchy();
            _host = host;
            _frame = new VisualElement { name = "pad-frame", pickingMode = PickingMode.Ignore };
            _frame.style.position = Position.Absolute;
            Border(_frame, 2.5f, Gold, 5f);
            _foot = new VisualElement { name = "pad-foot", pickingMode = PickingMode.Ignore };
            _foot.style.position = Position.Absolute;
            _foot.style.left = _foot.style.right = _foot.style.bottom = 0;
            _foot.style.height = FootHeight;
            _foot.style.flexDirection = FlexDirection.Row;
            _foot.style.alignItems = Align.Center;
            _foot.style.justifyContent = Justify.FlexEnd;
            _foot.style.paddingLeft = _foot.style.paddingRight = 22;
            _foot.style.backgroundColor = new Color(Pit.r, Pit.g, Pit.b, 0.94f);
            _foot.style.borderTopWidth = 1;
            _foot.style.borderTopColor = new Color(Gold.r, Gold.g, Gold.b, 0.35f);
            host.Add(_frame);
            host.Add(_foot);
            if (host.ClassListContains("pad-heard")) return;
            host.AddToClassList("pad-heard");
            // (the panel's own pad moves, which put the focus on the first thing it finds)
            host.RegisterCallback<NavigationMoveEvent>(e =>
            {
                if (!PadDevice.Using && !_byKeys) return;
                e.StopImmediatePropagation();
                host.focusController?.IgnoreEvent(e);
            }, TrickleDown.TrickleDown);
            // (and its own press of A or Enter, sent after this layer's to whatever has the focus by then: a pop-up opened by A had its cross in focus, and was closed by the same A)
            host.RegisterCallback<NavigationSubmitEvent>(e =>
            {
                if (e == _own || !PadDevice.Using && !_byKeys || e.target is TextField) return;
                e.StopImmediatePropagation();
                host.focusController?.IgnoreEvent(e);
            }, TrickleDown.TrickleDown);
        }

        // ---- what can be chosen ------------------------------------------------------------------------------------------------------------------

        private static bool IsStop(VisualElement e) =>
            e is Button || e is Toggle || e is Slider || e is SliderInt || e is DropdownField || e is TextField || e is IPadField || e.ClassListContains(PadMarks.Stop);

        private void Collect()
        {
            _stops.Clear();
            _boxes.Clear();
            Gather(_scope);
        }

        private void Gather(VisualElement e)
        {
            if (e == _frame || e == _foot || !e.enabledSelf || e is Scroller || e.ClassListContains(PadMarks.Skip)) return;
            IResolvedStyle drawn = e.resolvedStyle;
            if (drawn.display == DisplayStyle.None || drawn.visibility == Visibility.Hidden) return;
            if (IsStop(e))
            {
                Rect r = e.worldBound;
                if (r.width > 2f && r.height > 2f)
                {
                    _stops.Add(e);
                    _boxes.Add(new PadBox(r.x, r.y, r.width, r.height));
                }
                if (!(e is IPadField)) return;
            }
            // (a pop-up inside the screen is its own scope when it is up)
            for (int i = 0; i < e.hierarchy.childCount; i++) Gather(e.hierarchy[i]);
        }

        // The thing's name on its screen: its own, under the nearest thing named above it; a nameless one its number there.
        private string KeyOf(VisualElement e)
        {
            string above = "";
            for (VisualElement p = e.hierarchy.parent; p != null && p != _scope; p = p.hierarchy.parent)
                if (!string.IsNullOrEmpty(p.name) && !p.name.StartsWith("unity-", StringComparison.Ordinal)) { above = p.name; break; }
            if (!string.IsNullOrEmpty(e.name)) return above + "/" + e.name;
            int n = 0;
            foreach (VisualElement other in _stops)
            {
                if (other == e) break;
                if (string.IsNullOrEmpty(other.name)) n++;
            }
            return above + "#" + n;
        }

        private static string NameOf(VisualElement scope)
        {
            if (!string.IsNullOrEmpty(scope.name)) return scope.name;
            foreach (VisualElement child in scope.Children()) if (!string.IsNullOrEmpty(child.name)) return child.name;
            return scope.GetType().Name;
        }

        // The choice found again: the same thing; one of its name (the screen was drawn anew); the nearest to where it stood; the screen's first.
        private void Refind()
        {
            if (_stops.Count == 0) { _focus = null; return; }
            int at = _focus != null ? _stops.IndexOf(_focus) : -1;
            if (at < 0 && _focusKey != null) at = _stops.FindIndex(s => KeyOf(s) == _focusKey);
            // (a screen drawn anew has no layout for a frame or two: the thing is waited for before another is taken for it)
            if (at < 0 && _focusKey != null && _missed++ < 5) { _focus = null; return; }
            _missed = 0;
            if (at < 0 && _focusBox.Width > 0) at = PadField.Nearest(_boxes, _focusBox.MidX, _focusBox.MidY);
            if (at < 0) at = _stops.FindIndex(s => s.ClassListContains(PadMarks.First));
            if (at < 0) at = _stops.FindIndex(s => s.ClassListContains("primary"));
            if (at < 0) at = _stops.FindIndex(s => !s.ClassListContains(PadMarks.Back));
            if (at < 0) at = 0;
            if (_stops[at] != _focus) Set(at);
            _focusBox = _boxes[at];
        }

        private void Set(int at, bool show = true)
        {
            Settle();
            _focus = _stops[at];
            _focusBox = _boxes[at];
            _focusKey = KeyOf(_focus);
            _memory.Keep(_scopeKey, _focusKey);
            if (show) Reveal(_focus);
            _footSaid = null;
        }

        // ---- scrolling ---------------------------------------------------------------------------------------------------------------------------

        // Every list the thing is in turned so that it is seen, with a little of what comes after it.
        private static void Reveal(VisualElement e)
        {
            for (VisualElement p = e.hierarchy.parent; p != null; p = p.hierarchy.parent)
            {
                if (!(p is ScrollView view)) continue;
                Rect window = view.contentViewport.worldBound, thing = e.worldBound;
                if (window.width < 2f || window.height < 2f) continue;
                Vector2 by = Vector2.zero;
                if (view.mode != ScrollViewMode.Horizontal) by.y = Need(thing.yMin, thing.yMax, window.yMin, window.yMax);
                if (view.mode != ScrollViewMode.Vertical) by.x = Need(thing.xMin, thing.xMax, window.xMin, window.xMax);
                if (by != Vector2.zero) view.scrollOffset += by;
            }
        }

        private static float Need(float a, float b, float from, float to)
        {
            float room = Mathf.Min(Margin, Mathf.Max(0f, (to - from - (b - a)) / 2f));
            if (a - room < from) return a - room - from;
            if (b + room > to) return Mathf.Min(b + room - to, a - from);
            return 0f;
        }

        private ScrollView Vertical()
        {
            for (VisualElement p = _focus; p != null; p = p.hierarchy.parent)
            {
                if (p is ScrollView view && Turns(view)) return view;
                if (p == _scope) break;
            }
            ScrollView found = null;
            _scope.Query<ScrollView>().ForEach(v => { if (found == null && Turns(v)) found = v; });
            return found;
        }

        private static bool Turns(ScrollView view) =>
            view.mode != ScrollViewMode.Horizontal && view.resolvedStyle.display != DisplayStyle.None && view.contentContainer.layout.height > view.contentViewport.layout.height + 2f;

        // Whether a list holding the thing, but not where the choice comes from, hides it: what is out of sight in another list is not beside this.
        private static bool HiddenFrom(VisualElement thing, VisualElement from)
        {
            for (VisualElement p = thing.hierarchy.parent; p != null; p = p.hierarchy.parent)
                if (p is ScrollView view && (from == null || !view.Contains(from)) && !view.contentViewport.worldBound.Overlaps(thing.worldBound)) return true;
            return false;
        }

        // ---- the buttons on a screen -------------------------------------------------------------------------------------------------------------

        private void OnScreen()
        {
            PadReader pad = Hand;
            double now = Time.unscaledTimeAsDouble;
            if (_focus != null && _steps.Step(pad.Now, now)) Move(_steps.Way);
            if (_steps.Way == PadWay.None) Settle();
            Sticks(pad);
            if (pad.Pressed(PadKey.A)) { if (_focus != null) Press(_focus); return; }
            if (pad.Pressed(PadKey.B)) { VisualElement back = Marked(PadMarks.Back); if (back != null) Press(back); else if (_sheet != null) CloseSheet(); return; }
            if (pad.Pressed(PadKey.X)) { Press(Marked(PadMarks.X)); return; }
            if (pad.Pressed(PadKey.Y)) { Press(Marked(PadMarks.Y)); return; }
            // (in a fight Menu is the pause's own: BattleHud)
            if (pad.Pressed(PadKey.Menu) && (LiveGameFlow.Running == null || _sheet != null)) { Press(Marked(PadMarks.Start)); return; }
            if (pad.Pressed(PadKey.LB)) { Tab(-1); return; }
            if (pad.Pressed(PadKey.RB)) { Tab(1); return; }
            if (pad.Pressed(PadKey.LT)) Page(-1);
            if (pad.Pressed(PadKey.RT)) Page(1);
        }

        private void Move(PadWay way)
        {
            bool across = way == PadWay.Left || way == PadWay.Right;
            int sign = way == PadWay.Left || way == PadWay.Up ? -1 : 1;
            if (across && Slide(sign)) return;
            Action<int> sides = across ? PadMarks.SidesOf(_focus) : null;
            if (sides != null) { sides(sign); return; }
            // (scrolled away by the right stick, the choice first comes back to what is seen)
            if (HiddenFrom(_focus, null) && _steps.Stride == 1)
            {
                Rect seen = Vertical()?.contentViewport.worldBound ?? _scope.worldBound;
                int near = Seen(i => PadField.Nearest(_near, seen.center.x, way == PadWay.Up ? seen.yMax : seen.yMin));
                if (near >= 0) { Set(near); return; }
            }
            int self = _stops.IndexOf(_focus);
            int to = Toward(self, way);
            if (to >= 0) { Set(to); return; }
            // (nothing more that way: the page's own top or foot, where its words may go on)
            ScrollView page = across ? null : Vertical();
            if (page != null) page.scrollOffset = new Vector2(page.scrollOffset.x, way == PadWay.Up ? 0f : page.contentContainer.layout.height);
        }

        // Where the choice (at `at`) goes that way. Along a row the next of the same row comes before one off to the side, however far it is: Back and Next stand at a screen's two ends, and a
        // short row of buttons above them lay nearer.
        private int Toward(int at, PadWay way)
        {
            PadBox from = _boxes[at];
            int to = Seen(self => PadField.Next(_near, from, way, self));
            if (way != PadWay.Left && way != PadWay.Right || to >= 0 && Beside(from, _boxes[to])) return to;
            int best = to;
            float least = float.MaxValue;
            for (int i = 0; i < _stops.Count; i++)
            {
                if (i == at || _stops[i].hierarchy.parent != _stops[at].hierarchy.parent || !Beside(from, _boxes[i])) continue;
                float far = way == PadWay.Right ? _boxes[i].X - from.Right : from.X - _boxes[i].Right;
                if (far < 0f || far >= least) continue;
                least = far;
                best = i;
            }
            return best;
        }

        private static bool Beside(PadBox a, PadBox b) => a.Y < b.Bottom && b.Y < a.Bottom;

        private readonly List<PadBox> _near = new List<PadBox>();

        // Asks among what is in sight, or in the same list as the choice; the answer's index among all.
        private int Seen(Func<int, int> ask)
        {
            _near.Clear();
            _from.Clear();
            int self = -1;
            for (int i = 0; i < _stops.Count; i++)
            {
                if (_stops[i] == _focus) self = _near.Count;
                else if (HiddenFrom(_stops[i], _focus)) continue;
                _near.Add(_boxes[i]);
                _from.Add(i);
            }
            int at = ask(self);
            return at >= 0 ? _from[at] : -1;
        }

        /// <summary>What on this screen no press of the cross leads to, by name (the proof's question), and how many things there are.</summary>
        public List<string> Unreached(out int all)
        {
            all = _stops.Count;
            var cut = new List<string>();
            VisualElement kept = _focus;
            int start = _stops.IndexOf(_focus);
            if (start < 0) return cut;
            var seen = new HashSet<int> { start };
            var next = new Queue<int>(seen);
            while (next.Count > 0)
            {
                int at = next.Dequeue();
                _focus = _stops[at];
                foreach (PadWay way in new[] { PadWay.Up, PadWay.Down, PadWay.Left, PadWay.Right })
                {
                    int to = Toward(at, way);
                    if (to >= 0 && seen.Add(to)) next.Enqueue(to);
                }
            }
            _focus = kept;
            // (what a hidden row of another list holds is reached by going into the list: counted by the list's first)
            for (int i = 0; i < all; i++) if (!seen.Contains(i) && !HiddenFrom(_stops[i], null)) cut.Add(KeyOf(_stops[i]));
            return cut;
        }

        // A slider moved by its own least step, more the longer it is held.
        private bool Slide(int sign)
        {
            if (_focus is Slider s)
            {
                if (!_slid && (sign < 0 ? s.value <= s.lowValue : s.value >= s.highValue)) return false;   // (at its end already: the choice goes on that way)
                s.value = Mathf.Clamp(s.value + sign * _steps.Stride * (s.highValue - s.lowValue) / 100f, s.lowValue, s.highValue);
                return _slid = true;
            }
            if (_focus is SliderInt n)
            {
                if (!_slid && (sign < 0 ? n.value <= n.lowValue : n.value >= n.highValue)) return false;
                n.value = Mathf.Clamp(n.value + sign * _steps.Stride * Mathf.Max(1, Mathf.RoundToInt((n.highValue - n.lowValue) / 100f)), n.lowValue, n.highValue);
                return _slid = true;
            }
            return false;
        }

        // The slider let go: told, where its screen waits for it.
        private void Settle()
        {
            if (!_slid) return;
            _slid = false;
            PadMarks.SettledOf(_focus)?.Invoke();
        }

        // The press this layer itself is sending now.
        private NavigationSubmitEvent _own;

        private void Press(VisualElement e)
        {
            if (e == null || e.panel == null) return;
            PressedAt = Time.frameCount;
            if (e is Toggle toggle) { toggle.value = !toggle.value; return; }
            if (e is DropdownField list) { OpenList(list); return; }
            if (e is TextField line) { OpenBoard(line); return; }
            if (e is IPadField field) { EnterField(field); return; }
            if (!(e is Button)) return;
            using (NavigationSubmitEvent press = NavigationSubmitEvent.GetPooled())
            {
                press.target = e;
                _own = press;
                e.SendEvent(press);
                _own = null;
            }
        }

        /// <summary>The element of a mark nearest the choice, going out from it through what holds it; else the first on the screen.</summary>
        private VisualElement Marked(string mark)
        {
            if (_scope == null) return null;
            for (VisualElement p = _focus; p != null; p = p.hierarchy.parent)
            {
                VisualElement found = Within(p, mark);
                if (found != null) return found;
                if (p == _scope) break;
            }
            return _focus == null ? Within(_scope, mark) : null;
        }

        private static VisualElement Within(VisualElement e, string mark)
        {
            if (!e.enabledSelf || e.resolvedStyle.display == DisplayStyle.None) return null;
            if (e.ClassListContains(mark)) return e;
            for (int i = 0; i < e.hierarchy.childCount; i++)
            {
                VisualElement found = Within(e.hierarchy[i], mark);
                if (found != null) return found;
            }
            return null;
        }

        private static readonly string[] OnClasses = { PadMarks.On, "on", "tab-on" };

        private void Tab(int step)
        {
            VisualElement row = Marked(PadMarks.Tabs);
            if (row == null) return;
            List<Button> tabs = row.Query<Button>().Where(b => b.enabledInHierarchy && b.resolvedStyle.display != DisplayStyle.None).ToList();
            if (tabs.Count < 2) return;
            int at = tabs.FindIndex(b => Array.Exists(OnClasses, b.ClassListContains));
            Button next = tabs[((at < 0 ? 0 : at + step) % tabs.Count + tabs.Count) % tabs.Count];
            Reveal(next);
            Press(next);
        }

        private void Page(int way)
        {
            ScrollView view = Vertical();
            if (view == null) return;
            float height = view.contentViewport.layout.height, most = view.contentContainer.layout.height - height;
            float to = Mathf.Clamp(view.scrollOffset.y + way * height * 0.85f, 0f, most), by = to - view.scrollOffset.y;
            view.scrollOffset = new Vector2(view.scrollOffset.x, to);
            if (Mathf.Abs(by) < 1f || _focus == null || !view.Contains(_focus)) return;
            // (the choice goes along: the thing that will stand where it stands)
            int at = PadField.Nearest(_boxes, _focusBox.MidX, _focusBox.MidY + by);
            if (at >= 0) Set(at, false);
        }

        private void Sticks(PadReader pad)
        {
            (float x, float y, float _) = PadStick.Shape(pad.Now.RightX, pad.Now.RightY, Mathf.Max(0.2f, PadDevice.Dead));
            float dt = Time.unscaledDeltaTime;
            if (Mathf.Abs(y) > Mathf.Abs(x))
            {
                ScrollView view = Vertical();
                if (view != null) view.scrollOffset = new Vector2(view.scrollOffset.x, Mathf.Clamp(view.scrollOffset.y - y * ScrollSpeed * dt, 0f, view.contentContainer.layout.height - view.contentViewport.layout.height));
                return;
            }
            if (Mathf.Abs(x) < 0.05f) { _turnHeld = 0f; return; }
            Action<float> turn = PadMarks.TurnOf(Marked("pad-turns"));
            if (turn != null) { turn(x * TurnSpeed * dt); return; }
            // (a carousel turns a card at a time)
            Action<int> sides = PadMarks.SidesOf(Marked(PadMarks.Stop));
            if (sides == null) return;
            _turnHeld -= dt;
            if (_turnHeld > 0f) return;
            _turnHeld = 0.28f;
            sides(x > 0 ? 1 : -1);
        }

        // ---- a field with a cursor of its own ----------------------------------------------------------------------------------------------------

        private void EnterField(IPadField field)
        {
            _field = field;
            _pushed = 0f;
            field.PadEnter(true);
            _footSaid = null;
        }

        private void LeaveField()
        {
            if (_field == null) return;
            _field.PadEnter(false);
            _field = null;
            _footSaid = null;
        }

        private void InsideField()
        {
            PadReader pad = Hand;
            float dt = Time.unscaledDeltaTime;
            (float x, float y, float thrown) = PadStick.Shape(pad.Now.LeftX, pad.Now.LeftY, PadDevice.Dead);
            _pushed = thrown > 0f ? _pushed + dt : 0f;
            _field.PadMove(new Vector2(PadCursor.Move(x, _pushed, _field.PadSpan, dt), -PadCursor.Move(y, _pushed, _field.PadSpan, dt)));
            // (the cross moves it a fine step at a time)
            if (thrown <= 0f && _steps.Step(pad.Now, Time.unscaledTimeAsDouble))
            {
                Vector2 way = _steps.Way == PadWay.Up ? Vector2.down : _steps.Way == PadWay.Down ? Vector2.up : _steps.Way == PadWay.Left ? Vector2.left : Vector2.right;
                _field.PadMove(way * _field.PadSpan * 0.02f);
            }
            (float px, float py, float _) = PadStick.Shape(pad.Now.RightX, pad.Now.RightY, PadDevice.Dead);
            if (px != 0f || py != 0f) _field.PadPan(new Vector2(-px, py) * _field.PadSpan * 0.9f * dt);
            if (pad.Held(PadKey.RT)) _field.PadZoom(1f + 1.6f * dt);
            if (pad.Held(PadKey.LT)) _field.PadZoom(1f / (1f + 1.6f * dt));
            bool was = _field.PadHeld;
            if (pad.Pressed(PadKey.A)) _field.PadPress(true);
            if (pad.Released(PadKey.A)) _field.PadPress(false);
            if (was != _field.PadHeld) _footSaid = null;
            if (_field.PadHeld) return;
            if (pad.Pressed(PadKey.X)) _field.PadErase();
            if (pad.Pressed(PadKey.Y)) _field.PadNext();
            if (pad.Pressed(PadKey.LB)) _field.PadSide(-1);
            if (pad.Pressed(PadKey.RB)) _field.PadSide(1);
            if (pad.Pressed(PadKey.Menu)) { VisualElement start = Marked(PadMarks.Start); LeaveField(); Press(start); return; }
            VisualElement asks = was && pad.Released(PadKey.A) ? _field.PadAsks : null;
            if (asks != null)
            {
                // (a man picked: what may be done with him is asked beside the field)
                LeaveField();
                Collect();
                int at = _stops.FindIndex(s => asks.Contains(s));
                if (at >= 0) Set(at);
                return;
            }
            if (pad.Pressed(PadKey.B)) LeaveField();
        }

        // ---- what is seen of it ------------------------------------------------------------------------------------------------------------------

        private void Dress()
        {
            if (_scope == null || _frame == null) return;
            bool on = _focus != null && _focus.panel != null;
            _frame.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on)
            {
                Rect r = _host.WorldToLocal(_focus.worldBound);
                // (cut to the list it stands in, so a card half scrolled away is not framed over what is beside the list)
                for (VisualElement p = _focus.hierarchy.parent; p != null; p = p.hierarchy.parent)
                {
                    if (!(p is ScrollView view)) continue;
                    Rect window = _host.WorldToLocal(view.contentViewport.worldBound);
                    r = Rect.MinMaxRect(Mathf.Max(r.xMin, window.xMin), Mathf.Max(r.yMin, window.yMin), Mathf.Min(r.xMax, window.xMax), Mathf.Min(r.yMax, window.yMax));
                }
                bool seen = r.width > 3f && r.height > 3f;
                float grow = _field != null ? -1f : 4f + 0.8f * Mathf.Sin(Time.unscaledTime * 4f);
                _frame.style.left = r.x - grow;
                _frame.style.top = r.y - grow;
                _frame.style.width = Mathf.Max(0f, r.width + 2 * grow);
                _frame.style.height = Mathf.Max(0f, r.height + 2 * grow);
                _frame.style.opacity = seen ? 1f : 0f;
            }
            Foot();
        }

        private readonly List<(PadKey A, PadKey B, string Words)> _says = new List<(PadKey, PadKey, string)>();

        private void Foot()
        {
            // (its pictures are a pad's: with the keys the frame is enough)
            _foot.style.display = PadDevice.Using ? DisplayStyle.Flex : DisplayStyle.None;
            if (!PadDevice.Using) return;
            if (_footSaid != null && Time.frameCount % 15 != 0) return;   // (what the marked buttons say may change under the choice)
            Lang lang = LiveTouch.Language();
            string W(string key) => HudWords.Of(lang, key);
            _says.Clear();
            void Say(PadKey a, PadKey b, string words) { if (!string.IsNullOrEmpty(words)) _says.Add((a, b, words)); }
            void SayMarked(PadKey key, string mark) { VisualElement e = Marked(mark); if (e != null && e != _focus) Say(key, PadKey.None, WordsOf(e)); }
            if (_field != null)
            {
                if (_field.PadHeld) Say(PadKey.A, PadKey.None, W("pad.placed"));
                else
                {
                    Say(PadKey.A, PadKey.None, W("pad.place"));
                    Say(PadKey.X, PadKey.None, W("pad.take"));
                    Say(PadKey.Y, PadKey.None, W("pad.nextUnit"));
                    Say(PadKey.LB, PadKey.RB, W("pad.side"));
                    Say(PadKey.LT, PadKey.RT, W("pad.zoom"));
                    Say(PadKey.B, PadKey.None, W("pad.leave"));
                }
            }
            else
            {
                if (_focus is Slider || _focus is SliderInt || PadMarks.SidesOf(_focus) != null) Say(PadKey.Left, PadKey.Right, W(PadMarks.SidesOf(_focus) != null ? "pad.turn" : "pad.change"));
                else if (_focus != null) Say(PadKey.A, PadKey.None, W(_focus is TextField ? "pad.write" : _focus is IPadField ? "pad.floor" : "pad.choose"));
                SayMarked(PadKey.X, PadMarks.X);
                SayMarked(PadKey.Y, PadMarks.Y);
                if (LiveGameFlow.Running == null || _sheet != null) SayMarked(PadKey.Menu, PadMarks.Start);
                if (Marked(PadMarks.Tabs) != null) Say(PadKey.LB, PadKey.RB, W("pad.tabs"));
                if (Vertical() != null) Say(PadKey.LT, PadKey.RT, W("pad.page"));
                VisualElement back = Marked(PadMarks.Back);
                if (back != null || _sheet != null) Say(PadKey.B, PadKey.None, back is Button b && (b.name == "quit" || LiveGameFlow.Running != null && _sheet == null) ? WordsOf(b) : W("pad.back"));
            }
            // (what a mouse is told by resting on it)
            string tip = _focus != null ? _focus.tooltip : null;
            string said = PadDevice.Family + "|" + lang + "|" + tip;
            foreach ((PadKey a, PadKey b, string words) in _says) said += "|" + a + b + words;
            if (said == _footSaid) return;
            _footSaid = said;
            _foot.Clear();
            var about = new Label(Plain(tip)) { pickingMode = PickingMode.Ignore };
            about.style.color = new Color(Ink.r, Ink.g, Ink.b, 0.75f);
            about.style.fontSize = 13;
            about.style.flexGrow = 1;
            about.style.flexShrink = 1;
            about.style.flexBasis = 0;
            about.style.overflow = Overflow.Hidden;
            about.style.textOverflow = TextOverflow.Ellipsis;
            about.style.whiteSpace = WhiteSpace.NoWrap;
            _foot.Add(about);
            foreach ((PadKey a, PadKey b, string words) in _says)
            {
                var one = new VisualElement { pickingMode = PickingMode.Ignore };
                one.style.flexDirection = FlexDirection.Row;
                one.style.alignItems = Align.Center;
                one.style.flexShrink = 0;
                one.style.marginLeft = 20;
                one.Add(new PadGlyph(a, PadDevice.Family));
                if (b != PadKey.None) one.Add(new PadGlyph(b, PadDevice.Family));
                var text = new Label(words) { pickingMode = PickingMode.Ignore };
                text.style.color = Ink;
                text.style.fontSize = 14;
                one.Add(text);
                _foot.Add(one);
            }
        }

        private static readonly Regex Tags = new Regex("<[^>]*>");

        private static string Plain(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return Tags.Replace(text, "").Replace('\n', ' ').Trim();
        }

        // A button's words: its own, else its first label's, else its tip.
        private static string WordsOf(VisualElement e)
        {
            string text = e is Button b ? Plain(b.text) : "";
            if (text.Length == 0) { Label label = e.Q<Label>(); text = label != null ? Plain(label.text) : ""; }
            if (text.Length < 2 && !string.IsNullOrEmpty(e.tooltip)) text = Plain(e.tooltip);
            return text.Length > 34 ? text.Substring(0, 33) + "…" : text;
        }

        private static void Border(VisualElement e, float width, Color colour, float round)
        {
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = width;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = colour;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = round;
        }
    }
}
