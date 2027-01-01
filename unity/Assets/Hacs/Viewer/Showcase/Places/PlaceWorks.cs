using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Viewer.Land;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A battle card's works drawn where the sim has them (pure; 12-22): a drawer for each kind (stakes, a palisade, a stone wall, low rammed earth, a breach, a stream, mud), each reading the card's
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
                else if (w.Kind == "earth") LayEarth(laid.Low, w, ground);
                else if (w.Kind == "stone" && spec.PlaceDraws != true) LayStoneWall(laid.Tall, w, ground, stone);
            if (spec.Breach != null) LayBreach(laid.Tall, spec.Breach, ground, stone);
            foreach (GridWorksSoft s in works.Soft)
            {
                // (the meadow's variants: a plough is laid even where it is the whole floor (Agincourt's): on the place's own ground its rain was a sheet over the
                // Terrain, cut by the Terrain's own triangles into straight-edged shards)
                bool plough = s.Surface != "water" && Ploughed.Contains(card);
                if (OwnGround(s, halfX, halfZ) && !plough) continue;
                if (s.Surface == "water") LayStream(laid, s, halfX, halfZ, ground);
                else if (plough) LayPlough(laid, s, ground, card);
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

        // ---- rammed earth

        /// <summary>A layer of earth rammed at once (m), and how many of them a pair of form boards stands high.</summary>
        private const double Course = 0.1;
        private const int Lift = 3;

        /// <summary>
        /// A low length of rammed earth (kind "earth": Qi Jiguang's breastwork), inside what the sim stops men and shot on: straight faces on a slight batter, square ends with their corners
        /// broken, a flat top at each length's own height, the far end slumped; thin uneven layers with gravel and straw in them, the joints of the form boards, a crack or two, damp at the foot
        /// and dusty above, a little spoil round it; behind it the carrying baskets and poles it was made with.
        /// </summary>
        private static void LayEarth(TownMesh m, Wall w, Func<double, double, double> ground)
        {
            int seed = (int)Math.Floor(w.A[0] * 31 + w.A[1] * 17);
            double half = w.Length / 2, thick = EnvLie.HalfThick(w), x = (w.A[0] + w.B[0]) / 2, z = -(w.A[1] + w.B[1]) / 2;
            var f = new TownFrame(new P3(x, ground(x, z), z), Math.Atan2(w.U[1], w.U[0]) * 180 / Math.PI);
            double Smooth(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
            double Noise(double u, double v, int of)
            {
                int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
                double a = Smooth(u - i), b = Smooth(v - j);
                double Row(int row) => TownMesh.Hash(i, row, seed + of) * (1 - a) + TownMesh.Hash(i + 1, row, seed + of) * a;
                return Row(j) * (1 - b) + Row(j + 1) * b;
            }
            double high = w.Height - 0.02 - 0.12 * TownMesh.Hash(3, seed, 70), end = half + 0.75 * thick;
            double Top(double at) => high - 0.34 * Math.Pow(Smooth((-at - end + 0.6) / 0.6), 1.5) - 0.03 * Noise(at * 3, 0, 1) - 0.05 * Smooth((Noise(at * 6, 5, 2) - 0.68) * 6);

            // (what stands upright on both faces: the cracks, from the top down to a height, and the joints of the boards, in one lift each)
            var lines = new List<(double At, int Side, double From, double To, bool Crack)>();
            for (int k = 0; k < 2; k++) lines.Add((half * (k == 0 ? -0.45 : 0.6) + 0.3 * (TownMesh.Hash(k, seed, 71) - 0.5), k == 0 ? 1 : -1, high * (0.25 + 0.35 * TownMesh.Hash(k, seed, 72)), 9, true));
            foreach (int s in new[] { -1, 1 })
                for (int lift = 0; lift * Lift * Course < high; lift++) lines.Add((half * (0.9 * TownMesh.Hash(lift, seed + s, 73) - 0.45), s, lift * Lift * Course, (lift + 1) * Lift * Course, false));

            // round its foot once: where each column is (its place along the line, its share of the thickness along and out), the way it faces, and the line it is of
            var round = new List<(double At, double Along, double Out, P3 Way, int Line)>();
            foreach (int s in new[] { 1, -1 })
            {
                var along = new List<(double At, int Line)>();
                int sides = (int)Math.Ceiling(w.Length / 0.2);
                for (int k = 0; k <= sides; k++) along.Add((half * (1 - 2.0 * k / sides), -1));
                for (int l = 0; l < lines.Count; l++) if (lines[l].Side == s) foreach (int by in new[] { -1, 0, 1 }) along.Add((lines[l].At + 0.014 * by, by == 0 ? l : -1));
                along.Sort((p, q) => q.At.CompareTo(p.At));
                if (s < 0) along.Reverse();
                foreach ((double at, int line) in along) round.Add((at, 0, s, new P3(0, 0, s), line));
                // (the end the side runs to: its corner broken, then its flat)
                double e = -s;
                round.Add((e * half, e * 0.5, s, new P3(0, 0, s), -1));
                round.Add((e * half, e * 0.70, s * 0.70, new P3(e, 0, s).Unit, -1));
                foreach (double across in new[] { 0.35, 0.0, -0.35 }) round.Add((e * half, e * 0.75, s * across, new P3(e, 0, 0), -1));
                round.Add((e * half, e * 0.70, -s * 0.70, new P3(e, 0, -s).Unit, -1));
                round.Add((e * half, e * 0.5, -s, new P3(0, 0, -s), -1));
            }
            int n = round.Count, before = -1;
            TownMesh.Part part = m.Of("rammedearth");
            void Ring(Func<int, (P3 At, P3 Normal, double Shade)> corner, double v, bool join)
            {
                int first = part.Positions.Count;
                double run = 0;
                for (int k = 0; k <= n; k++)
                {
                    (P3 p, P3 normal, double shade) = corner(k % n);
                    if (k > 0) { P3 step = p - part.Positions[part.Positions.Count - 1]; run += Math.Sqrt(step.X * step.X + step.Z * step.Z); }
                    part.Add(p, normal.Unit, run, v, Math.Max(0, Math.Min(1, shade)));
                }
                if (join)
                    for (int k = 0; k < n; k++)
                    {
                        P3 facing = part.Normals[before + k] + part.Normals[first + k];
                        part.Face(before + k, before + k + 1, first + k + 1, facing);
                        part.Face(before + k, first + k + 1, first + k, facing);
                    }
                before = first;
            }
            double Reach(int k, double y, double inset) => Math.Max(0, thick - 0.055 * Math.Max(0, y) / high - inset);
            void Face(double y, double seam, double tone, bool join = true) => Ring(k =>
            {
                (double at, double along, double out_, P3 way, int line) = round[k];
                double place = at + along * thick, u = k * 0.11, top = Top(place), up = Math.Min(y, top);
                // (each layer's seam comes and goes along it)
                double here = seam * Smooth((Noise(u * 2.2, y * 31, 3) - 0.3) * 2.5);
                bool on = line >= 0 && up >= lines[line].From && up <= lines[line].To, crack = on && lines[line].Crack;
                double inset = 0.008 * here + 0.03 * Noise(u * 4, y * 6, 4) + 0.03 * Smooth(1 - (top - up) / 0.07) * Smooth((Noise(place * 5, 2, 5) - 0.45) * 4) + (crack ? 0.03 : on ? 0.004 : 0);
                double r = Reach(k, up, inset), damp = 0.62 + 0.38 * Smooth((up + 0.22 * Noise(u * 1.5, 1, 6) - 0.08) / 0.42);
                double shade = 0.86 * damp * tone * (1 - 0.3 * here) * (0.66 + 0.34 * Noise(u * 3, y * 5, 7)) * (crack ? 0.5 : on ? 0.93 : 1) + 0.12 * Smooth(1 - (top - up) / 0.12);
                P3 p = f.P(at + along * r, up, out_ * r);
                return (y <= 0 ? new P3(p.X, ground(p.X, p.Z) + y, p.Z) : p, f.Way(way.X, 0.06, way.Z), shade);
            }, y, join);
            Face(-0.06, 0, 0.9, false);
            for (double low = 0; low < high;)
            {
                int c = (int)Math.Round(low / Course);
                double tall = Course * (0.82 + 0.38 * TownMesh.Hash(c, seed, 74)), tone = 0.86 + 0.14 * TownMesh.Hash(c, seed, 75);
                if (high - low - tall < 0.05) tall = high - low;
                if (low > 0) Face(low, c % Lift == 0 ? 0.8 : 0.45, tone);
                Face(low + tall * 0.22, 0, tone);
                Face(low + tall * 0.85, 0, tone);
                low += tall;
            }
            Face(high, 0, 1);
            // the top: its own edge, a middle, and the line down it
            void Flat(double share, bool join) => Ring(k =>
            {
                (double at, double along, double out_, P3 _, int line) = round[k];
                double r = Reach(k, high, 0.012) * share, place = at + along * r;
                double y = Top(at + along * thick * (share < 1 ? share : 1)) - (line >= 0 && lines[line].Crack && share > 0 ? 0.015 : 0) + (share < 1 ? 0.012 * Noise(place * 7, share * 5, 8) : 0);
                return (f.P(place, y, out_ * r), f.Way(-0.25 * Smooth((-place - end + 0.6) / 0.6), 1, 0), 0.9 + 0.1 * Noise(place * 6, out_ * 3, 9));
            }, share * thick, join);
            Flat(1, false);
            Flat(0.55, true);
            Flat(0, true);
            // gravel in its faces, and ends of straw
            for (int k = 0; k < (int)(w.Length * 32); k++)
            {
                double s = k % 2 == 0 ? 1 : -1, at = half * (2 * TownMesh.Hash(k, seed, 81) - 1), y = 0.05 + (Top(at) - 0.09) * TownMesh.Hash(k, seed, 82);
                P3 on = f.P(at, y, s * (Reach(0, y, 0) + 0.0005)), way = f.Way(0, 0.06, s).Unit, side = f.Way(1, 0, 0);
                if (k % 3 > 0) m.Disc("rammedearth", on, way, 0.006 + 0.014 * Math.Pow(TownMesh.Hash(k, seed, 83), 2), 6, 0.25 + 0.75 * TownMesh.Hash(k, seed, 84));
                else
                {
                    double lean = 2.4 * (TownMesh.Hash(k, seed, 85) - 0.5), size = 0.025 + 0.035 * TownMesh.Hash(k, seed, 86);
                    P3 run = side * Math.Cos(lean) + P3.Up * Math.Sin(lean), across = P3.Cross(run, way).Unit;
                    m.Tri("hessian", on - run * size, on + run * size, on + run * size * 0.4 + across * 0.006, way, 1);
                }
            }
            // the spoil along its foot: flat crumbs a man treads down
            for (int k = 0; k < 16; k++)
            {
                double s = TownMesh.Hash(k, seed, 73) < 0.5 ? -1 : 1, at = (half + thick) * (2 * TownMesh.Hash(k, seed, 74) - 1), size = 0.05 + 0.11 * TownMesh.Hash(k, seed, 75);
                double side = Math.Abs(at) > half ? Math.Sqrt(Math.Max(0, thick * thick - (Math.Abs(at) - half) * (Math.Abs(at) - half))) : thick;
                P3 p = f.P(at, 0, s * (side + 0.12 * TownMesh.Hash(k, seed, 76)));
                m.Lump("rammedearth", new P3(p.X, ground(p.X, p.Z), p.Z), new P3(size, size * 0.4, size * 0.8), 360 * TownMesh.Hash(k, seed, 77), 0.15, 2, seed + k, 0.7, 7, 3);
            }
            // (canal town round 5, the reader: from the square they read as carved wooden blocks. What says earth is the earth that fell from it: loose heaps banked along the
            // foot of both faces, under knee height, so nothing above them is outside what the sim stops men on. NOT YET SEEN)
            for (int k = 0; k < (int)(w.Length * 1.4); k++)
            {
                double s = k % 2 == 0 ? 1 : -1, at = half * (2 * TownMesh.Hash(k, seed, 91) - 1), size = 0.3 + 0.2 * TownMesh.Hash(k, seed, 92);
                P3 p = f.P(at, 0, s * (thick + 0.04 + 0.08 * TownMesh.Hash(k, seed, 93)));
                m.Lump("rammedearth", new P3(p.X, ground(p.X, p.Z) - 0.02, p.Z), new P3(size, 0.09 + 0.08 * TownMesh.Hash(k, seed, 94), size * 0.55), f.Way(1, 0, 0).X == 0 ? 90 : Math.Atan2(-f.Way(1, 0, 0).Z, f.Way(1, 0, 0).X) * 180 / Math.PI, 0.18, 2, seed + 40 + k, 0.62, 6, 2);
            }
            // behind it (the squads' side, the greater x): a carrying basket or two of earth at its end, the poles they were slung on, and a rammer
            double back = f.Way(0, 0, 1).X > 0 ? 1 : -1;
            int baskets = 1 + (TownMesh.Hash(1, seed, 78) < 0.6 ? 1 : 0);
            for (int k = 0; k < baskets; k++)
            {
                P3 p = f.P(-half + 0.1 + 0.42 * k, 0, back * (thick + 0.17));
                p = new P3(p.X, ground(p.X, p.Z), p.Z);
                m.Pole("basket", p, p + P3.Up * 0.2, 0.12, 0.165, 10, false, 0.85);
                m.Pole("rammedearth", p + P3.Up * 0.16, p + P3.Up * 0.215, 0.155, 0.07, 10, true, 0.8);
            }
            for (int k = 0; k < 2; k++)
            {
                P3 a = f.P(-half * 0.2, 0, back * (thick + 0.07 + 0.06 * k)), b = f.P(half + 0.25 + 0.1 * k, 0, back * (thick + 0.05 + 0.09 * k));
                m.Pole("bamboo", new P3(a.X, ground(a.X, a.Z) + 0.024, a.Z), new P3(b.X, ground(b.X, b.Z) + 0.024, b.Z), 0.022, 0.018, 6, true, 0.9);
            }
            P3 foot = f.P(half * 0.55, 0, back * (thick + 0.2)), head = f.P(half * 0.62, 1.22, back * (thick - 0.02));
            foot = new P3(foot.X, ground(foot.X, foot.Z), foot.Z);
            m.Pole("cutwood", foot, foot + (head - foot) * 0.2, 0.05, 0.05, 8, true, 0.7);
            m.Pole("bamboo", foot + (head - foot) * 0.2, head, 0.02, 0.018, 6, true, 0.9);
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
            const double cell = 0.35;
            double over = 0.9 + 1.5 * MudWander;
            double x0 = s.X[0] - over, x1 = s.X[1] + over, z0 = -s.Z[1] - over, z1 = -s.Z[0] + over;
            int nx = (int)Math.Ceiling((x1 - x0) / cell), nz = (int)Math.Ceiling((z1 - z0) / cell);
            double Rough(double x, double z) => 0.5 * PlaceRelief.Noise(x / 0.8, z / 0.8, 61) + 0.3 * PlaceRelief.Noise(x / 0.3, z / 0.3, 62) + 0.35 * Math.Sin(z * 5.2 + 1.2 * PlaceRelief.Noise(x / 3, z / 3, 63));
            double High(double x, double z)
            {
                double inside = MudInside(s, x, z);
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
            LayPuddles(laid, s, ground, 0, true);
        }

        /// <summary>(final, all scenes) How far a mud patch's worn edge wanders in and out of the sim's straight-sided patch (m), over lengths of seven metres.</summary>
        public static double MudWander = 2.4;

        /// <summary>
        /// How far inside a mud patch's worn edge (Unity x, z) lies (m; under 0: outside). The sim's patch is a rectangle; churned ground has no ruled side: Byeokjegwan's
        /// 36 m of it drew two straight shores. The edge wanders broadly (out by <see cref="MudWander"/> and more, in by half of it) and finely, the picture's only.
        /// </summary>
        public static double MudInside(GridWorksSoft s, double x, double z) =>
            MudRound(s, x, z) + 0.35 * PlaceRelief.Noise(x / 1.6, z / 1.6, 64) + MudWander * (0.5 + 0.7 * PlaceRelief.Noise(x / 9.0, z / 9.0, 66) + 0.3 * PlaceRelief.Noise(x / 3.7, z / 3.7, 67));

        // (how far inside the patch with its corners rounded to a third of its lesser side: a rectangle's corner is as ruled as its side)
        private static double MudRound(GridWorksSoft s, double x, double z)
        {
            double hx = (s.X[1] - s.X[0]) / 2, hz = (s.Z[1] - s.Z[0]) / 2, r = Math.Min(hx, hz) * 0.66;
            double qx = Math.Abs(x - (s.X[0] + s.X[1]) / 2) - (hx - r), qz = Math.Abs(-z - (s.Z[0] + s.Z[1]) / 2) - (hz - r);
            double ox = Math.Max(qx, 0), oz = Math.Max(qz, 0);
            return r - (Math.Min(Math.Max(qx, qz), 0) + Math.Sqrt(ox * ox + oz * oz));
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
        public static double PloughLift = 0.02;
        /// <summary>(the second pass) A plough's level under a mud patch's (m): at 4 cm of lift over 4.5 cm of clay a fallen man lay under the field, a torso with no
        /// head or legs showing. Its lands' tops now stand 3 cm over the floor the sim lays a body on, and its rain a centimetre and a half.</summary>
        public static double PloughSink = 0.035;
        /// <summary>The most corners a plough has along its furrows: a longer field's stand further apart.</summary>
        public static double PloughMostAlong = 232;
        public static double PloughAlong = 0.46, PloughAcross = 0.2, PloughLand = 3.0, PloughFurrowHalf = 0.32, PloughFurrowDeep = 0.045, PloughCrown = 0.015, PloughSwing = 0.035, PloughHoles = 0.03;

        /// <summary>
        /// (the meadow's variants, the second pass) Where a ploughed card's armies stand and meet, as spans along the furrows (m, from and to, pair after pair): there the
        /// plough is trodden flat, its ridges gone into boot and hoof pits with their own small pools; the ridges stand clear only on the ground no one has crossed yet.
        /// Agincourt: the French vanguard's standing ground and the ground before the English stakes, where they met. The picture's only: the sim's mud is one sheet.
        /// </summary>
        public static readonly Dictionary<string, double[]> Trodden = new Dictionary<string, double[]> { ["agincourt"] = new double[] { -52, -37, -7, 13 } };   // (12-25: the field reaches -65 now; the French still stand from -43 back, the ground behind them to fall back on is untrodden plough)

        /// <summary>
        /// A ploughed card's cart ruts, as places across the furrows (m, a wheel each, pair after pair a gauge apart): deeper than a water furrow, so the rain
        /// stands in them. The picture's only, as <see cref="Trodden"/>: from the card's view the field's clods were one even size from end to end and read as paving.
        /// FIRST VALUES, to see live.
        /// </summary>
        public static readonly Dictionary<string, double[]> Ruts = new Dictionary<string, double[]> { ["agincourt"] = new double[] { -4.6, -3.2, 5.9, 7.3 } };
        public static double RutDeep = 0.07, RutHalf = 0.24;
        /// <summary>Trampled stretches of a ploughed card: the map's size there (1: none; 0.4: clods two and a half times as broad) and the grid they lie on (m). FIRST VALUES, not seen.</summary>
        public static double PloughPatch = 0.4, PatchCell = 15;

        /// <summary>
        /// (the meadow's variants) Fresh plough after rain: heavy clay in lands along the soft ground's long side, a water furrow between each pair, the level swinging a few
        /// centimetres along the field so the rain stands in lengths of the furrows and in the low lands; churned in blotches to hoof holes that hold their own small pools.
        /// Darker where it is low and wet. At the ground's level, as <see cref="LayMud"/>: the men sink into it as the sim sinks them.
        /// </summary>
        private static void LayPlough(Laid laid, GridWorksSoft s, Func<double, double, double> ground, string card = null)
        {
            // (the second pass: the plough ended in a ruled edge. It now runs out past the soft ground in tongues up to three metres long, under the wood's scrub
            // at the sides and into the grass at the ends)
            const double over = 3.2;
            double x0 = s.X[0] - over, x1 = s.X[1] + over, z0 = -s.Z[1] - over, z1 = -s.Z[0] + over;
            // (the furrows run along the longer side: u the way along, v across)
            bool alongX = s.X[1] - s.X[0] >= s.Z[1] - s.Z[0];
            // (12-25, Agincourt's field 30 m longer: no more corners along the furrows than a 100 m field has, so the longer plough costs what the shorter did;
            // its corners stand 0.58 m apart along the furrows there against 0.46, the clods are the map's and stay)
            double along = Math.Max(PloughAlong, ((alongX ? x1 - x0 : z1 - z0)) / PloughMostAlong);
            int nx = (int)Math.Ceiling((x1 - x0) / (alongX ? along : PloughAcross)), nz = (int)Math.Ceiling((z1 - z0) / (alongX ? PloughAcross : along));
            double[] trodden = card != null && Trodden.TryGetValue(card, out double[] spans) ? spans : null;
            double Churn(double x, double z)
            {
                double blotch = PlaceLandscape.Smooth((PlaceRelief.Noise(x / 7, z / 7, 75) + 0.12) / 0.45), band = 0;
                if (trodden != null)
                {
                    // (a span's ends ragged by a few metres, and its tread thinner in patches)
                    double along = (s.X[1] - s.X[0] >= s.Z[1] - s.Z[0] ? x : z) + 2.5 * PlaceRelief.Noise(x / 6, z / 4, 78);
                    for (int k = 0; k + 1 < trodden.Length; k += 2) band = Math.Max(band, PlaceLandscape.Smooth(Math.Min(along - trodden[k], trodden[k + 1] - along) / 3.0 + 0.5));
                    band *= 0.8 + 0.2 * PlaceRelief.Noise(x / 2.2, z / 2.2, 79);
                }
                return Math.Max(blotch * 0.7, Math.Min(1, band));
            }
            double[] ruts = card != null && Ruts.TryGetValue(card, out double[] tracks) ? tracks : null;
            double Rut(double u, double v)
            {
                // (a cart's wheels through the wet clay: a pair of narrow grooves a gauge apart, wandering together along the field, deep in lengths)
                double rut = 0;
                for (int k = 0; ruts != null && k < ruts.Length; k++)
                {
                    double wander = 1.3 * PlaceRelief.Noise(u / 23, 0.37 * (k / 2), 90) + 0.25 * PlaceRelief.Noise(u / 5, 0.37 * (k / 2), 92);
                    rut = Math.Max(rut, (1 - PlaceLandscape.Smooth(Math.Abs(v + wander - ruts[k]) / RutHalf)) * (0.45 + 0.55 * PlaceLandscape.Smooth(PlaceRelief.Noise(u / 8, k, 91) + 0.65)));
                }
                return rut;
            }
            double Over(double x, double z, out double churn)
            {
                double u = alongX ? x : z, v = alongX ? z : x;
                // (the second pass: no ruled lines. The lands wander half a metre over a dozen metres and bend as one over the field's length; a furrow's depth
                // comes and goes along it, slumped shut in lengths)
                double across = v + 0.45 * PlaceRelief.Noise(u / 13, v / 5, 71) + 0.7 * PlaceRelief.Noise(u / 45, v / 30, 80), t = across / PloughLand;
                double open = 0.35 + 0.65 * PlaceLandscape.Smooth(PlaceRelief.Noise(u / 4.5, v / 2.5, 77) + 0.6);
                t -= Math.Floor(t);
                double furrow = 1 - PlaceLandscape.Smooth(Math.Min(t, 1 - t) * PloughLand / PloughFurrowHalf);
                churn = Churn(x, z);
                return MudWater - PloughSink + PloughCrown - PloughFurrowDeep * furrow * open * (1 - 0.85 * churn) - RutDeep * Rut(u, v) + PloughSwing * PlaceRelief.Noise(u / 9, v / 14, 72)
                    // (the holes and the clods longer along the furrows than across, as the grid is: finer than it they would only be noise on its corners)
                    + churn * (PloughHoles * PlaceRelief.Noise(u / 0.9, v / 0.5, 73) + 0.6 * PloughHoles * PlaceRelief.Noise(u / 0.55, v / 0.28, 74)) + 0.006 * PlaceRelief.Noise(u / 0.7, v / 0.3, 76);
            }
            double High(double x, double z, out double churn)
            {
                double inside = Math.Min(Math.Min(x - s.X[0], s.X[1] - x), Math.Min(z + s.Z[1], -s.Z[0] - z)) + 0.35 * PlaceRelief.Noise(x / 1.6, z / 1.6, 64) + 1.0 + 1.4 * PlaceRelief.Noise(x / 5, z / 5, 65);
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
                    // (the second pass: the scan's ridges ran ruled and evenly spaced, a corduroy. Its map wanders with the lands, and where the ground is trodden
                    // it is stirred at a pace's size, so the ridges there waver and break. Tried and dropped: a second scan for the trodden ground (its seam
                    // followed the grid's quads in steps, and it read as dry sand) and the map drawn out across the ridges there (a wood's grain))
                    double pu = alongX ? x : z, pv = alongX ? z : x;
                    // (12-25, the third way against the even clods of the card's view: trampled stretches, where the map is drawn larger about a middle, the same
                    // each way (no grain), by PloughPatch, so the clods there are fewer and broad, with a ring of fine stirred mud round them; one map, no seam)
                    if (PloughPatch < 1)
                    {
                        double qu = Math.Floor(pu / PatchCell), qv = Math.Floor(pv / PatchCell);
                        for (int a = -1; a <= 1; a++)
                            for (int b = -1; b <= 1; b++)
                            {
                                double cu = (qu + a + 0.5 + 0.35 * PlaceRelief.Noise(qu + a + 0.5, qv + b + 0.37, 95)) * PatchCell, cv = (qv + b + 0.5 + 0.35 * PlaceRelief.Noise(qu + a + 0.5, qv + b + 0.37, 96)) * PatchCell;
                                double cx = alongX ? cu : cv, cz = alongX ? cv : cu;
                                Over(cx, cz, out double trod);
                                if (trod < 0.3 && PlaceRelief.Noise(qu + a + 0.5, qv + b + 0.37, 97) < 0.15) continue;
                                double reach = PatchCell * (0.3 + 0.12 * PlaceRelief.Noise(qu + a + 0.5, qv + b + 0.37, 98)), r = Math.Sqrt((pu - cu) * (pu - cu) + (pv - cv) * (pv - cv));
                                double w = 1 - PlaceLandscape.Smooth((r - 0.45 * reach) / (0.55 * reach));
                                pu = cu + (pu - cu) * (1 + (PloughPatch - 1) * w); pv = cv + (pv - cv) * (1 + (PloughPatch - 1) * w);
                            }
                    }
                    double mu = pu + churn * 0.5 * PlaceRelief.Noise(pu / 1.7, pv / 1.3, 84);
                    double mv = pv + 0.45 * PlaceRelief.Noise(pu / 13, pv / 5, 71) + 0.7 * PlaceRelief.Noise(pu / 45, pv / 30, 80) + 0.07 * PlaceRelief.Noise(pu / 3.7, pv / 1.9, 82)
                        + churn * (0.28 * PlaceRelief.Noise(pu / 2.1, pv / 1.4, 83) + 0.12 * PlaceRelief.Noise(pu / 0.9, pv / 0.7, 86));
                    mud.Add(new P3(x, ground(x, z) + high + lift * PlaceLandscape.Smooth((high + 0.05) / 0.05), z), n.Unit, mu, mv, Math.Max(0.35, 0.72 + 5 * (high - MudWater + PloughSink) - 0.16 * churn));
                }
                if (j > 0) Strip(mud, first + (j - 1) * (nx + 1), nx + 1);
            }
            if (s.Water > 0) LayPuddles(laid, s, ground, lift - PloughSink);
        }

        // (the rain standing on a patch of mud: one sheet at the clay's middle height, which the clay's own relief cuts into pools)
        private static void LayPuddles(Laid laid, GridWorksSoft s, Func<double, double, double> ground, double lift = 0, bool worn = false)
        {
            // (a corner a metre, so the sheet lies with the ground; half the clay stands out of it)
            // (the meadow's variants: the sheet kept inside the patch's worn edge, where the clay dips under the ground: past it the sheet lay over the grass, a straight shore)
            TownMesh.Part water = laid.Water.Of("puddle");
            // (final, all scenes: a mud patch's sheet goes out to its wandering edge (worn) and dips under the ground past it, so the water's shore is the clay's)
            double inset = worn ? -(0.4 + 1.5 * MudWander) : 0.6;
            double ax = s.X[0] + inset, bx = s.X[1] - inset, az = s.Z[0] + inset, bz = s.Z[1] - inset;
            if (bx <= ax || bz <= az) return;
            int sheet = water.Positions.Count, wx = Math.Max(1, (int)Math.Ceiling((bx - ax) * (worn ? 2 : 1))), wz = Math.Max(1, (int)Math.Ceiling((bz - az) * (worn ? 2 : 1)));
            for (int j = 0; j <= wz; j++)
            {
                for (int i = 0; i <= wx; i++)
                {
                    double x = ax + (bx - ax) * i / wx, z = -bz + (bz - az) * j / wz;
                    double under = worn ? 0.25 * (1 - PlaceLandscape.Smooth((MudInside(s, x, z) - 0.3) / 0.9)) : 0;
                    water.Add(new P3(x, ground(x, z) + MudWater + lift - under, z), P3.Up, x, z, 1);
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
            double woodFrom = double.PositiveInfinity, woodTo = double.NegativeInfinity;
            foreach (Wall w in EnvLie.Compiled(spec).Walls)
                if (w.Kind == "wood") { woodFrom = Math.Min(woodFrom, Math.Min(w.A[0], w.B[0])); woodTo = Math.Max(woodTo, Math.Max(w.A[0], w.B[0])); }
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
                // (the second pass: the wood stood as a clipped box, a hedge wall along the line and a rectangle from above. Its edge now lies in bays some metres
                // deep, the front trees and the scrub standing back in them and gone from the deepest; low scrub here and there stands forward at the
                // line; behind, two more thin rows end it raggedly; and past each end it runs out over some metres (WoodRunsOut). The picture's only: the sim's wall is the line.)
                int seed = 300 + (int)Math.Abs(mx * 7 + mz * 13);
                // (12-25, Agincourt's field 30 m longer and its day over its frame time already: a side longer than WoodFull keeps the trees and bushes of one
                // that long, standing further apart along it)
                double spread = Math.Max(1, (woodTo - woodFrom) / WoodFull);
                double Bay(double t) => 4.5 * Math.Max(0, PlaceRelief.Noise(t / 11, 0.37, seed) + 0.15);
                double Out(double t) => t < 0 ? -t : Math.Max(0, t - w.Length);
                // (a wall of several lengths runs out at its two free ends only: past a joint its trees would stand before the next length's line, on the field)
                bool Joint(double t) => Out(t) > 0 && w.A[0] + w.U[0] * t > woodFrom && w.A[0] + w.U[0] * t < woodTo;
                for (int row = 0; row < 5; row++)
                    for (double t = R(0, 3) - WoodRunsOut; t < w.Length + WoodRunsOut; t += R(2.7, 4.3) * spread)
                    {
                        double bay = Bay(t), keep = (row < 3 ? 1 : row == 3 ? 0.55 : 0.3) * (1 - Out(t) / WoodRunsOut);
                        if (row == 0 && bay > 2.6) keep = 0;
                        double back = 1.1 + row * 2.6 + R(0, 1.6) + (row < 2 ? bay : 0.5 * bay), high = row == 0 ? R(5, 11) : R(9, 20);
                        if (random.NextDouble() < keep && !Joint(t)) Put(PlaceScatter.Kind.Broad, t, back, high);
                    }
                for (double t = R(0, 1) - WoodRunsOut * 0.6; t < w.Length + WoodRunsOut * 0.6; t += R(0.9, 1.6) * spread)
                {
                    double bay = Bay(t), keep = 1 - Out(t) / (WoodRunsOut * 0.6), back = R(0.5, 1.3) + bay * R(0.5, 1), high = R(1, 2.4);
                    // (one in six forward at the line, and low; none before it: the field is the sim's)
                    if (random.NextDouble() < 0.17) { back = R(0.32, 0.5); high = R(0.6, 1.3); }
                    if (random.NextDouble() < keep && !Joint(t)) Put(PlaceScatter.Kind.Shrub, t, back, high);
                }
            }
            return things;
        }

        /// <summary>(the second pass) How far past a wood wall's ends its trees thin out to none (m). Measured (IL2CPP, Agincourt, p95 of 40 s): 24 m cost 4.3 ms
        /// (18.2 against 13.9 with none), 12 m 17.1, 8 m 15.07, which is what the field had before the wood was mixed (15.02).</summary>
        public static double WoodRunsOut = 8;
        /// <summary>The length of a wood's side (m) up to which its trees stand at their own spacing; a longer side has no more of them.</summary>
        public static double WoodFull = 100;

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

        /// <summary>The drop past a place's edge for the floor fought on: as far past its side as the place's own is past the duel's floor (a battle's floor there is wider). Null: no edge.</summary>
        public static Drop DropOf(string key, double halfZ)
        {
            Drop own = LevelWorks.For(key)?.Drop;
            return own == null ? null : new Drop { At = own.At + halfZ - PlaceLevels.Arena(key).HalfZ, Floor = own.Floor, To = own.To + halfZ - PlaceLevels.Arena(key).HalfZ, Reason = own.Reason };
        }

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
