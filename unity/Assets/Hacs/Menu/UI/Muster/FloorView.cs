using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The floor seen from above, as a plain UI panel (painter2D, no 3D): the floor's rectangle, each side's zone shaded in its colour, each man a dot. The
    /// player works it with the pointer: a click places one man of the unit picked on the side picked, a drag fills a box, and in Erase a click takes the man
    /// nearest away. The x of the arena runs left to right (red on the left), z top to bottom. It holds no state of the battle: it asks the
    /// <see cref="MusterSheet"/> and says what was done through <see cref="Changed"/> and <see cref="Refused"/>.
    /// </summary>
    public sealed class FloorView : VisualElement
    {
        private const float Margin = 14f, ClickSlop = 5f, EraseReach = 2.0f;
        private static readonly Color Floor = new Color(0.16f, 0.14f, 0.10f, 1f);
        private static readonly Color Edge = new Color(0.93f, 0.9f, 0.82f, 0.5f);
        private static readonly Color Red = new Color(0.84f, 0.27f, 0.18f, 1f), Blue = new Color(0.3f, 0.51f, 0.85f, 1f);

        private readonly MusterSheet _sheet;
        private bool _dragging;
        private Vector2 _from, _to;

        public FloorView(MusterSheet sheet)
        {
            _sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
            name = "floor";
            style.flexGrow = 1;
            style.minHeight = 240;
            style.backgroundColor = new Color(0.05f, 0.045f, 0.04f, 0.9f);
            generateVisualContent += Draw;
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
        }

        /// <summary>The side the player is placing for ("red" or "blue").</summary>
        public string Corner { get; set; } = "red";

        /// <summary>The unit placed (its key); null: none picked, a click does nothing.</summary>
        public string Unit { get; set; }

        /// <summary>A click takes the man nearest away instead of placing one.</summary>
        public bool Erase { get; set; }

        /// <summary>A click makes the man nearest, on the side picked, that side's general (a custom battle's).</summary>
        public bool Leader { get; set; }

        /// <summary>Men were placed or taken away.</summary>
        public event Action Changed;

        /// <summary>A placing was refused, and why (a word key of <see cref="SetupWords"/>).</summary>
        public event Action<string> Refused;

        // ---- Floor and screen --------------------------------------------------------------------------------------------------------------------

        private float Scale()
        {
            Rect r = contentRect;
            double w = 2 * _sheet.HalfX, h = 2 * _sheet.HalfZ;
            if (w <= 0 || h <= 0) return 1f;
            return (float)Math.Max(0.0001, Math.Min((r.width - 2 * Margin) / w, (r.height - 2 * Margin) / h));
        }

        private Vector2 ToScreen(double x, double z)
        {
            Rect r = contentRect;
            float s = Scale();
            return new Vector2(r.width / 2 + (float)x * s, r.height / 2 + (float)z * s);
        }

        private void ToWorld(Vector2 p, out double x, out double z)
        {
            Rect r = contentRect;
            float s = Scale();
            x = (p.x - r.width / 2) / s;
            z = (p.y - r.height / 2) / s;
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
            foreach (string corner in new[] { "red", "blue" })
            {
                SideZone zone = _sheet.Zone(corner);
                Color tint = corner == "red" ? Red : Blue;
                float on = corner == Corner ? 0.30f : 0.14f;
                Quad(p, ToScreen(zone.MinX, zone.MinZ), ToScreen(zone.MaxX, zone.MaxZ), new Color(tint.r, tint.g, tint.b, on));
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
            float dot = Math.Max(2f, Scale() * 0.55f);
            foreach (string corner in new[] { "red", "blue" })
            {
                Color colour = corner == "red" ? Red : Blue;
                p.fillColor = colour;
                int general = _sheet.General(corner), at = 0;
                foreach (PlacedMan man in _sheet.Men(corner))
                {
                    p.BeginPath();
                    p.Arc(ToScreen(man.X, man.Z), at == general ? dot * 1.8f : dot, Angle.Degrees(0), Angle.Degrees(360));
                    p.Fill();
                    if (at++ == general)
                    {
                        // the general: a gold ring round his dot
                        p.strokeColor = new Color(0.93f, 0.8f, 0.35f);
                        p.lineWidth = 2f;
                        p.BeginPath();
                        p.Arc(ToScreen(man.X, man.Z), dot * 2.4f, Angle.Degrees(0), Angle.Degrees(360));
                        p.Stroke();
                    }
                }
            }
            if (_dragging)
            {
                Color tint = Corner == "red" ? Red : Blue;
                Quad(p, _from, _to, new Color(tint.r, tint.g, tint.b, 0.25f));
            }
        }

        // ---- The pointer -------------------------------------------------------------------------------------------------------------------------

        private void OnDown(PointerDownEvent e)
        {
            if (e.button != 0 && e.button != 1) return;
            _from = _to = new Vector2(e.localPosition.x, e.localPosition.y);
            _dragging = e.button == 0 && !Erase && !Leader && Unit != null;
            if (e.button == 1) EraseAt(_from);
            this.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (!this.HasPointerCapture(e.pointerId) || !_dragging) return;
            _to = new Vector2(e.localPosition.x, e.localPosition.y);
            MarkDirtyRepaint();
        }

        private void OnUp(PointerUpEvent e)
        {
            if (!this.HasPointerCapture(e.pointerId)) return;
            this.ReleasePointer(e.pointerId);
            bool was = _dragging;
            _dragging = false;
            _to = new Vector2(e.localPosition.x, e.localPosition.y);
            if (e.button == 0)
            {
                if (Erase) EraseAt(_to);
                else if (Leader) LeaderAt(_to);
                else if (was && Unit != null)
                {
                    if ((_to - _from).magnitude < ClickSlop) PlaceAt(_to);
                    else FillBox(_from, _to);
                }
            }
            MarkDirtyRepaint();
        }

        private void PlaceAt(Vector2 at)
        {
            ToWorld(at, out double x, out double z);
            if (_sheet.Room(Corner) < 1) { Refused?.Invoke("noRoom"); return; }
            if (!_sheet.Add(Corner, Unit, x, z)) { Refused?.Invoke("outside"); return; }
            Changed?.Invoke();
        }

        private void FillBox(Vector2 a, Vector2 b)
        {
            ToWorld(a, out double x0, out double z0);
            ToWorld(b, out double x1, out double z1);
            if (_sheet.Room(Corner) < 1) { Refused?.Invoke("noRoom"); return; }
            if (_sheet.Fill(Corner, Unit, x0, z0, x1, z1) == 0) { Refused?.Invoke("outside"); return; }
            Changed?.Invoke();
        }

        // The side picked's man nearest the click (within the erasing reach) becomes its general.
        private void LeaderAt(Vector2 at)
        {
            ToWorld(at, out double x, out double z);
            IReadOnlyList<PlacedMan> men = _sheet.Men(Corner);
            int best = -1;
            double nearest = EraseReach * EraseReach;
            for (int i = 0; i < men.Count; i++)
            {
                double dx = men[i].X - x, dz = men[i].Z - z, d = dx * dx + dz * dz;
                if (d <= nearest) { nearest = d; best = i; }
            }
            if (best >= 0 && _sheet.SetGeneral(Corner, best)) Changed?.Invoke();
        }

        private void EraseAt(Vector2 at)
        {
            ToWorld(at, out double x, out double z);
            if (_sheet.Remove("red", x, z, EraseReach) | _sheet.Remove("blue", x, z, EraseReach)) Changed?.Invoke();
        }
    }
}
