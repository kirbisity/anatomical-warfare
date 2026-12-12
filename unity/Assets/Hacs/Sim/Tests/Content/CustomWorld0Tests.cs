// Slice B6d: custom battles' world 0, made by the C# from the battle and its setup (as main.js starts a custom battle), against the JS's
// (Tests/Probes~/b6d-world0, written by unity/Tools~/probes-b6d-world0.mjs): for each battle, the battle itself by value (its JSON); for each
// seed, the createWorld call by value (its canonical text's sha256, LevelCanonical) and world 0's worldHash (sim.js:347); at seed 1 also the
// recorded call made again (World0Args) is the JS's world 0 record byte for byte. A battle that reaches what is not ported is Inconclusive,
// naming it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class CustomWorld0Tests
    {
        private static SetupsKit.Kit K => SetupsKit.Get();

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "b6d-world0");

        private static DataNode Digest() => Data.Parse(File.ReadAllText(Path.Combine(Fixtures, "digest.json")), "digest.json");

        private static readonly int[] Seeds = { 1, 2 };

        private static LevelPlain S(string s) => LevelPlain.Of(s);
        private static LevelPlain N(double n) => LevelPlain.Of(n);
        private static LevelPlain O(params (string, LevelPlain)[] entries) => LevelPlain.Object(entries);

        private static List<LevelPlain> Men(string unit, int count, double x, double z)
        {
            var men = new List<LevelPlain>();
            for (int i = 0; i < count; i++) men.Add(O(("unit", S(unit)), ("at", LevelPlain.Array(new List<LevelPlain> { N(x), N(z) }))));
            return men;
        }

        private static LevelPlain List(params List<LevelPlain>[] parts)
        {
            var all = new List<LevelPlain>();
            for (int i = 0; i < parts.Length; i++) all.AddRange(parts[i]);
            return LevelPlain.Array(all);
        }

        /// <summary>The probe's BATTLES, made by the C# port from the same plain data.</summary>
        private static readonly OrderedMap<string, Func<CustomBattles, LevelPlain>> Battles = new OrderedMap<string, Func<CustomBattles, LevelPlain>>
        {
            ["first"] = c => c.FirstBattle(),
            ["set"] = c => c.SettleBattle(O(("map", S("field")), ("factions", O(("red", S("knights")), ("blue", S("japanese")))),
                ("sides", O(("red", O(("men", List(Men("plate", 3, -6, 0), Men("plate.horse", 1, -12, 8))))), ("blue", O(("men", List(Men("ashigaruSpear", 4, 7, -3))))))),
                ("lead", O(("corner", S("red")), ("index", N(3)))))),
            ["allies"] = c => c.SettleBattle(O(("map", S("sengoku")), ("factions", O(("red", S("romans")), ("blue", S("steppe")))), ("allies", O(("red", LevelPlain.Array(new List<LevelPlain> { S("huns") })))),
                ("sides", O(("red", O(("men", List(Men("legionary", 6, -8, 1), Men("huns.rider.steppeBow", 2, -10, 6))), ("edits", O(("legionary", O(("fed", N(0.8)), ("women", N(0.5)))))))),
                    ("blue", O(("men", List(Men("steppeArcher.horse", 4, 9, -2))))))),
                ("lead", O(("corner", S("blue")), ("index", N(1)))))),
            ["storage"] = c => c.SettleBattle(O(("map", S("cajamarca")), ("factions", O(("red", S("ottomans")), ("blue", S("chinese")))),
                ("sides", O(("red", O(("men", List(Men("janissary", 5, -5, 2))), ("formation", S("wedge")))), ("blue", O(("men", List(Men("mingSpear", 7, 6, -1))), ("formation", S("hand")))))),
                ("lead", O(("corner", S("blue")), ("index", N(2)))))),
        };

        private static IEnumerable<TestCaseData> Cases()
        {
            foreach (KeyValuePair<string, Func<CustomBattles, LevelPlain>> battle in Battles) // js-for-of
                for (int i = 0; i < Seeds.Length; i++) yield return new TestCaseData(battle.Key, Seeds[i]).SetName("CustomWorld0(" + battle.Key + "," + Seeds[i] + ")");
        }

        private static string Sha256(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n")));
                var hex = new StringBuilder(64);
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        /// <summary>
        /// The C#'s world 0 of a custom battle at a seed, its setup as main.js makes it (probes-b6d-world0.mjs customBattleSetup, which cites the
        /// lines): the setup screen's customSetup, the man played's side (:4296) and its lead (:4003), the rosters a clone of the setup's cast
        /// (:4007), the other side's lead its general (:4013), `{ mode: 'level', scenario: 'custom', muster }` and simLevel (:598-599), the
        /// names told apart (:605-612), the level's scene its place (:616), the man played (:619), Battle Mode (:623), 'high' (:625); then
        /// createSim's call (sim.js:78-80) and createWorld (SimWorld). createSim itself stops at armGenerals (B6b): world 0 is createWorld's world.
        /// </summary>
        internal static LevelWorld0Tests.LevelRun Run(LevelPlain battle, int seed)
        {
            MusterSetup muster = K.Custom.CustomSetup(battle);
            string playSide = muster.Lead.Truthy ? muster.Lead["corner"].Text() : "red";
            var lead = new OrderedMap<string, int> { ["red"] = 0, ["blue"] = 0 };
            if (muster.Lead.Truthy) lead[playSide] = (int)muster.Lead["index"].Number();
            ScenarioLevel scenario = K.Custom.CustomLevelOf(muster.Battle).Level;
            string[] corners = { "red", "blue" };
            var rosters = new OrderedMap<string, List<BodyInputs>>();
            for (int c = 0; c < corners.Length; c++) rosters[corners[c]] = muster.Cast[corners[c]].ConvertAll(BodyInputsClone.Of);
            WorldContent content = WorldContent.Load(K.T);
            if (scenario.Cast != null && !scenario.Stage.Truthy)
            {
                WorldOptions kit = content.Given(new WorldOptions());
                for (int c = 0; c < corners.Length; c++)
                {
                    if (muster.Lead.Truthy && muster.Lead["corner"].Text() == corners[c]) continue;
                    int index = Worlds.DefaultGeneralIndex(kit, rosters[corners[c]]);
                    lead[corners[c]] = index < 0 ? 0 : index;
                }
            }
            var setup = new BoutSetup { Mode = "level", Scenario = K.Custom.Key, Muster = muster };
            IBoutLevel bout = SimSetup.SimLevel(setup, K.Scenarios, K.Muster, K.Custom);
            ScenarioLevel level = ((SimSetup.CustomBoutLevel)bout).Level;
            var entries = new List<BoutEntry>();
            for (int c = 0; c < corners.Length; c++)
            {
                List<BodyInputs> men = rosters[corners[c]];
                for (int i = 0; i < men.Count; i++) entries.Add(new BoutEntry { Inputs = men[i], Corner = corners[c] });
            }
            var names = new OrderedMap<string, int>();
            for (int i = 0; i < entries.Count; i++)
            {
                string name = entries[i].Inputs.Name;
                int count = (names.TryGetValue(name, out int had) ? had : 0) + 1;
                names[name] = count;
                if (count > 1) entries[i].Inputs = BodyInputs.JsWith(entries[i].Inputs, ("name", name.Split(' ')[0] + " " + count));
            }
            setup.Entries = entries;
            setup.Seed = seed;
            setup.Place = level.Scene;
            setup.General = new BoutGeneral { Corner = playSide, Index = lead[playSide] };
            setup.BattleMode = !level.Stage.Truthy;
            setup.SimQuality = "high";
            WorldCall call = SimSetup.WorldCallOf(setup, bout, null);
            World world = SimWorld.CreateWorld(K.T, call, content);
            return new LevelWorld0Tests.LevelRun { Level = level, Setup = setup, Call = call, World = world, Content = content };
        }

        [TestCaseSource(nameof(Cases))]
        public void CustomWorld0(string key, int seed)
        {
            DataNode want = Digest()["battles"][key];
            LevelPlain battle;
            LevelWorld0Tests.LevelRun run;
            try
            {
                battle = Battles[key](K.Custom);
                Assert.That(battle.Json(), Is.EqualTo(want["battle"].Text()), key + ": the battle differs from the JS's (by value)");
                run = Run(battle, seed);
            }
            catch (NotPortedException e)
            {
                Assert.Inconclusive(key + " seed " + seed + " waits: " + e.Message);
                return;
            }
            DataNode seeded = want["seeds"][seed.ToString(System.Globalization.CultureInfo.InvariantCulture)];
            Assert.That(run.Setup.General.Corner + " " + run.Setup.General.Index, Is.EqualTo(seeded["general"]["corner"].Text() + " " + seeded["general"]["index"].Number()), key + ": the man played");
            MemoTables memo = run.World.Memo;
            string canonical = LevelCanonical.Of(run.Call, run.Level, inputs => run.Content.Cost.KitLevel(memo, inputs), run.Content.Lies.Of);
            Assert.That(Sha256(canonical), Is.EqualTo(seeded["call"].Text()), key + " seed " + seed + ": the createWorld call differs from the JS's (by value)");
            Assert.That(WorldHash.Of(run.World), Is.EqualTo(seeded["worldHash"].Text()), key + " seed " + seed + ": world 0's worldHash");
            if (seed != 1) return;
            World replay;
            SnapshotCodec codec;
            try
            {
                replay = World0Args.Make(K.T, Path.Combine(Fixtures, key), 0, out codec);
            }
            catch (NotPortedException e)
            {
                Assert.Inconclusive(key + ": the recorded call made again reaches what is not ported: " + e.Message);
                return;
            }
            string text = codec.SaveProbe(replay, Lifetime.Carried).ToJson();
            Assert.That(Sha256(text), Is.EqualTo(seeded["files"]["world0-0.json"].Text()), key + ": the recorded call made again is not the JS's world 0 record");
        }
    }
}
