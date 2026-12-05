// src/physics/groundplan.js (slice C7.5d): the ground plan of a town's solids (physics/terrain.js): each cell's floor and who may stand in it,
// walk fields over it (a side's, a goal's), the way round what stands between a man and his goal, a rider's heading turned off the walls, and
// a horse's body kept out of them. Every function in the source's order, whole.
// Module state: `groundPlans` (:73, a WeakMap by terrain) is the identity memo MemoTables.GroundPlans (a probe dumps it). The plan's `floor` is a
// Float32Array ([F32], ENGINE-DESIGN 4.2): written rounded to single precision (Convert.ToSingle, as a Float32Array store), read widened.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>GROUND_PLAN (groundplan.js:28).</summary>
    public static class GroundPlanSpec
    {
        public const double Cell = 0.5;
        /// <summary>`man.room` is WORLD.terrain.bodyRadius (config): GroundPlanFns reads it there.</summary>
        public static class Horses
        {
            public const double Room = 0.45;
            public const double Low = 0.3;
            public const double High = 1.8;
            public const double Step = 0.25;
        }

        public const double Stand = 1.6;
        public const double Every = 0.25;
        public const double Sight = 0.25;
        public const double Ends = 0.6;
        public const double Ahead = 16;
        public const double Keep = 0.25;
        public const double Moved = 1;
        public const int Goals = 24;

        /// <summary>`horseBody`'s length: [[0.36, 0.2], [-0.03, 0.21], [-0.42, 0.21], [0.75, 0.08]].</summary>
        public const int HorseBodyCount = 4;

        /// <summary>`horseBody[k][0]`: ahead of its middle, a share of its withers' height.</summary>
        public static double HorseBodyAhead(int k)
        {
            switch (k)
            {
                case 0: return 0.36;
                case 1: return -0.03;
                case 2: return -0.42;
                default: return 0.75;
            }
        }

        /// <summary>`horseBody[k][1]`: the round's radius, a share of its withers' height.</summary>
        public static double HorseBodyRadius(int k)
        {
            switch (k)
            {
                case 0: return 0.2;
                case 1: return 0.21;
                case 2: return 0.21;
                default: return 0.08;
            }
        }

        public const double Told = 1;

        public static class Steer
        {
            public const double Look = 1.2;
            public const double Least = 4;
            public const double TurnStep = 0.2;
            public const double TurnMost = 2.2;
        }
    }

    /// <summary>The goal fields' keys (`goal * 4 + kind`, numbers): compared as numbers, not by ValueType.Equals' reflection.</summary>
    internal sealed class NumberKeys : IEqualityComparer<JsValue>
    {
        public bool Equals(JsValue a, JsValue b) => a.Kind == b.Kind && a.Number.Equals(b.Number) && ReferenceEquals(a.Object, b.Object) && string.Equals(a.Text, b.Text);

        /// <summary>SameValueZero's hash: 0 and -0 alike, every NaN alike.</summary>
        public int GetHashCode(JsValue value)
        {
            double n = value.Number;
            if (n == 0) return 0;
            if (double.IsNaN(n)) return 1;
            long bits = BitConverter.DoubleToInt64Bits(n);
            return unchecked((int)bits ^ (int)(bits >> 32));
        }
    }

    public static class GroundPlanFns
    {
        public const int PlanShut = 0;
        public const int PlanMan = 1;
        public const int PlanHorse = 2;

        /// <summary>`world.stage` (a Level Mode stage with its storeys): never set in a battle world (no World field), so undefined.</summary>
        private static bool StageOf(World world) => false;

        /// <summary>groundPlanOf (:76): the plan for this world (null where there is none: no terrain, or a Level Mode stage).</summary>
        public static GroundPlan GroundPlanOf(World world)
        {
            Arena arena = world.Arena;
            TerrainData terrain = arena?.Terrain;
            if (terrain == null || StageOf(world)) return null;
            OrderedMap<TerrainData, OrderedMap<string, GroundPlan>> plans = world.Memo.GroundPlans;
            if (!plans.TryGetValue(terrain, out OrderedMap<string, GroundPlan> byFloor)) plans[terrain] = byFloor = new OrderedMap<string, GroundPlan>();
            string key = Js.NumberToString(arena.HalfX) + "," + Js.NumberToString(arena.HalfZ);
            if (!byFloor.TryGetValue(key, out GroundPlan plan)) byFloor[key] = plan = MakeGroundPlan(world.Tables.Config, terrain, arena.HalfX, arena.HalfZ);
            return plan;
        }

        /// <summary>A Float32Array of `count` zeros.</summary>
        private static float[] NewF32(int count)
        {
            float[] zerosF32 = null;
            Array.Resize(ref zerosF32, count);
            return zerosF32;
        }

        /// <summary>makeGroundPlan (:89): the plan over the floor (halfX, halfZ about the origin): each cell's floor and who may stand in it.</summary>
        public static GroundPlan MakeGroundPlan(Config config, TerrainData terrain, double halfX, double halfZ)
        {
            CfgWorldTerrain ground = config.World.Terrain;
            const double cell = GroundPlanSpec.Cell;
            double nx = Js.Max(1, Math.Ceiling((2 * halfX) / cell));
            double nz = Js.Max(1, Math.Ceiling((2 * halfZ) / cell));
            double x0 = -halfX;
            double z0 = -halfZ;
            float[] floorF32 = NewF32((int)(nx * nz));
            var open = new byte[(int)(nx * nz)];
            var at = new double[] { 0, 0 };
            for (int i = 0; i < nx; i += 1)
            {
                for (int j = 0; j < nz; j += 1)
                {
                    int index = (int)(i * nz + j);
                    double x = x0 + (i + 0.5) * cell;
                    double z = z0 + (j + 0.5) * cell;
                    double land = Terrain.TerrainLand(terrain, x, z);
                    if (land == double.NegativeInfinity) continue;
                    double top = Terrain.FloorAt(terrain, x, z, land + GroundPlanSpec.Stand);
                    floorF32[index] = Convert.ToSingle(top);
                    int bits = PlanShut;
                    at[0] = x;
                    at[1] = z;
                    if (!Terrain.PushOut(config, terrain, at, ground.BodyRadius, top + ground.Sag, top + ground.Sag + ground.BodyHeight, ground.StepUp)) bits |= PlanMan;
                    at[0] = x;
                    at[1] = z;
                    if (!Terrain.PushOut(config, terrain, at, GroundPlanSpec.Horses.Room, top + GroundPlanSpec.Horses.Low, top + GroundPlanSpec.Horses.High, 0)) bits |= PlanHorse;
                    open[index] = (byte)bits;
                }
            }
            return new GroundPlan { Terrain = terrain, Cell = cell, Nx = nx, Nz = nz, X0 = x0, Z0 = z0, FloorF32 = floorF32, Open = open, GoalFields = new OrderedMap<JsValue, JsValue>(new NumberKeys()) };
        }

        /// <summary>planCellIndex (:123): the cell (index) a point is in, or -1 off the plan.</summary>
        private static int PlanCellIndex(GroundPlan plan, double x, double z)
        {
            double i = Math.Floor((x - plan.X0) / plan.Cell);
            double j = Math.Floor((z - plan.Z0) / plan.Cell);
            if (i < 0 || j < 0 || i >= plan.Nx || j >= plan.Nz) return -1;
            return (int)(i * plan.Nz + j);
        }

        /// <summary>planCellMiddle (:131): a cell's middle, [x, z].</summary>
        private static double[] PlanCellMiddle(GroundPlan plan, int index)
        {
            double i = Math.Floor(index / plan.Nz);
            double j = index - i * plan.Nz;
            return new[] { plan.X0 + (i + 0.5) * plan.Cell, plan.Z0 + (j + 0.5) * plan.Cell };
        }

        /// <summary>planStepOf (:138): the most the floor may change from cell to cell for this kind of walker.</summary>
        private static double PlanStepOf(Config config, int kind) => kind == PlanHorse ? GroundPlanSpec.Horses.Step : config.World.Terrain.StepUp;

        /// <summary>A cell's floor, as the Float32Array gives it (widened).</summary>
        private static double FloorOf(GroundPlan plan, int index) => plan.FloorF32[index];

        /// <summary>groundOpen (:141): whether a cell is open to this kind (PlanMan or PlanHorse).</summary>
        public static bool GroundOpen(GroundPlan plan, double x, double z, int kind = PlanMan)
        {
            int index = PlanCellIndex(plan, x, z);
            return index >= 0 && (plan.Open[index] & kind) != 0;
        }

        /// <summary>planOpenNear (:147): the open cell of this kind nearest a point, within a metre (its own if open), or -1.</summary>
        private static int PlanOpenNear(GroundPlan plan, double x, double z, int kind)
        {
            int here = PlanCellIndex(plan, x, z);
            if (here >= 0 && (plan.Open[here] & kind) != 0) return here;
            double reach = Math.Ceiling(1 / plan.Cell);
            double i0 = Math.Floor((x - plan.X0) / plan.Cell);
            double j0 = Math.Floor((z - plan.Z0) / plan.Cell);
            int best = -1;
            double bestD = double.PositiveInfinity;
            for (double di = -reach; di <= reach; di += 1)
            {
                for (double dj = -reach; dj <= reach; dj += 1)
                {
                    double i = i0 + di;
                    double j = j0 + dj;
                    if (i < 0 || j < 0 || i >= plan.Nx || j >= plan.Nz) continue;
                    int index = (int)(i * plan.Nz + j);
                    if ((plan.Open[index] & kind) == 0) continue;
                    double d = di * di + dj * dj;
                    if (d < bestD)
                    {
                        best = index;
                        bestD = d;
                    }
                }
            }
            return best;
        }

        // PLAN_STEPS (:170): the 8 ways out of a cell (di, dj) and their lengths in cells.
        private const int PlanStepCount = 8;

        private static int PlanStepDi(int s) => s == 0 || s == 4 || s == 5 ? 1 : s == 1 || s == 6 || s == 7 ? -1 : 0;

        private static int PlanStepDj(int s) => s == 2 || s == 4 || s == 6 ? 1 : s == 3 || s == 5 || s == 7 ? -1 : 0;

        private static double PlanStepLength(int s) => s < 4 ? 1 : JsMath.Sqrt(2);

        /// <summary>planStepsTo (:173): the neighbour (di, dj) a walker of this kind steps to from `from`, or -1.</summary>
        private static int PlanStepsTo(Config config, GroundPlan plan, int from, int di, int dj, int kind)
        {
            double i = Math.Floor(from / plan.Nz) + di;
            double j = from - Math.Floor(from / plan.Nz) * plan.Nz + dj;
            if (i < 0 || j < 0 || i >= plan.Nx || j >= plan.Nz) return -1;
            int to = (int)(i * plan.Nz + j);
            if ((plan.Open[to] & kind) == 0 || Math.Abs(FloorOf(plan, to) - FloorOf(plan, from)) > PlanStepOf(config, kind)) return -1;
            if (di != 0 && dj != 0 && ((plan.Open[(int)(from + di * plan.Nz)] & kind) == 0 || (plan.Open[from + dj] & kind) == 0)) return -1;
            return to;
        }

        /// <summary>
        /// spreadGround (:187): a walk field over the plan from the `seeds` (cell indices) outward, each cell's shortest walk (m) to the nearest
        /// of them for this kind of walker (Dijkstra's over a binary heap kept on the plan); into `dist` if given.
        /// </summary>
        public static double[] SpreadGround(Config config, GroundPlan plan, IReadOnlyList<int> seeds, int kind, double[] dist = null)
        {
            if (dist == null) dist = new double[(int)(plan.Nx * plan.Nz)];
            for (int i = 0; i < dist.Length; i++) dist[i] = double.PositiveInfinity;
            // (The heap in two typed arrays, grown as it must be: a cell may be in it more than once, its stale entries passed over.)
            double[] keys = plan.HeapKeys ?? (plan.HeapKeys = new double[(int)(plan.Nx * plan.Nz)]);
            int[] cells = plan.HeapCells ?? (plan.HeapCells = new int[(int)(plan.Nx * plan.Nz)]);
            int size = 0;
            for (int s = 0; s < seeds.Count; s++)
            {
                int seed = seeds[s];
                if (seed < 0 || dist[seed] == 0) continue;
                dist[seed] = 0;
                HeapPush(plan, ref keys, ref cells, ref size, seed, 0);
            }
            while (size > 0)
            {
                double walk = keys[0];
                int from = cells[0];
                size -= 1;
                if (size > 0)
                {
                    double lastKey = keys[size];
                    int lastCell = cells[size];
                    int k = 0;
                    for (;;)
                    {
                        int a = 2 * k + 1;
                        if (a >= size) break;
                        int b = a + 1;
                        int low = b < size && keys[b] < keys[a] ? b : a;
                        if (keys[low] >= lastKey) break;
                        keys[k] = keys[low];
                        cells[k] = cells[low];
                        k = low;
                    }
                    keys[k] = lastKey;
                    cells[k] = lastCell;
                }
                if (walk > dist[from]) continue;
                for (int s = 0; s < PlanStepCount; s += 1)
                {
                    int to = PlanStepsTo(config, plan, from, PlanStepDi(s), PlanStepDj(s), kind);
                    if (to < 0) continue;
                    double next = walk + PlanStepLength(s) * plan.Cell;
                    if (next < dist[to])
                    {
                        dist[to] = next;
                        HeapPush(plan, ref keys, ref cells, ref size, to, next);
                    }
                }
            }
            return dist;
        }

        /// <summary>spreadGround's `push(index, walk)`: onto the heap, grown (and kept on the plan) when full.</summary>
        private static void HeapPush(GroundPlan plan, ref double[] keys, ref int[] cells, ref int size, int index, double walk)
        {
            if (size == keys.Length)
            {
                var grownKeys = new double[keys.Length * 2];
                var grownCells = new int[keys.Length * 2];
                Array.Copy(keys, grownKeys, keys.Length);
                Array.Copy(cells, grownCells, cells.Length);
                keys = plan.HeapKeys = grownKeys;
                cells = plan.HeapCells = grownCells;
            }
            int k = size;
            size += 1;
            while (k > 0)
            {
                int up = (k - 1) >> 1;
                if (keys[up] <= walk) break;
                keys[k] = keys[up];
                cells[k] = cells[up];
                k = up;
            }
            keys[k] = walk;
            cells[k] = index;
        }

        /// <summary>clearOnGround (:256): whether a walker of this kind can go straight from `a` to `b` ([x, z]).</summary>
        public static bool ClearOnGround(Config config, GroundPlan plan, double[] a, double[] b, int kind = PlanMan)
        {
            double length = JsMath.Hypot(b[0] - a[0], b[1] - a[1]);
            if (length <= 2 * GroundPlanSpec.Ends) return true;
            double count = Math.Ceiling(length / GroundPlanSpec.Sight);
            int last = -1;
            for (int k = 0; k <= count; k += 1)
            {
                double along = (k / count) * length;
                if (along < GroundPlanSpec.Ends || along > length - GroundPlanSpec.Ends) continue;
                int index = PlanCellIndex(plan, a[0] + ((b[0] - a[0]) * along) / length, a[1] + ((b[1] - a[1]) * along) / length);
                if (index < 0 || (plan.Open[index] & kind) == 0) return false;
                if (last >= 0 && Math.Abs(FloorOf(plan, index) - FloorOf(plan, last)) > PlanStepOf(config, kind)) return false;
                last = index;
            }
            return true;
        }

        /// <summary>planSideField (:274): the field of `corner`'s men for this kind of walker, made again when GROUND_PLAN.every old.</summary>
        private static double[] PlanSideField(World world, GroundPlan plan, string corner, int kind)
        {
            if (world.GroundFields == null) world.GroundFields = new OrderedMap<string, GroundField>(true);
            string key = corner + ":" + Js.NumberToString(kind);
            world.GroundFields.TryGetValue(key, out GroundField field);
            if (field == null || !ReferenceEquals(field.Plan, plan)) world.GroundFields[key] = field = new GroundField { Plan = plan, Dist = new double[(int)(plan.Nx * plan.Nz)], At = double.NegativeInfinity };
            if (!(world.Time - field.At < GroundPlanSpec.Every && world.Time >= field.At))
            {
                var seeds = new List<int>();
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (fighter.Corner != corner || fighter.State != FighterStates.Up) continue;
                    double x = fighter.Mount != null ? fighter.Mount.At[0] : fighter.X[P.Pelvis * 3];
                    double z = fighter.Mount != null ? fighter.Mount.At[1] : fighter.X[P.Pelvis * 3 + 2];
                    seeds.Add(PlanOpenNear(plan, x, z, kind));
                }
                SpreadGround(world.Tables.Config, plan, seeds, kind, field.Dist);
                field.At = world.Time;
            }
            return field.Dist;
        }

        /// <summary>planGoalField (:293): the field from one goal cell, the plan keeping the last GROUND_PLAN.goals of them (most recent last).</summary>
        private static double[] PlanGoalField(Config config, GroundPlan plan, int goal, int kind)
        {
            JsValue key = JsValue.Of(goal * 4 + kind);
            OrderedMap<JsValue, JsValue> fields = plan.GoalFields;
            if (fields.TryGetValue(key, out JsValue kept) && FieldJs.Truthy(kept))
            {
                fields.Remove(key);
                fields[key] = kept;
                return kept.Object as double[] ?? throw FieldJs.Census("memo.groundPlans<><>.goalFields<>");
            }
            double[] dist = SpreadGround(config, plan, new[] { goal }, kind);
            fields[key] = JsValue.OfObject(dist);
            if (fields.Count > GroundPlanSpec.Goals)
            {
                foreach (KeyValuePair<JsValue, JsValue> first in fields) // js-for-of: `fields.keys().next().value`, the oldest
                {
                    fields.Remove(first.Key);
                    break;
                }
            }
            return dist;
        }

        /// <summary>
        /// planWayDown (:313): the point to make for, going from `from` as this kind of walker over a field that falls toward the goal: the
        /// way read down the field up to GROUND_PLAN.ahead m, and the furthest point of it he can walk to straight; null if none.
        /// </summary>
        private static double[] PlanWayDown(Config config, GroundPlan plan, double[] dist, double[] from, int kind)
        {
            int here = PlanOpenNear(plan, from[0], from[1], kind);
            if (here < 0 || dist[here] == double.PositiveInfinity) return null;
            var path = new List<int> { here };
            double most = Math.Ceiling(GroundPlanSpec.Ahead / plan.Cell);
            for (int k = 0; k < most && dist[here] > 0; k += 1)
            {
                int next = -1;
                double best = dist[here];
                for (int s = 0; s < PlanStepCount; s++)
                {
                    int to = PlanStepsTo(config, plan, here, PlanStepDi(s), PlanStepDj(s), kind);
                    if (to >= 0 && dist[to] < best)
                    {
                        next = to;
                        best = dist[to];
                    }
                }
                if (next < 0) break;
                path.Add(next);
                here = next;
            }
            for (int k = path.Count - 1; k > 0; k -= 1)
            {
                double[] at = PlanCellMiddle(plan, path[k]);
                if (ClearOnGround(config, plan, from, at, kind)) return at;
            }
            return path.Count > 1 ? PlanCellMiddle(plan, path[1]) : null;
        }

        /// <summary>`groundWay.at` as the point it is ([x, y, z] or null). A loaded one (untyped, a list) is made the array once and kept.</summary>
        private static double[] WayPoint(GroundWay way)
        {
            if (way.At.IsNullish) return null;
            if (way.At.Object is double[] point) return point;
            if (way.At.Object is List<JsValue> list)
            {
                var made = new double[list.Count];
                for (int i = 0; i < list.Count; i++) made[i] = list[i].Number;
                way.At = JsValue.OfObject(made);
                return made;
            }
            throw FieldJs.Census("world.fighters[].groundWay.at");
        }

        /// <summary>
        /// wayOnFoot (:341): where a man on foot should make for, going for `goal` ([x, y, z]): null if he can walk to it straight (or there is
        /// no plan); else the point ([x, y, z]) on the way round, read down his foe's side's field or the goal's own. Kept GROUND_PLAN.keep s.
        /// </summary>
        public static double[] WayOnFoot(World world, Fighter fighter, double[] goal, Fighter foe = null)
        {
            GroundPlan plan = GroundPlanOf(world);
            if (plan == null) return null;
            Config config = world.Tables.Config;
            GroundWay kept = fighter.GroundWay;
            if (kept != null && world.Time < kept.Until && world.Time >= kept.Since && JsMath.Hypot(kept.Goal[0] - goal[0], kept.Goal[1] - goal[2]) < GroundPlanSpec.Moved) return WayPoint(kept);
            double[] from = { fighter.Root[0], fighter.Root[1] };
            double[] to = { goal[0], goal[2] };
            double[] at = null;
            if (!ClearOnGround(config, plan, from, to, PlanMan))
            {
                double[] dist = foe != null ? PlanSideField(world, plan, foe.Corner, PlanMan) : PlanGoalField(config, plan, PlanOpenNear(plan, to[0], to[1], PlanMan), PlanMan);
                double[] way = dist != null ? PlanWayDown(config, plan, dist, from, PlanMan) : null;
                if (way != null) at = new[] { way[0], goal[1], way[1] };
            }
            fighter.GroundWay = new GroundWay { Goal = to, At = at == null ? JsValue.Null : JsValue.OfObject(at), Since = world.Time, Until = world.Time + GroundPlanSpec.Keep };
            return at;
        }

        /// <summary>
        /// steerOnGround (:364): a rider's heading turned for the town's solids: round what stands between him and his man (`target`, [x, z], of
        /// the side `foeCorner`), then off any wall within his look ahead. `heading` as it was where nothing is in the way.
        /// </summary>
        public static double SteerOnGround(World world, Horse horse, double heading, double[] target = null, string foeCorner = null)
        {
            GroundPlan plan = GroundPlanOf(world);
            if (plan == null) return heading;
            Config config = world.Tables.Config;
            double[] at = horse.At;
            double way = heading;
            if (target != null && !string.IsNullOrEmpty(foeCorner) && !ClearOnGround(config, plan, at, target, PlanHorse))
            {
                double[] point = PlanWayDown(config, plan, PlanSideField(world, plan, foeCorner, PlanHorse), at, PlanHorse);
                if (point != null) way = JsMath.Atan2(-(point[1] - at[1]), point[0] - at[0]);
            }
            double look = Js.Max(GroundPlanSpec.Steer.Least, Math.Abs(horse.Speed) * GroundPlanSpec.Steer.Look);
            if (ClearFor(plan, at, look, way) == double.PositiveInfinity) return way;
            // (Which way round first: toward the man, else the way it is already turning.)
            double toward = target != null ? JsMath.Sin(JsMath.Atan2(-(target[1] - at[1]), target[0] - at[0]) - way) : horse.YawRate;
            double first = toward >= 0 ? 1 : -1;
            double best = way;
            double bestFree = -1;
            for (double turn = GroundPlanSpec.Steer.TurnStep; turn <= GroundPlanSpec.Steer.TurnMost + 1e-9; turn += GroundPlanSpec.Steer.TurnStep)
            {
                for (int n = 0; n < 2; n++)
                {
                    double side = n == 0 ? first : -first;
                    double free = ClearFor(plan, at, look, way + side * turn);
                    if (free == double.PositiveInfinity) return way + side * turn;
                    if (free > bestFree)
                    {
                        best = way + side * turn;
                        bestFree = free;
                    }
                }
            }
            return best;
        }

        /// <summary>steerOnGround's `clearFor(yaw)`: how far (m) the way along `yaw` is open to a horse within `look` (Infinity: all of it).</summary>
        private static double ClearFor(GroundPlan plan, double[] at, double look, double yaw)
        {
            double f0 = JsMath.Cos(yaw);
            double f1 = -JsMath.Sin(yaw);
            double count = Math.Ceiling(look / GroundPlanSpec.Sight);
            int last = PlanCellIndex(plan, at[0], at[1]);
            for (int k = 1; k <= count; k += 1)
            {
                double d = (k / count) * look;
                int index = PlanCellIndex(plan, at[0] + f0 * d, at[1] + f1 * d);
                if (index < 0) return d;
                if ((plan.Open[index] & PlanHorse) == 0 || (last >= 0 && Math.Abs(FloorOf(plan, index) - FloorOf(plan, last)) > GroundPlanSpec.Horses.Step)) return d;
                last = index;
            }
            return double.PositiveInfinity;
        }

        /// <summary>`horse.lift` (a robot's jump: physics/mounted.js): the census never saw the key, so undefined.</summary>
        private static double? HorseLift(Horse horse) => null;

        /// <summary>
        /// horseOnSolids (:410): a horse's body against the solids, after it moved this substep: each round pushed out of what it is in (two
        /// passes), its speed into the wall taken off as a crash (`hurt.Jolt`). Returns whether it touched.
        /// </summary>
        public static bool HorseOnSolids(World world, Horse horse, IWorksHurt hurt)
        {
            TerrainData terrain = world.Arena.Terrain;
            if (terrain == null || StageOf(world) || horse.State == FighterStates.Down) return false;
            Config config = world.Tables.Config;
            double withers = horse.Withers;
            double f0 = JsMath.Cos(horse.Yaw);
            double f1 = -JsMath.Sin(horse.Yaw);
            double land = Terrain.TerrainLand(terrain, horse.At[0], horse.At[1]);
            double floor = land == double.NegativeInfinity ? 0 : Terrain.FloorAt(terrain, horse.At[0], horse.At[1], land + GroundPlanSpec.Stand);
            double feet = floor + (HorseLift(horse) ?? 0);
            bool moved = false;
            var push = new double[] { 0, 0 };
            var point = new double[] { 0, 0 };
            for (int pass = 0; pass < 2; pass += 1)
            {
                bool any = false;
                for (int k = 0; k < GroundPlanSpec.HorseBodyCount; k++)
                {
                    double ahead = GroundPlanSpec.HorseBodyAhead(k);
                    double radius = GroundPlanSpec.HorseBodyRadius(k);
                    point[0] = horse.At[0] + f0 * ahead * withers;
                    point[1] = horse.At[1] + f1 * ahead * withers;
                    double startX = point[0];
                    double startZ = point[1];
                    if (!Terrain.PushOut(config, terrain, point, radius * withers, feet + GroundPlanSpec.Horses.Low, feet + GroundPlanSpec.Horses.High, 0)) continue;
                    push[0] = point[0] - startX;
                    push[1] = point[1] - startZ;
                    horse.At[0] += push[0];
                    horse.At[1] += push[1];
                    double size = Js.Or(JsMath.Hypot(push[0], push[1]), 1);
                    double n0 = push[0] / size;
                    double n1 = push[1] / size;
                    double[] velocity = horse.Velocity ?? new[] { f0 * horse.Speed, 0, f1 * horse.Speed };
                    double into = -(velocity[0] * n0 + velocity[2] * n1);
                    if (into > 0)
                    {
                        hurt.Jolt(world, horse, new[] { n0 * into, 0, n1 * into }, "brought down against the wall");
                        if (horse.Velocity != null)
                        {
                            horse.Velocity[0] += n0 * into;
                            horse.Velocity[2] += n1 * into;
                        }
                        if (into > GroundPlanSpec.Told) world.Events.Add(new SimEvent { Time = world.Time, Kind = "horseStopped", Horse = horse.Id, Rider = horse.Rider, Speed = into, Effects = new List<string> { "runs into the wall" } });
                    }
                    any = true;
                    moved = true;
                }
                if (!any) break;
            }
            return moved;
        }
    }
}
