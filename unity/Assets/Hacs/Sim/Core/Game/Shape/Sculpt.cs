// Slice B2b: src/sculpt.js and skinrules.js, the parts the body's base shape and the BODY record read: sculptTraits (sculpt.js:94), the loft's
// step profile (sculpt.js:73 sculptProfile), the trunk's profiles (sculpt.js:149 trunkProfiles), the rules' smooth profile (skinrules.js:82
// rulesProfile) and what rulesTraits (skinrules.js:116) makes of the traits (dev, ribs). Each the source's own arithmetic, in its order.
// (The one C# copy in the Core: the producer's HrplBody read its own until B2b. The viewer's Armour/Loft/BuildSculpt.cs holds another, until a
// lane that may write Hacs.Viewer points it here.)
using System;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Shape
{
    /// <summary>One region's make-up (sculptTraits' `trunk`, `arm`, ...): its fat (m), how bony and how lean it shows.</summary>
    public sealed class SculptRegion
    {
        public double Fat;
        public double Bony;
        public double Lean;
    }

    /// <summary>sculpt.js sculptTraits' result: a body's shares (0..1) of bone, leanness and development, its fat by region.</summary>
    public sealed class SculptTraits
    {
        public bool Female;
        public double Developed;
        public SculptRegion Trunk;
        public SculptRegion Arm;
        public SculptRegion Fore;
        public SculptRegion Thigh;
        public SculptRegion Shank;
        public double NeckIndex;

        /// <summary>`traits[key]` by sculptTraits' own keys ('trunk', 'arm', 'fore', 'thigh', 'shank'); a key it lacks throws, as `traits[key].fat` does.</summary>
        public SculptRegion Of(string key)
        {
            switch (key)
            {
                case "trunk": return Trunk;
                case "arm": return Arm;
                case "fore": return Fore;
                case "thigh": return Thigh;
                case "shank": return Shank;
                default: throw new InvalidOperationException("sculptTraits has no " + key);
            }
        }
    }

    /// <summary>sculpt.js trunkProfiles' result: the lean body's half-widths, half-depths and offset along the trunk, and the fat's per metre of fat layer.</summary>
    public sealed class TrunkProfiles
    {
        public Func<double, double> LeanWidth, LeanDepth, LeanOffset, FatWidth, FatDepth, FatOffset;
    }

    /// <summary>What skinrules.js rulesTraits makes of a body, the parts read here: its traits, `dev` and `ribs`.</summary>
    public sealed class RulesTraits
    {
        public SculptTraits Traits;
        public double Dev;
        public double Ribs;
    }

    public static class Sculpt
    {
        /// <summary>sculptClamp, rClamp (Math.min(high, Math.max(low, value))).</summary>
        public static double Clamp(double value, double low = 0, double high = 1) => Js.Min(high, Js.Max(low, value));

        /// <summary>sculptSmooth, rSmooth: smoothstep of x from low to high.</summary>
        public static double Smooth(double low, double high, double x)
        {
            double t = Clamp((x - low) / (high - low));
            return t * t * (3 - 2 * t);
        }

        /// <summary>sculpt.js sculptTraits.</summary>
        public static SculptTraits Traits(ShapeBody body)
        {
            bool female = body.Female;
            double FatOf(string key)
            {
                ShapeSegment segment = body.Segment(key);
                return Js.Max(0, segment.SkinRadius - segment.MuscleRadius);
            }
            double BonyOf(double fat) => Clamp((BaseShapeTables.SculptBoneFatBelow - fat) / BaseShapeTables.SculptBoneFatSpan);
            double LeanOf(double fat) => Clamp(1 - (fat - BaseShapeTables.SculptLeanFatFrom) / BaseShapeTables.SculptLeanFatSpan);
            SculptRegion Region(double fat) => new SculptRegion { Fat = fat, Bony = BonyOf(fat), Lean = LeanOf(fat) };
            double smi = body.MuscleKg / JsMath.Pow(body.StatureM, 2);
            double developed = Clamp(BaseShapeTables.SculptBulkFromMuscle * ((smi - BaseShapeTables.SculptSmiThin) / BaseShapeTables.SculptSmiHuge) + BaseShapeTables.SculptBulkFromTraining * body.Exercise, 0, 1.1)
                * (female ? BaseShapeTables.SculptWomanBulk : 1);
            double trunkFat = FatOf("trunk");
            double armFat = (FatOf("lUpperArm") + FatOf("rUpperArm")) / 2;
            double thighFat = (FatOf("lThigh") + FatOf("rThigh")) / 2;
            double shankFat = (FatOf("lShank") + FatOf("rShank")) / 2;
            double foreFat = (FatOf("lForearm") + FatOf("rForearm")) / 2;
            return new SculptTraits
            {
                Female = female,
                Developed = developed,
                Trunk = Region(trunkFat),
                Arm = Region(armFat),
                Fore = Region(foreFat),
                Thigh = Region(thighFat),
                Shank = Region(shankFat),
                NeckIndex = body.NeckIndex,
            };
        }

        /// <summary>
        /// sculpt.js sculptProfile (the loft's own `stepProfile`): eased stop to stop through [u, value] stops, flat past the ends. <paramref name="stops"/>:
        /// u0, v0, u1, v1, ... (each value as the JS computes it).
        /// </summary>
        public static Func<double, double> StepProfile(double[] stops)
        {
            int count = stops.Length / 2;
            return u =>
            {
                if (u <= stops[0]) return stops[1];
                for (int index = 1; index < count; index++)
                {
                    double u0 = stops[index * 2 - 2], v0 = stops[index * 2 - 1];
                    double u1 = stops[index * 2], v1 = stops[index * 2 + 1];
                    if (u <= u1) return v0 + (v1 - v0) * Smooth(u0, u1, u);
                }
                return stops[count * 2 - 1];
            };
        }

        /// <summary>`x || 1e-9`: a zero (or NaN) span read as 1e-9.</summary>
        private static double OrTiny(double x) => Js.Or(x, 1e-9);

        /// <summary>
        /// skinrules.js rulesProfile: a smooth curve through [u, value] stops (monotone cubic, Fritsch-Butland slopes), held flat past the ends.
        /// <paramref name="stops"/>: u0, v0, u1, v1, ...
        /// </summary>
        public static Func<double, double> RulesProfile(double[] stops)
        {
            int count = stops.Length / 2;
            var slopes = new double[count];
            for (int index = 0; index < count; index++)
            {
                if (index == 0 || index == count - 1)
                {
                    slopes[index] = 0;
                    continue;
                }
                double u0 = stops[index * 2 - 2], v0 = stops[index * 2 - 1];
                double u1 = stops[index * 2], v1 = stops[index * 2 + 1];
                double u2 = stops[index * 2 + 2], v2 = stops[index * 2 + 3];
                double left = (v1 - v0) / OrTiny(u1 - u0);
                double right = (v2 - v1) / OrTiny(u2 - u1);
                if (left * right <= 0)
                {
                    slopes[index] = 0;
                    continue;
                }
                double w1 = 2 * (u2 - u1) + (u1 - u0);
                double w2 = (u2 - u1) + 2 * (u1 - u0);
                slopes[index] = (w1 + w2) / (w1 / left + w2 / right);
            }
            return u =>
            {
                if (u <= stops[0]) return stops[1];
                for (int index = 1; index < count; index++)
                {
                    double u0 = stops[index * 2 - 2], v0 = stops[index * 2 - 1];
                    double u1 = stops[index * 2], v1 = stops[index * 2 + 1];
                    if (u > u1) continue;
                    double span = OrTiny(u1 - u0);
                    double t = (u - u0) / span;
                    double t2 = t * t;
                    double t3 = t2 * t;
                    return (2 * t3 - 3 * t2 + 1) * v0 + (t3 - 2 * t2 + t) * span * slopes[index - 1] + (-2 * t3 + 3 * t2) * v1 + (t3 - t2) * span * slopes[index];
                }
                return stops[count * 2 - 1];
            };
        }

        /// <summary>
        /// sculpt.js trunkProfiles(body, traits, { L, R, neckR, hipHalf, sculptProfile }): the trunk's profiles from its landmarks (u: hip joint 0,
        /// base of the neck 1). <paramref name="profile"/>: the loft's `sculptProfile` (StepProfile, or RulesProfile under the rules' styles).
        /// </summary>
        public static TrunkProfiles TrunkProfilesOf(ShapeBody body, SculptTraits traits, double R, double neckR, double hipHalf, Func<double[], Func<double, double>> profile)
        {
            double shoulderSpan = body.Length("shoulderSpan");
            bool female = traits.Female;
            double bony = traits.Trunk.Bony;
            double dev = traits.Developed;
            double chest = shoulderSpan * (0.385 + 0.04 * dev - 0.03 * bony);
            double waist = Js.Min(hipHalf * (female ? 0.8 : 0.9), chest) * (1 - 0.12 * bony);
            double hips = hipHalf * (female ? 1.07 : 1.0);
            double depthBase = R * (female ? 0.68 : 0.72);
            Func<double, double> leanWidth = profile(new[]
            {
                -0.12, hipHalf * 0.82, 0.02, hips, 0.14, (hips + waist) / 2 * 1.02, 0.3, waist, 0.52, chest * 0.96, 0.66, chest * (1 + 0.04 * dev),
                0.8, shoulderSpan * 0.455, 0.92, shoulderSpan * 0.34, 1.04, neckR * (1.5 + 0.45 * traits.NeckIndex), 1.12, neckR * 1.15,
            });
            Func<double, double> leanDepth = profile(new[]
            {
                -0.12, depthBase * 0.62, 0.02, depthBase * 0.84, 0.2, depthBase * (0.82 - 0.2 * bony), 0.32, depthBase * (0.8 - 0.22 * bony),
                0.5, depthBase * (0.98 + 0.1 * dev - 0.14 * bony), 0.66, depthBase * (1.02 + 0.14 * dev - 0.14 * bony), 0.86, depthBase * (0.78 - 0.08 * bony),
                1.04, neckR * 1.25, 1.12, neckR * 1.05,
            });
            double hipFat = female ? 1.55 : 1.05;
            double waistFat = female ? 1.15 : 1.65;
            Func<double, double> fatWidth = profile(new[] { -0.12, 0.9 * hipFat, 0.05, 1.25 * hipFat, 0.3, waistFat, 0.6, female ? 0.85 : 1.1, 0.86, 0.5, 1.04, 0.45, 1.12, 0.25 });
            Func<double, double> fatDepth = profile(new[] { -0.12, 0.8, 0.1, female ? 1.2 : 1.05, 0.3, female ? 1.2 : 1.5, 0.62, female ? 1.0 : 1.0, 0.88, 0.5, 1.04, 0.6, 1.12, 0.35 });
            Func<double, double> leanOffset = profile(new[] { 0, -0.012, 0.3, 0, 0.65, 0.012, 1, -0.01 });
            Func<double, double> fatOffset = profile(new[] { 0, 0.1, 0.25, female ? 0.45 : 0.6, 0.45, 0.35, 0.65, 0.12, 1, 0 });
            return new TrunkProfiles { LeanWidth = leanWidth, LeanDepth = leanDepth, LeanOffset = leanOffset, FatWidth = fatWidth, FatDepth = fatDepth, FatOffset = fatOffset };
        }

        /// <summary>skinrules.js rulesTraits(body): its traits, `dev` and `ribs` (ribs show through a starved or thin trunk, not a lean trained one).</summary>
        public static RulesTraits Rules(ShapeBody body)
        {
            SculptTraits traits = Traits(body);
            double dev = traits.Developed;
            double lean = traits.Trunk.Lean;
            double bony = traits.Trunk.Bony * (1 - 0.85 * Clamp(dev));
            return new RulesTraits { Traits = traits, Dev = dev, Ribs = JsMath.Pow(lean, 1.6) * Smooth(0.22, 0.85, bony) * (traits.Female ? 0.85 : 1) };
        }
    }
}
