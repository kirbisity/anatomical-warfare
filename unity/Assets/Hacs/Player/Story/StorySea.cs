// The sea round a story's rock, as numbers (pure; dotnet-places tests it): the plain coast its ground stands on, and the floor the swell runs over.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Story;
using Hacs.Viewer.Showcase.Places;

namespace Hacs.Player
{
    public static class StorySea
    {
        /// <summary>The level the plain coast is made for (m; the mainland's neck is 0). The story's tides (StoryPlace.Water) stand over it: PlaceSea.Rise.</summary>
        public const double Level = -7;

        private static double[] V(double x, double z) => new[] { x, Hacs.Sim.SimSpace.Z(z) };

        /// <summary>
        /// The coast Dunnottar's first night stands on (the simulation's plan, east and north, given through V): the mainland to the west with
        /// the Black Hill a plateau on it, the low neck, the castle's rock in the sea. Every land lies under the story's own ground (the
        /// hill 48, the Fiddle Head 18, the court 26), which is drawn over it.
        /// </summary>
        public static CoastGround Coast() =>
            new CoastGround(CoastGround.Kind.Cliff, Level)
                // (rings go round with the water on their right in Unity's frame)
                .Add(Ring(new[] { V(-40, -3000), V(-6000, -3000), V(-6000, 3000), V(-40, 3000), V(-60, 400), V(-34, 120), V(-26, 40), V(-22, 0), V(-28, -46), V(-40, -130), V(-70, -420) }), 0, 0, 0.3, 61)
                .Add(Ring(new[] { V(-96, -300), V(-700, -420), V(-700, 420), V(-96, 300), V(-92, 60), V(-92, -60) }), 46, 55, 0.2, 67)
                .Add(Ring(new[] { V(100, -34), V(40, -36), V(8, -26), V(2, 0), V(8, 30), V(50, 52), V(110, 57), V(214, 57), V(228, 10), V(214, -44), V(110, -44) }), 15, 8, 0.3, 71);

        // A shore's corners, written going round with the water on their LEFT in the plan (east right, north up), turned to go with the
        // water on their right in the picture when the picture is the plan as it is (SimSpace.True), as CoastGround's rings go.
        private static double[][] Ring(double[][] corners)
        {
            if (Hacs.Sim.SimSpace.True) Array.Reverse(corners);
            return corners;
        }

        /// <summary>The lowest the story's sea stands (m): its lowest tide, or the coast's own level where it has none.</summary>
        public static double Least(StoryPlace place)
        {
            if (place.Water == null) return Level;
            double least = double.PositiveInfinity;
            foreach (KeyValuePair<string, double> tide in place.Water.Levels) least = Math.Min(least, tide.Value);
            return double.IsInfinity(least) ? Level : least;
        }

        /// <summary>
        /// The height (m) of a story's own ground, or of the sea floor about it, at Unity's (x, z), for the sea's map (PlaceSea.StoryFloor, which takes the plain coast where
        /// that is higher): the highest solid that stands on the world's floor; off them the floor falls away as a shore does, from a sand's edge where the sand ends, and
        /// from a cliff's foot (fallen rock a metre or two under low water). NaN where it has sunk under the coast's bed.
        /// </summary>
        public static Func<double, double, double> Floor(StoryPlace place)
        {
            const double cell = 2, slope = 0.24, bed = Level - 7;
            double low = Least(place), reach = (low - bed) / slope;
            var solids = new List<SectionTerrain>();
            double x0 = double.PositiveInfinity, x1 = double.NegativeInfinity, z0 = double.PositiveInfinity, z1 = double.NegativeInfinity;
            // (a beach's ramp is turned by a quarter: its reach either way)
            (double X, double Z) Half(SectionTerrain s) { double c = Math.Abs(Math.Cos(s.Yaw)), n = Math.Abs(Math.Sin(s.Yaw)); return ((s.Size[0] * c + s.Size[1] * n) / 2, (s.Size[0] * n + s.Size[1] * c) / 2); }
            foreach (SectionTerrain solid in place.Ground)
            {
                if (solid.At == null || solid.Size == null || solid.Bottom > 0.01) continue;
                (double hx, double hz) = Half(solid);
                x0 = Math.Min(x0, solid.At[0] - hx); x1 = Math.Max(x1, solid.At[0] + hx); z0 = Math.Min(z0, solid.At[1] - hz); z1 = Math.Max(z1, solid.At[1] + hz);
                solids.Add(solid);
            }
            if (solids.Count == 0) return (x, z) => double.NaN;
            x0 -= reach; x1 += reach; z0 -= reach; z1 += reach;
            int nx = (int)Math.Ceiling((x1 - x0) / cell) + 1, nz = (int)Math.Ceiling((z1 - z0) / cell) + 1;
            var high = new double[nx * nz];
            for (int k = 0; k < high.Length; k++) high[k] = double.NegativeInfinity;
            foreach (SectionTerrain solid in solids)
            {
                (double hx, double hz) = Half(solid);
                double c = Math.Cos(solid.Yaw), s = Math.Sin(solid.Yaw);
                for (int j = (int)Math.Ceiling((solid.At[1] - hz - z0) / cell); j <= (int)((solid.At[1] + hz - z0) / cell); j++)
                    for (int i = (int)Math.Ceiling((solid.At[0] - hx - x0) / cell); i <= (int)((solid.At[0] + hx - x0) / cell); i++)
                    {
                        double dx = x0 + i * cell - solid.At[0], dz = z0 + j * cell - solid.At[1], u = dx * c - dz * s, v = dx * s + dz * c;
                        if (Math.Abs(u) > solid.Size[0] / 2 + 1e-6 || Math.Abs(v) > solid.Size[1] / 2 + 1e-6) continue;
                        double top = solid.Kind == "ramp" ? solid.From.Value + (solid.To.Value - solid.From.Value) * (u / solid.Size[0] + 0.5) : solid.Top ?? 0;
                        high[j * nx + i] = Math.Max(high[j * nx + i], top);
                    }
            }
            // the floor off the solids: the highest that falls away from any of them (there and back over the grid, twice)
            var shelf = new double[high.Length];
            for (int j = 0, k = 0; j < nz; j++)
                for (int i = 0; i < nx; i++, k++)
                    shelf[k] = Math.Min(high[k], low - 1 - 0.8 * PlaceRelief.Noise((x0 + i * cell) / 13, (z0 + j * cell) / 13, 83));
            for (int pass = 0; pass < 4; pass++)
            {
                bool back = (pass & 1) == 1;
                int way = back ? -1 : 1;
                for (int j = back ? nz - 1 : 0; j >= 0 && j < nz; j += way)
                    for (int i = back ? nx - 1 : 0; i >= 0 && i < nx; i += way)
                    {
                        void From(int di, int dj, double far)
                        {
                            int a = i + di, b = j + dj;
                            if (a >= 0 && a < nx && b >= 0 && b < nz) shelf[j * nx + i] = Math.Max(shelf[j * nx + i], shelf[b * nx + a] - far * cell * slope);
                        }
                        From(-way, 0, 1); From(0, -way, 1); From(-way, -way, 1.4142); From(way, -way, 1.4142);
                    }
            }
            for (int k = 0; k < high.Length; k++) high[k] = Math.Max(high[k], shelf[k]);
            return (x, unityZ) =>
            {
                double u = (x - x0) / cell, v = (Hacs.Sim.SimSpace.Z(unityZ) - z0) / cell;
                if (!(u >= 0 && v >= 0 && u < nx - 1 && v < nz - 1)) return double.NaN;
                int k = (int)Math.Round(v) * nx + (int)Math.Round(u);
                return high[k] > bed ? high[k] : double.NaN;
            };
        }
    }
}
