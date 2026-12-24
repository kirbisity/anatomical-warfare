using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Hacs.Sim;
using Hacs.Sim.Body;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Every custom battle unit's loft, as the crowd wears it and at a lead's detail, posed at the ends of what a shoulder and a neck allow (Anatomy.cs): no sleeve and no neck stands open
    /// (<see cref="LoftSeams"/>), and what is seen of a man's inside there (<see cref="SeamSight"/>) is a small part of what it was.
    /// </summary>
    public class LoftSeamsTests
    {
        private sealed class Seen
        {
            public string Of;
            public int Open;
            public double Shoulders, Neck, ShouldersWere, NeckWas;
        }

        private bool _kits, _seams;

        [SetUp]
        public void WithoutKits() { _kits = KitShelf.On; _seams = LoftSeams.On; KitShelf.On = false; }

        [TearDown]
        public void AsTheyWere() { KitShelf.On = _kits; LoftSeams.On = _seams; }

        private bool _drapes;

        [SetUp]
        public void Draped() { _drapes = LooseCloth.On; }

        [TearDown]
        public void AsDraped() { LooseCloth.On = _drapes; }

        /// <summary>Loose clothes come through what is worn over them no more than close ones did, whatever his arms and legs do.</summary>
        [Test, Timeout(1800000)]
        public void LooseClothKeepsUnderTheArmour()
        {
            LooseCloth.On = true;
            List<(string Id, BodyRecord Body, ArmourDress Dress)> jobs = Jobs().Where(j => LooseCloth.Of(j.Dress.Look.Get("top")).IsObject || LooseCloth.Of(j.Dress.Look.Get("bottom")).IsObject).GroupBy(j => j.Dress.Outfit).SelectMany(g => g.Take(2)).ToList();
            Assert.That(jobs.Count, Is.GreaterThan(25));
            BaseRig[] rigs = BaseRig.SharedCrowd();
            var through = new double[jobs.Count * 2, 2];
            foreach (bool loose in new[] { false, true })
            {
                LooseCloth.On = loose;
                Parallel.For(0, jobs.Count * 2, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n =>
                {
                    (_, BodyRecord body, ArmourDress dress) = jobs[n / 2];
                    BaseRig rig = rigs[body.Has(BodyRecord.Female) ? 1 : 0];
                    FitFinal f = ArmourPipeline.Build(body, dress, rig, n % 2 == 0 ? new LoftDetail { Sides = 0.5, Rows = 0.5, Sampling = 3 } : null);
                    D3[] bind = BaseBody.BindJointsOf(rig, Rig.BindPoints(body), body.HeightM, body.Base.Apart, body.Base.WristToFist).Bind;
                    double all = 0;
                    foreach (SeamSight.Pose pose in SeamSight.Poses) all += SeamSight.Through(f, f.Cloth, body, bind, SeamSight.Points(bind, pose));
                    for (int step = 0; step < SeamSight.StepCount; step++) all += SeamSight.Through(f, f.Cloth, body, bind, SeamSight.Step(bind, step, out _));
                    through[n, loose ? 1 : 0] = all / (SeamSight.Poses.Length + SeamSight.StepCount);
                });
            }
            var more = new List<string>();
            double was = 0, now = 0;
            for (int n = 0; n < jobs.Count * 2; n++)
            {
                was += through[n, 0] / (jobs.Count * 2);
                now += through[n, 1] / (jobs.Count * 2);
                if (through[n, 1] > through[n, 0] + 15) more.Add(jobs[n / 2].Id + (n % 2 == 0 ? ", crowd " : ", close ") + through[n, 0].ToString("F0") + " -> " + through[n, 1].ToString("F0"));
            }
            Debug.Log("[seams] cloth through armour, mean over " + jobs.Count + " outfits, two levels and the poses: " + was.ToString("F1") + " -> " + now.ToString("F1") + " cm2");
            Assert.That(more, Is.Empty, "more of the clothes through the armour than when they were close (cm2 a pose)");
            Assert.That(now, Is.LessThan(was + 3));
        }

        [Test, Timeout(1800000)]
        public void NoSeamOpensAtTheShoulderOrTheNeckWhateverTheyDo()
        {
            List<(string Id, BodyRecord Body, ArmourDress Dress)> jobs = Jobs();
            Assert.That(jobs.Count, Is.GreaterThan(300));
            BaseRig[] rigs = BaseRig.SharedCrowd();
            var seen = new Seen[jobs.Count * 2];
            foreach (bool closed in new[] { false, true })
            {
                LoftSeams.On = closed;
                Parallel.For(0, seen.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n =>
                {
                    (string id, BodyRecord body, ArmourDress dress) = jobs[n / 2];
                    LoftDetail detail = n % 2 == 0 ? new LoftDetail { Sides = 0.5, Rows = 0.5, Sampling = 3 } : null;
                    BaseRig rig = rigs[body.Has(BodyRecord.Female) ? 1 : 0];
                    FitFinal f = ArmourPipeline.Build(body, dress, rig, detail);
                    Seen s = seen[n] ??= new Seen { Of = id + (detail == null ? ", close" : ", crowd") };
                    FitFinishInputs.LoftJoints(body, rig, out _, out BoneFrame[] frames);
                    if (closed) s.Open = LoftSeams.Open(f, frames);
                    D3[] bind = BaseBody.BindJointsOf(rig, Rig.BindPoints(body), body.HeightM, body.Base.Apart, body.Base.WristToFist).Bind;
                    double shoulders = 0, neck = 0;
                    foreach (SeamSight.Pose pose in SeamSight.Poses)
                    {
                        D3[] points = SeamSight.Points(bind, pose);
                        (double atShoulders, double atNeck) = SeamSight.Inside(f, SeamSight.Posed(f, body, bind, points), points, body.Lengths[BodyRecord.HeadRadius]);
                        shoulders += atShoulders / SeamSight.Poses.Length;
                        neck += atNeck / SeamSight.Poses.Length;
                    }
                    if (closed) { s.Shoulders = shoulders; s.Neck = neck; }
                    else { s.ShouldersWere = shoulders; s.NeckWas = neck; }
                });
            }
            double Middle(Func<Seen, double> of) { double[] all = seen.Select(of).OrderBy(x => x).ToArray(); return all[all.Length / 2]; }
            Debug.Log("[seams] " + jobs.Count + " outfits at two levels; of a man's inside seen, mean over the poses, middle outfit: shoulders " + Middle(s => s.ShouldersWere).ToString("F0") + " -> "
                + Middle(s => s.Shoulders).ToString("F0") + " cm2, neck " + Middle(s => s.NeckWas).ToString("F0") + " -> " + Middle(s => s.Neck).ToString("F0") + " cm2\n"
                + string.Join("\n", seen.OrderByDescending(s => s.Shoulders).Take(20).Select(s => s.Of + ": " + s.ShouldersWere.ToString("F0") + " -> " + s.Shoulders.ToString("F0"))));
            Assert.That(seen.Where(s => s.Open > 0).Select(s => s.Of), Is.Empty, "a sleeve or a neck left open");
            Assert.That(seen.Where(s => s.Shoulders > s.ShouldersWere + 12).Select(s => s.Of), Is.Empty, "more of the inside seen at the shoulders than before");
            Assert.That(seen.Where(s => s.Neck > s.NeckWas + 15).Select(s => s.Of), Is.Empty, "more of the inside seen at the neck than before");
            Assert.That(Middle(s => s.Shoulders), Is.LessThan(25), "the middle outfit's shoulders (cm2)");
        }

        private static List<(string Id, BodyRecord Body, ArmourDress Dress)> Jobs()
        {
            Dictionary<string, BodyInputs> units = ArmourFeatureTests.Units(_ => true);
            var ids = new List<string>(units.Keys);
            var jobs = new List<(string Id, BodyRecord Body, ArmourDress Dress)>();
            for (int from = 0; from < ids.Count; from += 8)
            {
                List<string> some = ids.GetRange(from, Math.Min(8, ids.Count - from));
                RecordedJsFrames record = ArmourFeatureTests.Record(some.Select(id => units[id]).ToList());
                for (int k = 0; k < some.Count; k++)
                {
                    FighterInfo man = record.Fighter(k);
                    // (a machine and an ape wear no loft; a macaque of 60 cm is smaller than what is measured here)
                    if (man.Body?.Base == null || man.Dress == null || MachineLook.Of(man).Kind != MachineKind.None || BodyRenderer.ApeOf(man) != null || man.Body.HeightM < 1.2) continue;
                    try { if (ArmourPipeline.DressOf(man.Dress) is ArmourDress dress) jobs.Add((some[k], CrowdBody(man.Body), dress)); }
                    catch (NotSupportedException) { }
                }
            }
            _ = LoftData.Shared;
            _ = ArmourPipeline.Spec;
            _ = FaceData.Shared();
            return jobs;
        }

        private static BodyRecord CrowdBody(BodyRecord b)
        {
            var body = new BodyRecord
            {
                Flags = b.Flags, Base = b.CrowdBase ?? b.Base, CrowdBase = b.CrowdBase, Face = b.Face, BreastplateFrom = b.BreastplateFrom, BreastplateTo = b.BreastplateTo, HeightM = b.HeightM,
                NeckIndex = b.NeckIndex,
            };
            Array.Copy(b.Lengths, body.Lengths, b.Lengths.Length);
            Array.Copy(b.Segments, body.Segments, b.Segments.Length);
            return body;
        }
    }
}
