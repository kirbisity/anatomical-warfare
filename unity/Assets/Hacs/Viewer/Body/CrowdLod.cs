using System;

namespace Hacs.Viewer
{
    /// <summary>How a crowd man is drawn this frame (crowdlod.js chooseDraw's `draw`): kept between frames for the hysteresis.</summary>
    public struct CrowdDraw
    {
        public bool Culled, Far, Shadow;
    }

    /// <summary>A view budget tier's pose bands (viewbudget.js VIEW_BUDGET[tier].pose and fallenEvery).</summary>
    public sealed class PoseBudget
    {
        /// <summary>Bands best first: a man at or over <see cref="Px"/>[i] px tall is posed every <see cref="Every"/>[i] frames; the last band from 0.</summary>
        public readonly double[] Px;
        public readonly int[] Every;
        public readonly int FallenEvery;

        public PoseBudget(double[] px, int[] every, int fallenEvery) { Px = px; Every = every; FallenEvery = fallenEvery; }

        /// <summary>VIEW_BUDGET.high (the desk's tier).</summary>
        public static readonly PoseBudget High = new PoseBudget(new double[] { 80, 36, 16, 0 }, new[] { 1, 2, 3, 4 }, 3);
        public static readonly PoseBudget Medium = new PoseBudget(new double[] { 90, 40, 18, 0 }, new[] { 1, 2, 3, 5 }, 4);
        public static readonly PoseBudget Low = new PoseBudget(new double[] { 100, 50, 24, 0 }, new[] { 1, 2, 4, 6 }, 6);
    }

    /// <summary>
    /// The JS renderer's rules for what of a man is drawn, and how often he is posed, ported as they stand (pure decisions, no drawing):
    /// <list type="bullet">
    /// <item>main.js rebuildViews (:716-760): a fight of more than <see cref="CrowdDrawing"/> fighters draws each side's lead (muster.js leadOf,
    ///   the side's first man) in full and the rest as a crowd: the crowd's skin (lowDetail), shared by men of one shape (the template the
    ///   replay records, bodyrecord.mjs crowdTemplates), his far body past <see cref="LodDistance"/>.</item>
    /// <item>crowdlod.js pastLimit and chooseDraw, with CROWD_VIEW's distances (crowdview.js :37-57).</item>
    /// <item>viewbudget.js screenScale, screenPx, poseEvery, poseDue, and main.js poseNowFor (:2067-2081): a man posed as often as his height
    ///   on the screen asks.</item>
    /// </list>
    /// </summary>
    public static class CrowdLod
    {
        /// <summary>main.js CROWD_DRAWING: a fight of more than this many fighters draws all but each side's lead as a crowd.</summary>
        public const int CrowdDrawing = 8;

        // crowdview.js CROWD_VIEW
        public const double LodDistance = 12, LodMargin = 1.5, FallenLodDistance = 6, ShadowDistance = 20, FallenShadowDistance = 7, CullRadius = 4.5;

        /// <summary>Whether a fight of <paramref name="fighters"/> men is drawn as a crowd.</summary>
        public static bool Crowded(int fighters) => fighters > CrowdDrawing;

        /// <summary>muster.js leadOf(fighters, corner, 0): the side's first man (-1: nobody on that side).</summary>
        public static int LeadOf(IFrameSource source, int corner)
        {
            for (int i = 0; i < source.FighterCount; i++) if (source.Fighter(i).Corner == corner) return i;
            return -1;
        }

        /// <summary>crowdlod.js pastLimit: once past, a distance stays past until it is <paramref name="margin"/> inside the limit.</summary>
        public static bool PastLimit(double distance, bool wasPast, double limit, double margin) => distance > (wasPast ? limit - margin : limit);

        /// <summary>
        /// crowdlod.js chooseDraw with CROWD_VIEW: <paramref name="distance"/> pelvis to camera (m), <paramref name="fallen"/> down or out,
        /// <paramref name="safe"/> one of the men always drawn in full, <paramref name="inView"/> his sphere (<see cref="CullRadius"/>) meets the
        /// camera's view, <paramref name="inShadow"/> it meets the shadow camera's.
        /// </summary>
        /// <param name="reach">So many times the limit his far body is taken at (<see cref="FarReach"/>); 1: the page's.</param>
        public static void ChooseDraw(ref CrowdDraw draw, double distance, bool fallen, bool safe, bool inView, bool inShadow, double reach = 1)
        {
            draw.Culled = !safe && !inView;
            draw.Far = !safe && PastLimit(distance, draw.Far, reach * (fallen ? FallenLodDistance : LodDistance), LodMargin);
            double shadowLimit = fallen ? FallenShadowDistance : ShadowDistance;
            draw.Shadow = safe || (inShadow && !PastLimit(distance, !draw.Shadow, shadowLimit, LodMargin));
        }

        /// <summary>viewbudget.js screenScale: pixels one metre spans one metre from a camera of vertical field of view <paramref name="fovDeg"/>.</summary>
        public static double ScreenScale(double heightPx, double fovDeg) => Math.Max(1, heightPx) / (2 * Math.Tan((fovDeg * Math.PI) / 360));

        /// <summary>(a timing's switch, <c>-hacsFarAsBefore</c>) The far body as it was: 10 cm cells, from twelve metres on any screen.</summary>
        public static readonly bool FarAsBefore = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsFarAsBefore") >= 0;

        /// <summary>How much farther off than on the screen its distances were set for (720 lines, 45 degrees) a man is drawn whole: as far as he is as tall there, to half as far again.</summary>
        public static double FarReach(double scale) => FarAsBefore ? 1 : Math.Max(1, Math.Min(1.5, scale / ScreenScale(720, 45)));

        /// <summary>viewbudget.js screenPx: how tall a thing <paramref name="size"/> m tall is at <paramref name="distance"/> m.</summary>
        public static double ScreenPx(double scale, double size, double distance) => (scale * size) / Math.Max(0.05, distance);

        /// <summary>viewbudget.js poseEvery: every how many frames a man <paramref name="px"/> tall is posed.</summary>
        public static int PoseEvery(PoseBudget budget, double px)
        {
            for (int band = 0; band < budget.Px.Length; band++) if (px >= budget.Px[band]) return budget.Every[band];
            return budget.Every[budget.Every.Length - 1];
        }

        /// <summary>viewbudget.js poseDue: whether a thing posed every <paramref name="every"/> frames is posed on <paramref name="frame"/>, on its own beat.</summary>
        public static bool PoseDue(int every, long frame, int phase) => every <= 1 || (frame + phase) % every == 0;

        /// <summary>
        /// main.js poseNowFor (the budget on): every frame if he is <paramref name="stale"/> (back from off screen, or new) or safe; else on his
        /// beat for his height on the screen, no more often than the tier's fallenEvery lying on the ground.
        /// </summary>
        public static bool PoseNow(PoseBudget budget, double px, bool fallen, bool stale, bool safe, long frame, int id)
        {
            if (stale || safe) return true;
            int every = PoseEvery(budget, px);
            if (every > 1 && fallen) every = Math.Max(every, budget.FallenEvery);
            return PoseDue(every, frame, id);
        }
    }
}
