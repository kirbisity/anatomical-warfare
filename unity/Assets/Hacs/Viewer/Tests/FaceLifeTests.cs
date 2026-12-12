using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The face's life against the JS (Tests/Golden/faceexpr.json, written by unity/Tools~/golden/faceexpr.mjs): faceexpr.js's hash and seeds and stock rig, the
    /// tables and solver of facecustom/solver.js on heads the JS builds (buildLatticeHead), the face rig's easing, and the EXPR blocks of the pilot replays against
    /// what the recorder had for each man at each frame. Counts and indices exactly; doubles from plain arithmetic to the bit; shapes and offsets (which pass
    /// through exp and float32) within 1e-5.
    /// </summary>
    public class FaceLifeTests
    {
        [Serializable] private class Golden { public Tables tables; public GHash[] hashes; public GCreate[] creates; public GStock[] stock; public GHead[] heads; public GRig rig; public GPilot[] pilots; }
        [Serializable] private class Tables
        {
            public string[] channels, couplingIds;
            public GBone[] bones; public GPlace[] places; public GShape[] shapes; public GCoupling[] coupling; public GStockRig[] stockRig;
            public string couplingMost, couplingMatrix;
            public GBlend blend; public GMouth mouth; public GFlow flow; public GAtlas atlas; public GRigTable rig;
        }
        [Serializable] private class GBone { public string name, at; public string[] reach; public bool paired; }
        [Serializable] private class GPlace { public string name, du, row; }
        [Serializable] private class GShape { public string name; public GChange[] changes; }
        [Serializable] private class GChange { public string bone, kind, axis, angle, about, side; public string[] by; }
        [Serializable] private class GCoupling { public string @from, to, weight; public bool mutual; }
        [Serializable] private class GStockRig { public string channel; public string[] keys, values; }
        [Serializable] private class GBlend { public string least, still, gain, fearMouth; }
        [Serializable] private class GMouth { public string span, lens; }
        [Serializable] private class GFlow { public string front0, front1, cut; }
        [Serializable] private class GAtlas { public string eyeU, eyeRow, mouthRow; }
        [Serializable] private class GRigTable { public string winceSeconds, bruiseShare, lidWidest, riggedMouth, riggedBrow; }
        [Serializable] private class GHash { public int seed, counter; public string value; }
        [Serializable] private class GCreate { public int seed, draws; public string microIn; public bool fearParts; public string[] periods, phases; }
        [Serializable] private class GStock { public string[] weights; public bool fearParts, none; public string[] @out; }
        [Serializable] private class GHead
        {
            public string key, rows, unit, uvs, jaw, lipUpper, lipLower, lipRest;
            public int rowCount, stride, lidRow;
            public string[] scale, lips;
            public GMark[] marks; public GShapeData[] raw, compiled; public GSet[] sets; public GBlendCase[] blends;
        }
        [Serializable] private class GMark { public string name; public string[] v; }
        [Serializable] private class GShapeData { public string name, swing, indexSum, deltaSum, index, delta; public int count; }
        [Serializable] private class GSet { public string name, parted, sum, sumAbs, offsets; public string[] channels, rigged, mouth; public bool fearParts, wrote; public int nonzero; }
        [Serializable] private class GBlendCase { public string[] names, weights; public bool any; public string @out, sum; }
        [Serializable] private class GRig { public string dt, targets, @out, dtBig, outBig; }
        [Serializable] private class GPilot { public string key, bytes, exact; public int[] men, exactFrames; public int frames; }

        private static Golden _golden;
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static Golden Load() => _golden ??= JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "faceexpr.json")));

        // ---- the golden's buffers

        private static double F64(string text) => BitConverter.Int64BitsToDouble((long)ulong.Parse(text.Substring(text.IndexOf(' ') + 1), NumberStyles.HexNumber));
        private static void SameBits(string want, double got, string what) => Assert.AreEqual(F64(want), got, what + ": " + want + " against " + got.ToString("R", CultureInfo.InvariantCulture));
        private static byte[] Bytes(string b64) => Convert.FromBase64String(b64);
        private static float[] F32s(string b64) { byte[] b = Bytes(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static double[] F64s(string b64) { byte[] b = Bytes(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static uint[] U32s(string b64) { byte[] b = Bytes(b64); var o = new uint[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static double[] Doubles(string[] texts) { var o = new double[texts.Length]; for (int i = 0; i < o.Length; i++) o[i] = F64(texts[i]); return o; }

        private static double MaxDiff(float[] want, float[] got)
        {
            Assert.AreEqual(want.Length, got.Length, "lengths");
            double most = 0;
            for (int i = 0; i < want.Length; i++) most = Math.Max(most, Math.Abs((double)want[i] - got[i]));
            return most;
        }

        private static FaceHeadModel ModelOf(GHead head, GHead first)
        {
            return new FaceHeadModel { Unit = F32s(head.unit), Uvs = F64s(string.IsNullOrEmpty(head.uvs) ? first.uvs : head.uvs), RowCount = head.rowCount, Stride = head.stride, LidRow = head.lidRow, Rows = F64s(head.rows) };
        }

        // ---- the tables

        [Test]
        public void TheTablesAreTheJs()
        {
            Tables t = Load().tables;
            CollectionAssert.AreEqual(t.channels, FaceTables.Channels);
            Assert.AreEqual(t.bones.Length, FaceTables.Bones.Length);
            for (int i = 0; i < t.bones.Length; i++)
            {
                FaceBone bone = FaceTables.Bones[i];
                Assert.AreEqual(t.bones[i].name, bone.Name);
                Assert.AreEqual(t.bones[i].at, bone.At, bone.Name);
                Assert.AreEqual(t.bones[i].paired, bone.Paired, bone.Name);
                for (int k = 0; k < 3; k++) SameBits(t.bones[i].reach[k], bone.Reach[k], "bone " + bone.Name + " reach " + k);
            }
            Assert.AreEqual(t.places.Length, FaceTables.PlaceNames.Length);
            for (int i = 0; i < t.places.Length; i++)
            {
                Assert.AreEqual(t.places[i].name, FaceTables.PlaceNames[i]);
                SameBits(t.places[i].du, FaceTables.PlaceDu[i], "place " + t.places[i].name + " du");
                SameBits(t.places[i].row, FaceTables.PlaceRow[i], "place " + t.places[i].name + " row");
            }
            Assert.AreEqual(t.shapes.Length, FaceTables.Shapes.Length);
            for (int s = 0; s < t.shapes.Length; s++)
            {
                GShape shape = t.shapes[s];
                Assert.AreEqual(shape.name, FaceTables.Shapes[s]);
                FaceChange[] changes = FaceTables.ShapeChanges[s];
                Assert.AreEqual(shape.changes.Length, changes.Length, shape.name);
                for (int c = 0; c < changes.Length; c++)
                {
                    GChange want = shape.changes[c];
                    FaceChange got = changes[c];
                    string where = shape.name + "[" + c + "]";
                    Assert.AreEqual(want.bone, FaceTables.Bones[got.Bone].Name, where);
                    Assert.AreEqual(want.kind, got.Kind.ToString().ToLowerInvariant(), where);
                    SameBits(want.by[0], got.A, where + " by x");
                    SameBits(want.by[1], got.B, where + " by y");
                    SameBits(want.by[2], got.C, where + " by z");
                    SameBits(want.angle, got.Angle, where + " angle");
                    Assert.AreEqual(want.axis, got.Kind == FaceChangeKind.Turn ? (got.Axis == 2 ? "z" : "x") : "", where);
                    Assert.AreEqual(want.about, got.About ?? "", where);
                    Assert.AreEqual(want.side, got.Side == 1 ? "left" : got.Side == 2 ? "right" : "", where);
                }
            }
            Assert.AreEqual(t.coupling.Length, FaceTables.CouplingTable.Length);
            for (int i = 0; i < t.coupling.Length; i++)
            {
                Assert.AreEqual(t.coupling[i].@from, FaceTables.CouplingTable[i].From);
                Assert.AreEqual(t.coupling[i].to, FaceTables.CouplingTable[i].To);
                Assert.AreEqual(t.coupling[i].mutual, FaceTables.CouplingTable[i].Mutual);
                SameBits(t.coupling[i].weight, FaceTables.CouplingTable[i].Weight, "coupling " + i);
                Assert.LessOrEqual(Math.Abs(FaceTables.CouplingTable[i].Weight), FaceTables.CouplingMost, "FACE_COUPLING_MOST holds");
            }
            SameBits(t.couplingMost, FaceTables.CouplingMost, "FACE_COUPLING_MOST");
            double[] matrix = F64s(t.couplingMatrix);
            double[] mine = FaceTables.CouplingMatrix(t.couplingIds);
            Assert.AreEqual(matrix.Length, mine.Length);
            for (int i = 0; i < matrix.Length; i++) Assert.AreEqual(matrix[i], mine[i], "coupling matrix " + i);
            SameBits(t.blend.least, FaceTables.BlendLeast, "blend least");
            SameBits(t.blend.still, FaceTables.BlendStill, "blend still");
            SameBits(t.blend.gain, FaceTables.BlendGain, "blend gain");
            SameBits(t.blend.fearMouth, FaceTables.BlendFearMouth, "blend fearMouth");
            SameBits(t.mouth.span, FaceTables.MouthSpan, "mouth span");
            SameBits(t.mouth.lens, FaceTables.MouthLens, "mouth lens");
            SameBits(t.flow.front0, FaceTables.FlowFront0, "flow front0");
            SameBits(t.flow.front1, FaceTables.FlowFront1, "flow front1");
            SameBits(t.flow.cut, FaceTables.FlowCut, "flow cut");
            SameBits(t.atlas.eyeU, FaceTables.AtlasEyeU, "atlas eyeU");
            SameBits(t.atlas.eyeRow, FaceTables.AtlasEyeRow, "atlas eyeRow");
            SameBits(t.atlas.mouthRow, FaceTables.AtlasMouthRow, "atlas mouthRow");
            SameBits(t.rig.winceSeconds, FaceTables.WinceSeconds, "wince");
            SameBits(t.rig.bruiseShare, FaceTables.BruiseShare, "bruise share");
            SameBits(t.rig.lidWidest, FaceTables.LidWidest, "lid widest");
            SameBits(t.rig.riggedMouth, FaceTables.RigOnSkinMouth, "rig on skin mouth");
            SameBits(t.rig.riggedBrow, FaceTables.RigOnSkinBrow, "rig on skin brow");
        }

        [Test]
        public void TheStockRigIsTheJs_EveryChannelAloneAndMixed()
        {
            Golden g = Load();
            // each channel at weight 1 alone, both ways of fear's mouth: the JS's table, read from the golden, against the C#
            foreach (GStockRig rig in g.tables.stockRig)
            {
                int channel = Array.IndexOf(FaceTables.Channels, rig.channel);
                Assert.GreaterOrEqual(channel, 0, rig.channel);
                foreach (bool parts in new[] { true, false })
                {
                    var weights = new double[10];
                    weights[channel] = 1;
                    FaceTables.StockOffsets got = FaceTables.Stock(weights, parts);
                    var want = new double[7];
                    for (int k = 0; k < rig.keys.Length; k++)
                    {
                        string key = rig.keys[k];
                        double value = F64(rig.values[k]);
                        if (key == "parted") { if (parts) want[1] += value; continue; }
                        if (rig.channel == "fear" && key == "width" && parts) continue;
                        want[Array.IndexOf(new[] { "lid", "mouth", "brow", "flush", "width", "shift", "tilt" }, key)] += value;
                    }
                    Assert.AreEqual(want[0], got.Lid, rig.channel + " lid"); Assert.AreEqual(want[1], got.Mouth, rig.channel + " mouth"); Assert.AreEqual(want[2], got.Brow, rig.channel + " brow");
                    Assert.AreEqual(want[3], got.Flush, rig.channel + " flush"); Assert.AreEqual(want[4], got.Width, rig.channel + " width"); Assert.AreEqual(want[5], got.Shift, rig.channel + " shift");
                    Assert.AreEqual(want[6], got.Tilt, rig.channel + " tilt");
                }
            }
            for (int i = 0; i < g.stock.Length; i++)
            {
                GStock c = g.stock[i];
                FaceTables.StockOffsets got = FaceTables.Stock(c.none ? null : Doubles(c.weights), c.fearParts);
                string where = "stock case " + i;
                SameBits(c.@out[0], got.Lid, where + " lid"); SameBits(c.@out[1], got.Mouth, where + " mouth"); SameBits(c.@out[2], got.Brow, where + " brow");
                SameBits(c.@out[3], got.Flush, where + " flush"); SameBits(c.@out[4], got.Width, where + " width"); SameBits(c.@out[5], got.Shift, where + " shift");
                SameBits(c.@out[6], got.Tilt, where + " tilt");
            }
        }

        // ---- the face's own hash and seeds

        [Test]
        public void TheExpressionHashAndASeedsDrawsAreTheJs()
        {
            Golden g = Load();
            foreach (GHash h in g.hashes) SameBits(h.value, FaceExpression.Hash(h.seed, h.counter), "hash(" + h.seed + ", " + h.counter + ")");
            foreach (GCreate c in g.creates)
            {
                FaceExpression.Seed seed = FaceExpression.Create(c.seed);
                Assert.AreEqual(c.draws, seed.Draws, "draws of " + c.seed);
                Assert.AreEqual(c.fearParts, seed.FearParts, "fearParts of " + c.seed);
                SameBits(c.microIn, seed.MicroIn, "microIn of " + c.seed);
                for (int k = 0; k < 10; k++)
                {
                    SameBits(c.periods[k], seed.Periods[k], "period " + k + " of " + c.seed);
                    SameBits(c.phases[k], seed.Phases[k], "phase " + k + " of " + c.seed);
                }
            }
        }

        // ---- the solver on the JS's heads

        [Test]
        public void TheLandmarksAndJawAndLipSharesAreTheJs([Values(0, 1, 2)] int which)
        {
            Golden g = Load();
            GHead gold = g.heads[which];
            FaceHeadModel head = ModelOf(gold, g.heads[0]);
            Dictionary<string, double[]> marks = FaceSolver.HeadMarks(head);
            Assert.AreEqual(gold.marks.Length, marks.Count, "the landmarks there are");
            foreach (GMark mark in gold.marks)
            {
                Assert.IsTrue(marks.TryGetValue(mark.name, out double[] got), mark.name);
                for (int k = 0; k < 3; k++) SameBits(mark.v[k], got[k], gold.key + " mark " + mark.name + "." + k);
            }
            float[] jaw = FaceSolver.JawShares(head.Unit, head.Uvs, marks, head.Rows, head.Stride);
            LipShares lips = FaceSolver.LipSharesOf(head.Uvs, head.Rows, head.Stride);
            double jawDiff = MaxDiff(F32s(gold.jaw), jaw), upperDiff = MaxDiff(F32s(gold.lipUpper), lips.Upper), lowerDiff = MaxDiff(F32s(gold.lipLower), lips.Lower);
            Debug.Log("face life " + gold.key + ": jaw shares max diff " + jawDiff + ", lip shares " + upperDiff + " and " + lowerDiff);
            Assert.LessOrEqual(jawDiff, 1e-6, "jaw shares");
            Assert.AreEqual(0, upperDiff, "upper lip shares");
            Assert.AreEqual(0, lowerDiff, "lower lip shares");
        }

        [Test]
        public void CompileExpressionsIsTheJs([Values(0, 1, 2)] int which)
        {
            Golden g = Load();
            GHead gold = g.heads[which];
            FaceHeadModel head = ModelOf(gold, g.heads[0]);
            Dictionary<string, double[]> marks = FaceSolver.HeadMarks(head);
            float[] jaw = FaceSolver.JawShares(head.Unit, head.Uvs, marks, head.Rows, head.Stride);
            CompiledShape[] raw = FaceSolver.CompileExpressions(head.Unit, marks, jaw, FaceSolver.LipSharesOf(head.Uvs, head.Rows, head.Stride));
            Assert.AreEqual(gold.raw.Length, raw.Length);
            double most = 0;
            int exact = 0, total = 0;
            for (int s = 0; s < raw.Length; s++)
            {
                GShapeData want = gold.raw[s];
                Assert.AreEqual(want.name, FaceTables.Shapes[s]);
                Assert.AreEqual(want.count, raw[s].Index.Length, gold.key + " " + want.name + ": the points it moves");
                SameBits(want.swing, raw[s].Swing, gold.key + " " + want.name + " swing");
                double indexSum = 0;
                foreach (uint index in raw[s].Index) indexSum += index;
                SameBits(want.indexSum, indexSum, gold.key + " " + want.name + " index sum");
                if (!string.IsNullOrEmpty(want.index))
                {
                    CollectionAssert.AreEqual(U32s(want.index), raw[s].Index, gold.key + " " + want.name + " indices");
                    float[] delta = F32s(want.delta);
                    most = Math.Max(most, MaxDiff(delta, raw[s].Delta));
                    for (int i = 0; i < delta.Length; i++) { total++; if (delta[i] == raw[s].Delta[i]) exact++; }
                }
                else
                {
                    double sum = 0;
                    foreach (float v in raw[s].Delta) sum += v;
                    Assert.AreEqual(F64(want.deltaSum), sum, 1e-3, gold.key + " " + want.name + " delta sum");
                }
            }
            if (total > 0) Debug.Log("face life " + gold.key + ": compileExpressions max diff " + most + ", " + exact + " of " + total + " deltas bit-exact");
            Assert.LessOrEqual(most, 1e-5, gold.key + " deltas");
        }

        [Test]
        public void HeadExpressionsAreTheJs_ShapesSetsAndMouth([Values(0, 1, 2)] int which)
        {
            Golden g = Load();
            GHead gold = g.heads[which];
            FaceHeadModel head = ModelOf(gold, g.heads[0]);
            double[] scale = Doubles(gold.scale);
            var expressions = new HeadExpressions(head, scale);
            // the shapes after the skirt follows the rim
            double most = 0;
            for (int s = 0; s < expressions.Compiled.Length; s++)
            {
                GShapeData want = gold.compiled[s];
                CompiledShape got = expressions.Compiled[s];
                Assert.AreEqual(want.count, got.Index.Length, gold.key + " " + want.name + ": the points it moves, the skirt's too");
                if (!string.IsNullOrEmpty(want.index))
                {
                    CollectionAssert.AreEqual(U32s(want.index), got.Index, gold.key + " " + want.name + " indices");
                    most = Math.Max(most, MaxDiff(F32s(want.delta), got.Delta));
                }
                else
                {
                    double indexSum = 0, sum = 0;
                    foreach (uint index in got.Index) indexSum += index;
                    foreach (float v in got.Delta) sum += v;
                    SameBits(want.indexSum, indexSum, gold.key + " " + want.name + " index sum");
                    Assert.AreEqual(F64(want.deltaSum), sum, 1e-3, gold.key + " " + want.name + " delta sum");
                }
            }
            Assert.LessOrEqual(most, 1e-5, gold.key + " compiled deltas");
            SameBits(gold.lipRest, expressions.LipRest, gold.key + " lip strip at rest");
            Assert.AreEqual(F64(gold.lips[0]), expressions.Lips[0]);
            Assert.AreEqual(F64(gold.lips[1]), expressions.Lips[1]);
            // the sequence of weights
            var weights = new double[HeadExpressions.Slots];
            double offsetDiff = 0;
            foreach (GSet set in gold.sets)
            {
                double[] channels = Doubles(set.channels), rigged = Doubles(set.rigged);
                Array.Copy(channels, weights, 10);
                // (face.js setExpression: the rig's three added to the mix, each capped at 1)
                weights[HeadExpressions.SlotJawOpen] = Math.Min(1, rigged[0]);
                weights[HeadExpressions.SlotBrowDown] = Math.Min(1, rigged[1]);
                weights[HeadExpressions.SlotBrowUp] = Math.Min(1, rigged[2]);
                bool wrote = expressions.Set(weights, set.fearParts);
                string where = gold.key + " set '" + set.name + "'";
                Assert.AreEqual(set.wrote, wrote, where + " wrote");
                Assert.AreEqual(F64(set.parted), expressions.Parted(), 1e-5, where + " parted");
                FaceMouth mouth = expressions.Mouth();
                double[] wantMouth = Doubles(set.mouth);
                Assert.AreEqual(wantMouth[0], mouth.Parted, 1e-5, where + " mouth parted");
                Assert.AreEqual(wantMouth[1], mouth.Jaw, 1e-5, where + " mouth jaw");
                Assert.AreEqual(wantMouth[2], mouth.Upper, 1e-5, where + " mouth upper");
                Assert.AreEqual(wantMouth[3], mouth.Lower, 1e-5, where + " mouth lower");
                Assert.AreEqual(wantMouth[4], mouth.Rest, where + " mouth rest");
                int nonzero = 0;
                double sum = 0, sumAbs = 0;
                foreach (float v in expressions.Offsets) { if (v != 0) nonzero++; sum += v; sumAbs += Math.Abs(v); }
                Assert.AreEqual(set.nonzero, nonzero, where + " points moved");
                Assert.AreEqual(F64(set.sum), sum, 1e-3, where + " offsets sum");
                Assert.AreEqual(F64(set.sumAbs), sumAbs, 1e-3, where + " offsets abs sum");
                if (!string.IsNullOrEmpty(set.offsets)) offsetDiff = Math.Max(offsetDiff, MaxDiff(F32s(set.offsets), expressions.Offsets));
            }
            Debug.Log("face life " + gold.key + ": compiled max diff " + most + ", offsets max diff " + offsetDiff);
            Assert.LessOrEqual(offsetDiff, 1e-5, gold.key + " offsets");
        }

        [Test]
        public void BlendExpressionsIsTheJs_UnknownNamesTinyAndNegativeWeightsSkipped()
        {
            Golden g = Load();
            GHead gold = g.heads[0];
            FaceHeadModel head = ModelOf(gold, g.heads[0]);
            double[] scale = Doubles(gold.scale);
            var expressions = new HeadExpressions(head, scale);
            var outv = new float[head.Unit.Length];
            foreach (GBlendCase c in gold.blends)
            {
                var shapes = new int[c.names.Length];
                for (int i = 0; i < shapes.Length; i++) shapes[i] = FaceTables.ShapeIndex(c.names[i]);
                for (int i = 0; i < outv.Length; i++) outv[i] = 7;
                bool any = FaceSolver.Blend(expressions.Compiled, shapes, Doubles(c.weights), shapes.Length, outv, scale[0], scale[1], scale[2]);
                Assert.AreEqual(c.any, any, string.Join(",", c.names) + " any");
                Assert.LessOrEqual(MaxDiff(F32s(c.@out), outv), 1e-5, string.Join(",", c.names));
                double sum = 0;
                foreach (float v in outv) sum += v;
                Assert.AreEqual(F64(c.sum), sum, 1e-3, string.Join(",", c.names) + " sum");
            }
        }

        // ---- the rig

        [Test]
        public void TheRigEasesAsThePageDoes([Values(false, true)] bool big)
        {
            GRig gold = Load().rig;
            double dt = F64(big ? gold.dtBig : gold.dt);
            double[] targets = F64s(gold.targets), want = F64s(big ? gold.outBig : gold.@out);
            var rig = new FaceRig(5, blinks: false);
            var frame = new FaceExprFrame();
            int steps = targets.Length / 5;
            for (int step = 0; step < steps; step++)
            {
                frame.Lid = targets[step * 5]; frame.Mouth = targets[step * 5 + 1]; frame.Brow = targets[step * 5 + 2]; frame.Flush = targets[step * 5 + 3]; frame.Damage = targets[step * 5 + 4];
                rig.Update(dt, frame);
                double[] got = { rig.Lid, rig.Mouth, rig.Brow, rig.Flush, rig.ShaderLid, rig.JawOpen, rig.BrowDown, rig.BrowUp, rig.Bruise };
                for (int k = 0; k < got.Length; k++) Assert.AreEqual(want[step * 9 + k], got[k], 1e-12, "step " + step + " value " + k);
            }
        }

        [Test]
        public void TwoViewsBlinkAtOtherTimesAndTwoRecordingsMatch()
        {
            // D27: the page's blinks come from Math.random, so each view differs; a recording's seam (view seed 0) is the same every run.
            uint v1 = FaceRig.DrawViewSeed(), v2;
            do { v2 = FaceRig.DrawViewSeed(); } while (v2 == v1);
            Assert.AreNotEqual(0u, v1);
            var frame = new FaceExprFrame();
            var view1 = new FaceRig(7, true, v1);
            var view2 = new FaceRig(7, true, v2);
            var rec1 = new FaceRig(7, true, 0);
            var rec2 = new FaceRig(7);
            bool viewsDiffer = false;
            int blinks = 0, blinksView = 0;
            for (int step = 0; step < 60 * 40; step++)
            {
                view1.Update(1 / 60.0, frame); view2.Update(1 / 60.0, frame); rec1.Update(1 / 60.0, frame); rec2.Update(1 / 60.0, frame);
                Assert.AreEqual(rec1.Lid, rec2.Lid, "two recordings blink alike");
                Assert.AreEqual(rec1.GazeX, rec2.GazeX, "two recordings glance alike");
                if (view1.Lid != view2.Lid || view1.GazeX != view2.GazeX) viewsDiffer = true;
                if (rec1.Blinking && rec1.Lid > 0.5) blinks++;
                if (view1.Blinking) blinksView++;
                Assert.LessOrEqual(Math.Abs(view1.GazeX), 0.05 + 1e-12);
            }
            Assert.IsTrue(viewsDiffer, "two views blink at other times");
            Assert.Greater(blinks, 0);
            Assert.Greater(blinksView, 0, "a view keeps the page's rate");
        }

        [Test]
        public void TheSeededBlinkAndGazeAreTheMansOwnAndTheSamePlayedTwice()
        {
            var a = new FaceRig(7);
            var b = new FaceRig(7);
            var c = new FaceRig(8);
            var frame = new FaceExprFrame();
            int blinksA = 0;
            bool differs = false;
            double lastGaze = 0;
            int gazeChanges = 0;
            for (int step = 0; step < 60 * 30; step++)
            {
                a.Update(1 / 60.0, frame); b.Update(1 / 60.0, frame); c.Update(1 / 60.0, frame);
                Assert.AreEqual(a.Lid, b.Lid, "the same man's blinks");
                Assert.AreEqual(a.GazeX, b.GazeX, "the same man's gaze");
                if (a.Lid != c.Lid) differs = true;
                if (a.Blinking && a.Lid > 0.5) blinksA++;
                if (a.GazeX != lastGaze) { gazeChanges++; lastGaze = a.GazeX; }
                Assert.LessOrEqual(Math.Abs(a.GazeX), 0.05 + 1e-12);
            }
            Assert.IsTrue(differs, "another man blinks at other times");
            Assert.Greater(blinksA, 0, "he blinks in thirty seconds");
            Assert.Greater(gazeChanges, 10, "his gaze wanders (every 0.6 to 2 s)");
        }

        // ---- the replay's EXPR block

        [Test]
        public void ThePilotsExprBlocksAreWhatTheRecorderHad([Values("duel", "staff", "2v2", "mounted", "sarhu60")] string key)
        {
            GPilot gold = null;
            foreach (GPilot p in Load().pilots) if (p.key == key) gold = p;
            Assert.NotNull(gold);
            RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", key + ".bytes"));
            Assert.AreEqual(RecordedJsFrames.Version, replay.FileVersion);
            Assert.AreEqual(gold.frames, replay.FrameCount);
            Assert.IsTrue(replay.HasExpr);
            byte[] bytes = Bytes(gold.bytes);
            Assert.AreEqual(gold.frames * gold.men.Length * FaceExprFrame.Bytes, bytes.Length);
            var frame = new FaceExprFrame();
            for (int f = 0; f < replay.FighterCount; f++) Assert.AreEqual(Array.IndexOf(gold.men, f) >= 0, replay.HasExprFor(f), "fighter " + f + " has a record as the recorder says");
            int at = 0;
            for (int n = 0; n < gold.frames; n++)
            {
                foreach (int man in gold.men)
                {
                    Assert.IsTrue(replay.ReadExpr(n, man, frame));
                    for (int k = 0; k < 10; k++) Assert.AreEqual(bytes[at + k] / 255.0, frame.Weights[k], 0, key + " frame " + n + " man " + man + " weight " + k);
                    Assert.AreEqual(bytes[at + 10] / 255.0, frame.Lid, 0, key + " frame " + n + " lid");
                    Assert.AreEqual(bytes[at + 11] / 255.0, frame.Mouth, 0, key + " frame " + n + " mouth");
                    Assert.AreEqual((sbyte)bytes[at + 12] / 127.0, frame.Brow, 0, key + " frame " + n + " brow");
                    Assert.AreEqual(bytes[at + 13] / 255.0, frame.Flush, 0, key + " frame " + n + " flush");
                    Assert.AreEqual(bytes[at + 14] / 255.0, frame.Damage, 0, key + " frame " + n + " damage");
                    at += FaceExprFrame.Bytes;
                }
            }
            // the exact doubles the JS had every tenth frame round to the bytes the file holds, and the bytes are within half a step of them
            double[] exact = F64s(gold.exact);
            int per = gold.men.Length * 15;
            for (int s = 0; s < gold.exactFrames.Length; s++)
            {
                for (int m = 0; m < gold.men.Length; m++)
                {
                    replay.ReadExpr(gold.exactFrames[s], gold.men[m], frame);
                    int baseAt = s * per + m * 15;
                    for (int k = 0; k < 10; k++) Assert.AreEqual(Math.Round(exact[baseAt + k] * 255) / 255.0, frame.Weights[k], 0, key + " frame " + gold.exactFrames[s] + " weight " + k + " rounds");
                    Assert.AreEqual(Math.Round(exact[baseAt + 10] * 255) / 255.0, frame.Lid, 0, "lid rounds");
                    Assert.AreEqual(Math.Round(exact[baseAt + 11] * 255) / 255.0, frame.Mouth, 0, "mouth rounds");
                    Assert.AreEqual(Math.Round(exact[baseAt + 12] * 127) / 127.0, frame.Brow, 0, "brow rounds");
                    Assert.AreEqual(Math.Round(exact[baseAt + 13] * 255) / 255.0, frame.Flush, 0, "flush rounds");
                    Assert.AreEqual(Math.Round(exact[baseAt + 14] * 255) / 255.0, frame.Damage, 0, "damage rounds");
                    for (int k = 0; k < 10; k++) Assert.LessOrEqual(Math.Abs(exact[baseAt + k] - frame.Weights[k]), 0.5 / 255 + 1e-12);
                }
            }
        }

        [Test]
        public void ThePilotsFacesActuallyMove()
        {
            // a guard against a block of zeros: the duel's men show calm, a blow's pain, a flush
            RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "duel.bytes"));
            var frame = new FaceExprFrame();
            double calm = 0, pain = 0, flush = 0, brow = 0, lid = 0;
            for (int n = 0; n < replay.FrameCount; n++)
            {
                replay.ReadExpr(n, 0, frame);
                calm = Math.Max(calm, frame.Weights[4]); pain = Math.Max(pain, frame.Weights[3]); flush = Math.Max(flush, frame.Flush); brow = Math.Max(brow, Math.Abs(frame.Brow)); lid = Math.Max(lid, frame.Lid);
            }
            Assert.Greater(calm, 0.5, "calm");
            Assert.Greater(flush, 0.05, "flush");
            Debug.Log("face life duel man 0: calm " + calm + ", pain " + pain + ", flush " + flush + ", brow " + brow + ", lid " + lid);
        }

        [Test]
        public void AVersion8ReplayReadsItsExprBlock_AVersion7HasNone()
        {
            RecordedJsFrames v8 = RecordedJsFrames.FromBytes(ReplayReaderTests.Stream(8));
            Assert.AreEqual(8, v8.FileVersion);
            Assert.IsTrue(v8.HasExprFor(0), "the man drawn in full has one");
            Assert.IsFalse(v8.HasExprFor(1), "a crowd man has none");
            var frame = new FaceExprFrame();
            Assert.IsFalse(v8.ReadExpr(0, 1, frame));
            Assert.IsTrue(v8.ReadExpr(0, 0, frame));
            Assert.AreEqual(2 / 255.0, frame.Weights[2], 0);
            Assert.AreEqual(14 / 255.0, frame.Damage, 0);
            v8.ReadExpr(1, 0, frame);
            Assert.AreEqual(102 / 255.0, frame.Weights[2], 0, "frame 1's block");
            Assert.AreEqual(110 / 255.0, frame.Lid, 0);
            // the events after it are still read, and the frames before
            Assert.AreEqual("hit", v8.Events[0].Kind);
            FrameBuffer a = RecordedJsFrames.FromBytes(ReplayReaderTests.Stream(6)).CreateBuffer(), b = v8.CreateBuffer();
            RecordedJsFrames.FromBytes(ReplayReaderTests.Stream(6)).ReadFrame(1, a);
            v8.ReadFrame(1, b);
            CollectionAssert.AreEqual(a.Particles, b.Particles);
            Assert.IsFalse(RecordedJsFrames.FromBytes(ReplayReaderTests.Stream(6)).HasExpr, "v6 has none");
            RecordedJsFrames v7 = RecordedJsFrames.FromBytes(ReplayReaderTests.Stream(7));
            Assert.AreEqual(7, v7.FileVersion);
            Assert.IsFalse(v7.HasExpr, "v7 (the dress) has no EXPR block");
            Assert.IsNotNull(v7.Fighter(0).Dress, "v7 carries OUTFIT");
            Assert.IsNotNull(v8.Fighter(0).Dress, "and v8 carries it as v7 does");
        }

        // ---- cost

        [Test]
        public void SettingTheExpressionAndEasingTheRigAllocateNothing()
        {
            Golden g = Load();
            GHead gold = g.heads[0];
            var expressions = new HeadExpressions(ModelOf(gold, gold), Doubles(gold.scale));
            var weights = new double[HeadExpressions.Slots];
            var rig = new FaceRig(3);
            var frame = new FaceExprFrame();
            RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "duel.bytes"));
            // warm the paths (the first call compiles them)
            for (int i = 0; i < 4; i++) { weights[2] = i * 0.2; expressions.Set(weights, true); expressions.Mouth(); rig.Update(1 / 60.0, frame); replay.ReadExpr(i, 0, frame); }
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 200; i++)
            {
                weights[2] = (i % 5) * 0.2;
                weights[4] = 1 - weights[2];
                expressions.Set(weights, i % 2 == 0);
                expressions.Mouth();
                expressions.Parted();
                replay.ReadExpr(i, 0, frame);
                rig.Update(1 / 60.0, frame);
                rig.Mix(frame, weights);
            }
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "two hundred frames of a face allocate nothing");
        }
    }
}
