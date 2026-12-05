using System;

namespace Hacs.Viewer
{
    /// <summary>A horse's coat (src/horsemesh.js horseCoat): its colours as rgb in 0..1, its marks.</summary>
    public sealed class HorseCoat
    {
        public string Type;
        public double[] Body, Points, Mane, Belly, Muzzle, Hoof;
        public int Blaze;
        public int[] Socks;
        public double Dapple;
        public bool Stripe, Bars;
    }

    /// <summary>
    /// The coat of a horse and the seed that picks its markings, as the JS has them: horsemesh.js `horseRandom` and `horseCoat`, horseview.js
    /// `horseSeed` (the horse's id, breed and coat text to one of <see cref="Variety"/> looks) and `horseCaparison`.
    /// </summary>
    public static class HorseCoats
    {
        /// <summary>HORSE_LOOK.variety: how many different models a breed keeps for coats and markings.</summary>
        public const int Variety = 12;

        private static readonly double[] Dark = { 0.075, 0.055, 0.05 };

        /// <summary>A repeatable random stream from a seed (a mulberry32, as the JS: Math.imul and unsigned shifts, in wrapping uints).</summary>
        public sealed class Random
        {
            private uint _state;
            public Random(uint seed) { _state = seed; }

            public double Next()
            {
                unchecked
                {
                    _state += 0x6d2b79f5u;
                    uint t = _state;
                    t = (t ^ (t >> 15)) * (t | 1u);
                    t ^= t + (t ^ (t >> 7)) * (t | 61u);
                    return (t ^ (t >> 14)) / 4294967296.0;
                }
            }
        }

        /// <summary>horseview.js horseSeed: `hash = id * 7 + 3`, then `hash * 31 + charCode` over `breed + coat` as unsigned 32-bit.</summary>
        public static int Seed(int id, string breed, string coat)
        {
            uint hash = (uint)(id * 7 + 3);
            foreach (char c in breed + coat) hash = unchecked(hash * 31u + c);
            return 1 + (int)(hash % Variety);
        }

        /// <summary>horseview.js horseCaparison: its own say (<paramref name="explicitly"/>: 0 no, 1 yes, else none), else an unarmoured heavy horse now and then.</summary>
        public static bool Caparison(int explicitly, string breed, string barding, int seed)
        {
            if (explicitly == 0 || explicitly == 1) return explicitly == 1;
            return (breed == "destrier" || breed == "warhorse") && (string.IsNullOrEmpty(barding) ? "bare" : barding) == "bare" && seed % 2 == 0;
        }

        private static double[] Hex(int rgb) => new[] { ((rgb >> 16) & 255) / 255.0, ((rgb >> 8) & 255) / 255.0, (rgb & 255) / 255.0 };
        private static double[] Lerp3(double[] a, double[] b, double t) => new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t };
        private static double[] Scale3(double[] a, double s) => new[] { a[0] * s, a[1] * s, a[2] * s };

        /// <summary>horsemesh.js horseCoat(hex, seed): <paramref name="rgb"/> is the hex's 24 bits.</summary>
        public static HorseCoat Coat(int rgb, int seed)
        {
            double[] body = Hex(rgb);
            double r = body[0], g = body[1], b = body[2];
            double lum = 0.3 * r + 0.59 * g + 0.11 * b;
            double spread = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
            double ratio = g / Math.Max(r, 1e-3);
            string type = lum < 0.165 ? "black" : spread < 0.09 ? "grey" : ratio > 0.74 ? "dun" : ratio < 0.66 && lum > 0.2 ? "chestnut" : lum < 0.3 ? "bay" : "chestnut";
            var random = new Random(unchecked((uint)((ulong)seed * 2654435761UL + 12345UL)));
            bool plain = type == "black" || type == "dun";
            double face = random.Next();
            int blaze = plain && face < 0.7 ? 0 : face < 0.35 ? 0 : face < 0.6 ? 1 : face < 0.82 ? 2 : 3;
            var socks = new int[4];
            for (int k = 0; k < 4; k++)
            {
                double roll = random.Next();
                socks[k] = type == "grey" ? 0 : roll < (plain ? 0.85 : 0.68) ? 0 : roll < (plain ? 0.95 : 0.88) ? 2 : 3;
            }
            bool flaxen = type == "chestnut" && random.Next() < 0.35;
            double[] points = body;
            if (type == "bay" || type == "dun") points = Dark;
            if (type == "black") points = Scale3(body, 0.8);
            if (type == "grey") points = Scale3(body, 0.72);
            double[] mane = type == "chestnut" ? (flaxen ? Lerp3(body, new[] { 0.82, 0.68, 0.42 }, 0.75) : Scale3(body, 0.82)) : type == "grey" ? Scale3(body, 0.88) : points;
            bool anySock = socks[0] != 0 || socks[1] != 0 || socks[2] != 0 || socks[3] != 0;
            return new HorseCoat
            {
                Type = type, Body = body, Points = points, Mane = mane,
                Belly = Lerp3(body, new[] { 0.82, 0.76, 0.66 }, type == "black" ? 0.06 : 0.18),
                Muzzle = type == "grey" ? new[] { 0.28, 0.25, 0.25 } : new[] { 0.17, 0.13, 0.12 },
                Hoof = type == "grey" || anySock ? new[] { 0.2, 0.17, 0.15 } : new[] { 0.13, 0.11, 0.1 },
                Blaze = blaze, Socks = socks, Dapple = type == "grey" ? 0.07 : 0.015, Stripe = type == "dun", Bars = type == "dun",
            };
        }
    }
}
