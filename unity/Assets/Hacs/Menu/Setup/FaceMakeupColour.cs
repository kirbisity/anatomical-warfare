using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hacs.Menu.Setup
{
    /// <summary>What the shader takes, worked out from a makeup and the skin it goes on (makeupValues): colours [r, g, b] in the atlas's terms, numbers flat.</summary>
    public sealed class MakeupValues
    {
        public bool Worn;
        /// <summary>blush, shadow, crease, lip, liner, contour, highlight, paleBase: each a colour over the skin, scaled so the atlas's neutral grey is the skin.</summary>
        public Dictionary<string, double[]> Colours = new Dictionary<string, double[]>();
        /// <summary>cover, finish, pale, under, highlight, contour, blush, blushRow, blushOut, blushSize, blushLift, shadow, reach, smoke, lower, shimmer, metal, liner, wing, linerLower, lashes, brow, lip, gloss, gradient, over.</summary>
        public Dictionary<string, double> Numbers = new Dictionary<string, double>();
    }

    /// <summary>
    /// A makeup's colour fitted to the skin (src/facecustom/makeup.js makeupColour, makeupValues, makeupPaintAt, MAKEUP_COLOUR): the maths that turns a look and a skin tone
    /// into final colours and strengths. Pure doubles, no engine types, so the head's paint and shader read the results.
    /// </summary>
    public static class FaceMakeupColour
    {
        // ---- MAKEUP_COLOUR ----------------------------------------------------------------------------------------------

        /// <summary>The skin the colours are given for (skintones.js medium), by its relative luminance.</summary>
        public const string ReferenceSkin = "#c58c64";
        public const double NudeWidth = 0.3, VividWidth = 0.35, RatioLow = 0.25, RatioHigh = 1.5, Deeper = 1, Fairer = 0.25, Richer = 0.2;
        public const double BlushShareLow = 0.6, BlushShareHigh = 1.6;
        public const string LinerColour = "#140f10", PaleColour = "#efe6e4";
        public const double ContourDepth = 0.72, ContourCool = 0.06, HighlightLift = 1.28, PaleMost = 0.8;
        /// <summary>How far each colour follows the skin's depth.</summary>
        public const double AdaptBlush = 1, AdaptLip = 0.85, AdaptShadow = 0.7, AdaptCrease = 0.55;

        /// <summary>The atlas grey a colour is scaled against (photoface.js: what the photo maps hold).</summary>
        public const double Neutral = 0.45;

        // ---- colour spaces ----------------------------------------------------------------------------------------------

        private static double Clamp(double v, double min, double max) => Math.Min(max, Math.Max(min, v));

        /// <summary>'#rrggbb' as [r, g, b] in 0..1 (a bad text reads as black).</summary>
        public static double[] Rgb(string hex)
        {
            string clean = FaceMakeup.HexOf(hex) ?? "#000000";
            var rgb = new double[3];
            for (int i = 0; i < 3; i++) rgb[i] = int.Parse(clean.Substring(1 + i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return rgb;
        }

        /// <summary>[r, g, b] in 0..1 as '#rrggbb' (clamped, rounded).</summary>
        public static string HexOf(double[] rgb)
        {
            string s = "#";
            for (int i = 0; i < 3; i++) s += ((int)FaceJs.Round(Clamp(rgb[i], 0, 1) * 255)).ToString("x2", CultureInfo.InvariantCulture);
            return s;
        }

        /// <summary>Relative luminance (the hex's own values, as the game's colours are used).</summary>
        public static double Luminance(double[] rgb) => 0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2];

        private static double[] ToHsl(double[] c)
        {
            double r = c[0], g = c[1], b = c[2];
            double top = Math.Max(r, Math.Max(g, b)), low = Math.Min(r, Math.Min(g, b));
            double l = (top + low) / 2;
            if (top == low) return new[] { 0, 0, l };
            double d = top - low;
            double s = l > 0.5 ? d / (2 - top - low) : d / (top + low);
            double h = top == r ? (g - b) / d + (g < b ? 6 : 0) : top == g ? (b - r) / d + 2 : (r - g) / d + 4;
            return new[] { h / 6, s, l };
        }

        private static double[] FromHsl(double[] c)
        {
            double h = c[0], s = c[1], l = c[2];
            if (s == 0) return new[] { l, l, l };
            double q = l < 0.5 ? l * (1 + s) : l + s - l * s;
            double p = 2 * l - q;
            double Channel(double t)
            {
                double k = ((t % 1) + 1) % 1;
                if (k < 1.0 / 6) return p + (q - p) * 6 * k;
                if (k < 1.0 / 2) return q;
                if (k < 2.0 / 3) return p + (q - p) * (2.0 / 3 - k) * 6;
                return p;
            }
            return new[] { Channel(h + 1.0 / 3), Channel(h), Channel(h - 1.0 / 3) };
        }

        // ---- the fit ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// A makeup colour fitted to a skin (makeupColour): <paramref name="hex"/> as chosen for the reference skin, <paramref name="adapt"/> how far its kind follows the skin,
        /// <paramref name="skin"/> the skin it goes on. Made deeper or lighter as a whole (channels in proportion) by the skin's luminance against the reference's, as far as
        /// <paramref name="adapt"/> and its nearness to a nude allow; saturation raised on a deeper skin. [r, g, b] in 0..1.
        /// </summary>
        public static double[] Fit(string hex, double adapt, string skin)
        {
            double[] rgb = Rgb(hex);
            double[] reference = ToHsl(Rgb(ReferenceSkin));
            double[] own = ToHsl(rgb);
            double ratio = Clamp(Luminance(Rgb(skin)) / Luminance(Rgb(ReferenceSkin)), RatioLow, RatioHigh);
            double lightGap = (own[2] - reference[2]) / NudeWidth, vividGap = Math.Max(0, own[1] - reference[1]) / VividWidth;
            double follow = adapt * Math.Exp(-(lightGap * lightGap)) * Math.Exp(-(vividGap * vividGap));
            double scale = Math.Pow(ratio, follow * (ratio < 1 ? Deeper : Fairer));
            double[] hsl = ToHsl(new[] { rgb[0] * scale, rgb[1] * scale, rgb[2] * scale });
            double deeper = 1 - ratio;
            double saturation = Clamp(hsl[1] * (1 + Richer * follow * (deeper > 0 ? deeper : deeper * 0.5)), 0, 1);
            double[] back = FromHsl(new[] { hsl[0], saturation, Clamp(hsl[2], 0, 1) });
            return new[] { Clamp(back[0], 0, 1), Clamp(back[1], 0, 1), Clamp(back[2], 0, 1) };
        }

        /// <summary>
        /// Everything the shader takes, from a makeup and the skin it goes on (makeupValues): the colours in the atlas's terms (a colour over the skin, scaled so
        /// <paramref name="neutral"/> is the skin), the numbers flat.
        /// </summary>
        public static MakeupValues Values(FaceMakeup makeup, string skin, double neutral = Neutral)
        {
            makeup.Resolve(out Dictionary<string, double> n, out Dictionary<string, string> c);
            double[] skinRaw = Rgb(skin);
            var skinRgb = new[] { Math.Max(skinRaw[0], 0.02), Math.Max(skinRaw[1], 0.02), Math.Max(skinRaw[2], 0.02) };
            double[] Relative(double[] rgb) => new[] { rgb[0] * neutral / skinRgb[0], rgb[1] * neutral / skinRgb[1], rgb[2] * neutral / skinRgb[2] };
            double[] FitRel(string hex, double adapt) => Relative(Fit(hex, adapt, skin));

            var deep = new double[3];
            for (int ch = 0; ch < 3; ch++) deep[ch] = skinRaw[ch] * ContourDepth * (1 + (ch == 2 ? ContourCool : ch == 0 ? -ContourCool : 0));
            double[] paleRgb = Rgb(PaleColour);
            var paleFull = new double[3];
            for (int ch = 0; ch < 3; ch++) paleFull[ch] = skinRgb[ch] + (paleRgb[ch] - skinRgb[ch]) * PaleMost;

            // A blush is a sheer pigment over the skin, laid as its colour's ratio to the skin's. A deep skin has very little blue, and a pink's ratio to it is then
            // mostly blue: the flush came out lilac. So the ratio's blue is held to the pigment's own share of its green, and its green to half way (in ratio) to its red.
            double[] pigment = Fit(c["blush.colour"], AdaptBlush, skin);
            double[] over = Relative(pigment);
            double green = Math.Min(over[1], over[0] * Math.Sqrt(pigment[1] / Math.Max(pigment[0], 1e-3)));
            double[] blush = { over[0], green, Math.Min(over[2], green * pigment[2] / Math.Max(pigment[1], 1e-3)) };

            double metal = n["shadow.metal"];
            double lift = neutral * HighlightLift;
            var v = new MakeupValues { Worn = makeup.Worn };
            v.Colours["blush"] = blush;
            // (A metal keeps its colour on every skin: gold is gold.)
            v.Colours["shadow"] = FitRel(c["shadow.colour"], AdaptShadow * (1 - metal));
            v.Colours["crease"] = FitRel(c["shadow.crease"], AdaptCrease * (1 - metal));
            v.Colours["lip"] = FitRel(c["lip.colour"], AdaptLip);
            v.Colours["liner"] = Relative(Rgb(LinerColour));
            v.Colours["contour"] = Relative(deep);
            v.Colours["highlight"] = new[] { lift * 1.02, lift, lift * 0.97 };
            v.Colours["paleBase"] = Relative(paleFull);

            // (A sheer layer shows more on a fair skin than on a deep one: laid by the skin's depth against the reference's, within the blush share.)
            double skinDepth = Math.Sqrt(Luminance(Rgb(ReferenceSkin)) / Math.Max(Luminance(skinRgb), 1e-3));
            double blushAmount = n["blush.amount"] * Clamp(skinDepth, BlushShareLow, BlushShareHigh);
            var o = v.Numbers;
            o["cover"] = n["base.cover"]; o["finish"] = n["base.finish"]; o["pale"] = n["base.pale"];
            o["under"] = n["conceal.under"]; o["highlight"] = n["conceal.highlight"]; o["contour"] = n["contour.amount"];
            o["blush"] = blushAmount; o["blushRow"] = n["blush.row"]; o["blushOut"] = n["blush.out"]; o["blushSize"] = n["blush.size"]; o["blushLift"] = n["blush.lift"];
            o["shadow"] = n["shadow.amount"]; o["reach"] = n["shadow.reach"]; o["smoke"] = n["shadow.smoke"]; o["lower"] = n["shadow.lower"]; o["shimmer"] = n["shadow.shimmer"]; o["metal"] = metal;
            o["liner"] = n["liner.amount"]; o["wing"] = n["liner.wing"]; o["linerLower"] = n["liner.lower"]; o["lashes"] = n["lashes.amount"]; o["brow"] = n["brow.fill"];
            o["lip"] = n["lip.amount"]; o["gloss"] = n["lip.gloss"]; o["gradient"] = n["lip.gradient"]; o["over"] = n["lip.over"];
            return v;
        }

        /// <summary>
        /// A crowd's head, painted per vertex (makeupPaintAt): the makeup's broad strokes on one vertex's colour at its atlas place (u, v): the pale base, blush, the shadow round the
        /// eye and the lip; no liner, sheen or glitter. <paramref name="rgb"/> the vertex's colour, <paramref name="skin"/> the skin. Returns the new colour.
        /// </summary>
        public static double[] PaintAt(double[] rgb, double u, double v, MakeupValues values, string skin, double eyeU, double eyeRow, double eyeHalfU, double eyeHalfV, double mouthRow, double neutral = Neutral)
        {
            if (!values.Worn) return rgb;
            Dictionary<string, double> n = values.Numbers;
            double[] skinRgb = Rgb(skin);
            double[] Absolute(double[] relative) => new[] { relative[0] * skinRgb[0] / neutral, relative[1] * skinRgb[1] / neutral, relative[2] * skinRgb[2] / neutral };
            double side = Math.Abs(u - 0.5) * 2, row = 1 - v;
            double Bump(double dx, double dy, double rx, double ry) => Math.Exp(-((dx / rx) * (dx / rx) + (dy / ry) * (dy / ry)));
            double[] Mix(double[] a, double[] b, double t)
            {
                double k = Clamp(t, 0, 1);
                return new[] { a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k, a[2] + (b[2] - a[2]) * k };
            }
            double[] o = Mix(rgb, Absolute(values.Colours["paleBase"]), n["pale"] * Bump(side, row - 0.55, 0.36, 0.3));
            o = Mix(o, Absolute(values.Colours["blush"]), 0.6 * n["blush"] * Bump(side - n["blushOut"] * 2, row - n["blushRow"], n["blushSize"] * 3, n["blushSize"] * 1.6));
            o = Mix(o, Absolute(values.Colours["crease"]), 0.8 * n["shadow"] * Bump(side - eyeU * 2, row - eyeRow, eyeHalfU * 3, eyeHalfV * (2 + 2 * n["reach"])));
            o = Mix(o, Absolute(values.Colours["lip"]), n["lip"] * Bump(side, row - mouthRow, 0.1, 0.022));
            return o;
        }
    }
}
