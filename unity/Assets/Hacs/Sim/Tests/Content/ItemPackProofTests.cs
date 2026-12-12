// K-PACK (PARITY D57; CONTENT-PACK.md, ENGINE-ARCHITECTURE.md S3/S4): the engine's item tables (weapons, loadout, outfits, outfit sets,
// peoples, horses, robot dogs) read all their data from the content pack (tables/*.json, one file per module: what the C# embedded and what
// Sim/Data's weapons.json, outfits.json and horses.json held) through the DataFolder Tables.Load is given. The old tables are fixtures
// (Tests/Fixtures~/k-pack-old: tables/ each class's embedded JSON at 65303d99 verbatim, data/ Sim/Data's three files verbatim), and the pack's
// files are their conversion (the Explicit converter below, the pack's writer DataWrite).
// Proof: A1 the files as data, pinned to the old tables while the migration is proved (PinnedToOldTables), then their own round trip; A2 every
// battle's world 0 (and every card's man) and A4 twelve worlds stepped 60 ticks, from the pack against the old tables' lists (a2-old.txt,
// a4-old.txt: recorded at ba83c554, where the old tables still loaded live beside the pack in one process). HACS_KPACK_HASHES and
// HACS_KPACK_STEPS name files for the lists (unity/Docs~/lead/needs/k-pack.md).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class ItemPackProofTests
    {
        /// <summary>
        /// A1's switch (CONTENT-PACK.md "K-PACK"): true while the migration is proved, A1 holds the pack's item files to the old tables; false
        /// once it has landed, A1 holds each file to its own round trip, so a data edit is a data edit and no fixture changes with it. The
        /// pinned check stays runnable by name (ProofA1_PinnedToTheOldTables).
        /// </summary>
        internal static readonly bool PinnedToOldTables = false;

        /// <summary>Each item table's pack file, the root its node paths (and so its links) start with, and the Sim/Data file it absorbed.</summary>
        private static readonly (string File, string Root, string SimData)[] Items =
        {
            (WeaponsTables.File, WeaponsTables.Root, "weapons.json"), (LoadoutTables.File, LoadoutTables.Root, null),
            (OutfitsTables.File, OutfitsTables.Root, "outfits.json"), (OutfitSetsTables.File, OutfitSetsTables.Root, null),
            (PeoplesTables.File, PeoplesTables.Root, null), (HorsesTables.File, HorsesTables.Root, "horses.json"),
            (RobotDogsTables.File, RobotDogsTables.Root, null),
        };

        private static string ReadData(string name) => SimFiles.Read("Data", name);

        private static string OldFolder => Path.Combine(SimFiles.Root, "Tests", "Fixtures~", "k-pack-old");

        private static DataFolder Old() => DataFolder.At(OldFolder);

        /// <summary>A node as compact JSON in the data format, each string passed through <paramref name="text"/> (the links' renaming).</summary>
        private static void Json(StringBuilder s, DataNode n, Func<string, string> text)
        {
            if (n.IsNull) s.Append("null");
            else if (n.IsBool) s.Append(n.Bool() ? "true" : "false");
            else if (n.IsNumber) s.Append(DataWrite.NumberText(n.Number()));
            else if (n.IsString) s.Append(JsJson.Quoted(text(n.Text())));
            else if (n.IsArray || n.IsSet)
            {
                s.Append(n.IsSet ? "{\"$set\":[" : "[");
                for (int i = 0; i < n.Items.Count; i++)
                {
                    if (i > 0) s.Append(',');
                    Json(s, n.Items[i], text);
                }
                s.Append(n.IsSet ? "]}" : "]");
            }
            else
            {
                s.Append('{');
                bool first = true;
                foreach (KeyValuePair<string, DataNode> m in n.Members) // js-for-of
                {
                    if (!first) s.Append(',');
                    first = false;
                    s.Append(JsJson.Quoted(m.Key)).Append(':');
                    Json(s, m.Value, text);
                }
                s.Append('}');
            }
        }

        private static string Json(DataNode n, Func<string, string> text)
        {
            var s = new StringBuilder();
            Json(s, n, text);
            return s.ToString();
        }

        /// <summary>A link path of the Sim/Data file (its root the file's name) as the merged file names it (its root the class's).</summary>
        private static Func<string, string> Renamed(string simData, string root) =>
            p => simData != null && p.StartsWith(simData + ".", StringComparison.Ordinal) ? root + p.Substring(simData.Length) : p;

        /// <summary>
        /// The old module's data as one file: its own tables (the embedded JSON), then Sim/Data's in their order, then the links with Sim/Data's
        /// paths renamed to the file's root. The converter writes this; the pinned A1 holds the pack to it.
        /// </summary>
        private static DataNode OldMerged(int i)
        {
            DataNode own = Data.Parse(Old().Read(Items[i].File), Items[i].Root);
            if (Items[i].SimData == null) return own;
            DataNode sim = Data.Parse(Old().Read("data/" + Items[i].SimData), Items[i].SimData);
            var s = new StringBuilder("{\"version\":").Append(DataWrite.NumberText(own["version"].Number())).Append(",\"source\":").Append(JsJson.Quoted(own["source"].Text()))
                .Append(",\"tables\":{");
            bool first = true;
            foreach (DataNode tables in new[] { own["tables"], sim["tables"] })
                foreach (KeyValuePair<string, DataNode> m in tables.Members) // js-for-of
                {
                    if (!first) s.Append(',');
                    first = false;
                    s.Append(JsJson.Quoted(m.Key)).Append(':').Append(Json(m.Value, t => t));
                }
            s.Append("},\"links\":").Append(Json(own["links"], Renamed(Items[i].SimData, Items[i].Root))).Append('}');
            return Data.Parse(s.ToString(), Items[i].Root);
        }

        /// <summary>
        /// The converter (run once, by name): each old module's data as one file (<see cref="OldMerged"/>), written in the pack's layout to the
        /// game's pack. Never a hand copy; numbers keep their exact value (Js.NumberToString writes the shortest text that reads back the same).
        /// </summary>
        [Test, Explicit("the one-time converter: writes Content/tables from Fixtures~/k-pack-old; run by name")]
        public void Converter_WritesEachItemTableToThePackFromTheOldTables()
        {
            DataFolder pack = DataFolder.Content();
            for (int i = 0; i < Items.Length; i++)
            {
                DataNode table = OldMerged(i);
                string text = DataWrite.Pretty(table);
                Assert.That(ContentPackTests.Differs(table, Data.Parse(text, Items[i].Root), Items[i].File), Is.Null, Items[i].File);
                pack.Write(Items[i].File, text);
            }
        }

        [Test]
        public void ProofA1_EveryItemFileIsItsOldTableOrItsOwnRoundTrip()
        {
            if (PinnedToOldTables) Pinned();
            else
            {
                DataFolder pack = DataFolder.Content();
                for (int i = 0; i < Items.Length; i++)
                {
                    string text = pack.Read(Items[i].File).Replace("\r\n", "\n");
                    DataNode first = Data.Parse(text, Items[i].Root);
                    string written = DataWrite.Pretty(first);
                    Assert.That(ContentPackTests.Differs(first, Data.Parse(written, Items[i].Root), Items[i].File), Is.Null, Items[i].File + ": load, write, load");
                    Assert.That(written, Is.EqualTo(text), Items[i].File + ": the writer's text is the file's");
                }
            }
        }

        [Test, Explicit("the migration proof A1 holds while PinnedToOldTables; run by name")]
        public void ProofA1_PinnedToTheOldTables() => Pinned();

        /// <summary>Every item file is its old module's data: the tables bit for bit and in order, the links as the old ones renamed.</summary>
        private static void Pinned()
        {
            DataFolder pack = DataFolder.Content();
            for (int i = 0; i < Items.Length; i++)
            {
                DataNode old = OldMerged(i);
                DataNode file = Data.Parse(pack.Read(Items[i].File), Items[i].Root);
                Assert.That(ContentPackTests.Differs(old, file, Items[i].File), Is.Null, Items[i].File);
            }
        }

        [Test]
        public void OneItemIsOneFile_TheEngineReadsTheFolderItIsGivenAndAMissingFileFailsByName()
        {
            var empty = DataFolder.OfTexts(new OrderedMap<string, string>());
            var e = Assert.Throws<FileNotFoundException>(() => Tables.Load(ReadData, empty));
            Assert.That(e.Message, Does.Contain("tables/"), "the missing item file is named");
            for (int i = 0; i < Items.Length; i++)
                if (Items[i].SimData != null) Assert.That(File.Exists(Path.Combine(SimFiles.Root, "Data", Items[i].SimData)), Is.False, Items[i].SimData + " is in the pack now, not in Sim/Data");
            Tables t = Tables.Load(ReadData, DataFolder.Content());
            // (the pack alone: what the engine holds is what the pack's file says, so a data edit keeps this green)
            DataNode file = Data.Parse(DataFolder.Content().Read(WeaponsTables.File), WeaponsTables.Root)["tables"];
            Assert.That(t.Weapons.Weapons.Count, Is.EqualTo(file["WEAPONS"].Count).And.GreaterThan(0));
            Assert.That(t.Weapons.Whip.MassKg, Is.EqualTo(file["WHIP"]["massKg"].Number()));
            Assert.That(t.Outfits.Outfits.Count, Is.GreaterThan(0));
            Assert.That(t.Horses.Horses.Count, Is.GreaterThan(0));
            Assert.That(t.Peoples.Peoples.Count, Is.GreaterThan(0));
        }

        /// <summary>A recorded old list (Fixtures~/k-pack-old), one row a line.</summary>
        private static List<string> Recorded(string name)
        {
            var rows = new List<string>();
            foreach (string line in File.ReadAllText(Path.Combine(OldFolder, name)).Replace("\r\n", "\n").Split('\n'))
                if (line.Length > 0) rows.Add(line);
            return rows;
        }

        [Test, Explicit("slow (every battle's world 0); run by name: --filter FullyQualifiedName~ItemPackProofTests.ProofA2")]
        public void ProofA2_EveryBattlesWorldFromTheItemFilesHashesAsFromTheOldTables()
        {
            DataFolder content = DataFolder.Content();
            List<string> old = Recorded("a2-old.txt");
            List<string> fresh = ContentPackProofTests.Worlds(PackKit.Of(content, content), out int made);
            int madeOld = old.FindAll(r => !r.Contains("stops:")).Count;
            var text = new StringBuilder();
            int equal = 0;
            for (int i = 0; i < fresh.Count; i++)
            {
                if (i < old.Count && old[i] == fresh[i]) equal++;
                string name = fresh[i].Substring(0, fresh[i].IndexOf(" | ", StringComparison.Ordinal));
                text.Append(name).Append(" | pack ").Append(fresh[i].Substring(name.Length + 3)).Append(" | old ")
                    .Append(i < old.Count ? old[i].Substring(old[i].IndexOf(" | ", StringComparison.Ordinal) + 3) : "none")
                    .Append(i < old.Count && old[i] == fresh[i] ? "" : "   DIFFERS").Append('\n');
            }
            string summary = "K-PACK proof (a): " + fresh.Count + " worlds, " + equal + " equal, " + made + " made (old " + madeOld + ")";
            var men = new OrderedSet<string>();
            var worlds = new OrderedSet<string>();
            int cards = 0;
            for (int i = 0; i < fresh.Count; i++)
            {
                if (!fresh[i].StartsWith("card ", StringComparison.Ordinal) || fresh[i].Contains("stops:")) continue;
                cards++;
                string[] parts = fresh[i].Split(' ');
                men.Add(parts[parts.Length - 3]);
                worlds.Add(parts[parts.Length - 1]);
            }
            string cardLine = "cards: " + cards + " made, " + men.Count + " distinct men, " + worlds.Count + " distinct worlds";
            string path = Environment.GetEnvironmentVariable("HACS_KPACK_HASHES");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, summary + "\n" + cardLine + "\n" + text);
            TestContext.Out.WriteLine(summary + "\n" + cardLine);
            Assert.That(old.Count, Is.EqualTo(fresh.Count));
            Assert.That(equal, Is.EqualTo(fresh.Count), summary);
            Assert.That(made, Is.EqualTo(madeOld), "the same battles make their world on both sides");
            Assert.That(made, Is.GreaterThan(fresh.Count / 2), "most battles make their world");
            // (the check depends on the man: each card's row holds the sha of his resolved inputs, BodyInputsJson, and they are not all one)
            Assert.That(men.Count, Is.GreaterThan(100), "each card's man is his own");
            Assert.That(worlds.Count, Is.GreaterThan(100), "each card's world holds his man");
        }

        // ---- A4: the stepping values (world 0's hash cannot see a mass; a step's can) ------------------------------------------------------

        /// <summary>A4's ticks: every row is stepped this many times, its world hashed after each.</summary>
        internal const int A4Ticks = 60;

        private static LevelPlain S(string s) => LevelPlain.Of(s);
        private static LevelPlain N(double n) => LevelPlain.Of(n);
        private static LevelPlain O(params (string, LevelPlain)[] entries) => LevelPlain.Object(entries);
        private static LevelPlain At(double x, double z) => LevelPlain.Array(new List<LevelPlain> { N(x), N(z) });

        private static LevelPlain Men(params (string Unit, int Count, double X, double Z)[] groups)
        {
            var men = new List<LevelPlain>();
            for (int g = 0; g < groups.Length; g++)
                for (int i = 0; i < groups[g].Count; i++) men.Add(O(("unit", S(groups[g].Unit)), ("at", At(groups[g].X, groups[g].Z))));
            return LevelPlain.Array(men);
        }

        /// <summary>A card's man on both sides (as ContentPackProofTests' card rows: his unit and his inputs as a saved setup holds them).</summary>
        private static World CardWorld(PackKit k, string faction, string key)
        {
            List<RosterCard> cards = k.Roster.CardsOf(faction);
            RosterCard card = cards.Find(c => c.Key == key) ?? throw new ArgumentException("no card " + faction + "/" + key);
            string man = Hacs.Sim.Body.BodyInputsJson.Of(card.Inputs);
            Func<double, LevelPlain> him = x => O(("unit", S(card.Unit ?? card.Key)), ("inputs", LevelPlain.From(Data.ParseJson(man, card.Key))), ("at", At(x, 0)));
            return k.CustomWorld(k.Custom.SettleBattle(O(("map", S("field")), ("factions", O(("red", S(faction)), ("blue", S(faction)))),
                ("sides", O(("red", O(("men", LevelPlain.Array(new List<LevelPlain> { him(-2) })))), ("blue", O(("men", LevelPlain.Array(new List<LevelPlain> { him(2) })))))))), 1);
        }

        /// <summary>A4's twelve rows: scenarios (foot, guns, horse), cards (the whip, the bow, a rider, a robot dog, a gun) and custom setups.</summary>
        private static List<(string Name, Func<PackKit, World> Make)> A4Rows() => new List<(string, Func<PackKit, World>)>
        {
            ("scenario legion", k => k.LevelWorld("legion", 1)),
            ("scenario agincourt", k => k.LevelWorld("agincourt", 1)),
            ("scenario nagashino", k => k.LevelWorld("nagashino", 1)),
            ("scenario mohi", k => k.LevelWorld("mohi", 1)),
            ("card gladiators/lorarius", k => CardWorld(k, "gladiators", "lorarius")),
            ("card gladiators/retiarius", k => CardWorld(k, "gladiators", "retiarius")),
            ("card england/footBow", k => CardWorld(k, "england", "footBow")),
            ("card ottomans/sipahi", k => CardWorld(k, "ottomans", "sipahi")),
            ("card machines/dogSpot", k => CardWorld(k, "machines", "dogSpot")),
            ("card japanese/teppo", k => CardWorld(k, "japanese", "teppo")),
            ("setup first", k => k.CustomWorld(k.Custom.FirstBattle(), 1)),
            ("setup set", k => k.CustomWorld(k.Custom.SettleBattle(O(("map", S("field")), ("factions", O(("red", S("knights")), ("blue", S("japanese")))),
                ("sides", O(("red", O(("men", Men(("plate", 3, -6, 0), ("plate.horse", 1, -12, 8))))), ("blue", O(("men", Men(("ashigaruSpear", 4, 7, -3))))))),
                ("lead", O(("corner", S("red")), ("index", N(3)))))), 1)),
        };

        /// <summary>Each A4 row: "name | h0 h1 ... h60", world 0's hash and the hash after each of <see cref="A4Ticks"/> steps (think, then step).</summary>
        internal static List<string> Steps(PackKit k)
        {
            Hacs.Sim.AI.AiData ai = Hacs.Sim.AI.AiData.Load(ReadData);
            const double dt = 1.0 / 60;
            var list = new List<string>();
            foreach ((string Name, Func<PackKit, World> Make) row in A4Rows()) // js-for-of
            {
                var line = new StringBuilder(row.Name).Append(" |");
                try
                {
                    World world = row.Make(k);
                    line.Append(' ').Append(WorldHash.Of(world));
                    for (int t = 0; t < A4Ticks; t++)
                    {
                        Hacs.Sim.AI.Think.ThinkAll(ai, world, dt);
                        Stepping.Step(world, dt);
                        line.Append(' ').Append(WorldHash.Of(world));
                    }
                }
                catch (Exception e)
                {
                    line.Append(" stops: ").Append(e.GetType().Name).Append(": ").Append(e.Message.Split('\n')[0]);
                }
                list.Add(line.ToString());
            }
            return list;
        }

        /// <summary>The old side of A4: its list recorded at ba83c554 from the old tables' kit (Fixtures~/k-pack-old/a4-old.txt).</summary>
        private static List<string> OldSteps() => Recorded("a4-old.txt");

        [Test, Explicit("slow (two kits, twelve worlds stepped 60 ticks); run by name: --filter FullyQualifiedName~ProofA4")]
        public void ProofA4_TwelveWorldsSteppedSixtyTicksHashAsFromTheOldTablesAtEveryStep()
        {
            List<string> old = OldSteps();
            List<string> fresh = Steps(PackKit.Of(DataFolder.Content(), DataFolder.Content()));
            var text = new StringBuilder();
            int equal = 0, moving = 0;
            var red = new List<string>();
            for (int i = 0; i < fresh.Count; i++)
            {
                bool same = i < old.Count && old[i] == fresh[i];
                if (same) equal++;
                else red.Add(fresh[i].Substring(0, fresh[i].IndexOf(" |", StringComparison.Ordinal)) + FirstDiffering(i < old.Count ? old[i] : "", fresh[i]));
                string[] hashes = fresh[i].Split(new[] { " | " }, StringSplitOptions.None)[1].Split(' ');
                if (hashes.Length == A4Ticks + 1 && hashes[0] != hashes[A4Ticks]) moving++;
                text.Append("pack ").Append(fresh[i]).Append('\n').Append("old  ").Append(i < old.Count ? old[i] : "none").Append('\n');
            }
            string summary = "K-PACK proof A4: " + fresh.Count + " rows x " + (A4Ticks + 1) + " hashes, " + equal + " rows equal, " + moving + " rows moving";
            string path = Environment.GetEnvironmentVariable("HACS_KPACK_STEPS");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, summary + "\n" + string.Join("\n", red) + (red.Count > 0 ? "\n" : "") + text);
            TestContext.Out.WriteLine(summary + "\n" + string.Join("\n", red));
            Assert.That(old.Count, Is.EqualTo(fresh.Count));
            Assert.That(fresh.FindAll(r => r.Contains("stops:")), Is.Empty, "every row makes its world and steps");
            Assert.That(moving, Is.EqualTo(fresh.Count), "every row's world moves in 60 ticks (the check sees stepping values)");
            Assert.That(equal, Is.EqualTo(fresh.Count), summary + "\n" + string.Join("\n", red));
        }

        private static string FirstDiffering(string old, string fresh)
        {
            string[] a = old.Split(' ');
            string[] b = fresh.Split(' ');
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
                if (i >= a.Length || i >= b.Length || a[i] != b[i]) return ": differs from token " + i;
            return "";
        }
    }
}
