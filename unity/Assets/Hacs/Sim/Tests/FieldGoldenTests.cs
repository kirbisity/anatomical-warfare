using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice C7.5d's pure helpers against the JS by float64 bits (Tests/Golden/field.json, written by Tools~/golden/field.mjs): the works' ground
    /// (fieldworks.js), the mud's toll on men and horses, stepping and leaping over a man (stepover.js), the wolf-brush (brush.js), the ground
    /// plan of a town (groundplan.js) and a story wall's ladders (ladders.js). Every value exact by bits, but where a transcendental is on the
    /// path (golden README 4): sinkage (`**` exponent, fieldworks.js:484) and clearHeight (Math.sin, stepover.js:386-387) to 1e-12 relative,
    /// .NET's pow and sin differing from V8's in the last bit on some inputs.
    /// </summary>
    public class FieldGoldenTests
    {
        private static readonly Lazy<DataNode> GoldenOnce = new Lazy<DataNode>(() => SimFiles.Golden("field"));
        private static readonly Lazy<Tables> TablesOnce = new Lazy<Tables>(() => Tables.Load(name => SimFiles.Read("Data", name)));
        private static DataNode Golden => GoldenOnce.Value;
        private static Config Cfg => TablesOnce.Value.Config;

        private static double D(DataNode node) => SimFiles.Double(node);

        private static double[] Vec(DataNode node)
        {
            var values = new double[node.Count];
            for (int i = 0; i < values.Length; i++) values[i] = D(node[i]);
            return values;
        }

        private static void Same(double actual, DataNode expected, string where) =>
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + actual.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " is not " + expected.Text());

        /// <summary>To 1e-12 relative, for a value with pow or sin on its path (golden README 4); NaN and the infinities exactly.</summary>
        private static void Near(double actual, DataNode expected, string where)
        {
            double want = D(expected);
            if (double.IsNaN(want) || double.IsInfinity(want) || want == 0) Same(actual, expected, where);
            else Assert.That(Math.Abs(actual - want) <= 1e-12 * Math.Abs(want), Is.True, where + ": " + actual.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " is not " + expected.Text() + " to 1e-12");
        }

        private static void Same(double[] actual, DataNode expected, string where)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + " length");
            for (int i = 0; i < actual.Length; i++) Same(actual[i], expected[i], where + "[" + i + "]");
        }

        private static double[] V(params double[] a) => a;

        private static List<double[]> Points(params double[][] points) => new List<double[]>(points);

        // ---- works ----

        /// <summary>
        /// field.mjs ARENAS: the two levels' arenas as the committed probes hold them (and their worlds), the four built ones as the tests' specs,
        /// the rampart's ditches as the golden writes them (story/ground/walls.js wallWorks).
        /// </summary>
        private static World WorldOf(string name, DataNode entry = null)
        {
            switch (name)
            {
                case "rampart":
                    var ditches = new List<Ditch>();
                    for (int d = 0; d < entry["ditches"].Count; d++)
                    {
                        DataNode ditch = entry["ditches"][d];
                        var profile = new List<double[]>();
                        for (int p = 0; p < ditch["profile"].Count; p++) profile.Add(Vec(ditch["profile"][p]));
                        ditches.Add(new Ditch { From = Vec(ditch["from"]), To = Vec(ditch["to"]), Profile = profile });
                    }
                    return new World { Arena = new Arena { HalfX = 15, HalfZ = 9, Works = new Works { Ditches = ditches } } };
                case "agincourt": return FieldPhaseParityTests.Load(FieldPhaseParityTests.Record("scenario-agincourt", "step8", "before-mire"));
                case "qiJiguang": return FieldPhaseParityTests.Load(FieldPhaseParityTests.Record("scenario-qiJiguang", "step20", "before-mire"));
                case "ditch":
                    return new World { Arena = new Arena { HalfX = 25, HalfZ = 12, Works = new Works { Ditches = new List<Ditch> { new Ditch { From = V(4, -12), To = V(4, 12), Profile = Points(V(-2.4, 0), V(-1.6, -1.2), V(-0.5, -1.2), V(0.3, 0.7), V(1.5, 0.7), V(2.6, 0)) } } } } };
                case "fence":
                    return new World { Arena = new Arena { HalfX = 20, HalfZ = 12, Works = new Works { Walls = new List<WorksWall> { new WorksWall { Points = Points(V(4, -10), V(4, 12)), Height = 1.8, Kind = "palisade", Gaps = Points(V(14, 15.1)) } } } } };
                case "bent":
                    return new World { Arena = new Arena { HalfX = 10, HalfZ = 8, Works = new Works { Ditches = new List<Ditch> { new Ditch { Points = Points(V(0, -6, 1, 1), V(0.6, 0, 1.5, 2), V(0, 6, 1, 1)), Profile = Points(V(-1, 0), V(-0.5, -0.6), V(0, -0.6), V(0.5, 0)) } } } } };
                case "field":
                    // (fieldworks.test.js:398's heights, 0.3 sin(i/8 2pi), as V8's sin makes them: the golden's, not this runtime's.)
                    return new World { Arena = new Arena { HalfX = 20, HalfZ = 6, Works = new Works { Ground = new List<Ground> { new Ground { At = V(0, 0), Size = V(40, 12), Cells = V(8, 1), Heights = Vec(entry["groundHeights"]) } } } } };
                default: throw new ArgumentException(name);
            }
        }

        [Test]
        public void TheWorksGroundIsTheJs()
        {
            DataNode all = Golden["works"];
            Assert.That(all.Count, Is.EqualTo(7));
            for (int a = 0; a < all.Count; a++)
            {
                DataNode entry = all[a];
                string name = entry["name"].Text();
                World world = WorldOf(name, entry);
                GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
                DataNode points = entry["points"];
                double[] heights = Vec(entry["heights"]);
                for (int p = 0; p < points.Count; p++)
                {
                    double x = D(points[p][0]);
                    double z = D(points[p][1]);
                    string at = name + " point " + p;
                    Same(FieldWorks.ReliefAt(works, x, z), entry["relief"][p], at + " reliefAt");
                    SoftSpot soft = FieldWorks.SoftAt(works, x, z);
                    DataNode softWant = entry["soft"][p];
                    if (softWant.IsNull) Assert.That(soft.Area, Is.Null, at + " softAt");
                    else
                    {
                        Assert.That(soft.Area, Is.Not.Null, at + " softAt");
                        Assert.That(works.Soft.IndexOf(soft.Area), Is.EqualTo(softWant[0].Int()), at + " softAt area");
                        Same(soft.Share, softWant[1], at + " softAt share");
                    }
                    Same(FieldWorks.StandingWater(soft), entry["water"][p], at + " standingWater");
                    Same(FieldWorks.LooseFloor(works, x, z), entry["loose"][p], at + " looseFloor");
                    DataNode surface = entry["surface"][p];
                    Assert.That(FieldWorks.WorksSurface(works, x, z), Is.EqualTo(surface.IsNull ? null : surface.Text()), at + " worksSurface");
                    for (int h = 0; h < heights.Length; h++)
                    {
                        FaceExit exit = FieldWorks.FaceOutside(works, x, z, heights[h]);
                        DataNode want = entry["face"][p][h];
                        if (want.IsNull) Assert.That(exit, Is.Null, at + " faceOutside " + h);
                        else
                        {
                            Assert.That(exit, Is.Not.Null, at + " faceOutside " + h);
                            Same(new[] { exit.At[0], exit.At[1], exit.Up[0], exit.Up[1] }, want, at + " faceOutside " + h);
                        }
                    }
                }
                DataNode pairs = entry["pairs"];
                for (int p = 0; p < pairs.Count; p++)
                {
                    double[] from = { D(pairs[p][0]), D(pairs[p][1]) };
                    double[] to = { D(pairs[p][2]), D(pairs[p][3]) };
                    string at = name + " pair " + p;
                    Same(FieldWorks.FaceBetween(works, from, to), entry["between"][p], at + " faceBetween");
                    Same(FieldWorks.ClimbedDistance(works, from, to), entry["climbed"][p], at + " climbedDistance");
                    Same(FieldWorks.WalkingDistance(world, from, to), entry["walking"][p], at + " walkingDistance");
                }
            }
        }

        [Test]
        public void SinkageIsTheJs()
        {
            DataNode all = Golden["sinkage"];
            Assert.That(all.Count, Is.GreaterThan(0));
            var works = new OrderedMap<string, GridWorks>();
            for (int i = 0; i < all.Count; i++)
            {
                DataNode entry = all[i];
                string name = entry["arena"].Text();
                if (!works.TryGetValue(name, out GridWorks compiled))
                {
                    World world = WorldOf(name);
                    works[name] = compiled = FieldWorks.WorksOf(world.Memo, world.Arena);
                }
                GridWorksSoft area = compiled.Soft[entry["area"].Int()];
                double kg = D(entry["kg"]);
                double value = entry["contact"].IsNull ? FieldWorks.Sinkage(Cfg, area, kg) : FieldWorks.Sinkage(Cfg, area, kg, D(entry["contact"]));
                Near(value, entry["value"], "sinkage " + i);
            }
        }

        // ---- mud ----

        [Test]
        public void TheMudsTollIsTheJs()
        {
            DataNode slog = Golden["mud"]["slog"];
            for (int i = 0; i < slog.Count; i++)
            {
                DataNode entry = slog[i];
                var fighter = new Fighter { Body = new BodyModel { MassKg = D(entry["massKg"]), Aerobic = D(entry["aerobic"]) }, RootVelocity = Vec(entry["rootVelocity"]) };
                double sunk = D(entry["sunk"]);
                double value = entry["speed"].IsNull ? FieldWorks.SlogCost(Cfg, fighter, sunk) : FieldWorks.SlogCost(Cfg, fighter, sunk, D(entry["speed"]));
                Same(value, entry["value"], "slogCost " + i);
            }
            DataNode spent = Golden["mud"]["spent"];
            for (int i = 0; i < spent.Count; i++)
            {
                DataNode entry = spent[i];
                var fighter = new Fighter { Body = new BodyModel { MassKg = D(entry["massKg"]), Aerobic = D(entry["aerobic"]) } };
                Same(FieldWorks.SpentPace(Cfg, fighter, D(entry["sunk"]), D(entry["recovery"])), entry["value"], "spentPace " + i);
            }
            DataNode founders = Golden["mud"]["founders"];
            for (int i = 0; i < founders.Count; i++)
            {
                DataNode entry = founders[i];
                var horse = new Horse { State = entry["state"].Text(), Withers = D(entry["withers"]), Speed = D(entry["speed"]), Paces = new Paces { Walk = D(entry["walk"]), Gallop = D(entry["gallop"]) } };
                Same(FieldWorks.HorseFounders(horse, D(entry["sunk"])), entry["value"], "horseFounders " + i);
            }
        }

        // ---- stepover ----

        private static Fighter Walker(DataNode node)
        {
            var fighter = new Fighter
            {
                Body = new BodyModel { Lengths = new Lengths { Thigh = D(node["thigh"]), Shank = D(node["shank"]) }, Gear = new GearTraits { Foot = D(node["foot"]) } },
                Root = Vec(node["root"]),
            };
            if (!node["footing"].IsNull) fighter.Mired = new Mired { Footing = D(node["footing"]) };
            return fighter;
        }

        private static Crossing RunOf(DataNode node)
        {
            if (node.IsNull) return null;
            double[] n = Vec(node["numbers"]);
            return new Crossing
            {
                From = n[0], To = n[1], Height = n[2], Ox = n[3], Oz = n[4], Dx = n[5], Dz = n[6], Reach = new Reach { Rise = n[7], Span = n[8] }, Seen = node["seen"].Bool(), How = node["how"].Text(),
            };
        }

        private static Crossed PassedOf(DataNode node)
        {
            if (node.IsNull) return null;
            double[] n = Vec(node["numbers"]);
            return new Crossed
            {
                From = n[0], To = n[1], Height = n[2], Ox = n[3], Oz = n[4], Dx = n[5], Dz = n[6], Reach = new Reach { Rise = n[7], Span = n[8] }, Seen = node["seen"].Bool(), How = node["how"].Text(),
            };
        }

        [Test]
        public void SteppingAndLeapingOverAManAreTheJs()
        {
            DataNode stepover = Golden["stepover"];
            DataNode reach = stepover["reach"];
            for (int i = 0; i < reach.Count; i++)
            {
                DataNode entry = reach[i];
                Fighter fighter = Walker(entry["fighter"]);
                Sided<double> legs = entry["legs"].IsNull ? null : new Sided<double> { L = D(entry["legs"][0]), R = D(entry["legs"][1]) };
                Reach value = StepOver.StepReach(fighter, legs);
                Same(new[] { value.Rise, value.Span }, entry["value"], "stepReach " + i);
            }
            DataNode leap = stepover["leap"];
            for (int i = 0; i < leap.Count; i++)
            {
                DataNode entry = leap[i];
                double[] model = Vec(entry["model"]);
                double[] run = Vec(entry["crossing"]);
                LeapPlan value = StepOver.LeapOver(Cfg, Walker(entry["fighter"]), new JumpModel { Height = model[0], V = model[1], Cost = model[2] }, new Crossing { From = run[0], To = run[1], Height = run[2] }, D(entry["pace"]));
                if (entry["value"].IsNull) Assert.That(value, Is.Null, "leapOver " + i);
                else
                {
                    Assert.That(value, Is.Not.Null, "leapOver " + i);
                    Same(new[] { value.Rise, value.Up, value.Flight, value.RunUp, value.Cost }, entry["value"], "leapOver " + i);
                }
            }
            DataNode clear = stepover["clear"];
            for (int i = 0; i < clear.Count; i++)
            {
                DataNode entry = clear[i];
                var fighter = new Fighter { Crossing = RunOf(entry["crossing"]), Crossed = PassedOf(entry["crossed"]) };
                Clear value = entry["stride"].IsNull ? StepOver.ClearStep(fighter, Vec(entry["from"]), Vec(entry["to"])) : StepOver.ClearStep(fighter, Vec(entry["from"]), Vec(entry["to"]), D(entry["stride"]));
                if (entry["value"].IsNull) Assert.That(value, Is.Null, "clearStep " + i);
                else
                {
                    Assert.That(value, Is.Not.Null, "clearStep " + i);
                    Same(new[] { value.To[0], value.To[1], value.To[2], value.Lift, value.From, value.Until, value.Seconds }, entry["value"], "clearStep " + i);
                }
            }
            DataNode height = stepover["height"];
            for (int i = 0; i < height.Count; i++)
            {
                DataNode entry = height[i];
                double[] c = Vec(entry["clear"]);
                Near(StepOver.ClearHeight(new Clear { Lift = c[0], From = c[1], Until = c[2] }, D(entry["t"])), entry["value"], "clearHeight " + i);
            }
            DataNode along = stepover["along"];
            for (int i = 0; i < along.Count; i++)
            {
                DataNode entry = along[i];
                double[] r = Vec(entry["run"]);
                var fighter = new Fighter { Root = Vec(entry["root"]) };
                var run = new Crossing { Ox = r[0], Oz = r[1], Dx = r[2], Dz = r[3] };
                double value = entry["at"].IsNull ? StepOver.AlongCrossing(fighter, run) : StepOver.AlongCrossing(fighter, run, D(entry["at"][0]), D(entry["at"][1]));
                Same(value, entry["value"], "alongCrossing " + i);
            }
        }

        // ---- brush ----

        [Test]
        public void TheWolfBrushIsTheJs()
        {
            DataNode brush = Golden["brush"];
            DataNode sweep = brush["sweep"];
            for (int i = 0; i < sweep.Count; i++)
            {
                DataNode entry = sweep[i];
                double value = Brush.SweepShare(new Weapon { Dir = Vec(entry["dir"]) }, entry["blade"].IsNull ? null : Vec(entry["blade"]), entry["brush"].IsNull ? null : Vec(entry["brush"]));
                Same(value, entry["value"], "sweepShare " + i);
            }
            DataNode heldOff = brush["heldOff"];
            for (int i = 0; i < heldOff.Count; i++)
            {
                var man = new Fighter { Caught = JsValue.OfObject(new BrushHold { Along = D(heldOff[i]["along"]) }) };
                Same(Brush.HeldOffAt(man), heldOff[i]["value"], "heldOffAt " + i);
            }
            DataNode keepsOff = brush["keepsOff"];
            for (int i = 0; i < keepsOff.Count; i++)
            {
                DataNode entry = keepsOff[i];
                var bearer = new Fighter { Root = Vec(entry["bearer"]) };
                var man = new Fighter { Root = Vec(entry["man"]), Caught = JsValue.OfObject(new BrushHold { By = 0, Along = D(entry["along"]) }) };
                var world = new World { Fighters = new List<Fighter> { bearer } };
                double[] wanted = Vec(entry["wanted"]);
                double[] value = Brush.BrushKeepsOff(world, man, wanted);
                Assert.That(ReferenceEquals(value, wanted), Is.EqualTo(entry["same"].Bool()), "brushKeepsOff " + i + " returns what he wanted");
                Same(value, entry["value"], "brushKeepsOff " + i);
            }
        }

        // ---- groundplan ----

        [Test]
        public void TheTownsGroundPlanIsTheJs()
        {
            DataNode golden = Golden["groundplan"];
            TerrainData terrain = Terrain.CreateTerrain(Cfg, new List<SolidSpec>
            {
                Terrain.SlabOf(V(0, 0), V(30, 20), 0, bottom: -2),
                Terrain.WallOf(V(0, 0), V(8, 6), -1, 4),
                Terrain.WallOf(V(-8.2, -6), V(12.4, 0.5), -1, 2.6),
                Terrain.WallOf(V(8.2, -6), V(12.4, 0.5), -1, 2.6),
            });
            GroundPlan plan = GroundPlanFns.MakeGroundPlan(Cfg, terrain, 15, 10);
            Same(new[] { plan.Cell, plan.Nx, plan.Nz, plan.X0, plan.Z0 }, golden["grid"], "the grid");
            string open = golden["open"].Text();
            Assert.That(plan.Open.Length, Is.EqualTo(open.Length), "open cells");
            for (int i = 0; i < open.Length; i++) Assert.That(plan.Open[i], Is.EqualTo(open[i] - '0'), "open " + i);
            var floor = new double[plan.FloorF32.Length];
            for (int i = 0; i < floor.Length; i++) floor[i] = plan.FloorF32[i];
            Same(floor, golden["floor"], "floor");
            var seeds = new List<int>();
            for (int i = 0; i < golden["seeds"].Count; i++) seeds.Add(golden["seeds"][i].Int());
            Same(GroundPlanFns.SpreadGround(Cfg, plan, seeds, 1), golden["man"], "spreadGround for a man");
            Same(GroundPlanFns.SpreadGround(Cfg, plan, new List<int> { seeds[0] }, 2), golden["horse"], "spreadGround for a horse");
            DataNode points = golden["points"];
            for (int i = 0; i < points.Count; i++)
            {
                double[] at = Vec(points[i]["at"]);
                Assert.That(GroundPlanFns.GroundOpen(plan, at[0], at[1], 1), Is.EqualTo(points[i]["man"].Bool()), "groundOpen man " + i);
                Assert.That(GroundPlanFns.GroundOpen(plan, at[0], at[1], 2), Is.EqualTo(points[i]["horse"].Bool()), "groundOpen horse " + i);
            }
            DataNode clear = golden["clear"];
            for (int i = 0; i < clear.Count; i++)
            {
                double[] a = Vec(clear[i]["a"]);
                double[] b = Vec(clear[i]["b"]);
                Assert.That(GroundPlanFns.ClearOnGround(Cfg, plan, a, b), Is.EqualTo(clear[i]["man"].Bool()), "clearOnGround man " + i);
                Assert.That(GroundPlanFns.ClearOnGround(Cfg, plan, a, b, 2), Is.EqualTo(clear[i]["horse"].Bool()), "clearOnGround horse " + i);
            }
        }

        // ---- ladders ----

        [Test]
        public void AStoryWallsLaddersAreTheJs()
        {
            DataNode all = Golden["ladders"];
            Assert.That(all.Count, Is.EqualTo(4));
            for (int l = 0; l < all.Count; l++)
            {
                DataNode made = all[l]["ladder"];
                var ladder = new SiegeLadder
                {
                    Index = made["index"].Int(), X = D(made["x"]), Z = D(made["z"]), Base = D(made["base"]), Height = D(made["height"]), Run = D(made["run"]),
                    U = Vec(made["u"]), Out = Vec(made["out"]), Head = Vec(made["head"]), Foot = Vec(made["foot"]), FootOut = D(made["footOut"]), Attackers = made["attackers"].Text(),
                };
                DataNode place = all[l]["place"];
                for (int i = 0; i < place.Count; i++)
                {
                    double up = D(place[i]["up"]);
                    double[] value = place[i]["lane"].IsNull ? Ladders.LadderPlace(ladder, up) : Ladders.LadderPlace(ladder, up, D(place[i]["lane"]));
                    Same(value, place[i]["value"], "ladder " + l + " ladderPlace " + i);
                }
                DataNode queue = all[l]["queue"];
                for (int i = 0; i < queue.Count; i++)
                    Same(Ladders.LadderQueuePlace(ladder, D(queue[i]["lane"]), D(queue[i]["depth"]), queue[i]["up"].Bool()), queue[i]["value"], "ladder " + l + " ladderQueuePlace " + i);
            }
        }

        // ---- mire ----

        private static void Near(double? actual, DataNode expected, string where)
        {
            if (expected.IsNull) Assert.That(actual, Is.Null, where);
            else
            {
                Assert.That(actual, Is.Not.Null, where);
                Near(actual.Value, expected, where);
            }
        }

        private static void Near(double[] actual, DataNode expected, string where)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + " length");
            for (int i = 0; i < actual.Length; i++) Near(actual[i], expected[i], where + "[" + i + "]");
        }

        /// <summary>
        /// The Mire phase (fieldworks.js:532 mireStep) for one man on Agincourt's ground, at the soft place's edges (a share below 1: its footing
        /// there is `1 - (1 - footing) * share`), well inside it and off it: his footing exactly; his sinking and all that follows from it (the
        /// stance, the feet's floors, the wading drag, the wind it costs) to 1e-12, sinkage and wadeDrag having pow on their path.
        /// </summary>
        [Test]
        public void TheMirePhaseForOneManIsTheJs()
        {
            World ground = WorldOf("agincourt");
            DataNode all = Golden["mire"];
            Assert.That(all.Count, Is.GreaterThan(0));
            int edges = 0;
            for (int c = 0; c < all.Count; c++)
            {
                DataNode entry = all[c];
                double[] at = Vec(entry["at"]);
                double[] body = Vec(entry["body"]);
                bool stepping = entry["stepping"].Bool();
                string where = "mire " + c;
                var man = new Fighter
                {
                    Id = 0, Corner = "blue", State = FighterStates.Up, Root = new[] { at[0], at[1] }, RootVelocity = new[] { 1.4, 0.3 }, Stamina = 80, Lift = 0,
                    Body = new BodyModel { MassKg = body[0], HeightM = body[1], Aerobic = body[2], Gear = new GearTraits { Foot = 1, Accel = 1 } },
                    Dormant = false, Crawling = false,
                    Feet = new Sided<Foot>
                    {
                        L = new Foot { Index = 0, Planted = new[] { at[0] - 0.12, 0, at[1] + 0.05 } },
                        R = new Foot { Index = 1, Planted = new[] { at[0] + 0.12, 0, at[1] - 0.05 }, Step = stepping ? new Step { From = new[] { at[0] + 0.12, 0, at[1] - 0.05 }, To = new[] { at[0] + 0.5, 0, at[1] + 0.1 } } : null },
                    },
                };
                var world = new World(TablesOnce.Value) { Time = 0, Arena = ground.Arena, Fighters = new List<Fighter> { man }, Events = new List<SimEvent>() };
                GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
                SoftSpot soft = FieldWorks.SoftAt(works, at[0], at[1]);
                if (entry["share"].IsNull) Assert.That(soft.Area, Is.Null, where + " softAt");
                else
                {
                    Same(soft.Share, entry["share"], where + " share");
                    if (soft.Share < 1) edges++;
                }
                DataNode steps = entry["steps"];
                int last = steps[steps.Count - 1].Int();
                int k = 0;
                for (int step = 1; step <= last; step++)
                {
                    FieldWorks.MireStep(world, 1.0 / 60);
                    if (step != steps[k].Int()) continue;
                    DataNode want = entry["states"][k];
                    string now = where + " step " + step;
                    Near(man.Mired.Sunk, want["sunk"], now + " mired.sunk");
                    Same(man.Mired.Footing, want["footing"], now + " mired.footing");
                    Near(man.Lift, want["lift"], now + " lift");
                    Near(man.Feet.L.Floor, want["floors"][0], now + " feet.l.floor");
                    Near(man.Feet.R.Floor, want["floors"][1], now + " feet.r.floor");
                    Near(man.Feet.R.Step?.FloorFrom, want["floors"][2], now + " feet.r.step.floorFrom");
                    Near(man.Feet.R.Step?.FloorTo, want["floors"][3], now + " feet.r.step.floorTo");
                    Near(new[] { man.Body.Gear.Foot, man.Body.Gear.Accel }, want["gear"], now + " gear");
                    DataNode wading = want["wading"];
                    if (wading.IsNull) Assert.That(man.Wading, Is.Null, now + " wading");
                    else
                    {
                        Assert.That(man.Wading, Is.Not.Null, now + " wading");
                        Drag drag = man.Wading.Drag;
                        Near(new[] { drag.Depth, drag.Foot, drag.Accel, drag.Act, drag.Viscosity }, wading["drag"], now + " wading.drag");
                        Near(man.Wading.Act, wading["act"], now + " wading.act");
                        Near(new[] { man.Wading.Base.Foot, man.Wading.Base.Accel }, wading["base"], now + " wading.base");
                        Near(new[] { man.Wading.Set.Foot, man.Wading.Set.Accel }, wading["set"], now + " wading.set");
                    }
                    Near(man.Stamina, want["stamina"], now + " stamina");
                    Same(world.WorksState.Smother, want["smother"], now + " worksState.smother");
                    k++;
                }
                Assert.That(k, Is.EqualTo(steps.Count), where + " steps");
            }
            Assert.That(edges, Is.GreaterThan(0), "a spot on the soft place's edge");
        }

        // ---- the walk heap ----

        /// <summary>
        /// walkfield.js's open set (walkHeapPush :198, walkHeapPop :222), the source's own code run alone by the golden: a fixed sequence of
        /// pushes (keys one of twelve values, so most are tied; nodes numbered as pushed) and pops, past the arrays' first 1024 entries, then
        /// drained. Each pop's node and walkHeapTop exactly: which of equal keys comes off first is the heap's own order.
        /// </summary>
        [Test]
        public void TheWalkHeapPopsAsTheJs()
        {
            DataNode ops = Golden["heap"]["ops"];
            DataNode pops = Golden["heap"]["pops"];
            var heap = new WalkHeap();
            int node = 0;
            int popped = 0;
            int most = 0;
            for (int i = 0; i < ops.Count; i++)
            {
                if (!ops[i].IsNull)
                {
                    WalkFieldFns.WalkHeapPush(heap, D(ops[i]), node);
                    node += 1;
                    if (heap.Size > most) most = heap.Size;
                    continue;
                }
                int off = WalkFieldFns.WalkHeapPop(heap);
                Assert.That(off, Is.EqualTo(pops[popped][0].Int()), "pop " + popped + " node");
                Same(heap.Top, pops[popped][1], "pop " + popped + " walkHeapTop");
                popped++;
            }
            Assert.That(popped, Is.EqualTo(pops.Count));
            Assert.That(heap.Size, Is.EqualTo(0));
            Assert.That(most, Is.GreaterThan(1024), "the heap grew past its first arrays");
        }
    }
}
