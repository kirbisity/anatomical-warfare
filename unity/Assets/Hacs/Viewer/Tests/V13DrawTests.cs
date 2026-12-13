using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// HRPL v13 (K-ERA) on the drawing side (mac/v13-draw): a face colour tints the photo head's tone (Guan Yu's red-brown), a rider before the stirrup has no
    /// irons or leathers, a caparison of 0 draws none (255 keeps the derive), the bruise goes to the struck side (his own left and right, on the real head's
    /// atlas, through the z flip), and a man out has shut lids (knocked out) or half-open eyes and a slack jaw (dead).
    /// </summary>
    public class V13DrawTests
    {
        private static FaceData _data;
        private static FaceData Data => _data ??= FaceData.Load(File.ReadAllBytes(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Resources", "hacs-faces.bytes")));
        private const uint GuanYu = 0xffb06c48;

        // ---- the face colour

        [Test]
        public void AFaceColourIsTheTone_NoneKeepsTheCastsSkin()
        {
            var skin = new Color32(0xc0, 0x8a, 0x60, 255);
            Assert.AreEqual(skin, FaceTint.Tone(skin, 0), "0: the cast's skin");
            Assert.AreEqual(new Color32(0xb0, 0x6c, 0x48, 255), FaceTint.Tone(skin, GuanYu), "Guan Yu's red-brown");
            var info = new FighterInfo { FaceColor = GuanYu };
            var face = new FaceRecord { Cast = new FaceCast { Skin = skin } };
            FaceTint.Apply(info, face);
            Assert.AreEqual(GuanYu, face.Cast.FaceColor, "the adapter carries the reader's FighterInfo.FaceColor onto the cast");
            Assert.AreEqual(new Color32(0xb0, 0x6c, 0x48, 255), face.Cast.Tone);
            FaceTint.Apply(info, new FaceRecord());
        }

        [Test]
        public void GuanYusHeadIsDrawnInHisFaceColour_TheHairStillBlack_ThePhotoKept()
        {
            var material = new Material(Shader.Find("Hacs/Face"));
            var heads = new HeadRenderer(material, material);
            FaceRecord plain = FaceStudio.Record(Data, FaceStudio.GuanYu(0)), tinted = FaceStudio.Record(Data, FaceStudio.GuanYu());
            Assert.AreEqual(GuanYu, tinted.Cast.FaceColor);
            using (HeadRenderer.StudioHead a = heads.Studio(plain, false, 0.1))
            using (HeadRenderer.StudioHead b = heads.Studio(tinted, false, 0.1))
            {
                float neutral = b.Block.GetFloat("_Neutral");
                Color tone = b.Block.GetColor("_Color");
                Assert.AreEqual(0xb0 / 255f, tone.r * neutral, 0.005, "red");
                Assert.AreEqual(0x6c / 255f, tone.g * neutral, 0.005, "green");
                Assert.AreEqual(0x48 / 255f, tone.b * neutral, 0.005, "blue");
                Assert.AreNotEqual(a.Block.GetColor("_Color"), tone, "the untinted head keeps the cast's skin");
                // the same photo's maps (its shading): only the tone changes
                Assert.AreEqual(a.Block.GetTexture("_MainTex"), b.Block.GetTexture("_MainTex"));
                Assert.AreEqual(a.Block.GetTexture("_Fine"), b.Block.GetTexture("_Fine"));
                // the hair's tint is worked against the tinted tone: the painted hair is the same black on both
                Vector4 ta = a.Block.GetVector("_HairTint"), tb = b.Block.GetVector("_HairTint");
                Color sa = a.Block.GetColor("_Color");
                Assert.AreEqual(ta.x * sa.r, tb.x * tone.r, 0.003, "the hair's red the same");
                Assert.AreEqual(ta.z * sa.b, tb.z * tone.b, 0.003, "the hair's blue the same");
            }
            UnityEngine.Object.DestroyImmediate(material);
        }

        [Test]
        public void ACrowdHeadsPaintTakesTheFaceColourToo()
        {
            FaceRecord record = FaceStudio.Record(Data, FaceStudio.GuanYu());
            var uvs = new[] { 0.5, 0.55, 0.45, 0.6 };
            float[] tinted = HeadPaint.FromFace(Data, record.Cast, uvs, null);
            record.Cast.FaceColor = 0;
            float[] plain = HeadPaint.FromFace(Data, record.Cast, uvs, null);
            Color32 skin = record.Cast.Skin;
            for (int v = 0; v < 2; v++)
                Assert.AreEqual(plain[v * 3] * (0xb0 / (double)skin.r), tinted[v * 3], 0.02, "the red channel scaled from the skin's to the face colour's");
        }

        // ---- the horse's tack

        [Test]
        public void NoStirrupsLeavesOutTheIronsAndLeathers_OnlyThem()
        {
            for (int part = 0; part < TackFile.Parts.Length; part++)
            {
                bool stirrup = part == TackFile.StirrupRing || part == TackFile.StirrupTread || part == TackFile.StirrupLeather;
                Assert.IsTrue(HorseTackRenderer.DrawsPart(part, true), TackFile.Parts[part] + " with stirrups");
                Assert.AreEqual(!stirrup, HorseTackRenderer.DrawsPart(part, false), TackFile.Parts[part] + " without");
            }
        }

        [Test]
        public void ARiderWithoutStirrupsHasAHorseLookWithoutThem()
        {
            string viewer = Path.Combine(Application.dataPath, "Hacs", "Viewer");
            var baked = TackFile.FromBytes(File.ReadAllBytes(Path.Combine(viewer, "Resources", "hacs-horsetack.bytes")));
            int Vertices(bool stirrups)
            {
                var source = RecordedJsFrames.FromFile(Path.Combine(viewer, "Replays", "mounted.bytes"));
                for (int i = 0; i < source.FighterCount; i++) if (source.Fighter(i).Horse != null) source.Fighter(i).Horse.Stirrups = stirrups;
                var tack = new HorseTackRenderer(baked, null);
                new HorseRenderer(null, tack).Build(source);
                Assert.AreEqual(2, tack.LookCount);
                return tack.Vertices;
            }
            int with = Vertices(true), without = Vertices(false);
            int stirrupVertices = 0;
            var first = RecordedJsFrames.FromFile(Path.Combine(viewer, "Replays", "mounted.bytes"));
            var probe = new HorseTackRenderer(baked, null);
            for (int i = 0; i < first.FighterCount; i++)
            {
                TackModel model = first.Fighter(i).Horse != null ? probe.ModelOf(first.Fighter(i).Horse) : null;
                if (model == null) continue;
                foreach (TackPiece p in model.Pieces) if (!HorseTackRenderer.DrawsPart(p.Part, false)) stirrupVertices += 2 * p.Vertices;
            }
            Assert.Greater(stirrupVertices, 0, "the pilot horses have stirrups to leave out");
            Assert.AreEqual(with - stirrupVertices, without, "the irons and leathers (two a side) left out, nothing else");
        }

        [Test]
        public void ACaparisonOfNoneIsNone_UnsetKeepsTheDerive()
        {
            // an even seed on a bare destrier is caparisoned when the data says nothing (horseview.js horseCaparison)
            Assert.IsTrue(HorseCoats.Caparison(255, "destrier", "bare", 2), "255: the derive");
            Assert.IsFalse(HorseCoats.Caparison(255, "destrier", "bare", 3), "255: the derive (odd seed)");
            Assert.IsFalse(HorseCoats.Caparison(0, "destrier", "bare", 2), "0: none, whatever the derive");
            Assert.IsTrue(HorseCoats.Caparison(1, "steppe", "bare", 3), "1: one");
            Assert.AreEqual(255, new HorseInfo().Caparison, "the reader's default is unset");
        }

        // ---- the bruise's side

        [Test]
        public void TheBruiseSideMapsHisLeftAndRight_FrontCentred_NoneSeeded()
        {
            Assert.AreEqual(0f, FaceRig.ShaderBruiseSide(0), "none: the seeded side");
            Assert.AreEqual(FaceRig.HisLeftU, FaceRig.ShaderBruiseSide(1), "his left");
            Assert.AreEqual(-FaceRig.HisLeftU, FaceRig.ShaderBruiseSide(2), "his right, the other half");
            Assert.AreEqual(2f, FaceRig.ShaderBruiseSide(3), "the front");
            // the rig keeps the last blow's side while a frame says none
            var rig = new FaceRig(1, blinks: false);
            rig.Update(1 / 60.0, new FaceExprFrame { HeadSide = 2 });
            rig.Update(1 / 60.0, new FaceExprFrame { HeadSide = 0 });
            Assert.AreEqual(2, rig.BruiseSide);
            rig.Snap(new FaceExprFrame { HeadSide = 1 });
            Assert.AreEqual(1, rig.BruiseSide);
        }

        /// <summary>
        /// His left on the real head: the atlas's half <see cref="FaceRig.HisLeftU"/> names lies on his left both in the JS's right-handed frame and in Unity's
        /// left-handed one after the mesh's z flip (the head drawn as the JS draws it, not mirrored).
        /// </summary>
        [Test]
        public void HisLeftIsTheAtlasHalfTheShaderIsGiven_BeforeAndAfterTheZFlip()
        {
            FaceRecord record = FaceStudio.Record(Data, FaceStudio.ExpressionSitters()[0]);
            HeadGeometry g = HeadGeometries.Build(Data, record, false, 0.1, false, drawn: true);
            Vector3 Js(int v) => new Vector3((float)g.Positions[v * 3], (float)g.Positions[v * 3 + 1], (float)g.Positions[v * 3 + 2]);
            int Nearest(double u, double row)
            {
                int best = -1;
                double d = double.MaxValue;
                for (int v = 0; v < g.SkullVertices; v++)
                {
                    double du = g.Uvs[v * 2] - u, dv = (1 - g.Uvs[v * 2 + 1]) - row, e = du * du + dv * dv;
                    if (e < d) { d = e; best = v; }
                }
                return best;
            }
            Vector3 centre = Vector3.zero;
            for (int v = 0; v < g.SkullVertices; v++) centre += Js(v);
            centre /= g.SkullVertices;
            Vector3 nose = Js(Nearest(0.5, 0.6)) - centre;
            Vector3 forward = new Vector3(nose.x, 0, nose.z).normalized;
            Vector3 side = Js(Nearest(0.5 + 0.12 * FaceRig.HisLeftU, PhotoHead.EyeRowAt)) - centre;
            Vector3 other = Js(Nearest(0.5 - 0.12 * FaceRig.HisLeftU, PhotoHead.EyeRowAt)) - centre;
            // the JS: right-handed, his left is up x forward
            Vector3 leftJs = Vector3.Cross(Vector3.up, forward);
            Assert.Greater(Vector3.Dot(side, leftJs), 0.3 * g.Radius, "the JS: the named half is his left");
            Assert.Less(Vector3.Dot(other, leftJs), -0.3 * g.Radius, "the JS: the other half his right");
            // Unity: z negated, left-handed, his left is forward x up
            Vector3 Flip(Vector3 p) => new Vector3(p.x, p.y, -p.z);
            Vector3 leftUnity = Vector3.Cross(Flip(forward), Vector3.up);
            Assert.Greater(Vector3.Dot(Flip(side), leftUnity), 0.3 * g.Radius, "Unity: still his left after the z flip");
        }

        [Test]
        public void TheDrawnHeadCarriesTheBruisesSide()
        {
            var material = new Material(Shader.Find("Hacs/Face"));
            var heads = new HeadRenderer(material, material);
            FaceStudio.Pose[] poses = FaceStudio.Expressions();
            using (HeadRenderer.StudioHead head = heads.Studio(FaceStudio.Record(Data, FaceStudio.GuanYu()), false, 0.1))
            {
                head.Settle(Array.Find(poses, p => p.Name == "bruised-left").Frame(), 0.2);
                Assert.AreEqual(FaceRig.HisLeftU, head.Block.GetFloat("_BruiseSide"));
                head.Settle(Array.Find(poses, p => p.Name == "bruised-right").Frame(), 0.2);
                Assert.AreEqual(-FaceRig.HisLeftU, head.Block.GetFloat("_BruiseSide"));
                Assert.Greater(head.Block.GetFloat("_Bruise"), 0.5f);
            }
            UnityEngine.Object.DestroyImmediate(material);
        }

        // ---- out

        private static HeadFace Settled(int outKind, bool blinks, double seconds = 6)
        {
            FaceRecord record = FaceStudio.Record(Data, FaceStudio.ExpressionSitters()[0]);
            HeadGeometry g = HeadGeometries.Build(Data, record, false, 0.1, false, drawn: true);
            var face = new HeadFace(g, Data.Skull, 4, blinks);
            var frame = new FaceExprFrame { Lid = 0, Mouth = 0, Out = outKind };
            frame.Weights[0] = outKind != 0 ? 0.6 : 0;
            for (int k = 0; k < seconds * 60; k++) face.Step(1 / 60.0, frame);
            return face;
        }

        [Test]
        public void KnockedOutShutsTheLids_AndNoBlinkOpensThem()
        {
            HeadFace face = Settled(1, blinks: true);
            Assert.Greater(face.Rig.ShaderLid, 0.97, "knocked out: lids shut");
            Assert.IsFalse(face.Rig.Blinking);
            Assert.AreEqual(1, face.Rig.Out);
            var mix = new double[HeadExpressions.Slots];
            var frame = new FaceExprFrame { Out = 1 };
            frame.Weights[0] = 0.6;
            face.Rig.Mix(frame, mix);
            for (int c = 0; c < 10; c++) Assert.AreEqual(0, mix[c], 1e-12, "no expression left: channel " + c);
        }

        [Test]
        public void DeadHasHalfOpenEyes_AndASlackJaw()
        {
            HeadFace dead = Settled(2, blinks: true), knocked = Settled(1, blinks: false), live = Settled(0, blinks: false);
            Assert.AreEqual(FaceRig.DeadLid, dead.Rig.ShaderLid, 0.02, "half-open eyes");
            Assert.Greater(dead.Rig.JawOpen, knocked.Rig.JawOpen + 0.05, "the jaw slacker than a knocked-out man's");
            Assert.Greater(dead.Expressions.Mouth().Jaw, live.Expressions.Mouth().Jaw, "the jaw dropped against a live man's");
            Assert.Less(live.Rig.ShaderLid, 0.3, "a live man's eyes open");
        }

        [Test]
        public void AV12FrameIsAsBefore()
        {
            var frame = new FaceExprFrame();
            frame.SetEra(default);
            Assert.AreEqual(0, frame.HeadSide);
            Assert.AreEqual(0, frame.Out);
            frame.SetEra(new EraExpr(EraExpr.SideFront, EraExpr.OutDead));
            Assert.AreEqual(3, frame.HeadSide);
            Assert.AreEqual(2, frame.Out);
        }
    }
}
