using System;

namespace Hacs.Menu
{
    /// <summary>The Battle Mode screen's grid of cards (boxer.css `.choices.levels`), as functions of the panel size: pure, so they are tested.</summary>
    public static class LevelsLayout
    {
        /// <summary>The space between cards (L290: 10px; 8px on a phone, L1308).</summary>
        public static float Gap(float width, float height) => Breakpoints.Narrow(width, height) ? 8f : 10f;

        /// <summary>The grid's width: the body's, to `max-width: 1120px` (L290).</summary>
        public static float GridWidth(float width) => Math.Min(ScreenLayout.BodyWidth(width), 1120f);

        /// <summary>
        /// The number of columns: `repeat(auto-fill, minmax(200px, 1fr))` (L290) fits as many 200px tracks and gaps as the grid holds,
        /// at least one; two on a phone (L1308).
        /// </summary>
        public static int Columns(float width, float height)
        {
            if (Breakpoints.Narrow(width, height)) return 2;
            float gap = Gap(width, height);
            return Math.Max(1, (int)Math.Floor((GridWidth(width) + gap) / (200f + gap)));
        }

        /// <summary>A card's width: the grid's tracks are equal (`1fr`).</summary>
        public static float CardWidth(float width, float height)
        {
            int columns = Columns(width, height);
            return (GridWidth(width) - Gap(width, height) * (columns - 1)) / columns;
        }

        /// <summary>The tutorial card spans two columns (L2643), one on a phone (L2659); never more than the grid has.</summary>
        public static int TutorialSpan(float width, float height) =>
            Breakpoints.Narrow(width, height) ? 1 : Math.Min(2, Columns(width, height));

        /// <summary>A card's padding (L291: 14px; 10px on a phone, L1309).</summary>
        public static float CardPadding(float width, float height) => Breakpoints.Narrow(width, height) ? 10f : 14f;

        /// <summary>A card's kicker letter-spacing in em (L1840: 0.14em; 0.06em on a phone, L1313).</summary>
        public static float KickerTracking(float width, float height) => Breakpoints.Narrow(width, height) ? 0.06f : 0.14f;

        /// <summary>The war's count pill's letter-spacing in em (L2667: 0.1em; 0.06em on a phone, L2670).</summary>
        public static float CountTracking(float width, float height) => Breakpoints.Narrow(width, height) ? 0.06f : 0.1f;

        /// <summary>A card's picture is 16:9 across the card inside its border (L1303: `width: calc(100% + 2 * pad)`, `aspect-ratio: 16 / 9`; L1311 on a phone).</summary>
        public static float ThumbHeight(float cardWidth) => (cardWidth - 2f) * 9f / 16f;
    }
}
