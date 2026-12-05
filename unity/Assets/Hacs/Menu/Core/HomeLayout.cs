using System;

namespace Hacs.Menu
{
    /// <summary>The home screen's sizes that boxer.css sets with clamp() of the viewport (vw, vh), and its text rules: pure, so they are tested.</summary>
    public static class HomeLayout
    {
        private static readonly string[] Roman = { "I", "II", "III", "IV" };
        private static readonly string[] Ideographic = { "一", "二", "三", "四" };

        /// <summary>The gap between the head and the body (`.screen` gap: clamp(14px, 3vh, 28px); 12px on a phone; `.home` gap 6px on a phone on its side, boxer.css L2515).</summary>
        public static float ScreenGap(float width, float height) =>
            Breakpoints.VeryShort(width, height) ? 6f : Breakpoints.Narrow(width, height) ? 12f : Clamp(14f, 0.03f * height, 28f);

        /// <summary>The title's font size (`.home .screen-head h1`): by width on a phone and in the usual window, by height in a short one (clamp(28px, 7vh, 36px) on its side, boxer.css L2518).</summary>
        public static float TitleSize(float width, float height)
        {
            if (Breakpoints.VeryShort(width, height)) return Clamp(28f, 0.07f * height, 36f);
            if (Breakpoints.Narrow(width, height)) return Clamp(30f, 0.094f * width, 40f);
            if (Breakpoints.Short(width, height)) return Clamp(34f, 0.084f * height, 62f);
            return Clamp(38f, 0.053f * width, 80f);
        }

        /// <summary>The line under the title's font size (`.home .screen-head .lede`).</summary>
        public static float LedeSize(float width, float height) =>
            Breakpoints.Narrow(width, height) ? 15f : Clamp(18f, 0.019f * width, 25f);

        /// <summary>The title block's side padding (`.home .screen-head .titles`: clamp(18px, 4vw, 54px); 14px on a phone).</summary>
        public static float TitlePaddingX(float width, float height) =>
            Breakpoints.Narrow(width, height) ? 14f : Clamp(18f, 0.04f * width, 54f);

        /// <summary>The length of the title block's corner marks (`--corner-len`: 26px; 18px on a phone).</summary>
        public static float TitleCornerLength(float width, float height) => Breakpoints.Narrow(width, height) ? 18f : 26f;

        /// <summary>The plate kickers' letter-spacing in em (0.14em; 0.07em on a phone, boxer.css L2277).</summary>
        public static float KickerTracking(float width, float height) => Breakpoints.Narrow(width, height) ? 0.07f : 0.14f;

        /// <summary>A plate's number (`counter(plate, upper-roman)`; `cjk-ideographic` in Chinese) for the plate at `index` (0-based).</summary>
        public static string Numeral(int index, Lang lang) => (lang == Lang.Zh ? Ideographic : Roman)[index];

        /// <summary>
        /// `text-wrap: balance` for the title, which is two lines here: the break at the space nearest the middle of the text.
        /// Text with no space (Chinese) is returned as it is.
        /// </summary>
        public static string Balanced(string text)
        {
            int best = -1;
            for (int i = 0; i < text.Length; i++)
                if (text[i] == ' ' && (best < 0 || Math.Abs(i - text.Length / 2f) < Math.Abs(best - text.Length / 2f))) best = i;
            return best < 0 ? text : text.Substring(0, best) + "\n" + text.Substring(best + 1);
        }

        private static float Clamp(float min, float preferred, float max) => Math.Max(min, Math.Min(preferred, max));
    }
}
