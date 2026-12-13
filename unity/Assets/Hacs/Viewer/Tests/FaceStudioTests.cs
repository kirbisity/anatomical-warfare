using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Lane 2 (faces as drawn): the face studio the contact sheets are drawn from, the battle heads' expression gain, and the skin's bruise and flush
    /// as the drawn head's uniforms. Behaviour, not bit-equality: the page's own deformation is still pinned by FaceDriveTests at a gain of 1.
    /// </summary>
    public class FaceStudioTests
    {
        private static FaceData _data;

        private static FaceData Data => _data ??= FaceData.Load(File.ReadAllBytes(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Resources", "hacs-faces.bytes")));

        [Test]
        public void EverySitterIsAFaceTheDataHas_AndBuildsAHead()
        {
            foreach (FaceStudio.Subject s in FaceStudio.NeutralSpread())
            {
                FaceRecord record = FaceStudio.Record(Data, s);
                Assert.IsNotNull(record, s.FaceId);
                HeadGeometry g = HeadGeometries.Build(Data, record, s.Female, 0.1, false);
                Assert.Greater(g.SkullVertices, 1000, s.Label);
                Assert.AreEqual(s.Age, record.Morph[5], s.Label);
            }
            foreach (FaceStudio.Subject s in FaceStudio.ExpressionSitters()) Assert.IsNotNull(FaceStudio.Record(Data, s), s.FaceId);
        }

        [Test]
        public void TheSevenBuildsGoFromGauntToFull()
        {
            MorphWeights Of(string build) => FaceMorph.Weights(false, Append(FaceStudio.BuildInputs(build, false), 30));
            Assert.AreEqual(7, FaceStudio.Builds.Length);
            Assert.Greater(Of("E").Gaunt, 0.5, "the emaciated build is gaunt");
            Assert.AreEqual(0, Of("N").Full, 1e-9, "the ordinary build is not full");
            Assert.Greater(Of("M").Square, Of("N").Square, "the muscular build is squarer");
            double last = -1;
            foreach (string b in new[] { "F1", "F2", "F3", "F4" })
            {
                double full = Of(b).Full;
                Assert.GreaterOrEqual(full, last, b);
                last = full;
            }
            Assert.Greater(last, 0.9, "the fattest build is full");
        }

        private static double[] Append(double[] five, double age)
        {
            var six = new double[6];
            Array.Copy(five, six, 5);
            six[5] = age;
            return six;
        }

        private static double Moved(HeadFace face)
        {
            double sum = 0;
            foreach (float o in face.Expressions.Offsets) sum += Math.Abs(o);
            return sum;
        }

        [Test]
        public void TheGainDrawsTheSituationStronger_AndOneIsThePages()
        {
            FaceRecord record = FaceStudio.Record(Data, FaceStudio.ExpressionSitters()[0]);
            HeadGeometry g = HeadGeometries.Build(Data, record, false, 0.1, false);
            foreach (FaceStudio.Pose pose in FaceStudio.Expressions())
            {
                if (pose.Name != "fury" && pose.Name != "fear" && pose.Name != "shout" && pose.Name != "pain") continue;
                var page = new HeadFace(g, Data.Skull, 3, blinks: false);
                var ours = new HeadFace(g, Data.Skull, 3, blinks: false) { Gain = HeadRenderer.ExpressionGain };
                var same = new HeadFace(g, Data.Skull, 3, blinks: false) { Gain = 1 };
                FaceExprFrame frame = pose.Frame();
                for (int k = 0; k < 90; k++) { page.Step(1 / 60.0, frame); ours.Step(1 / 60.0, frame); same.Step(1 / 60.0, frame); }
                Assert.Greater(Moved(page), 0, pose.Name + " moves the page's head");
                Assert.Greater(Moved(ours), Moved(page) * (pose.Name == "pain" ? 1.05 : 1.2), pose.Name + " is drawn stronger (pain: the wince's jaw and brow are the rig's, not gained)");
                CollectionAssert.AreEqual(page.Expressions.Offsets, same.Expressions.Offsets, pose.Name + ": a gain of 1 is the page's");
            }
        }

        [Test]
        public void ShoutAndPainOpenTheMouth_CalmLeavesItShut()
        {
            FaceRecord record = FaceStudio.Record(Data, FaceStudio.ExpressionSitters()[1]);
            HeadGeometry g = HeadGeometries.Build(Data, record, false, 0.1, false);
            foreach (FaceStudio.Pose pose in FaceStudio.Expressions())
            {
                var face = new HeadFace(g, Data.Skull, 5, blinks: false) { Gain = HeadRenderer.ExpressionGain };
                for (int k = 0; k < 90; k++) face.Step(1 / 60.0, pose.Frame());
                double parted = face.Expressions.Parted() / face.Expressions.LipRest;
                if (pose.Name == "shout" || pose.Name == "pain" || pose.Name == "dead") Assert.Greater(parted, 0.5, pose.Name + " parts the lips");
                if (pose.Name == "neutral") Assert.Less(parted, 0.05, "calm keeps them shut");
                if (pose.Name == "blink" || pose.Name == "dead") Assert.Greater(face.Rig.ShaderLid, 0.95, pose.Name + " shuts the lids");
            }
        }

        [Test]
        public void TheDrawnHeadCarriesItsBruiseAndFlush_OverItsOwnSkin()
        {
            var material = new Material(Shader.Find("Hacs/Face"));
            var heads = new HeadRenderer(material, material);
            FaceStudio.Subject sitter = FaceStudio.ExpressionSitters()[0];
            FaceRecord record = FaceStudio.Record(Data, sitter);
            FaceStudio.Pose bruised = Array.Find(FaceStudio.Expressions(), p => p.Name == "bruised");
            FaceStudio.Pose effort = Array.Find(FaceStudio.Expressions(), p => p.Name == "effort");
            using (HeadRenderer.StudioHead head = heads.Studio(record, false, 0.1))
            {
                Assert.IsNotNull(head, "the face data is there");
                Color skin = head.Block.GetColor("_Color");
                head.Settle(bruised.Frame());
                Assert.AreEqual(FaceTables.BruiseShare, head.Block.GetFloat("_Bruise"), 1e-3, "the bruise is the damage times its share");
                Color now = head.Block.GetColor("_Color");
                Assert.AreEqual(skin.r, now.r, 1e-6, "the skin's own colour is kept: the bruise is blotches, not the whole face");
                head.Settle(effort.Frame(), 4);
                Assert.Greater(head.Block.GetFloat("_Flush"), 0.6, "spent, he is flushed");
            }
            UnityEngine.Object.DestroyImmediate(material);
        }
    }
}
