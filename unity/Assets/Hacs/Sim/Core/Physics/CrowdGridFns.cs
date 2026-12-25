// src/crowdgrid.js (slice C4b): the looks round a man answered from a floor grid of the men's hips (KB spec 2026-11-21-large-battles).
//
// Module state. The source keeps `crowdGrids` ({ think, step }, filled and kept between) and `liveCrowdGrid` (set and restored in withCrowdGrid's
// try/finally) at module level: STATE THAT CHANGES RESULTS (a look answers from the grid while one is live and `null`/`undefined` otherwise), so not a
// memo. It goes through a seam the engine implements (ICrowdGridState: ENGINE-DESIGN 1.3, `Engine.CrowdGrid`, lifetime Step, which E0 already
// declares and probes) and is reached from the world (ICrowdWorld.CrowdGridState): per world (D6), never a static. CROWD_GRID ({ enabled, slack, cell })
// is a table a test or the oracle assigns (ENGINE-DESIGN 1.2): CrowdGridTable, reached through ICrowdWorld.CrowdGridTable (the engine hangs it on Tables).
// The men are ICrowdFighter (`fighter.x`). A grid's fields are ICrowdGridCells, which the generated Engine.CrowdGrid implements in place (CrowdGridEngine.cs); CrowdGridCells and CrowdGridHost are the plain implementations
// and EngineCrowdGridState wraps Engine.CrowdGridState. The engine's World must implement ICrowdWorld (its explicit members, not mine to declare).
//
// JS `undefined` ("no grid live": the caller walks everyone) is `false` of the `out` forms, or null for crowdNear / crowdAnyAlong.
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    // crowdgrid.js:18 CROWD_GRID is CrowdGridTable, generated (Tools~/gen-handlingtables.mjs, Physics/CrowdGridTables.g.cs).

    /// <summary>The fighter field crowdgrid.js reads: `fighter.x`, indexed by particle * 3 + axis (a read past its end is undefined, NaN).</summary>
    // SEAM (C7.1): the engine's Fighter implements this.
    public interface ICrowdFighter
    {
        double[] X { get; }
    }

    /// <summary>The world fields crowdgrid.js reads: `world.fighters` (read live: men are added during a look) and, per world, its grids and table.</summary>
    // SEAM (E0, C7.1): the engine's World implements this (CrowdGridState = world.Engine.CrowdGrid, CrowdGridTable from Tables).
    public interface ICrowdWorld
    {
        IReadOnlyList<ICrowdFighter> Fighters { get; }
        /// <summary>The module state of crowdgrid.js (`crowdGrids`, `liveCrowdGrid`).</summary>
        ICrowdGridState CrowdGridState { get; }
        /// <summary>CROWD_GRID.</summary>
        CrowdGridTable CrowdGridTable { get; }
    }

    /// <summary>crowdgrid.js's module variables: `crowdGrids.think`, `crowdGrids.step` and `liveCrowdGrid` (null: none live).</summary>
    // SEAM (E0): engine.crowdgrid (EngineState.CrowdGrid).
    public interface ICrowdGridState
    {
        ICrowdGridCells Think { get; }
        ICrowdGridCells Step { get; }
        ICrowdGridCells Live { get; set; }
    }

    /// <summary>One grid, as newCrowdGrid() makes it: `{ world, count, cell, minX, minZ, nx, nz, x, z, start, order, loose, found, seen }`.</summary>
    // SEAM (E0): engine.crowdgrid.crowdGrids.think / .step.
    public interface ICrowdGridCells
    {
        /// <summary>The world the grid was filled for (identity only: compared by reference; null once the look is over). An ICrowdWorld.</summary>
        object World { get; set; }
        // (Numbers as JS holds them, doubles, as the generated Engine.CrowdGrid declares them.)
        double Count { get; set; }
        double Cell { get; set; }
        double MinX { get; set; }
        double MinZ { get; set; }
        double Nx { get; set; }
        double Nz { get; set; }
        /// <summary>The men's hips (x, z) at the fill; a Float64Array, grown to twice the count when too short.</summary>
        double[] X { get; set; }
        double[] Z { get; set; }
        /// <summary>Cell k's men are Order[Start[k] .. Start[k + 1]).</summary>
        int[] Start { get; set; }
        int[] Order { get; set; }
        byte[] Seen { get; set; }
        // The two index lists as operations, so the engine's own element types (List&lt;JsValue&gt; loose, List&lt;double&gt; found) are used in place, never copied.
        /// <summary>`loose`: the men whose hips are not a number (always taken in).</summary>
        int LooseCount { get; }
        int LooseAt(int i);
        void LooseClear();
        void LooseAdd(int index);
        /// <summary>`found`: a look's result so far.</summary>
        int FoundCount { get; }
        int FoundAt(int i);
        void FoundClear();
        void FoundAdd(int index);
        /// <summary>`found.sort((a, b) => a - b)`, in place.</summary>
        void FoundSort();
        /// <summary>
        /// A look's visited-cells scratch (perf lane): `VisitMarks[k] == VisitStamp` is cell k visited in the look now running. A look takes a new
        /// stamp (`++VisitStamp`) instead of a fresh set; the marks are grown (zeroed) when too short. Not the source's state: kept by the adapter.
        /// </summary>
        int[] VisitMarks { get; set; }
        int VisitStamp { get; set; }
        /// <summary>crowdFirst's men not yet settled, kept between looks (allocation lane). Not the source's state either.</summary>
        CrowdPending Pending { get; }
    }

    /// <summary>CrowdFirst's scratch: its list of men and its sort's arrays, one look at a time (a look inside a look makes its own).</summary>
    public sealed class CrowdPending
    {
        internal readonly List<CrowdGridFns.Pending> Men = new List<CrowdGridFns.Pending>();
        internal CrowdGridFns.Pending[] SortFrom, SortTo;
        internal bool Busy;
    }

    /// <summary>newCrowdGrid(): an empty grid.</summary>
    public sealed class CrowdGridCells : ICrowdGridCells
    {
        public object World { get; set; }
        public double Count { get; set; }
        public double Cell { get; set; } = 1;
        public double MinX { get; set; }
        public double MinZ { get; set; }
        public double Nx { get; set; }
        public double Nz { get; set; }
        public double[] X { get; set; } = new double[0];
        public double[] Z { get; set; } = new double[0];
        public int[] Start { get; set; } = new int[1];
        public int[] Order { get; set; } = new int[0];
        public byte[] Seen { get; set; } = new byte[0];
        private readonly List<int> _loose = new List<int>();
        private readonly List<int> _found = new List<int>();
        public int LooseCount => _loose.Count;
        public int LooseAt(int i) => _loose[i];
        public void LooseClear() => _loose.Clear();
        public void LooseAdd(int index) => _loose.Add(index);
        public int FoundCount => _found.Count;
        public int FoundAt(int i) => _found[i];
        public void FoundClear() => _found.Clear();
        public void FoundAdd(int index) => _found.Add(index);
        private int[] _sortFrom, _sortTo;
        public void FoundSort() => Js.StableSortAscending(_found, ref _sortFrom, ref _sortTo);
        public int[] VisitMarks { get; set; }
        public int VisitStamp { get; set; }
        public CrowdPending Pending { get; } = new CrowdPending();
    }

    /// <summary>A fresh module state: `crowdGrids = { think: newCrowdGrid(), step: newCrowdGrid() }`, `liveCrowdGrid = null`.</summary>
    public sealed class CrowdGridHost : ICrowdGridState
    {
        public ICrowdGridCells Think { get; } = new CrowdGridCells();
        public ICrowdGridCells Step { get; } = new CrowdGridCells();
        public ICrowdGridCells Live { get; set; }
    }

    public static class CrowdGridFns
    {
        // Math.SQRT1_2
        private const double Sqrt1Over2 = 0.7071067811865476;

        // A Float64Array row read past its end is undefined, NaN once stored or used.
        private static double At(double[] row, int index) => row != null && index < row.Length ? row[index] : double.NaN;

        private static bool IsFinite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);

        // The grid's cell counts are Int32Array sizes in the source: a size that is not a number or is beyond what an array can hold throws here
        // (the JS throws RangeError for a huge typed array, or builds an empty one for NaN).
        private static int Size(double value)
        {
            if (double.IsNaN(value) || value < 0 || value > 1e9) throw new InvalidOperationException("crowd grid: cell count " + value);
            return (int)value;
        }

        /// <summary>A grid of an empty crowd (newCrowdGrid).</summary>
        public static ICrowdGridCells NewCrowdGrid() => new CrowdGridCells();

        /// <summary>Fill a grid with the world's men, by counting sort (cells in a dense block over the men's span, index order within a cell).</summary>
        private static void FillCrowdGrid(CrowdGridTable table, ICrowdGridCells grid, ICrowdWorld world)
        {
            IReadOnlyList<ICrowdFighter> fighters = world.Fighters;
            int count = fighters.Count;
            double cell = table.Cell;
            if (grid.X.Length < count)
            {
                grid.X = new double[count * 2];
                grid.Z = new double[count * 2];
                grid.Order = new int[count * 2];
                grid.Seen = new byte[count * 2];
            }
            grid.LooseClear();
            double minX = double.PositiveInfinity;
            double minZ = double.PositiveInfinity;
            double maxX = double.NegativeInfinity;
            double maxZ = double.NegativeInfinity;
            for (int index = 0; index < count; index += 1)
            {
                double x = At(fighters[index].X, P.Pelvis * 3);
                double z = At(fighters[index].X, P.Pelvis * 3 + 2);
                grid.X[index] = x;
                grid.Z[index] = z;
                if (!IsFinite(x) || !IsFinite(z)) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (z < minZ) minZ = z;
                if (z > maxZ) maxZ = z;
            }
            if (minX > maxX)
            {
                minX = 0;
                maxX = 0;
                minZ = 0;
                maxZ = 0;
            }
            int nx = Size(Math.Floor((maxX - minX) / cell) + 1);
            int nz = Size(Math.Floor((maxZ - minZ) / cell) + 1);
            long cells = (long)nx * nz;
            if (cells > 1000000000L) throw new InvalidOperationException("crowd grid: " + cells + " cells");
            int n = (int)cells;
            if (grid.Start.Length < n + 1) grid.Start = new int[n * 2 + 1];
            int[] start = grid.Start;
            Array.Clear(start, 0, n + 1);
            double[] gx = grid.X;
            double[] gz = grid.Z;
            for (int index = 0; index < count; index += 1)
            {
                if (!IsFinite(gx[index]) || !IsFinite(gz[index])) grid.LooseAdd(index);
                else start[CellOf(gx[index], gz[index], minX, minZ, cell, nz) + 1] += 1;
            }
            for (int k = 0; k < n; k += 1) start[k + 1] += start[k];
            // (Laid from the last man to the first, each cell filled from its end down by its own end in `start`, which then holds its beginning and is moved
            // back a place: the same order as from the first up, with no second array.)
            int laid = start[n];
            for (int index = count - 1; index >= 0; index -= 1)
            {
                if (IsFinite(gx[index]) && IsFinite(gz[index])) grid.Order[--start[CellOf(gx[index], gz[index], minX, minZ, cell, nz) + 1]] = index;
            }
            for (int k = 0; k < n; k += 1) start[k] = start[k + 1];
            start[n] = laid;
            grid.World = world;
            grid.Count = count;
            grid.Cell = cell;
            grid.MinX = minX;
            grid.MinZ = minZ;
            grid.Nx = nx;
            grid.Nz = nz;
        }

        private static int CellOf(double x, double z, double minX, double minZ, double cell, int nz) => (int)(Math.Floor((x - minX) / cell) * nz + Math.Floor((z - minZ) / cell));

        private static ICrowdGridCells GridOf(ICrowdGridState state, string kind)
        {
            if (kind == "think") return state.Think;
            if (kind == "step") return state.Step;
            throw new ArgumentException("crowd grid kind " + kind + " (the source's `crowdGrids[kind]` is undefined: a TypeError)");
        }

        /// <summary>Run `body` with a grid of the world's men live (`kind` "think" or "step"); a look inside answers from it. Nested: the inner one.</summary>
        public static T WithCrowdGrid<T>(string kind, ICrowdWorld world, Func<T> body)
        {
            CrowdGridTable table = world.CrowdGridTable;
            if (!table.Enabled) return body();
            ICrowdGridState state = world.CrowdGridState;
            ICrowdGridCells grid = GridOf(state, kind);
            ICrowdGridCells before = state.Live;
            FillCrowdGrid(table, grid, world);
            state.Live = grid;
            try
            {
                return body();
            }
            finally
            {
                state.Live = before;
                grid.World = null;
            }
        }

        /// <summary>`withCrowdGrid` for a body that returns nothing.</summary>
        public static void WithCrowdGrid(string kind, ICrowdWorld world, Action body) => WithCrowdGrid<object>(kind, world, () =>
        {
            body();
            return null;
        });

        /// <summary>The live grid for this world, or null (none live, switched off, or another world's).</summary>
        private static ICrowdGridCells CrowdGridFor(ICrowdWorld world)
        {
            ICrowdGridCells live = world.CrowdGridState.Live;
            return live != null && ReferenceEquals(live.World, world) ? live : null;
        }

        private static void AddCrowdCells(ICrowdGridCells grid, double fromX, double toX, double fromZ, double toZ, Func<double, double, bool> keep)
        {
            double fx = Js.Max(0, fromX);
            double tx = Js.Min(grid.Nx - 1, toX);
            double fz = Js.Max(0, fromZ);
            double tz = Js.Min(grid.Nz - 1, toZ);
            for (double cx = fx; cx <= tx; cx += 1)
            {
                for (double cz = fz; cz <= tz; cz += 1)
                {
                    if (keep != null && !keep(cx, cz)) continue;
                    int k = (int)(cx * grid.Nz + cz);
                    for (int at = grid.Start[k]; at < grid.Start[k + 1]; at += 1)
                    {
                        int index = grid.Order[at];
                        if (grid.Seen[index] == 0)
                        {
                            grid.Seen[index] = 1;
                            grid.FoundAdd(index);
                        }
                    }
                }
            }
        }

        private static List<ICrowdFighter> FinishCrowdLook(ICrowdGridCells grid, ICrowdWorld world)
        {
            var men = new List<ICrowdFighter>(grid.FoundCount);
            return FinishCrowdLookInto(grid, world, men);
        }

        /// <summary>FinishCrowdLook's work with the men put into `men` (cleared first), which the caller keeps and reuses.</summary>
        private static List<ICrowdFighter> FinishCrowdLookInto(ICrowdGridCells grid, ICrowdWorld world, List<ICrowdFighter> men)
        {
            men.Clear();
            for (int i = 0; i < grid.LooseCount; i += 1)
            {
                int index = grid.LooseAt(i);
                if (grid.Seen[index] == 0) grid.FoundAdd(index);
            }
            for (int index = (int)grid.Count; index < world.Fighters.Count; index += 1) grid.FoundAdd(index);
            for (int k = 0; k < grid.FoundCount; k += 1) if (grid.FoundAt(k) < grid.Count) grid.Seen[grid.FoundAt(k)] = 0;
            grid.FoundSort();
            for (int k = 0; k < grid.FoundCount; k += 1) men.Add(world.Fighters[grid.FoundAt(k)]);
            return men;
        }

        /// <summary>
        /// CrowdNear(world, [[x, z, radius]]) for the one point, the men put into `into` (cleared first; the caller's, kept and reused) instead of a new
        /// list and a new point array: the same men in the same order. False, `into` untouched, with no grid live.
        /// </summary>
        public static bool CrowdNearPointInto(ICrowdWorld world, double x, double z, double radius, List<ICrowdFighter> into)
        {
            ICrowdGridCells grid = CrowdGridFor(world);
            if (grid == null) return false;
            grid.FoundClear();
            double cell = grid.Cell;
            double minX = grid.MinX;
            double minZ = grid.MinZ;
            double reach = radius + world.CrowdGridTable.Slack;
            AddCrowdCells(grid, Math.Floor((x - reach - minX) / cell), Math.Floor((x + reach - minX) / cell), Math.Floor((z - reach - minZ) / cell), Math.Floor((z + reach - minZ) / cell), null);
            FinishCrowdLookInto(grid, world, into);
            return true;
        }

        /// <summary>
        /// The men who may matter to a look: every man within `radius` m of each (x, z) in `points` ([x, z, radius] each), and every man within `width` m
        /// of each segment in `segments` ([ax, az, bx, bz, width] each), in index order, each once; or null with no grid live (the caller then walks
        /// world.fighters as before).
        /// </summary>
        public static List<ICrowdFighter> CrowdNear(ICrowdWorld world, IReadOnlyList<double[]> points = null, IReadOnlyList<double[]> segments = null)
        {
            ICrowdGridCells grid = CrowdGridFor(world);
            if (grid == null) return null;
            if (points == null) points = new double[0][];
            if (segments == null) segments = new double[0][];
            grid.FoundClear();
            double cell = grid.Cell;
            double minX = grid.MinX;
            double minZ = grid.MinZ;
            double slack = world.CrowdGridTable.Slack;
            for (int i = 0; i < points.Count; i += 1)
            {
                double x = At(points[i], 0), z = At(points[i], 1), radius = At(points[i], 2);
                double reach = radius + slack;
                AddCrowdCells(grid, Math.Floor((x - reach - minX) / cell), Math.Floor((x + reach - minX) / cell), Math.Floor((z - reach - minZ) / cell), Math.Floor((z + reach - minZ) / cell), null);
            }
            for (int i = 0; i < segments.Count; i += 1)
            {
                double ax = At(segments[i], 0), az = At(segments[i], 1), bx = At(segments[i], 2), bz = At(segments[i], 3), width = At(segments[i], 4);
                double reach = width + slack;
                double dx = bx - ax;
                double dz = bz - az;
                double length2 = dx * dx + dz * dz;
                // A cell is kept if its middle is within reach plus half its diagonal of the segment.
                double margin = reach + cell * Sqrt1Over2;
                Func<double, double, bool> keep = (cx, cz) =>
                {
                    double mx = minX + (cx + 0.5) * cell - ax;
                    double mz = minZ + (cz + 0.5) * cell - az;
                    double t = length2 > 0 ? Js.Max(0, Js.Min(1, (mx * dx + mz * dz) / length2)) : 0;
                    return JsMath.Hypot(mx - t * dx, mz - t * dz) <= margin;
                };
                AddCrowdCells(grid, Math.Floor((Js.Min(ax, bx) - reach - minX) / cell), Math.Floor((Js.Max(ax, bx) + reach - minX) / cell), Math.Floor((Js.Min(az, bz) - reach - minZ) / cell), Math.Floor((Js.Max(az, bz) + reach - minZ) / cell), keep);
            }
            return FinishCrowdLook(grid, world);
        }

        /// <summary>CrowdNear of one point and one segment, the men put in <paramref name="into"/> (cleared first) with nothing made; false, <paramref name="into"/> untouched, with no grid live.</summary>
        public static bool CrowdNearInto(ICrowdWorld world, double x, double z, double radius, double ax, double az, double bx, double bz, double width, List<ICrowdFighter> into)
        {
            ICrowdGridCells grid = CrowdGridFor(world);
            if (grid == null) return false;
            grid.FoundClear();
            double cell = grid.Cell;
            double minX = grid.MinX;
            double minZ = grid.MinZ;
            double slack = world.CrowdGridTable.Slack;
            double reach = radius + slack;
            AddCrowdCells(grid, Math.Floor((x - reach - minX) / cell), Math.Floor((x + reach - minX) / cell), Math.Floor((z - reach - minZ) / cell), Math.Floor((z + reach - minZ) / cell), null);
            // (AddCrowdCells with CrowdNear's `keep` of a segment written out.)
            reach = width + slack;
            double dx = bx - ax;
            double dz = bz - az;
            double length2 = dx * dx + dz * dz;
            double margin = reach + cell * Sqrt1Over2;
            double fx = Js.Max(0, Math.Floor((Js.Min(ax, bx) - reach - minX) / cell));
            double tx = Js.Min(grid.Nx - 1, Math.Floor((Js.Max(ax, bx) + reach - minX) / cell));
            double fz = Js.Max(0, Math.Floor((Js.Min(az, bz) - reach - minZ) / cell));
            double tz = Js.Min(grid.Nz - 1, Math.Floor((Js.Max(az, bz) + reach - minZ) / cell));
            for (double cx = fx; cx <= tx; cx += 1)
            {
                for (double cz = fz; cz <= tz; cz += 1)
                {
                    double mx = minX + (cx + 0.5) * cell - ax;
                    double mz = minZ + (cz + 0.5) * cell - az;
                    double t = length2 > 0 ? Js.Max(0, Js.Min(1, (mx * dx + mz * dz) / length2)) : 0;
                    if (!(JsMath.Hypot(mx - t * dx, mz - t * dz) <= margin)) continue;
                    int k = (int)(cx * grid.Nz + cz);
                    for (int at = grid.Start[k]; at < grid.Start[k + 1]; at += 1)
                    {
                        int index = grid.Order[at];
                        if (grid.Seen[index] == 0)
                        {
                            grid.Seen[index] = 1;
                            grid.FoundAdd(index);
                        }
                    }
                }
            }
            FinishCrowdLookInto(grid, world, into);
            return true;
        }

        /// <summary>
        /// Each man who may be within `radius` m of (x, z) put to `visit(man)`, in no set order and without a list made: for a look whose answer does not
        /// hang on the order its men come in. False with no grid live (the caller then walks world.fighters as before).
        /// </summary>
        public static bool CrowdEach(ICrowdWorld world, double x, double z, double radius, Action<ICrowdFighter> visit)
        {
            ICrowdGridCells grid = CrowdGridFor(world);
            if (grid == null) return false;
            double cell = grid.Cell;
            double minX = grid.MinX;
            double minZ = grid.MinZ;
            double nz = grid.Nz;
            double reach = radius + world.CrowdGridTable.Slack;
            double fx = Js.Max(0, Math.Floor((x - reach - minX) / cell));
            double tx = Js.Min(grid.Nx - 1, Math.Floor((x + reach - minX) / cell));
            double fz = Js.Max(0, Math.Floor((z - reach - minZ) / cell));
            double tz = Js.Min(nz - 1, Math.Floor((z + reach - minZ) / cell));
            IReadOnlyList<ICrowdFighter> fighters = world.Fighters;
            for (double cx = fx; cx <= tx; cx += 1)
            {
                for (double cz = fz; cz <= tz; cz += 1)
                {
                    int k = (int)(cx * nz + cz);
                    for (int at = grid.Start[k]; at < grid.Start[k + 1]; at += 1) visit(fighters[grid.Order[at]]);
                }
            }
            for (int i = 0; i < grid.LooseCount; i += 1) visit(fighters[grid.LooseAt(i)]);
            for (int index = (int)grid.Count; index < fighters.Count; index += 1) visit(fighters[index]);
            return true;
        }

        /// <summary>CrowdEach's men, in the order it visits them, in a list emptied first: for a caller that would make a delegate for each call.</summary>
        internal static bool CrowdEachInto(ICrowdWorld world, double x, double z, double radius, List<ICrowdFighter> into)
        {
            into.Clear();
            ICrowdGridCells grid = CrowdGridFor(world);
            if (grid == null) return false;
            double cell = grid.Cell;
            double minX = grid.MinX;
            double minZ = grid.MinZ;
            double nz = grid.Nz;
            double reach = radius + world.CrowdGridTable.Slack;
            double fx = Js.Max(0, Math.Floor((x - reach - minX) / cell));
            double tx = Js.Min(grid.Nx - 1, Math.Floor((x + reach - minX) / cell));
            double fz = Js.Max(0, Math.Floor((z - reach - minZ) / cell));
            double tz = Js.Min(nz - 1, Math.Floor((z + reach - minZ) / cell));
            IReadOnlyList<ICrowdFighter> fighters = world.Fighters;
            for (double cx = fx; cx <= tx; cx += 1)
            {
                for (double cz = fz; cz <= tz; cz += 1)
                {
                    int k = (int)(cx * nz + cz);
                    for (int at = grid.Start[k]; at < grid.Start[k + 1]; at += 1) into.Add(fighters[grid.Order[at]]);
                }
            }
            for (int i = 0; i < grid.LooseCount; i += 1) into.Add(fighters[grid.LooseAt(i)]);
            for (int index = (int)grid.Count; index < fighters.Count; index += 1) into.Add(fighters[index]);
            return true;
        }

        /// <summary>
        /// Whether any man within `width` m of the segment from (ax, az) to (bx, bz) passes `test(man)` (which measures him itself): the cells walked from
        /// the segment's start outward, so a man in the way near the start ends it at once. Null (JS undefined) with no grid live.
        /// </summary>
        public static bool? CrowdAnyAlong(ICrowdWorld world, double ax, double az, double bx, double bz, double width, Func<ICrowdFighter, bool> test)
        {
            ICrowdGridCells grid = CrowdGridFor(world);
            if (grid == null) return null;
            double cell = grid.Cell;
            double minX = grid.MinX;
            double minZ = grid.MinZ;
            double nx = grid.Nx;
            double nz = grid.Nz;
            for (int i = 0; i < grid.LooseCount; i += 1) if (test(world.Fighters[grid.LooseAt(i)])) return true;
            for (int index = (int)grid.Count; index < world.Fighters.Count; index += 1) if (test(world.Fighters[index])) return true;
            double reach = width + world.CrowdGridTable.Slack;
            // (A point within reach of the segment is within reach + a quarter cell of a sample, the samples half a cell apart.)
            double around = Math.Ceiling((reach + cell * 0.25) / cell);
            double length = JsMath.Hypot(bx - ax, bz - az);
            double samples = Js.Max(1, Math.Ceiling(length / (cell * 0.5)));
            // (The cells visited: marks stamped with this look's number, in place of a new set a look.)
            if (grid.VisitMarks == null || grid.VisitMarks.Length < grid.Start.Length) grid.VisitMarks = new int[grid.Start.Length];
            int[] marks = grid.VisitMarks;
            int stamp = ++grid.VisitStamp;
            for (double s = 0; s <= samples; s += 1)
            {
                double t = s / samples;
                double gx = Math.Floor((ax + (bx - ax) * t - minX) / cell);
                double gz = Math.Floor((az + (bz - az) * t - minZ) / cell);
                for (double dx = -around; dx <= around; dx += 1)
                {
                    for (double dz = -around; dz <= around; dz += 1)
                    {
                        double cx = gx + dx;
                        double cz = gz + dz;
                        if (cx < 0 || cz < 0 || cx >= nx || cz >= nz) continue;
                        double kd = cx * nz + cz;
                        // (A cell that is not a number holds no men: the source's `start[NaN]` is undefined and its loop does not run.)
                        if (double.IsNaN(kd)) continue;
                        int k = (int)kd;
                        if (marks[k] == stamp) continue;
                        marks[k] = stamp;
                        for (int at = grid.Start[k]; at < grid.Start[k + 1]; at += 1) if (test(world.Fighters[grid.Order[at]])) return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// `pending.sort((a, b) => (a.apart - b.apart) || (a.index - b.index))`, in place. No two have the same index, so the order is total and any
        /// stable sort gives this one: an insertion sort for a few (nothing made), else the merge sort.
        /// </summary>
        private static void SortPending(CrowdPending scratch)
        {
            List<Pending> pending = scratch.Men;
            int n = pending.Count;
            if (n < 2) return;
            if (n > 32)
            {
                Js.StableSort(pending, (a, b) => Js.Or(a.Apart - b.Apart, a.Index - b.Index), ref scratch.SortFrom, ref scratch.SortTo);
                return;
            }
            for (int i = 1; i < n; i++)
            {
                Pending item = pending[i];
                int j = i - 1;
                while (j >= 0 && Js.Or(item.Apart - pending[j].Apart, item.Index - pending[j].Index) < 0)
                {
                    pending[j + 1] = pending[j];
                    j--;
                }
                pending[j + 1] = item;
            }
        }

        internal struct Pending
        {
            public double Apart;
            public int Index;
            public ICrowdFighter Man;
        }

        /// <summary>
        /// The nearest man to (x, z) on the floor, nearer than `within` m, that `accept(man)` passes, among those `counts(man)` lets in: the one a walk over
        /// everyone in index order finds keeping the nearest so far that passes (the first of equals by index). Men are put to `accept` nearest first.
        /// Returns false (JS undefined) with no grid live; else true, and `man` is the one found or null (JS null).
        /// </summary>
        public static bool CrowdFirst(ICrowdWorld world, double x, double z, double within, Func<ICrowdFighter, bool> counts, Func<ICrowdFighter, bool> accept, out ICrowdFighter man)
        {
            man = null;
            ICrowdGridCells grid = CrowdGridFor(world);
            if (grid == null) return false;
            CrowdPending scratch = grid.Pending.Busy ? new CrowdPending() : grid.Pending;
            scratch.Busy = true;
            scratch.Men.Clear();
            try
            {
                return CrowdFirst(world, grid, scratch, x, z, within, counts, accept, out man);
            }
            finally
            {
                scratch.Busy = false;
            }
        }

        private static bool CrowdFirst(ICrowdWorld world, ICrowdGridCells grid, CrowdPending scratch, double x, double z, double within, Func<ICrowdFighter, bool> counts, Func<ICrowdFighter, bool> accept, out ICrowdFighter man)
        {
            man = null;
            double cell = grid.Cell;
            double minX = grid.MinX;
            double minZ = grid.MinZ;
            double nx = grid.Nx;
            double nz = grid.Nz;
            double slack = world.CrowdGridTable.Slack;
            List<Pending> pending = scratch.Men;
            // (Local functions, not delegates: they close over these as a struct, no closure object or delegate made a call.)
            void add(int index)
            {
                ICrowdFighter candidate = world.Fighters[index];
                if (!counts(candidate)) return;
                double apart = JsMath.Hypot(At(candidate.X, P.Pelvis * 3) - x, At(candidate.X, P.Pelvis * 3 + 2) - z);
                if (apart < within) pending.Add(new Pending { Apart = apart, Index = index, Man = candidate });
            }
            for (int i = 0; i < grid.LooseCount; i += 1) add(grid.LooseAt(i));
            for (int index = (int)grid.Count; index < world.Fighters.Count; index += 1) add(index);
            double cx = Math.Floor((x - minX) / cell);
            double cz = Math.Floor((z - minZ) / cell);
            void visit(double gx, double gz)
            {
                if (gx < 0 || gz < 0 || gx >= nx || gz >= nz) return;
                double kd = gx * nz + gz;
                if (double.IsNaN(kd)) return;
                int k = (int)kd;
                for (int at = grid.Start[k]; at < grid.Start[k + 1]; at += 1) add(grid.Order[at]);
            }
            double rings = Js.Max(nx, nz) + Js.Max(Math.Abs(cx), Math.Abs(cz)) + 1;
            for (double ring = 0; ring <= rings + 1; ring += 1)
            {
                if (ring == 0) visit(cx, cz);
                else if (ring <= rings)
                {
                    for (double d = -ring; d <= ring; d += 1)
                    {
                        visit(cx + d, cz - ring);
                        visit(cx + d, cz + ring);
                    }
                    for (double d = -ring + 1; d <= ring - 1; d += 1)
                    {
                        visit(cx - ring, cz + d);
                        visit(cx + ring, cz + d);
                    }
                }
                // Settled: those nearer than any man not yet looked at can be (all, once every ring is done).
                double bound = ring > rings ? double.PositiveInfinity : Js.Min(Js.Min(Js.Min(x - (minX + (cx - ring) * cell), minX + (cx + ring + 1) * cell - x), z - (minZ + (cz - ring) * cell)), minZ + (cz + ring + 1) * cell - z) - slack;
                SortPending(scratch);
                while (pending.Count > 0 && pending[0].Apart < bound)
                {
                    ICrowdFighter first = pending[0].Man;
                    pending.RemoveAt(0);
                    if (accept(first))
                    {
                        man = first;
                        return true;
                    }
                }
                if (bound >= within) return true;
            }
            return true;
        }

        /// <summary>
        /// The nearest man to (x, z) by `measure(man)` (his distance, at least his distance on the floor from (x, z); Infinity if he does not count), the first
        /// of equals by index, as a walk over everyone in index order finds him. Returns false (JS undefined) with no grid live; else true, and `best` is
        /// the man or null.
        /// </summary>
        public static bool CrowdNearest(ICrowdWorld world, double x, double z, Func<ICrowdFighter, double> measure, out ICrowdFighter best) => CrowdNearest(world, x, z, new ByFunction(measure), out best);

        /// <summary>CrowdNearest's `measure`, as a struct (no closure, no delegate made a look).</summary>
        public interface ICrowdMeasure
        {
            double Of(ICrowdFighter man);
        }

        private readonly struct ByFunction : ICrowdMeasure
        {
            private readonly Func<ICrowdFighter, double> _measure;
            public ByFunction(Func<ICrowdFighter, double> measure) { _measure = measure; }
            public double Of(ICrowdFighter man) => _measure(man);
        }

        /// <summary>CrowdNearest by a struct's measure.</summary>
        public static bool CrowdNearest<TMeasure>(ICrowdWorld world, double x, double z, TMeasure measure, out ICrowdFighter best) where TMeasure : struct, ICrowdMeasure
        {
            best = null;
            ICrowdGridCells grid = CrowdGridFor(world);
            if (grid == null) return false;
            double cell = grid.Cell;
            double minX = grid.MinX;
            double minZ = grid.MinZ;
            double nx = grid.Nx;
            double nz = grid.Nz;
            double slack = world.CrowdGridTable.Slack;
            ICrowdFighter found = null;
            double bestIndex = double.PositiveInfinity;
            double bestDistance = double.PositiveInfinity;
            void consider(int index)
            {
                double distance = measure.Of(world.Fighters[index]);
                if (distance < bestDistance || (distance == bestDistance && distance != double.PositiveInfinity && index < bestIndex))
                {
                    found = world.Fighters[index];
                    bestIndex = index;
                    bestDistance = distance;
                }
            }
            for (int i = 0; i < grid.LooseCount; i += 1) consider(grid.LooseAt(i));
            for (int index = (int)grid.Count; index < world.Fighters.Count; index += 1) consider(index);
            double cx = Math.Floor((x - minX) / cell);
            double cz = Math.Floor((z - minZ) / cell);
            void visit(double gx, double gz)
            {
                if (gx < 0 || gz < 0 || gx >= nx || gz >= nz) return;
                double kd = gx * nz + gz;
                if (double.IsNaN(kd)) return;
                int k = (int)kd;
                for (int at = grid.Start[k]; at < grid.Start[k + 1]; at += 1) consider(grid.Order[at]);
            }
            double rings = Js.Max(nx, nz) + Js.Max(Math.Abs(cx), Math.Abs(cz)) + 1;
            for (double ring = 0; ring <= rings; ring += 1)
            {
                // (Nobody near, and more cells gone through than twice the men there are: few men far apart, a castle's household with one stranger in it.
                // Everyone is put to it instead, for the same answer: a man looked at twice changes nothing.)
                if ((2 * ring + 1) * (2 * ring + 1) > 2 * (double)grid.Count + 64)
                {
                    for (int index = 0; index < world.Fighters.Count; index += 1) consider(index);
                    break;
                }
                if (ring == 0) visit(cx, cz);
                else
                {
                    for (double d = -ring; d <= ring; d += 1)
                    {
                        visit(cx + d, cz - ring);
                        visit(cx + d, cz + ring);
                    }
                    for (double d = -ring + 1; d <= ring - 1; d += 1)
                    {
                        visit(cx - ring, cz + d);
                        visit(cx + ring, cz + d);
                    }
                }
                // Every man not yet looked at was, at the fill, outside the square of cells visited: at least this far off on the floor.
                double bound = Js.Min(Js.Min(Js.Min(x - (minX + (cx - ring) * cell), minX + (cx + ring + 1) * cell - x), z - (minZ + (cz - ring) * cell)), minZ + (cz + ring + 1) * cell - z);
                if (bound - slack > bestDistance) break;
            }
            best = found;
            return true;
        }
    }
}
