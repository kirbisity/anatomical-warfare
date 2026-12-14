using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// (round 25, the per-frame garbage) A hand built from a worker's kept scratch and pooled part arrays (HandForm.HandParts, then Recycle, as the
    /// renderer does) is the hand built with everything new, bit for bit: every cover, both sides, low and full detail, postures one after another
    /// on several threads, each built after others have given their arrays back.
    /// </summary>
    public class HandScratchTests
    {
        private sealed class Made { public string Role; public float[] Positions, Normals, Uvs; public int[] Indices; }

        private static List<Made> Copy(HandForm.Parts parts)
        {
            var o = new List<Made>();
            foreach (HandForm.Part p in parts.List)
                o.Add(new Made { Role = p.Role, Positions = (float[])p.Positions.Clone(), Normals = (float[])p.Normals.Clone(), Uvs = (float[])p.Uvs.Clone(), Indices = (int[])p.Indices.Clone() });
            return o;
        }

        private static readonly string[] Holds = { "fist", "grip", "slant", "hook", "rest", "limp", "open" };

        [Test]
        public void AHandFromTheScratchIsTheHandMadeNew()
        {
            var jobs = new List<(HandForm.Pose pose, char side, bool low, string cover, double turn)>();
            int n = 0;
            foreach (string cover in HandForm.HandWear.Keys)
                foreach (string hold in Holds)
                {
                    HandForm.Pose pose = HandForm.HandPose(new HandForm.Hold(hold, 0.018, 0.1));
                    jobs.Add((pose, n % 2 == 0 ? 'l' : 'r', n % 3 == 0, cover, n * 0.37));
                    n++;
                }
            var want = new List<Made>[jobs.Count];
            HandForm.ScratchOn = false;
            try { for (int j = 0; j < jobs.Count; j++) want[j] = Copy(HandForm.HandParts(jobs[j].pose, jobs[j].side, null, jobs[j].low, 1.05, jobs[j].cover, jobs[j].turn)); }
            finally { HandForm.ScratchOn = true; }
            var got = new List<Made>[jobs.Count];
            // (twice over, on four threads, each hand's arrays given back before the next: the second round is built wholly from kept and pooled ones)
            for (int round = 0; round < 2; round++)
                Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, j =>
                {
                    HandForm.Parts parts = HandForm.HandParts(jobs[j].pose, jobs[j].side, null, jobs[j].low, 1.05, jobs[j].cover, jobs[j].turn);
                    got[j] = Copy(parts);
                    HandForm.Recycle(parts);
                });
            for (int j = 0; j < jobs.Count; j++)
            {
                string what = jobs[j].cover + " " + jobs[j].side + (jobs[j].low ? " low" : "") + " #" + j;
                Assert.AreEqual(want[j].Count, got[j].Count, what + " parts");
                for (int p = 0; p < want[j].Count; p++)
                {
                    Assert.AreEqual(want[j][p].Role, got[j][p].Role, what);
                    CollectionAssert.AreEqual(want[j][p].Positions, got[j][p].Positions, what + " positions");
                    CollectionAssert.AreEqual(want[j][p].Normals, got[j][p].Normals, what + " normals");
                    CollectionAssert.AreEqual(want[j][p].Uvs, got[j][p].Uvs, what + " uvs");
                    CollectionAssert.AreEqual(want[j][p].Indices, got[j][p].Indices, what + " indices");
                }
            }
        }
    }
}
