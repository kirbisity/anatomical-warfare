using System;

namespace Hacs.Menu
{
    /// <summary>
    /// The home title's gradient text (boxer.css L2129: `linear-gradient(180deg, #fbe7ab 0%, #e3bd63 42%, #b8892f 100%)` with `background-clip: text`), which USS cannot
    /// clip to letters: the title is drawn as bands of its own letters, each in the gradient's colour at its height (GradientTitle.cs). Pure, so the colours are tested.
    /// </summary>
    public static class GoldGradient
    {
        private static readonly (float At, byte R, byte G, byte B)[] Stops = { (0f, 0xfb, 0xe7, 0xab), (0.42f, 0xe3, 0xbd, 0x63), (1f, 0xb8, 0x89, 0x2f) };

        /// <summary>The colour (0..255 per channel) at <paramref name="t"/> of the title's height (0 top, 1 bottom).</summary>
        public static (float R, float G, float B) At(float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            for (int i = 1; i < Stops.Length; i++)
            {
                if (t > Stops[i].At) continue;
                var a = Stops[i - 1];
                var b = Stops[i];
                float f = (t - a.At) / (b.At - a.At);
                return (a.R + (b.R - a.R) * f, a.G + (b.G - a.G) * f, a.B + (b.B - a.B) * f);
            }
            var last = Stops[Stops.Length - 1];
            return (last.R, last.G, last.B);
        }

        /// <summary>
        /// The colour of band <paramref name="band"/> of <paramref name="bands"/> on line <paramref name="line"/> of <paramref name="lines"/>: the gradient runs over the
        /// whole block of lines, taken at the band's middle.
        /// </summary>
        public static (float R, float G, float B) Band(int line, int lines, int band, int bands) =>
            At((line + (band + 0.5f) / bands) / lines);
    }
}
