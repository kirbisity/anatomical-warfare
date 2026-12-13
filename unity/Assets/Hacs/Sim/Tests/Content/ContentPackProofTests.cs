// C-CUT proof (a) (CONTENT-PACK.md "Proof"), kept: the content pack against the generators' last tables (Tests/Fixtures~/c-cut-old, each
// content .g.cs's embedded JSON at 9c2285ca), side by side in one process (two kits). The tables as data; then, for every scenario level,
// roster card, custom setup and random army at seeds 1-4, world 0's worldHash, and for a card also its man's resolved inputs (BodyInputsJson)
// and a world he stands in (his inputs as a saved setup holds them, plain JSON). Each row lists both sides. HACS_CCUT_HASHES names a file
// for the list (unity/Docs~/lead/needs/c-cut.md).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Game;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class ContentPackProofTests
    {
        private static readonly string[] Tables =
        {
            ScenariosTables.File, RosterTables.File, RosterCardsTables.File, FactionsTables.File, ArmyThemesTables.File, CastTables.File,
            RandomArmyTables.File, MusterTables.File, CustomBattleTables.File, UnitEditTables.File, MatchupsTables.File,
        };

        private static DataFolder OldTables() => DataFolder.At(Path.Combine(SimFiles.Root, "Tests", "Fixtures~", "c-cut-old"));

        private static string Sha8(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder();
                for (int i = 0; i < 4; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        [Test]
        public void ProofA1_EveryTableFileIsTheGeneratorsLastTableAsData()
        {
            DataFolder pack = DataFolder.Content();
            DataFolder old = OldTables();
            for (int i = 0; i < Tables.Length; i++)
                Assert.That(ContentPackTests.Differs(old.Parse(Tables[i]), pack.Parse(Tables[i]), Tables[i]), Is.Null, Tables[i]);
        }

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

        /// <summary>The worlds of proof (a), by name: each its world 0's hash, or what stopped it.</summary>
        internal static List<string> Worlds(PackKit k, out int made, bool cardsOnly = false)
        {
            var rows = new List<(string Name, Func<string> Make)>();
            List<string> levels = k.Scenarios.Keys();
            for (int i = 0; i < levels.Count; i++)
            {
                string key = levels[i];
                rows.Add(("scenario " + key, () => WorldHash.Of(k.LevelWorld(key, 1))));
            }
            IReadOnlyList<string> polities = k.Factions.PolityKeys;
            for (int p = 0; p < polities.Count; p++)
            {
                List<RosterCard> cards = k.Roster.CardsOf(polities[p]);
                for (int c = 0; c < cards.Count; c++)
                {
                    RosterCard card = cards[c];
                    string faction = polities[p];
                    rows.Add(("card " + faction + "/" + card.Key, () =>
                    {
                        string man = BodyInputsJson.Of(card.Inputs);
                        // (a saved man: his unit id and his own inputs; SettleBattle drops a man with no unit, which the first run of this proof did to every card)
                        Func<double, LevelPlain> him = x => O(("unit", S(card.Unit ?? card.Key)), ("inputs", LevelPlain.From(Data.ParseJson(man, card.Key))), ("at", At(x, 0)));
                        World world = k.CustomWorld(k.Custom.SettleBattle(O(("map", S("field")), ("factions", O(("red", S(faction)), ("blue", S(faction)))),
                            ("sides", O(("red", O(("men", LevelPlain.Array(new List<LevelPlain> { him(-2) })))), ("blue", O(("men", LevelPlain.Array(new List<LevelPlain> { him(2) })))))))), 1);
                        return "man " + Sha8(man) + " world " + WorldHash.Of(world);
                    }));
                }
            }
            rows.Add(("setup first", () => WorldHash.Of(k.CustomWorld(k.Custom.FirstBattle(), 1))));
            rows.Add(("setup set", () => WorldHash.Of(k.CustomWorld(k.Custom.SettleBattle(O(("map", S("field")), ("factions", O(("red", S("knights")), ("blue", S("japanese")))),
                ("sides", O(("red", O(("men", Men(("plate", 3, -6, 0), ("plate.horse", 1, -12, 8))))), ("blue", O(("men", Men(("ashigaruSpear", 4, 7, -3))))))),
                ("lead", O(("corner", S("red")), ("index", N(3)))))), 1))));
            rows.Add(("setup allies", () => WorldHash.Of(k.CustomWorld(k.Custom.SettleBattle(O(("map", S("sengoku")), ("factions", O(("red", S("romans")), ("blue", S("steppe")))),
                ("allies", O(("red", LevelPlain.Array(new List<LevelPlain> { S("huns") })))),
                ("sides", O(("red", O(("men", Men(("legionary", 6, -8, 1), ("huns.rider.steppeBow", 2, -10, 6))), ("edits", O(("legionary", O(("fed", N(0.8)), ("women", N(0.5)))))))),
                    ("blue", O(("men", Men(("steppeArcher.horse", 4, 9, -2))))))),
                ("lead", O(("corner", S("blue")), ("index", N(1)))))), 1))));
            rows.Add(("setup storage", () => WorldHash.Of(k.CustomWorld(k.Custom.SettleBattle(O(("map", S("cajamarca")), ("factions", O(("red", S("ottomans")), ("blue", S("chinese")))),
                ("sides", O(("red", O(("men", Men(("janissary", 5, -5, 2))), ("formation", S("wedge")))), ("blue", O(("men", Men(("mingSpear", 7, 6, -1))), ("formation", S("hand")))))),
                ("lead", O(("corner", S("blue")), ("index", N(2)))))), 1))));
            for (int seed = 1; seed <= 4; seed++)
            {
                for (int p = 0; p < polities.Count; p++)
                {
                    string red = polities[p];
                    string blue = polities[(p + 1) % polities.Count];
                    int s = seed;
                    rows.Add(("random " + s + " " + red + " v " + blue, () =>
                    {
                        LevelPlain map = S("field");
                        LevelPlain own = k.Custom.FreshSide(map, new[] { red }, "red", seed: s);
                        LevelPlain enemy = k.Custom.FreshSide(map, new[] { blue }, "blue", seed: s);
                        return WorldHash.Of(k.CustomWorld(k.Custom.SettleBattle(O(("map", map), ("factions", O(("red", S(red)), ("blue", S(blue)))),
                            ("sides", O(("red", own), ("blue", enemy))))), s));
                    }));
                }
            }
            var list = new List<string>();
            made = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                if (cardsOnly && !rows[i].Name.StartsWith("card ", StringComparison.Ordinal)) continue;
                string hash;
                try
                {
                    hash = rows[i].Make();
                    made++;
                }
                catch (Exception e)
                {
                    hash = "stops: " + e.GetType().Name + ": " + e.Message.Split('\n')[0];
                }
                list.Add(rows[i].Name + " | " + hash);
            }
            return list;
        }

        [Test, Explicit("slow (two kits, every battle's world 0); run by name: --filter FullyQualifiedName~ContentPackProofTests")]
        public void ProofA2_EveryBattlesWorldFromThePackHashesAsFromTheOldTables()
        {
            List<string> old = Worlds(PackKit.Of(OldTables()), out int madeOld);
            List<string> fresh = Worlds(PackKit.Of(DataFolder.Content()), out int made);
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
            string summary = "proof (a): " + fresh.Count + " worlds, " + equal + " equal, " + made + " made (old " + madeOld + ")";
            string path = Environment.GetEnvironmentVariable("HACS_CCUT_HASHES");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, summary + "\n" + text);
            TestContext.Out.WriteLine(summary);
            Assert.That(old.Count, Is.EqualTo(fresh.Count));
            Assert.That(equal, Is.EqualTo(fresh.Count), summary);
            Assert.That(made, Is.GreaterThan(fresh.Count / 2), "most battles make their world");
            // (the check depends on the man: the cards' men and their worlds are not all one)
            var men = new OrderedSet<string>();
            var worlds = new OrderedSet<string>();
            for (int i = 0; i < fresh.Count; i++)
            {
                if (!fresh[i].StartsWith("card ", StringComparison.Ordinal) || fresh[i].Contains("stops:")) continue;
                string[] parts = fresh[i].Split(' ');
                men.Add(parts[parts.Length - 3]);
                worlds.Add(parts[parts.Length - 1]);
            }
            TestContext.Out.WriteLine("cards: " + men.Count + " distinct men, " + worlds.Count + " distinct worlds");
            Assert.That(men.Count, Is.GreaterThan(100), "each card's man is his own");
            Assert.That(worlds.Count, Is.GreaterThan(100), "each card's world holds his man");
        }

        [Test, Explicit("slow (two kits, every card's world); run by name: --filter FullyQualifiedName~ContentPackProofTests")]
        public void ProofA3_OneCardFieldChangedInTheDataTurnsThatCardsRowRed()
        {
            DataFolder pack = DataFolder.Content();
            var texts = new OrderedMap<string, string>();
            for (int i = 0; i < Tables.Length; i++) texts[Tables[i]] = pack.Read(Tables[i]);
            string cards = texts[RosterCardsTables.File];
            const string Field = "\"heightCm\": 178,";
            int at = cards.IndexOf("\"key\": \"plate@england\"", StringComparison.Ordinal);
            int field = cards.IndexOf(Field, at, StringComparison.Ordinal);
            Assert.That(at >= 0 && field > at, "the English knight's card and his height are in the data");
            texts[RosterCardsTables.File] = cards.Substring(0, field) + "\"heightCm\": 179," + cards.Substring(field + Field.Length);
            List<string> fresh = Worlds(PackKit.Of(pack), out int made, cardsOnly: true);
            List<string> changed = Worlds(PackKit.Of(DataFolder.OfTexts(texts)), out int madeChanged, cardsOnly: true);
            Assert.That(changed.Count, Is.EqualTo(fresh.Count));
            var red = new List<string>();
            for (int i = 0; i < fresh.Count; i++)
            {
                if (fresh[i] == changed[i]) continue;
                red.Add(changed[i] + "   was " + fresh[i].Substring(fresh[i].IndexOf(" | ", StringComparison.Ordinal) + 3));
                Assert.That(ManOf(changed[i]), Is.Not.EqualTo(ManOf(fresh[i])), "his man differs, not only his world: " + changed[i]);
            }
            TestContext.Out.WriteLine("one card field changed: " + red.Count + " of " + fresh.Count + " card rows differ\n" + string.Join("\n", red));
            Assert.That(red.Count, Is.GreaterThan(0), "the card check sees a changed card");
            for (int i = 0; i < red.Count; i++) Assert.That(red[i], Does.Contain("plate@england"), "only the changed card's rows differ");
        }

        private static string ManOf(string row)
        {
            int at = row.IndexOf("| man ", StringComparison.Ordinal);
            return at < 0 ? row : row.Substring(at + 6, 8);
        }
    }
}
