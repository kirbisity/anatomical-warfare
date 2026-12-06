using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Hacs.Game;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The AI cluster's world-bound readers that today's engine types carry (C8a, census class (b)) against the JS on real fights
    /// (Tools~/golden/ai-readers.mjs -> Tests/Golden/ai-readers.json): the committed probe records of C7.4b (2v2, Sarhu's 60, the wokou level)
    /// and C7.5c (archers, the port), each checked to be the record the golden was made on, loaded, and every reader called on the same men
    /// and pairs of men as the JS. EXACT by float64 bits but for adrenalineGain (`** 0.25`) rallyChance (`**`) and the pairs' weaponDread (Math.hypot is exact;
    /// none else is transcendental), which may be 1e-9 relative off: the bit-equal count is written to the output. The readers write nothing:
    /// the world's save after them is the record's own.
    /// </summary>
    public class AiReadersGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("ai-readers");
        private static readonly Tables T = HorsesFixture.T;
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));
        private static string ProbeDir => Path.Combine(SimFiles.Root, "Tests", "Probes~");

        private static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        private int _doubles;
        private int _bitEqual;

        private void Number(double actual, DataNode expected, string where, bool transcendental = false)
        {
            _doubles++;
            long want = SimFiles.Bits(expected);
            if (SimFiles.Canonical(actual) == want)
            {
                _bitEqual++;
                return;
            }
            double e = BitConverter.Int64BitsToDouble(want);
            double off = Math.Abs(actual - e) / Math.Max(1, Math.Abs(e));
            Assert.That(transcendental && off <= 1e-9, Is.True, where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());
        }

        /// <summary>A reader's result against the JS's: {"r": value} or {"threw": name} (then the C# must throw too).</summary>
        private void Check<TResult>(Func<TResult> reader, DataNode row, string where, bool transcendental = false)
        {
            if (row.Has("threw"))
            {
                Assert.Catch(() => reader(), where + ": the JS threw " + row["threw"].Text());
                return;
            }
            DataNode r = row["r"];
            object value = reader();
            switch (value)
            {
                case double d: Number(d, r, where, transcendental); break;
                case bool b: Assert.That(b, Is.EqualTo(r.Bool()), where); break;
                case string s: Assert.That(s, Is.EqualTo(r.Text()), where); break;
                case double[] list:
                    Assert.That(list.Length, Is.EqualTo(r.Count), where + ": its length");
                    for (int i = 0; i < list.Length; i++) Number(list[i], r[i], where + "[" + i + "]", transcendental);
                    break;
                case null: Assert.That(r.IsNull, Is.True, where + ": null"); break;
                default: Assert.Fail(where + ": a " + value.GetType().Name); break;
            }
        }

        private static Fighter ById(World world, double id)
        {
            foreach (Fighter f in world.Fighters) if (f.Id == id) return f; // js-for-of
            throw new InvalidOperationException("no fighter " + id);
        }

        [Test]
        public void EveryReaderOnEveryManOfFiveRealFights()
        {
            DataNode sites = Golden["sites"];
            Assert.That(sites.Count, Is.EqualTo(5));
            int men = 0;
            int pairs = 0;
            for (int s = 0; s < sites.Count; s++)
            {
                DataNode site = sites[s];
                string text = File.ReadAllText(Path.Combine(ProbeDir, site["record"].Text()));
                Assert.That(Sha256(text), Is.EqualTo(site["sha"].Text()), site["record"].Text() + ": not the record the golden was made on (rerun ai-readers.mjs)");
                var codec = new SnapshotCodec(T);
                World world = codec.LoadProbe(SnapshotDoc.Parse(text));
                string saved = Sha256(codec.SaveProbe(world, Lifetime.Step).ToJson());
                string fight = site["fight"].Text();
                DataNode rows = site["men"];
                Assert.That(rows.Count, Is.EqualTo(world.Fighters.Count), fight + ": its men");
                for (int i = 0; i < rows.Count; i++)
                {
                    DataNode row = rows[i];
                    Fighter f = ById(world, row["id"].Number());
                    string at = fight + " #" + row["id"].Number() + " ";
                    Check(() => AiFns.ReadingOf(D, f), row["readingOf"], at + "readingOf");
                    Check(() => AiFns.ReactionTime(D, T, f), row["reactionTime"], at + "reactionTime");
                    Check(() => AiFns.TroopQuality(D, world, f), row["troopQuality"], at + "troopQuality");
                    Check(() => AiFns.AdrenalineGain(f), row["adrenalineGain"], at + "adrenalineGain", true);
                    Check(() => AiFns.HurtShare(D, T, f), row["hurtShare"], at + "hurtShare");
                    Check(() => AiFns.HurtDueShare(D, T, f), row["hurtDueShare"], at + "hurtDueShare");
                    Check(() => AiFns.DisciplineOf(world, f), row["disciplineOf"], at + "disciplineOf");
                    Check(() => AiFns.Lethality(f), row["lethality"], at + "lethality");
                    Check(() => AiFns.EffectiveRange(D, T, f.Weapon), row["effectiveRange"], at + "effectiveRange");
                    Check(() => AiFns.HalfGripTaken(f.Weapon), row["halfGripTaken"], at + "halfGripTaken");
                    Check(() => AiFns.RingBout(world, f, null), row["ringBoutAlone"], at + "ringBout(undefined)");
                    Check(() => AiFns.ChaseReach(D, f, null), row["chaseReachAlone"], at + "chaseReach(undefined)");
                    Check(() => AiFns.LedNear(D, world, f), row["ledNear"], at + "ledNear");
                    Check(() => AiFns.RunnersSeen(D, world, f), row["runnersSeen"], at + "runnersSeen");
                    Check(() => AiFns.RunnersSeen(D, world, f, 7), row["runnersSeenNear"], at + "runnersSeen(7)");
                    Check(() => AiFns.MayRage(D, f), row["mayRage"], at + "mayRage");
                    Check(() => AiFns.AtFieldEdge(D, world, f), row["atFieldEdge"], at + "atFieldEdge");
                    Check(() => AiFns.RallyChance(D, T, f), row["rallyChance"], at + "rallyChance", true);
                    Check(() => AiFns.ArmourSense(D, f), row["armourSense"], at + "armourSense");
                    Check(() => FinisherFns.ReadyToExecute(f), row["readyToExecute"], at + "readyToExecute");
                    Check(() => ParryKeenFns.ParryKeen(D, T, f), row["parryKeen"], at + "parryKeen");
                    Check(() => ParryKeenFns.ParryWilling(D, T, f), row["parryWilling"], at + "parryWilling");
                    Check(() => FinisherFns.FinisherBlade(D, T, f), row["finisherBlade"], at + "finisherBlade");
                    Check(() => FinisherFns.CanFinish(f), row["canFinish"], at + "canFinish");
                    Check(() => FinisherFns.HelplessOnFloor(f), row["helplessOnFloor"], at + "helplessOnFloor");
                    Check(() => FormationFns.At(f), row["at"], at + "at");
                    Check(() => FormationFns.Holding(f), row["holding"], at + "holding");
                    Check(() => FormationFns.Fighting(f), row["fighting"], at + "fighting");
                    Check(() => DoctrineFns.DocAt(f), row["docAt"], at + "docAt");
                    Check(() => DoctrineFns.DocUp(f), row["docUp"], at + "docUp");
                    Check(() => BattleGeneralFns.SpotOf(f), row["spotOf"], at + "spotOf");
                    Check(() => LastGateFns.LgHips(f), row["lgHips"], at + "lgHips");
                    Check(() => LastGateFns.LgAt(f), row["lgAt"], at + "lgAt");
                    men++;
                }
                rows = site["pairs"];
                for (int i = 0; i < rows.Count; i++)
                {
                    DataNode row = rows[i];
                    Fighter f = ById(world, row["f"].Number());
                    Fighter o = ById(world, row["o"].Number());
                    string at = fight + " #" + row["f"].Number() + " on #" + row["o"].Number() + " ";
                    Check(() => AiFns.WeaponDread(D, f, o), row["weaponDread"], at + "weaponDread", true);
                    Check(() => AiFns.RingBout(world, f, o), row["ringBout"], at + "ringBout");
                    Check(() => AiFns.HeldByMine(world, f, o), row["heldByMine"], at + "heldByMine");
                    Check(() => AiFns.ChaseReach(D, f, o), row["chaseReach"], at + "chaseReach");
                    Check(() => AiFns.AttackPlaces(D, f, o), row["attackPlaces"], at + "attackPlaces");
                    Check(() => AiFns.ClosingSpeed(f, o, 2), row["closingSpeed"], at + "closingSpeed");
                    pairs++;
                }
                rows = site["quarters"];
                for (int i = 0; i < rows.Count; i++) Check(() => AiFns.QuarterOf(D, world, rows[i]["corner"].Text()), rows[i], fight + " quarterOf " + rows[i]["corner"].Text());
                Assert.That(Sha256(codec.SaveProbe(world, Lifetime.Step).ToJson()), Is.EqualTo(saved), fight + ": a reader wrote to the world");
            }
            TestContext.WriteLine("ai-readers: " + men + " men, " + pairs + " pairs; " + _bitEqual + " of " + _doubles + " doubles bit-equal");
        }
    }
}
