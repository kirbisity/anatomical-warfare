// Slice B3-L2: the goldens of levelmode/stage.js, water.js and the level harness on recorded stage defs (Tools~/probes-b3-l2.mjs, goldens.json),
// by value, every number by its float64 bits: regionContains and activeSections over a grid of each stage at the heights of its floors,
// interiorAt, mechanismsOf, checkStage (sound and broken stages), activeSolids and stageTerrain (with floorAt on the grid) in the start states and
// with every mechanism turned, the water functions (stageWaters, waterAt, stenchAt, the ripples, waterSources over 90 frames), the harness's
// findPath, standable, floodFill, stairsOfStage and doorways; and a stage world with no awareness (createStageWorld, `awareness: false`) stepped
// through updateStage, setMechanism and pullLever.
using System;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Game;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.LevelHarness;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class StageGoldenTests
    {
        private static DataNode G => Goldens;

        private static readonly string[] Names = { "testyard", "dunnottar" };

        private static Def StageOf(string name) => name == "testyard" ? Testyard : Dunnottar;

        private static double Dbl(DataNode node) => SimFiles.Double(node);

        private static bool SameBits(double got, DataNode want) => SimFiles.Canonical(got) == SimFiles.Bits(want);

        private static string Bits(double x) => Js.NumberToString(x) + " " + SimFiles.Canonical(x).ToString("x16");

        private static List<string> Texts(DataNode node)
        {
            var list = new List<string>();
            for (int i = 0; i < node.Count; i++) list.Add(node[i].Text());
            return list;
        }

        private static string OrNull(DataNode node) => node.IsNull ? null : node.Text();

        /// <summary>Collects what differs (the first few, with a count), so that one assertion says where a golden and the port part.</summary>
        private sealed class Diffs
        {
            private readonly List<string> _first = new List<string>();
            private int _count;

            public void Check(bool same, string what)
            {
                if (same) return;
                _count += 1;
                if (_first.Count < 12) _first.Add(what);
            }

            public void Done(string what) => Assert.That(_count, Is.EqualTo(0), what + ": " + _count + " differ: " + string.Join(" | ", _first));
        }

        private static bool SameList(List<string> got, DataNode want)
        {
            if (got.Count != want.Count) return false;
            for (int i = 0; i < got.Count; i++) if (got[i] != want[i].Text()) return false;
            return true;
        }

        private static bool SamePoint(double[] got, DataNode want)
        {
            if (got.Length != want.Count) return false;
            for (int i = 0; i < got.Length; i++) if (!SameBits(got[i], want[i])) return false;
            return true;
        }

        private static OrderedMap<string, string> StatesOf(DataNode node)
        {
            var states = new OrderedMap<string, string>();
            foreach (KeyValuePair<string, DataNode> pair in node.Members) states[pair.Key] = pair.Value.Text(); // js-for-of
            return states;
        }

        private static List<string> AllIds(Def stage)
        {
            var ids = new List<string>();
            for (int i = 0; i < stage.Sections.Count; i++) ids.Add(stage.Sections[i].Id);
            return ids;
        }

        private static OrderedMap<string, string> StartStates(Def stage)
        {
            var states = new OrderedMap<string, string>();
            foreach (StageMechanism m in StageFns.MechanismsOf(stage)) states[m.Id] = m.State; // js-for-of
            return states;
        }

        private static T Shallow<T>(T value) => (T)typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(value, null);

        // ---- regions, sections, interiors -------------------------------------------------------------------------------------------------

        [Test]
        public void ActiveSectionsOverEachStagesGrid()
        {
            foreach (string name in Names) // js-for-of
            {
                Def stage = StageOf(name);
                DataNode heights = G["active"][name]["heights"];
                DataNode rows = G["active"][name]["rows"];
                var diffs = new Diffs();
                for (int r = 0; r < rows.Count; r++)
                {
                    double x = Dbl(rows[r][0]), z = Dbl(rows[r][1]);
                    List<string> flat = StageFns.ActiveSections(stage, new[] { x, z });
                    diffs.Check(SameList(flat, rows[r][2]), x + "," + z + ": " + string.Join(",", flat));
                    for (int h = 0; h < heights.Count; h++)
                    {
                        List<string> got = StageFns.ActiveSections(stage, new[] { x, Dbl(heights[h]), z });
                        diffs.Check(SameList(got, rows[r][3 + h]), x + "," + Dbl(heights[h]) + "," + z + ": " + string.Join(",", got));
                    }
                }
                Assert.That(rows.Count, Is.GreaterThan(100));
                diffs.Done(name + " activeSections");
            }
        }

        [Test]
        public void RegionContainsOnEveryBoundsAndPortalAreaOverEachStagesGrid()
        {
            foreach (string name in Names) // js-for-of
            {
                Def stage = StageOf(name);
                var regions = new List<object>();
                for (int s = 0; s < stage.Sections.Count; s++)
                {
                    regions.Add(stage.Sections[s].Bounds);
                    for (int p = 0; p < stage.Sections[s].Portals.Count; p++) regions.Add(stage.Sections[s].Portals[p].Area);
                }
                DataNode heights = G["active"][name]["heights"];
                DataNode rows = G["active"][name]["rows"];
                DataNode want = G["regions"][name];
                var diffs = new Diffs();
                for (int r = 0; r < rows.Count; r++)
                {
                    double x = Dbl(rows[r][0]), z = Dbl(rows[r][1]);
                    for (int h = -1; h < heights.Count; h++)
                    {
                        var got = new System.Text.StringBuilder();
                        for (int k = 0; k < regions.Count; k++) got.Append(StageFns.RegionContains(regions[k], x, z, h < 0 ? (double?)null : Dbl(heights[h])) ? '1' : '0');
                        diffs.Check(got.ToString() == want[r][h + 1].Text(), x + "," + z + " height " + h + ": " + got + " for " + want[r][h + 1].Text());
                    }
                }
                diffs.Done(name + " regionContains");
            }
        }

        [Test]
        public void RegionContainsOnRegionsMadeInCode()
        {
            var made = new List<StageRegion>
            {
                new StageRegion { At = new double[] { 0, 0 }, Size = new double[] { 4, 2 }, Yaw = Math.PI / 2 },
                new StageRegion { Polygon = new List<double[]> { new double[] { 0, 0 }, new double[] { 10, 0 }, new double[] { 0, 10 } } },
                new StageRegion { At = new double[] { 0, 0 }, Size = new double[] { 10, 10 }, Y = new double[] { -4, 1 } },
                new StageRegion { At = new double[] { 1, -2 }, Size = new double[] { 6, 3 }, Yaw = 0.7, Y = new double[] { 0, 2 } },
                new StageRegion { Polygon = new List<double[]> { new double[] { -3, -3 }, new double[] { 4, -1 }, new double[] { 6, 5 }, new double[] { 0, 7 }, new double[] { -4, 2 } }, Y = new double[] { -1, 1 } },
            };
            DataNode rows = G["made"]["rows"];
            var diffs = new Diffs();
            for (int r = 0; r < rows.Count; r++)
            {
                double x = Dbl(rows[r][0]), z = Dbl(rows[r][1]);
                for (int c = 0; c < 3; c++)
                {
                    double? y = c == 0 ? (double?)null : c == 1 ? 0.5 : 3;
                    var got = new System.Text.StringBuilder();
                    for (int k = 0; k < made.Count; k++) got.Append(StageFns.RegionContains(made[k], x, z, y) ? '1' : '0');
                    diffs.Check(got.ToString() == rows[r][2 + c].Text(), x + "," + z + " y " + y + ": " + got);
                }
                bool union = StageFns.RegionContains(made.GetRange(0, 2), x, z);
                diffs.Check((union ? 1 : 0) == rows[r][5].Int(), x + "," + z + " union");
            }
            Assert.That(rows.Count, Is.GreaterThan(500));
            diffs.Done("made regions");
        }

        [Test]
        public void InteriorAtOverDunnottarsGrid()
        {
            Def stage = Dunnottar;
            DataNode heights = G["active"]["dunnottar"]["heights"];
            DataNode rows = G["active"]["dunnottar"]["rows"];
            DataNode want = G["interior"]["dunnottar"];
            var diffs = new Diffs();
            int found = 0;
            for (int r = 0; r < rows.Count; r++)
            {
                double x = Dbl(rows[r][0]), z = Dbl(rows[r][1]);
                for (int h = 0; h < heights.Count; h++)
                {
                    object spec = StageFns.InteriorAt(stage, x, Dbl(heights[h]), z);
                    string got = null;
                    if (spec != null)
                    {
                        // (The module shares one spec between rooms, and a room's with a section's; the recorded def does not: the golden's label
                        // is the first room holding the same object, which `interiorGroups` gives for each room and section.)
                        int room = stage.Interiors == null ? -1 : stage.Interiors.FindIndex(entry => ReferenceEquals(entry.Spec, spec));
                        if (room >= 0) got = "room " + G["interiorGroups"]["rooms"][room].Int();
                        else
                        {
                            int section = stage.Sections.FindIndex(entry => ReferenceEquals(entry.Interior, spec));
                            DataNode shared = G["interiorGroups"]["sections"][section];
                            got = !shared.IsNull && shared.Int() >= 0 ? "room " + shared.Int() : "section " + stage.Sections[section].Id;
                        }
                        found += 1;
                    }
                    diffs.Check(got == OrNull(want[r][h]), x + "," + Dbl(heights[h]) + "," + z + ": " + (got ?? "none") + " for " + (OrNull(want[r][h]) ?? "none"));
                }
            }
            Assert.That(found, Is.GreaterThan(0));
            diffs.Done("interiorAt");
        }

        // ---- mechanisms, checkStage ---------------------------------------------------------------------------------------------------------

        [Test]
        public void MechanismsOfEachStage()
        {
            foreach ((string name, Def stage) in new[] { ("testyard", Testyard), ("dunnottar", Dunnottar), ("quiet", QuietYard()) }) // js-for-of
            {
                List<StageMechanism> got = StageFns.MechanismsOf(stage);
                DataNode want = G["mechanisms"][name];
                Assert.That(got.Count, Is.EqualTo(want.Count), name);
                for (int i = 0; i < got.Count; i++)
                {
                    Assert.That(got[i].Id, Is.EqualTo(want[i][0].Text()), name + " " + i);
                    Assert.That(got[i].Section, Is.EqualTo(want[i][1].Text()), name + " " + got[i].Id);
                    Assert.That(got[i].State, Is.EqualTo(want[i][2].Text()), name + " " + got[i].Id);
                    Assert.That(StateKeys(got[i]), Is.EqualTo(Texts(want[i][3])), name + " " + got[i].Id + " states");
                    Assert.That(got[i].HeldBy, Is.EqualTo(want[i][4].IsNull ? null : Texts(want[i][4])), name + " " + got[i].Id + " heldBy");
                }
            }
        }

        [Test]
        public void CheckStageOfSoundAndBrokenStages()
        {
            Assert.That(StageFns.CheckStage(T, Testyard, Presets), Is.EqualTo(Texts(G["check"]["testyard"])));
            Assert.That(StageFns.CheckStage(T, QuietYard(), Presets), Is.EqualTo(Texts(G["check"]["quiet"])));
            Assert.That(StageFns.CheckStage(T, Dunnottar, Presets), Is.EqualTo(Texts(G["check"]["dunnottar"])));
            var breakers = new List<Action<Def>>
            {
                s =>
                {
                    s.Sections[1].Id = "yard";
                    s.Sections[0].Portals[0].To = "cellar";
                    s.Sections[0].Levers[0].Target = "drawbridge";
                    s.Sections[1].Spawns[0].Role = "king";
                    s.Sections[1].Spawns[1].Preset = "nobody";
                    s.Sections[1].Spawns[2].Post = new double[] { 1, 2 };
                    s.Start.Section = "moat";
                },
                s =>
                {
                    s.Sections[0].Ladders[0].State = "sideways";
                    s.Sections[1].Spawns[0].Id = s.Sections[1].Spawns[1].Id;
                    s.Sections[2].Bounds = default;
                },
                s =>
                {
                    s.Sections[0].Gates.Add(Shallow(s.Sections[0].Gates[0]));
                    s.Sections[1].Spawns[3].Preset = "knight";
                    s.Sections[1].Spawns[4].Post = null;
                },
            };
            for (int i = 0; i < breakers.Count; i++)
            {
                Def broken = Load("testyard");
                breakers[i](broken);
                Assert.That(StageFns.CheckStage(T, broken, Presets), Is.EqualTo(Texts(G["check"]["broken"][i])), "breaker " + i);
            }
        }

        // ---- terrain ----------------------------------------------------------------------------------------------------------------------

        [Test]
        public void StageTerrainAndItsFloorsInTheStartStatesAndWithEveryMechanismTurned()
        {
            foreach (string name in Names) // js-for-of
            {
                Def stage = StageOf(name);
                DataNode heights = G["active"][name]["heights"];
                DataNode rows = G["active"][name]["rows"];
                DataNode configs = G["floors"][name];
                for (int c = 0; c < configs.Count; c++)
                {
                    DataNode config = configs[c];
                    string label = name + " " + config["label"].Text();
                    OrderedMap<string, string> states = StatesOf(config["states"]);
                    List<SolidSpec> solids = StageFns.ActiveSolids(stage, AllIds(stage), states);
                    TerrainData terrain = StageFns.StageTerrain(T.Config, stage, AllIds(stage), states);
                    Assert.That(solids.Count, Is.EqualTo(config["solids"].Int()), label + " solids");
                    Assert.That(terrain.Solids.Count, Is.EqualTo(config["parts"].Int()), label + " parts");
                    Assert.That(Bits(terrain.Sea), Is.EqualTo(config["sea"].Text()), label + " sea");
                    var diffs = new Diffs();
                    for (int r = 0; r < rows.Count; r++)
                    {
                        double x = Dbl(rows[r][0]), z = Dbl(rows[r][1]);
                        for (int h = 0; h < heights.Count; h++)
                        {
                            double got = Terrain.FloorAt(terrain, x, z, Dbl(heights[h]));
                            diffs.Check(SameBits(got, config["floors"][r][h]), x + "," + z + " under " + Dbl(heights[h]) + ": " + Bits(got) + " for " + config["floors"][r][h].Text());
                        }
                    }
                    diffs.Done(label + " floorAt");
                }
            }
        }

        // ---- water ------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void StageWatersAndWhereTheyLie()
        {
            List<Water> waters = StageWaterFns.StageWaters(Dunnottar);
            DataNode list = G["waters"]["list"];
            Assert.That(waters.Count, Is.EqualTo(list.Count));
            for (int i = 0; i < waters.Count; i++)
            {
                Assert.That(waters[i].Id, Is.EqualTo(list[i]["id"].Text()));
                Assert.That(waters[i].Section, Is.EqualTo(list[i]["section"].Text()));
                Assert.That(Bits(StageWaterFns.WaterDepth(waters[i])), Is.EqualTo(list[i]["depth"].Text()), waters[i].Id + " depth");
                Assert.That(Bits(StageWaterFns.WaterStench(waters[i])), Is.EqualTo(list[i]["stench"].Text()), waters[i].Id + " stench");
                Assert.That(Bits(StageWaterFns.WaterViscosity(waters[i])), Is.EqualTo(list[i]["viscosity"].Text()), waters[i].Id + " viscosity");
            }
            DataNode at = G["waters"]["at"];
            var diffs = new Diffs();
            int wet = 0;
            for (int r = 0; r < at.Count; r++)
            {
                double x = Dbl(at[r][0]), y = Dbl(at[r][1]), z = Dbl(at[r][2]);
                Water water = StageWaterFns.WaterAt(waters, x, y, z);
                if (water != null) wet += 1;
                diffs.Check(water?.Id == OrNull(at[r][3]), x + "," + y + "," + z + ": waterAt " + (water?.Id ?? "none"));
                double stench = StageWaterFns.StenchAt(waters, x, y, z);
                diffs.Check(SameBits(stench, at[r][4]), x + "," + y + "," + z + ": stenchAt " + Bits(stench));
                int index = r / (40 * 6);
                diffs.Check((StageWaterFns.WaterContains(waters[index], x, z) ? 1 : 0) == at[r][5].Int(), x + "," + z + ": waterContains");
            }
            Assert.That(wet, Is.GreaterThan(0));
            diffs.Done("waterAt, stenchAt, waterContains");
        }

        [Test]
        public void RipplesAPoolFilledPastItsSizeAgedAndTheirRings()
        {
            RipplePool pool = StageWaterFns.NewRipples(5);
            for (int k = 0; k < 9; k += 1) StageWaterFns.AddRipple(pool, new WaterRipple { X = k, Z = -k, Born = (k * 7) % 5 + k * 0.1, Amp = 0.3 + k * 0.05, Water = "w" });
            DataNode want = G["ripples"];
            Assert.That(pool.List.Count, Is.EqualTo(want["pool"].Count));
            for (int i = 0; i < pool.List.Count; i++)
            {
                Assert.That(pool.List[i].X, Is.EqualTo(want["pool"][i][0].Number()));
                Assert.That(Bits(pool.List[i].Born), Is.EqualTo(want["pool"][i][1].Text()));
            }
            RipplePool aged = StageWaterFns.AgeRipples(new RipplePool { List = new List<WaterRipple>(pool.List), Max = 5 }, 4.5);
            Assert.That(aged.List.ConvertAll(r => r.X), Is.EqualTo(new List<DataNode>(want["aged"].Items).ConvertAll(n => n.Number())));
            int index = 0;
            foreach (double t in new[] { -1, 0, 0.3, 1.2, 2.5, 2.6, 3 }) // js-for-of
            {
                foreach (WaterSpec config in new[] { StageWaterFns.Water(), StageWaterFns.BattleWater() }) // js-for-of
                {
                    RippleRing ring = StageWaterFns.RippleRingAt(new WaterRipple { X = 0, Z = 0, Born = 0, Amp = 0.8, Water = null }, t, config);
                    DataNode expect = want["rings"][index];
                    index += 1;
                    if (expect.IsNull)
                    {
                        Assert.That(ring, Is.Null, "t " + t);
                        continue;
                    }
                    Assert.That(ring, Is.Not.Null, "t " + t);
                    Assert.That(Bits(ring.Radius), Is.EqualTo(expect[0].Text()), "t " + t + " radius");
                    Assert.That(Bits(ring.Strength), Is.EqualTo(expect[1].Text()), "t " + t + " strength");
                }
            }
        }

        [Test]
        public void WaterSourcesOfTwoMenWadingAndDroppingIntoTheCistern()
        {
            List<Water> waters = StageWaterFns.StageWaters(Dunnottar);
            Assert.That(waters.Exists(w => w.Id == G["sources"]["water"].Text()), Is.True);
            var memory = new OrderedMap<double, WaterKept>();
            DataNode frames = G["sources"]["frames"];
            int ripples = 0, splashes = 0;
            for (int f = 0; f < frames.Count; f++)
            {
                DataNode frame = frames[f];
                double time = Dbl(frame["time"]);
                var men = new List<WaterMan>();
                for (int m = 0; m < frame["men"].Count; m++)
                {
                    DataNode man = frame["men"][m];
                    men.Add(new WaterMan { Id = m + 1, Hips = Point3(man["hips"]), Feet = new[] { Point3(man["feet"][0]), Point3(man["feet"][1]) } });
                }
                WaterSources made = StageWaterFns.Sources(waters, men, memory, time, StageWaterFns.Water());
                DataNode wantRipples = frame["ripples"], wantSplashes = frame["splashes"];
                Assert.That(made.Ripples.Count, Is.EqualTo(wantRipples.Count), "frame " + f + " ripples");
                for (int i = 0; i < made.Ripples.Count; i++)
                {
                    WaterRipple r = made.Ripples[i];
                    Assert.That(new[] { Bits(r.X), Bits(r.Z), Bits(r.Born), Bits(r.Amp), r.Water }, Is.EqualTo(new[] { wantRipples[i][0].Text(), wantRipples[i][1].Text(), wantRipples[i][2].Text(), wantRipples[i][3].Text(), wantRipples[i][4].Text() }), "frame " + f + " ripple " + i);
                }
                Assert.That(made.Splashes.Count, Is.EqualTo(wantSplashes.Count), "frame " + f + " splashes");
                for (int i = 0; i < made.Splashes.Count; i++)
                {
                    WaterSplash s = made.Splashes[i];
                    Assert.That(SamePoint(s.At, wantSplashes[i][0]), Is.True, "frame " + f + " splash " + i + " at");
                    Assert.That(s.Count, Is.EqualTo(wantSplashes[i][1].Number()), "frame " + f + " splash " + i + " count");
                    Assert.That(Bits(s.Speed), Is.EqualTo(wantSplashes[i][2].Text()), "frame " + f + " splash " + i + " speed");
                    Assert.That(s.Water, Is.EqualTo(wantSplashes[i][3].Text()), "frame " + f + " splash " + i + " water");
                }
                ripples += made.Ripples.Count;
                splashes += made.Splashes.Count;
            }
            Assert.That(ripples, Is.GreaterThan(0));
            Assert.That(splashes, Is.GreaterThan(0));
        }

        private static double[] Point3(DataNode node) => new[] { Dbl(node[0]), Dbl(node[1]), Dbl(node[2]) };

        // ---- the harness ------------------------------------------------------------------------------------------------------------------

        private static readonly Lazy<TerrainData> DunnottarStartOnce = new Lazy<TerrainData>(() => StageFns.StageTerrain(T.Config, Dunnottar, AllIds(Dunnottar), StartStates(Dunnottar)));

        [Test]
        public void FindPathOverDunnottar()
        {
            DataNode paths = G["paths"];
            for (int i = 0; i < paths.Count; i++)
            {
                DataNode p = paths[i];
                DataNode from = p["from"];
                var options = new NavOptions { Reach = p["options"]["reach"].Number(), MaxNodes = p["options"]["maxNodes"].Int() };
                List<double[]> got = FindPath(DunnottarStartOnce.Value, new[] { from["x"].Number(), from["z"].Number(), from["y"].Number() }, new[] { p["to"][0].Number(), p["to"][1].Number() }, options);
                string label = p["label"].Text();
                Assert.That(got, Is.Not.Null, label);
                Assert.That(got.Count, Is.EqualTo(p["path"].Count), label);
                for (int k = 0; k < got.Count; k++) Assert.That(SamePoint(got[k], p["path"][k]), Is.True, label + " step " + k + ": " + Bits(got[k][0]) + "," + Bits(got[k][1]) + "," + Bits(got[k][2]));
            }
        }

        [Test]
        public void StandableOverDunnottar()
        {
            DataNode rows = G["standable"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode r = rows[i];
                double? got = Standable(DunnottarStartOnce.Value, r[0].Number(), r[1].Number(), r[2].Number(), r[3].Number());
                Assert.That(got, Is.EqualTo(r[4].IsNull ? (double?)null : r[4].Number()), "at " + r[0].Number() + "," + r[1].Number());
            }
        }

        [Test]
        public void FloodFillOfEachStageFromItsStart()
        {
            foreach (string name in Names) // js-for-of
            {
                Def stage = StageOf(name);
                TerrainData terrain = StageFns.StageTerrain(T.Config, stage, AllIds(stage), StartStates(stage));
                Flood flood = FloodFill(terrain, stage.Start.At);
                DataNode want = G["flood"][name];
                Assert.That(flood.Standing, Is.EqualTo(want["standing"].Int()), name + " standing");
                Assert.That(flood.Truncated, Is.EqualTo(want["truncated"].Bool()), name + " truncated");
                Assert.That(flood.Edges.Count, Is.EqualTo(want["edges"].Count), name + " edges");
                for (int i = 0; i < flood.Edges.Count; i++)
                {
                    Edge e = flood.Edges[i];
                    DataNode w = want["edges"][i];
                    Assert.That(SameBits(e.At[0], w[0]) && SameBits(e.At[1], w[1]) && SameBits(e.Floor, w[2]), Is.True, name + " edge " + i);
                    Assert.That(e.Toward, Is.EqualTo(new[] { w[3][0].Int(), w[3][1].Int() }), name + " edge " + i + " toward");
                }
            }
        }

        [Test]
        public void StairsOfEachStage()
        {
            foreach (string name in Names) // js-for-of
            {
                List<Stair> got = StairsOfStage(StageOf(name));
                DataNode want = G["stairs"][name];
                Assert.That(got.Count, Is.EqualTo(want.Count), name);
                for (int i = 0; i < got.Count; i++)
                {
                    Stair s = got[i];
                    DataNode w = want[i];
                    Assert.That(s.Name, Is.EqualTo(w["name"].Text()));
                    Assert.That(s.Section, Is.EqualTo(w["section"].Text()));
                    Assert.That(s.Route.Count, Is.EqualTo(w["route"].Count), s.Name);
                    for (int k = 0; k < s.Route.Count; k++) Assert.That(SamePoint(s.Route[k], w["route"][k]), Is.True, s.Name + " route " + k);
                    Assert.That(Bits(s.Floor), Is.EqualTo(w["floor"].Text()), s.Name + " floor");
                    Assert.That(Bits(s.Top), Is.EqualTo(w["top"].Text()), s.Name + " top");
                    Assert.That(s.Steps, Is.EqualTo(w["steps"].Number()), s.Name + " steps");
                    Assert.That(Bits(s.Rise), Is.EqualTo(w["rise"].Text()), s.Name + " rise");
                    Assert.That(s.Winding, Is.EqualTo(w["winding"].Bool()), s.Name + " winding");
                }
            }
        }

        [Test]
        public void DoorwaysOfDunnottar()
        {
            List<Doorway> got = Doorways(Dunnottar);
            DataNode want = G["doorways"];
            Assert.That(got.Count, Is.EqualTo(want.Count));
            for (int i = 0; i < got.Count; i++)
            {
                Doorway d = got[i];
                DataNode w = want[i];
                Assert.That(d.Label, Is.EqualTo(w[0].Text()));
                Assert.That(d.Section, Is.EqualTo(w[1].Text()));
                Assert.That(d.Face, Is.EqualTo(OrNull(w[2])));
                Assert.That(SamePoint(d.Centre, w[3]) && SamePoint(d.Half, w[4]) && SamePoint(d.Y, w[5]), Is.True, d.Label);
            }
        }

        // ---- a stage world with no awareness ------------------------------------------------------------------------------------------------

        private static void SameFacts(World w, DataNode want, string label)
        {
            Assert.That(Bits(w.Time), Is.EqualTo(want["time"].Text()), label + " time");
            Assert.That(w.Stage.Active, Is.EqualTo(Texts(want["active"])), label + " active");
            Assert.That(w.Awake, Is.EqualTo(want["awake"].IsNull ? (double?)null : want["awake"].Number()), label + " awake");
            Assert.That(w.Stage.SolidKey, Is.EqualTo(OrNull(want["solidKey"])), label + " solidKey");
            OrderedMap<string, string> mechanisms = StatesOf(want["mechanisms"]);
            Assert.That(w.Stage.Mechanisms.Count, Is.EqualTo(mechanisms.Count), label + " mechanisms");
            foreach (KeyValuePair<string, string> pair in mechanisms) Assert.That(w.Stage.Mechanisms[pair.Key], Is.EqualTo(pair.Value), label + " " + pair.Key); // js-for-of
            Assert.That(w.Arena.Terrain.Solids.Count, Is.EqualTo(want["parts"].Int()), label + " parts");
            var dormant = new System.Text.StringBuilder();
            var sections = new List<string>();
            for (int i = 0; i < w.Fighters.Count; i++)
            {
                dormant.Append(w.Fighters[i].Dormant == true ? '1' : '0');
                sections.Add(w.Fighters[i].Spawn?.Section);
            }
            Assert.That(dormant.ToString(), Is.EqualTo(want["dormant"].Text()), label + " dormant");
            var wantSections = new List<string>();
            for (int i = 0; i < want["sections"].Count; i++) wantSections.Add(OrNull(want["sections"][i]));
            Assert.That(sections, Is.EqualTo(wantSections), label + " sections");
            var events = new List<string>();
            for (int i = 0; i < w.Events.Count; i++) if (w.Events[i].Kind == "mechanism") events.Add(w.Events[i].Mechanism + " " + w.Events[i].State);
            Assert.That(events, Is.EqualTo(Texts(want["events"])), label + " events");
        }

        [Test]
        public void AStageWorldWithNoAwarenessMadeAndSteppedThroughItsMechanisms()
        {
            World world = StageWorld(QuietYard(), Preset("ronin"), 3, awareness: false);
            DataNode g = G["world"];
            Assert.That(world.Fighters.ConvertAll(f => f.Corner), Is.EqualTo(Texts(g["corners"])));
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                DataNode s = g["spawns"][i];
                Spawn spawn = world.Fighters[i].Spawn;
                if (s.IsNull)
                {
                    Assert.That(spawn, Is.Null, "fighter " + i);
                    continue;
                }
                Assert.That(spawn.Id, Is.EqualTo(s["id"].Text()));
                Assert.That(spawn.Role, Is.EqualTo(s["role"].Text()));
                Assert.That(spawn.Tier, Is.EqualTo(s["tier"].Number()));
                if (s["patrol"].IsNull) Assert.That(spawn.Patrol, Is.Null); else Assert.That(spawn.Patrol.Count, Is.EqualTo(s["patrol"].Count));
                Assert.That(spawn.Section, Is.EqualTo(s["section"].Text()));
                Assert.That(spawn.Home, Is.EqualTo(s["home"].Text()));
                Assert.That(spawn.Held, Is.EqualTo(OrNull(s["held"])));
                Assert.That(SamePoint(world.Fighters[i].Root, g["roots"][i]), Is.True, "root " + i);
                Assert.That(SamePoint(new[] { world.Fighters[i].X[P.Pelvis * 3], world.Fighters[i].X[P.Pelvis * 3 + 1], world.Fighters[i].X[P.Pelvis * 3 + 2] }, g["pelvis"][i]), Is.True, "pelvis " + i);
            }
            Assert.That(SamePoint(world.Fighters[0].Root, g["roots"][0]), Is.True, "the player's root");
            Assert.That(world.Fighters[0].Walking, Is.EqualTo(g["walking"].Bool()));
            Assert.That(world.HomeGround.Count, Is.EqualTo(g["homeGround"].Count));
            Assert.That(world.GroundChill, Is.EqualTo(g["groundChill"].Bool()));
            DataNode steps = g["steps"];
            SameFacts(world, steps[0][1], "made");
            Fighter me = world.Fighters[0];
            var acts = new List<(string Label, Func<bool> Act)>
            {
                ("stand", () => StageFns.UpdateStage(world)),
                ("to the hall", () => { Fighters.PlaceOnFloor(me, 40, 0, 0, 0); return StageFns.UpdateStage(world); }),
                ("in the portal", () => { Fighters.PlaceOnFloor(me, 26, 0, 0, 0); return StageFns.UpdateStage(world); }),
                ("lever", () => StageFns.PullLever(world, "lever1")),
                ("gate again", () => StageFns.SetMechanism(world, "gate1", "open")),
                ("ajar", () => StageFns.SetMechanism(world, "gate1", "ajar")),
                ("none", () => StageFns.SetMechanism(world, "drawbridge", "open")),
                ("nothing", () => StageFns.PullLever(world, "nothing")),
                ("back", () => { Fighters.PlaceOnFloor(me, -10, -3, 0, 0); return StageFns.UpdateStage(world); }),
                ("shut", () => StageFns.SetMechanism(world, "gate1", "closed")),
                ("outside", () => { Fighters.PlaceOnFloor(me, 90, 0, 0, 0); return StageFns.UpdateStage(world); }),
                ("forced", () => StageFns.UpdateStage(world, true)),
            };
            Assert.That(acts.Count, Is.EqualTo(steps.Count - 1));
            for (int i = 0; i < acts.Count; i++)
            {
                DataNode step = steps[i + 1];
                Assert.That(acts[i].Label, Is.EqualTo(step[0].Text()));
                bool result = acts[i].Act();
                Assert.That(result, Is.EqualTo(step[1].Bool()), acts[i].Label);
                SameFacts(world, step[2], acts[i].Label);
            }
        }
    }
}
