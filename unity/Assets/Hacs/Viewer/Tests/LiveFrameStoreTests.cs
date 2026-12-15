using System;
using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The live source's frame store is a list of fixed-size chunks, a frame never split across two. The captured stream
    /// (Fixtures/live-watch-duel-sengoku.stream.bytes) is fed to sources with small chunks, with chunks smaller than a frame, and with the default
    /// chunk (one chunk for this fight: the same layout as the single array it replaced); every read comes out bit for bit the same, and the
    /// frames are the replay's.
    /// </summary>
    public class LiveFrameStoreTests
    {
        private static byte[] Gunzip(byte[] file)
        {
            using var input = new GZipStream(new MemoryStream(file), CompressionMode.Decompress);
            using var output = new MemoryStream();
            input.CopyTo(output);
            return output.ToArray();
        }

        private static LiveJsFrames FromStream(int chunkBytes)
        {
            byte[] stream = Gunzip(File.ReadAllBytes(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Fixtures", "live-watch-duel-sengoku.stream.bytes")));
            LiveJsFrames live = null;
            int at = 0;
            while (at < stream.Length)
            {
                int length = BitConverter.ToInt32(stream, at) - 1;
                byte kind = stream[at + 4];
                var payload = new byte[length];
                Array.Copy(stream, at + 5, payload, 0, length);
                at += 5 + length;
                if (kind == LiveJsFrames.Ready) live = new LiveJsFrames(chunkBytes);
                if (kind == LiveJsFrames.RecordingKind) { live.Recording = System.Text.Encoding.UTF8.GetString(payload); continue; }
                live.Apply(kind, payload, length);
            }
            return live;
        }

        private static void Same(FrameBuffer want, FrameBuffer got, int frame)
        {
            Assert.AreEqual(want.Frame, got.Frame, "frame " + frame);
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
                    if (BitConverter.SingleToInt32Bits(a[i]) != BitConverter.SingleToInt32Bits(b[i])) Assert.Fail($"frame {frame} {name}[{i}]: {a[i]:R} vs {b[i]:R}");
            }
        }

        private static void AssertSameReads(LiveJsFrames want, LiveJsFrames got)
        {
            Assert.AreEqual(want.FrameCount, got.FrameCount);
            FrameBuffer a = want.CreateBuffer(), b = got.CreateBuffer();
            var order = new System.Collections.Generic.List<int>();
            // forward, then backward, then scattered: Advance steps from the last frame or from a keyframe
            for (int f = 0; f < want.FrameCount; f++) order.Add(f);
            for (int f = want.FrameCount - 1; f >= 0; f -= 3) order.Add(f);
            var rng = new System.Random(7);
            for (int i = 0; i < 400; i++) order.Add(rng.Next(want.FrameCount));
            foreach (int f in order)
            {
                want.ReadFrame(f, a);
                got.ReadFrame(f, b);
                Same(a, b, f);
                for (int m = 0; m < want.FighterCount; m++)
                {
                    Assert.AreEqual(want.ReadEraExpr(f, m), got.ReadEraExpr(f, m), "era expr " + f + "/" + m);
                    Assert.AreEqual(want.HasExprFor(m), got.HasExprFor(m));
                }
            }
            foreach (int f in new[] { 0, 1, LiveJsFrames.KeyEvery - 1, LiveJsFrames.KeyEvery, LiveJsFrames.KeyEvery + 1, want.FrameCount - 1 })
                CollectionAssert.AreEqual(want.AbsoluteChannels(f), got.AbsoluteChannels(f), "channels of frame " + f);
            CollectionAssert.AreEqual(want.Wounds.ToBytes(want.Wounds.Frames), got.Wounds.ToBytes(got.Wounds.Frames), "wounds");
        }

        [Test]
        public void ManySmallChunks_ReadAsOneArrayDid()
        {
            LiveJsFrames whole = FromStream(LiveJsFrames.DefaultChunkBytes);
            Assert.AreEqual(1, whole.ChunkCount, "the default chunk holds this whole fight");
            // a chunk of about two keyframes: many boundaries, frames kept whole
            int keyBytes = whole.HeaderRead.AbsoluteBytes + whole.HeaderRead.ExprBytes;
            LiveJsFrames chunked = FromStream(keyBytes * 2 + 100);
            Assert.Greater(chunked.ChunkCount, 10, "the store crosses many chunk boundaries");
            AssertSameReads(whole, chunked);
        }

        [Test]
        public void AChunkSmallerThanAFrame_GivesEachFrameItsOwnChunk_WhollyKept()
        {
            LiveJsFrames whole = FromStream(LiveJsFrames.DefaultChunkBytes);
            LiveJsFrames one = FromStream(1);
            Assert.AreEqual(one.FrameCount, one.ChunkCount, "a frame is never split: each is a chunk of its own size");
            AssertSameReads(whole, one);
        }

        [Test]
        public void ChunkedFramesAreTheReplays()
        {
            LiveJsFrames chunked = FromStream(4096);
            RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Replays", "duel-sengoku.bytes"));
            Assert.Greater(chunked.ChunkCount, 1);
            FrameBuffer a = replay.CreateBuffer(), b = chunked.CreateBuffer();
            for (int f = replay.FrameCount - 1; f >= 0; f -= 2)
            {
                replay.ReadFrame(f, a);
                chunked.ReadFrame(f, b);
                Same(a, b, f);
            }
        }
    }
}
