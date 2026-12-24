// What a man's joints allow, whatever state he is in (standing, striking, limp, dead): the ranges the solver holds, the pose keeps within and the measure
// reads. Angles in radians. A limp body differs from a standing one in its muscles' tone only, never in these.
namespace Hacs.Sim.Body
{
    public static class Anatomy
    {
        /// <summary>The least angle between the bones at a folded elbow and a folded knee (forearm against the upper arm, calf against the thigh).</summary>
        public const double ElbowFold = 0.61, KneeFold = 0.5;
        /// <summary>
        /// How far a thigh swings from straight down the trunk's line: forward (the trunk's own bend in it: there is no joint in the spine here), back,
        /// out to its own side, and across the other leg. Between these ways, an ellipse's.
        /// </summary>
        public const double HipFlex = 2.6, HipExtend = 1.2, HipAbduct = 1.4, HipAdduct = 0.6;
        /// <summary>How far an upper arm points across the midline towards the other shoulder: hanging, level with the shoulders, raised overhead.</summary>
        public const double AcrossHanging = 0.5, AcrossLevel = 0.9, AcrossOverhead = 0.5;

        /// <summary>The hip's reach (rad from straight down) towards a way that is <paramref name="fore"/> forward and <paramref name="outward"/> to the leg's own side (any scale).</summary>
        public static double HipReach(double fore, double outward)
        {
            double size = System.Math.Sqrt(fore * fore + outward * outward);
            if (size < 1e-9) return HipFlex;
            double c = fore / size / (fore >= 0 ? HipFlex : HipExtend), s = outward / size / (outward >= 0 ? HipAbduct : HipAdduct);
            return 1 / System.Math.Sqrt(c * c + s * s);
        }

        /// <summary>How far (rad) the upper arm may point across the midline at this elevation (rad above the shoulders' level).</summary>
        public static double ShoulderAcrossLimit(double elevation)
        {
            double share = elevation / (System.Math.PI / 2);
            if (share < -1) share = -1; else if (share > 1) share = 1;
            return share <= 0 ? AcrossLevel + (AcrossHanging - AcrossLevel) * -share : AcrossLevel + (AcrossOverhead - AcrossLevel) * share;
        }

        /// <summary>The least distance (m) between the ends of two bones folded to <paramref name="fold"/> at their joint.</summary>
        public static double FoldedReach(double upper, double lower, double fold) => System.Math.Sqrt(upper * upper + lower * lower - 2 * upper * lower * System.Math.Cos(fold));
    }
}
