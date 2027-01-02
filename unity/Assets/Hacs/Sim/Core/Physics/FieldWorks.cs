// src/physics/fieldworks.js (slice C7.5d): fieldworks and soft ground: stakes, walls, ditches, the lie of the land and mud, as the physics
// meets them; the step's `Mire` phase (physics.js:5085 mireStep). Every function in the source's order, whole.
// Module state: `compiledWorks` (:192, a WeakMap by the level's works spec) is an identity memo, the world's MemoTables.CompiledWorks
// (WorksOf takes the memo; a loaded world's is seeded by WalkFieldFns.SeedLoaded). The world's own state is `world.worksState`.
// Calls into other slices' code are placeholders that throw (knockOut: C7.4b). levelmode/water.js wadeDrag (no slice owns levelmode) is
// ported here, private, whole. Undefined is null; a JS truthiness test of a JsValue is FieldJs.Truthy.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    // FIELDWORKS (fieldworks.js:61) is FieldWorksSpec, generated (Tools~/gen-fieldtables.mjs, FieldTables.g.cs).

    /// <summary>softAt's `{ area, share }`; Area null is the source's null (no soft place there).</summary>
    public readonly struct SoftSpot
    {
        public readonly GridWorksSoft Area;
        public readonly double Share;

        public SoftSpot(GridWorksSoft area, double share)
        {
            Area = area;
            Share = share;
        }
    }

    /// <summary>faceOutside's `{ at: [x, z], up: [ux, uz] }`: the way out of a face's side.</summary>
    public sealed class FaceExit
    {
        public double[] At;
        public double[] Up;
    }

    /// <summary>horseMire's `{ sunk, pace }`.</summary>
    public readonly struct HorseMired
    {
        public readonly double Sunk;
        public readonly double Pace;

        /// <summary>The share of its gallop its legs can place their hooves at.</summary>
        public readonly double Legs;

        public HorseMired(double sunk, double pace, double legs = 1)
        {
            Sunk = sunk;
            Pace = pace;
            Legs = legs;
        }
    }

    /// <summary>What a stake's point does to a horse (fieldworks.js:1149 `{ blunt, cut, pierce }`), handed to mounted.js harmHorse.</summary>
    public sealed class WorksHarm
    {
        public double Blunt;
        public double Cut;
        public double Pierce;
        /// <summary>The way the point goes in, and how wide it is (m).</summary>
        public double[] Into;
        public double Width;
    }

    /// <summary>
    /// mounted.js's `hurt` (`{ jolt, harm }`, handed in to horseOnWorks and horseOnSolids): its jolt (a speed change, m/s, and the reason a fall
    /// would be told with) and its harmHorse. C7.5b implements it.
    /// </summary>
    public interface IWorksHurt
    {
        void Jolt(World world, Horse horse, double[] dv, string reason);
        void Harm(World world, Horse horse, Capsule capsule, WorksHarm harm, SimEvent ev);
    }

    /// <summary>JS value tests these modules make of the engine's JsValue fields, and `undefined` arithmetic on a nullable number.</summary>
    internal static class FieldJs
    {
        /// <summary>`if (value)`: undefined, null, false, 0, NaN and '' are false; any object is true.</summary>
        public static bool Truthy(JsValue value)
        {
            switch (value.Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null: return false;
                case JsKind.Bool: return value.Bool;
                case JsKind.Number: return value.Number != 0 && !double.IsNaN(value.Number);
                case JsKind.String: return value.Text.Length > 0;
                default: return true;
            }
        }

        /// <summary>`if (number)`: 0 and NaN are false.</summary>
        public static bool Truthy(double value) => value != 0 && !double.IsNaN(value);

        /// <summary>A number the source reads as it is: undefined (null here) is NaN in arithmetic.</summary>
        public static double Num(double? value) => value ?? double.NaN;

        /// <summary>The census gap a write would need (unity/Tools~ field census, slice E4): thrown, never skipped.</summary>
        public static NotPortedException Census(string place) => new NotPortedException("census: " + place + " has no typed field yet (E4)");
    }

    public static partial class FieldWorks
    {
        /// <summary>
        /// worksOf (:218): the works of an arena, compiled once per works spec (null for an arena without `works`). The source's WeakMap by spec
        /// is the world's memo.CompiledWorks (an identity memo: its walls are compared by reference), so a caller passes the world's memo, as
        /// Outfits' functions do; the source's callers that have only an arena (floorUnder, createWorld, ...) pass it at integration.
        /// </summary>
        public static GridWorks WorksOf(MemoTables memo, Arena arena)
        {
            Works spec = arena?.Works;
            if (spec == null) return null;
            if (!memo.CompiledWorks.TryGetValue(spec, out GridWorks works))
            {
                works = CompileWorks(spec);
                memo.CompiledWorks.AddOrUpdate(spec, works);
            }
            return works;
        }

        /// <summary>compileWorks (:229).</summary>
        private static GridWorks CompileWorks(Works spec)
        {
            var stakes = new List<GridWorksStake>();
            List<Stake> stakeLines = spec.Stakes;
            if (stakeLines != null)
            {
                for (int s = 0; s < stakeLines.Count; s++)
                {
                    Stake line = stakeLines[s];
                    double dx = line.To[0] - line.From[0];
                    double dz = line.To[1] - line.From[1];
                    double length = Js.Or(JsMath.Hypot(dx, dz), 1);
                    double count = Js.Max(1, Math.Floor(length / line.Every) + 1);
                    for (int row = 0; row < line.Rows; row += 1)
                    {
                        double shift = ((row % 2) * line.Stagger) * line.Every;
                        for (int k = 0; k < count; k += 1)
                        {
                            double along = Js.Min(length, k * line.Every + shift);
                            double[] foot = { line.From[0] + (dx * along) / length - line.Toward * row * line.RowGap, line.From[1] + (dz * along) / length };
                            double[] tip = { foot[0] + line.Toward * line.Reach, line.Height, foot[1] };
                            stakes.Add(new GridWorksStake { Id = stakes.Count, Foot = foot, Tip = tip });
                        }
                    }
                }
            }
            var walls = new List<Wall>();
            var screens = new List<Wall>();
            List<WorksWall> wallLines = spec.Walls;
            if (wallLines != null)
            {
                for (int w = 0; w < wallLines.Count; w++)
                {
                    WorksWall wall = wallLines[w];
                    List<double[]> points = wall.Points;
                    // (A screen only, `screen`: a parapet atop a wall's mass, standing over a walk men are on; bodies meet the wall's face, not it.)
                    bool intoScreens = wall.Screen == true;
                    double along = 0;
                    WallRun run = null;
                    bool joins = false;
                    int whole = 0;
                    for (int k = 0; k + 1 < points.Count; k += 1)
                    {
                        double[] a = points[k];
                        double[] b = points[k + 1];
                        double length = JsMath.Hypot(b[0] - a[0], b[1] - a[1]);
                        // The gaps of the whole line cut this piece into the stretches that stand.
                        var pieces = new List<double[]> { new[] { 0, length } };
                        List<double[]> gaps = wall.Gaps;
                        if (gaps != null)
                        {
                            for (int g = 0; g < gaps.Count; g++)
                            {
                                double from = gaps[g][0] - along;
                                double to = gaps[g][1] - along;
                                var cut = new List<double[]>();
                                for (int p = 0; p < pieces.Count; p++)
                                {
                                    double p0 = pieces[p][0];
                                    double p1 = pieces[p][1];
                                    if (to <= p0 || from >= p1)
                                    {
                                        cut.Add(new[] { p0, p1 });
                                        continue;
                                    }
                                    double s0 = Js.Max(p0, from);
                                    if (s0 - p0 > 0.05) cut.Add(new[] { p0, s0 });
                                    double e0 = Js.Min(p1, to);
                                    if (p1 - e0 > 0.05) cut.Add(new[] { e0, p1 });
                                }
                                pieces = cut;
                            }
                        }
                        for (int p = 0; p < pieces.Count; p++)
                        {
                            double p0 = pieces[p][0];
                            double p1 = pieces[p][1];
                            double ux = (b[0] - a[0]) / length;
                            double uz = (b[1] - a[1]) / length;
                            var piece = new Wall
                            {
                                A = new[] { a[0] + ux * p0, a[1] + uz * p0 },
                                B = new[] { a[0] + ux * p1, a[1] + uz * p1 },
                                U = new[] { ux, uz },
                                Length = p1 - p0,
                                Height = wall.Height,
                                Kind = Js.Coalesce(wall.Kind, "palisade"),
                                Cover = wall.Cover,
                                ScreenHeight = wall.ScreenHeight ?? wall.Height,
                            };
                            if (intoScreens) screens.Add(piece);
                            else
                            {
                                // (Of one run with the stretch before it, where that one goes on to the bend and this one from it.)
                                if (!joins || p0 > 0)
                                {
                                    run = new WallRun();
                                    whole = 0;
                                }
                                piece.Run = run;
                                piece.RunFrom = run.Length;
                                run.Length += piece.Length;
                                joins = p1 >= length;
                                if (joins) whole += 1;
                                walls.Add(piece);
                            }
                        }
                        if (pieces.Count == 0) joins = false;
                        if (run != null && whole == points.Count - 1 && whole > 2) run.Closed = JsMath.Hypot(points[0][0] - b[0], points[0][1] - b[1]) < 0.05;
                        // What stops a missile (physics/cover.js): the standing stretches to their top, and in each gap the solid mass below it
                        // (`solid` m: a town wall's face under its crenel, where a ladder stands; a cart's interval in a palisade has none).
                        if (wall.Cover != null && wall.Solid > 0 && gaps != null)
                        {
                            for (int g = 0; g < gaps.Count; g++)
                            {
                                double from = Js.Max(0, gaps[g][0] - along);
                                double to = Js.Min(length, gaps[g][1] - along);
                                if (to - from <= 0.05) continue;
                                double ux = (b[0] - a[0]) / length;
                                double uz = (b[1] - a[1]) / length;
                                // (A gap's solid piece: the wall's keys in this literal's order, and `gap`: Wall's key orders hold it.)
                                screens.Add(new Wall
                                {
                                    A = new[] { a[0] + ux * from, a[1] + uz * from },
                                    B = new[] { a[0] + ux * to, a[1] + uz * to },
                                    U = new[] { ux, uz },
                                    Length = to - from,
                                    Height = wall.Solid.Value,
                                    ScreenHeight = wall.Solid.Value,
                                    Kind = Js.Coalesce(wall.Kind, "palisade"),
                                    Cover = wall.Cover,
                                    Gap = true,
                                });
                            }
                        }
                        along += length;
                    }
                }
            }
            var ditches = new List<GridWorksDitch>();
            if (spec.Ditches != null) for (int d = 0; d < spec.Ditches.Count; d++) ditches.Add(CompileDitch(spec.Ditches[d]));
            var ground = new List<GridWorksGround>();
            if (spec.Ground != null)
            {
                for (int g = 0; g < spec.Ground.Count; g++)
                {
                    Ground field = spec.Ground[g];
                    ground.Add(new GridWorksGround
                    {
                        At = field.At,
                        Size = field.Size,
                        Cells = field.Cells,
                        Heights = field.Heights,
                        Base = field.Base,
                        Box = new GridWorksGroundBox
                        {
                            X = new[] { field.At[0] - field.Size[0] / 2, field.At[0] + field.Size[0] / 2 },
                            Z = new[] { field.At[1] - field.Size[1] / 2, field.At[1] + field.Size[1] / 2 },
                        },
                    });
                }
            }
            // `{ surface: 'mud', viscosity: 2, footing: 0.7, firm: 0.5, water: 0, ...area }`: every census soft place has all its keys, so the spread's own.
            var soft = new List<GridWorksSoft>();
            if (spec.Soft != null)
            {
                for (int s = 0; s < spec.Soft.Count; s++)
                {
                    Soft area = spec.Soft[s];
                    soft.Add(new GridWorksSoft
                    {
                        Surface = area.Surface,
                        Viscosity = area.Viscosity,
                        Footing = area.Footing,
                        Firm = area.Firm,
                        Water = area.Water,
                        X = area.X,
                        Z = area.Z,
                        Depth = area.Depth,
                        Edge = area.Edge,
                        // (A puddle's own, the Last Gate's: E4c's census.)
                        Shape = area.Shape,
                        Murk = area.Murk,
                        Bare = area.Bare,
                    });
                }
            }
            // A box round everything, to pass over a man far from all of it at once.
            var xs = new List<double>();
            var zs = new List<double>();
            for (int s = 0; s < stakes.Count; s++)
            {
                xs.Add(stakes[s].Foot[0]);
                xs.Add(stakes[s].Tip[0]);
                zs.Add(stakes[s].Foot[1]);
            }
            for (int w = 0; w < walls.Count; w++)
            {
                xs.Add(walls[w].A[0]);
                xs.Add(walls[w].B[0]);
                zs.Add(walls[w].A[1]);
                zs.Add(walls[w].B[1]);
            }
            Near near = xs.Count > 0 ? new Near { X = new[] { MinOf(xs) - 1.5, MaxOf(xs) + 1.5 }, Z = new[] { MinOf(zs) - 1.5, MaxOf(zs) + 1.5 } } : null;
            var covered = new List<Wall>();
            for (int w = 0; w < walls.Count; w++) if (walls[w].Cover != null) covered.Add(walls[w]);
            screens.InsertRange(0, covered);
            // (`relief`: whether anything here lifts the ground off y = 0.)
            return new GridWorks { Stakes = stakes, Walls = walls, Screens = screens, Ditches = ditches, Ground = ground, Relief = ditches.Count > 0 || ground.Count > 0, Soft = soft, Near = near, Spec = spec };
        }

        private static double MinOf(List<double> values)
        {
            double least = double.PositiveInfinity;
            for (int i = 0; i < values.Count; i++) least = Js.Min(least, values[i]);
            return least;
        }

        private static double MaxOf(List<double> values)
        {
            double most = double.NegativeInfinity;
            for (int i = 0; i < values.Count; i++) most = Js.Max(most, values[i]);
            return most;
        }

        private static double MaxOf(double[] values)
        {
            double most = double.NegativeInfinity;
            for (int i = 0; i < values.Length; i++) most = Js.Max(most, values[i]);
            return most;
        }

        /// <summary>
        /// wallsOf (:302): the walls a man meets in this world: the works' own, and the stretches the battle has closed (a ladder pushed off its
        /// gap). Without a world, the works' own.
        /// </summary>
        public static List<Wall> WallsOf(GridWorks works, World world = null)
        {
            List<Wall> closed = world?.WorksState?.Closed;
            if (closed == null || closed.Count == 0) return works.Walls;
            WorksState state = world.WorksState;
            if (!ReferenceEquals(state.ClosedFor, closed) || state.ClosedVersion != state.Version)
            {
                var all = new List<Wall>(works.Walls);
                all.AddRange(closed);
                state.ClosedWalls = all;
                state.ClosedFor = closed;
                state.ClosedVersion = state.Version;
            }
            return state.ClosedWalls;
        }

        /// <summary>compileDitch (:319).</summary>
        private static GridWorksDitch CompileDitch(Ditch ditch)
        {
            List<double[]> points = ditch.Points ?? new List<double[]> { new[] { ditch.From[0], ditch.From[1], 1, 1 }, new[] { ditch.To[0], ditch.To[1], 1, 1 } };
            var pieces = new List<GridWorksDitchPiece>();
            double start = 0;
            for (int k = 0; k + 1 < points.Count; k += 1)
            {
                double[] a = points[k];
                double[] b = points[k + 1];
                double length = Js.Or(JsMath.Hypot(b[0] - a[0], b[1] - a[1]), 1);
                double[] u = { (b[0] - a[0]) / length, (b[1] - a[1]) / length };
                pieces.Add(new GridWorksDitchPiece { A = new[] { a[0], a[1] }, U = u, Left = new[] { u[1], -u[0] }, Length = length, Start = start });
                start += length;
            }
            var deep = new double[points.Count];
            var wide = new double[points.Count];
            var xs = new List<double>(points.Count);
            var zs = new List<double>(points.Count);
            for (int k = 0; k < points.Count; k++)
            {
                deep[k] = points[k].Length > 2 ? points[k][2] : 1;
                wide[k] = points[k].Length > 3 ? points[k][3] : 1;
            }
            double apron = ditch.Apron ?? 0;
            double widest = MaxOf(wide);
            double low = ditch.Profile[0][0] * widest - apron;
            double high = ditch.Profile[ditch.Profile.Count - 1][0] * widest + apron;
            double reach = Js.Max(-low, high);
            for (int k = 0; k < points.Count; k++)
            {
                xs.Add(points[k][0]);
                zs.Add(points[k][1]);
            }
            // (A straight ditch along z, as Cerignola's: its box is its strip exactly, the profile's own ends.)
            bool alongZ = pieces.Count == 1 && Math.Abs(pieces[0].U[0]) < 1e-9;
            Box box;
            if (alongZ)
            {
                double x0 = MinOf(xs) + low * pieces[0].Left[0];
                double x1 = MaxOf(xs) + high * pieces[0].Left[0];
                // (`.sort((p, q) => p - q)` of the two.)
                box = new Box { X = x1 - x0 < 0 ? new[] { x1, x0 } : new[] { x0, x1 }, Z = new[] { MinOf(zs), MaxOf(zs) } };
            }
            else box = new Box { X = new[] { MinOf(xs) - reach, MaxOf(xs) + reach }, Z = new[] { MinOf(zs) - reach, MaxOf(zs) + reach } };
            return new GridWorksDitch { From = pieces[0].A, U = pieces[0].U, Left = pieces[0].Left, Length = start, Profile = ditch.Profile, Pieces = pieces, Deep = deep, Wide = wide, Apron = apron, Box = box, Bends = ditch.Points != null };
        }

        /// <summary>
        /// onDitch (:352): where (x, z) is against a ditch's line: `across` (m, to its left, signed) and the profile's scales there (`deep`,
        /// `wide`); false beyond the line's ends. (The source returns `{ across, deep, wide }` or null.)
        /// </summary>
        private static bool OnDitch(GridWorksDitch ditch, double x, double z, out double across, out double deep, out double wide)
        {
            double bestOff = double.PositiveInfinity;
            double bestSide = 0;
            int bestK = -1;
            double bestAlong = 0;
            double bestClamped = 0;
            for (int k = 0; k < ditch.Pieces.Count; k += 1)
            {
                GridWorksDitchPiece piece = ditch.Pieces[k];
                double rx = x - piece.A[0];
                double rz = z - piece.A[1];
                double along = rx * piece.U[0] + rz * piece.U[1];
                double clamped = Js.Max(0, Js.Min(piece.Length, along));
                double side = rx * piece.Left[0] + rz * piece.Left[1];
                double off = JsMath.Hypot(rx - piece.U[0] * clamped, rz - piece.U[1] * clamped);
                if (bestK >= 0 && off >= bestOff) continue;
                bestOff = off;
                bestSide = side;
                bestK = k;
                bestAlong = along;
                bestClamped = clamped;
            }
            bool first = bestK == 0 && bestAlong < 0;
            bool last = bestK == ditch.Pieces.Count - 1 && bestAlong > ditch.Pieces[bestK].Length;
            if (first || last)
            {
                across = deep = wide = 0;
                return false;
            }
            double share = bestClamped / ditch.Pieces[bestK].Length;
            across = bestSide < 0 ? -bestOff : bestOff;
            deep = ditch.Deep[bestK] + (ditch.Deep[bestK + 1] - ditch.Deep[bestK]) * share;
            wide = ditch.Wide[bestK] + (ditch.Wide[bestK + 1] - ditch.Wide[bestK]) * share;
            return true;
        }

        /// <summary>worksStateOf (:384): the world's own state of its works.</summary>
        public static WorksState WorksStateOf(World world)
        {
            if (world.WorksState == null)
            {
                world.WorksState = new WorksState { Broken = new OrderedSet<double>(), Smother = 0, Closed = new List<Wall>(), Version = 0, ClosedWalls = null, ClosedFor = null, ClosedVersion = -1 };
            }
            return world.WorksState;
        }

        /// <summary>stakeStanding (:390): whether a stake still stands in this world.</summary>
        public static bool StakeStanding(World world, GridWorksStake stake) => !WorksStateOf(world).Broken.Contains(stake.Id);

        // ---- The ground: relief and soft places --------------------------------------------------

        /// <summary>reliefAt (:395): the height of the ground at (x, z) the lie of the land, the ditches and the banks make (0 where there are none).</summary>
        public static double ReliefAt(GridWorks works, double x, double z)
        {
            if (works == null || !works.Relief) return 0;
            double height = 0;
            for (int g = 0; g < works.Ground.Count; g++)
            {
                GridWorksGround field = works.Ground[g];
                if (x < field.Box.X[0] || x > field.Box.X[1] || z < field.Box.Z[0] || z > field.Box.Z[1]) continue;
                height += Terrain.FieldHeight(field.Heights, field.Cells[0], field.Cells[1], (x - field.Box.X[0]) / field.Size[0], (z - field.Box.Z[0]) / field.Size[1]);
            }
            for (int d = 0; d < works.Ditches.Count; d++)
            {
                GridWorksDitch ditch = works.Ditches[d];
                if (x < ditch.Box.X[0] || x > ditch.Box.X[1] || z < ditch.Box.Z[0] || z > ditch.Box.Z[1]) continue;
                if (!OnDitch(ditch, x, z, out double atAcross, out double atDeep, out double atWide)) continue;
                // Read against the profile as dug here: its offsets × `wide`, its heights × `deep`.
                double across = atAcross / atWide;
                List<double[]> profile = ditch.Profile;
                if (across <= profile[0][0] || across >= profile[profile.Count - 1][0]) continue;
                for (int k = 1; k < profile.Count; k += 1)
                {
                    if (across > profile[k][0]) continue;
                    double o0 = profile[k - 1][0];
                    double h0 = profile[k - 1][1];
                    double o1 = profile[k][0];
                    double h1 = profile[k][1];
                    height += (h0 + ((h1 - h0) * (across - o0)) / (o1 - o0)) * atDeep;
                    break;
                }
            }
            return height;
        }

        /// <summary>faceBetween (:426): +1 up a face, -1 down one, 0 neither, moving from `from` to `to` ([x, z]).</summary>
        public static double FaceBetween(GridWorks works, double[] from, double[] to) => FaceBetween(works, from[0], from[1], to[0], to[1]);

        private static double FaceBetween(GridWorks works, double fromX, double fromZ, double toX, double toZ)
        {
            if (works == null || !works.Relief) return 0;
            double rise = ReliefAt(works, toX, toZ) - ReliefAt(works, fromX, fromZ);
            if (Math.Abs(rise) < 1e-4) return 0;
            double run = JsMath.Hypot(toX - fromX, toZ - fromZ);
            return Math.Abs(rise) > FieldWorksSpec.Face.Steepest * run ? Js.Sign(rise) : 0;
        }

        /// <summary>
        /// The way out of a slope for a part `under` m beneath it that did not come down on it from above (his own: no line of the web's): along
        /// the slope's normal, as a plane stops a thing, not straight up. The ground's grade at (x, z) is (gx, gz); the part moves (dx, dy, dz),
        /// which on flat ground is `under` m up and nothing else. (Cerignola, 12-25: the ditch's sides, 2.4 up for 1 along, are under a face's
        /// steepness, so a knee or a hand moved sideways into one was put on its top at once, half a metre a substep, and the man was thrown
        /// up at 15 m/s, his feet 2.3 m over the ditch's floor.)
        /// </summary>
        public static void OutOfSlope(GridWorks works, double x, double z, double under, out double dx, out double dy, out double dz)
        {
            const double e = 0.02;
            double gx = (ReliefAt(works, x + e, z) - ReliefAt(works, x - e, z)) / (2 * e);
            double gz = (ReliefAt(works, x, z + e) - ReliefAt(works, x, z - e)) / (2 * e);
            OutOfSlope(gx, gz, under, out dx, out dy, out dz);
        }

        /// <summary>The same over a grade given.</summary>
        public static void OutOfSlope(double gx, double gz, double under, out double dx, out double dy, out double dz)
        {
            double across = 1 + gx * gx + gz * gz;
            dy = under / across;
            dx = -gx * dy;
            dz = -gz * dy;
        }

        /// <summary>faceOutside (:440): a point inside a face, `height` m up: the nearest place out of its side, and the face's way up; or null.</summary>
        public static FaceExit FaceOutside(GridWorks works, double x, double z, double height) => FaceOutside(works, x, z, height, out _, out _);

        /// <summary>The same, and the ground's grade there as it read it (for the slope under a face's steepness: OutOfSlope, with no second reading).</summary>
        public static FaceExit FaceOutside(GridWorks works, double x, double z, double height, out double gx, out double gz)
        {
            const double e = 0.02;
            gx = (ReliefAt(works, x + e, z) - ReliefAt(works, x - e, z)) / (2 * e);
            gz = (ReliefAt(works, x, z + e) - ReliefAt(works, x, z - e)) / (2 * e);
            double grade = JsMath.Hypot(gx, gz);
            if (grade <= FieldWorksSpec.Face.Steepest) return null;
            double[] up = { gx / grade, gz / grade };
            for (double d = FieldWorksSpec.Face.Tread; d <= FieldWorksSpec.Face.Reach; d += FieldWorksSpec.Face.Tread)
            {
                double[] at = { x - up[0] * d, z - up[1] * d };
                if (ReliefAt(works, at[0], at[1]) <= height + FieldWorksSpec.Face.Tread) return new FaceExit { At = at, Up = up };
            }
            return null;
        }

        /// <summary>softEllipseInside (:456): how far (m) a point is inside a soft place drawn as the ellipse in its box (negative: outside).</summary>
        private static double SoftEllipseInside(GridWorksSoft area, double x, double z)
        {
            double hx = (area.X[1] - area.X[0]) / 2;
            double hz = (area.Z[1] - area.Z[0]) / 2;
            double reach = JsMath.Hypot((x - (area.X[0] + hx)) / hx, (z - (area.Z[0] + hz)) / hz);
            return (1 - reach) * Js.Min(hx, hz);
        }

        /// <summary>`area.shape` (a puddle's 'ellipse', lastgate.js:464; else undefined).</summary>
        private static string ShapeOf(GridWorksSoft area) => area.Shape;

        /// <summary>softAt (:464): the soft place at (x, z) and how far into it (1 well inside, less within its `edge`); Area null if none.</summary>
        public static SoftSpot SoftAt(GridWorks works, double x, double z)
        {
            if (works == null || works.Soft.Count == 0) return default;
            for (int s = 0; s < works.Soft.Count; s++)
            {
                GridWorksSoft area = works.Soft[s];
                // (A puddle, `shape` 'ellipse': the ellipse in its box, `inside` how far in from its rim along the shorter half-axis.)
                double inside = ShapeOf(area) == "ellipse" ? SoftEllipseInside(area, x, z) : Js.Min(Js.Min(x - area.X[0], area.X[1] - x), Js.Min(z - area.Z[0], area.Z[1] - z));
                if (inside <= 0) continue;
                return new SoftSpot(area, Js.Min(1, inside / area.Edge));
            }
            return default;
        }

        /// <summary>standingWater (:476): the water standing over a soft place's surface where `soft` is (m; 0 for dry-surfaced mud).</summary>
        public static double StandingWater(SoftSpot soft) => soft.Area != null ? soft.Area.Water * soft.Share : 0;

        /// <summary>sinkage (:481): how deep (m) a load `kg` pressing on `contact` m² sinks into a soft place, to its firm layer.</summary>
        public static double Sinkage(Config config, GridWorksSoft area, double kg, double contact = FieldWorksSpec.Mud.FootArea)
        {
            double pressure = (kg * config.World.Gravity) / contact;
            return Js.Min(area.Firm, area.Depth * JsMath.Pow(pressure / FieldWorksSpec.Mud.Pressure, FieldWorksSpec.Mud.Exponent));
        }

        /// <summary>All a man presses on the ground with: `fighter.body.massKg + (fighter.weapon?.spec.mass ?? 0)`.</summary>
        private static double LadenKg(Fighter fighter) => FieldJs.Num(fighter.Body.MassKg) + (fighter.Weapon == null ? 0 : fighter.Weapon.Spec.Mass ?? 0);

        /// <summary>footSink (:488): how deep a man's feet go into the soft ground under (x, z), all he carries on one foot (0 off it).</summary>
        public static double FootSink(Config config, GridWorks works, Fighter fighter, double x, double z)
        {
            SoftSpot soft = SoftAt(works, x, z);
            if (soft.Area == null) return 0;
            return Sinkage(config, soft.Area, LadenKg(fighter)) * soft.Share;
        }

        /// <summary>WORKS_BEARING (:495) with its share: his feet 1, his knees `knee`, his hands `hand`, the rest of him `lying`.</summary>
        private static double BearingShare(int index)
        {
            if (index == P.LFoot || index == P.RFoot) return 1;
            if (index == P.LKnee || index == P.RKnee) return FieldWorksSpec.Mud.Knee;
            if (index == P.LHand || index == P.RHand) return FieldWorksSpec.Mud.Hand;
            return FieldWorksSpec.Mud.Lying;
        }

        /// <summary>floorFor (:501): the floor under a man's part `index` at (x, z): the relief, less how far that part sinks into soft ground there.</summary>
        public static double FloorFor(Config config, GridWorks works, Fighter fighter, int index, double x, double z)
        {
            double floor = ReliefAt(works, x, z);
            if (works.Soft.Count == 0) return floor;
            SoftSpot soft = SoftAt(works, x, z);
            if (soft.Area == null) return floor;
            double share = BearingShare(index);
            floor -= Sinkage(config, soft.Area, LadenKg(fighter)) * soft.Share * share;
            return floor;
        }

        /// <summary>looseFloor (:513): the floor for something lying loose: the relief, and the mud's lying sink.</summary>
        public static double LooseFloor(GridWorks works, double x, double z)
        {
            SoftSpot soft = SoftAt(works, x, z);
            return ReliefAt(works, x, z) - (soft.Area != null ? soft.Area.Depth * soft.Share * FieldWorksSpec.Mud.Lying : 0);
        }

        /// <summary>worksSurface (:519): the ear's name for the ground at (x, z), or null where the works say nothing.</summary>
        public static string WorksSurface(GridWorks works, double x, double z) => SoftAt(works, x, z).Area?.Surface;

        // ---- A man on the works: his stance, his steps, his parts ----------------------------

        /// <summary>
        /// mireStep (:532), the step's Mire phase: for each man on his feet in a world with works, how deep his stance stands (`fighter.lift`),
        /// what the soft ground does to his legs (`fighter.wading`, `fighter.mired`), and who is smothering.
        /// </summary>
        public static void MireStep(World world, double dt)
        {
            GridWorks works = WorksOf(world.Memo, world.Arena);
            if (works == null) return;
            Config config = world.Tables.Config;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Dormant == true || fighter.Mount != null)
                {
                    fighter.Mired = null;
                    fighter.JsSet("mired");
                    continue;
                }
                double x = fighter.Root[0];
                double z = fighter.Root[1];
                SoftSpot soft = works.Soft.Count > 0 ? SoftAt(works, x, z) : default;
                double sink = soft.Area != null ? Sinkage(config, soft.Area, LadenKg(fighter)) * soft.Share : 0;
                Mired mired = fighter.Mired;
                if (mired == null)
                {
                    mired = fighter.Mired = new Mired { Sunk = 0, Footing = 1 };
                    fighter.JsSet("mired");
                }
                double rate = FieldWorksSpec.Mud.SinkRate * dt;
                mired.Sunk += Js.Max(-rate, Js.Min(rate, sink - mired.Sunk));
                // (Unity's own: the place's `footing` is the reference man's, sunk to `depth`; the deeper a man has gone in, the worse his, for a foot he must first draw out saves him from no fall. So
                // a man in full harness stands, is shoved and gets up worse in it than an archer in his jack. It was one number for everybody.)
                mired.Footing = soft.Area != null ? Js.Max(0, 1 - (1 - soft.Area.Footing) * mired.Sunk / soft.Area.Depth) : 1;
                // (A jump holds the stance itself; a rider's is the saddle's; a man on a ladder stands on its rungs: physics/ladders.js.)
                if (fighter.Jump == null && fighter.Climbing == null)
                {
                    fighter.Lift = ReliefAt(works, x, z) - mired.Sunk;
                    PlantOnWorks(config, works, fighter, mired.Sunk);
                }
                MireHoldLegs(config, fighter, soft, mired.Sunk, dt);
            }
            SmotherStep(world, works, dt);
        }

        /// <summary>plantOnWorks (:563): each foot's floor (`foot.floor`, a step's `floorFrom` and `floorTo`): the relief less how far it is sunk.</summary>
        private static void PlantOnWorks(Config config, GridWorks works, Fighter fighter, double sunk)
        {
            Sided<Foot> feet = fighter.Feet;
            if (fighter.State != FighterStates.Up || fighter.Crawling == true)
            {
                feet.L.Floor = feet.R.Floor = fighter.Lift;
                return;
            }
            PlantFoot(config, works, fighter, sunk, feet.L);
            PlantFoot(config, works, fighter, sunk, feet.R);
        }

        /// <summary>The body of plantOnWorks' `for (const foot of [feet.l, feet.r])`.</summary>
        private static void PlantFoot(Config config, GridWorks works, Fighter fighter, double sunk, Foot foot)
        {
            if (foot.Lifted == true) return;
            if (foot.Step != null)
            {
                if (foot.Step.FloorFrom == null) foot.Step.FloorFrom = foot.Floor ?? WorksFloorAt(config, works, fighter, sunk, foot.Step.From);
                foot.Step.FloorTo = WorksFloorAt(config, works, fighter, sunk, foot.Step.To);
            }
            else foot.Floor = WorksFloorAt(config, works, fighter, sunk, foot.Planted);
        }

        /// <summary>
        /// plantOnWorks' `floorAt` (:571): a foot is not set down across a face from where he stands (there, his stance's own floor); else the
        /// relief at `at` ([x, y, z]) less its sink, no deeper than the stance has gone and a little.
        /// </summary>
        private static double? WorksFloorAt(Config config, GridWorks works, Fighter fighter, double sunk, double[] at)
        {
            if (FieldJs.Truthy(FaceBetween(works, fighter.Root[0], fighter.Root[1], at[0], at[2]))) return fighter.Lift;
            return ReliefAt(works, at[0], at[2]) - Js.Min(FootSink(config, works, fighter, at[0], at[2]), sunk + FieldWorksSpec.Mud.Stride);
        }

        /// <summary>mireHoldLegs (:585): the soft ground's hold on his legs, as standing water's (levelmode wadeGear's record, `mud: true`).</summary>
        private static void MireHoldLegs(Config config, Fighter fighter, SoftSpot soft, double sunk, double dt)
        {
            GearTraits gear = fighter.Body.Gear;
            if (fighter.Wading != null && !ReferenceEquals(fighter.Wading.Gear, gear)) { fighter.Wading = null; fighter.JsSet("wading"); }
            // (What stands on the mud, `water` m, is over his feet as much as the mud he is sunk in.)
            Drag drag = soft.Area != null && sunk > 0 ? WadeDrag(soft.Area, sunk + StandingWater(soft), fighter.Body.HeightM) : null;
            Drag held = drag != null && drag.Foot < 1 ? drag : null;
            Wading wading = fighter.Wading;
            if (held != null)
            {
                if (wading == null)
                {
                    wading = fighter.Wading = new Wading { Gear = gear, Base = new Base { Foot = gear.Foot, Accel = gear.Accel }, Set = null, Drag = held, Act = 1, Mud = true };
                    fighter.JsSet("wading");
                }
                else if (wading.Set != null && (gear.Foot != wading.Set.Foot || gear.Accel != wading.Set.Accel)) wading.Base = new Base { Foot = gear.Foot, Accel = gear.Accel };
                gear.Foot = wading.Base.Foot * held.Foot;
                gear.Accel = wading.Base.Accel * held.Accel;
                wading.Set = new Set { Foot = gear.Foot, Accel = gear.Accel };
                wading.Drag = held;
                wading.Act = held.Act;
                if (dt > 0 && fighter.State == FighterStates.Up) Overdraft.DrawStamina(config, fighter, SlogCost(config, fighter, sunk) * dt);
            }
            else if (wading != null && wading.Mud)
            {
                if (gear.Foot == wading.Set.Foot && gear.Accel == wading.Set.Accel)
                {
                    gear.Foot = wading.Base.Foot;
                    gear.Accel = wading.Base.Accel;
                }
                fighter.Wading = null;
                fighter.JsSet("wading");
            }
        }

        /// <summary>
        /// levelmode/water.js waterViscosity (:211): `water.viscosity ?? WATER.viscosity[water.murk] ?? 1`. A compiled soft place always has its
        /// `viscosity` (compileWorks' default, 2), so its own.
        /// </summary>
        private static double WaterViscosity(GridWorksSoft water) => water.Viscosity;

        // LEVEL_CONFIG.wade (levelmode/config.js:92), the part wadeDrag reads: WadeHeight .. WadeShare, generated (Tools~/gen-fieldtables.mjs, FieldTables.g.cs).

        /// <summary>
        /// levelmode/water.js wadeDrag (:221), with LEVEL_CONFIG.wade: what `depth` m over a man's feet does to him, as a man `heightM` tall:
        /// `{ depth, foot, accel, act, viscosity }` (the engine's Drag, the key order the same).
        /// </summary>
        internal static Drag WadeDrag(GridWorksSoft water, double depth, double? heightM, double? thick = null)
        {
            double viscosity = thick ?? WaterViscosity(water);
            double reference = depth * (WadeHeight / Js.Or(heightM, WadeHeight));
            double share = 1;
            if (reference > WadeDepth(0))
            {
                share = WadeShare(WadeRows - 1);
                for (int k = 1; k < WadeRows; k += 1)
                {
                    if (reference <= WadeDepth(k))
                    {
                        double d0 = WadeDepth(k - 1);
                        double s0 = WadeShare(k - 1);
                        double d1 = WadeDepth(k);
                        double s1 = WadeShare(k);
                        share = s0 + ((s1 - s0) * (reference - d0)) / (d1 - d0);
                        break;
                    }
                }
            }
            double engaged = Js.Max(0, Js.Min(1, (reference - WadeThickFrom) / (WadeThickFull - WadeThickFrom)));
            double stuck = viscosity > 1 ? JsMath.Pow(viscosity, -WadeThickExp * engaged) : 1;
            double foot = share * stuck;
            return new Drag { Depth = reference, Foot = foot, Accel = JsMath.Pow(foot, WadeAccel), Act = JsMath.Pow(stuck, WadeAct), Viscosity = viscosity };
        }

        /// <summary>slogCost (:617), at his own pace (the source's default `speed`: his root velocity's).</summary>
        public static double SlogCost(Config config, Fighter fighter, double sunk)
        {
            double[] velocity = fighter.RootVelocity;
            return SlogCost(config, fighter, sunk, JsMath.Hypot(velocity != null ? velocity[0] : 0, velocity != null ? velocity[1] : 0));
        }

        /// <summary>slogCost (:617): what slogging through mud `sunk` m deep at `speed` m/s costs a man a second, in stamina.</summary>
        public static double SlogCost(Config config, Fighter fighter, double sunk, double speed)
        {
            if (speed < 0.05 || sunk <= 0) return 0;
            CfgWorld w = config.World;
            double aerobic = Js.Or(fighter.Body.Aerobic, 1);
            double steps = speed / FieldWorksSpec.Mud.Step;
            double work = steps * FieldJs.Num(fighter.Body.MassKg) * w.Gravity * sunk * (w.Jump.Cost / w.Jump.WorkRef) / aerobic;
            double labour = Js.Min(1, speed / FieldWorksSpec.Mud.Labour);
            double forgone = (1 - w.RunMode.Recovery) * w.StaminaRecovery * aerobic * labour;
            return work + forgone;
        }

        /// <summary>spentPace (:632): the fastest a spent man can go through mud `sunk` m deep, his breathing paying for it (bisected).</summary>
        public static double SpentPace(Config config, Fighter fighter, double sunk, double recovery)
        {
            if (sunk <= 0) return double.PositiveInfinity;
            double low = 0;
            double high = 3;
            if (SlogCost(config, fighter, sunk, high) <= recovery) return high;
            for (int k = 0; k < 20; k += 1)
            {
                double mid = (low + high) / 2;
                if (SlogCost(config, fighter, sunk, mid) <= recovery) low = mid;
                else high = mid;
            }
            return low;
        }

        /// <summary>
        /// stepOnWorks (:650): the share of a man's step along `wanted` ([vx, vz]) the slope lets him make, turned along a wall he would walk into.
        /// Returns the step to take (`wanted` itself when it is no step).
        /// </summary>
        public static double[] StepOnWorks(GridWorks works, Fighter fighter, double[] wanted, World world = null, double[] answer = null)
        {
            double vx = wanted[0];
            double vz = wanted[1];
            double speed = JsMath.Hypot(vx, vz);
            if (speed < 1e-6) return wanted;
            double x = fighter.Root[0];
            double z = fighter.Root[1];
            if (works.Relief)
            {
                const double span = FieldWorksSpec.Climb.Span;
                double ux = vx / speed;
                double uz = vz / speed;
                double grade = (ReliefAt(works, x + ux * span, z + uz * span) - ReliefAt(works, x - ux * span, z - uz * span)) / (2 * span);
                double share = 1 / (1 + (grade > 0 ? FieldWorksSpec.Climb.Up * grade : -FieldWorksSpec.Climb.Down * grade));
                vx *= share;
                vz *= share;
            }
            List<Wall> walls = WallsOf(works, world);
            bool atOne = false;
            for (int w = 0; w < walls.Count; w++)
            {
                Wall wall = walls[w];
                double distance = NearestOnWall(wall, x, z, out double atX, out double atZ, out double t);
                double off = distance - HalfThick(wall);
                if (off > FieldWorksSpec.Walls.Near) continue;
                atOne = true;
                // Into it (toward its line): that much of the step is turned along it, all of it at `touch`.
                double nx = (x - atX) / Js.Or(distance, 1);
                double nz = (z - atZ) / Js.Or(distance, 1);
                double into = -(vx * nx + vz * nz);
                if (into <= 0) continue;
                double share = Js.Min(1, Js.Max(0, (FieldWorksSpec.Walls.Near - off) / (FieldWorksSpec.Walls.Near - FieldWorksSpec.Walls.Touch)));
                vx += nx * into * share;
                vz += nz * into * share;
                // What he wanted into it goes along it instead, where he has a way to choose.
                double way = WayAlong(walls, wall, t, nx, nz, fighter, wanted, world);
                if (way == 0) continue;
                fighter.AlongWall = new AlongWall { Wall = wall, Way = way };
                // (Nor back the other way along it: what his step had that way is given up as he nears it.)
                double back = vx * wall.U[0] + vz * wall.U[1];
                if (back * way < 0)
                {
                    vx -= wall.U[0] * back * share;
                    vz -= wall.U[1] * back * share;
                }
                vx += wall.U[0] * way * into * share;
                vz += wall.U[1] * way * into * share;
            }
            if (!atOne && fighter.AlongWall != null) fighter.AlongWall = null;
            if (answer != null) { answer[0] = vx; answer[1] = vz; return answer; }
            return new[] { vx, vz };
        }

        /// <summary>
        /// (Unity's own.) Which way he turns along a wall he walks into: 1 the way it is drawn, -1 the other, 0 neither (what of his step goes along it takes him on). Where what he goes for lies
        /// beyond it: to the nearer end of the wall, the way he chose kept while he is at it. Else he only slides along it, unless he goes nearly straight at it: then the way what he goes for lies.
        /// (The source turns him to the nearer end of the straight stretch: where two stretches met at a bend the one sent him on and the other back, and he stood in the bend for good; and at a
        /// wood's edge beside his way he was turned back from it.)
        /// </summary>
        private static double WayAlong(List<Wall> walls, Wall wall, double t, double nx, double nz, Fighter fighter, double[] wanted, World world)
        {
            double? kept = fighter.AlongWall != null && SameRun(fighter.AlongWall.Wall, wall) ? fighter.AlongWall.Way : (double?)null;
            double length = wall.Run?.Length ?? wall.Length, from = wall.Run != null ? wall.RunFrom + t : t;
            bool closed = wall.Run?.Closed == true;
            double nearer = from < length / 2 ? -1 : 1;
            double wx = wanted[0], wz = wanted[1], speed = JsMath.Hypot(wx, wz);
            double gx = 0, gz = 0;
            bool goes = false;
            if (fighter.Player != true)
            {
                Fighter foe = fighter.GoTo == null && fighter.Focus != null && world != null ? JsObj.At(world.Fighters, fighter.Focus.Value) : null;
                if (fighter.GoTo != null || foe != null)
                {
                    gx = (fighter.GoTo != null ? fighter.GoTo[0] : foe.X[P.Pelvis * 3]) - fighter.Root[0];
                    gz = (fighter.GoTo != null ? fighter.GoTo[2] : foe.X[P.Pelvis * 3 + 2]) - fighter.Root[1];
                    // (Backing off his man he goes the way his feet take him.)
                    goes = gx * wx + gz * wz > 0;
                }
            }
            if (goes && !closed && Between(walls, wall, fighter.Root, new[] { fighter.Root[0] + gx, fighter.Root[1] + gz })) return kept ?? nearer;
            // (What of his step goes past the point of the wall before him: along its face, or round its end.)
            if (Math.Abs(wx * nz - wz * nx) > Slides * speed) return 0;
            // At its very end and straight at it: outward, till he is past it.
            if (!closed && (from <= 0 || from >= length)) return nearer;
            double along = wx * wall.U[0] + wz * wall.U[1];
            if (goes)
            {
                along = gx * wall.U[0] + gz * wall.U[1];
                speed = JsMath.Hypot(gx, gz);
            }
            return Math.Abs(along) > Straight * speed ? Js.Sign(along) : kept ?? nearer;
        }

        /// <summary>The share of his step along a wall from which it takes him on by itself; and the share under which he goes straight at it, with no way of his own along it.</summary>
        private const double Slides = 0.3, Straight = 0.05;

        /// <summary>Whether a wall, any stretch of its run, stands across the straight way between two points.</summary>
        private static bool Between(List<Wall> walls, Wall wall, double[] from, double[] to)
        {
            for (int w = 0; w < walls.Count; w++) if (SameRun(walls[w], wall) && WallCrosses(from, to, walls[w].A, walls[w].B)) return true;
            return false;
        }

        private static bool SameRun(Wall one, Wall other) => ReferenceEquals(one, other) || (one?.Run != null && ReferenceEquals(one.Run, other.Run));

        /// <summary>walkingDistance (:699): how far a man at `from` ([x, z]) has to go on his feet to reach `to`: over the relief, round a wall.</summary>
        public static double WalkingDistance(World world, double[] from, double[] to)
        {
            GridWorks works = WorksOf(world.Memo, world.Arena);
            double straight = JsMath.Hypot(to[0] - from[0], to[1] - from[1]);
            if (works == null) return straight;
            // Over a ditch and its bank, each stretch as long as its slope makes it to walk (FIELDWORKS.climb, as stepOnWorks slows him).
            double longest = works.Relief ? ClimbedDistance(works, from, to) : straight;
            List<Wall> walls = WallsOf(works, world);
            for (int w = 0; w < walls.Count; w++)
            {
                Wall wall = walls[w];
                if (!WallCrosses(from, to, wall.A, wall.B)) continue;
                longest = Js.Max(longest, Js.Min(RoundBy(from, to, wall.A), RoundBy(from, to, wall.B)));
            }
            return longest;
        }

        /// <summary>walkingDistance's `round(end)`: from `from` to `end`, and on to `to`.</summary>
        private static double RoundBy(double[] from, double[] to, double[] end) => JsMath.Hypot(end[0] - from[0], end[1] - from[1]) + JsMath.Hypot(to[0] - end[0], to[1] - end[1]);

        /// <summary>
        /// climbedDistance (:718): the way from `from` to `to` straight over the relief: its length, each ditch's stretch and each ground field's
        /// lengthened as its slope slows a man (FIELDWORKS.climb).
        /// </summary>
        public static double ClimbedDistance(GridWorks works, double[] from, double[] to)
        {
            double length = JsMath.Hypot(to[0] - from[0], to[1] - from[1]);
            double total = length;
            for (int d = 0; d < works.Ditches.Count; d++)
            {
                GridWorksDitch ditch = works.Ditches[d];
                // The shares of the way where it enters and leaves the box round the ditch (its relief is all inside it).
                if (!ClipToBox(from, to, ditch.Box.X, ditch.Box.Z, out double t0, out double t1)) continue;
                double stretch = length * Math.Abs(t1 - t0);
                double steps = Js.Max(1, Math.Ceiling(stretch / FieldWorksSpec.Climb.Span));
                double start = Js.Min(t0, t1);
                double before = ReliefAt(works, from[0] + (to[0] - from[0]) * start, from[1] + (to[1] - from[1]) * start);
                for (int k = 1; k <= steps; k += 1)
                {
                    double t = start + (Math.Abs(t1 - t0) * k) / steps;
                    double here = ReliefAt(works, from[0] + (to[0] - from[0]) * t, from[1] + (to[1] - from[1]) * t);
                    double grade = (here - before) / (stretch / steps);
                    total += (stretch / steps) * (grade > 0 ? FieldWorksSpec.Climb.Up * grade : -FieldWorksSpec.Climb.Down * grade);
                    before = here;
                }
            }
            // The lie of the land (`ground`), read at its own cells (its triangles are flat inside one; finer reads add nothing).
            for (int g = 0; g < works.Ground.Count; g++)
            {
                GridWorksGround field = works.Ground[g];
                if (!ClipToBox(from, to, field.Box.X, field.Box.Z, out double c0, out double c1)) continue;
                double t0 = Js.Min(c0, c1);
                double t1 = Js.Max(c0, c1);
                double stretch = length * (t1 - t0);
                double cell = Js.Min(field.Size[0] / field.Cells[0], field.Size[1] / field.Cells[1]);
                double steps = Js.Max(1, Math.Ceiling(stretch / cell));
                double before = GroundHeightAlong(field, from, to, t0);
                // (Each read as GroundHeightAlong makes it, with what does not change from one to the next taken out of the loop: the box's and size's numbers, the
                // way's offsets, and the length of a step, `stretch / steps`, which is the same number each time it is divided out.)
                double[] heights = field.Heights;
                double cellsU = field.Cells[0], cellsV = field.Cells[1];
                double boxU = field.Box.X[0], boxV = field.Box.Z[0], sizeU = field.Size[0], sizeV = field.Size[1];
                double fromU = from[0], fromV = from[1], wayU = to[0] - from[0], wayV = to[1] - from[1];
                double stepLength = stretch / steps;
                for (int k = 1; k <= steps; k += 1)
                {
                    double t = t0 + ((t1 - t0) * k) / steps;
                    double here = Terrain.FieldHeight(heights, cellsU, cellsV, (fromU + wayU * t - boxU) / sizeU, (fromV + wayV * t - boxV) / sizeV);
                    double grade = (here - before) / stepLength;
                    total += stepLength * (grade > 0 ? FieldWorksSpec.Climb.Up * grade : -FieldWorksSpec.Climb.Down * grade);
                    before = here;
                }
            }
            return total;
        }

        /// <summary>climbedDistance's `heightAt(t)` over a ground field.</summary>
        private static double GroundHeightAlong(GridWorksGround field, double[] from, double[] to, double t) =>
            Terrain.FieldHeight(field.Heights, field.Cells[0], field.Cells[1], (from[0] + (to[0] - from[0]) * t - field.Box.X[0]) / field.Size[0], (from[1] + (to[1] - from[1]) * t - field.Box.Z[0]) / field.Size[1]);

        /// <summary>clipToBox (:759): the shares [t0, t1] of the way from `from` to `to` inside the box (Liang–Barsky); false for the source's null.</summary>
        private static bool ClipToBox(double[] from, double[] to, double[] boxX, double[] boxZ, out double t0, out double t1)
        {
            t0 = 0;
            t1 = 1;
            for (int axis = 0; axis < 2; axis++)
            {
                double low = axis == 0 ? boxX[0] : boxZ[0];
                double high = axis == 0 ? boxX[1] : boxZ[1];
                double d = to[axis] - from[axis];
                if (Math.Abs(d) < 1e-12)
                {
                    if (from[axis] < low || from[axis] > high) return false;
                    continue;
                }
                double a = (low - from[axis]) / d;
                double b = (high - from[axis]) / d;
                t0 = Js.Max(t0, Js.Min(a, b));
                t1 = Js.Min(t1, Js.Max(a, b));
                if (t0 >= t1) return false;
            }
            return true;
        }

        /// <summary>wallCrosses (:778): whether the segments p-q and a-b cross (on the floor).</summary>
        internal static bool WallCrosses(double[] p, double[] q, double[] a, double[] b) =>
            Side(p, q, a) * Side(p, q, b) < 0 && Side(a, b, p) * Side(a, b, q) < 0;

        private static double Side(double[] u, double[] v, double[] w) => (v[0] - u[0]) * (w[1] - u[1]) - (v[1] - u[1]) * (w[0] - u[0]);

        /// <summary>keepRootOff (:784): a man's root (where his stance stands) kept off the walls.</summary>
        public static void KeepRootOff(GridWorks works, Fighter fighter, World world = null)
        {
            List<Wall> walls = WallsOf(works, world);
            if (walls.Count == 0) return;
            for (int w = 0; w < walls.Count; w++)
            {
                Wall wall = walls[w];
                double distance = NearestOnWall(wall, fighter.Root[0], fighter.Root[1], out double atX, out double atZ, out _);
                double root = FieldWorksSpec.Walls.Root + HalfThick(wall);
                if (distance >= root) continue;
                double scale = distance > 1e-6 ? root / distance : 0;
                double sideX = distance > 1e-6 ? fighter.Root[0] - atX : -wall.U[1] * root;
                double sideZ = distance > 1e-6 ? fighter.Root[1] - atZ : wall.U[0] * root;
                fighter.Root = new[] { atX + sideX * Js.Or(scale, 1), atZ + sideZ * Js.Or(scale, 1) };
            }
        }

        /// <summary>
        /// How far (m) a wall stands out from its line on either side: half its thickness for low earth (kind "earth": as thick as what stops the shot, its cover; its ends rounded as far out),
        /// nothing for a palisade, a wood's edge or a curtain, which are met at their line, as ever.
        /// </summary>
        public static double HalfThick(Wall wall) => wall.Kind == "earth" && wall.Cover != null ? wall.Cover.Thick / 2 : 0;

        /// <summary>
        /// Whether low earth stands between two points, a blade's hand and what it would strike: the straight way crosses a wall of it under its top. (Its line is where it is crossed, as a
        /// missile crosses it: cover.js screenOnPath.)
        /// </summary>
        public static bool EarthBetween(World world, double[] from, double[] to)
        {
            GridWorks works = WorksOf(world.Memo, world.Arena);
            if (works == null) return false;
            for (int w = 0; w < works.Walls.Count; w++)
            {
                Wall wall = works.Walls[w];
                if (!(HalfThick(wall) > 0) || !WallCrosses(new[] { from[0], from[2] }, new[] { to[0], to[2] }, wall.A, wall.B)) continue;
                double before = Math.Abs((from[0] - wall.A[0]) * wall.U[1] - (from[2] - wall.A[1]) * wall.U[0]), after = Math.Abs((to[0] - wall.A[0]) * wall.U[1] - (to[2] - wall.A[1]) * wall.U[0]);
                if (from[1] + (to[1] - from[1]) * before / Js.Or(before + after, 1) < wall.Height) return true;
            }
            return false;
        }

        /// <summary>nearestOnWall (:798): the nearest point of a wall to (x, z) (`at`), how far along it (`t`); returns how far.</summary>
        private static double NearestOnWall(Wall wall, double x, double z, out double atX, out double atZ, out double t)
        {
            t = Js.Max(0, Js.Min(wall.Length, (x - wall.A[0]) * wall.U[0] + (z - wall.A[1]) * wall.U[1]));
            atX = wall.A[0] + wall.U[0] * t;
            atZ = wall.A[1] + wall.U[1] * t;
            return JsMath.Hypot(x - atX, z - atZ);
        }

        /// <summary>nearestOnStake (:805): the nearest point of a stake's shaft (foot to tip) to a point (`at`); returns how far.</summary>
        private static double NearestOnStake(GridWorksStake stake, double px, double py, double pz, out double atX, out double atY, out double atZ)
        {
            double ax = stake.Foot[0];
            double az = stake.Foot[1];
            double dx = stake.Tip[0] - ax;
            double dy = stake.Tip[1];
            double dz = stake.Tip[2] - az;
            double t = Js.Max(0, Js.Min(1, ((px - ax) * dx + py * dy + (pz - az) * dz) / (dx * dx + dy * dy + dz * dz)));
            atX = ax + dx * t;
            atY = dy * t;
            atZ = az + dz * t;
            return JsMath.Hypot(px - atX, py - atY, pz - atZ);
        }

        /// <summary>collideWorks (:820): each substep, a man's parts against the stakes and the walls: put back out, the motion into them gone.</summary>
        public static void CollideWorks(World world, Fighter fighter)
        {
            GridWorks works = WorksOf(world.Memo, world.Arena);
            if (works?.Near == null || fighter.Mount != null) return;
            const int pelvis = P.Pelvis * 3;
            double hx = fighter.X[pelvis];
            double hz = fighter.X[pelvis + 2];
            if (hx < works.Near.X[0] || hx > works.Near.X[1] || hz < works.Near.Z[0] || hz > works.Near.Z[1]) return;
            List<Wall> walls = WallsOf(works, world);
            for (int index = 0; index < P.Count; index += 1)
            {
                int b = index * 3;
                double radius = fighter.Radius[index];
                for (int w = 0; w < walls.Count; w++)
                {
                    Wall wall = walls[w];
                    if (fighter.X[b + 1] - radius > wall.Height) continue;
                    double distance = NearestOnWall(wall, fighter.X[b], fighter.X[b + 2], out double atX, out double atZ, out _);
                    double half = HalfThick(wall), keep = radius + FieldWorksSpec.Walls.Thick + half;
                    if (distance >= keep) continue;
                    // (Low earth has a top: a part that was over it comes down on it, a man thrown across it lies on it.)
                    if (half > 0 && fighter.Prev[b + 1] - radius >= wall.Height - FieldWorksSpec.Climb.Span / 2)
                    {
                        if (distance > half) continue;
                        double falling = fighter.X[b + 1] - fighter.Prev[b + 1];
                        fighter.X[b + 1] = wall.Height + radius;
                        fighter.Prev[b + 1] = fighter.X[b + 1] - Js.Max(0, falling);
                        continue;
                    }
                    // Which side he is on: where the part was before this substep.
                    NearestOnWall(wall, fighter.Prev[b], fighter.Prev[b + 2], out double beforeX, out double beforeZ, out _);
                    double nx = fighter.Prev[b] - beforeX;
                    double nz = fighter.Prev[b + 2] - beforeZ;
                    double size = Js.Or(JsMath.Hypot(nx, nz), 1);
                    nx /= size;
                    nz /= size;
                    PushWorksPart(fighter, b, atX + nx * keep, atZ + nz * keep, nx, nz);
                }
                for (int s = 0; s < works.Stakes.Count; s++)
                {
                    GridWorksStake stake = works.Stakes[s];
                    if (Math.Abs(fighter.X[b] - stake.Foot[0]) > 1.6 || Math.Abs(fighter.X[b + 2] - stake.Foot[1]) > 1.6) continue;
                    if (!StakeStanding(world, stake)) continue;
                    double distance = NearestOnStake(stake, fighter.X[b], fighter.X[b + 1], fighter.X[b + 2], out double atX, out _, out double atZ);
                    double keep = radius + FieldWorksSpec.Stakes.Radius;
                    if (distance >= keep) continue;
                    double nx = fighter.X[b] - atX;
                    double nz = fighter.X[b + 2] - atZ;
                    double flat = JsMath.Hypot(nx, nz);
                    if (flat < 1e-6) continue;
                    PushWorksPart(fighter, b, atX + (nx / flat) * keep, atZ + (nz / flat) * keep, nx / flat, nz / flat);
                }
            }
        }

        /// <summary>pushWorksPart (:863): a part put at (x, z), its motion along -n (into what it met) taken away.</summary>
        private static void PushWorksPart(Fighter fighter, int b, double x, double z, double nx, double nz)
        {
            double vx = fighter.X[b] - fighter.Prev[b];
            double vz = fighter.X[b + 2] - fighter.Prev[b + 2];
            double into = vx * nx + vz * nz;
            if (into < 0)
            {
                vx -= into * nx;
                vz -= into * nz;
            }
            fighter.X[b] = x;
            fighter.X[b + 2] = z;
            fighter.Prev[b] = x - vx;
            fighter.Prev[b + 2] = z - vz;
        }

        // ---- Smothering ----------------------------------------------------------------------

        /// <summary>`fighter.breathless` (:893).</summary>
        private static double? BreathlessOf(Fighter fighter) => fighter.Breathless;

        /// <summary>A write of `fighter.breathless` (:893, :898, :901: the key joins Object.keys at its first).</summary>
        private static void SetBreathless(Fighter fighter, double value)
        {
            fighter.Breathless = value;
        }

        /// <summary>smotherStep (:884): a man down who cannot breathe: his breathless seconds mount; past `seconds` he is out.</summary>
        private static void SmotherStep(World world, GridWorks works, double dt)
        {
            WorksState state = WorksStateOf(world);
            state.Smother += dt;
            if (state.Smother < FieldWorksSpec.Smother.Every) return;
            double span = state.Smother;
            state.Smother = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.State == FighterStates.Up || fighter.State == FighterStates.Out || fighter.Mount != null || fighter.Dormant == true)
                {
                    double? was = BreathlessOf(fighter);
                    if (was != null && was != 0 && !double.IsNaN(was.Value)) SetBreathless(fighter, Js.Max(0, was.Value - span * FieldWorksSpec.Smother.Recover));
                    continue;
                }
                string why = Smothering(world, works, fighter);
                if (why == null)
                {
                    double? was = BreathlessOf(fighter);
                    if (was != null && was != 0 && !double.IsNaN(was.Value)) SetBreathless(fighter, Js.Max(0, was.Value - span * FieldWorksSpec.Smother.Recover));
                    continue;
                }
                double breathless = (BreathlessOf(fighter) ?? 0) + span;
                SetBreathless(fighter, breathless);
                if (breathless >= FieldWorksSpec.Smother.Seconds)
                {
                    const int pelvis = P.Pelvis * 3;
                    var ev = new SimEvent
                    {
                        Time = world.Time,
                        Kind = "smothered",
                        Fighter = fighter.Id,
                        Attacker = fighter.LastHitBy ?? fighter.LastWoundedBy ?? fighter.Id,
                        Point = new[] { fighter.X[pelvis], fighter.X[pelvis + 1], fighter.X[pelvis + 2] },
                        Effects = new List<string> { why },
                    };
                    world.Events.Add(ev);
                    // Out of the fight where he lies: no one comes round under the heap or face down in the mud.
                    Wounding.KnockOut(world, fighter, ev, why, "killed");
                }
            }
        }

        /// <summary>physics.js:11885 knockOut (C7.4b's).</summary>

        /// <summary>smothering (:912): why a man down cannot breathe ('face down in the mud', 'crushed under the press'), or null.</summary>
        public static string Smothering(World world, GridWorks works, Fighter fighter)
        {
            double[] x = fighter.X;
            const int head = P.Head * 3;
            SoftSpot soft = works != null && works.Soft.Count > 0 ? SoftAt(works, x[head], x[head + 2]) : default;
            if (soft.Area != null && x[head + 1] - ReliefAt(works, x[head], x[head + 2]) < FieldWorksSpec.Smother.Mouth)
            {
                // His chest's way: across the shoulders × up the spine; face down if it points at the ground.
                double s0 = x[P.Neck * 3] - x[P.Pelvis * 3];
                double s1 = x[P.Neck * 3 + 1] - x[P.Pelvis * 3 + 1];
                double s2 = x[P.Neck * 3 + 2] - x[P.Pelvis * 3 + 2];
                double a0 = x[P.LShoulder * 3] - x[P.RShoulder * 3];
                double a1 = x[P.LShoulder * 3 + 1] - x[P.RShoulder * 3 + 1];
                double a2 = x[P.LShoulder * 3 + 2] - x[P.RShoulder * 3 + 2];
                // (Left × spine is his back's way in this body's frame: forward is its negative.)
                double b0 = a1 * s2 - a2 * s1;
                double b1 = a2 * s0 - a0 * s2;
                double b2 = a0 * s1 - a1 * s0;
                double size = Js.Or(JsMath.Hypot(b0, b1, b2), 1);
                if (b1 / size > FieldWorksSpec.Smother.Prone) return "face down in the mud";
            }
            double mid0 = (x[P.Pelvis * 3] + x[P.Neck * 3]) / 2;
            double mid1 = (x[P.Pelvis * 3 + 1] + x[P.Neck * 3 + 1]) / 2;
            double mid2 = (x[P.Pelvis * 3 + 2] + x[P.Neck * 3 + 2]) / 2;
            double kg = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (ReferenceEquals(other, fighter) || other.Mount != null || other.Dormant == true) continue;
                if (Math.Abs(other.X[P.Pelvis * 3] - mid0) > 1.2 || Math.Abs(other.X[P.Pelvis * 3 + 2] - mid2) > 1.2) continue;
                for (int index = 0; index < P.Count; index += 1)
                {
                    int b = index * 3;
                    if (other.X[b + 1] <= mid1) continue;
                    if (JsMath.Hypot(other.X[b] - mid0, other.X[b + 2] - mid2) > FieldWorksSpec.Smother.On) continue;
                    // A standing man's weight is on his feet: only a part low over the trunk (within a forearm of it) bears on it.
                    if (other.X[b + 1] - mid1 > 0.35) continue;
                    kg += other.Body.Masses[index];
                }
            }
            return kg > FieldWorksSpec.Smother.Pile ? "crushed under the press" : null;
        }

        // ---- Horses on the works -----------------------------------------------------------------

        /// <summary>worksHorseKg (:946): a horse's laden weight on its hooves (kg): the horse and its armour, and its rider with all he carries.</summary>
        private static double WorksHorseKg(World world, Horse horse)
        {
            Fighter rider = horse.Rider == null ? null : world.Fighters[(int)horse.Rider.Value];
            return horse.Mass + (rider != null && ReferenceEquals(rider.Mount, horse) ? LadenKg(rider) : 0);
        }

        /// <summary>
        /// How deep a horse stands in soft ground (m), and the share of its laden gallop left to it there: for its breath (`Pace`) and for its legs (`Legs`). No draw anywhere.
        /// Breath. At every footfall a hoof presses the ground down before it bears (the soil's own pressure over the depth, Bekker) and is drawn out again; the more it sticks, the more the
        /// drawing out costs, up to as much as the pressing in (clay holds a plate pulled from it about as well as it bears one pushed into it). A beast's muscles make 31% of what they burn
        /// into work, on every ground (Dijkman and Lawrence 1997, cattle and buffaloes), and it moves a kilogram a metre on firm ground for ~1.5 J (the same; ~1.5 J of a 500 kg animal by Taylor's
        /// rule). At a gallop on firm ground it spends all it has; in mud what the holes take is not there for the way. (Check: 0.3 m of mud took their cattle from 1.49 to 3.34 J, waterlogged
        /// plough up to 8.58; a 700 kg horse here at Agincourt's 0.5 m comes to about 5.)
        /// Legs. A hoof has the time its leg swings to be drawn out and set down again: 0.32 s at a gallop on firm ground (GAITS), and more by the depth over how fast it can be drawn; the ground
        /// covered in a stride is what it was, so the pace falls as the stride lengthens.
        /// </summary>
        public static HorseMired HorseMire(World world, Horse horse)
        {
            GridWorks works = WorksOf(world.Memo, world.Arena);
            SoftSpot soft = works != null && works.Soft.Count > 0 ? SoftAt(works, horse.At[0], horse.At[1]) : default;
            if (soft.Area == null) return new HorseMired(0, 1);
            double kg = WorksHorseKg(world, horse);
            // (A small horse has small hooves.)
            double hoof = FieldWorksSpec.Mud.HoofArea * JsMath.Pow(horse.Withers / Going.Great, 2);
            double sunk = Sinkage(world.Tables.Config, soft.Area, kg / FieldWorksSpec.Mud.Hoofs, hoof) * soft.Share;
            // (A robot's motors have no breath: it is held as before.)
            if (horse.Spec is RobotDog || !(horse.Paces.Gallop > 0))
                return new HorseMired(sunk, WadeDrag(soft.Area, sunk + StandingWater(soft), horse.Withers * FieldWorksSpec.Mud.HorseHeight).Foot);
            double stick = Sticks(soft.Area);
            double lost = 4 * HoofWork(soft.Area, sunk, hoof) * (1 + stick) / (Going.Efficiency * Going.Carry * kg);
            double gallop = horse.Paces.Gallop;
            double breath = Js.Max(Going.Crawl, (gallop - lost * Going.StrideAt) / (1 + lost * Going.StridePer)) / gallop;
            // (Water standing over the mud is waded: no stickier than water.)
            double water = StandingWater(soft);
            if (water > 0) breath *= WadeDrag(soft.Area, water, horse.Withers * FieldWorksSpec.Mud.HorseHeight, 1).Foot;
            return new HorseMired(sunk, Js.Min(1, breath), Going.Swing / (Going.Swing + sunk * (1 + stick) / Going.Draws));
        }

        /// <summary>How much of what it took to press a hoof in it takes to draw it out: none of water's (viscosity 1), all of a stiff clay's (2 and over).</summary>
        private static double Sticks(GridWorksSoft area) => Js.Max(0, Js.Min(1, WaterViscosity(area) - 1));

        /// <summary>What the ground bears (Pa) at a depth: Bekker's rule turned round (<see cref="Sinkage"/>).</summary>
        private static double Bears(GridWorksSoft area, double deep) => FieldWorksSpec.Mud.Pressure * JsMath.Pow(deep / area.Depth, 1 / FieldWorksSpec.Mud.Exponent);

        /// <summary>The work (J) of pressing one hoof `deep` m in.</summary>
        private static double HoofWork(GridWorksSoft area, double deep, double hoof) => deep > 0 ? hoof * Bears(area, deep) * deep / (1 + 1 / FieldWorksSpec.Mud.Exponent) : 0;

        /// <summary>
        /// How far (m) the forehand drops as this hoof comes down late: 0 where it is in time. The hole it meets is the ground's own at that place (furrow, ridge and old hoofprint: `Rough` of the
        /// depth either way, fixed by the place, never drawn), a tired leg draws slower (as its pace falls, WORLD.mount.stamina), and until the hoof is down there is nothing under that shoulder: it
        /// falls freely.
        /// </summary>
        public static double HoofDrop(World world, Horse horse, double x, double z)
        {
            GridWorks works = WorksOf(world.Memo, world.Arena);
            SoftSpot soft = works != null && works.Soft.Count > 0 ? SoftAt(works, x, z) : default;
            double pace = Math.Abs(horse.Speed);
            if (soft.Area == null || !(horse.Sunk > 0) || !(pace > horse.Paces.Walk)) return 0;
            double hole = horse.Sunk.Value * (1 + Going.Rough * Uneven(x, z));
            double needs = Going.Swing + hole * (1 + Sticks(soft.Area)) / (Going.Draws * (1 - world.Tables.Config.World.Mount.Stamina.Slows * horse.Tire));
            double late = needs - Going.Swing * horse.Paces.Gallop / pace;
            return late > 0 ? 0.5 * world.Tables.Config.World.Gravity * late * late : 0;
        }

        /// <summary>The ground's own unevenness at a place, -1 to 1: the same whenever it is trodden (a hash of the hoof-sized cell).</summary>
        private static double Uneven(double x, double z)
        {
            unchecked
            {
                uint h = (uint)(int)Math.Floor(x / Going.Cell) * 374761393u + (uint)(int)Math.Floor(z / Going.Cell) * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / 4294967295.0 * 2 - 1;
            }
        }

        /// <summary>A horse's going in soft ground.</summary>
        internal static class Going
        {
            /// <summary>What a beast burns that becomes work, and J a kg a metre on firm ground (Dijkman and Lawrence 1997).</summary>
            public const double Efficiency = 0.31, Carry = 1.5;

            /// <summary>Strides a second at a pace of v m/s: 0.9 + 0.125 v (GAITS' own, 0.95 at a walk to 2.2 at a gallop, as a line).</summary>
            public const double StrideAt = 0.9, StridePer = 0.125;

            /// <summary>The time a leg swings at a gallop (s): (1 - 0.3) / 2.2 of GAITS.</summary>
            public const double Swing = 0.32;

            /// <summary>How fast a fresh leg lifts its hoof (m/s): the speed a galloping hoof has at its swing's end (Mounted.HoofSpeed, 3.4), halved in clay that holds it as hard as it bore. An ESTIMATE.</summary>
            public const double Draws = 3.4;

            /// <summary>How uneven the holes are (share of the depth), and over how much ground (m). ESTIMATES: wet plough's furrows of 10-15 cm on 0.5 m, poached by hooves.</summary>
            public const double Rough = 0.3, Cell = 0.35;

            /// <summary>The horse whose hoof is FIELDWORKS.mud.hoofArea (m at the withers).</summary>
            public const double Great = 1.55;

            /// <summary>However deep, it still wades (m/s): an estimate.</summary>
            public const double Crawl = 0.6;

            /// <summary>What a horse's other legs can catch of a drop of its forehand (share of its height at the withers): the elbow stands some 0.55 up, the knee 0.3; past this it goes down on its knees. An ESTIMATE.</summary>
            public const double Catches = 0.15;
        }

        // A horse's keys mounted.js sets on robots (physics/mounted.js mountJump; E4a typed them).
        /// <summary>`horse.air` (truthy: an object).</summary>
        private static bool HorseAir(Horse horse) => horse.Air != null;
        /// <summary>`horse.air?.phase === 'flight'`.</summary>
        private static bool HorseFlying(Horse horse) => horse.Air?.Phase == "flight";
        /// <summary>`horse.clearance`.</summary>
        private static double? HorseClearance(Horse horse) => horse.Clearance;
        /// <summary>`horse.lift`.</summary>
        private static double? HorseLift(Horse horse) => horse.Lift;

        /// <summary>`horse.hurdle` (fieldworks.js:998 `{ distance, height }`: the census' HorseHurdle since CENSUS-3's dog:hurdle), or null.</summary>
        public static HorseHurdle HurdleOf(Horse horse) => horse.Hurdle;

        /// <summary>horseBalks' `hurdle(distance, height)`: the nearest jumpable thing ahead.</summary>
        private static void OfferHurdle(Horse horse, double distance, double height)
        {
            HorseHurdle hurdle = HurdleOf(horse);
            if (hurdle == null || distance < hurdle.Distance)
            {
                horse.Hurdle = new HorseHurdle { Distance = distance, Height = height };
            }
        }

        /// <summary>horseBalks (:984): how fast a horse is willing to go on toward what stands before it (m/s; Infinity when nothing does).</summary>
        public static double HorseBalks(World world, Horse horse)
        {
            GridWorks works = WorksOf(world.Memo, world.Arena);
            horse.Hurdle = null;
            horse.JsSet("hurdle");
            if (works == null || horse.State != FighterStates.Up) return double.PositiveInfinity;
            // (In the air, it is over whatever it jumped.)
            if (HorseAir(horse)) return double.PositiveInfinity;
            // (No further than it takes to stop from its pace, and a little: beyond that nothing it sees slows it yet.)
            double pulls = horse.Accel * FieldWorksSpec.Horses.Brake * GripAt(works, horse);
            double look = Js.Min(Mounted.HorseSees(world, horse), horse.Speed * horse.Speed / (2 * pulls) + FieldWorksSpec.Horses.Short + 2);
            double f0 = JsMath.Cos(horse.Yaw);
            double f1 = -JsMath.Sin(horse.Yaw);
            double front = FieldWorksSpec.Horses.Front * horse.Withers;
            // What a robot can jump (`clearance`) it does not pull up for: the nearest such is its `hurdle`, for it to jump.
            double clearance = HorseClearance(horse) ?? 0;
            double nearest = double.PositiveInfinity;
            for (int s = 0; s < works.Stakes.Count; s++)
            {
                GridWorksStake stake = works.Stakes[s];
                if (StakeStanding(world, stake)) nearest = BalkAhead(horse, f0, f1, front, clearance, look, nearest, stake.Tip[0], stake.Tip[2], stake.Tip[1]);
            }
            // A wall or a ditch's lip: felt along its line ahead, a step at a time.
            for (double along = 0; along <= look; along += 0.5)
            {
                double x = horse.At[0] + f0 * (front + along);
                double z = horse.At[1] + f1 * (front + along);
                Wall wall = null;
                for (int w = 0; w < works.Walls.Count && wall == null; w++) if (NearestOnWall(works.Walls[w], x, z, out _, out _, out _) < 0.3 + HalfThick(works.Walls[w])) wall = works.Walls[w];
                if (wall != null && wall.Height < clearance)
                {
                    OfferHurdle(horse, along, wall.Height);
                    continue;
                }
                if (wall != null || (works.Relief && Math.Abs(ReliefAt(works, x, z) - ReliefAt(works, horse.At[0], horse.At[1])) > FieldWorksSpec.Horses.Step))
                {
                    nearest = Js.Min(nearest, along);
                    break;
                }
            }
            if (nearest == double.PositiveInfinity) return double.PositiveInfinity;
            double room = Js.Max(0, nearest - FieldWorksSpec.Horses.Short);
            return JsMath.Sqrt(2 * pulls * room);
        }

        /// <summary>What of its footing a horse keeps where it stands (a soft place's own `footing`): it pulls up by it.</summary>
        internal static double GripAt(GridWorks works, Horse horse)
        {
            SoftSpot soft = SoftAt(works, horse.At[0], horse.At[1]);
            return soft.Area == null ? 1 : 1 + (soft.Area.Footing - 1) * soft.Share;
        }

        /// <summary>horseBalks' `ahead(x, z, height)`: a thing within its lane ahead, a hurdle if it can jump it; returns `nearest` as it now is.</summary>
        private static double BalkAhead(Horse horse, double f0, double f1, double front, double clearance, double look, double nearest, double x, double z, double height)
        {
            double dx = x - horse.At[0];
            double dz = z - horse.At[1];
            double along = dx * f0 + dz * f1 - front;
            if (along < -0.2 || along > look) return nearest;
            if (Math.Abs(dx * f1 - dz * f0) > FieldWorksSpec.Horses.Lane + 0.3 * horse.Withers) return nearest;
            if (height < clearance) OfferHurdle(horse, Js.Max(0, along), height);
            else nearest = Js.Min(nearest, Js.Max(0, along));
            return nearest;
        }

        /// <summary>
        /// horseOnWorks (:1033): each substep, a horse against the works after it moved (`before`: where it stood): stopped by a wall or a
        /// ditch's lip, run onto stakes. `hurt` is mounted.js's jolt and harmHorse.
        /// </summary>
        public static void HorseOnWorks(World world, Horse horse, double[] before, IWorksHurt hurt)
        {
            GridWorks works = WorksOf(world.Memo, world.Arena);
            if (works == null || horse.State == FighterStates.Down) return;
            double f0 = JsMath.Cos(horse.Yaw);
            double f1 = -JsMath.Sin(horse.Yaw);
            double[] front = { horse.At[0] + f0 * FieldWorksSpec.Horses.Front * horse.Withers, horse.At[1] + f1 * FieldWorksSpec.Horses.Front * horse.Withers };
            double[] velocity = horse.Velocity ?? new[] { f0 * horse.Speed, 0, f1 * horse.Speed };
            // (A robot in the air goes over a ditch's lip, and a wall lower than its feet: physics/mounted.js mountJump.)
            bool flying = HorseFlying(horse);
            double feet = flying ? HorseLift(horse) ?? 0 : 0;
            // A ditch's lip or a bank's face before its chest: it does not go on.
            if (works.Relief && !flying)
            {
                double here = ReliefAt(works, horse.At[0], horse.At[1]);
                double ahead = ReliefAt(works, front[0], front[1]);
                if (Math.Abs(ahead - here) > FieldWorksSpec.Horses.Step)
                {
                    double along = velocity[0] * f0 + velocity[2] * f1;
                    if (along > 0) StopHorseAtWorks(world, horse, before, -f0, -f1, along, hurt, ahead < here ? "goes down into the ditch" : "falls at the bank");
                }
            }
            for (int w = 0; w < works.Walls.Count; w++)
            {
                Wall wall = works.Walls[w];
                if (wall.Height < feet) continue;
                double distance = NearestOnWall(wall, front[0], front[1], out double atX, out double atZ, out _);
                double reach = 0.25 * horse.Withers + HalfThick(wall);
                if (distance >= reach) continue;
                double nx = horse.At[0] - atX;
                double nz = horse.At[1] - atZ;
                double size = Js.Or(JsMath.Hypot(nx, nz), 1);
                nx /= size;
                nz /= size;
                double into = -(velocity[0] * nx + velocity[2] * nz);
                if (into > 0) StopHorseAtWorks(world, horse, before, nx, nz, into, hurt, wall.Kind == "wood" ? "brought down in the trees" : "brought down against the palisade");
            }
            HorseBodyOffWalls(world, horse, works, f0, f1, feet, hurt);
            if (works.Stakes.Count > 0) HorseOnStakes(world, horse, works, velocity, hurt);
        }

        /// <summary>
        /// A horse stands on one ground, however it is moved: its own legs backing or turning, a neighbour's shove, a crash's parting. Its places on the ground (its middle, its legs' roots, and
        /// its chest's as HorseOnWorks has it) lie within Horses.Step of one another in height. Where a move would break that, the foot furthest from the rest stays where it was and the horse
        /// turns about it; where that does not clear it, the horse stays where it stood, and turned as it stood if the turn alone does it. Quiet: nothing is hurt by it (what runs at a lip is
        /// stopped and jolted in HorseOnWorks, before this). Any move that keeps its feet on one ground is free, and one begun across a break is left to move as it will, so none is caught.
        /// It has no way down into a ditch on its feet: its height, pitch and seat do not read the ground's relief (RACE 2).
        /// </summary>
        public static void HorseKeepsItsGround(World world, Horse horse)
        {
            GridWorks works = WorksOf(world.Memo, world.Arena);
            if (works == null || !works.Relief) return;
            if (HorseFlying(horse))
            {
                horse.Stood = null;
                return;
            }
            if (horse.State == FighterStates.Down && horse.Stood != null) return;
            double[] stood = horse.Stood;
            if (stood == null) stood = horse.Stood = new[] { horse.At[0], horse.At[1], horse.Yaw };
            else
            {
                int off = HorseFootOff(works, horse, horse.At[0], horse.At[1], horse.Yaw, out double offX, out double offZ);
                // (Where it stood was no better, a horse begun or fallen across a break: it is left.)
                if (off >= 0 && HorseFootOff(works, horse, stood[0], stood[1], stood[2], out _, out _) < 0)
                {
                    // The foot that would go over stays where it was, and the horse goes about it.
                    HorseFoot(horse, stood[0], stood[1], stood[2], off, out double wasX, out double wasZ);
                    double x = horse.At[0] + wasX - offX, z = horse.At[1] + wasZ - offZ;
                    if (off > 0 && HorseFootOff(works, horse, x, z, horse.Yaw, out _, out _) < 0)
                    {
                        horse.At[0] = x;
                        horse.At[1] = z;
                    }
                    else
                    {
                        horse.At[0] = stood[0];
                        horse.At[1] = stood[1];
                        if (HorseFootOff(works, horse, stood[0], stood[1], horse.Yaw, out _, out _) >= 0)
                        {
                            horse.Yaw = stood[2];
                            horse.YawRate = 0;
                        }
                        // (Backing over it: its hind feet find no ground, and it stands.)
                        if (horse.Speed < 0) horse.Speed = 0;
                    }
                }
            }
            stood[0] = horse.At[0];
            stood[1] = horse.At[1];
            stood[2] = horse.Yaw;
        }

        /// <summary>A horse's places on the ground: 0 its middle, then each leg's root, last its chest's (HorseOnWorks's `front`).</summary>
        private static void HorseFoot(Horse horse, double x, double z, double yaw, int which, out double footX, out double footZ)
        {
            double f0 = JsMath.Cos(yaw), f1 = -JsMath.Sin(yaw);
            DogLeg[] legs = horse.Shape?.Legs;
            int count = legs?.Length ?? 0;
            double ahead = 0, side = 0;
            if (which > count) ahead = FieldWorksSpec.Horses.Front;
            else if (which > 0)
            {
                ahead = legs[which - 1].Root[0];
                side = legs[which - 1].Root[2];
            }
            // (Its left is its front turned a quarter: (-f1, f0) on the ground, as Mounted.Ways.)
            footX = x + (f0 * ahead - f1 * side) * horse.Withers;
            footZ = z + (f1 * ahead + f0 * side) * horse.Withers;
        }

        /// <summary>
        /// Were a horse at (x, z) turned `yaw`: -1 where its places (HorseFoot) lie within Horses.Step of one another in height; else the one furthest in height from the others' mean, and where it is.
        /// </summary>
        private static int HorseFootOff(GridWorks works, Horse horse, double x, double z, double yaw, out double footX, out double footZ)
        {
            int count = (horse.Shape?.Legs?.Length ?? 0) + 2;
            double low = double.PositiveInfinity, high = double.NegativeInfinity, sum = 0;
            for (int which = 0; which < count; which++)
            {
                HorseFoot(horse, x, z, yaw, which, out double fx, out double fz);
                double relief = ReliefAt(works, fx, fz);
                low = Js.Min(low, relief);
                high = Js.Max(high, relief);
                sum += relief;
            }
            footX = footZ = 0;
            if (high - low <= FieldWorksSpec.Horses.Step) return -1;
            // (Each one's distance from the others' mean is in step with its distance from the mean of all: the furthest is the lowest or the highest.)
            int furthest = -1;
            double most = -1, mean = sum / count;
            for (int which = 0; which < count; which++)
            {
                HorseFoot(horse, x, z, yaw, which, out double fx, out double fz);
                double from = Math.Abs(ReliefAt(works, fx, fz) - mean);
                if (from <= most) continue;
                most = from;
                furthest = which;
                footX = fx;
                footZ = fz;
            }
            return furthest;
        }

        /// <summary>horseBodyOffWalls (:1075): the rest of a horse's body (GROUND_PLAN.horseBody's rounds) kept off the works' walls.</summary>
        private static void HorseBodyOffWalls(World world, Horse horse, GridWorks works, double f0, double f1, double feet, IWorksHurt hurt)
        {
            double withers = horse.Withers;
            List<Wall> walls = WallsOf(works, world);
            for (int w = 0; w < walls.Count; w++)
            {
                Wall wall = walls[w];
                if (wall.Height < feet) continue;
                // (The wall's line and the side of it the horse's middle is on: its normal toward the middle.)
                double n0 = -wall.U[1];
                double n1 = wall.U[0];
                double side = (horse.At[0] - wall.A[0]) * n0 + (horse.At[1] - wall.A[1]) * n1 >= 0 ? 1 : -1;
                for (int k = 1; k < GroundPlanSpec.HorseBodyCount; k += 1)
                {
                    double ahead = GroundPlanSpec.HorseBodyAhead(k);
                    double share = GroundPlanSpec.HorseBodyRadius(k);
                    double px = horse.At[0] + f0 * ahead * withers;
                    double pz = horse.At[1] + f1 * ahead * withers;
                    double t = (px - wall.A[0]) * wall.U[0] + (pz - wall.A[1]) * wall.U[1];
                    if (t < 0 || t > wall.Length) continue;
                    double off = side * ((px - wall.A[0]) * n0 + (pz - wall.A[1]) * n1);
                    double keep = share * withers + FieldWorksSpec.Walls.Thick + HalfThick(wall);
                    if (off >= keep) continue;
                    // (Only a round that reached the wall from the middle's side: the far side of a wall's end is not its to cross.)
                    double middle = side * ((horse.At[0] - wall.A[0]) * n0 + (horse.At[1] - wall.A[1]) * n1);
                    if (middle < 0) continue;
                    double push = keep - off;
                    horse.At[0] += n0 * side * push;
                    horse.At[1] += n1 * side * push;
                    double[] velocity = horse.Velocity ?? new[] { f0 * horse.Speed, 0, f1 * horse.Speed };
                    double into = -(velocity[0] * n0 * side + velocity[2] * n1 * side);
                    if (into > 0) hurt.Jolt(world, horse, new[] { n0 * side * into, 0, n1 * side * into }, wall.Kind == "wood" ? "brought down in the trees" : "brought down against the wall");
                }
            }
        }

        /// <summary>stopHorseAtWorks (:1104): a horse stopped: back where it was, its speed into it (along -n) taken away as a jolt.</summary>
        private static void StopHorseAtWorks(World world, Horse horse, double[] before, double n0, double n1, double into, IWorksHurt hurt, string reason)
        {
            horse.At[0] = before[0];
            horse.At[1] = before[1];
            hurt.Jolt(world, horse, new[] { n0 * into, 0, n1 * into }, reason);
            // (Told once for a horse run into it, not for each substep it leans on it at a walk.)
            if (into > FieldWorksSpec.Horses.Told) world.Events.Add(new SimEvent { Time = world.Time, Kind = "horseStopped", Horse = horse.Id, Rider = horse.Rider, Speed = into, Effects = new List<string> { reason } });
        }

        /// <summary>
        /// What pushing a stake's point level takes before the stake gives (N): the least of the ground letting go of its foot sideways (a short stiff pile in clay: 9 times the soil's strength
        /// on its breadth, Broms 1964), of its being driven or drawn along its own line (9 times the strength on its end and once on its sides), and of the wood breaking at the ground. The soil's
        /// strength is a ninth of what the mud bears there, and the firm ground's under it.
        /// </summary>
        public static double StakeHolds(GridWorks works, GridWorksStake stake)
        {
            const double depth = StakeWood.Driven, across = 2 * FieldWorksSpec.Stakes.Radius;
            SoftSpot soft = SoftAt(works, stake.Foot[0], stake.Foot[1]);
            double mud = soft.Area == null ? 0 : Js.Min(depth, soft.Area.Firm * soft.Share);
            double soft9 = mud > 0 ? Js.Min(9 * StakeWood.Ground, Bears(soft.Area, Js.Max(0.05, mud / 2))) : 0, firm9 = 9 * StakeWood.Ground;
            double run = JsMath.Hypot(stake.Tip[0] - stake.Foot[0], stake.Tip[2] - stake.Foot[1]);
            double high = stake.Tip[1], length = Js.Max(1e-6, JsMath.Hypot(run, high));
            // (It turns about a point some way down: the ground above holds one way, below it the other, each by its own strength, and their turning about the stake's point balances.)
            double Lever(double z) => z * z / 2 + length * z;
            double mudHolds = soft9 * Lever(mud), half = (mudHolds + firm9 * (Lever(depth) - Lever(mud))) / 2;
            double lever = mudHolds >= half ? half / soft9 : Lever(mud) + (half - mudHolds) / firm9;
            double turns = -length + JsMath.Sqrt(length * length + 2 * lever);
            double above = soft9 * Js.Min(turns, mud) + firm9 * Js.Max(0, turns - mud), below = soft9 * mud + firm9 * (depth - mud) - above;
            double sideways = across * Math.Abs(above - below);
            double along = Math.PI * across * (soft9 / 9 * mud + firm9 / 9 * (depth - mud)) + (depth - mud > across / 2 ? firm9 : soft9) * Math.PI * across * across / 4;
            double breaks = StakeWood.Breaks * Math.PI * across * across * across / 32 / length;
            return Js.Min(Js.Min(sideways, breaks) / Js.Max(1e-3, high / length), along / Js.Max(1e-3, run / length));
        }

        /// <summary>An archer's stake, beyond FIELDWORKS.stake.</summary>
        internal static class StakeWood
        {
            /// <summary>Driven a foot and a half (m), with the mauls: a six-foot stake (the Gesta's; 1.4 m of it stands here). Through 0.2 m of plough half of it is in the pan.</summary>
            public const double Driven = 0.45;

            /// <summary>The shear strength of the firm ground under the mud, or of a field with none (Pa): a firm clay is 40-75 kPa, a soft one under 40 (soil mechanics' usual classes). An ESTIMATE of the class.</summary>
            public const double Ground = 40000;

            /// <summary>Green oak or ash breaks at some 60 MPa (Wood Handbook, USDA).</summary>
            public const double Breaks = 6e7;

            /// <summary>How far the point is carried before it slides off or goes under (m), an ESTIMATE; and the stake's own mass that the point has behind it (kg): a third of 1.9 m of 8 cm green wood.</summary>
            public const double Travel = 0.3, Behind = 3;

            /// <summary>Its point as an armourer would see it, and what goes into the flesh after it (m). ESTIMATES.</summary>
            public const double Point = 0.02, Wedge = 0.05;
        }

        /// <summary>
        /// horseOnStakes (:1118): a horse running onto the stakes: each standing stake its chest or neck meets, closing on it, bears it with what
        /// the ground and its wood hold and drives that work into it as a point; a horse that has way left rides it down.
        /// </summary>
        private static void HorseOnStakes(World world, Horse horse, GridWorks works, double[] velocity, IWorksHurt hurt)
        {
            for (int c = 0; c < horse.Capsules.Count; c++)
            {
                Capsule capsule = horse.Capsules[c];
                if (capsule.Part != "chest" && capsule.Part != "neck") continue;
                for (int s = 0; s < works.Stakes.Count; s++)
                {
                    GridWorksStake stake = works.Stakes[s];
                    if (Math.Abs(stake.Foot[0] - horse.At[0]) > 2.5 || Math.Abs(stake.Foot[1] - horse.At[1]) > 2.5) continue;
                    if (!StakeStanding(world, stake)) continue;
                    double[] tip = stake.Tip;
                    // The point against the capsule: how far from its surface.
                    double ab0 = capsule.B[0] - capsule.A[0];
                    double ab1 = capsule.B[1] - capsule.A[1];
                    double ab2 = capsule.B[2] - capsule.A[2];
                    double length = Js.Or(ab0 * ab0 + ab1 * ab1 + ab2 * ab2, 1);
                    double t = Js.Max(0, Js.Min(1, ((tip[0] - capsule.A[0]) * ab0 + (tip[1] - capsule.A[1]) * ab1 + (tip[2] - capsule.A[2]) * ab2) / length));
                    double on0 = capsule.A[0] + ab0 * t;
                    double on1 = capsule.A[1] + ab1 * t;
                    double on2 = capsule.A[2] + ab2 * t;
                    double gap = JsMath.Hypot(tip[0] - on0, tip[1] - on1, tip[2] - on2) - capsule.Radius - FieldWorksSpec.Stakes.Radius;
                    if (gap > 0) continue;
                    // The stake's line, foot to point; the horse closing on the point along it.
                    double axis0 = tip[0] - stake.Foot[0];
                    double axis1 = tip[1];
                    double axis2 = tip[2] - stake.Foot[1];
                    double axisLength = JsMath.Hypot(axis0, axis1, axis2);
                    double[] unit = { axis0 / axisLength, axis1 / axisLength, axis2 / axisLength };
                    double closing = -(velocity[0] * unit[0] + velocity[1] * unit[1] + velocity[2] * unit[2]);
                    if (closing <= 0.3) continue;
                    // The stake bears the horse's chest with what the ground and the wood hold (StakeHolds), as far as the horse drives it over; and it stands still while the horse comes on:
                    // its own weight behind the point besides. That is what goes into the horse; the rest of the horse's way carries it on.
                    double kg = WorksHorseKg(world, horse);
                    double holds = StakeHolds(works, stake);
                    double given = Js.Min(holds * StakeWood.Travel, 0.5 * kg * closing * closing);
                    double after = JsMath.Sqrt(Js.Max(0, closing * closing - 2 * given / kg));
                    bool over = after > 0.3;
                    double impulse = kg * (closing - after);
                    double energy = given + 0.5 * StakeWood.Behind * closing * closing;
                    BardingPart barding = HorsesFns.BardingAt(world.Tables, horse.Barding, capsule.Part, tip[1] + (horse.Sunk ?? 0), horse.Withers, new BardingFacing(new[] { -unit[0], -unit[1], -unit[2] }, horse.Yaw));
                    var ev = new SimEvent
                    {
                        Time = world.Time,
                        Kind = "horseHit",
                        Attacker = -1,
                        Horse = horse.Id,
                        Rider = horse.Rider,
                        Weapon = "stake",
                        Target = JsValue.Of(capsule.Key),
                        Speed = closing,
                        Impulse = impulse,
                        Energy = energy,
                        Point = new[] { tip[0], tip[1], tip[2] },
                        Normal = unit,
                        Effects = new List<string> { "runs onto a stake" },
                    };
                    // (fieldworks.js:1148's literal, its keys in its order, `rider: horse.rider ?? undefined`; the keys harmHorse adds log themselves:
                    // A5a-null-2b.)
                    ev.JsKeysFrom("time", "kind", "attacker", "horse", "rider", "weapon", "target", "speed", "impulse", "energy", "point", "normal", "effects");
                    if (ev.Rider == null) ev.JsSetUndefined("rider");
                    double blunt = energy * FieldWorksSpec.Stakes.Blunt * (1 - barding.Blunt);
                    double pierce = energy * FieldWorksSpec.Stakes.Pierce * Weapons.PointThrough(world.Tables, energy, barding.Pierce, 0.5, StakeWood.Point);
                    hurt.Harm(world, horse, capsule, new WorksHarm { Blunt = blunt, Cut = 0, Pierce = pierce, Into = unit, Width = StakeWood.Wedge }, ev);
                    hurt.Jolt(world, horse, new[] { unit[0] * (impulse / kg), 0, unit[2] * (impulse / kg) }, "brought down on the stakes");
                    if (over)
                    {
                        WorksStateOf(world).Broken.Add(stake.Id);
                        ev.Effects.Add("the stake goes over");
                    }
                    world.Events.Add(ev);
                    return;
                }
            }
        }
    }
}
