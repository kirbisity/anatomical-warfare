using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The floor lock (terrain design S1, section 2.2; pure, no Unity): an authored place's near Terrain over the fought floor and the margin the sim reads is the
    /// sim's own ground, whatever a person sculpts. <see cref="Stamp"/> writes those samples from the sim's height (the world's `works.ground` fields as
    /// Worlds.ArenaOnItsGround lays them: the place's .hland, or EnvLie's lie, read through the viewer's seam to the sim's ground, Land/EnvLie.At, which is the sim's own Terrain.FieldHeight over each field's box as FieldWorks.ReliefAt reads it); <see cref="SameFloor"/>
    /// fails where a sample the Terrain holds is further from the sim's height than Unity's 16-bit heightmap can come. The sim never reads the Terrain: this keeps
    /// the drawn floor the fought one, so nothing the sim does changes. Beyond the margin the land is free.
    /// <para>Frames: the sim's (x, z) is Unity's (x, -z) (LandMeshes, PlaceStage). A grid here is Unity's: sample (i, j) at Unity x = <see cref="Lattice.X"/>(i), z =
    /// <see cref="Lattice.Z"/>(j), heights at [j * samples + i] (PlaceRelief's order) or a TerrainData's [j, i].</para>
    /// <para>Only the ground fields are stamped, not a level's ditches or banks: a place's scene is shared by its levels, and a level's works are its own, drawn by
    /// their own meshes.</para>
    /// </summary>
    public static class PlaceFloorLock
    {
        /// <summary>Unity's heightmap: heights held as 0..<see cref="HeightSteps"/> of the Terrain's size.y (TerrainData's 16-bit samples).</summary>
        public const int HeightSteps = 32766;

        /// <summary>A Terrain's grid of samples: <see cref="Samples"/> a side, <see cref="Step"/> m apart, its first sample at Unity (<see cref="OriginX"/>, <see cref="OriginZ"/>) from the floor's middle.</summary>
        public readonly struct Lattice
        {
            public readonly int Samples;
            public readonly double Step, OriginX, OriginZ;
            public Lattice(int samples, double step, double originX, double originZ) { Samples = samples; Step = step; OriginX = originX; OriginZ = originZ; }
            /// <summary>PlaceRelief's grid, centred on the floor.</summary>
            public static Lattice Of(PlaceRelief.Grid grid) => new Lattice(grid.Samples, grid.Step, -grid.Half, -grid.Half);
            public double X(int i) => OriginX + i * Step;
            public double Z(int j) => OriginZ + j * Step;
        }

        /// <summary>The area locked: the floor's half sizes plus the margin the sim reads (EnvLie: half + margin), about the floor's middle.</summary>
        public readonly struct Area
        {
            public readonly double HalfX, HalfZ;
            public Area(double halfX, double halfZ, double margin) { HalfX = halfX + margin; HalfZ = halfZ + margin; }
            /// <summary>Whether Unity's (x, z) lies in it (the edge in, as PlaceRelief.Weight is 0 there).</summary>
            public bool Holds(double x, double z) => Math.Abs(x) <= HalfX && Math.Abs(z) <= HalfZ;
        }

        /// <summary>
        /// The sim's ground at the sim's (x, z): the sum of the arena's `works.ground` fields over the boxes they cover, each by Terrain.FieldHeight (FieldWorks.ReliefAt's
        /// ground, its ditches left out); 0 where none covers. Null for an arena with no ground (the ring, a place that draws itself, a level floor).
        /// </summary>
        public static Func<double, double, double> SimGround(global::Hacs.Sim.Engine.Arena arena) => SimGround(arena?.Works?.Ground);

        /// <summary><see cref="SimGround(global::Hacs.Sim.Engine.Arena)"/> of the fields themselves (fieldworks `ground`: `at` the middle, `size`, `cells`, `heights`).</summary>
        public static Func<double, double, double> SimGround(IList<global::Hacs.Sim.Engine.Ground> fields)
        {
            if (fields == null || fields.Count == 0) return null;
            // (each field read through the viewer's seam to the sim's ground, Land/EnvLie.At: the sim's own Terrain.FieldHeight over the field's box, 0 outside it)
            var kept = new List<global::Hacs.Viewer.Land.LieField>();
            foreach (global::Hacs.Sim.Engine.Ground f in fields)
                kept.Add(new global::Hacs.Viewer.Land.LieField { AtX = f.At[0], AtZ = f.At[1], Size = f.Size, Cells = f.Cells, Heights = f.Heights, Base = f.Base ?? 0 });
            return (x, z) =>
            {
                double height = 0;
                for (int g = 0; g < kept.Count; g++)
                    if (global::Hacs.Viewer.Land.EnvLie.At(kept[g], x, z, out double h)) height += h;
                return height;
            };
        }

        /// <summary>The sim's ground seen from Unity's frame: Unity's (x, z) is the sim's (x, -z).</summary>
        public static Func<double, double, double> InUnity(Func<double, double, double> sim) => sim == null ? null : (x, z) => sim(x, -z);

        /// <summary>
        /// Write the sim's height (<paramref name="sim"/>, the sim's frame) into every sample of <paramref name="heights"/> (m, [j * samples + i], Unity's frame) that
        /// <paramref name="area"/> holds. Returns how many it wrote.
        /// </summary>
        public static int Stamp(double[] heights, Lattice grid, Area area, Func<double, double, double> sim)
        {
            if (heights == null || sim == null) return 0;
            int n = grid.Samples, written = 0;
            if (heights.Length != n * n) throw new ArgumentException("PlaceFloorLock.Stamp: " + heights.Length + " heights for a grid of " + n + " a side");
            for (int j = 0; j < n; j++)
            {
                double z = grid.Z(j);
                if (Math.Abs(z) > area.HalfZ) continue;
                for (int i = 0; i < n; i++)
                {
                    double x = grid.X(i);
                    if (Math.Abs(x) > area.HalfX) continue;
                    heights[j * n + i] = sim(x, -z);
                    written++;
                }
            }
            return written;
        }

        /// <summary>A Terrain's heights as TerrainData holds them: [j, i] as shares 0..1 of <see cref="Range"/> m above <see cref="Low"/> m (its position's y).</summary>
        public sealed class Unit
        {
            public float[,] Heights;
            public double Low, Range;

            /// <summary>The metres of sample (i, j).</summary>
            public double At(int i, int j) => Low + Heights[j, i] * Range;
        }

        /// <summary>Heights in metres ([j * samples + i]) as a TerrainData takes them (PlaceStage.Lay's scaling: the lowest at 0, the highest at 1, at least a metre's range).</summary>
        public static Unit ToUnit(double[] heights, int samples)
        {
            double low = double.MaxValue, high = double.MinValue;
            foreach (double h in heights) { low = Math.Min(low, h); high = Math.Max(high, h); }
            double range = Math.Max(1, high - low);
            var unit = new float[samples, samples];
            for (int j = 0; j < samples; j++)
                for (int i = 0; i < samples; i++) unit[j, i] = (float)((heights[j * samples + i] - low) / range);
            return new Unit { Heights = unit, Low = low, Range = range };
        }

        /// <summary>A TerrainData's heights in metres ([j * samples + i]): the inverse of <see cref="ToUnit"/>.</summary>
        public static double[] ToMetres(Unit unit)
        {
            int n = unit.Heights.GetLength(0);
            var heights = new double[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++) heights[j * n + i] = unit.At(i, j);
            return heights;
        }

        /// <summary>A share as Unity's 16-bit heightmap keeps it (the nearest of its <see cref="HeightSteps"/> steps).</summary>
        public static float Quantised(float share) => (float)(Math.Round(Math.Max(0, Math.Min(1, (double)share)) * HeightSteps) / HeightSteps);

        /// <summary>Every share of <paramref name="unit"/> quantised in place (what a TerrainData gives back after SetHeights).</summary>
        public static void Quantise(Unit unit)
        {
            int n = unit.Heights.GetLength(0);
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++) unit.Heights[j, i] = Quantised(unit.Heights[j, i]);
        }

        /// <summary>
        /// How far (m) a held sample may lie from the sim's height and still be it: one step of the 16-bit heightmap over <paramref name="range"/> (rounding or truncating,
        /// either way within a step), and the float32 rounding of the share, the Terrain's y and its size.y (a few ulps of the largest metres involved).
        /// </summary>
        public static double Tolerance(double low, double range) => range / HeightSteps + 4.0 * Math.Pow(2, -24) * (Math.Abs(low) + Math.Abs(range) + 1);

        /// <summary>What <see cref="SameFloor"/> found: how many samples it checked, how many were off, and the worst one (Unity's x, z, the held and the sim's heights).</summary>
        public sealed class Check
        {
            public int Checked, Off;
            public double WorstX, WorstZ, WorstHeld, WorstSim, Worst, Tolerance;
            public bool Same => Checked > 0 && Off == 0;

            public override string ToString() => Same
                ? "the floor is the sim's: " + Checked + " samples within " + Tolerance.ToString("0.#####") + " m"
                : Checked == 0 ? "no sample of the floor was checked (the grid does not reach it, or the sim has no ground there)"
                : Off + " of " + Checked + " floor samples are not the sim's (worst at x " + WorstX + ", z " + WorstZ + ": held " + WorstHeld.ToString("0.#####")
                  + " m, the sim's " + WorstSim.ToString("0.#####") + " m, " + Worst.ToString("0.#####") + " m off; the tolerance " + Tolerance.ToString("0.#####") + " m)";
        }

        /// <summary>
        /// Whether every sample of <paramref name="unit"/> (a TerrainData's heights on <paramref name="grid"/>) that <paramref name="area"/> holds is the sim's height
        /// (<paramref name="sim"/>, the sim's frame) within <see cref="Tolerance"/>. A check of no samples is not the same floor.
        /// </summary>
        public static Check SameFloor(Unit unit, Lattice grid, Area area, Func<double, double, double> sim)
        {
            var check = new Check { Tolerance = Tolerance(unit.Low, unit.Range) };
            if (sim == null) return check;
            int n = grid.Samples;
            if (unit.Heights.GetLength(0) != n || unit.Heights.GetLength(1) != n) throw new ArgumentException("PlaceFloorLock.SameFloor: the heights are not the grid's " + n + " a side");
            for (int j = 0; j < n; j++)
            {
                double z = grid.Z(j);
                if (Math.Abs(z) > area.HalfZ) continue;
                for (int i = 0; i < n; i++)
                {
                    double x = grid.X(i);
                    if (Math.Abs(x) > area.HalfX) continue;
                    double held = unit.At(i, j), want = sim(x, -z), off = Math.Abs(held - want);
                    check.Checked++;
                    if (off > check.Tolerance) check.Off++;
                    if (off > check.Worst || check.Checked == 1) { check.Worst = off; check.WorstX = x; check.WorstZ = z; check.WorstHeld = held; check.WorstSim = want; }
                }
            }
            return check;
        }

        /// <summary>
        /// Re-stamp a TerrainData's heights (<paramref name="held"/>) from the sim: to metres, the floor and margin written from <paramref name="sim"/>, back to shares
        /// (the range widened if the sim's ground lies outside it). The rest of the land keeps its metres (within one step of the old heightmap).
        /// </summary>
        public static Unit Restamp(Unit held, Lattice grid, Area area, Func<double, double, double> sim)
        {
            double[] metres = ToMetres(held);
            Stamp(metres, grid, area, sim);
            return ToUnit(metres, grid.Samples);
        }
    }
}
