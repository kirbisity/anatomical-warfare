// K-PACK (PARITY D57; CONTENT-PACK.md, ENGINE-ARCHITECTURE.md S3/S4): the engine's item tables (weapons, loadout, outfits, outfit sets,
// peoples, horses, robot dogs) read their own data from the content pack (tables/*.json) through the DataFolder Tables.Load is given, not from
// a C# string. The old tables are fixtures (Tests/Fixtures~/k-pack-old: each class's embedded JSON at 65303d99, verbatim), and the pack's files
// are their conversion (the Explicit converter below, the pack's writer DataWrite). Proof, as C-CUT's (ContentPackProofTests): A1 the files
// as data against the old tables; A2 every battle's world 0 (and every card's man) built from the files against the old tables, one process,
// two kits. HACS_KPACK_HASHES names a file for A2's list (unity/Docs~/lead/needs/k-pack.md). The round trip of every file is ContentPackTests (b).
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
        /// <summary>Each item table's pack file and the root its node paths (and so its links) start with.</summary>
        private static readonly (string File, string Root)[] Items =
        {
            (WeaponsTables.File, WeaponsTables.Root), (LoadoutTables.File, LoadoutTables.Root), (OutfitsTables.File, OutfitsTables.Root),
            (OutfitSetsTables.File, OutfitSetsTables.Root), (PeoplesTables.File, PeoplesTables.Root), (HorsesTables.File, HorsesTables.Root),
            (RobotDogsTables.File, RobotDogsTables.Root),
        };

        private static string ReadData(string name) => SimFiles.Read("Data", name);

        private static DataFolder OldItems() => DataFolder.At(Path.Combine(SimFiles.Root, "Tests", "Fixtures~", "k-pack-old"));

        /// <summary>
        /// The converter (run once, by name): each old table (the fixture, the C# data verbatim) parsed and written in the pack's layout to the
        /// game's pack. Never a hand copy; numbers keep their exact value (Js.NumberToString writes the shortest text that reads back the same).
        /// </summary>
        [Test, Explicit("the one-time converter: writes Content/tables from Fixtures~/k-pack-old; run by name")]
        public void Converter_WritesEachItemTableToThePackFromTheOldTables()
        {
            DataFolder old = OldItems();
            DataFolder pack = DataFolder.Content();
            for (int i = 0; i < Items.Length; i++)
            {
                DataNode table = Data.Parse(old.Read(Items[i].File), Items[i].Root);
                string text = DataWrite.Pretty(table);
                Assert.That(ContentPackTests.Differs(table, Data.Parse(text, Items[i].Root), Items[i].File), Is.Null, Items[i].File);
                pack.Write(Items[i].File, text);
            }
        }

        [Test]
        public void ProofA1_EveryItemFileIsTheOldTableAsData()
        {
            DataFolder pack = DataFolder.Content();
            DataFolder old = OldItems();
            for (int i = 0; i < Items.Length; i++)
            {
                DataNode a = Data.Parse(old.Read(Items[i].File), Items[i].Root);
                DataNode b = Data.Parse(pack.Read(Items[i].File), Items[i].Root);
                Assert.That(ContentPackTests.Differs(a, b, Items[i].File), Is.Null, Items[i].File);
            }
        }

        [Test]
        public void TheEngineReadsItsItemsFromTheFolderItIsGivenAndAMissingFileFailsByName()
        {
            var empty = DataFolder.OfTexts(new OrderedMap<string, string>());
            var e = Assert.Throws<FileNotFoundException>(() => Tables.Load(ReadData, empty));
            Assert.That(e.Message, Does.Contain("tables/"), "the missing item file is named");
            Tables fromOld = Tables.Load(ReadData, OldItems());
            Tables fromPack = Tables.Load(ReadData, DataFolder.Content());
            Assert.That(fromPack.Weapons.Whip.MassKg, Is.EqualTo(fromOld.Weapons.Whip.MassKg));
            Assert.That(fromPack.Peoples.Peoples.Count, Is.EqualTo(fromOld.Peoples.Peoples.Count).And.GreaterThan(0));
            Assert.That(fromPack.Horses.Barding.Count, Is.GreaterThan(0));
        }

        [Test, Explicit("slow (two kits, every battle's world 0); run by name: --filter FullyQualifiedName~ItemPackProofTests")]
        public void ProofA2_EveryBattlesWorldFromTheItemFilesHashesAsFromTheOldTables()
        {
            DataFolder content = DataFolder.Content();
            List<string> old = ContentPackProofTests.Worlds(PackKit.Of(content, OldItems()), out int madeOld);
            List<string> fresh = ContentPackProofTests.Worlds(PackKit.Of(content, content), out int made);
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

        /// <summary>The old side of A4 (the old tables' kit).</summary>
        private static List<string> OldSteps() => Steps(PackKit.Of(DataFolder.Content(), OldItems()));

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
