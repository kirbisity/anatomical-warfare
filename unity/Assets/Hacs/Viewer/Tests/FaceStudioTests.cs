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

        private static HeadFace Posed(HeadGeometry g, FaceStudio.Pose pose, double? gain)
        {
            HeadFace face = HeadRenderer.Gained(new HeadFace(g, Data.Skull, 3, blinks: false), gain);
            for (int k = 0; k < 90; k++) face.Step(1 / 60.0, pose.Frame());
            return face;
        }

        [Test]
        public void TheLipsAndFearsInnerBrowAreGainedLess_TheRestAsTheWhole()
        {
            FaceRecord record = FaceStudio.Record(Data, FaceStudio.ExpressionSitters()[0]);
            HeadGeometry g = HeadGeometries.Build(Data, record, false, 0.1, false, drawn: true);
            FaceStudio.Pose Named(string name) => Array.Find(FaceStudio.Expressions(), p => p.Name == name);
            Assert.Less(HeadRenderer.LipGain, HeadRenderer.ExpressionGain);
            Assert.Less(HeadRenderer.FearBrowGain, HeadRenderer.ExpressionGain);
            foreach (string name in new[] { "fury", "pain" })
            {
                HeadFace page = Posed(g, Named(name), 1), whole = Posed(g, Named(name), HeadRenderer.ExpressionGain), drawn = Posed(g, Named(name), null);
                // the lips' own pulls: the upper lip's rise and the lower lip's drop off the teeth
                double Lips(HeadFace f) => f.Expressions.Mouth().Upper + f.Expressions.Mouth().Lower;
                Assert.Less(Lips(drawn), Lips(whole) - 1e-6, name + ": the lips are drawn less than at the whole gain");
                Assert.Greater(Lips(drawn), Lips(page) + 1e-6, name + ": and more than the page's");
                Assert.AreEqual(whole.Expressions.Mouth().Jaw, drawn.Expressions.Mouth().Jaw, 1e-9, name + ": the jaw keeps the whole gain");
            }
            HeadFace fearPage = Posed(g, Named("fear"), 1), fearWhole = Posed(g, Named("fear"), HeadRenderer.ExpressionGain), fearDrawn = Posed(g, Named("fear"), null);
            Assert.Less(Moved(fearDrawn), Moved(fearWhole), "fear's inner brow is raised less than at the whole gain");
            Assert.Greater(Moved(fearDrawn), Moved(fearPage), "fear is still drawn stronger than the page's");
            // a gain of 1 everywhere is the page's to the bit
            foreach (FaceStudio.Pose pose in FaceStudio.Expressions())
            {
                var plain = new HeadFace(g, Data.Skull, 3, blinks: false);
                for (int k = 0; k < 90; k++) plain.Step(1 / 60.0, pose.Frame());
                CollectionAssert.AreEqual(plain.Expressions.Offsets, Posed(g, pose, 1).Expressions.Offsets, pose.Name);
            }
        }

        [Test]
        public void AHeavyFaceIsWidestAtTheJawsAngle_NotAShelfAtMouthHeight()
        {
            MorphWeights heavy = FaceMorph.Weights(false, Append(FaceStudio.BuildInputs("F4", false), 30));
            double Push(bool drawn, double y)
            {
                double most = 0;
                for (double x = -0.4; x <= 0.9; x += 0.05)
                    for (double z = 0.3; z <= 0.95; z += 0.05)
                    {
                        double ox, oy, oz;
                        if (drawn) FaceMorph.HeadPointDrawn(x, y, z, heavy, out ox, out oy, out oz);
                        else FaceMorph.HeadPoint(x, y, z, heavy, out ox, out oy, out oz);
                        most = Math.Max(most, oz - z);
                    }
                return most;
            }
            // the page's shelf: the cheek pushed out sideways at mouth height (y -0.45)
            Assert.Less(Push(true, -0.45), Push(false, -0.45) * 0.6, "the sideways push at mouth height is cut by 40% or more");
            Assert.Greater(Push(true, -0.75), Push(true, -0.45), "the drawn face is widest at the jaw's angle, below the mouth");
            FaceMorph.HeadPoint(0.15, -0.85, 0, heavy, out _, out double pageY, out _);
            FaceMorph.HeadPointDrawn(0.15, -0.85, 0, heavy, out _, out double drawnY, out _);
            Assert.Less(drawnY, pageY, "fuller under the chin");
            // an old face sags at the jowls and hoods its lids; a young ordinary face is the page's at the cheek
            MorphWeights young = FaceMorph.Weights(false, Append(FaceStudio.BuildInputs("N", false), 30));
            MorphWeights aged = FaceMorph.Weights(false, Append(FaceStudio.BuildInputs("N", false), 75));
            FaceMorph.HeadPointDrawn(0.2, -0.8, 0.5, young, out _, out double youngJowl, out _);
            FaceMorph.HeadPointDrawn(0.2, -0.8, 0.5, aged, out _, out double agedJowl, out _);
            Assert.Less(agedJowl, youngJowl - 0.005, "the jowls sag at 75");
            FaceMorph.HeadPoint(0.7, -0.45, 0.5, young, out double px, out double py, out double pz);
            FaceMorph.HeadPointDrawn(0.7, -0.45, 0.5, young, out double qx, out double qy, out double qz);
            Assert.AreEqual(px, qx, 1e-9); Assert.AreEqual(py, qy, 1e-9); Assert.AreEqual(pz, qz, 1e-9);
        }

        [Test]
        public void HairGreysToANeutralWhite_AndPaintsLighterThanTheSkin()
        {
            var black = new Color32(0x12, 0x0d, 0x0a, 255);
            Assert.AreEqual(((Color)black).r, HeadRenderer.HairAt(black, 30).r, 1e-6, "no grey at 30");
            Color old = HeadRenderer.HairAt(black, 75);
            Assert.Greater(old.r, 0.6f, "most of the way to white at 75");
            Assert.AreEqual(0, HeadRenderer.HairGrey(35), 1e-9, "no grey hairs at 35");
            Assert.Greater(HeadRenderer.HairGrey(55), 0.3, "salt and pepper at 55");
            Assert.Less(Math.Abs(old.r - old.b), 0.05f, "a neutral grey, not a yellow blond");
            var material = new Material(Shader.Find("Hacs/Face"));
            var heads = new HeadRenderer(material, material);
            var sitter = new FaceStudio.Subject { FaceId = "german-m2", Age = 75 };
            FaceRecord record = FaceStudio.Record(Data, sitter);
            using (HeadRenderer.StudioHead head = heads.Studio(record, false, 0.1))
            {
                // the painted hair is the tint times the atlas's neutral times the skin over the neutral: the hair at his age, channel by channel
                // (D61: in linear, the hair's linear value, against the _Color the shader gets: GetVector, not the sRGB GetColor gives back)
                Vector4 tint = head.Block.GetVector("_HairTint");
                Vector4 skin = head.Block.GetVector("_Color");
                float neutral = head.Block.GetFloat("_Neutral");
                Color want = LookColor.ToLinear(record.Cast.Paint);
                Assert.AreEqual(want.r, tint.x * neutral * skin.x, 0.004, "red");
                Assert.AreEqual(want.g, tint.y * neutral * skin.y, 0.004, "green");
                Assert.AreEqual(want.b, tint.z * neutral * skin.z, 0.004, "blue");
                // the grey hairs are the neutral grey white, lighter than his skin and all
                Vector4 grey = head.Block.GetVector("_GreyTint");
                Assert.AreEqual(LookColor.ToLinear(HeadRenderer.AgeGrey.r), grey.x * neutral * skin.x, 0.004, "grey red");
                Assert.AreEqual(LookColor.ToLinear(HeadRenderer.AgeGrey.b), grey.z * neutral * skin.z, 0.004, "grey blue");
                Assert.AreEqual(HeadRenderer.HairGrey(75), head.Block.GetFloat("_HairGrey"), 1e-6, "nearly all grey at 75");
                Assert.AreEqual(75f, head.Block.GetFloat("_Age"), 1e-6);
            }
            UnityEngine.Object.DestroyImmediate(material);
        }

        [Test]
        public void TheSculptedEarIsAboutAHundredAndFiftyTriangles_StandingOffTheHeadsSide_FacingOut()
        {
            FaceRecord record = FaceStudio.Record(Data, FaceStudio.ExpressionSitters()[0]);
            HeadGeometry g = HeadGeometries.Build(Data, record, false, 0.1, false, drawn: true);
            Assert.AreEqual(g.SkullVertices + 2 * HeadGeometries.SculptedEarVertices, g.Vertices);
            Assert.AreEqual(2 * 154 * 3, g.Ears.Length, "154 triangles an ear");
            for (int e = 0; e < 2; e++)
            {
                int at = g.SkullVertices + e * HeadGeometries.SculptedEarVertices;
                double side = Math.Sign(g.Positions[(at + HeadGeometries.EarSegments) * 3 + 2]);
                double least = double.MaxValue, most = double.MinValue;
                int outward = 0;
                for (int k = 0; k < HeadGeometries.SculptedEarVertices; k++)
                {
                    double z = g.Positions[(at + k) * 3 + 2] * side;
                    least = Math.Min(least, z);
                    most = Math.Max(most, z);
                    if (k < 5 * HeadGeometries.EarSegments && g.Normals[(at + k) * 3 + 2] * side > 0) outward++;
                }
                Assert.Greater(most - least, 0.01, "the ear stands off the head (more than a centimetre at a 10 cm head)");
                Assert.Greater(outward, 4 * HeadGeometries.EarSegments, "its front faces out from the head");
                Assert.AreNotEqual(Math.Sign(g.Positions[(g.SkullVertices + HeadGeometries.EarSegments) * 3 + 2]),
                    Math.Sign(g.Positions[(g.SkullVertices + HeadGeometries.SculptedEarVertices + HeadGeometries.EarSegments) * 3 + 2]), "one ear each side");
            }
        }

        [Test]
        public void TheJurchenSitterWearsTheRostersBlackHair()
        {
            FaceStudio.Subject jurchen = Array.Find(FaceStudio.NeutralSpread(), s => s.FaceId == "jurchen-m4");
            FaceRecord record = FaceStudio.Record(Data, jurchen);
            Assert.AreEqual(new Color32(0x12, 0x0d, 0x0a, 255), record.Cast.Paint);
        }

        [Test]
        public void TheEarSitsOnTheHeadInFront_AndOpensBackAtFifteenToTwentyFiveDegrees()
        {
            // (owner 2026-12-13: from the front only a slim edge of helix, the concha facing forward and out)
            FaceRecord record = FaceStudio.Record(Data, FaceStudio.ExpressionSitters()[0]);
            HeadGeometry g = HeadGeometries.Build(Data, record, false, 0.1, false, drawn: true);
            int n = HeadGeometries.EarSegments;
            for (int e = 0; e < 2; e++)
            {
                int at = g.SkullVertices + e * HeadGeometries.SculptedEarVertices;
                double side = Math.Sign(g.Positions[(at + n) * 3 + 2]);
                int back = at, front = at;
                for (int k = 0; k < n; k++)
                {
                    if (g.Positions[(at + k) * 3] < g.Positions[back * 3]) back = at + k;
                    if (g.Positions[(at + k) * 3] > g.Positions[front * 3]) front = at + k;
                }
                double root = double.MaxValue;
                for (int k = 5 * n + 1; k < HeadGeometries.SculptedEarVertices; k++) root = Math.Min(root, g.Positions[(at + k) * 3 + 2] * side);
                double zBack = g.Positions[back * 3 + 2] * side, zFront = g.Positions[front * 3 + 2] * side;
                double angle = Math.Atan2(zBack - zFront, g.Positions[front * 3] - g.Positions[back * 3]) * 180 / Math.PI;
                Assert.That(angle, Is.InRange(12.0, 30.0), "the shell opens back from its front at about 20 degrees");
                Assert.Less(zFront - root, 0.007, "its front sits on the head (under 7 mm off the root at a 10 cm head)");
                Assert.Less(zBack - root, 0.022, "and its free edge stands off no more than about 2 cm");
            }
            Assert.Greater(HeadGeometries.EarThin(0), HeadGeometries.EarThin(3 * n), "the helix's rim is thinner than the bowl: the light comes through it");
            Assert.AreEqual(0f, HeadGeometries.EarThin(5 * n + 1), "the root is the head's");
        }

        [Test]
        public void BlackHairIsDrawnANearNeutralBlack_BrownStaysBrown()
        {
            Color black = HeadRenderer.DrawnHair(new Color32(0x12, 0x0d, 0x0a, 255));
            float blackL = black.r * 0.3f + black.g * 0.59f + black.b * 0.11f;
            Assert.Less(blackL, 0.054f, "the roster's black drawn a touch darker than its 5%");
            Assert.Greater(blackL, 0.045f, "but not crushed: in linear colour the old 0.2 of its light drew a flat #000 with no sheen (mac-hair)");
            Assert.Less(black.r - black.b, 0.01f, "and nearly neutral");
            var brown = new Color32(0x6b, 0x4a, 0x2a, 255);
            Color drawnBrown = HeadRenderer.DrawnHair(brown);
            Assert.AreEqual(((Color)brown).r, drawnBrown.r, 1e-6);
            Assert.AreEqual(((Color)brown).b, drawnBrown.b, 1e-6);
            // the Jurchen sitter's head paints that black (tint times the neutral times the skin over the neutral)
            var material = new Material(Shader.Find("Hacs/Face"));
            var heads = new HeadRenderer(material, material);
            FaceRecord record = FaceStudio.Record(Data, Array.Find(FaceStudio.NeutralSpread(), s => s.FaceId == "jurchen-m4"));
            using (HeadRenderer.StudioHead head = heads.Studio(record, false, 0.1))
            {
                // (D61: in linear, the _Color the shader gets, GetVector, not the sRGB GetColor gives back)
                Vector4 tint = head.Block.GetVector("_HairTint");
                Vector4 skin = head.Block.GetVector("_Color");
                float neutral = head.Block.GetFloat("_Neutral");
                Assert.AreEqual(LookColor.ToLinear(black.r), tint.x * neutral * skin.x, 1e-4, "red");
                Assert.AreEqual(LookColor.ToLinear(black.b), tint.z * neutral * skin.z, 1e-4, "blue");
            }
            UnityEngine.Object.DestroyImmediate(material);
            // a crowd head paints it so too; the parity tests' painted head keeps the look's own
            FaceRecord crowd = FaceStudio.Record(Data, Array.Find(FaceStudio.NeutralSpread(), s => s.FaceId == "jurchen-m4"));
            HeadGeometry drawn = HeadGeometries.Build(Data, crowd, false, 0.1, true, drawn: true), page = HeadGeometries.Build(Data, crowd, false, 0.1, true);
            double darkest = 1, pageDarkest = 1;
            for (int v = 0; v < drawn.SkullVertices; v++) { darkest = Math.Min(darkest, drawn.Colours[v * 3]); pageDarkest = Math.Min(pageDarkest, page.Colours[v * 3]); }
            Assert.Less(darkest, pageDarkest - 0.01, "the crowd head's hair is the drawn black (mac-hair: eased black, red 0.055 against the page's 0.071)");
        }

        [Test]
        public void TheShoutIsAWarCry_WiderWithTheTeethBared_AndOneIsStillThePages()
        {
            FaceRecord record = FaceStudio.Record(Data, FaceStudio.ExpressionSitters()[0]);
            HeadGeometry g = HeadGeometries.Build(Data, record, false, 0.1, false, drawn: true);
            FaceStudio.Pose shout = Array.Find(FaceStudio.Expressions(), p => p.Name == "shout");
            HeadFace page = Posed(g, shout, 1), gasp = Posed(g, shout, HeadRenderer.ExpressionGain), cry = Posed(g, shout, null);
            Assert.AreEqual(0, page.Expressions.Mouth().Cry, 1e-9, "the page's shout has no cry");
            Assert.Greater(cry.Expressions.Mouth().Cry, 0.9, "the battle's shout at its most (0.8) is the full cry");
            FaceMouth a = gasp.Expressions.Mouth(), b = cry.Expressions.Mouth();
            Assert.Greater(b.Upper, a.Upper + 1e-4, "the upper lip raised off the upper teeth");
            Assert.Greater(b.Lower, a.Lower + 1e-4, "the lower lip drawn down off the lower teeth");
            Assert.Less(b.Jaw, a.Jaw, "the jaw less dropped than the gained gasp's: wider, not taller");
            Assert.Greater(b.Parted, 0.5 * b.Rest, "and still well open");
            // the corners pulled out: the widest point of the mouth's row stands further out
            double Widest(HeadFace f)
            {
                double most = 0;
                for (int v = 0; v < f.Expressions.Offsets.Length / 3; v++) most = Math.Max(most, Math.Abs(f.Expressions.Offsets[v * 3 + 2]));
                return most;
            }
            Assert.Greater(Widest(cry), Widest(gasp) + 1e-4, "the corners pulled out");
            // the other poses are not touched by the cry
            foreach (FaceStudio.Pose pose in FaceStudio.Expressions())
                if (pose.Weights[2] == 0) Assert.AreEqual(0, Posed(g, pose, null).Expressions.Mouth().Cry, 1e-9, pose.Name);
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
                if (pose.Name == "blink" || pose.Name == "knocked-out") Assert.Greater(face.Rig.ShaderLid, 0.95, pose.Name + " shuts the lids");
                // (v13: a dead man's eyes are half open)
                if (pose.Name == "dead") Assert.AreEqual(FaceRig.DeadLid, face.Rig.ShaderLid, 0.05, "dead: the eyes half open");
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
