using System;

namespace Hacs.Menu
{
    /// <summary>The sizes every screen but the home shares (boxer.css `.screen`, `.screen-head`, `.screen-body`), as functions of the panel size: pure, so they are tested.</summary>
    public static class ScreenLayout
    {
        /// <summary>The screen's padding on each side (`.screen` L279: 16px).</summary>
        public const float Padding = 16f;

        /// <summary>The gap between a screen's head and its body (`.screen` L279 clamp(14px, 3vh, 28px); 12px on a phone, L400).</summary>
        public static float Gap(float width, float height) =>
            Breakpoints.Narrow(width, height) ? 12f : Clamp(14f, 0.03f * height, 28f);

        /// <summary>The screen-head's top padding: room for the Back button above the title on a phone (L393: 40px), else none.</summary>
        public static float HeadPaddingTop(float width, float height) => Breakpoints.Narrow(width, height) ? 40f : 0f;

        /// <summary>The screen-head and screen-body's width: `min(980px, 100%)` of the screen's content (L280, L285).</summary>
        public static float BodyWidth(float width) => Math.Min(980f, width - 2f * Padding);

        /// <summary>A head's title size (`.screen-head h1`, L2116: clamp(34px, 5vw, 62px)).</summary>
        public static float TitleSize(float width) => Clamp(34f, 0.05f * width, 62f);

        /// <summary>The half rules either side of the title: `clamp(28px, 8vw, 120px)` wide, 26px on a phone (L2117, L2120).</summary>
        public static float FlankWidth(float width, float height) =>
            Breakpoints.Narrow(width, height) ? 26f : Clamp(28f, 0.08f * width, 120f);

        /// <summary>The space between a half rule and the title (L2118: clamp(10px, 1.6vw, 22px)).</summary>
        public static float FlankGap(float width) => Clamp(10f, 0.016f * width, 22f);

        private static float Clamp(float min, float preferred, float max) => Math.Max(min, Math.Min(preferred, max));
    }
}
