using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Hacs.Viewer
{
    /// <summary>
    /// The anatomy on a bare hand and the top of a bare foot, as SkinRelief has the body's: how high the skin stands (m) in two layers, what a lean hand shows (the tendons fanning to the
    /// knuckles, the veins, the knuckles' bones and the hollows between them) and what every hand has (the joints' folds, the palm's creases, the nails). The hand's half is laid on the sheet
    /// its mesh's own coordinates are on (src/handmaps.js drew the page's there); the foot's is seen from above (<see cref="FootAt"/>). No UnityEngine here.
    /// </summary>
    public static class HandSkin
    {
        /// <summary>The hand's sheet is the lower half, the foot the upper.</summary>
        public const int Size = 512;
        /// <summary>A texel's width on the skin (m): the hand's both ways, the foot's across and along.</summary>
        private const double HandTexel = 0.00046, FootAcross = 0.13, FootAlong = 0.29, FootFrom = -0.07;

        public sealed class Maps
        {
            /// <summary>The lean layer's rise (m) from texel to texel across and up, then the folds'.</summary>
            public float[] Slopes;
            /// <summary>How far the lean layer stands out (128: not) in red, the blood near the surface in green, the palm's pale skin in blue, the nail in alpha (0.7 its plate, 1 its free edge).</summary>
            public byte[] Form;
            public float[] Lean, Fold;
        }

        private static readonly Lazy<Task<Maps>> Made = new Lazy<Task<Maps>>(() => Task.Run(Make));
        /// <summary>The maps, being made on a worker from the first time they are asked for.</summary>
        public static Task<Maps> Of() => Made.Value;

        /// <summary>How much of the lean layer a man's hands show, by his forearm's <see cref="SkinBuild"/>: little on a fat man, the cords of a starved one.</summary>
        public static float Shows(float muscle, float bone) => Math.Min(1.3f, 0.12f + 0.85f * muscle + 0.9f * bone);

        /// <summary>A place on the foot's top as the mesh has it (m: along to the toes, across to the big toe over the foot's own breadth) on the sheet, 0 to 1 each way.</summary>
        public static void FootAt(double along, double across, out float u, out float v)
        {
            u = (float)Math.Min(1, Math.Max(0, 0.5 + across / FootAcross));
            v = (float)(0.5 + 0.5 * Math.Min(1, Math.Max(0, (along - FootFrom) / FootAlong)));
        }

        // ---- drawing: a line's ridge or groove, a round swell, by the distance on the skin

        private sealed class Sheet
        {
            public readonly float[] Lean = new float[Size * Size], Fold = new float[Size * Size], Red = new float[Size * Size], Pale = new float[Size * Size], Nail = new float[Size * Size];
        }

        private delegate (double X, double Y) Lay(double a, double b);

        /// <summary>Adds <paramref name="height"/> along a smooth line, its profile a bell <paramref name="wide"/> m wide, tapering over its two ends. Points in texels.</summary>
        private static void Line(float[] into, (double X, double Y)[] points, double wide, double height, double texelX, double texelY, double taper = 0.15, bool least = false)
        {
            var path = new List<(double X, double Y)>();
            int steps = points.Length == 2 ? 1 : 8;
            (double X, double Y) P(int k) => points[Math.Min(points.Length - 1, Math.Max(0, k))];
            for (int i = 0; i + 1 < points.Length; i++)
                for (int k = 0; k < steps; k++)
                {
                    double f = (double)k / steps;
                    (double X, double Y) a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2);
                    double At(double pa, double pb, double pc, double pd) => 0.5 * (2 * pb + (pc - pa) * f + (2 * pa - 5 * pb + 4 * pc - pd) * f * f + (3 * pb - pa - 3 * pc + pd) * f * f * f);
                    path.Add((At(a.X, b.X, c.X, d.X), At(a.Y, b.Y, c.Y, d.Y)));
                }
            path.Add(points[points.Length - 1]);
            double reach = 2.6 * wide, lowX = double.MaxValue, lowY = double.MaxValue, highX = double.MinValue, highY = double.MinValue;
            foreach ((double x, double y) in path) { lowX = Math.Min(lowX, x); highX = Math.Max(highX, x); lowY = Math.Min(lowY, y); highY = Math.Max(highY, y); }
            int x0 = Math.Max(0, (int)(lowX - reach / texelX)), x1 = Math.Min(Size - 1, (int)(highX + reach / texelX) + 1), y0 = Math.Max(0, (int)(lowY - reach / texelY)), y1 = Math.Min(Size - 1, (int)(highY + reach / texelY) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double near = double.MaxValue, at = 0;
                    for (int i = 0; i + 1 < path.Count; i++)
                    {
                        double ax = (path[i].X - x) * texelX, ay = (path[i].Y - y) * texelY, dx = (path[i + 1].X - path[i].X) * texelX, dy = (path[i + 1].Y - path[i].Y) * texelY;
                        double t = Math.Min(1, Math.Max(0, -(ax * dx + ay * dy) / Math.Max(1e-12, dx * dx + dy * dy))), ox = ax + t * dx, oy = ay + t * dy, d = ox * ox + oy * oy;
                        if (d < near) { near = d; at = (i + t) / (path.Count - 1); }
                    }
                    double end = Math.Min(1, Math.Min(at, 1 - at) / taper), add = height * Math.Exp(-near / (wide * wide)) * end * (2 - end);
                    int q = y * Size + x;
                    into[q] = (float)(least ? Math.Min(into[q], add) : into[q] + add);
                }
        }

        private static void Swell(float[] into, (double X, double Y) at, double wideX, double wideY, double height, double texelX, double texelY)
        {
            int rx = (int)(2.6 * wideX / texelX) + 1, ry = (int)(2.6 * wideY / texelY) + 1;
            for (int y = Math.Max(0, (int)at.Y - ry); y <= Math.Min(Size - 1, (int)at.Y + ry); y++)
                for (int x = Math.Max(0, (int)at.X - rx); x <= Math.Min(Size - 1, (int)at.X + rx); x++)
                {
                    double dx = (x - at.X) * texelX / wideX, dy = (y - at.Y) * texelY / wideY;
                    into[y * Size + x] += (float)(height * Math.Exp(-dx * dx - dy * dy));
                }
        }

        private static double Smooth(double low, double high, double x) { double t = Math.Min(1, Math.Max(0, (x - low) / (high - low))); return t * t * (3 - 2 * t); }

        /// <summary>A nail: a plate set a little under the fold of skin round its sides and root, its free edge at the far end.</summary>
        private static void Nail(Sheet sheet, double midX, double from, double to, double half, double texelX, double texelY)
        {
            double long2 = (to - from) / 2 * texelY, wide2 = half * texelX, midY = (from + to) / 2;
            for (int y = Math.Max(0, (int)from - 8); y <= Math.Min(Size - 1, (int)to + 8); y++)
                for (int x = Math.Max(0, (int)(midX - half) - 8); x <= Math.Min(Size - 1, (int)(midX + half) + 8); x++)
                {
                    double dx = (x - midX) * texelX / wide2, dy = (y - midY) * texelY / long2;
                    double r = Math.Pow(Math.Pow(Math.Abs(dx), 3.2) + Math.Pow(Math.Abs(dy), 3.2), 1 / 3.2), over = (r - 1) * Math.Min(wide2, long2);
                    int q = y * Size + x;
                    double plate = 1 - Smooth(-0.0005, 0.0003, over);
                    sheet.Nail[q] = Math.Max(sheet.Nail[q], (float)(plate * (0.7 + 0.3 * Smooth(0.78, 0.9, dy))));
                    sheet.Fold[q] += (float)(0.0002 * plate - 0.00035 * Math.Exp(-over * over / (0.0006 * 0.0006)));
                }
        }

        private static Maps Make()
        {
            var sheet = new Sheet();
            DrawHand(sheet);
            DrawFoot(sheet);
            var maps = new Maps { Slopes = new float[Size * Size * 4], Form = new byte[Size * Size * 4], Lean = sheet.Lean, Fold = sheet.Fold };
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    // (the two halves do not know each other's edges)
                    int q = y * Size + x, half = y / (Size / 2), xa = Math.Max(0, x - 1), xb = Math.Min(Size - 1, x + 1), ya = Math.Max(half * Size / 2, y - 1), yb = Math.Min((half + 1) * Size / 2 - 1, y + 1);
                    maps.Slopes[q * 4] = (sheet.Lean[y * Size + xb] - sheet.Lean[y * Size + xa]) / (xb - xa);
                    maps.Slopes[q * 4 + 1] = (sheet.Lean[yb * Size + x] - sheet.Lean[ya * Size + x]) / (yb - ya);
                    maps.Slopes[q * 4 + 2] = (sheet.Fold[y * Size + xb] - sheet.Fold[y * Size + xa]) / (xb - xa);
                    maps.Slopes[q * 4 + 3] = (sheet.Fold[yb * Size + x] - sheet.Fold[ya * Size + x]) / (yb - ya);
                    maps.Form[q * 4] = (byte)Math.Min(255, Math.Max(0, 128 + 127 * sheet.Lean[q] / 0.0016));
                    maps.Form[q * 4 + 1] = Byte(sheet.Red[q]);
                    maps.Form[q * 4 + 2] = Byte(sheet.Pale[q]);
                    maps.Form[q * 4 + 3] = Byte(sheet.Nail[q]);
                }
            return maps;
        }

        private static byte Byte(double x) => (byte)Math.Min(255, Math.Max(0, 255 * x + 0.5));

        private static void DrawHand(Sheet sheet)
        {
            const double T = HandTexel;
            (double X, double Y) Back(double s, double w) { (double x, double y) = HandForm.SheetAt(false, s, w); return (x * Size, y * Size / 2); }
            (double X, double Y) Palm(double s, double w) { (double x, double y) = HandForm.SheetAt(true, s, w); return (x * Size, y * Size / 2); }
            (double X, double Y) Digit(double across, double along) => ((0.75 + 0.25 * across) * Size, along * Size / 2);
            (double X, double Y)[] Path(Lay lay, params double[] sw) { var o = new (double, double)[sw.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = lay(sw[i * 2], sw[i * 2 + 1]); return o; }

            // the palm's skin, and a digit's inner side: paler, pinker, no tendon near it
            for (int y = 0; y < Size / 2; y++)
                for (int x = 0; x < Size; x++)
                {
                    double u = (x + 0.5) / Size, across = (u - 0.75) * 4;
                    sheet.Pale[y * Size + x] = (float)(u < 0.375 ? 0 : u < 0.75 ? Smooth(0.375, 0.41, u) * (1 - Smooth(0.715, 0.75, u)) : Math.Max(1 - Smooth(0.08, 0.26, across), Smooth(0.74, 0.92, across)));
                }

            // the back: the tendons from the wrist to each knuckle, the hollows between the long bones, the knuckles' heads
            for (int f = 0; f < 4; f++)
            {
                double w = HandForm.KnuckleAt(f);
                // (toward the hand's edge the sheet holds the knuckles closer: each as wide as its room to the next)
                double room = double.MaxValue;
                foreach (int next in new[] { f - 1, f + 1 }) if (next >= 0 && next < 4) room = Math.Min(room, Math.Abs(Back(1.0, HandForm.KnuckleAt(next)).X - Back(1.0, w).X) * T);
                double head = Math.Min(0.0062, 0.3 * room);
                Line(sheet.Lean, Path(Back, 0.08, w * 0.3 - 0.01, 0.55, w * 0.74, 0.97, w), Math.Min(0.0023, 0.13 * room), 0.0011, T, T);
                Swell(sheet.Lean, Back(1.0, w), head, 0.0068, 0.0017, T, T);
                Swell(sheet.Red, Back(1.0, w), 0.007, 0.008, 0.55, T, T);
                if (f < 3)
                {
                    double between = (w + HandForm.KnuckleAt(f + 1)) / 2;
                    Line(sheet.Lean, Path(Back, 0.5, between * 0.72, 0.75, between * 0.87, 1.1, between), Math.Min(0.0034, 0.17 * room), -0.0015, T, T, 0.4);
                }
                // (the skin gathered over the knuckle)
                foreach ((double up, double spread, double deep) in new[] { (-0.03, 0.02, 0.6), (-0.012, 0.024, 1.0), (0.008, 0.024, 1.0), (0.026, 0.02, 0.6) })
                {
                    (double kx, double ky) = Back(1.0, w);
                    double bow = f < 2 ? 0.8 : -0.4, rise = up * Size / 2, side = spread * Size;
                    Line(sheet.Fold, new[] { (kx - side, ky + rise - bow), (kx, ky + rise + bow * 1.5), (kx + side, ky + rise - bow) }, 0.0006, -0.00016 * deep, T, T, 0.35);
                }
            }
            // (the hollow at the root of the thumb, between its two tendons)
            Line(sheet.Lean, Path(Back, 0.02, 0.10, 0.25, 0.125, 0.5, 0.17), 0.0018, 0.0011, T, T);
            // the veins, between the tendons and across them
            foreach (double[] run in new[] { new[] { 0.18, -0.13, 0.36, -0.1, 0.58, -0.03, 0.78, -0.012 }, new[] { 0.5, -0.09, 0.66, -0.115, 0.84, -0.115 }, new[] { 0.2, 0.05, 0.4, 0.085, 0.62, 0.09, 0.8, 0.095 }, new[] { 0.4, 0.085, 0.5, 0.02, 0.58, -0.03 } })
                Line(sheet.Lean, Path(Back, run), 0.0015, 0.0007, T, T, 0.25);
            // the wrist's folds
            foreach ((double s, double deep) in new[] { (0.0, 1.0), (0.045, 0.7) })
            {
                Line(sheet.Fold, Path(Back, s, -0.13, s + 0.008, -0.05, s, 0.05, s + 0.008, 0.13), 0.0007, -0.00012 * deep, T, T, 0.25);
                Line(sheet.Fold, Path(Palm, s, -0.13, s + 0.008, -0.05, s, 0.05, s + 0.008, 0.13), 0.0007, -0.00028 * deep, T, T, 0.25);
            }
            // the palm: its three long creases, the line under each finger, the pads' blood
            foreach (double[] crease in new[] { new[] { 0.02, -0.01, 0.2, 0.015, 0.42, 0.06, 0.62, 0.13, 0.74, 0.19 }, new[] { 0.7, 0.19, 0.66, 0.1, 0.6, 0.0, 0.52, -0.1, 0.46, -0.16 }, new[] { 0.74, -0.2, 0.78, -0.1, 0.82, 0.0, 0.89, 0.07, 0.97, 0.1 } })
                Line(sheet.Fold, Path(Palm, crease), 0.0009, -0.0004, T, T);
            for (int f = 0; f < 4; f++) { double w = HandForm.KnuckleAt(f); Line(sheet.Fold, Path(Palm, 1.04, w - 0.035, 1.06, w, 1.04, w + 0.035), 0.0007, -0.0003, T, T); }
            foreach ((double s, double w, double r) in new[] { (0.22, 0.1, 0.012), (0.18, -0.11, 0.01), (0.93, 0.1, 0.007), (0.93, 0.0, 0.007), (0.92, -0.1, 0.007), (0.9, -0.17, 0.006) }) Swell(sheet.Red, Palm(s, w), r, r, 0.45, T, T);

            // a digit, unrolled: the joints' bones, their folds on the back and creases inside, the tendon along it, the nail
            Line(sheet.Lean, Path(Digit, 0.5, 0.02, 0.5, 0.3), 0.0026, 0.0005, T, T, 0.3);
            foreach ((double along, int lines, double wide, double tall, double knob) in new[] { (0.02, 3, 0.2, 0.02, 0.0), (1.0 / 3, 5, 0.19, 0.032, 0.0009), (2.0 / 3, 3, 0.16, 0.014, 0.0005) })
            {
                if (knob > 0) foreach (double to in new[] { 0.34, 0.66 }) Swell(sheet.Lean, Digit(to, along), 0.005, 0.0055, knob, T, T);
                Swell(sheet.Red, Digit(0.5, along), 0.008, 0.007, 0.5, T, T);
                for (int line = 0; line < lines; line++)
                {
                    double offset = ((double)line / (lines - 1) - 0.5) * 2, y = along + offset * tall, half = wide * Math.Sqrt(Math.Max(0.15, 1 - offset * offset * 0.75)), bow = offset * tall * 0.5;
                    if (y - Math.Abs(bow) < 0) continue;
                    Line(sheet.Fold, Path(Digit, 0.5 - half, y - bow, 0.5, y + bow * 0.4, 0.5 + half, y - bow), 0.00055, -0.0002, T, T, 0.3);
                }
            }
            Swell(sheet.Red, Digit(0.0, 0.88), 0.008, 0.01, 0.4, T, T);
            Swell(sheet.Red, Digit(1.0, 0.88), 0.008, 0.01, 0.4, T, T);
            foreach ((double along, double deep) in new[] { (0.045, 1.0), (0.32, 1.0), (0.345, 0.7), (0.668, 0.95) })
            {
                Line(sheet.Fold, Path(Digit, 0.0, along, 0.2, along), 0.0006, -0.00032 * deep, T, T, 1e-3);
                Line(sheet.Fold, Path(Digit, 0.8, along, 1.0, along), 0.0006, -0.00032 * deep, T, T, 1e-3);
            }
            (double nx, double low) = Digit(0.5, 0.775);
            Nail(sheet, nx, low, 0.965 * Size / 2, 0.135 * 0.25 * Size, T, T);
        }

        private static void DrawFoot(Sheet sheet)
        {
            const double X = FootAcross / Size, Y = FootAlong / (Size / 2);
            // (along and across in metres, to texels: the toes lean out with the slant of the foot's own plan)
            (double X, double Y) At(double along, double across) { FootAt(along + Footwear.Lean * across, across, out float u, out float v); return (u * Size, v * Size); }
            (double X, double Y)[] Path(params double[] ac) { var o = new (double, double)[ac.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = At(ac[i * 2], ac[i * 2 + 1]); return o; }
            for (int toe = 0; toe < 5; toe++)
            {
                (double mid, double wide, double root, double length) = Footwear.ToeAt(toe);
                double tendon = toe == 0 ? 0.0016 : 0.001;
                // the tendons from the front of the ankle to each toe, the hollows between the long bones, the joint each toe bends by
                Line(sheet.Lean, Path(0.02, toe == 0 ? 0.012 : -0.002 - 0.002 * toe, 0.075, mid * 0.62, root, mid, root + 0.3 * length, mid * 1.02), toe == 0 ? 0.0028 : 0.0021, tendon, X, Y, 0.2);
                if (toe < 4)
                {
                    double between = (mid + Footwear.ToeAt(toe + 1).Mid) / 2;
                    Line(sheet.Lean, Path(0.07, between * 0.7, 0.1, between * 0.85, root + 0.004, between), 0.0034, -0.0009, X, Y, 0.35);
                }
                Swell(sheet.Lean, At(root + 0.45 * length, mid * 1.03), 0.3 * wide, 0.005, 0.0006, X, Y);
                Swell(sheet.Red, At(root + 0.45 * length, mid * 1.03), 0.4 * wide, 0.007, 0.5, X, Y);
                foreach (double t in new[] { 0.36, 0.44, 0.52 })
                {
                    (double x, double y) = At(root + t * length, mid * 1.03);
                    double side = 0.3 * wide / X;
                    Line(sheet.Fold, new[] { (x - side, y), (x + side, y) }, 0.0011, -0.0002, X, Y, 0.3);
                }
                (double nx, double ny) = At(root + 0.68 * length, mid * 1.045);
                Nail(sheet, nx, ny, ny + 0.27 * length / Y, 0.33 * wide / X, X, Y);
            }
            // the veins' arch over the instep, and the two it runs back into
            foreach (double[] run in new[] { new[] { 0.055, 0.034, 0.09, 0.03, 0.108, 0.008, 0.1, -0.018, 0.07, -0.036 }, new[] { 0.0, 0.03, 0.03, 0.036, 0.055, 0.034 }, new[] { 0.108, 0.008, 0.125, 0.018 }, new[] { 0.1, -0.018, 0.12, -0.02 } })
                Line(sheet.Lean, Path(run), 0.0017, 0.0008, X, Y, 0.2);
        }
    }
}
