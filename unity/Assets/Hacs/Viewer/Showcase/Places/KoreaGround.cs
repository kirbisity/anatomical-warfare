using System;
using System.Collections.Generic;
using Hacs.Viewer.Land;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The ground of Pyongyang (pure): over the walked place the sim's own three height fields (PyongyangTown.Solids()'s `field`s: the field before the west wall, the
    /// town inside it, the river's bank and ice), read by the sim's own FieldHeight; under the west wall, where the sim has the wall's solids and no field, earth just below
    /// its walk; beyond them the web's far country (places/pyongyang.js:1338 pyFar, ported: the same function its south field was sampled from), and past that, for the
    /// eye only, rocky mountains (<see cref="Mountains"/>). In Unity's frame about the floor's middle: the place's (x, z) is Unity's (x - shift, -z). The sim is read, never changed.
    /// </summary>
    public sealed class KoreaGround
    {
        // places/pyongyang.js PYONGYANG_PLACE, STORY_WALL: the west wall's foot and height, its run, the gate's middle and half width, the hill, the river
        public const double WallX = 1, WallHigh = 4.5, WallBack = 4.8, WallNorth = -120, WallSouth = 125, GateZ = -50, GateHalf = 10, HillHigh = 13, IceLevel = -2.2;
        private static readonly double[] Hill = { -70, -120 }, River = { 150, 200, 520, 600 };
        // PY_KNOLLS: [x, z, radius, high]
        private static readonly double[][] Knolls =
        {
            new double[] { -42, 38, 17, 3.6 }, new double[] { -88, -44, 21, 4.4 }, new double[] { -28, -40, 12, -1.5 }, new double[] { -112, 52, 23, 5.2 }, new double[] { -64, 78, 18, 3.0 },
            new double[] { -20, 92, 14, -1.3 }, new double[] { -128, -96, 26, 6.5 }, new double[] { -58, -98, 20, 4.0 }, new double[] { -132, 104, 22, 3.5 },
        };

        /// <summary>How high (m) the far mountains stand (0: the web's low hills alone), from how far out they begin and over what distance they rise to it.</summary>
        public static double MountainHigh = 440, MountainFrom = 220, MountainRise = 1100;

        /// <summary>(final) How much of each finer fold of the mountains is kept (0.5: smooth, rounded; 0.68: broken crags), and how sharp their crests are (2: rounded; 3: knife-edged).</summary>
        public static double MountainCrag = 0.6, MountainSharp = 2.2;

        /// <summary>The far country's hills rise with distance to here (PY_FAR.reach) and no further.</summary>
        public const double Reach = 1500;

        public readonly double Shift;
        private readonly List<LieField> _fields = new List<LieField>();

        /// <summary>The ground of the place whose <paramref name="solids"/> these are, its frame's middle at the place's x = <paramref name="shift"/>.</summary>
        public KoreaGround(IEnumerable<TownSolid> solids, double shift)
        {
            Shift = shift;
            foreach (TownSolid s in solids)
                if (s.Kind == "field") _fields.Add(new LieField { AtX = s.At[0], AtZ = s.At[1], Size = s.Size, Cells = s.Cells, Heights = s.Heights });
        }

        /// <summary>The ground's height (m) at Unity's (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public double At(double x, double z) => InPlace(x + Shift, -z);

        /// <summary>The ground's height at the place's (x, z).</summary>
        public double InPlace(double x, double z)
        {
            if (x > WallX && x < WallBack && z >= WallNorth && z <= WallSouth)
            {
                // (within the wall's body: the outer third stays at the foot, so the drawn face is seen whole; the rest is earth a hand under the walk, which the town's bank meets)
                double foot = Foot(z);
                return x < WallX + 1.5 || Math.Abs(z - GateZ) < GateHalf - 0.01 ? foot : foot + WallHigh - 0.3;
            }
            foreach (LieField f in _fields)
                if (EnvLie.At(f, x, z, out double h)) return h;
            return Far(x, z) + Mountains(x, z);
        }

        /// <summary>Whether the sim has a field of ground at the place's (x, z).</summary>
        public bool Walked(double x, double z)
        {
            foreach (LieField f in _fields) if (EnvLie.At(f, x, z, out _)) return true;
            return false;
        }

        private static double Smooth(double a, double b, double x) { double t = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }

        /// <summary>pyFoot: the height of the wall's foot along it: level, then up the hill to the north.</summary>
        public static double Foot(double z) => HillHigh * Smooth(Hill[0], Hill[1], z);

        /// <summary>pyOutside: the ground before the west wall (x up to its foot).</summary>
        public static double Outside(double x, double z)
        {
            double free = Smooth(WallX - 10, WallX - 25, x), relief = (Fbm((x + 450) / 900, (z + 450) / 900, 20, 3, 5) - 0.5) * 3.6;
            foreach (double[] k in Knolls) relief += k[3] * Math.Exp(-((x - k[0]) * (x - k[0]) + (z - k[1]) * (z - k[1])) / (k[2] * k[2] * 0.5));
            return Foot(z) * (1 + 0.5 * Smooth(WallX, -120, x)) + relief * free;
        }

        /// <summary>pyRiver: the river's share (1 on its ice) at the place's z.</summary>
        public static double Icy(double z) => Smooth(River[0], River[1], z) * (1 - Smooth(River[2], River[3], z));

        /// <summary>pyFar: the far country beyond the walked ground: hills rising with distance, higher to the north, and the river's level of ice.</summary>
        public static double Far(double x, double z)
        {
            double out_ = Math.Min(Reach, Math.Max(0, Math.Max(Math.Abs(x) - 150, Math.Abs(z) - 130)));
            double ridge = Fbm((x + 4000) / 8000, (z + 4000) / 8000, 16, 3, 9);
            double hills = out_ * (0.03 + 0.4 * ridge * ridge) * (0.5 + Smooth(60, -400, z)) * (0.3 + 0.7 * Smooth(160, -150, x));
            double river = Icy(z), zc = Math.Max(-130, Math.Min(130, z)), near = x <= 1 ? Outside(Math.Max(-149, x), zc) : Foot(zc);
            return (near + hills) * (1 - river) + IceLevel * river;
        }

        /// <summary>
        /// The mountains behind the town, drawn only (the owner's references: a high broken skyline fading in the haze, not a flat horizon): ridges and spurs that begin
        /// <see cref="MountainFrom"/> m past the walked ground, highest to the north and west, lower where the town runs on east, none on the river.
        /// </summary>
        public static double Mountains(double x, double z)
        {
            if (MountainHigh <= 0) return 0;
            double out_ = Math.Max(0, Math.Max(Math.Abs(x) - 150, Math.Abs(z) - 130)), grown = Smooth(MountainFrom, MountainFrom + MountainRise, out_);
            if (grown <= 0) return 0;
            double u = x / 1150, v = z / 1150;
            u += 0.3 * PlaceRelief.Noise(u * 0.7 + 5.1, v * 0.7 - 2.3, 71); v += 0.3 * PlaceRelief.Noise(u * 0.7 - 7.7, v * 0.7 + 1.9, 72);
            double sum = 0, amp = 1, norm = 0, freq = 1, carry = 1;
            for (int o = 0; o < 6; o++)
            {
                // (each octave's crests stand on the one before's: spurs run down from the ridges, the valleys stay smooth)
                double k = 1 - Math.Abs(PlaceRelief.Noise(u * freq, v * freq, 80 + o));
                k = Math.Pow(k, MountainSharp);
                sum += amp * k * carry; norm += amp;
                carry = Math.Min(1, k * 1.4);
                amp *= MountainCrag; freq *= 2.1;
            }
            double way = 0.45 + 0.55 * Smooth(500, -900, z) + 0.25 * Smooth(200, -1200, x) - 0.2 * Smooth(200, 1200, x);
            return MountainHigh * grown * Math.Max(0, sum / norm - 0.12) * 1.5 * Math.Max(0.2, way) * (1 - Icy(z));
        }

        // ---- townkit/tex.js's noise, as the web's fields were sampled from it

        private static double Hash(int i, int j, int seed)
        {
            unchecked
            {
                int h = i * 374761393 ^ j * 668265263 ^ seed * 1274126177;
                h = (h ^ (int)((uint)h >> 13)) * 1274126177;
                return (uint)(h ^ (int)((uint)h >> 16)) / 4294967296.0;
            }
        }

        private static double Noise(double x, double y, int period, int seed)
        {
            double x0 = Math.Floor(x), y0 = Math.Floor(y), fx = x - x0, fy = y - y0, sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);
            int Wrap(double n) => (int)((n % period + period) % period);
            double a = Hash(Wrap(x0), Wrap(y0), seed), b = Hash(Wrap(x0 + 1), Wrap(y0), seed), c = Hash(Wrap(x0), Wrap(y0 + 1), seed), d = Hash(Wrap(x0 + 1), Wrap(y0 + 1), seed);
            return a + (b - a) * sx + (c - a) * sy + (a - b - c + d) * sx * sy;
        }

        /// <summary>tkFbm: fractal noise over a repeat, <paramref name="cells"/> across at the first octave.</summary>
        public static double Fbm(double u, double v, int cells, int octaves, int seed)
        {
            double sum = 0, weight = 0, amplitude = 1;
            int period = cells;
            for (int octave = 0; octave < octaves; octave++)
            {
                sum += amplitude * Noise(u * period, v * period, period, seed + octave * 17);
                weight += amplitude;
                amplitude *= 0.5;
                period *= 2;
            }
            return sum / weight;
        }
    }
}
