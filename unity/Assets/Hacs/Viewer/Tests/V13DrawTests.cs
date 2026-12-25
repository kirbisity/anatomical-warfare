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
                // (the sRGB colour set, GetColor; _Neutral is now the linear neutral, D61: the atlas's own neutral is the data's)
                float neutral = (float)Data.Neutral;
                Color tone = b.Block.GetColor("_Color");
                Assert.AreEqual(0xb0 / 255f, tone.r * neutral, 0.005, "red");
                Assert.AreEqual(0x6c / 255f, tone.g * neutral, 0.005, "green");
                Assert.AreEqual(0x48 / 255f, tone.b * neutral, 0.005, "blue");
                Assert.AreNotEqual(a.Block.GetColor("_Color"), tone, "the untinted head keeps the cast's skin");
                // the same photo's maps (its shading): only the tone changes
                Assert.AreEqual(a.Block.GetTexture("_MainTex"), b.Block.GetTexture("_MainTex"));
                Assert.AreEqual(a.Block.GetTexture("_Fine"), b.Block.GetTexture("_Fine"));
                // the hair's tint is worked against the tinted tone: the painted hair is the same black on both (D61: in linear, against the _Color the shader gets)
                Vector4 ta = a.Block.GetVector("_HairTint"), tb = b.Block.GetVector("_HairTint");
                Vector4 sa = a.Block.GetVector("_Color"), sb = b.Block.GetVector("_Color");
                Assert.AreEqual(ta.x * sa.x, tb.x * sb.x, 1e-4, "the hair's red the same");
                Assert.AreEqual(ta.z * sa.z, tb.z * sb.z, 1e-4, "the hair's blue the same");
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

        // ---- the face colour down the neck

        private static float[] Column(params double[] along)
        {
            var p = new float[along.Length * 3];
            for (int v = 0; v < along.Length; v++) { p[v * 3] = 0.03f; p[v * 3 + 1] = (float)(1.5 + along[v]); p[v * 3 + 2] = 0; }
            return p;
        }

        [Test]
        public void TheNecksColourFadesFromTheJaw_OverTwoThirdsOfABareNeck()
        {
            // the neck 0.25 m to the head's centre, the jaw 0.8 head radii below it: 0.17 up the neck
            D3 neck = new D3(0, 1.5, 0), head = new D3(0, 1.75, 0);
            float[] fade = NeckTint.Fade(Column(-0.05, 0, 0.05, 0.1, 0.15, 0.17, 0.22), neck, head, 0.1, null);
            Assert.AreEqual(0, fade[0], 1e-6, "below the neck: none");
            Assert.AreEqual(0, fade[1], 1e-6, "the neck's foot: none");
            Assert.AreEqual(1, fade[5], 1e-6, "the jaw: all of it");
            Assert.AreEqual(1, fade[6], 1e-6, "under the head: all of it");
            double jaw = 0.25 - NeckTint.JawBelowCentre * 0.1, end = jaw * (1 - NeckTint.BareShare);
            Assert.AreEqual(0, NeckTint.Fade(Column(end - 0.001), neck, head, 0.1, null)[0], 1e-3, "faded out two thirds of the way down");
            Assert.Greater(fade[3], 0.2f, "half way up: part of it");
            Assert.Less(fade[3], 0.8f, "no hard line");
            for (int v = 1; v < fade.Length; v++) Assert.GreaterOrEqual(fade[v], fade[v - 1], "rising up the neck");
        }

        [Test]
        public void ACollarEndsTheFade_AndOnlySkinIsTinted()
        {
            D3 neck = new D3(0, 1.5, 0), head = new D3(0, 1.75, 0);
            // skin at 0.05, 0.1, 0.12, 0.17; a collar's edge at 0.11 beside the neck; a pauldron far out at 0.15 is not a collar
            float[] p = Column(0.05, 0.1, 0.12, 0.17, 0.11, 0.15);
            p[5 * 3] = 0.3f;
            var skin = new[] { true, true, true, true, false, false };
            float[] fade = NeckTint.Fade(p, neck, head, 0.1, skin);
            Assert.AreEqual(0, fade[0], 1e-6, "under the collar: none");
            Assert.AreEqual(0, fade[1], 1e-6, "under the collar: none");
            Assert.Greater(fade[2], 0f, "above the collar: some");
            Assert.Less(fade[2], 0.5f, "just above it: little");
            Assert.AreEqual(1, fade[3], 1e-6, "the jaw");
            Assert.AreEqual(0, fade[4], 1e-6, "the collar itself is cloth, never tinted");
            // the armour's paint: skin taken to the face colour by the fade, the cloth left
            var skinTone = new Color32(0xc0, 0x90, 0x70, 255);
            var colours = new float[6 * 3];
            for (int k = 0; k < colours.Length; k++) colours[k] = 0.5f;
            NeckTint.Paint(colours, fade, skin, skinTone, GuanYu);
            Assert.AreEqual(0.5f * 0xb0 / (float)0xc0, colours[3 * 3], 1e-4, "the jaw's red, all the way to the face colour's");
            Assert.AreEqual(0.5f, colours[0], 1e-6, "under the collar unchanged");
            Assert.AreEqual(0.5f, colours[4 * 3 + 1], 1e-6, "the collar unchanged");
            // the bare body's tint: 1 where no fade, the face over the skin at the jaw; none without a face colour
            float[] tint = NeckTint.Tint(fade, skinTone, GuanYu);
            Assert.AreEqual(1f, tint[0], 1e-6);
            Assert.AreEqual(0x6c / (float)0x90, tint[3 * 3 + 1], 1e-4);
            Assert.IsNull(NeckTint.Tint(fade, skinTone, 0));
        }

        [Test]
        public void TheNeckRunsFromTheNeckPointUpToTheHead_OnARealBody()
        {
            string viewer = Path.Combine(Application.dataPath, "Hacs", "Viewer");
            var source = RecordedJsFrames.FromFile(Path.Combine(viewer, "Replays", "duel.bytes"));
            BodyRecord body = source.Fighter(0).Body;
            BaseRig rig = body.Base != null ? BaseRig.Shared()?[body.Has(BodyRecord.Female) ? 1 : 0] : null;
            D3 neck = BodyRenderer.NeckPoints(body, rig, out D3 head);
            double length = D3.Length(D3.Sub(head, neck));
            Assert.Greater(head.Y, neck.Y, "the head above the neck");
            Assert.Greater(length, 0.12, "a neck's length to the head's centre");
            Assert.Less(length, 0.4);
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
                var material = new Material(Shader.Find("Hacs/Showcase/Horse"));
                var tack = new HorseTackRenderer(baked, Shader.Find("Hacs/Armour"));
                new HorseRenderer(material, tack).Build(source);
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
        /// His left on the real head, in the sim's own frame: facing +x his left is +z (HrplEra.HeadSide, Yaw.Rotate: ahead (cos, 0, -sin), left (sin, 0, cos)),
        /// which is ahead x up, the right-handed frame's right. The atlas's half <see cref="FaceRig.HisLeftU"/> names lies there.
        /// </summary>
        [Test]
        public void HisLeftIsTheAtlasHalfTheShaderIsGiven_InTheSimsFrame()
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
            Vector3 left = Vector3.Cross(forward, Vector3.up);
            Assert.Greater(Vector3.Dot(side, left), 0.3 * g.Radius, "the named half is on the sim's left");
            Assert.Less(Vector3.Dot(other, left), -0.3 * g.Radius, "the other half on its right");
        }

        /// <summary>
        /// (hub 2026-12-13) HeadSide is his own side in the sim's frame, the side his l-segments are on. The struck half of the atlas, put on his head's bone as
        /// the renderer puts it (the JS head's x, y, z along the bone frame's X, Y, Z), lies toward his left shoulder (P.LShoulder), not his right.
        /// </summary>
        [Test]
        public void TheStruckHalfLiesBesideHisLeftArm()
        {
            FaceRecord record = FaceStudio.Record(Data, FaceStudio.ExpressionSitters()[0]);
            HeadGeometry g = HeadGeometries.Build(Data, record, false, 0.1, false, drawn: true);
            double SideZ(double u)
            {
                double z = 0;
                int count = 0;
                for (int v = 0; v < g.SkullVertices; v++)
                {
                    double du = g.Uvs[v * 2] - u, dv = (1 - g.Uvs[v * 2 + 1]) - PhotoHead.EyeRowAt;
                    if (du * du + dv * dv > 0.03 * 0.03) continue;
                    z += g.Positions[v * 3 + 2];
                    count++;
                }
                Assert.Greater(count, 0);
                return z / count;
            }
            double struckZ = SideZ(0.5 + 0.1 * FaceRig.HisLeftU), otherZ = SideZ(0.5 - 0.1 * FaceRig.HisLeftU);
            Assert.AreEqual(-Math.Sign(otherZ), Math.Sign(struckZ), "the two halves on either side of the head");
            var source = RecordedJsFrames.FromFile(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Replays", "duel.bytes"));
            BodyRecord body = source.Fighter(0).Body;
            D3[] points = Rig.BindPoints(body);
            var frames = new BoneFrame[Rig.BoneCount];
            new Rig(body).BoneFrames(points, frames);
            D3 headZ = frames[Rig.Head].Z;
            D3 towardLeft = D3.Sub(points[Hacs.Sim.P.LShoulder], points[Hacs.Sim.P.RShoulder]);
            Assert.Greater(Math.Sign(struckZ) * D3.Dot(headZ, towardLeft), 0, "the struck half lies toward his left shoulder");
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
