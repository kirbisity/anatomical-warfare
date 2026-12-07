// A4f (engine-review RULING-6, R6.1-R6.2): one JS kind is one C# class. world.climate is WORLD.heat.climates[place] itself (src/physics.js:2457,
// physics/heat.js:24), and intent.stance is STYLES[style].stance or WORLD.walk.stance itself, or a new object (physics.js:3358, :3369;
// stancefit.js:78). gen-config (KINDS) and gen-moves read those table entries into the census classes the places declare (Climate; Stance, Lunge,
// Guard), so the Tables hold the very objects a world holds, the port assigns them where the JS does, a record's listed rows bind by reference,
// and no table object is ever written.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class TableKindsTests
    {
        private static readonly Func<string, string> Read = name => SimFiles.Read("Data", name);
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(Read);

        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~");

        private static World Made(Tables tables, WorldOptions options) => Engine.Sim.CreateWorld(tables, new List<WorldEntry>(), options);

        /// <summary>
        /// The first man of the given records (in their order) who holds his style's whole stance (stancefit.js fitStance hands back the style's own
        /// object: his legs and breath hold all of it, his arms the guard), loaded with the Tables; null where none does.
        /// </summary>
        private static Fighter HoldingMan(IEnumerable<string> records, out World world)
        {
            foreach (string file in records) // js-for-of
            {
                world = new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(File.ReadAllText(file)));
                foreach (Fighter man in world.Fighters) // js-for-of
                {
                    if (man.Style == null || !T.Moves.Styles.ContainsKey(man.Style)) continue;
                    Stance own = T.Moves.Styles[man.Style].Stance;
                    if (ReferenceEquals(StanceFitFns.FitStance(new StanceFitTable(), own, man.Body, man.Stamina), own)) return man;
                }
            }
            world = null;
            return null;
        }

        /// <summary>The records taken before updateIntent (c7-3b's intent folders), then the duel's step-2 records, in path order.</summary>
        private static IEnumerable<string> IntentRecords()
        {
            var files = new List<string>();
            foreach (string fight in Directory.GetDirectories(Path.Combine(ProbeDir, "c7-3b"))) // js-for-of
            {
                string intent = Path.Combine(fight, "intent");
                if (!Directory.Exists(intent)) continue;
                foreach (string file in Directory.GetFiles(intent, "*.json")) if (Path.GetFileName(file) != "index.json") files.Add(file); // js-for-of
            }
            files.Sort(string.CompareOrdinal);
            var steps = new List<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(ProbeDir, "duel", "step2"), "*.json")) if (Path.GetFileName(file) != "world.json") steps.Add(file); // js-for-of
            steps.Sort(string.CompareOrdinal);
            files.AddRange(steps);
            return files;
        }

        /// <summary>createWorld's `climate: climateOf(climate ?? place)` (physics.js:2457): the config's own climate object, temperate where none is named.</summary>
        [Test]
        public void AMadeWorldHoldsTheConfigsOwnClimate()
        {
            CfgWorldHeatClimates climates = T.Config.World.Heat.Climates;
            Assert.That(Made(T, null).Climate, Is.SameAs(climates.Temperate), "none named: climates.temperate itself");
            Assert.That(Made(T, new WorldOptions { Climate = "carrhae" }).Climate, Is.SameAs(climates.Carrhae), "a named place's");
            Assert.That(Made(T, new WorldOptions { Climate = "nowhere" }).Climate, Is.SameAs(climates.Temperate), "a place no climate names: temperate");
            Assert.That(HeatFns.ClimateOf(T.Config, "mobei"), Is.SameAs(climates.Mobei));
            Assert.That(climates.Held("mobei"), Is.SameAs(climates.Mobei), "ConfigObject.Held gives a climate (Obj does not: it is not a ConfigObject)");
            Assert.That(climates.Obj("mobei"), Is.Null);
            var codec = new SnapshotCodec(T);
            Assert.That(codec.TableObjectAt("physics/config.js:WORLD.heat.climates.carrhae"), Is.SameAs(climates.Carrhae), "the path resolves to it");
            Assert.That(codec.TableObjectAt("physics/config.js:WORLD.runMode.stance"), Is.SameAs(T.Config.World.RunMode.Stance));
            Assert.That(codec.TableObjectAt("moves.js:STYLES.taekwondo.stance.guard"), Is.SameAs(T.Moves.Styles["taekwondo"].Stance.Guard));
            Assert.That(codec.TableObjectAt("moves.js:STYLES.jian.stance.lunge"), Is.SameAs(T.Moves.Styles["jian"].Stance.Lunge));
        }

        /// <summary>
        /// updateIntent's stance (physics.js:3358): standing, fitStance(style.stance), the style's own object where he holds all of it; walking,
        /// WORLD.walk.stance itself. Run on the first man who holds his whole stance, of c7-3b's records taken before updateIntent, then of the
        /// duel's step-2 records (c7-3b's men are all short of it: tired, or their arms). updateIntent stops today at A2's placeholders after
        /// the stance (physics.js:577 fitToSaddle, :1296 coverArms; the run's blendStance too), and the intent is the man's only at its end,
        /// so this test is Inconclusive until they are swapped; IntentFns' own stance members are proven below meanwhile.
        /// </summary>
        [Test]
        public void TheIntentHoldsTheTablesOwnStance()
        {
            foreach (bool walking in new[] { false, true }) // js-for-of
            {
                Fighter man = HoldingMan(IntentRecords(), out World world);
                Assert.That(man, Is.Not.Null, "a man of c7-3b's intent records or the duel's step-2 records who holds his whole stance");
                man.Walking = walking;
                man.Punch = null;
                man.Defence = null;
                man.Clinch = null;
                Stance own = T.Moves.Styles[man.Style].Stance;
                try
                {
                    IntentFns.UpdateIntent(world, man, 1.0 / 60);
                }
                catch (NotPortedException e)
                {
                    Assert.Inconclusive("updateIntent stops at a placeholder after the stance: " + e.Message);
                }
                Assert.That(man.Intent.Stance, Is.SameAs(walking ? T.Config.World.Walk.Stance : own), walking ? "WORLD.walk.stance itself" : "STYLES[style].stance itself");
            }
        }

        /// <summary>
        /// IntentFns' stance members, the code updateIntent's stance is made by (private, read here by reflection): FitStance gives the style's
        /// own object where he holds all of it, and a fitted copy where he does not; RunStance gives blendStance's `to`, WORLD.runMode.stance
        /// itself (:3358), or `{ ...WORLD.runMode.stance, width }` (:3369), a new object with its keys.
        /// </summary>
        [Test]
        public void TheIntentsStanceMembersHandOutTheTablesOwnObjects()
        {
            Fighter man = HoldingMan(IntentRecords(), out World world);
            Assert.That(man, Is.Not.Null, "a man of c7-3b's intent records or the duel's step-2 records who holds his whole stance");
            Stance own = T.Moves.Styles[man.Style].Stance;
            MethodInfo fit = typeof(IntentFns).GetMethod("FitStance", BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(World), typeof(Stance), typeof(Fighter) }, null);
            MethodInfo run = typeof(IntentFns).GetMethod("RunStance", BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(CfgWorld), typeof(double?) }, null);
            Assert.That(fit, Is.Not.Null, "IntentFns.FitStance(World, Stance, Fighter)");
            Assert.That(run, Is.Not.Null, "IntentFns.RunStance(CfgWorld, double?)");
            Assert.That(fit.Invoke(null, new object[] { world, own, man }), Is.SameAs(own), "fitStance(style.stance): the style's own object");
            man.Stamina = -1;
            var tired = (Stance)fit.Invoke(null, new object[] { world, own, man });
            Assert.That(tired, Is.Not.SameAs(own), "spent, he holds less of it: a copy");
            Assert.That(tired.Blade, Is.EqualTo(own.Blade), "the copy keeps the style's other keys");
            Assert.That(tired.Lunge, Is.SameAs(own.Lunge), "and its objects, shared");
            CfgWorld w = T.Config.World;
            Assert.That(run.Invoke(null, new object[] { w, null }), Is.SameAs(w.RunMode.Stance), "blendStance(..., WORLD.runMode.stance, runPose): the table's own");
            var wide = (Stance)run.Invoke(null, new object[] { w, (double?)0.3 });
            Assert.That(wide, Is.Not.SameAs(w.RunMode.Stance), "`{ ...WORLD.runMode.stance, width }`: a new object");
            Assert.That(wide.Width, Is.EqualTo(0.3));
            Assert.That(new[] { wide.Blade, wide.Crouch, wide.Lean, wide.GuardHeight, wide.Stagger.Value, wide.Even.Value },
                Is.EqualTo(new[] { w.RunMode.Stance.Blade, w.RunMode.Stance.Crouch, w.RunMode.Stance.Lean, w.RunMode.Stance.GuardHeight, w.RunMode.Stance.Stagger.Value, w.RunMode.Stance.Even.Value }));
            Assert.That(w.RunMode.Stance.Width, Is.EqualTo(0.4), "the table's own untouched");
        }

        /// <summary>
        /// A record that lists intent.stance (A4's re-record, moves.js in the identity list): the duel's longsword man's stance loads as
        /// STYLES.longsword.stance itself, and his world's climate as WORLD.heat.climates.temperate itself; no listed row loads unfit.
        /// </summary>
        [Test]
        public void ARecordedStanceAndClimateLoadAsTheTablesOwn()
        {
            SnapshotDoc doc = SnapshotDoc.Parse(File.ReadAllText(Path.Combine(ProbeDir, "duel", "step2", "000-before-begin.json")));
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(doc);
            var listed = new List<string>();
            foreach (KeyValuePair<object, string> row in codec.ListedObjects) listed.Add(row.Value); // js-for-of
            if (!listed.Contains("moves.js:STYLES.longsword.stance")) Assert.Inconclusive("the record lists no moves.js row: the fixtures before A4's commit 2 (E4b part 2) re-records them");
            int found = 0;
            foreach (Fighter man in world.Fighters) // js-for-of
            {
                if (man.Style != "longsword") continue;
                Assert.That(man.Intent.Stance, Is.SameAs(T.Moves.Styles["longsword"].Stance), "intent.stance === STYLES.longsword.stance");
                found++;
            }
            Assert.That(found, Is.GreaterThan(0), "the duel has a longsword man");
            Assert.That(world.Climate, Is.SameAs(T.Config.World.Heat.Climates.Temperate), "world.climate === WORLD.heat.climates.temperate");
            Assert.That(codec.UnfitTableRows, Is.Empty);
            Assert.That(codec.SaveProbe(world, Lifetime.Step).ToJson(), Is.EqualTo(doc.ToJson()), "saved: the record");
        }

        /// <summary>
        /// The table's stances and climates are never written (the JS never writes one: STYLES would change under every man): on Tables of their
        /// own, every phase of every committed duel record and of a made world is run (each phase as far as the C# reaches), and every table
        /// stance and climate is then a fresh Tables.Load's, value for value.
        /// </summary>
        [Test]
        public void TheTablesStancesAndClimatesAreNeverWritten()
        {
            Tables mine = Hacs.Content.HacsPack.LoadTables(Read);
            int ran = 0;
            foreach (string step in new[] { "step2", "step300" }) // js-for-of
            {
                foreach (string file in Directory.GetFiles(Path.Combine(ProbeDir, "duel", step), "*.json")) // js-for-of
                {
                    if (Path.GetFileName(file) == "world.json") continue;
                    var codec = new SnapshotCodec(mine);
                    World world = codec.LoadProbe(SnapshotDoc.Parse(File.ReadAllText(file)));
                    // (Each phase alone, as the phase tests run it, within the step's crowd grid as Stepping.Step runs it; a placeholder ends that
                    // phase only.)
                    foreach (StepPhase phase in Enum.GetValues(typeof(StepPhase))) // js-for-of
                    {
                        try
                        {
                            CrowdGridFns.WithCrowdGrid("step", world, () => Stepping.Run(world, phase, 1.0 / 60));
                            ran++;
                        }
                        catch (NotPortedException)
                        {
                        }
                    }
                    codec.SaveProbe(world, Lifetime.Step);
                }
            }
            World made = Made(mine, new WorldOptions { Climate = "carrhae" });
            for (int i = 0; i < 3; i++) Engine.Sim.Step(made, 1.0 / 60);
            Assert.That(ran, Is.GreaterThan(0), "some phases ran");
            Tables fresh = Hacs.Content.HacsPack.LoadTables(Read);
            int compared = 0;
            foreach (KeyValuePair<string, StyleSpec> style in fresh.Moves.Styles) // js-for-of
            {
                SameValues(mine.Moves.Styles[style.Key].Stance, style.Value.Stance, "STYLES." + style.Key + ".stance");
                compared++;
            }
            CfgWorldHeatClimates climates = fresh.Config.World.Heat.Climates;
            foreach (string place in climates.Keys()) // js-for-of
            {
                SameValues(mine.Config.World.Heat.Climates.Held(place), climates.Held(place), "WORLD.heat.climates." + place);
                compared++;
            }
            SameValues(mine.Config.World.Walk.Stance, fresh.Config.World.Walk.Stance, "WORLD.walk.stance");
            SameValues(mine.Config.World.RunMode.Stance, fresh.Config.World.RunMode.Stance, "WORLD.runMode.stance");
            Assert.That(compared, Is.EqualTo(fresh.Moves.Styles.Count + 30));
        }

        /// <summary>
        /// R6.3, the key log on Stance: a table stance holds its keys in the data's order, and a stance code makes from one holds the JS's:
        /// blendStance's `{ ...from }` then each of `to`'s keys (physics.js:1506-1510: a key `from` lacks goes last), fitStance's
        /// `{ ...stance }` then its writes (stancefit.js:78-91: guardHeight last where the stance lacked it). The codec saves a new stance in
        /// its log's order: taekwondo running is `...guardHeight, weight, guard, stagger, even`.
        /// </summary>
        [Test]
        public void AStanceMadeFromTheTablesHoldsTheJsKeyOrder()
        {
            Stance run = T.Config.World.RunMode.Stance;
            Stance taekwondo = T.Moves.Styles["taekwondo"].Stance;
            Stance longsword = T.Moves.Styles["longsword"].Stance;
            string[] core = { "blade", "crouch", "width", "lean", "guardHeight" };
            string[] taekwondoKeys = { "blade", "crouch", "width", "lean", "guardHeight", "weight", "guard" };
            Assert.That(KeysOf(taekwondo), Is.EqualTo(taekwondoKeys), "STYLES.taekwondo.stance, moves.js's order");
            Assert.That(KeysOf(longsword), Is.EqualTo(core), "STYLES.longsword.stance");
            Assert.That(KeysOf(run), Is.EqualTo(new[] { "blade", "crouch", "width", "lean", "guardHeight", "stagger", "even" }), "WORLD.runMode.stance");
            Assert.That(KeysOf(T.Config.World.Walk.Stance), Is.EqualTo(core), "WORLD.walk.stance");
            Stance running = WeaponIntentFns.BlendStance(taekwondo, run, 0.5);
            Assert.That(KeysOf(running), Is.EqualTo(new[] { "blade", "crouch", "width", "lean", "guardHeight", "weight", "guard", "stagger", "even" }), "taekwondo running");
            Assert.That(KeysOf(WeaponIntentFns.BlendStance(longsword, run, 0.5)), Is.EqualTo(new[] { "blade", "crouch", "width", "lean", "guardHeight", "stagger", "even" }), "a five-key style running");
            Assert.That(KeysOf(taekwondo), Is.EqualTo(taekwondoKeys), "the table's own log untouched");
            // (Saved: the duel's first man given taekwondo's running stance, a new object with its log; its guard is the table's, a reference.)
            World world = new SnapshotCodec(T).LoadProbe(SnapshotDoc.Parse(File.ReadAllText(Path.Combine(ProbeDir, "duel", "step2", "000-before-begin.json"))));
            world.Fighters[0].Intent.Stance = running;
            string saved = new SnapshotCodec(T).SaveProbe(world, Lifetime.Step).ToJson();
            const string number = "[^,{}]*";
            string row = "\\{\"o\":\\{\"blade\":" + number + ",\"crouch\":" + number + ",\"width\":" + number + ",\"lean\":" + number + ",\"guardHeight\":" + number
                + ",\"weight\":" + number + ",\"guard\":\\{\"r\":\\d+\\},\"stagger\":" + number + ",\"even\":" + number + "\\}\\}";
            Assert.That(Regex.IsMatch(saved, row), Is.True, "the codec writes taekwondo's running stance in its log's order");
            // fitStance on a stance lacking guardHeight, held by a man who cannot hold it (spent): a copy, guardHeight its last key.
            Fighter man = world.Fighters[0];
            var lacking = new Stance { Blade = 0.4, Crouch = 0.3, Width = 1.2, Lean = 0.06, GuardHeight = double.NaN };
            lacking.JsKeysFrom("blade", "crouch", "width", "lean");
            Stance fitted = StanceFitFns.FitStance(new StanceFitTable(), lacking, man.Body, -1);
            Assert.That(fitted, Is.Not.SameAs(lacking), "spent: a copy");
            Assert.That(KeysOf(fitted), Is.EqualTo(core), "`{ ...stance }`, then guardHeight, new, last");
            Assert.That(KeysOf(lacking), Is.EqualTo(new[] { "blade", "crouch", "width", "lean" }), "the stance's own log untouched");
        }

        /// <summary>A stance's keys by its key log, in order (null where it has none).</summary>
        private static string[] KeysOf(Stance stance)
        {
            JsKeyLog log = ((IJsKeyLogged)stance).KeyLog;
            if (log == null) return null;
            var keys = new string[log.Count];
            for (int i = 0; i < keys.Length; i++) keys[i] = log.KeyAt(i);
            return keys;
        }

        /// <summary>Two objects of one class equal field by field: numbers by their bits, arrays element by element, objects in turn.</summary>
        private static void SameValues(object a, object b, string where)
        {
            if (a == null || b == null)
            {
                Assert.That(a == null && b == null, Is.True, where + ": one is null");
                return;
            }
            Assert.That(a.GetType(), Is.EqualTo(b.GetType()), where);
            if (a is double x)
            {
                Assert.That(BitConverter.DoubleToInt64Bits(x), Is.EqualTo(BitConverter.DoubleToInt64Bits((double)b)), where);
                return;
            }
            if (a is double[] xs)
            {
                var ys = (double[])b;
                Assert.That(xs.Length, Is.EqualTo(ys.Length), where);
                for (int i = 0; i < xs.Length; i++) SameValues(xs[i], ys[i], where + "[" + i + "]");
                return;
            }
            foreach (FieldInfo field in a.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)) // js-for-of
                SameValues(field.GetValue(a), field.GetValue(b), where + "." + field.Name);
        }
    }
}
