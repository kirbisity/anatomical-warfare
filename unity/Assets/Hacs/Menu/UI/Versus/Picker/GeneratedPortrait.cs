using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// A portrait made for a fighter the sheets do not hold (one kept, pasted, adjusted or made: the web draws him live from his inputs, portraits.js; the menu has
    /// no live drawing). A bust in his faction's colour, the shade of the clothes taken from his name so that two such men differ, and his initial under it.
    /// </summary>
    public sealed class GeneratedPortrait : VisualElement
    {
        private Color _tone = new Color(0.5f, 0.5f, 0.5f);
        private readonly Label _initial;

        public GeneratedPortrait()
        {
            name = "generated-portrait";
            pickingMode = PickingMode.Ignore;
            style.backgroundColor = new Color(0.15f, 0.13f, 0.11f, 1f);
            generateVisualContent += Draw;
            _initial = new Label { pickingMode = PickingMode.Ignore };
            _initial.style.position = Position.Absolute;
            _initial.style.left = 0;
            _initial.style.right = 0;
            _initial.style.bottom = 4;
            _initial.style.unityTextAlign = TextAnchor.MiddleCenter;
            _initial.style.color = new Color(0.93f, 0.86f, 0.7f);
            _initial.style.fontSize = 22;
            Add(_initial);
        }

        /// <summary>Makes him: the name his initial and his shade come from, and the colour of his people (null: none known).</summary>
        public void Show(string title, string colour, float width)
        {
            style.width = width;
            style.height = width * 380f / 300f;
            string text = string.IsNullOrEmpty(title) ? "?" : title.Trim();
            int hash = 17;
            foreach (char c in text) hash = unchecked(hash * 31 + c);
            float shade = (hash & 0xff) / 255f;
            Color people = PickerStyle.Parse(colour, new Color(0.45f, 0.4f, 0.35f));
            _tone = Color.Lerp(people, new Color(0.35f + 0.3f * shade, 0.3f, 0.3f + 0.3f * (1f - shade)), 0.35f);
            _initial.text = text.Length > 0 ? char.ToUpperInvariant(text[0]).ToString() : "?";
            _initial.style.fontSize = width * 0.22f;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect box = contentRect;
            if (box.width < 1f || box.height < 1f) return;
            Painter2D painter = context.painter2D;
            float cx = box.width * 0.5f, unit = box.width;
            // the shoulders (a rounded slab rising from the foot), then the neck and the head
            painter.fillColor = _tone;
            painter.BeginPath();
            painter.MoveTo(new Vector2(cx - unit * 0.42f, box.height));
            painter.LineTo(new Vector2(cx - unit * 0.42f, box.height * 0.72f));
            painter.BezierCurveTo(new Vector2(cx - unit * 0.42f, box.height * 0.6f), new Vector2(cx - unit * 0.2f, box.height * 0.58f), new Vector2(cx, box.height * 0.58f));
            painter.BezierCurveTo(new Vector2(cx + unit * 0.2f, box.height * 0.58f), new Vector2(cx + unit * 0.42f, box.height * 0.6f), new Vector2(cx + unit * 0.42f, box.height * 0.72f));
            painter.LineTo(new Vector2(cx + unit * 0.42f, box.height));
            painter.ClosePath();
            painter.Fill();
            painter.fillColor = new Color(0.8f, 0.66f, 0.55f);
            painter.BeginPath();
            painter.Arc(new Vector2(cx, box.height * 0.36f), unit * 0.2f, 0f, 360f);
            painter.Fill();
            painter.fillColor = new Color(_tone.r * 0.6f, _tone.g * 0.6f, _tone.b * 0.6f);
            painter.BeginPath();
            painter.Arc(new Vector2(cx, box.height * 0.33f), unit * 0.21f, 180f, 360f);
            painter.Fill();
        }
    }
}
