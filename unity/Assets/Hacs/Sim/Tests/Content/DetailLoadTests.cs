// Slice B6b: detailload.js worldDetailShare (Content/Detail/DetailLoad.cs, over DetailLoadTables.g.cs from gen-detailload.mjs) against the JS's, step by
// step: Tests/Probes~/b6-detailload/shares.json (unity/Tools~/probes-b6-detailload.mjs) holds scripts of steps (each a run of one stepLoad at one quality
// tier, 1/60 s a step) and the share the JS gave after every step, run-length coded; the C# replays each script and its runs must be the same, share by
// share (the shares are rounded to thousandths, so they are compared as the numbers they are, exactly).
using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Content;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class DetailLoadTests
    {
        private static DataNode Shares() => Data.Parse(File.ReadAllText(Path.Combine(SimFiles.Root, "Tests", "Probes~", "b6-detailload", "shares.json")), "shares.json");

        private static IEnumerable<TestCaseData> Scripts()
        {
            foreach (DataNode script in Shares()["scripts"].Items) yield return new TestCaseData(script["name"].Text()).SetName("DetailShare(" + script["name"].Text() + ")");
        }

        private static StepLoad LoadOf(DataNode n)
        {
            if (n.IsNull) return null;
            double Count(string key) => n[key].IsString ? double.NaN : n[key].Number();
            return new StepLoad { Full = Count("full"), Unseen = Count("unseen"), Coarse = Count("coarse"), Pose = Count("pose"), HorseFull = Count("horseFull"), HorseCoarse = Count("horseCoarse") };
        }

        /// <summary>Replays a script through the port: the runs of shares it gives, as the probe writes them.</summary>
        internal static List<(double Share, int Steps)> Replay(DetailLoadModel detail, DataNode script, double seconds)
        {
            string quality = script["quality"].IsNull ? null : script["quality"].Text();
            DetailLoadState state = DetailLoadModel.NewDetailLoad();
            var runs = new List<(double, int)>();
            foreach (DataNode segment in script["segments"].Items)
            {
                StepLoad load = LoadOf(segment["load"]);
                for (int step = 0; step < (int)segment["steps"].Number(); step++)
                {
                    double share = detail.WorldDetailShare(state, load, quality, seconds);
                    if (runs.Count > 0 && runs[runs.Count - 1].Item1 == share) runs[runs.Count - 1] = (share, runs[runs.Count - 1].Item2 + 1);
                    else runs.Add((share, 1));
                }
            }
            return runs;
        }

        [TestCaseSource(nameof(Scripts))]
        public void WorldDetailShare(string name)
        {
            DataNode doc = Shares();
            DataNode script = null;
            foreach (DataNode each in doc["scripts"].Items) if (each["name"].Text() == name) script = each;
            Assert.That(script, Is.Not.Null, name);
            List<(double Share, int Steps)> got = Replay(new DetailLoadModel(new DetailLoadTables()), script, doc["seconds"].Number());
            DataNode want = script["runs"];
            Assert.That(got.Count, Is.EqualTo(want.Count), name + ": the number of runs of one share");
            for (int i = 0; i < got.Count; i++)
            {
                Assert.That(SimFiles.Canonical(got[i].Share), Is.EqualTo(SimFiles.Canonical(want[i][0].Number())), name + ": run " + i + "'s share");
                Assert.That(got[i].Steps, Is.EqualTo((int)want[i][1].Number()), name + ": run " + i + "'s length");
            }
        }

        [Test]
        public void TheScriptsMoveTheShare()
        {
            // (A script that never moves the share proves nothing: the swings must walk it down to the floor and back up.)
            DataNode swing = null;
            foreach (DataNode each in Shares()["scripts"].Items) if (each["name"].Text() == "swing-high") swing = each;
            List<(double Share, int Steps)> runs = Replay(new DetailLoadModel(new DetailLoadTables()), swing, Shares()["seconds"].Number());
            double least = 1, most = 0;
            foreach ((double share, int _) in runs) { least = Math.Min(least, share); most = Math.Max(most, share); }
            Assert.That(least, Is.EqualTo(new DetailLoadTables().SimBudget["high"].Floor), "walked down to the floor");
            Assert.That(most, Is.EqualTo(1.0), "and back up to a whole circle");
        }
    }
}
