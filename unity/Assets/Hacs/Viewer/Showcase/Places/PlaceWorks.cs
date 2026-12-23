using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Viewer.Land;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A battle card's works drawn where the sim has them (pure; 12-22): a drawer for each kind (stakes, a palisade, a stone wall, a breach, a stream, mud), each reading the card's
    /// own row (LevelWorks) as the sim compiles it (EnvLie.Compiled), so any card with such a work has it drawn, on whatever place it is fought. A wood's edge and a hedge are trees for
    /// the landscape to stand (<see cref="Woods"/>); a ditch is PlaceTrench's. Unity's frame about the floor's middle (the sim's z turned over).
    /// </summary>
    public static class PlaceWorks
    {
        /// <summary>From this height (m) a `wood` wall is a wood's edge, under it a hedge.</summary>
        public const double WoodHigh = 4;
        /// <summary>
        /// The drawn water's top over the ground (m), as the page's (worksview.js worksSoftGround: 0.02). The sim's standing water is deeper (Nagashino's 0.25 m) over ground that does not
        /// dip for it: drawn at its own top it would stand as a slab between no banks; the men's feet sink under this sheet as the sim sinks them.
        /// </summary>
        public const double WaterTop = 0.022;

        /// <summary>The works laid as meshes: what is low or seen through (never hidden for the view), the water, and what stands taller than a man.</summary>
        public sealed class Laid
        {
            public readonly TownMesh Low = new TownMesh(), Water = new TownMesh(), Tall = new TownMesh();
            public int Vertices => Low.Vertices + Water.Vertices + Tall.Vertices;
        }

        /// <summary>Whether <paramref name="card"/> stands anything <see cref="Lay"/> draws.</summary>
        public static bool Draws(string card)
        {
            Works w = LevelWorks.For(card)?.Works;
            return w != null && (w.Stakes != null || w.Walls != null || w.Soft != null || w.Breach != null);
        }

        /// <summary><paramref name="card"/>'s works on <paramref name="ground"/> (Unity x, z: m), a floor of half sizes; <paramref name="stone"/>: the surface its masonry is built in.</summary>
        public static Laid Lay(string card, double halfX, double halfZ, Func<double, double, double> ground, string stone = "citystone")
        {
            var laid = new Laid();
            Works spec = LevelWorks.For(card)?.Works;
            if (spec == null) return laid;
            GridWorks works = EnvLie.Compiled(spec);
            foreach (GridWorksStake s in works.Stakes) LayStake(laid.Low, s, ground);
            foreach (Wall w in works.Walls)
                if (w.Kind == "palisade") LayPalisade(laid.Low, w, ground);
                else if (w.Kind == "stone" && spec.PlaceDraws != true) LayStoneWall(laid.Tall, w, ground, stone);
            if (spec.Breach != null) LayBreach(laid.Tall, spec.Breach, ground, stone);
            foreach (GridWorksSoft s in works.Soft)
            {
                // (the meadow's variants: a plough is laid even where it is the whole floor (Agincourt's): on the place's own ground its rain was a sheet over the
                // Terrain, cut by the Terrain's own triangles into straight-edged shards)
                bool plough = s.Surface != "water" && Ploughed.Contains(card);
                if (OwnGround(s, halfX, halfZ) && !plough) continue;
                if (s.Surface == "water") LayStream(laid, s, halfX, halfZ, ground);
                else if (plough) LayPlough(laid, s, ground);
                else LayMud(laid, s, ground);
            }
            return laid;
        }

        /// <summary>Whether a soft place is the whole floor: then it is the place's own ground (Agincourt's ploughed clay, its Terrain's soil and puddles), not a patch on it.</summary>
        public static bool OwnGround(GridWorksSoft s, double halfX, double halfZ) => s.X[0] <= -halfX + 0.5 && s.X[1] >= halfX - 0.5 && s.Z[0] <= -halfZ + 0.5 && s.Z[1] >= halfZ - 0.5;

        // ---- timber

        /// <summary>A sharpened stake from under its foot to its point, the last of it cut pale.</summary>
        private static void LayStake(TownMesh m, GridWorksStake s, Func<double, double, double> ground)
        {
            var foot = new P3(s.Foot[0], ground(s.Foot[0], -s.Foot[1]), -s.Foot[1]);
            var tip = new P3(s.Tip[0], foot.Y + s.Tip[1], -s.Tip[2]);
            P3 axis = (tip - foot).Unit, cut = tip - axis * 0.16, start = foot - axis * (0.4 / Math.Max(0.3, axis.Y));
            double r = 0.038 + 0.012 * TownMesh.Hash((int)s.Id, 1, 41);
            m.Pole("stakewood", start, cut, r * 1.1, r, 7, false, 0.75 + 0.25 * TownMesh.Hash((int)s.Id, 2, 41));
            m.Pole("cutwood", cut, tip, r, 0.004, 7);
        }

        private static readonly double[] Rails = { 0.45, 0.85 };

        /// <summary>A stretch of palisade: rough posts cut to points, driven a little out of true, two rails lashed across them; daubed with mud where it is a screen (its cover).</summary>
        private static void LayPalisade(TownMesh m, Wall w, Func<double, double, double> ground)
        {
            int posts = Math.Max(2, (int)Math.Round(w.Length / 1.15) + 1), seed = (int)Math.Floor(w.A[0] * 31 + w.A[1] * 17);
            var way = new P3(w.U[0], 0, -w.U[1]);
            var side = new P3(-way.Z, 0, way.X);
            double yaw = -Math.Atan2(way.Z, way.X) * 180 / Math.PI;
            P3 On(double t) { double x = w.A[0] + w.U[0] * t, z = -(w.A[1] + w.U[1] * t); return new P3(x, ground(x, z), z); }
            for (int k = 0; k < posts; k++)
            {
                double r = 0.062 + 0.02 * TownMesh.Hash(k, seed, 1);
                P3 foot = On(w.Length * k / (posts - 1)), lean = way * (0.05 * (TownMesh.Hash(k, seed, 2) - 0.5)) + side * (0.07 * (TownMesh.Hash(k, seed, 3) - 0.5));
                P3 up = P3.Up * w.Height + lean, cut = foot + up * (1 - 0.17 / w.Height);
                m.Pole("log", foot - P3.Up * 0.35, cut, r * 1.12, r, 7, false, 0.8 + 0.2 * TownMesh.Hash(k, seed, 4));
                m.Pole("cutwood", cut, foot + up, r, 0.008, 7);
                foreach (double share in Rails)
                {
                    // (each rail from post to post on one face of them, its ends run past the next's, straw rope round both)
                    if (k + 1 < posts)
                    {
                        P3 at = foot + up * share + side * (r + 0.035);
                        P3 next = On(w.Length * (k + 1) / (posts - 1)) + P3.Up * (w.Height * share + 0.05 * (TownMesh.Hash(k, seed, 5) - 0.5)) + side * (r + 0.035);
                        m.Pole("log", at - way * 0.12, next + way * 0.12, 0.045, 0.036, 6, true, 0.9);
                    }
                    m.Box("hessian", new TownFrame(foot + up * share + side * 0.03, yaw), -0.045, 0.045, -0.07, 0.07, -r - 0.07, r + 0.07, 0.8, true);
                }
            }
            if (w.Cover == null) return;
            var face = new TownFrame(P3.Lerp(On(0), On(w.Length), 0.5), yaw);
            m.Box("mud", face, -w.Length / 2, w.Length / 2, -0.2, w.Height, -w.Cover.Thick / 2, w.Cover.Thick / 2, 0.6);
        }

        // ---- stone

        /// <summary>A curtain wall along its line, 0.7 m through, crenellated on both edges of its top.</summary>
        private static void LayStoneWall(TownMesh m, Wall w, Func<double, double, double> ground, string stone)
        {
            double x = (w.A[0] + w.B[0]) / 2, z = -(w.A[1] + w.B[1]) / 2, half = w.Length / 2;
            var f = new TownFrame(new P3(x, ground(x, z), z), Math.Atan2(w.U[1], w.U[0]) * 180 / Math.PI);
            m.Box(stone, f, -half, half, -0.6, w.Height, -0.35, 0.35, 0.6);
            int count = Math.Max(1, (int)Math.Floor(w.Length / 1.15));
            for (int k = 0; k < count; k++)
                foreach (int s in new[] { -1, 1 })
                {
                    double at = -half + w.Length * (k + 0.5) / count;
                    m.Box(stone, f, at - 0.3, at + 0.3, w.Height, w.Height + 0.65, s * 0.245 - 0.105, s * 0.245 + 0.105);
                }
        }

        /// <summary>How far (m) past the sim's own stubs their drawn ends run, over the floor's margin, to the curtain the place stands (CoastPlace.Open).</summary>
        public const double ToCurtain = 1;

        /// <summary>
        /// A breach's two broken ends (worksview.js worksBreach): the curtain as thick as it is, back from its face at x, on its battered foot, its end thrown down in ragged steps to the
        /// gap, the blocks of it heaped against the end, spilt into the gap and out over the ditch, low enough to step over.
        /// </summary>
        private static void LayBreach(TownMesh m, Breach b, Func<double, double, double> ground, string stone)
        {
            var random = new Random((int)Math.Round(b.Gap * 1000 + b.Height * 37));
            double R() => random.NextDouble();
            double end = b.Gap / 2, back = b.X - b.Thick;
            foreach (int s in new[] { -1, 1 })
            {
                Piece(s, end + 1.9, b.Out + ToCurtain, b.Height);
                Piece(s, end + 0.9, end + 1.9, b.Height * 0.66);
                Piece(s, end, end + 0.9, b.Height * 0.34);
                // the courses torn up along the broken tops
                for (int k = 0; k < 12; k++)
                {
                    double z = end + 0.2 + R() * 2.6, top = z > end + 1.9 ? b.Height : z > end + 0.9 ? b.Height * 0.66 : b.Height * 0.34;
                    Block(b.X - 0.2 - R() * (b.Thick - 0.4), top, s * z, 0.3 + R() * 0.35);
                }
                // the heap: high at the stub's foot, down into the gap and out over the ditch
                for (int k = 0; k < 80; k++)
                {
                    double into = Math.Pow(R(), 1.6) * 1.6, across = back + R() * (b.Thick + 2.6);
                    double slope = Math.Max(0, 1 - into / 1.7) * Math.Max(0.15, 1 - Math.Max(0, across - b.X) / 2.8);
                    Block(across, slope * b.Height * 0.2 * R(), s * (end - into + 0.3), 0.14 + R() * 0.36 * slope);
                }
            }

            // (a length of curtain: its face battered out at the foot, its walk, its back and its two ends)
            void Piece(int s, double from, double to, double high)
            {
                double z0 = Math.Min(s * from, s * to), z1 = Math.Max(s * from, s * to), talus = Math.Min(1.3, high * 0.8);
                double low = Math.Min(Math.Min(ground(b.X, z0), ground(b.X, z1)), Math.Min(ground(back, z0), ground(back, z1)));
                P3 P(double x, double y, double z) => new P3(x, low + y, z);
                var east = new P3(1, 0, 0);
                m.Quad(stone, P(b.X + 0.45, -0.6, z0), P(b.X + 0.45, -0.6, z1), P(b.X, talus, z1), P(b.X, talus, z0), new P3(1, 0.3, 0), 0.55, 0.85, z0);
                m.Quad(stone, P(b.X, talus, z0), P(b.X, talus, z1), P(b.X, high, z1), P(b.X, high, z0), east, 0.85, 1, z0, talus);
                m.Quad(stone, P(back, -0.6, z0), P(back, -0.6, z1), P(back, high, z1), P(back, high, z0), -east, 0.55, 1, z0);
                m.Quad(stone, P(back, high, z0), P(b.X, high, z0), P(b.X, high, z1), P(back, high, z1), P3.Up, 0.95, 0.95);
                foreach (int e in new[] { -1, 1 })
                {
                    double z = e < 0 ? z0 : z1;
                    var out_ = new P3(0, 0, e);
                    m.Quad(stone, P(back, -0.6, z), P(b.X, -0.6, z), P(b.X, high, z), P(back, high, z), out_, 0.55, 0.9);
                    m.Tri(stone, P(b.X, -0.6, z), P(b.X + 0.45, -0.6, z), P(b.X, talus, z), out_, 0.7);
                }
            }
            void Block(double x, double over, double z, double size) =>
                m.Lump(stone, new P3(x, ground(x, z) + over + size * 0.3, z), new P3(size * 0.75, size * 0.42, size * 0.6), R() * 360, 0.12, 4, random.Next(9999), 0.8, 7, 3);
        }

        // ---- soft ground

        /// <summary>How far (m) a stream is drawn on past the floor's edge.</summary>
        public static double StreamOn = 16;
        // (across a stream: how far out as a share of its half width, the height over the ground (m), the shade: dark and wet in it, drier on the bank)
        private static readonly double[][] Across =
        {
            new[] { -1.42, -0.03, 0.95 }, new[] { -1.24, 0.03, 0.9 }, new[] { -1.06, 0.034, 0.7 }, new[] { -0.92, 0.01, 0.5 }, new[] { 0, 0.008, 0.4 },
            new[] { 0.92, 0.01, 0.5 }, new[] { 1.06, 0.034, 0.7 }, new[] { 1.24, 0.03, 0.9 }, new[] { 1.42, -0.03, 0.95 },
        };
        private static readonly double[] Sheet = { -0.98, 0, 0.98 };

        /// <summary>
        /// A stream: a wet silt bed and a low worn bank under a sheet of dark water. As wide as the sim's on the floor; where it runs off the floor's edge it goes on
        /// <see cref="StreamOn"/> m, winding and narrowing.
        /// </summary>
        private static void LayStream(Laid laid, GridWorksSoft s, double halfX, double halfZ, Func<double, double, double> ground)
        {
            // (it runs the way it is longer: v along it, u across)
            bool alongZ = s.Z[1] - s.Z[0] >= s.X[1] - s.X[0];
            double[] run = alongZ ? s.Z : s.X, wide = alongZ ? s.X : s.Z;
            double edge = alongZ ? halfZ : halfX, middle = (wide[0] + wide[1]) / 2, half = (wide[1] - wide[0]) / 2;
            double from = run[0] <= -edge ? run[0] - StreamOn : run[0], to = run[1] >= edge ? run[1] + StreamOn : run[1];
            int rows = Math.Max(2, (int)Math.Ceiling((to - from) / 0.5));
            TownMesh.Part bed = laid.Low.Of("mire"), water = laid.Water.Of("stream");
            int first = bed.Positions.Count, sheet = water.Positions.Count;
            for (int j = 0; j <= rows; j++)
            {
                double v = from + (to - from) * j / rows, past = Math.Max(0, Math.Max(run[0] - v, v - run[1])), far = past / StreamOn;
                double at = middle + 2.7 * far * Math.Sin(past * 0.21), narrow = half * (1 - 0.55 * far);
                // (its edges eaten in and out a hand)
                double left = narrow * (1 + 0.04 * Math.Sin(v * 1.9) + 0.03 * Math.Sin(v * 4.3)), right = narrow * (1 + 0.04 * Math.Sin(v * 2.3 + 1) + 0.03 * Math.Sin(v * 3.7));
                P3 On(double u, double high)
                {
                    double w = at + (u < 0 ? u * left : u * right), x = alongZ ? w : v, z = -(alongZ ? v : w);
                    return new P3(x, ground(x, z) + high, z);
                }
                foreach (double[] c in Across) bed.Add(On(c[0], c[1]), P3.Up, c[0] * half, v, c[2]);
                foreach (double u in Sheet) water.Add(On(u, WaterTop), P3.Up, u * half, v, 1);
                if (j == 0) continue;
                Strip(bed, first + (j - 1) * Across.Length, Across.Length);
                Strip(water, sheet + (j - 1) * Sheet.Length, Sheet.Length);
                // (pebbles along the brim, too small to turn a foot)
                for (int k = 0; k < 2; k++)
                {
                    double u = (TownMesh.Hash(j, k, 44) < 0.5 ? -1 : 1) * (0.96 + 0.14 * TownMesh.Hash(j, k, 45)), size = 0.04 + 0.07 * TownMesh.Hash(j, k, 46);
                    laid.Low.Lump("boulder", On(u, 0.02), new P3(size, size * 0.6, size * 0.8), 360 * TownMesh.Hash(j, k, 47), 0.1, 2, j * 3 + k, 0.5, 6, 3);
                }
            }
        }

        // (the faces between a row of corners begun at `a` and the next, `count` corners each)
        private static void Strip(TownMesh.Part part, int a, int count)
        {
            for (int i = a; i + 1 < a + count; i++)
            {
                part.Face(i, i + 1, i + 1 + count, P3.Up);
                part.Face(i, i + 1 + count, i + count, P3.Up);
            }
        }

        /// <summary>The height (m, over the ground) of the water lying in mud's hollows: the clay's own middle height.</summary>
        public static double MudWater = 0.03;

        /// <summary>
        /// A patch of mud (a flooded paddy's, a churned hollow's): wet clay a few centimetres rough, worn in and out at its edge, the water that stands on it lying in its hollows.
        /// The men sink into it as the sim sinks them, so it lies at the ground's level and not below.
        /// </summary>
        private static void LayMud(Laid laid, GridWorksSoft s, Func<double, double, double> ground)
        {
            const double cell = 0.35, over = 0.9;
            double x0 = s.X[0] - over, x1 = s.X[1] + over, z0 = -s.Z[1] - over, z1 = -s.Z[0] + over;
            int nx = (int)Math.Ceiling((x1 - x0) / cell), nz = (int)Math.Ceiling((z1 - z0) / cell);
            double Rough(double x, double z) => 0.5 * PlaceRelief.Noise(x / 0.8, z / 0.8, 61) + 0.3 * PlaceRelief.Noise(x / 0.3, z / 0.3, 62) + 0.35 * Math.Sin(z * 5.2 + 1.2 * PlaceRelief.Noise(x / 3, z / 3, 63));
            double High(double x, double z)
            {
                double inside = Math.Min(Math.Min(x - s.X[0], s.X[1] - x), Math.Min(z + s.Z[1], -s.Z[0] - z)) + 0.35 * PlaceRelief.Noise(x / 1.6, z / 1.6, 64);
                return -0.05 + (0.08 + 0.022 * Rough(x, z)) * PlaceLandscape.Smooth((inside + 0.5) / 0.8);
            }
            double H(double x, double z) => ground(x, z) + High(x, z);
            TownMesh.Part mud = laid.Low.Of("mire");
            int first = mud.Positions.Count;
            for (int j = 0; j <= nz; j++)
            {
                for (int i = 0; i <= nx; i++)
                {
                    double x = x0 + (x1 - x0) * i / nx, z = z0 + (z1 - z0) * j / nz, e = 0.12;
                    var n = new P3(-(H(x + e, z) - H(x - e, z)) / (2 * e), 1, -(H(x, z + e) - H(x, z - e)) / (2 * e));
                    mud.Add(new P3(x, H(x, z), z), n.Unit, x, z, 0.62 + 6 * High(x, z));
                }
                if (j > 0) Strip(mud, first + (j - 1) * (nx + 1), nx + 1);
            }
            if (s.Water <= 0) return;
            LayPuddles(laid, s, ground);
        }

        /// <summary>(the meadow's variants) Where (Unity x, z) a card's own mud lies, which stands its own rain (null: a card with none): the land's puddles keep off it.</summary>
        public static Func<double, double, bool> MudOf(string card, double halfX, double halfZ)
        {
            Works spec = LevelWorks.For(card)?.Works;
            if (spec?.Soft == null) return null;
            var mud = new List<GridWorksSoft>();
            foreach (GridWorksSoft s in EnvLie.Compiled(spec).Soft) if (s.Surface != "water" && (Ploughed.Contains(card) || !OwnGround(s, halfX, halfZ))) mud.Add(s);
            if (mud.Count == 0) return null;
            return (x, z) => { foreach (GridWorksSoft s in mud) if (x > s.X[0] - 1 && x < s.X[1] + 1 && -z > s.Z[0] - 1 && -z < s.Z[1] + 1) return true; return false; };
        }

        /// <summary>(the meadow's variants) The cards whose mud is a fresh plough soaked by a night's rain (Agincourt: sown wheat land, 25 October 1415), not a paddy's churned clay.</summary>
        public static readonly HashSet<string> Ploughed = new HashSet<string> { "agincourt" };

        /// <summary>
        /// (the meadow's variants) A plough's grid (m along the furrows and across them), the width of a land between two water furrows (m: the plough scan's tile, so each
        /// furrow lies in the same one of its seven), a water furrow's half width and depth (m), the lands' crown, the swing of the ground's level along the field (which
        /// leaves the furrows' water in lengths, not unbroken lines) and the depth of the hoof holes where it is churned. The grid keeps a card's works under the
        /// forty thousand corners its test allows (Agincourt's 100 m by 23 m: thirty thousand).
        /// </summary>
        /// <para><see cref="PloughLift"/>: the whole of it over the ground (m), so that the Terrain under it, drawn in coarser triangles than its heights are read at, never shows through.</para>
        public static double PloughLift = 0.04;
        public static double PloughAlong = 0.42, PloughAcross = 0.2, PloughLand = 3.0, PloughFurrowHalf = 0.32, PloughFurrowDeep = 0.045, PloughCrown = 0.015, PloughSwing = 0.035, PloughHoles = 0.022;

        /// <summary>
        /// (the meadow's variants) Fresh plough after rain: heavy clay in lands along the soft ground's long side, a water furrow between each pair, the level swinging a few
        /// centimetres along the field so the rain stands in lengths of the furrows and in the low lands; churned in blotches to hoof holes that hold their own small pools.
        /// Darker where it is low and wet. At the ground's level, as <see cref="LayMud"/>: the men sink into it as the sim sinks them.
        /// </summary>
        private static void LayPlough(Laid laid, GridWorksSoft s, Func<double, double, double> ground)
        {
            const double over = 0.9;
            double x0 = s.X[0] - over, x1 = s.X[1] + over, z0 = -s.Z[1] - over, z1 = -s.Z[0] + over;
            // (the furrows run along the longer side: u the way along, v across)
            bool alongX = s.X[1] - s.X[0] >= s.Z[1] - s.Z[0];
            int nx = (int)Math.Ceiling((x1 - x0) / (alongX ? PloughAlong : PloughAcross)), nz = (int)Math.Ceiling((z1 - z0) / (alongX ? PloughAcross : PloughAlong));
            double Churn(double x, double z) => PlaceLandscape.Smooth((PlaceRelief.Noise(x / 7, z / 7, 75) + 0.12) / 0.45);
            double Over(double x, double z, out double churn)
            {
                double u = alongX ? x : z, v = alongX ? z : x;
                double across = v + 0.12 * PlaceRelief.Noise(u / 9, v / 5, 71), t = across / PloughLand;
                t -= Math.Floor(t);
                double furrow = 1 - PlaceLandscape.Smooth(Math.Min(t, 1 - t) * PloughLand / PloughFurrowHalf);
                churn = Churn(x, z);
                return MudWater + PloughCrown - PloughFurrowDeep * furrow * (1 - 0.6 * churn) + PloughSwing * PlaceRelief.Noise(u / 9, v / 14, 72)
                    // (the holes and the clods longer along the furrows than across, as the grid is: finer than it they would only be noise on its corners)
                    + churn * (PloughHoles * PlaceRelief.Noise(u / 0.9, v / 0.5, 73) + 0.6 * PloughHoles * PlaceRelief.Noise(u / 0.55, v / 0.28, 74)) + 0.006 * PlaceRelief.Noise(u / 0.7, v / 0.3, 76);
            }
            double High(double x, double z, out double churn)
            {
                double inside = Math.Min(Math.Min(x - s.X[0], s.X[1] - x), Math.Min(z + s.Z[1], -s.Z[0] - z)) + 0.35 * PlaceRelief.Noise(x / 1.6, z / 1.6, 64);
                return -0.05 + (0.05 + Over(x, z, out churn)) * PlaceLandscape.Smooth((inside + 0.5) / 0.8);
            }
            double H(double x, double z) => ground(x, z) + High(x, z, out _);
            TownMesh.Part mud = laid.Low.Of("plough");
            double lift = PloughLift;
            int first = mud.Positions.Count;
            for (int j = 0; j <= nz; j++)
            {
                for (int i = 0; i <= nx; i++)
                {
                    double x = x0 + (x1 - x0) * i / nx, z = z0 + (z1 - z0) * j / nz, e = 0.06;
                    var n = new P3(-(H(x + e, z) - H(x - e, z)) / (2 * e), 1, -(H(x, z + e) - H(x, z - e)) / (2 * e));
                    double high = High(x, z, out double churn);
                    // (the scan's furrows along the map's u: the way along)
                    // (the lift eased in over the rim, which stays under the ground)
                    mud.Add(new P3(x, ground(x, z) + high + lift * PlaceLandscape.Smooth((high + 0.05) / 0.05), z), n.Unit, alongX ? x : z, alongX ? z : x, Math.Max(0.35, 0.72 + 5 * (high - MudWater) - 0.12 * churn));
                }
                if (j > 0) Strip(mud, first + (j - 1) * (nx + 1), nx + 1);
            }
            if (s.Water > 0) LayPuddles(laid, s, ground, lift);
        }

        // (the rain standing on a patch of mud: one sheet at the clay's middle height, which the clay's own relief cuts into pools)
        private static void LayPuddles(Laid laid, GridWorksSoft s, Func<double, double, double> ground, double lift = 0)
        {
            // (a corner a metre, so the sheet lies with the ground; half the clay stands out of it)
            // (the meadow's variants: the sheet kept inside the patch's worn edge, where the clay dips under the ground: past it the sheet lay over the grass, a straight shore)
            TownMesh.Part water = laid.Water.Of("puddle");
            const double inset = 0.6;
            double ax = s.X[0] + inset, bx = s.X[1] - inset, az = s.Z[0] + inset, bz = s.Z[1] - inset;
            if (bx <= ax || bz <= az) return;
            int sheet = water.Positions.Count, wx = Math.Max(1, (int)Math.Ceiling(bx - ax)), wz = Math.Max(1, (int)Math.Ceiling(bz - az));
            for (int j = 0; j <= wz; j++)
            {
                for (int i = 0; i <= wx; i++)
                {
                    double x = ax + (bx - ax) * i / wx, z = -bz + (bz - az) * j / wz;
                    water.Add(new P3(x, ground(x, z) + MudWater + lift, z), P3.Up, x, z, 1);
                }
                if (j > 0) Strip(water, sheet + (j - 1) * (wx + 1), wx + 1);
            }
        }

        // ---- woods and hedges

        /// <summary>
        /// The trees of a card's `wood` walls, for the landscape to stand in its own kinds: a wood's edge as the meadow's, oaks from saplings to old trees in three ragged rows behind the
        /// line, away from the field, over bushes on the line itself; or, for a wall no taller than a hedge, bushes along the line as high as it is.
        /// </summary>
        public static List<PlaceScatter.Thing> Woods(string card)
        {
            var things = new List<PlaceScatter.Thing>();
            Works spec = LevelWorks.For(card)?.Works;
            if (spec?.Walls == null) return things;
            var random = new Random(4127);
            double R(double a, double b) => a + random.NextDouble() * (b - a);
            foreach (Wall w in EnvLie.Compiled(spec).Walls)
            {
                if (w.Kind != "wood") continue;
                // (outward: the side of the line away from the middle of the field)
                double mx = (w.A[0] + w.B[0]) / 2, mz = (w.A[1] + w.B[1]) / 2, ox = -w.U[1], oz = w.U[0];
                if (ox * -mx + oz * -mz > 0) { ox = -ox; oz = -oz; }
                void Put(PlaceScatter.Kind kind, double t, double back, double high) => things.Add(new PlaceScatter.Thing
                    { Kind = kind, X = w.A[0] + w.U[0] * t + ox * back, Z = -(w.A[1] + w.U[1] * t + oz * back), Height = high, Turn = R(0, 360) });
                if (w.Height < WoodHigh)
                {
                    for (double t = R(0, 0.4); t < w.Length; t += R(0.55, 0.85)) Put(PlaceScatter.Kind.Shrub, t, R(-0.25, 0.25), w.Height * R(0.75, 1.1));
                    continue;
                }
                for (int row = 0; row < 3; row++)
                    for (double t = R(0, 3); t < w.Length; t += R(2.7, 4.3)) Put(PlaceScatter.Kind.Broad, t, 1.1 + row * 2.6 + R(0, 1.1), row == 0 ? R(5, 11) : R(9, 20));
                for (double t = R(0, 1); t < w.Length; t += R(0.9, 1.6)) Put(PlaceScatter.Kind.Shrub, t, R(0.5, 1.3), R(1, 2.4));
            }
            return things;
        }

        /// <summary>How far from the floor's middle line (m, |z|) a card's woods come at their nearest; infinity for a card without any.</summary>
        public static double WoodAt(string card)
        {
            double at = double.PositiveInfinity;
            List<WorksWall> walls = LevelWorks.For(card)?.Works?.Walls;
            if (walls != null) foreach (WorksWall w in walls) if (w.Kind == "wood" && w.Height >= WoodHigh) foreach (double[] p in w.Points) at = Math.Min(at, Math.Abs(p[1]));
            return at;
        }

        /// <summary>
        /// The level way (unit) from a fight's middle at <paramref name="z"/> out to a lens <paramref name="distance"/> m off, turned from (<paramref name="x"/>, <paramref name="wayZ"/>) as far
        /// down the field (toward x's side) as keeps the lens a metre inside woods <paramref name="wood"/> m off the middle line: the field seen between them, not a wood's back.
        /// </summary>
        public static (double X, double Z) BetweenWoods(double x, double wayZ, double z, double distance, double wood)
        {
            double most = Math.Max(0, wood - 1), to = Math.Max(-most, Math.Min(most, z + wayZ * distance)), share = Math.Max(-0.95, Math.Min(0.95, (to - z) / distance));
            return ((x < 0 ? -1 : 1) * Math.Sqrt(1 - share * share), share);
        }

        // ---- a floor's edge

        /// <summary>
        /// Let the Terrain down below what lies past a floor's edge (a platform's track bed), from the last sample a metre inside the edge, under the place's own drawn floor. The picture's
        /// ground alone. Returns how many samples.
        /// </summary>
        public static int LowerPast(Drop drop, double[] heights, PlaceRelief.Grid grid)
        {
            int let = 0;
            for (int j = 0; drop != null && j < grid.Samples; j++)
                if (-grid.X(j) > drop.At - grid.Step)
                    for (int i = 0; i < grid.Samples; i++) { heights[j * grid.Samples + i] += drop.Floor - 1.5; let++; }
            return let;
        }
    }
}
