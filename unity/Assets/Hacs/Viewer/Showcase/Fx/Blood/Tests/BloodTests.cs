using System;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Blood.Tests
{
    /// <summary>
    /// Slice FX-B: the C# blood and marks (<see cref="BloodSim"/>, <see cref="BloodMarks"/>, run by <see cref="BloodPlayer"/>) against the page's
    /// own bloodview.js, weaponview.js and markview.js run on the same record with the same scatter (Tests/Golden/blood.json, from
    /// unity/Tools~/golden/blood.mjs): every frame's counts and pooled blood, and at the sampled frames every drop, stain, pool and mark, bit for bit.
    /// </summary>
    public class BloodTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static string WoundsFolder => Path.Combine(Viewer, "Showcase", "Fx", "Blood", "Wounds");

#pragma warning disable 0649
        [Serializable] private class Golden { public string[] gash; public Fight[] fights; }
        [Serializable] private class Fight { public string name; public long seed; public int frames, fighters; public bool hard; public double[] camera; public int[] counts; public string[] pools; public Sample[] samples; public MarkRow[] marks; public PoseRow[] poses; }
        [Serializable] private class Sample { public int frame; public string clock, drops, stainMatrix, stainInfo, lost, owed; public int[] site, inward; public PoolRow[] pools; }
        [Serializable] private class PoolRow { public int slot, soak; public string x, y, z, ml, drawn, radius, fedAt, seed, weights; }
        [Serializable] private class MarkRow { public int frame, @event, man, before; }
        [Serializable] private class PoseRow { public int frame, man, count; public string data, A, B, C, D; }
#pragma warning restore 0649

        private static Golden _golden;
        private static Golden Gold => _golden ??= JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "blood.json")));

        /// <summary>run.mjs f64: "value bits".</summary>
        private static double F64(string text) => BitConverter.Int64BitsToDouble(long.Parse(text.Split(' ')[1], NumberStyles.HexNumber));

        private static float[] Floats(string b64)
        {
            byte[] raw = Convert.FromBase64String(b64);
            var floats = new float[raw.Length / 4];
            Buffer.BlockCopy(raw, 0, floats, 0, raw.Length);
            return floats;
        }

        private static BloodPlayer Player(Fight fight)
        {
            RecordedJsFrames source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", fight.name + ".bytes"));
            WoundRecord wounds = WoundRecord.Load(WoundsFolder, fight.name);
            Assert.IsNotNull(wounds, $"{fight.name}: no wounds file");
            var player = new BloodPlayer(source, wounds, (uint)fight.seed);
            bool hard = fight.hard;
            player.Blood.Hard = (x, y, z) => hard;
            player.Blood.CameraX = fight.camera[0];
            player.Blood.CameraZ = fight.camera[2];
            return player;
        }

        [Test]
        public void GashHalfIsThePages()
        {
            for (int i = 0; i < Gold.gash.Length; i += 2)
                Assert.AreEqual(F64(Gold.gash[i + 1]), BloodSim.GashHalf(F64(Gold.gash[i])), $"gashHalf({Gold.gash[i]})");
        }

        [Test]
        public void WoundsFilesReadWhole()
        {
            foreach (string file in Directory.GetFiles(WoundsFolder, "*.wounds.bytes"))
            {
                WoundRecord w = WoundRecord.FromBytes(File.ReadAllBytes(file));
                string key = Path.GetFileName(file).Replace(".wounds.bytes", "");
                Assert.AreEqual(key, w.Key, file);
                RecordedJsFrames source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", key + ".bytes"));
                Assert.AreEqual(source.FrameCount, w.Frames, $"{key}: frames");
                Assert.AreEqual(source.FighterCount, w.BloodMl.Length, $"{key}: men");
            }
        }

        [TestCase("duel-sengoku")]
        [TestCase("duel")]
        public void BloodIsThePages(string name)
        {
            Fight fight = Array.Find(Gold.fights, f => f.name == name);
            BloodPlayer player = Player(fight);
            Assert.AreEqual(fight.frames, player.Wounds.Frames);
            int sample = 0, pose = 0, mark = 0;
            for (int frame = 0; frame < fight.frames; frame++)
            {
                // the blows marked this frame: how many marks the struck man had before (marks are added in the frame's step)
                player.RunTo(frame);
                BloodSim b = player.Blood;
                int active = 0;
                double ml = 0;
                foreach (BloodSim.Pool pool in b.Pools) if (pool.Active) { active++; ml += pool.Ml; }
                int at = frame * 5;
                string where = $"{name} frame {frame}";
                Assert.AreEqual(fight.counts[at], b.DropCount, $"{where}: drops in the air");
                Assert.AreEqual(fight.counts[at + 1], b.StainCount, $"{where}: stains");
                Assert.AreEqual(fight.counts[at + 2], b.StainNext, $"{where}: stains laid");
                Assert.AreEqual(fight.counts[at + 3], active, $"{where}: pools");
                Assert.AreEqual(fight.counts[at + 4], b.EmitterCount, $"{where}: stump emitters");
                Assert.AreEqual(F64(fight.pools[frame]), ml, $"{where}: blood pooled (ml)");
                while (mark < fight.marks.Length && fight.marks[mark].frame == frame) mark++;
                if (sample < fight.samples.Length && fight.samples[sample].frame == frame) CheckSample(fight.samples[sample++], b, where);
                while (pose < fight.poses.Length && fight.poses[pose].frame == frame) CheckPose(fight.poses[pose++], player, where);
            }
            Assert.AreEqual(fight.samples.Length, sample, "samples checked");
            Assert.AreEqual(fight.poses.Length, pose, "poses checked");
        }

        private static void CheckSample(Sample s, BloodSim b, string where)
        {
            Assert.AreEqual(F64(s.clock), b.Clock, $"{where}: clock");
            float[] drops = Floats(s.drops);
            for (int i = 0; i < drops.Length; i++) Assert.AreEqual(drops[i], b.Drops[i], $"{where}: drop {i / 7} number {i % 7}");
            float[] matrix = Floats(s.stainMatrix);
            for (int i = 0; i < matrix.Length; i++) Assert.AreEqual(matrix[i], b.StainMatrix[i], $"{where}: stain {i / 16} matrix {i % 16}");
            float[] info = Floats(s.stainInfo);
            for (int i = 0; i < info.Length; i++) Assert.AreEqual(info[i], b.StainInfo[i], $"{where}: stain {i / 4} info {i % 4}");
            float[] lost = Floats(s.lost), owed = Floats(s.owed);
            for (int i = 0; i < 8; i++)
            {
                Assert.AreEqual(lost[i], b.Lost[i], $"{where}: lost {i}");
                Assert.AreEqual(owed[i], b.Owed[i], $"{where}: owed {i}");
                Assert.AreEqual(s.site[i], (int)b.Site[i], $"{where}: site {i}");
                Assert.AreEqual(s.inward[i], (int)b.Inward[i], $"{where}: inward {i}");
            }
            int active = 0;
            foreach (BloodSim.Pool pool in b.Pools)
            {
                if (!pool.Active) continue;
                PoolRow row = s.pools[active++];
                string p = $"{where}: pool {pool.Slot}";
                Assert.AreEqual(row.slot, pool.Slot, p);
                Assert.AreEqual(F64(row.x), pool.X, $"{p} x");
                Assert.AreEqual(F64(row.y), pool.Y, $"{p} y");
                Assert.AreEqual(F64(row.z), pool.Z, $"{p} z");
                Assert.AreEqual(F64(row.ml), pool.Ml, $"{p} ml");
                Assert.AreEqual(F64(row.drawn), pool.Drawn, $"{p} drawn");
                Assert.AreEqual(F64(row.radius), pool.Radius, $"{p} radius");
                Assert.AreEqual(row.soak, pool.Soak, $"{p} soak");
                Assert.AreEqual(F64(row.fedAt), pool.FedAt, $"{p} fedAt");
                Assert.AreEqual(F64(row.seed), pool.Seed, $"{p} seed");
                Assert.AreEqual(Floats(row.weights), pool.Weights, $"{p} weights");
            }
            Assert.AreEqual(s.pools.Length, active, $"{where}: pools sampled");
        }

        private static void CheckPose(PoseRow row, BloodPlayer player, string where)
        {
            BloodMarks marks = player.Marks[row.man];
            float[] data = Floats(row.data);
            Assert.AreEqual(data.Length / BloodMarks.Stride, marks.Count, $"{where}: man {row.man}'s marks");
            for (int i = 0; i < data.Length; i++) Assert.AreEqual(data[i], marks.Data[i], $"{where}: man {row.man} mark {i / BloodMarks.Stride} number {i % BloodMarks.Stride}");
            marks.Pose(player.Frames[row.man], player.Time);
            Assert.AreEqual(row.count, marks.Posed, $"{where}: man {row.man} posed");
            float[][] want = { Floats(row.A), Floats(row.B), Floats(row.C), Floats(row.D) };
            float[][] got = { marks.A, marks.B, marks.C, marks.D };
            for (int u = 0; u < 4; u++)
                for (int i = 0; i < row.count * 4; i++) Assert.AreEqual(want[u][i], got[u][i], $"{where}: man {row.man} uMark{"ABCD"[u]}[{i}]");
        }

        [Test]
        public void SteppingAllocatesNothing()
        {
            BloodPlayer player = Player(Array.Find(Gold.fights, f => f.name == "duel-sengoku"));
            player.RunTo(30);
            long before = GC.GetAllocatedBytesForCurrentThread();
            player.RunTo(400);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, allocated, "bytes allocated running frames 31-400");
        }

        /// <summary>
        /// (round 30) The live run, each frame's men made ahead on the viewer's workers and finished at the next call, is the same as the frame run
        /// whole: after every call the frames run so far, then at the end, every man's particles, velocity, bone frames and marks and the blood's
        /// drops, stains and pools, bit for bit.
        /// </summary>
        [Test]
        public void MenMadeAheadAreTheSame()
        {
            Fight fight = Array.Find(Gold.fights, f => f.name == "duel-sengoku");
            BloodPlayer whole = Player(fight), live = Player(fight);
            for (int frame = 0; frame <= 400; frame++)
            {
                live.RunLive(frame);
                if (live.Frame < 0) continue;
                whole.RunTo(live.Frame);
                Same(whole, live, "frame " + live.Frame);
            }
            live.RunTo(400);
            whole.RunTo(400);
            Assert.IsFalse(live.Ahead);
            Same(whole, live, "the end");
            // (a seek back while a frame is being made: dropped, and the run again from the start the same)
            live.RunLive(401);
            Assert.IsTrue(live.Ahead);
            live.RunLive(120);
            whole.RunTo(120);
            live.RunTo(120);
            Same(whole, live, "after a seek back");
        }

        /// <summary>
        /// (round 32, the rare long blood frame) A worker the system puts aside while it holds a man is not waited on: the main thread makes the man
        /// itself, and the frames are the same as run whole.
        /// </summary>
        [Test]
        public void AStalledWorkerIsNotWaitedOn()
        {
            Fight fight = Array.Find(Gold.fights, f => f.name == "duel-sengoku");
            BloodPlayer whole = Player(fight), live = Player(fight);
            BloodPlayer.StallForTest = 400;
            double worst = 0;
            try
            {
                var watch = new System.Diagnostics.Stopwatch();
                for (int frame = 0; frame <= 40; frame++)
                {
                    watch.Restart();
                    live.RunLive(frame);
                    worst = Math.Max(worst, watch.Elapsed.TotalMilliseconds);
                    if (live.Frame < 0) continue;
                    whole.RunTo(live.Frame);
                    Same(whole, live, "frame " + live.Frame);
                }
                live.RunTo(40);
                whole.RunTo(40);
                Same(whole, live, "the end");
            }
            finally { BloodPlayer.StallForTest = 0; }
            Assert.Less(worst, 200, "the longest live frame (ms): a stalled worker waited on");
        }

        private static void Same(BloodPlayer a, BloodPlayer b, string where)
        {
            Assert.AreEqual(a.Frame, b.Frame, where + ": frame");
            Assert.AreEqual(a.Blood.DropCount, b.Blood.DropCount, where + ": drops");
            Assert.AreEqual(a.Blood.StainCount, b.Blood.StainCount, where + ": stains");
            for (int man = 0; man < a.World.Count; man++)
            {
                for (int k = 0; k < 45; k++)
                {
                    Assert.AreEqual(a.World.X[man][k], b.World.X[man][k], $"{where}: man {man} x[{k}]");
                    Assert.AreEqual(a.World.V[man][k], b.World.V[man][k], $"{where}: man {man} v[{k}]");
                }
                Assert.AreEqual(a.World.BloodLost[man], b.World.BloodLost[man], $"{where}: man {man} blood lost");
                if (a.Frames[man] != null)
                    for (int bone = 0; bone < a.Frames[man].Length; bone++)
                    {
                        Assert.AreEqual(a.Frames[man][bone].X, b.Frames[man][bone].X, $"{where}: man {man} bone {bone} x");
                        Assert.AreEqual(a.Frames[man][bone].Y, b.Frames[man][bone].Y, $"{where}: man {man} bone {bone} y");
                        Assert.AreEqual(a.Frames[man][bone].Origin, b.Frames[man][bone].Origin, $"{where}: man {man} bone {bone} origin");
                    }
                Assert.AreEqual(a.Marks[man].Count, b.Marks[man].Count, $"{where}: man {man} marks");
                for (int i = 0; i < a.Marks[man].Count * BloodMarks.Stride; i++) Assert.AreEqual(a.Marks[man].Data[i], b.Marks[man].Data[i], $"{where}: man {man} mark number {i}");
            }
            int pools = 0;
            foreach (BloodSim.Pool pool in a.Blood.Pools) if (pool.Active) pools++;
            int poolsB = 0;
            foreach (BloodSim.Pool pool in b.Blood.Pools) if (pool.Active) poolsB++;
            Assert.AreEqual(pools, poolsB, where + ": pools");
        }
    }
}
