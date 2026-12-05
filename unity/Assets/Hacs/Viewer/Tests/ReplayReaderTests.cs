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
                // (frame 0: what the set piece's start says, before the first step)
                Assert.That(got.Frame, Is.InRange(0, replay.FrameCount - 1), "an event happens in a frame that exists");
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
            // (HRPL v3, slice G8: the places of the pilots are named, not recorded as features; they are drawn from render.js's tables, PlaceTests)
            Assert.AreEqual("ring", duel.Arena.Place);
            Assert.AreEqual(0, duel.Arena.Features.Length);
            var battle = Load("sarhu60");
            Assert.IsFalse(battle.Arena.Ring);
            Assert.Greater(battle.Arena.HalfX, 30f);
            Assert.AreEqual("sarhu", battle.Arena.Place);
            Assert.AreEqual(0, battle.Arena.Features.Length);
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
            wrong[0] = (byte)'H'; wrong[1] = (byte)'R'; wrong[2] = (byte)'P'; wrong[3] = (byte)'L'; wrong[4] = RecordedJsFrames.Version + 1; // (one past the newest the reader knows)
            var ex = Assert.Throws<InvalidDataException>(() => RecordedJsFrames.FromBytes(wrong));
            StringAssert.Contains("version " + (RecordedJsFrames.Version + 1), ex.Message);
        }

        [Test]
        public void AVersion1ReplayReadsWithNoBodies_AVersion2OneWithItsBodies()
        {
            RecordedJsFrames old = RecordedJsFrames.FromBytes(Stream(1));
            Assert.AreEqual(1, old.FileVersion);
            Assert.AreEqual(2, old.FighterCount);
            for (int i = 0; i < 2; i++)
            {
                Assert.IsNull(old.Fighter(i).Body, "v1 has no BODY blocks");
                Assert.AreEqual(i, old.Fighter(i).Template, "each man his own template");
            }
            RecordedJsFrames now = RecordedJsFrames.FromBytes(Stream(2));
            Assert.AreEqual(2, now.FileVersion);
            BodyRecord body = now.Fighter(1).Body;
            Assert.NotNull(body);
            Assert.AreEqual(0, now.Fighter(1).Template, "the template the file names");
            Assert.AreEqual(BodyRecord.Gloved | BodyRecord.Ribs, body.Flags);
            Assert.AreEqual(0.1, body.BreastplateFrom);
            Assert.AreEqual(1.75, body.HeightM);
            Assert.AreEqual(0.0123, body.Lengths[BodyRecord.HeadRadius]);
            Assert.AreEqual(35 * 0.001, body.Segments[35]);
            // the frames past the header read the same in either
            FrameBuffer a = old.CreateBuffer(), b = now.CreateBuffer();
            old.ReadFrame(1, a);
            now.ReadFrame(1, b);
            CollectionAssert.AreEqual(a.Particles, b.Particles);
            Assert.AreEqual(1f + 0.5f, a.Particle(1, 0).x, 1e-6f, "frame 0's channel and frame 1's delta");
            Assert.AreEqual("hit", now.Events[0].Kind);
            // a cut file is refused, not read past its end: cut in its events, or in its frames, or a gzip cut short
            foreach (int lost in new[] { 10, 100 })
            {
                byte[] cut = Stream(2);
                Array.Resize(ref cut, cut.Length - lost);
                Assert.Throws<InvalidDataException>(() => RecordedJsFrames.FromBytes(cut), lost + " bytes lost");
            }
            byte[] zipped;
            using (var into = new MemoryStream())
            {
                using (var gzip = new System.IO.Compression.GZipStream(into, System.IO.Compression.CompressionLevel.Fastest, true)) gzip.Write(Stream(2), 0, Stream(2).Length);
                zipped = into.ToArray();
            }
            Assert.AreEqual(2, RecordedJsFrames.FromBytes(zipped).FighterCount, "gzipped, as replay.mjs writes it");
            Array.Resize(ref zipped, zipped.Length - 30);
            Assert.Throws<InvalidDataException>(() => RecordedJsFrames.FromBytes(zipped), "a gzip cut short");
        }

        [Test]
        public void AVersion6ReplayHasTheArmsChannelsAndItsShields_OlderOnesHaveNone()
        {
            Assert.IsFalse(RecordedJsFrames.FromBytes(Stream(1)).HasArms);
            Assert.IsFalse(RecordedJsFrames.FromBytes(Stream(2)).HasArms);
            Assert.IsFalse(RecordedJsFrames.FromBytes(Stream(5)).HasArms, "v5 has no ARMS channels");
            RecordedJsFrames v6 = RecordedJsFrames.FromBytes(Stream(6));
            Assert.AreEqual(6, v6.FileVersion);
            Assert.IsTrue(v6.HasArms);
            Assert.AreEqual(0, v6.Shields.Count);
            FrameBuffer b = v6.CreateBuffer();
            v6.ReadFrame(0, b);
            // fighter 1's channel c of frame 0 is 2 + c (the file's quantum 0.5); the arms start at 45 + 15 = 60, the JS z negated
            Assert.AreEqual((2 + 60) * 0.5f, b.MainArms[9], 1e-6f, "main origin x");
            Assert.AreEqual(-(2 + 62) * 0.5f, b.MainArms[11], 1e-6f, "main origin z, mirrored");
            Assert.AreEqual((2 + 69) * 0.5f, b.OffArms[9], 1e-6f, "off origin x");
            Assert.AreEqual(-(2 + 80) * 0.5f, b.ShieldFacing[5], 1e-6f, "the shield's facing z, mirrored");
            Assert.AreEqual(2 + 81, b.ShieldKind[1], "the shield's kind is the channel itself");
            // the particles and the rest read as they did
            Assert.AreEqual((2 + 3) * 0.5f, b.Particle(1, 1).x, 1e-6f);
        }

        [Test]
        public void AVersion5ReplayNamesItsPlace_OlderOnesHaveNone()
        {
            Assert.AreEqual("", RecordedJsFrames.FromBytes(Stream(1)).Arena.Place);
            Assert.AreEqual("", RecordedJsFrames.FromBytes(Stream(4)).Arena.Place);
            RecordedJsFrames now = RecordedJsFrames.FromBytes(Stream(5));
            Assert.AreEqual(5, now.FileVersion);
            Assert.AreEqual("field", now.Arena.Place);
            Assert.AreEqual(2, now.FighterCount, "the fighters read on past the place");
            Assert.NotNull(now.Fighter(1).Body);
            Assert.AreEqual("hit", now.Events[0].Kind);
        }

        [Test]
        public void AVersion3ReplayCarriesTheBaseBlock_AVersion2OneHasNone()
        {
            RecordedJsFrames v2 = RecordedJsFrames.FromBytes(Stream(2));
            Assert.IsNull(v2.Fighter(0).Body.Base, "v2 has no BASE blocks");
            RecordedJsFrames v3 = RecordedJsFrames.FromBytes(Stream(3));
            Assert.AreEqual(3, v3.FileVersion);
            BaseRecord b = v3.Fighter(0).Body.Base;
            Assert.NotNull(b);
            Assert.IsNull(v3.Fighter(1).Body.Base, "a crowd man has none");
            Assert.AreEqual(0.5, b.Apart);
            Assert.AreEqual(6.5, b.ShoulderKeep);
            Assert.AreEqual(7.5, b.Family[0]);
            Assert.AreEqual(7 + BaseRig.Builds + 0.5, b.Relief[0]);
            Assert.AreEqual(BaseRecord.ScalarCount - 1 + 0.5, b.ArmForms[3]);
            Assert.AreEqual(0.0, b.Rings[0]);
            Assert.AreEqual(-(b.Rings.Length - 1) * 0.25, b.Rings[b.Rings.Length - 1]);
            Assert.AreEqual(1.75, v3.Fighter(0).Body.HeightM, "the BODY block before it reads as ever");
            // the frames after it read the same
            FrameBuffer a = v2.CreateBuffer(), c = v3.CreateBuffer();
            v2.ReadFrame(1, a);
            v3.ReadFrame(1, c);
            CollectionAssert.AreEqual(a.Particles, c.Particles);
        }

        /// <summary>The synthetic v7 OUTFIT block of man <paramref name="man"/>: { outfit: { kind: 'knight', design: 2 }, accessories: ['plume', null], big: true, off: false, name: 'ä' } (man 1: {}).</summary>
        private static void WriteDress(BinaryWriter w, int man)
        {
            void Short(string s) { byte[] b = System.Text.Encoding.UTF8.GetBytes(s); w.Write((byte)b.Length); w.Write(b); }
            void Long(string s) { byte[] b = System.Text.Encoding.UTF8.GetBytes(s); w.Write((byte)4); w.Write((ushort)b.Length); w.Write(b); }
            Short(man == 0 ? "knights" : "ring"); Short(man == 0 ? "dagger" : "");
            if (man != 0) { w.Write((byte)6); w.Write((ushort)0); return; }
            w.Write((byte)6); w.Write((ushort)5);
            Short("outfit"); w.Write((byte)6); w.Write((ushort)2); Short("kind"); Long("knight"); Short("design"); w.Write((byte)3); w.Write(2.0);
            Short("accessories"); w.Write((byte)5); w.Write((ushort)2); Long("plume"); w.Write((byte)0);
            Short("big"); w.Write((byte)2);
            Short("off"); w.Write((byte)1);
            Short("name"); Long("ä");
        }

        /// <summary>A two-man, two-frame HRPL file, uncompressed (the reader takes either), of version 1 to 8, as replay.mjs lays it out.</summary>
        internal static byte[] Stream(int version)
        {
            const float quantum = 0.5f;
            var m = new MemoryStream();
            var w = new BinaryWriter(m);
            void Str(string s) { byte[] b = System.Text.Encoding.UTF8.GetBytes(s); w.Write((byte)b.Length); w.Write(b); }
            w.Write((byte)'H'); w.Write((byte)'R'); w.Write((byte)'P'); w.Write((byte)'L');
            w.Write((ushort)version); w.Write((ushort)0);
            w.Write(60f); w.Write((ushort)1); w.Write((uint)2); w.Write(quantum);
            Str("a test"); Str("test");
            // the arena: half sizes, not a ring, ground y, ground and sky, no features; no weapons
            w.Write(10f); w.Write(10f); w.Write((byte)0); w.Write(0f); w.Write(0xff808080u); w.Write(0xff8090a0u); w.Write((ushort)0);
            if (version >= 5) Str("field");
            w.Write((byte)0);
            if (version >= 6) w.Write((byte)0); // (v6, G6: the SHIELDS table, empty)
            w.Write((ushort)2);
            for (int i = 0; i < 2; i++)
            {
                Str("man " + i); Str("sword"); w.Write((byte)i);
                for (int k = 0; k < 6; k++) w.Write(0xff102030u);
                for (int k = 0; k < 9; k++) w.Write(0.05f);
                w.Write((byte)0);
                if (version < 2) continue;
                // (v3 adds no per-fighter data: its one string is the arena's)
                w.Write((byte)(BodyRecord.Gloved | BodyRecord.Ribs));
                w.Write((ushort)0);
                w.Write(0.1); w.Write(0.2); w.Write(1.75); w.Write(0.85);
                for (int k = 0; k < BodyRecord.LengthCount; k++) w.Write(k == BodyRecord.HeadRadius ? 0.0123 : 0.3);
                for (int k = 0; k < BodyRecord.SegmentCount * 4; k++) w.Write(k * 0.001);
                if (version < 3) continue;
                // BASE (v3): the first man drawn in full, the second a crowd man (no block)
                w.Write((byte)(i == 0 ? 1 : 0));
                if (i == 0)
                {
                    for (int k = 0; k < BaseRecord.ScalarCount; k++) w.Write(k + 0.5);
                    for (int k = 0; k < BaseRig.PartCount * (BaseRig.Stops + 1) * 3; k++) w.Write(-k * 0.25);
                }
                // OUTFIT (v7, G4-W0): the faction, the second weapon, the inputs as a value tree
                if (version >= 7) WriteDress(w, i);
            }
            int channels = 45 + 6 + 6 + 3 + (version >= 6 ? RecordedJsFrames.ArmsChannels : 0);
            // frame 0: flags and absolute channels; frame 1: flags and 16-bit deltas
            for (int i = 0; i < 2; i++)
            {
                w.Write(new byte[11]);
                for (int c = 0; c < channels; c++) w.Write(i * 2 + (c == 0 ? 0 : c));
            }
            // (v8, G5c: the EXPR block of each frame, for the one man drawn in full: 15 bytes, frame 0's 0 to 14 and frame 1's 100 to 114)
            if (version >= 8) for (int k = 0; k < FaceExprFrame.Bytes; k++) w.Write((byte)k);
            for (int i = 0; i < 2; i++)
            {
                w.Write(new byte[11]);
                for (int c = 0; c < channels; c++) w.Write((short)(c == 0 ? 1 : 0));
            }
            if (version >= 8) for (int k = 0; k < FaceExprFrame.Bytes; k++) w.Write((byte)(100 + k));
            // one event (in frame 1), its kind and its text
            w.Write((uint)1); w.Write((uint)1); w.Write((byte)0); w.Write((short)0); w.Write((short)1); w.Write((ushort)0); w.Write(0); w.Write(0); w.Write(0);
            w.Write((byte)1); Str("hit");
            w.Write((ushort)1); Str("a hit");
            w.Flush();
            return m.ToArray();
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
