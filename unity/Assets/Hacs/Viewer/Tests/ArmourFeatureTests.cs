using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using UnityEngine;
using SimArena = Hacs.Sim.Engine.Arena;
using SimWorld = Hacs.Sim.Engine.World;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// F5 (gv-units): the loft features ported for the custom-battle units build for the men who wear them. Each unit is made as
    /// UnitSheets makes it (custombattle.js customUnitsOf, themed in the red corner's colours), recorded one step, and his lofted armour
    /// built from the record: it builds (no NotSupported), has faces, every point finite and within reach of his body. The men drawn right
    /// before keep their armour: see <see cref="TheUnitsDrawnBeforeStillBuild"/> (and HACS_ARMOUR_TSV writes each man's vertex count and a
    /// sum of his points, to set beside the same run before a change).
    /// </summary>
    public class ArmourFeatureTests
    {
        // (the lofted armour whole, a kit's wearer's too: under his kit only what shows of it is made)
        private bool _kits;

        [SetUp]
        public void WithoutKits() { _kits = KitShelf.On; KitShelf.On = false; }

        [TearDown]
        public void KitsAsTheyWere() => KitShelf.On = _kits;

        private const double Dt = 1.0 / 60;

        private static CustomBattles _custom;
        private static ArmyThemes _themes;
        private static FactionBook _factions;

        private static void Load()
        {
            if (_custom != null) return;
            var data = CSharpSim.Data;
            Tables t = data.T;
            _factions = new FactionBook(t, FactionsTables.Load());
            var roster = new RosterCards(t, _factions, RosterCardsTables.Load(), data.ReadData);
            _themes = new ArmyThemes(t, ArmyThemesTables.Load());
            var cast = new CastMakers(t, CastTables.Load());
            var scenarios = new Scenarios(t, cast, ScenariosTables.Load(), _themes);
            var cost = new ArmyCost(t, ArmyCostTables.Load());
            var muster = new Muster(t, _factions, scenarios, _themes, MusterTables.Load());
            var armies = new RandomArmy(t, _factions, roster, scenarios, cost, _themes, muster, RandomArmyTables.Load());
            var editor = new UnitEditor(t, cost, cast, UnitEditTables.Load());
            _custom = new CustomBattles(t, _factions, roster, scenarios, cost, _themes, muster, armies, editor, CustomBattleTables.Load());
        }

        /// <summary>Every custom-battle unit by id, as UnitSheets makes it (the first faction's to name it), themed red.</summary>
        internal static Dictionary<string, BodyInputs> Units(Func<string, bool> wanted)
        {
            Load();
            var units = new Dictionary<string, BodyInputs>();
            foreach (CustomFaction faction in _custom.CustomFactions())
            {
                LevelPlain red = _themes.FactionThemes(new[] { faction.Key }, new[] { faction.Key }, _factions.PolityKey)["red"];
                foreach (SetupUnit unit in _custom.CustomUnitsOf(faction.Key))
                {
                    if (units.ContainsKey(unit.Id) || !wanted(unit.Id)) continue;
                    BodyInputs raw;
                    try { raw = unit.MakeAt(0); }
                    catch (Exception) { continue; }
                    try { units[unit.Id] = _themes.ThemedMan(raw, red); }
                    catch (Exception) { units[unit.Id] = raw; }
                }
            }
            return units;
        }

        /// <summary>The men recorded one step in a line, far apart, red (UnitSheets.MakeWorld), and their records.</summary>
        internal static RecordedJsFrames Record(List<BodyInputs> men)
        {
            var data = CSharpSim.Data;
            Tables t = data.T;
            var content = new WorldContent(PlaceLieTables.Load(), new ArmyCost(t, ArmyCostTables.Load()));
            const double spacing = 7;
            var entries = new List<WorldEntry>(men.Count);
            var layout = new double[men.Count][];
            for (int i = 0; i < men.Count; i++)
            {
                entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(men[i]), Corner = "red" });
                layout[i] = new[] { 0.0, (i - (men.Count - 1) / 2.0) * spacing };
            }
            var arena = new SimArena { HalfX = 24, HalfZ = Math.Max(14, men.Count * spacing / 2 + 8) };
            arena.JsKeysFrom("halfX", "halfZ");
            var formation = new OrderedMap<string, SideOrder>();
            formation["red"] = new SideOrder { Layout = layout, Front = 0 };
            var options = new WorldOptions { Seed = 1, Arena = arena, Rules = new Rules { NoStandards = true }, Place = null, Formation = formation };
            var none = new OrderedSet<double>();
            var start = new BattleStart
            {
                Key = "f5-armour", Title = "F5 armour", Place = null, Made = "createWorld", Driver = "replay",
                Make = () =>
                {
                    SimWorld world = global::Hacs.Sim.Engine.Sim.CreateWorld(t, entries, content.Given(options));
                    world.LargeBattle = false;
                    world.SimQuality = "high";
                    return world;
                },
                Step = w =>
                {
                    Hacs.Game.SimStep.ThinkAll(data.Ai, w, Dt, none);
                    Stepping.Step(w, Dt);
                },
            };
            byte[] bytes = BattleRecorder.RecordBytes(t, data.Faces, start, new BattleRun { Steps = 1, Stride = 1 }, out _);
            return RecordedJsFrames.FromBytes(bytes);
        }

        /// <summary>Each man of the record's lofted armour (null: not lofted), or the pipeline's note why not.</summary>
        private static List<(string id, FitFinal built, string note, BodyRecord body)> Built(List<string> ids, List<BodyInputs> men)
        {
            BaseRig[] rigs = BaseRig.Shared();
            Assert.NotNull(rigs, "the baked base body");
            var all = new List<(string, FitFinal, string, BodyRecord)>();
            // (eight men a world, as the sheets draw them)
            for (int from = 0; from < men.Count; from += 8)
            {
                int n = Math.Min(8, men.Count - from);
                RecordedJsFrames record = Record(men.GetRange(from, n));
                Assert.AreEqual(n, record.FighterCount, "every man recorded");
                for (int i = 0; i < n; i++)
                {
                    FighterInfo info = record.Fighter(i);
                    string id = ids[from + i];
                    if (info.Body?.Base == null || info.Dress == null) { all.Add((id, null, "not lofted", info.Body)); continue; }
                    try
                    {
                        ArmourDress dress = ArmourPipeline.DressOf(info.Dress);
                        if (dress == null) { all.Add((id, null, "no dress", info.Body)); continue; }
                        all.Add((id, ArmourPipeline.Build(info.Body, dress, rigs[info.Body.Has(BodyRecord.Female) ? 1 : 0]), null, info.Body));
                    }
                    catch (NotSupportedException e) { all.Add((id, null, e.Message, info.Body)); }
                }
            }
            return all;
        }

        private static void Sane(string id, FitFinal built, BodyRecord body)
        {
            Assert.NotNull(built, id + ": built");
            Assert.Greater(built.Vertices, 0, id + ": vertices");
            Assert.Greater(built.Indices.Length, 0, id + ": faces");
            Assert.AreEqual(built.Vertices * 3, built.Positions.Length, id + ": positions");
            var lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var hi = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int v = 0; v < built.Vertices; v++)
            {
                var p = new Vector3(built.Positions[v * 3], built.Positions[v * 3 + 1], built.Positions[v * 3 + 2]);
                Assert.IsFalse(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z), id + ": point " + v + " finite");
                lo = Vector3.Min(lo, p);
                hi = Vector3.Max(hi, p);
            }
            foreach (int index in built.Indices) Assert.IsTrue(index >= 0 && index < built.Vertices, id + ": index in range");
            Vector3 size = hi - lo;
            double tall = body.HeightM;
            // (his armour about as tall as he is, from the shins to the neck: not a point, not a spike far out past him; a robot dog's height is
            // its back's, its kit's shell, laid along a man's frame, half as tall again)
            Assert.Greater(size.y, tall * 0.5, id + ": armour height " + size);
            Assert.Less(size.y, tall * 1.5, id + ": armour height " + size);
            Assert.Less(Math.Max(size.x, size.z), tall * 1.2, id + ": armour breadth " + size);
        }

        /// <summary>Units that wear each ported feature (units.tsv of the baseline sheets: drawn bare for it).</summary>
        [TestCase("rigidBreastplate", "lords.foot.bow,nanban,cuirassier,hidalgo,vocPikeman,doppelsoeldner")]
        [TestCase("lamellar", "oyoroi,naginata,archer,raiders.samurai.katana,west.samurai.archerYumi")]
        [TestCase("lacedScales", "guanYu,hanCrossbow,hanShield,han.crossbow.nu")]
        [TestCase("skirtBands", "bayara,banners.bayaraFoot.dao,banners.bayaraFoot.spear")]
        [TestCase("paintFor", "jaguar,inca.lord.champi,inca.commoner.champi,ironPagoda,gorilla")]
        [TestCase("hangingBelly", "sumo,scissor")]
        [TestCase("rags", "starved")]
        [TestCase("sleeveFlare", "sohei")]
        [TestCase("joust", "maximilian")]
        [TestCase("coatOver", "joan")]
        [TestCase("corsetAndGown", "ladyAshford")]
        [TestCase("robeCollar", "ronin,koxinga.ronin.ronin,raiders.ronin.ronin,swordSaint,judo,taekwondo")]
        [TestCase("tailoredAndCreased", "lordAshford")]
        [Timeout(600000)]
        public void TheFeatureBuildsForTheUnitsThatWearIt(string feature, string unitIds)
        {
            var want = new List<string>(unitIds.Split(','));
            Dictionary<string, BodyInputs> units = Units(want.Contains);
            var ids = new List<string>();
            var men = new List<BodyInputs>();
            foreach (string id in want)
            {
                Assert.IsTrue(units.ContainsKey(id), feature + ": unit " + id + " made");
                ids.Add(id);
                men.Add(units[id]);
            }
            var log = new StringBuilder(feature + ":\n");
            foreach (var (id, built, note, body) in Built(ids, men))
            {
                Assert.IsNull(note, id + " (" + feature + ")");
                Sane(id, built, body);
                log.Append(id).Append(": ").Append(built.Vertices).Append(" vertices\n");
            }
            Debug.Log(log);
        }

        /// <summary>
        /// The wrapped robe's collar (wrappedCollarOn, laid with decalOn) is laid again on the robe once the robe is fitted to the base body (relayDecals):
        /// every point of it lies by the robe's face it was laid on (its host: within a few centimetres), the opening and the four bands there (and long
        /// hakama's board).
        /// </summary>
        [Test, Timeout(600000)]
        public void TheRobeCollarLiesOnTheFittedRobe()
        {
            var want = new List<string> { "ronin", "judo", "taekwondo" };
            Dictionary<string, BodyInputs> units = Units(want.Contains);
            var men = new List<BodyInputs>();
            foreach (string id in want) men.Add(units[id]);
            RecordedJsFrames record = Record(men);
            BaseRig[] rigs = BaseRig.Shared();
            for (int i = 0; i < want.Count; i++)
            {
                FighterInfo info = record.Fighter(i);
                ArmourDress dress = ArmourPipeline.DressOf(info.Dress);
                FitMesh mesh = ArmourPipeline.Fitted(info.Body, dress, rigs[info.Body.Has(BodyRecord.Female) ? 1 : 0], out _);
                // (the opening and four bands; over long hakama, their board behind as well)
                Assert.AreEqual(want[i] == "ronin" ? 6 : 5, mesh.DecalCount, want[i] + ": the opening and four bands (and a board)");
                Assert.Greater(mesh.DecalHosts.Count, 0, want[i] + ": hosts");
                var off = new List<double>();
                foreach (KeyValuePair<int, (int vertex, double share)[]> entry in mesh.DecalHosts)
                {
                    Vector3 at = ToV(mesh.P(entry.Key));
                    Vector3 host = Vector3.zero;
                    foreach (var (other, share) in entry.Value) host += ToV(mesh.P(other)) * (float)share;
                    off.Add((at - host).magnitude);
                }
                off.Sort();
                double typical = off[off.Count / 2], most = off[(int)(off.Count * 0.95)], worst = off[off.Count - 1];
                Debug.Log(want[i] + ": " + off.Count + " collar points off the robe: median " + typical.ToString("F4") + " m, 95% " + most.ToString("F4") + " m, farthest " + worst.ToString("F4") + " m");
                // (a band lies 4.5-12.5 mm proud; a taut board drawn flat across the hollow of the back, and a point past the robe's edge standing by its
                // row's last, a little further)
                Assert.Less(typical, 0.015, want[i] + ": the collar on the fitted robe (median)");
                Assert.Less(most, 0.03, want[i] + ": the collar on the fitted robe (95%)");
                Assert.Less(worst, 0.08, want[i] + ": the collar on the fitted robe (farthest)");
            }
        }

        private static Vector3 ToV(D3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);

        /// <summary>
        /// Every custom-battle unit: each builds or names the feature still not ported, and every one that built builds sane. With HACS_ARMOUR_TSV set, a
        /// line a man (id, vertices, a sum of his points, or the note) is written there, to be set beside the same before a change: the men drawn
        /// before are unchanged.
        /// </summary>
        [Test, Timeout(1800000)]
        public void TheUnitsDrawnBeforeStillBuild()
        {
            Dictionary<string, BodyInputs> units = Units(_ => true);
            var ids = new List<string>(units.Keys);
            var men = new List<BodyInputs>();
            foreach (string id in ids) men.Add(units[id]);
            var tsv = new StringBuilder();
            int drawn = 0, bare = 0;
            var insane = new StringBuilder();
            foreach (var (id, built, note, body) in Built(ids, men))
            {
                if (built != null)
                {
                    drawn++;
                    try { Sane(id, built, body); }
                    catch (AssertionException e) { insane.Append(e.Message.Trim()).Append('\n'); }
                    double sum = 0;
                    for (int k = 0; k < built.Positions.Length; k++) sum += built.Positions[k] * (1 + k % 7);
                    tsv.Append(id).Append('\t').Append(built.Vertices).Append('\t').Append(sum.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
                }
                else
                {
                    if (note != "not lofted") bare++;
                    tsv.Append(id).Append("\t-\t").Append(note).Append('\n');
                }
            }
            string path = Environment.GetEnvironmentVariable("HACS_ARMOUR_TSV");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, tsv.ToString());
            Debug.Log("[f5] " + drawn + " men built, " + bare + " bare of " + ids.Count + " units");
            Assert.Greater(drawn, 0);
            Assert.AreEqual("", insane.ToString(), "every man built is sane");
        }
    }
}
