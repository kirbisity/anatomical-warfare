using System;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The canal town's opening cameras (pure; 12-22). Its canal lies level with the ground's edge, 1.25 m down behind a quay and its rail, along one long side of the square: the chase
    /// camera's 2 m of height behind the general sees no water in it. So a card's battle opens behind him, higher and turned toward the canal, and
    /// comes down to the chase camera; and the custom ground's wide shot looks from the square's town side over the fight to the water and the houses standing in it.
    /// </summary>
    public static class CanalView
    {
        /// <summary>How long the opening view holds and how long it takes to come down to the chase camera (s).</summary>
        public static double Hold = 3.5, Ease = 2.5;
        /// <summary>The wide view: its height (m), its lens (degrees, upright), and how near the houses' fronts it stands (Unity z).</summary>
        public static double WideHigh = 8.5, WideFov = 50, WideBack = 9.6;

        /// <summary>The opening view behind a man at <paramref name="me"/> who faces (<paramref name="wayX"/>, <paramref name="wayZ"/>): 8 m behind him and 7 m up, looking past him and down to the canal.</summary>
        public static (P3 Eye, P3 Aim) Opening(P3 me, double wayX, double wayZ)
        {
            double l = Math.Sqrt(wayX * wayX + wayZ * wayZ);
            if (l < 1e-6) { wayX = 1; wayZ = 0; l = 1; }
            wayX /= l; wayZ /= l;
            // (kept inside the square's west and east fronts, short of the quay's rail and of the north row's eaves)
            double x = Math.Max(-23, Math.Min(19.5, me.X - 8 * wayX)), z = Math.Max(-9.5, Math.Min(WideBack, me.Z - 8 * wayZ - 1));
            return (new P3(x, 7, z), new P3(me.X + 8 * wayX, 0.5, me.Z + 8 * wayZ - 6));
        }

        /// <summary>How much of the opening view is left (1: all, 0: the chase camera's) <paramref name="age"/> s into the battle.</summary>
        public static double Share(double age) => 1 - PlaceLandscape.Smooth((age - Hold) / Math.Max(1e-6, Ease));

        /// <summary>The wide view of a fight about <paramref name="centre"/>.</summary>
        public static (P3 Eye, P3 Aim) Wide(P3 centre) => (new P3(centre.X, WideHigh, WideBack), new P3(centre.X, 0.8, Math.Min(centre.Z, 5) - 6));
    }
}
