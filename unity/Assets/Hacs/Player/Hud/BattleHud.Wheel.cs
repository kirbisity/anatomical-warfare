using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Sim.AI;
using Hacs.Viewer;
using Hacs.Viewer.Guides;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// The order wheel: held open (Ctrl, a pad's left trigger) or opened by the drum on a touch screen, low in the screen where the strip of orders stands, so the field stays clear.
    /// The way the mouse, the stick or the finger points is the order; let go gives it. While an order is aimed the ground shows what it will do (<see cref="OrderPreview"/>): where
    /// each man of a shape would stand, by the simulation's own layout, or the way the men would go. A shape faces the way the player looks, or the man he is locked on; pressed on
    /// the ground it is drawn up there instead, and dragged it faces the way dragged.
    /// </summary>
    public sealed partial class BattleHud
    {
        /// <summary>The wheel's orders clockwise from the top: forward up, back down.</summary>
        private static readonly string[] Sectors = { "advance", "charge", "formation", "free", "fallback", "rally", "hold", "fire" };

        private const float WheelOut = 128f, WheelIn = 54f;

        private VisualElement _field, _wheelShapes;
        private OrderWheel _wheel;
        private Label _wheelArm, _wheelSay, _wheelHint;
        private Button _wheelFinal, _drum;
        private readonly Label[] _sectorWords = new Label[Sectors.Length];
        private readonly Dictionary<string, Button> _shapeRows = new Dictionary<string, Button>();
        private int _sector = -1;
        private string _shape = "line";
        private bool _sticky, _placed, _dragging;
        private int _fieldBy = -1;
        private Vector2 _placeAt, _placeWay;
        private OrderPreview _preview;
        private double _finalSince = double.NaN;

        /// <summary>The wheel is open.</summary>
        public bool WheelOpen { get; private set; }

        private void BuildWheel()
        {
            // (the whole screen while it is open: the press on the ground and the aim are its, no blow)
            _preview = new OrderPreview();
            _root.Insert(1, _preview);
            _preview.Hide();
            _field = HudKit.Box(_root, "wheel-field", true);
            _field.name = "wheel-field";
            _wheel = new OrderWheel(WheelIn, WheelOut, Sectors.Length);
            _field.Add(_wheel);
            for (int i = 0; i < Sectors.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / Sectors.Length, mid = (WheelIn + WheelOut) / 2f + 1f;
                VisualElement face = HudKit.Box(_wheel, "sector");
                face.style.left = WheelOut + Mathf.Sin(angle) * mid - 34f;
                face.style.top = WheelOut - Mathf.Cos(angle) * mid - 19f;
                var icon = new HudIcon(Sectors[i]);
                icon.AddToClassList("sector-icon");
                face.Add(icon);
                _sectorWords[i] = HudKit.Text(face, "sector-word", W("order." + (Sectors[i] == "fire" ? "holdFire" : Sectors[i])));
            }
            VisualElement hub = HudKit.Box(_wheel, "hub");
            _wheelArm = HudKit.Text(hub, "name");
            _wheelSay = HudKit.Text(hub, "hub-say");
            _wheelShapes = HudKit.Box(_field, "shape-list plate", true);
            _shapeRows.Clear();
            foreach (string kind in Shapes)
            {
                string each = kind;
                Button row = HudKit.Press(_wheelShapes, "wheel-" + kind, null, () => { _shape = each; if (_sticky) WheelGive(); }, "shape-row");
                var icon = new HudIcon(kind);
                icon.AddToClassList("shape-icon");
                row.Add(icon);
                HudKit.Text(row, "press-word", W(kind == "form" ? "order.places" : "order." + kind));
                row.RegisterCallback<PointerEnterEvent>(_ => _shape = each);
                _shapeRows[kind] = row;
            }
            _wheelHint = HudKit.Text(_field, "wheel-hint plate");
            _wheelFinal = HudKit.Press(_field, "wheel-final", W("order.finalCharge"), null, "wheel-final", "finalCharge");
            HoldToGive(_wheelFinal);
            HoldToGive(_final);
            _field.RegisterCallback<PointerMoveEvent>(e => FieldMove(e.localPosition));
            // (an order is given by a finger that was put down here and is lifted here: one that was called off, by a call or the screen's edge, gives none)
            _field.RegisterCallback<PointerDownEvent>(e => { if (e.button == 1 || e.button == 2) return; _fieldBy = e.pointerId; if (ReferenceEquals(e.target, _field)) FieldDown(e.localPosition); });
            _field.RegisterCallback<PointerUpEvent>(e => { if (e.button == 1 || e.button == 2 || _fieldBy != e.pointerId) return; _fieldBy = -1; _field.ReleasePointer(e.pointerId); FieldUp(e.localPosition); });
            // (Unity hands a finger called off on as one lifted: the glass itself says which it was)
            _field.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!CalledOff(e.pointerId)) return;
                e.StopImmediatePropagation();
                PointerCaptureHelper.ReleasePointer(_field.panel, e.pointerId);
                _fieldBy = -1;
                _placed = _dragging = false;
            }, TrickleDown.TrickleDown);
            _field.RegisterCallback<PointerCancelEvent>(e => { if (_fieldBy == e.pointerId) { _fieldBy = -1; _placed = _dragging = false; } });
            HudKit.Show(_field, false);
            _drum = HudKit.Press(_root, "hud-orders", null, () => { if (WheelOpen) WheelCancel(); else { _sticky = true; WheelStart(); } }, "drum");
            var drum = new HudIcon("charge");
            drum.AddToClassList("sector-icon");
            _drum.Add(drum);
            HudKit.Text(_drum, "press-word", W("hud.orders"));
            SlideFrom(_drum);
            HudKit.Show(_drum, false);
        }

        /// <summary>The finger behind a pointer was called off (an incoming call, the screen's edge), not lifted. (Asked of that finger alone: the glass keeps each one's last phase.)</summary>
        private static bool CalledOff(int pointer)
        {
#if ENABLE_INPUT_SYSTEM
            var glass = UnityEngine.InputSystem.Touchscreen.current;
            int finger = pointer - PointerId.touchPointerIdBase;
            return glass != null && finger >= 0 && finger < PointerId.touchPointerCount && finger < glass.touches.Count && glass.touches[finger].phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled;
#else
            return false;
#endif
        }

        // ---- open, aim, give ------------------------------------------------------------------------------------------------------

        private void WheelHeld(bool down)
        {
            if (down) { if (!WheelOpen) { _sticky = false; WheelStart(); } }
            else if (WheelOpen && !_sticky) { if (_sector >= 0 && !_dragging) WheelGive(); else if (!_dragging) WheelCancel(); }
        }

        /// <summary>Opens the wheel where the man played may give orders; false where he may not.</summary>
        public bool WheelStart()
        {
            if (_read == null || !_read.CanCommand || _read.FinalMade || PauseOpen) return false;
            WheelOpen = true;
            _fieldBy = -1;
            _sector = -1;
            _placed = _dragging = false;
            ShapesOpen = false;
            Did("wheel");
            return true;
        }

        public void WheelCancel()
        {
            WheelOpen = false;
            _placed = _dragging = false;
            if (_preview != null) _preview.Hide();
            if (_field != null) HudKit.Show(_field, false);
        }

        /// <summary>Points the wheel along <paramref name="way"/> (screen axes, y down).</summary>
        public void WheelAim(Vector2 way)
        {
            if (way.sqrMagnitude < 1e-4f) return;
            float turn = Mathf.Atan2(way.x, -way.y) / (Mathf.PI * 2f);
            int sector = Mathf.RoundToInt((turn + 1f) * Sectors.Length) % Sectors.Length;
            if (!Offers(Sectors[sector])) return;
            _sector = sector;
        }

        /// <summary>The wheel aimed at the order <paramref name="kind"/> (the proof's walk).</summary>
        public void WheelTo(string kind)
        {
            float turn = Array.IndexOf(Sectors, kind) * Mathf.PI * 2f / Sectors.Length;
            WheelAim(new Vector2(Mathf.Sin(turn), -Mathf.Cos(turn)));
        }

        /// <summary>The next of the shapes the arm may take.</summary>
        public void WheelShape(int step)
        {
            if (_sector < 0 || Sectors[_sector] != "formation") return;
            int at = Array.IndexOf(Shapes, _shape);
            for (int i = 0; i < Shapes.Length; i++)
            {
                at = (at + step + Shapes.Length) % Shapes.Length;
                if (Offered(Shapes[at])) { _shape = Shapes[at]; return; }
            }
        }

        private ArmReading ArmNow()
        {
            if (_read == null) return null;
            foreach (ArmReading arm in _read.Arms) if (arm.Key == _read.Group) return arm;
            return null;
        }

        private bool Offered(string kind)
        {
            ArmReading arm = ArmNow();
            return arm != null && Array.IndexOf(arm.Orders, kind) >= 0;
        }

        private bool Offers(string sector)
        {
            if (sector == "fire") return _read != null && _read.CanFire;
            if (sector != "formation") return Offered(sector);
            foreach (string kind in Shapes) if (Offered(kind)) return true;
            return false;
        }

        /// <summary>Gives the order the wheel points at, and closes it.</summary>
        public void WheelGive()
        {
            if (!WheelOpen) return;
            string sector = _sector >= 0 ? Sectors[_sector] : null;
            if (sector == "fire") SendKey(HostSpec.FireOrderKey);
            else if (sector == "formation" && Offered(_shape))
            {
                if (_placed) SendKey(HostPad.OrderKey(_shape, _placeWay.x, Hacs.Viewer.SimDrawn.Z(_placeWay.y), _placeAt.x, Hacs.Viewer.SimDrawn.Z(_placeAt.y)));   // (the sim's z is the picture's turned round)
                else SendKey(KeyOf(_shape));
            }
            else if (sector != null && sector != "formation" && Offered(sector)) SendKey(KeyOf(sector));
            WheelCancel();
        }

        // ---- the pointer on the open wheel ----------------------------------------------------------------------------------------

        // (as it is drawn: its layout alone leaves out that the wheel is moved half its width to the left, and every order was read 128 to the side of where it stands)
        private Vector2 WheelCentre => _wheel.ChangeCoordinatesTo(_field, new Vector2(WheelOut, WheelOut));

        /// <summary>The order aimed at, or null (the proof's walk).</summary>
        public string WheelAt => WheelOpen && _sector >= 0 ? Sectors[_sector] : null;

        private int _drumBy = -1;
        private Vector2 _drumAt;

        /// <summary>A thumb that slides off the drum has the wheel at once, and gives the order it is lifted on; lifted anywhere else it leaves the wheel open.</summary>
        private void SlideFrom(Button drum)
        {
            drum.RegisterCallback<PointerDownEvent>(e => { _drumBy = e.pointerId; _drumAt = e.position; }, TrickleDown.TrickleDown);
            drum.RegisterCallback<PointerUpEvent>(e => _drumBy = -1, TrickleDown.TrickleDown);
            drum.RegisterCallback<PointerCancelEvent>(e => _drumBy = -1, TrickleDown.TrickleDown);
            drum.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (_drumBy != e.pointerId || WheelOpen || ((Vector2)e.position - _drumAt).magnitude < 14f) return;
                _drumBy = -1;
                _sticky = true;
                if (!WheelStart()) return;
                HudKit.Show(_field, true);
                _fieldBy = e.pointerId;
                _field.CapturePointer(e.pointerId);
            }, TrickleDown.TrickleDown);
        }

        private void FieldMove(Vector2 at)
        {
            if (!WheelOpen) return;
            if (_dragging)
            {
                if (Ground(at, out Vector2 to) && (to - _placeAt).magnitude > 0.8f) _placeWay = (to - _placeAt).normalized;
                return;
            }
            Vector2 way = at - WheelCentre;
            // (past the wheel's edge the pointer is on the field or the list: the order stays)
            if (way.magnitude > WheelIn * 0.5f && way.magnitude < WheelOut * 1.12f) WheelAim(way);
        }

        private void FieldDown(Vector2 at)
        {
            if (!WheelOpen) return;
            float far = (at - WheelCentre).magnitude;
            if (far <= WheelOut * 1.12f) { FieldMove(at); return; }
            if (_sector < 0 || Sectors[_sector] != "formation" || _shape == "form" || !Ground(at, out Vector2 to)) { if (_sticky) WheelCancel(); return; }
            _placed = _dragging = true;
            _placeAt = to;
            _placeWay = Way();
        }

        private void FieldUp(Vector2 at)
        {
            if (!WheelOpen) return;
            if (_dragging) { _dragging = false; WheelGive(); return; }
            float far = (at - WheelCentre).magnitude;
            if (far > WheelOut * 1.12f) return;
            if (far < WheelIn * 0.7f) { WheelCancel(); return; }
            FieldMove(at);
            // (on Formation the shapes are to be picked first)
            if (_sector >= 0 && Sectors[_sector] != "formation") WheelGive();
        }

        /// <summary>Where a point of the screen (this panel's units) lies on the ground, within 120 m; the eye's ray walked to the land.</summary>
        private bool Ground(Vector2 at, out Vector2 ground)
        {
            ground = default;
            LiveWatch watch = Watch;
            Camera cam = watch != null && watch.Viewer != null ? watch.Viewer.ViewCamera : null;
            // (on a phone this screen stands inside the safe area, and the picture fills the glass)
            Rect panel = _root.parent.layout;
            if (cam == null || !(panel.width > 0) || !(panel.height > 0)) return false;
            at += _root.layout.position;
            Ray ray = cam.ScreenPointToRay(new Vector3(at.x / panel.width * cam.pixelWidth, (1f - at.y / panel.height) * cam.pixelHeight, 0f));
            for (float t = 1f; t < 120f; t += 0.4f)
            {
                Vector3 p = ray.origin + ray.direction * t;
                if (p.y > (watch.Pad.Ground != null ? watch.Pad.Ground(p) : 0f)) continue;
                ground = new Vector2(p.x, p.z);
                return true;
            }
            return false;
        }

        /// <summary>The way an order given now goes (the picture's x, z): at the man he is locked on, else as the camera looks (HostPad.OrderSide's own).</summary>
        private Vector2 Way()
        {
            LiveWatch watch = Watch;
            LivePlayer me = _bout != null ? _bout.Player : null;
            Vector2 way = me != null && me.HasFoe ? new Vector2((float)(me.FoeX - _read.X), (float)Hacs.Viewer.SimDrawn.Z((me.FoeZ - _read.Z))) : Vector2.zero;
            if (way.sqrMagnitude < 1e-4f && watch != null && watch.Viewer != null && watch.Viewer.ViewCamera != null)
            {
                Vector3 look = watch.Viewer.ViewCamera.transform.forward;
                way = new Vector2(look.x, look.z);
            }
            return way.sqrMagnitude < 1e-6f ? Vector2.right : way.normalized;
        }

        // ---- each frame -----------------------------------------------------------------------------------------------------------

        private void DrawWheel(LiveWatch watch, LiveJsFrames bout, BattleReading r, bool army)
        {
            if (WheelOpen && (!army || !r.CanCommand || r.FinalMade)) WheelCancel();
            HudKit.Show(_drum, Touch && army && r.CanCommand && !WheelOpen);
            HudKit.Show(_field, WheelOpen);
            HoldFinal();
            StepBack(watch, WheelOpen && _sector >= 0 && Sectors[_sector] == "formation");
            if (!WheelOpen) return;
            ArmReading arm = ArmNow();
            if (arm == null) { WheelCancel(); return; }
            string sector = _sector >= 0 ? Sectors[_sector] : null;
            for (int i = 0; i < Sectors.Length; i++)
            {
                VisualElement face = _sectorWords[i].parent;
                face.EnableInClassList("aimed-at", i == _sector);
                face.style.opacity = Offers(Sectors[i]) ? 1f : 0.3f;
            }
            _wheel.Aimed = _sector;
            HudKit.Set(_sectorWords[7], W(r.HoldingFire ? "order.fireAtWill" : "order.holdFire"));
            HudKit.Set(_wheelArm, W("order.group." + arm.Key) + " " + arm.Fit.ToString(CultureInfo.InvariantCulture));
            HudKit.Set(_wheelSay, sector == null ? W("wheel.choose") : W("wheel." + (sector == "formation" ? "shape" : sector == "fire" ? r.HoldingFire ? "fireAtWill" : "holdFire" : sector)));
            bool shapes = sector == "formation";
            if (shapes && !Offered(_shape)) WheelShape(1);
            HudKit.Show(_wheelShapes, shapes);
            if (shapes)
                foreach (KeyValuePair<string, Button> row in _shapeRows)
                {
                    HudKit.Show(row.Value, Offered(row.Key));
                    row.Value.EnableInClassList("on", row.Key == _shape);
                }
            HudKit.Show(_wheelFinal, r.CanFinalCharge);
            HudKit.Set(_wheelHint, PadDevice.Say(W(shapes ? _onPad ? "wheel.turnPad" : _sticky || Touch ? "wheel.turnTouch" : "wheel.turn" : _onPad ? "wheel.givePad" : _sticky || Touch ? "wheel.giveTouch" : "wheel.give") + (_onPad && _read != null && _read.CanFinalCharge ? "   ·   " + W("pad.finalCharge") : ""), _lang));
            Preview(watch, bout, r, arm, sector);
        }

        private double _zoomWas = double.NaN;

        /// <summary>The camera stands farther back while a formation is aimed, so its places are seen and not only the nearest few; then as it was.</summary>
        private void StepBack(LiveWatch watch, bool on)
        {
            if (on == !double.IsNaN(_zoomWas)) return;
            FollowCam cam = watch.Pad.Follow;
            if (on) { _zoomWas = cam.Zoomed; cam.Zoomed = FollowCam.ZoomMax; }
            else { cam.Zoomed = _zoomWas; _zoomWas = double.NaN; }
        }

        private void Preview(LiveWatch watch, LiveJsFrames bout, BattleReading r, ArmReading arm, string sector)
        {
            FrameBuffer drawn = watch.Viewer.Drawn;
            Func<Vector3, float> land = watch.Pad.Ground;
            float Height(float x, float z) => land != null ? land(new Vector3(x, 0f, z)) : 0f;
            var me = new Vector2((float)r.X, (float)Hacs.Viewer.SimDrawn.Z(r.Z));
            var men = new Vector2((float)arm.X, (float)Hacs.Viewer.SimDrawn.Z(arm.Z));
            Vector2 way = Way();
            _preview.Begin(watch.Viewer.ViewCamera);
            if (sector == "formation")
            {
                Vector2 at = _placed ? _placeAt : me, face = _placed ? _placeWay : way;
                if (_shape != "original" && _shape != "form" && arm.OnFoot > 0)
                {
                    LiveHostData data = CSharpSim.Data;
                    ShapeLayout layout = CommandFns.ShapeLayoutOf(data.Ai, _shape, arm.OnFoot, data.T.Config.Spacing.Foot);
                    // (the sim's left of a way [x, z] is [-z, x]; the picture's y is the sim's z turned round, so there it is (y, -x))
                    Vector2 left = new Vector2(-face.y, face.x) * Hacs.Sim.SimSpace.Side;
                    float front = 0f;
                    foreach (double[] local in layout.Local)
                    {
                        _preview.Man(at + face * (float)local[0] + left * (float)local[1], Height);
                        front = Mathf.Max(front, (float)local[0]);
                    }
                    _preview.Arrow(at + face * (front + 1f), at + face * (front + 3.2f), Height, false);
                }
                else _preview.Ring(at, 2.5f, Height);
            }
            else if (sector == "charge") _preview.Arrow(men, men + way * 14f, Height, true);
            else if (sector == "advance" || sector == "fallback")
            {
                // (the march goes at the middle of their men, or straight back from it: command.js startMarch)
                Vector2 enemy = Enemy(drawn, bout, r) - men;
                Vector2 to = enemy.sqrMagnitude > 1e-4f ? enemy.normalized : way;
                _preview.Arrow(men, men + to * (sector == "advance" ? 9f : -6f), Height, false);
            }
            else if (sector == "rally") _preview.Ring(me, 3.2f, Height);
            else if (sector == "hold") _preview.Ring(men, 3.2f, Height);
            _preview.End();
        }

        private readonly List<GuideMan> _men = new List<GuideMan>();

        private Vector2 Enemy(FrameBuffer drawn, LiveJsFrames bout, BattleReading r)
        {
            if (drawn == null) return Vector2.zero;
            GuideScene.Men(drawn, bout.Fighter, bout.FighterCount, _men);
            int mine = r.Corner == "red" ? 0 : 1, n = 0;
            Vector2 sum = Vector2.zero;
            foreach (GuideMan man in _men) if (man.Corner != mine && man.Up) { sum += man.At; n++; }
            return n > 0 ? sum / n : Vector2.zero;
        }

        // ---- the last charge, once a battle: held, not tapped ---------------------------------------------------------------------

        /// <summary>Seconds its key or button is held before the last charge is given.</summary>
        public const float FinalHold = 0.6f;

        private void HoldToGive(Button b)
        {
            b.RegisterCallback<PointerDownEvent>(e => _finalSince = Time.unscaledTimeAsDouble, TrickleDown.TrickleDown);
            b.RegisterCallback<PointerUpEvent>(e => _finalSince = double.NaN, TrickleDown.TrickleDown);
            b.RegisterCallback<PointerLeaveEvent>(e => _finalSince = double.NaN);
            var filled = new VisualElement { name = "held", pickingMode = PickingMode.Ignore };
            filled.AddToClassList("held");
            b.Insert(0, filled);
        }

        private void HoldFinal()
        {
            if (_finalKey && double.IsNaN(_finalSince)) _finalSince = Time.unscaledTimeAsDouble;
            float share = double.IsNaN(_finalSince) || _read == null || !_read.CanFinalCharge ? 0f : Mathf.Clamp01((float)((Time.unscaledTimeAsDouble - _finalSince) / FinalHold));
            if (share != _finalShare)
            {
                _finalShare = share;
                _final.Q("held").style.width = _wheelFinal.Q("held").style.width = Length.Percent(share * 100f);
            }
            if (share < 1f) return;
            _finalSince = double.NaN;
            _finalKey = false;
            SendKey(HostSpec.FinalChargeKey);
            if (WheelOpen) WheelCancel();
        }

        private bool _finalKey;
        private float _finalShare;
    }

    /// <summary>The wheel's disc: its sectors see-through dark, the one aimed at gold, the hub darker.</summary>
    internal sealed class OrderWheel : VisualElement
    {
        private readonly float _in, _out;
        private readonly int _count;
        private int _aimed = -1;
        public int Aimed { get => _aimed; set { if (_aimed == value) return; _aimed = value; MarkDirtyRepaint(); } }

        public OrderWheel(float inner, float outer, int count)
        {
            _in = inner; _out = outer; _count = count;
            pickingMode = PickingMode.Ignore;
            AddToClassList("wheel");
            style.width = style.height = outer * 2f;
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Painter2D p = mgc.painter2D;
            var c = new Vector2(_out, _out);
            float step = 360f / _count;
            for (int i = 0; i < _count; i++)
            {
                float mid = i * step - 90f, from = mid - step / 2f + 0.8f, to = mid + step / 2f - 0.8f;
                p.fillColor = i == _aimed ? new Color(HudKit.Gold.r, HudKit.Gold.g, HudKit.Gold.b, 0.94f) : new Color(0.047f, 0.043f, 0.035f, 0.76f);
                p.strokeColor = new Color(0.93f, 0.9f, 0.83f, 0.16f);
                p.lineWidth = 1f;
                p.BeginPath();
                p.Arc(c, _out - 1f, Angle.Degrees(from), Angle.Degrees(to));
                p.Arc(c, _in, Angle.Degrees(to), Angle.Degrees(from), ArcDirection.CounterClockwise);
                p.ClosePath();
                p.Fill();
                p.Stroke();
            }
            p.fillColor = new Color(0.047f, 0.043f, 0.035f, 0.9f);
            p.strokeColor = new Color(HudKit.Gold.r, HudKit.Gold.g, HudKit.Gold.b, 0.8f);
            p.BeginPath();
            p.Arc(c, _in - 3f, Angle.Degrees(0f), Angle.Degrees(360f));
            p.Fill();
            p.Stroke();
        }
    }

    /// <summary>
    /// What an order aimed at would do, drawn over the picture where it lies on the ground: a small gold disc where each man would stand, an arrow the way they would go, a ring where
    /// they would gather or stay. Drawn on the screen, not in the scene, so it is the same gold in the sun, in snow and at night, and a far place is never smaller than can be seen.
    /// </summary>
    internal sealed class OrderPreview : VisualElement
    {
        private readonly List<Vector3> _places = new List<Vector3>(), _line = new List<Vector3>();
        private readonly List<int> _ends = new List<int>();
        private Vector3 _tip, _from;
        private bool _arrow, _run;
        private Camera _eye;

        /// <summary>A man's disc on the ground (m), and the least it is drawn (units of the panel).</summary>
        public const float Disc = 0.24f, Least = 2.2f, Most = 13f;

        public OrderPreview()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0;
            generateVisualContent += Draw;
        }

        public void Hide() => HudKit.Show(this, false);

        public void Begin(Camera eye)
        {
            _eye = eye;
            _places.Clear();
            _line.Clear();
            _ends.Clear();
            _arrow = false;
        }

        private static Vector3 On(Vector2 at, Func<float, float, float> ground) => new Vector3(at.x, ground(at.x, at.y) + 0.04f, at.y);

        public void Man(Vector2 at, Func<float, float, float> ground) => _places.Add(On(at, ground));

        public void Ring(Vector2 at, float radius, Func<float, float, float> ground)
        {
            for (int i = 0; i <= 40; i++) _line.Add(On(at + new Vector2(Mathf.Cos(i * Mathf.PI / 20f), Mathf.Sin(i * Mathf.PI / 20f)) * radius, ground));
            _ends.Add(_line.Count);
        }

        /// <summary>The way they would go; <paramref name="run"/>: a charge, drawn double.</summary>
        public void Arrow(Vector2 from, Vector2 to, Func<float, float, float> ground, bool run)
        {
            if ((to - from).sqrMagnitude < 0.01f) return;
            int steps = Mathf.Max(2, Mathf.CeilToInt((to - from).magnitude / 0.8f));
            for (int i = 0; i <= steps; i++) _line.Add(On(Vector2.Lerp(from, to, i / (float)steps), ground));
            _ends.Add(_line.Count);
            _arrow = true;
            _run = run;
            _tip = On(to, ground);
            _from = On(Vector2.Lerp(to, from, Mathf.Min(1f, 1.1f / (to - from).magnitude)), ground);
        }

        public void End()
        {
            HudKit.Show(this, _places.Count > 0 || _line.Count > 0);
            MarkDirtyRepaint();
        }

        private bool Seen(Vector3 world, Rect r, out Vector2 at)
        {
            Vector3 s = _eye.WorldToScreenPoint(world);
            at = new Vector2(s.x / _eye.pixelWidth * r.width, (1f - s.y / _eye.pixelHeight) * r.height);
            return s.z > 0.3f;
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (_eye == null || !(r.width > 0)) return;
            Painter2D p = mgc.painter2D;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            Color dark = new Color(0.1f, 0.06f, 0.02f, 0.75f), gold = HudKit.Gold;
            for (int pass = 0; pass < 2; pass++)
            {
                p.strokeColor = pass == 0 ? dark : gold;
                p.lineWidth = pass == 0 ? 6.5f : 3f;
                int start = 0;
                foreach (int end in _ends)
                {
                    p.BeginPath();
                    bool drawing = false;
                    for (int i = start; i < end; i++)
                    {
                        if (!Seen(_line[i], r, out Vector2 at)) { drawing = false; continue; }
                        if (drawing) p.LineTo(at); else p.MoveTo(at);
                        drawing = true;
                    }
                    p.Stroke();
                    start = end;
                }
                if (_arrow) for (int head = 0; head < (_run ? 2 : 1); head++) Head(p, r, (_from - _tip) * head);
            }
            // (the far ones first: the near lie over them)
            foreach (Vector3 place in _places)
            {
                if (!Seen(place, r, out Vector2 at) || at.x < -20f || at.y < -20f || at.x > r.width + 20f || at.y > r.height + 20f) continue;
                Seen(place + _eye.transform.right * Disc, r, out Vector2 side);
                Vector3 flat = Vector3.ProjectOnPlane(_eye.transform.forward, Vector3.up).normalized;
                Seen(place + flat * Disc, r, out Vector2 deep);
                float wide = Mathf.Clamp(Mathf.Abs(side.x - at.x), Least, Most), tall = Mathf.Clamp(Mathf.Abs(deep.y - at.y), Least * 0.6f, Most * 0.55f);
                Oval(p, at, wide + 1.8f, tall + 1.6f, dark);
                Oval(p, at, wide, tall, gold);
            }
        }

        private void Head(Painter2D p, Rect r, Vector3 back)
        {
            Vector3 way = (_tip - _from).normalized, across = Vector3.Cross(Vector3.up, way) * 0.75f;
            if (!Seen(_tip + back, r, out Vector2 tip) || !Seen(_from + back + across, r, out Vector2 a) || !Seen(_from + back - across, r, out Vector2 b)) return;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(tip);
            p.LineTo(b);
            p.Stroke();
        }

        private static void Oval(Painter2D p, Vector2 at, float wide, float tall, Color colour)
        {
            p.fillColor = colour;
            p.BeginPath();
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI / 7f;
                var v = new Vector2(at.x + Mathf.Cos(a) * wide, at.y + Mathf.Sin(a) * tall);
                if (i == 0) p.MoveTo(v); else p.LineTo(v);
            }
            p.ClosePath();
            p.Fill();
        }
    }
}
