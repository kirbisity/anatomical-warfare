// src/physics/terrain.js (slice C3a): static scenery in the physics, solids compiled into a grid and queried (floorAt, pushOut, rayBlocked, sweepReach ...).
// Pure maths on plain data. Module state: none in the source (the stamps live on the terrain and its parts, as there). Config is passed in (`tables.Config`).
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>The kinds of solid (the JS `SHAPES` set).</summary>
    public enum SolidShape { Slab, Ramp, Stairs, Field, Wall, Ceiling }

    /// <summary>
    /// A solid as a stage file writes it (the argument of createTerrain): plain data. A number the source reads as `undefined` when absent is null here;
    /// `kind` and the arrays are checked by createTerrain as the source checks them.
    /// </summary>
    public sealed class SolidSpec
    {
        public string Kind;
        public double[] At;
        public double[] Size;
        public double? Yaw;
        public double? Top;
        public double? Bottom;
        public double? From;
        public double? To;
        public double? Steps;
        public double? Rise;
        public double[] Cells;
        public double[] Heights;
        public string Id;
        public string Style;
    }

    /// <summary>
    /// A solid compiled for the queries: every one has this one shape (terrain.js compile). The state's `world.arena.terrain.solids[]` too
    /// (slice E2, OWNED_ELSEWHERE): each field is its key in camelCase, in the literal's order ([JsKeys]); the shape is its JS string
    /// (`slab` ... `ceiling`, the snapshot codec's enum rule: the member's name, first letter small).
    /// </summary>
    [Engine.JsKeys("id,shape,cx,cz,hu,hv,cos,sin,bottom,top,lo,hi,steps,rise,ex,ez,stamp,low,rail,nu,nv,heights")]
    public sealed partial class Solid
    {
        public string Id;
        public SolidShape Shape;
        public double Cx;
        public double Cz;
        public double Hu;
        public double Hv;
        public double Cos;
        public double Sin;
        public double Bottom;
        public double Top;
        public double Lo;
        public double Hi;
        public double Steps;
        public double Rise;
        public double Ex;
        public double Ez;
        public double Stamp;
        public bool Low;
        public bool Rail;
        public double Nu;
        public double Nv;
        public double[] Heights;
    }

    /// <summary>
    /// A terrain: `{ solids, sea, cell, grid, stamp, normal, ceilings }`. The grid is read-only after createTerrain; `Stamp` and `Normal` are written
    /// by the queries. The state's `world.arena.terrain` and the ground plans' key (slice E2, OWNED_ELSEWHERE): its public fields are the keys.
    /// </summary>
    [Engine.JsKeys("solids,sea,cell,grid,stamp,normal,ceilings")]
    public sealed partial class TerrainData
    {
        public List<Solid> Solids;
        public double Sea;
        public double Cell;
        public OrderedMap<double, List<Solid>> Grid;
        public double Stamp;
        public double[] Normal = new double[2];
        public bool Ceilings;
        /// <summary>Something here hangs over a floor (a lintel, a beam, an upper floor): Unity's own, no key of the source's.</summary>
        public bool Overhead { get; internal set; }

        private readonly List<Solid> _none = new List<Solid>();

        /// <summary>The empty list a cell without solids gives (the JS NO_SOLIDS): never written. Not a key (a property, not a field).</summary>
        public List<Solid> None => _none;

        /// <summary>This terrain turned over in z (TurnedGround.cs), once it has been asked for, and the margin it was laid on its grid with. Not keys.</summary>
        internal TerrainData Over;
        internal double OverMargin;
    }

    /// <summary>One angle's result of feelers.</summary>
    public sealed class Feeler
    {
        public double Angle;
        public double Free;
        public double[] Normal;
        public bool Edge;
    }

    /// <summary>feelers' options object: null means absent (the source's destructuring defaults).</summary>
    public sealed class FeelerOptions
    {
        public double? Reach, Step, Drop, WallLow;
    }

    /// <summary>windingStairs' and windingTread's argument; Start, Turn and From have the source's defaults.</summary>
    public sealed class WindingSpec
    {
        public double[] At;
        public double Inner, Outer;
        public double Start = 0;
        public double Turn = Math.PI * 2;
        public double Steps;
        public double From = 0;
        public double Rise;
        public double? Bottom;
        public string Id;
    }

    /// <summary>The terrain as the camera's arm sees the world (terrainWorld): reach, pivot, free.</summary>
    public sealed class TerrainWorld
    {
        private readonly Config _config;
        private readonly TerrainData _terrain;

        public TerrainWorld(Config config, TerrainData terrain)
        {
            _config = config;
            _terrain = terrain;
        }

        public double Reach(double[] from, double[] dir, double length, double radius = 0.3) => Terrain.SweepReach(_terrain, from, dir, length, radius);

        public double[] Pivot(double[] point, double radius = 0.3) => Terrain.ClearOfSolids(_config, _terrain, point, radius);

        /// <summary>`free(point, radius)`: radius undefined reaches solidAt's `grow = 0` default.</summary>
        public bool Free(double[] point, double radius = 0) => Terrain.SolidAt(_terrain, point[0], point[1], point[2], radius) == null;
    }

    public static partial class Terrain
    {
        // terrain.js:63 LOW_WALL: LowWall, generated (Tools~/gen-physicsconsts.mjs, Physics/PhysicsConsts.g.cs).

        private static double CellKey(double cx, double cz) => (cx + 32768) * 65536 + (cz + 32768);

        private static bool IsGraded(Solid part) => part.Shape == SolidShape.Ramp || part.Shape == SolidShape.Stairs || part.Shape == SolidShape.Field;

        private static bool IsFinite(double? x) => x.HasValue && !double.IsNaN(x.Value) && !double.IsInfinity(x.Value);

        private static string ShapeName(SolidShape shape)
        {
            switch (shape)
            {
                case SolidShape.Slab: return "slab";
                case SolidShape.Ramp: return "ramp";
                case SolidShape.Stairs: return "stairs";
                case SolidShape.Field: return "field";
                case SolidShape.Wall: return "wall";
                default: return "ceiling";
            }
        }

        /// <summary>heights[index] where the index may be fractional or out of range (a hole of JS's array: undefined, which makes the sum NaN).</summary>
        private static double HeightAt(double[] heights, double index)
        {
            if (!(index >= 0 && index < heights.Length)) return double.NaN;
            int k = (int)index;
            return k == index ? heights[k] : double.NaN;
        }

        private static void Need(SolidSpec source, string shape, string name, double? value)
        {
            if (!IsFinite(value)) throw new ArgumentException("terrain: " + shape + " " + (source.Id ?? "") + " needs a number for \"" + name + "\"");
        }

        /// <summary>A solid compiled for the queries.</summary>
        private static Solid Compile(SolidSpec source)
        {
            SolidShape shape;
            switch (source.Kind)
            {
                case "slab": shape = SolidShape.Slab; break;
                case "ramp": shape = SolidShape.Ramp; break;
                case "stairs": shape = SolidShape.Stairs; break;
                case "field": shape = SolidShape.Field; break;
                case "wall": shape = SolidShape.Wall; break;
                case "ceiling": shape = SolidShape.Ceiling; break;
                default: throw new ArgumentException("terrain: unknown solid kind \"" + (source.Kind ?? "undefined") + "\"");
            }
            string name = ShapeName(shape);
            double[] at = source.At, size = source.Size;
            if (at == null || at.Length != 2 || size == null || size.Length != 2 || !IsFinite(at[0]) || !IsFinite(at[1]) || !IsFinite(size[0]) || !IsFinite(size[1]))
                throw new ArgumentException("terrain: " + name + " " + (source.Id ?? "") + " needs at: [x, z] and size: [length, width]");
            double yaw = source.Yaw ?? 0;
            var part = new Solid
            {
                Id = source.Id, Shape = shape, Cx = at[0], Cz = at[1], Hu = size[0] / 2, Hv = size[1] / 2, Cos = JsMath.Cos(yaw), Sin = JsMath.Sin(yaw),
                Bottom = source.Bottom ?? double.NegativeInfinity, Top = 0, Lo = 0, Hi = 0, Steps = 1, Rise = 0, Ex = 0, Ez = 0, Stamp = 0, Low = false, Rail = false, Nu = 0, Nv = 0, Heights = null,
            };
            if (shape == SolidShape.Slab)
            {
                Need(source, name, "top", source.Top);
                part.Top = part.Lo = part.Hi = source.Top.Value;
            }
            else if (shape == SolidShape.Ramp)
            {
                Need(source, name, "from", source.From);
                Need(source, name, "to", source.To);
                part.Lo = source.From.Value;
                part.Hi = source.To.Value;
                part.Top = Js.Max(part.Lo, part.Hi);
            }
            else if (shape == SolidShape.Stairs)
            {
                Need(source, name, "steps", source.Steps);
                Need(source, name, "from", source.From);
                Need(source, name, "rise", source.Rise);
                part.Steps = Js.Max(1, Js.Round(source.Steps.Value));
                part.Rise = source.Rise.Value;
                part.Lo = source.From.Value;
                part.Hi = source.From.Value + part.Steps * source.Rise.Value;
                part.Top = Js.Max(part.Lo, part.Hi);
            }
            else if (shape == SolidShape.Field)
            {
                double[] cells = source.Cells;
                double nu = cells != null && cells.Length > 0 ? cells[0] : double.NaN;
                double nv = cells != null && cells.Length > 1 ? cells[1] : double.NaN;
                if (!(nu >= 1) || !(nv >= 1) || source.Heights == null || source.Heights.Length != (nu + 1) * (nv + 1))
                    throw new ArgumentException("terrain: field " + (source.Id ?? "") + " needs cells: [nu, nv] and (nu + 1) * (nv + 1) heights");
                part.Nu = nu;
                part.Nv = nv;
                part.Heights = source.Heights;
                part.Lo = double.PositiveInfinity;
                part.Hi = double.NegativeInfinity;
                for (int index = 0; index < source.Heights.Length; index += 1)
                {
                    double height = source.Heights[index];
                    if (!IsFinite(height)) throw new ArgumentException("terrain: field " + (source.Id ?? "") + " has a height that is not a number");
                    if (height < part.Lo) part.Lo = height;
                    if (height > part.Hi) part.Hi = height;
                }
                part.Top = part.Hi;
            }
            else if (shape == SolidShape.Wall)
            {
                Need(source, name, "bottom", source.Bottom);
                Need(source, name, "top", source.Top);
                part.Top = source.Top.Value;
                // A fence (posts and rails: a body cannot pass it, the eye sees through it) is nothing to the camera; a low wall (a parapet's) is gone over with a hand's breadth, not the ball's whole radius (partReach).
                part.Rail = source.Style == "fence";
                part.Low = source.Top.Value - source.Bottom.Value <= LowWall;
            }
            else
            {
                Need(source, name, "bottom", source.Bottom);
                part.Top = source.Top ?? source.Bottom.Value + 0.5;
            }
            part.Ex = Math.Abs(part.Cos) * part.Hu + Math.Abs(part.Sin) * part.Hv;
            part.Ez = Math.Abs(part.Sin) * part.Hu + Math.Abs(part.Cos) * part.Hv;
            return part;
        }

        /// <summary>
        /// The height of a grid of heights (`nu` x `nv` cells, heights at their corners: index i + j * (nu + 1)) at the point `su`, `sv` of the
        /// way across it (0..1 each, clamped): each cell two flat triangles split on the diagonal from its (i, j) corner. The one function
        /// for a field solid's floor and for whatever draws it.
        /// </summary>
        public static double FieldHeight(double[] heights, double nu, double nv, double su, double sv)
        {
            double fu = Js.Max(0, Js.Min(1, su)) * nu;
            double fv = Js.Max(0, Js.Min(1, sv)) * nv;
            double i = Js.Min(nu - 1, Math.Floor(fu));
            double j = Js.Min(nv - 1, Math.Floor(fv));
            double a = fu - i;
            double b = fv - j;
            // (A grid of whole cells, the cell found one of them and the heights holding every corner: the corners are read by whole index, the very
            // elements HeightAt reads below, without its range and whole-number tests.)
            int cellsU = (int)nu, cellsV = (int)nv;
            if (cellsU == nu && cellsV == nv && cellsU >= 1 && cellsV >= 1 && i >= 0 && j >= 0 && i < cellsU && j < cellsV && heights.Length >= (long)(cellsU + 1) * (cellsV + 1))
            {
                int rowLength = cellsU + 1;
                int corner = (int)i + (int)j * rowLength;
                double f00 = heights[corner];
                double f11 = heights[corner + rowLength + 1];
                if (a >= b)
                {
                    double f10 = heights[corner + 1];
                    return f00 + (f10 - f00) * a + (f11 - f10) * b;
                }
                double f01 = heights[corner + rowLength];
                return f00 + (f11 - f01) * a + (f01 - f00) * b;
            }
            double row = nu + 1;
            double h00 = HeightAt(heights, i + j * row);
            double h11 = HeightAt(heights, i + 1 + (j + 1) * row);
            if (a >= b)
            {
                double h10 = HeightAt(heights, i + 1 + j * row);
                return h00 + (h10 - h00) * a + (h11 - h10) * b;
            }
            double h01 = HeightAt(heights, i + (j + 1) * row);
            return h00 + (h11 - h01) * a + (h01 - h00) * b;
        }

        /// <summary>The top of a floor part at local u (and v, which only a field heeds), clamped into the part: constant, sloped, the tread's, or the field's.</summary>
        private static double TopAt(Solid part, double u, double v = 0)
        {
            if (part.Shape == SolidShape.Slab) return part.Top;
            if (part.Shape == SolidShape.Field) return FieldHeight(part.Heights, part.Nu, part.Nv, (u + part.Hu) / (2 * part.Hu), (v + part.Hv) / (2 * part.Hv));
            double share = part.Hu > 0 ? Js.Max(0, Js.Min(1, (u + part.Hu) / (2 * part.Hu))) : 0;
            if (part.Shape == SolidShape.Ramp) return part.Lo + (part.Hi - part.Lo) * share;
            // Stairs: tread index, the last tread taking the far edge.
            double tread = Js.Min(part.Steps - 1, Math.Floor(share * part.Steps));
            return part.Lo + (tread + 1) * part.Rise;
        }

        /// <summary>Compile solids into a terrain. `sea`: the height below which a body is lost (default none).</summary>
        public static TerrainData CreateTerrain(Config config, IList<SolidSpec> solids, double sea = double.NegativeInfinity)
        {
            double cell = config.World.Terrain.Cell;
            double margin = config.World.Terrain.Margin;
            var parts = new List<Solid>();
            for (int s = 0; s < solids.Count; s++) parts.Add(Compile(solids[s]));
            return OnGrid(parts, cell, margin, sea);
        }

        private static TerrainData OnGrid(List<Solid> parts, double cell, double margin, double sea)
        {
            var grid = new OrderedMap<double, List<Solid>>();
            bool overhead = false;
            bool ceilings = false;
            for (int p = 0; p < parts.Count; p++)
            {
                Solid part = parts[p];
                if (part.Shape == SolidShape.Ceiling) ceilings = true;
                if (part.Shape != SolidShape.Field && part.Bottom > 0.5) overhead = true;
                double x0 = Math.Floor((part.Cx - part.Ex - margin) / cell);
                double x1 = Math.Floor((part.Cx + part.Ex + margin) / cell);
                double z0 = Math.Floor((part.Cz - part.Ez - margin) / cell);
                double z1 = Math.Floor((part.Cz + part.Ez + margin) / cell);
                for (double ix = x0; ix <= x1; ix += 1)
                {
                    for (double iz = z0; iz <= z1; iz += 1)
                    {
                        double key = CellKey(ix, iz);
                        if (grid.TryGetValue(key, out List<Solid> list)) list.Add(part);
                        else grid[key] = new List<Solid> { part };
                    }
                }
            }
            return new TerrainData { Solids = parts, Sea = sea, Cell = cell, Grid = grid, Stamp = 0, Normal = new double[] { 0, 0 }, Ceilings = ceilings, Overhead = overhead };
        }

        private static List<Solid> CellOf(TerrainData terrain, double x, double z)
            => terrain.Grid.TryGetValue(CellKey(Math.Floor(x / terrain.Cell), Math.Floor(z / terrain.Cell)), out List<Solid> list) ? list : terrain.None;

        /// <summary>
        /// The height of the floor at (x, z): the highest walkable top at or below `y + tolerance` (so a stair over a vault gives the stair to a man on it
        /// and the vault's floor to one under it). -Infinity where there is none (the void).
        /// </summary>
        public static double FloorAt(TerrainData terrain, double x, double z, double y = double.PositiveInfinity, double tolerance = 0.02)
        {
            List<Solid> list = CellOf(terrain, x, z);
            double limit = y + tolerance;
            double best = double.NegativeInfinity;
            for (int index = 0; index < list.Count; index += 1)
            {
                Solid part = list[index];
                if (part.Shape == SolidShape.Wall || part.Shape == SolidShape.Ceiling) continue;
                double dx = x - part.Cx;
                double dz = z - part.Cz;
                double u = dx * part.Cos - dz * part.Sin;
                if (u > part.Hu || u < -part.Hu) continue;
                double v = dx * part.Sin + dz * part.Cos;
                if (v > part.Hv || v < -part.Hv) continue;
                double top = TopAt(part, u, v);
                if (top <= limit && top > best) best = top;
            }
            return best;
        }

        /// <summary>The land at (x, z): the lowest walkable top there (the ground under any terrace, footing, bridge or upper floor). -Infinity where there is none.</summary>
        public static double TerrainLand(TerrainData terrain, double x, double z)
        {
            List<Solid> list = CellOf(terrain, x, z);
            double best = double.PositiveInfinity;
            for (int index = 0; index < list.Count; index += 1)
            {
                Solid part = list[index];
                if (part.Shape == SolidShape.Wall || part.Shape == SolidShape.Ceiling) continue;
                double dx = x - part.Cx;
                double dz = z - part.Cz;
                double u = dx * part.Cos - dz * part.Sin;
                if (u > part.Hu || u < -part.Hu) continue;
                double v = dx * part.Sin + dz * part.Cos;
                if (v > part.Hv || v < -part.Hv) continue;
                double top = TopAt(part, u, v);
                if (top < best) best = top;
            }
            return best == double.PositiveInfinity ? double.NegativeInfinity : best;
        }

        /// <summary>
        /// A place to put a foot: (x, z) moved `margin` m (at most) from any edge of the floor it stands on, so that it rests on one floor and not astride two.
        /// `at` = [x, z] is changed in place (and returned).
        /// </summary>
        public static double[] AwayFromEdges(TerrainData terrain, double[] at, double y, double margin = 0.05, double tolerance = 0.02)
        {
            double here = FloorAt(terrain, at[0], at[1], y, tolerance);
            if (here == double.NegativeInfinity) return at;
            double dx = 0;
            double dz = 0;
            for (int k = 0; k < 4; k++)
            {
                int sx = k == 0 ? 1 : k == 1 ? -1 : 0;
                int sz = k == 2 ? 1 : k == 3 ? -1 : 0;
                double other = FloorAt(terrain, at[0] + sx * margin, at[1] + sz * margin, y, tolerance);
                // A different floor that way (a tread higher or lower, not the slope of a ramp): step off from it.
                if (Math.Abs(other - here) > 0.04 || other == double.NegativeInfinity)
                {
                    dx -= sx;
                    dz -= sz;
                }
            }
            at[0] += dx * margin;
            at[1] += dz * margin;
            return at;
        }

        /// <summary>The underside of the lowest ceiling above `y` at (x, z): Infinity if none. (Only 'ceiling' solids.)</summary>
        public static double CeilingAt(TerrainData terrain, double x, double z, double y)
        {
            List<Solid> list = CellOf(terrain, x, z);
            double best = double.PositiveInfinity;
            for (int index = 0; index < list.Count; index += 1)
            {
                Solid part = list[index];
                if (part.Shape != SolidShape.Ceiling || part.Bottom < y || part.Bottom >= best) continue;
                double dx = x - part.Cx;
                double dz = z - part.Cz;
                double u = dx * part.Cos - dz * part.Sin;
                double v = dx * part.Sin + dz * part.Cos;
                if (u <= part.Hu && u >= -part.Hu && v <= part.Hv && v >= -part.Hv) best = part.Bottom;
            }
            return best;
        }

        /// <summary>
        /// The underside of the lowest thing that hangs over (x, z) with open air between it and a floor at `floor`: a slab, a lintel (a wall whose foot is in the air), a ceiling,
        /// higher over that floor than `least`, and no step up (`step`) to him; Infinity if none. (Unity's own.)
        /// </summary>
        public static double UndersideAt(TerrainData terrain, double x, double z, double floor, double least, double step)
        {
            List<Solid> list = CellOf(terrain, x, z);
            double best = double.PositiveInfinity;
            for (int index = 0; index < list.Count; index += 1)
            {
                Solid part = list[index];
                if (part.Shape == SolidShape.Field || part.Bottom < floor + least || part.Top <= floor + step || part.Bottom >= best) continue;
                double dx = x - part.Cx;
                double dz = z - part.Cz;
                double u = dx * part.Cos - dz * part.Sin;
                double v = dx * part.Sin + dz * part.Cos;
                if (u <= part.Hu && u >= -part.Hu && v <= part.Hv && v >= -part.Hv) best = part.Bottom;
            }
            return best;
        }

        /// <summary>
        /// Push a sphere out of what blocks it sideways. `at` = [x, z] is moved in place; the sphere has `radius` and spans heights `low` to `high`.
        /// Returns true if it moved; the way it was last pushed (a unit [nx, nz], away from the solid) is then in `terrain.Normal`.
        /// `stepUp` (default WORLD.terrain.stepUp), `wallLow` (default `low`) and `wallExtra` as the source's.
        /// </summary>
        public static bool PushOut(Config config, TerrainData terrain, double[] at, double radius, double low, double high, double? stepUp = null, double? wallLow = null, double wallExtra = 0)
        {
            double stepOver = stepUp ?? config.World.Terrain.StepUp;
            double wall = wallLow ?? low;
            bool pushed = false;
            for (int pass = 0; pass < 3; pass += 1)
            {
                List<Solid> list = CellOf(terrain, at[0], at[1]);
                bool moved = false;
                for (int index = 0; index < list.Count; index += 1)
                {
                    Solid part = list[index];
                    // (A field is walked wherever it goes: it never pushes a body sideways.)
                    if (part.Shape == SolidShape.Ceiling || part.Shape == SolidShape.Field || high <= part.Bottom) continue;
                    if (part.Shape == SolidShape.Wall && wall >= part.Top) continue;
                    double dx = at[0] - part.Cx;
                    double dz = at[1] - part.Cz;
                    double u = dx * part.Cos - dz * part.Sin;
                    double v = dx * part.Sin + dz * part.Cos;
                    double cu = u > part.Hu ? part.Hu : u < -part.Hu ? -part.Hu : u;
                    double cv = v > part.Hv ? part.Hv : v < -part.Hv ? -part.Hv : v;
                    double du = u - cu;
                    double dv = v - cv;
                    double distance2 = du * du + dv * dv;
                    double reach = part.Shape == SolidShape.Wall ? radius + wallExtra : radius;
                    if (distance2 >= reach * reach) continue;
                    if (part.Shape != SolidShape.Wall && low >= TopAt(part, cu) - stepOver) continue;
                    double nu;
                    double nv;
                    double push;
                    if (distance2 > 1e-12)
                    {
                        double distance = JsMath.Sqrt(distance2);
                        nu = du / distance;
                        nv = dv / distance;
                        push = reach - distance;
                    }
                    else if (part.Shape == SolidShape.Stairs && (u + part.Hu) % ((2 * part.Hu) / part.Steps) < part.Hv - Math.Abs(v))
                    {
                        // Inside a flight, under a tread's top: back down the riser it has come up against (not out through the side of the flight).
                        nu = -1;
                        nv = 0;
                        push = ((u + part.Hu) % ((2 * part.Hu) / part.Steps)) + reach;
                    }
                    else if (part.Hu - Math.Abs(u) < part.Hv - Math.Abs(v))
                    {
                        // The centre is inside: out through the nearer face.
                        nu = u < 0 ? -1 : 1;
                        nv = 0;
                        push = part.Hu - Math.Abs(u) + reach;
                    }
                    else
                    {
                        nu = 0;
                        nv = v < 0 ? -1 : 1;
                        push = part.Hv - Math.Abs(v) + reach;
                    }
                    double nx = nu * part.Cos + nv * part.Sin;
                    double nz = -nu * part.Sin + nv * part.Cos;
                    at[0] += nx * push;
                    at[1] += nz * push;
                    terrain.Normal[0] = nx;
                    terrain.Normal[1] = nz;
                    moved = true;
                    pushed = true;
                }
                if (!moved) break;
            }
            return pushed;
        }

        /// <summary>
        /// Feelers: how far a man whose centre is at `at` ([x, z]) and whose feet are at `lift` could walk along each of `angles` (rad, turned from
        /// `heading`, a floor way [x, z]), up to `reach` m, felt every `step` m with the test the physics keeps him out of solids with (PushOut).
        /// </summary>
        public static List<Feeler> Feelers(Config config, TerrainData terrain, double[] at, double[] heading, double lift, double[] angles, FeelerOptions options = null)
        {
            CfgWorldTerrain spec = config.World.Terrain;
            double reach = options?.Reach ?? 1.4;
            double step = options?.Step ?? 0.15;
            double drop = options?.Drop ?? spec.StepUp * 2;
            double wallLow = options?.WallLow ?? lift + spec.Sag;
            double low = lift + spec.Sag;
            double high = low + spec.BodyHeight;
            double here = FloorAt(terrain, at[0], at[1], lift + spec.StepUp + spec.SlopeHeadroom);
            double turn = JsMath.Atan2(heading[1], heading[0]);
            var probe = new double[] { 0, 0 };
            var result = new List<Feeler>();
            for (int a = 0; a < angles.Length; a++)
            {
                double angle = angles[a];
                double ux = JsMath.Cos(turn + angle);
                double uz = JsMath.Sin(turn + angle);
                double free = reach;
                double[] normal = null;
                bool edge = false;
                for (double d = step; d <= reach + 1e-9; d += step)
                {
                    probe[0] = at[0] + ux * d;
                    probe[1] = at[1] + uz * d;
                    if (PushOut(config, terrain, probe, spec.BodyRadius, low, high, spec.StepUp, wallLow))
                    {
                        free = d - step * 0.5;
                        normal = new double[] { terrain.Normal[0], terrain.Normal[1] };
                        break;
                    }
                    double floor = FloorAt(terrain, at[0] + ux * d, at[1] + uz * d, lift + spec.StepUp + spec.SlopeHeadroom);
                    if (here - floor >= drop)
                    {
                        free = d - step * 0.5;
                        edge = true;
                        break;
                    }
                }
                result.Add(new Feeler { Angle = angle, Free = free, Normal = normal, Edge = edge });
            }
            return result;
        }

        /// <summary>
        /// Whether a straight line over the floor from `a` to `b` (each [x, z]) is blocked, for a line of sight at `height` m (an eye; `heightB` at b, if it differs).
        /// `seeThrough`: a Set of solid ids the line passes.
        /// </summary>
        public static bool RayBlocked(TerrainData terrain, double[] a, double[] b, double height = 1.5, double? heightB = null, OrderedSet<string> seeThrough = null)
        {
            double endHeight = heightB ?? height;
            double length = JsMath.Hypot(b[0] - a[0], b[1] - a[1]);
            double stepLength = terrain.Cell * 0.5;
            double count = Js.Max(1, Math.Ceiling(length / stepLength));
            double stamp = (terrain.Stamp += 1);
            for (double sample = 0; sample <= count; sample += 1)
            {
                double share = sample / count;
                List<Solid> list = CellOf(terrain, a[0] + (b[0] - a[0]) * share, a[1] + (b[1] - a[1]) * share);
                for (int index = 0; index < list.Count; index += 1)
                {
                    Solid part = list[index];
                    if (part.Stamp == stamp) continue;
                    part.Stamp = stamp;
                    if (part.Shape != SolidShape.Ceiling && !(seeThrough != null && part.Id != null && seeThrough.Contains(part.Id)) && SegmentHits(part, a, b, height, endHeight)) return true;
                }
            }
            return false;
        }

        // One axis of the slab method: false if the segment (or ray) cannot be inside the interval [lo, hi] on this axis; `enter` and `leave` narrowed otherwise.
        private static bool ClipAxis(double start, double along, double lo, double hi, double parallel, ref double enter, ref double leave)
        {
            if (Math.Abs(along) < parallel) return !(start < lo || start > hi);
            double near = (lo - start) / along;
            double far = (hi - start) / along;
            if (near > far) { double swap = near; near = far; far = swap; }
            enter = Js.Max(enter, near);
            leave = Js.Min(leave, far);
            return !(enter > leave);
        }

        /// <summary>A segment against one solid: the stretch of it inside the footprint, and whether the line is at the solid's height there.</summary>
        private static bool SegmentHits(Solid part, double[] a, double[] b, double heightA, double heightB)
        {
            double ax = a[0] - part.Cx;
            double az = a[1] - part.Cz;
            double bx = b[0] - part.Cx;
            double bz = b[1] - part.Cz;
            double u0 = ax * part.Cos - az * part.Sin;
            double v0 = ax * part.Sin + az * part.Cos;
            double u1 = bx * part.Cos - bz * part.Sin;
            double v1 = bx * part.Sin + bz * part.Cos;
            // Clip the segment to the rectangle (slab method).
            double enter = 0;
            double leave = 1;
            if (!ClipAxis(u0, u1 - u0, -part.Hu, part.Hu, 1e-12, ref enter, ref leave)) return false;
            if (!ClipAxis(v0, v1 - v0, -part.Hv, part.Hv, 1e-12, ref enter, ref leave)) return false;
            double lineLow = Js.Min(heightA + (heightB - heightA) * enter, heightA + (heightB - heightA) * leave);
            double lineHigh = Js.Max(heightA + (heightB - heightA) * enter, heightA + (heightB - heightA) * leave);
            if (lineLow >= part.Top && part.Shape == SolidShape.Wall) return false;
            if (lineHigh <= part.Bottom) return false;
            if (part.Shape == SolidShape.Wall) return true;
            // A floor part: the line must be below its top at one end or other of the stretch inside it.
            if (part.Shape == SolidShape.Field)
            {
                // Rolling ground: the line against the ground under it, every metre or so of the stretch inside.
                double length = JsMath.Hypot(u1 - u0, v1 - v0) * (leave - enter);
                double count = Js.Max(1, Math.Ceiling(length));
                for (double sample = 0; sample <= count; sample += 1)
                {
                    double s = enter + ((leave - enter) * sample) / count;
                    if (heightA + (heightB - heightA) * s < TopAt(part, u0 + (u1 - u0) * s, v0 + (v1 - v0) * s)) return true;
                }
                return false;
            }
            double topIn = TopAt(part, u0 + (u1 - u0) * enter);
            double topOut = TopAt(part, u0 + (u1 - u0) * leave);
            return lineLow < Js.Max(topIn, topOut);
        }

        // ---- A ball swept through the solids: the camera's spring arm (cameraarm.js) ----

        /// <summary>How far (m) a point is from a part's box along the axis it is furthest out on (a ramp's or a flight's top: where it is under the point): 0 inside it.</summary>
        private static double DistanceToPart(Solid part, double x, double y, double z)
        {
            double dx = x - part.Cx;
            double dz = z - part.Cz;
            double u = dx * part.Cos - dz * part.Sin;
            double v = dx * part.Sin + dz * part.Cos;
            double gapU = Js.Max(0, Math.Abs(u) - part.Hu);
            double gapV = Js.Max(0, Math.Abs(v) - part.Hv);
            double top = IsGraded(part) ? TopAt(part, u, v) : part.Top;
            double gapY = y > top ? y - top : y < part.Bottom ? part.Bottom - y : 0;
            return Js.Max(Js.Max(gapU, gapV), gapY);
        }

        /// <summary>
        /// How far along `dir` (a unit [x, y, z]) from `from` a ball of `radius` m travels before it touches a part, at most `length` (`length` if it never does).
        /// A part the ball already touches at the start blocks only as far as the gap there allows.
        /// </summary>
        private static double PartReach(Solid part, double[] from, double[] dir, double length, double radius)
        {
            double gap = DistanceToPart(part, from[0], from[1], from[2]);
            if (gap <= 1e-6) return length;
            // (The box grown by r must not hold the start: r is at most the gap on the axis the start is furthest out on.)
            double r = Js.Min(radius, gap - 1e-4);
            double dx = from[0] - part.Cx;
            double dz = from[2] - part.Cz;
            double u0 = dx * part.Cos - dz * part.Sin;
            double v0 = dx * part.Sin + dz * part.Cos;
            double du = dir[0] * part.Cos - dir[2] * part.Sin;
            double dv = dir[0] * part.Sin + dir[2] * part.Cos;
            double low = part.Bottom - r;
            // (Over a low wall the ball's centre needs only a hand's breadth: it looks over a rail, not through it.)
            double high = part.Top + (part.Low ? Js.Min(r, 0.12) : r);
            // The ray against the box grown by r: the slab method on u, v and height.
            double enter = 0;
            double leave = length;
            if (!ClipAxis(u0, du, -part.Hu - r, part.Hu + r, 1e-9, ref enter, ref leave)) return length;
            if (!ClipAxis(v0, dv, -part.Hv - r, part.Hv + r, 1e-9, ref enter, ref leave)) return length;
            if (!ClipAxis(from[1], dir[1], low, high, 1e-9, ref enter, ref leave)) return length;
            if (!IsGraded(part)) return enter;
            // A ramp or a flight: its top is not the box's top; walk the stretch inside the box in short steps.
            for (double s = enter; s <= leave + 1e-9; s += 0.1)
            {
                double u = u0 + du * s;
                double clamped = u > part.Hu ? part.Hu : u < -part.Hu ? -part.Hu : u;
                double y = from[1] + dir[1] * s;
                if (y - r < TopAt(part, clamped, v0 + dv * s) && y + r > part.Bottom) return Js.Max(0, s - 0.1);
            }
            return length;
        }

        /// <summary>
        /// How far a ball of `radius` m, set going from `from` ([x, y, z]) along `dir` (a unit [x, y, z]), travels through the open before it touches a wall,
        /// a ceiling or a floor of the terrain: `length` if the way is clear. A cheap broad phase (the grid's cells along the line).
        /// </summary>
        public static double SweepReach(TerrainData terrain, double[] from, double[] dir, double length, double radius = 0.3)
        {
            // A fifth of a cell between samples: with the grid's margin round each solid, that finds every solid within `radius` (up to 0.55 m) of the line.
            double step = terrain.Cell * 0.2;
            double count = Js.Max(1, Math.Ceiling(length / step));
            double stamp = (terrain.Stamp += 1);
            double reach = length;
            for (double sample = 0; sample <= count; sample += 1)
            {
                double along = (sample / count) * length;
                // (Past the nearest hit nothing can be nearer.)
                if (along - radius > reach) break;
                List<Solid> list = CellOf(terrain, from[0] + dir[0] * along, from[2] + dir[2] * along);
                for (int index = 0; index < list.Count; index += 1)
                {
                    Solid part = list[index];
                    if (part.Stamp == stamp) continue;
                    part.Stamp = stamp;
                    if (part.Rail) continue;
                    double hit = PartReach(part, from, dir, reach, radius);
                    if (hit < reach) reach = hit;
                }
            }
            return reach;
        }

        /// <summary>The solid (a wall, a ceiling, a floor block, a flight) a point is inside, or within `grow` m of the inside of; null in the open. A fence is none.</summary>
        public static Solid SolidAt(TerrainData terrain, double x, double y, double z, double grow = 0)
        {
            List<Solid> list = CellOf(terrain, x, z);
            for (int index = 0; index < list.Count; index += 1)
            {
                Solid part = list[index];
                if (part.Rail) continue;
                double dx = x - part.Cx;
                double dz = z - part.Cz;
                double u = dx * part.Cos - dz * part.Sin;
                double v = dx * part.Sin + dz * part.Cos;
                if (Math.Abs(u) > part.Hu + grow || Math.Abs(v) > part.Hv + grow) continue;
                double top = IsGraded(part) ? TopAt(part, u, v) : part.Top;
                if (y < top + grow && y > part.Bottom - grow) return part;
            }
            return null;
        }

        /// <summary>`point` ([x, y, z]) moved sideways out of any wall or step it is inside or within `radius` of (a copy): where the camera's arm starts from.</summary>
        public static double[] ClearOfSolids(Config config, TerrainData terrain, double[] point, double radius = 0.3)
        {
            var at = new double[] { point[0], point[2] };
            PushOut(config, terrain, at, radius, point[1] - 0.3, point[1] + 0.3, 0.2);
            return new double[] { at[0], point[1], at[1] };
        }

        /// <summary>The terrain as the camera's arm sees the world: the ball swept through its solids, the look point moved out of the ones it stands in, and whether a ball at a point is clear of them all.</summary>
        public static TerrainWorld TerrainWorldOf(Config config, TerrainData terrain) => new TerrainWorld(config, terrain);

        // ---- Builders: the same data a stage file writes by hand ----

        /// <summary>A flat floor or block.</summary>
        public static SolidSpec SlabOf(double[] at, double[] size, double top, double yaw = 0, double? bottom = null, string id = null)
            => new SolidSpec { Kind = "slab", At = at, Size = size, Yaw = yaw, Top = top, Bottom = bottom, Id = id };

        /// <summary>Rolling ground: `heights` at the corners of `cells` [nu, nv] over the rectangle.</summary>
        public static SolidSpec FieldOf(double[] at, double[] size, double[] cells, double[] heights, double yaw = 0, double? bottom = null, string id = null)
            => new SolidSpec { Kind = "field", At = at, Size = size, Yaw = yaw, Cells = cells, Heights = heights, Bottom = bottom, Id = id };

        /// <summary>A ramp rising along its length from `from` to `to`.</summary>
        public static SolidSpec RampOf(double[] at, double[] size, double from, double to, double yaw = 0, double? bottom = null, string id = null)
            => new SolidSpec { Kind = "ramp", At = at, Size = size, Yaw = yaw, From = from, To = to, Bottom = bottom, Id = id };

        /// <summary>A straight flight of `steps` treads of `rise` each, up from the floor at `from`.</summary>
        public static SolidSpec StairsOf(double[] at, double[] size, double steps, double from, double rise, double yaw = 0, double? bottom = null, string id = null)
            => new SolidSpec { Kind = "stairs", At = at, Size = size, Yaw = yaw, Steps = steps, From = from, Rise = rise, Bottom = bottom, Id = id };

        /// <summary>A wall box of `length` by `thickness`.</summary>
        public static SolidSpec WallOf(double[] at, double[] size, double bottom, double top, double yaw = 0, string id = null)
            => new SolidSpec { Kind = "wall", At = at, Size = size, Yaw = yaw, Bottom = bottom, Top = top, Id = id };

        /// <summary>A ceiling slab: its underside at `bottom`.</summary>
        public static SolidSpec CeilingOf(double[] at, double[] size, double bottom, double yaw = 0, double? top = null, string id = null)
            => new SolidSpec { Kind = "ceiling", At = at, Size = size, Yaw = yaw, Bottom = bottom, Top = top, Id = id };

        /// <summary>A straight wall from point `a` to point `b` ([x, z] each), `thickness` thick, its ends squared off.</summary>
        public static SolidSpec WallLine(double[] a, double[] b, double thickness, double bottom, double top, string id = null)
        {
            double length = JsMath.Hypot(b[0] - a[0], b[1] - a[1]);
            double yaw = JsMath.Atan2(-(b[1] - a[1]), b[0] - a[0]);
            return WallOf(new double[] { (a[0] + b[0]) / 2, (a[1] + b[1]) / 2 }, new double[] { length + thickness, thickness }, bottom, top, yaw, id);
        }

        /// <summary>
        /// A winding stair: `steps` treads round the point `at`, between the radii `inner` and `outer`, from polar angle `start` through `turn` radians,
        /// each tread `rise` higher, the first with its top at `from + rise`. Returns the treads, as slabs.
        /// </summary>
        public static List<SolidSpec> WindingStairs(WindingSpec spec)
        {
            var treads = new List<SolidSpec>();
            double sweep = spec.Turn / spec.Steps;
            double length = spec.Outer - spec.Inner;
            double width = Math.Abs(sweep) * spec.Outer * 1.02;
            for (double step = 0; step < spec.Steps; step += 1)
            {
                double angle = spec.Start + sweep * (step + 0.5);
                double radius = (spec.Inner + spec.Outer) / 2;
                treads.Add(SlabOf(new double[] { spec.At[0] + JsMath.Cos(angle) * radius, spec.At[1] + JsMath.Sin(angle) * radius }, new double[] { length, width }, spec.From + (step + 1) * spec.Rise, -angle, spec.Bottom, spec.Id));
            }
            return treads;
        }

        /// <summary>Where a winding stair's tread `step` (0-based) has its middle, [x, z], for a walker to aim at.</summary>
        public static double[] WindingTread(WindingSpec spec, double step, double? radius = null)
        {
            double r = radius ?? (spec.Inner + spec.Outer) / 2;
            double angle = spec.Start + (spec.Turn / spec.Steps) * (step + 0.5);
            return new double[] { spec.At[0] + JsMath.Cos(angle) * r, spec.At[1] + JsMath.Sin(angle) * r };
        }
    }
}
