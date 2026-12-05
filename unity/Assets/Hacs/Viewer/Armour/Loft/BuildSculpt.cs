using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// What the lofted armour's build reads of the sculpt styles: the rules' smooth profile (src/skinrules.js rulesProfile :82, the
    /// builder's `sculptProfile` under `sculpt: 'rules'`), what a body is made of (src/sculpt.js sculptTraits :93) and the trunk's
    /// profiles drawn from its landmarks (sculpt.js trunkProfiles :149), on which the trunk's rings, and so every piece over the
    /// trunk, are laid. (Slice W1b ports the same for addBaseSkin; the lead keeps one at the merge.)
    /// </summary>
    internal static class ArmourSculpt
    {
        // ---- sculpt.js SCULPT (:20-61), the numbers sculptTraits reads
        private const double BoneFatBelow = 0.018, BoneFatSpan = 0.014, LeanFatFrom = 0.004, LeanFatSpan = 0.028;
        private const double BulkFromMuscle = 0.55, BulkFromTraining = 0.45, SmiThin = 7, SmiHuge = 6.5, WomanBulk = 0.8;

        /// <summary>
        /// rulesProfile (skinrules.js :82): a smooth curve through [u, value] stops (monotone cubic, Fritsch-Butland slopes), held flat past
        /// the ends. <paramref name="stops"/>: u0, v0, u1, v1, ... (each value as the JS computes it).
        /// </summary>
        public static Func<double, double> RulesProfile(params double[] stops)
        {
            int count = stops.Length / 2;
            var u = new double[count];
            var v = new double[count];
            for (int i = 0; i < count; i++) { u[i] = stops[i * 2]; v[i] = stops[i * 2 + 1]; }
            var slopes = new double[count];
            for (int index = 0; index < count; index++)
            {
                if (index == 0 || index == count - 1) { slopes[index] = 0; continue; }
                double u0 = u[index - 1], v0 = v[index - 1], u1 = u[index], v1 = v[index], u2 = u[index + 1], v2 = v[index + 1];
                double left = (v1 - v0) / OrTiny(u1 - u0);
                double right = (v2 - v1) / OrTiny(u2 - u1);
                if (left * right <= 0) { slopes[index] = 0; continue; }
                double w1 = 2 * (u2 - u1) + (u1 - u0);
                double w2 = (u2 - u1) + 2 * (u1 - u0);
                slopes[index] = (w1 + w2) / (w1 / left + w2 / right);
            }
            return x =>
            {
                if (x <= u[0]) return v[0];
                for (int index = 1; index < count; index++)
                {
                    double u0 = u[index - 1], v0 = v[index - 1], u1 = u[index], v1 = v[index];
                    if (x > u1) continue;
                    double span = OrTiny(u1 - u0);
                    double t = (x - u0) / span;
                    double t2 = t * t;
                    double t3 = t2 * t;
                    return (2 * t3 - 3 * t2 + 1) * v0 + (t3 - 2 * t2 + t) * span * slopes[index - 1] + (-2 * t3 + 3 * t2) * v1 + (t3 - t2) * span * slopes[index];
                }
                return v[count - 1];
            };
        }

        /// <summary>`x || 1e-9`: a zero (or NaN) span read as 1e-9.</summary>
        private static double OrTiny(double x) => x == 0 || double.IsNaN(x) ? 1e-9 : x;

        private static double Clamp(double value, double low = 0, double high = 1) => Math.Min(high, Math.Max(low, value));

        /// <summary>One region's make-up (sculptTraits' `trunk`, `arm`, ...).</summary>
        public struct Region
        {
            public double Fat, Bony, Lean;
        }

        /// <summary>sculptTraits' result.</summary>
        public sealed class Traits
        {
            public bool Female;
            public double Developed, NeckIndex;
            public Region Trunk, Arm, Fore, Thigh, Shank;
        }

        /// <summary>
        /// sculptTraits (sculpt.js :93): what the body is made of. Reads the body's segments and neck index (the record), and three numbers the
        /// record does not hold: <paramref name="muscleKg"/> (body.js buildBody's), <paramref name="statureM"/> (`inputs.heightCm / 100`) and
        /// <paramref name="exercise"/> (`inputs.exercise`).
        /// </summary>
        public static Traits SculptTraits(BodyRecord body, double muscleKg, double statureM, double exercise)
        {
            bool female = body.Has(BodyRecord.Female);
            double FatOf(int segment) => Math.Max(0, body.SkinRadius(segment) - body.MuscleRadius(segment));
            Region Of(double fat) => new Region { Fat = fat, Bony = Clamp((BoneFatBelow - fat) / BoneFatSpan), Lean = Clamp(1 - (fat - LeanFatFrom) / LeanFatSpan) };
            double smi = muscleKg / JsMath.Pow(statureM, 2);
            double developed = Clamp(BulkFromMuscle * ((smi - SmiThin) / SmiHuge) + BulkFromTraining * exercise, 0, 1.1) * (female ? WomanBulk : 1);
            double trunkFat = FatOf(BodyRecord.TrunkSegment);
            double armFat = (FatOf(BodyRecord.LUpperArmSegment) + FatOf(BodyRecord.RUpperArmSegment)) / 2;
            double thighFat = (FatOf(BodyRecord.LThighSegment) + FatOf(BodyRecord.RThighSegment)) / 2;
            double shankFat = (FatOf(BodyRecord.LShankSegment) + FatOf(BodyRecord.RShankSegment)) / 2;
            double foreFat = (FatOf(BodyRecord.LForearmSegment) + FatOf(BodyRecord.RForearmSegment)) / 2;
            return new Traits
            {
                Female = female, Developed = developed, NeckIndex = body.NeckIndex,
                Trunk = Of(trunkFat), Arm = Of(armFat), Fore = Of(foreFat), Thigh = Of(thighFat), Shank = Of(shankFat),
            };
        }

        /// <summary>trunkProfiles' result: the lean body's half-widths, half-depths and offset along the trunk, and the fat's per metre of fat layer.</summary>
        public sealed class TrunkProfile
        {
            public Func<double, double> LeanWidth, LeanDepth, LeanOffset, FatWidth, FatDepth, FatOffset;
        }

        /// <summary>
        /// trunkProfiles (sculpt.js :149): the trunk's profiles from its landmarks (u: hip joint 0, base of the neck 1). <paramref name="profile"/>:
        /// the builder's `sculptProfile` (<see cref="RulesProfile"/> under the rules' styles).
        /// </summary>
        public static TrunkProfile TrunkProfiles(BodyRecord body, Traits traits, double r, double neckR, double hipHalf, Func<double[], Func<double, double>> profile)
        {
            double shoulderSpan = body.Lengths[BodyRecord.ShoulderSpan];
            bool female = traits.Female;
            double bony = traits.Trunk.Bony;
            double dev = traits.Developed;
            double chest = shoulderSpan * (0.385 + 0.04 * dev - 0.03 * bony);
            double waist = Math.Min(hipHalf * (female ? 0.8 : 0.9), chest) * (1 - 0.12 * bony);
            double hips = hipHalf * (female ? 1.07 : 1.0);
            double depthBase = r * (female ? 0.68 : 0.72);
            var result = new TrunkProfile
            {
                LeanWidth = profile(new[]
                {
                    -0.12, hipHalf * 0.82, 0.02, hips, 0.14, (hips + waist) / 2 * 1.02, 0.3, waist, 0.52, chest * 0.96, 0.66, chest * (1 + 0.04 * dev),
                    0.8, shoulderSpan * 0.455, 0.92, shoulderSpan * 0.34, 1.04, neckR * (1.5 + 0.45 * traits.NeckIndex), 1.12, neckR * 1.15,
                }),
                LeanDepth = profile(new[]
                {
                    -0.12, depthBase * 0.62, 0.02, depthBase * 0.84, 0.2, depthBase * (0.82 - 0.2 * bony), 0.32, depthBase * (0.8 - 0.22 * bony),
                    0.5, depthBase * (0.98 + 0.1 * dev - 0.14 * bony), 0.66, depthBase * (1.02 + 0.14 * dev - 0.14 * bony), 0.86, depthBase * (0.78 - 0.08 * bony),
                    1.04, neckR * 1.25, 1.12, neckR * 1.05,
                }),
            };
            double hipFat = female ? 1.55 : 1.05;
            double waistFat = female ? 1.15 : 1.65;
            result.FatWidth = profile(new[] { -0.12, 0.9 * hipFat, 0.05, 1.25 * hipFat, 0.3, waistFat, 0.6, female ? 0.85 : 1.1, 0.86, 0.5, 1.04, 0.45, 1.12, 0.25 });
            result.FatDepth = profile(new[] { -0.12, 0.8, 0.1, female ? 1.2 : 1.05, 0.3, female ? 1.2 : 1.5, 0.62, female ? 1.0 : 1.0, 0.88, 0.5, 1.04, 0.6, 1.12, 0.35 });
            result.LeanOffset = profile(new[] { 0, -0.012, 0.3, 0, 0.65, 0.012, 1, -0.01 });
            result.FatOffset = profile(new[] { 0, 0.1, 0.25, female ? 0.45 : 0.6, 0.45, 0.35, 0.65, 0.12, 1, 0 });
            return result;
        }
    }
}
