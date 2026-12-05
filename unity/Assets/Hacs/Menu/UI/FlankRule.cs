using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// A half rule that stands beside a screen's title (boxer.css --flank-l and --flank-r, h1::before and ::after): a 1px line that
    /// fades in from its outer end, and a 7px lozenge at its inner end, in the element's resolved `color`. The element's width and
    /// height (clamp(28px, 8vw, 120px) by 9px) are set by the screen (ScreenLayout); `inner` is the side of the title it is on.
    /// </summary>
    [UxmlElement]
    public partial class FlankRule : VisualElement
    {
        private const float LozengeSize = 7f;
        private const float LineInset = 13f;   // the line is `100% - 13px` long, ending at the lozenge

        private readonly Gradient _fade = new Gradient();

        public FlankRule()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
            RegisterCallback<GeometryChangedEvent>(_ => MarkDirtyRepaint());
        }

        /// <summary>True for the rule on the title's right: its lozenge is on its left.</summary>
        [UxmlAttribute] public bool right { get; set; }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            Color color = resolvedStyle.color;
            float y = r.center.y;
            // the line runs from the outer end (transparent) to the lozenge side (the colour)
            float outer = right ? r.xMax : r.xMin;
            float inner = right ? r.xMin + LineInset : r.xMax - LineInset;
            _fade.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(color.a, 1f) });

            Painter2D p = mgc.painter2D;
            p.lineWidth = 1f;
            p.strokeGradient = _fade;
            p.BeginPath();
            p.MoveTo(new Vector2(outer, y));
            p.LineTo(new Vector2(inner, y));
            p.Stroke();

            // the lozenge sits at the inner end of the box
            float cx = right ? r.xMin + LozengeSize / 2f : r.xMax - LozengeSize / 2f, h = LozengeSize / 2f;
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(cx, y - h));
            p.LineTo(new Vector2(cx + h, y));
            p.LineTo(new Vector2(cx, y + h));
            p.LineTo(new Vector2(cx - h, y));
            p.ClosePath();
            p.Fill();
        }
    }
}
