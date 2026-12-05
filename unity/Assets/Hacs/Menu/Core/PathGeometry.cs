using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>Path geometry for drawing: turns the parsed ops (M L C Q A Z) into ones a vector painter has, M L C Q Z.</summary>
    public static class PathGeometry
    {
        public static IReadOnlyList<PathCommand> ToDrawable(IReadOnlyList<PathCommand> commands)
        {
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            var result = new List<PathCommand>();
            double cx = 0, cy = 0, startX = 0, startY = 0;
            foreach (PathCommand c in commands)
            {
                float[] a = c.Args;
                switch (c.Op)
                {
                    case 'M':
                        result.Add(c);
                        cx = startX = a[0];
                        cy = startY = a[1];
                        break;
                    case 'L':
                        result.Add(c);
                        cx = a[0];
                        cy = a[1];
                        break;
                    case 'C':
                        result.Add(c);
                        cx = a[4];
                        cy = a[5];
                        break;
                    case 'Q':
                        result.Add(c);
                        cx = a[2];
                        cy = a[3];
                        break;
                    case 'Z':
                        result.Add(c);
                        cx = startX;
                        cy = startY;
                        break;
                    case 'A':
                        Arc(result, cx, cy, a[0], a[1], a[2], a[3] != 0, a[4] != 0, a[5], a[6]);
                        cx = a[5];
                        cy = a[6];
                        break;
                    default:
                        throw new FormatException("PathGeometry: unknown op '" + c.Op + "'");
                }
            }
            return result;
        }

        // SVG 1.1 implementation notes F.6.5 (endpoint to centre) and F.6.6 (radii), then <= 90 degrees per cubic.
        private static void Arc(List<PathCommand> result, double x1, double y1, double rx, double ry, double rotation,
            bool large, bool sweep, double x2, double y2)
        {
            if (x1 == x2 && y1 == y2) return; // the same point: the arc is omitted
            rx = Math.Abs(rx);
            ry = Math.Abs(ry);
            if (rx == 0 || ry == 0)
            {
                result.Add(new PathCommand('L', new[] { (float)x2, (float)y2 }));
                return;
            }

            double phi = (rotation % 360) * Math.PI / 180;
            double cos = Math.Cos(phi), sin = Math.Sin(phi);
            double dx = (x1 - x2) / 2, dy = (y1 - y2) / 2;
            double x1p = cos * dx + sin * dy;
            double y1p = -sin * dx + cos * dy;

            double lambda = (x1p * x1p) / (rx * rx) + (y1p * y1p) / (ry * ry);
            if (lambda > 1)
            {
                double s = Math.Sqrt(lambda);
                rx *= s;
                ry *= s;
            }

            double rx2 = rx * rx, ry2 = ry * ry;
            double num = rx2 * ry2 - rx2 * y1p * y1p - ry2 * x1p * x1p;
            double den = rx2 * y1p * y1p + ry2 * x1p * x1p;
            double coef = den == 0 ? 0 : Math.Sqrt(Math.Max(0, num / den));
            if (large == sweep) coef = -coef;
            double cxp = coef * (rx * y1p / ry);
            double cyp = coef * -(ry * x1p / rx);
            double cx = cos * cxp - sin * cyp + (x1 + x2) / 2;
            double cy = sin * cxp + cos * cyp + (y1 + y2) / 2;

            double theta = Angle(1, 0, (x1p - cxp) / rx, (y1p - cyp) / ry);
            double delta = Angle((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry);
            if (!sweep && delta > 0) delta -= 2 * Math.PI;
            else if (sweep && delta < 0) delta += 2 * Math.PI;

            int segments = (int)Math.Ceiling(Math.Abs(delta) / (Math.PI / 2) - 1e-9);
            if (segments < 1) segments = 1;
            double step = delta / segments;
            double k = 4.0 / 3.0 * Math.Tan(step / 4);

            double a0 = theta;
            for (int i = 0; i < segments; i++)
            {
                double a1 = a0 + step;
                double c0 = Math.Cos(a0), s0 = Math.Sin(a0), c1 = Math.Cos(a1), s1 = Math.Sin(a1);
                double e1x = c0 - k * s0, e1y = s0 + k * c0;
                double e2x = c1 + k * s1, e2y = s1 - k * c1;
                bool last = i == segments - 1;
                double ex = last ? x2 : Map(c1, s1, rx, ry, cos, sin, cx, cy, true);
                double ey = last ? y2 : Map(c1, s1, rx, ry, cos, sin, cx, cy, false);
                result.Add(new PathCommand('C', new[]
                {
                    (float)Map(e1x, e1y, rx, ry, cos, sin, cx, cy, true), (float)Map(e1x, e1y, rx, ry, cos, sin, cx, cy, false),
                    (float)Map(e2x, e2y, rx, ry, cos, sin, cx, cy, true), (float)Map(e2x, e2y, rx, ry, cos, sin, cx, cy, false),
                    (float)ex, (float)ey,
                }));
                a0 = a1;
            }
        }

        private static double Map(double ux, double uy, double rx, double ry, double cos, double sin, double cx, double cy, bool x) =>
            x ? cos * rx * ux - sin * ry * uy + cx : sin * rx * ux + cos * ry * uy + cy;

        private static double Angle(double ux, double uy, double vx, double vy)
        {
            double dot = ux * vx + uy * vy;
            double len = Math.Sqrt((ux * ux + uy * uy) * (vx * vx + vy * vy));
            double a = Math.Acos(Math.Max(-1, Math.Min(1, dot / len)));
            return ux * vy - uy * vx < 0 ? -a : a;
        }
    }
}
