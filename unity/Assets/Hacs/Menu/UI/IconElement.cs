using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// An icon of icons.json drawn as strokes with the set's shared style (uiicons.js: viewBox, fill, linecap, linejoin and default
    /// stroke width), in the element's resolved `color` when the style's stroke is currentColor. icon="emblem" draws the book's
    /// device instead, in its own gold and linecap. Scales like an SVG: the viewBox is fitted to the content rect (centred, aspect
    /// kept) and the stroke width scales with it.
    /// </summary>
    [UxmlElement]
    public partial class IconElement : VisualElement
    {
        private string _icon = "";

        /// <summary>The icon set every IconElement draws from; the router assigns it once the data is loaded.</summary>
        public static IconSet Icons { get; set; }

        public IconElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        [UxmlAttribute]
        public string icon
        {
            get => _icon;
            set
            {
                _icon = value ?? "";
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext mgc)
        {
            IconSet set = Icons;
            if (set == null || string.IsNullOrEmpty(_icon)) return;
            Rect r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;

            if (_icon == "emblem")
            {
                Emblem emblem = set.Emblem;
                if (emblem == null) return;
                Color gold = Paint(emblem.Stroke, resolvedStyle.color).GetValueOrDefault();
                float scale = Mathf.Min(r.width, r.height) / emblem.ViewBox;
                Vector2 origin = Origin(r, emblem.ViewBox, scale);
                foreach (EmblemShape shape in emblem.Shapes)
                {
                    Color c = gold;
                    c.a *= shape.Opacity ?? 1f;
                    // the emblem's SVG sets fill='none' (icons.json does not carry it) and no linejoin, so the default miter applies
                    Stroke(mgc, shape.Commands, origin, scale, shape.StrokeWidth ?? emblem.StrokeWidth, c, null, emblem.LineCap, null);
                }
                return;
            }

            IReadOnlyList<PathCommand> commands = set.Commands(_icon);
            if (commands == null) return;
            IconStyle style = set.Style;
            float s = Mathf.Min(r.width, r.height) / style.ViewBox;
            Color current = resolvedStyle.color;
            Stroke(mgc, commands, Origin(r, style.ViewBox, s), s, set.StrokeWidth(_icon), Paint(style.Stroke, current).GetValueOrDefault(),
                Paint(style.Fill, current), style.LineCap, style.LineJoin);
        }

        // An SVG paint: "none" is null, "currentColor" the element's colour, else #rrggbb.
        private static Color? Paint(string value, Color current)
        {
            if (value == "none") return null;
            if (value == "currentColor") return current;
            return ColorUtility.TryParseHtmlString(value, out Color c) ? c : (Color?)null;
        }

        // preserveAspectRatio xMidYMid meet: the box is centred in the content rect.
        private static Vector2 Origin(Rect r, float viewBox, float scale) =>
            new Vector2(r.x + (r.width - viewBox * scale) / 2f, r.y + (r.height - viewBox * scale) / 2f);

        // SVG's initial values stand for a missing or unknown linecap (butt) and linejoin (miter).
        private static LineCap Cap(string value) => value == "round" ? LineCap.Round : LineCap.Butt;

        private static LineJoin Join(string value) => value == "round" ? LineJoin.Round : value == "bevel" ? LineJoin.Bevel : LineJoin.Miter;

        private static void Stroke(MeshGenerationContext mgc, IReadOnlyList<PathCommand> commands, Vector2 origin, float scale,
            float width, Color color, Color? fill, string cap, string join)
        {
            Painter2D p = mgc.painter2D;
            p.strokeColor = color;
            p.lineWidth = width * scale;
            p.lineCap = Cap(cap);
            p.lineJoin = Join(join);
            p.BeginPath();
            foreach (PathCommand c in commands)
            {
                float[] a = c.Args;
                switch (c.Op)
                {
                    case 'M': p.MoveTo(Pt(origin, scale, a[0], a[1])); break;
                    case 'L': p.LineTo(Pt(origin, scale, a[0], a[1])); break;
                    case 'C': p.BezierCurveTo(Pt(origin, scale, a[0], a[1]), Pt(origin, scale, a[2], a[3]), Pt(origin, scale, a[4], a[5])); break;
                    case 'Q': p.QuadraticCurveTo(Pt(origin, scale, a[0], a[1]), Pt(origin, scale, a[2], a[3])); break;
                    case 'Z': p.ClosePath(); break;
                }
            }
            if (fill.HasValue)
            {
                p.fillColor = fill.Value;
                p.Fill();
            }
            p.Stroke();
        }

        private static Vector2 Pt(Vector2 origin, float scale, float x, float y) => new Vector2(origin.x + x * scale, origin.y + y * scale);
    }
}
