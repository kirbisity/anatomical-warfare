// src/physics/walkfield.js (slice C7.5d): walk fields: how far the nearest man of a side would have to walk to reach any spot of a battlefield
// with works on it (walls gone round, ditches climbed), spread once for the whole field from the men outward (Dijkstra's). Every function in
// the source's order, whole.
// Module state: `walkGrids` (:53, a WeakMap by walls array) is an identity memo, the world's MemoTables.WalkGrids (a walls array is its
// works' own or one wallsOf built from them), seeded from a loaded world by SeedLoaded (not the source's: a JS world is never loaded);
// the heap (:194-221) is scratch, EngineState.WalkHeap (per world). A grid's `steps` is
// a Float32Array ([F32]): a step's cost is stored rounded to single precision, and read back widened (the first ask returns the double, as the
// source's does). Calls into other slices' code are placeholders that throw (inFight: C7.3b).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>WALKFIELD (walkfield.js:20).</summary>
    public static class WalkFieldSpec
    {
        public const double Cell = 1;
        public const double Reach = 18;
        public const double Every = 0.2;
        public const double Sprint = 4.5;
        public const double EndOff = FieldWorksSpec.Walls.Root;
        public const double EndLinks = 2.5;
        public const double Joined = 0.05;
    }

    /// <summary>The open set of a field being made (walkfield.js:194-221: a binary heap of [walk, node] in two typed arrays), kept between fields.</summary>
    public sealed class WalkHeap
    {
        public double[] Keys = new double[1024];
        public int[] Nodes = new int[1024];
        public int Size;
        /// <summary>`walkHeapTop`: the walk of the entry last taken off.</summary>
        public double Top;
    }

    /// <summary>nearestWalk's `{ walk, who, age }`.</summary>
    public sealed class WalkNearest
    {
        public double Walk;
        public double Who;
        public double Age;
    }

    public static class WalkFieldFns
    {
        /// <summary>WALK_NEAR (:48).</summary>
        private const int WalkNear = 2;

        // WALK_STEPS (:49): [[1, 0], [-1, 0], [0, 1], [0, -1], [1, 1], [1, -1], [-1, 1], [-1, -1], [1, 2], [2, 1], [-1, 2], [-2, 1], [1, -2], [2, -1], [-1, -2], [-2, -1]].
        private const int WalkStepCount = 16;

        private static int WalkStepDi(int k)
        {
            switch (k)
            {
                case 0: case 4: case 5: case 8: case 12: return 1;
                case 1: case 6: case 7: case 10: case 14: return -1;
                case 9: case 13: return 2;
                case 11: case 15: return -2;
                default: return 0;
            }
        }

        private static int WalkStepDj(int k)
        {
            switch (k)
            {
                case 2: case 4: case 6: case 9: case 11: return 1;
                case 3: case 5: case 7: case 13: case 15: return -1;
                case 8: case 10: return 2;
                case 12: case 14: return -2;
                default: return 0;
            }
        }

        /// <summary>walkGridOf (:56): the grid for this world's works as they stand (null without walls or ditches).</summary>
        private static Grid WalkGridOf(World world, GridWorks works)
        {
            List<Wall> walls = FieldWorks.WallsOf(works, world);
            if (world.Memo.WalkGrids.TryGetValue(walls, out Grid known)) return known;
            Grid grid = MakeWalkGrid(world.Arena, works, walls);
            world.Memo.WalkGrids.AddOrUpdate(walls, grid);
            return grid;
        }

        /// <summary>
        /// Not the source's (a JS world is never loaded): puts a loaded world's own objects back in the memos the source made them in, so
        /// it goes on as the JS world did. Each walk field's grid under its walls array (walkGrids, :53: walkFieldOf, :304, keeps a field
        /// whose grid is the one asked for, and the grid's step costs are the ones already written) and the grid's works under their spec
        /// (fieldworks.js:192 compiledWorks: a loaded fighter.alongWall.wall is a wall of the works WorksOf hands out). A world with no walk
        /// field has none to give: its works compile afresh. For the load, after LoadProbe (I1 wires it); seeding twice is seeding once.
        /// </summary>
        public static void SeedLoaded(World world)
        {
            if (world.WalkFields == null) return;
            var corners = new List<string>();
            world.WalkFields.KeysInto(corners);
            for (int c = 0; c < corners.Count; c++)
            {
                Grid grid = world.WalkFields[corners[c]]?.Grid;
                if (grid?.Walls == null) continue;
                world.Memo.WalkGrids.AddOrUpdate(grid.Walls, grid);
                if (grid.Works?.Spec != null) world.Memo.CompiledWorks.AddOrUpdate(grid.Works.Spec, grid.Works);
            }
        }

        /// <summary>makeWalkGrid (:64).</summary>
        private static Grid MakeWalkGrid(Arena arena, GridWorks works, List<Wall> walls)
        {
            // The ground the works change a walk over: the walls' lines and the ditches' boxes.
            double low0 = double.PositiveInfinity, low1 = double.PositiveInfinity;
            double high0 = double.NegativeInfinity, high1 = double.NegativeInfinity;
            for (int w = 0; w < walls.Count; w++)
            {
                Take(ref low0, ref low1, ref high0, ref high1, walls[w].A[0], walls[w].A[1]);
                Take(ref low0, ref low1, ref high0, ref high1, walls[w].B[0], walls[w].B[1]);
            }
            for (int d = 0; d < works.Ditches.Count; d++)
            {
                Box box = works.Ditches[d].Box;
                Take(ref low0, ref low1, ref high0, ref high1, box.X[0], box.Z[0]);
                Take(ref low0, ref low1, ref high0, ref high1, box.X[1], box.Z[1]);
            }
            if (low0 > high0) return null;
            // Answered within `reach` of it; every man who could walk there within `reach` stands within `reach` more, so the grid goes that far.
            double floorX = arena.HalfX;
            double floorZ = arena.HalfZ;
            var inner = new Inner { X = new[] { low0 - WalkFieldSpec.Reach, high0 + WalkFieldSpec.Reach }, Z = new[] { low1 - WalkFieldSpec.Reach, high1 + WalkFieldSpec.Reach } };
            double x0 = ClampTo(low0 - 2 * WalkFieldSpec.Reach, floorX);
            double z0 = ClampTo(low1 - 2 * WalkFieldSpec.Reach, floorZ);
            double nx = Js.Max(1, Math.Ceiling((ClampTo(high0 + 2 * WalkFieldSpec.Reach, floorX) - x0) / WalkFieldSpec.Cell));
            double nz = Js.Max(1, Math.Ceiling((ClampTo(high1 + 2 * WalkFieldSpec.Reach, floorZ) - z0) / WalkFieldSpec.Cell));
            double cells = nx * nz;
            // The ends of the walls not joined to another: a node just past each.
            var ends = new List<double[]>();
            for (int w = 0; w < walls.Count; w++)
            {
                Wall wall = walls[w];
                for (int e = 0; e < 2; e++)
                {
                    double[] end = e == 0 ? wall.A : wall.B;
                    double outward = e == 0 ? -1 : 1;
                    bool joined = false;
                    for (int o = 0; o < walls.Count && !joined; o++) joined = !ReferenceEquals(walls[o], wall) && DistanceToWall(walls[o], end) < WalkFieldSpec.Joined;
                    if (joined) continue;
                    double[] node = { end[0] + wall.U[0] * outward * WalkFieldSpec.EndOff, end[1] + wall.U[1] * outward * WalkFieldSpec.EndOff };
                    if (Math.Abs(node[0]) < floorX && Math.Abs(node[1]) < floorZ) ends.Add(node);
                }
            }
            float[] stepsF32 = null;
            Array.Resize(ref stepsF32, (int)(cells * WalkStepCount));
            for (int i = 0; i < stepsF32.Length; i++) stepsF32[i] = Convert.ToSingle(double.NaN);
            var grid = new Grid
            {
                Works = works,
                Walls = walls,
                X0 = x0,
                Z0 = z0,
                Nx = nx,
                Nz = nz,
                Cells = cells,
                Inner = inner,
                Ends = ends,
                // The cost of each step out of each cell (WALK_STEPS order; NaN until first asked), and whether a wall is near enough a cell
                // that a step from it must be checked against them.
                StepsF32 = stepsF32,
                Walled = new byte[(int)cells],
                // Each node's own links beyond the grid's steps: [node, cost] pairs.
                Links = new OrderedMap<double, double[]>(),
            };
            for (int w = 0; w < walls.Count; w++)
            {
                Wall wall = walls[w];
                const double margin = 2 * WalkFieldSpec.Cell + WalkFieldSpec.EndLinks;
                WalkCellOf(grid, Js.Min(wall.A[0], wall.B[0]) - margin, Js.Min(wall.A[1], wall.B[1]) - margin, true, out double i0, out double j0);
                WalkCellOf(grid, Js.Max(wall.A[0], wall.B[0]) + margin, Js.Max(wall.A[1], wall.B[1]) + margin, true, out double i1, out double j1);
                for (double i = i0; i <= i1; i += 1) for (double j = j0; j <= j1; j += 1) grid.Walled[(int)(i * nz + j)] = 1;
            }
            // (The links are grown as the source pushes onto each node's array, then held as the arrays the grid keeps.)
            var links = new OrderedMap<double, List<double>>();
            for (int k = 0; k < ends.Count; k++)
            {
                double[] end = ends[k];
                double node = cells + k;
                WalkCellOf(grid, end[0] - WalkFieldSpec.EndLinks, end[1] - WalkFieldSpec.EndLinks, true, out double i0, out double j0);
                WalkCellOf(grid, end[0] + WalkFieldSpec.EndLinks, end[1] + WalkFieldSpec.EndLinks, true, out double i1, out double j1);
                for (double i = i0; i <= i1; i += 1)
                {
                    for (double j = j0; j <= j1; j += 1)
                    {
                        double[] centre = WalkCentre(grid, i * nz + j);
                        if (JsMath.Hypot(centre[0] - end[0], centre[1] - end[1]) > WalkFieldSpec.EndLinks) continue;
                        Link(links, node, i * nz + j, WalkStepCost(grid, end, centre));
                        Link(links, i * nz + j, node, WalkStepCost(grid, centre, end));
                    }
                }
                for (int m = 0; m < ends.Count; m++)
                {
                    double[] other = ends[m];
                    if (m != k && JsMath.Hypot(other[0] - end[0], other[1] - end[1]) <= 2 * WalkFieldSpec.EndLinks) Link(links, node, cells + m, WalkStepCost(grid, end, other));
                }
            }
            foreach (KeyValuePair<double, List<double>> pair in links) grid.Links[pair.Key] = pair.Value.ToArray(); // js-for-of: in the order the nodes were first linked
            return grid;
        }

        /// <summary>makeWalkGrid's `take(x, z)`.</summary>
        private static void Take(ref double low0, ref double low1, ref double high0, ref double high1, double x, double z)
        {
            low0 = Js.Min(low0, x);
            low1 = Js.Min(low1, z);
            high0 = Js.Max(high0, x);
            high1 = Js.Max(high1, z);
        }

        /// <summary>makeWalkGrid's `clampTo(value, axis)`: not past the floor's edge.</summary>
        private static double ClampTo(double value, double floor) => Js.Max(-floor, Js.Min(floor, value));

        /// <summary>makeWalkGrid's `link(from, to, cost)`.</summary>
        private static void Link(OrderedMap<double, List<double>> links, double from, double to, double cost)
        {
            if (!(cost < double.PositiveInfinity)) return;
            if (!links.TryGetValue(from, out List<double> list)) links[from] = list = new List<double>();
            list.Add(to);
            list.Add(cost);
        }

        /// <summary>walkCellOf (:137): the cell (i, j) of (x, z); clamped into the grid if `clamp`, else false outside it (the source's null).</summary>
        private static bool WalkCellOf(Grid grid, double x, double z, bool clamp, out double i, out double j)
        {
            i = Math.Floor((x - grid.X0) / WalkFieldSpec.Cell);
            j = Math.Floor((z - grid.Z0) / WalkFieldSpec.Cell);
            if (clamp)
            {
                i = Js.Max(0, Js.Min(grid.Nx - 1, i));
                j = Js.Max(0, Js.Min(grid.Nz - 1, j));
                return true;
            }
            return !(i < 0 || j < 0 || i >= grid.Nx || j >= grid.Nz);
        }

        /// <summary>walkCentre (:145): a node's place: a cell's centre, or a wall end's node (the grid's own array).</summary>
        private static double[] WalkCentre(Grid grid, double node)
        {
            if (node >= grid.Cells) return grid.Ends[(int)(node - grid.Cells)];
            double i = Math.Floor(node / grid.Nz);
            double j = node - i * grid.Nz;
            return new[] { grid.X0 + (i + 0.5) * WalkFieldSpec.Cell, grid.Z0 + (j + 0.5) * WalkFieldSpec.Cell };
        }

        /// <summary>distanceToWall (:153): how far a wall's line is from a point.</summary>
        private static double DistanceToWall(Wall wall, double[] at)
        {
            double t = Js.Max(0, Js.Min(wall.Length, (at[0] - wall.A[0]) * wall.U[0] + (at[1] - wall.A[1]) * wall.U[1]));
            return JsMath.Hypot(at[0] - (wall.A[0] + wall.U[0] * t), at[1] - (wall.A[1] + wall.U[1] * t));
        }

        /// <summary>walkCrosses (:159): fieldworks.js's own test.</summary>
        private static bool WalkCrosses(double[] p, double[] q, double[] a, double[] b) => FieldWorks.WallCrosses(p, q, a, b);

        /// <summary>walkStepCost (:165): the walk straight from `from` to `to`: through no wall (Infinity if one is in the way), over the ditches as climbed.</summary>
        private static double WalkStepCost(Grid grid, double[] from, double[] to)
        {
            // (No way at all: climbedDistance would read a slope over nothing.)
            if (Math.Abs(to[0] - from[0]) + Math.Abs(to[1] - from[1]) < 1e-9) return 0;
            for (int w = 0; w < grid.Walls.Count; w++) if (WalkCrosses(from, to, grid.Walls[w].A, grid.Walls[w].B)) return double.PositiveInfinity;
            return grid.Works.Relief ? FieldWorks.ClimbedDistance(grid.Works, from, to) : JsMath.Hypot(to[0] - from[0], to[1] - from[1]);
        }

        /// <summary>gridStepCost (:173): the cost of step `k` out of cell `node` (Infinity off the grid or through a wall), worked out once.</summary>
        private static double GridStepCost(Grid grid, double node, int k)
        {
            int at = (int)(node * WalkStepCount + k);
            double known = grid.StepsF32[at];
            if (!double.IsNaN(known)) return known;
            double i = Math.Floor(node / grid.Nz);
            double j = node - i * grid.Nz;
            double ii = i + WalkStepDi(k);
            double jj = j + WalkStepDj(k);
            double cost = double.PositiveInfinity;
            if (ii >= 0 && jj >= 0 && ii < grid.Nx && jj < grid.Nz)
            {
                double[] from = WalkCentre(grid, node);
                double[] to = WalkCentre(grid, ii * grid.Nz + jj);
                cost = grid.Walled[(int)node] != 0 || grid.Walled[(int)(ii * grid.Nz + jj)] != 0 ? WalkStepCost(grid, from, to) : grid.Works.Relief ? FieldWorks.ClimbedDistance(grid.Works, from, to) : JsMath.Hypot(to[0] - from[0], to[1] - from[1]);
            }
            grid.StepsF32[at] = Convert.ToSingle(cost);
            return cost;
        }

        /// <summary>walkHeapPush (:198).</summary>
        public static void WalkHeapPush(WalkHeap heap, double key, int node)
        {
            if (heap.Size == heap.Keys.Length)
            {
                var keys = new double[heap.Keys.Length * 2];
                var nodes = new int[heap.Nodes.Length * 2];
                Array.Copy(heap.Keys, keys, heap.Keys.Length);
                Array.Copy(heap.Nodes, nodes, heap.Nodes.Length);
                heap.Keys = keys;
                heap.Nodes = nodes;
            }
            int at = heap.Size;
            heap.Size += 1;
            while (at > 0)
            {
                int up = (at - 1) >> 1;
                if (heap.Keys[up] <= key) break;
                heap.Keys[at] = heap.Keys[up];
                heap.Nodes[at] = heap.Nodes[up];
                at = up;
            }
            heap.Keys[at] = key;
            heap.Nodes[at] = node;
        }

        /// <summary>walkHeapPop (:222): takes the least entry off the heap: its node (its walk left in heap.Top).</summary>
        public static int WalkHeapPop(WalkHeap heap)
        {
            int node = heap.Nodes[0];
            heap.Top = heap.Keys[0];
            heap.Size -= 1;
            double key = heap.Keys[heap.Size];
            int last = heap.Nodes[heap.Size];
            int at = 0;
            for (;;)
            {
                int child = 2 * at + 1;
                if (child >= heap.Size) break;
                if (child + 1 < heap.Size && heap.Keys[child + 1] < heap.Keys[child]) child += 1;
                if (heap.Keys[child] >= key) break;
                heap.Keys[at] = heap.Keys[child];
                heap.Nodes[at] = heap.Nodes[child];
                at = child;
            }
            heap.Keys[at] = key;
            heap.Nodes[at] = last;
            return node;
        }

        /// <summary>walkSource (:244): who a side's field is spread from: every man of it still in the fight and in sight.</summary>
        private static bool WalkSource(Fighter fighter, string corner) => fighter.Corner == corner && InFight(fighter) && fighter.Hidden != true;

        /// <summary>physics.js:3982 inFight (C7.3b's).</summary>
        private static bool InFight(Fighter fighter) => throw new NotPortedException("physics.js:3982 inFight (C7.3b)");

        /// <summary>spreadWalkField's `reach(node, walk, from)`.</summary>
        private static void Reach(WalkHeap heap, WalkField field, double node, double walk, double from)
        {
            if (!(walk < field.Dist[(int)node])) return;
            field.Dist[(int)node] = walk;
            field.Who[(int)node] = (int)from;
            WalkHeapPush(heap, walk, (int)node);
        }

        /// <summary>spreadWalkField (:247): spread the field of `corner`'s men over the grid: each node's shortest walk from any of them, and whose.</summary>
        private static void SpreadWalkField(World world, Grid grid, WalkField field, string corner)
        {
            WalkHeap heap = world.Engine.WalkHeap;
            double[] dist = field.Dist;
            int[] who = field.Who;
            for (int n = 0; n < dist.Length; n++) dist[n] = double.PositiveInfinity;
            for (int n = 0; n < who.Length; n++) who[n] = -1;
            heap.Size = 0;
            // Each man to the cells round his own and the wall ends near him, straight; and kept by his cell, for a man near him to ask of him directly.
            field.Near.Clear();
            for (int f = 0; f < world.Fighters.Count; f++)
            {
                Fighter fighter = world.Fighters[f];
                if (!WalkSource(fighter, corner)) continue;
                double[] at = { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };
                if (!WalkCellOf(grid, at[0], at[1], false, out double ci, out double cj)) continue;
                double own = ci * grid.Nz + cj;
                field.Near.TryGetValue(own, out double[] men);
                men = men ?? new double[0];
                Array.Resize(ref men, men.Length + 1);
                men[men.Length - 1] = fighter.Id;
                field.Near[own] = men;
                for (double i = Js.Max(0, ci - 1); i <= Js.Min(grid.Nx - 1, ci + 1); i += 1)
                {
                    for (double j = Js.Max(0, cj - 1); j <= Js.Min(grid.Nz - 1, cj + 1); j += 1)
                    {
                        double node = i * grid.Nz + j;
                        Reach(heap, field, node, WalkStepCost(grid, at, WalkCentre(grid, node)), fighter.Id);
                    }
                }
                for (int k = 0; k < grid.Ends.Count; k++)
                {
                    double[] end = grid.Ends[k];
                    if (JsMath.Hypot(end[0] - at[0], end[1] - at[1]) <= 2 * WalkFieldSpec.EndLinks) Reach(heap, field, grid.Cells + k, WalkStepCost(grid, at, end), fighter.Id);
                }
            }
            while (heap.Size > 0)
            {
                int node = WalkHeapPop(heap);
                double walk = heap.Top;
                if (walk > dist[node]) continue;
                // (Past `reach` nothing is read: it is left there.)
                if (walk > WalkFieldSpec.Reach) break;
                double from = who[node];
                if (node < grid.Cells)
                {
                    for (int k = 0; k < WalkStepCount; k += 1)
                    {
                        double cost = GridStepCost(grid, node, k);
                        if (cost == double.PositiveInfinity) continue;
                        Reach(heap, field, node + WalkStepDi(k) * grid.Nz + WalkStepDj(k), walk + cost, from);
                    }
                }
                if (grid.Links.TryGetValue(node, out double[] links) && links != null)
                    for (int k = 0; k < links.Length; k += 2) Reach(heap, field, links[k], walk + links[k + 1], from);
            }
            field.At = world.Time;
        }

        /// <summary>walkFieldOf (:301): this world's field of `corner`'s men on this grid, made again when WALKFIELD.every old (or the grid changed).</summary>
        private static WalkField WalkFieldOf(World world, Grid grid, string corner)
        {
            if (world.WalkFields == null) world.WalkFields = new OrderedMap<string, WalkField>(true);
            world.WalkFields.TryGetValue(corner, out WalkField field);
            if (field == null || !ReferenceEquals(field.Grid, grid))
            {
                int nodes = (int)(grid.Cells + grid.Ends.Count);
                field = world.WalkFields[corner] = new WalkField { Grid = grid, Dist = new double[nodes], Who = new int[nodes], Near = new OrderedMap<double, double[]>(), At = double.NegativeInfinity };
            }
            if (!(world.Time - field.At < WalkFieldSpec.Every && world.Time >= field.At)) SpreadWalkField(world, grid, field, corner);
            return field;
        }

        /// <summary>
        /// nearestWalk (:317): how far the nearest man of `corner` must walk to reach (x, z) over the works, and who he is; walk Infinity (who -1)
        /// past WALKFIELD.reach. Null where the field says nothing (no walls or ditches, or further than `reach` from all of them).
        /// </summary>
        public static WalkNearest NearestWalk(World world, string corner, double x, double z)
        {
            GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
            if (works == null) return null;
            Grid grid = WalkGridOf(world, works);
            if (grid == null || x < grid.Inner.X[0] || x > grid.Inner.X[1] || z < grid.Inner.Z[0] || z > grid.Inner.Z[1]) return null;
            if (!WalkCellOf(grid, x, z, false, out double ci, out double cj)) return null;
            WalkField field = WalkFieldOf(world, grid, corner);
            double[] at = { x, z };
            double best = double.PositiveInfinity;
            double who = -1;
            // A man of theirs within a cell or two of him: his walk straight to him, from where he stands now.
            for (double i = Js.Max(0, ci - WalkNear); i <= Js.Min(grid.Nx - 1, ci + WalkNear); i += 1)
            {
                for (double j = Js.Max(0, cj - WalkNear); j <= Js.Min(grid.Nz - 1, cj + WalkNear); j += 1)
                {
                    if (!field.Near.TryGetValue(i * grid.Nz + j, out double[] men) || men == null) continue;
                    for (int m = 0; m < men.Length; m++)
                    {
                        double id = men[m];
                        Fighter other = world.Fighters[(int)id];
                        if (WalkSource(other, corner)) Offer(ref best, ref who, WalkStepCost(grid, new[] { other.X[P.Pelvis * 3], other.X[P.Pelvis * 3 + 2] }, at), id);
                    }
                }
            }
            // The last stretch to him from a cell round his own, or from a wall end near him: straight, not through a wall, climbed.
            for (double i = Js.Max(0, ci - 1); i <= Js.Min(grid.Nx - 1, ci + 1); i += 1)
            {
                for (double j = Js.Max(0, cj - 1); j <= Js.Min(grid.Nz - 1, cj + 1); j += 1)
                {
                    int node = (int)(i * grid.Nz + j);
                    LastLeg(grid, at, ref best, ref who, field.Dist[node], field.Who[node], WalkCentre(grid, node), grid.Walled[node] != 0);
                }
            }
            for (int k = 0; k < grid.Ends.Count; k++)
            {
                double[] end = grid.Ends[k];
                int node = (int)(grid.Cells + k);
                if (JsMath.Hypot(end[0] - x, end[1] - z) <= WalkFieldSpec.EndLinks) LastLeg(grid, at, ref best, ref who, field.Dist[node], field.Who[node], end, true);
            }
            if (best > WalkFieldSpec.Reach) return new WalkNearest { Walk = double.PositiveInfinity, Who = -1, Age = world.Time - field.At };
            return new WalkNearest { Walk = best, Who = who, Age = world.Time - field.At };
        }

        /// <summary>nearestWalk's `offer(walk, from)`.</summary>
        private static void Offer(ref double best, ref double who, double walk, double from)
        {
            if (walk < best)
            {
                best = walk;
                who = from;
            }
        }

        /// <summary>nearestWalk's `lastLeg(walk, from, centre, walled)`: the last stretch from a node to (x, z) = `at`.</summary>
        private static void LastLeg(Grid grid, double[] at, ref double best, ref double who, double walk, double from, double[] centre, bool walled)
        {
            // (A climb is never shorter than the straight line: one that cannot win is not climbed.)
            double straight = JsMath.Hypot(at[0] - centre[0], at[1] - centre[1]);
            if (!(walk + straight < best)) return;
            if (walled)
                for (int w = 0; w < grid.Walls.Count; w++) if (WalkCrosses(centre, at, grid.Walls[w].A, grid.Walls[w].B)) return;
            Offer(ref best, ref who, walk + (grid.Works.Relief && straight > 1e-9 ? FieldWorks.ClimbedDistance(grid.Works, centre, at) : straight), from);
        }
    }
}
