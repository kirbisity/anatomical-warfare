// C-CUT proof (a), run once before the old tables go (CONTENT-PACK.md "Proof"): the content pack's tables against the generators' last
// tables (the text each class held, EmbeddedText), as data, and world 0 of every scenario, roster card, custom setup and random army at
// seeds 1-4 made from each, hash for hash, in one process (two kits). The hash list is written for unity/Docs~/lead/needs/c-cut.md.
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
    public class ContentPackProofTests
    {
        private static readonly (string File, Func<string> Old)[] Tables =
        {
            (ScenariosTables.File, () => ScenariosTables.EmbeddedText), (RosterTables.File, () => RosterTables.EmbeddedText),
            (RosterCardsTables.File, () => RosterCardsTables.EmbeddedText), (FactionsTables.File, () => FactionsTables.EmbeddedText),
            (ArmyThemesTables.File, () => ArmyThemesTables.EmbeddedText), (CastTables.File, () => CastTables.EmbeddedText),
            (RandomArmyTables.File, () => RandomArmyTables.EmbeddedText), (MusterTables.File, () => MusterTables.EmbeddedText),
            (CustomBattleTables.File, () => CustomBattleTables.EmbeddedText), (UnitEditTables.File, () => UnitEditTables.EmbeddedText),
            (MatchupsTables.File, () => MatchupsTables.EmbeddedText),
        };

        private static DataFolder OldTables()
        {
            var texts = new OrderedMap<string, string>();
            for (int i = 0; i < Tables.Length; i++) texts[Tables[i].File] = Tables[i].Old();
            return DataFolder.OfTexts(texts);
        }

        [Test]
        public void ProofA1_EveryTableFileIsTheGeneratorsLastTableAsData()
        {
            DataFolder pack = DataFolder.Content();
            for (int i = 0; i < Tables.Length; i++)
                Assert.That(ContentPackTests.Differs(Data.Parse(Tables[i].Old(), "old"), pack.Parse(Tables[i].File), Tables[i].File), Is.Null, Tables[i].File);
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
        private static List<string> Worlds(PackKit k, out int made)
        {
            var rows = new List<(string Name, Func<World> Make)>();
            List<string> levels = k.Scenarios.Keys();
            for (int i = 0; i < levels.Count; i++)
            {
                string key = levels[i];
                rows.Add(("scenario " + key, () => k.LevelWorld(key, 1)));
            }
            IReadOnlyList<string> polities = k.Factions.PolityKeys;
            for (int p = 0; p < polities.Count; p++)
            {
                List<RosterCard> cards = k.Roster.CardsOf(polities[p]);
                for (int c = 0; c < cards.Count; c++)
                {
                    RosterCard card = cards[c];
                    string faction = polities[p];
                    rows.Add(("card " + faction + "/" + card.Key, () => k.CustomWorld(k.Custom.SettleBattle(O(("map", S("field")),
                        ("factions", O(("red", S(faction)), ("blue", S(faction)))),
                        ("sides", O(("red", O(("men", LevelPlain.Array(new List<LevelPlain> { O(("inputs", LevelPlain.OfInputs(card.Inputs)), ("at", At(-2, 0))) })))),
                            ("blue", O(("men", LevelPlain.Array(new List<LevelPlain> { O(("inputs", LevelPlain.OfInputs(card.Inputs)), ("at", At(2, 0))) })))))))), 1)));
                }
            }
            rows.Add(("setup first", () => k.CustomWorld(k.Custom.FirstBattle(), 1)));
            rows.Add(("setup set", () => k.CustomWorld(k.Custom.SettleBattle(O(("map", S("field")), ("factions", O(("red", S("knights")), ("blue", S("japanese")))),
                ("sides", O(("red", O(("men", Men(("plate", 3, -6, 0), ("plate.horse", 1, -12, 8))))), ("blue", O(("men", Men(("ashigaruSpear", 4, 7, -3))))))),
                ("lead", O(("corner", S("red")), ("index", N(3)))))), 1)));
            rows.Add(("setup allies", () => k.CustomWorld(k.Custom.SettleBattle(O(("map", S("sengoku")), ("factions", O(("red", S("romans")), ("blue", S("steppe")))),
                ("allies", O(("red", LevelPlain.Array(new List<LevelPlain> { S("huns") })))),
                ("sides", O(("red", O(("men", Men(("legionary", 6, -8, 1), ("huns.rider.steppeBow", 2, -10, 6))), ("edits", O(("legionary", O(("fed", N(0.8)), ("women", N(0.5)))))))),
                    ("blue", O(("men", Men(("steppeArcher.horse", 4, 9, -2))))))),
                ("lead", O(("corner", S("blue")), ("index", N(1)))))), 1)));
            rows.Add(("setup storage", () => k.CustomWorld(k.Custom.SettleBattle(O(("map", S("cajamarca")), ("factions", O(("red", S("ottomans")), ("blue", S("chinese")))),
                ("sides", O(("red", O(("men", Men(("janissary", 5, -5, 2))), ("formation", S("wedge")))), ("blue", O(("men", Men(("mingSpear", 7, 6, -1))), ("formation", S("hand")))))),
                ("lead", O(("corner", S("blue")), ("index", N(2)))))), 1)));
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
                        return k.CustomWorld(k.Custom.SettleBattle(O(("map", map), ("factions", O(("red", S(red)), ("blue", S(blue)))),
                            ("sides", O(("red", own), ("blue", enemy))))), s);
                    }));
                }
            }
            var list = new List<string>();
            made = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                string hash;
                try
                {
                    hash = WorldHash.Of(rows[i].Make());
                    made++;
                }
                catch (Exception e)
                {
                    hash = "stops: " + e.GetType().Name + ": " + e.Message.Split('\n')[0];
                }
                list.Add(rows[i].Name + " " + hash);
            }
            return list;
        }

        [Test]
        public void ProofA2_EveryBattlesWorldFromThePackHashesAsFromTheOldTables()
        {
            List<string> old = Worlds(PackKit.Of(OldTables()), out int madeOld);
            List<string> fresh = Worlds(PackKit.Of(DataFolder.Content()), out int made);
            var text = new StringBuilder();
            int equal = 0;
            for (int i = 0; i < fresh.Count; i++)
            {
                if (i < old.Count && old[i] == fresh[i]) equal++;
                text.Append(fresh[i]).Append(i < old.Count && old[i] == fresh[i] ? "" : "   OLD: " + (i < old.Count ? old[i] : "none")).Append('\n');
            }
            string summary = "proof (a): " + fresh.Count + " worlds, " + equal + " equal, " + made + " made (old " + madeOld + ")";
            string path = Environment.GetEnvironmentVariable("HACS_CCUT_HASHES");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, summary + "\n" + text);
            TestContext.Out.WriteLine(summary);
            Assert.That(old.Count, Is.EqualTo(fresh.Count));
            Assert.That(equal, Is.EqualTo(fresh.Count), summary);
            Assert.That(made, Is.GreaterThan(fresh.Count / 2), "most battles make their world");
        }
    }
}
