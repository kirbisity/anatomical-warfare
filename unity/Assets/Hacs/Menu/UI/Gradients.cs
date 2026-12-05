using UnityEngine;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// CSS gradients as textures, because USS has none: a small texture stretched over an element is the same picture as the
    /// gradient over its box (the ellipse's radii are fractions of the box, so they stretch with it). Colours are blended
    /// premultiplied, as CSS does.
    /// </summary>
    public static class Gradients
    {
        /// <summary>`linear-gradient(180deg, ...)`: stops (position 0..1, colour) from top to bottom.</summary>
        public static Texture2D Vertical((float At, Color Color)[] stops) =>
            Bake(1, 256, (u, v) => Blend(stops, v));

        /// <summary>
        /// `radial-gradient(ellipse ... at cx cy, ...)` with radii rx, ry as fractions of the box (so `90% 80%` is 0.9, 0.8): stops by the
        /// distance in radii. Pass farthest-corner radii (half the box from the centre, times root 2) for the CSS default extent.
        /// </summary>
        public static Texture2D Radial(float cx, float cy, float rx, float ry, (float At, Color Color)[] stops) =>
            Bake(128, 128, (u, v) => Blend(stops, Mathf.Sqrt(Mathf.Pow((u - cx) / rx, 2f) + Mathf.Pow((v - cy) / ry, 2f))));

        /// <summary>
        /// `radial-gradient(ellipse at 50% 36%, rgba(var(--pit), 0.45), rgba(var(--pit), 0.86))` (boxer.css L2624): the ground every screen
        /// but the home has over the backdrop. The home's is its own (L2625).
        /// </summary>
        public static Texture2D ScreenGround() =>
            Radial(0.5f, 0.36f, 0.5f * Mathf.Sqrt(2f), 0.64f * Mathf.Sqrt(2f),
                new[] { (0f, new Color(12 / 255f, 11 / 255f, 9 / 255f, 0.45f)), (1f, new Color(12 / 255f, 11 / 255f, 9 / 255f, 0.86f)) });

        /// <summary>Frees a baked texture (they are not owned by any asset).</summary>
        public static void Release(Texture2D texture)
        {
            if (texture == null) return;
            if (Application.isPlaying) Object.Destroy(texture);
            else Object.DestroyImmediate(texture);
        }

        private static Texture2D Bake(int width, int height, System.Func<float, float, Color> colorAt)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    // texture rows run bottom to top; CSS positions run top to bottom
                    pixels[y * width + x] = colorAt((x + 0.5f) / width, 1f - (y + 0.5f) / height);
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static Color Blend((float At, Color Color)[] stops, float t)
        {
            if (t <= stops[0].At) return stops[0].Color;
            for (int i = 1; i < stops.Length; i++)
            {
                if (t > stops[i].At) continue;
                float f = (t - stops[i - 1].At) / (stops[i].At - stops[i - 1].At);
                Color a = stops[i - 1].Color, b = stops[i].Color;
                float alpha = Mathf.Lerp(a.a, b.a, f);
                if (alpha <= 0f) return new Color(0f, 0f, 0f, 0f);
                // premultiplied blend, then back
                return new Color(
                    Mathf.Lerp(a.r * a.a, b.r * b.a, f) / alpha, Mathf.Lerp(a.g * a.a, b.g * b.a, f) / alpha, Mathf.Lerp(a.b * a.a, b.b * b.a, f) / alpha, alpha);
            }
            return stops[stops.Length - 1].Color;
        }
    }
}
