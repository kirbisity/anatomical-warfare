using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// How a Korean or Chinese building is made: its roof's curves (m, or shares of the roof), its surfaces (PlaceKit.Surfaces' names) and the snow lying on it. A variant
    /// is a copy with other numbers; every shape of <see cref="GiwaKit"/> takes one.
    /// </summary>
    public sealed class TownStyle
    {
        /// <summary>The snow lying (0: a bare town, 0.45: thin and broken, tile rows and joints showing through, 1: deep).</summary>
        public double Snow = 0.45;
        /// <summary>(12-26, The Last Night) The snow on a wall's little roof as one uneven rope along its ridge, broken here and there, not as plates between the tile rows.</summary>
        public bool SnowRope;
        /// <summary>(pass 3) How much more of it lies on the roofs than on the ground's things (times <see cref="Snow"/>; over 0.75 the tile rows are under it too).</summary>
        public double RoofSnow = 1;
        /// <summary>The roof: its height a metre of half span, how hollow its slope is (0 straight), the corners' lift and their reach outward (m), the eaves past the wall (m),
        /// the share of the slope the gable stands back (near 0: a plain gable, 1: a full hip).</summary>
        public double Rise = 0.62, Sag = 0.42, Lift = 0.55, Flare = 0.28, Overhang = 1.1, Break = 0.5;
        /// <summary>The tile rows' spacing and half width, the ridge's height and width (m).</summary>
        public double RowEvery = 0.31, Row = 0.075, Ridge = 0.34, RidgeWide = 0.26;
        /// <summary>The brackets' tiers under the eaves (0: none, a house), their band's height (m).</summary>
        public int Brackets;
        public double BracketHigh = 0.55;
        public string Tile = "giwa", RidgeTile = "giwa-ridge", Gable = "hanokwall", Under = "eavewood", Wall = "hanokwall", Timber = "eavewood", Column = "eavewood", Paint = "eavewood",
            Paper = "hanji", Plank = "greyplanks", Stone = "coldgranite", Brick = "coldbrick", Coping = "coldgranite-pale", White = "snowroof", Lamp = "shoji", Red = "redpost", Rubble = "coldrubble";
        /// <summary>The share (0..1) of the windows lit from within.</summary>
        public double Lit;

        /// <summary>A townsman's tiled house (giwajip): low, its roof heavy, its timber bare.</summary>
        public static TownStyle House() => new TownStyle();

        /// <summary>A gate's pavilion or a hall: high curved eaves on painted brackets (dancheong: green under the eaves, red columns), a pale plastered ridge.</summary>
        public static TownStyle Palace() => new TownStyle
        {
            Rise = 0.66, Sag = 0.5, Lift = 0.95, Flare = 0.5, Overhang = 1.7, Break = 0.5, Ridge = 0.62, RidgeWide = 0.36, Row = 0.085, RowEvery = 0.34, Brackets = 3,
            RidgeTile = "ridge-pale", Paint = "dancheong", Under = "eavewood", Column = "redpost", Gable = "redpost",
        };

        /// <summary>A Ming town's house: grey brick walls, plain gables, the roof's corners hardly lifted.</summary>
        public static TownStyle Ming() => new TownStyle { Rise = 0.58, Sag = 0.3, Lift = 0.2, Flare = 0.08, Overhang = 0.7, Break = 0.08, Wall = "coldbrick", Gable = "coldbrick" };

        /// <summary>A Jiangnan water town's (12-22): old lime walls gone grey, dark oiled timber, small dark tile laid close, a slim ridge; no snow of its own.</summary>
        public static TownStyle Jiangnan() => new TownStyle
        {
            Snow = 0, Rise = 0.54, Sag = 0.2, Lift = 0.16, Flare = 0, Overhang = 0.75, RowEvery = 0.29, Row = 0.07, Ridge = 0.22, RidgeWide = 0.2,
            Tile = "wa", RidgeTile = "wa-ridge", Gable = "townwash", Wall = "townwash", Under = "shopwood", Timber = "shopwood", Column = "oxblood", Paint = "shopwood", Plank = "shopwood",
            Stone = "quaystone", Brick = "greybrick", Coping = "quayslab", Red = "shopwood", Paper = "oldpaper", Rubble = "rubble",
        };

        public TownStyle Copy() => (TownStyle)MemberwiseClone();
    }

    /// <summary>
    /// The giwa town kit (pure: no Unity): curved tile roofs, timber-framed houses and thatched cottages here; stone terraces, stairs, balustrades, walls and gates in
    /// GiwaKit.Stone.cs; pavilions, trees and a siege's works in GiwaKit.Things.cs. Every shape takes its sizes, a <see cref="TownStyle"/> and a detail: 2 close to
    /// (tile rows, round tile ends, rafters, lattice), 1 across the street, 0 a skyline. Frames are Unity's, fronts local +z.
    /// Judged against aw-reference-images' korean-fortresses and the owner's snow references (12-22).
    /// </summary>
    public static partial class GiwaKit
    {
        /// <summary>
        /// A hip-and-gable roof (paljak) over a wall plan <paramref name="w"/> by <paramref name="d"/> whose plate is <paramref name="plate"/> m over the frame's foot, the ridge
        /// along the longer side. Its slopes hollow, its eaves one curve lifted and carried out at the corners. <paramref name="skirt"/> over 0: only the lower roof of a storey,
        /// running in that many metres from the eaves to the upper storey's wall. Returns the ridge's top (a skirt's: its head).
        /// </summary>
        public static double Roof(TownMesh m, TownFrame f, double w, double d, double plate, TownStyle st, int detail, double skirt = 0)
        {
            if (d > w) return Roof(m, f.Child(0, 0, 0, 90), d, w, plate, st, detail, skirt);
            double o = st.Overhang, hx = w / 2 + o, hz = d / 2 + o;
            bool ring = skirt > 0;
            double reach = ring ? Math.Min(skirt, hz * 0.98) : hz, cut = ring ? reach : Math.Max(0.02, st.Break * hz), gableX = hx - cut, verge = ring ? 0 : 0.32;
            double rise = st.Rise * hz, run = Math.Min(hx, hz) * 1.25;
            double Profile(double t) => (1 - st.Sag) * t + st.Sag * t * t;
            // (the slope clears the plate, or the brackets' outermost tier where they stand under it)
            double seat = st.Brackets > 0 ? Math.Min(o * 0.8, 0.2 + 0.22 * (st.Brackets - 1)) : 0;
            double eave = plate + 0.14 - rise * Profile((o - seat) / hz);
            int seed = Seed(f, 13, 7);

            // the roof's surface: face 0 front, 1 back, 2 right, 3 left; u along the eave, in_ how far in from it
            P3 At(int face, double u, double in_, double up = 0)
            {
                double half = face < 2 ? hx : hz, across = face < 2 ? hz : hx;
                double e = Math.Max(0, half - in_ - Math.Abs(u)), corner = Math.Max(0, 1 - e / run), low = Math.Max(0, 1 - in_ / cut);
                double k = corner * corner * low * low, push = st.Flare * k;
                double y = eave + rise * Profile(in_ / hz) + st.Lift * k + up, along = u + Math.Sign(u) * push, out_ = across - in_ + push;
                switch (face)
                {
                    case 0: return f.P(along, y, out_);
                    case 1: return f.P(-along, y, -out_);
                    case 2: return f.P(out_, y, -along);
                    default: return f.P(-out_, y, along);
                }
            }
            P3 Normal(int face, double u, double in_)
            {
                const double e = 0.05;
                P3 n = P3.Cross(At(face, u + e, in_) - At(face, u - e, in_), At(face, u, in_ + e) - At(face, u, Math.Max(0, in_ - e)));
                return n.Y < 0 ? (-n).Unit : n.Unit;
            }
            P3 Out(int face) => f.Way(face == 2 ? 1 : face == 3 ? -1 : 0, 0, face == 0 ? 1 : face == 1 ? -1 : 0);

            int rows = detail >= 2 ? 6 : detail == 1 ? 4 : 3;
            double every = detail >= 2 ? st.RowEvery : detail == 1 ? st.RowEvery * 1.8 : 1.5, tile = detail >= 2 ? st.Row : st.Row * 1.4;
            for (int face = 0; face < 4; face++)
            {
                double half = face < 2 ? hx : hz;
                // the zones along the eave: the middle, whose rows run to the head (or the gable's foot), and the two corners, whose rows end on the hip
                double middle = half - Math.Min(cut, half), head = face < 2 && !ring ? hz : cut;
                foreach ((double from, double to, bool corner) in new[] { (-half, -middle, true), (-middle, middle, false), (middle, half, true) })
                {
                    if (to - from < 1e-4) continue;
                    double End(double u) => corner ? Math.Min(cut, half - Math.Abs(u)) : head;
                    int cols = Math.Max(1, (int)Math.Round((to - from) / every));
                    TownMesh.Part pan = m.Of(st.Tile);
                    int first = pan.Positions.Count;
                    for (int c = 0; c <= cols; c++)
                    {
                        double u = from + (to - from) * c / cols, end = End(u);
                        for (int r = 0; r <= rows; r++) pan.Add(At(face, u, end * r / rows), Normal(face, u, end * r / rows), u, end * r / rows * 1.18, 1);
                    }
                    for (int c = 0; c < cols; c++)
                        for (int r = 0; r < rows; r++)
                        {
                            int a = first + c * (rows + 1) + r, b = a + rows + 1;
                            pan.Face(a, b, b + 1, P3.Up);
                            pan.Face(a, b + 1, a + 1, P3.Up);
                        }
                    if (detail > 0) for (int c = 0; c <= cols; c++) Row(from + (to - from) * c / cols, End(from + (to - from) * c / cols));
                    if (st.Snow > 0) Lying(from, to, cols, End);

                    // a tile row: a round of tile over a joint, its end closed by a round tile at the eave
                    void Row(double u, double end)
                    {
                        if (end < 0.12) return;
                        int start = pan.Positions.Count, faces = detail >= 2 ? 3 : 2;
                        for (int r = 0; r <= rows; r++)
                        {
                            double in_ = end * r / rows;
                            P3 p = At(face, u, in_), n = Normal(face, u, in_), side = P3.Cross(n, Out(face)).Unit;
                            for (int s = 0; s <= faces; s++)
                            {
                                double a = Math.PI * s / faces;
                                P3 way = side * Math.Cos(a) + n * Math.Sin(a);
                                pan.Add(p + way * tile + n * (tile * 0.25), way, s * tile, in_ * 1.18, 1);
                            }
                        }
                        for (int r = 0; r < rows; r++)
                            for (int s = 0; s < faces; s++)
                            {
                                int a = start + r * (faces + 1) + s, b = a + faces + 1;
                                P3 facing = pan.Normals[a] + pan.Normals[a + 1];
                                pan.Face(a, a + 1, b + 1, facing);
                                pan.Face(a, b + 1, b, facing);
                            }
                        if (detail >= 2) m.Disc(st.RidgeTile, At(face, u, 0) + Out(face) * 0.03 + P3.Up * (tile * 0.2), Out(face), tile * 1.18, 8);
                    }

                    // the snow: thin and broken in the furrows between the rows, held back from the eaves, over the rows too only when it lies deep
                    void Lying(double x0, double x1, int n, Func<double, double> endAt)
                    {
                        double lies = Math.Min(1, st.Snow * st.RoofSnow);
                        bool deep = lies > 0.75;
                        double over = deep ? tile * 1.35 : 0.028, inset = deep || detail == 0 ? 0.02 : tile * 0.3;   // (final: from 0.85: the snow as wide as the tile rows striped every roof like a zebra from above)
                        int bands = detail >= 2 ? 7 : 4;
                        for (int c = 0; c < n; c++)
                        {
                            double u0 = x0 + (x1 - x0) * c / n + inset, u1 = x0 + (x1 - x0) * (c + 1) / n - inset;
                            if (u1 - u0 < 0.04) continue;
                            double end = Math.Min(endAt(u0), endAt(u1)), start = 0.04 + 0.16 * TownMesh.Hash(c, face, seed);   // (pass 3: from 0.2 + 0.35: the roofs mostly white, the tile ridges showing through)
                            if (end - start < 0.15) continue;
                            bool Lies(int b)
                            {
                                if (b < 0 || b >= bands) return false;
                                P3 p = At(face, (u0 + u1) / 2, start + (end - start) * (b + 0.5) / bands);
                                return TownMesh.Broken(p.X, p.Z, 2.1, seed) < 0.12 + lies * 0.95;
                            }
                            // (a patch: the bands that lie together, one strip, its ends drawn in to a ragged point)
                            double wide = u1 - u0;
                            for (int b = 0; b < bands; b++)
                            {
                                if (!Lies(b)) continue;
                                int to_ = b;
                                while (Lies(to_ + 1)) to_++;
                                TownMesh.Part white = m.Of(st.White);
                                int before = -1;
                                for (int e = b; e <= to_ + 1; e++)
                                {
                                    double in_ = start + (end - start) * e / bands, tuck = e == b || e == to_ + 1 ? wide * (0.2 + 0.25 * TownMesh.Hash(c, e, seed + 5)) : 0;
                                    P3 n0 = Normal(face, (u0 + u1) / 2, in_), lift = n0 * over;
                                    int p = white.Add(At(face, u0 + tuck, in_) + lift, n0, u0, in_, 1);
                                    white.Add(At(face, u1 - tuck, in_) + lift, n0, u1, in_, 1);
                                    if (before >= 0) { white.Face(before, before + 1, p + 1, P3.Up); white.Face(before, p + 1, p, P3.Up); }
                                    before = p;
                                }
                                b = to_ + 1;
                            }
                        }
                    }
                }
                Eave(face, half);
            }

            // an eave's edge and its dark underside back to the wall's plate; close to, the rafters' ends under it and icicles on a share of it
            void Eave(int face, double half)
            {
                const double thick = 0.16;
                int cuts = detail >= 2 ? 12 : detail == 1 ? 8 : 4;
                double wall = face < 2 ? w / 2 : d / 2, plateOut = face < 2 ? d / 2 : w / 2;
                P3 Plate(double u, double y)
                {
                    double a = Math.Max(-wall, Math.Min(wall, u));
                    return face == 0 ? f.P(a, y, plateOut) : face == 1 ? f.P(-a, y, -plateOut) : face == 2 ? f.P(plateOut, y, -a) : f.P(-plateOut, y, a);
                }
                for (int c = 0; c < cuts; c++)
                {
                    double u0 = -half + 2 * half * c / cuts, u1 = -half + 2 * half * (c + 1) / cuts;
                    P3 a = At(face, u0, 0), b = At(face, u1, 0), down = P3.Up * -thick;
                    m.Quad(st.Under, a + down, b + down, b, a, Out(face), 0.8, 1, u0);
                    if (detail > 0) m.Quad(st.Under, a + down, b + down, Plate(u1, plate), Plate(u0, plate), -P3.Up, 0.75, 0.45, u0);
                }
                if (detail < 2) return;
                for (double u = -half + 0.2; u < half - 0.1; u += 0.42)
                    m.Pole(st.Paint, Plate(u, plate - 0.06), At(face, u, 0) + P3.Up * -(thick + 0.02) - Out(face) * 0.12, 0.055, 0.05, 4, true, 0.8);
                if (st.Snow <= 0.2) return;
                for (double u = -half + 0.3; u < half; u += st.RowEvery)
                {
                    int at = (int)Math.Floor(u * 100);
                    if (TownMesh.Hash(at, face, seed + 9) > 0.1 * st.Snow) continue;
                    P3 p = At(face, u, 0) + P3.Up * -0.05;
                    m.Pole(st.White, p, p + P3.Up * -(0.15 + 0.3 * TownMesh.Hash(at, face, seed + 10)), 0.022, 0.002, 3);
                }
            }

            double top = eave + rise * Profile(reach / hz), small = st.Ridge * 0.6;
            // the four hips, from the gable's foot (a skirt's head) out to the corner, their tips turned up
            foreach (int sx in Sides)
                foreach (int sz in Sides)
                {
                    var line = new List<P3>();
                    int face = sz > 0 ? 0 : 1, n = detail > 0 ? 6 : 3;
                    for (int k = 0; k <= n; k++) { double in_ = cut * (1 - k / (double)n); line.Add(At(face, (sz > 0 ? sx : -sx) * (hx - in_), in_, k == n ? 0.1 : 0.02)); }
                    m.Bar(st.RidgeTile, line, st.RidgeWide * 0.8, small);
                    Dust(m, st, line, st.RidgeWide * 0.8, small, seed + sx + 3 * sz);
                }
            if (ring) return top;

            // the gables, and the verges' ridges down them
            foreach (int sx in Sides)
            {
                double x = sx * gableX, zc = hz - cut, foot = eave + rise * Profile(cut / hz);
                int n = detail > 0 ? 4 : 2;
                for (int k = 0; k < n; k++)
                {
                    double z0 = zc * (1 - k / (double)n), z1 = zc * (1 - (k + 1) / (double)n), y0 = eave + rise * Profile((hz - z0) / hz), y1 = eave + rise * Profile((hz - z1) / hz);
                    m.Quad(st.Gable, f.P(x, foot, z0), f.P(x, foot, z1), f.P(x, y1, z1), f.P(x, y0, z0), f.Way(sx, 0, 0), 0.8, 0.9, z0);
                    m.Quad(st.Gable, f.P(x, foot, -z1), f.P(x, foot, -z0), f.P(x, y0, -z0), f.P(x, y1, -z1), f.Way(sx, 0, 0), 0.8, 0.9, z0);
                }
                foreach (int sz in Sides)
                {
                    var line = new List<P3>();
                    for (int r = 0; r <= rows; r++)
                    {
                        double in_ = hz - (hz - cut) * r / rows, y = eave + rise * Profile(in_ / hz), z = sz * (hz - in_), xo = x + sx * verge;
                        line.Add(f.P(x + sx * verge * 0.6, y + 0.03, z));
                        if (r == rows) continue;
                        double next = hz - (hz - cut) * (r + 1) / rows, y1 = eave + rise * Profile(next / hz), z1 = sz * (hz - next);
                        // (the roof carried past the gable, its edge and its dark underside)
                        m.Quad(st.Tile, f.P(x, y, z), f.P(xo, y, z), f.P(xo, y1, z1), f.P(x, y1, z1), P3.Up);
                        m.Quad(st.Under, f.P(x, y - 0.12, z), f.P(xo, y - 0.12, z), f.P(xo, y1 - 0.12, z1), f.P(x, y1 - 0.12, z1), -P3.Up, 0.5, 0.5);
                        m.Quad(st.Under, f.P(xo, y - 0.2, z), f.P(xo, y1 - 0.2, z1), f.P(xo, y1, z1), f.P(xo, y, z), f.Way(sx, 0, 0), 0.8, 0.9);
                    }
                    m.Bar(st.RidgeTile, line, st.RidgeWide * 0.8, small);
                    Dust(m, st, line, st.RidgeWide * 0.8, small, seed + 11 * sx + 5 * sz);
                }
            }
            // the main ridge, hollow along its length, its ends turned up in a finial
            double span = gableX + verge;
            var ridge = new List<P3>();
            int bits = detail > 0 ? 10 : 4;
            for (int k = 0; k <= bits; k++) { double t = 2.0 * k / bits - 1; ridge.Add(f.P(t * span, top - 0.02 + st.Lift * 0.45 * Math.Pow(Math.Abs(t), 2.6), 0)); }
            m.Bar(st.RidgeTile, ridge, st.RidgeWide, st.Ridge, 0.1);
            Dust(m, st, ridge, st.RidgeWide, st.Ridge, seed + 31);
            if (detail > 0)
                foreach (int sx in Sides)
                {
                    double y = top + st.Lift * 0.45, h = st.Ridge;
                    m.Bar(st.RidgeTile, new List<P3> { f.P(sx * (span - 0.28), y + h * 0.7, 0), f.P(sx * (span - 0.1), y + h * 1.25, 0), f.P(sx * (span + 0.12), y + h * 1.75, 0) }, st.RidgeWide * 0.7, h * 0.5);
                }
            return top + st.Ridge;
        }

        private static readonly int[] Sides = { -1, 1 };
        private static int Seed(TownFrame f, int a, int b) => (int)Math.Floor(f.At.X * a + f.At.Z * b);

        /// <summary>Broken snow along a ridge's, a rail's or a cap's top.</summary>
        private static void Dust(TownMesh m, TownStyle st, List<P3> line, double wide, double high, int seed)
        {
            if (st.Snow <= 0) return;
            for (int k = 0; k + 1 < line.Count; k++)
            {
                if (TownMesh.Hash(k, seed, 77) > 0.25 + st.Snow) continue;
                P3 a = P3.Lerp(line[k], line[k + 1], 0.08) + P3.Up * high, b = P3.Lerp(line[k], line[k + 1], 0.95) + P3.Up * high;
                m.Bar(st.White, new[] { a, b }, wide * 0.86, 0.03 + 0.05 * st.Snow, 0);
            }
        }

        /// <summary>A rice-straw roof (choga): rounded over all, thick at its eaves, its snow in broken patches from the crown down.</summary>
        public static void Thatch(TownMesh m, TownFrame f, double w, double d, double plate, double rise, TownStyle st, int detail)
        {
            double hx = w / 2 + 0.55, hz = d / 2 + 0.55, ridge = Math.Max(0, hx - hz) * 0.8;
            const double thick = 0.26;
            int around = detail >= 2 ? 28 : detail == 1 ? 18 : 12, up = detail >= 2 ? 6 : detail == 1 ? 4 : 3, seed = Seed(f, 5, 11);
            P3 At(double t, int j)
            {
                // (a rounded oblong's plan drawn in to a short ridge; t 0 the eave, 1 the crown)
                double a = 2 * Math.PI * (j % around) / around, c = Math.Cos(a), s = Math.Sin(a), r = 1 - t;
                double px = Math.Sign(c) * Math.Pow(Math.Abs(c), 0.55), pz = Math.Sign(s) * Math.Pow(Math.Abs(s), 0.55);
                return f.P(px * (ridge + (hx - ridge) * r), plate - 0.1 + thick + (rise - thick) * (1 - Math.Pow(r, 1.9)) + 0.05 * Math.Sin(5 * a + seed) * r, pz * hz * r);
            }
            TownMesh.Part straw = m.Of("thatch");
            int first = straw.Positions.Count;
            for (int i = 0; i <= up; i++)
                for (int j = 0; j <= around; j++)
                {
                    double t = i / (double)up;
                    P3 n = P3.Cross(At(t, j + 1) - At(t, j + around - 1), At(Math.Min(1, t + 0.05), j) - At(Math.Max(0, t - 0.05), j));
                    straw.Add(At(t, j), n.Length < 1e-6 ? P3.Up : n.Y < 0 ? (-n).Unit : n.Unit, (hx + hz) * 2 * j / around, t * hz * 1.2, 0.72 + 0.28 * t);
                }
            for (int i = 0; i < up; i++)
                for (int j = 0; j < around; j++)
                {
                    int a = first + i * (around + 1) + j, b = a + around + 1;
                    straw.Face(a, a + 1, b + 1, P3.Up);
                    straw.Face(a, b + 1, b, P3.Up);
                    if (st.Snow <= 0 || i == 0 && st.Snow < 0.8) continue;
                    P3 p = At((i + 0.5) / up, j), l = P3.Up * 0.04;
                    if (TownMesh.Broken(p.X, p.Z, 1.6, seed) < 0.1 + st.Snow * (0.7 + 0.4 * i / up))
                        m.Quad(st.White, At(i / (double)up, j) + l, At(i / (double)up, j + 1) + l, At((i + 1.0) / up, j + 1) + l, At((i + 1.0) / up, j) + l, P3.Up);
                }
            for (int j = 0; j < around; j++)
            {
                P3 a = At(0, j), b = At(0, j + 1), down = P3.Up * -thick, out_ = (a + b) * 0.5 - f.At;
                m.Quad("thatch", a + down, b + down, b, a, new P3(out_.X, 0, out_.Z), 0.45, 0.72, j * 0.6);
                if (detail > 0) m.Tri("thatch", a + down, b + down, f.P(0, plate - 0.1, 0), -P3.Up, 0.4);
            }
        }

        // ---- houses

        /// <summary>
        /// A house on its footing: <paramref name="w"/> by <paramref name="d"/>, its floor at the frame's foot, its plate <paramref name="high"/> m up; timber posts and rails
        /// proud of plastered panels, the front's bays paper lattice and plank doors (<paramref name="shop"/>: open fronts and shutters), its stone footing carried
        /// <paramref name="under"/> m below the floor, a heavy tile roof.
        /// </summary>
        public static void House(TownMesh m, TownFrame f, double w, double d, double high, TownStyle st, int detail, int seed, bool shop = false, double under = 0.6)
        {
            m.Box(st.Wall, f, -w / 2, w / 2, 0, high, -d / 2, d / 2, 0.62, false, false);
            if (under > 0) m.Box(st.Stone, f, -w / 2 - 0.12, w / 2 + 0.12, -under, 0.16, -d / 2 - 0.12, d / 2 + 0.12, 0.7);
            if (detail > 0)
            {
                Frame(m, f, w, d, high, st, detail, seed, shop);
                Frame(m, f.Child(0, 0, 0, 180), w, d, high, st, 1, seed + 1, false, true);
                Frame(m, f.Child(0, 0, 0, 90), d, w, high, st, 1, seed + 2, false, true);
                Frame(m, f.Child(0, 0, 0, -90), d, w, high, st, 1, seed + 3, false, true);
            }
            Roof(m, f, w, d, high, st, detail);
        }

        /// <summary>One side's timber frame and its bays, on the wall at local z = <paramref name="d"/> / 2; <paramref name="blind"/>: plaster panels only.</summary>
        private static void Frame(TownMesh m, TownFrame f, double w, double d, double high, TownStyle st, int detail, int seed, bool shop, bool blind = false)
        {
            int bays = Math.Max(1, (int)Math.Round(w / 2.4));
            double bay = w / bays, z = d / 2;
            for (int k = 0; k <= bays; k++)
            {
                double x = -w / 2 + bay * k;
                if (detail >= 2) m.Pole(st.Column, f.P(x, 0.1, z + 0.03), f.P(x, high, z + 0.03), 0.12, 0.11, 8);
                else m.Box(st.Column, f, x - 0.1, x + 0.1, 0.1, high, z, z + 0.07, 0.7, false, false);
            }
            m.Box(st.Timber, f, -w / 2, w / 2, high - 0.24, high, z, z + 0.06, 0.8, true, false);
            m.Box(st.Timber, f, -w / 2, w / 2, 0.16, 0.3, z, z + 0.05, 0.7);
            if (blind) { m.Box(st.Timber, f, -w / 2, w / 2, high * 0.55, high * 0.55 + 0.1, z, z + 0.04, 0.8); return; }
            for (int k = 0; k < bays; k++)
            {
                double x0 = -w / 2 + bay * k + 0.14, x1 = x0 + bay - 0.28, h = high - 0.3, pick = TownMesh.Hash(seed, k, 21);
                if (shop && pick < 0.35)
                {
                    // (an open front: a dark room behind a counter, a lamp in it at the hour's share)
                    m.Box(TownMesh.Hash(seed, k, 22) < st.Lit * 0.6 ? st.Lamp : "dark", f, x0, x1, 0.3, h, z, z + 0.012, 1, false, false);
                    m.Box(st.Plank, f, x0, x1, 0.3, 0.95, z, z + 0.1, 0.8);
                }
                else if (pick < (shop ? 0.8 : 0.2))
                {
                    m.Box(st.Plank, f, x0, x1, 0.3, h, z, z + 0.03, 0.7, false, false);
                    if (detail >= 2) for (double x = x0 + 0.22; x < x1; x += 0.22) Strip("dark", x - 0.008, x + 0.008, 0.32, h, z + 0.034);
                }
                else
                {
                    // (paper doors in their lattice over a panelled foot; lit from within at the hour's share)
                    m.Box(TownMesh.Hash(seed, k, 22) < st.Lit ? st.Lamp : st.Paper, f, x0, x1, 0.85, h, z, z + 0.015, 1, false, false);
                    m.Box(st.Plank, f, x0, x1, 0.3, 0.85, z, z + 0.04, 0.75);
                    if (detail < 2) continue;
                    int up = Math.Max(3, (int)Math.Round((x1 - x0) / 0.2));
                    for (int j = 0; j <= up; j++) { double x = x0 + (x1 - x0) * j / up, half = j == 0 || j == up || j * 2 == up ? 0.035 : 0.012; Strip(st.Timber, x - half, x + half, 0.85, h, z + 0.035); }
                    for (double y = 1.05; y < h; y += 0.32) Strip(st.Timber, x0, x1, y - 0.012, y + 0.012, z + 0.036);
                }
            }
            void Strip(string surface, double x0, double x1, double y0, double y1, double at) => m.Quad(surface, f.P(x0, y0, at), f.P(x1, y0, at), f.P(x1, y1, at), f.P(x0, y1, at), f.Way(0, 0, 1));
        }

        /// <summary>A thatched cottage: earth walls on field stone, one plank door, a small paper window.</summary>
        public static void Cottage(TownMesh m, TownFrame f, double w, double d, double high, TownStyle st, int detail, int seed, double under = 0.6)
        {
            m.Box("mud", f, -w / 2, w / 2, 0, high, -d / 2, d / 2, 0.6, false, false);
            m.Box(st.Rubble, f, -w / 2 - 0.12, w / 2 + 0.12, -under, 0.32, -d / 2 - 0.12, d / 2 + 0.12, 0.7);
            if (detail > 0)
            {
                double z = d / 2, x = w * (TownMesh.Hash(seed, 1, 23) - 0.5) * 0.4, wx = x + (x > 0 ? -1.7 : 1.7);
                m.Box(st.Plank, f, x - 0.45, x + 0.45, 0.32, 1.85, z, z + 0.05, 0.7);
                m.Box(st.Timber, f, x - 0.55, x + 0.55, 1.85, 1.97, z, z + 0.08);
                m.Box(TownMesh.Hash(seed, 2, 23) < st.Lit ? st.Lamp : st.Paper, f, wx - 0.4, wx + 0.4, 0.95, 1.6, z, z + 0.02);
                for (int s = -1; s <= 1; s++) m.Box(st.Timber, f, wx + s * 0.4 - 0.03, wx + s * 0.4 + 0.03, 0.92, 1.63, z, z + 0.05);
                foreach (int s in Sides) m.Box(st.Timber, f, s * w / 2 - 0.09, s * w / 2 + 0.09, 0.3, high, z - 0.06, z + 0.06);
            }
            Thatch(m, f, w, d, high, 1.35 + d * 0.12, st, detail);
        }
    }
}
