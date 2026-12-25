// Slice B3-L2: the level tests' harness, line for line: test/walker.js (hipsAt, footErrors, walk), test/edges.js (floodFill), test/entrances.js
// (doorways; blockedDoorways reads levelmode/landform.js, which no lane ports to C#: it stops by name), tools/botnav.js (standable, findPath) and
// tools/stairs.js (stairsOfStage, setGait, trek, lone, climbStair). The stage defs and the modules' other exports the tests read are recorded
// by unity/Tools~/probes-b3-l2.mjs (Tests/Probes~/b3-l2) until B3-T's tables merge; LEVEL_PRESETS is its recorded keys (RecordedLevelPresets),
// whose inputs (levelPreset) wait for B3-T. A case that reaches what is not ported is Ignored, naming it (Pending).
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Hacs.Game;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>LEVEL_PRESETS as recorded (its keys); levelPreset's inputs are B3-T's.</summary>
    public sealed class RecordedLevelPresets : ILevelPresets
    {
        private readonly OrderedSet<string> _keys = new OrderedSet<string>();

        public RecordedLevelPresets(DataNode keys)
        {
            for (int i = 0; i < keys.Count; i++) _keys.Add(keys[i].Text());
        }

        public bool Has(string key) => key != null && _keys.Contains(key);

        public BodyInputs Preset(string key) => throw new NotPortedException("levelmode/presets.js levelPreset('" + key + "') (B3-T: the level cast's inputs)");
    }

    public static class LevelHarness
    {
        public static readonly Lazy<Tables> TablesOnce = new Lazy<Tables>(() => Tables.Load(name => SimFiles.Read("Data", name)));
        public static Tables T => TablesOnce.Value;
        public static CfgWorldTerrain Spec => T.Config.World.Terrain;

        private static string Dir => Path.Combine(SimFiles.Root, "Tests", "Probes~", "b3-l2");

        private static readonly Lazy<DataNode> ExtrasOnce = new Lazy<DataNode>(() => Data.Parse(File.ReadAllText(Path.Combine(Dir, "extras.json")), "extras.json")["tables"]);
        private static readonly Lazy<DataNode> GoldensOnce = new Lazy<DataNode>(() => Data.Parse(File.ReadAllText(Path.Combine(Dir, "goldens.json")), "goldens.json")["tables"]);
        private static readonly Lazy<Def> TestyardOnce = new Lazy<Def>(() => Load("testyard"));
        private static readonly Lazy<Def> DunnottarOnce = new Lazy<Def>(() => Load("dunnottar"));

        /// <summary>The modules' exports the tests read besides the defs (DN_Y, the routes, LEVEL_PRESETS' keys ...).</summary>
        public static DataNode Extras => ExtrasOnce.Value;
        public static DataNode Goldens => GoldensOnce.Value;

        /// <summary>A recorded stage def, a new object each time (a test may change it, as `structuredClone(TESTYARD)`).</summary>
        public static Def Load(string name) => new SnapshotCodec(T).Load(SnapshotDoc.Parse(File.ReadAllText(Path.Combine(Dir, "def-" + name + ".json")))).Stage.Def;

        /// <summary>TESTYARD and DUNNOTTAR, one object each (as the module's export): never changed by a test.</summary>
        public static Def Testyard => TestyardOnce.Value;
        public static Def Dunnottar => DunnottarOnce.Value;

        public static readonly Lazy<RecordedLevelPresets> PresetsOnce = new Lazy<RecordedLevelPresets>(() => new RecordedLevelPresets(Extras["levelPresets"]));
        public static ILevelPresets Presets => PresetsOnce.Value;

        /// <summary>A number of the extras (a JSON number, or "Infinity" and the like as text).</summary>
        public static double N(DataNode node) => node.IsNumber ? node.Number() : Js.ParseNumber(node.Text());

        public static double[] Point(DataNode node)
        {
            var point = new double[node.Count];
            for (int i = 0; i < point.Length; i++) point[i] = N(node[i]);
            return point;
        }

        /// <summary>DN_Y's height of a level (`DN_Y.quad`).</summary>
        public static double DnY(string key) => N(Extras["DN_Y"][key]);

        /// <summary>body.js PRESETS[key], cloned (`structuredClone(PRESETS.ronin)`).</summary>
        public static BodyInputs Preset(string key) => BodyInputsClone.Of(T.Body.Presets[key]);

        /// <summary>A stage world (createStageWorld) with the recorded LEVEL_PRESETS, hooks that ask nothing of it bound.</summary>
        public static World StageWorld(Def stage, BodyInputs inputs, uint seed = 1, bool awareness = true)
        {
            World world = StageFns.CreateStageWorld(T, stage, inputs, new StageWorldOptions { Seed = seed, Awareness = awareness, Presets = Presets });
            StageHooks.BindHooks(world, new OpenHooks());
            return world;
        }

        /// <summary>A stage with nobody's mind of its own: every man the fight AI's, the powder `Powder` (null: the guns' own).</summary>
        public sealed class OpenHooks : IStage
        {
            public CfgWorldDamp Powder;
            /// <summary>The one man who may fight nobody.</summary>
            public Fighter Holds;
            public bool Rout(World world, Fighter fighter, Fighter opponent) => false;
            public double[] Escape(World world, Fighter fighter, Fighter opponent) => null;
            public bool HasMayTarget(World world, Fighter fighter) => fighter == Holds;
            public bool MayTarget(World world, Fighter fighter, Fighter other) => fighter != Holds;
            public CfgWorldDamp Damp(World world, Fighter fighter) => Powder;
            /// <summary>The roof, from this x on (none: nowhere).</summary>
            public double RoofFrom = double.PositiveInfinity;
            public bool Covered(World world, Fighter fighter) => fighter.X[P.Pelvis * 3] >= RoofFrom;
            public double? WaterUnder(World world, double x, double y, double z) => null;
        }

        /// <summary>
        /// Runs a case; where it reaches what is not ported (a NotPortedException), Ignored with the stop's name (the slice that ports it), never
        /// passed. The case is written in full: once the slice merges, it runs to its end.
        /// </summary>
        public static void Pending(Action body)
        {
            try
            {
                body();
            }
            catch (NotPortedException stop)
            {
                Assert.Ignore("waits: " + stop.Message);
            }
        }

        /// <summary>stage.test.js:19 QUIET: the yard (no practice men, no ladder) and the hall; no vault; the watch without the chase. A new object each time.</summary>
        public static Def QuietYard()
        {
            Def stage = Load("testyard");
            stage.Sections.RemoveAll(section => section.Id == "vault");
            for (int i = 0; i < stage.Sections.Count; i++) stage.Sections[i].Portals.RemoveAll(portal => portal.To == "vault");
            stage.Sections[0].Spawns = new List<LevelSpawnDef>();
            stage.Sections[0].Ladders = new List<Ladder>();
            return WithoutChase(stage);
        }

        /// <summary>`{ ...def, aware: { ...def.aware, chase: false } }`: a shallow copy of the def with its watch's chase off.</summary>
        public static Def WithoutChase(Def def)
        {
            var copy = (Def)typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(def, null);
            DefAware aware = def.Aware == null ? new DefAware() : (DefAware)typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(def.Aware, null);
            aware.Chase = false;
            copy.Aware = aware;
            return copy;
        }

        /// <summary>
        /// `Object.keys(mechanism.states)`: a gate's (closed, open) or a ladder's (up, down) states, in the census class's order, which is the
        /// data's (the goldens' `mechanisms` hold the keys as recorded, StageGoldenTests compares them).
        /// </summary>
        public static List<string> StateKeys(StageMechanism m)
        {
            var keys = new List<string>();
            if (m.Gate != null && m.Gate.States != null)
            {
                if (m.Gate.States.Closed != null) keys.Add("closed");
                if (m.Gate.States.Open != null) keys.Add("open");
            }
            else if (m.Ladder != null && m.Ladder.States != null)
            {
                if (m.Ladder.States.Up != null) keys.Add("up");
                if (m.Ladder.States.Down != null) keys.Add("down");
            }
            return keys;
        }

        // ---- test/walker.js ---------------------------------------------------------------------------------------------------------------

        /// <summary>walker.js:10 hipsAt: the middle of a fighter's hips on the floor, [x, z].</summary>
        public static double[] HipsAt(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };

        /// <summary>walker.js:16 footErrors: how far above (+) or below (-) the floor each planted foot is, past its ankle; null for a foot in motion.</summary>
        public static double?[] FootErrors(Fighter fighter, TerrainData terrain)
        {
            var out_ = new double?[2];
            Foot[] feet = { fighter.Feet.L, fighter.Feet.R };
            for (int side = 0; side < 2; side++)
            {
                Foot foot = feet[side];
                int index = (int)foot.Index;
                if (foot.Step != null || foot.Lifted == true) continue;
                double y = fighter.X[index * 3 + 1];
                double floor = Terrain.FloorAt(terrain, fighter.X[index * 3], fighter.X[index * 3 + 2], y + 0.3);
                out_[side] = y - fighter.Body.Lengths.Ankle - floor;
            }
            return out_;
        }

        public sealed class WalkResult
        {
            public int Reached;
            public double Seconds;
            public double[] StuckAt;
        }

        /// <summary>
        /// walker.js:37 walk: `fighter` through `waypoints` ([x, z] each), the stick fully forward, for at most `seconds` in all; `each` after every
        /// step; stage worlds keep their sections up (updateStage), then `think`. Stuck when not nearer for three seconds.
        /// </summary>
        public static WalkResult Walk(World world, Fighter fighter, IList<double[]> waypoints, double within = 0.4, double seconds = 60, Action<World, Fighter> each = null, Think think = null)
        {
            fighter.Walking = true;
            double started = world.Time;
            Think step = (current, dt) =>
            {
                if (current.Stage != null) StageFns.UpdateStage(current);
                think?.Invoke(current, dt);
            };
            for (int index = 0; index < waypoints.Count; index += 1)
            {
                double x = waypoints[index][0], z = waypoints[index][1];
                double lastCloser = world.Time;
                double best = double.PositiveInfinity;
                for (;;)
                {
                    double[] hips = HipsAt(fighter);
                    double distance = JsMath.Hypot(x - hips[0], z - hips[1]);
                    if (distance < within) break;
                    if (world.Time - started > seconds) return new WalkResult { Reached = index, Seconds = world.Time - started, StuckAt = hips };
                    if (distance < best - 0.05)
                    {
                        best = distance;
                        lastCloser = world.Time;
                    }
                    else if (world.Time - lastCloser > 3) return new WalkResult { Reached = index, Seconds = world.Time - started, StuckAt = hips };
                    fighter.GoTo = new[] { x, 0, z };
                    fighter.Move = 1;
                    Sim.Engine.Sim.Advance(world, 1.0 / 60, step);
                    each?.Invoke(world, fighter);
                }
            }
            fighter.Move = 0;
            return new WalkResult { Reached = waypoints.Count, Seconds = world.Time - started };
        }

        // ---- test/edges.js ----------------------------------------------------------------------------------------------------------------

        public sealed class Edge
        {
            public double[] At;
            public double Floor;
            public int[] Toward;
        }

        public sealed class Flood
        {
            public int Standing;
            public List<Edge> Edges;
            public bool Truncated;
        }

        private static string FloodKey(long ix, long iz, double level) => ix + "," + iz + "," + JsNumber(Js.Round(level * 20));

        private static string JsNumber(double x) => Js.NumberToString(x);

        /// <summary>edges.js:14 floodFill: every place a man can stand from `start` ([x, y, z]) by half-metre steps, and the edges he could walk off.</summary>
        public static Flood FloodFill(TerrainData terrain, double[] start, int limit = 400000, double? radius = null, double[] bounds = null)
        {
            CfgWorldTerrain spec = Spec;
            double r = radius ?? spec.BodyRadius;
            const double step = 0.5;
            var seen = new OrderedSet<string>();
            var edges = new OrderedMap<string, Edge>();
            var queue = new List<(long Ix, long Iz, double Floor)> { ((long)Js.Round(start[0] / step), (long)Js.Round(start[2] / step), start[1]) };
            seen.Add(FloodKey(queue[0].Ix, queue[0].Iz, start[1]));
            var at = new double[2];
            int[][] dirs = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
            int head = 0;
            while (head < queue.Count && queue.Count < limit)
            {
                (long ix, long iz, double floor) = queue[head];
                head += 1;
                for (int d = 0; d < dirs.Length; d++)
                {
                    int dx = dirs[d][0], dz = dirs[d][1];
                    double nx = (ix + dx) * step;
                    double nz = (iz + dz) * step;
                    if (bounds != null && (nx < bounds[0] || nx > bounds[1] || nz < bounds[2] || nz > bounds[3])) continue;
                    double next = Terrain.FloorAt(terrain, nx, nz, floor + spec.StepUp);
                    at[0] = nx;
                    at[1] = nz;
                    double lowest = double.IsFinite(next) ? next : floor;
                    bool moved = Terrain.PushOut(T.Config, terrain, at, r, lowest, lowest + spec.BodyHeight, spec.StepUp);
                    if (moved && JsMath.Hypot(at[0] - nx, at[1] - nz) > 0.04) continue;
                    if (!double.IsFinite(next) || floor - next > spec.ReachDown + 1e-6)
                    {
                        string cell = JsNumber(Js.Round(nx)) + "," + JsNumber(Js.Round(nz)) + "," + JsNumber(Js.Round(floor));
                        if (!edges.ContainsKey(cell)) edges[cell] = new Edge { At = new[] { nx, nz }, Floor = floor, Toward = new[] { dx, dz } };
                        continue;
                    }
                    string id = FloodKey(ix + dx, iz + dz, next);
                    if (seen.Contains(id)) continue;
                    seen.Add(id);
                    queue.Add((ix + dx, iz + dz, next));
                }
            }
            var list = new List<Edge>();
            foreach (KeyValuePair<string, Edge> pair in edges) list.Add(pair.Value); // js-for-of
            return new Flood { Standing = seen.Count, Edges = list, Truncated = queue.Count >= limit };
        }

        // ---- test/entrances.js ------------------------------------------------------------------------------------------------------------

        public sealed class Doorway
        {
            public string Section, Face, Label;
            public double[] Centre, Along, Normal, Half, Y;
            public double Sill;
        }

        private static string Fixed1(double x) => Js.ToFixed(x, 1);

        /// <summary>entrances.js:9 doorways: every walk-through opening of a stage's wall runs (not a window or a loop) as a box through the wall.</summary>
        public static List<Doorway> Doorways(Def stage, double margin = 0.25, double beyond = 0.8, double headroom = 2.4)
        {
            var doors = new List<Doorway>();
            for (int s = 0; s < stage.Sections.Count; s++)
            {
                Section section = stage.Sections[s];
                if (section.Decor == null) continue;
                for (int d = 0; d < section.Decor.Count; d++)
                {
                    Decor run = section.Decor[d];
                    if (run.Kind != "run") continue;
                    double dx = run.B[0] - run.A[0];
                    double dz = run.B[1] - run.A[1];
                    double length = JsMath.Hypot(dx, dz);
                    double[] along = { dx / length, dz / length };
                    if (run.Openings == null) continue;
                    for (int o = 0; o < run.Openings.Count; o++)
                    {
                        Opening opening = run.Openings[o];
                        if (opening.Solid == true || opening.Width < 1.2 || opening.Shape == "slit" || opening.Shape == "oillet" || opening.Shape == "lancet") continue;
                        double sill = opening.Sill;
                        double[] centre = { run.A[0] + along[0] * opening.At, run.A[1] + along[1] * opening.At };
                        doors.Add(new Doorway
                        {
                            Section = section.Id, Face = run.Face, Centre = centre, Along = along, Normal = new[] { -along[1], along[0] }, Sill = sill,
                            Half = new[] { opening.Width / 2 - margin, run.Thick.Value / 2 + beyond }, Y = new[] { sill + 0.3, Js.Min(opening.Top - 0.35, sill + headroom) },
                            Label = section.Id + (run.Face != null ? " " + run.Face : "") + " door at " + Fixed1(centre[0]) + "," + Fixed1(centre[1]) + " (sill " + Js.ToFixed(sill, 2) + ")",
                        });
                    }
                }
            }
            return doors;
        }

        /// <summary>entrances.js:129 blockedDoorways: it reads the land's heightfields (levelmode/landform.js stageBlocks, mainlandHeight, islandHeights).</summary>
        public static List<(string Door, string What)> BlockedDoorways(Def stage) =>
            throw new NotPortedException("levelmode/landform.js stageBlocks, mainlandHeight, islandHeights (test/entrances.js:129; no lane: B3-T reads landform.js at gen time only)");

        /// <summary>landform.js:88 mainlandHeight(stage): the drawn hillside's height at (x, z).</summary>
        public static Func<double, double, double> MainlandHeight(Def stage) =>
            throw new NotPortedException("levelmode/landform.js:88 mainlandHeight (no lane: B3-T reads landform.js at gen time only)");

        // ---- tools/botnav.js --------------------------------------------------------------------------------------------------------------

        /// <summary>botnav.js:15 standable: the floor under a point if a man at floor height y can stand there, else null.</summary>
        public static double? Standable(TerrainData terrain, double x, double z, double y, double radius)
        {
            CfgWorldTerrain spec = Spec;
            double floor = Terrain.FloorAt(terrain, x, z, y + spec.StepUp);
            if (!double.IsFinite(floor) || floor < y - spec.StepUp) return null;
            double low = floor + spec.Sag;
            return Terrain.PushOut(T.Config, terrain, new[] { x, z }, radius, low, low + spec.BodyHeight, spec.StepUp, low) ? (double?)null : floor;
        }

        public sealed class NavOptions
        {
            public double Cell = 0.5;
            public double Reach = 16;
            public int MaxNodes = 40000;
            public double? ToY;
        }

        private sealed class Node
        {
            public long Ix, Iz;
            public double Y, G, F;
            public Node Parent;
            public bool Closed;
        }

        /// <summary>botnav.js:28 findPath: a path over the terrain from `from` (x, z, y) to near `to`, [[x, z, floor], ...], or null.</summary>
        public static List<double[]> FindPath(TerrainData terrain, double[] from, double[] to, NavOptions options = null)
        {
            options ??= new NavOptions();
            return Search(terrain, from, to, options, Spec.BodyRadius + 0.15) ?? Search(terrain, from, to, options, Spec.BodyRadius + 0.02);
        }

        private static readonly int[][] Steps = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 }, new[] { 1, 1 }, new[] { 1, -1 }, new[] { -1, 1 }, new[] { -1, -1 } };

        /// <summary>botnav.js:33 search. `from` is { x, z, y } as [x, z, y].</summary>
        private static List<double[]> Search(TerrainData terrain, double[] from, double[] to, NavOptions o, double radius)
        {
            double cell = o.Cell;
            Func<double, long> layer = y => o.ToY == null ? 0 : (long)Js.Round(y / 1.5);
            Func<long, long, double, long> key = (ix, iz, y) => (ix * 100003 + iz) * 64 + layer(y) + 32;
            Func<long, double> cx = ix => ix * cell;
            long ix0 = (long)Js.Round(from[0] / cell);
            long iz0 = (long)Js.Round(from[1] / cell);
            Func<long, long, double> near = (ix, iz) => JsMath.Hypot(cx(ix) - to[0], cx(iz) - to[1]);
            double bx0 = Js.Min(from[0], to[0]) - o.Reach, bx1 = Js.Max(from[0], to[0]) + o.Reach, bz0 = Js.Min(from[1], to[1]) - o.Reach, bz1 = Js.Max(from[1], to[1]) + o.Reach;
            var nodes = new OrderedMap<long, Node>();
            var open = new List<Node>();
            void Push(Node node)
            {
                open.Add(node);
                int i = open.Count - 1;
                while (i > 0)
                {
                    int parent = (i - 1) >> 1;
                    if (open[parent].F <= open[i].F) break;
                    (open[parent], open[i]) = (open[i], open[parent]);
                    i = parent;
                }
            }
            Node Pop()
            {
                Node top = open[0];
                Node last = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);
                if (open.Count > 0)
                {
                    open[0] = last;
                    int i = 0;
                    for (;;)
                    {
                        int l = 2 * i + 1;
                        int r = l + 1;
                        int m = i;
                        if (l < open.Count && open[l].F < open[m].F) m = l;
                        if (r < open.Count && open[r].F < open[m].F) m = r;
                        if (m == i) break;
                        (open[m], open[i]) = (open[i], open[m]);
                        i = m;
                    }
                }
                return top;
            }
            var start = new Node { Ix = ix0, Iz = iz0, Y = from[2], G = 0, F = near(ix0, iz0) };
            nodes[key(ix0, iz0, from[2])] = start;
            Push(start);
            Node best = start;
            int count = 0;
            while (open.Count > 0 && count < o.MaxNodes)
            {
                Node node = Pop();
                if (node.Closed) continue;
                node.Closed = true;
                count += 1;
                double d = near(node.Ix, node.Iz);
                bool here = o.ToY == null || Math.Abs(node.Y - o.ToY.Value) < 2;
                if (here && d < near(best.Ix, best.Iz)) best = node;
                if (here && d <= cell * 1.1)
                {
                    best = node;
                    break;
                }
                var ok = new OrderedMap<long, double?>();
                double? Free(long ix, long iz)
                {
                    long k = ix * 100003 + iz;
                    if (ok.TryGetValue(k, out double? known)) return known;
                    double x = cx(ix);
                    double z = cx(iz);
                    double? floor = x < bx0 || x > bx1 || z < bz0 || z > bz1 ? null : Standable(terrain, x, z, node.Y, radius);
                    ok[k] = floor;
                    return floor;
                }
                for (int s = 0; s < Steps.Length; s++)
                {
                    int dx = Steps[s][0], dz = Steps[s][1];
                    long ix = node.Ix + dx;
                    long iz = node.Iz + dz;
                    double? floor = Free(ix, iz);
                    if (floor == null) continue;
                    if (dx != 0 && dz != 0 && (Free(node.Ix + dx, node.Iz) == null || Free(node.Ix, node.Iz + dz) == null)) continue;
                    long k = key(ix, iz, floor.Value);
                    double g = node.G + (dx != 0 && dz != 0 ? 1.414 : 1) * cell;
                    if (nodes.TryGetValue(k, out Node old) && old.G <= g) continue;
                    var next = new Node { Ix = ix, Iz = iz, Y = floor.Value, G = g, F = g + near(ix, iz), Parent = node };
                    nodes[k] = next;
                    Push(next);
                }
            }
            // (Near enough, or the nearest it came: a goal on a wall's far side with no way round is no path.)
            if (near(best.Ix, best.Iz) > 3) return null;
            var path = new List<double[]>();
            for (Node node = best; node != null; node = node.Parent) path.Add(new[] { cx(node.Ix), cx(node.Iz), node.Y });
            path.Reverse();
            path.RemoveAt(0);
            return path;
        }

        // ---- tools/stairs.js --------------------------------------------------------------------------------------------------------------

        public sealed class Stair
        {
            public string Name, Section;
            public List<double[]> Route;
            public double Floor, Top, Steps, Rise, Yaw, UpYaw;
            public bool Winding;
        }

        /// <summary>stairs.js:18 stairsOfStage: every straight flight (kind 'stairs') and winding stair (ten or more slab treads sharing an id).</summary>
        public static List<Stair> StairsOfStage(Def stage, double margin = 1)
        {
            var out_ = new List<Stair>();
            for (int s = 0; s < stage.Sections.Count; s++)
            {
                Section section = stage.Sections[s];
                var winding = new OrderedMap<string, List<SectionTerrain>>();
                for (int index = 0; index < section.Terrain.Count; index++)
                {
                    SectionTerrain solid = section.Terrain[index];
                    if (solid.Kind == "stairs")
                    {
                        double cos = JsMath.Cos(solid.Yaw);
                        double sin = JsMath.Sin(solid.Yaw);
                        double half = solid.Size[0] / 2;
                        Func<double, double[]> at = u => new[] { solid.At[0] + u * cos, solid.At[1] - u * sin };
                        out_.Add(new Stair
                        {
                            Name = section.Id + "/" + (solid.Id ?? "flight") + "#" + index, Section = section.Id, Route = new List<double[]> { at(-half - margin), at(-half + 0.35), at(half - 0.35), at(half + margin) },
                            Floor = solid.From.Value, Top = solid.From.Value + solid.Steps.Value * solid.Rise.Value, Steps = solid.Steps.Value, Rise = solid.Rise.Value, Yaw = solid.Yaw, UpYaw = solid.Yaw,
                        });
                    }
                    else if (solid.Kind == "slab" && !string.IsNullOrEmpty(solid.Id) && solid.Bottom.HasValue && solid.Bottom.Value > double.NegativeInfinity)
                    {
                        if (!winding.ContainsKey(solid.Id)) winding[solid.Id] = new List<SectionTerrain>();
                        winding[solid.Id].Add(solid);
                    }
                }
                foreach (KeyValuePair<string, List<SectionTerrain>> pair in winding) // js-for-of
                {
                    List<SectionTerrain> treads = pair.Value;
                    if (treads.Count < 10) continue;
                    Js.StableSort(treads, (a, b) => a.Top.Value - b.Top.Value);
                    var route = new List<double[]>();
                    for (int i = 0; i < treads.Count; i++) route.Add(treads[i].At);
                    out_.Add(new Stair { Name = section.Id + "/" + pair.Key, Section = section.Id, Route = route, Floor = treads[0].Top.Value - (treads[1].Top.Value - treads[0].Top.Value), Top = treads[treads.Count - 1].Top.Value, Steps = treads.Count, Rise = treads[1].Top.Value - treads[0].Top.Value, Winding = true });
                }
            }
            return out_;
        }

        /// <summary>stairs.js:11 BODIES: the forger (the level cast's), the heavy and the light (the game's).</summary>
        public static BodyInputs Body(string name) => name == "forger" ? Presets.Preset("forger") : Preset(name);

        /// <summary>stairs.js:47 setGait: 'walk'; 'run', the AI's; 'sprint', the player's run mode.</summary>
        public static void SetGait(Fighter fighter, string gait)
        {
            fighter.Running = gait != "walk";
            fighter.RunMode = gait == "sprint";
        }

        public sealed class TrekLog
        {
            public double Air, MinHip = double.PositiveInfinity, MaxDown;
            public int Reached;
            public List<string> StateChanges = new List<string>();
            public bool Done, Ok;
            public List<string> Events;
            public double Legs, Trunk;
            public List<string> Broken;
            public string State;
            public Fighter Fighter;
            public World World;
        }

        /// <summary>stairs.js:53 trek: run (or walk) a man along waypoints on a stage's terrain; what happened to him.</summary>
        public static TrekLog Trek(World world, Fighter fighter, IList<double[]> waypoints, string gait = "run", double seconds = 120, double within = 0.8)
        {
            fighter.Walking = true;
            SetGait(fighter, gait);
            var log = new TrekLog();
            string lastState = fighter.State;
            double started = world.Time;
            int listed = world.Events.Count;
            for (int i = 0; i < waypoints.Count; i += 1)
            {
                double x = waypoints[i][0], z = waypoints[i][1];
                double best = double.PositiveInfinity;
                double lastCloser = world.Time;
                for (;;)
                {
                    double[] h = HipsAt(fighter);
                    double d = JsMath.Hypot(x - h[0], z - h[1]);
                    if (d < within) break;
                    if (world.Time - started > seconds) return Finish(log, world, fighter, listed, false);
                    if (d < best - 0.05) { best = d; lastCloser = world.Time; }
                    else if (world.Time - lastCloser > 3) return Finish(log, world, fighter, listed, false);
                    fighter.GoTo = new[] { x, 0, z };
                    fighter.Move = 1;
                    SetGait(fighter, gait);
                    Sim.Engine.Sim.Advance(world, 1.0 / 60, (w, dt) => StageFns.UpdateStage(w));
                    if (fighter.State != lastState)
                    {
                        // ([+(time).toFixed(2), last, state, +hx.toFixed(1), +hz.toFixed(1)], as JSON.)
                        log.StateChanges.Add("[" + Js.NumberToString(Js.ParseNumber(Js.ToFixed(world.Time - started, 2))) + ",\"" + lastState + "\",\"" + fighter.State + "\"," + Js.NumberToString(Js.ParseNumber(Js.ToFixed(h[0], 1))) + "," + Js.NumberToString(Js.ParseNumber(Js.ToFixed(h[1], 1))) + "]");
                        lastState = fighter.State;
                    }
                    if (fighter.Air == true) log.Air += 1;
                    double hy = fighter.X[P.Pelvis * 3 + 1];
                    log.MinHip = Js.Min(log.MinHip, hy - Terrain.FloorAt(world.Arena.Terrain, h[0], h[1], hy));
                    log.MaxDown = Js.Max(log.MaxDown, -fighter.V[P.Pelvis * 3 + 1]);
                }
                log.Reached = i + 1;
            }
            return Finish(log, world, fighter, listed, true);
        }

        private static TrekLog Finish(TrekLog log, World world, Fighter fighter, int listed, bool done)
        {
            log.Done = done;
            log.Events = new List<string>();
            for (int i = listed; i < world.Events.Count; i++)
            {
                SimEvent e = world.Events[i];
                if (e.Fighter != fighter.Id || !(e.Kind == "fell" || e.Kind == "impact" || e.Kind == "broken" || e.Kind == "killed" || e.Kind == "stopped")) continue;
                // (`e.speed ?`: a speed that is there, not 0 and not NaN.)
                log.Events.Add(e.Kind + (e.Speed is double speed && speed != 0 && !double.IsNaN(speed) ? "@" + Js.ToFixed(speed, 1) : "") + ":" + string.Join("+", e.Effects ?? new List<string>()));
            }
            log.Legs = Js.ParseNumber(Js.ToFixed(Wounding.LegShare(world, fighter), 2));
            log.Trunk = Js.ParseNumber(Js.ToFixed(fighter.Trauma != null && fighter.Trauma.TryGetValue("trunk", out double trunk) ? trunk : 0, 2));
            log.Broken = new List<string>();
            if (fighter.Broken != null) foreach (string part in fighter.Broken) log.Broken.Add(part); // js-for-of
            log.State = fighter.State;
            log.Ok = done && fighter.State == "up" && log.Events.Count == 0 && log.Air == 0 && log.StateChanges.Count == 0;
            return log;
        }

        /// <summary>stairs.js:100 lone: a world of `stage` with only the player awake, on the floor at `at`, facing `yaw`; every door open; no chase.</summary>
        public static (World World, Fighter Me) Lone(Def stage, string bodyName, uint seed, double[] at, double floor, double yaw)
        {
            World world = StageWorld(WithoutChase(stage), Body(bodyName), seed);
            Fighter me = world.Fighters[0];
            List<StageMechanism> all = StageFns.MechanismsOf(stage);
            for (int i = 0; i < all.Count; i++) StageFns.SetMechanism(world, all[i].Id, "open");
            Fighters.PlaceOnFloor(me, at[0], at[1], floor, yaw);
            StageFns.UpdateStage(world, true);
            for (int i = 1; i < world.Fighters.Count; i++) world.Fighters[i].Dormant = true;
            return (world, me);
        }

        /// <summary>stairs.js:111 climbStair: one trek up (dir 'up') or down a stair.</summary>
        public static TrekLog ClimbStair(Def stage, Stair stair, string body, uint seed, string dir, string gait)
        {
            var route = new List<double[]>(stair.Route);
            if (dir != "up") route.Reverse();
            double[] start = route[0];
            double[] next = route[1];
            double yaw = JsMath.Atan2(-(next[1] - start[1]), next[0] - start[0]);
            double floor = dir == "up" ? stair.Floor : stair.Top;
            (World world, Fighter me) = Lone(stage, body, seed, start, floor, yaw);
            TrekLog log = Trek(world, me, route.GetRange(1, route.Count - 1), gait);
            log.Fighter = me;
            log.World = world;
            return log;
        }
    }
}
