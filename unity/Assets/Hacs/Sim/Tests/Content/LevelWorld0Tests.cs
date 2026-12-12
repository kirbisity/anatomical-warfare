// Slice B6a: each scenario level's world 0, made by the C# from its setup (as main.js starts a level), against the JS's
// (Tests/Probes~/b6-world0, written by unity/Tools~/probes-b6-world0.mjs): for each level and seed 1-4, the createWorld call by value (its
// canonical text's sha256, LevelCanonical) and world 0's worldHash (sim.js:347); at seed 1 also the recorded call made again (World0Args)
// is the JS's world 0 record byte for byte (World0ParityTests' comparison), and the C#'s own world 0 is that world but for the memos. A level
// that reaches what is not ported is Inconclusive, naming it; a level the probe left out (digest `waiting`) is Inconclusive with its need.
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
    public class LevelWorld0Tests
    {
        // HACS's pack with the places' objects in (PlacesPack: pyongyang's floor), until HacsPack registers them itself (B3-T, needs/b7.md 1).
        private static readonly Tables T = PlacesPack.LoadTables(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "b6-world0");

        private static DataNode Digest() => Data.Parse(File.ReadAllText(Path.Combine(Fixtures, "digest.json")), "digest.json");

        private static readonly int[] Seeds = { 1, 2, 3, 4 };

        /// <summary>Every level of SCENARIOS (the module's order) at every seed: none left out.</summary>
        private static IEnumerable<TestCaseData> Levels()
        {
            DataNode scenarios = ScenariosTables.Load().Tables["SCENARIOS"];
            foreach (KeyValuePair<string, DataNode> member in scenarios.Members) // js-for-of
                for (int i = 0; i < Seeds.Length; i++) yield return new TestCaseData(member.Key, Seeds[i]).SetName("LevelWorld0(" + member.Key + "," + Seeds[i] + ")");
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

        /// <summary>A level's run: its setup, its call, the C#'s world 0.</summary>
        internal sealed class LevelRun
        {
            public ScenarioLevel Level;
            public BoutSetup Setup;
            public WorldCall Call;
            public World World;
            public WorldContent Content;
        }

        /// <summary>
        /// The C#'s world 0 of a level at a seed, its setup as main.js makes it (probes-b6-world0.mjs levelSetup, which cites the lines): the
        /// cast from the seeded stream (:4008-4009), each side at its size (:4011, :219), its lead (:4002, :4013), the names told apart
        /// (:605-612), the level's scene its place (:616), the red lead played (:619), Battle Mode (:623), 'high' (:625); then createSim's call
        /// (sim.js:78-80) and createWorld (SimWorld). createSim itself stops at armGenerals (B6b): world 0 is createWorld's world.
        /// </summary>
        internal static LevelRun Run(string key, int seed, Scenarios scenarios = null)
        {
            scenarios ??= new Scenarios(T, new CastMakers(T, CastTables.Load()), ScenariosTables.Load(), new ArmyThemes(T, ArmyThemesTables.Load()));
            var setup = new BoutSetup { Mode = "level", Scenario = key, Muster = null };
            var bout = (SimSetup.ScenarioBoutLevel)SimSetup.SimLevel(setup, scenarios);
            ScenarioLevel level = bout.Level;
            WorldContent content = WorldContent.Load(T);
            var rosters = new OrderedMap<string, List<BodyInputs>>();
            if (level.Cast != null)
            {
                CastSides sides = level.Cast(Rng.Seeded(seed));
                rosters["red"] = sides["red"];
                rosters["blue"] = sides["blue"];
            }
            else
            {
                List<(BodyInputs Inputs, string Corner)> fighters = scenarios.ScenarioFighters(level);
                for (int i = 0; i < fighters.Count; i++) rosters[fighters[i].Corner] = new List<BodyInputs> { fighters[i].Inputs };
            }
            bool stage = level.Stage.Truthy;
            var lead = new OrderedMap<string, int> { ["red"] = 0, ["blue"] = 0 };
            string[] corners = { "red", "blue" };
            if (level.Cast != null && !stage)
            {
                WorldOptions kit = content.Given(new WorldOptions());
                for (int c = 0; c < corners.Length; c++)
                {
                    int index = Worlds.DefaultGeneralIndex(kit, rosters[corners[c]]);
                    lead[corners[c]] = index < 0 ? 0 : index;
                }
            }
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
            setup.General = new BoutGeneral { Corner = "red", Index = lead["red"] };
            setup.BattleMode = !stage;
            setup.SimQuality = "high";
            WorldCall call = SimSetup.WorldCallOf(setup, bout, null);
            World world = SimWorld.CreateWorld(T, call, content);
            return new LevelRun { Level = level, Setup = setup, Call = call, World = world, Content = content };
        }

        /// <summary>
        /// A `tables(...)` difference that is E2's known gap, not the content's: the JS lists the object as a table object, the replay loaded
        /// that very row unfit (SnapshotCodec.UnfitTableRows: the Tables hold no object of the world's class at that path, as scenarios.js's
        /// SCENARIOS held as its data file's nodes, or props/arenasize.js's PlaceArena where the world holds an Arena), so the replay holds a new
        /// object there too and lists it again only because it was loaded so; a world the C# makes holds an equal new object, unlisted. Only
        /// "expected the path the replay loaded unfit, got not listed" is this; any other listing difference is the content's.
        /// </summary>
        private static bool LoadedUnfit(SnapshotCodec replayCodec, SnapshotDifference difference)
        {
            if (!difference.Path.StartsWith("tables(", StringComparison.Ordinal) || difference.Actual != "not listed") return false;
            string loaded = " = " + difference.Expected + ": ";
            for (int i = 0; i < replayCodec.UnfitTableRows.Count; i++) if (replayCodec.UnfitTableRows[i].Contains(loaded)) return true;
            return false;
        }

        [TestCaseSource(nameof(Levels))]
        public void LevelWorld0(string key, int seed)
        {
            DataNode digest = Digest();
            if (digest["waiting"].Has(key)) Assert.Inconclusive(key + " waits: " + digest["waiting"][key].Text());
            DataNode want = digest["levels"][key][seed.ToString(System.Globalization.CultureInfo.InvariantCulture)];
            LevelRun run;
            try
            {
                run = Run(key, seed);
            }
            catch (NotPortedException e)
            {
                Assert.Inconclusive(key + " seed " + seed + " waits: " + e.Message);
                return;
            }
            MemoTables memo = run.World.Memo;
            string canonical = LevelCanonical.Of(run.Call, run.Level, inputs => run.Content.Cost.KitLevel(memo, inputs), run.Content.Lies.Of, () => LevelCanonical.TerrainOf(T, run.World));
            Assert.That(Sha256(canonical), Is.EqualTo(want["call"].Text()), key + " seed " + seed + ": the createWorld call differs from the JS's (by value)");
            Assert.That(WorldHash.Of(run.World), Is.EqualTo(want["worldHash"].Text()), key + " seed " + seed + ": world 0's worldHash");
            if (seed != 1) return;
            string dir = Path.Combine(Fixtures, key);
            World replay;
            SnapshotCodec codec;
            try
            {
                replay = World0Args.Make(T, dir, 0, out codec);
            }
            catch (NotPortedException e)
            {
                Assert.Inconclusive(key + ": the recorded call made again reaches what is not ported: " + e.Message);
                return;
            }
            string text = codec.SaveProbe(replay, Lifetime.Carried).ToJson();
            Assert.That(Sha256(text), Is.EqualTo(want["files"]["world0-0.json"].Text()), key + ": the recorded call made again is not the JS's world 0 record");
            List<SnapshotDifference> differences = new SnapshotDiff { Relative = 0 }.Compare(codec.SaveProbe(replay, Lifetime.Carried), new SnapshotCodec(T).SaveProbe(run.World, Lifetime.Carried), 100000);
            var other = new StringBuilder();
            int others = 0, memos = 0, unfit = 0;
            for (int i = 0; i < differences.Count; i++)
            {
                SnapshotDifference difference = differences[i];
                if (difference.Path.StartsWith("memo.", StringComparison.Ordinal) || difference.Path.StartsWith("tables(memo.", StringComparison.Ordinal))
                {
                    memos += 1;
                    continue;
                }
                if (LoadedUnfit(codec, difference))
                {
                    unfit += 1;
                    continue;
                }
                if (others < 12) other.Append(difference).Append("; ");
                others += 1;
            }
            TestContext.Progress.WriteLine(key + " world 0 by the C#'s content against the recorded call's: " + differences.Count + " differences, " + memos + " under memo., "
                + unfit + " table rows the replay itself loads unfit (not listed by a world the C# makes), " + others + " other");
            Assert.That(others, Is.EqualTo(0), key + ": the C#'s world 0 differs from the recorded call's beyond the memos: " + other);
        }
    }
}
