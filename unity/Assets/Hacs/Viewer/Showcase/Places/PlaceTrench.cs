using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Viewer.Land;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A battle card's ditch and its bank, drawn on the ground the sim makes of them (pure; 12-22: Cerignola's before the Spanish line). Men go down into it and climb
    /// its bank by the sim's own relief (EnvLie.Relief), and the near Terrain, a sample a metre, cannot hold a ditch a metre and a half across: so the ditch is a fine mesh of dug
    /// earth, its heights the sim's, and the Terrain under it is let down out of its way (<see cref="Lower"/>). Unity's frame about the floor's middle (the sim's z turned over).
    /// </summary>
    public sealed class PlaceTrench
    {
        /// <summary>How far (m) the mesh lies out past the ditch and its bank each side, at least; and how far the Terrain is let down under it.</summary>
        public const double Margin = 1.1, Drop = 2.2;
        private const double Proud = 0.015, Across = 0.12, Along = 0.4, Taper = 0.8;

        private readonly List<double[]> _points;
        private readonly double _low, _high;
        private readonly Func<double, double, double> _relief;

        /// <summary>The ground the ditch is dug in (Unity x, z: the height, m): the Terrain as it was before it was let down (<see cref="On"/>); level where none is given.</summary>
        public Func<double, double, double> Ground = (x, z) => 0;

        /// <summary>
        /// Where a card's ditch is drawn (Unity z), past the fought floor's half depth: on Cerignola's slope to the vines behind the near side and short of the masseria's yard beyond the far one.
        /// </summary>
        public static (double near, double far) Range(double halfZ) => (-(halfZ + 9), halfZ + 18);

        /// <summary>A grid of heights (m, [j * samples + i], Unity's frame) as a ground, straight between its samples.</summary>
        public static Func<double, double, double> On(double[] heights, PlaceRelief.Grid grid) => (x, z) =>
        {
            int n = grid.Samples;
            double u = Math.Max(0, Math.Min(n - 1.0001, (x + grid.Half) / grid.Step)), v = Math.Max(0, Math.Min(n - 1.0001, (z + grid.Half) / grid.Step));
            int i = (int)u, j = (int)v;
            double a = u - i, b = v - j;
            return heights[j * n + i] * (1 - a) * (1 - b) + heights[j * n + i + 1] * a * (1 - b) + heights[(j + 1) * n + i] * (1 - a) * b + heights[(j + 1) * n + i + 1] * a * b;
        };

        /// <summary>The ditch's ends, the sim's z, as drawn (held inside the ground there is).</summary>
        public readonly double From, To;

        private PlaceTrench(Ditch ditch, double from, double to)
        {
            _points = ditch.Points ?? new List<double[]> { new[] { ditch.From[0], ditch.From[1], 1, 1 }, new[] { ditch.To[0], ditch.To[1], 1, 1 } };
            double widest = 1;
            foreach (double[] p in _points) if (p.Length > 3) widest = Math.Max(widest, p[3]);
            _low = ditch.Profile[0][0] * widest;
            _high = ditch.Profile[ditch.Profile.Count - 1][0] * widest;
            _relief = EnvLie.Relief(new Works { Ditches = new List<Ditch> { ditch } });
            From = Math.Max(from, _points[0][1]);
            To = Math.Min(to, _points[_points.Count - 1][1]);
        }

        /// <summary>
        /// The ditches <paramref name="level"/> digs that run along the floor's z (every card's do), between Unity's <paramref name="near"/> and <paramref name="far"/> (z); none for
        /// no level, or one that digs none.
        /// </summary>
        public static List<PlaceTrench> Of(string level, double near, double far)
        {
            var trenches = new List<PlaceTrench>();
            List<Ditch> ditches = LevelWorks.For(level)?.Works?.Ditches;
            if (ditches == null) return trenches;
            foreach (Ditch d in ditches)
            {
                var t = new PlaceTrench(d, -far, -near);
                if (t.To - t.From > 2 * Taper) trenches.Add(t);
            }
            return trenches;
        }

        /// <summary>The ditch's line (the sim's x) at the sim's z.</summary>
        private double Line(double z)
        {
            for (int k = 0; k + 1 < _points.Count; k++)
            {
                double[] a = _points[k], b = _points[k + 1];
                if (z <= b[1] || k + 2 == _points.Count) return a[0] + (b[0] - a[0]) * Math.Max(0, Math.Min(1, (z - a[1]) / Math.Max(1e-9, b[1] - a[1])));
            }
            return _points[0][0];
        }

        // (a ditch's across is to the left of its line: walking toward +z the left is +x, so an offset is an x)
        private double Left(double z) => Line(z) + _low - Margin - 0.5 * TownMesh.Hash((int)Math.Floor(z * 2.5), 1, 71);
        private double Right(double z) => Line(z) + _high + Margin + 0.5 * TownMesh.Hash((int)Math.Floor(z * 2.5), 2, 71);

        /// <summary>The ditch's own depth or bank (m) at the sim's (x, z): the sim's relief, filled in over the last <see cref="Taper"/> m of each end, which lie off the fought floor.</summary>
        public double Dug(double x, double z)
        {
            double end = Math.Max(0, Math.Min(1, Math.Min(z - From, To - z) / Taper));
            return _relief(x, z) * end;
        }

        /// <summary>The drawn ground at the sim's (x, z).</summary>
        public double Height(double x, double z) => Ground(x, -z) + Dug(x, z);

        /// <summary>The darkest the dug earth is drawn, of its own colour (the mesh's shade down in the ditch): earth in a trench's shade at noon is dark brown and one sees
        /// the men in it. Seen 12-26 from above at Cerignola: at 1 + 0.55 x depth the floor of a ditch 1.8 m deep stood at nothing, black as a hole (had the surface taken the shade: the kit's "earth" does not, see "dugearth"); the sun's own
        /// shadow and the occlusion darken it besides.</summary>
        public static double TrenchDark = 0.75;

        /// <summary>Lay the ditch into <paramref name="m"/>: dug earth, darker and wetter down in it.</summary>
        public void Lay(TownMesh m, string surface = "dugearth")
        {
            int along = (int)Math.Ceiling((To - From) / Along), across = (int)Math.Ceiling((_high - _low + 2 * Margin + 0.6) / Across);
            TownMesh.Part part = m.Of(surface);
            int first = part.Positions.Count;
            for (int j = 0; j <= along; j++)
            {
                double z = From + (To - From) * j / along, l = Left(z), r = Right(z);
                for (int i = 0; i <= across; i++)
                {
                    double x = l + (r - l) * i / across, h = Dug(x, z), e = 0.06;
                    var n = new P3(-(Height(x + e, z) - Height(x - e, z)) / (2 * e), 1, (Height(x, z + e) - Height(x, z - e)) / (2 * e));
                    part.Add(new P3(x, Height(x, z) + Proud, -z), n.Unit, x, z, h < 0 ? Math.Max(TrenchDark, 1 + 0.12 * h) : 0.92 + 0.08 * TownMesh.Hash(i, j, 72));
                }
            }
            for (int j = 0; j < along; j++)
                for (int i = 0; i < across; i++)
                {
                    int a = first + j * (across + 1) + i, b = a + across + 1;
                    part.Face(a, a + 1, b + 1, P3.Up);
                    part.Face(a, b + 1, b, P3.Up);
                }
        }

        /// <summary>
        /// Let the Terrain's samples (m, [j * samples + i], Unity's frame) down under the ditch, only those whose every neighbour the mesh covers, so no hole shows past its edge. The
        /// picture's ground alone: the sim reads no Terrain. Returns how many.
        /// </summary>
        public int Lower(double[] heights, PlaceRelief.Grid grid)
        {
            int n = grid.Samples, let = 0;
            for (int j = 0; j < n; j++)
            {
                double z = -grid.X(j);
                if (z - grid.Step < From || z + grid.Step > To) continue;
                for (int i = 0; i < n; i++)
                {
                    double x = grid.X(i);
                    if (!Covers(x - grid.Step, z) || !Covers(x + grid.Step, z)) continue;
                    heights[j * n + i] -= Drop;
                    let++;
                }
            }
            return let;
        }

        private bool Covers(double x, double z)
        {
            for (int s = -1; s <= 1; s++) if (x < Line(z + s) + _low - Margin || x > Line(z + s) + _high + Margin) return false;
            return true;
        }
    }
}
