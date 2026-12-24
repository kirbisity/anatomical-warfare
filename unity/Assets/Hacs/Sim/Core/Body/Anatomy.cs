using Hacs.Sim.Foundation;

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

        /// <summary>How far the head's bone leans from the trunk's line: forward (chin to chest), back, and to a side (ear to shoulder). Between, an ellipse's.</summary>
        // (All round, the range a standing man's neck has always had here. One bone stands for the whole neck; a narrower range to the side, nearer a real
        // neck's, is ready in NeckReach.)
        public const double NeckFlex = 1.2, NeckExtend = 1.2, NeckSide = 1.2;

        /// <summary>The neck's reach (rad from the trunk's line) towards a way that is <paramref name="fore"/> forward and <paramref name="side"/> to a side (any scale).</summary>
        public static double NeckReach(double fore, double side)
        {
            double size = JsMath.Sqrt(fore * fore + side * side);
            if (size < 1e-9) return NeckFlex;
            double c = fore / size / (fore >= 0 ? NeckFlex : NeckExtend), s = side / size / NeckSide;
            return 1 / JsMath.Sqrt(c * c + s * s);
        }

        /// <summary>The hip's reach (rad from straight down) towards a way that is <paramref name="fore"/> forward and <paramref name="outward"/> to the leg's own side (any scale).</summary>
        public static double HipReach(double fore, double outward)
        {
            double size = JsMath.Sqrt(fore * fore + outward * outward);
            if (size < 1e-9) return HipFlex;
            double c = fore / size / (fore >= 0 ? HipFlex : HipExtend), s = outward / size / (outward >= 0 ? HipAbduct : HipAdduct);
            return 1 / JsMath.Sqrt(c * c + s * s);
        }

        /// <summary>How far (rad) the upper arm may point across the midline at this elevation (rad above the shoulders' level).</summary>
        /// <summary>The sine of the least the upper arm ever comes across (AcrossHanging, AcrossOverhead): an arm less across than this is within, whatever its height.</summary>
        public const double SinLeastAcross = 0.479;

        public static double ShoulderAcrossLimit(double elevation)
        {
            double share = elevation / (System.Math.PI / 2);
            if (share < -1) share = -1; else if (share > 1) share = 1;
            return share <= 0 ? AcrossLevel + (AcrossHanging - AcrossLevel) * -share : AcrossLevel + (AcrossOverhead - AcrossLevel) * share;
        }

        /// <summary>The least distance (m) between the ends of two bones folded to <paramref name="fold"/> at their joint.</summary>
        public static double FoldedReach(double upper, double lower, double fold) => JsMath.Sqrt(upper * upper + lower * lower - 2 * upper * lower * JsMath.Cos(fold));
    }
}
