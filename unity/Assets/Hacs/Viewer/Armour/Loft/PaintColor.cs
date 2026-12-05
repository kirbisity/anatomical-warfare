using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Hacs.Viewer
{
    /// <summary>
    /// three.js r128's <c>Color</c> (build/three.js :6530-6927, as unity/Tools~/threelite.mjs R128Color has it), the arithmetic of the page's dress
    /// code (wardrobe.js roleColors): r, g, b as doubles, set from a hex number or CSS text, moved by <see cref="MultiplyScalar"/> and
    /// <see cref="Lerp"/>. Checked against Tests/Golden/threelite-w1.json (120 vectors a method), bit for bit.
    /// </summary>
    public sealed class R128Color
    {
        public double R = 1, G = 1, B = 1;

        public R128Color() { }
        public R128Color(double r, double g, double b) { R = r; G = g; B = b; }
        public R128Color(double hex) { SetHex(hex); }

        /// <summary>JS ToInt32: the value truncated, modulo 2^32, as a signed integer (NaN and the infinities 0).</summary>
        public static int ToInt32(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return 0;
            double t = Math.Truncate(x);
            double m = t % 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return unchecked((int)(uint)m);
        }

        public R128Color SetScalar(double scalar) { R = scalar; G = scalar; B = scalar; return this; }

        public R128Color SetHex(double hex)
        {
            int h = ToInt32(Math.Floor(hex));
            R = ((h >> 16) & 255) / 255.0;
            G = ((h >> 8) & 255) / 255.0;
            B = (h & 255) / 255.0;
            return this;
        }

        public R128Color SetRGB(double r, double g, double b) { R = r; G = g; B = b; return this; }

        // (r128 setStyle: rgb() text, #rgb and #rrggbb; hsl() and a colour keyword are not written out, as in threelite.mjs.)
        private static readonly Regex Functional = new Regex(@"^((?:rgb|hsl)a?)\(([^\)]*)\)", RegexOptions.ECMAScript);
        private static readonly Regex RgbInts = new Regex(@"^\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*(?:,\s*(\d*\.?\d+)\s*)?$", RegexOptions.ECMAScript);
        private static readonly Regex RgbPercents = new Regex(@"^\s*(\d+)\%\s*,\s*(\d+)\%\s*,\s*(\d+)\%\s*(?:,\s*(\d*\.?\d+)\s*)?$", RegexOptions.ECMAScript);
        private static readonly Regex HexText = new Regex(@"^\#([A-Fa-f\d]+)$", RegexOptions.ECMAScript);

        public R128Color SetStyle(string style)
        {
            Match m = Functional.Match(style);
            if (m.Success)
            {
                string kind = m.Groups[1].Value, components = m.Groups[2].Value;
                if (kind == "rgb" || kind == "rgba")
                {
                    Match c = RgbInts.Match(components);
                    if (c.Success)
                    {
                        R = Math.Min(255, ParseInt(c.Groups[1].Value)) / 255.0;
                        G = Math.Min(255, ParseInt(c.Groups[2].Value)) / 255.0;
                        B = Math.Min(255, ParseInt(c.Groups[3].Value)) / 255.0;
                        return this;
                    }
                    c = RgbPercents.Match(components);
                    if (c.Success)
                    {
                        R = Math.Min(100, ParseInt(c.Groups[1].Value)) / 100.0;
                        G = Math.Min(100, ParseInt(c.Groups[2].Value)) / 100.0;
                        B = Math.Min(100, ParseInt(c.Groups[3].Value)) / 100.0;
                        return this;
                    }
                }
            }
            else
            {
                m = HexText.Match(style);
                if (m.Success)
                {
                    string hex = m.Groups[1].Value;
                    if (hex.Length == 3)
                    {
                        R = ParseHex("" + hex[0] + hex[0]) / 255.0;
                        G = ParseHex("" + hex[1] + hex[1]) / 255.0;
                        B = ParseHex("" + hex[2] + hex[2]) / 255.0;
                        return this;
                    }
                    if (hex.Length == 6)
                    {
                        R = ParseHex(hex.Substring(0, 2)) / 255.0;
                        G = ParseHex(hex.Substring(2, 2)) / 255.0;
                        B = ParseHex(hex.Substring(4, 2)) / 255.0;
                        return this;
                    }
                }
            }
            if (!string.IsNullOrEmpty(style)) throw new FormatException("R128Color: the colour " + style + " is not written out");
            return this;
        }

        private static double ParseInt(string digits) => double.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
        private static double ParseHex(string digits) => int.Parse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        public R128Color Clone() => new R128Color(R, G, B);
        public R128Color Copy(R128Color color) { R = color.R; G = color.G; B = color.B; return this; }

        /// <summary>r * 255 &lt;&lt; 16 ^ g * 255 &lt;&lt; 8 ^ b * 255 &lt;&lt; 0, as JS evaluates it.</summary>
        public int GetHex() => ToInt32(R * 255) << 16 ^ ToInt32(G * 255) << 8 ^ ToInt32(B * 255);

        public string GetHexString()
        {
            string text = "000000" + HexOf(GetHex());
            return text.Substring(text.Length - 6);
        }

        // (Number.prototype.toString(16): a negative number is its digits with a minus sign.)
        private static string HexOf(int value) => value < 0 ? "-" + ((uint)(-(long)value)).ToString("x", CultureInfo.InvariantCulture) : value.ToString("x", CultureInfo.InvariantCulture);

        public R128Color MultiplyScalar(double s) { R *= s; G *= s; B *= s; return this; }

        public R128Color Lerp(R128Color color, double alpha)
        {
            R += (color.R - R) * alpha;
            G += (color.G - G) * alpha;
            B += (color.B - B) * alpha;
            return this;
        }

        public bool EqualsColor(R128Color c) => c.R == R && c.G == G && c.B == B;
    }
}
