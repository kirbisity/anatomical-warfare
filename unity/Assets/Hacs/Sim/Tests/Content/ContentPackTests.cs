// C-CUT (PARITY D57; unity/Docs~/lead/CONTENT-PACK.md): the content pack's files. (b) every file loads, writes and loads again to the
// same data and text; (c) a battle added as one data file is listed and runs to its end; the folder lists sorted ordinal. Proof (a) (the
// worlds from the pack against the old tables) ran once before the old tables went: its hash list is in unity/Docs~/lead/needs/c-cut.md.
using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class ContentPackTests
    {
        /// <summary>The battle file the pack ships as proof (c): two knights against two ashigaru spearmen on the field, no code.</summary>
        internal const string Skirmish = "field-skirmish";

        private static DataFolder Pack => DataFolder.Content();

        /// <summary>Every file of the pack, by its path: tables/*.json and battles/*.json.</summary>
        internal static List<string> PackFiles()
        {
            var files = new List<string>();
            string[] folders = { "tables", BattleFiles.Folder };
            for (int f = 0; f < folders.Length; f++)
            {
                List<string> names = Pack.List(folders[f]);
                for (int i = 0; i < names.Count; i++) files.Add(folders[f] + "/" + names[i]);
            }
            return files;
        }

        /// <summary>Two nodes hold the same data: kinds, keys in order, numbers bit for bit (one NaN), strings and items.</summary>
        internal static string Differs(DataNode a, DataNode b, string at)
        {
            if (a.IsObject != b.IsObject || a.IsArray != b.IsArray || a.IsSet != b.IsSet || a.IsNumber != b.IsNumber || a.IsString != b.IsString
                || a.IsBool != b.IsBool || a.IsNull != b.IsNull) return at + ": kinds differ";
            if (a.IsNumber)
                return SimFiles.Canonical(a.Number()) == SimFiles.Canonical(b.Number()) ? null : at + ": " + a.Number().ToString("R") + " against " + b.Number().ToString("R");
            if (a.IsString) return a.Text() == b.Text() ? null : at + ": text differs";
            if (a.IsBool) return a.Bool() == b.Bool() ? null : at + ": bool differs";
            if (a.IsNull) return null;
            if (a.IsObject)
            {
                var keysA = new List<string>();
                var keysB = new List<string>();
                foreach (KeyValuePair<string, DataNode> m in a.Members) keysA.Add(m.Key); // js-for-of
                foreach (KeyValuePair<string, DataNode> m in b.Members) keysB.Add(m.Key); // js-for-of
                if (string.Join("\u0001", keysA) != string.Join("\u0001", keysB)) return at + ": keys differ";
                for (int i = 0; i < keysA.Count; i++)
                {
                    string d = Differs(a[keysA[i]], b[keysA[i]], at + "." + keysA[i]);
                    if (d != null) return d;
                }
                return null;
            }
            if (a.Items.Count != b.Items.Count) return at + ": lengths differ";
            for (int i = 0; i < a.Items.Count; i++)
            {
                string d = Differs(a.Items[i], b.Items[i], at + "[" + i + "]");
                if (d != null) return d;
            }
            return null;
        }

        // ---- (b) round trip ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void EveryPackFileLoadsWritesAndLoadsAgainToTheSameDataAndText()
        {
            List<string> files = PackFiles();
            Assert.That(files, Does.Contain("tables/scenarios.json").And.Contain("battles/" + Skirmish + ".json"));
            Assert.That(files.Count, Is.EqualTo(23), "the eleven content tables (CONTENT-PACK.md section 1), the seven item tables (K-PACK), the armour build, the two place tables (P-WIRE: bakedfloors, softground), the skirmish and the sandbox");
            for (int i = 0; i < files.Count; i++)
            {
                string text = Pack.Read(files[i]).Replace("\r\n", "\n");
                DataNode first = Data.Parse(text, files[i]);
                string written = DataWrite.Pretty(first);
                DataNode again = Data.Parse(written, files[i]);
                Assert.That(Differs(first, again, files[i]), Is.Null, "load, write, load: the data");
                Assert.That(written, Is.EqualTo(text), files[i] + ": the writer's text is the file's");
            }
        }

        [Test]
        public void TheWriterKeepsWhatJsonCannotHold()
        {
            const string text = "{\"version\":1,\"n\":[{\"$number\":\"-0\"},{\"$number\":\"NaN\"},{\"$number\":\"Infinity\"},{\"$number\":\"-Infinity\"},0.1,1e+21,5e-324,-1.7976931348623157e+308],\"s\":{\"$set\":[\"a\",\"b\"]},\"t\":\"\\u0001\\n\\\"é\"}";
            DataNode first = Data.Parse(text, "t");
            DataNode again = Data.Parse(DataWrite.Pretty(first), "t");
            Assert.That(Differs(first, again, "t"), Is.Null);
            Assert.That(again["s"].IsSet, Is.True);
            Assert.That(BitConverter.DoubleToInt64Bits(again["n"][0].Number()), Is.EqualTo(BitConverter.DoubleToInt64Bits(-0.0)));
        }

        // ---- the folder's order -----------------------------------------------------------------------------------------------------------

        [Test]
        public void AFolderListsItsJsonFilesSortedOrdinal()
        {
            string dir = Path.Combine(Path.GetTempPath(), "hacs-datafolder-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(dir, "battles"));
            try
            {
                string[] names = { "a.json", "B.json", "_c.json", "10.json", "9.json", "b.txt" };
                for (int i = 0; i < names.Length; i++) File.WriteAllText(Path.Combine(dir, "battles", names[i]), "{\"version\":1}");
                List<string> listed = DataFolder.At(dir).List("battles");
                Assert.That(listed, Is.EqualTo(new[] { "10.json", "9.json", "B.json", "_c.json", "a.json" }), "ordinal: digits, capitals, '_', small letters");
                var held = new OrderedMap<string, string> { ["battles/z.json"] = "{}", ["battles/A.json"] = "{}", ["tables/x.json"] = "{}", ["battles/sub/y.json"] = "{}" };
                Assert.That(DataFolder.OfTexts(held).List("battles"), Is.EqualTo(new[] { "A.json", "z.json" }));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        // ---- (c) a battle as one data file ------------------------------------------------------------------------------------------------

        [Test]
        public void ABattleAddedAsOneDataFileIsListedAndRunsToItsEnd()
        {
            PackKit kit = PackKit.Of(Pack);
            var battles = new BattleFiles(Pack);
            List<string> list = battles.List(kit.Scenarios);
            Assert.That(list, Does.Contain(Skirmish), "the battle file is in the list the game offers");
            Assert.That(list.IndexOf(Skirmish), Is.GreaterThanOrEqualTo(kit.Scenarios.Keys().Count), "after SCENARIOS' levels");
            LevelPlain battle = battles.Read(Skirmish, kit.Custom);
            Hacs.Sim.AI.AiData ai = Hacs.Sim.AI.AiData.Load(name => SimFiles.Read("Data", name));
            // (the whole createSim, as the game starts a battle: Battle Mode's generals armed)
            // (on some seeds, about one in three of them, the last man with a short sword keeps out of two knights' reach on the open field for longer than the ten minutes)
            World world = null;
            int steps = 0;
            for (int seed = 8; seed < 14 && (world == null || Engine.Sim.BoutWinner(world) == null); seed++)
            {
                world = kit.CustomWorld(battle, seed, ai);
                Assert.That(world.Fighters.Count, Is.GreaterThanOrEqualTo(4), "the four men, and any guards Battle Mode gives the generals");
                const double dt = 1.0 / 60;
                for (steps = 0; steps < 60 * 600 && Engine.Sim.BoutWinner(world) == null; steps++)
                {
                    Hacs.Sim.AI.Think.ThinkAll(ai, world, dt);
                    Stepping.Step(world, dt);
                }
            }
            string winner = Engine.Sim.BoutWinner(world);
            TestContext.Out.WriteLine("(c) " + Skirmish + ": " + steps + " steps, winner " + (winner ?? "none"));
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter f = world.Fighters[i];
                TestContext.Out.WriteLine("(c)   " + f.Corner + " #" + i + " in fight " + Hacs.Sim.Physics.IntentFns.InFight(f) + " at "
                    + f.Root[0].ToString("0.00") + ", " + f.Root[f.Root.Length - 1].ToString("0.00"));
            }
            Assert.That(winner, Is.Not.Null, "on one of six seeds at least the battle reaches its end within ten minutes");
        }

        [Test]
        public void TheCustomBattleScreenSavesABattleFileThatReadsBack()
        {
            PackKit kit = PackKit.Of(Pack);
            LevelPlain battle = new BattleFiles(Pack).Read(Skirmish, kit.Custom);
            DataFolder saved = DataFolder.OfTexts(new OrderedMap<string, string>());
            BattleFiles.Write(saved, "mine", battle, kit.Custom);
            var files = new BattleFiles(saved);
            Assert.That(files.Keys(), Is.EqualTo(new[] { "mine" }));
            Assert.That(files.Read("mine", kit.Custom).Json(), Is.EqualTo(battle.Json()), "saved and read back, the same battle");
            Assert.That(kit.Custom.ReadCustomBattle(BattleFiles.Storage(saved, "mine")).Json(), Is.EqualTo(battle.Json()), "the screen's own read");
            Assert.That(() => BattleFiles.Storage(saved, "Mine"), Throws.ArgumentException, "no capitals in a key (one file on NTFS, two elsewhere)");
            Assert.That(() => new BattleFiles(Pack, DataFolder.OfTexts(new OrderedMap<string, string> { ["battles/" + Skirmish + ".json"] = "{}" })).Keys(), Throws.InstanceOf<FormatException>());
        }
    }
}
