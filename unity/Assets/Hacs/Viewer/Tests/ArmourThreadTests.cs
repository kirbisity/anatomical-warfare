using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice T1, the armour's parallel build is thread safe. BodyRenderer.Build makes each lead's armour on worker tasks while the main thread lofts the bodies; a
    /// capture of the staff pilot once crashed in HeadJaw.Of (a plain Dictionary cache written from two threads). Every lead of the four pilots (duel, 2v2, mounted, staff) is
    /// built here all at once on the thread pool, with the main thread lofting each base body meanwhile, from empty caches each round, and every array compared bit for bit
    /// with the serial build.
    /// </summary>
    public class ArmourThreadTests
    {
        /// <summary>Rounds of every lead at once (HACS_THREAD_ROUNDS for more: 20 pass, in some six minutes).</summary>
        private static readonly int Rounds = int.TryParse(Environment.GetEnvironmentVariable("HACS_THREAD_ROUNDS"), out int r) && r > 0 ? r : 5;
        private static readonly string[] Pilots = { "duel", "2v2", "mounted", "staff" };

        private sealed class Lead
        {
            public string Pilot;
            public int Index;
            public BodyRecord Body;
            public ArmourDress Dress;
            public BaseRig Rig;
        }

        private static List<Lead> Leads()
        {
            BaseRig[] rigs = BaseRig.Shared();
            Assert.NotNull(rigs, "the baked base body");
            var leads = new List<Lead>();
            foreach (string key in Pilots)
            {
                RecordedJsFrames source = RecordedJsFrames.FromFile(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Replays", key + ".bytes"));
                int n = source.FighterCount;
                bool crowded = CrowdLod.Crowded(n);
                int red = CrowdLod.LeadOf(source, 0), blue = CrowdLod.LeadOf(source, 1);
                for (int i = 0; i < n; i++)
                {
                    FighterInfo info = source.Fighter(i);
                    if (info.Body?.Base == null || info.Dress == null || (crowded && i != red && i != blue)) continue;
                    ArmourDress dress;
                    try { dress = ArmourPipeline.DressOf(info.Dress); }
                    catch (NotSupportedException) { continue; }
                    if (dress == null) continue;
                    leads.Add(new Lead { Pilot = key, Index = i, Body = info.Body, Dress = dress, Rig = rigs[info.Body.Has(BodyRecord.Female) ? 1 : 0] });
                }
            }
            return leads;
        }

        private static FitFinal Built(Lead l)
        {
            try { return ArmourPipeline.Build(l.Body, l.Dress, l.Rig); }
            catch (NotSupportedException) { return null; }
        }

        private static void Same<T>(T[] a, T[] b, string what) where T : IEquatable<T>
        {
            if (a == null || b == null) { Assert.AreEqual(a == null, b == null, what + " null"); return; }
            Assert.AreEqual(a.Length, b.Length, what + " length");
            for (int i = 0; i < a.Length; i++)
            {
                bool same = a[i] is float fa ? BitConverter.SingleToInt32Bits(fa) == BitConverter.SingleToInt32Bits((float)(object)b[i]) : a[i].Equals(b[i]);
                if (!same) Assert.Fail(what + "[" + i + "] " + a[i] + " against " + b[i]);
            }
        }

        private static void SameFinal(FitFinal a, FitFinal b, string k)
        {
            if (a == null || b == null) { Assert.AreEqual(a == null, b == null, k + " built"); return; }
            Assert.AreEqual(a.Vertices, b.Vertices, k + " vertices");
            Assert.AreEqual(a.HiddenTriangles, b.HiddenTriangles, k + " hidden triangles");
            Same(a.Indices, b.Indices, k + " indices");
            Same(a.Regions, b.Regions, k + " regions");
            Same(a.Rigid, b.Rigid, k + " rigid");
            Same(a.SkinIndex, b.SkinIndex, k + " skin indices");
            Same(a.Positions, b.Positions, k + " positions");
            Same(a.Normals, b.Normals, k + " normals");
            Same(a.Uvs, b.Uvs, k + " uvs");
            Same(a.SkinWeight, b.SkinWeight, k + " skin weights");
            Same(a.Sway, b.Sway, k + " sway");
            Same(a.Air, b.Air, k + " air");
            Same(a.FallOff, b.FallOff, k + " fall off");
            Same(a.FallWay, b.FallWay, k + " fall way");
        }

        [Test, Timeout(1800000)]
        public void EveryPilotLeadBuiltAtOnceIsWhatItIsBuiltAlone()
        {
            List<Lead> leads = Leads();
            Assert.GreaterOrEqual(leads.Count, 8, "the leads of the four pilots");
            // (what the renderer makes before its tasks start)
            _ = LoftData.Shared;
            _ = ArmourPipeline.Spec;
            _ = FaceData.Shared();
            HeadJaw.Forget();
            var alone = new FitFinal[leads.Count];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < leads.Count; i++) alone[i] = Built(leads[i]);
            Debug.Log("ArmourThreads: " + leads.Count + " leads, serial " + clock.ElapsedMilliseconds + " ms");
            for (int round = 0; round < Rounds; round++)
            {
                // (the head jaw lines are made by the first build that asks, so each round starts without them: that is the race)
                HeadJaw.Forget();
                var tasks = new Task<FitFinal>[leads.Count];
                for (int i = 0; i < leads.Count; i++)
                {
                    Lead l = leads[i];
                    tasks[i] = Task.Run(() => Built(l));
                }
                // (the main thread lofts each lead's base body meanwhile, as BodyRenderer.Build does)
                foreach (Lead l in leads) BaseBody.Build(l.Body, l.Rig);
                for (int i = 0; i < leads.Count; i++) SameFinal(alone[i], tasks[i].Result, "round " + round + " " + leads[i].Pilot + "/" + leads[i].Index);
            }
        }
    }
}
