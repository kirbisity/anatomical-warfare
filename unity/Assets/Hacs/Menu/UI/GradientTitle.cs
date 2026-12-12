using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The home title as the page paints it (boxer.css L2129): its letters filled with a vertical gradient (<see cref="GoldGradient"/>), a hard 2px shadow under them
    /// and a wide dark glow (`filter: drop-shadow(0 2px 0 rgba(0,0,0,.85)) drop-shadow(0 0 26px rgba(0,0,0,.7))`), each line of a fixed height (`line-height`, which USS
    /// has none of), its tracking at full strength (<see cref="Tracking"/>). USS cannot fill text with a gradient, so each line is its letters drawn once in the glow, once
    /// in the shadow and then <see cref="Bands"/> times, each copy clipped to a band of the line and coloured as the gradient is there.
    /// </summary>
    [UxmlElement]
    public sealed partial class GradientTitle : VisualElement
    {
        /// <summary>The bands a line is cut into: a colour step is a fourteenth of the gradient's range, finer than the eye tells at the title's size.</summary>
        public const int Bands = 14;

        private readonly Label _probe;

        public GradientTitle()
        {
            pickingMode = PickingMode.Ignore;
            style.width = Length.Percent(100);
            _probe = new Label { pickingMode = PickingMode.Ignore };
            _probe.AddToClassList("title-text");
            _probe.style.position = Position.Absolute;
            _probe.style.visibility = Visibility.Hidden;
            _probe.style.whiteSpace = WhiteSpace.NoWrap;
            Add(_probe);
        }

        /// <summary>The width of <paramref name="text"/> set at the given size and tracking (what the balance of the lines is worked from).</summary>
        public float Measure(string text, float fontSize, float trackingEm, FontDefinition? font)
        {
            _probe.style.fontSize = fontSize;
            if (font.HasValue) _probe.style.unityFontDefinition = font.Value; else _probe.style.unityFontDefinition = StyleKeyword.Null;
            return _probe.MeasureTextSize(Tracking.Apply(text, trackingEm, fontSize), 0f, MeasureMode.Undefined, 0f, MeasureMode.Undefined).x;
        }

        /// <summary>Draws <paramref name="lines"/> (already broken) at the size, line-height (a multiple of the size), tracking and indent (em, on the first line) given.</summary>
        public void Set(IReadOnlyList<string> lines, float fontSize, float lineHeight, float trackingEm, float indentEm, FontDefinition? font)
        {
            for (int i = childCount - 1; i >= 0; i--) if (this[i] != _probe) this[i].RemoveFromHierarchy();
            float height = fontSize * lineHeight;
            for (int k = 0; k < lines.Count; k++)
            {
                var line = new VisualElement { pickingMode = PickingMode.Ignore };
                line.style.height = height;
                line.style.width = Length.Percent(100);
                string text = Tracking.Apply(lines[k], trackingEm, fontSize);
                float indent = k == 0 ? indentEm * fontSize : 0f;

                // under: the glow (a wide dark blur), then the hard shadow two pixels down
                Label glow = Text(text, fontSize, font, indent, new Color(0f, 0f, 0f, 0.7f), height);
                glow.style.textShadow = new TextShadow { offset = Vector2.zero, blurRadius = 26f, color = new Color(0f, 0f, 0f, 0.7f) };
                line.Add(glow);
                Label shadow = Text(text, fontSize, font, indent, new Color(0f, 0f, 0f, 0.85f), height);
                shadow.style.translate = new Translate(0f, 2f);
                line.Add(shadow);

                // over: the letters in bands, each coloured as the gradient is at its height (the gradient runs over all the lines)
                float band = height / Bands;
                for (int b = 0; b < Bands; b++)
                {
                    var (r, g, bl) = GoldGradient.Band(k, lines.Count, b, Bands);
                    var clip = new VisualElement { pickingMode = PickingMode.Ignore };
                    clip.style.position = Position.Absolute;
                    clip.style.left = 0f;
                    clip.style.right = 0f;
                    clip.style.top = b * band;
                    clip.style.height = band + (b < Bands - 1 ? 0.5f : 0f);   // (a half pixel over: no hairline between bands)
                    clip.style.overflow = Overflow.Hidden;
                    Label letters = Text(text, fontSize, font, indent, new Color(r / 255f, g / 255f, bl / 255f, 1f), height);
                    letters.style.top = -b * band;
                    clip.Add(letters);
                    line.Add(clip);
                }
                Add(line);
            }
        }

        private static Label Text(string text, float fontSize, FontDefinition? font, float indent, Color colour, float height)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("title-text");
            label.style.position = Position.Absolute;
            label.style.left = 0f;
            label.style.right = 0f;
            label.style.top = 0f;
            label.style.height = height;
            label.style.paddingLeft = indent;
            label.style.fontSize = fontSize;
            label.style.color = colour;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            if (font.HasValue) label.style.unityFontDefinition = font.Value;
            return label;
        }
    }
}
