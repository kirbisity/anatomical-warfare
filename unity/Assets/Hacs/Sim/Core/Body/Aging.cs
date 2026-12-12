// src/aging.js (slice C4a): what the years do to a body, and the greying of hair. AGEING and GREYING are generated tables (LeafTables.g.cs),
// read through `Tables` (t.LeafBody.Ageing, t.LeafBody.Greying). Every function is the source's, in its order of evaluation.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Body
{
    /// <summary>The result of `ageing`: shares of peak (muscle mass, strength, fast fibres, joints, aerobic capacity), the bone T-score change, and the stoop (rad).</summary>
    public sealed class AgeingResult
    {
        public double Muscle;
        public double Strength;
        public double Fast;
        public double Joints;
        public double Aerobic;
        public double Bone;
        public double Stoop;
    }

    public static class Aging
    {
        /// <summary>A curve's value at `age` for training level `exercise` (0 sedentary, 1 trained). Private in the source (`ageCurve`); public here for the tests.</summary>
        public static double AgeCurve(double[][] points, double age, double exercise)
        {
            double t = Js.Max(0, Js.Min(1, exercise));
            double at = Js.Max(points[0][0], Js.Min(points[points.Length - 1][0], age));
            for (int index = 1; index < points.Length; index += 1)
            {
                double a0 = points[index - 1][0], s0 = points[index - 1][1], e0 = points[index - 1][2];
                double a1 = points[index][0], s1 = points[index][1], e1 = points[index][2];
                if (at <= a1)
                {
                    double u = (at - a0) / Js.Or(a1 - a0, 1);
                    double sedentary = s0 + (s1 - s0) * u;
                    double trained = e0 + (e1 - e0) * u;
                    return sedentary + (trained - sedentary) * t;
                }
            }
            double[] last = points[points.Length - 1];
            return last[1] + (last[2] - last[1]) * t;
        }

        /// <summary>
        /// What age (with sex, training and feeding) leaves of a young adult's body. `starving` 0..1 (from body fat below the healthy floor), `bodyFat` 0..1
        /// (the source's defaults 0.15 and 0).
        /// </summary>
        public static AgeingResult Ageing(Tables t, BodyInputs inputs, double bodyFat = 0.15, double starving = 0, double? exerciseGiven = null)
        {
            AgeingTable ageing = t.LeafBody.Ageing;
            // (`exerciseGiven`: his inputs with that exercise, `{ ...inputs, exercise }`, read without the copy.)
            double exercise = exerciseGiven ?? Js.Coalesce(inputs.Exercise, 0.5);
            // Starved, the body is older than its years.
            double age = Js.Coalesce(inputs.Age, 27) + ageing.StarvedYears * starving;
            double overFat = Js.Max(0, bodyFat - ageing.FatFrom);
            double midlife = Js.Max(0, Js.Min(1, (age - 40) / 30));
            double muscle = AgeCurve(ageing.Muscle, age, exercise);
            double strength = AgeCurve(ageing.Strength, age, exercise) * (1 - ageing.StarvedStrength * starving) * (1 - ageing.FatQuality * overFat * midlife);
            double jointAge = age + ageing.FatJointYears * overFat;
            double stoop = ageing.Stoop.At100 * Js.Max(0, (age - ageing.Stoop.From) / (100 - ageing.Stoop.From)) * (1 - 0.6 * exercise);
            return new AgeingResult
            {
                Muscle = muscle,
                Strength = strength,
                Fast = AgeCurve(ageing.Fast, age, exercise),
                Joints = AgeCurve(ageing.Joints, jointAge, exercise),
                Aerobic = AgeCurve(ageing.Aerobic, age, exercise),
                Bone = AgeCurve(inputs.Sex == "female" ? ageing.Bone.Female : ageing.Bone.Male, age, exercise),
                Stoop = stoop,
            };
        }

        /// <summary>The share of a head's hair that has gone grey at `age` (0 young .. 1 white), 0.5 at fifty.</summary>
        public static double GreyShare(Tables t, double age)
        {
            GreyingTable greying = t.LeafBody.Greying;
            double progress = (Js.Min(age, greying.FullBy) - greying.From) / (greying.FullBy - greying.From);
            return progress <= 0 ? 0 : Js.Min(1, JsMath.Pow(progress, greying.Shape));
        }

        /// <summary>A '#rrggbb' hair colour as it reads at `age`: the natural colour mixed toward white-grey by the grey share (anything that is not '#' and six hex digits is left alone).</summary>
        public static string GreyedHair(Tables t, string natural, double age)
        {
            double share = GreyShare(t, age);
            if (share == 0 || !IsHexColour(natural)) return natural;
            double[] white = t.LeafBody.Greying.White;
            string text = "#";
            for (int index = 0; index < 3; index++)
            {
                int start = 1 + 2 * index;
                double channel = Js.Round(HexByte(natural, start) * (1 - share) + white[index] * share);
                text += HexOf(channel);
            }
            return text;
        }

        // /^#[0-9a-f]{6}$/i
        private static bool IsHexColour(string s)
        {
            if (s == null || s.Length != 7 || s[0] != '#') return false;
            for (int i = 1; i < 7; i++) if (HexDigit(s[i]) < 0) return false;
            return true;
        }

        private static int HexDigit(char c) => c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;

        private static int HexByte(string s, int start) => HexDigit(s[start]) * 16 + HexDigit(s[start + 1]);

        // the two-digit lower-case hex of a whole number 0..255 (the share keeps it there); NaN reads 'NaN' as JS does.
        private static string HexOf(double value)
        {
            if (double.IsNaN(value)) return "NaN";
            if (value < 0 || value > 255 || value != System.Math.Floor(value)) throw new System.InvalidOperationException("a colour channel outside 0..255: " + value);
            const string digits = "0123456789abcdef";
            int v = (int)value;
            return new string(new[] { digits[v >> 4], digits[v & 15] });
        }
    }
}
