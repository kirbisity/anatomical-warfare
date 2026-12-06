// src/fearmap.js's functions that read tables and plain values only (slice C8a, census class (a)): readMap, on the map the world keeps
// (world.fearMap.map, the census's FearMap, its grids Float32Array as the source makes them). Making the map and finding the nearest man on it
// read the fighters: C8b's (c8a/CENSUS.md).
using Hacs.Sim.Engine;

using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class FearMapFns
    {
        // ---- fearmap.js:129 readMap ------------------------------------------------------------------------------------------------------

        /// <summary>The value of `grid` at (x, z), between the middles of the four cells round it.</summary>
        public static double ReadMap(FearMap map, float[] gridF32, double x, double z)
        {
            double fi = Js.Max(0, Js.Min(map.Nx - 1.001, (x - map.OriginX) / map.Cell));
            double fk = Js.Max(0, Js.Min(map.Nz - 1.001, (z - map.OriginZ) / map.Cell));
            // (A NaN place reads grid[NaN], undefined: the sum is NaN.)
            if (double.IsNaN(fi) || double.IsNaN(fk)) return double.NaN;
            double i = System.Math.Floor(fi);
            double k = System.Math.Floor(fk);
            double u = fi - i;
            double w = fk - k;
            int at = (int)(k * map.Nx + i);
            int nx = (int)map.Nx;
            return ((double)gridF32[at] * (1 - u) + (double)gridF32[at + 1] * u) * (1 - w) + ((double)gridF32[at + nx] * (1 - u) + (double)gridF32[at + nx + 1] * u) * w;
        }
    }
}
