using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The four L-shaped corner marks of a plate (boxer.css --corners): 1px arms of --corner-len, set --corner-in from each edge,
    /// in the element's resolved `color` (the page's --corner: gilt at 0.55 by default; 0.8 on the title block, the gold on hover).
    /// Defaults are the page's :root values; length and inset are the per-plate --corner-len and --corner-in.
    /// </summary>
    [UxmlElement]
    public partial class CornerBrackets : VisualElement
    {
        private const float DefaultLength = 12f;
        private const float DefaultInset = 5f;
        private const float Thickness = 1f;

        public CornerBrackets()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
            RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
        }

        [UxmlAttribute] public float length { get; set; } = DefaultLength;
        [UxmlAttribute] public float inset { get; set; } = DefaultInset;

        /// <summary>The marks grow to `hoverLength` while the pointer is on `plate` or it has focus (`.choice:hover { --corner-len: 24px }`).</summary>
        public void GrowOn(VisualElement plate, float hoverLength)
        {
            float rest = length;
            plate.RegisterCallback<PointerEnterEvent>(_ => Grow(hoverLength));
            plate.RegisterCallback<FocusInEvent>(_ => Grow(hoverLength));
            plate.RegisterCallback<PointerLeaveEvent>(_ => Grow(rest));
            plate.RegisterCallback<FocusOutEvent>(_ => Grow(rest));
        }

        private void Grow(float to)
        {
            length = to;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            Painter2D p = mgc.painter2D;
            p.fillColor = resolvedStyle.color;
            float left = r.xMin + inset, right = r.xMax - inset;
            float top = r.yMin + inset, bottom = r.yMax - inset;
            // horizontal arm, then vertical arm, at each corner
            Bar(p, left, top, length, Thickness);
            Bar(p, left, top, Thickness, length);
            Bar(p, right - length, top, length, Thickness);
            Bar(p, right - Thickness, top, Thickness, length);
            Bar(p, left, bottom - Thickness, length, Thickness);
            Bar(p, left, bottom - length, Thickness, length);
            Bar(p, right - length, bottom - Thickness, length, Thickness);
            Bar(p, right - Thickness, bottom - length, Thickness, length);
        }

        private static void Bar(Painter2D p, float x, float y, float w, float h)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x, y));
            p.LineTo(new Vector2(x + w, y));
            p.LineTo(new Vector2(x + w, y + h));
            p.LineTo(new Vector2(x, y + h));
            p.ClosePath();
            p.Fill();
        }
    }
}
