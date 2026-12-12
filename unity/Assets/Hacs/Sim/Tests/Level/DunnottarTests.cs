// Slice B3-L2: the source's tests of Dunnottar's stage data on the stage functions and the harness, case for case with their assertions and
// tolerances: test/dunnottarlane.test.js (6), dunnottarground.test.js (4), dunnottarentrances.test.js (2), dunnottarscenery.test.js (6) and
// dunnottar.test.js (10). DUNNOTTAR and the module's other exports are recorded (LevelHarness, Tools~/probes-b3-l2.mjs) until B3-T's tables
// merge. A case that reaches what is not ported is Ignored, naming it (LevelHarness.Pending): the level cast (levelPreset, STAGES: B3-T), the
// awareness (B3-A1..A3), level.js and team.js (B3-L4a), landform.js (no lane).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Hacs.Game;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.LevelHarness;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class DunnottarTests
    {
        // ---- shared ---------------------------------------------------------------------------------------------------------------------

        private static Def D => Dunnottar;

        private static List<LevelSpawnDef> AllSpawns()
        {
            var list = new List<LevelSpawnDef>();
            for (int i = 0; i < D.Sections.Count; i++) list.AddRange(D.Sections[i].Spawns);
            return list;
        }

        private static OrderedMap<string, string> StartStates(Def stage)
        {
            var states = new OrderedMap<string, string>();
            List<StageMechanism> all = StageFns.MechanismsOf(stage);
            for (int i = 0; i < all.Count; i++) states[all[i].Id] = all[i].State;
            return states;
        }

        private static List<string> AllIds(Def stage)
        {
            var ids = new List<string>();
            for (int i = 0; i < stage.Sections.Count; i++) ids.Add(stage.Sections[i].Id);
            return ids;
        }

        private static readonly Lazy<TerrainData> TerrainOnce = new Lazy<TerrainData>(() => StageFns.StageTerrain(T.Config, D, AllIds(D), StartStates(D)));

        /// <summary>The terrain of every section, every mechanism in its first state (the lane's, the ground's and the scenery's `terrain`).</summary>
        private static TerrainData Ground => TerrainOnce.Value;

        private static double Length(List<double[]> path)
        {
            double total = 0;
            for (int at = 0; at < path.Count; at++) total += at != 0 ? JsMath.Hypot(path[at][0] - path[at - 1][0], path[at][1] - path[at - 1][1]) : 0;
            return total;
        }

        private static DataNode Opt(DataNode node, string key) => node.Has(key) ? node[key] : null;

        private static List<double[]> Points(DataNode node)
        {
            var list = new List<double[]>();
            for (int i = 0; i < node.Count; i++) list.Add(Point(node[i]));
            return list;
        }

        private static List<string> Texts(DataNode node)
        {
            var list = new List<string>();
            if (node == null) return list;
            for (int i = 0; i < node.Count; i++) list.Add(node[i].Text());
            return list;
        }

        private static string Fixed(double[] values, int digits)
        {
            var parts = new List<string>();
            for (int i = 0; i < values.Length; i++) parts.Add(Js.ToFixed(values[i], digits));
            return string.Join(",", parts);
        }

        private static string Join(double[] values)
        {
            var parts = new List<string>();
            for (int i = 0; i < values.Length; i++) parts.Add(Js.NumberToString(values[i]));
            return string.Join(",", parts);
        }

        /// <summary>dunnottar.test.js:20 world: the stage with the forger (the level cast's), seed 7.</summary>
        private static World DnWorld(uint seed = 7) => StageWorld(D, Presets.Preset("forger"), seed);

        /// <summary>Nobody else about (the walker is the question, not the garrison).</summary>
        private static void Quiet(World current, double dt)
        {
            for (int i = 1; i < current.Fighters.Count; i++) current.Fighters[i].Dormant = true;
        }

        private static double PelvisY(Fighter fighter) => fighter.X[P.Pelvis * 3 + 1];

        private static string RepoRoot() => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));

        // ---- test/dunnottarlane.test.js -------------------------------------------------------------------------------------------------

        [Test]
        public void LaneNoArmourStandsMannequinsOrRacksOfArmsAnywhereOnTheMapNorAWayToDrawOne()
        {
            var banned = new Regex("armou?r.?stand|mannequin|dummy|effigy|weaponrack|weapon.?rack", RegexOptions.IgnoreCase);
            var props = new List<string>();
            for (int s = 0; s < D.Sections.Count; s++) for (int d = 0; d < D.Sections[s].Decor.Count; d++) if (D.Sections[s].Decor[d].Kind == "prop") props.Add(D.Sections[s].Decor[d].What);
            Assert.That(props.Count > 100, Is.True, "the props were read");
            Assert.That(props.FindAll(what => banned.IsMatch(what)), Is.Empty);
            Assert.That(AllSpawns().FindAll(spawn => banned.IsMatch(spawn.Id + " " + (spawn.Inputs?.Name ?? ""))).ConvertAll(spawn => spawn.Id), Is.Empty);
            foreach (string file in new[] { "src/levelmode/kitprops.js", "src/levelmode/kitchapel.js", "src/levelmode/stages/dunnottar.js" }) // js-for-of
            {
                string text = Regex.Replace(File.ReadAllText(Path.Combine(RepoRoot(), file)), "never a weapon rack|no armour stands", "", RegexOptions.IgnoreCase);
                Assert.That(!banned.IsMatch(text), Is.True, file + " has no such prop");
            }
        }

        [Test]
        public void LaneTheFrontGateIsHeldInFrontOfTheBridgeAndBehindIt()
        {
            List<LevelSpawnDef> front = AllSpawns().FindAll(spawn => spawn.Alarm == "front" && spawn.Role == "enemy");
            double ravineX0 = N(Extras["DN_RAVINE"]["x0"]);
            double archX = N(Extras["DN_ARCH_BAR"]["x"]);
            List<LevelSpawnDef> inFront = front.FindAll(spawn => spawn.Post[0] < ravineX0 && spawn.Perch != true);
            List<LevelSpawnDef> behind = front.FindAll(spawn => spawn.Post[0] > archX - 1 && spawn.Perch != true && spawn.Id != "gateknight");
            Func<List<LevelSpawnDef>, string, int> of = (list, preset) => list.FindAll(spawn => spawn.Preset == preset).Count;
            Assert.That(inFront.Count >= 4, Is.True, inFront.Count + " men in front of the bridge");
            Assert.That(of(inFront, "dunnottarKnight") >= 2 && of(inFront, "dunnottarGuard") >= 1 && of(inFront, "dunnottarCrossbow") >= 1, Is.True);
            Assert.That(behind.Count >= 5, Is.True, behind.Count + " men behind the bridge");
            Assert.That(of(behind, "dunnottarKnight") >= 2 && of(behind, "dunnottarCrossbow") >= 2 && of(behind, "dunnottarGuard") >= 1, Is.True);
            Assert.That(front.Count, Is.EqualTo(16));
            Assert.That(front.FindAll(spawn => spawn.Perch == true).Count, Is.EqualTo(6));
            Assert.That(front.Exists(spawn => spawn.Id == "gateknight" && spawn.Preset == "dunnottarPlateKnight"), Is.True);
            Assert.That(front.TrueForAll(spawn => spawn.Tier >= 2), Is.True, "no levy among them");
            Assert.That(inFront.TrueForAll(spawn => Math.Abs(JsMath.Cos(spawn.Facing) - 1) < 1e-9), Is.True, "they face east");
        }

        /// <summary>dunnottarlane.test.js:53 widest: the widest circle (m) that holds no obstacle round any standing place of a floor in a rectangle.</summary>
        private static double Widest(double x0, double x1, double z0, double z1, double y)
        {
            var open = new List<double[]>();
            var shut = new List<double[]>();
            for (double x = x0; x <= x1; x += 0.5)
            {
                for (double z = z0; z <= z1; z += 0.5) (Standable(Ground, x, z, y, 0.3) == null ? shut : open).Add(new[] { x, z });
            }
            double best = 0;
            for (int i = 0; i < open.Count; i++)
            {
                double nearest = double.PositiveInfinity;
                for (int j = 0; j < shut.Count; j++) nearest = Js.Min(nearest, JsMath.Hypot(shut[j][0] - open[i][0], shut[j][1] - open[i][1]));
                if (double.IsFinite(nearest)) best = Js.Max(best, nearest);
            }
            return best;
        }

        [Test]
        public void LaneTheCourtIsALaneNotAFieldAndTheShelfIsTwoLanes()
        {
            Assert.That(Widest(-1, 45, -35, 8, DnY("quad")) <= 5, Is.True, "the court");
            Assert.That(Widest(-65, -26, 37, 57, DnY("gorge")) <= 6, Is.True, "the gorge shelf, the ridge between its lanes");
            Assert.That(Widest(-127, -103, -11, 3, DnY("start")) <= 5.5, Is.True, "the start plateau");
            Assert.That(Widest(44, 59, -33, -14, DnY("quad")) <= 5, Is.True, "the keep's hall");
            Assert.That(Widest(14, 31, 39, 53, DnY("landing")) <= 4, Is.True, "the oillet gallery");
        }

        [Test]
        public void LaneTheCourtIsAWayFromTheTunnelsMouthToTheStairHouseIsTheLongWayRound()
        {
            double quad = DnY("quad");
            double[] mouth = { 17, 4.4, quad };
            double[] door = { 5.7, -1.4 };
            List<double[]> round = FindPath(Ground, mouth, door, new NavOptions { Reach = 60, MaxNodes = 200000 });
            Assert.That(round, Is.Not.Null, "a way");
            double walked = Length(round);
            Assert.That(walked > 55, Is.True, Js.ToFixed(walked, 0) + " m to walk where the straight line is " + Js.ToFixed(JsMath.Hypot(mouth[0] - door[0], mouth[1] - door[1]), 0));
            Assert.That(round.Exists(p => p[0] > 38 && p[1] > 0 && p[1] < 5), Is.True, "by the junction at the east wall");
            Assert.That(Standable(Ground, 20, 0.8, quad, 0.45), Is.Null, "the separator wall");
            List<double[]> bands = FindPath(Ground, new[] { 20, 3.6, quad }, new double[] { 20, -3.2 }, new NavOptions { Reach = 60, MaxNodes = 200000 });
            Assert.That(bands != null && Length(bands) > 40, Is.True, (bands != null ? Js.ToFixed(Length(bands), 0) : "-") + " m from a point of the south band to the point beside it in the middle band");
            foreach ((string name, double[] inside, double[] entrance) in new[] { ("the alley", new double[] { 15, -30 }, new double[] { 15, -8 }), ("the kitchen", new double[] { 7, -27 }, new double[] { 15, -26 }), ("the Lodging", new double[] { 33, -14 }, new[] { 35.6, -5 }) }) // js-for-of
                Assert.That(FindPath(Ground, new[] { entrance[0], entrance[1], quad }, inside, new NavOptions { Reach = 40, MaxNodes = 100000 }), Is.Not.Null, name + " can be entered");
            foreach (double[] p in new[] { new double[] { 25, -28 }, new double[] { 22, -17 }, new double[] { 24, -17 }, new double[] { 5, -16 }, new double[] { 41, -30 } }) // js-for-of
                Assert.That(Standable(Ground, p[0], p[1], quad, 0.45), Is.Null, Js.NumberToString(p[0]) + "," + Js.NumberToString(p[1]) + " is masonry");
        }

        [Test]
        public void LaneTheShelfIsTwoLanesPartedByARidge()
        {
            double g = DnY("gorge");
            double[] north = { -44, 44.4 };
            double[] south = { -44, 53.4 };
            List<double[]> across = FindPath(Ground, new[] { north[0], north[1], g }, south, new NavOptions { Reach = 40, MaxNodes = 100000 });
            Assert.That(across, Is.Not.Null, "they meet");
            Assert.That(Length(across) > 22, Is.True, Js.ToFixed(Length(across), 0) + " m to go from one lane to the other (9 m across the ridge)");
            Assert.That(Standable(Ground, -44, 48.8, g, 0.45), Is.Null, "the ridge");
            Assert.That(FindPath(Ground, new double[] { -58, 40, g }, new double[] { -28, 46.2 }, new NavOptions { Reach = 50, MaxNodes = 100000 }), Is.Not.Null, "to the bridge");
            Assert.That(FindPath(Ground, new double[] { -58, 40, g }, new[] { -28.2, 57.6 }, new NavOptions { Reach = 50, MaxNodes = 100000 }), Is.Not.Null, "to the stair head");
        }

        [Test]
        public void LaneTheKeepIsEnteredFromTheCourtByADoorTheTurnkeysKeyOpens()
        {
            Section quad = StageFns.SectionById(D, "quad");
            Section vault = StageFns.SectionById(D, "vault");
            Gate door = quad.Gates.Find(gate => gate.Id == "keepdoor");
            Assert.That(door, Is.Not.Null);
            Assert.That(door.Key, Is.EqualTo("keepkey"));
            Assert.That(door.At[0] > 42 && Math.Abs(door.At[2] + 22.5) < 1, Is.True, "in the east wall, in the arch");
            Assert.That(door.OpensFrom, Is.Not.Null, "opened from the court side");
            Item key = vault.Items.Find(item => item.Id == "keepkey");
            Assert.That(key != null && key.Kind == "key" && key.At[0] > 28, Is.True, "the key is at the turnkey's end of the cellar");
            Assert.That(key.Required, Is.True, "the bot takes it whatever its policy");
            Assert.That(!vault.Terrain.Exists(solid => solid.Kind == "stairs" && solid.At[0] > 36), Is.True, "no stair at the east end of the cellar");
            DataNode route = Extras["route"];
            var legs = new List<string>();
            for (int i = 0; i < route.Count; i++) legs.Add(route[i]["name"].Text());
            Assert.That(legs.IndexOf("the iron-gate stair") > legs.IndexOf("the long cellar") && legs.IndexOf("lane C to the keep's door") > legs.IndexOf("the iron-gate stair"), Is.True);
            Assert.That(Texts(Opt(route[legs.IndexOf("lane C to the keep's door")], "open")), Is.EqualTo(new[] { "keepdoor" }));
            DataNode sewer = Extras["sewerRoute"];
            bool through = false;
            for (int i = 0; i < sewer.Count; i++) through |= sewer[i]["name"].Text() == "lane C to the keep's door";
            Assert.That(through, Is.True, "the old drain's way goes through the same lane");
        }

        // ---- test/dunnottarground.test.js -------------------------------------------------------------------------------------------------

        /// <summary>dunnottarground.test.js:15 `land`: the drawn hillside (levelmode/landform.js mainlandHeight), which no lane ports.</summary>
        private static Func<double, double, double> Land() => MainlandHeight(D);

        /// <summary>dunnottarground.test.js:18 groundUnder: the highest floor or hillside at or a little above a foot at y, within `reach` of (x, z).</summary>
        private static double GroundUnder(Func<double, double, double> land, double x, double z, double y, double reach = 0)
        {
            double best = double.NegativeInfinity;
            double[][] offsets = reach > 0 ? new[] { new double[] { 0, 0 }, new[] { reach, 0 }, new[] { -reach, 0 }, new[] { 0, reach }, new[] { 0, -reach }, new[] { reach, reach }, new[] { reach, -reach }, new[] { -reach, reach }, new[] { -reach, -reach } } : new[] { new double[] { 0, 0 } };
            for (int i = 0; i < offsets.Length; i++)
            {
                double floor = Terrain.FloorAt(Ground, x + offsets[i][0], z + offsets[i][1], y + 0.6);
                if (floor > best) best = floor;
                double hill = land(x + offsets[i][0], z + offsets[i][1]);
                if (hill <= y + 0.6 && hill > best) best = hill;
            }
            return best;
        }

        private static readonly string[] Hung = { "torch", "raven", "drip", "grating", "chains", "keys", "lever", "chandelier", "banner", "votive", "shaft", "lightshaft", "privy", "flies" };

        [Test]
        public void GroundEveryPropOnTheGroundStandsOnIt() => Pending(() =>
        {
            Func<double, double, double> land = Land();
            var floating = new List<string>();
            int checkedCount = 0;
            for (int s = 0; s < D.Sections.Count; s++)
            {
                Section section = D.Sections[s];
                if (section.Id == "sewer") continue;
                for (int d = 0; d < section.Decor.Count; d++)
                {
                    Decor decor = section.Decor[d];
                    // (`decor.lift`: no decor of the stage has one; the census has no such key.)
                    if (decor.Kind != "prop" || Array.IndexOf(Hung, decor.What) >= 0) continue;
                    double x = decor.At[0], y = decor.At[1], z = decor.At[2];
                    double ground = GroundUnder(land, x, z, y);
                    checkedCount += 1;
                    bool off = decor.What == "puddle" ? Math.Abs(y - ground) > 0.45 : Math.Abs(y - ground) > 0.12 && !(y > ground && y - ground < 1.0 && Array.IndexOf(new[] { "tools", "crate", "keys", "chalice", "bucket", "skull", "candle" }, decor.What) >= 0);
                    if (off) floating.Add(section.Id + " " + decor.What + " at " + Fixed(decor.At, 2) + ": the ground is at " + Js.ToFixed(ground, 2));
                }
            }
            Assert.That(checkedCount > 150, Is.True, checkedCount + " props looked at");
            Assert.That(floating, Is.Empty);
        });

        [Test]
        public void GroundTheRocksAndCairnsOfTheMainlandStandInTheHillside() => Pending(() =>
        {
            Func<double, double, double> land = Land();
            var wrong = new List<string>();
            for (int s = 0; s < D.Sections.Count; s++)
            {
                Section section = D.Sections[s];
                if (section.Id != "cliff") continue;
                for (int d = 0; d < section.Decor.Count; d++)
                {
                    Decor decor = section.Decor[d];
                    if (decor.Kind == "outcrop")
                    {
                        for (int l = 0; l < decor.Lumps.Count; l++)
                        {
                            Lump lump = decor.Lumps[l];
                            double x = lump.At[0], y = lump.At[1], z = lump.At[2];
                            double ground = land(x, z);
                            if (y > ground + 0.05) wrong.Add(section.Id + " rock at " + Js.NumberToString(x) + "," + Js.NumberToString(z) + ": its foot " + Js.ToFixed(y, 2) + " over the ground " + Js.ToFixed(ground, 2));
                            if (y + lump.R[1] * 1.1 < ground + 0.5) wrong.Add(section.Id + " rock at " + Js.NumberToString(x) + "," + Js.NumberToString(z) + ": buried (top " + Js.ToFixed(y + lump.R[1] * 1.1, 2) + ", ground " + Js.ToFixed(ground, 2) + ")");
                        }
                    }
                    if (decor.Kind == "cairn")
                    {
                        double x = decor.At[0], y = decor.At[1], z = decor.At[2];
                        double ground = GroundUnder(land, x, z, y);
                        if (Math.Abs(y - ground) > 0.12) wrong.Add(section.Id + " cairn at " + Js.NumberToString(x) + "," + Js.NumberToString(z) + ": at " + Js.NumberToString(y) + ", the ground at " + Js.ToFixed(ground, 2));
                    }
                }
            }
            Assert.That(wrong, Is.Empty);
        });

        [Test]
        public void GroundEveryFenceRunsOnTheGroundPostByPost() => Pending(() =>
        {
            Func<double, double, double> land = Land();
            var wrong = new List<string>();
            for (int s = 0; s < D.Sections.Count; s++)
            {
                Section section = D.Sections[s];
                for (int d = 0; d < section.Decor.Count; d++)
                {
                    Decor fence = section.Decor[d];
                    if (fence.Kind != "fence") continue;
                    for (int i = 0; i + 1 < fence.Points.Count; i += 1)
                    {
                        double x0 = fence.Points[i][0], z0 = fence.Points[i][1], y0 = fence.Points[i][2];
                        double x1 = fence.Points[i + 1][0], z1 = fence.Points[i + 1][1], y1 = fence.Points[i + 1][2];
                        double length = JsMath.Hypot(x1 - x0, z1 - z0);
                        for (double step = 0; step <= length + 1e-6; step += 1.6)
                        {
                            double t = length != 0 ? step / length : 0;
                            double x = x0 + (x1 - x0) * t, z = z0 + (z1 - z0) * t, y = y0 + (y1 - y0) * t;
                            double ground = GroundUnder(land, x, z, y, 0.5);
                            if (y - ground > 0.3 || ground - y > 0.5) wrong.Add(section.Id + " fence at " + Js.ToFixed(x, 1) + "," + Js.ToFixed(z, 1) + ": at " + Js.ToFixed(y, 2) + ", the ground at " + Js.ToFixed(ground, 2));
                        }
                    }
                }
            }
            Assert.That(wrong, Is.Empty);
        });

        [Test]
        public void GroundTheStartsPlateauSitsInTheHillside() => Pending(() =>
        {
            Func<double, double, double> land = Land();
            foreach (double[] p in new[] { new double[] { -127, -4 }, new double[] { -115, 3 }, new double[] { -115, -11 }, new double[] { -127, 2 }, new double[] { -127, -10 } }) // js-for-of
            {
                double hill = land(p[0], p[1]);
                Assert.That(Math.Abs(hill - 14) < 0.6, Is.True, "the hill at " + Js.NumberToString(p[0]) + "," + Js.NumberToString(p[1]) + " is at " + Js.ToFixed(hill, 2));
            }
        });

        // ---- test/dunnottarentrances.test.js ------------------------------------------------------------------------------------------------

        [Test]
        public void EntrancesEveryDoorwayOfTheStageIsClearOfDrawnGeometry() => Pending(() =>
        {
            List<Doorway> doors = Doorways(D);
            Assert.That(doors.Count >= 30, Is.True, doors.Count + " doorways");
            foreach (string id in new[] { "cliff", "gate", "quad", "vault", "crypt", "sewer", "tower", "chapel" }) Assert.That(doors.Exists(door => door.Section == id), Is.True, id + " has doorways"); // js-for-of
            Assert.That(BlockedDoorways(D).ConvertAll(found => found.Door + " <- " + found.What), Is.Empty);
        });

        [Test]
        public void EntrancesTheCheckSeesADoorwayShut() => Pending(() =>
        {
            Def walled = Load("dunnottar");
            Section gate = walled.Sections.Find(section => section.Id == "gate");
            gate.Terrain.Add(new SectionTerrain { Kind = "wall", At = new double[] { -6, 46.2 }, Size = new[] { 0.4, 1.0 }, Yaw = 0, Bottom = 0, Top = 3, Style = "ashlar" });
            Assert.That(BlockedDoorways(walled).Exists(found => found.Door.StartsWith("gate gate door", StringComparison.Ordinal)), Is.True);
            Def holeless = Load("dunnottar");
            holeless.Landform.Holes = new List<double[]>();
            Assert.That(BlockedDoorways(holeless).Exists(found => found.Door.StartsWith("cliff door at -48.5,55.4", StringComparison.Ordinal) && found.What.Contains("hillside")), Is.True);
        });

        // ---- test/dunnottarscenery.test.js --------------------------------------------------------------------------------------------------

        private const double Body = 0.35;

        /// <summary>dunnottarscenery.test.js:22 clear: a man of radius BODY at (x, z) on the floor y is clear of every wall and face.</summary>
        private static bool Clear(double x, double z, double y)
        {
            var at = new[] { x, z };
            bool moved = Terrain.PushOut(T.Config, Ground, at, Body, y, y + 1.7, 0.35);
            return !moved || JsMath.Hypot(at[0] - x, at[1] - z) < 0.05;
        }

        /// <summary>dnPropSolid(prop), as recorded for each decor of each section (null: none, or not a prop).</summary>
        private static DataNode PropSolid(int section, int decor)
        {
            DataNode node = Extras["propSolids"][section][decor];
            return node.IsNull ? null : node;
        }

        [Test]
        public void SceneryEverySolidPropGetsASolidSmallLitterDoesNot()
        {
            var solid = new OrderedSet<string>();
            for (int s = 0; s < D.Sections.Count; s++) for (int d = 0; d < D.Sections[s].Decor.Count; d++) if (D.Sections[s].Decor[d].Kind == "prop" && PropSolid(s, d) != null) solid.Add(D.Sections[s].Decor[d].What);
            foreach (string what in new[] { "barrel", "crate", "table", "bench", "cart", "trebuchet", "ram", "brazier", "pew", "altar", "hearth", "rubbleheap", "bed" }) Assert.That(solid.Contains(what), Is.True, what + " is solid"); // js-for-of
            foreach (string what in new[] { "weapon", "bones", "straw", "planks", "puddle", "torch", "banner", "tools" }) Assert.That(!solid.Contains(what), Is.True, what + " is walked over"); // js-for-of
            int checkedCount = 0;
            for (int s = 0; s < D.Sections.Count; s++)
            {
                for (int d = 0; d < D.Sections[s].Decor.Count; d++)
                {
                    Decor prop = D.Sections[s].Decor[d];
                    if (prop.Kind != "prop" || PropSolid(s, d) == null) continue;
                    DataNode wall = PropSolid(s, d);
                    var at = new[] { prop.At[0], prop.At[2] };
                    bool moved = Terrain.PushOut(T.Config, Ground, at, Body, prop.At[1], prop.At[1] + 1.7, 0.35);
                    Assert.That(moved && JsMath.Hypot(at[0] - prop.At[0], at[1] - prop.At[2]) > 0.25, Is.True, prop.What + " at " + Join(prop.At) + " blocks a man (" + Join(Point(wall["size"])) + ")");
                    checkedCount += 1;
                }
            }
            Assert.That(checkedCount > 60, Is.True, checkedCount + " solid props");
        }

        [Test]
        public void SceneryNoPostPatrolFleePointLeverRestOrThingToTakeIsInsideAPropOrARock()
        {
            var stuck = new List<string>();
            for (int s = 0; s < D.Sections.Count; s++)
            {
                Section section = D.Sections[s];
                // (`floorAt(...) ?? rear[1]`: floorAt is never null, so the floor it gives, -Infinity or not.)
                if (section.Rear != null && !Clear(section.Rear[0], section.Rear[2], Terrain.FloorAt(Ground, section.Rear[0], section.Rear[2], section.Rear[1] + 5))) stuck.Add(section.Id + " rear point");
                for (int k = 0; k < section.Spawns.Count; k++)
                {
                    LevelSpawnDef spawn = section.Spawns[k];
                    if (spawn.Dead == true) continue;
                    if (spawn.Refuge != null && !Clear(spawn.Refuge[0], spawn.Refuge[2], Terrain.FloorAt(Ground, spawn.Refuge[0], spawn.Refuge[2], spawn.Refuge[1] + 1))) stuck.Add(spawn.Id + " refuge");
                    if (!Clear(spawn.Post[0], spawn.Post[2], spawn.Post[1])) stuck.Add(spawn.Id + " post");
                    List<double[]> path = spawn.Patrol ?? new List<double[]>();
                    for (int i = 0; i + 1 < path.Count; i += 1)
                    {
                        double x0 = path[i][0], z0 = path[i][1], x1 = path[i + 1][0], z1 = path[i + 1][1];
                        double length = JsMath.Hypot(x1 - x0, z1 - z0);
                        for (double step = 0; step <= length; step += 0.4)
                        {
                            double t = length != 0 ? step / length : 0;
                            if (!Clear(x0 + (x1 - x0) * t, z0 + (z1 - z0) * t, spawn.Post[1]))
                            {
                                stuck.Add(spawn.Id + " patrol " + i + " at " + Js.ToFixed(x0 + (x1 - x0) * t, 1) + "," + Js.ToFixed(z0 + (z1 - z0) * t, 1));
                                break;
                            }
                        }
                    }
                }
                Func<double[], bool> reachable = at =>
                {
                    for (double r = 0; r <= 1.3; r += 0.2)
                    {
                        for (int k = 0; k < (r == 0 ? 1 : 16); k += 1)
                        {
                            double angle = (double)k / 16 * Math.PI * 2;
                            if (Clear(at[0] + JsMath.Cos(angle) * r, at[2] + JsMath.Sin(angle) * r, at[1])) return true;
                        }
                    }
                    return false;
                };
                for (int i = 0; i < section.Items.Count; i++) if (!reachable(section.Items[i].At)) stuck.Add("item " + section.Items[i].Id);
                for (int i = 0; i < section.Levers.Count; i++) if (!reachable(section.Levers[i].At)) stuck.Add("lever " + section.Levers[i].Id);
                for (int i = 0; i < section.Gates.Count; i++) if (!reachable(section.Gates[i].At)) stuck.Add("gate " + section.Gates[i].Id);
                if (section.Rest != null && !reachable(section.Rest.At)) stuck.Add("rest " + section.Rest.Id);
            }
            Assert.That(stuck, Is.Empty);
        }

        /// <summary>dunnottarscenery.test.js:91 drawnBlock: a wall run's masonry (not its openings) or a barrel vault's soffit lower than his head at (x, y, z).</summary>
        private static string DrawnBlock(double x, double y, double z)
        {
            string where = Js.ToFixed(x, 1) + "," + Js.ToFixed(y, 1) + "," + Js.ToFixed(z, 1);
            for (int s = 0; s < D.Sections.Count; s++)
            {
                Section section = D.Sections[s];
                for (int d = 0; d < section.Decor.Count; d++)
                {
                    Decor decor = section.Decor[d];
                    if (decor.Kind == "run")
                    {
                        double dx = decor.B[0] - decor.A[0];
                        double dz = decor.B[1] - decor.A[1];
                        double length = JsMath.Hypot(dx, dz);
                        double sAlong = ((x - decor.A[0]) * dx + (z - decor.A[1]) * dz) / length;
                        double t = (-(x - decor.A[0]) * dz + (z - decor.A[1]) * dx) / length;
                        if (sAlong < 0 || sAlong > length || Math.Abs(t) > decor.Thick.Value / 2 + 0.1) continue;
                        foreach (double height in new[] { y + 0.2, y + 0.9, y + 1.6 }) // js-for-of
                        {
                            if (height < decor.Y0.Value || height > decor.Y1.Value) continue;
                            bool open = decor.Openings != null && decor.Openings.Exists(o => o.Solid != true && Math.Abs(sAlong - o.At) < o.Width / 2 + 0.02 && height >= o.Sill - 0.2 && height <= o.Top + 0.05);
                            if (!open) return section.Id + " wall " + Join(decor.A) + "->" + Join(decor.B) + " at " + where;
                        }
                    }
                    else if (decor.Kind == "vault")
                    {
                        double dx = decor.B[0] - decor.A[0];
                        double dz = decor.B[1] - decor.A[1];
                        double length = JsMath.Hypot(dx, dz);
                        double sAlong = ((x - decor.A[0]) * dx + (z - decor.A[1]) * dz) / length;
                        double t = (-(x - decor.A[0]) * dz + (z - decor.A[1]) * dx) / length / (decor.Width.Value / 2);
                        if (sAlong < 0 || sAlong > length || Math.Abs(t) > 1) continue;
                        double spring = decor.A[2] + (decor.B[2] - decor.A[2]) * sAlong / length;
                        double soffit = spring + decor.Crown.Value * Math.Sqrt(Js.Max(0, 1 - t * t));
                        if (y + 1.8 > soffit + 0.3 && y < spring) return section.Id + " vault " + Join(decor.A) + " soffit " + Js.ToFixed(soffit, 2) + " at " + where;
                    }
                }
            }
            return null;
        }

        [Test]
        public void SceneryAlongTheWholeRouteNoDrawnWallOrVaultStandsAcrossTheWay() => Pending(() =>
        {
            World w = StageWorld(D, Presets.Preset("forger"), 7);
            Fighter me = w.Fighters[0];
            var seen = new OrderedSet<string>();
            var offences = new List<string>();
            int tick = 0;
            DataNode route = Extras["route"];
            for (int l = 0; l < route.Count; l++)
            {
                DataNode leg = route[l];
                foreach (string id in Texts(Opt(leg, "open"))) StageFns.SetMechanism(w, id, "open"); // js-for-of
                Walk(w, me, Points(leg["points"]), seconds: 260, think: Quiet, each: (current, fighter) =>
                {
                    tick += 1;
                    if (tick % 15 != 0) return;
                    double[] h = HipsAt(me);
                    double y = me.X[P.Pelvis * 3 + 1] - 1.0;
                    string hit = DrawnBlock(h[0], y, h[1]);
                    if (hit != null && !seen.Contains(hit))
                    {
                        seen.Add(hit);
                        offences.Add(hit);
                    }
                });
            }
            Assert.That(offences, Is.Empty);
        });

        [Test]
        public void SceneryTheOutdoorPathIsNarrowAndStillWideEnoughToFightOn()
        {
            double path = N(Extras["DN_PATH"]);
            Assert.That(path <= 3.6 && path - 0.3 >= 2.2, Is.True, Js.NumberToString(path) + " m wide");
            Section cliff = D.Sections.Find(section => section.Id == "cliff");
            List<SectionTerrain> legs = cliff.Terrain.FindAll(solid => !string.IsNullOrEmpty(solid.Id) && Regex.IsMatch(solid.Id, "^leg[0-9]$"));
            Assert.That(legs.Count, Is.EqualTo(3));
            foreach (SectionTerrain leg in legs) Assert.That(leg.Size[1] <= 3.6, Is.True, leg.Id + " is " + Js.NumberToString(leg.Size[1]) + " m wide"); // js-for-of
        }

        [Test]
        public void SceneryTheCastleIsHiddenFromTheCliffPathByRockThatIsSolid()
        {
            Section cliff = D.Sections.Find(section => section.Id == "cliff");
            var crags = new List<Lump>();
            for (int d = 0; d < cliff.Decor.Count; d++) if (cliff.Decor[d].Kind == "outcrop") crags.AddRange(cliff.Decor[d].Lumps);
            Assert.That(crags.Count >= 20, Is.True, crags.Count + " rocks");
            foreach (Lump lump in crags) // js-for-of
            {
                var at = new[] { lump.At[0], lump.At[2] };
                bool moved = Terrain.PushOut(T.Config, Ground, at, Body, lump.At[1] + 0.2, lump.At[1] + 1.0, 0.35);
                Assert.That(moved && JsMath.Hypot(at[0] - lump.At[0], at[1] - lump.At[2]) > 0.2, Is.True, "rock at " + Join(lump.At) + " is solid");
            }
        }

        [Test]
        public void SceneryAlongEveryBranchOfTheVaultNoDrawnWallOrVaultStandsAcrossTheWay() => Pending(() =>
        {
            var offences = new List<string>();
            DataNode branches = Extras["branches"];
            for (int b = 0; b < branches.Count; b++)
            {
                DataNode branch = branches[b];
                World w = StageWorld(D, Presets.Preset("forger"), 9);
                Fighter me = w.Fighters[0];
                double[] start = Point(branch["start"]);
                Fighters.PlaceOnFloor(me, start[0], start[2], start[1], N(branch["facing"]));
                foreach (string id in Texts(Opt(branch, "open"))) StageFns.SetMechanism(w, id, "open"); // js-for-of
                StageFns.UpdateStage(w, true);
                int tick = 0;
                var seen = new OrderedSet<string>();
                string name = branch["name"].Text();
                Walk(w, me, Points(branch["points"]), seconds: 200, think: Quiet, each: (current, fighter) =>
                {
                    tick += 1;
                    if (tick % 15 != 0) return;
                    double[] h = HipsAt(me);
                    double y = me.X[P.Pelvis * 3 + 1] - 1.0;
                    string hit = DrawnBlock(h[0], y, h[1]);
                    if (hit != null && !seen.Contains(hit))
                    {
                        seen.Add(hit);
                        offences.Add(name + ": " + hit);
                    }
                });
            }
            Assert.That(offences, Is.Empty);
        });

        // ---- test/dunnottar.test.js ---------------------------------------------------------------------------------------------------------

        private static Def Stages(string key) => throw new NotPortedException("levelmode/stages.js STAGES['" + key + "'] (B3-T: the stage registry)");

        private static World CreateLevelWorld(Def stage, BodyInputs inputs, uint seed) => throw new NotPortedException("levelmode/level.js createLevelWorld (B3-L4a)");

        private static List<Fighter> ComradesOf(World world) => throw new NotPortedException("levelmode/team.js comradesOf (B3-L4a)");

        private static List<object> TeamStatus(World world) => throw new NotPortedException("levelmode/team.js teamStatus (B3-L4a)");

        private static Def DunnottarWithTeam() => throw new NotPortedException("levelmode/stages/dunnottar.js dunnottarWithTeam (B3-T)");

        [Test]
        public void DunnottarRegisteredSoundTenSectionsWithTheCastTheSpecCallsFor() => Pending(() =>
        {
            Assert.That(Stages("dunnottar"), Is.SameAs(D));
            Assert.That(StageFns.CheckStage(T, D, Presets), Is.Empty);
            Assert.That(AllIds(D), Is.EqualTo(new[] { "cliff", "gate", "ascent", "quad", "vault", "crypt", "sewer", "tower", "chapel", "cell" }));
            List<LevelSpawnDef> spawns = AllSpawns();
            List<LevelSpawnDef> enemies = spawns.FindAll(spawn => (spawn.Role == "enemy" || spawn.Role == "boss") && spawn.Dead != true && string.IsNullOrEmpty(spawn.Hold));
            Assert.That(spawns.FindAll(spawn => spawn.Hold == "horde").Count, Is.EqualTo(36), "the horde in the chapel");
            Assert.That(spawns.FindAll(spawn => spawn.Hold == "epilogue").Count, Is.EqualTo(12), "the epilogue's men in the drain");
            Assert.That(enemies.Count >= 39 && enemies.Count <= 45, Is.True, enemies.Count + " enemies");
            List<LevelSpawnDef> front = enemies.FindAll(spawn => spawn.Alarm == "front");
            var ids = front.ConvertAll(spawn => spawn.Id);
            Js.StableSort(ids, (a, b) => string.CompareOrdinal(a, b));
            var expected = new List<string> { "archer1", "archer2", "archer3", "archer4", "archer5", "archer6", "bridgeguard1", "bridgeguard2", "bridgelevy", "forecourtbow1", "forecourtbow2", "frontcrossbow", "frontguard", "frontknight1", "frontknight2", "gateknight" };
            Js.StableSort(expected, (a, b) => string.CompareOrdinal(a, b));
            Assert.That(ids, Is.EqualTo(expected));
            Assert.That(front.FindAll(spawn => spawn.Preset == "dunnottarArcher").TrueForAll(spawn => spawn.Perch == true && spawn.Post[1] > 6), Is.True);
            Assert.That(spawns.FindAll(spawn => spawn.Role == "prisoner").Count, Is.EqualTo(7));
            Assert.That(spawns.Exists(spawn => spawn.Role == "boss" && spawn.Preset == "vaelen"), Is.True);
            Assert.That(D.Sections.FindAll(section => section.Rest != null).ConvertAll(section => section.Rest.Id), Is.EqualTo(new[] { "rest1", "rest2", "rest2b", "restdrain", "rest3" }));
            var mechanisms = StageFns.MechanismsOf(D).ConvertAll(m => m.Id);
            Js.StableSort(mechanisms, (a, b) => string.CompareOrdinal(a, b));
            var wanted = new List<string> { "archbar", "cesspooleast", "cesspoolwest", "chapelgate", "chapelportcullis", "cliffgate", "celldoor", "cryptgate", "innerdoor", "irongate", "keepdoor", "ladder1" };
            Js.StableSort(wanted, (a, b) => string.CompareOrdinal(a, b));
            Assert.That(mechanisms, Is.EqualTo(wanted));
            var items = new List<Item>();
            for (int s = 0; s < D.Sections.Count; s++) items.AddRange(D.Sections[s].Items);
            var notes = items.FindAll(item => item.Kind == "note").ConvertAll(item => item.Note);
            Js.StableSort(notes, (a, b) => string.CompareOrdinal(a, b));
            Assert.That(notes, Is.EqualTo(new[] { "bridge", "cellar", "drain", "ledger", "order", "powder", "seagate", "servant", "soldier", "warden" }));
            var keys = items.FindAll(item => item.Kind == "key").ConvertAll(item => item.Id);
            Js.StableSort(keys, (a, b) => string.CompareOrdinal(a, b));
            Assert.That(keys, Is.EqualTo(new[] { "cellkey", "keepkey" }));
        });

        [Test]
        public void DunnottarTheOperativeGoesAlone() => Pending(() =>
        {
            // (`spawn.team`: no spawn of the stage has one; the census has no such key.)
            Assert.That(AllSpawns().FindAll(spawn => spawn.Role == "ally").ConvertAll(spawn => spawn.Id), Is.Empty);
            World w = CreateLevelWorld(D, Presets.Preset("forger"), 3);
            Assert.That(ComradesOf(w), Is.Empty);
            Assert.That(TeamStatus(w), Is.Empty);
            foreach (string id in new[] { "miner", "captive" }) // js-for-of
            {
                Assert.That(LevelAdapter.LevelFreePrisoner(w, id), Is.True, id + " is let out");
                Fighter man = w.Fighters.Find(fighter => fighter.Spawn?.Id == id);
                Assert.That(man.Corner, Is.EqualTo("grey"), id + " does not take a side");
            }
            Assert.That(ComradesOf(w), Is.Empty, "and nobody follows him");
            Assert.That(ComradesOf(CreateLevelWorld(DunnottarWithTeam(), Presets.Preset("forger"), 3)).ConvertAll(fighter => fighter.Spawn.Id), Is.EqualTo(Texts(Extras["team"])));
        });

        [Test]
        public void DunnottarEverySpawnItemLeverAndRestStandsInsideItsOwnSectionOnAFloor() => Pending(() =>
        {
            World w = DnWorld();
            var lost = new List<string>();
            for (int s = 0; s < D.Sections.Count; s++)
            {
                Section section = D.Sections[s];
                Func<double[], bool> inside = at => StageFns.RegionContains(section.Bounds, at[0], at[2], at[1] + 0.9);
                var ones = new List<(string Id, double[] At)>();
                for (int i = 0; i < section.Spawns.Count; i++) ones.Add((section.Spawns[i].Id, section.Spawns[i].Post));
                for (int i = 0; i < section.Items.Count; i++) ones.Add((section.Items[i].Id, section.Items[i].At));
                for (int i = 0; i < section.Levers.Count; i++) ones.Add((section.Levers[i].Id, section.Levers[i].At));
                if (section.Rest != null) ones.Add((section.Rest.Id, section.Rest.At));
                for (int i = 0; i < ones.Count; i++) if (!inside(ones[i].At)) lost.Add(ones[i].Id + " [" + Join(ones[i].At) + "] is outside " + section.Id);
            }
            Assert.That(lost, Is.Empty);
            for (int i = 0; i < w.Fighters.Count; i++) Assert.That(PelvisY(w.Fighters[i]) > DnY("sea") + 1, Is.True, (w.Fighters[i].Spawn?.Id ?? "player") + " at " + PelvisY(w.Fighters[i]));
        });

        [Test]
        public void DunnottarAWalkerGoesTheWholeWayCliffPathToChapelThroughEveryPortal() => Pending(() =>
        {
            World w = DnWorld();
            Fighter me = w.Fighters[0];
            var seen = new OrderedSet<string>();
            foreach (string id in w.Stage.Active) seen.Add(id); // js-for-of
            double last = 0;
            DataNode route = Extras["route"];
            for (int l = 0; l < route.Count; l++)
            {
                DataNode leg = route[l];
                foreach (string id in Texts(Opt(leg, "open"))) StageFns.SetMechanism(w, id, "open"); // js-for-of
                List<double[]> points = Points(leg["points"]);
                WalkResult result = Walk(w, me, points, seconds: 260, think: Quiet, each: (current, fighter) => { foreach (string id in w.Stage.Active) seen.Add(id); }); // js-for-of
                Assert.That(result.Reached, Is.EqualTo(points.Count), leg["name"].Text() + ": stuck at waypoint " + result.Reached + " near " + (result.StuckAt != null ? Fixed(result.StuckAt, 1) : ""));
                Assert.That(w.Stage.Active.Contains(leg["to"].Text()), Is.True, leg["name"].Text() + ": " + leg["to"].Text() + " is active at the end of it (" + string.Join(",", w.Stage.Active) + ")");
                last = w.Time;
            }
            Assert.That(last > 300, Is.True, "the route takes a while (" + Js.ToFixed(last, 0) + " s)");
            foreach (Section section in D.Sections.FindAll(entry => Array.IndexOf(new[] { "cell", "crypt", "sewer" }, entry.Id) < 0)) Assert.That(seen.Contains(section.Id), Is.True, section.Id + " was active"); // js-for-of
            Assert.That(PelvisY(me) > DnY("ladderRoom"), Is.True, "he is in the chapel, on his feet");
        });

        [Test]
        public void DunnottarTheShortcutsAndDoorsBlockWhileShutAndLetAManThroughWhenOpen() => Pending(() =>
        {
            DataNode shortcuts = Extras["shortcuts"];
            for (int k = 0; k < shortcuts.Count; k++)
            {
                DataNode shortcut = shortcuts[k];
                string mechanism = shortcut["mechanism"].Text();
                if (mechanism == "innerdoor") continue;
                string open = Opt(shortcut, "state")?.Text() ?? "open";
                double[] start = Point(shortcut["start"]);
                List<double[]> points = Points(shortcut["points"]);
                Func<string, uint, WalkResult> attempt = (state, seed) =>
                {
                    World w = DnWorld(seed);
                    Fighter me = w.Fighters[0];
                    Fighters.PlaceOnFloor(me, start[0], start[2], start[1], N(shortcut["facing"]));
                    if (state != null) StageFns.SetMechanism(w, mechanism, state);
                    StageFns.UpdateStage(w, true);
                    return Walk(w, me, points, seconds: 40, think: Quiet);
                };
                WalkResult through = attempt(open, 12);
                foreach (uint seed in new uint[] { 13, 14, 15 }) if (through.Reached < points.Count) through = attempt(open, seed); // js-for-of
                Assert.That(through.Reached, Is.EqualTo(points.Count), shortcut["name"].Text() + " open: stuck near " + (through.StuckAt != null ? Fixed(through.StuckAt, 1) : ""));
                DataNode blocked = Opt(shortcut, "blockedWhenClosed");
                if (blocked != null && blocked.IsBool && blocked.Bool())
                {
                    WalkResult shut = attempt(null, 12);
                    Assert.That(shut.Reached < points.Count, Is.True, shortcut["name"].Text() + " shut: he walked through it");
                }
            }
        });

        [Test]
        public void DunnottarTheSectionsThatHoldThePlayerAtEachRestAndShortcutAreTheOnesThatShould()
        {
            foreach (Section section in D.Sections.FindAll(entry => entry.Rest != null)) // js-for-of
            {
                double[] at = section.Rest.At;
                Assert.That(StageFns.ActiveSections(D, new[] { at[0], at[1] + 0.9, at[2] }).Contains(section.Id), Is.True, section.Rest.Id);
            }
        }

        /// <summary>dunnottar.test.js:136 CLIFFS: the places a man may step off into nothing.</summary>
        private static bool Allowed(Edge e)
        {
            double ravineX0 = N(Extras["DN_RAVINE"]["x0"]);
            DataNode cesspool = Extras["DN_CESSPOOL"];
            double[] cesspoolAt = Point(cesspool["at"]);
            double radius = N(cesspool["radius"]), rim = N(cesspool["rim"]);
            Func<Edge, bool>[] cliffs =
            {
                c => c.Floor < 0.5 && (c.At[1] >= 55 || c.At[0] <= -63),
                c => Math.Abs(c.Floor) < 0.5 && c.At[0] >= ravineX0 - 1 && c.At[0] <= ravineX0 + 0.5 && c.At[1] > 38 && c.At[1] < 56,
                c => c.At[1] <= -38 && c.Floor > 17,
                c => c.At[0] >= 5 && c.At[0] <= 9 && c.At[1] > -34 && c.At[1] < -33 && c.Floor > 17,
                c => c.At[1] == -34 && c.At[0] > 12 && c.At[0] < 19 && c.Floor > 12 && c.Floor < 13,
                c => c.At[0] >= 12.5 && c.At[0] <= 16.5 && c.At[1] > -34 && c.At[1] < -26 && c.Floor > 12 && c.Floor < 18,
                c => JsMath.Hypot(c.At[0] - cesspoolAt[0], c.At[1] - cesspoolAt[2]) < radius + 0.6 && Math.Abs(c.Floor - rim) < 0.3,
            };
            for (int i = 0; i < cliffs.Length; i++) if (cliffs[i](e)) return true;
            return false;
        }

        [Test]
        public void DunnottarAManCanWalkOffTheMapOnlyWhereThereIsACliff()
        {
            var seals = new OrderedSet<string> { "cesspooleast", "cesspoolwest", "chapelportcullis" };
            List<StageMechanism> all = StageFns.MechanismsOf(D);
            foreach (string open in new[] { "false", "true", "sealed" }) // js-for-of
            {
                var states = new OrderedMap<string, string>();
                for (int i = 0; i < all.Count; i++)
                {
                    StageMechanism m = all[i];
                    states[m.Id] = open == "sealed" ? (seals.Contains(m.Id) ? "closed" : m.State) : open == "true" ? (m.HasState("open") ? "open" : OtherState(m)) : m.State;
                }
                TerrainData terrain = StageFns.StageTerrain(T.Config, D, AllIds(D), states);
                Flood flood = FloodFill(terrain, D.Start.At);
                Assert.That(!flood.Truncated, Is.True);
                if (open != "sealed") Assert.That(flood.Standing > (open == "true" ? 22500 : 17300), Is.True, flood.Standing + " places to stand");
                List<Edge> stray = flood.Edges.FindAll(edge => !Allowed(edge));
                Assert.That(stray.ConvertAll(edge => Fixed(edge.At, 1) + " at " + Js.ToFixed(edge.Floor, 2)), Is.Empty, "open " + open);
            }
        }

        /// <summary>`Object.keys(mechanism.states).find((state) => state !== mechanism.state)`.</summary>
        private static string OtherState(StageMechanism m)
        {
            List<string> keys = StateKeys(m);
            for (int i = 0; i < keys.Count; i++) if (keys[i] != m.State) return keys[i];
            return null;
        }

        [Test]
        public void DunnottarTheVaultBranchesCanBeWalked() => Pending(() =>
        {
            DataNode branches = Extras["branches"];
            for (int b = 0; b < branches.Count; b++)
            {
                DataNode branch = branches[b];
                World w = DnWorld(11);
                Fighter me = w.Fighters[0];
                double[] start = Point(branch["start"]);
                Fighters.PlaceOnFloor(me, start[0], start[2], start[1], N(branch["facing"]));
                foreach (string id in Texts(Opt(branch, "open"))) StageFns.SetMechanism(w, id, "open"); // js-for-of
                StageFns.UpdateStage(w, true);
                var seen = new OrderedSet<string>();
                foreach (string id in w.Stage.Active) seen.Add(id); // js-for-of
                List<double[]> points = Points(branch["points"]);
                WalkResult result = Walk(w, me, points, seconds: 200, think: Quiet, each: (current, fighter) => { foreach (string id in w.Stage.Active) seen.Add(id); }); // js-for-of
                string name = branch["name"].Text();
                Assert.That(result.Reached, Is.EqualTo(points.Count), name + ": stuck near " + (result.StuckAt != null ? Fixed(result.StuckAt, 1) : ""));
                Assert.That(w.Stage.Active.Contains(branch["to"].Text()), Is.True, name + ": " + branch["to"].Text() + " is active at the end (" + string.Join(",", w.Stage.Active) + ")");
                foreach (string id in Texts(Opt(branch, "seen"))) Assert.That(seen.Contains(id), Is.True, name + ": " + id + " woke along it"); // js-for-of
                Assert.That(PelvisY(me) > 0, Is.True, name + ": on his feet");
            }
        });

        [Test]
        public void DunnottarTheCryptSleepsUntilHeIsOnTheWellShaftOrAtTheStairFromTheSeaGate() => Pending(() =>
        {
            World w = DnWorld(5);
            Fighter me = w.Fighters[0];
            Fighters.PlaceOnFloor(me, 20, -22.5, DnY("vault"), 0);
            StageFns.UpdateStage(w, true);
            Assert.That(!w.Stage.Active.Contains("crypt"), Is.True, "the cellar does not wake the crypt (" + string.Join(",", w.Stage.Active) + ")");
            List<Fighter> men = w.Fighters.FindAll(fighter => Array.IndexOf(new[] { "crypt1", "cryptwarden", "gatewarden" }, fighter.Spawn?.Id) >= 0);
            Assert.That(men.Count, Is.EqualTo(3));
            Assert.That(men.TrueForAll(fighter => fighter.Dormant == true), Is.True, "its men are asleep");
            Fighters.PlaceOnFloor(me, 27.2, -29.6, DnY("vault"), 0);
            StageFns.UpdateStage(w, true);
            Assert.That(w.Stage.Active.Contains("crypt"), Is.True, "on the landing of the well shaft the crypt wakes");
            Assert.That(men.TrueForAll(fighter => fighter.Dormant != true), Is.True, "its men are awake");
            Fighters.PlaceOnFloor(me, 16, -24.4, DnY("crypt"), 0);
            StageFns.UpdateStage(w, true);
            Assert.That(w.Stage.Active.Contains("crypt"), Is.True, "down in the gallery the crypt is the section (" + string.Join(",", w.Stage.Active) + ")");
        });

        [Test]
        public void DunnottarTheHeavyDoorOnTheStairUpFromTheSeaGateIsShut() => Pending(() =>
        {
            World w = DnWorld(6);
            Assert.That(w.Stage.Mechanisms["cryptgate"], Is.EqualTo("closed"));
            var levers = new List<Lever>();
            for (int s = 0; s < D.Sections.Count; s++) levers.AddRange(D.Sections[s].Levers);
            Assert.That(!levers.Exists(lever => lever.Target == "cryptgate"), Is.True, "no lever works it");
            Assert.That(StageFns.PullLever(w, "seagatelever"), Is.False, "the sea-gate lever is no more");
            Gate gate = null;
            for (int s = 0; s < D.Sections.Count && gate == null; s++) gate = D.Sections[s].Gates.Find(entry => entry.Id == "cryptgate");
            Assert.That(gate.OpensFrom == null && string.IsNullOrEmpty(gate.Key), Is.True, "nor is it opened by hand or with a key");
            Assert.That(w.Stage.Mechanisms["cryptgate"], Is.EqualTo("closed"));
        });
    }
}
