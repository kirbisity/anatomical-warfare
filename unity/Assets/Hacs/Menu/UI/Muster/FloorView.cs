using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The floor seen from above, as a plain UI panel (painter2D, no 3D): the floor's rectangle, each side's zone shaded in its colour, each man a dot (the side
    /// picked in full, the other faint). The player works it with the pointer (musterview.js): a tap places one man of the unit picked on the side picked, a drag
    /// over open ground fills a box, a tap on a man picks him (the card of what to do with him is the screen's), a drag on a man moves him, and in Erase a click
    /// takes the man nearest away. The map zooms with the wheel, the + and - buttons or two fingers, moves with the right or middle button, the hand button or
    /// two fingers, and one button shows the whole field again. The x of the arena runs left to right (red on the left), z top to bottom. It holds no state of
    /// the battle: it asks the <see cref="MusterSheet"/> and says what was done through <see cref="Changed"/> and <see cref="Said"/>.
    /// </summary>
    public sealed class FloorView : VisualElement, IPadField
    {
        private const float Margin = 14f, ClickSlop = 5f, EraseReach = 2.0f, GrabPixels = 11f;
        private const float ZoomMost = 6f, ZoomStep = 1.5f, WheelStep = 1.25f;   // (musterview.js MUSTER_VIEW zoomMost, zoomStep, wheelStep)
        private static readonly Color Floor = new Color(0.16f, 0.14f, 0.10f, 1f);
        private static readonly Color Edge = new Color(0.93f, 0.9f, 0.82f, 0.5f);
        private static readonly Color Red = new Color(0.84f, 0.27f, 0.18f, 1f), Blue = new Color(0.3f, 0.51f, 0.85f, 1f);
        private static readonly string[] Corners = { "red", "blue" };

        private readonly MusterSheet _sheet;
        private readonly Strings _strings;
        private bool _dragging;
        private Vector2 _from, _to;

        // the map's view: how far in (1: the whole floor) and how far it is moved (px)
        private float _zoom = 1f;
        private Vector2 _pan;
        private bool _panMode;

        // a press on the map, and the fingers down (two of them pinch)
        private bool _pressed, _moved, _pans, _right;
        private int _pressId;
        private Vector2 _last;
        private string _manCorner;
        private int _manIndex = -1;
        private readonly Dictionary<int, Vector2> _fingers = new Dictionary<int, Vector2>();
        private bool _pinch;

        private string _pickedCorner;
        private int _pickedIndex = -1, _pickedCount;

        private readonly Label _hint;
        private readonly Label[] _grounds = new Label[2];
        private readonly Button _zoomOut, _whole, _hand;
        private string _note;

        public FloorView(MusterSheet sheet, Strings strings = null)
        {
            _sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
            _strings = strings;
            name = "floor";
            style.flexGrow = 1;
            style.minHeight = 240;
            style.backgroundColor = new Color(0.05f, 0.045f, 0.04f, 0.9f);
            generateVisualContent += Draw;
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCancelEvent>(OnCancel);
            RegisterCallback<WheelEvent>(OnWheel);
            RegisterCallback<GeometryChangedEvent>(_ => Redraw());
            // (on a plate of its own: bare words lay across the field's edge)
            Add(_hint = Overlay(SetupKit.Text("", 13f, false, SetupKit.Ink)));
            _hint.style.left = 6;
            _hint.style.bottom = 6;
            _hint.style.backgroundColor = SetupKit.Plate;
            SetupKit.Pad(_hint, 5);
            for (int i = 0; i < 2; i++)
            {
                Add(_grounds[i] = Overlay(SetupKit.Text("", 11f, true, i == 0 ? Red : Blue)));
                _grounds[i].style.whiteSpace = WhiteSpace.NoWrap;
            }
            if (strings != null)
            {
                // the zoom bar: in, out, the whole field, the hand (a drag moves the map instead of drawing a block)
                VisualElement bar = SetupKit.Column();
                bar.style.position = Position.Absolute;
                bar.style.top = 6;
                bar.style.right = 6;
                bar.style.alignItems = Align.FlexEnd;
                bar.Add(Tip(SetupKit.Pill("+", () => ZoomAt(ZoomStep, Centre()), 14f), "muster.zoomIn"));
                bar.Add(_zoomOut = Tip(SetupKit.Pill("-", () => ZoomAt(1f / ZoomStep, Centre()), 14f), "muster.zoomOut"));
                bar.Add(_whole = Tip(SetupKit.Pill(strings.T("muster.whole"), ShowWhole, 11f), "muster.wholeAria"));
                bar.Add(_hand = Tip(SetupKit.Pill(SetupWords.Of(strings, "move"), () => { _panMode = !_panMode; Redraw(); }, 11f), "muster.pan"));
                Add(bar);
            }
            Redraw();
        }

        private static Label Overlay(Label label)
        {
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            return label;
        }

        private Button Tip(Button button, string key)
        {
            button.tooltip = _strings.T(key);
            button.style.marginRight = 0;
            button.style.marginBottom = 3;
            return button;
        }

        /// <summary>The side the player is placing for ("red" or "blue").</summary>
        public string Corner { get; set; } = "red";

        /// <summary>The unit placed (its key); null: none picked, a tap on a man takes him out and a tap on the ground says to pick one.</summary>
        public string Unit { get; set; }

        /// <summary>A click takes the man nearest away instead of placing one.</summary>
        public bool Erase { get; set; }

        /// <summary>A click makes the man nearest, on the side picked, that side's general (a custom battle's).</summary>
        public bool Leader { get; set; }

        /// <summary>While on, a click takes a man of the side picked among those chosen (or out of them), and a box takes in all it holds.</summary>
        public bool Choosing { get; set; }

        private readonly SortedSet<int> _chosen = new SortedSet<int>();
        private string _chosenCorner;
        private int _chosenCount;

        /// <summary>The men chosen of the side picked, by their places on the sheet; none once men were put or taken away.</summary>
        public IReadOnlyList<int> Chosen
        {
            get
            {
                if (_chosen.Count > 0 && (_chosenCorner != Corner || _chosenCount != _sheet.Count(Corner))) _chosen.Clear();
                return new List<int>(_chosen);
            }
        }

        /// <summary>The men chosen are others now.</summary>
        public event Action ChosenChanged;

        public void ChooseNone()
        {
            _chosen.Clear();
            Redraw();
            ChosenChanged?.Invoke();
        }

        private void ChooseAt(Vector2 a, Vector2 b, bool box)
        {
            if (Chosen.Count == 0) { _chosenCorner = Corner; _chosenCount = _sheet.Count(Corner); }
            ToWorld(a, out double x0, out double z0);
            ToWorld(b, out double x1, out double z1);
            if (box)
            {
                IReadOnlyList<PlacedMan> men = _sheet.Men(Corner);
                for (int i = 0; i < men.Count; i++)
                    if (men[i].X >= Math.Min(x0, x1) && men[i].X <= Math.Max(x0, x1) && men[i].Z >= Math.Min(z0, z1) && men[i].Z <= Math.Max(z0, z1)) _chosen.Add(i);
            }
            else
            {
                int at = _sheet.ManAt(Corner, x1, z1, Math.Max(0.8, GrabPixels / Scale()));
                if (at >= 0 && !_chosen.Remove(at)) _chosen.Add(at);
            }
            ChosenChanged?.Invoke();
        }

        /// <summary>The words of a ground's label on the map (its side, "red" or "blue"), as the screen says them; null or empty: none.</summary>
        public Func<string, string> GroundWords { get; set; }

        /// <summary>The man picked (a tap on him): his side and index, or null for none.</summary>
        public (string Corner, int Index)? Picked
        {
            get
            {
                if (_pickedCorner == null || _pickedCount != _sheet.Count(_pickedCorner) || _pickedIndex >= _pickedCount) return null;
                return (_pickedCorner, _pickedIndex);
            }
        }

        /// <summary>Lets go of the man picked.</summary>
        public void Deselect()
        {
            bool was = _pickedCorner != null;
            _pickedCorner = null;
            _pickedIndex = -1;
            if (was) { Redraw(); PickedChanged?.Invoke(); }
        }

        /// <summary>How far in the map is (1: the whole floor).</summary>
        public float Zoom => _zoom;

        /// <summary>Men were placed, moved or taken away.</summary>
        public event Action Changed;

        /// <summary>A word for the screen to say (a refused placing and why, a cap), already in the language in force.</summary>
        public event Action<string> Said;

        /// <summary>The man picked changed (a tap on him or off him): the screen shows or hides his card.</summary>
        public event Action PickedChanged;

        /// <summary>A note shown in place of the hint, once (muster view.note).</summary>
        public void Note(string text)
        {
            _note = text;
            Redraw();
        }

        /// <summary>Draws the map and its labels again (the men, the side or the unit picked changed).</summary>
        public void Redraw()
        {
            if (_pickedCorner != null && Picked == null) { _pickedCorner = null; _pickedIndex = -1; PickedChanged?.Invoke(); }
            Rect r = contentRect;
            if (r.width > 0 && r.height > 0)
            {
                ClampPan();
                for (int i = 0; i < 2; i++)
                {
                    string corner = Corners[i];
                    string words = GroundWords?.Invoke(corner);
                    _grounds[i].text = string.IsNullOrEmpty(words) ? "" : words.ToUpperInvariant();
                    SideZone zone = _sheet.Zone(corner);
                    Vector2 a = ToScreen(zone.MinX, zone.MinZ), b = ToScreen(zone.MaxX, zone.MaxZ);
                    // each side's name in its box's corner (the other's stood across the middle, over his men)
                    float x = Math.Min(a.x, b.x) + 4, y = Math.Min(a.y, b.y) + 3;
                    _grounds[i].style.left = Math.Max(2, Math.Min(r.width - 60, x));
                    _grounds[i].style.top = Math.Max(2, y);
                }
            }
            if (_zoomOut != null)
            {
                _zoomOut.SetEnabled(_zoom > 1f);
                _whole.SetEnabled(_zoom > 1f);
                SetupKit.Mark(_hand, _panMode);
            }
            _hint.text = _note ?? (_strings == null ? "" : _panMode ? _strings.T("muster.hintPan") : Unit != null ? _strings.T("muster.hintPlace") : _strings.T("muster.hintPick"));
            _note = null;
            MarkDirtyRepaint();
        }

        // ---- Floor and screen --------------------------------------------------------------------------------------------------------------------

        private static float FitOf(Rect r, double w, double h)
        {
            if (w <= 0 || h <= 0) return 1f;
            return (float)Math.Max(0.0001, Math.Min((r.width - 2 * Margin) / w, (r.height - 2 * Margin) / h));
        }

        /// <summary>The floor lies upright (its length up the map) where that shows it bigger: a phone held upright (musterview.js frame).</summary>
        public bool Upright
        {
            get
            {
                Rect r = contentRect;
                double along = 2 * _sheet.HalfX, across = 2 * _sheet.HalfZ;
                return FitOf(r, across, along) > FitOf(r, along, across);
            }
        }

        private float Fit()
        {
            Rect r = contentRect;
            double along = 2 * _sheet.HalfX, across = 2 * _sheet.HalfZ;
            return Upright ? FitOf(r, across, along) : FitOf(r, along, across);
        }

        // Upright, the side being set up stands at the foot of the map (red's ground is the floor's -x), as the web turns it.
        private float Turn => Corner == "red" ? 1f : -1f;

        private float Scale() => Fit() * _zoom;

        private Vector2 Centre()
        {
            Rect r = contentRect;
            return new Vector2(r.width / 2, r.height / 2);
        }

        private Vector2 Middle()
        {
            Rect r = contentRect;
            return new Vector2(r.width / 2 + _pan.x, r.height / 2 + _pan.y);
        }

        private Vector2 ToScreen(double x, double z)
        {
            Vector2 c = Middle();
            float s = Scale();
            if (Upright) return new Vector2(c.x + Turn * (float)z * s, c.y - Turn * (float)x * s);
            return new Vector2(c.x + (float)x * s, c.y + (float)z * s);
        }

        private void ToWorld(Vector2 p, out double x, out double z)
        {
            Vector2 c = Middle();
            float s = Scale();
            if (Upright)
            {
                x = Turn * (c.y - p.y) / s;
                z = Turn * (p.x - c.x) / s;
                return;
            }
            x = (p.x - c.x) / s;
            z = (p.y - c.y) / s;
        }

        // How far the map may be moved: the part of the floor beyond the view, either way (none when it all shows).
        private void ClampPan()
        {
            Rect r = contentRect;
            float s = Scale();
            bool upright = Upright;
            float reachX = Math.Max(0f, (float)(2 * (upright ? _sheet.HalfZ : _sheet.HalfX)) * s + 2 * Margin - r.width) / 2;
            float reachZ = Math.Max(0f, (float)(2 * (upright ? _sheet.HalfX : _sheet.HalfZ)) * s + 2 * Margin - r.height) / 2;
            _pan = new Vector2(Math.Max(-reachX, Math.Min(reachX, _pan.x)), Math.Max(-reachZ, Math.Min(reachZ, _pan.y)));
        }

        /// <summary>Zoom by <paramref name="factor"/> about a point on the map (px): the floor under it stays under it.</summary>
        private void ZoomAt(float factor, Vector2 at)
        {
            Vector2 before = Middle();
            float zoom = Math.Max(1f, Math.Min(ZoomMost, _zoom * factor));
            float ratio = zoom / _zoom;
            _zoom = zoom;
            Vector2 c = Centre();
            _pan = new Vector2(at.x - (at.x - before.x) * ratio - c.x, at.y - (at.y - before.y) * ratio - c.y);
            if (zoom <= 1f) _pan = Vector2.zero;
            Redraw();
        }

        private void ShowWhole()
        {
            _zoom = 1f;
            _pan = Vector2.zero;
            Redraw();
        }

        private void Quad(Painter2D p, Vector2 a, Vector2 b, Color fill)
        {
            p.fillColor = fill;
            p.BeginPath();
            p.MoveTo(new Vector2(a.x, a.y));
            p.LineTo(new Vector2(b.x, a.y));
            p.LineTo(new Vector2(b.x, b.y));
            p.LineTo(new Vector2(a.x, b.y));
            p.ClosePath();
            p.Fill();
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            Quad(p, ToScreen(-_sheet.HalfX, -_sheet.HalfZ), ToScreen(_sheet.HalfX, _sheet.HalfZ), Floor);
            foreach (string corner in Corners)
            {
                SideZone zone = _sheet.Zone(corner);
                Color tint = corner == "red" ? Red : Blue;
                float on = corner == Corner ? 0.30f : 0.14f;
                Vector2 near = ToScreen(zone.MinX, zone.MinZ), far = ToScreen(zone.MaxX, zone.MaxZ);
                Quad(p, near, far, new Color(tint.r, tint.g, tint.b, on));
                // (its edge drawn: past it the battle takes nobody; brighter while something is being put or moved)
                bool busy = _pressed && !_pans && corner == (_manCorner ?? Corner);
                p.strokeColor = new Color(tint.r, tint.g, tint.b, busy ? 1f : corner == Corner ? 0.8f : 0.4f);
                p.lineWidth = busy ? 3f : corner == Corner ? 2f : 1f;
                p.BeginPath();
                p.MoveTo(near);
                p.LineTo(new Vector2(far.x, near.y));
                p.LineTo(far);
                p.LineTo(new Vector2(near.x, far.y));
                p.ClosePath();
                p.Stroke();
            }
            p.strokeColor = Edge;
            p.lineWidth = 1.5f;
            p.BeginPath();
            Vector2 a = ToScreen(-_sheet.HalfX, -_sheet.HalfZ), b = ToScreen(_sheet.HalfX, _sheet.HalfZ);
            p.MoveTo(a);
            p.LineTo(new Vector2(b.x, a.y));
            p.LineTo(b);
            p.LineTo(new Vector2(a.x, b.y));
            p.ClosePath();
            p.Stroke();
            float scale = Scale();
            var picked = Picked;
            var several = new HashSet<int>(Chosen);
            foreach (string corner in Corners)
            {
                Color colour = corner == "red" ? Red : Blue;
                float alpha = corner == Corner ? 1f : 0.5f;   // (the other side's men faint)
                colour.a = alpha;
                var kinds = new Dictionary<string, UnitOption>();
                foreach (UnitOption option in _sheet.Units(corner)) kinds[option.Key] = option; // js-for-of
                int general = _sheet.General(corner), played = _sheet.Played(corner), at = 0;
                foreach (PlacedMan man in _sheet.Men(corner))
                {
                    bool moving = _pressed && !_pans && _moved && _manIndex == at && _manCorner == corner;
                    Vector2 where = moving ? HeldAt(corner, _to) : ToScreen(man.X, man.Z);
                    kinds.TryGetValue(man.Unit, out UnitOption kind);
                    bool rides = kind != null && kind.Mounted, shoots = kind != null && kind.Shoots, leads = at == general;
                    // (musterview.js: a rider bigger and ringed pale, a shooter with a pale dot, the general a gold diamond, the man played ringed in gold)
                    float radius = Math.Max(3f * (rides ? 1.5f : 1f), (rides ? 0.75f : 0.38f) * scale);
                    p.BeginPath();
                    if (leads)
                    {
                        float size = radius * 1.7f + 2f;
                        p.MoveTo(new Vector2(where.x, where.y - size));
                        p.LineTo(new Vector2(where.x + size, where.y));
                        p.LineTo(new Vector2(where.x, where.y + size));
                        p.LineTo(new Vector2(where.x - size, where.y));
                        p.ClosePath();
                        p.fillColor = new Color(1f, 0.81f, 0.29f, alpha);
                    }
                    else
                    {
                        p.Arc(where, radius, Angle.Degrees(0), Angle.Degrees(360));
                        p.fillColor = colour;
                    }
                    p.Fill();
                    p.lineWidth = rides ? 1.6f : 1f;
                    p.strokeColor = rides ? new Color(0.96f, 0.89f, 0.69f, alpha) : new Color(0f, 0f, 0f, 0.6f * alpha);
                    p.Stroke();
                    if (shoots && !leads)
                    {
                        p.fillColor = new Color(1f, 1f, 1f, 0.85f * alpha);
                        p.BeginPath();
                        p.Arc(where, radius * 0.4f, Angle.Degrees(0), Angle.Degrees(360));
                        p.Fill();
                    }
                    bool chosen = picked.HasValue && picked.Value.Corner == corner && picked.Value.Index == at || corner == Corner && several.Contains(at);
                    if (chosen || at == played)
                    {
                        p.strokeColor = chosen ? Color.white : new Color(1f, 0.81f, 0.29f);
                        p.lineWidth = 2f;
                        p.BeginPath();
                        p.Arc(where, radius * (leads ? 2f : 1f) + 4f, Angle.Degrees(0), Angle.Degrees(360));
                        p.Stroke();
                    }
                    at++;
                }
            }
            if (_padIn) DrawCursor(p);
            if (_dragging)
            {
                Color tint = Corner == "red" ? Red : Blue;
                // (the block held at the edge of the side's ground)
                Quad(p, HeldAt(Corner, _from), HeldAt(Corner, _to), new Color(tint.r, tint.g, tint.b, 0.25f));
            }
        }

        // A point of the map, or the nearest to it on the side's own ground.
        private Vector2 HeldAt(string corner, Vector2 at)
        {
            ToWorld(at, out double x, out double z);
            (double heldX, double heldZ) = _sheet.Held(corner, x, z);
            return ToScreen(heldX, heldZ);
        }

        // ---- The pointer -------------------------------------------------------------------------------------------------------------------------

        private static Vector2 Local(IPointerEvent e) => new Vector2(e.localPosition.x, e.localPosition.y);

        // The man under a press: the side picked first, then the other, each within a finger's reach.
        private bool ManUnder(Vector2 at, out string corner, out int index)
        {
            ToWorld(at, out double x, out double z);
            double reach = Math.Max(0.8, GrabPixels / Scale());
            corner = Corner;
            index = _sheet.ManAt(corner, x, z, reach);
            if (index >= 0) return true;
            corner = Corner == "red" ? "blue" : "red";
            index = _sheet.ManAt(corner, x, z, reach);
            return index >= 0;
        }

        private void OnDown(PointerDownEvent e)
        {
            if (e.target != this) return;   // (a button on the map is pressed, not the map)
            _fingers[e.pointerId] = Local(e);
            this.CapturePointer(e.pointerId);
            e.StopPropagation();
            if (_fingers.Count >= 2)
            {
                // a second finger: no man is put down or moved; the two zoom and move the map
                _pinch = true;
                _pressed = false;
                _dragging = false;
                MarkDirtyRepaint();
                return;
            }
            if (e.button != 0 && e.button != 1 && e.button != 2) return;
            _pressId = e.pointerId;
            Press(Local(e), e.button == 1, _panMode || e.button == 1 || e.button == 2);
        }

        // A press at a point of the map, by the pointer or the pad's cursor.
        private void Press(Vector2 at, bool right, bool pans)
        {
            _from = _to = _last = at;
            _pressed = true;
            _moved = false;
            _right = right;
            _pans = pans;
            _manCorner = null;
            _manIndex = -1;
            if (!_pans && !Erase && !Leader && !Choosing && ManUnder(_from, out string corner, out int index))
            {
                _manCorner = corner;
                _manIndex = index;
            }
            _dragging = !_pans && _manCorner == null && !Erase && !Leader && (Unit != null || Choosing);
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (!_fingers.ContainsKey(e.pointerId)) return;
            Vector2 now = Local(e);
            if (_pinch && _fingers.Count >= 2)
            {
                Vector2 beforeMid = Mid(), beforeApart = Apart();
                _fingers[e.pointerId] = now;
                Vector2 mid = Mid();
                float apart = Apart().x, was = beforeApart.x;
                _pan += mid - beforeMid;
                if (was > 1f) ZoomAt(apart / was, mid); else Redraw();
                return;
            }
            _fingers[e.pointerId] = now;
            if (!_pressed || e.pointerId != _pressId) return;
            _to = now;
            if ((_to - _from).magnitude >= ClickSlop) _moved = true;
            if (_pans)
            {
                _pan += _to - _last;
                _last = _to;
                if (_moved) Redraw();
                return;
            }
            if (_dragging || _manCorner != null) MarkDirtyRepaint();
        }

        private Vector2 Mid()
        {
            Vector2 sum = Vector2.zero;
            foreach (KeyValuePair<int, Vector2> each in _fingers) sum += each.Value; // js-for-of
            return sum / Math.Max(1, _fingers.Count);
        }

        private Vector2 Apart()
        {
            Vector2 first = Vector2.zero, second = Vector2.zero;
            int at = 0;
            foreach (KeyValuePair<int, Vector2> each in _fingers) // js-for-of
            {
                if (at == 0) first = each.Value;
                else if (at == 1) second = each.Value;
                at++;
            }
            return new Vector2((first - second).magnitude, 0f);
        }

        private void OnCancel(PointerCancelEvent e)
        {
            _fingers.Remove(e.pointerId);
            if (_fingers.Count < 2) _pinch = false;
            if (e.pointerId == _pressId) { _pressed = false; _dragging = false; }
            if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
            Redraw();
        }

        private void OnUp(PointerUpEvent e)
        {
            if (!_fingers.Remove(e.pointerId)) return;
            if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
            if (_fingers.Count < 2 && _pinch)
            {
                _pinch = false;
                _pressed = false;
                _dragging = false;
                Redraw();
                return;
            }
            if (!_pressed || e.pointerId != _pressId) return;
            Lift(Local(e), e.button == 0);
        }

        private void Lift(Vector2 at, bool acts)
        {
            _pressed = false;
            bool was = _dragging;
            _dragging = false;
            _to = at;
            if (_pans)
            {
                // (a right tap with no move still takes the man under it away, as it always did here)
                if (_right && !_moved) EraseAt(_to);
                Redraw();
                return;
            }
            if (acts)
            {
                if (Erase) EraseAt(_to);
                else if (Choosing) ChooseAt(_from, _to, _moved);
                else if (Leader) LeaderAt(_to);
                else if (_manCorner != null) TouchMan(_manCorner, _manIndex);
                else if (was && Unit != null)
                {
                    if (!_moved) PlaceAt(_to);
                    else FillBox(_from, _to);
                }
                else if (!_moved && Unit == null) Said?.Invoke(Word("muster.pickFirst"));
            }
            _manCorner = null;
            _manIndex = -1;
            Redraw();
        }

        // A press that began on a man, let go: a tap picks him (with no unit picked, takes him out), a drag moves him.
        private void TouchMan(string corner, int index)
        {
            if (!_moved)
            {
                if (Unit == null)
                {
                    if (_sheet.RemoveAt(corner, index)) Changed?.Invoke();
                    return;
                }
                bool same = _pickedCorner == corner && _pickedIndex == index && Picked != null;
                _pickedCorner = same ? null : corner;
                _pickedIndex = same ? -1 : index;
                _pickedCount = same ? 0 : _sheet.Count(corner);
                PickedChanged?.Invoke();
                return;
            }
            ToWorld(_to, out double x, out double z);
            (x, z) = _sheet.Held(corner, x, z);
            if (_sheet.MoveMan(corner, index, x, z))
            {
                _pickedCorner = null;
                _pickedIndex = -1;
                PickedChanged?.Invoke();
                Changed?.Invoke();
            }
            else Said?.Invoke(Word("muster.putHim"));
        }

        private void OnWheel(WheelEvent e)
        {
            // (the wheel's delta is a few lines a notch: a notch zooms a step, towards the pointer)
            float notches = -e.delta.y / 3f;
            if (notches == 0f) return;
            ZoomAt((float)Math.Pow(WheelStep, notches), new Vector2(e.localMousePosition.x, e.localMousePosition.y));
            e.StopPropagation();
        }

        private string Word(string key) => _strings == null ? key : _strings.T(key);

        // ---- The pad's cursor --------------------------------------------------------------------------------------------------------------------

        private bool _padIn;
        private Vector2 _padAt;

        /// <summary>The unit to place, and the side placed for, changed by the pad on the field (a step each).</summary>
        public event Action<int> UnitAsked, SideAsked;

        /// <summary>The panel over the field about the man picked, where it is up (the screen's).</summary>
        public Func<VisualElement> Asks { get; set; }

        public float PadSpan => Math.Min(contentRect.width, contentRect.height);
        public bool PadHeld => _padIn && _pressed;
        public VisualElement PadAsks => Picked.HasValue ? Asks?.Invoke() : null;

        public void PadEnter(bool on)
        {
            if (on == _padIn) return;
            if (!on && _pressed) { _pressed = _dragging = false; _manCorner = null; _manIndex = -1; }
            _padIn = on;
            if (on && (_padAt == Vector2.zero || !contentRect.Contains(_padAt))) _padAt = Mine();
            Redraw();
        }

        // Where the cursor stands first: the middle of the side's own men, else of the map.
        private Vector2 Mine()
        {
            double x = 0, z = 0;
            int n = 0;
            foreach (PlacedMan man in _sheet.Men(Corner)) { x += man.X; z += man.Z; n++; } // js-for-of
            Vector2 at = n > 0 ? ToScreen(x / n, z / n) : Centre();
            return contentRect.Contains(at) ? at : Centre();
        }

        // The cursor on the nearest half metre.
        private Vector2 Snapped()
        {
            ToWorld(_padAt, out double x, out double z);
            return ToScreen(PadCursor.Snapped(x), PadCursor.Snapped(z));
        }

        public void PadMove(Vector2 by)
        {
            if (by == Vector2.zero) return;
            Vector2 want = _padAt + by, held = new Vector2(Mathf.Clamp(want.x, 8f, contentRect.width - 8f), Mathf.Clamp(want.y, 8f, contentRect.height - 8f));
            _padAt = held;
            // (zoomed in, the map comes along at its edge)
            if (_zoom > 1.01f && want != held) PadPan(held - want);
            if (_pressed)
            {
                _to = Snapped();
                if ((_to - _from).magnitude >= ClickSlop) _moved = true;
            }
            MarkDirtyRepaint();
        }

        public void PadPan(Vector2 by)
        {
            if (_zoom <= 1.01f) return;
            _pan += by;
            if (_pressed) _from += by;
            Redraw();
        }

        public void PadZoom(float by) => ZoomAt(by, _padAt);

        public void PadPress(bool down)
        {
            if (down) { if (!_pressed) Press(Snapped(), false, false); MarkDirtyRepaint(); }
            else if (_pressed) Lift(Snapped(), true);
        }

        public void PadErase() { EraseAt(_padAt); Redraw(); }
        public void PadNext() => UnitAsked?.Invoke(1);
        public void PadSide(int step) => SideAsked?.Invoke(step);

        private void DrawCursor(Painter2D p)
        {
            Vector2 at = Snapped();
            for (int pass = 0; pass < 2; pass++)
            {
                p.strokeColor = pass == 0 ? new Color(0f, 0f, 0f, 0.8f) : Color.white;
                p.lineWidth = pass == 0 ? 5f : 2f;
                p.BeginPath();
                p.Arc(at, 9f, Angle.Degrees(0), Angle.Degrees(360));
                foreach (Vector2 way in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right }) { p.MoveTo(at + way * 9f); p.LineTo(at + way * 17f); }
                p.Stroke();
            }
        }

        // Why a placing at the point could not be done, said in words: the other side's ground, or none.
        private string WhyNot(double x, double z)
        {
            string other = Corner == "red" ? "blue" : "red";
            if (_sheet.OnGround(other, x, z) && _strings != null)
                return _strings.T("muster.otherGround", new Dictionary<string, string> { ["side"] = SetupWords.Of(_strings, other) });
            return Word("muster.putMen");
        }

        // The words for a side at its cap (muster.capSide, capTotal).
        private string CapWords()
        {
            if (_strings == null) return "";
            bool sideFull = _sheet.Count(Corner) >= _sheet.SideCap;
            double n = sideFull ? _sheet.SideCap : _sheet.TotalCap;
            return _strings.T(sideFull ? "muster.capSide" : "muster.capTotal", new Dictionary<string, string> { ["n"] = Math.Round(n).ToString() });
        }

        private void PlaceAt(Vector2 at)
        {
            ToWorld(at, out double x, out double z);
            _pickedCorner = null;
            PickedChanged?.Invoke();
            if (_sheet.Room(Corner) < 1) { Said?.Invoke(CapWords()); return; }
            if (!_sheet.Add(Corner, Unit, x, z)) { Said?.Invoke(WhyNot(x, z)); return; }
            Changed?.Invoke();
        }

        private void FillBox(Vector2 a, Vector2 b)
        {
            ToWorld(a, out double x0, out double z0);
            ToWorld(b, out double x1, out double z1);
            if (_sheet.Room(Corner) < 1) { Said?.Invoke(CapWords()); return; }
            if (_sheet.Fill(Corner, Unit, x0, z0, x1, z1) == 0) { Said?.Invoke(Word("muster.putMen")); return; }
            Changed?.Invoke();
            if (_sheet.Room(Corner) < 1) Said?.Invoke(CapWords());
        }

        // The side picked's man nearest the click (within the erasing reach) becomes its general.
        private void LeaderAt(Vector2 at)
        {
            ToWorld(at, out double x, out double z);
            int best = _sheet.ManAt(Corner, x, z, EraseReach);
            if (best >= 0 && _sheet.SetGeneral(Corner, best)) Changed?.Invoke();
        }

        private void EraseAt(Vector2 at)
        {
            ToWorld(at, out double x, out double z);
            if (_sheet.Remove("red", x, z, EraseReach) | _sheet.Remove("blue", x, z, EraseReach)) Changed?.Invoke();
        }
    }
}
