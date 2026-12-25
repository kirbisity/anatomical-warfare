using System;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The Scottish kit's house things (pure; 12-25): what stands in a lived-in house of the 1650s under siege, for Dunnottar's palace and any range
    /// like it. Beds and pallets, kists, trestle boards and benches, settles, casks and vats, sacks, wet cloaks on their pegs, halberds leaned in a
    /// corner, straw on a floor, joists under a ceiling, hangings, a candle-beam, a lamp, a hearth's irons, crocks, a desk and its roll; a court's
    /// paving and its puddles, a cistern's cope and lining; a worn threshold, a stain down a wall, two bars worked bright. All of it is seen and
    /// never walked: the simulation knows none of it, so the place's file stands these against walls and out of the ways (its generator checks).
    /// Written in the place's plan and laid through <c>north</c>, as the rest of the kit.
    /// </summary>
    public static partial class ScotsKit
    {
        /// <summary>A house piece by its kind; false when the kind is not one of the house's.</summary>
        private static bool House(Lay l, ScotsStyle st, ScotsPiece p, double x, double z, double y0, double y1, double hx, double hz)
        {
            int seed = (int)Math.Floor(x * 7 + z * 13 + y0);
            switch (p.Kind)
            {
                case "chest": Chest(l, st, x, z, y0, p.Facing, p.Of == "plain"); return true;
                case "stain": Stain(l, st, x, z, y0, y1, p.Width, p.Facing); return true;
                case "bars": WornBars(l, st, x, z, y0, y1, p.Width, p.Facing); return true;
                case "paving":
                    for (int i = 0; p.Points != null && i + 3 < p.Points.Length; i += 4) Top(l, st.Of(p.Stone ?? "cobble"), p.Points[i], p.Points[i + 1], y0 + 0.012, p.Points[i + 2], p.Points[i + 3]);
                    return true;
                case "puddle": l.M.Lump(st.Puddle, l.A(x, y0 + 0.03, z), new P3(Math.Max(0.2, hx), 0.012, Math.Max(0.2, hz)), 0, 0.25, 0, seed, 0, 9, 1, null, 0, 0.55, true); return true;
                case "coping": Coping(l, st, p.Points, y0, p.High > 0 ? p.High : 0.12, p.Width > 0 ? p.Width : 0.45, p.Out); return true;
                case "roundcope": RoundCope(l, st, x, z, y0, hx, p.High > 0 ? p.High : 0.12, p.Width > 0 ? p.Width : 0.45, p.Out, p.Points, p.Y != null && p.Y.Length > 1 ? p.Y[1] : -1e9); return true;
                case "threshold": Threshold(l, st, x, z, y0, y1, p.Width, p.Facing, p.Worn); return true;
                case "pallet": Pallet(l, st, x, z, y0, p.AlongX, seed); return true;
                case "bed": Bed(l, st, x, z, y0, p.Facing, p.Of == "tester"); return true;
                case "trestle": Trestle(l, st, x - hx, x + hx, z - hz, z + hz, y0); return true;
                case "bench": Bench(l, st, x - hx, x + hx, z - hz, z + hz, y0); return true;
                case "settle": Settle(l, st, x, z, y0, p.Width, p.Facing); return true;
                case "stool": Stool(l, st, x, z, y0); return true;
                case "barrel": Barrels(l, st, x, z, y0, p.Width > 0 ? p.Width : 0.33, p.High > 0 ? p.High : 0.95, Math.Max(1, p.Count), p.Of == "lying", p.AlongX, seed); return true;
                case "vat": Vat(l, st, x, z, y0, p.Width > 0 ? p.Width : 0.8, p.High > 0 ? p.High : 1.0); return true;
                case "sacks": Sacks(l, st, x, z, y0, Math.Max(1, p.Count), seed); return true;
                case "cloak": for (int i = 0; i < Math.Max(1, p.Count); i++) Cloak(l, st, x, z, y0, p.Facing, 0.55 * (i - (Math.Max(1, p.Count) - 1) / 2.0), seed + i * 5); return true;
                case "pikes": Pikes(l, st, x, z, y0, p.Facing, Math.Max(1, p.Count), p.High > 0 ? p.High : 2.3, seed); return true;
                case "strewn": Strewn(l, st, x - hx, x + hx, z - hz, z + hz, y0, seed); return true;
                case "straw":
                    // (a plank bed's straw: a thin tick over the boards, never over two fingers thick so that it does not cover the man lying on it, a little more under his head at the north end)
                    Box(l, st.Straw, x - hx + 0.03, x + hx - 0.03, y0, y0 + 0.03, z - hz + 0.03, z + hz - 0.03, 0.8, true, false);
                    l.M.Lump(st.Straw, l.A(x, y0 + 0.012, z + hz - 0.3), new P3(Math.Max(0.15, hx - 0.12), 0.036, 0.2), 0, 0.25, 0, seed, 0, 8, 2, null, 0, 0.55, true);
                    return true;
                case "strawheap": l.M.Lump(st.Straw, l.A(x, y0 - 0.02, z), new P3(Math.Max(0.3, hx), p.High > 0 ? p.High : 0.3, Math.Max(0.3, hz)), 0, 0.3, 0, seed, 0, 9, 3, null, 0, 0.55, true); return true;
                case "beams": Beams(l, st, x - hx, x + hx, z - hz, z + hz, y0, p.AlongX, p.Width > 0 ? p.Width : 0.9); return true;
                case "hanging": Hanging(l, st, p.Of == "blue" ? st.HangingBlue : p.Of == "pale" ? st.Blanket : st.Hanging, x, z, y0, y1, p.Width, p.Facing); return true;
                case "candlebeam": CandleBeam(l, st, x, z, y0, y1); return true;
                case "lamp": Lamp(l, st, x, z, y0); return true;
                case "candle": if (p.Of == "end") CandleEnd(l, st, l.A(x, y0, z), seed); else Candle(l, st, l.A(x, y0, z)); return true;
                case "lectern": Lectern(l, st, x, z, y0, p.Facing); return true;
                case "notice": Notice(l, st, x, z, y0, p.Facing, p.Lit > 0, seed); return true;
                case "tallies": Tallies(l, st, x, z, y0, p.Facing, p.Width > 0 ? p.Width : 1.2, p.Count > 0 ? p.Count : 6); return true;
                case "scratch": Scratch(l, st, x, z, y0, p.Facing, p.Width > 0 ? p.Width : 0.6); return true;
                case "tomb": Tomb(l, st, x, z, y0, p.Facing, p.Width > 0 ? p.Width : 2.1, p.Lit > 0); return true;
                case "hearthgear": HearthGear(l, st, x, z, y0, p.Width, p.Facing, p.Lit > 0); return true;
                case "crocks": Crocks(l, st, x, z, y0, Math.Max(1, p.Count), seed); return true;
                case "bucket": Bucket(l, st, x, z, y0); return true;
                case "desk": Desk(l, st, x, z, y0, p.Facing); return true;
                case "trough": Trough(l, st, x - hx, x + hx, z - hz, z + hz, y0); return true;
                case "ringbolt": RingBolt(l, st, x, z, y0, p.Facing, seed); return true;
                case "hams": Hams(l, st, x, z, y0, Math.Max(1, p.Count), p.AlongX, seed); return true;
                case "shelf": Shelf(l, st, x, z, y0, p.Width, p.Facing, seed); return true;
                case "peats": Peats(l, st, x - hx, x + hx, y0, y1 > y0 ? y1 : y0 + 0.9, z - hz, z + hz); return true;
                case "logs": Logs(l, st, x - hx, x + hx, y0, y1 > y0 ? y1 : y0 + 0.6, z - hz, z + hz); return true;
                default: return false;
            }
        }

        // A whole box in a face's frame (Face.Block leaves the back in the wall).
        private static void FBox(Face f, string surface, double u0, double u1, double v0, double v1, double w0, double w1, double shade = 1)
        {
            f.Block(surface, u0, u1, v0, v1, w0, w1, shade);
            f.L.M.Quad(surface, f.P(u0, v0, w0), f.P(u1, v0, w0), f.P(u1, v1, w0), f.P(u0, v1, w0), -f.Out, shade * 0.9, shade * 0.9, u0, v0);
        }

        /// <summary>
        /// A kist. The great one is oak bound in iron: three straps over a lid of three boards, a lock plate, on short feet (what the house's best
        /// room keeps locked); <paramref name="plain"/>: a soldier's own, smaller, bare boards.
        /// </summary>
        private static void Chest(Lay l, ScotsStyle st, double x, double z, double y, double facing, bool plain)
        {
            var f = new Face(l, x, y, z, facing);
            if (plain)
            {
                FBox(f, st.Timber, -0.42, 0.42, 0.03, 0.4, -0.21, 0.21, 0.9);
                FBox(f, st.Timber, -0.44, 0.44, 0.4, 0.44, -0.23, 0.23, 1);
                return;
            }
            foreach (int s in new[] { -1, 1 }) FBox(f, st.Timber, s * 0.56 - 0.05, s * 0.56 + 0.05, 0, 0.09, -0.27, 0.27, 0.7);
            FBox(f, st.Timber, -0.62, 0.62, 0.08, 0.5, -0.3, 0.3, 0.9);
            FBox(f, st.Timber, -0.64, 0.64, 0.5, 0.56, -0.32, 0.32, 1);
            FBox(f, st.Timber, -0.64, 0.64, 0.56, 0.62, -0.25, 0.25, 1);
            FBox(f, st.Timber, -0.64, 0.64, 0.62, 0.655, -0.15, 0.15, 1);
            foreach (double u in new[] { -0.44, 0.0, 0.44 })
            {
                FBox(f, st.Iron, u - 0.03, u + 0.03, 0.08, 0.565, -0.31, 0.31);
                FBox(f, st.Iron, u - 0.03, u + 0.03, 0.565, 0.625, -0.26, 0.26);
                FBox(f, st.Iron, u - 0.03, u + 0.03, 0.625, 0.662, -0.16, 0.16);
            }
            f.Block(st.Iron, -0.08, 0.08, 0.3, 0.47, 0.3, 0.318);
            foreach (int s in new[] { -1, 1 }) l.M.Pole(st.Iron, f.P(s * 0.635, 0.36, -0.1), f.P(s * 0.635, 0.36, 0.1), 0.012, 0.012, 4);
        }

        /// <summary>A stain down a wall's face from a window's sill: what was poured out there night after night, narrow at the sill and spreading as it runs.</summary>
        private static void Stain(Lay l, ScotsStyle st, double x, double z, double y0, double y1, double width, double facing)
        {
            var f = new Face(l, x, y0, z, facing);
            double h = y1 - y0, w = width / 2;
            int n = 8, seed = (int)Math.Floor(x * 3 + z * 5);
            for (int i = 0; i < n; i++)
            {
                double t0 = (double)i / n, t1 = (double)(i + 1) / n;
                // (from the foot up: wide and faint below, narrow and dark at the sill)
                double wa = w * (1 - 0.65 * t0) * (0.85 + 0.3 * TownMesh.Hash(i, 1, seed)), wb = w * (1 - 0.65 * t1) * (0.85 + 0.3 * TownMesh.Hash(i + 1, 1, seed));
                double da = w * 0.3 * (TownMesh.Hash(i, 2, seed) - 0.5), db = w * 0.3 * (TownMesh.Hash(i + 1, 2, seed) - 0.5);
                double tone = 0.55 + 0.45 * t0;
                l.M.Quad(st.Stain, f.P(da - wa, h * t0, 0.05), f.P(da + wa, h * t0, 0.05), f.P(db + wb, h * t1, 0.05), f.P(db - wb, h * t1, 0.05), f.Out, tone, tone, 0, h * t0);
            }
        }

        /// <summary>Two of a window's stanchions worked bright by hands, over the window's own iron (the same places as Window's bars).</summary>
        private static void WornBars(Lay l, ScotsStyle st, double x, double z, double y0, double y1, double width, double facing)
        {
            var f = new Face(l, x, y0, z, facing);
            double w = width / 2, h = y1 - y0;
            int bars = Math.Max(1, (int)Math.Round(width / 0.22) - 1), first = Math.Max(1, bars / 2);
            for (int i = first; i <= Math.Min(bars, first + 1); i++)
            {
                double u = -w + width * i / (bars + 1);
                l.M.Pole(st.Bright, f.P(u, h * 0.3, 0.012), f.P(u, h * 0.5 - 0.012, 0.012), 0.0135, 0.0135, 5);
                l.M.Pole(st.Bright, f.P(u, h * 0.5 + 0.012, 0.012), f.P(u, h * 0.68, 0.012), 0.0135, 0.0135, 5);
            }
        }

        /// <summary>
        /// A cope round an opening in the ground and the lining of the opening's sides: each of <paramref name="segs"/> is a stretch of the opening's
        /// edge (x, z, x, z by turns), the opening on its left hand. Kerb stones lie on the ground's side, <paramref name="high"/> proud (a man
        /// steps over them); dressed stone lines the side for <paramref name="depth"/> down.
        /// </summary>
        private static void Coping(Lay l, ScotsStyle st, double[] segs, double y, double high, double width, double depth)
        {
            TownMesh m = l.M;
            for (int i = 0; segs != null && i + 3 < segs.Length; i += 4)
            {
                double ax = segs[i], az = segs[i + 1], bx = segs[i + 2], bz = segs[i + 3], len = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                if (len < 1e-6) continue;
                double dx = (bx - ax) / len, dz = (bz - az) / len, gx = dz, gz = -dx;      // (the ground's side: the right hand)
                // (mitred to its neighbours: where the edge turns round the opening the kerb's outer side runs on a kerb's width, where it turns back it stops short)
                double before = 0, after = 0;
                for (int j = 0; j + 3 < segs.Length; j += 4)
                {
                    double ox = segs[j + 2] - segs[j], oz = segs[j + 3] - segs[j + 1];
                    if (Math.Abs(segs[j] - bx) < 1e-6 && Math.Abs(segs[j + 1] - bz) < 1e-6) after = Math.Sign(dx * oz - dz * ox);
                    if (Math.Abs(segs[j + 2] - ax) < 1e-6 && Math.Abs(segs[j + 3] - az) < 1e-6) before = Math.Sign(ox * dz - oz * dx);
                }
                double ex0 = ax - dx * width * before, ez0 = az - dz * width * before, ex1 = bx + dx * width * after, ez1 = bz + dz * width * after;
                double tone = 0.9 + 0.1 * TownMesh.Hash(i, 1, (int)Math.Floor(ax + az));
                m.Quad(st.Dressed, l.A(ax, y + high, az), l.A(bx, y + high, bz), l.A(ex1 + gx * width, y + high, ez1 + gz * width), l.A(ex0 + gx * width, y + high, ez0 + gz * width), P3.Up, tone, tone, ax + az, 0);
                m.Quad(st.Dressed, l.A(ex0 + gx * width, y, ez0 + gz * width), l.A(ex1 + gx * width, y, ez1 + gz * width), l.A(ex1 + gx * width, y + high, ez1 + gz * width), l.A(ex0 + gx * width, y + high, ez0 + gz * width), l.Way(gx, 0, gz), 0.8, 0.8, ax + az, 0);
                if (depth > 0)
                    m.Quad(st.Dressed, l.A(ax - gx * 0.02, y - depth, az - gz * 0.02), l.A(bx - gx * 0.02, y - depth, bz - gz * 0.02), l.A(bx - gx * 0.02, y + high, bz - gz * 0.02), l.A(ax - gx * 0.02, y + high, az - gz * 0.02), l.Way(-gx, 0, -gz), 0.55, 0.95, ax + az, y - depth);
            }
        }

        /// <summary>
        /// A round basin's cope and lining: kerb stones in a ring <paramref name="width"/> wide outside the radius, dressed stone down its side
        /// for <paramref name="depth"/>. <paramref name="gap"/> (x0, x1, z0, z1): where steps go down through the rim, no kerb.
        /// </summary>
        // (the ground cuts a round basin as boxes, their corners on the circle and the rock's steps up to 0.2 m inside it (make_dunnottar_palace.py
        // ring): the lining stands at r less that, before every step, so the wall is one curve and never further than the rule's 0.2 m from where
        // a man leans. gap: the first four numbers a rectangle where nothing is drawn (steps coming in through the kerb); each later four a door
        // in the lining, open up to `head`.)
        private static void RoundCope(Lay l, ScotsStyle st, double x, double z, double y, double r, double high, double width, double depth, double[] gap, double head)
        {
            TownMesh m = l.M;
            const int n = 96;
            const double inset = 0.2;
            for (int i = 0; i < n; i++)
            {
                double a0 = 2 * Math.PI * i / n, a1 = 2 * Math.PI * (i + 1) / n, am = (a0 + a1) / 2;
                double c0 = Math.Cos(a0), s0 = Math.Sin(a0), c1 = Math.Cos(a1), s1 = Math.Sin(a1), mx = x + Math.Cos(am) * r, mz = z + Math.Sin(am) * r;
                if (gap != null && gap.Length >= 4 && mx > gap[0] && mx < gap[1] && mz > gap[2] && mz < gap[3]) continue;
                bool door = false;
                for (int g = 4; gap != null && g + 3 < gap.Length; g += 4) door |= mx > gap[g] && mx < gap[g + 1] && mz > gap[g + 2] && mz < gap[g + 3];
                double tone = 0.88 + 0.12 * TownMesh.Hash(i / 2, 1, (int)Math.Floor(x + z)), ro = r + width, ri = r - inset;
                P3 way = l.Way(Math.Cos(am), 0, Math.Sin(am));
                m.Quad(st.Dressed, l.A(x + c0 * ri, y + high, z + s0 * ri), l.A(x + c1 * ri, y + high, z + s1 * ri), l.A(x + c1 * ro, y + high, z + s1 * ro), l.A(x + c0 * ro, y + high, z + s0 * ro), P3.Up, tone, tone, a0 * r, 0);
                m.Quad(st.Dressed, l.A(x + c0 * ro, y, z + s0 * ro), l.A(x + c1 * ro, y, z + s1 * ro), l.A(x + c1 * ro, y + high, z + s1 * ro), l.A(x + c0 * ro, y + high, z + s0 * ro), way, 0.8, 0.8, a0 * r, 0);
                double foot = door && head > y - depth ? head : y - depth;
                if (depth > 0) m.Quad(st.Dressed, l.A(x + c0 * ri, foot, z + s0 * ri), l.A(x + c1 * ri, foot, z + s1 * ri), l.A(x + c1 * ri, y + high, z + s1 * ri), l.A(x + c0 * ri, y + high, z + s0 * ri), -way, 0.55, 0.95, a0 * r, foot);
            }
        }

        /// <summary>
        /// A door's threshold stone, through the wall and a foot out of it. <paramref name="worn"/>: its middle trodden hollow and dark, and the
        /// wall over the lintel (at <paramref name="lintel"/>) black with a lamp's smoke: the one door of a row that is used every night.
        /// </summary>
        private static void Threshold(Lay l, ScotsStyle st, double x, double z, double y, double lintel, double width, double facing, bool worn)
        {
            var f = new Face(l, x, y, z, facing);
            double w = width / 2;
            if (!worn) { f.Block(st.Dressed, -w, w, 0, 0.03, -0.9, 0.32); return; }
            f.Block(st.Dressed, -w, -0.3, 0, 0.03, -0.9, 0.32);
            f.Block(st.Dressed, 0.3, w, 0, 0.03, -0.9, 0.32);
            // the hollow: two slopes down to a dark middle
            TownMesh m = l.M;
            m.Quad(st.Dressed, f.P(-0.3, 0.03, -0.9), f.P(-0.08, 0.004, -0.9), f.P(-0.08, 0.004, 0.32), f.P(-0.3, 0.03, 0.32), P3.Up, 0.75, 0.75);
            m.Quad(st.Dressed, f.P(0.08, 0.004, -0.9), f.P(0.3, 0.03, -0.9), f.P(0.3, 0.03, 0.32), f.P(0.08, 0.004, 0.32), P3.Up, 0.75, 0.75);
            m.Quad(st.Dressed, f.P(-0.08, 0.004, -0.9), f.P(0.08, 0.004, -0.9), f.P(0.08, 0.004, 0.32), f.P(-0.08, 0.004, 0.32), P3.Up, 0.5, 0.5);
            m.Quad(st.Dressed, f.P(-0.3, 0, 0.32), f.P(0.3, 0, 0.32), f.P(0.3, 0.03, 0.32), f.P(-0.3, 0.03, 0.32), f.Out, 0.6, 0.6);
            if (lintel <= y) return;
            double h = lintel - y;
            // (the smoke is the wall's own stone gone dark, deepest on the lintel and thinning upward: a smudge, not a painted shape)
            string stone = Math.Abs(f.Nx) > 0.5 ? st.RubbleAcross : st.Rubble;
            f.Pane(st.Dressed, -w * 0.7, w * 0.7, h, h + 0.3, 0.046, 0.4);
            m.Quad(stone, f.P(-w * 0.85, h + 0.3, 0.008), f.P(w * 0.85, h + 0.3, 0.008), f.P(w * 0.45, h + 1.0, 0.008), f.P(-w * 0.5, h + 1.0, 0.008), f.Out, 0.4, 0.82, 0, h);
        }

        /// <summary>A sleeper's pallet: a sack of straw on the floor, a blanket thrown over most of it, a roll for the head.</summary>
        private static void Pallet(Lay l, ScotsStyle st, double x, double z, double y, bool alongX, int seed)
        {
            double hl = 0.95, hw = 0.36;
            double x0 = x - (alongX ? hl : hw), x1 = x + (alongX ? hl : hw), z0 = z - (alongX ? hw : hl), z1 = z + (alongX ? hw : hl);
            Box(l, st.Straw, x0, x1, y, y + 0.1, z0, z1, 0.8, true, false);
            double cut = 0.28 + 0.2 * TownMesh.Hash(seed, 1, 3);
            if (alongX) Box(l, st.Blanket, x0 + 2 * hl * cut, x1 + 0.02, y, y + 0.125, z0 - 0.03, z1 + 0.03, 0.85, true, false);
            else Box(l, st.Blanket, x0 - 0.03, x1 + 0.03, y, y + 0.125, z0 + 2 * hl * cut, z1 + 0.02, 0.85, true, false);
            P3 a = alongX ? l.A(x0 + 0.16, y + 0.15, z0 + 0.08) : l.A(x0 + 0.08, y + 0.15, z0 + 0.16), b = alongX ? l.A(x0 + 0.16, y + 0.15, z1 - 0.08) : l.A(x1 - 0.08, y + 0.15, z0 + 0.16);
            l.M.Pole(st.Canvas, a, b, 0.075, 0.075, 6, true);
        }

        /// <summary>
        /// A bedstead, its head at the wall's face it is given on, standing out from it. Plain: a boarded frame, a straw tick, a blanket.
        /// <paramref name="tester"/>: four posts and a roof of boards over it, a cloth behind the head and curtains drawn back at the head's posts.
        /// </summary>
        private static void Bed(Lay l, ScotsStyle st, double x, double z, double y, double facing, bool tester)
        {
            var f = new Face(l, x, y, z, facing);
            double w = tester ? 0.75 : 0.5, len = tester ? 2.05 : 1.9;
            FBox(f, st.Timber, -w, w, 0.22, 0.42, 0.04, len, 0.8);
            FBox(f, st.Blanket, -w + 0.04, w - 0.04, 0.42, 0.55, 0.08, len - 0.04, 0.9);
            FBox(f, tester ? st.Hanging : st.Canvas, -w + 0.02, w - 0.02, 0.5, 0.58, 0.55, len - 0.02, 0.95);
            l.M.Pole(st.Bone, f.P(-w + 0.12, 0.6, 0.28), f.P(w - 0.12, 0.6, 0.28), 0.09, 0.09, 6, true);
            FBox(f, st.Timber, -w, w, 0, tester ? 1.5 : 0.95, 0, 0.05, 0.9);
            FBox(f, st.Timber, -w, w, 0, 0.6, len, len + 0.05, 0.9);
            if (!tester) return;
            foreach (int s in new[] { -1, 1 })
            {
                l.M.Pole(st.Timber, f.P(s * w, 0, 0.03), f.P(s * w, 2.1, 0.03), 0.045, 0.04, 6);
                l.M.Pole(st.Timber, f.P(s * w, 0, len + 0.02), f.P(s * w, 2.1, len + 0.02), 0.045, 0.04, 6);
                // the valance along the side, and the curtain drawn back to the head's post
                l.M.Quad(st.Hanging, f.P(s * (w + 0.01), 1.82, 0), f.P(s * (w + 0.01), 1.82, len), f.P(s * (w + 0.01), 2.1, len), f.P(s * (w + 0.01), 2.1, 0), f.Along * s, 0.8, 0.9);
                l.M.Quad(st.Hanging, f.P(s * (w + 0.02), 0.3, 0.02), f.P(s * (w + 0.05), 0.3, 0.3), f.P(s * (w + 0.02), 1.85, 0.5), f.P(s * (w + 0.02), 1.85, 0.02), f.Along * s, 0.7, 0.9);
                l.M.Quad(st.Hanging, f.P(s * (w - 0.02), 0.3, 0.02), f.P(s * (w - 0.05), 0.3, 0.3), f.P(s * (w - 0.02), 1.85, 0.5), f.P(s * (w - 0.02), 1.85, 0.02), f.Along * -s, 0.6, 0.8);
            }
            FBox(f, st.Timber, -w - 0.04, w + 0.04, 2.1, 2.17, -0.01, len + 0.07, 0.85);
            l.M.Quad(st.Timber, f.P(-w, 2.095, 0), f.P(w, 2.095, 0), f.P(w, 2.095, len), f.P(-w, 2.095, len), -P3.Up, 0.6, 0.6);
            f.Pane(st.Hanging, -w, w, 1.5, 2.1, 0.055, 0.75);
            l.M.Quad(st.Hanging, f.P(-w, 1.82, len + 0.07), f.P(w, 1.82, len + 0.07), f.P(w, 2.1, len + 0.07), f.P(-w, 2.1, len + 0.07), f.Out, 0.8, 0.9);
        }

        /// <summary>A board on trestles: the board, and an A of two legs and a rail under each end (and the middle of a long one).</summary>
        private static void Trestle(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y)
        {
            bool alongX = x1 - x0 >= z1 - z0;
            Box(l, st.Cask, x0, x1, y + 0.72, y + 0.765, z0, z1, 0.9, true, true);
            double a0 = alongX ? x0 : z0, a1 = alongX ? x1 : z1, b0 = alongX ? z0 : x0, b1 = alongX ? z1 : x1, mid = (b0 + b1) / 2, half = (b1 - b0) / 2;
            Func<double, double, double, P3> at = (a, h, b) => alongX ? l.A(a, h, b) : l.A(b, h, a);
            int n = a1 - a0 > 3.2 ? 3 : 2;
            for (int i = 0; i < n; i++)
            {
                double a = a0 + 0.35 + (a1 - a0 - 0.7) * i / (n - 1);
                foreach (int s in new[] { -1, 1 }) l.M.Pole(st.Timber, at(a, y, mid + s * (half - 0.03)), at(a, y + 0.72, mid + s * half * 0.25), 0.03, 0.03, 4);
                l.M.Pole(st.Timber, at(a, y + 0.3, mid - half * 0.68), at(a, y + 0.3, mid + half * 0.68), 0.022, 0.022, 4);
            }
        }

        /// <summary>A form: a plank on two board legs.</summary>
        private static void Bench(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y)
        {
            bool alongX = x1 - x0 >= z1 - z0;
            Box(l, st.Timber, x0, x1, y + 0.4, y + 0.44, z0, z1, 0.9, true, true);
            foreach (double t in new[] { 0.12, 0.88 })
                if (alongX) Box(l, st.Timber, x0 + (x1 - x0) * t - 0.02, x0 + (x1 - x0) * t + 0.02, y, y + 0.4, z0 + 0.03, z1 - 0.03, 0.75, false, false);
                else Box(l, st.Timber, x0 + 0.03, x1 - 0.03, y, y + 0.4, z0 + (z1 - z0) * t - 0.02, z0 + (z1 - z0) * t + 0.02, 0.75, false, false);
        }

        /// <summary>A settle against a wall's face: a boarded seat with a high back and an arm at each end, to keep a draught off by a fire.</summary>
        private static void Settle(Lay l, ScotsStyle st, double x, double z, double y, double width, double facing)
        {
            var f = new Face(l, x, y, z, facing);
            double w = width / 2;
            FBox(f, st.Timber, -w, w, 0, 1.45, 0.01, 0.06, 0.85);
            FBox(f, st.Timber, -w, w, 0.1, 0.44, 0.06, 0.46, 0.8);
            foreach (int s in new[] { -1, 1 }) FBox(f, st.Timber, s * w - 0.025, s * w + 0.025, 0, 0.72, 0.06, 0.48, 0.9);
        }

        private static void Stool(Lay l, ScotsStyle st, double x, double z, double y)
        {
            l.M.Pole(st.Timber, l.A(x, y + 0.4, z), l.A(x, y + 0.44, z), 0.17, 0.17, 8, true);
            for (int i = 0; i < 3; i++)
            {
                double a = 2 * Math.PI * i / 3 + 0.4;
                l.M.Pole(st.Timber, l.A(x + Math.Cos(a) * 0.17, y, z + Math.Sin(a) * 0.17), l.A(x + Math.Cos(a) * 0.09, y + 0.4, z + Math.Sin(a) * 0.09), 0.02, 0.02, 4);
            }
        }

        // One cask between two points: staves bellied in the middle, hoops near each head.
        private static void Cask(Lay l, ScotsStyle st, P3 a, P3 b, double r, double shade)
        {
            double[] at = { 0, 0.22, 0.5, 0.78, 1 }, girth = { 0.82, 0.96, 1, 0.96, 0.82 };
            TownMesh m = l.M;
            P3 run = b - a;
            m.Pole(st.Cask, a + run * at[1], a, r * girth[1], r * girth[0], 10, true, shade);
            m.Pole(st.Cask, a + run * at[1], a + run * at[2], r * girth[1], r * girth[2], 10, false, shade);
            m.Pole(st.Cask, a + run * at[2], a + run * at[3], r * girth[2], r * girth[3], 10, false, shade);
            m.Pole(st.Cask, a + run * at[3], b, r * girth[3], r * girth[4], 10, true, shade);
            foreach (double t in new[] { 0.07, 0.26, 0.74, 0.93 })
            {
                double g = 0.82 + 0.18 * Math.Sin(Math.PI * t) + 0.012;
                m.Pole(st.Iron, a + run * (t - 0.02), a + run * (t + 0.02), r * g, r * g, 10);
            }
        }

        /// <summary>Casks: standing on their heads in a row, or (<paramref name="lying"/>) on their sides on two rails, as a cellar keeps them.</summary>
        private static void Barrels(Lay l, ScotsStyle st, double x, double z, double y, double r, double high, int count, bool lying, bool alongX, int seed)
        {
            for (int i = 0; i < count; i++)
            {
                double off = (i - (count - 1) / 2.0) * (r * 2 + 0.06), cx = x + (alongX ? off : 0), cz = z + (alongX ? 0 : off);
                double shade = 0.75 + 0.25 * TownMesh.Hash(i, 1, seed);
                if (!lying) { Cask(l, st, l.A(cx, y, cz), l.A(cx, y + high * (0.9 + 0.1 * TownMesh.Hash(i, 2, seed)), cz), r, shade); continue; }
                // (lying across the row: its heads to the room and the wall)
                double hl = high / 2;
                Cask(l, st, alongX ? l.A(cx, y + r + 0.14, cz - hl) : l.A(cx - hl, y + r + 0.14, cz), alongX ? l.A(cx, y + r + 0.14, cz + hl) : l.A(cx + hl, y + r + 0.14, cz), r, shade);
            }
            if (!lying) return;
            double reach = count * (r * 2 + 0.06) / 2 + 0.1;
            foreach (int s in new[] { -1, 1 })
                if (alongX) Box(l, st.Timber, x - reach, x + reach, y, y + 0.16, z + s * high * 0.3 - 0.06, z + s * high * 0.3 + 0.06, 0.8, true, false);
                else Box(l, st.Timber, x + s * high * 0.3 - 0.06, x + s * high * 0.3 + 0.06, y, y + 0.16, z - reach, z + reach, 0.8, true, false);
        }

        /// <summary>A brewer's tun: a wide open tub of staves, dark inside.</summary>
        private static void Vat(Lay l, ScotsStyle st, double x, double z, double y, double r, double high)
        {
            TownMesh m = l.M;
            m.Pole(st.Cask, l.A(x, y, z), l.A(x, y + high, z), r * 0.9, r, 14, false, 0.85);
            m.Pole(st.Dark, l.A(x, y + high * 0.8, z), l.A(x, y + high * 0.82, z), r * 0.97, r * 0.97, 14, true);
            foreach (double t in new[] { 0.15, 0.55, 0.92 }) m.Pole(st.Iron, l.A(x, y + high * t - 0.025, z), l.A(x, y + high * t + 0.025, z), r * (0.9 + 0.1 * t) + 0.012, r * (0.9 + 0.1 * t) + 0.014, 14);
        }

        /// <summary>Sacks of meal thrown down together: the first lie, the later ones on them.</summary>
        private static void Sacks(Lay l, ScotsStyle st, double x, double z, double y, int count, int seed)
        {
            for (int i = 0; i < count; i++)
            {
                int row = i < 3 ? 0 : 1;
                double d = row == 0 ? 0.34 * (i - 1) : 0.3 * (i - 3.5);
                l.M.Lump(st.Blanket, l.A(x + d, y + 0.17 + row * 0.27, z + 0.1 * (TownMesh.Hash(i, 2, seed) - 0.5)), new P3(0.2, 0.19, 0.36), 20 * (TownMesh.Hash(i, 3, seed) - 0.5), 0.12, 0, seed + i, 1, 7, 4, null, 0, 0.55, true);
            }
        }

        /// <summary>A wet cloak on its peg in a wall: heavy wool hanging in three folds, wider at its hem, a dark patch on the floor under it.</summary>
        private static void Cloak(Lay l, ScotsStyle st, double x, double z, double y, double facing, double along, int seed)
        {
            var f = new Face(l, x, y, z, facing);
            TownMesh m = l.M;
            double top = 1.72 + 0.08 * TownMesh.Hash(seed, 1, 7), hem = 0.45 + 0.25 * TownMesh.Hash(seed, 2, 7);
            m.Pole(st.Timber, f.P(along, top, 0), f.P(along, top + 0.03, 0.1), 0.013, 0.011, 4, true);
            double pick = TownMesh.Hash(seed, 3, 7);
            string cloth = pick < 0.45 ? st.Canvas : pick < 0.8 ? st.Blanket : st.HangingBlue;
            const int rows = 4, cols = 4;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    double t0 = (double)r / rows, t1 = (double)(r + 1) / rows;
                    Func<double, int, P3> at = (t, k) =>
                    {
                        double half = 0.06 + 0.22 * Math.Pow(t, 0.7), u = along + half * (2.0 * k / cols - 1), fold = (k % 2 == 0 ? 0.035 : 0.1) * (0.3 + 0.7 * t);
                        return f.P(u, top - (top - hem) * t, 0.03 + fold);
                    };
                    double tone = (c % 2 == 0 ? 0.6 : 0.85) * (0.8 + 0.2 * TownMesh.Hash(seed, c, r));
                    m.Quad(cloth, at(t1, c), at(t1, c + 1), at(t0, c + 1), at(t0, c), f.Out, tone, tone, c * 0.15, t0);
                }
            m.Lump(cloth, f.P(along, top - 0.04, 0.07), new P3(0.09, 0.1, 0.07), 0, 0.2, 0, seed, 1, 6, 3, null, 0, 0.55, true);
            m.Quad(st.Puddle, f.P(along - 0.22, 0.012, 0.02), f.P(along + 0.2, 0.012, 0.02), f.P(along + 0.14, 0.012, 0.36), f.P(along - 0.17, 0.012, 0.3), P3.Up);
        }

        /// <summary>Halberds leaned in a corner: ash staves, their heads against the wall.</summary>
        private static void Pikes(Lay l, ScotsStyle st, double x, double z, double y, double facing, int count, double length, int seed)
        {
            var f = new Face(l, x, y, z, facing);
            for (int i = 0; i < count; i++)
            {
                double u = 0.16 * (i - (count - 1) / 2.0), lean = 0.4 + 0.12 * TownMesh.Hash(i, 1, seed);
                P3 foot = f.P(u * 1.6, 0, lean), head = f.P(u, Math.Sqrt(Math.Max(0.01, length * length - lean * lean)), 0.02);
                l.M.Pole(st.Cask, foot, head, 0.017, 0.015, 5);
                l.M.Pole(st.Iron, head, head + (head - foot).Unit * 0.3, 0.02, 0.003, 4);
                l.M.Quad(st.Iron, head + f.Along * -0.09, head + f.Along * 0.07, head + f.Along * 0.05 + P3.Up * 0.16, head + f.Along * -0.05 + P3.Up * 0.14, f.Out);
            }
        }

        /// <summary>Straw strewn on a floor: a worn layer, thin toward the walls and thrown up in a few heaps.</summary>
        private static void Strewn(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y, int seed)
        {
            Top(l, st.Straw, x0 + 0.12, x1 - 0.12, y + 0.014, z0 + 0.12, z1 - 0.12);
            int n = Math.Max(3, (int)((x1 - x0) * (z1 - z0) / 3.5));
            for (int i = 0; i < n; i++)
            {
                double px = x0 + 0.3 + (x1 - x0 - 0.6) * TownMesh.Hash(i, 1, seed), pz = z0 + 0.3 + (z1 - z0 - 0.6) * TownMesh.Hash(i, 2, seed);
                // (the heaps lie toward the walls, where nobody treads)
                double edge = Math.Min(Math.Min(px - x0, x1 - px), Math.Min(pz - z0, z1 - pz)), high = edge < 0.7 ? 0.05 + 0.07 * TownMesh.Hash(i, 3, seed) : 0.03;
                l.M.Lump(st.Straw, l.A(px, y + 0.005, pz), new P3(0.3 + 0.3 * TownMesh.Hash(i, 4, seed), high, 0.25 + 0.3 * TownMesh.Hash(i, 5, seed)), 360 * TownMesh.Hash(i, 6, seed), 0.3, 0, seed + i, 0, 7, 2, null, 0, 0.55, true);
            }
        }

        /// <summary>A ceiling seen from under it: boards, and joists across the room every <paramref name="spacing"/> (running along x or z).</summary>
        private static void Beams(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y, bool alongX, double spacing)
        {
            l.M.Quad(st.Timber, l.A(x0, y - 0.006, z0), l.A(x1, y - 0.006, z0), l.A(x1, y - 0.006, z1), l.A(x0, y - 0.006, z1), -P3.Up, 0.6, 0.6, x0, z0);
            double across = alongX ? z1 - z0 : x1 - x0;
            int n = Math.Max(1, (int)Math.Round(across / spacing));
            for (int i = 0; i < n; i++)
            {
                double c = (alongX ? z0 : x0) + across * (i + 0.5) / n;
                if (alongX) Box(l, st.Timber, x0, x1, y - 0.2, y, c - 0.08, c + 0.08, 0.8, false, true);
                else Box(l, st.Timber, c - 0.08, c + 0.08, y - 0.2, y, z0, z1, 0.8, false, true);
            }
        }

        /// <summary>A hanging on a wall's face: cloth from a rod, falling in shallow folds, faded.</summary>
        private static void Hanging(Lay l, ScotsStyle st, string cloth, double x, double z, double y0, double y1, double width, double facing)
        {
            var f = new Face(l, x, y0, z, facing);
            double w = width / 2, h = y1 - y0;
            int folds = Math.Max(2, (int)Math.Round(width / 0.4));
            for (int i = 0; i < folds; i++)
            {
                double u0 = -w + width * i / folds, u1 = -w + width * (i + 1) / folds, wa = i % 2 == 0 ? 0.03 : 0.075, wb = i % 2 == 0 ? 0.075 : 0.03, tone = i % 2 == 0 ? 0.95 : 0.7;
                l.M.Quad(cloth, f.P(u0, 0, wa), f.P(u1, 0, wb), f.P(u1, h, wb * 0.7 + 0.01), f.P(u0, h, wa * 0.7 + 0.01), f.Out, tone * 0.8, tone, u0, 0);
            }
            l.M.Pole(st.Timber, f.P(-w - 0.08, h + 0.01, 0.05), f.P(w + 0.08, h + 0.01, 0.05), 0.016, 0.016, 5, true);
        }

        /// <summary>A candle-beam hung from a ceiling (<paramref name="ceiling"/>) over a floor: a cross of two laths on a chain, a candle at each end.</summary>
        private static void CandleBeam(Lay l, ScotsStyle st, double x, double z, double floor, double ceiling)
        {
            double y = Math.Min(ceiling - 0.4, floor + 2.45);
            TownMesh m = l.M;
            m.Pole(st.Iron, l.A(x, y + 0.03, z), l.A(x, ceiling, z), 0.008, 0.008, 4);
            Box(l, st.Timber, x - 0.42, x + 0.42, y, y + 0.035, z - 0.03, z + 0.03, 0.8, true, true);
            Box(l, st.Timber, x - 0.03, x + 0.03, y, y + 0.035, z - 0.42, z + 0.42, 0.8, true, true);
            foreach (int s in new[] { -1, 1 })
            {
                Candle(l, st, l.A(x + s * 0.38, y + 0.035, z));
                Candle(l, st, l.A(x, y + 0.035, z + s * 0.38));
            }
        }

        // A tallow candle standing at a point, alight.
        private static void Candle(Lay l, ScotsStyle st, P3 foot)
        {
            l.M.Pole(st.Bone, foot, foot + P3.Up * 0.11, 0.012, 0.011, 5, true, 0.9);
            l.M.Pole(st.Lit, foot + P3.Up * 0.115, foot + P3.Up * 0.16, 0.009, 0.002, 4);
        }

        // A candle burnt down and left: a stub in its spilt tallow, no flame.
        private static void CandleEnd(Lay l, ScotsStyle st, P3 foot, int seed)
        {
            double tall = 0.015 + 0.03 * TownMesh.Hash(seed, 1, 5);
            l.M.Pole(st.Bone, foot, foot + P3.Up * 0.004, 0.03 + 0.015 * TownMesh.Hash(seed, 2, 5), 0.024, 7, true, 0.85);
            l.M.Pole(st.Bone, foot, foot + P3.Up * tall, 0.013, 0.011, 5, true, 0.9);
            l.M.Pole(st.Dark, foot + P3.Up * tall, foot + P3.Up * (tall + 0.008), 0.002, 0.002, 3);
        }

        // A line drawn on a wall's face (chalk, a nail's scratch, ink on a sheet): a thin band from (u0, v0) to (u1, v1), `off` from the stone.
        private static void Stroke(Face f, string surface, double u0, double v0, double u1, double v1, double wide, double off, double shade = 1)
        {
            double du = u1 - u0, dv = v1 - v0, n = Math.Sqrt(du * du + dv * dv);
            if (n < 1e-6) return;
            double pu = -dv / n * wide / 2, pv = du / n * wide / 2;
            f.L.M.Quad(surface, f.P(u0 - pu, v0 - pv, off), f.P(u1 - pu, v1 - pv, off), f.P(u1 + pu, v1 + pv, off), f.P(u0 + pu, v0 + pv, off), f.Out, shade, shade);
        }

        // (u, v by turns: a line through them all)
        private static void Strokes(Face f, string surface, double wide, double off, double shade, double u, double v, double scale, params double[] uv)
        {
            for (int i = 0; i + 3 < uv.Length; i += 2) Stroke(f, surface, u + uv[i] * scale, v + uv[i + 1] * scale, u + uv[i + 2] * scale, v + uv[i + 3] * scale, wide, off, shade);
        }

        /// <summary>
        /// A reading desk against a wall, a book open on its slope and a rushlight burning in an iron holder at its head: the pale pages and
        /// the one flame are what the eye finds in a dark room. (<paramref name="x"/>, <paramref name="z"/>) on the wall's face at the floor.
        /// </summary>
        private static void Lectern(Lay l, ScotsStyle st, double x, double z, double y, double facing)
        {
            var f = new Face(l, x, y, z, facing);
            TownMesh m = l.M;
            FBox(f, st.Timber, -0.26, 0.26, 0, 0.05, 0.06, 0.56, 0.7);
            FBox(f, st.Timber, -0.055, 0.055, 0.05, 1.04, 0.24, 0.35, 0.8);
            // the slope: high at the wall, low toward the reader; a ledge at its foot holds the book
            P3 S(double u, double t, double up) => f.P(u, 1.24 - 0.22 * t + up, 0.1 + 0.42 * t);
            m.Quad(st.Timber, S(-0.3, 0, 0), S(0.3, 0, 0), S(0.3, 1, 0), S(-0.3, 1, 0), P3.Up, 0.85, 0.85);
            m.Quad(st.Timber, S(-0.3, 0, -0.03), S(0.3, 0, -0.03), S(0.3, 1, -0.03), S(-0.3, 1, -0.03), -P3.Up, 0.5, 0.5);
            m.Quad(st.Timber, S(-0.3, 1, -0.03), S(0.3, 1, -0.03), S(0.3, 1, 0.035), S(-0.3, 1, 0.035), f.Out, 0.75, 0.75);
            m.Quad(st.Timber, S(-0.3, 0, -0.03), S(0.3, 0, -0.03), S(0.3, 0, 0), S(-0.3, 0, 0), -f.Out, 0.6, 0.6);
            foreach (int k in new[] { -1, 1 }) m.Quad(st.Timber, S(k * 0.3, 0, -0.03), S(k * 0.3, 1, -0.03), S(k * 0.3, 1, 0), S(k * 0.3, 0, 0), f.Along * k, 0.7, 0.7);
            // the book: its boards, then two leaves a little raised at the gutter's sides, lines of writing, the margin's notes
            m.Quad(st.Hanging, S(-0.215, 0.14, 0.006), S(0.215, 0.14, 0.006), S(0.215, 0.94, 0.006), S(-0.215, 0.94, 0.006), P3.Up, 0.45, 0.45);
            foreach (int k in new[] { -1, 1 })
            {
                m.Quad(st.Bone, S(k * 0.004, 0.17, 0.014), S(k * 0.1, 0.17, 0.03), S(k * 0.1, 0.91, 0.03), S(k * 0.004, 0.91, 0.014), P3.Up, 1, 1);
                m.Quad(st.Bone, S(k * 0.1, 0.17, 0.03), S(k * 0.2, 0.17, 0.016), S(k * 0.2, 0.91, 0.016), S(k * 0.1, 0.91, 0.03), P3.Up, 0.95, 0.95);
                for (int i = 0; i < 9; i++)
                {
                    double t = 0.24 + 0.07 * i, a = k * 0.03, b = k * (0.15 - 0.02 * TownMesh.Hash(i, k + 2, 71));
                    m.Quad(st.Dark, S(a, t, 0.034), S(b, t, 0.034), S(b, t + 0.012, 0.034), S(a, t + 0.012, 0.034), P3.Up, 1, 1);
                    if (k == 1 && i % 2 == 0) m.Quad(st.Dark, S(0.165, t, 0.034), S(0.19, t, 0.034), S(0.19, t + 0.012, 0.034), S(0.165, t + 0.012, 0.034), P3.Up, 1, 1);
                }
            }
            // the rushlight: a rush in an iron nip on a stem at the desk's head
            m.Pole(st.Iron, S(0.27, 0.04, 0), S(0.27, 0.04, 0.16), 0.007, 0.006, 4);
            m.Pole(st.Bone, S(0.27, 0.04, 0.15), S(0.255, 0.02, 0.27), 0.004, 0.003, 4, false, 0.85);
            m.Pole(st.Lit, S(0.255, 0.02, 0.27), S(0.254, 0.02, 0.315), 0.008, 0.002, 4);
        }

        /// <summary>
        /// A written sheet nailed to a wall at reading height: pale on the stone, one corner curling off it, lines of a clerk's hand and a
        /// seal's red wax at its foot. <paramref name="lit"/>: a candle on an iron pricket in the wall beside it. (<paramref name="y"/>: its middle.)
        /// </summary>
        private static void Notice(Lay l, ScotsStyle st, double x, double z, double y, double facing, bool lit, int seed)
        {
            var f = new Face(l, x, y, z, facing);
            TownMesh m = l.M;
            const double w = 0.15, h = 0.21;
            m.Quad(st.Bone, f.P(-w, -h + 0.06, 0.005), f.P(w, -h + 0.06, 0.005), f.P(w, h, 0.005), f.P(-w, h, 0.005), f.Out, 0.95, 1);
            m.Quad(st.Bone, f.P(-w, -h, 0.005), f.P(w - 0.03, -h + 0.01, 0.035), f.P(w, -h + 0.06, 0.005), f.P(-w, -h + 0.06, 0.005), f.Out, 0.85, 0.95);
            m.Pole(st.Iron, f.P(0, h - 0.02, 0), f.P(0, h - 0.02, 0.012), 0.008, 0.008, 5, true);
            for (int i = 0; i < 8; i++)
            {
                double v = h - 0.07 - 0.036 * i;
                Stroke(f, st.Dark, -w + 0.025, v, w - 0.025 - 0.08 * (i == 7 ? 1 : 0.4 * TownMesh.Hash(i, 3, seed)), v, 0.009, 0.007);
            }
            m.Pole(st.Hanging, f.P(0.06, -h + 0.085, 0.005), f.P(0.06, -h + 0.085, 0.012), 0.026, 0.022, 8, true);
            if (!lit) return;
            m.Pole(st.Iron, f.P(0.34, -0.06, 0), f.P(0.34, -0.06, 0.13), 0.008, 0.007, 4);
            m.Pole(st.Iron, f.P(0.34, -0.065, 0.13), f.P(0.34, -0.055, 0.13), 0.03, 0.035, 7, true);
            Candle(l, st, f.P(0.34, -0.055, 0.13));
        }

        /// <summary>
        /// Chalk on a wall, a count kept by somebody who cannot write: row on row a bell and then by turns a wave and bare stones, and by every
        /// second row of stones a small bowl. <paramref name="width"/> across, its foot at <paramref name="y"/>, large enough to read from a
        /// pace and a half.
        /// </summary>
        private static void Tallies(Lay l, ScotsStyle st, double x, double z, double y, double facing, double width, int rows)
        {
            var f = new Face(l, x, y, z, facing);
            double k = width / 1.2, row = 0.19 * k, wide = 0.014 * k, off = 0.012;
            for (int r = 0; r < rows; r++)
            {
                double v = (rows - 1 - r) * row + 0.02 * k * (TownMesh.Hash(r, 1, 33) - 0.5), u = -0.52 * k + 0.02 * k * TownMesh.Hash(r, 2, 33);
                double shade = 0.8 + 0.2 * TownMesh.Hash(r, 3, 33);
                // the bell: its two sides, its lip, the clapper under it
                Strokes(f, st.Bone, wide, off, shade, u, v, k, -0.06, 0.02, -0.045, 0.09, -0.015, 0.13, 0.015, 0.13, 0.045, 0.09, 0.06, 0.02, -0.06, 0.02);
                Stroke(f, st.Bone, u, v + 0.02 * k, u, v - 0.012 * k, wide, off, shade);
                if (r % 2 == 0)
                    Strokes(f, st.Bone, wide, off, shade, u + 0.2 * k, v, k, 0, 0.03, 0.06, 0.1, 0.12, 0.03, 0.18, 0.1, 0.24, 0.03, 0.3, 0.1, 0.36, 0.03, 0.42, 0.1, 0.48, 0.03);
                else
                {
                    for (int i = 0; i < 5; i++)
                    {
                        double su = u + (0.22 + 0.105 * i) * k, sv = v + (0.02 + 0.03 * TownMesh.Hash(r, i, 35)) * k;
                        Strokes(f, st.Bone, wide, off, shade, su, sv, k, 0, 0, 0.012, 0.04, 0.05, 0.045, 0.07, 0, 0, 0);
                    }
                    if (r / 2 % 2 == 0) Strokes(f, st.Bone, wide, off, shade, u + 0.86 * k, v, k, 0, 0.09, 0.02, 0.03, 0.05, 0.012, 0.09, 0.012, 0.12, 0.03, 0.14, 0.09, 0, 0.09);
                }
            }
        }

        /// <summary>
        /// Scratched low on a wall with a nail: a boat and two men of one size in it, the scratches pale on the dark stone.
        /// <paramref name="width"/> across, its foot at <paramref name="y"/>.
        /// </summary>
        private static void Scratch(Lay l, ScotsStyle st, double x, double z, double y, double facing, double width)
        {
            var f = new Face(l, x, y, z, facing);
            double k = width / 0.6, wide = 0.009 * k, off = 0.006;
            Strokes(f, st.Bright, wide, off, 1, 0, 0, k, -0.3, 0.13, -0.2, 0.03, 0.2, 0.03, 0.3, 0.13, -0.3, 0.13);
            Strokes(f, st.Bright, wide, off, 0.9, 0, 0, k, -0.24, -0.02, -0.12, 0.0, 0.0, -0.02, 0.12, 0.0, 0.24, -0.02);
            foreach (int s in new[] { -1, 1 })
            {
                double u = s * 0.09 * k;
                Stroke(f, st.Bright, u, 0.13 * k, u, 0.3 * k, wide, off);
                Stroke(f, st.Bright, u - 0.055 * k, 0.24 * k, u + 0.055 * k, 0.24 * k, wide, off);
                Strokes(f, st.Bright, wide, off, 1, u, 0.3 * k, k, 0, 0, -0.025, 0.03, 0, 0.06, 0.025, 0.03, 0, 0);
            }
        }

        /// <summary>
        /// An old chest tomb against a wall: a dressed chest with sunk panels, a heavy slab over it with a long cross cut in relief, and
        /// (<paramref name="lit"/>) a horn lamp alight on a foot stone before it.
        /// </summary>
        private static void Tomb(Lay l, ScotsStyle st, double x, double z, double y, double facing, double width, bool lit)
        {
            var f = new Face(l, x, y, z, facing);
            TownMesh m = l.M;
            double w = width / 2;
            FBox(f, st.Dressed, -w + 0.06, w - 0.06, 0, 0.62, 0, 0.8, 0.8);
            FBox(f, st.Dressed, -w, w, 0.62, 0.73, 0, 0.87, 0.95);
            for (int i = 0; i < 3; i++)
            {
                double u0 = -w + 0.16 + (width - 0.32) * i / 3 + 0.05, u1 = -w + 0.16 + (width - 0.32) * (i + 1) / 3 - 0.05;
                m.Quad(st.Dressed, f.P(u0, 0.1, 0.802), f.P(u1, 0.1, 0.802), f.P(u1, 0.54, 0.802), f.P(u0, 0.54, 0.802), f.Out, 0.5, 0.62);
            }
            FBox(f, st.Dressed, -w + 0.25, w - 0.25, 0.73, 0.755, 0.4, 0.47, 1);
            FBox(f, st.Dressed, -w + 0.5, -w + 0.57, 0.73, 0.755, 0.24, 0.63, 1);
            if (!lit) return;
            FBox(f, st.Dressed, -0.17, 0.17, 0, 0.22, 1.02, 1.36, 0.85);
            Lamp(l, st, x + f.Nx * 1.19, z + f.Nz * 1.19, y + 0.22);
        }

        /// <summary>A horn lantern standing on a sill or a board: an iron foot and cap, the horn alight between them, a ring to carry it.</summary>
        private static void Lamp(Lay l, ScotsStyle st, double x, double z, double y)
        {
            TownMesh m = l.M;
            m.Pole(st.Iron, l.A(x, y, z), l.A(x, y + 0.03, z), 0.075, 0.075, 8, true);
            m.Pole(st.Lit, l.A(x, y + 0.03, z), l.A(x, y + 0.22, z), 0.062, 0.062, 8);
            m.Pole(st.Iron, l.A(x, y + 0.22, z), l.A(x, y + 0.3, z), 0.072, 0.02, 8, true);
            for (int i = 0; i < 4; i++)
            {
                double a = Math.PI / 2 * i + 0.4;
                m.Pole(st.Iron, l.A(x + Math.Cos(a) * 0.064, y + 0.03, z + Math.Sin(a) * 0.064), l.A(x + Math.Cos(a) * 0.064, y + 0.22, z + Math.Sin(a) * 0.064), 0.006, 0.006, 4);
            }
        }

        /// <summary>
        /// A kitchen hearth's irons, before its mouth on a wall's face: two firedogs and the spit on them, the crane's arm and the pot hung from it,
        /// and when <paramref name="lit"/> the fire's bed between the dogs.
        /// </summary>
        private static void HearthGear(Lay l, ScotsStyle st, double x, double z, double y, double width, double facing, bool lit)
        {
            var f = new Face(l, x, y, z, facing);
            TownMesh m = l.M;
            double w = Math.Max(0.6, width / 2 - 0.45);
            foreach (int s in new[] { -1, 1 })
            {
                FBox(f, st.Iron, s * w - 0.02, s * w + 0.02, 0, 0.06, 0.1, 0.75);
                m.Pole(st.Iron, f.P(s * w, 0, 0.72), f.P(s * w, 0.62, 0.72), 0.018, 0.014, 5, true);
                m.Pole(st.Iron, f.P(s * w, 0.55, 0.72), f.P(s * w, 0.55, 0.62), 0.008, 0.008, 4);
            }
            m.Pole(st.Iron, f.P(-w - 0.5, 0.56, 0.66), f.P(w + 0.25, 0.56, 0.66), 0.011, 0.011, 5, true);
            m.Lump(st.Crock, f.P(0.1, 0.56, 0.66), new P3(0.3, 0.11, 0.13), facing * 180 / Math.PI, 0.25, 0, 7, 1, 7, 4, null, 0, 0.55, true);
            // the crane, hinged at the mouth's side, its arm swung over the fire; the pot on its chain
            double cu = -width / 2 + 0.12;
            m.Pole(st.Iron, f.P(cu, 0, 0.1), f.P(cu, 1.35, 0.1), 0.02, 0.02, 5, true);
            m.Pole(st.Iron, f.P(cu, 1.3, 0.1), f.P(cu + 0.95, 1.3, 0.3), 0.015, 0.015, 5, true);
            m.Pole(st.Iron, f.P(cu, 0.85, 0.1), f.P(cu + 0.6, 1.3, 0.22), 0.01, 0.01, 4);
            m.Pole(st.Iron, f.P(cu + 0.9, 1.3, 0.29), f.P(cu + 0.9, 0.78, 0.29), 0.007, 0.007, 4);
            m.Lump(st.Iron, f.P(cu + 0.9, 0.58, 0.29), new P3(0.21, 0.2, 0.21), 0, 0.05, 0, 3, 1, 9, 5, null, 0, 0.55, true);
            if (!lit) return;
            f.Block(st.Ember, -w + 0.1, w - 0.1, 0.02, 0.1, 0.08, 0.5);
            for (int i = 0; i < 4; i++)
                m.Pole(st.Charred, f.P(-w + 0.2 + 0.1 * i, 0.1 + 0.03 * (i % 2), 0.12), f.P(w - 0.35 + 0.08 * i, 0.14, 0.42 - 0.07 * i), 0.05, 0.04, 5, true);
        }

        /// <summary>Crocks, bowls and a jug standing together on a board or a floor.</summary>
        private static void Crocks(Lay l, ScotsStyle st, double x, double z, double y, int count, int seed)
        {
            TownMesh m = l.M;
            for (int i = 0; i < count; i++)
            {
                double px = x + 0.26 * (i - (count - 1) / 2.0) + 0.05 * (TownMesh.Hash(i, 1, seed) - 0.5), pz = z + 0.12 * (TownMesh.Hash(i, 2, seed) - 0.5), k = TownMesh.Hash(i, 3, seed);
                if (k < 0.4) { m.Pole(st.Timber, l.A(px, y, pz), l.A(px, y + 0.06, pz), 0.05, 0.1, 8); m.Pole(st.Dark, l.A(px, y + 0.045, pz), l.A(px, y + 0.05, pz), 0.088, 0.088, 8, true); }
                else if (k < 0.75) m.Lump(st.Crock, l.A(px, y + 0.11, pz), new P3(0.09, 0.11, 0.09), 0, 0.05, 0, seed + i, 1, 8, 4, null, 0, 0.55, true);
                else { m.Pole(st.Crock, l.A(px, y, pz), l.A(px, y + 0.16, pz), 0.07, 0.055, 8); m.Pole(st.Crock, l.A(px, y + 0.16, pz), l.A(px, y + 0.24, pz), 0.04, 0.045, 8, true); }
            }
        }

        private static void Bucket(Lay l, ScotsStyle st, double x, double z, double y)
        {
            TownMesh m = l.M;
            m.Pole(st.Cask, l.A(x, y, z), l.A(x, y + 0.3, z), 0.13, 0.16, 9, false, 0.85);
            m.Pole(st.Dark, l.A(x, y + 0.24, z), l.A(x, y + 0.25, z), 0.15, 0.15, 9, true);
            foreach (double t in new[] { 0.06, 0.24 }) m.Pole(st.Iron, l.A(x, y + t - 0.012, z), l.A(x, y + t + 0.012, z), 0.135 + 0.1 * t, 0.137 + 0.1 * t, 9);
        }

        /// <summary>A clerk's desk against a wall's face: a sloped board on a boxed stand, the roll open on it, an inkhorn, a candle.</summary>
        private static void Desk(Lay l, ScotsStyle st, double x, double z, double y, double facing)
        {
            var f = new Face(l, x, y, z, facing);
            TownMesh m = l.M;
            FBox(f, st.Timber, -0.5, 0.5, 0, 0.78, 0.02, 0.5, 0.8);
            m.Quad(st.Cask, f.P(-0.55, 0.92, 0.0), f.P(0.55, 0.92, 0.0), f.P(0.55, 0.79, 0.58), f.P(-0.55, 0.79, 0.58), P3.Up, 0.9, 0.9);
            m.Quad(st.Cask, f.P(-0.55, 0.76, 0.58), f.P(0.55, 0.76, 0.58), f.P(0.55, 0.79, 0.58), f.P(-0.55, 0.79, 0.58), f.Out, 0.7, 0.7);
            foreach (int s in new[] { -1, 1 }) m.Tri(st.Timber, f.P(s * 0.55, 0.78, 0), f.P(s * 0.55, 0.92, 0), f.P(s * 0.55, 0.78, 0.58), f.Along * s, 0.8);
            // the roll: a long sheet run down the board and over its edge
            m.Quad(st.Bone, f.P(-0.32, 0.912, 0.06), f.P(0.06, 0.912, 0.06), f.P(0.06, 0.797, 0.57), f.P(-0.32, 0.797, 0.57), P3.Up);
            m.Quad(st.Bone, f.P(-0.32, 0.797, 0.585), f.P(0.06, 0.797, 0.585), f.P(0.06, 0.5, 0.6), f.P(-0.32, 0.5, 0.6), f.Out, 0.8, 0.95);
            m.Pole(st.Bone, f.P(-0.34, 0.925, 0.05), f.P(0.08, 0.925, 0.05), 0.02, 0.02, 6, true);
            m.Pole(st.Iron, f.P(0.3, 0.86, 0.3), f.P(0.3, 0.91, 0.3), 0.025, 0.02, 6, true);
            Candle(l, st, f.P(0.43, 0.9, 0.1));
        }

        /// <summary>A stone trough: one hollowed block, water standing in it.</summary>
        private static void Trough(Lay l, ScotsStyle st, double x0, double x1, double z0, double z1, double y)
        {
            Box(l, st.Dressed, x0, x1, y, y + 0.5, z0, z1, 0.8, true, false);
            Top(l, st.Puddle, x0 + 0.1, x1 - 0.1, y + 0.505, z0 + 0.1, z1 - 0.1);
        }

        /// <summary>A ring bolt leaded into a wall's face and a few links hanging from it.</summary>
        private static void RingBolt(Lay l, ScotsStyle st, double x, double z, double y, double facing, int seed)
        {
            var f = new Face(l, x, y, z, facing);
            TownMesh m = l.M;
            m.Pole(st.Iron, f.P(0, 0, 0), f.P(0, 0, 0.05), 0.014, 0.014, 4, true);
            int n = 7;
            for (int i = 0; i < n; i++)
            {
                double a0 = 2 * Math.PI * i / n, a1 = 2 * Math.PI * (i + 1) / n;
                m.Pole(st.Iron, f.P(Math.Sin(a0) * 0.055, -0.055 + Math.Cos(a0) * 0.055, 0.05), f.P(Math.Sin(a1) * 0.055, -0.055 + Math.Cos(a1) * 0.055, 0.05), 0.008, 0.008, 4);
            }
            int links = 5 + (int)(4 * TownMesh.Hash(seed, 1, 9));
            for (int i = 0; i < links; i++)
                m.Pole(st.Iron, f.P(i % 2 == 0 ? -0.012 : 0.012, -0.11 - 0.07 * i, 0.04), f.P(i % 2 == 0 ? 0.012 : -0.012, -0.11 - 0.07 * (i + 1), 0.04), 0.009, 0.009, 4);
        }

        /// <summary>What hangs from a kitchen's vault out of the rats' reach: a few flitches and bunches on their cords, in a row.</summary>
        private static void Hams(Lay l, ScotsStyle st, double x, double z, double top, int count, bool alongX, int seed)
        {
            for (int i = 0; i < count; i++)
            {
                double off = 0.55 * (i - (count - 1) / 2.0), px = x + (alongX ? off : 0), pz = z + (alongX ? 0 : off), drop = 0.5 + 0.35 * TownMesh.Hash(i, 1, seed);
                l.M.Pole(st.Rope, l.A(px, top, pz), l.A(px, top - drop, pz), 0.006, 0.006, 4);
                if (TownMesh.Hash(i, 2, seed) < 0.55) l.M.Lump(st.Crock, l.A(px, top - drop - 0.17, pz), new P3(0.1, 0.19, 0.075), 360 * TownMesh.Hash(i, 3, seed), 0.15, 0, seed + i, 1, 7, 4, null, 0, 0.55, true);
                else l.M.Lump(st.Straw, l.A(px, top - drop - 0.14, pz), new P3(0.09, 0.16, 0.09), 0, 0.3, 0, seed + i, 1, 6, 3, null, 0, 0.55, true);
            }
        }

        /// <summary>A shelf on a wall's face, crocks on it.</summary>
        private static void Shelf(Lay l, ScotsStyle st, double x, double z, double y, double width, double facing, int seed)
        {
            var f = new Face(l, x, y, z, facing);
            f.Block(st.Timber, -width / 2, width / 2, 0, 0.035, 0, 0.26, 0.85);
            foreach (int s in new[] { -1, 1 }) l.M.Tri(st.Timber, f.P(s * width * 0.4, 0, 0), f.P(s * width * 0.4, 0, 0.22), f.P(s * width * 0.4, -0.2, 0), f.Along * s, 0.7);
            int n = Math.Max(2, (int)(width / 0.3));
            for (int i = 0; i < n; i++)
            {
                P3 at = f.P(-width / 2 + width * (i + 0.5) / n, 0.035, 0.13);
                double k = TownMesh.Hash(i, 1, seed);
                if (k < 0.3) continue;
                if (k < 0.65) l.M.Lump(st.Crock, at + P3.Up * 0.1, new P3(0.08, 0.1, 0.08), 0, 0.05, 0, seed + i, 1, 8, 4, null, 0, 0.55, true);
                else { l.M.Pole(st.Bone, at, at + P3.Up * 0.02, 0.1, 0.11, 8); l.M.Pole(st.Dark, at + P3.Up * 0.018, at + P3.Up * 0.02, 0.1, 0.1, 8, true); }
            }
        }
    }
}
