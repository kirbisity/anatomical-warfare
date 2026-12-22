using System;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The opening cameras of the places whose water makes them (pure; 12-22): the canal town's, whose canal lies 1.25 m down behind a quay along one side of the square, and the coasts',
    /// whose sea lies either side of the ground the armies face each other along. The chase camera's 2 m of height behind the general sees little or none of either. So a card's battle opens
    /// behind him, higher (turned to the canal; or level enough to have the sea's horizon in the frame), and comes down to the chase camera; and a custom battle's wide shot stands where
    /// the water is behind the fight.
    /// </summary>
    public static class WaterView
    {
        /// <summary>How long the opening view holds and how long it takes to come down to the chase camera (s).</summary>
        public static double Hold = 3.5, Ease = 2.5;
        /// <summary>The canal town's wide view: its height (m), its lens (degrees, upright), and how near the houses' fronts it stands (Unity z).</summary>
        public static double WideHigh = 8.5, WideFov = 50, WideBack = 9.6;

        /// <summary>The places that open so: the canal town and the coasts a battle is fought on (Dunnottar's yard has its own cameras).</summary>
        public static bool Has(string key) => CanalTown.Has(key) || CoastPlace.Has(key) && key != "dunnottar";

        /// <summary>The opening view of <paramref name="key"/> behind a man at <paramref name="me"/> who faces (<paramref name="wayX"/>, <paramref name="wayZ"/>).</summary>
        public static (P3 Eye, P3 Aim) Opening(string key, P3 me, double wayX, double wayZ)
        {
            double l = Math.Sqrt(wayX * wayX + wayZ * wayZ);
            if (l < 1e-6) { wayX = 1; wayZ = 0; l = 1; }
            wayX /= l; wayZ /= l;
            if (!CanalTown.Has(key))
                // (9 m behind him and 7 m up, looking out over the enemy to where the land runs out: the horizon a third down from the frame's top, the sea under it on both hands)
                return (new P3(Math.Max(-24, Math.Min(26, me.X - 9 * wayX)), 7.4, Math.Max(-13, Math.Min(13, me.Z - 9 * wayZ))), new P3(me.X + 34 * wayX, 1.2, me.Z + 34 * wayZ + 4));
            // (8 m behind him and 7 m up, looking past him and down to the canal; kept inside the square's west and east fronts, short of the quay's rail and of the north row's eaves)
            double x = Math.Max(-23, Math.Min(19.5, me.X - 8 * wayX)), z = Math.Max(-9.5, Math.Min(WideBack, me.Z - 8 * wayZ - 1));
            return (new P3(x, 7, z), new P3(me.X + 8 * wayX, 0.5, me.Z + 8 * wayZ - 6));
        }

        /// <summary>How much of the opening view is left (1: all, 0: the chase camera's) <paramref name="age"/> s into the battle.</summary>
        public static double Share(double age) => 1 - PlaceLandscape.Smooth((age - Hold) / Math.Max(1e-6, Ease));

        /// <summary>The wide view of a fight about <paramref name="centre"/> on <paramref name="key"/>, whose men stand <paramref name="spread"/> m about it.</summary>
        public static (P3 Eye, P3 Aim) Wide(string key, P3 centre, double spread) =>
            CanalTown.Has(key) ? (new P3(centre.X, WideHigh, WideBack), new P3(centre.X, 0.8, Math.Min(centre.Z, 5) - 6))
            // (from the attackers' side of the curtain and the south, over the fight to the north water)
            : (new P3(Math.Max(5, centre.X + 11), 7.5 + 0.12 * spread, centre.Z - 19 - 0.5 * spread), new P3(centre.X - 1, 1.6, centre.Z + 7));
    }
}
