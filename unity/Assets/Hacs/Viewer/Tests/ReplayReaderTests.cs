using System;
using System.IO;
using Hacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The reader against the recorder (unity/Tools~/replay.mjs): each small pilot fight's replay is read and compared with the golden the recorder wrote
    /// beside it (the exact integers the JS had at three frames, the events, the counts), so the encode (16-bit deltas, keyframes, gzip) and the decode meet.
    /// </summary>
    public class ReplayReaderTests
    {
        [Serializable] private class Golden
        {
            public string key;
            public int frames, fighters, stride;
            public float quantum;
            public string[] weapons;
            public EventRow[] events;
            public Sample[] samples;
        }

        [Serializable] private class EventRow { public int frame, a, b; public string kind, text; public int[] point; }
        [Serializable] private class Sample { public int frame; public Row[] fighters; }
        [Serializable] private class Row { public int flags, main, off; public int[] channels; }

        private static readonly string[] Small = { "duel", "staff", "2v2", "mounted" };
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static RecordedJsFrames Load(string key) => RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", key + ".bytes"));
        private static Golden LoadGolden(string key) => JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", key + ".json")));

        [TestCaseSource(nameof(Small))]
        public void CountsMatchTheRecorder(string key)
        {
            var replay = Load(key);
            var golden = LoadGolden(key);
            Assert.AreEqual(golden.frames, replay.FrameCount, key + " frames");
            Assert.AreEqual(golden.fighters, replay.FighterCount, key + " fighters");
            Assert.AreEqual(golden.stride, replay.Stride);
            Assert.AreEqual(key, replay.Key);
            Assert.AreEqual(golden.events.Length, replay.Events.Count, key + " events");
            Assert.AreEqual(golden.weapons.Length, replay.Weapons.Count);
            for (int i = 0; i < golden.weapons.Length; i++) Assert.AreEqual(golden.weapons[i], replay.Weapons[i].Kind);
            Assert.AreEqual(1f / 60f, replay.FrameSeconds, 1e-6f, "recorded at the source's 60 Hz, a step a frame");
        }

        [TestCaseSource(nameof(Small))]
        public void EventsAreWhereTheRecorderPutThem(string key)
        {
            var replay = Load(key);
            var golden = LoadGolden(key);
            int last = -1;
            for (int i = 0; i < golden.events.Length; i++)
            {
                EventRow want = golden.events[i];
                FightEvent got = replay.Events[i];
                Assert.AreEqual(want.frame, got.Frame, key + " event " + i);
                Assert.AreEqual(want.kind, got.Kind);
                Assert.AreEqual(want.a, got.A);
                Assert.AreEqual(want.b, got.B);
                Assert.AreEqual(want.text, got.Text);
                // the point: JS metres to Unity's (z mirrored)
                Assert.AreEqual(want.point[0] * golden.quantum, got.Point.x, 1e-5f);
                Assert.AreEqual(-want.point[2] * golden.quantum, got.Point.z, 1e-5f);
                Assert.That(got.Frame, Is.InRange(1, replay.FrameCount - 1), "an event happens in a frame that exists (after frame 0)");
                Assert.GreaterOrEqual(got.Frame, last, "in frame order");
                last = got.Frame;
            }
        }

        [TestCaseSource(nameof(Small))]
        public void SampledFramesAreExactlyWhatTheJsHad(string key)
        {
            var replay = Load(key);
            var golden = LoadGolden(key);
            Assert.AreEqual(3, golden.samples.Length);
            foreach (Sample sample in golden.samples)
            {
                int[] all = replay.AbsoluteChannels(sample.frame);
                for (int f = 0; f < golden.fighters; f++)
                {
                    Row want = sample.fighters[f];
                    int start = replay.ChannelStart(f);
                    Assert.AreEqual(want.flags, replay.FlagsAt(sample.frame, f), key + " frame " + sample.frame + " fighter " + f + " flags");
                    for (int c = 0; c < want.channels.Length; c++)
                        Assert.AreEqual(want.channels[c], all[start + c], key + " frame " + sample.frame + " fighter " + f + " channel " + c);
                }
            }
        }

        [Test]
        public void FramesReadInAnyOrderAreTheSame()
        {
            var replay = Load("2v2");
            FrameBuffer forward = replay.CreateBuffer(), other = replay.CreateBuffer();
            var seen = new float[3][];
            int[] frames = { 700, 5, 700, 1499, 33, 34, 35, 700 };
            int n = 0;
            foreach (int frame in frames)
            {
                replay.ReadFrame(frame, forward);
                if (frame == 700) { seen[n++ % 3] = (float[])forward.Particles.Clone(); }
            }
            // a fresh buffer reading frame 700 straight (from its keyframe) gives the same numbers as the one that wandered
            replay.ReadFrame(700, other);
            for (int i = 0; i < other.Particles.Length; i++) { Assert.AreEqual(other.Particles[i], seen[0][i]); Assert.AreEqual(other.Particles[i], seen[1][i]); }
            Assert.AreEqual(700, other.Frame);
        }

        [Test]
        public void ParticlesAreInUnityAxesAndStandOnTheGround()
        {
            var replay = Load("duel");
            var golden = LoadGolden("duel");
            var buffer = replay.CreateBuffer();
            replay.ReadFrame(0, buffer);
            // red starts at x -1.5 facing +x; the JS z is mirrored
            Row red = golden.samples[0].fighters[0];
            Assert.AreEqual(red.channels[P.Pelvis * 3] * golden.quantum, buffer.Particle(0, P.Pelvis).x, 1e-5f);
            Assert.AreEqual(-red.channels[P.LHand * 3 + 2] * golden.quantum, buffer.Particle(0, P.LHand).z, 1e-5f);
            Assert.Less(buffer.Particle(0, P.Pelvis).x, 0f);
            Assert.Greater(buffer.Particle(1, P.Pelvis).x, 0f, "blue stands across from red");
            Assert.Greater(buffer.Particle(0, P.Head).y, buffer.Particle(0, P.Pelvis).y, "a man standing: the head over the pelvis");
            Assert.Greater(buffer.Particle(0, P.Head).y, 1.4f);
            Assert.AreEqual(FrameFlags.Up, FrameFlags.State(buffer.Flags[0]));
            Assert.IsTrue(FrameFlags.HasMain(buffer.Flags[0]), "he holds his sword");
        }

        [Test]
        public void TheMountedPairHaveHorsesAndRideThem()
        {
            var replay = Load("mounted");
            var buffer = replay.CreateBuffer();
            replay.ReadFrame(0, buffer);
            for (int i = 0; i < 2; i++)
            {
                HorseInfo horse = replay.Fighter(i).Horse;
                Assert.NotNull(horse, "fighter " + i + " has a horse");
                Assert.AreEqual(4, horse.Capsules);
                Assert.AreEqual(4, horse.Legs);
                Assert.IsTrue(FrameFlags.Mounted(buffer.Flags[i]));
                Assert.AreEqual(horse.FloatCount, buffer.HorseOffset[i + 1] - buffer.HorseOffset[i]);
                // the rider's pelvis is above the horse's back (its barrel capsule's middle)
                int at = buffer.HorseOffset[i] + 6;
                float back = (buffer.Horse[at + 1] + buffer.Horse[at + 4]) / 2f;
                Assert.Greater(buffer.Particle(i, P.Pelvis).y, back);
            }
        }

        [Test]
        public void ArenaOfTheDuelIsTheRing_AndOfTheBattleAPlain()
        {
            var duel = Load("duel");
            Assert.IsTrue(duel.Arena.Ring);
            Assert.AreEqual(2.85f, duel.Arena.HalfX, 1e-4f);
            Assert.AreEqual(2 + 4 * 2 + 12, duel.Arena.Features.Length, "two slabs, four posts and four pads, twelve ropes");
            var battle = Load("sarhu60");
            Assert.IsFalse(battle.Arena.Ring);
            Assert.Greater(battle.Arena.HalfX, 30f);
            Assert.AreEqual(10, battle.Arena.Features.Length, "ten far hills");
            Assert.AreEqual(60, battle.FighterCount);
            Assert.AreEqual(30, Count(battle, 0));
            Assert.AreEqual(30, Count(battle, 1));
        }

        private static int Count(RecordedJsFrames replay, int corner)
        {
            int n = 0;
            for (int i = 0; i < replay.FighterCount; i++) if (replay.Fighter(i).Corner == corner) n++;
            return n;
        }

        [Test]
        public void ReadingIsDeterministicAndAllocationFree()
        {
            var replay = Load("staff");
            FrameBuffer buffer = replay.CreateBuffer();
            replay.ReadFrame(100, buffer);
            float[] first = (float[])buffer.Particles.Clone();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int frame = 100; frame < 200; frame++) replay.ReadFrame(frame, buffer);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, allocated, "a hundred frames read into the caller's buffer allocate nothing");
            replay.ReadFrame(100, buffer);
            CollectionAssert.AreEqual(first, buffer.Particles);
        }

        [Test]
        public void NotAReplayIsRefused()
        {
            Assert.Throws<InvalidDataException>(() => RecordedJsFrames.FromBytes(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }));
            var wrong = new byte[16];
            wrong[0] = (byte)'H'; wrong[1] = (byte)'R'; wrong[2] = (byte)'P'; wrong[3] = (byte)'L'; wrong[4] = 9;
            var ex = Assert.Throws<InvalidDataException>(() => RecordedJsFrames.FromBytes(wrong));
            StringAssert.Contains("version 9", ex.Message);
        }

        [Test]
        public void BlendIsHalfwayBetweenTwoFrames()
        {
            var replay = Load("duel");
            FrameBuffer a = replay.CreateBuffer(), b = replay.CreateBuffer(), mix = replay.CreateBuffer();
            replay.ReadFrame(200, a);
            replay.ReadFrame(201, b);
            mix.Blend(a, b, 0.5f);
            for (int i = 0; i < mix.Particles.Length; i++) Assert.AreEqual((a.Particles[i] + b.Particles[i]) / 2f, mix.Particles[i], 1e-6f);
            mix.Blend(a, b, 0f);
            CollectionAssert.AreEqual(a.Particles, mix.Particles);
        }
    }
}
