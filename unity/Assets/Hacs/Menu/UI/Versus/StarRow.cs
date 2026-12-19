using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// A fighter's rating as five stars, drawn as shapes (Painter2D) rather than the glyphs U+2605/U+2606: none of the menu's bundled fonts holds them (the Plex and
    /// Cormorant faces lack them; only Noto Serif SC has them, and it is not the menu's text face), so text stars would show as tofu. Lit stars are filled, the rest
    /// outlined, as the web's ★★★☆☆.
    /// </summary>
    public sealed class StarRow : VisualElement
    {
        public const int Count = 5;
        private const float Size = 14f, Gap = 2f;
        private static readonly Color LitColour = new Color(0.93f, 0.86f, 0.7f), UnlitColour = new Color(0.75f, 0.72f, 0.66f, 0.7f);
        private int _lit;

        public StarRow()
        {
            name = "star-row";
            pickingMode = PickingMode.Ignore;
            style.width = Count * Size + (Count - 1) * Gap;
            style.height = Size;
            style.flexShrink = 0;
            style.display = DisplayStyle.None;
            generateVisualContent += Draw;
        }

        /// <summary>The stars lit (0 to 5).</summary>
        public int Stars => _lit;

        /// <summary>Shows <paramref name="stars"/> lit of five (1 to 5); 0 hides the row (an unrated fighter).</summary>
        public void Show(int stars)
        {
            _lit = Mathf.Clamp(stars, 0, Count);
            style.display = _lit == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            MarkDirtyRepaint();
        }

        /// <summary>The ten corners of a five-pointed star in a box of <paramref name="size"/> at (x, y): point up, the inner radius 0.4 of the outer.</summary>
        public static Vector2[] Outline(float x, float y, float size)
        {
            var points = new Vector2[10];
            float r = size / 2f, cx = x + r, cy = y + r * 1.05f;
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI * (-0.5f + i / 5f);
                float radius = i % 2 == 0 ? r : r * 0.4f;
                points[i] = new Vector2(cx + Mathf.Cos(angle) * radius, cy + Mathf.Sin(angle) * radius);
            }
            return points;
        }

        private void Draw(MeshGenerationContext context)
        {
            if (_lit == 0) return;
            Painter2D painter = context.painter2D;
            for (int i = 0; i < Count; i++)
            {
                Vector2[] corners = Outline(i * (Size + Gap), 0f, Size);
                painter.BeginPath();
                painter.MoveTo(corners[0]);
                for (int k = 1; k < corners.Length; k++) painter.LineTo(corners[k]);
                painter.ClosePath();
                if (i < _lit)
                {
                    painter.fillColor = LitColour;
                    painter.Fill();
                }
                else
                {
                    painter.strokeColor = UnlitColour;
                    painter.lineWidth = 1f;
                    painter.lineJoin = LineJoin.Round;
                    painter.Stroke();
                }
            }
        }
    }
}
