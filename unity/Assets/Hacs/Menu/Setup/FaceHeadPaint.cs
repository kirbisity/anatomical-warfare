using System;
using System.Collections.Generic;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// A made face's paint as the head's shader takes it (src/facecustom/skin.js updateSkin and faceAgeLines, src/photoface.js setPhotoMakeup's uniforms): the
    /// surface sliders' factors, the skin's tone, the age lines, and the makeup's colours and numbers fitted to the toned skin (<see cref="FaceMakeupColour.Values"/>).
    /// Pure numbers: the viewer's head renderer puts them on the face shader (Hacs.Viewer.MadePaint, through the player's reader).
    /// </summary>
    public sealed class FaceHeadPaint
    {
        /// <summary>The colours' order, as the shader takes them (faceMkBlushC .. faceMkPaleC).</summary>
        public static readonly IReadOnlyList<string> ColourNames = new[] { "blush", "shadow", "crease", "lip", "liner", "contour", "highlight", "paleBase" };

        /// <summary>The relief's strength and blend, the roughness's and the luster's factors (surfaceValues: 1, 0, 1, 1 at neutral).</summary>
        public double Strength = 1, Blend, Roughness = 1, Luster = 1;
        /// <summary>The factor the cast's skin is taken lighter or darker by (1 at neutral).</summary>
        public double ToneScale = 1;
        /// <summary>The age lines the age slider gives (faceAgeLines: none at neutral and younger, full at 255).</summary>
        public double AgeLines;
        /// <summary>The skin the makeup was fitted to: the cast's at the face's tone, sRGB 0..1.</summary>
        public double[] Skin = { 0, 0, 0 };
        /// <summary>Whether a makeup is worn; when not, every number below is zero.</summary>
        public bool Makeup;
        /// <summary>The colours in <see cref="ColourNames"/>' order, [r, g, b] in the atlas's terms (a colour over the skin, scaled so the neutral is the skin).</summary>
        public readonly double[][] Colours = NewColours();
        /// <summary>cover, finish, pale, under (faceMkBase).</summary>
        public readonly double[] Base = new double[4];
        /// <summary>highlight, contour, brow, lashes (faceMkFace).</summary>
        public readonly double[] Face = new double[4];
        /// <summary>blush, blushRow, blushOut, blushSize (faceMkBlush).</summary>
        public readonly double[] Blush = new double[4];
        /// <summary>shadow, reach, smoke, lower (faceMkShadow).</summary>
        public readonly double[] Shadow = new double[4];
        /// <summary>shimmer, metal (faceMkShine).</summary>
        public readonly double[] Shine = new double[2];
        /// <summary>liner, wing, linerLower (faceMkLiner).</summary>
        public readonly double[] Liner = new double[3];
        /// <summary>lip, gloss, gradient, over (faceMkLip).</summary>
        public readonly double[] Lip = new double[4];
        public double BlushLift;

        private static double[][] NewColours()
        {
            var colours = new double[ColourNames.Count][];
            for (int k = 0; k < colours.Length; k++) colours[k] = new double[3];
            return colours;
        }

        /// <summary>skin.js updateSkin's colour factor: the tone (surfaceValues' brightness), held so no channel of the skin passes what white skin is (1 / its brightest).</summary>
        public static double ToneScaleOf(double tone, double[] skin)
        {
            double top = Math.Max(1e-6, Math.Max(skin[0], Math.Max(skin[1], skin[2])));
            return Math.Min(tone, Math.Max(1, 1 / top));
        }

        /// <summary>faceAgeLines: the age slider as age lines (0..1), none at neutral and younger, full at 255.</summary>
        public static double AgeLinesOf(FaceSculpt face) => Math.Min(1, Math.Max(0, FaceSculpt.Offset(face.Get("age"))));

        /// <summary>
        /// The paint of <paramref name="face"/> on a cast whose skin is <paramref name="skin"/> ([r, g, b], sRGB 0..1): the surface first, the skin toned by it, the
        /// makeup fitted to the toned skin. <paramref name="neutral"/>: the atlas's neutral the shader scales colours against.
        /// </summary>
        public static FaceHeadPaint Of(FaceSculpt face, double[] skin, double neutral = FaceMakeupColour.Neutral)
        {
            var paint = new FaceHeadPaint();
            face.SurfaceValues(out double strength, out double blend, out double tone, out double roughness, out double luster);
            paint.Strength = strength;
            paint.Blend = blend;
            paint.Roughness = roughness;
            paint.Luster = luster;
            paint.ToneScale = ToneScaleOf(tone, skin);
            paint.AgeLines = AgeLinesOf(face);
            for (int c = 0; c < 3; c++) paint.Skin[c] = Math.Min(1, Math.Max(0, skin[c] * paint.ToneScale));
            FaceMakeup makeup = face.Makeup;
            if (makeup == null || !makeup.Worn) return paint;
            MakeupValues v = FaceMakeupColour.Values(makeup, FaceMakeupColour.HexOf(paint.Skin), neutral);
            paint.Makeup = v.Worn;
            if (!paint.Makeup) return paint;
            for (int k = 0; k < ColourNames.Count; k++)
                if (v.Colours.TryGetValue(ColourNames[k], out double[] c)) Array.Copy(c, paint.Colours[k], 3);
            Dictionary<string, double> n = v.Numbers;
            double N(string key) => n.TryGetValue(key, out double x) ? x : 0;
            Put(paint.Base, N("cover"), N("finish"), N("pale"), N("under"));
            Put(paint.Face, N("highlight"), N("contour"), N("brow"), N("lashes"));
            Put(paint.Blush, N("blush"), N("blushRow"), N("blushOut"), N("blushSize"));
            Put(paint.Shadow, N("shadow"), N("reach"), N("smoke"), N("lower"));
            Put(paint.Shine, N("shimmer"), N("metal"));
            Put(paint.Liner, N("liner"), N("wing"), N("linerLower"));
            Put(paint.Lip, N("lip"), N("gloss"), N("gradient"), N("over"));
            paint.BlushLift = N("blushLift");
            return paint;
        }

        private static void Put(double[] into, params double[] values) => Array.Copy(values, into, into.Length);
    }
}
