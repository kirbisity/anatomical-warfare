using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>facemorph.js faceMorphWeights' result: each 0..1, and the sex.</summary>
    public struct MorphWeights
    {
        public double Gaunt, Full, Defined, Square, Sag;
        public bool Female;
    }

    /// <summary>
    /// src/facemorph.js: the face follows the body. <see cref="Weights"/> from the body's make-up, <see cref="HeadPoint"/> the small displacement
    /// of a head point (unit space, x forward, y up, z to the left), <see cref="Marks"/> the shading painted per vertex. Plain doubles, in the
    /// source's order of operations.
    /// </summary>
    public static class FaceMorph
    {
        /// <summary>FACE_MORPH.most: the most any point moves (of the head's radius).</summary>
        public const double Most = 0.24;

        private static double Clamp(double v, double low = 0, double high = 1) => Math.Min(high, Math.Max(low, v));
        private static double S(double low, double high, double x)
        {
            double t = Clamp((x - low) / (high - low));
            return t * t * (3 - 2 * t);
        }
        private static double Hump(double x, double centre, double width)
        {
            double d = (x - centre) / width;
            return JsMath.Exp(-JsMath.Pow(d, 2));
        }

        /// <summary>faceMorphWeights, from its inputs (FaceRecord.Morph: bmi, smi, bodyFat, exercise, frame, age).</summary>
        public static MorphWeights Weights(bool female, double[] m)
        {
            double bmi = m[0], smi = m[1], fat = m[2], exercise = m[3], frame = m[4], age = m[5];
            double offset = female ? 0.08 : 0;
            double gaunt = S(18.5, 14, bmi) * S(0.16 + offset, 0.06 + offset, fat);
            double full = S(0.2 + offset, 0.44 + offset, fat) * S(24, 34, bmi);
            double defined = S(0.17 + offset, 0.08 + offset, fat) * (1 - 0.6 * gaunt);
            double square = Clamp((female ? 0.25 : 1) * (0.55 * S(8, 12.5, smi) + 0.35 * exercise + 0.15 * frame)) * (1 - 0.5 * full);
            double sag = S(40, 75, age);
            return new MorphWeights { Gaunt = gaunt, Full = full, Defined = defined, Square = square, Sag = sag, Female = female };
        }

        /// <summary>morphHeadPoint: the point moved by the morph (bounded by <see cref="Most"/>).</summary>
        public static void HeadPoint(double x, double y, double z, in MorphWeights w, out double ox, out double oy, out double oz)
        {
            double side = z >= 0 ? 1 : -1;
            double az = Math.Abs(z);
            double g = w.Gaunt, f = w.Full, d = w.Defined, sq = w.Square, sag = w.Sag;
            double dx = 0, dy = 0, dz = 0;
            double front = S(0.0, 0.55, x);
            double cheek = Hump(y, -0.45, 0.17) * S(0.25, 0.55, az) * front;
            dz += side * cheek * (-0.11 * g - 0.025 * d + 0.16 * f);
            dx += cheek * (-0.045 * g + 0.05 * f);
            double bone = Hump(y, -0.2, 0.09) * Hump(az, 0.68, 0.16) * front;
            dz += side * bone * (0.04 * g + 0.02 * d);
            double temple = Hump(y, 0.15, 0.17) * S(0.5, 0.75, az) * S(0.1, 0.5, x);
            dz -= side * temple * 0.07 * g;
            double socket = Hump(y, -0.07, 0.11) * Hump(az, 0.36, 0.15) * S(0.5, 0.8, x);
            dx -= socket * 0.045 * g;
            double brow = Hump(y, 0.17, 0.08) * S(0.6, 0.15, az) * S(0.5, 0.8, x);
            dx += brow * (0.02 * g + 0.018 * sq * (w.Female ? 0.3 : 1));
            double lower = S(-0.3, -0.75, y);
            dz += z * lower * (0.16 * f - 0.04 * g);
            double corner = Hump(y, -0.68, 0.14) * S(0.45, 0.75, az) * S(-0.4, 0.1, x);
            dz += side * corner * (0.055 * sq + 0.02 * d);
            double chin = Hump(y, -1.02, 0.12) * S(0.35, 0.05, az) * S(0.2, 0.7, x);
            dz += z * chin * 0.35 * sq;
            dx += chin * 0.02 * sq;
            double jowl = Hump(y, -0.78, 0.13) * Hump(az, 0.5, 0.17) * S(-0.1, 0.4, x);
            dz += side * jowl * (0.09 * f + 0.03 * sag);
            dy -= jowl * (0.07 * f + 0.04 * sag);
            double under = S(-0.55, -0.95, y) * Hump(x, 0.15, 0.3) * S(0.75, 0.25, az);
            dy -= under * 0.2 * f;
            dx += under * 0.07 * f;
            double nape = S(-0.25, -0.7, y) * S(0.1, -0.5, x);
            dz += z * nape * 0.1 * f;
            dx -= nape * 0.06 * f;
            double length = JsMath.Hypot(dx, dy, dz);
            double scale = length > Most ? Most / length : 1;
            ox = x + dx * scale;
            oy = y + dy * scale;
            oz = z + dz * scale;
        }

        /// <summary>
        /// (lane 2, Fable review 1 #2 and #3) <see cref="HeadPoint"/> as the battle's heads draw it: the page's put a heavy man's fullness at mouth height, a
        /// shelf standing out sideways (mumps). Here the cheeks fill less, the widest point is the jaw's angle, the side push is 40% less, the fullness goes
        /// under the chin and runs into the neck; and age sags the jowls and cheeks, puffs the lower lids and hoods the upper. The page's is kept for parity
        /// (FaceTests, FaceDriveTests); a head is built with this one only when it is drawn (<see cref="HeadLattice.Build"/>'s <c>drawn</c>).
        /// </summary>
        public static void HeadPointDrawn(double x, double y, double z, in MorphWeights w, out double ox, out double oy, out double oz)
        {
            double side = z >= 0 ? 1 : -1;
            double az = Math.Abs(z);
            double g = w.Gaunt, f = w.Full, d = w.Defined, sq = w.Square, sag = w.Sag;
            double old = S(0.5, 1, sag);
            double dx = 0, dy = 0, dz = 0;
            double front = S(0.0, 0.55, x);
            double cheek = Hump(y, -0.45, 0.17) * S(0.25, 0.55, az) * front;
            dz += side * cheek * (-0.11 * g - 0.025 * d + 0.05 * f);
            dx += cheek * (-0.045 * g + 0.025 * f);
            dy -= cheek * 0.025 * old;
            double bone = Hump(y, -0.2, 0.09) * Hump(az, 0.68, 0.16) * front;
            dz += side * bone * (0.04 * g + 0.02 * d);
            double temple = Hump(y, 0.15, 0.17) * S(0.5, 0.75, az) * S(0.1, 0.5, x);
            dz -= side * temple * 0.07 * g;
            double socket = Hump(y, -0.07, 0.11) * Hump(az, 0.36, 0.15) * S(0.5, 0.8, x);
            dx -= socket * 0.045 * g;
            double brow = Hump(y, 0.17, 0.08) * S(0.6, 0.15, az) * S(0.5, 0.8, x);
            dx += brow * (0.02 * g + 0.018 * sq * (w.Female ? 0.3 : 1));
            // the jaw's angle: where a heavy face is widest, behind and below the mouth
            double angle = Hump(y, -0.74, 0.15) * Hump(az, 0.6, 0.2) * S(-0.35, 0.2, x);
            dz += side * angle * 0.07 * f;
            double lower = S(-0.45, -0.85, y);
            dz += z * lower * (0.096 * f - 0.04 * g);
            double corner = Hump(y, -0.68, 0.14) * S(0.45, 0.75, az) * S(-0.4, 0.1, x);
            dz += side * corner * (0.055 * sq + 0.02 * d);
            double chin = Hump(y, -1.02, 0.12) * S(0.35, 0.05, az) * S(0.2, 0.7, x);
            dz += z * chin * 0.35 * sq;
            dx += chin * 0.02 * sq;
            double jowl = Hump(y, -0.8, 0.13) * Hump(az, 0.5, 0.17) * S(-0.1, 0.4, x);
            dz += side * jowl * (0.05 * f + 0.03 * sag);
            dy -= jowl * (0.06 * f + 0.07 * sag);
            // under the chin, the fullness hangs and runs back into the neck
            double under = S(-0.55, -0.95, y) * Hump(x, 0.1, 0.38) * S(0.9, 0.3, az);
            dy -= under * (0.24 * f + 0.04 * old);
            dx += under * 0.06 * f;
            double nape = S(-0.25, -0.7, y) * S(0.1, -0.5, x);
            dz += z * nape * 0.1 * f;
            dx -= nape * 0.06 * f;
            // age: the lower lids puff, the upper lids hood at their outer half
            double bag = Hump(y, -0.2, 0.05) * Hump(az, 0.36, 0.11) * S(0.55, 0.85, x);
            dx += bag * 0.018 * old;
            double hood = Hump(y, 0.0, 0.045) * Hump(az, 0.44, 0.1) * S(0.55, 0.85, x);
            dy -= hood * 0.022 * old;
            dx += hood * 0.008 * old;
            double length = JsMath.Hypot(dx, dy, dz);
            double scale = length > Most ? Most / length : 1;
            ox = x + dx * scale;
            oy = y + dy * scale;
            oz = z + dz * scale;
        }

        /// <summary>faceMarks: the multipliers [r, g, b] on the skin at a point of the head.</summary>
        public static void Marks(double x, double y, double z, in MorphWeights w, out double r, out double gg, out double b)
        {
            double az = Math.Abs(z);
            double g = w.Gaunt, f = w.Full, d = w.Defined, sag = w.Sag;
            double front = S(0.1, 0.6, x);
            double dark = 0;
            double red = 0;
            double socket = Hump(y, -0.08, 0.12) * Hump(az, 0.36, 0.2) * S(0.45, 0.8, x);
            double ring = socket * (1 - Hump(y, -0.06, 0.05) * Hump(az, 0.36, 0.12));
            dark += ring * (0.05 + 0.3 * g);
            dark += 0.16 * g * Hump(y, -0.47, 0.11) * Hump(az, 0.56, 0.1) * front;
            dark += 0.1 * g * Hump(y, 0.14, 0.13) * S(0.6, 0.85, az) * S(0.2, 0.55, x);
            dark += 0.1 * d * Hump(y, -0.4, 0.1) * Hump(az, 0.66, 0.12) * front;
            dark += 0.08 * (d + g) * Hump(y, -0.82, 0.07) * S(0.45, 0.75, az);
            double jowlLine = Math.Abs(az - (0.62 - 0.32 * Clamp((-0.6 - y) / 0.4)));
            dark += 0.16 * (f + 0.4 * sag) * JsMath.Exp(-JsMath.Pow(jowlLine / 0.07, 2)) * S(-0.55, -0.75, y) * S(-1.05, -0.92, y) * front;
            dark += 0.22 * f * Hump(y, -1.0 - 0.12 * f, 0.05) * S(0.55, 0.2, az) * S(-0.1, 0.3, x) * S(0.75, 0.45, x);
            double fold = Math.Abs(az - (0.17 + 0.09 * Clamp((-0.35 - y) / 0.3)));
            dark += 0.12 * (0.4 * f + sag) * JsMath.Exp(-JsMath.Pow(fold / 0.025, 2)) * S(-0.3, -0.4, y) * S(-0.7, -0.6, y) * front;
            red += 0.1 * f * Hump(y, -0.35, 0.15) * Hump(az, 0.5, 0.18) * front;
            r = 1 - dark * 0.55 + red * 0.5;
            gg = 1 - dark * 0.85 - red;
            b = 1 - dark * 0.8 - red;
            r *= 1 - 0.04 * g + 0.03 * f;
            gg *= 1 - 0.01 * g - 0.03 * f;
            b *= 1 + 0.03 * g - 0.04 * f;
        }
    }
}
