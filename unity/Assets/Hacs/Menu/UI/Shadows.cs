using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The CSS shadows USS has none of (PARITY D12), drawn: a box-shadow as a generated 9-slice texture of a blurred rectangle, and a drop-shadow under an
    /// emblem as a black copy of it one pixel down. The shadow's alpha is the product of two gaussian edges (a box blurred by a gaussian is separable), as a
    /// browser blurs a box-shadow: a blur radius of B is a gaussian of sigma B/2.
    /// </summary>
    public static class Shadows
    {
        /// <summary>boxer.css L2140 `.choice:hover`: `0 14px 34px rgba(0, 0, 0, 0.55)` (the inset gold bar is the card's own, see <see cref="HoverBar"/>).</summary>
        public const float CardBlur = 34f, CardOffsetY = 14f, CardAlpha = 0.55f;

        /// <summary>L2545 `.emblem > i`: `drop-shadow(0 1px 1px rgba(0, 0, 0, 0.45))`.</summary>
        public const float EmblemOffsetY = 1f, EmblemAlpha = 0.45f;

        private static Texture2D _box;

        /// <summary>
        /// The 9-slice texture of the card's shadow, with the card's own box cut out of it (a CSS box-shadow is not drawn under its box, and the card's plate is
        /// drawn first, so the shadow must not darken it): the card is the span from the blur radius in, the shadow the same span moved down by the offset and
        /// blurred. Slices: <see cref="SliceSide"/> left, right and top, <see cref="SliceBottom"/> below (it holds the offset too); the middle is flat.
        /// </summary>
        public static Texture2D Box()
        {
            if (_box != null) return _box;
            float sigma = CardBlur / 2f;
            int blur = Mathf.CeilToInt(CardBlur), offset = Mathf.CeilToInt(CardOffsetY);
            int width = 2 * SliceSide + 8, height = SliceSide + SliceBottom + 8;
            float cardLeft = blur, cardRight = width - blur, cardTop = blur, cardBottom = height - blur - offset;
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                // texture rows run bottom to top; the picture's top is the last row
                float py = height - 1 - y + 0.5f;
                float fy = Edge(py, cardTop + offset, cardBottom + offset, sigma);
                for (int x = 0; x < width; x++)
                {
                    float px = x + 0.5f;
                    bool inCard = px >= cardLeft && px <= cardRight && py >= cardTop && py <= cardBottom;
                    pixels[y * width + x] = new Color(0f, 0f, 0f, inCard ? 0f : CardAlpha * Edge(px, cardLeft, cardRight, sigma) * fy);
                }
            }
            _box = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            _box.SetPixels(pixels);
            _box.Apply();
            return _box;
        }

        /// <summary>The slices, in texture pixels: the blur radius plus two sigma on three sides, and below it the offset more.</summary>
        public static int SliceSide => 2 * Mathf.CeilToInt(CardBlur);
        public static int SliceBottom => SliceSide + Mathf.CeilToInt(CardOffsetY);

        /// <summary>The share of a gaussian edge-blurred span [from, to] that covers the point x (the difference of two error functions).</summary>
        public static float Edge(float x, float from, float to, float sigma)
        {
            float s = sigma * 1.41421356f;
            return 0.5f * (Erf((x - from) / s) - Erf((x - to) / s));
        }

        // Abramowitz and Stegun 7.1.26 (absolute error under 1.5e-7).
        private static float Erf(float x)
        {
            float sign = Mathf.Sign(x), a = Mathf.Abs(x);
            float t = 1f / (1f + 0.3275911f * a);
            float poly = (((((1.061405429f * t - 1.453152027f) * t) + 1.421413741f) * t - 0.284496736f) * t + 0.254829592f) * t;
            return sign * (1f - poly * Mathf.Exp(-a * a));
        }

        /// <summary>
        /// The card's hover shadow as an element to put first in the card: it extends the blur radius beyond the card on each side and the offset below, shows
        /// only while the card is hovered or focused (USS: `.card:hover .shadow`), and takes no pointer.
        /// </summary>
        public static VisualElement CardShadow()
        {
            var shadow = new VisualElement { name = "shadow", pickingMode = PickingMode.Ignore };
            shadow.AddToClassList("shadow");
            shadow.style.position = Position.Absolute;
            shadow.style.left = -CardBlur;
            shadow.style.right = -CardBlur;
            shadow.style.top = -CardBlur;
            shadow.style.bottom = -CardBlur - CardOffsetY;
            shadow.style.backgroundImage = Box();
            shadow.style.unitySliceLeft = SliceSide;
            shadow.style.unitySliceRight = SliceSide;
            shadow.style.unitySliceTop = SliceSide;
            shadow.style.unitySliceBottom = SliceBottom;
            return shadow;
        }

        /// <summary>L2140's `inset 0 -3px 0 var(--gold)`: the gold bar along the card's foot, shown while it is hovered or focused (USS: `.card:hover .hover-bar`).</summary>
        public static VisualElement HoverBar()
        {
            var bar = new VisualElement { name = "hover-bar", pickingMode = PickingMode.Ignore };
            bar.AddToClassList("hover-bar");
            return bar;
        }

        /// <summary>
        /// An emblem cell of the sheet with its drop-shadow: a box of the emblem's size holding a black copy of the emblem one pixel down, then the emblem.
        /// (The 1px blur of the CSS filter is not drawn: at one pixel it is the copy's edge, which bilinear filtering of the cell softens as much.)
        /// </summary>
        public static VisualElement Emblem(Texture2D sheet, Rect uv)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            box.AddToClassList("emblem");
            var shade = new Image { image = sheet, uv = uv, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore, tintColor = new Color(0f, 0f, 0f, EmblemAlpha) };
            shade.AddToClassList("emblem-shade");
            shade.style.top = EmblemOffsetY;
            var emblem = new Image { image = sheet, uv = uv, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            emblem.AddToClassList("emblem-face");
            box.Add(shade);
            box.Add(emblem);
            return box;
        }

        /// <summary>
        /// A picture across a card's top with the card's rounded top corners (L1303 `border-radius: var(--r-plate) var(--r-plate) 0 0`): the picture is the element's
        /// background, scaled to cover (`object-fit: cover`), so the radius clips it; an Image control would draw square corners.
        /// </summary>
        public static VisualElement Picture(Texture2D image, float radius)
        {
            var thumb = new VisualElement { pickingMode = PickingMode.Ignore };
            thumb.AddToClassList("thumb");
            thumb.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);   // object-fit: cover
            thumb.style.borderTopLeftRadius = radius;
            thumb.style.borderTopRightRadius = radius;
            if (image != null) thumb.style.backgroundImage = image;
            return thumb;
        }
    }
}
