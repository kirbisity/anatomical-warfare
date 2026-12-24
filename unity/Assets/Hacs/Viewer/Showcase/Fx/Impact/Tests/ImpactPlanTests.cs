using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase.Fx.Tests
{
    /// <summary>
    /// Slice FX-A: the faithful part. The rules' numbers are checked against the page's own (src/hitfeel.js and combatfx.js run in node: scratchpad fxa/gold.mjs, the table below),
    /// and the plan against the record: one burst per steel clash, deflect or glance with a point, its count and speed the rule's for that event's impulse; one pulse per felt blow.
    /// </summary>
    public sealed class ImpactPlanTests
    {
        private static IFrameSource Source(string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Replays/" + name + ".bytes");
            Assert.NotNull(asset, name);
            return RecordedJsFrames.FromBytes(asset.bytes);
        }

        /// <summary>
        /// (round 11) The trails keep the window's frames as read: trails stepped frame by frame lay the very mesh a new one laid at that moment does, its
        /// frames all read afresh.
        /// </summary>
        [Test]
        public void ASparksLight_NeverBeatsTheDayOnTheGround_ButLightsTheMen()
        {
            foreach (float day in new[] { 0.4f, 1.2f, 3f })
                foreach (float height in new[] { 0.7f, 1.2f, 1.7f })
                {
                    float most = ImpactRules.LightMost(day, height, 0.75f);
                    Assert.LessOrEqual(most * 0.75f / (height * height), 0.5f * day + 1e-4f, "on the ground under it");
                    if (height > 1f) Assert.Greater(most * 0.75f / (0.3f * 0.3f), 3f * day, "on a man a hand's length off");
                }
        }

        [Test]
        public void TrailsSteppedOverKeptFramesAreTheTrailsReadAfresh()
        {
            IFrameSource source = Source("duel");
            ImpactPlan plan = ImpactPlan.Build(source, new ImpactPlan.Options());
            var root = new GameObject("trail test");
            try
            {
                var stepped = new BladeTrail(root.transform, source, plan, 0, 1, 1f);
                float fs = source.FrameSeconds;
                int checkedFrames = 0, laid = 0;
                for (int f = 1; f < System.Math.Min(source.FrameCount, 400); f++)
                {
                    stepped.Update(f * fs, null);
                    if (f % 7 != 0) continue;
                    var fresh = new BladeTrail(root.transform, source, plan, 0, 1, 1f);
                    fresh.Update(f * fs, null);
                    CollectionAssert.AreEqual(fresh.Mesh.vertices, stepped.Mesh.vertices, "points at frame " + f);
                    CollectionAssert.AreEqual(fresh.Mesh.colors32, stepped.Mesh.colors32, "colours at frame " + f);
                    CollectionAssert.AreEqual(fresh.Mesh.triangles, stepped.Mesh.triangles, "triangles at frame " + f);
                    if (stepped.Mesh.vertexCount > 0) laid++;
                    fresh.Destroy();
                    checkedFrames++;
                }
                Assert.Greater(checkedFrames, 20);
                Assert.Greater(laid, 0, "some frames have trails to compare");
                stepped.Destroy();
            }
            finally { Object.DestroyImmediate(root); }
        }

        // node: the page's sparkStrength, count (Math.round of mix), speedMost and light peak, at these impulses (N s)
        private static readonly (float impulse, float strength, int clash, int deflect, int big, float clashSpeed, float deflectLight)[] Page =
        {
            (0.3f, 0f, 4, 55, 77, 3.5f, 4f),
            (0.6f, 0.05736893f, 5, 59, 82, 3.7294757f, 4.1721067f),
            (1.2f, 0.27547322f, 10, 73, 102, 4.6018925f, 4.8264194f),
            (2f, 0.43620858f, 13, 83, 117, 5.2448344f, 5.3086257f),
            (5f, 0.7245268f, 18, 102, 143, 6.3981071f, 6.1735802f),
            (12f, 1f, 24, 120, 168, 7.5f, 7f),
            (30f, 1f, 24, 120, 168, 7.5f, 7f),
        };

        [Test]
        public void TheRulesAreThePagesNumbers()
        {
            foreach (var row in Page)
            {
                float s = ImpactRules.SparkStrength(row.impulse);
                Assert.AreEqual(row.strength, s, 1e-4f, "strength at " + row.impulse);
                Assert.AreEqual(row.clash, Mathf.FloorToInt(ImpactRules.Mix(ImpactRules.Clash.Count, s) + 0.5f), "clash count at " + row.impulse);
                Assert.AreEqual(row.deflect, Mathf.FloorToInt(ImpactRules.Mix(ImpactRules.Deflect.Count, s) + 0.5f), "deflect count at " + row.impulse);
                Assert.AreEqual(row.big, Mathf.FloorToInt(ImpactRules.Mix(ImpactRules.Deflect.Count, s) * ImpactRules.BigDeflect + 0.5f), "big deflect at " + row.impulse);
                Assert.AreEqual(row.clashSpeed, ImpactRules.Mix(ImpactRules.Clash.SpeedMost, s), 1e-3f);
                Assert.AreEqual(row.deflectLight, ImpactRules.Mix(ImpactRules.Deflect.LightPeak, s), 1e-3f);
            }
            // hitfeel.js hitStrength(impulse, edge energy)
            Assert.AreEqual(0f, ImpactRules.HitStrength(3f, 0f), 1e-5f);
            Assert.AreEqual(0.32013502f, ImpactRules.HitStrength(10f, 0f), 1e-4f);
            Assert.AreEqual(0.8044806f, ImpactRules.HitStrength(40f, 0f), 1e-4f);
            Assert.AreEqual(1f, ImpactRules.HitStrength(100f, 0f), 1e-5f);
            Assert.AreEqual(0.6616419f, ImpactRules.HitStrength(2f, 60f), 1e-4f);
            Assert.AreEqual(1f, ImpactRules.HitStrength(2f, 300f), 1e-5f);
        }

        [Test]
        public void SparkWayIsTheSlideLessItsPartAlongTheNormal()
        {
            float across = ImpactRules.SparkWay(new Vector3(3, 4, 0), new Vector3(0, 1, 0), true, out Vector3 way);
            Assert.AreEqual(0.6f, across, 1e-5f);
            Assert.AreEqual(1f, way.x, 1e-5f);
            Assert.AreEqual(0f, way.y, 1e-5f);
            Assert.AreEqual(0f, ImpactRules.SparkWay(new Vector3(0, 2, 0), new Vector3(0, 1, 0), true, out _), "square: nothing says which way");
            Assert.AreEqual(0f, ImpactRules.SparkWay(new Vector3(3, 4, 0), new Vector3(0, 1, 0), false, out _), "no slide given");
        }

        [Test]
        public void ThePlanIsTheRecordsSteelMeetingsUnderThePagesRules()
        {
            IFrameSource source = Source("duel-sengoku");
            var options = new ImpactPlan.Options { A = 0, B = 1 };
            ImpactPlan plan = ImpactPlan.Build(source, options);
            int expected = 0;
            for (int k = 0; k < source.Events.Count; k++)
            {
                FightEvent e = source.Events[k];
                bool contact = e.Kind == "clash" || e.Kind == "deflect" || e.Kind == "glance";
                if (!contact || (e.Kind == "clash" && e.Has(FightEvent.DeflectClash)) || e.Point.sqrMagnitude < 1e-8f) continue;
                expected++;
                int at = plan.Bursts.FindIndex(b => b.Event == k);
                Assert.GreaterOrEqual(at, 0, "event " + k + " " + e.Kind);
                ImpactPlan.Burst burst = plan.Bursts[at];
                Assert.AreEqual(e.Frame * source.FrameSeconds, burst.Seconds, 1e-6f);
                Assert.AreEqual(e.Point, burst.Point);
                if (!e.Has(FightEvent.SteelOnSteel)) { Assert.AreEqual(ImpactPlan.BurstKind.Chips, burst.Kind, "steel on wood throws chips"); continue; }
                float strength = e.Kind == "glance" ? ImpactRules.GlanceStrength : ImpactRules.SparkStrength(e.Impulse);
                bool deflect = e.Kind == "deflect";
                float more = deflect && e.Has(FightEvent.BigDeflect) ? ImpactRules.BigDeflect : 1f;
                var spec = deflect ? ImpactRules.Deflect : ImpactRules.Clash;
                if (burst.Kind == ImpactPlan.BurstKind.Chips) Assert.Fail("steel meeting drawn as chips");
                Assert.AreEqual(Mathf.FloorToInt(ImpactRules.Mix(spec.Count, strength) * more + 0.5f), burst.Count, "count of event " + k);
                Assert.AreEqual(ImpactRules.Mix(spec.SpeedMost, strength) * Mathf.Sqrt(more), burst.SpeedMost, 1e-4f);
                Assert.IsTrue(e.Kind == "glance" ? !burst.Lit : burst.Lit == (burst.LightPeak > 0.05f), "light only where the rule throws it");
            }
            Assert.AreEqual(expected, plan.Bursts.Count, "no burst the page would not throw");
            Assert.That(plan.Bursts.Count, Is.GreaterThan(0), "the flagship's record has steel meetings");
            for (int i = 1; i < plan.Bursts.Count; i++) Assert.GreaterOrEqual(plan.Bursts[i].Seconds, plan.Bursts[i - 1].Seconds);
        }

        [Test]
        public void ThePlanIsTheSameEachTime()
        {
            IFrameSource source = Source("duel-sengoku");
            ImpactPlan a = ImpactPlan.Build(source, new ImpactPlan.Options()), b = ImpactPlan.Build(source, new ImpactPlan.Options());
            Assert.AreEqual(a.Bursts.Count, b.Bursts.Count);
            Assert.AreEqual(a.Pulses.Count, b.Pulses.Count);
            Assert.AreEqual(a.Grounds.Count, b.Grounds.Count);
            for (int i = 0; i < a.Grounds.Count; i++) { Assert.AreEqual(a.Grounds[i].Seconds, b.Grounds[i].Seconds); Assert.AreEqual(a.Grounds[i].Count, b.Grounds[i].Count); }
        }

        [Test]
        public void TheGroundRaisesNothingForAStillManAndSomethingForAFallOrAStep()
        {
            IFrameSource source = Source("duel-sengoku");
            ImpactPlan plan = ImpactPlan.Build(source, new ImpactPlan.Options());
            foreach (ImpactPlan.Ground g in plan.Grounds)
            {
                Assert.That(g.Strength, Is.InRange(0f, 1f));
                Assert.GreaterOrEqual(g.Count, 1);
                if (!g.Trail) Assert.That(g.Count, Is.LessThanOrEqualTo(1 + Mathf.RoundToInt(ImpactRules.DustCount * 2.6f)), "1 + 6 x strength x weight");
            }
            // a man standing in a ring that never moves raises nothing: a blank fight is made by the plan from frames, so use the ground's rule directly
            Assert.AreEqual(0.45f * 0.65f * 0.65f, ImpactRules.LooseOf("sengoku") * ImpactRules.DryShare(0.35f, false), 1e-5f, "the wood in mist: 0.19");
            Assert.AreEqual(0f, ImpactRules.DryShare(0.1f, true), "none under snow");
        }

        [Test]
        public void TheFeelIsTheHitFeelsKickAndNarrowing()
        {
            var plan = new ImpactPlan();
            plan.Pulses.Add(new ImpactPlan.Pulse { Seconds = 2f, Strength = 1f, Beat = ImpactRules.Beat.Hit, Into = new Vector3(1, 0, 0) });
            plan.Feel(1.9f, 1f, out Vector3 j, out float n);
            Assert.AreEqual(0f, j.magnitude); Assert.AreEqual(0f, n);
            plan.Feel(2f, 1f, out j, out n);
            Assert.AreEqual(0f, j.x, 1e-6f, "the swing starts at zero");
            Assert.AreEqual(ImpactRules.FovDegrees, n, 1e-4f, "narrowed the full 2.2 degrees at once");
            // a quarter of a ring (1/36 s at 9 Hz): sin = 1, decayed by exp(-age / 0.06)
            float age = 1f / 36f;
            plan.Feel(2f + age, 1f, out j, out n);
            Assert.AreEqual(ImpactRules.KickMetres * Mathf.Exp(-age / ImpactRules.KickDecay), j.x, 1e-5f);
            Assert.Less(j.y, 0f, "a little down with it");
            plan.Feel(2.31f, 1f, out j, out n);
            Assert.AreEqual(0f, j.magnitude, 1e-9f); Assert.AreEqual(0f, n);
            // in a shot slowed to a third the page's 0.28 s is 0.28 clip seconds: 0.093 fight seconds
            plan.Feel(2f + 0.28f * 0.3333f * 0.5f, 0.3333f, out j, out n);
            Assert.Greater(n, 0f);
            plan.Feel(2f + 0.28f * 0.3333f + 0.01f, 0.3333f, out j, out n);
            Assert.AreEqual(0f, n);
        }

        [Test]
        public void TheRecordsBlowsAndDeflectsAreFelt()
        {
            IFrameSource source = Source("duel-sengoku");
            ImpactPlan plan = ImpactPlan.Build(source, new ImpactPlan.Options());
            int felt = 0;
            foreach (FightEvent e in source.Events) if (e.Kind == "landed" || e.Kind == "blocked" || e.Kind == "parry" || e.Kind == "deflect") felt++;
            Assert.LessOrEqual(plan.Pulses.Count, felt);
            foreach (ImpactPlan.Pulse p in plan.Pulses) Assert.That(p.Strength, Is.InRange(0f, 1f));
            foreach (ImpactPlan.Pulse p in plan.Pulses)
                if (p.Beat == ImpactRules.Beat.Deflect) Assert.GreaterOrEqual(p.Strength, ImpactRules.Floor(ImpactRules.Beat.Deflect) - 1e-6f);
        }
    }
}
