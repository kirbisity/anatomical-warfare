using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The AI cluster's functions that C8b part 2's census rerun found free (scratchpad c8b2/FREE.md) against the JS on real fights
    /// (Tools~/golden/ai-think.mjs -> Tests/Golden/ai-think.json), on ai-world's seven committed probe records. `reads`: each function on the
    /// same men as the JS, its result EXACT by float64 bits; the world unchanged after (the record saved again has the JS's sha256), so
    /// perceptionOf.s calls with a man played (world.perceiver set for the call, then put back) leave it as they found it.
    /// </summary>
    public class AiThinkGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("ai-think");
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

        private static string RecordText(string record)
        {
            string path = Path.Combine(ProbeDir, record);
            if (!record.EndsWith(".gz", StringComparison.Ordinal)) return File.ReadAllText(path);
            using (var file = File.OpenRead(path))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        private int _doubles;
        private int _bitEqual;

        private void Number(double actual, DataNode expected, string where)
        {
            _doubles++;
            if (SimFiles.Canonical(actual) == SimFiles.Bits(expected))
            {
                _bitEqual++;
                return;
            }
            Assert.Fail(where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());
        }

        /// <summary>A result against the JS's encoding (ai-think.mjs enc: f64 numbers, {f: id}, {o: [[key, value]...]}, {u: 0}).</summary>
        private void Same(object value, DataNode r, string where)
        {
            switch (value)
            {
                case null: Assert.That(r.IsNull || (r.IsObject && r.Has("u")), Is.True, where + ": null or undefined, the JS " + r.ToString()); break;
                case double d: Number(d, r, where); break;
                case bool b: Assert.That(b, Is.EqualTo(r.Bool()), where); break;
                case double[] list:
                    Assert.That(list.Length, Is.EqualTo(r.Count), where + ": its length");
                    for (int i = 0; i < list.Length; i++) Number(list[i], r[i], where + "[" + i + "]");
                    break;
                case object[] items:
                    Assert.That(items.Length, Is.EqualTo(r.Count), where + ": its length");
                    for (int i = 0; i < items.Length; i++) Same(items[i], r[i], where + "[" + i + "]");
                    break;
                case KeyValuePair<string, object>[] pairs:
                    DataNode o = r["o"];
                    Assert.That(pairs.Length, Is.EqualTo(o.Count), where + ": its keys");
                    for (int i = 0; i < pairs.Length; i++)
                    {
                        Assert.That(pairs[i].Key, Is.EqualTo(o[i][0].Text()), where + ": key " + i);
                        Same(pairs[i].Value, o[i][1], where + "." + pairs[i].Key);
                    }
                    break;
                default: Assert.Fail(where + ": a " + value.GetType().Name); break;
            }
        }

        private static KeyValuePair<string, object> Pair(string key, object value) => new KeyValuePair<string, object>(key, value);

        /// <summary>perceptionOf's result as the golden spreads it (`engaged` a list in the Set's order).</summary>
        private static object Spread(Perception view)
        {
            if (view == null) return null;
            var engaged = new List<object>();
            foreach (double? id in view.Engaged) engaged.Add(id == null ? null : (object)id.Value);   // js-for-of
            return new[] { Pair("id", view.Id), Pair("at", view.At), Pair("eye", view.Eye), Pair("ahead", view.Ahead), Pair("cos", view.Cos), Pair("engaged", engaged.ToArray()) };
        }

        private static Fighter Man(World world, DataNode a) => a.IsNull ? null : world.Fighters[(int)a["f"].Number()];

        /// <summary>perceptionOf with the man `perceiver` played (world.perceiver set for the call, then put back as it was), or as the world is.</summary>
        private static Perception PerceivedAs(World world, DataNode a)
        {
            if (a["perceiver"].IsNull) return AiFns.PerceptionOf(D, world);
            double? before = world.Perceiver;
            world.Perceiver = a["perceiver"].Number();
            try
            {
                return AiFns.PerceptionOf(D, world);
            }
            finally
            {
                world.Perceiver = before;
            }
        }

        private static OrderedMap<double, double> Crowds(DataNode a)
        {
            var crowds = new OrderedMap<double, double>();
            DataNode list = a["crowds"];
            for (int i = 0; i < list.Count; i++) crowds[list[i][0].Number()] = SimFiles.Double(list[i][1]);
            return crowds;
        }

        private static object Invoke(World world, string fn, DataNode a)
        {
            switch (fn)
            {
                case "perceptionOf": return Spread(PerceivedAs(world, a[0]));
                case "perceivedBy": return AiFns.PerceivedBy(D, a[0]["perceiver"].IsNull ? null : PerceivedAs(world, a[0]), Man(world, a[1]));
                case "pursuedByOthers": return AiFns.PursuedByOthers(D, world, Man(world, a[0]), Man(world, a[1]), Crowds(a[2]));
                case "brokenArms": return AiFns.BrokenArms(world.Tables, Man(world, a[0]));
                case "horseFailing": return AiFns.HorseFailing(D, world.Tables, world.Fighters[(int)a[0]["horse"].Number()].Mount);
                case "battleField": return AiFns.BattleField(D, world, Man(world, a[0]));
                case "outOfLine": return AiFns.OutOfLine(Man(world, a[0]));
                case "inSight": return AiFns.InSight(world.Tables, Man(world, a[0]), Man(world, a[1]));
                default: throw new InvalidOperationException("ai-think: no call " + fn);
            }
        }

        /// <summary>
        /// ai.js:896 thinkAll's wiring since seeingField runs the think inside the crowd grid (World an ICrowdWorld): on the 2v2 record the think
        /// reaches thinkEachMan's first waiting step (keepGenerals: physics.js inFight, TA7), and what it did before (the grids, the crowd
        /// grid live, fieldSeen) is undone on the way out: fieldSeen is null again, and the crowd grid live before (the record is taken inside a
        /// step: its step grid) is live again. (The think's grids, ai.js nearGrid and sightGrid and crowdgrid.js's 'think' grid, are filled and
        /// stay filled, as the JS's do: they are in the record, so it is not the record before.)
        /// </summary>
        [Test]
        public void ThinkAllRunsInTheCrowdGridToItsFirstWaitingStep()
        {
            DataNode golden = Golden["sites"][0];
            string text = RecordText(golden["record"].Text());
            var codec = new SnapshotCodec(T);
            World world = codec.LoadProbe(SnapshotDoc.Parse(text));
            Physics.ICrowdGridCells live = ((Physics.ICrowdWorld)world).CrowdGridState.Live;
            var error = Assert.Throws<NotPortedException>(() => Hacs.Sim.AI.Think.ThinkAll(D, world, 1.0 / 60));
            Assert.That(error.Message, Does.StartWith("not ported: ai.js:989 keepGenerals"));
            Assert.That(world.Engine.Ai.FieldSeen, Is.Null, "fieldSeen after the think");
            Assert.That(((Physics.ICrowdWorld)world).CrowdGridState.Live, Is.SameAs(live), "the crowd grid live before the think (the record's step grid) is not put back");
        }

        [Test]
        public void FreeFunctionsOnSevenRealFights()
        {
            DataNode sites = Golden["sites"];
            Assert.That(sites.Count, Is.EqualTo(7));
            int reads = 0;
            var seen = new OrderedSet<string>();
            for (int s = 0; s < sites.Count; s++)
            {
                DataNode golden = sites[s];
                string text = RecordText(golden["record"].Text());
                Lifetime from = golden.Has("substep") ? Lifetime.Substep : Lifetime.Step;
                Assert.That(Sha256(text), Is.EqualTo(golden["sha"].Text()), golden["record"].Text() + ": not the record the golden was made on (rerun ai-think.mjs)");
                var codec = new SnapshotCodec(T);
                World world = codec.LoadProbe(SnapshotDoc.Parse(text));
                string fight = golden["fight"].Text();
                Assert.That(Sha256(codec.SaveProbe(world, from).ToJson()), Is.EqualTo(golden["sha"].Text()), fight + ": the record does not round-trip as the JS wrote it");
                DataNode rows = golden["reads"];
                for (int i = 0; i < rows.Count; i++)
                {
                    DataNode row = rows[i];
                    string fn = row["fn"].Text();
                    string where = fight + " read " + i + " " + fn;
                    seen.Add(fn);
                    if (row.Has("threw")) Assert.Catch(() => Invoke(world, fn, row["a"]), where + ": the JS threw " + row["threw"].Text());
                    else Same(Invoke(world, fn, row["a"]), row["r"], where);
                    reads++;
                }
                Assert.That(Sha256(codec.SaveProbe(world, from).ToJson()), Is.EqualTo(golden["sha"].Text()), fight + ": a reader wrote to the world");
            }
            TestContext.WriteLine("ai-think: " + reads + " reads, " + seen.Count + " functions; " + _bitEqual + " of " + _doubles + " doubles bit-equal");
        }
    }
}
