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
    }
}
