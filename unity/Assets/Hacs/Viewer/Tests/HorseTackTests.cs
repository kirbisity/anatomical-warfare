using System;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The horse's tack, bard and hair against the JS (Tests/Golden/horsetack.json and Resources/hacs-horsetack.bytes, written by unity/Tools~/golden/horsetack.mjs from
    /// src/horsemesh.js, src/horsebard.js, src/horsehair.js and the functions of src/horseview.js run on threelite.mjs): the baked pieces (counts, boxes and the sha256 of
    /// every array of every piece of every model; the whole arrays of the pilots' horses), the rig's numbers, the mane, tail, stirrups and reins moved step by step over
    /// the recorded `mounted` fight's first 300 frames (with a rider, and with none), and the draw path's bones. Counts and indices exactly; doubles within 1e-9;
    /// float32 arrays within 1e-6 (the maximum is printed).
    /// </summary>
    public class HorseTackTests
    {
        private const double Tolerance = 1e-9;
        private const float FloatTolerance = 1e-6f;

        [Serializable] private class Golden { public GModel[] models; public GSequence[] sequences; }
        [Serializable] private class GSha { public string positions, normals, colours, uvs, indices; }
        [Serializable] private class GPiece { public string part, kind, tile; public int vertices, indices, uv; public string[] box; public GSha sha; public string positions, normals, colours, uvs, indexData; }
        [Serializable] private class GModel { public string label, key; public int flags; public string[] numbers; public GPiece[] pieces; }
        [Serializable] private class GHair { public int tufts; public string indices, colours, normals; }
        [Serializable] private class GBuilt { public GHair mane, tail; public int reinPoints; }
        [Serializable] private class GState { public string[] at; public string yaw, speed, stride, time; }
        [Serializable] private class GFrame { public int frame, rider; public string nodes; public GState state; public string particles, motion, mane, tail, chain, chainBefore, stirrups, reins; }
        [Serializable] private class GSequence { public string model; public int withRider; public string withers; public GBuilt built; public GFrame[] frames; }

        private static Golden _golden;
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static Golden Load() => _golden ??= JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "horsetack.json")));
        private static TackFile _file;
        private static TackFile Baked() => _file ??= TackFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-horsetack.bytes")));

        private static double F64(string text) => BitConverter.Int64BitsToDouble((long)ulong.Parse(text.Substring(text.IndexOf(' ') + 1), NumberStyles.HexNumber));
        private static float[] F32s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static double[] F64s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static int[] U16s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new int[b.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = b[i * 2] | (b[i * 2 + 1] << 8); return o; }

        private static string Sha(float[] values)
        {
            var bytes = new byte[values.Length * 4];
            Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
            return Hex(bytes);
        }

        private static string Sha(int[] indices)
        {
            var bytes = new byte[indices.Length * 2];
            for (int i = 0; i < indices.Length; i++) { bytes[i * 2] = (byte)indices[i]; bytes[i * 2 + 1] = (byte)(indices[i] >> 8); }
            return Hex(bytes);
        }

        private static string Hex(byte[] bytes)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var text = new StringBuilder();
                foreach (byte b in sha.ComputeHash(bytes)) text.Append(b.ToString("x2"));
                return text.ToString();
            }
        }

        private static double MaxDiff(double[] want, double[] got)
        {
            Assert.AreEqual(want.Length, got.Length, "lengths");
            double most = 0;
            for (int i = 0; i < want.Length; i++) most = Math.Max(most, Math.Abs(want[i] - got[i]));
            return most;
        }

        private static double MaxDiff(float[] want, float[] got, out int exact)
        {
            Assert.AreEqual(want.Length, got.Length, "lengths");
            double most = 0;
            exact = 0;
            for (int i = 0; i < want.Length; i++)
            {
                if (want[i] == got[i]) exact++;
                most = Math.Max(most, Math.Abs((double)want[i] - got[i]));
            }
            return most;
        }

        // ---- the baked pieces

        [Test]
        public void TheBakedFileHoldsEveryModelOfTheGolden_EachPieceByteForByte()
        {
            Golden g = Load();
            TackFile file = Baked();
            Assert.AreEqual(g.models.Length, file.Models.Length, "models");
            int pieces = 0, wholes = 0;
            foreach (GModel want in g.models)
            {
                TackModel got = file.Find(want.key);
                Assert.NotNull(got, want.label + " " + want.key);
                Assert.AreEqual(want.flags, got.Flags, want.label + " flags");
                Assert.AreEqual(want.numbers.Length, got.Numbers.Length, want.label + " numbers");
                for (int k = 0; k < want.numbers.Length; k++) Assert.AreEqual(BitConverter.DoubleToInt64Bits(F64(want.numbers[k])), BitConverter.DoubleToInt64Bits(got.Numbers[k]), want.label + " number " + k);
                Assert.AreEqual(want.pieces.Length, got.Pieces.Length, want.label + " pieces");
                for (int p = 0; p < want.pieces.Length; p++)
                {
                    GPiece w = want.pieces[p];
                    TackPiece piece = got.Pieces[p];
                    string what = want.label + " piece " + p + " " + w.part + "." + w.kind + ":" + w.tile;
                    Assert.AreEqual(w.part, TackFile.Parts[piece.Part], what);
                    Assert.AreEqual(w.kind, piece.Kind == 0 ? "soft" : piece.Kind == 1 ? "metal" : "detail", what);
                    Assert.AreEqual(w.tile, piece.Tile, what);
                    Assert.AreEqual(w.vertices, piece.Vertices, what + " vertices");
                    Assert.AreEqual(w.indices, piece.Indices.Length, what + " indices");
                    Assert.AreEqual(w.uv, piece.Uvs != null ? 1 : 0, what + " uv");
                    Assert.AreEqual(w.sha.positions, Sha(piece.Positions), what + " positions");
                    Assert.AreEqual(w.sha.normals, Sha(piece.Normals), what + " normals");
                    Assert.AreEqual(w.sha.colours, Sha(piece.Colours), what + " colours");
                    if (piece.Uvs != null) Assert.AreEqual(w.sha.uvs, Sha(piece.Uvs), what + " uvs");
                    Assert.AreEqual(w.sha.indices, Sha(piece.Indices), what + " indices' bytes");
                    var box = new double[6] { double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
                    for (int v = 0; v < piece.Vertices; v++)
                        for (int a = 0; a < 3; a++) { box[a] = Math.Min(box[a], piece.Positions[v * 3 + a]); box[3 + a] = Math.Max(box[3 + a], piece.Positions[v * 3 + a]); }
                    for (int k = 0; k < 6; k++) Assert.AreEqual(F64(w.box[k]), box[k], what + " box " + k);
                    foreach (int index in piece.Indices) Assert.Less(index, piece.Vertices, what + " an index in range");
                    pieces++;
                    if (!string.IsNullOrEmpty(w.positions))
                    {
                        // (the pilots' own horses: the whole arrays)
                        Assert.AreEqual(0, MaxDiff(F32s(w.positions), piece.Positions, out int _), what + " whole positions");
                        Assert.AreEqual(0, MaxDiff(F32s(w.normals), piece.Normals, out int _), what + " whole normals");
                        Assert.AreEqual(0, MaxDiff(F32s(w.colours), piece.Colours, out int _), what + " whole colours");
                        CollectionAssert.AreEqual(U16s(w.indexData), piece.Indices, what + " whole indices");
                        wholes++;
                    }
                }
            }
            Assert.Greater(wholes, 10);
            Debug.Log("[horsetack] " + g.models.Length + " models, " + pieces + " pieces, " + wholes + " of them whole: counts, indices, boxes and the sha256 of every array equal (max diff 0)");
        }

        [Test]
        public void TheModelsHaveWhatThePagesBuildersMake()
        {
            Golden g = Load();
            TackFile file = Baked();
            // the pilot bare horse: the saddle, cloth and flaps and straps on the body, the bridle on the head, no bard, the ridge on the neck
            TackModel bare = file.Find(g.models[0].key);
            Assert.IsFalse(bare.ManeHidden);
            Assert.AreEqual(17, bare.Tufts);
            int[] vertices = new int[3];
            foreach (TackPiece p in bare.Pieces) if (p.Part <= TackFile.Head && p.Kind == TackFile.Soft) vertices[p.Part] += p.Vertices;
            Assert.Greater(vertices[TackFile.Body], 500, "saddle, cloth, flaps, girth, collar, crupper");
            Assert.Greater(vertices[TackFile.Head], 300, "bridle, eyes, nostrils, forelock");
            Assert.Greater(vertices[TackFile.Neck], 200, "the standing ridge");
            // the brigandine bard: the crest is under it, the mane hidden; its facing is a tile
            TackModel bard = null;
            foreach (GModel m in g.models) if (m.key.Contains("|brigandine|")) { bard = file.Find(m.key); break; }
            Assert.NotNull(bard, "a brigandine-barded horse (the sarhu60 pilot's)");
            Assert.IsTrue(bard.ManeHidden);
            bool tile = false;
            foreach (TackPiece p in bard.Pieces) tile |= p.Kind == TackFile.Detail && p.Tile == "brigandine" && p.Uvs != null;
            Assert.IsTrue(tile);
        }

        // ---- the recording names the tack

        [Test]
        public void TheReplaysNameEveryHorsesTackAndTheBakeHasIt()
        {
            var tack = new HorseTackRenderer(Baked(), null);
            foreach (string name in new[] { "mounted", "sarhu60" })
            {
                var source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", name + ".bytes"));
                Assert.AreEqual(RecordedJsFrames.Version, source.FileVersion, name); // (the newest the reader reads: v11 adds the CROWD block after TACK, which the pilots keep)
                int horses = 0;
                for (int i = 0; i < source.FighterCount; i++)
                {
                    HorseInfo h = source.Fighter(i).Horse;
                    if (h == null) continue;
                    horses++;
                    Assert.IsFalse(string.IsNullOrEmpty(h.Corner), name + " " + i + " corner");
                    Assert.NotNull(tack.ModelOf(h), name + " " + i + " " + h.Breed + " " + h.Barding + " has baked tack");
                }
                Assert.Greater(horses, 1, name);
            }
            var mounted = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "mounted.bytes"));
            Assert.AreEqual("red", mounted.Fighter(0).Horse.Corner);
            Assert.AreEqual("blue", mounted.Fighter(1).Horse.Corner);
            Assert.IsFalse(mounted.Fighter(0).Horse.Finished && mounted.Fighter(0).Horse.Finish == null);
        }

        // ---- the hair, the stirrups and the reins, moved

        private static GModel ModelOf(Golden g, string label)
        {
            foreach (GModel m in g.models) if (m.label == label) return m;
            throw new InvalidOperationException(label);
        }

        [Test]
        public void TheManeTheTailTheStirrupsAndTheReinsMoveAsThePageMovesThem()
        {
            Golden g = Load();
            var source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "mounted.bytes"));
            Assert.AreEqual(4, g.sequences.Length);
            double mane = 0, tail = 0, chain = 0, stirrups = 0, reins = 0, motions = 0, nodes = 0;
            int exactValues = 0, values = 0;
            foreach (GSequence seq in g.sequences)
            {
                int fighter = int.Parse(seq.model.Substring(seq.model.IndexOf('/') + 1));
                TackModel model = Baked().Find(ModelOf(g, seq.model).key);
                var hang = new HorseHang(model);
                Assert.AreEqual(F64(seq.withers), hang.Withers);
                // the page's fixed geometry
                if (seq.built.mane.tufts > 0)
                {
                    CollectionAssert.AreEqual(U16s(seq.built.mane.indices), hang.ManeIndices, seq.model + " mane indices");
                    Assert.AreEqual(0, MaxDiff(F32s(seq.built.mane.colours), hang.ManeColours, out int _), "mane colours");
                }
                CollectionAssert.AreEqual(U16s(seq.built.tail.indices), hang.TailIndices, seq.model + " tail indices");
                Assert.AreEqual(0, MaxDiff(F32s(seq.built.tail.colours), hang.TailColours, out int _), "tail colours");
                Assert.AreEqual(HorseHang.ReinPoints, seq.built.reinPoints);
                HorseInfo info = source.Fighter(fighter).Horse;
                HorseModel horseModel = HorseRenderer.ModelOf(info);
                var pose = new HorsePose(horseModel);
                var legs = new double[36];
                FrameBuffer buffer = source.CreateBuffer();
                var frame = new double[16];
                var neck = new double[16];
                var head = new double[16];
                var rider = new double[45];
                int next = 0;
                for (int step = 0; step < 300; step++)
                {
                    source.ReadFrame(step, buffer);
                    HorseRenderer.StateOf(info, buffer, fighter, step / 60.0, out HorseState state, legs);
                    pose.Pose(state, legs, 0);
                    Array.Copy(pose.Bones, 0, frame, 0, 16);
                    Array.Copy(pose.Bones, 16, neck, 0, 16);
                    Array.Copy(pose.Bones, 32, head, 0, 16);
                    double[] riding = null;
                    if (seq.withRider == 1 && FrameFlags.Mounted(buffer.Flags[fighter]))
                    {
                        for (int k = 0; k < 15; k++)
                        {
                            rider[k * 3] = buffer.Particles[fighter * 45 + k * 3];
                            rider[k * 3 + 1] = buffer.Particles[fighter * 45 + k * 3 + 1];
                            rider[k * 3 + 2] = -buffer.Particles[fighter * 45 + k * 3 + 2];
                        }
                        riding = rider;
                    }
                    HairMotion motion = HorseHang.MotionOf(state);
                    double dt = step == 0 ? 0 : 1.0 / 60;
                    if (!model.ManeHidden) hang.UpdateMane(motion);
                    hang.UpdateTail(frame, motion, dt);
                    hang.UpdateStirrups(frame, riding, dt);
                    hang.UpdateReins(head, frame, riding);
                    if (next >= seq.frames.Length || seq.frames[next].frame != step) continue;
                    GFrame want = seq.frames[next++];
                    string what = seq.model + " rider " + seq.withRider + " frame " + step;
                    Assert.AreEqual(seq.withRider == 1 && riding != null ? 1 : 0, want.rider, what + " rider");
                    double[] wantNodes = F64s(want.nodes);
                    var got = new double[48];
                    Array.Copy(frame, 0, got, 0, 16); Array.Copy(neck, 0, got, 16, 16); Array.Copy(head, 0, got, 32, 16);
                    nodes = Math.Max(nodes, MaxDiff(wantNodes, got));
                    double[] wm = F64s(want.motion);
                    motions = Math.Max(motions, MaxDiff(wm, new[] { motion.Cycle, motion.Time, motion.Sway, motion.Stream, motion.Pace }));
                    if (seq.built.mane.tufts > 0)
                    {
                        mane = Math.Max(mane, MaxDiff(F32s(want.mane), hang.ManePositions, out int e1));
                        exactValues += e1; values += hang.ManePositions.Length;
                    }
                    tail = Math.Max(tail, MaxDiff(F32s(want.tail), hang.TailPositions, out int e2));
                    exactValues += e2; values += hang.TailPositions.Length;
                    chain = Math.Max(chain, MaxDiff(F64s(want.chain), ChainOf(hang)));
                    stirrups = Math.Max(stirrups, MaxDiff(F64s(want.stirrups), hang.StirrupOut));
                    reins = Math.Max(reins, MaxDiff(F32s(want.reins), hang.ReinPositions, out int e3));
                    exactValues += e3; values += hang.ReinPositions.Length;
                }
                Assert.AreEqual(seq.frames.Length, next, seq.model + " every checkpoint reached");
            }
            Assert.Less(nodes, Tolerance, "the frame, neck and head matrices");
            Assert.Less(motions, Tolerance, "the motion");
            Assert.Less(chain, Tolerance, "the tail's chain");
            Assert.Less(stirrups, Tolerance, "the stirrups");
            Assert.Less(mane, FloatTolerance, "the mane");
            Assert.Less(tail, FloatTolerance, "the tail");
            Assert.Less(reins, FloatTolerance, "the reins");
            Debug.Log("[horsetack] hair over 300 frames x 4 sequences: max diff nodes " + nodes + ", motion " + motions + ", tail chain " + chain + ", stirrups " + stirrups + ", mane " + mane + ", tail " + tail + ", reins " + reins
                + " (float32 arrays: " + exactValues + " of " + values + " values bit-equal)");
        }

        private static double[] ChainOf(HorseHang hang) => hang.TailChain;

        [Test]
        public void TheHairIsSteppedWithoutAllocating()
        {
            var source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "mounted.bytes"));
            Golden g = Load();
            TackModel model = Baked().Find(ModelOf(g, "mounted/0").key);
            var hang = new HorseHang(model);
            HorseInfo info = source.Fighter(0).Horse;
            var pose = new HorsePose(HorseRenderer.ModelOf(info));
            var legs = new double[36];
            FrameBuffer buffer = source.CreateBuffer();
            var frame = new double[16];
            var head = new double[16];
            var rider = new double[45];
            for (int warm = 0; warm < 5; warm++) Step(source, buffer, info, pose, legs, hang, frame, head, rider, 100 + warm);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int k = 0; k < 200; k++) Step(source, buffer, info, pose, legs, hang, frame, head, rider, 105 + k);
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "two hundred steps of the mane, tail, stirrups and reins allocate nothing");
        }

        private static void Step(RecordedJsFrames source, FrameBuffer buffer, HorseInfo info, HorsePose pose, double[] legs, HorseHang hang, double[] frame, double[] head, double[] rider, int step)
        {
            source.ReadFrame(step, buffer);
            HorseRenderer.StateOf(info, buffer, 0, step / 60.0, out HorseState state, legs);
            pose.Pose(state, legs, 0);
            Array.Copy(pose.Bones, 0, frame, 0, 16);
            Array.Copy(pose.Bones, 32, head, 0, 16);
            for (int k = 0; k < 45; k++) rider[k] = buffer.Particles[k];
            HairMotion motion = HorseHang.MotionOf(state);
            hang.UpdateMane(motion);
            hang.UpdateTail(frame, motion, 1.0 / 60);
            hang.UpdateStirrups(frame, rider, 1.0 / 60);
            hang.UpdateReins(head, frame, rider);
        }

        // ---- the draw path

        [Test]
        public void TheDrawPathPutsTheTackOnItsBones()
        {
            Golden g = Load();
            var source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "mounted.bytes"));
            var tack = new HorseTackRenderer(Baked(), null);
            var horses = new HorseRenderer(null, tack);
            horses.Build(source);
            Assert.AreEqual(2, tack.LookCount, "the two pilot horses, two models");
            Assert.IsTrue(tack.Has(0) && tack.Has(1));
            FrameBuffer buffer = source.CreateBuffer();
            GSequence seq = null;
            foreach (GSequence s in g.sequences) if (s.model == "mounted/0" && s.withRider == 1) seq = s;
            var extra = new float[HorseTackRenderer.ExtraBones * 12];
            var wantRows = new float[HorseTackRenderer.ExtraBones * 12];
            double worst = 0;
            int next = 0;
            for (int step = 0; step < 300; step++)
            {
                source.ReadFrame(step, buffer);
                horses.Draw(source, buffer, null, step);
                if (next >= seq.frames.Length || seq.frames[next].frame != step) continue;
                GFrame want = seq.frames[next++];
                horses.ExtraRows(0, extra);
                double[] nodes = F64s(want.nodes), so = F64s(want.stirrups);
                Array.Clear(wantRows, 0, wantRows.Length);
                var frame = new double[16];
                Array.Copy(nodes, 0, frame, 0, 16);
                var local = new double[16];
                var world = new double[16];
                var q = new double[4];
                for (int s = 0; s < 2; s++)
                {
                    int o = s * 13;
                    Three.Translation(local, so[o], so[o + 1], so[o + 2]);
                    Skinning.Multiply(frame, 0, local, 0, world, 0);
                    Rows(world, s, wantRows);
                    q[0] = so[o + 9]; q[1] = so[o + 10]; q[2] = so[o + 11]; q[3] = so[o + 12];
                    Three.Compose(local, 0, so[o + 3], so[o + 4], so[o + 5], q);
                    local[4] *= so[o + 7]; local[5] *= so[o + 7]; local[6] *= so[o + 7];
                    Skinning.Multiply(frame, 0, local, 0, world, 0);
                    Rows(world, 2 + s, wantRows);
                }
                var neck = new double[16];
                var head = new double[16];
                Array.Copy(nodes, 16, neck, 0, 16);
                Array.Copy(nodes, 32, head, 0, 16);
                Rows(neck, 4, wantRows);
                Rows(head, 5, wantRows);
                Three.Identity(world, 0);
                Rows(world, 6, wantRows);
                worst = Math.Max(worst, MaxDiff(wantRows, extra, out int _));
            }
            Assert.Less(worst, 1e-5, "the irons', leathers', neck's, head's and the world's bone rows");
            Debug.Log("[horsetack] draw path: extra bone rows max diff " + worst + " over " + next + " checkpoints");
            horses.Dispose();
        }

        private static void Rows(double[] m, int bone, float[] into)
        {
            int to = bone * 12;
            for (int r = 0; r < 3; r++)
            {
                float sr = r == 2 ? -1f : 1f;
                into[to++] = (float)(m[r] * sr);
                into[to++] = (float)(m[4 + r] * sr);
                into[to++] = (float)(-m[8 + r] * sr);
                into[to++] = (float)(m[12 + r] * sr);
            }
        }

        [Test]
        public void TheSarhuHorsesWearTheirBards()
        {
            var source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "sarhu60.bytes"));
            var tack = new HorseTackRenderer(Baked(), null);
            var horses = new HorseRenderer(null, tack);
            horses.Build(source);
            Assert.AreEqual(2, tack.LookCount);
            int n = 0;
            for (int i = 0; i < source.FighterCount; i++) if (tack.Has(i)) n++;
            Assert.AreEqual(2, n);
            Assert.Greater(tack.Vertices, 5000, "the bards' plates");
            horses.Dispose();
        }
    }
}
