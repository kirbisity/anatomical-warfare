using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The kit's Jiangnan pieces (12-22, against the Nanxun and Zhejiang photographs in aw-reference-images): row houses with their ridge along the street, lime walls stepped over the
    /// roofs in horse-head gables, a pent roof over the shopfronts; a hump bridge and a slab one, quays with moss at the water line, a lane's brick gate, boats, willows, a lamp post, a
    /// door lion. Each stands alone and takes its sizes, so any water town may use them.
    /// </summary>
    public static partial class GiwaKit
    {
        /// <summary>
        /// A plain roof of two slopes, its ridge along local x whatever the plan (a street's row), hollow, its gables closed in the wall's own plaster. <paramref name="plate"/>: the wall's
        /// head; <paramref name="verge"/>: how far the tiles run past the end walls. Returns the ridge's height.
        /// </summary>
        public static double RowRoof(TownMesh m, TownFrame f, double w, double d, double plate, TownStyle st, int detail, double verge = 0.1)
        {
            double o = st.Overhang, run = d / 2 + o, rise = st.Rise * run, hw = w / 2 + verge;
            double Profile(double t) => (1 - st.Sag) * t + st.Sag * t * t;
            double eave = plate + 0.14 - rise * Profile(o / run), top = eave + rise;
            foreach (int s in Sides) Slope(m, f, -hw, hw, s, run, 0, t => eave + rise * Profile(t), st, detail);
            foreach (int s in Sides)
            {
                // the gable's end wall, under the slopes' line
                int cuts = detail > 0 ? 4 : 2;
                for (int k = 0; k < cuts; k++)
                    foreach (int side in Sides)
                    {
                        double z0 = d / 2 * (1 - k / (double)cuts), z1 = d / 2 * (1 - (k + 1.0) / cuts), y0 = eave + rise * Profile((run - z0) / run) - 0.06, y1 = eave + rise * Profile((run - z1) / run) - 0.06;
                        m.Quad(st.Gable, f.P(s * w / 2, plate, side * z0), f.P(s * w / 2, plate, side * z1), f.P(s * w / 2, y1, side * z1), f.P(s * w / 2, y0, side * z0), f.Way(s, 0, 0), 0.95, 0.85, z0);
                    }
            }
            var ridge = new List<P3>();
            int bits = detail >= 2 ? 6 : detail == 1 ? 4 : 1;
            for (int k = 0; k <= bits; k++) { double t = 2.0 * k / bits - 1; ridge.Add(f.P(t * hw, top - 0.04 + st.Lift * Math.Pow(Math.Abs(t), 4), 0)); }
            m.Bar(st.RidgeTile, ridge, st.RidgeWide, st.Ridge, 0.06);
            if (detail > 0) Dust(m, st, ridge, st.RidgeWide, st.Ridge, Seed(f, 13, 7));
            return top + st.Ridge;
        }

        /// <summary>
        /// One slope of tile on local x from x0 to x1, falling toward local z's side <paramref name="s"/>: its eave <paramref name="run"/> m out from <paramref name="head"/> (z), its height
        /// by <paramref name="y"/> (0 at the eave, 1 at the head): furrows and rows of tile, round tiles closing them at the eave, a dark edge and underside, snow where it lies.
        /// </summary>
        private static void Slope(TownMesh m, TownFrame f, double x0, double x1, int s, double run, double head, Func<double, double> y, TownStyle st, int detail)
        {
            P3 At(double x, double t) => f.P(x, y(t), s * (head + run * (1 - t)));
            P3 out_ = f.Way(0, 0, s);
            double fall = y(1) - y(0);
            P3 up = f.Way(0, run, s * fall).Unit;
            int stations = detail >= 2 ? 4 : detail == 1 ? 3 : 2, cols = detail == 0 ? 1 : Math.Max(2, (int)Math.Round((x1 - x0) / (detail >= 2 ? st.RowEvery : st.RowEvery * 1.9)));
            double tile = detail >= 2 ? st.Row : st.Row * 1.45, slant = Math.Sqrt(run * run + fall * fall);
            TownMesh.Part pan = m.Of(st.Tile);
            P3 Normal(double t) { double e = 0.02, a = Math.Max(0, t - e), b = Math.Min(1, t + e); return f.Way(0, run * (b - a), s * (y(b) - y(a))).Unit; }
            for (int c = 0; c < cols; c++)
            {
                double a = x0 + (x1 - x0) * c / cols, b = x0 + (x1 - x0) * (c + 1) / cols;
                int first = pan.Positions.Count;
                for (int k = 0; k <= stations; k++)
                {
                    double t = k / (double)stations;
                    P3 n = Normal(t);
                    pan.Add(At(a, t), n, a, t * slant, 1);
                    pan.Add(At(b, t), n, b, t * slant, 1);
                }
                for (int k = 0; k < stations; k++) { int i = first + 2 * k; pan.Face(i, i + 1, i + 3, up); pan.Face(i, i + 3, i + 2, up); }
            }
            for (int c = 0; detail > 0 && c <= cols; c++)
            {
                double x = x0 + (x1 - x0) * c / cols;
                int first = pan.Positions.Count;
                P3 side = f.Way(1, 0, 0);
                // (round 5: a row of round tiles in three lengths, not four: it lies within a finger of the pan's sag, and the rows are most of a roof's vertices)
                int lengths = Math.Min(stations, 3);
                for (int k = 0; k <= lengths; k++)
                {
                    double t = k / (double)lengths;
                    P3 n = Normal(t), p = At(x, t);
                    pan.Add(p - side * tile, (n - side).Unit, 0, t * slant, 1);
                    pan.Add(p + n * (tile * 1.15), n, tile, t * slant, 1);
                    pan.Add(p + side * tile, (n + side).Unit, 2 * tile, t * slant, 1);
                }
                for (int k = 0; k < lengths; k++)
                    for (int q = 0; q < 2; q++)
                    {
                        int i = first + 3 * k + q;
                        P3 facing = pan.Normals[i] + pan.Normals[i + 1];
                        pan.Face(i, i + 1, i + 4, facing);
                        pan.Face(i, i + 4, i + 3, facing);
                    }
                if (detail >= 2) m.Disc(st.RidgeTile, At(x, 0) + out_ * 0.02 + P3.Up * (tile * 0.2), out_, tile * 1.12, 5);
            }
            P3 down = P3.Up * -0.12;
            m.Quad(st.Under, At(x0, 0) + down, At(x1, 0) + down, At(x1, 0), At(x0, 0), out_, 0.8, 1, x0);
            if (detail > 0) m.Quad(st.Under, At(x0, 0) + down, At(x1, 0) + down, At(x1, 1) + down, At(x0, 1) + down, -P3.Up, 0.7, 0.45, x0);
            if (st.Snow <= 0) return;
            int seed = Seed(f, 5, 9) + s, patches = Math.Max(1, (int)Math.Round((x1 - x0) / (detail >= 2 ? st.RowEvery : 0.9)));
            for (int c = 0; c < patches; c++)
                for (int k = 0; k < 3; k++)
                {
                    double a = x0 + (x1 - x0) * (c + 0.2) / patches, b = x0 + (x1 - x0) * (c + 0.8) / patches, t0 = 0.08 + 0.3 * k, t1 = t0 + 0.3;
                    P3 mid = At((a + b) / 2, (t0 + t1) / 2);
                    if (TownMesh.Broken(mid.X, mid.Z, 1.9, seed) > 0.1 + st.Snow) continue;
                    P3 lift = up * (tile * 0.5 + 0.02);
                    m.Quad(st.White, At(a, t0) + lift, At(b, t0 + 0.03) + lift, At(b, t1) + lift, At(a, t1) + lift, up);
                }
        }

        /// <summary>
        /// A horse-head gable (matou qiang): an end wall standing over the roof in level steps, each under its own little tiled coping turned up at its outer end. In the plane of local
        /// x = <paramref name="x"/>, <paramref name="thick"/> thick toward the house, for a house <paramref name="d"/> deep whose wall head is <paramref name="plate"/> and ridge <paramref name="ridge"/>.
        /// </summary>
        public static void HorseHead(TownMesh m, TownFrame f, double x, double d, double plate, double ridge, TownStyle st, int detail, double thick = 0.3)
        {
            double half = d / 2 + 0.28, inner = x > 0 ? x - thick : x, outer = inner + thick;
            int steps = d > 6 ? 3 : 2;
            for (int k = 0; k < steps; k++)
            {
                // (each step stands over the roof where it is highest under it: its own inner end)
                double za = half * k / steps, zb = half * (k + 1.0) / steps, top = plate + (ridge - plate) * (1 - za / half) + 0.42;
                if (k == 0)
                {
                    m.Box(st.Wall, f, inner, outer, 0, top, -zb, zb, 0.72, false, false);
                    Coping(-zb - 0.1, zb + 0.1, top, true);
                    continue;
                }
                foreach (int s in Sides)
                {
                    m.Box(st.Wall, f, inner, outer, 0, top, Math.Min(s * za, s * zb), Math.Max(s * za, s * zb), 0.72, false, false);
                    Coping(Math.Min(s * za, s * (zb + 0.12)), Math.Max(s * za, s * (zb + 0.12)), top, false, s);
                }
            }
            void Coping(double z0, double z1, double top, bool both, int out_ = 0)
            {
                TownFrame g = f.Child((inner + outer) / 2, 0, (z0 + z1) / 2, 90);
                double l = (z1 - z0) / 2;
                Cap(m, g, -l, l, top, top, thick / 2 + 0.16, 0.16, st, Math.Min(1, detail), st.Tile, true);
                if (detail == 0) return;
                // (the ridge along it, its outer end lifted in a horn)
                foreach (int s in Sides)
                {
                    if (!both && s != out_) continue;
                    double z = s > 0 ? z1 : z0, mid = (z0 + z1) / 2;
                    m.Bar(st.RidgeTile, new List<P3> { f.P((inner + outer) / 2, top + 0.13, mid), f.P((inner + outer) / 2, top + 0.13, z - s * 0.4), f.P((inner + outer) / 2, top + 0.34, z + s * 0.1) }, 0.12, 0.12);
                }
            }
        }

        /// <summary>
        /// A row house of one or two storeys, its front local +z: lime walls on a stone foot, dark timber shopfront and lattice, a pent roof over the ground floor
        /// (<paramref name="pent"/>), horse-head gables (<paramref name="gables"/>: 1 the -x end, 2 the +x, 3 both), its back on the water (<paramref name="water"/>: piles, a lattice gallery).
        /// </summary>
        public static void RowHouse(TownMesh m, TownFrame f, double w, double d, double h0, double h1, bool pent, bool shop, bool water, int gables, TownStyle st, int detail, int seed, double under)
        {
            double high = h0 + h1;
            // (round 4: each house's lime its own: the damp risen more or less from the foot, the run-off under the eaves more or less dark, so no two walls wear the same)
            StainedWalls(m, f, w, d, high, st.Wall, 0.55 + 0.3 * TownMesh.Hash(seed, 1, 48), 0.66 + 0.3 * TownMesh.Hash(seed, 2, 48), 1.2 + 1.6 * TownMesh.Hash(seed, 3, 48), detail == 0);
            if (detail == 0)
            {
                double top = RowRoof(m, f, w, d, high, st, 0, gables == 3 ? -0.05 : 0.1);
                Ends(top);
                return;
            }
            m.Box(st.Stone, f, -w / 2 - 0.05, w / 2 + 0.05, -under, 0.3, -d / 2 - 0.05, d / 2 + 0.05, 0.55);
            Frame(m, f, w, d, h0, st, detail, seed, shop);
            if (h1 > 0)
            {
                m.Box(st.Timber, f, -w / 2, w / 2, h0 - 0.05, h0 + 0.2, d / 2, d / 2 + 0.14, 0.8, true);
                Frame(m, f.Child(0, h0, 0), w, d, h1, st, detail, seed + 7, false);
            }
            if (pent)
            {
                // (the lean-to over the shopfront, on the beam between the storeys)
                double run = 1.15, foot = h0 - 0.42;
                Slope(m, f, -w / 2, w / 2, 1, run, d / 2, t => foot + 0.5 * ((1 - st.Sag) * t + st.Sag * t * t), st, detail);
            }
            Ends(RowRoof(m, f, w, d, high, st, detail, gables == 3 ? -0.05 : 0.1));
            TownFrame back = f.Child(0, 0, 0, 180);
            if (water)
            {
                // the gallery over the canal: piles in the water, a boarded apron, a run of lattice, the upper windows
                double z = d / 2 + 0.55;
                int bays = Math.Max(2, (int)Math.Round(w / 2.2));
                for (int k = 0; k <= bays; k++) m.Pole(st.Column, back.P(-w / 2 + 0.12 + (w - 0.24) * k / bays, -under, z - 0.08), back.P(-w / 2 + 0.12 + (w - 0.24) * k / bays, h0 - 0.1, z - 0.08), 0.1, 0.09, 5);
                m.Box(st.Timber, back, -w / 2, w / 2, -0.16, 0.02, d / 2, z, 0.7, true);
                m.Box(st.Plank, back, -w / 2, w / 2, 0.02, 0.95, z - 0.06, z, 0.6);
                m.Box(TownMesh.Hash(seed, 5, 22) < st.Lit ? st.Lamp : st.Paper, back, -w / 2, w / 2, 0.95, h0 - 0.35, z - 0.05, z - 0.03, 1, false, false);
                for (double x = -w / 2; x <= w / 2; x += detail >= 2 ? 0.24 : 0.6) m.Quad(st.Timber, back.P(x, 0.95, z - 0.02), back.P(x + 0.05, 0.95, z - 0.02), back.P(x + 0.05, h0 - 0.35, z - 0.02), back.P(x, h0 - 0.35, z - 0.02), back.Way(0, 0, 1));
                Slope(m, back, -w / 2, w / 2, 1, 0.95, d / 2, t => h0 - 0.4 + 0.42 * t, st, Math.Min(1, detail));
            }
            // (two small windows in the back's upper wall, each under its own tiled hood)
            if (h1 > 0)
                foreach (int s in Sides)
                {
                    double x = s * w * 0.24, y = h0 + 0.7;
                    m.Box(st.Timber, back, x - 0.45, x + 0.45, y, y + 1.05, d / 2, d / 2 + 0.05, 0.8);
                    m.Quad(TownMesh.Hash(seed, s + 6, 22) < st.Lit ? st.Lamp : TownMesh.Hash(seed, s + 6, 29) < 0.55 ? st.Paper : "dark", back.P(x - 0.36, y + 0.09, d / 2 + 0.055), back.P(x + 0.36, y + 0.09, d / 2 + 0.055), back.P(x + 0.36, y + 0.96, d / 2 + 0.055), back.P(x - 0.36, y + 0.96, d / 2 + 0.055), back.Way(0, 0, 1));
                    m.Quad(st.Tile, back.P(x - 0.6, y + 1.12, d / 2 + 0.42), back.P(x + 0.6, y + 1.12, d / 2 + 0.42), back.P(x + 0.6, y + 1.32, d / 2), back.P(x - 0.6, y + 1.32, d / 2), back.Way(0, 1, 0.5));
                    // (final, pass 2: its lattice, where it was a black hole in the lime; and at some a pole of washing out over the water or the yard)
                    for (int j = 1; j < 4; j++) m.Quad(st.Timber, back.P(x - 0.36 + 0.18 * j - 0.012, y + 0.09, d / 2 + 0.062), back.P(x - 0.36 + 0.18 * j + 0.012, y + 0.09, d / 2 + 0.062), back.P(x - 0.36 + 0.18 * j + 0.012, y + 0.96, d / 2 + 0.062), back.P(x - 0.36 + 0.18 * j - 0.012, y + 0.96, d / 2 + 0.062), back.Way(0, 0, 1));
                    for (int j = 1; j < 3; j++) m.Quad(st.Timber, back.P(x - 0.36, y + 0.09 + 0.29 * j - 0.012, d / 2 + 0.063), back.P(x + 0.36, y + 0.09 + 0.29 * j - 0.012, d / 2 + 0.063), back.P(x + 0.36, y + 0.09 + 0.29 * j + 0.012, d / 2 + 0.063), back.P(x - 0.36, y + 0.09 + 0.29 * j + 0.012, d / 2 + 0.063), back.Way(0, 0, 1));
                    if (s > 0 && detail >= 1 && TownMesh.Hash(seed, 9, 24) < 0.3) Washing(m, back.Child(0, y - 0.15, d / 2 + 0.1), w * 0.5, seed);
                }
            // (final, pass 2: where the lime has fallen from the foot of the back wall, the grey brick under it, in ragged steps)
            if (detail >= 1 && !water && TownMesh.Hash(seed, 11, 24) < 0.5)
            {
                double x = -w / 2 + 0.2 + (w - 2.6) * TownMesh.Hash(seed, 12, 24);
                for (int k = 0; k < 4 && x < w / 2 - 0.5; k++)
                {
                    double wide = Math.Min(w / 2 - 0.1 - x, 0.4 + 0.5 * TownMesh.Hash(seed, k, 30)), top = 0.55 + 1.3 * TownMesh.Hash(seed, k, 31) * (k == 0 || k == 3 ? 0.5 : 1);
                    m.Quad(st.Brick, back.P(x, 0.3, d / 2 + 0.012), back.P(x + wide, 0.3, d / 2 + 0.012), back.P(x + wide, top, d / 2 + 0.012), back.P(x, top, d / 2 + 0.012), back.Way(0, 0, 1), 0.8, 1, x, 0.3);
                    x += wide;
                }
            }
            if (detail >= 1 && pent)
            {
                // (the brackets under the lean-to's eaves, one a bay, and at some shops a cloth hung at the door)
                int bays = Math.Max(1, (int)Math.Round(w / 2.4));
                for (int k = 0; k <= bays; k++) { double x = -w / 2 + w * k / bays; m.Box(st.Timber, f, x - 0.05, x + 0.05, h0 - 0.72, h0 - 0.42, d / 2, d / 2 + 0.55, 0.8, true); }
                // (against the front, under the lean-to and within half a metre of the wall: a bench at some, a stack of baskets at others)
                double pick = TownMesh.Hash(seed, 6, 24), at = (w / 2 - 1.1) * (TownMesh.Hash(seed, 7, 24) < 0.5 ? -1 : 1);
                if (pick < 0.3 && w > 4)
                {
                    m.Box(st.Plank, f, at - 0.65, at + 0.65, 0.4, 0.46, d / 2 + 0.12, d / 2 + 0.46, 0.9, true);
                    foreach (int s in Sides) m.Box(st.Stone, f, at + s * 0.5 - 0.08, at + s * 0.5 + 0.08, 0, 0.4, d / 2 + 0.15, d / 2 + 0.43, 0.7);
                }
                else if (pick < 0.6 && w > 4)
                    for (int k = 0; k < 3; k++)
                    {
                        double x = at + (k == 2 ? 0.05 : k * 0.48 - 0.24), y = k == 2 ? 0.5 : 0.18;
                        m.Lump("basket", f.P(x, y, d / 2 + 0.32), new P3(0.22, 0.17, 0.22), f.Yaw, 0.03, 0, seed + k, 0.25, 8, 4);
                    }
                if (shop && h1 > 1.2)
                {
                    // (the shop's board over its lean-to: dark lacquer, a gilt ground for its name)
                    double half = Math.Min(0.9, w * 0.2);
                    m.Box("lacquer", f, -half, half, h0 + 0.42, h0 + 0.9, d / 2 + 0.05, d / 2 + 0.11, 0.9, true);
                    m.Box("lacquer", f, -half - 0.05, half + 0.05, h0 + 0.38, h0 + 0.94, d / 2 + 0.03, d / 2 + 0.07, 0.8, true);
                    // (pass 3: its name in three or four gilt characters, each a few brush strokes: no letter of any script, the weight of one)
                    int marks = half > 0.7 ? 4 : 3;
                    for (int c = 0; c < marks; c++)
                    {
                        double cx = (c - (marks - 1) / 2.0) * (2 * half - 0.3) / marks, cy = h0 + 0.66, face = d / 2 + 0.113;
                        for (int q = 0; q < 5; q++)
                        {
                            double a = TownMesh.Hash(seed + c, q, 35), b = TownMesh.Hash(seed + c, q, 36);
                            bool flat = q % 2 == 0;
                            double x0 = cx + (a - 0.5) * 0.16, y0 = cy + (b - 0.5) * 0.24, l = 0.07 + 0.09 * TownMesh.Hash(seed + c, q, 37), t = 0.014;
                            m.Quad("gilt", f.P(x0 - (flat ? l : t), y0 - (flat ? t : l), face), f.P(x0 + (flat ? l : t), y0 - (flat ? t : l), face), f.P(x0 + (flat ? l : t), y0 + (flat ? t : l), face), f.P(x0 - (flat ? l : t), y0 + (flat ? t : l), face), f.Way(0, 0, 1));
                        }
                    }
                }
                if (TownMesh.Hash(seed, 8, 24) < 0.6 && w > 3.4)
                {
                    // (pass 3: a door standing half open on the dark of the room, its leaf turned out)
                    double x = -at * 0.6;
                    m.Box(st.Timber, f, x - 0.5, x + 0.5, 0.26, 2.1, d / 2 + 0.03, d / 2 + 0.075, 0.8, true);
                    m.Quad("dark", f.P(x - 0.42, 0.3, d / 2 + 0.08), f.P(x + 0.42, 0.3, d / 2 + 0.08), f.P(x + 0.42, 2.02, d / 2 + 0.08), f.P(x - 0.42, 2.02, d / 2 + 0.08), f.Way(0, 0, 1));
                    TownFrame door = f.Child(x - 0.42, 0, d / 2 + 0.085, -62);
                    m.Box(st.Plank, door, 0, 0.42, 0.3, 2.02, 0, 0.035, 0.8, true);
                }
                if (shop && TownMesh.Hash(seed, 3, 24) < 0.55)
                {
                    double x = w * (TownMesh.Hash(seed, 4, 24) - 0.5) * 0.6, z = d / 2 + 0.9;
                    string cloth = TownMesh.Hash(seed, 5, 24) < 0.5 ? "indigocloth" : "palecloth";
                    m.Pole(st.Timber, f.P(x - 0.5, h0 - 0.6, z), f.P(x + 0.5, h0 - 0.6, z), 0.02, 0.02, 4);
                    for (int j = 0; j < 3; j++) Folded(m, f.Child(x - 0.48 + 0.33 * j, h0 - 0.62, z), cloth, 0.3, 0.8 + 0.2 * TownMesh.Hash(seed, j, 32), seed + j);
                }
            }
            // (the gables' faces a finger proud of the house's own end walls)
            void Ends(double ridge)
            {
                if ((gables & 1) != 0) HorseHead(m, f, -w / 2 - 0.02, d, high, ridge, st, detail);
                if ((gables & 2) != 0) HorseHead(m, f, w / 2 + 0.02, d, high, ridge, st, detail);
            }
        }

        // ---- the water's edge

        /// <summary>
        /// A length of quay, local x0 to x1, its face local +z at z 0: coursed stone from the bed up, green with moss from under the water line to a hand over it, a coping of long slabs
        /// whose top is y 0, <paramref name="deep"/> m back from the face.
        /// </summary>
        public static void Quay(TownMesh m, TownFrame f, double x0, double x1, double bed, double water, TownStyle st, int detail, double deep = 0.55)
        {
            int pieces = Math.Max(1, (int)Math.Round((x1 - x0) / (detail >= 2 ? 2.2 : detail == 1 ? 5 : 20)));
            for (int k = 0; k < pieces; k++)
            {
                double a = x0 + (x1 - x0) * k / pieces, b = x0 + (x1 - x0) * (k + 1) / pieces;
                double Line(double x) { P3 p = f.P(x, 0, 0); return water + 0.12 + 0.3 * TownMesh.Hash((int)Math.Floor(p.X * 2), (int)Math.Floor(p.Z * 2), 91); }
                P3 out_ = f.Way(0, 0, 1);
                m.Quad("moss", f.P(a, bed - 0.3, 0), f.P(b, bed - 0.3, 0), f.P(b, Line(b), 0), f.P(a, Line(a), 0), out_, 0.45, 0.7, a, bed);
                m.Quad(st.Stone, f.P(a, Line(a), 0), f.P(b, Line(b), 0), f.P(b, -0.18, 0), f.P(a, -0.18, 0), out_, 0.6, 0.9, a, water);
                m.Box(st.Coping, f, a + 0.01, b - 0.01, -0.18, 0.02 + 0.015 * TownMesh.Hash(k, (int)Math.Floor(f.At.X), 92), -deep, 0.06, 0.8);
            }
            if (st.Snow > 0) Snow(m, f, x0, x1, -deep, 0, (x, z) => 0.03, st, detail, 1.4);
        }

        /// <summary>
        /// A humped stone bridge crossing along local x over a water <paramref name="span"/> m wide, its banks at y 0: stepped approaches to a level crest <paramref name="high"/> m up and
        /// <paramref name="flat"/> m long, one round arch with its ring of cut stones, balustrades stepping with it.
        /// </summary>
        public static void HumpBridge(TownMesh m, TownFrame f, double span, double high, double flat, double wide, double water, TownStyle st, int detail)
        {
            const double tread = 0.4, deck = 0.45;
            int risers = Math.Max(2, (int)Math.Round(high / 0.17));
            double rise = high / risers, half = flat / 2 + (risers - 1) * tread, a = span * 0.41, crown = high - deck - water, hw = wide / 2;
            double Top(double s) { double o = Math.Abs(s) - flat / 2; return o <= 0 ? high : high - (Math.Min(risers - 2, Math.Floor(o / tread - 1e-6)) + 1) * rise; }
            double Under(double s) { double q = Math.Abs(s); return q >= span / 2 ? -0.5 : q >= a ? water - 1 : water + crown * Math.Sqrt(Math.Max(0, 1 - s * s / (a * a))); }
            var cuts = new List<double> { -half, half, -span / 2, span / 2, -a, a };
            for (int k = 0; k < risers; k++) foreach (int s in Sides) cuts.Add(s * (flat / 2 + k * tread));
            int arc = detail >= 2 ? 14 : detail == 1 ? 10 : 6;
            for (int k = 1; k < arc; k++) cuts.Add(-a * Math.Cos(Math.PI * k / arc));
            cuts.RemoveAll(s => Math.Abs(s) > half + 1e-6);
            cuts.Sort();
            for (int k = 0; k + 1 < cuts.Count; k++)
            {
                double s0 = cuts[k], s1 = cuts[k + 1];
                if (s1 - s0 < 1e-4) continue;
                double y = Top((s0 + s1) / 2), u0 = Math.Min(y, Under(s0 + 1e-6)), u1 = Math.Min(y, Under(s1 - 1e-6));
                foreach (int side in Sides) m.Quad(st.Stone, f.P(s0, u0, side * hw), f.P(s1, u1, side * hw), f.P(s1, y, side * hw), f.P(s0, y, side * hw), f.Way(0, 0, side), 0.75, 0.95, s0);
                m.Quad(st.Coping, f.P(s0, y, -hw), f.P(s1, y, -hw), f.P(s1, y, hw), f.P(s0, y, hw), P3.Up, 0.85, 0.85, s0);
            }
            foreach (int side in Sides)
                for (int k = 0; k < risers; k++)
                {
                    double s = side * (flat / 2 + k * tread), y1 = high - k * rise, y0 = high - (k + 1) * rise;
                    m.Quad(st.Coping, f.P(s, y0 - (k == risers - 1 ? 0.3 : 0), -hw), f.P(s, y0 - (k == risers - 1 ? 0.3 : 0), hw), f.P(s, y1, hw), f.P(s, y1, -hw), f.Way(side, 0, 0), 0.6, 0.8);
                }
            for (int k = 0; k < arc; k++)
            {
                double t0 = Math.PI * k / arc, t1 = Math.PI * (k + 1) / arc, tm = (t0 + t1) / 2;
                P3 On(double t, double r, double z) => f.P(-(a + r) * Math.Cos(t), water + (crown + r) * Math.Sin(t), z);
                m.Quad(st.Stone, On(t0, 0, -hw), On(t1, 0, -hw), On(t1, 0, hw), On(t0, 0, hw), f.Way(Math.Cos(tm), -Math.Sin(tm), 0), 0.5, 0.5);
                if (detail > 0) foreach (int side in Sides) m.Quad(st.Coping, On(t0, 0, side * (hw + 0.05)), On(t1, 0, side * (hw + 0.05)), On(t1, 0.34, side * (hw + 0.05)), On(t0, 0.34, side * (hw + 0.05)), f.Way(0, 0, side), 0.8, k % 2 == 0 ? 0.95 : 0.84);
            }
            foreach (int side in Sides)
            {
                double z = side * (hw - 0.14);
                Balustrade(m, f.P(-half, 0, z), f.P(-flat / 2, high, z), st, detail, 0.85);
                Balustrade(m, f.P(-flat / 2, high, z), f.P(flat / 2, high, z), st, detail, 0.85);
                Balustrade(m, f.P(flat / 2, high, z), f.P(half, 0, z), st, detail, 0.85);
            }
        }

        /// <summary>A flat bridge of stone slabs on two piers, crossing along local x level with its banks.</summary>
        public static void SlabBridge(TownMesh m, TownFrame f, double span, double wide, double water, TownStyle st, int detail)
        {
            m.Box(st.Coping, f, -span / 2 - 0.3, span / 2 + 0.3, -0.34, 0.02, -wide / 2, wide / 2, 0.8, true);
            foreach (int s in Sides) m.Box(st.Stone, f, s * span / 6 - 0.28, s * span / 6 + 0.28, water - 1.4, -0.34, -wide / 2 + 0.2, wide / 2 - 0.2, 0.5, false, false);
            foreach (int s in Sides) Balustrade(m, f.P(-span / 2 - 0.2, 0.02, s * (wide / 2 - 0.14)), f.P(span / 2 + 0.2, 0.02, s * (wide / 2 - 0.14)), st, detail, 0.85);
        }

        /// <summary>
        /// A brick gate across a lane, <paramref name="wide"/> along local x and <paramref name="thick"/> deep, <paramref name="high"/> m: a round-headed way through its middle in its ring of
        /// stones, a tablet over it, tiles along its top.
        /// </summary>
        public static void LaneGate(TownMesh m, TownFrame f, double wide, double way, double high, double thick, TownStyle st, int detail)
        {
            double hw = wide / 2, a = way / 2, spring = 2.0, t = thick / 2;
            int arc = detail >= 2 ? 12 : 7;
            foreach (int s in Sides)
            {
                m.Box(st.Brick, f, s > 0 ? a : -hw, s > 0 ? hw : -a, -0.4, high, -t, t, 0.6, false, false);
                TownFrame g = s > 0 ? f : f.Child(0, 0, 0, 180);
                P3 out_ = g.Way(0, 0, 1);
                for (int k = 0; k < arc; k++)
                {
                    double t0 = Math.PI * k / arc, t1 = Math.PI * (k + 1) / arc, tm = (t0 + t1) / 2;
                    P3 On(double q, double r, double z) => g.P(-(a + r) * Math.Cos(q), spring + (a + r) * Math.Sin(q), z);
                    m.Quad(st.Brick, On(t0, 0, t), On(t1, 0, t), g.P(-a * Math.Cos(t1), high, t), g.P(-a * Math.Cos(t0), high, t), out_, 0.9, 1, k);
                    m.Quad(st.Coping, On(t0, 0, t + 0.04), On(t1, 0, t + 0.04), On(t1, 0.28, t + 0.04), On(t0, 0.28, t + 0.04), out_, 0.85, k % 2 == 0 ? 0.95 : 0.82);
                    if (s > 0) m.Quad(st.Brick, On(t0, 0, -t), On(t1, 0, -t), On(t1, 0, t), On(t0, 0, t), g.Way(Math.Cos(tm), -Math.Sin(tm), 0), 0.55, 0.55);
                }
                m.Box(st.Coping, g, -0.7, 0.7, spring + a + 0.45, spring + a + 0.9, t, t + 0.05, 0.9, true);
            }
            Cap(m, f, -hw, hw, high, high, t + 0.22, 0.3, st, detail, st.Tile);
        }

        // ---- things of the water town

        /// <summary>A river boat about <paramref name="length"/> m long, floating at the frame's foot, its bow local +z: a flat-bottomed hull turned up at both ends, boards, a mat awning on hoops, a pole laid along it.</summary>
        public static void Boat(TownMesh m, TownFrame f, double length, bool awning, TownStyle st, int detail)
        {
            int n = detail >= 2 ? 8 : 5;
            P3 Rim(int k, int s) { double t = 2.0 * k / n - 1; return f.P(s * length * 0.115 * Math.Sqrt(Math.Max(0.06, 1 - Math.Pow(Math.Abs(t), 2.6))), 0.34 + 0.34 * t * t * t * t, t * length / 2); }
            P3 Keel(int k, int s) { double t = 2.0 * k / n - 1; return f.P(s * length * 0.075 * Math.Sqrt(Math.Max(0.05, 1 - t * t)), -0.2 + 0.42 * Math.Pow(Math.Abs(t), 3), t * length / 2 * 0.93); }
            for (int k = 0; k < n; k++)
            {
                foreach (int s in Sides) m.Quad("boatwood", Keel(k, s), Keel(k + 1, s), Rim(k + 1, s), Rim(k, s), f.Way(s, 0.2, 0), 0.6, 0.95, k);
                m.Quad("boatwood", Rim(k, -1) - P3.Up * 0.2, Rim(k + 1, -1) - P3.Up * 0.2, Rim(k + 1, 1) - P3.Up * 0.2, Rim(k, 1) - P3.Up * 0.2, P3.Up, 0.7, 0.7, k);
                if (detail > 0) foreach (int s in Sides) m.Bar("boatwood", new List<P3> { Rim(k, s), Rim(k + 1, s) }, 0.09, 0.05, 0.03);
            }
            foreach (int e in new[] { 0, n }) m.Quad("boatwood", Keel(e, -1), Keel(e, 1), Rim(e, 1), Rim(e, -1), f.Way(0, 0, e == 0 ? -1 : 1), 0.7, 0.95);
            if (awning)
            {
                double r = length * 0.115, l = length * 0.2;
                int arc = detail >= 2 ? 7 : 4;
                for (int k = 0; k < arc; k++)
                {
                    double a0 = Math.PI * k / arc, a1 = Math.PI * (k + 1) / arc;
                    P3 On(double a, double z) => f.P(r * Math.Cos(a), 0.35 + 0.92 * Math.Sin(a), z);
                    foreach (int side in Sides) m.Quad("matting", On(a0, -l), On(a1, -l), On(a1, l), On(a0, l), f.Way(Math.Cos((a0 + a1) / 2), Math.Sin((a0 + a1) / 2), 0) * side, side > 0 ? 0.95 : 0.5, side > 0 ? 0.95 : 0.5);
                }
            }
            if (detail > 0) m.Pole("boatwood", f.P(0.2, 0.42, -length * 0.42), f.P(0.34, 0.6, length * 0.46), 0.03, 0.025, 4);
        }

        /// <summary>A willow at the water: a thick leaning trunk, a few limbs, and long green strands hung from them almost to the ground.</summary>
        public static void Willow(TownMesh m, P3 foot, double high, TownStyle st, int detail, int seed, Func<double, double, double> low = null)
        {
            // (round 5) low: how far down (m over the foot) a strand may hang at a spot (null: to half a metre anywhere): a willow at a fighting ground's edge is
            // browsed clear over it, so nobody fights through its leaves
            var random = new Random(seed * 113 + 5);
            double R(double a, double b) => a + random.NextDouble() * (b - a);
            double way = R(0, 2 * Math.PI);
            P3 fork = foot + new P3(Math.Cos(way) * high * 0.1, high * 0.42, Math.Sin(way) * high * 0.1);
            m.Pole("willowbark", foot - P3.Up * 0.3, fork, high * 0.045, high * 0.032, detail >= 2 ? 8 : 5);
            int limbs = detail >= 2 ? 9 : detail == 1 ? 7 : 5, strands = detail >= 2 ? 24 : detail == 1 ? 13 : 5;
            // (final, pass 2: the strands thin and uneven, a limb with many beside one with few: they hung as one green curtain)
            double wide = detail >= 2 ? 0.05 : detail == 1 ? 0.07 : 0.5;
            TownMesh.Part leaf = m.Of("willowleaf");
            for (int k = 0; k < limbs; k++)
            {
                double a = way + 2 * Math.PI * k / limbs + R(-0.3, 0.3), reach = high * R(0.2, 0.36);
                P3 crest = fork + new P3(Math.Cos(a) * reach * 0.6, high * R(0.4, 0.56), Math.Sin(a) * reach * 0.6), end = fork + new P3(Math.Cos(a) * reach, high * R(0.3, 0.42), Math.Sin(a) * reach);
                if (detail >= 2)
                {
                    // (round 5, seen live: with the leaves narrow the limbs showed as an umbrella's ribs, straight and thick: each bowed through a knee, and thinner)
                    P3 knee = P3.Lerp(fork, crest, 0.5) + new P3(Math.Cos(a) * reach * 0.12, high * 0.05, Math.Sin(a) * reach * 0.12);
                    m.Pole("willowbark", fork, knee, high * 0.016, high * 0.011, 4);
                    m.Pole("willowbark", knee, crest, high * 0.011, high * 0.006, 3);
                }
                else m.Pole("willowbark", fork, crest, high * 0.018, high * 0.009, detail > 0 ? 5 : 3);
                m.Pole("willowbark", crest, end, detail >= 2 ? high * 0.006 : high * 0.009, detail >= 2 ? high * 0.003 : high * 0.004, 3);
                int own = detail == 0 ? strands : (int)Math.Round(strands * R(0.45, 1.25));
                for (int j = 0; j < own; j++)
                {
                    P3 from = P3.Lerp(j % 3 == 0 ? fork + (crest - fork) * 0.7 : crest, end, R(0, 1)) + new P3(R(-0.6, 0.6), R(-0.1, 0.35), R(-0.6, 0.6)) * (detail >= 2 ? 0.2 : 1);   // (round 5, the reader: close to, the green hung apart from the limbs: a strand leaves its branch)
                    double hang = Math.Min(from.Y - foot.Y - (low?.Invoke(from.X, from.Z) ?? 0.5), high * R(0.16, 0.66)), turn = R(0, 2 * Math.PI), sway = R(0.05, 0.3);
                    if (low != null && hang < 0.3) continue;
                    var side = new P3(Math.Cos(turn), 0, Math.Sin(turn));
                    P3 out_ = new P3(from.X - fork.X, 0.6, from.Z - fork.Z).Unit;
                    if (detail >= 2)
                    {
                        // (final, pass 3: close to, a hanging twig thin as a cord with small narrow leaves down it, turned every way: the strands drew as green straps)
                        // (round 5, the owner's reader: the leaves drew as big flat triangles, 8 cm across at the twig. A willow's leaf: a sliver a finger wide and a
                        // hand long, hanging nearly down the twig, one every 19 cm on alternate sides; the twig a flat cord)
                        int leaves = Math.Max(5, (int)(hang / 0.175));
                        P3 last = from;
                        for (int q = 1; q <= leaves; q++)
                        {
                            double t = q / (double)leaves;
                            P3 p = from + P3.Up * (-hang * t) + new P3(out_.X, 0, out_.Z) * (sway * Math.Sin(t * 2.2));
                            if (q % 6 == 0 || q == leaves)
                            {
                                int c = leaf.Add(last - side * 0.005, out_, 0, 0, 0.55);
                                leaf.Add(last + side * 0.005, out_, 0.01, 0, 0.55);
                                leaf.Add(p + side * 0.004, out_, 0.01, hang * t, 0.55);
                                leaf.Add(p - side * 0.004, out_, 0, hang * t, 0.55);
                                leaf.Face(c, c + 1, c + 2, out_); leaf.Face(c, c + 2, c + 3, out_);
                                last = p;
                            }
                            double spin = turn + q * 2.4, length = R(0.13, 0.22);
                            var fall = new P3(Math.Cos(spin) * 0.42, -0.9, Math.Sin(spin) * 0.42);
                            P3 across = new P3(-Math.Sin(spin), 0, Math.Cos(spin)) * 0.028, tip = p + fall * length, facing = P3.Cross(across, fall).Unit;
                            double tone = 0.7 + 0.3 * TownMesh.Hash(q, j, seed);
                            int i = leaf.Add(p, facing, 0, 0, tone * 0.85);
                            leaf.Add(p + fall * (length * 0.45) + across, facing, 0.03, length * 0.45, tone);
                            leaf.Add(tip, facing, 0.01, length, tone);
                            leaf.Face(i, i + 1, i + 2, facing);
                        }
                        continue;
                    }
                    int before = -1, bits = detail >= 2 ? 3 : 2;
                    for (int q = 0; q <= bits; q++)
                    {
                        double t = q / (double)bits, w = wide * (q == 0 ? 0.6 : q == bits ? 0.25 : 1.15);
                        P3 p = from + P3.Up * (-hang * t) + new P3(out_.X, 0, out_.Z) * (sway * Math.Sin(t * 2.2));
                        int i = leaf.Add(p - side * w, out_, 0, hang * t, 0.72 + 0.28 * t);
                        leaf.Add(p + side * w, out_, 2 * w, hang * t, 0.72 + 0.28 * t);
                        if (before >= 0) { P3 facing = P3.Cross(side, P3.Up); leaf.Face(before, before + 1, i + 1, facing); leaf.Face(before, i + 1, i, facing); }
                        before = i;
                    }
                }
            }
        }

        /// <summary>(final, pass 3) A hung cloth from local (0, 0, 0) down <paramref name="drop"/> and <paramref name="wide"/> along +x, in soft folds: narrow strips in and out of its plane, shaded in the hollows.</summary>
        private static void Folded(TownMesh m, TownFrame f, string cloth, double wide, double drop, int seed)
        {
            int folds = Math.Max(3, (int)Math.Round(wide / 0.09));
            double z0 = 0, low0 = drop;
            for (int k = 1; k <= folds; k++)
            {
                double x0 = wide * (k - 1) / folds, x1 = wide * k / folds, z1 = k == folds ? 0 : (k % 2 == 0 ? -1 : 1) * (0.012 + 0.02 * TownMesh.Hash(seed, k, 33)), low1 = drop * (0.94 + 0.06 * TownMesh.Hash(seed, k, 34));
                double shade = z1 < z0 ? 0.72 : 1;
                m.Quad(cloth, f.P(x0, -low0, z0 * 2.2), f.P(x1, -low1, z1 * 2.2), f.P(x1, 0, z1), f.P(x0, 0, z0), f.Way(z0 - z1, 0, x1 - x0), shade, shade);
                z0 = z1; low0 = low1;
            }
        }

        /// <summary>(round 4) A house's four walls, each in two bands: shaded <paramref name="foot"/> at the ground (the damp), clean in the middle, <paramref name="eaves"/> at the head (the run-off), the upper band <paramref name="band"/> m deep.</summary>
        private static void StainedWalls(TownMesh m, TownFrame f, double w, double d, double high, string surface, double foot, double eaves, double band, bool plain = false)
        {
            // (round 5) plain: a far house, never seen close: one face a wall, darker at its foot, the band under the eaves left out
            double mid = Math.Max(high * 0.45, high - band), u = f.At.X + f.At.Z;
            for (int s = 0; s < 4; s++)
            {
                TownFrame g = f.Child(0, 0, 0, 90 * s);
                double half = s % 2 == 0 ? w / 2 : d / 2, out_ = s % 2 == 0 ? d / 2 : w / 2;
                if (plain) { m.Quad(surface, g.P(-half, 0, out_), g.P(half, 0, out_), g.P(half, high, out_), g.P(-half, high, out_), g.Way(0, 0, 1), foot, 1, u + 7 * s); continue; }
                m.Quad(surface, g.P(-half, 0, out_), g.P(half, 0, out_), g.P(half, mid, out_), g.P(-half, mid, out_), g.Way(0, 0, 1), foot, 1, u + 7 * s);
                m.Quad(surface, g.P(-half, mid, out_), g.P(half, mid, out_), g.P(half, high, out_), g.P(-half, high, out_), g.Way(0, 0, 1), 1, eaves, u + 7 * s, mid);
            }
        }

        // ---- (final, round 4) a square's life: what a market leaves at its edges, each piece alone, its front local +z

        /// <summary>A well: a worn stone kerb on a slab apron, the dark of the water in it, a bucket beside it.</summary>
        public static void Well(TownMesh m, TownFrame f, TownStyle st, int seed)
        {
            m.Box(st.Coping, f, -1.15, 1.15, -0.2, 0.05, -1.15, 1.15, 0.7);
            m.Pole(st.Stone, f.P(0, 0, 0), f.P(0, 0.62, 0), 0.6, 0.52, 8, true, 0.85);
            m.Pole("charred", f.P(0, 0.6, 0), f.P(0, 0.635, 0), 0.36, 0.36, 8, true);
            m.Pole("basket", f.P(0.85, 0.05, 0.4), f.P(0.85, 0.38, 0.4), 0.14, 0.17, 8, true);
            m.Pole("bamboo", f.P(-0.9, 0.05, -0.5), f.P(0.5, 0.66, 0.1), 0.02, 0.02, 4);
        }

        /// <summary>A market stall pushed back to a wall: a board on trestles under a cloth awning on four bamboo poles, baskets on it and by it.</summary>
        public static void Stall(TownMesh m, TownFrame f, double wide, string cloth, TownStyle st, int detail, int seed)
        {
            double h = wide / 2;
            m.Box(st.Plank, f, -h, h, 0.72, 0.78, -0.45, 0.45, 0.9, true);
            foreach (int s in Sides) { m.Box(st.Timber, f, s * (h - 0.25) - 0.04, s * (h - 0.25) + 0.04, 0, 0.72, -0.4, 0.4, 0.7); }
            foreach (int s in Sides) { m.Pole("bamboo", f.P(s * h, 0, -0.55), f.P(s * h, 2.45, -0.55), 0.03, 0.025, 5); m.Pole("bamboo", f.P(s * h, 0, 0.6), f.P(s * h, 1.95, 0.6), 0.03, 0.025, 5); }
            m.Pole("bamboo", f.P(-h - 0.15, 2.45, -0.55), f.P(h + 0.15, 2.45, -0.55), 0.022, 0.022, 4);
            m.Pole("bamboo", f.P(-h - 0.15, 1.95, 0.6), f.P(h + 0.15, 1.95, 0.6), 0.022, 0.022, 4);
            // (the awning sagging between its poles, a strip at a time)
            int strips = detail >= 2 ? 6 : 3;
            for (int k = 0; k < strips; k++)
            {
                double x0 = -h - 0.1 + (wide + 0.2) * k / strips, x1 = -h - 0.1 + (wide + 0.2) * (k + 1) / strips;
                double s0 = 0.1 * Math.Sin(Math.PI * k / strips), s1 = 0.1 * Math.Sin(Math.PI * (k + 1) / strips), shade = 0.85 + 0.15 * TownMesh.Hash(seed, k, 41);
                m.Quad(cloth, f.P(x0, 1.83 - s0, 0.95), f.P(x1, 1.83 - s1, 0.95), f.P(x1, 2.47 - s1 * 0.4, -0.6), f.P(x0, 2.47 - s0 * 0.4, -0.6), f.Way(0, 1, 0.4), shade, shade);
            }
            if (detail == 0) return;
            for (int k = 0; k < 4; k++)
            {
                double x = -h + 0.3 + (wide - 0.6) * TownMesh.Hash(seed, k, 42), y = k < 3 ? 0.78 + 0.13 : 0.16, z = k < 3 ? 0.1 * (k - 1) : 0.75;
                m.Lump(k % 2 == 0 ? "basket" : "greens", f.P(x, y, z), new P3(0.2, 0.14, 0.2), f.Yaw, 0.04, 0, seed + k, 0.3, 8, 4);
            }
        }

        /// <summary>A two-wheeled handcart left standing on its shafts.</summary>
        public static void Cart(TownMesh m, TownFrame f, TownStyle st, int detail)
        {
            m.Box(st.Plank, f, -0.5, 0.5, 0.62, 0.7, -0.9, 0.9, 0.85, true);
            foreach (int s in Sides)
            {
                m.Pole(st.Timber, f.P(s * 0.56, 0.5, 0), f.P(s * 0.64, 0.5, 0), 0.5, 0.5, detail >= 2 ? 14 : 9, true, 0.8);
                m.Box(st.Timber, f, s * 0.5 - 0.03, s * 0.5 + 0.03, 0.7, 0.98, -0.9, 0.9, 0.9, false);
                m.Pole(st.Timber, f.P(s * 0.42, 0.66, 0.9), f.P(s * 0.36, 0.04, 2.3), 0.035, 0.03, 5);
            }
            m.Pole(st.Timber, f.P(-0.56, 0.5, 0), f.P(0.56, 0.5, 0), 0.04, 0.04, 5);
            m.Lump("basket", f.P(0.1, 0.9, -0.3), new P3(0.3, 0.2, 0.3), f.Yaw, 0.04, 0, 5, 0.3, 8, 4);
            m.Lump("hemp", f.P(-0.12, 0.86, 0.4), new P3(0.34, 0.17, 0.26), f.Yaw + 30, 0.08, 0, 9, 0.3, 8, 4);
        }

        /// <summary>A drying rack: bamboo trestles carrying two or three round trays of greens, fish or silk cocoons.</summary>
        public static void Rack(TownMesh m, TownFrame f, int trays, int seed)
        {
            double wide = 1.25 * trays;
            foreach (int s in Sides)
                foreach (int e in Sides) m.Pole("bamboo", f.P(s * wide / 2 + e * 0.28, 0, e * 0.3), f.P(s * wide / 2, 1.0, 0), 0.02, 0.018, 4);
            foreach (int e in Sides) m.Pole("bamboo", f.P(-wide / 2 - 0.2, 0.98, e * 0.2), f.P(wide / 2 + 0.2, 0.98, e * 0.2), 0.02, 0.02, 4);
            for (int k = 0; k < trays; k++)
            {
                double x = -wide / 2 + 0.62 + 1.25 * k;
                m.Pole("basket", f.P(x, 1.0, 0), f.P(x, 1.04, 0), 0.56, 0.58, 12, false);
                m.Pole(TownMesh.Hash(seed, k, 43) < 0.5 ? "greens" : "hemp", f.P(x, 1.02, 0), f.P(x, 1.05, 0), 0.5, 0.5, 12, true);
            }
        }

        /// <summary>
        /// A paifang across a way <paramref name="way"/> m wide along local x: two stone posts on drum stones, two beams and a lacquered board between them,
        /// a small tiled roof over all.
        /// </summary>
        public static void Paifang(TownMesh m, TownFrame f, double way, double high, TownStyle st, int detail, int seed)
        {
            double h = way / 2;
            foreach (int s in Sides)
            {
                m.Box(st.Stone, f, s * h - 0.22, s * h + 0.22, -0.3, high, -0.22, 0.22, 0.7, false, false);
                m.Box(st.Coping, f, s * h - 0.36, s * h + 0.36, -0.2, 0.42, -0.6, 0.6, 0.7);
                foreach (int e in Sides) m.Pole(st.Coping, f.P(s * h - 0.12, 0.78, e * 0.42), f.P(s * h + 0.12, 0.78, e * 0.42), 0.36, 0.36, 10, true, 0.8);
            }
            m.Box(st.Stone, f, -h - 0.5, h + 0.5, high - 1.0, high - 0.68, -0.16, 0.16, 0.85, true);
            m.Box(st.Stone, f, -h - 0.3, h + 0.3, high - 0.22, high + 0.06, -0.18, 0.18, 0.85, true);
            foreach (int e in Sides)
            {
                m.Box("lacquer", f, -h * 0.55, h * 0.55, high - 0.66, high - 0.24, e > 0 ? 0.02 : -0.08, e > 0 ? 0.08 : -0.02, 0.9, true);
                for (int c = 0; c < 4; c++)
                    for (int q = 0; q < 5; q++)
                    {
                        double a = TownMesh.Hash(seed + c, q, 35), b = TownMesh.Hash(seed + c, q, 36), l = 0.05 + 0.07 * TownMesh.Hash(seed + c, q, 37), t = 0.012;
                        bool flat = q % 2 == 0;
                        double x0 = (c - 1.5) * h * 0.25 + (a - 0.5) * 0.12, y0 = high - 0.45 + (b - 0.5) * 0.2;
                        m.Quad("gilt", f.P(x0 - (flat ? l : t), y0 - (flat ? t : l), e * 0.083), f.P(x0 + (flat ? l : t), y0 - (flat ? t : l), e * 0.083), f.P(x0 + (flat ? l : t), y0 + (flat ? t : l), e * 0.083), f.P(x0 - (flat ? l : t), y0 + (flat ? t : l), e * 0.083), f.Way(0, 0, e));
                    }
            }
            RowRoof(m, f, way + 1.0, 0.7, high + 0.06, st, Math.Min(1, detail), 0.1);
        }

        // ---- the square's flags (round 5)

        /// <summary>
        /// The square's paving as laid: courses 0.42 to 0.7 m deep running along x (no two neighbours alike), each of slabs 0.6 to 1.7 m long, the pattern repeating every
        /// <see cref="FlagTile"/> m both ways from the world's middle. One plan for the ground's picture (PlaceGround's made map) and for what lies on it (the pools).
        /// </summary>
        public const double FlagTile = 6.4;
        /// <summary>A dressing's soil map of this name (PlaceDress.SoilMap) is this paving, made by PlaceGround, not a scan.</summary>
        public const string FlagsMap = "flags";
        public const int FlagCourses = 12;
        // (where each course begins, m along z within the tile: twelve depths that sum to the tile)
        private static readonly double[] FlagRows = { 0, 0.62, 1.08, 1.63, 2.33, 2.81, 3.39, 3.83, 4.49, 4.99, 5.51, 5.93, FlagTile };
        private static double[][] _flagCuts;

        /// <summary>Where a course's slabs end (m along x, 0 to <see cref="FlagTile"/>, rising).</summary>
        public static double[] FlagCuts(int course)
        {
            if (_flagCuts == null)
            {
                var all = new double[FlagCourses][];
                for (int c = 0; c < FlagCourses; c++)
                {
                    var random = new Random(c * 131 + 17);
                    var cuts = new List<double>();
                    double x = random.NextDouble() * 1.2, end = x + FlagTile;
                    while (true)
                    {
                        cuts.Add(x % FlagTile);
                        double left = end - x;
                        if (left < 2.2) { if (left > 1.7) cuts.Add((x + left / 2) % FlagTile); break; }
                        x += 0.85 + 0.75 * random.NextDouble();
                    }
                    cuts.Sort();
                    all[c] = cuts.ToArray();
                }
                _flagCuts = all;
            }
            return _flagCuts[(course % FlagCourses + FlagCourses) % FlagCourses];
        }

        /// <summary>The slab under a spot: its sides (m), and a number of its own within the pattern.</summary>
        public static int FlagAt(double x, double z, out double x0, out double x1, out double z0, out double z1)
        {
            double rows = Math.Floor(z / FlagTile) * FlagTile, zm = z - rows;
            int course = 0;
            while (course + 1 < FlagCourses && FlagRows[course + 1] <= zm) course++;
            double[] cuts = FlagCuts(course);
            double tile = Math.Floor(x / FlagTile) * FlagTile, xm = x - tile;
            int k = -1;
            for (int i = 0; i < cuts.Length; i++) if (cuts[i] <= xm) k = i;
            // (before the course's first cut: the slab that began at the last cut of the pattern before)
            x0 = tile + (k < 0 ? cuts[cuts.Length - 1] - FlagTile : cuts[k]);
            x1 = tile + (k + 1 < cuts.Length ? cuts[k + 1] : cuts[0] + FlagTile);
            z0 = rows + FlagRows[course]; z1 = rows + FlagRows[course + 1];
            return course * 64 + (k < 0 ? cuts.Length - 1 : k);
        }

        /// <summary>
        /// Rain standing on the flags: a slab that has sunk a finger holds a pool, ragged where it thins out over the stone and straight where the next slab's edge
        /// stands over it (the joints of <see cref="FlagAt"/>); <paramref name="slabs"/> of them side by side. Clear water (the "flagpool" surface): it mirrors the sky and the walls.
        /// </summary>
        public static void Puddle(TownMesh m, P3 at, double size, int slabs, int seed)
        {
            const int n = 14;
            const double joint = 0.012;
            for (int s = 0; s < slabs; s++)
            {
                // (the next pool on the slab along the course, or in the course beside)
                double px = at.X, pz = at.Z;
                FlagAt(px, pz, out double x0, out double x1, out double z0, out double z1);
                if (s > 0)
                {
                    if (TownMesh.Hash(seed, s, 51) < 0.5) px = x1 + 0.3; else pz = z1 + 0.15;
                    FlagAt(px, pz, out x0, out x1, out z0, out z1);
                    at = new P3(px, at.Y, pz);
                }
                double w = x1 - x0, d = z1 - z0;
                double cx = x0 + w * (0.3 + 0.4 * TownMesh.Hash(seed, s, 52)), cz = z0 + d * (0.35 + 0.3 * TownMesh.Hash(seed, s, 53));
                // (seen live: a pool that filled its slab drew as a sheet of paper laid on the flags: it reaches a joint on a side or two, no more)
                double rx = Math.Min(w * 0.42, Math.Max(0.2, size * (0.25 + 0.25 * TownMesh.Hash(seed, s, 54)))), rz = d * (0.3 + 0.3 * TownMesh.Hash(seed, s, 55));
                var middle = new P3(cx, at.Y + 0.02, cz);
                P3 last = default, first = default;
                for (int k = 0; k <= n; k++)
                {
                    double a = 2 * Math.PI * k / n, r = 0.7 + 0.5 * TownMesh.Hash(seed * 7 + s, k % n, 49);
                    // (the rim on the flags, the middle two fingers deep: the water shader thins it out to its shore; held by the joints)
                    var p = new P3(Math.Max(x0 + joint, Math.Min(x1 - joint, cx + Math.Cos(a) * rx * r)), at.Y + 0.002, Math.Max(z0 + joint, Math.Min(z1 - joint, cz + Math.Sin(a) * rz * r)));
                    if (k == 0) first = p; else m.Tri("flagpool", middle, k == n ? first : p, last, P3.Up);
                    last = p;
                }
            }
        }

        public static void LiftedSlabs(TownMesh m, P3 foot, double from, TownStyle st, int seed)
        {
            for (int k = 0; k < 7; k++)
            {
                double a = 2 * Math.PI * (k + 0.3 * TownMesh.Hash(seed, k, 44)) / 7, r = from + 0.5 + 0.9 * TownMesh.Hash(seed, k, 45), lift = 0.05 + 0.1 * TownMesh.Hash(seed, k, 46);
                var f = new TownFrame(foot + new P3(Math.Cos(a) * r, 0, Math.Sin(a) * r), 90 - a * 180 / Math.PI + 20 * (TownMesh.Hash(seed, k, 47) - 0.5));
                // (tipped up toward the trunk: its inner edge raised, the gap under it dark)
                m.Quad(st.Coping, f.P(-0.55, 0.012, 0.45), f.P(0.55, 0.012, 0.45), f.P(0.55, lift, -0.4), f.P(-0.55, lift, -0.4), P3.Up, 0.85, 1);
                m.Quad("charred", f.P(-0.55, 0, -0.4), f.P(0.55, 0, -0.4), f.P(0.55, lift, -0.4), f.P(-0.55, lift, -0.4), f.Way(0, 0, -1));
                m.Pole("willowbark", foot + new P3(Math.Cos(a) * from * 0.6, 0.22, Math.Sin(a) * from * 0.6), foot + new P3(Math.Cos(a) * (r + 0.3), -0.04, Math.Sin(a) * (r + 0.3)), 0.1, 0.035, 5);
            }
        }

        /// <summary>(final, pass 3) A round red lantern hung at local (0, 0, 0): a paper globe between two dark caps, a tassel under it.</summary>
        public static void RoundLantern(TownMesh m, TownFrame f, double size, TownStyle st, bool lit, int detail)
        {
            double r = size * 0.5, mid = -size * 0.35 - r * 0.85;
            m.Pole(st.Timber, f.P(0, mid + r * 0.8, 0), f.P(0, 0, 0), 0.01, 0.01, 3);
            m.Lump(lit ? st.Lamp : st.Paper, f.P(0, mid, 0), new P3(r, r * 0.85, r), f.Yaw, 0, 0, 3, 0.9, detail >= 2 ? 10 : 8, detail >= 2 ? 6 : 5, null, 0, 0.6, true);   // (round 5: 10 by 6 from 12 by 7: smooth-shaded, a lantern reads as round at either)
            m.Pole("lacquer", f.P(0, mid + r * 0.78, 0), f.P(0, mid + r * 0.9, 0), r * 0.42, r * 0.38, 8, true);
            m.Pole("lacquer", f.P(0, mid - r * 0.9, 0), f.P(0, mid - r * 0.78, 0), r * 0.38, r * 0.42, 8, true);
            m.Pole("gilt", f.P(0, mid - r * 0.9 - size * 0.45, 0), f.P(0, mid - r * 0.9, 0), 0.02, 0.012, 4);
        }

        /// <summary>(final, pass 2) A pole of washing out from a wall along local +z, <paramref name="wide"/> along x: a bamboo pole on two arms, a few cloths over it.</summary>
        private static void Washing(TownMesh m, TownFrame f, double wide, int seed)
        {
            foreach (int s in Sides) m.Pole("bamboo", f.P(s * wide / 2, 0, 0), f.P(s * wide / 2, 0.1, 0.75), 0.02, 0.018, 4);
            m.Pole("bamboo", f.P(-wide / 2 - 0.2, 0.1, 0.75), f.P(wide / 2 + 0.2, 0.1, 0.75), 0.018, 0.016, 4);
            double x = -wide / 2 + 0.1;
            for (int k = 0; x < wide / 2 - 0.3; k++)
            {
                double w = 0.3 + 0.35 * TownMesh.Hash(seed, k, 25), drop = 0.45 + 0.5 * TownMesh.Hash(seed, k, 26);
                string cloth = TownMesh.Hash(seed, k, 27) < 0.4 ? "indigocloth" : TownMesh.Hash(seed, k, 27) < 0.8 ? "palecloth" : "redpaper";
                Folded(m, f.Child(x, 0.11, 0.76), cloth, w, drop, seed + k);
                x += w + 0.08 + 0.25 * TownMesh.Hash(seed, k, 28);
            }
        }

        /// <summary>(final, pass 2) A clump of bamboo: a dozen or two thin green culms leaning out from one foot, sprays of narrow leaf up their top halves.</summary>
        public static void Bamboo(TownMesh m, P3 foot, double high, int detail, int seed)
        {
            var random = new Random(seed * 211 + 9);
            double R(double a, double b) => a + random.NextDouble() * (b - a);
            int culms = detail >= 2 ? 22 : detail == 1 ? 14 : 7, sprays = detail >= 2 ? 9 : detail == 1 ? 6 : 4;
            TownMesh.Part leaf = m.Of("bambooleaf");
            for (int k = 0; k < culms; k++)
            {
                double a = R(0, 2 * Math.PI), r = R(0, 1.1), tall = high * R(0.6, 1), lean = R(0.06, 0.24);
                P3 from = foot + new P3(Math.Cos(a) * r, -0.2, Math.Sin(a) * r), top = from + new P3(Math.Cos(a) * tall * lean, tall, Math.Sin(a) * tall * lean);
                m.Pole("bamboo", from, top, 0.035, 0.012, detail >= 2 ? 5 : 3);
                for (int j = 0; j < sprays; j++)
                {
                    double t = R(0.4, 1), turn = R(0, 2 * Math.PI), length = R(0.7, 1.5) * (detail == 0 ? 1.6 : 1), wide = R(0.22, 0.4) * (detail == 0 ? 1.8 : 1);
                    P3 at = P3.Lerp(from, top, t), out_ = new P3(Math.Cos(turn), R(-0.5, 0.1), Math.Sin(turn)).Unit, side = P3.Cross(out_, P3.Up).Unit, up = new P3(out_.X * 0.3, 1, out_.Z * 0.3).Unit;
                    int i = leaf.Add(at - side * wide * 0.3, up, 0, 0, 0.8);
                    leaf.Add(at + side * wide * 0.3, up, wide, 0, 0.8);
                    leaf.Add(at + out_ * length + side * wide, up, wide, length, 1);
                    leaf.Add(at + out_ * length - side * wide, up, 0, length, 1);
                    leaf.Face(i, i + 1, i + 2, up); leaf.Face(i, i + 2, i + 3, up);
                }
            }
        }

        /// <summary>A lamp post at a bridge's head: a dark pole, its arm out along local +x, a paper lantern on it.</summary>
        public static void LampPost(TownMesh m, TownFrame f, double high, TownStyle st, bool lit)
        {
            m.Pole(st.Column, f.P(0, -0.3, 0), f.P(0, high, 0), 0.07, 0.055, 6, true);
            m.Pole(st.Column, f.P(0, high - 0.12, 0), f.P(0.6, high - 0.12, 0), 0.03, 0.03, 4);
            PaperLantern(m, f.Child(0.55, high - 0.12, 0), 0.38, st, lit);
        }

        /// <summary>A seated stone lion on its plinth by a way's mouth, facing local +z.</summary>
        public static void Lion(TownMesh m, TownFrame f, TownStyle st, int detail)
        {
            // (round 5: in the quay's stone, dark and damp from its foot as a wall standing in water is, the lions drew near black under the shops' eaves: a carved stone of their own)
            const string stone = "carvedstone";
            m.Box(stone, f, -0.38, 0.38, -0.2, 0.62, -0.5, 0.5, 0.8);
            m.Box(stone, f, -0.42, 0.42, 0.62, 0.72, -0.54, 0.54, 0.95, true);
            if (detail == 0) return;
            int around = detail >= 2 ? 12 : 8, up = detail >= 2 ? 7 : 5;
            m.Lump(stone, f.P(0, 1.05, -0.12), new P3(0.27, 0.42, 0.34), f.Yaw, 0.08, 0, 5, 0.9, around, up, null, 0, 0.6, true);
            m.Lump(stone, f.P(0, 1.55, 0.14), new P3(0.27, 0.27, 0.27), f.Yaw, 0.16, 0, 9, 0.95, around, up, null, 0, 0.6, true);
            foreach (int s in Sides) m.Pole(stone, f.P(s * 0.15, 0.72, 0.26), f.P(s * 0.13, 1.25, 0.12), 0.07, 0.09, 6);
        }
    }
}
