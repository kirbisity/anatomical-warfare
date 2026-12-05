using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The rule under a screen's title (boxer.css --rule-mask, .titles::after): two 1px half rules either side of a centred diamond,
    /// in the element's resolved `color` (the page's gold). The element's width and height (240 x 9; the title page's wide=true is
    /// 520 x 11) and its opacity (0.85; 1 on the title page) are set in USS. Normal: half rules of 50% - 10px, a 7px diamond.
    /// Wide: half rules of 50% - 12px, a 9px diamond.
    /// </summary>
    [UxmlElement]
    public partial class DiamondRule : VisualElement
    {
        private const float HalfRuleInset = 10f;
        private const float WideHalfRuleInset = 12f;
        private const float DiamondSize = 7f;
        private const float WideDiamondSize = 9f;
        private const float Thickness = 1f;

        public DiamondRule()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
            RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
        }

        [UxmlAttribute] public bool wide { get; set; }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            Painter2D p = mgc.painter2D;
            p.fillColor = resolvedStyle.color;

            float half = Mathf.Max(0f, r.width * 0.5f - (wide ? WideHalfRuleInset : HalfRuleInset));
            float y = r.center.y - Thickness / 2f;            Rectangle(p, r.xMin, y, half, Thickness);
            Rectangle(p, r.xMax - half, y, half, Thickness);

            // the 9-unit lozenge M4.5 0 L9 4.5 L4.5 9 L0 4.5 z, scaled to the diamond's size, centred
            float size = wide ? WideDiamondSize : DiamondSize;
            float cx = r.center.x, cy = r.center.y, h = size / 2f;
            p.BeginPath();
            p.MoveTo(new Vector2(cx, cy - h));
            p.LineTo(new Vector2(cx + h, cy));
            p.LineTo(new Vector2(cx, cy + h));
            p.LineTo(new Vector2(cx - h, cy));
            p.ClosePath();
            p.Fill();
        }

        private static void Rectangle(Painter2D p, float x, float y, float w, float h)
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
