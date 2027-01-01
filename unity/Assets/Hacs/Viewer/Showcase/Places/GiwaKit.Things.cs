using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>The giwa town kit's pavilions, yard gates and pagoda, the winter's trees, and a siege's works (GiwaKit).</summary>
    public static partial class GiwaKit
    {
        /// <summary>
        /// A storey of a pavilion standing at the frame's foot: columns (at <paramref name="posts"/>, local x and z; null: by bays of 2.7 m), tie beams, tiers of painted brackets
        /// under the eaves. <paramref name="lattice"/>: its bays closed with paper lattice.
        /// </summary>
        public static void Storey(TownMesh m, TownFrame f, double w, double d, double high, TownStyle st, int detail, IList<double[]> posts, bool lattice, int seed)
        {
            double band = st.Brackets > 0 ? st.BracketHigh : 0.25, beam = high - band;
            if (posts == null)
            {
                posts = new List<double[]>();
                int nx = Math.Max(1, (int)Math.Round(w / 2.7)), nz = Math.Max(1, (int)Math.Round(d / 2.7));
                for (int i = 0; i <= nx; i++) foreach (int s in Sides) posts.Add(new[] { -w / 2 + w * i / nx, s * d / 2 });
                for (int k = 1; k < nz; k++) foreach (int s in Sides) posts.Add(new[] { s * w / 2, -d / 2 + d * k / nz });
            }
            foreach (double[] p in posts)
            {
                m.Pole(st.Column, f.P(p[0], 0.12, p[1]), f.P(p[0], beam, p[1]), 0.2, 0.18, detail >= 2 ? 10 : 6);
                if (detail > 0) m.Pole(st.Coping, f.P(p[0], -0.05, p[1]), f.P(p[0], 0.16, p[1]), 0.32, 0.27, 8, true, 0.9);
            }
            for (int side = 0; side < 4; side++)
            {
                TownFrame g = f.Child(0, 0, 0, 90 * side);
                double l = side % 2 == 0 ? w : d, z = (side % 2 == 0 ? d : w) / 2;
                m.Box(st.Paint, g, -l / 2 - 0.2, l / 2 + 0.2, beam - 0.42, beam - 0.08, z - 0.12, z + 0.12, 0.8, true);
                m.Box(st.Column, g, -l / 2 - 0.25, l / 2 + 0.25, beam - 0.06, beam + 0.02, z - 0.2, z + 0.2, 0.9, true);
                if (st.Brackets > 0)
                {
                    // the bracket sets (gongpo): tier on tier, each reaching further out, on the columns and between them; behind them the painted boards
                    m.Box(st.Paint, g, -l / 2, l / 2, beam, high, z - 0.05, z, 0.6, false, false);
                    int sets = detail == 0 ? 0 : Math.Max(2, (int)Math.Round(l / (detail >= 2 ? 0.9 : 1.8)));
                    for (int k = 0; k <= sets && sets > 0; k++)
                        for (int t = 0; t < st.Brackets; t++)
                        {
                            double x = -l / 2 + l * k / sets, tier = band / st.Brackets, half = 0.12 + 0.12 * t, y = beam + 0.02 + tier * t;
                            m.Box(t % 2 == 0 ? st.Paint : st.Column, g, x - half, x + half, y, y + tier * 0.72, z, z + 0.16 + 0.22 * t, 0.75, true);
                        }
                }
                if (!lattice) continue;
                m.Box(st.Paint, g, -l / 2, l / 2, 0, 0.7, z - 0.1, z - 0.02, 0.7, false, false);
                m.Box(TownMesh.Hash(seed, side, 24) < st.Lit ? st.Lamp : st.Paper, g, -l / 2, l / 2, 0.7, beam - 0.4, z - 0.1, z - 0.04, 1, false, false);
                if (detail > 0) for (double x = -l / 2; x < l / 2; x += detail >= 2 ? 0.28 : 0.7) m.Box(st.Column, g, x, x + 0.05, 0.7, beam - 0.4, z - 0.04, z, 0.9, false, false);
            }
            // (its ceiling: dark boards seen from under the eaves)
            m.Quad(st.Under, f.P(-w / 2, high - 0.05, -d / 2), f.P(w / 2, high - 0.05, -d / 2), f.P(w / 2, high - 0.05, d / 2), f.P(-w / 2, high - 0.05, d / 2), -P3.Up, 0.45, 0.45);
        }

        /// <summary>
        /// A pavilion (nugak) at the frame's foot: an open storey on red columns, painted brackets, a curved roof; with a second storey (<paramref name="up"/>: its width, depth and
        /// height; null: none) standing in the lower roof, closed with lattice. A timber balustrade between its columns (<paramref name="rails"/>), open at its front and back middles.
        /// </summary>
        public static void Pavilion(TownMesh m, TownFrame f, double w, double d, double high, double[] up, TownStyle st, int detail, IList<double[]> posts, int seed, bool rails = true)
        {
            Storey(m, f, w, d, high, st, detail, posts, false, seed);
            if (rails && detail > 0)
                for (int side = 0; side < 4; side++)
                {
                    TownFrame g = f.Child(0, 0, 0, 90 * side);
                    double l = (side % 2 == 0 ? w : d) / 2 - 0.2, z = (side % 2 == 0 ? d : w) / 2, open = side % 2 == 0 ? Math.Min(l * 0.5, 1.7) : 0;
                    Balustrade(m, g.P(-l, 0, z), g.P(-open, 0, z), st, detail, 0.85, st.Column, true);
                    Balustrade(m, g.P(open, 0, z), g.P(l, 0, z), st, detail, 0.85, st.Column, true);
                }
            if (up == null) { Roof(m, f, w, d, high, st, detail); return; }
            double head = Roof(m, f, w, d, high, st, detail, Math.Min((d - up[1]) / 2, (w - up[0]) / 2) + st.Overhang);
            // (a plain drum between the lower roof's head and the upper storey's floor)
            m.Box(st.Under, f, -up[0] / 2, up[0] / 2, high - 0.1, head + 0.1, -up[1] / 2, up[1] / 2, 0.6);
            TownFrame above = f.Child(0, head, 0);
            Storey(m, above, up[0], up[1], up[2], st, detail, null, true, seed + 5);
            Roof(m, above, up[0], up[1], up[2], st, detail);
        }

        /// <summary>A hall at the frame's foot: a palace-style storey closed with doors behind its columns under a broad curved roof.</summary>
        public static void Hall(TownMesh m, TownFrame f, double w, double d, double high, TownStyle st, int detail, int seed)
        {
            // (the room set back behind the columns' veranda; its doors in the front)
            double inset = Math.Min(1.1, d * 0.16);
            TownStyle room = st.Copy();
            room.Column = st.Column; room.Timber = st.Column;
            m.Box(st.Wall, f, -w / 2 + inset, w / 2 - inset, 0, high, -d / 2 + inset, d / 2 - inset, 0.62, false, false);
            if (detail > 0)
            {
                Frame(m, f, w - 2 * inset, d - 2 * inset, high - (st.Brackets > 0 ? st.BracketHigh : 0), room, detail, seed, false);
                foreach (int turn in new[] { 90, 180, -90 }) Frame(m, f.Child(0, 0, 0, turn), (turn == 180 ? w : d) - 2 * inset, (turn == 180 ? d : w) - 2 * inset, high, room, 1, seed + turn, false, true);
            }
            Storey(m, f, w, d, high, st, detail, null, false, seed);
            Roof(m, f, w, d, high, st, detail);
        }

        /// <summary>A roofed gate in a yard's wall: four posts, a lintel, two plank leaves standing open, a small curved tile roof. <paramref name="way"/> m wide, <paramref name="high"/> m to the lintel, the way through local z.</summary>
        public static void YardGate(TownMesh m, TownFrame f, double way, double high, TownStyle st, int detail)
        {
            foreach (int s in Sides)
            {
                double x = s * (way / 2 + 0.15);
                foreach (double z in new[] { -0.55, 0.55 }) m.Pole(st.Column, f.P(x, -0.4, z), f.P(x, high, z), 0.16, 0.14, detail >= 2 ? 8 : 5);
                m.Box(st.Plank, f, Math.Min(x, x - s * 0.1), Math.Max(x, x - s * 0.1), 0.1, high - 0.25, -0.45 - way / 2, -0.45, 0.7);
            }
            m.Box(st.Timber, f, -way / 2 - 0.35, way / 2 + 0.35, high, high + 0.26, -0.7, 0.7, 0.8, true);
            // (a paper lantern hung before and behind the lintel, burning when the hour lights the windows)
            if (detail > 0) foreach (int s in Sides) PaperLantern(m, f.Child(way * 0.28 * s, high - 0.08, s * 0.82), 0.34, st, st.Lit > 0.2);
            TownStyle small = st.Copy();
            small.Overhang = 0.7; small.Lift = Math.Min(st.Lift, 0.4); small.Ridge = 0.26; small.Break = 0.35;
            Roof(m, f, way + 0.9, 1.6, high + 0.26, small, detail);
        }

        /// <summary>A hanging paper lantern (deungnong), its hook at the frame's foot: a square frame of dark wood round oiled paper, <paramref name="size"/> m tall.</summary>
        public static void PaperLantern(TownMesh m, TownFrame f, double size, TownStyle st, bool lit)
        {
            double r = size * 0.32, top = -size * 0.35, foot = top - size;
            m.Pole(st.Timber, f.P(0, top, 0), f.P(0, 0, 0), 0.012, 0.012, 3);
            m.Box(lit ? st.Lamp : st.Paper, f, -r, r, foot + 0.03, top - 0.03, -r, r, 1, false, false);
            m.Box(st.Timber, f, -r - 0.03, r + 0.03, top - 0.04, top, -r - 0.03, r + 0.03, 0.9, true);
            m.Box(st.Timber, f, -r - 0.02, r + 0.02, foot, foot + 0.04, -r - 0.02, r + 0.02, 0.9, true);
            foreach (int x in Sides) foreach (int z in Sides) m.Box(st.Timber, f, x * r - 0.014, x * r + 0.014, foot, top, z * r - 0.014, z * r + 0.014, 0.9, false, false);
        }

        /// <summary>A stone pagoda of <paramref name="tiers"/> storeys, <paramref name="size"/> m across its lowest body: bodies drawn in tier by tier under broad thin eaves turned up at the corners.</summary>
        public static void Pagoda(TownMesh m, TownFrame f, int tiers, double size, TownStyle st)
        {
            m.Box(st.Stone, f, -size * 1.05, size * 1.05, -0.5, 0.35, -size * 1.05, size * 1.05, 0.6);
            m.Box(st.Stone, f, -size * 0.8, size * 0.8, 0.35, 0.8, -size * 0.8, size * 0.8, 0.8);
            double y = 0.8, h = size * 0.75, r = size / 2;
            for (int k = 0; k < tiers; k++)
            {
                m.Box(st.Stone, f, -r, r, y, y + h, -r, r, 0.85, false, false);
                y += h;
                double e = r * 1.62;
                for (int s = 0; s < 4; s++)
                {
                    TownFrame g = f.Child(0, 0, 0, 90 * s);
                    P3 a = g.P(-e, y + 0.09, e), b = g.P(0, y + 0.02, e), c = g.P(e, y + 0.09, e), ia = g.P(-r * 0.8, y + 0.24, r * 0.8), ic = g.P(r * 0.8, y + 0.24, r * 0.8), mid = P3.Lerp(ia, ic, 0.5);
                    P3 down = P3.Up * -0.09, w = g.Way(0, 1, 0.5), front = g.Way(0, 0, 1);
                    m.Quad(st.Coping, a + down, b + down, b, a, front);
                    m.Quad(st.Coping, b + down, c + down, c, b, front);
                    m.Quad(st.Coping, a, b, mid, ia, w);
                    m.Quad(st.Coping, b, c, ic, mid, w);
                    m.Tri(st.Coping, a + down, c + down, f.P(0, y - 0.05, 0), -P3.Up, 0.6);
                    if (st.Snow > 0 && TownMesh.Hash(k, s, 61) < 0.3 + st.Snow) m.Quad(st.White, P3.Lerp(a, ia, 0.15) + P3.Up * 0.04, P3.Lerp(c, ic, 0.2) + P3.Up * 0.04, ic + P3.Up * 0.05, ia + P3.Up * 0.05, w);
                }
                y += 0.22; h *= 0.72; r *= 0.84;
            }
            m.Pole(st.Stone, f.P(0, y, 0), f.P(0, y + 0.8, 0), 0.12, 0.03, 6);
        }

        // ---- the winter's trees

        /// <summary>
        /// A tree kept in its rust leaves through the winter (the Korean oak, the maple): a leaning trunk forking to a broad crown of leaf sprays, a few leaves on the snow round
        /// its foot (on <paramref name="ground"/>). <paramref name="leaves"/> 0: a bare tree, snow on its boughs (<paramref name="bark"/>: its wood, a burnt tree's the char).
        /// </summary>
        public static void RustTree(TownMesh m, P3 foot, double high, TownStyle st, int detail, int seed, double leaves = 1, Func<double, double, double> ground = null, string leafSurface = "rustleaf", string bark = "bark")
        {
            var random = new Random(seed * 131 + 7);
            double R(double a, double b) => a + random.NextDouble() * (b - a);
            var tips = new List<P3>();
            void Bough(P3 from, P3 way, double length, double radius, int left)
            {
                // (a bough in two lengths, its elbow bent, so none runs ruled)
                var bend = new P3(R(-0.3, 0.3), R(-0.05, 0.2), R(-0.3, 0.3));
                P3 mid = from + way * (length * 0.5), end = mid + (way + bend).Unit * (length * 0.5);
                int sides = left >= 3 ? 7 : left == 2 ? 5 : 3;
                m.Pole(bark, from, mid, radius, radius * 0.82, sides);
                m.Pole(bark, mid, end, radius * 0.82, radius * 0.62, sides);
                if (st.Snow > 0.1 && way.Y < 0.8 && detail > 0 && left <= 2)
                    m.Bar(st.White, new[] { from + P3.Up * (radius * 0.8), mid + P3.Up * (radius * 0.7), end + P3.Up * (radius * 0.5) }, radius * 1.3, 0.015 + 0.03 * st.Snow, 0);
                if (left <= 1) { tips.Add(mid); tips.Add(end); }
                if (left == 0) return;
                int n = left >= 2 ? 3 : 2;
                double turn = R(0, 360);
                for (int k = 0; k < n; k++)
                {
                    double a = (turn + 360.0 * k / n + R(-25, 25)) * Math.PI / 180, spread = R(0.55, 0.95);
                    P3 child = (way * 0.75 + new P3(Math.Cos(a) * spread, R(0.05, 0.4), Math.Sin(a) * spread)).Unit;
                    Bough(P3.Lerp(mid, end, R(0.5, 1)), child, length * R(0.62, 0.8), radius * 0.58, left - 1);
                }
            }
            Bough(foot - P3.Up * 0.3, new P3(R(-0.25, 0.25), 1, R(-0.25, 0.25)).Unit, high * 0.42 + 0.3, high * 0.032 + 0.04, detail >= 2 ? 4 : detail == 1 ? 3 : 2);
            for (int k = 0; k < 4 && detail > 0; k++)
            {
                // (the roots' flare, so the trunk grows out of the ground)
                double a = k * Math.PI / 2 + R(0, 1);
                m.Pole(bark, foot + new P3(Math.Cos(a) * high * 0.09, -0.12, Math.Sin(a) * high * 0.09), foot + P3.Up * (high * 0.07), high * 0.012, high * 0.024, 5);
            }
            if (leaves <= 0) return;
            int per = (int)Math.Round((detail >= 2 ? 11 : detail == 1 ? 7 : 6) * leaves);
            double size = detail >= 2 ? 0.17 : detail == 1 ? 0.32 : 0.75, cloud = high * (detail == 0 ? 0.13 : 0.085);
            TownMesh.Part leaf = m.Of(leafSurface);
            void Leaf(P3 at, P3 normal, double s, double shade)
            {
                // (one leaf: a long diamond, its light the crown's own, brighter to the outside)
                P3 side = P3.Cross(normal, new P3(R(-1, 1), R(-1, 1), R(-1, 1))).Unit, tall = P3.Cross(side, normal).Unit * (s * 0.85);
                side = side * (s * 0.5);
                int a = leaf.Add(at - tall, normal, 0, 0, shade), b = leaf.Add(at + side, normal, 0.2, 0.2, shade), c = leaf.Add(at + tall, normal, 0, 0.4, shade), d = leaf.Add(at - side, normal, -0.2, 0.2, shade);
                leaf.Face(a, b, c, normal);
                leaf.Face(a, c, d, normal);
            }
            P3 crown = foot + P3.Up * (high * 0.72);
            foreach (P3 tip in tips)
                for (int k = 0; k < per; k++)
                {
                    P3 at = tip + new P3(R(-1, 1), R(-0.7, 0.8), R(-1, 1)) * cloud;
                    P3 n = ((at - crown).Unit + new P3(R(-0.5, 0.5), 0.5, R(-0.5, 0.5))).Unit;
                    Leaf(at, n, size * R(0.7, 1.3), 0.72 + 0.28 * Math.Min(1, (at - crown).Length / (high * 0.35)));
                }
            for (int k = 0; ground != null && k < (detail >= 2 ? 70 : detail == 1 ? 20 : 0); k++)
            {
                double a = R(0, 2 * Math.PI), r = high * 0.45 * Math.Sqrt(random.NextDouble()), x = foot.X + Math.Cos(a) * r, z = foot.Z + Math.Sin(a) * r;
                Leaf(new P3(x, ground(x, z) + 0.05, z), P3.Up, detail >= 2 ? 0.13 : 0.25, 0.85);
            }
        }

        /// <summary>A red pine under snow (sonamu): a bare red-brown trunk leaning in an S, long level boughs, each ending in flat dark clouds of needles under their snow.</summary>
        public static void SnowPine(TownMesh m, P3 foot, double high, TownStyle st, int detail, int seed)
        {
            var random = new Random(seed * 97 + 3);
            double R(double a, double b) => a + random.NextDouble() * (b - a);
            double way = R(0, 2 * Math.PI);
            var lean = new P3(Math.Cos(way), 0, Math.Sin(way));
            P3 cross = P3.Cross(P3.Up, lean);
            P3 Trunk(double t) => foot + P3.Up * (high * 0.88 * t) + lean * (high * 0.16 * Math.Sin(t * 2.4)) + cross * (high * 0.05 * Math.Sin(t * 6));
            int cuts = detail >= 1 ? 6 : 3;
            for (int k = 0; k < cuts; k++)
            {
                double a = k / (double)cuts, b = (k + 1.0) / cuts;
                m.Pole("pinebark", k == 0 ? foot - P3.Up * 0.3 : Trunk(a), Trunk(b), high * (0.034 - 0.022 * a), high * (0.034 - 0.022 * b), detail >= 2 ? 8 : 5);
            }
            int around = detail >= 2 ? 11 : detail == 1 ? 8 : 6, up = detail >= 2 ? 5 : 3;
            void Cloud(P3 at, double r, int s) => m.Lump("needles", at, new P3(r, r * 0.5, r * R(0.75, 0.95)), R(0, 360), 0.32, 0, s, 0.55, around, up, st.White, st.Snow * 1.1, 0.5);
            int boughs = detail >= 2 ? 9 : 7;
            for (int k = 0; k < boughs; k++)
            {
                double t = 0.42 + 0.52 * k / (boughs - 1.0), a = way + k * 2.4 + R(-0.4, 0.4), reach = high * R(0.17, 0.27) * (1.25 - t * 0.75);
                P3 from = Trunk(t), out_ = new P3(Math.Cos(a), R(-0.08, 0.12), Math.Sin(a)), elbow = from + out_ * (reach * 0.55), end = from + out_ * reach + P3.Up * (reach * 0.1);
                double r = reach * R(0.5, 0.66) + high * 0.025;
                Cloud(end, r, seed + 17 * k);
                m.Pole("pinebark", from, elbow, high * 0.013, high * 0.009, detail > 0 ? 5 : 3);
                m.Pole("pinebark", elbow, end, high * 0.009, high * 0.004, detail > 0 ? 4 : 3);
                if (detail == 0) continue;
                Cloud(elbow + new P3(R(-1, 1), 0.5, R(-1, 1)) * (r * 0.5), r * 0.66, seed + 17 * k + 5);
            }
            Cloud(Trunk(1) + P3.Up * (high * 0.03), high * 0.13, seed + 400);
            if (detail > 0) Cloud(Trunk(0.93), high * 0.16, seed + 401);
        }

        // ---- a siege's works, and a yard's things

        /// <summary>A barricade from local x0 to x1: a bank of dug earth on the ground (<paramref name="foot"/>) and a palisade of split pine on its crest, each log its own height and pointed.</summary>
        public static void Barricade(TownMesh m, TownFrame f, double x0, double x1, Func<double, double> foot, TownStyle st, int detail, int seed)
        {
            int n = Math.Max(1, (int)Math.Round((x1 - x0) / 2));
            for (int k = 0; k < n; k++)
            {
                double a = x0 + (x1 - x0) * k / n, b = x0 + (x1 - x0) * (k + 1) / n, ga = foot(a), gb = foot(b);
                foreach (int s in Sides)
                {
                    m.Quad("earth", f.P(a, ga - 0.3, s * 1.35), f.P(b, gb - 0.3, s * 1.35), f.P(b, gb + 0.9, s * 0.45), f.P(a, ga + 0.9, s * 0.45), f.Way(0, 1, s), 0.7, 1, a);
                    if (st.Snow > 0 && TownMesh.Hash(k, s, seed) < 0.3 + st.Snow)
                        m.Quad(st.White, f.P(a, ga + 0.2, s * 1.0), f.P(b, gb + 0.12, s * 1.07), f.P(b - 0.3, gb + 0.82, s * 0.54), f.P(a + 0.2, ga + 0.86, s * 0.5), f.Way(0, 1, s));
                }
                m.Quad("earth", f.P(a, ga + 0.9, -0.45), f.P(b, gb + 0.9, -0.45), f.P(b, gb + 0.9, 0.45), f.P(a, ga + 0.9, 0.45), P3.Up);
            }
            foreach (int s in Sides)
            {
                double x = s < 0 ? x0 : x1, g = foot(x);
                m.Quad("earth", f.P(x, g - 0.3, -1.35), f.P(x, g - 0.3, 1.35), f.P(x, g + 0.9, 0.45), f.P(x, g + 0.9, -0.45), f.Way(s, 0, 0), 0.7);
            }
            int logs = Math.Max(1, (int)Math.Round((x1 - x0) / (detail >= 1 ? 0.34 : 0.7))), sides = detail >= 2 ? 7 : 5;
            for (int k = 0; k <= logs; k++)
            {
                double x = x0 + (x1 - x0) * k / logs, y = foot(x) + 0.6, h = 2.5 + 0.5 * TownMesh.Hash(k, seed, 41), r = (detail >= 1 ? 1 : 2) * (0.11 + 0.05 * TownMesh.Hash(k, seed, 42)), lean = 0.1 * (TownMesh.Hash(k, seed, 43) - 0.5);
                m.Pole("log", f.P(x, y, lean), f.P(x, y + h - 0.35, lean * 2), r, r * 0.92, sides);
                m.Pole("log", f.P(x, y + h - 0.35, lean * 2), f.P(x, y + h, lean * 2.2), r * 0.92, 0.02, sides);
            }
            if (detail > 0) foreach (double y in new[] { 1.7, 2.8 }) m.Pole("log", f.P(x0, foot(x0) + y, -0.22), f.P(x1, foot(x1) + y, -0.22), 0.07, 0.07, 5);
        }

        /// <summary>A watch stand: four posts <paramref name="size"/> m apart, a plank floor <paramref name="high"/> m up with a rail round it, a ladder.</summary>
        public static void WatchStand(TownMesh m, TownFrame f, double size, double high, TownStyle st)
        {
            double h = size / 2;
            foreach (int x in Sides) foreach (int z in Sides) m.Pole("log", f.P(x * h, -0.4, z * h), f.P(x * h, high + 1, z * h), 0.1, 0.09, 6, true);
            m.Box(st.Plank, f, -h - 0.15, h + 0.15, high, high + 0.12, -h - 0.15, h + 0.15, 0.9, true);
            for (int s = 0; s < 4; s++) m.Box(st.Plank, f.Child(0, 0, 0, 90 * s), -h, h, high + 0.85, high + 0.95, h - 0.05, h + 0.05, 1, true);
            for (double y = 0.4; y < high; y += 0.4) m.Pole("log", f.P(-0.25, y, h + 0.12), f.P(0.25, y, h + 0.12), 0.03, 0.03, 4);
        }

        /// <summary>A few brown-glazed jars (onggi) in rows about the frame's foot, or (<paramref name="row"/>) in one row at that spacing, snow on their lids.</summary>
        public static void Jars(TownMesh m, TownFrame f, int count, TownStyle st, int detail, int seed, double row = 0)
        {
            if (detail == 0) return;
            int cols = (int)Math.Ceiling(Math.Sqrt(count * 1.5)), rows = (int)Math.Ceiling(count / (double)cols);
            for (int k = 0; k < count; k++)
            {
                double h = 0.5 + 0.5 * TownMesh.Hash(k, seed, 31), x = row > 0 ? (k - (count - 1) / 2.0) * row : -(cols - 1) * 0.375 + k % cols * 0.75, z = row > 0 ? 0 : -(rows - 1) * 0.375 + k / cols * 0.75;
                m.Lump("onggi", f.P(x, h * 0.42, z), new P3(0.3 * h + 0.06, h * 0.52, 0.3 * h + 0.06), 0, 0, 0, k + seed, 0.82, detail >= 2 ? 10 : 6, detail >= 2 ? 5 : 3, st.White, st.Snow * 1.3, 0.75, true);
            }
        }
    }
}
