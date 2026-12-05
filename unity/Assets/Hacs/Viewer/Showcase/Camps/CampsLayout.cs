using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Camps
{
    /// <summary>A round rod from end A (its bottom) to end B (its top), the radius at each end, the sides, and the tint the page paints on it (props/rural.js ruralRod, ruralTint). The place's frame (the JS's axes).</summary>
    public struct CampRod
    {
        public double Ax, Ay, Az, Bx, By, Bz, RadiusTop, RadiusBottom;
        public int Sides;
        public double R, G, B;
    }

    /// <summary>A box of the given size, centred, with its x, y and z axes turned to the given directions, and the page's tint (props/rural.js ruralBox). <see cref="Nobori"/> is the banner it belongs to (its loop, in the banner's own frame), or -1 for the place's frame.</summary>
    public struct CampBox
    {
        public double Sx, Sy, Sz, Cx, Cy, Cz;
        public double[] Axes; // x, y, z axes, nine numbers
        public double R, G, B;
        public int Nobori;
    }

    /// <summary>A cloth grid, (Columns + 1) by (Rows + 1) points, x y z each, row j = 0 the bottom (props/rural.js ruralGrid).</summary>
    public sealed class CampGrid
    {
        public int Columns, Rows;
        public double[] Positions;
    }

    /// <summary>A side's curtain (maku): its grid in its own frame (the length along x), turned by <see cref="Turn"/> about y and put at (X, 0, 0); the poles it hangs between (z along it).</summary>
    public sealed class CampCurtain
    {
        public int Side;
        public double X, Turn;
        public CampGrid Grid;
        public double[] PolesZ;
    }

    /// <summary>A nobori's cloth: its grid in the banner's own frame (pole up y at the origin, the cloth out along -x), put at (X, 0, Z) turned by <see cref="Turn"/> about y.</summary>
    public sealed class CampNobori
    {
        public int Side, Index;
        public double X, Z, Turn;
        public CampGrid Grid;
    }

    /// <summary>
    /// The layout of Sekigahara's camps as the page lays it out (src/props/rural.js ruralSengokuCamps, called by render.js buildSengoku :1503-1513): the curtains with their poles and ropes, the banners
    /// (nobori) with their poles, crossbars and loops, the palisade along both flanks with its canes, rails and lashings. Pure data and arithmetic, in the JS's axes; the page's own seeds
    /// (ruralRandom(77) for the poles and the palisade, ruralRandom(900 + 13 index + 100 for the east) for each banner's wave). Tests/CampsTests checks every number against Tests/Golden/camps.json, which
    /// unity/Tools~/golden/camps.mjs made by running the page's code. The order of rods and of boxes is the page's own.
    /// </summary>
    public sealed class CampsLayout
    {
        public double HalfX, HalfZ, CurtainX, CurtainLength, PalisadeSpan;
        public double[] PalisadeZ;
        public int PoleGaps;
        public readonly List<CampCurtain> Curtains = new List<CampCurtain>();
        public readonly List<CampNobori> Noboris = new List<CampNobori>();
        public readonly List<CampRod> Rods = new List<CampRod>();
        public readonly List<CampBox> Boxes = new List<CampBox>();

        public const double NoboriPoleHeight = 5.2, NoboriWidth = 0.75, NoboriLength = 3, NoboriTop = 4.85;
        public static readonly double[] BambooTint = { 0.8, 0.72, 0.55 };
        public static readonly double[] RopeTint = { 0.6, 0.5, 0.38 };
        public static readonly double[] RailTint = { 0.9, 0.85, 0.7 };
        public static readonly double[] CordTint = { 0.12, 0.1, 0.08 };

        /// <summary>The page's seeded random (props/rural.js ruralRandom: mulberry32).</summary>
        public sealed class Random
        {
            private int _state;
            public Random(uint seed) { _state = unchecked((int)seed); }
            public double Next()
            {
                unchecked
                {
                    _state = _state + 0x6d2b79f5;
                    int t = Imul(_state ^ (int)((uint)_state >> 15), 1 | _state);
                    t = (t + Imul(t ^ (int)((uint)t >> 7), 61 | t)) ^ t;
                    return (double)((uint)(t ^ (int)((uint)t >> 14))) / 4294967296.0;
                }
            }
            private static int Imul(int a, int b) { unchecked { return a * b; } }
        }

        /// <summary>The camps of a floor <paramref name="halfX"/> by <paramref name="halfZ"/> (render.js buildSengoku: the curtains stand 3.5 m past the floor's ends, the palisade 2.5 m past its flanks).</summary>
        public static CampsLayout Of(double halfX, double halfZ, uint seed = 77)
        {
            var layout = new CampsLayout { HalfX = halfX, HalfZ = halfZ, CurtainX = halfX + 3.5, CurtainLength = 2 * halfZ, PalisadeSpan = halfX, PalisadeZ = new[] { -(halfZ + 2.5), halfZ + 2.5 } };
            layout.Build(seed);
            return layout;
        }

        private void Build(uint seed)
        {
            var random = new Random(seed);
            int gaps = (int)Math.Max(2, Math.Round(CurtainLength / 3.5, MidpointRounding.AwayFromZero));
            PoleGaps = gaps;
            foreach (int side in new[] { -1, 1 })
            {
                var poles = new double[gaps + 1];
                for (int i = 0; i <= gaps; i++) poles[i] = -CurtainLength / 2 + CurtainLength * i / gaps;
                Curtains.Add(new CampCurtain { Side = side, X = side * CurtainX, Turn = Math.PI / 2, Grid = CurtainGrid(CurtainLength, 1.8, 1.3, poles.Length), PolesZ = poles });
                foreach (double z in poles)
                {
                    double x = side * CurtainX + side * 0.05;
                    random.Next(); // the pole's roll (its texture's turn)
                    Rod(x, -0.1, z, x, 2.45, z, 0.045, 0.035, 7, BambooTint);
                }
                // The rope the curtain hangs from, sagging between the poles.
                for (int k = 0; k < poles.Length - 1; k++)
                {
                    const int steps = 6;
                    for (int s = 0; s < steps; s++)
                    {
                        double t0 = (double)s / steps, t1 = (double)(s + 1) / steps;
                        Rod(side * CurtainX, 2.24 - 0.09 * Math.Sin(Math.PI * t0), Lerp(poles[k], poles[k + 1], t0), side * CurtainX, 2.24 - 0.09 * Math.Sin(Math.PI * t1), Lerp(poles[k], poles[k + 1], t1), 0.012, 0.012, 4, RopeTint);
                    }
                }
                // The banners: (x, z) as render.js :1509 lays them out.
                for (int index = 0; index < 7; index++)
                {
                    double bx = side * (HalfX + 1.4 + (index % 2) * 0.8), bz = (index - 3) * (HalfZ + 2) / 3;
                    Nobori(side, index, bx, bz);
                }
            }
            foreach (double z in PalisadeZ) Palisade(z, -PalisadeSpan, PalisadeSpan, 1.6, random);
        }

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;

        private void Rod(double ax, double ay, double az, double bx, double by, double bz, double radiusBottom, double radiusTop, int sides, double[] tint)
        {
            Rods.Add(new CampRod { Ax = ax, Ay = ay, Az = az, Bx = bx, By = by, Bz = bz, RadiusBottom = radiusBottom, RadiusTop = radiusTop, Sides = sides, R = tint[0], G = tint[1], B = tint[2] });
        }

        private void Box(double sx, double sy, double sz, double x, double y, double z, double[] axes, double[] tint, int nobori)
        {
            Boxes.Add(new CampBox { Sx = sx, Sy = sy, Sz = sz, Cx = x, Cy = y, Cz = z, Axes = axes, R = tint?[0] ?? 1, G = tint?[1] ?? 1, B = tint?[2] ?? 1, Nobori = nobori });
        }

        private static readonly double[] Identity = { 1, 0, 0, 0, 1, 0, 0, 0, 1 };

        // ---- the curtain (ruralCurtain)

        private static CampGrid CurtainGrid(double length, double height, double centreY, int poleCount)
        {
            int columns = (int)Math.Ceiling(length / 0.2);
            const int rows = 8;
            double top = centreY + height / 2;
            double span = length / (poleCount - 1);
            var grid = new CampGrid { Columns = columns, Rows = rows, Positions = new double[(columns + 1) * (rows + 1) * 3] };
            for (int j = 0; j <= rows; j++)
            {
                for (int i = 0; i <= columns; i++)
                {
                    double x = -length / 2 + (length * i) / columns;
                    double v = (double)j / rows;
                    double fall = 1 - v;
                    double t = ((x + length / 2) % span) / span;
                    double sag = 0.09 * Math.Sin(Math.PI * t);
                    double y = top - sag - height * fall + 0.03 * Math.Sin(x * 1.7) * fall;
                    double fold = 0.045 * Math.Sin((2 * Math.PI * x) / 0.85 + 0.8 * Math.Sin(x * 0.37)) * (0.35 + 0.65 * fall);
                    double belly = 0.05 * Math.Sin(Math.PI * (((x + length / 2) % span) / span)) * Math.Sin(Math.PI * Math.Min(1, fall * 1.2));
                    int k = (j * (columns + 1) + i) * 3;
                    grid.Positions[k] = x; grid.Positions[k + 1] = y; grid.Positions[k + 2] = fold + belly;
                }
            }
            return grid;
        }

        // ---- a nobori (ruralNobori), put where the page puts it (ruralSengokuCamps :1512-1516)

        private void Nobori(int side, int index, double x, double z)
        {
            var random = new Random((uint)(900 + index * 13 + (side > 0 ? 100 : 0)));
            double phase = random.Next() * 6;
            const int columns = 6, rows = 16;
            double width = NoboriWidth, length = NoboriLength, top = NoboriTop;
            var grid = new CampGrid { Columns = columns, Rows = rows, Positions = new double[(columns + 1) * (rows + 1) * 3] };
            for (int j = 0; j <= rows; j++)
            {
                for (int i = 0; i <= columns; i++)
                {
                    double across = (double)i / columns;
                    double down = 1 - (double)j / rows;
                    double px = -0.05 - across * width;
                    double free = across;
                    double pz = 0.05 * Math.Sin(down * 8 + across * 3 + phase) * free + 0.07 * Math.Sin(down * 2.5 + phase) * free * down + 0.025 * Math.Sin(across * 9 + down * 3);
                    int k = (j * (columns + 1) + i) * 3;
                    grid.Positions[k] = px + 0.02 * Math.Sin(down * 5 + phase) * free;
                    grid.Positions[k + 1] = top - down * length - 0.02 * free * down;
                    grid.Positions[k + 2] = pz;
                }
            }
            double turn = Math.PI / 2 + side * 0.25;
            Noboris.Add(new CampNobori { Side = side, Index = index, X = x, Z = z, Turn = turn, Grid = grid });
            // the pole and the crossbar (rods, in the place's frame), the loops (boxes, in the banner's own)
            Move(turn, x, z, 0, 0, 0, out double pax, out double pay, out double paz);
            Move(turn, x, z, 0, NoboriPoleHeight, 0, out double pbx, out double pby, out double pbz);
            Rod(pax, pay, paz, pbx, pby, pbz, 0.04, 0.03, 7, BambooTint);
            Move(turn, x, z, 0.02, top + 0.03, 0, out double cax, out double cay, out double caz);
            Move(turn, x, z, -width - 0.1, top + 0.03, 0, out double cbx, out double cby, out double cbz);
            Rod(cax, cay, caz, cbx, cby, cbz, 0.02, 0.02, 6, BambooTint);
            int n = Noboris.Count - 1;
            for (int k = 0; k < 7; k++) Box(0.1, 0.05, 0.09, -0.04, top - 0.12 - k * (length / 7), 0, Identity, null, n);
            for (int k = 0; k < 3; k++) Box(0.05, 0.09, 0.06, -0.2 - k * 0.25, top + 0.02, 0, Identity, null, n);
        }

        /// <summary>A point of the banner's own frame in the place's: turned about y (three's makeRotationY: x' = x cos + z sin, z' = -x sin + z cos), then moved to (x, 0, z).</summary>
        public static void Move(double turn, double x, double z, double px, double py, double pz, out double ox, out double oy, out double oz)
        {
            double c = Math.Cos(turn), s = Math.Sin(turn);
            ox = x + px * c + pz * s; oy = py; oz = z - px * s + pz * c;
        }

        // ---- the palisade (ruralPalisade)

        private void Palisade(double z, double from, double to, double gap, Random random)
        {
            double outward = Math.Sign(z) == 0 ? 1 : Math.Sign(z);
            var runs = new[] { new[] { from, -gap }, new[] { gap, to } };
            foreach (double[] run in runs)
            {
                double x0 = run[0], x1 = run[1];
                var canes = new List<double>();
                for (double x = x0; x <= x1 + 1e-6; x += 0.32) canes.Add(x);
                foreach (double x in canes)
                {
                    double radius = 0.04 + random.Next() * 0.015;
                    double height = 1.6 + random.Next() * 0.3;
                    random.Next(); // the roll
                    random.Next(); // the texture's shift
                    double jx = x + (random.Next() - 0.5) * 0.04, tiltX = (random.Next() - 0.5) * 0.04, tiltZ = (random.Next() - 0.5) * 0.04;
                    double tone = 0.85 + random.Next() * 0.25;
                    double g = tone * (0.95 + random.Next() * 0.08);
                    // the cane stands from (0, -0.05, 0) to (0, height, 0), turned by the tilts (three's Euler YXZ with no turn: Rx * Rz) and moved to (jx, 0, z)
                    Tilt(tiltX, tiltZ, 0, -0.05, 0, out double ax, out double ay, out double az);
                    Tilt(tiltX, tiltZ, 0, height, 0, out double bx, out double by, out double bz);
                    Rod(jx + ax, ay, z + az, jx + bx, by, z + bz, radius, radius, 5, new[] { tone, g, tone * 0.9 });
                }
                // Rails: split bamboo either side of the canes, in lengths overlapping as cut.
                foreach (double height in new[] { 0.45, 1.25 })
                {
                    foreach (int side in new[] { -1, 1 })
                    {
                        for (double start = x0 - 0.15; start < x1; start += 3.6)
                        {
                            double end = Math.Min(x1 + 0.15, start + 3.9);
                            double ya = height + (random.Next() - 0.5) * 0.02;
                            double yb = height + (random.Next() - 0.5) * 0.02;
                            Rod(start, ya, z + side * 0.07, end, yb, z + side * 0.07, 0.028, 0.028, 6, RailTint);
                        }
                    }
                    // The lashing at each crossing: a wrap of black cord round rails and cane.
                    foreach (double x in canes) Box(0.03, 0.075, 0.17, x, height, z, Identity, CordTint, -1);
                }
            }
        }

        /// <summary>Euler YXZ with no turn: a vector turned about z by <paramref name="tiltZ"/> first, then about x by <paramref name="tiltX"/>.</summary>
        private static void Tilt(double tiltX, double tiltZ, double x, double y, double z, out double ox, out double oy, out double oz)
        {
            double cz = Math.Cos(tiltZ), sz = Math.Sin(tiltZ);
            double x1 = x * cz - y * sz, y1 = x * sz + y * cz;
            double cx = Math.Cos(tiltX), sx = Math.Sin(tiltX);
            ox = x1; oy = y1 * cx - z * sx; oz = y1 * sx + z * cx;
        }
    }
}
