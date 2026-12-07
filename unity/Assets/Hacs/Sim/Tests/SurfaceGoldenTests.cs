using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice SURF against the JS (Tests/Golden/surface.json, written by Tools~/golden/surface.mjs): audio/surface.js surfaceUnder and surfaceAt on
    /// every place of the pack and every kind of field work, by value (a depth by its float64 bits); partTop, partStyles and floorPart on every
    /// level-mode stage's terrain, with the stage branch's dry floor (`STYLE_SURFACE[partStyles(world).get(part)] ?? 'stone'`); and a world on a
    /// stage throwing by name until IStage brings levelmode/water.js. No world record: each world is built here from what the golden says the
    /// source's maker made (its place, its arena's ring, drop, terrain and works, a stage's sections).
    /// </summary>
    public class SurfaceGoldenTests
    {
        private static readonly Lazy<DataNode> GoldenOnce = new Lazy<DataNode>(() => SimFiles.Golden("surface"));
        private static readonly Lazy<Tables> TablesOnce = new Lazy<Tables>(() => Tables.Load(name => SimFiles.Read("Data", name)));
        private static DataNode Golden => GoldenOnce.Value;
        private static Tables T => TablesOnce.Value;

        private static double D(DataNode node) => SimFiles.Double(node);

        private static string Text(DataNode node) => node.IsNull ? null : node.Text();

        private static string R(double x) => x.ToString("R", CultureInfo.InvariantCulture);

        private static void Same(double actual, DataNode expected, string where) =>
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + R(actual) + " is not " + expected.Text());

        /// <summary>The message a world on a stage stops with (Physics/Surface.cs StageWaters).</summary>
        private const string StageStop = "not ported: levelmode/water.js:67 stageWaters (the level's water, read under world.stage (surface.js:105): comes with IStage)";

        // ---- the golden's data as the engine's objects ----------------------------------------------------------------------------------------

        /// <summary>A field's key: its [Js] key, else its name with the first letter small (the census' rule, gen-shape.mjs).</summary>
        private static string KeyOf(FieldInfo field)
        {
            var js = field.GetCustomAttribute<JsAttribute>();
            return js?.Key ?? char.ToLowerInvariant(field.Name[0]) + field.Name.Substring(1);
        }

        /// <summary>
        /// A part of an arena as the level wrote it (its works, its drop), into the engine's typed spec: each key bound to the field of its key;
        /// a key no field binds is added to <paramref name="unbound"/> (the census has no field for it), never dropped silently.
        /// </summary>
        internal static object Decode(Type type, DataNode node, string path, List<string> unbound)
        {
            if (node.IsNull) return null;
            Type nullable = Nullable.GetUnderlyingType(type);
            if (nullable != null) type = nullable;
            if (type == typeof(double)) return D(node);
            if (type == typeof(bool)) return node.Bool();
            if (type == typeof(string)) return node.Text();
            if (type == typeof(double[]))
            {
                var values = new double[node.Count];
                for (int i = 0; i < values.Length; i++) values[i] = D(node[i]);
                return values;
            }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                Type item = type.GetGenericArguments()[0];
                var list = (IList)Activator.CreateInstance(type);
                for (int i = 0; i < node.Count; i++) list.Add(Decode(item, node[i], path + "[" + i + "]", unbound));
                return list;
            }
            if (!type.IsClass || type.IsArray || !node.IsObject) throw new NotSupportedException(path + ": no decoding of " + type.Name + " from the golden");
            object made = Activator.CreateInstance(type);
            var fields = new Dictionary<string, FieldInfo>();
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) fields[KeyOf(field)] = field;
            foreach (KeyValuePair<string, DataNode> member in node.Members) // js-for-of
            {
                if (!fields.TryGetValue(member.Key, out FieldInfo field))
                {
                    unbound.Add(path + "." + member.Key);
                    continue;
                }
                field.SetValue(made, Decode(field.FieldType, member.Value, path + "." + member.Key, unbound));
            }
            return made;
        }

        /// <summary>
        /// A world on the flat as the golden's entry has it: `place` and the arena's halfX, halfZ, ring, drop, works, and a terrain (any terrain is
        /// stone to the lookup: an empty one stands for it). A key the engine's types cannot hold stops it (FormatException naming every one).
        /// </summary>
        private static World FlatWorld(DataNode entry)
        {
            string name = entry["name"].Text();
            DataNode a = entry["arena"];
            var unbound = new List<string>();
            var arena = new Arena
            {
                HalfX = D(a["halfX"]),
                HalfZ = D(a["halfZ"]),
                Ring = a.Has("ring") ? a["ring"].Bool() : (bool?)null,
                Drop = a.Has("drop") ? (Drop)Decode(typeof(Drop), a["drop"], "arena.drop", unbound) : null,
                Works = a.Has("works") ? (Works)Decode(typeof(Works), a["works"], "arena.works", unbound) : null,
                Terrain = a.Has("terrain") ? new TerrainData { Solids = new List<Solid>() } : null,
            };
            if (unbound.Count > 0) throw new FormatException(name + ": " + string.Join(", ", unbound) + ": no field binds these keys");
            Assert.That(entry["stage"].Bool(), Is.False, name + " is on the flat");
            return new World(T) { Place = Text(entry["place"]), Arena = arena };
        }

        /// <summary>
        /// The worlds whose arenas the engine's types cannot hold yet, by "group/name", and the stop asserted for each: none since E4c. (The Last
        /// Gate's, lastgate.js:450 lastGateArena, waited here for its puddles' `shape`, `murk` and `bare` until E4c's census bound them: Soft and
        /// GridWorksSoft have them, FieldWorks.ShapeOf reads the ellipse, and its rows are compared with the works'.)
        /// </summary>
        private static readonly Dictionary<string, string> Blocked = new Dictionary<string, string>();

        /// <summary>Every row of a group of worlds on the flat: surfaceUnder's surface and depth (by bits) and surfaceAt; the returns the rows reach.</summary>
        private static Dictionary<string, int> Flat(string group, int count)
        {
            DataNode all = Golden[group];
            Assert.That(all.Count, Is.EqualTo(count), group);
            var reached = new Dictionary<string, int>();
            int rows = 0;
            for (int e = 0; e < all.Count; e++)
            {
                DataNode entry = all[e];
                string name = entry["name"].Text();
                if (Blocked.ContainsKey(group + "/" + name)) continue;
                World world = FlatWorld(entry);
                DataNode points = entry["points"];
                DataNode heights = entry["heights"];
                for (int p = 0; p < points.Count; p++)
                {
                    double x = D(points[p][0]);
                    double z = D(points[p][1]);
                    for (int h = 0; h < heights.Count; h++)
                    {
                        double y = D(heights[h]);
                        DataNode want = entry["rows"][p][h];
                        string at = group + " " + name + " point " + p + " (" + R(x) + ", " + R(y) + ", " + R(z) + ")";
                        SurfaceSpot under = Surface.SurfaceUnder(world, x, y, z);
                        Assert.That(under.Surface, Is.EqualTo(Text(want[0])), at + " surfaceUnder surface (" + want[2].Text() + ")");
                        Same(under.Depth, want[1], at + " surfaceUnder depth");
                        Assert.That(Surface.SurfaceAt(world, x, y, z), Is.EqualTo(Text(want[0])), at + " surfaceAt");
                        string ret = want[2].Text();
                        reached[ret] = (reached.TryGetValue(ret, out int n) ? n : 0) + 1;
                        rows++;
                    }
                }
            }
            TestContext.Out.WriteLine(group + ": " + rows + " rows; by return: " + Describe(reached));
            return reached;
        }

        private static string Describe(Dictionary<string, int> reached)
        {
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> pair in reached) parts.Add(pair.Key + " " + pair.Value); // js-for-of
            parts.Sort(StringComparer.Ordinal);
            return string.Join(", ", parts);
        }

        // ---- the flat -------------------------------------------------------------------------------------------------------------------------

        /// <summary>surface.mjs `places`: each place of PLACE_ARENAS (29), a bout with no place, the preview's two floors and the subway's floor unnamed.</summary>
        [Test]
        public void ThePlacesGroundIsTheJs() => Flat("places", 33);

        /// <summary>surface.mjs `works`: nine scenario levels, eight story battles, the Last Gate (its puddles ellipses), mech-cannon and flame:douse.</summary>
        [Test]
        public void TheWorksGroundIsTheJs() => Flat("works", 20);

        /// <summary>
        /// The Last Gate's puddles are ellipses in their boxes (fieldworks.js:468 softAt, softEllipseInside), bound since E4c: its rows are among
        /// the works' compared above; here, that it is compared at all (it was the one blocked world) and holds a point that only the ellipse
        /// tells apart from the box (inside the box, outside the ellipse: not soft).
        /// </summary>
        [Test]
        public void TheLastGatesPuddlesAreEllipses()
        {
            DataNode all = Golden["works"];
            for (int e = 0; e < all.Count; e++)
            {
                DataNode entry = all[e];
                if (entry["name"].Text() != "lastgate") continue;
                World world = FlatWorld(entry);
                Assert.That(world.Arena.Works.Soft, Is.Not.Empty, "the Last Gate has its puddles");
                Soft puddle = world.Arena.Works.Soft[0];
                Assert.That(puddle.Shape, Is.EqualTo("ellipse"));
                // A corner of the puddle's box: inside the box, outside the ellipse (|(1, 1)| > 1 of the half axes).
                double x = puddle.X[0] + (puddle.X[1] - puddle.X[0]) * 0.02;
                double z = puddle.Z[0] + (puddle.Z[1] - puddle.Z[0]) * 0.02;
                SoftSpot corner = FieldWorks.SoftAt(FieldWorks.WorksOf(world.Memo, world.Arena), x, z);
                Assert.That(corner.Area, Is.Null, "the box's corner is outside the ellipse");
                double cx = (puddle.X[0] + puddle.X[1]) / 2;
                double cz = (puddle.Z[0] + puddle.Z[1]) / 2;
                SoftSpot middle = FieldWorks.SoftAt(FieldWorks.WorksOf(world.Memo, world.Arena), cx, cz);
                Assert.That(middle.Area, Is.Not.Null, "the puddle's middle is in it");
                Assert.That(middle.Area.Shape, Is.EqualTo("ellipse"), "the walk field's copy keeps the shape (fieldworks.js:286 `...area`)");
                return;
            }
            Assert.Fail("no Last Gate in the golden's works");
        }

        /// <summary>
        /// The returns of surfaceUnder the compared rows reach (the golden's label: the source's conditions in its order, surface.js:105-126):
        /// every return of the flat (terrain, soft, relief) and each source of the last (PLACE_SURFACE, a ring, a drop, open ground). The stage's
        /// two returns (water, floor) are reached in the JS by the floors' rows and in the C# by none: a world on a stage throws (below).
        /// </summary>
        [Test]
        public void EveryReturnOfTheFlatIsReached()
        {
            var reached = Flat("places", 33);
            foreach (KeyValuePair<string, int> pair in Flat("works", 20)) reached[pair.Key] = (reached.TryGetValue(pair.Key, out int n) ? n : 0) + pair.Value; // js-for-of
            var none = new List<string>();
            foreach (string ret in new[] { "terrain", "soft", "relief", "place", "ring", "drop", "earth" }) if (!reached.ContainsKey(ret)) none.Add(ret);
            Assert.That(none, Is.Empty, "returns no row reaches");
            Assert.That(reached.ContainsKey("stage-water") || reached.ContainsKey("stage-floor"), Is.False, "no world on the flat is on a stage");
            var stage = new Dictionary<string, int>();
            DataNode floors = Golden["floors"];
            for (int s = 0; s < floors.Count; s++)
                for (int c = 0; c < floors[s]["configs"].Count; c++)
                    foreach (DataNode point in floors[s]["configs"][c]["rows"].Items) // js-for-of
                        foreach (DataNode row in point[2].Items) // js-for-of
                            stage[row[3].Text()] = (stage.TryGetValue(row[3].Text(), out int n) ? n : 0) + 1;
            TestContext.Out.WriteLine("flat, all: " + Describe(reached) + "; the stages' rows in the JS: " + Describe(stage));
        }

        // ---- the stages -----------------------------------------------------------------------------------------------------------------------

        /// <summary>A solid as createTerrain reads it, from the golden (its keys are SolidSpec's).</summary>
        private static SolidSpec SpecOf(DataNode node, string path)
        {
            var unbound = new List<string>();
            var spec = (SolidSpec)Decode(typeof(SolidSpec), node, path, unbound);
            if (unbound.Count > 0) throw new FormatException(string.Join(", ", unbound) + ": no field of SolidSpec binds these keys");
            return spec;
        }

        private static string StyleOf(DataNode spec) => spec.Has("style") ? spec["style"].Text() : null;

        /// <summary>
        /// A stage's def as partStyles reads it (its sections' ids, each solid's style, its gates' and ladders' states), in the census' types: a
        /// gate's states `closed` and `open`, a ladder's `up` and `down`.
        /// </summary>
        private static Def DefOf(DataNode stage)
        {
            var sections = new List<Section>();
            DataNode all = stage["sections"];
            for (int s = 0; s < all.Count; s++)
            {
                DataNode node = all[s];
                var section = new Section { Id = node["id"].Text() };
                if (node.Has("terrain"))
                {
                    section.Terrain = new List<SectionTerrain>();
                    foreach (DataNode spec in node["terrain"].Items) section.Terrain.Add(new SectionTerrain { Style = StyleOf(spec) }); // js-for-of
                }
                if (node.Has("gates"))
                {
                    section.Gates = new List<Gate>();
                    foreach (DataNode gate in node["gates"].Items) // js-for-of
                    {
                        var states = new States();
                        foreach (KeyValuePair<string, DataNode> state in gate["states"].Members) // js-for-of
                        {
                            if (state.Key == "closed")
                            {
                                states.Closed = new List<Closed>();
                                foreach (DataNode spec in state.Value.Items) states.Closed.Add(new Closed { Style = StyleOf(spec) }); // js-for-of
                            }
                            else if (state.Key == "open")
                            {
                                states.Open = new List<JsValue>();
                                Assert.That(state.Value.Count, Is.EqualTo(0), "a gate's open state with solids: the census has no type for them");
                            }
                            else throw new FormatException("gate " + gate["id"].Text() + ": its state " + state.Key + ": no field of States binds it");
                        }
                        section.Gates.Add(new Gate { Id = gate["id"].Text(), States = states });
                    }
                }
                if (node.Has("ladders"))
                {
                    section.Ladders = new List<Ladder>();
                    foreach (DataNode ladder in node["ladders"].Items) // js-for-of
                    {
                        var states = new LadderStates();
                        foreach (KeyValuePair<string, DataNode> state in ladder["states"].Members) // js-for-of
                        {
                            if (state.Key == "up")
                            {
                                states.Up = new List<Up>();
                                foreach (DataNode spec in state.Value.Items) states.Up.Add(new Up { Style = StyleOf(spec) }); // js-for-of
                            }
                            else if (state.Key == "down")
                            {
                                states.Down = new List<Down>();
                                foreach (DataNode spec in state.Value.Items) states.Down.Add(new Down { Style = StyleOf(spec) }); // js-for-of
                            }
                            else throw new FormatException("ladder " + ladder["id"].Text() + ": its state " + state.Key + ": no field of LadderStates binds it");
                        }
                        section.Ladders.Add(new Ladder { Id = ladder["id"].Text(), States = states });
                    }
                }
                sections.Add(section);
            }
            return new Def { Id = stage["stage"].Text(), Sections = sections };
        }

        private static List<string> Ids(DataNode node)
        {
            var ids = new List<string>();
            foreach (DataNode id in node.Items) ids.Add(id.Text()); // js-for-of
            return ids;
        }

        private static OrderedMap<string, string> MechanismStates(DataNode node)
        {
            var map = new OrderedMap<string, string>(true);
            foreach (KeyValuePair<string, DataNode> pair in node.Members) map[pair.Key] = pair.Value.Text(); // js-for-of
            return map;
        }

        /// <summary>
        /// The terrain a config was made from: stage.js activeSolids (each active section's terrain, then its gates' and ladders' solids in their
        /// states) over the golden's sections, compiled by Terrain.CreateTerrain with the stage's sea.
        /// </summary>
        private static TerrainData TerrainOf(DataNode stage, DataNode built)
        {
            List<string> active = Ids(built["active"]);
            DataNode mechanisms = built["mechanisms"];
            var specs = new List<SolidSpec>();
            DataNode all = stage["sections"];
            for (int s = 0; s < all.Count; s++)
            {
                DataNode section = all[s];
                if (!active.Contains(section["id"].Text())) continue;
                string at = "sections[" + s + "]";
                if (section.Has("terrain")) for (int t = 0; t < section["terrain"].Count; t++) specs.Add(SpecOf(section["terrain"][t], at + ".terrain[" + t + "]"));
                foreach (string kind in new[] { "gates", "ladders" })
                {
                    if (!section.Has(kind)) continue;
                    foreach (DataNode mechanism in section[kind].Items) // js-for-of
                    {
                        string id = mechanism["id"].Text();
                        if (!mechanisms.Has(id) || !mechanism["states"].Has(mechanisms[id].Text())) continue;
                        DataNode solids = mechanism["states"][mechanisms[id].Text()];
                        for (int k = 0; k < solids.Count; k++) specs.Add(SpecOf(solids[k], at + "." + kind + " " + id));
                    }
                }
            }
            TerrainData terrain = Terrain.CreateTerrain(T.Config, specs, stage["sea"].IsNull ? double.NegativeInfinity : D(stage["sea"]));
            Assert.That(terrain.Solids.Count, Is.EqualTo(built["count"].Int()), "the terrain's parts, as the JS made them");
            return terrain;
        }

        /// <summary>A stage world as the lookup reads it: world.stage (its def, active sections, mechanisms) and the arena's terrain.</summary>
        private static World StageWorld(Def def, DataNode config, TerrainData terrain) =>
            new World(T)
            {
                Stage = new Stage { Def = def, Active = Ids(config["active"]), Mechanisms = MechanismStates(config["mechanisms"]) },
                Arena = new Arena { HalfX = 1200, HalfZ = 1200, Open = true, Terrain = terrain },
            };

        /// <summary>
        /// surface.mjs `floors`: each stage's terrains (as made, every section awake, every mechanism turned, made before the active set
        /// changed): partStyles by part, partTop at seven u's of each floor part (by bits), floorPart's index and the dry floor at each part's
        /// middle and on a grid; the golden checked the source's own surfaceUnder to answer that dry floor wherever it reached the floor (no water there).
        /// </summary>
        [Test]
        public void TheStageFloorIsTheJs()
        {
            DataNode floors = Golden["floors"];
            Assert.That(floors.Count, Is.EqualTo(3), "testyard, dunnottar, pyongyangNight");
            int rows = 0;
            int styled = 0;
            for (int s = 0; s < floors.Count; s++)
            {
                DataNode stage = floors[s];
                Def def = DefOf(stage);
                DataNode configs = stage["configs"];
                Assert.That(configs.Count, Is.EqualTo(stage["stage"].Text() == "pyongyangNight" ? 3 : 4), "a stage with no gate or ladder has no turned terrain");
                for (int c = 0; c < configs.Count; c++)
                {
                    DataNode config = configs[c];
                    string name = stage["stage"].Text() + " " + config["name"].Text();
                    TerrainData terrain = TerrainOf(stage, config["built"]);
                    World world = StageWorld(def, config, terrain);
                    OrderedMap<Solid, string> styles = Surface.PartStyles(world);
                    Assert.That(Surface.PartStyles(world), Is.SameAs(styles), name + ": partStyles is made once per terrain");
                    for (int p = 0; p < terrain.Solids.Count; p++)
                    {
                        string want = Text(config["styles"][p]);
                        Assert.That(styles.TryGetValue(terrain.Solids[p], out string style) ? style : null, Is.EqualTo(want), name + " part " + p + " partStyles");
                        if (want != null) styled++;
                        DataNode tops = config["tops"][p];
                        if (tops.IsNull)
                        {
                            Assert.That(terrain.Solids[p].Shape == SolidShape.Wall || terrain.Solids[p].Shape == SolidShape.Ceiling, Is.True, name + " part " + p + " is a wall or a ceiling");
                            continue;
                        }
                        double[] k = { -1.25, -1, -0.5, 0, 0.375, 1, 1.25 };
                        for (int i = 0; i < k.Length; i++) Same(Surface.PartTop(terrain.Solids[p], k[i] * terrain.Solids[p].Hu), tops[i], name + " part " + p + " partTop at " + R(k[i]) + " hu");
                    }
                    foreach (DataNode point in config["rows"].Items) // js-for-of
                    {
                        double x = D(point[0]);
                        double z = D(point[1]);
                        foreach (DataNode row in point[2].Items) // js-for-of
                        {
                            double y = D(row[0]);
                            string at = name + " (" + R(x) + ", " + R(y) + ", " + R(z) + ")";
                            Solid part = Surface.FloorPart(terrain, x, y, z);
                            Assert.That(part == null ? -1 : terrain.Solids.IndexOf(part), Is.EqualTo(row[1].Int()), at + " floorPart");
                            string dry = Surface.StyleOf(world, part) ?? "stone";
                            // (Where the source's surfaceUnder reached the floor, `stage-floor`, the golden checked its answer to be this dry floor.)
                            Assert.That(dry, Is.EqualTo(row[2].Text()), at + " the dry floor (" + row[3].Text() + ")");
                            rows++;
                        }
                    }
                }
            }
            TestContext.Out.WriteLine("floors: " + rows + " rows; " + styled + " parts styled");
        }

        /// <summary>
        /// A world on a stage (`world.stage.def` and a terrain, surface.js:105) throws by name: the level's water comes with IStage. Every stage
        /// terrain of the golden, at a point of each. A world with no stage, or a stage with no def or no terrain, takes the source's other path.
        /// </summary>
        [Test]
        public void AWorldOnAStageThrowsByNameAndOneWithNoneDoesNot()
        {
            DataNode floors = Golden["floors"];
            for (int s = 0; s < floors.Count; s++)
            {
                DataNode stage = floors[s];
                Def def = DefOf(stage);
                for (int c = 0; c < stage["configs"].Count; c++)
                {
                    DataNode config = stage["configs"][c];
                    World world = StageWorld(def, config, TerrainOf(stage, config["built"]));
                    DataNode point = config["rows"][0];
                    var thrown = Assert.Throws<NotPortedException>(() => Surface.SurfaceUnder(world, D(point[0]), D(point[2][0][0]), D(point[1])));
                    Assert.That(thrown.Message, Is.EqualTo(StageStop), stage["stage"].Text() + " " + config["name"].Text());
                    Assert.Throws<NotPortedException>(() => Surface.SurfaceAt(world, D(point[0]), D(point[2][0][0]), D(point[1])));
                }
            }
            // With none (the flat groups above: no stage), or a stage that misses half the condition, the source's other path: the golden's rows
            // of a world with a terrain (Pyongyang's scenario: stone) given a stage with no def, and of every world on the flat given a stage's
            // def but no terrain (its place, its works, its floor).
            int asked = 0;
            foreach (string group in new[] { "places", "works" })
            {
                DataNode all = Golden[group];
                for (int e = 0; e < all.Count; e++)
                {
                    DataNode entry = all[e];
                    string name = entry["name"].Text();
                    if (Blocked.ContainsKey(group + "/" + name)) continue;
                    World world = FlatWorld(entry);
                    world.Stage = world.Arena.Terrain != null ? new Stage() : new Stage { Def = DefOf(floors[0]) };
                    for (int p = 0; p < entry["points"].Count; p += 7)
                    {
                        DataNode want = entry["rows"][p][0];
                        double x = D(entry["points"][p][0]);
                        double z = D(entry["points"][p][1]);
                        SurfaceSpot under = Surface.SurfaceUnder(world, x, D(entry["heights"][0]), z);
                        Assert.That(under.Surface, Is.EqualTo(Text(want[0])), group + " " + name + " point " + p + " with a stage " + (world.Arena.Terrain != null ? "with no def" : "with no terrain"));
                        Same(under.Depth, want[1], group + " " + name + " point " + p + " depth");
                        asked++;
                    }
                }
            }
            TestContext.Out.WriteLine("a stage missing half the condition: " + asked + " rows, each the flat's");
        }
    }
}
