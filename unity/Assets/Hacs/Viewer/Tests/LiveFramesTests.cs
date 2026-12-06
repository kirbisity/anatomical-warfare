using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using Hacs.Viewer.Showcase.Blood;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The live source (slice LS2) against the replay. LS1's captured stream (Fixtures/live-watch-duel-sengoku.stream.bytes: every packet the sidecar sent
    /// for a watch of duel-sengoku at random tick sizes, `node unity/Tools~/live/live-check.mjs --out DIR` writes it as watch.stream) is fed through
    /// <see cref="LiveJsFrames"/>, and every one of the replay's 901 frames, its events and its wounds come out bit for bit what
    /// <see cref="RecordedJsFrames"/> reads of duel-sengoku.bytes and what its wounds file holds. Then the sidecar itself (<see cref="LiveSim"/>, Node
    /// needed): run, stepped to step 900 (the world's hash 7bb1a04c), stopped, closed, and no process left.
    /// </summary>
    public class LiveFramesTests
    {
        private const int ReplayFrames = 901;
        private const uint HashAt900 = 0x7bb1a04c;
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static byte[] Gunzip(byte[] file)
        {
            using var input = new GZipStream(new MemoryStream(file), CompressionMode.Decompress);
            using var output = new MemoryStream();
            input.CopyTo(output);
            return output.ToArray();
        }

        /// <summary>The stream's packets fed to a live source, as LiveSim's Pump feeds them (a new source at each ready).</summary>
        private static LiveJsFrames FromStream(out int packets)
        {
            byte[] stream = Gunzip(File.ReadAllBytes(Path.Combine(Viewer, "Tests", "Fixtures", "live-watch-duel-sengoku.stream.bytes")));
            LiveJsFrames live = null;
            packets = 0;
            int at = 0;
            while (at < stream.Length)
            {
                int length = BitConverter.ToInt32(stream, at) - 1;
                byte kind = stream[at + 4];
                var payload = new byte[length];
                Array.Copy(stream, at + 5, payload, 0, length);
                at += 5 + length;
                packets++;
                if (kind == LiveJsFrames.Ready) live = new LiveJsFrames();
                if (kind == LiveJsFrames.RecordingKind) { live.Recording = System.Text.Encoding.UTF8.GetString(payload); continue; }
                live.Apply(kind, payload, length);
            }
            return live;
        }

        private static RecordedJsFrames Replay() => RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "duel-sengoku.bytes"));

        [Test]
        public void TheLiveStreamReadsAsTheReplay_FrameForFrame()
        {
            LiveJsFrames live = FromStream(out int packets);
            RecordedJsFrames replay = Replay();
            Assert.Greater(live.FrameCount, ReplayFrames, "the stream runs past the replay's frames");
            Assert.AreEqual(ReplayFrames, replay.FrameCount);
            Assert.AreEqual(replay.Title, live.Title);
            Assert.AreEqual(replay.Key, live.Key);
            Assert.AreEqual(replay.FighterCount, live.FighterCount);
            Assert.AreEqual(replay.FrameSeconds, live.FrameSeconds);
            Assert.AreEqual(replay.HasArms, live.HasArms);
            Assert.AreEqual(replay.Arena.Place, live.Arena.Place);
            Assert.AreEqual(replay.Arena.HalfX, live.Arena.HalfX);
            Assert.AreEqual(replay.Arena.HalfZ, live.Arena.HalfZ);
            Assert.AreEqual(replay.Arena.Features.Length, live.Arena.Features.Length);
            for (int i = 0; i < replay.FighterCount; i++)
            {
                FighterInfo a = replay.Fighter(i), b = live.Fighter(i);
                Assert.AreEqual(a.Name, b.Name);
                Assert.AreEqual(a.Corner, b.Corner);
                CollectionAssert.AreEqual(a.Radii, b.Radii);
                CollectionAssert.AreEqual(a.Body.Lengths, b.Body.Lengths);
                CollectionAssert.AreEqual(a.Body.Segments, b.Body.Segments);
                CollectionAssert.AreEqual(a.Body.Base.Rings, b.Body.Base.Rings);
                Assert.AreEqual(a.Body.Face?.Cast?.Face, b.Body.Face?.Cast?.Face);
                Assert.AreEqual(replay.HasExprFor(i), live.HasExprFor(i));
            }
            // the tables: the replay's (those its frames use) are the live one's first entries
            Assert.GreaterOrEqual(live.Weapons.Count, replay.Weapons.Count);
            for (int i = 0; i < replay.Weapons.Count; i++)
            {
                Assert.AreEqual(replay.Weapons[i].Kind, live.Weapons[i].Kind);
                Assert.AreEqual(replay.Weapons[i].Radius, live.Weapons[i].Radius);
                Assert.AreEqual(replay.Weapons[i].Length, live.Weapons[i].Length);
                Assert.AreEqual(replay.Weapons[i].Colour, live.Weapons[i].Colour);
            }
            Assert.GreaterOrEqual(live.Shields.Count, replay.Shields.Count);
            for (int i = 0; i < replay.Shields.Count; i++) Assert.AreEqual(replay.Shields[i].Kind, live.Shields[i].Kind);

            // every frame, read in order (each a frame's deltas on the last) and its absolute channels: bit for bit
            FrameBuffer want = replay.CreateBuffer(), got = live.CreateBuffer();
            var exprWant = new FaceExprFrame();
            var exprGot = new FaceExprFrame();
            int compared = 0;
            for (int frame = 0; frame < ReplayFrames; frame++)
            {
                replay.ReadFrame(frame, want);
                live.ReadFrame(frame, got);
                SameBuffer(want, got, frame);
                if (frame % 50 == 0) CollectionAssert.AreEqual(replay.AbsoluteChannels(frame), live.AbsoluteChannels(frame), "frame " + frame + " channels");
                for (int f = 0; f < replay.FighterCount; f++)
                {
                    if (!replay.HasExprFor(f)) continue;
                    Assert.IsTrue(replay.ReadExpr(frame, f, exprWant));
                    Assert.IsTrue(live.ReadExpr(frame, f, exprGot));
                    CollectionAssert.AreEqual(exprWant.Weights, exprGot.Weights, "frame " + frame + " man " + f + " face");
                    Assert.AreEqual((exprWant.Lid, exprWant.Mouth, exprWant.Brow, exprWant.Flush, exprWant.Damage), (exprGot.Lid, exprGot.Mouth, exprGot.Brow, exprGot.Flush, exprGot.Damage), "frame " + frame + " man " + f + " face");
                }
                compared++;
            }
            // and out of order (from the keyframes): the same
            foreach (int frame in new[] { 900, 0, 513, 31, 32, 33, 640, 1, 899 })
            {
                replay.ReadFrame(frame, want);
                live.ReadFrame(frame, got);
                SameBuffer(want, got, frame);
            }
            // the events (and their IMPACT records) up to the replay's end
            var events = new List<FightEvent>();
            foreach (FightEvent e in live.Events) if (e.Frame < ReplayFrames) events.Add(e);
            Assert.AreEqual(replay.Events.Count, events.Count, "events");
            for (int i = 0; i < events.Count; i++)
            {
                FightEvent a = replay.Events[i], b = events[i];
                Assert.AreEqual(a.Frame, b.Frame, "event " + i);
                Assert.AreEqual(a.Kind, b.Kind, "event " + i);
                Assert.AreEqual(a.A, b.A);
                Assert.AreEqual(a.B, b.B);
                Assert.AreEqual(a.Text, b.Text, "event " + i);
                Assert.AreEqual(a.Point, b.Point);
                Assert.AreEqual(a.Impact, b.Impact, "event " + i + " impact flags");
                Assert.AreEqual(a.Impulse, b.Impulse);
                Assert.AreEqual(a.Edge, b.Edge);
                Assert.AreEqual(a.Harm, b.Harm);
                Assert.AreEqual(a.Normal, b.Normal);
                Assert.AreEqual(a.Slide, b.Slide);
            }
            Assert.AreEqual(ReplayFrames, compared);
            Assert.IsNotNull(live.Recording, "the stop's recording");
            TestContext.WriteLine($"{packets} packets, {live.FrameCount} frames, {live.Events.Count} events, {live.Statuses} statuses; the replay's {ReplayFrames} frames and {replay.Events.Count} events equal bit for bit");
        }

        private static void SameBuffer(FrameBuffer want, FrameBuffer got, int frame)
        {
            Assert.AreEqual(want.Frame, got.Frame);
            CollectionAssert.AreEqual(want.Flags, got.Flags, "frame " + frame + " flags");
            CollectionAssert.AreEqual(want.MainKind, got.MainKind, "frame " + frame);
            CollectionAssert.AreEqual(want.OffKind, got.OffKind, "frame " + frame);
            CollectionAssert.AreEqual(want.ShieldKind, got.ShieldKind, "frame " + frame);
            foreach ((float[] a, float[] b, string name) in new[]
            {
                (want.Particles, got.Particles, "particles"), (want.Main, got.Main, "main"), (want.Off, got.Off, "off"), (want.ShieldCentre, got.ShieldCentre, "shield centre"),
                (want.ShieldNormal, got.ShieldNormal, "shield normal"), (want.ShieldUp, got.ShieldUp, "shield up"), (want.ShieldHalf, got.ShieldHalf, "shield half"),
                (want.MainArms, got.MainArms, "main arms"), (want.OffArms, got.OffArms, "off arms"), (want.ShieldFacing, got.ShieldFacing, "shield facing"), (want.Horse, got.Horse, "horse"),
            })
            {
                Assert.AreEqual(a.Length, b.Length, name);
                for (int i = 0; i < a.Length; i++)
                    if (BitConverter.SingleToInt32Bits(a[i]) != BitConverter.SingleToInt32Bits(b[i])) Assert.Fail($"frame {frame} {name}[{i}]: replay {a[i]:R}, live {b[i]:R}");
            }
        }

        [Test]
        public void TheLiveWoundsAreTheWoundsFile_ByteForByte()
        {
            LiveJsFrames live = FromStream(out _);
            byte[] file = File.ReadAllBytes(Path.Combine(Viewer, "Showcase", "Fx", "Blood", "Wounds", "duel-sengoku.wounds.bytes"));
            byte[] raw = Gunzip(file);
            WoundRecord recorded = WoundRecord.FromBytes(file);
            Assert.AreEqual(ReplayFrames, recorded.Frames);
            CollectionAssert.AreEqual(raw, recorded.ToBytes(recorded.Frames), "the writer writes the file back as it was");
            CollectionAssert.AreEqual(raw, live.Wounds.ToBytes(ReplayFrames), "the wounds packets put together are the wounds file");
            // and read as FX-B reads them, frame by frame
            WoundRecord w = live.Wounds;
            Assert.AreEqual(recorded.BloodMl, w.BloodMl);
            for (int f = 0; f < recorded.BloodMl.Length; f++)
                for (int k = 0; k < ReplayFrames; k++) Assert.AreEqual(recorded.LostAt(f, k), w.LostAt(f, k), "man " + f + " frame " + k);
            Assert.GreaterOrEqual(w.Events.Length, recorded.Events.Length);
            TestContext.WriteLine($"{recorded.Events.Length} wound events and {recorded.Pieces.Length} pieces in the replay's frames; the live record has {w.Events.Length} and {w.Pieces.Length} over {w.Frames} frames");
        }

        [Test]
        public void ReadingLiveFramesIsAllocationFree_AndTheStatusSaysWhereToDraw()
        {
            LiveJsFrames live = FromStream(out _);
            FrameBuffer buffer = live.CreateBuffer();
            live.ReadFrame(100, buffer);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int frame = 100; frame < 200; frame++) live.ReadFrame(frame, buffer);
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "a hundred frames read into the caller's buffer allocate nothing");
            LiveStatus s = live.Status;
            Assert.AreEqual(live.FrameCount, s.Frames, "the last status counts every frame sent");
            double at = live.DrawAt;
            Assert.AreEqual(Math.Clamp(s.Frames - 2 + (double)s.Since, 0, s.Frames - 1), at, 1e-9, "newest - 1 + since");
            Assert.AreEqual(((IFrameSource)live).DrawAt, at, "the viewer reads it through the source");
            Assert.AreEqual(-1, ((IFrameSource)Replay()).DrawAt, "a recording leaves the playhead to the viewer");
        }

        // ---- the sidecar itself

        [Test]
        public void TheSidecarStepsTheDuelToItsHash_StopsAndLeavesNoProcess()
        {
            if (!File.Exists(LiveSim.NodePath) && LiveSim.NodePath != "node") Assert.Ignore("no Node at " + LiveSim.NodePath);
            RecordedJsFrames replay = Replay();
            int pid;
            var sim = new LiveSim(Path.Combine(Path.GetTempPath(), "hacs-livesim-test.log"));
            try
            {
                pid = sim.Pid;
                Assert.IsTrue(sim.WaitHello(20000), "hello: " + sim.Failure);
                Assert.AreEqual(1, sim.Protocol);
                Assert.AreEqual(RecordedJsFrames.Version, sim.HrplVersion);
                StringAssert.StartsWith("22.", sim.NodeVersion);
                sim.StartBout("duel-sengoku", 7);
                Assert.IsTrue(sim.WaitStatus(20000), "the start's answer: " + sim.Failure);
                LiveJsFrames bout = sim.Frames;
                Assert.IsTrue(bout.Opened);
                Assert.AreEqual(1, bout.FrameCount);
                // lockstep ticks of 1/30 s, the clock half a step in: two steps a tick, so a status comes at frame 900
                uint hash900 = 0;
                bool first = true;
                var watch = Stopwatch.StartNew();
                while (bout.FrameCount < ReplayFrames)
                {
                    Assert.IsTrue(sim.Tick(1.0 / 30 + (first ? 0.5 / 60 : 0), 1, watch.Elapsed.TotalSeconds), "a tick sent: " + sim.Failure);
                    first = false;
                    Assert.IsTrue(sim.WaitStatus(10000), "a tick's answer: " + sim.Failure);
                    Assert.AreEqual(2, bout.Status.Steps, "two steps a tick");
                    if (bout.Status.Frames == ReplayFrames) hash900 = bout.Status.Hash;
                }
                Assert.AreEqual(HashAt900, hash900, $"the world's hash after step 900 ({hash900:x8})");
                Assert.IsNull(sim.Failure);
                FrameBuffer want = replay.CreateBuffer(), got = bout.CreateBuffer();
                foreach (int frame in new[] { 0, 1, 450, 899, 900 })
                {
                    replay.ReadFrame(frame, want);
                    bout.ReadFrame(frame, got);
                    SameBuffer(want, got, frame);
                }
                sim.StopBout();
                string recording = sim.WaitRecording(10000);
                Assert.IsNotNull(recording, "the stop's recording");
                StringAssert.Contains("\"version\":1", recording);
                TestContext.WriteLine($"node {sim.NodeVersion}, loaded in {sim.LoadMs:0} ms; 900 steps in {sim.Ticks} lockstep ticks, {watch.ElapsedMilliseconds} ms; last round trip {sim.RoundTripMs:0.00} ms, sidecar {bout.Status.Rss:0} MB");
            }
            finally
            {
                sim.Dispose();
            }
            Assert.IsTrue(Gone(pid, 3000), "the sidecar " + pid + " is gone after Dispose");
            Assert.AreEqual(0, LiveSim.Running);

            // the hooks' way: KillAll (leaving Play, a reload, quitting) closes a running one
            var second = new LiveSim(Path.Combine(Path.GetTempPath(), "hacs-livesim-test2.log"));
            int pid2 = second.Pid;
            Assert.IsTrue(second.WaitHello(20000));
            Assert.AreEqual(1, LiveSim.Running);
            LiveSim.KillAll();
            Assert.IsTrue(Gone(pid2, 3000), "the sidecar " + pid2 + " is gone after KillAll");
            Assert.AreEqual(0, LiveSim.Running);
            Assert.IsTrue(second.Exited);
        }

        private static bool Gone(int pid, int ms)
        {
            var wait = Stopwatch.StartNew();
            for (;;)
            {
                try
                {
                    using Process p = Process.GetProcessById(pid);
                    if (p.HasExited) return true;
                }
                catch (ArgumentException) { return true; }
                catch (InvalidOperationException) { return true; }
                if (wait.ElapsedMilliseconds > ms) return false;
                System.Threading.Thread.Sleep(20);
            }
        }
    }
}
