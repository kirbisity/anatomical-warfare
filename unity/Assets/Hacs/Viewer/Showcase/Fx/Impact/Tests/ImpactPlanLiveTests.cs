using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx.Tests
{
    /// <summary>
    /// Slice LS3: the impact plan of a live fight, grown a few frames at a time as the sidecar's frames come, is the plan of the whole record built at once
    /// (the same bursts, pulses and ground events in the same order), so a live clash throws what the replay's does.
    /// </summary>
    public sealed class ImpactPlanLiveTests
    {
        /// <summary>A record as it stood after its first <c>Count</c> frames: what a live source shows while it grows.</summary>
        private sealed class Growing : IFrameSource
        {
            private readonly IFrameSource _all;
            public int Count;
            private readonly List<FightEvent> _events = new List<FightEvent>();
            public Growing(IFrameSource all) { _all = all; }
            public void Grow(int count)
            {
                Count = Mathf.Min(count, _all.FrameCount);
                _events.Clear();
                foreach (FightEvent e in _all.Events) if (e.Frame < Count) _events.Add(e);
            }
            public string Title => _all.Title;
            public string Key => _all.Key;
            public int FrameCount => Count;
            public bool Live => true;
            public int FighterCount => _all.FighterCount;
            public float FrameSeconds => _all.FrameSeconds;
            public ArenaInfo Arena => _all.Arena;
            public FighterInfo Fighter(int index) => _all.Fighter(index);
            public IReadOnlyList<WeaponInfo> Weapons => _all.Weapons;
            public IReadOnlyList<FightEvent> Events => _events;
            public FrameBuffer CreateBuffer() => _all.CreateBuffer();
            public void ReadFrame(int frame, FrameBuffer into) => _all.ReadFrame(frame, into);
        }

        [TestCase("duel-sengoku")]
        [TestCase("duel-colosseum")]
        public void A_plan_grown_frame_by_frame_is_the_plan_built_whole(string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Replays/" + name + ".bytes");
            Assert.NotNull(asset, name);
            IFrameSource all = RecordedJsFrames.FromBytes(asset.bytes);
            var options = new ImpactPlan.Options { Loose = 0.45f };
            ImpactPlan whole = ImpactPlan.Build(all, options);
            var growing = new Growing(all);
            ImpactPlan live = ImpactPlan.Begin(growing, options);
            for (int n = 1; n < all.FrameCount + 7; n += 7)
            {
                growing.Grow(n);
                live.Extend(growing, options);
            }
            growing.Grow(all.FrameCount);
            live.Extend(growing, options);
            Assert.Greater(whole.Bursts.Count, 0, "the record has clashes");
            Assert.AreEqual(whole.Bursts.Count, live.Bursts.Count, "bursts");
            for (int i = 0; i < whole.Bursts.Count; i++)
            {
                Assert.AreEqual(whole.Bursts[i].Event, live.Bursts[i].Event, "burst " + i);
                Assert.AreEqual(whole.Bursts[i].Count, live.Bursts[i].Count, "burst count " + i);
                Assert.AreEqual(whole.Bursts[i].Seconds, live.Bursts[i].Seconds, 0f);
            }
            Assert.AreEqual(whole.Pulses.Count, live.Pulses.Count, "pulses");
            for (int i = 0; i < whole.Pulses.Count; i++) { Assert.AreEqual(whole.Pulses[i].Event, live.Pulses[i].Event); Assert.AreEqual(whole.Pulses[i].Strength, live.Pulses[i].Strength, 0f); }
            Assert.AreEqual(whole.Grounds.Count, live.Grounds.Count, "ground events");
            for (int i = 0; i < whole.Grounds.Count; i++)
            {
                Assert.AreEqual(whole.Grounds[i].Seconds, live.Grounds[i].Seconds, 0f, "ground " + i);
                Assert.AreEqual(whole.Grounds[i].Count, live.Grounds[i].Count, "ground count " + i);
                Assert.AreEqual(whole.Grounds[i].At.x, live.Grounds[i].At.x, 0f);
            }
        }

        [TestCase("duel-colosseum")]
        [TestCase("sarhu60")]
        public void A_replays_plan_grown_a_few_frames_a_tick_is_the_plan_built_whole(string name)
        {
            // (lane 5 round 4: a replay's plan takes in ImpactFx.GrowFrames of its record a frame instead of all of it when it opens)
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Replays/" + name + ".bytes");
            Assert.NotNull(asset, name);
            IFrameSource all = RecordedJsFrames.FromBytes(asset.bytes);
            var options = new ImpactPlan.Options { Loose = 0.45f };
            ImpactPlan whole = ImpactPlan.Build(all, options);
            ImpactPlan grown = ImpactPlan.Begin(all, options);
            int ticks = 0;
            while (grown.GroundFrames < all.FrameCount) { grown.Extend(all, options, grown.GroundFrames + ImpactFx.GrowFrames); ticks++; }
            Assert.Greater(ticks, 1);
            Assert.AreEqual(whole.Bursts.Count, grown.Bursts.Count, "bursts");
            Assert.AreEqual(whole.Pulses.Count, grown.Pulses.Count, "pulses");
            Assert.AreEqual(whole.Grounds.Count, grown.Grounds.Count, "ground events");
            for (int i = 0; i < whole.Grounds.Count; i++)
            {
                Assert.AreEqual(whole.Grounds[i].Seconds, grown.Grounds[i].Seconds, 0f, "ground " + i);
                Assert.AreEqual(whole.Grounds[i].Count, grown.Grounds[i].Count, "ground count " + i);
                Assert.AreEqual(whole.Grounds[i].At.x, grown.Grounds[i].At.x, 0f);
            }
        }

        [Test]
        public void A_live_pulse_ages_in_real_seconds_whatever_the_pace()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Hacs/Viewer/Replays/duel-sengoku.bytes");
            IFrameSource all = RecordedJsFrames.FromBytes(asset.bytes);
            ImpactPlan plan = ImpactPlan.Build(all, new ImpactPlan.Options());
            Assert.Greater(plan.Pulses.Count, 0);
            float at = plan.Pulses[0].Seconds;
            // the picture reaches the pulse at real second 10: the jolt rings, then is gone by 10.3 s however slowly the fight went on after it
            plan.FeelLive(at + 0.001f, 10.0, out Vector3 first, out float narrow0);
            plan.FeelLive(at + 0.002f, 10.02, out Vector3 during, out float narrow1);
            plan.FeelLive(at + 0.01f, 10.5, out Vector3 after, out float narrow2);
            Assert.Greater(narrow1, 0f, "narrowed 20 ms after");
            Assert.AreEqual(0f, narrow2, 1e-6f);
            Assert.AreEqual(0f, after.magnitude, 1e-6f);
        }
    }
}
