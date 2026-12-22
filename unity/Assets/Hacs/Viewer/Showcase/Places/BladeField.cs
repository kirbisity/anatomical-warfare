using System;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The indirect blades' maths (terrain design S1, section 2.5; pure, no Unity), which PlaceBlades.compute does again on the graphics card, number for number:
    /// <list type="bullet">
    /// <item>Where blades may stand: square cells round the camera (<see cref="Cell"/> m), each with <see cref="Slots"/> places for a blade at the full density
    /// (the page's finest sward, grass.js ENV.grass.layers[0]: 110,000 blades a 16 m tile), each place a blade's spot and its own numbers from <see cref="Random"/> of
    /// the cell and the slot, so a blade stands where it stood whatever the camera does.</item>
    /// <item>Whether one grows: its threshold under the density there (the place's density map: the near map's sward, thinned where the ground is bare) times
    /// the share the distance keeps (<see cref="Lod.Keep"/>) times the runtime scale (<see cref="Grows"/>). One blade's threshold is fixed, so thinning with
    /// distance or a lower scale takes the same blades away, the last ones first; a blade near its threshold is short (<see cref="Emerge"/>), so none pops.</item>
    /// <item>How wide: as the page widens a ring it thins (grass.js envGrassQuality, width / sqrt(share)), so the ground stays covered (<see cref="Widen"/>).</item>
    /// </list>
    /// </summary>
    public static class BladeField
    {
        /// <summary>The page's finest sward: blades a square metre (110,000 over a 16 m tile).</summary>
        public const double WebPerSquareMetre = 110000.0 / (16.0 * 16.0);
        /// <summary>The page's finest blade's width at the root (m).</summary>
        public const double WebWidth = 0.018;
        /// <summary>A cell's side (m): one thread group a cell on the graphics card.</summary>
        public const double Cell = 2.0;
        /// <summary>The threads a cell's group runs (PlaceBlades.compute's numthreads).</summary>
        public const int GroupThreads = 64;

        /// <summary>How the blades thin with distance: all of them to <see cref="Near"/> m, then as (Near / d)^<see cref="Falloff"/>, never under <see cref="Least"/>,
        /// faded to none from <see cref="FadeFrom"/> to <see cref="Reach"/> m.</summary>
        public sealed class Lod
        {
            public double Near = 6, Falloff = 2, Least = 0.02, FadeFrom = 32, Reach = 40;

            /// <summary>The design's tiers (owner, 12-21): the laptop's blades to 40 m; the phone's to 25 m (its density is the caps' share).</summary>
            public static Lod For(PlaceTier tier) => tier == PlaceTier.Phone ? new Lod { Near = 4, FadeFrom = 20, Reach = 25 } : new Lod();

            /// <summary>The share of the blades kept at <paramref name="distance"/> m from the camera (1 near, 0 past the reach).</summary>
            public double Keep(double distance)
            {
                if (distance >= Reach) return 0;
                double keep = distance <= Near ? 1 : Math.Max(Least, Math.Pow(Near / distance, Falloff));
                return keep * (1 - Smooth(FadeFrom, Reach, distance));
            }
        }

        /// <summary>A smoothstep from <paramref name="a"/> to <paramref name="b"/> (HLSL's, for a &lt; b; a step at a for a = b).</summary>
        public static double Smooth(double a, double b, double x)
        {
            if (b <= a) return x < a ? 0 : 1;
            double t = Math.Max(0, Math.Min(1, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>How much wider a blade stands where <paramref name="keep"/> of them grow (grass.js envGrassQuality: width / sqrt(share)), at most 8 times.</summary>
        public static double Widen(double keep) => Math.Min(8, 1 / Math.Sqrt(Math.Max(keep, 1.0 / 64)));

        /// <summary>The places for a blade in a cell at <paramref name="perSquareMetre"/> blades a square metre.</summary>
        public static int Slots(double perSquareMetre, double cell = Cell) => (int)Math.Ceiling(perSquareMetre * cell * cell);

        /// <summary>Whether a blade of threshold <paramref name="threshold"/> (0..1) grows where the density is <paramref name="density"/>, <paramref name="keep"/> of them kept, at <paramref name="scale"/>.</summary>
        public static bool Grows(double threshold, double density, double keep, double scale) => threshold < Want(density, keep, scale);

        /// <summary>The share of a cell's places that grow a blade.</summary>
        public static double Want(double density, double keep, double scale) => Math.Max(0, Math.Min(1, density)) * keep * Math.Max(0, Math.Min(1, scale));

        /// <summary>
        /// How tall a growing blade stands, 0..1 of its height: short just under its threshold (the last quarter of the way), full well under it, so blades thinned by
        /// the distance or the scale shrink away rather than pop; and all full where every blade is wanted (the shortening fades out as want^4 nears 1), so the sward
        /// near the camera keeps the page's heights.
        /// </summary>
        public static double Emerge(double threshold, double want)
        {
            if (want <= 0 || threshold >= want) return 0;
            double e = Math.Min(1, (want - threshold) / (0.25 * want)), full = Math.Pow(Math.Min(1, want), 4);
            return e + (1 - e) * full;
        }

        /// <summary>The cell holding the point (m): floor(x / cell), floor(z / cell).</summary>
        public static int CellOf(double x, double cell = Cell) => (int)Math.Floor(x / cell);

        /// <summary>The cells a side the camera's square holds, to the reach each way.</summary>
        public static int CellsAcross(Lod lod, double cell = Cell) => 2 * (int)Math.Ceiling(lod.Reach / cell) + 1;

        /// <summary>How far (m) the camera at (x, z) is from the nearest point of cell (cx, cz) on the ground plane (0 inside it).</summary>
        public static double CellDistance(double x, double z, int cx, int cz, double cell = Cell)
        {
            double dx = Math.Max(0, Math.Max(cx * cell - x, x - (cx + 1) * cell));
            double dz = Math.Max(0, Math.Max(cz * cell - z, z - (cz + 1) * cell));
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The places of a cell its group need look at: those whose <see cref="Threshold"/> could be under the share wanted at the cell's nearest point (density 1).</summary>
        public static int Looked(int slots, double nearestKeep, double scale) => Math.Min(slots, (int)Math.Ceiling(slots * Want(1, nearestKeep, scale)));

        /// <summary>PCG's hash (O'Neill's pcg_hash), as PlaceBlades.compute's: 32-bit unsigned, wrapping.</summary>
        public static uint Hash(uint v)
        {
            unchecked
            {
                uint state = v * 747796405u + 2891336453u;
                uint word = ((state >> (int)((state >> 28) + 4u)) ^ state) * 277803737u;
                return (word >> 22) ^ word;
            }
        }

        /// <summary>A number 0..1 (never 1) of a cell, a slot and a channel (0, 1: where in the cell; 2: the threshold; 3, 4: the blade's own r1, r2), as the compute's.</summary>
        public static double Random(int cx, int cz, int slot, int channel)
        {
            unchecked
            {
                uint h = Hash((uint)cx ^ Hash((uint)cz ^ Hash((uint)slot ^ Hash((uint)channel * 0x9E3779B9u))));
                return (h >> 8) * (1.0 / 16777216.0);
            }
        }

        /// <summary>One blade of the field: where (m, Unity's x and z), its threshold, its own numbers and whether and how it grows.</summary>
        public struct Blade
        {
            public double X, Z, Threshold, R1, R2, Keep, Widen, Emerge;
            public bool Grows;
        }

        /// <summary>The camera's distance to a point of the ground <paramref name="dx"/>, <paramref name="dz"/> m off on the level, the camera <paramref name="height"/> m above the ground under it.</summary>
        public static double Distance(double dx, double dz, double height) => Math.Sqrt(dx * dx + dz * dz + height * height);

        /// <summary>
        /// A slot's threshold: stratified by its index, (slot + a random share) / slots, so slot s can grow only where the share wanted is over s / slots and a cell's
        /// group need look at its first <see cref="Looked"/> slots alone; uniform over 0..1 all the same, and the cell's count even.
        /// </summary>
        public static double Threshold(int cx, int cz, int slot, int slots) => (slot + Random(cx, cz, slot, 2)) / slots;

        /// <summary>Slot <paramref name="slot"/> (of <paramref name="slots"/>) of cell (cx, cz) seen from the camera at (camX, camZ), <paramref name="camHeight"/> m above the ground: <paramref name="density"/> the density map's (Unity's x, z: 0..1).</summary>
        public static Blade At(int cx, int cz, int slot, int slots, double camX, double camZ, double camHeight, Lod lod, double scale, Func<double, double, double> density, double cell = Cell)
        {
            var b = new Blade
            {
                X = (cx + Random(cx, cz, slot, 0)) * cell,
                Z = (cz + Random(cx, cz, slot, 1)) * cell,
                Threshold = Threshold(cx, cz, slot, slots),
                R1 = Random(cx, cz, slot, 3),
                R2 = Random(cx, cz, slot, 4),
            };
            b.Keep = lod.Keep(Distance(b.X - camX, b.Z - camZ, camHeight));
            double want = Want(density == null ? 1 : density(b.X, b.Z), b.Keep, scale);
            b.Grows = b.Threshold < want;
            b.Emerge = Emerge(b.Threshold, want);
            b.Widen = Widen(b.Keep);
            return b;
        }

        /// <summary>The blades about to grow round a camera on even ground of <paramref name="density"/> everywhere (the budget: the integral of the keep over the disc).</summary>
        public static double Expected(Lod lod, double perSquareMetre, double density, double scale)
        {
            const int steps = 4000;
            double sum = 0, dr = lod.Reach / steps;
            for (int k = 0; k < steps; k++)
            {
                double r = (k + 0.5) * dr;
                sum += 2 * Math.PI * r * dr * lod.Keep(r);
            }
            return sum * perSquareMetre * Math.Max(0, Math.Min(1, density)) * Math.Max(0, Math.Min(1, scale));
        }

        /// <summary>
        /// A place's density from its near map (RGBA floats, size x size, PlaceGround.MapAt's layout: g the sward's share of the blades' height, a the bare share): a
        /// blade where there is sward, fewer where the ground is bare (as a stood place's tufts are thinned: 1 - 0.85 bare), none where the sward is gone.
        /// </summary>
        public static float[] DensityFromNearMap(float[] values, int size)
        {
            var density = new float[size * size];
            for (int k = 0; k < density.Length; k++)
            {
                float sward = values[k * 4 + 1], bare = values[k * 4 + 3];
                density[k] = sward <= 0 ? 0f : (float)Math.Max(0, Math.Min(1, 1 - 0.85 * bare));
            }
            return density;
        }

        /// <summary>
        /// (live6) The short lawn's share (0..1) over the near map's texels (the same layout): one less its bareness (none on a path or a floor), wherever the
        /// map's grass is thin or none (its share, green, stood a few centimetres: the ground read bare to the camera's feet between the tall swards).
        /// </summary>
        public static float[] LawnFromNearMap(float[] values, int size)
        {
            var lawn = new float[size * size];
            for (int k = 0; k < lawn.Length; k++)
            {
                float bare = values[k * 4 + 3];
                lawn[k] = (float)Math.Max(0, Math.Min(1, 1 - 1.5 * bare));
            }
            return lawn;
        }
    }
}
