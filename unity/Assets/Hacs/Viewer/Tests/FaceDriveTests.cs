using System;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The drawn head's deformation against the page (Tests/Golden/facedrive.json, written by unity/Tools~/golden/facedrive.mjs): the duel's two men and one of sarhu60's,
    /// their heads built here from the replay's own cast and the face's life run over the EXPR block from frame 0 (the rig's easing, the mix with the rig's jaw and
    /// brow, the solver on the head's lattice) against the JS's own run of src/facecustom/solver.js headExpressions at the frames where the face moves (the peaks of
    /// pain, effort, shout, fear, the mouth's opening, and the frames the captures show). The frames at which the offsets were written are equal for every frame.
    /// </summary>
    public class FaceDriveTests
    {
        [Serializable] private class Golden { public GMan[] men; }
        [Serializable]
        private class GMan
        {
            public string fight; public int index, slot, frames, step, points; public bool fearParts; public string dt, wrote, trace; public GPeak[] peaks; public GSnap[] snapshots;
        }
        [Serializable] private class GPeak { public string name, value; public int frame; }
        [Serializable] private class GSnap { public int frame; public string rig, mixed; public string[] mouth; public int movedPoints; public string sum, sumAbs, sample; }

        private const double Tolerance = 1e-5;
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static Golden _golden;
        private static FaceData _data;

        private static Golden Load()
        {
            if (_golden != null) return _golden;
            _data = FaceData.Load(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-faces.bytes")));
            _golden = JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "facedrive.json")));
            return _golden;
        }

        private static double F64(string text) => BitConverter.Int64BitsToDouble((long)ulong.Parse(text.Substring(text.IndexOf(' ') + 1), NumberStyles.HexNumber));
        private static float[] F32s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static double[] F64s(string b64) { byte[] b = Convert.FromBase64String(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }

        private sealed class Run
        {
            public HeadFace Face;
            public HeadGeometry Geometry;
            public RecordedJsFrames Replay;
        }

        private static Run Build(GMan g)
        {
            RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", g.fight + ".bytes"));
            FighterInfo info = replay.Fighter(g.index);
            Assert.IsTrue(replay.HasExprFor(g.index), g.fight + "/" + g.index + " has an EXPR record");
            HeadJaw.Forget();
            HeadGeometry geometry = HeadGeometries.Build(_data, info.Body.Face, info.Body.Has(BodyRecord.Female), info.Body.Lengths[BodyRecord.HeadRadius], false);
            // (no blink and no wander: the page's are Math.random's)
            return new Run { Face = new HeadFace(geometry, _data.Skull, g.index, blinks: false), Geometry = geometry, Replay = replay };
        }

        [Test]
        public void TheDrawnHeadsDeformAsThePagesDo_TheDuelMenAndASarhuMan()
        {
            Golden golden = Load();
            Assert.AreEqual(3, golden.men.Length);
            foreach (GMan g in golden.men)
            {
                string who = g.fight + "/" + g.index;
                Run run = Build(g);
                Assert.AreEqual(g.points, run.Geometry.SkullVertices, who + ": the lattice's points");
                double dt = F64(g.dt);
                double[] trace = F64s(g.trace);
                var frame = new FaceExprFrame();
                var points = new Vector3[run.Geometry.SkullVertices];
                var written = new System.Text.StringBuilder();
                int next = 0;
                double most = 0;
                for (int n = 0; n < g.frames; n++)
                {
                    Assert.IsTrue(run.Replay.ReadExpr(n, g.index, frame));
                    bool wrote = run.Face.Step(n == 0 ? 0 : dt, frame);
                    written.Append(wrote ? '1' : '0');
                    // the rig's eased state, every frame (the page's own doubles)
                    FaceRig rig = run.Face.Rig;
                    double[] want = { trace[n * 5], trace[n * 5 + 1], trace[n * 5 + 2], trace[n * 5 + 3], trace[n * 5 + 4] };
                    double[] got = { rig.Lid, rig.Mouth, rig.Brow, rig.Flush, rig.Bruise };
                    for (int k = 0; k < 5; k++) { most = Math.Max(most, Math.Abs(want[k] - got[k])); Assert.AreEqual(want[k], got[k], 1e-12, who + " frame " + n + " rig " + k); }
                    if (next < g.snapshots.Length && g.snapshots[next].frame == n) { Check(who, g, g.snapshots[next], run, points); next++; }
                }
                Assert.AreEqual(g.snapshots.Length, next, who + ": every snapshot frame reached");
                Assert.AreEqual(g.wrote, written.ToString(), who + ": the frames the head's points were written at");
                TestContext.WriteLine(who + ": " + g.frames + " frames, " + g.snapshots.Length + " snapshots, rig within " + most);
            }
        }

        private static void Check(string who, GMan g, GSnap s, Run run, Vector3[] points)
        {
            string at = who + " frame " + s.frame;
            HeadFace face = run.Face;
            double[] mixed = F64s(s.mixed);
            Assert.AreEqual(mixed[10], Math.Min(1, face.Rig.JawOpen), 1e-12, at + " jawOpen");
            Assert.AreEqual(mixed[11], Math.Min(1, face.Rig.BrowDown), 1e-12, at + " browDown");
            Assert.AreEqual(mixed[12], Math.Min(1, face.Rig.BrowUp), 1e-12, at + " browUp");
            FaceMouth mouth = face.Expressions.Mouth();
            double[] mouthWant = { F64(s.mouth[0]), F64(s.mouth[1]), F64(s.mouth[2]), F64(s.mouth[3]), F64(s.mouth[4]) };
            double[] mouthGot = { mouth.Parted, mouth.Jaw, mouth.Upper, mouth.Lower, mouth.Rest };
            for (int k = 0; k < 5; k++) Assert.AreEqual(mouthWant[k], mouthGot[k], Tolerance, at + " mouth " + k);
            float[] offsets = face.Expressions.Offsets;
            int moved = 0;
            double sum = 0, sumAbs = 0;
            for (int v = 0; v < offsets.Length / 3; v++) if (offsets[v * 3] != 0 || offsets[v * 3 + 1] != 0 || offsets[v * 3 + 2] != 0) moved++;
            foreach (float o in offsets) { sum += o; sumAbs += Math.Abs(o); }
            Assert.AreEqual(s.movedPoints, moved, at + ": the points moved");
            // (The sums run over some 25 thousand floats of a head built here, within 1e-5 a point of the JS's: a part in a thousand.)
            Assert.AreEqual(F64(s.sum), sum, 1e-3 * Math.Max(1, Math.Abs(F64(s.sum))), at + " sum of the offsets");
            Assert.AreEqual(F64(s.sumAbs), sumAbs, 1e-3 * Math.Max(1, F64(s.sumAbs)), at + " sum of their magnitudes");
            float[] sample = F32s(s.sample);
            face.WriteVertices(points);
            double worst = 0;
            for (int k = 0, v = 0; v < offsets.Length / 3; v += g.step, k++)
            {
                for (int axis = 0; axis < 3; axis++) worst = Math.Max(worst, Math.Abs(sample[k * 3 + axis] - offsets[v * 3 + axis]));
                // the drawn point: the rest point and the offset, in Unity's axes (z turned)
                Assert.AreEqual(run.Geometry.Positions[v * 3] + sample[k * 3], points[v].x, Tolerance, at + " drawn x " + v);
                Assert.AreEqual(run.Geometry.Positions[v * 3 + 1] + sample[k * 3 + 1], points[v].y, Tolerance, at + " drawn y " + v);
                Assert.AreEqual(-(run.Geometry.Positions[v * 3 + 2] + sample[k * 3 + 2]), points[v].z, Tolerance, at + " drawn z " + v);
            }
            TestContext.WriteLine(at + ": " + moved + " points moved, offsets within " + worst + ", parted " + mouth.Parted);
            Assert.LessOrEqual(worst, Tolerance, at + " offsets");
        }

        [Test]
        public void TheFacesMoveWhereTheExpressionPeaks()
        {
            // (A golden that moved nothing would pass the checks above: the peaks are real, and the head is moved there.)
            Golden golden = Load();
            int moving = 0;
            foreach (GMan g in golden.men)
                foreach (GSnap s in g.snapshots)
                {
                    if (s.movedPoints > 0) moving++;
                }
            Assert.GreaterOrEqual(moving, 12, "most of the snapshot frames have the face moved");
            foreach (GMan g in golden.men) foreach (GPeak p in g.peaks) if (p.name == "effort") Assert.Greater(F64(p.value), 0.04, g.fight + "/" + g.index + " " + p.name);
        }

        [Test]
        public void ABruisedSkinGoesTowardTheBruise_AndTheGazeSlidesNoFurtherThanItsLimit()
        {
            var geometryLess = new Color(0.8f, 0.6f, 0.5f, 1f);
            Golden golden = Load();
            Run run = Build(golden.men[0]);
            run.Face.Rig.Bruise = 0;
            Assert.AreEqual(geometryLess.r, run.Face.Skin(geometryLess).r, 1e-7);
            run.Face.Rig.Bruise = 0.6;
            Color c = run.Face.Skin(geometryLess);
            Assert.AreEqual(0.8f + (0x9c / 255f - 0.8f) * 0.6f, c.r, 1e-6);
            Assert.AreEqual(0.6f + (0x3b / 255f - 0.6f) * 0.6f, c.g, 1e-6);
            Assert.AreEqual(0.5f + (0x48 / 255f - 0.5f) * 0.6f, c.b, 1e-6);
            Assert.AreEqual(0.15f, HeadFace.Slide(0.05), 1e-6);
            Assert.AreEqual(0.2f, HeadFace.Slide(0.5), 1e-6);
            Assert.AreEqual(-0.2f, HeadFace.Slide(-0.5), 1e-6);
        }

        /// <summary>(round 10) The face's blend by the head's height on screen: every frame from 40 px (every duel close-up), less often down to 12, never under.</summary>
        [Test]
        public void AHeadFortyPixelsTallOrMoreBlendsItsFaceEveryFrame_ASmallerOneLessOften_ATinyOneNot()
        {
            foreach (double px in new[] { HeadRenderer.FaceFullPixels, 41, 150, 900, double.PositiveInfinity })
            {
                Assert.AreEqual(1, HeadRenderer.FaceBlendEvery(px), px + " px");
                for (int i = 0; i < 8; i++) for (int f = 0; f < 60; f++) Assert.IsTrue(HeadRenderer.FaceBlendsOn(px, f, i), px + " px, man " + i + ", frame " + f);
            }
            foreach (double px in new[] { 12, 15, 25, 35, 39.9 })
            {
                int every = HeadRenderer.FaceBlendEvery(px);
                Assert.IsTrue(every >= 2 && every <= 4, px + " px blends every " + every);
                int blends = 0;
                for (int f = 0; f < 120; f++) if (HeadRenderer.FaceBlendsOn(px, f, 3)) blends++;
                Assert.AreEqual(120 / every, blends, px + " px");
            }
            Assert.GreaterOrEqual(HeadRenderer.FaceBlendEvery(35), HeadRenderer.FaceBlendEvery(39.9));
            Assert.LessOrEqual(HeadRenderer.FaceBlendEvery(35), HeadRenderer.FaceBlendEvery(15), "the smaller head blends no more often");
            foreach (double px in new[] { 0, 5, 11.9 })
                for (int f = 0; f < 60; f++) Assert.IsFalse(HeadRenderer.FaceBlendsOn(px, f, 0), px + " px is frozen");
        }

        /// <summary>
        /// (round 10) A face whose blends are skipped keeps its rig in step with one blended every frame (the lids, mouth and brow eased the same), keeps its
        /// points as last blended on the frames it skips, and where both blend the two are the same face to the last offset.
        /// </summary>
        [Test]
        public void AFaceThatSkipsBlendsKeepsItsRigInStepAndBlendsTheSameFaceWhenItDoes()
        {
            Golden golden = Load();
            GMan g = golden.men[1];
            Run every = Build(g);
            var some = new HeadFace(every.Geometry, _data.Skull, g.index, blinks: false);
            var frame = new FaceExprFrame();
            int both = 0;
            for (int n = 0; n <= 420; n++)
            {
                every.Replay.ReadExpr(n, g.index, frame);
                double dt = n == 0 ? 0 : F64(g.dt);
                bool movedEvery = every.Face.Step(dt, frame);
                float[] was = (float[])some.Expressions.Offsets.Clone();
                bool blend = n % 3 == 0;
                bool movedSome = some.Step(dt, frame, blend);
                Assert.AreEqual(every.Face.Rig.Lid, some.Rig.Lid, "lid, frame " + n);
                Assert.AreEqual(every.Face.Rig.Mouth, some.Rig.Mouth, "mouth, frame " + n);
                Assert.AreEqual(every.Face.Rig.Brow, some.Rig.Brow, "brow, frame " + n);
                if (!blend)
                {
                    Assert.IsFalse(movedSome, "a skipped frame moves nothing, frame " + n);
                    CollectionAssert.AreEqual(was, some.Expressions.Offsets, "the points stay as last blended, frame " + n);
                }
                else if (movedEvery && movedSome)
                {
                    both++;
                    CollectionAssert.AreEqual(every.Face.Expressions.Offsets, some.Expressions.Offsets, "the same face where both blend, frame " + n);
                }
            }
            Assert.Greater(both, 20, "frames where both blended");
        }

        [Test]
        public void ASeekSettlesTheFaceOverTheFramesBeforeIt()
        {
            // the rig snapped to a frame's targets and stepped on lands where the run from frame 0 is (the eased values forget a start after a second or two)
            Golden golden = Load();
            GMan g = golden.men[1];
            Run run = Build(g);
            var frame = new FaceExprFrame();
            int to = 420;
            for (int n = 0; n <= to; n++) { run.Replay.ReadExpr(n, g.index, frame); run.Face.Step(n == 0 ? 0 : F64(g.dt), frame); }
            var seeked = new HeadFace(run.Geometry, _data.Skull, g.index, blinks: false);
            int start = to - HeadRenderer.LeadIn;
            run.Replay.ReadExpr(start, g.index, frame);
            seeked.Rig.Snap(frame);
            for (int n = start + 1; n <= to; n++) { run.Replay.ReadExpr(n, g.index, frame); seeked.Step(F64(g.dt), frame); }
            Assert.AreEqual(run.Face.Rig.Lid, seeked.Rig.Lid, 0.02, "lid");
            Assert.AreEqual(run.Face.Rig.Mouth, seeked.Rig.Mouth, 0.02, "mouth");
            Assert.AreEqual(run.Face.Rig.Brow, seeked.Rig.Brow, 0.02, "brow");
            Assert.AreEqual(run.Face.Rig.Flush, seeked.Rig.Flush, 0.05, "flush");
        }
    }
}
