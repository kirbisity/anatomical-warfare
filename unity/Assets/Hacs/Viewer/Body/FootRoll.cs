using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// How a foot lies on the ground under it. The sim has a foot as its ankle alone, and lifts it as he rolls off that foot; drawn level at the ankle's height, the sole hung in the air.
    /// Turned here about the ankle, from the ankle's height over the floor and the lean of the shin: heel first as the leg reaches out, flat under him, heel up and on the toes behind him, level
    /// again as it swings through; on a slope, along it. No part of the sole goes under the floor: where the ankle itself is too low for that, the foot is stood on it.
    /// Pure, and nothing kept from frame to frame.
    /// </summary>
    public static class FootRoll
    {
        /// <summary>Where the sole touches first, ahead of and behind the ankle, for a man 1.8 m tall (m): the toes' and the heel's curve taken off the last's length (Footwear).</summary>
        public const double Toe = 0.185, Heel = 0.058;
        /// <summary>How far (rad) the foot points down for each rad the shin leans on past it, and up for each rad it leans back; the most of each.</summary>
        private const double DownPerLean = 2.4, UpPerLean = 1.1, MostDown = 1.0, MostUp = 0.45;
        /// <summary>An ankle this far (m) over its place on a flat foot and less is a foot on its way flat: its toes are let down onto the floor. A foot this far off the floor (m) has nothing to do with it.</summary>
        private const double Flat = 0.02, Clear = 0.22, Gone = 0.4;

        /// <summary>The most (m) a foot is stood up out of the floor.</summary>
        private const double LiftMost = 0.08;
        /// <summary>A sole this near over the floor (m) is let down onto it, less and less to this far.</summary>
        private const double DropMost = 0.018, DropGone = 0.034;

        private static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

        /// <summary>Turn <paramref name="foot"/> (X up from the sole, Y to the toes, Z across; its origin the ankle, <paramref name="ankle"/> m over its sole) as it lies on <paramref name="floor"/>.</summary>
        public static void Turn(ref BoneFrame foot, in BoneFrame shin, double ankle, double heightM, Func<double, double, double, double> floor)
        {
            // (a shin near the ground carries its foot with it, as the rig has it)
            double standing = Ease((Math.Abs(shin.Y.Y) - 0.2) / 0.25);
            if (standing <= 0) return;
            D3 at = foot.Origin;
            double under = floor(at.X, at.Z, at.Y);
            if (double.IsNaN(under)) return;
            double over = at.Y - ankle - under;
            double share = standing * (1 - Ease((over - Clear) / (Gone - Clear)));
            if (share <= 0) return;
            double flat = Math.Sqrt(foot.Y.X * foot.Y.X + foot.Y.Z * foot.Y.Z);
            if (flat < 1e-6) return;
            double wayX = foot.Y.X / flat, wayZ = foot.Y.Z / flat, size = heightM / 1.8, toe = Toe * size, heel = Heel * size;
            double before = floor(at.X + wayX * toe, at.Z + wayZ * toe, at.Y), behind = floor(at.X - wayX * heel, at.Z - wayZ * heel, at.Y);
            // (past the floor's edge, or over a step: the floor under the ankle is the foot's)
            if (double.IsNaN(before) || Math.Abs(before - under) > toe) before = under;
            if (double.IsNaN(behind) || Math.Abs(behind - under) > heel) behind = under;
            // the pitch (rad, toes up) at which the toes touch, and at which the heel does: between the two the sole is clear of the floor
            double onToes = Math.Atan2(ankle, toe) + Math.Asin(Unit((before - at.Y) / Math.Sqrt(toe * toe + ankle * ankle)));
            double onHeel = Math.Asin(Unit((at.Y - behind) / Math.Sqrt(heel * heel + ankle * ankle))) - Math.Atan2(ankle, heel);
            double pitch;
            if (onToes >= onHeel) pitch = Math.Atan2(before - behind, toe + heel);
            else
            {
                // the shin's lean along the foot's way (rad): over 0 as his body goes on past the foot
                double lean = Math.Atan2(-(shin.Y.X * wayX + shin.Y.Z * wayZ), Math.Abs(shin.Y.Y)), slope = Math.Atan2(before - behind, toe + heel);
                double want = slope + (lean > 0 ? -Math.Min(MostDown, lean * DownPerLean) : Math.Min(MostUp, -lean * UpPerLean));
                pitch = Math.Max(onToes, Math.Min(onHeel, want));
                double settled = 1 - Ease((over - Flat * 0.5) / Flat);
                if (settled > 0) pitch += (onToes - pitch) * settled;
            }
            pitch = Math.Max(-MostDown, Math.Min(MostUp, pitch));
            // laid from level by that pitch, about its axis across; eased from as the rig has it where the floor is not (all of) its own
            double c = Math.Cos(pitch), s = Math.Sin(pitch), reach = D3.Dot(D3.Sub(foot.End, foot.Origin), foot.Y);
            var way = new D3(wayX, 0, wayZ);
            D3 along = D3.Add(D3.Scale(way, c), D3.Scale(D3.UnitY, s)), up = D3.Sub(D3.Scale(D3.UnitY, c), D3.Scale(way, s));
            if (share < 1)
            {
                along = D3.Normalize(D3.Add(D3.Scale(foot.Y, 1 - share), D3.Scale(along, share)));
                up = D3.Add(D3.Scale(foot.X, 1 - share), D3.Scale(up, share));
                up = D3.Normalize(D3.Sub(up, D3.Scale(along, D3.Dot(up, along))));
            }
            foot.Y = along;
            foot.X = up;
            foot.Z = D3.Cross(up, along);
            // (an ankle the sim lets nearer the floor than a sole is thick, a runner's as he lands, a man's giving under a blow: the foot is stood on the floor, not in it. And one a finger over it, its
            // heel just set down, is let down the rest: a leg that much longer is not seen, a sole that hangs is)
            double off = Lowest(foot, ankle, heightM, floor);
            if (!double.IsNaN(off) && off < DropGone)
            {
                double move = off < 0 ? Math.Min(LiftMost, -off) : -off * (1 - Ease((off - DropMost) / (DropGone - DropMost)));
                foot.Origin = new D3(at.X, at.Y + move * share, at.Z);
            }
            foot.End = D3.Add(foot.Origin, D3.Scale(foot.Y, reach));
        }

        /// <summary>The lowest point of the sole over the floor (m; under 0: in it): the toes' and the heel's.</summary>
        public static double Lowest(in BoneFrame foot, double ankle, double heightM, Func<double, double, double, double> floor)
        {
            double size = heightM / 1.8, toes = Over(foot, Toe * size, ankle, floor), heel = Over(foot, -Heel * size, ankle, floor);
            return double.IsNaN(toes) ? heel : double.IsNaN(heel) ? toes : Math.Min(toes, heel);
        }

        private static double Over(in BoneFrame foot, double along, double ankle, Func<double, double, double, double> floor)
        {
            D3 p = D3.Add(foot.Origin, D3.Add(D3.Scale(foot.Y, along), D3.Scale(foot.X, -ankle)));
            return p.Y - floor(p.X, p.Z, foot.Origin.Y);
        }

        private static double Unit(double v) => Math.Max(-1, Math.Min(1, v));
    }
}
