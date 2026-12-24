using Hacs.Menu;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>A pad's button drawn (<see cref="PadGlyphs"/> says what): no picture files, so it is sharp at any size, and another make of pad is a line of the table.</summary>
    public sealed class PadGlyph : VisualElement
    {
        private static readonly Color Ground = new Color(0.07f, 0.065f, 0.055f, 0.96f);
        private readonly float _size;
        private readonly Label _letter;
        private PadPicture _picture;

        public PadGlyph(PadKey key, PadFamily family, float size = 22f)
        {
            _size = size;
            pickingMode = PickingMode.Ignore;
            AddToClassList("pad-glyph");
            style.height = size;
            style.flexShrink = 0;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            style.marginRight = 5;
            _letter = new Label { pickingMode = PickingMode.Ignore };
            _letter.style.marginLeft = _letter.style.marginRight = _letter.style.marginTop = _letter.style.marginBottom = 0;
            _letter.style.paddingLeft = _letter.style.paddingRight = _letter.style.paddingTop = _letter.style.paddingBottom = 0;
            _letter.style.unityTextAlign = TextAnchor.MiddleCenter;
            _letter.style.unityFontStyleAndWeight = FontStyle.Bold;
            Add(_letter);
            generateVisualContent += Draw;
            Set(key, family);
        }

        public void Set(PadKey key, PadFamily family)
        {
            _picture = PadGlyphs.Of(key, family);
            bool drawn = _picture.Mark.Length > 2;
            bool wide = _picture.Shape == PadShape.Shoulder || _picture.Shape == PadShape.Trigger;
            style.width = wide ? _size * 1.5f : _picture.Shape == PadShape.Small ? _size * 1.15f : _size;
            _letter.text = drawn ? "" : _picture.Mark;
            _letter.style.fontSize = Mathf.Round(_size * (wide ? 0.5f : _picture.Shape == PadShape.Stick ? 0.46f : 0.6f));
            _letter.style.color = Hex(_picture.Colour);
            MarkDirtyRepaint();
        }

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        private static void Round(Painter2D p, Vector2 at, float radius)
        {
            p.BeginPath();
            p.Arc(at, radius, Angle.Degrees(0), Angle.Degrees(360));
            p.ClosePath();
        }

        private static void Plate(Painter2D p, Rect r, float top, float foot)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + top, r.yMin));
            p.LineTo(new Vector2(r.xMax - top, r.yMin));
            p.ArcTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMin + top), top);
            p.LineTo(new Vector2(r.xMax, r.yMax - foot));
            p.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - foot, r.yMax), foot);
            p.LineTo(new Vector2(r.xMin + foot, r.yMax));
            p.ArcTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMax - foot), foot);
            p.LineTo(new Vector2(r.xMin, r.yMin + top));
            p.ArcTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + top, r.yMin), top);
            p.ClosePath();
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            if (r.width < 2f || r.height < 2f) return;
            Painter2D p = context.painter2D;
            Color ink = Hex(_picture.Colour);
            p.fillColor = Ground;
            p.strokeColor = ink;
            p.lineWidth = Mathf.Max(1.4f, _size * 0.075f);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            float line = p.lineWidth;
            var inner = new Rect(r.xMin + line, r.yMin + line, r.width - 2 * line, r.height - 2 * line);
            Vector2 mid = r.center;
            float h = _size / 2f;
            switch (_picture.Shape)
            {
                case PadShape.Round:
                    Round(p, mid, h - line);
                    p.Fill();
                    p.Stroke();
                    Mark(p, mid, h * 0.42f);
                    break;
                case PadShape.Stick:
                    Round(p, mid, h - line);
                    p.Fill();
                    p.Stroke();
                    // (pressed in: an arrow head over the cap)
                    p.fillColor = ink;
                    p.BeginPath();
                    p.MoveTo(new Vector2(mid.x - h * 0.24f, r.yMin));
                    p.LineTo(new Vector2(mid.x + h * 0.24f, r.yMin));
                    p.LineTo(new Vector2(mid.x, r.yMin + h * 0.34f));
                    p.ClosePath();
                    p.Fill();
                    break;
                case PadShape.Shoulder:
                {
                    var bar = new Rect(inner.xMin, inner.yMin + h * 0.22f, inner.width, inner.height - h * 0.34f);
                    Plate(p, bar, bar.height * 0.48f, h * 0.16f);
                    p.Fill();
                    p.Stroke();
                    break;
                }
                case PadShape.Trigger:
                    Plate(p, inner, inner.height * 0.5f, h * 0.2f);
                    p.Fill();
                    p.Stroke();
                    break;
                case PadShape.Small:
                {
                    var small = new Rect(inner.xMin, inner.yMin + h * 0.12f, inner.width, inner.height - h * 0.24f);
                    Plate(p, small, h * 0.55f, h * 0.55f);
                    p.Fill();
                    p.Stroke();
                    Mark(p, mid, h * 0.36f);
                    break;
                }
                default:
                    Cross(p, mid, h - line, ink);
                    break;
            }
        }

        // The cross, the arm that is meant filled.
        private void Cross(Painter2D p, Vector2 mid, float reach, Color ink)
        {
            float arm = reach * 0.36f;
            var at = new[]
            {
                new Vector2(-arm, -reach), new Vector2(arm, -reach), new Vector2(arm, -arm), new Vector2(reach, -arm), new Vector2(reach, arm), new Vector2(arm, arm),
                new Vector2(arm, reach), new Vector2(-arm, reach), new Vector2(-arm, arm), new Vector2(-reach, arm), new Vector2(-reach, -arm), new Vector2(-arm, -arm),
            };
            p.BeginPath();
            for (int i = 0; i < at.Length; i++) if (i == 0) p.MoveTo(mid + at[i]); else p.LineTo(mid + at[i]);
            p.ClosePath();
            p.Fill();
            p.Stroke();
            if (_picture.Way == PadWay.None) return;
            Vector2 way = _picture.Way == PadWay.Up ? Vector2.down : _picture.Way == PadWay.Down ? Vector2.up : _picture.Way == PadWay.Left ? Vector2.left : Vector2.right;   // (y goes down)
            var side = new Vector2(way.y, way.x);
            p.fillColor = ink;
            p.BeginPath();
            p.MoveTo(mid + way * reach + side * arm);
            p.LineTo(mid + way * reach - side * arm);
            p.LineTo(mid + way * arm - side * arm);
            p.LineTo(mid + way * arm + side * arm);
            p.ClosePath();
            p.Fill();
        }

        private void Mark(Painter2D p, Vector2 c, float s)
        {
            switch (_picture.Mark)
            {
                case "cross":
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-s, -s)); p.LineTo(c + new Vector2(s, s));
                    p.MoveTo(c + new Vector2(s, -s)); p.LineTo(c + new Vector2(-s, s));
                    p.Stroke();
                    break;
                case "circle":
                    Round(p, c, s);
                    p.Stroke();
                    break;
                case "square":
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-s, -s)); p.LineTo(c + new Vector2(s, -s)); p.LineTo(c + new Vector2(s, s)); p.LineTo(c + new Vector2(-s, s));
                    p.ClosePath();
                    p.Stroke();
                    break;
                case "triangle":
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(0, -s * 1.15f)); p.LineTo(c + new Vector2(s * 1.05f, s * 0.75f)); p.LineTo(c + new Vector2(-s * 1.05f, s * 0.75f));
                    p.ClosePath();
                    p.Stroke();
                    break;
                case "menu":
                    p.BeginPath();
                    for (int i = -1; i <= 1; i++) { p.MoveTo(c + new Vector2(-s, i * s * 0.75f)); p.LineTo(c + new Vector2(s, i * s * 0.75f)); }
                    p.Stroke();
                    break;
                case "view":
                    foreach (Vector2 off in new[] { new Vector2(-s * 0.35f, -s * 0.35f), new Vector2(s * 0.35f, s * 0.35f) })
                    {
                        float half = s * 0.62f;
                        p.BeginPath();
                        p.MoveTo(c + off + new Vector2(-half, -half)); p.LineTo(c + off + new Vector2(half, -half)); p.LineTo(c + off + new Vector2(half, half)); p.LineTo(c + off + new Vector2(-half, half));
                        p.ClosePath();
                        p.Fill();
                        p.Stroke();
                    }
                    break;
            }
        }
    }
}
