using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// An icon of icons.json drawn as strokes (uiicons.js: 24 viewBox, round caps and joins, no fill), in the element's resolved
    /// `color`. icon="emblem" draws the book's device instead, in its own gold. Scales like an SVG: the viewBox is fitted to the
    /// content rect (centred, aspect kept) and the stroke width scales with it.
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
                Color gold = Color.white;
                ColorUtility.TryParseHtmlString(emblem.Stroke, out gold);
                float scale = Mathf.Min(r.width, r.height) / emblem.ViewBox;
                Vector2 origin = Origin(r, emblem.ViewBox, scale);
                foreach (EmblemShape shape in emblem.Shapes)
                {
                    Color c = gold;
                    c.a *= shape.Opacity ?? 1f;
                    // the emblem's SVG sets no linejoin, so the default miter applies
                    Stroke(mgc, shape.Commands, origin, scale, shape.StrokeWidth ?? emblem.StrokeWidth, c, LineJoin.Miter);
                }
                return;
            }

            IReadOnlyList<PathCommand> commands = set.Commands(_icon);
            if (commands == null) return;
            float s = Mathf.Min(r.width, r.height) / IconSet.ViewBox;
            Stroke(mgc, commands, Origin(r, IconSet.ViewBox, s), s, set.StrokeWidth(_icon), resolvedStyle.color, LineJoin.Round);
        }

        // preserveAspectRatio xMidYMid meet: the box is centred in the content rect.
        private static Vector2 Origin(Rect r, float viewBox, float scale) =>
            new Vector2(r.x + (r.width - viewBox * scale) / 2f, r.y + (r.height - viewBox * scale) / 2f);

        private static void Stroke(MeshGenerationContext mgc, IReadOnlyList<PathCommand> commands, Vector2 origin, float scale,
            float width, Color color, LineJoin join)
        {
            Painter2D p = mgc.painter2D;
            p.strokeColor = color;
            p.lineWidth = width * scale;
            p.lineCap = LineCap.Round;
            p.lineJoin = join;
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
            p.Stroke();
        }

        private static Vector2 Pt(Vector2 origin, float scale, float x, float y) => new Vector2(origin.x + x * scale, origin.y + y * scale);
    }
}
