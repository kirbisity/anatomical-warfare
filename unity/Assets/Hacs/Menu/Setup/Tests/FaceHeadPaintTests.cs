using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// A made face's paint as the head's shader takes it (FaceHeadPaint: skin.js updateSkin's surface and tone, faceAgeLines, photoface.js setPhotoMakeup's uniforms):
    /// neutral sliders and no makeup change nothing, the tone is held under white skin, the age slider gives the age lines, and every makeup number and colour lands in
    /// the shader's slot that makeupValues names.
    /// </summary>
    public class FaceHeadPaintTests
    {
        private static readonly double[] Skin = { 0.77, 0.55, 0.39 };

        private static FaceSculpt Neutral()
        {
            FaceSculpt face = FaceSculpt.Default();
            foreach (string id in FaceSculpt.SurfaceIds) face = face.With(id, FaceSculpt.Neutral);
            return face.With("age", FaceSculpt.Neutral);
        }

        [Test]
        public void NeutralSlidersAndNoMakeupChangeNothing()
        {
            FaceHeadPaint paint = FaceHeadPaint.Of(Neutral(), Skin);
            Assert.That(paint.Strength, Is.EqualTo(1).Within(1e-12));
            Assert.That(paint.Blend, Is.EqualTo(0).Within(1e-12));
            Assert.That(paint.Roughness, Is.EqualTo(1).Within(1e-12));
            Assert.That(paint.Luster, Is.EqualTo(1).Within(1e-12));
            Assert.That(paint.ToneScale, Is.EqualTo(1).Within(1e-12));
            Assert.That(paint.AgeLines, Is.EqualTo(0));
            Assert.That(paint.Makeup, Is.False);
            Assert.That(paint.Lip, Is.EqualTo(new double[4]));
            Assert.That(paint.Base, Is.EqualTo(new double[4]));
            for (int c = 0; c < 3; c++) Assert.That(paint.Skin[c], Is.EqualTo(Skin[c]).Within(1e-12));
        }

        [Test]
        public void ToneDarkensAndLightensButNeverPastWhiteSkin()
        {
            FaceHeadPaint dark = FaceHeadPaint.Of(Neutral().With("skinTone", 255), Skin);
            Assert.That(dark.ToneScale, Is.LessThan(0.4).And.GreaterThan(0.3), "255: 2^-1.5 of the skin");
            Assert.That(dark.Skin[0], Is.EqualTo(Skin[0] * dark.ToneScale).Within(1e-12));
            FaceHeadPaint light = FaceHeadPaint.Of(Neutral().With("skinTone", 0), Skin);
            Assert.That(light.ToneScale, Is.EqualTo(1 / 0.77).Within(1e-12), "0 asks 2^1.5, held to what takes the brightest channel to white");
            FaceHeadPaint pale = FaceHeadPaint.Of(Neutral().With("skinTone", 0), new[] { 1.0, 0.9, 0.8 });
            Assert.That(pale.ToneScale, Is.EqualTo(1), "a skin already white in a channel is not lightened");
            Assert.That(FaceHeadPaint.ToneScaleOf(0.5, Skin), Is.EqualTo(0.5), "darker is never held");
        }

        [Test]
        public void TheAgeSliderGivesAgeLinesAboveNeutralOnly()
        {
            Assert.That(FaceHeadPaint.Of(Neutral().With("age", 255), Skin).AgeLines, Is.EqualTo(1).Within(0.01));
            Assert.That(FaceHeadPaint.Of(Neutral().With("age", 192), Skin).AgeLines, Is.EqualTo(0.5).Within(0.01));
            Assert.That(FaceHeadPaint.Of(Neutral().With("age", 40), Skin).AgeLines, Is.EqualTo(0));
        }

        [Test]
        public void TheSurfaceSlidersAreSurfaceValues()
        {
            FaceSculpt face = Neutral().With("normalStrength", 200).With("normalBlend", 30).With("roughness", 90).With("luster", 250);
            face.SurfaceValues(out double strength, out double blend, out _, out double roughness, out double luster);
            FaceHeadPaint paint = FaceHeadPaint.Of(face, Skin);
            Assert.That(paint.Strength, Is.EqualTo(strength));
            Assert.That(paint.Blend, Is.EqualTo(blend).And.LessThan(0));
            Assert.That(paint.Roughness, Is.EqualTo(roughness).And.LessThan(1));
            Assert.That(paint.Luster, Is.EqualTo(luster).And.GreaterThan(1));
        }

        [Test]
        public void EveryMakeupValueLandsInItsShaderSlot()
        {
            FaceSculpt face = Neutral().With("skinTone", 170);
            face.Makeup = face.Makeup.WithLook("korean");
            FaceHeadPaint paint = FaceHeadPaint.Of(face, Skin);
            Assert.That(paint.Makeup, Is.True);
            MakeupValues v = FaceMakeupColour.Values(face.Makeup, FaceMakeupColour.HexOf(paint.Skin));
            for (int k = 0; k < FaceHeadPaint.ColourNames.Count; k++)
                Assert.That(paint.Colours[k], Is.EqualTo(v.Colours[FaceHeadPaint.ColourNames[k]]), FaceHeadPaint.ColourNames[k]);
            Dictionary<string, double> n = v.Numbers;
            Assert.That(paint.Base, Is.EqualTo(new[] { n["cover"], n["finish"], n["pale"], n["under"] }));
            Assert.That(paint.Face, Is.EqualTo(new[] { n["highlight"], n["contour"], n["brow"], n["lashes"] }));
            Assert.That(paint.Blush, Is.EqualTo(new[] { n["blush"], n["blushRow"], n["blushOut"], n["blushSize"] }));
            Assert.That(paint.Shadow, Is.EqualTo(new[] { n["shadow"], n["reach"], n["smoke"], n["lower"] }));
            Assert.That(paint.Shine, Is.EqualTo(new[] { n["shimmer"], n["metal"] }));
            Assert.That(paint.Liner, Is.EqualTo(new[] { n["liner"], n["wing"], n["linerLower"] }));
            Assert.That(paint.Lip, Is.EqualTo(new[] { n["lip"], n["gloss"], n["gradient"], n["over"] }));
            Assert.That(paint.BlushLift, Is.EqualTo(n["blushLift"]));
            // (the look's red lip and pink blush, over the skin: redder than it is green)
            double[] lip = paint.Colours[3], blush = paint.Colours[0];
            Assert.That(lip[0], Is.GreaterThan(lip[1]));
            Assert.That(blush[0], Is.GreaterThan(blush[1]));
            Assert.That(paint.Lip[0], Is.GreaterThan(0.5));
        }

        [Test]
        public void AMakeupAtNoStrengthIsNotWorn()
        {
            FaceSculpt face = Neutral();
            face.Makeup = face.Makeup.WithLook("fullGlam").WithStrength(0);
            FaceHeadPaint paint = FaceHeadPaint.Of(face, Skin);
            Assert.That(paint.Makeup, Is.False);
            Assert.That(paint.Lip, Is.EqualTo(new double[4]));
        }

        [Test]
        public void StrengthScalesTheMakeupDown()
        {
            FaceSculpt full = Neutral(), half = Neutral();
            full.Makeup = full.Makeup.WithLook("fullGlam");
            half.Makeup = half.Makeup.WithLook("fullGlam").WithStrength(0.3);
            FaceHeadPaint a = FaceHeadPaint.Of(full, Skin), b = FaceHeadPaint.Of(half, Skin);
            Assert.That(b.Lip[0], Is.LessThan(a.Lip[0]).And.GreaterThan(0));
            Assert.That(b.Liner[0], Is.LessThan(a.Liner[0]).And.GreaterThan(0));
            Assert.That(b.Base[0], Is.LessThan(a.Base[0]).And.GreaterThan(0));
        }
    }
}
