using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Phase parity for slice C7.3b's step phases (ChooseDetail, PhysicalMen, Proxies, Blocks) and the Prelude's intent stage (updateIntent): the JS
    /// engine's state before (Probes~/c7-3b, written by unity/Tools~/probes-c7-3b.mjs), loaded, the C# run on it, saved, and the save's sha256
    /// compared with the JS record's after (byte-equal: every number by its bits, rng.state exact). A path that reaches another slice's
    /// placeholder is Inconclusive, naming the placeholder.
    /// </summary>
    public class IntentPhaseTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));

        private static string Fixtures => Path.Combine(SimFiles.Root, "Tests", "Probes~", "c7-3b");

        private static string Sha256(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        private static string AfterHash(string fight, int step, string phase)
        {
            DataNode after = Data.Parse(File.ReadAllText(Path.Combine(Fixtures, fight, "after.json")), fight + "/after.json")["tables"]["after"];
            string found = null;
            foreach (KeyValuePair<string, DataNode> record in after.Members) // js-for-of
                if (record.Key.StartsWith("step" + step + "/") && record.Key.EndsWith("-after-" + phase + ".json")) found = record.Value.Text();
            Assert.That(found, Is.Not.Null, fight + " after " + phase);
            return found;
        }

        private static string Before(string fight, int step, string phase)
        {
            string[] files = Directory.GetFiles(Path.Combine(Fixtures, fight, "step" + step), "*-before-" + phase + ".json");
            Assert.That(files.Length, Is.EqualTo(1), fight + " before " + phase);
            return files[0];
        }

        /// <summary>Whether the phase has work at the record: a blow on a block among the step's events; a pose; a tier-3 or 4 fight.</summary>
        private static bool HasWork(World world, StepPhase phase)
        {
            if (phase == StepPhase.Blocks)
            {
                for (int i = (int)(world.BlockCursor ?? 0); i < world.Events.Count; i++)
                {
                    string kind = world.Events[i].Kind;
                    if (kind == "blocked" || kind == "bladeBlock" || kind == "parry" || kind == "beatenThrough" || kind == "deflect") return true;
                }
                return false;
            }
            if (phase == StepPhase.Proxies)
            {
                for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Detail == FighterDetails.Proxy && Physics.IntentFns.ProxyBeat(world, world.Fighters[i])) return true;
                return false;
            }
            return world.Fighters.Count > 0;
        }

        // A case (`<fight> step <n> <phase>` of the phases alone; the test's own name, `UpdateIntent(duel step <n> man <m>)` or
        // `<stage>(<fight> step <n> man <m>)`, of the others) -> the placeholder its run reaches first (the source site in the
        // NotPortedException), until that port is swapped in. A stop not listed here fails, as does a listed case that runs (REVIEW-5 F4).
        private static readonly string[][] Blocked =
        {
        };

        private static string BlockedBy(string key)
        {
            for (int i = 0; i < Blocked.Length; i++) if (Blocked[i][0] == key) return Blocked[i][1];
            return null;
        }

        [TestCase("duel", 97, StepPhase.Blocks, "blocks")]
        [TestCase("duel", 185, StepPhase.Blocks, "blocks")]
        [TestCase("duel", 300, StepPhase.PhysicalMen, "physicalMen")]
        [TestCase("sarhu60", 101, StepPhase.ChooseDetail, "chooseDetail")]
        // (Re-recorded from the C# by X1, PARITY D54: its after hash is the C#'s own since CarryProxy carries a pose on foot as his stance
        // went before it is eased; the JS's was df20bea2..., which the C# gave until then. 27 men are posed at this beat.)
        [TestCase("sarhu60", 101, StepPhase.Proxies, "proxies")]
        public void ThePhaseAloneTakesTheBeforeRecordToTheAfter(string fight, int step, StepPhase phase, string name)
        {
            SnapshotDoc before = SnapshotDoc.Parse(File.ReadAllText(Before(fight, step, name)));
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(before);
            Assert.That(HasWork(world, phase), Is.True, fight + ": the phase has work at this step");
            string key = fight + " step " + step.ToString(CultureInfo.InvariantCulture) + " " + name;
            string expected = BlockedBy(key);
            try
            {
                Stepping.Run(world, phase, 1.0 / 60);
            }
            catch (NotPortedException e)
            {
                if (expected != null && e.Message.Contains(expected)) Assert.Inconclusive("blocked by a placeholder: " + e.Message);
                throw;
            }
            Assert.That(expected, Is.Null, key + " is listed in Blocked (" + expected + ") and runs to its end: unlist it");
            SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Step);
            if (Sha256(saved.ToJson()) != AfterHash(fight, step, name))
            {
                List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(before, saved);
                Assert.Fail(fight + " " + name + ": the save is not the after record (the JS's, or the C#'s where re-recorded, PARITY D54); against the before record: " + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved)));
            }
        }

        /// <summary>The intent stage records (Probes~/c7-3b/duel/intent): each (step, man, dt, before file, after sha256).</summary>
        public static IEnumerable<TestCaseData> IntentCases()
        {
            string dir = Path.Combine(Fixtures, "duel", "intent");
            DataNode records = Data.Parse(File.ReadAllText(Path.Combine(dir, "index.json")), "intent/index.json")["tables"]["records"];
            for (int r = 0; r < records.Count; r++)
            {
                DataNode record = records[r];
                string dt = record["dt"].Text();
                yield return new TestCaseData(record["before"].Text(), (int)record["fighter"].Number(), dt, record["after"].Text())
                    .SetName("UpdateIntent(duel step " + record["step"].Number().ToString(CultureInfo.InvariantCulture) + " man " + record["fighter"].Number().ToString(CultureInfo.InvariantCulture) + ")");
            }
        }

        /// <summary>physics.js:3350 updateIntent alone, on one man: the JS's state before it, run, saved, its sha256 the JS's after.</summary>
        [TestCaseSource(nameof(IntentCases))]
        public void UpdateIntentAloneTakesTheBeforeRecordToTheAfter(string beforeFile, int fighter, string dt, string afterHash)
        {
            SnapshotDoc before = SnapshotDoc.Parse(File.ReadAllText(Path.Combine(Fixtures, "duel", "intent", beforeFile)));
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(before);
            double span = Bits(dt);
            string key = TestContext.CurrentContext.Test.Name;
            string expected = BlockedBy(key);
            try
            {
                Physics.IntentFns.UpdateIntent(world, world.Fighters[fighter], span);
            }
            catch (NotPortedException e)
            {
                if (expected != null && e.Message.Contains(expected)) Assert.Inconclusive("blocked by a placeholder: " + e.Message);
                throw;
            }
            Assert.That(expected, Is.Null, key + " is listed in Blocked (" + expected + ") and runs to its end: unlist it");
            SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Step);
            if (Sha256(saved.ToJson()) != afterHash)
            {
                List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(before, saved);
                Assert.Fail("updateIntent: the save is not the JS's after record; against the before record: " + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved)));
            }
        }

        /// <summary>The fights whose stage records part 2 wrote (Probes~/c7-3b/&lt;fight&gt;/stages, probes-c7-3b.mjs recordStages).</summary>
        private static readonly string[] StageFights = { "duel", "2v2", "staff", "riders" };

        private static DataNode StageRecords(string fight) =>
            Data.Parse(File.ReadAllText(Path.Combine(Fixtures, fight, "stages", "index.json")), fight + "/stages/index.json")["tables"]["records"];

        /// <summary>Each stage record: (fight, its place in the fight's index).</summary>
        public static IEnumerable<TestCaseData> StageCases()
        {
            for (int f = 0; f < StageFights.Length; f++)
            {
                DataNode records = StageRecords(StageFights[f]);
                for (int r = 0; r < records.Count; r++)
                {
                    DataNode record = records[r];
                    yield return new TestCaseData(StageFights[f], r).SetName(record["stage"].Text() + "(" + StageFights[f] + " step " + record["step"].Number().ToString(CultureInfo.InvariantCulture)
                        + " man " + record["fighter"].Number().ToString(CultureInfo.InvariantCulture) + ")");
                }
            }
        }

        /// <summary>
        /// One stage alone (throwPunch, perform, holdGuard; applyDefence and runCarry on the intent loaded at fighter.intent): the JS's state before
        /// its call, the call made with the record's arguments, saved, its sha256 the JS's after (and what it returned, the JS's).
        /// </summary>
        [TestCaseSource(nameof(StageCases))]
        public void TheStageAloneTakesTheBeforeRecordToTheAfter(string fight, int at)
        {
            DataNode record = StageRecords(fight)[at];
            string stage = record["stage"].Text();
            SnapshotDoc before = SnapshotDoc.Parse(File.ReadAllText(Path.Combine(Fixtures, fight, "stages", record["before"].Text())));
            var codec = new SnapshotCodec(T);
            World world = null;
            try
            {
                world = codec.LoadProbe(before);
            }
            catch (System.FormatException e) when (e.Message.Contains("engine.ai.headcount"))
            {
                // (A call the AI makes is recorded inside thinkAll, where ai.js's headcount is set; the census never saw it set, so the
                // engine's Headcount has no fields: needs/c7-3b.md.)
                Assert.Inconclusive("blocked by the census: the record is taken inside thinkAll and engine.ai.headcount has no fields (" + e.Message + ")");
            }
            Fighter man = world.Fighters[(int)record["fighter"].Number()];
            bool? made = null;
            string key = TestContext.CurrentContext.Test.Name;
            string expected = BlockedBy(key);
            try
            {
                if (stage == "throwPunch")
                {
                    DataNode a = record["args"];
                    double[] place = null;
                    if (!a["at"].IsNull)
                    {
                        place = new double[a["at"].Count];
                        for (int i = 0; i < place.Length; i++) place[i] = Bits(a["at"][i].Text());
                    }
                    made = Physics.IntentFns.ThrowPunch(world, man, a["type"].Text(), a["zone"].IsNull ? null : a["zone"].Text(), a["heavy"].Bool(), place, a["riposte"].Bool(), Bits(a["coil"].Text()),
                        a["gap"].Bool(), a["man"].IsNull ? null : world.Fighters[(int)a["man"].Number()]);
                }
                else if (stage == "perform")
                {
                    DataNode a = record["args"];
                    made = Physics.IntentFns.Perform(world, man, a["name"].Text(), a["side"].IsNull ? (double?)null : Bits(a["side"].Text()), a["from"].IsNull ? (double?)null : a["from"].Number(), a["held"].Bool());
                }
                else if (stage == "holdGuard")
                {
                    DataNode striker = record["args"]["striker"];
                    Physics.IntentFns.HoldGuard(world, man, striker.IsNull ? null : world.Fighters[(int)striker.Number()]);
                }
                else Physics.IntentFns.PoseStage(world, man, stage, Bits(record["dt"].Text()));
            }
            catch (NotPortedException e)
            {
                if (expected != null && e.Message.Contains(expected)) Assert.Inconclusive("blocked by a placeholder: " + e.Message);
                throw;
            }
            Assert.That(expected, Is.Null, key + " is listed in Blocked (" + expected + ") and runs to its end: unlist it");
            if (record.Has("made") && !record["made"].IsNull) Assert.That(made, Is.EqualTo(record["made"].Bool()), stage + " returned");
            SnapshotDoc saved = codec.SaveProbe(world, Lifetime.Step);
            if (Sha256(saved.ToJson()) != record["after"].Text())
            {
                // (HACS_C73B_RECORDS=DIR, where probes-c7-3b.mjs --stages wrote the records after under the same variable: the save against the
                // JS's own record after, which shows a key the JS wrote and this did not.)
                string records = System.Environment.GetEnvironmentVariable("HACS_C73B_RECORDS");
                string afterFile = records == null ? null : Path.Combine(records, fight + "-" + record["before"].Text().Replace("-before.json", "-after.json"));
                if (afterFile != null && File.Exists(afterFile))
                {
                    List<SnapshotDifference> against = new SnapshotDiff { Relative = 0 }.Compare(SnapshotDoc.Parse(File.ReadAllText(afterFile)), saved, 4000);
                    Assert.Fail(stage + ": the save is not the JS's after record; against that record: " + (against.Count == 0 ? "no difference by value" : against.Count + " differences; outside punch.spec: " + string.Join("; ", against.FindAll(d => !d.ToString().Contains(".punch.spec."))) + "; the first: " + against[0]));
                }
                List<SnapshotDifference> moved = new SnapshotDiff { Relative = 0 }.Compare(before, saved);
                Assert.Fail(stage + ": the save is not the JS's after record; against the before record: " + (moved.Count == 0 ? "no difference by value" : string.Join("; ", moved)));
            }
        }

        /// <summary>The fights whose aimed throwPunch records the fix round wrote (Probes~/c7-3b/&lt;fight&gt;/aimed, probes-c7-3b.mjs recordAimed).</summary>
        private static readonly string[] AimedFights = { "duel", "2v2", "staff" };

        private static DataNode AimedRecords(string fight) =>
            Data.Parse(File.ReadAllText(Path.Combine(Fixtures, fight, "aimed", "index.json")), fight + "/aimed/index.json")["tables"]["records"];

        /// <summary>Each aimed record: (fight, its place in the fight's index).</summary>
        public static IEnumerable<TestCaseData> AimedCases()
        {
            for (int f = 0; f < AimedFights.Length; f++)
            {
                DataNode records = AimedRecords(AimedFights[f]);
                for (int r = 0; r < records.Count; r++)
                {
                    DataNode record = records[r];
                    yield return new TestCaseData(AimedFights[f], r).SetName("ThrowPunchAt(" + AimedFights[f] + " step " + record["step"].Number().ToString(CultureInfo.InvariantCulture)
                        + " man " + record["fighter"].Number().ToString(CultureInfo.InvariantCulture) + " " + record["args"]["type"].Text() + ")");
                }
            }
        }

        private static string Hex(double x) => System.BitConverter.DoubleToInt64Bits(x).ToString("x16", CultureInfo.InvariantCulture) + " (" + x.ToString("R", CultureInfo.InvariantCulture) + ")";

        /// <summary>
        /// physics.js:2945 throwPunch with `at` given, the path that runs today (manNear, not opponentFor; the place, not aimPoint): a blow the AI
        /// began, made again at the start of its think on the JS's state there, `at` its mark (REVIEW-2 D1). What the blow cost, by bits: the
        /// man's stamina after, punch.drain, and the generator's state after (the aim's scatter draws three numbers or none).
        /// </summary>
        [TestCaseSource(nameof(AimedCases))]
        public void ThrowPunchAtAPlaceCostsWhatItCostsInTheJs(string fight, int at)
        {
            DataNode record = AimedRecords(fight)[at];
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(File.ReadAllText(Path.Combine(Fixtures, fight, "aimed", record["before"].Text()))));
            Fighter man = world.Fighters[(int)record["fighter"].Number()];
            Assert.That(Hex(man.Stamina), Is.EqualTo(Hex(Bits(record["stamina"]["before"].Text()))), "stamina before (the record loaded)");
            Assert.That(world.Rng.State, Is.EqualTo((uint)record["rng"]["before"].Number()), "rng.state before (the record loaded)");
            DataNode a = record["args"];
            var place = new double[a["at"].Count];
            for (int i = 0; i < place.Length; i++) place[i] = Bits(a["at"][i].Text());
            bool made = Physics.IntentFns.ThrowPunch(world, man, a["type"].Text(), a["zone"].IsNull ? null : a["zone"].Text(), a["heavy"].Bool(), place, a["riposte"].Bool(), Bits(a["coil"].Text()),
                a["gap"].Bool(), a["man"].IsNull ? null : world.Fighters[(int)a["man"].Number()]);
            Assert.That(made, Is.EqualTo(record["made"].Bool()), "throwPunch returned");
            // (one after another, not in Assert.Multiple: Unity's NUnit, com.unity.ext.nunit 2.1.0, is NUnit 3.5 and has none)
            Assert.That(Hex(man.Stamina), Is.EqualTo(Hex(Bits(record["stamina"]["after"].Text()))), "stamina after");
            if (made) Assert.That(Hex(man.Punch.Drain.Value), Is.EqualTo(Hex(Bits(record["drain"].Text()))), "punch.drain");
            Assert.That(world.Rng.State, Is.EqualTo((uint)record["rng"]["after"].Number()), "rng.state after");
        }

        /// <summary>
        /// Tripwire for the branch Intent.cs StatesPose drops: physics.js:3570-3576, a charging man's pose from `STYLES[fighter.style].charge`.
        /// The C# takes the plain charge for every man, which is right only while no style has a top-level `charge` (a nested one, a bow's
        /// `throws.charge` and the like, is not it). A style that gains one fails here: port the branch with it.
        /// </summary>
        [Test]
        public void NoStyleHasACharge()
        {
            DataNode styles = Data.Parse(SimFiles.Read("Data", "moves.json"), "moves.json")["tables"]["STYLES"];
            Assert.That(styles.Count, Is.GreaterThan(100), "the STYLES table was read");
            var charged = new List<string>();
            foreach (KeyValuePair<string, DataNode> style in styles.Members) // js-for-of
                if (style.Value.Has("charge")) charged.Add(style.Key);
            Assert.That(charged, Is.Empty, "STYLES with a `charge`: port physics.js:3570-3576 into Intent.cs StatesPose, and read `charge.fours` in RootsFeetPlaceholders.StyleChargeFours (physics.js:5328)");
            FieldInfo[] fields = typeof(StyleSpec).GetFields();
            for (int i = 0; i < fields.Length; i++)
                Assert.That(fields[i].GetCustomAttribute<JsAttribute>()?.Key, Is.Not.EqualTo("charge"), "StyleSpec." + fields[i].Name + " is STYLES' `charge`: port physics.js:3570-3576 into Intent.cs StatesPose");
        }

        /// <summary>"<JS text> <float64 bits hex>" to the double by its bits.</summary>
        private static double Bits(string text)
        {
            string hex = text.Substring(text.LastIndexOf(' ') + 1);
            return System.BitConverter.Int64BitsToDouble(long.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }
    }
}
