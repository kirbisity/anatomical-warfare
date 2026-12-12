using System;

namespace Hacs.Menu
{
    /// <summary>
    /// A war's own screen's grid (boxer.css L2674-2676 `.choices.levels.branch-battles`: `repeat(auto-fit, minmax(200px, 250px))`, `justify-content: center`;
    /// two `1fr` columns on a phone), as functions of the panel size and the number of battles: pure, so they are tested.
    /// </summary>
    public static class WarLayout
    {
        public const float TrackMin = 200f, TrackMax = 250f;

        /// <summary>The columns: as many 200px tracks as the grid holds, but auto-fit drops the empty ones, so never more than the battles; two on a phone.</summary>
        public static int Columns(float width, float height, int battles)
        {
            if (Breakpoints.Narrow(width, height)) return 2;
            float gap = LevelsLayout.Gap(width, height);
            int fit = Math.Max(1, (int)Math.Floor((LevelsLayout.GridWidth(width) + gap) / (TrackMin + gap)));
            return Math.Max(1, Math.Min(fit, battles));
        }

        /// <summary>A card's width: a track grows to 250px at most (the grid is then centred); on a phone the two columns share the grid.</summary>
        public static float CardWidth(float width, float height, int battles)
        {
            float gap = LevelsLayout.Gap(width, height);
            int columns = Columns(width, height, battles);
            float share = (LevelsLayout.GridWidth(width) - gap * (columns - 1)) / columns;
            return Breakpoints.Narrow(width, height) ? share : Math.Min(TrackMax, share);
        }

        /// <summary>The width of the block of tracks, which is centred (CSS grid centres its tracks as a block; the last row starts at the block's left).</summary>
        public static float BlockWidth(float width, float height, int battles)
        {
            int columns = Columns(width, height, battles);
            return columns * CardWidth(width, height, battles) + (columns - 1) * LevelsLayout.Gap(width, height);
        }

        /// <summary>The info button's size and inset (L1294: 32px, 10px from the corner; 28px and 6px on a phone, L1315).</summary>
        public static float InfoSize(float width, float height) => Breakpoints.Narrow(width, height) ? 28f : 32f;
        public static float InfoInset(float width, float height) => Breakpoints.Narrow(width, height) ? 6f : 10f;
    }
}
