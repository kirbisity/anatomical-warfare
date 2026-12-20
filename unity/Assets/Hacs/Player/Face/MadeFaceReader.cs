using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Menu.Setup;
using Hacs.Sim.Foundation;
using Hacs.Viewer;
using FaceSolver = Hacs.Menu.Setup.FaceSolver;
using UnityEngine;

namespace Hacs.Player.FaceMaker
{
    /// <summary>
    /// The face customiser's sculpt on the viewer's heads (<see cref="IMadeFace"/>): the viewer does not reference the menu, so this, hooked before any scene loads,
    /// is its <see cref="MadeFaces.Reader"/>. A made face's text is read once (MadeFaces keeps it); its compiled sculpt is kept by its shape key and the head's
    /// landmarks, so a head built again for the same face and body (the customiser's preview, a crowd's template) is not compiled again.
    /// </summary>
    public sealed class MadeFaceReader : IMadeFace
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() => Install();

        /// <summary>Puts the reader in (the play mode's hook; an editor tool's call before it draws a made face).</summary>
        public static void Install() => MadeFaces.Reader = Read;

        /// <summary>A sculpt's text as a made face, or null for a text that is no face.</summary>
        public static IMadeFace Read(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            try { return new MadeFaceReader(FaceSculpt.Normalize(Data.ParseJson(text, "sculpt"))); }
            catch (Exception) { return null; }
        }

        private readonly FaceSculpt _face;
        private readonly double[] _weights;

        public MadeFaceReader(FaceSculpt face)
        {
            _face = face ?? throw new ArgumentNullException(nameof(face));
            ShapeKey = face.ShapeKey();
            _weights = face.BaseWeights();
            // (customHeadMesh: a face that wears a reference face starts from that face's own head, but not one whose shares of the bases are its own)
            Residual = face.Bases == null ? face.Photo : null;
        }

        public FaceSculpt Face => _face;
        public string ShapeKey { get; }
        public IReadOnlyList<string> BaseNames => FaceBaseTable.Bases;
        public IReadOnlyList<double> BaseWeights => _weights;
        public string Residual { get; }

        private const int CompiledKept = 24;
        private static readonly Dictionary<string, FaceSolver.CompiledFace> Compiled = new Dictionary<string, FaceSolver.CompiledFace>();
        private static readonly object Lock = new object();

        /// <summary>How many sculpts have been compiled (a test of the cache).</summary>
        public static int Compiles { get; private set; }

        public double[] Sculpt(double[] unit, double[] uvs, out Dictionary<string, double[]> marks)
        {
            Dictionary<string, double[]> landmarks = FaceSolver.LandmarksOf(unit, uvs);
            string key = ShapeKey + "#" + Checksum(landmarks);
            FaceSolver.CompiledFace compiled;
            lock (Lock) Compiled.TryGetValue(key, out compiled);
            if (compiled == null)
            {
                compiled = FaceSolver.Compile(_face, landmarks);
                lock (Lock)
                {
                    if (Compiled.Count >= CompiledKept) Compiled.Clear();
                    Compiled[key] = compiled;
                    Compiles++;
                }
            }
            // (the expressions' copy: their own dictionary, the points read only)
            marks = new Dictionary<string, double[]>(compiled.Marks);
            return compiled.Identity ? null : compiled.Apply(unit);
        }

        /// <summary>The landmarks as a key (each coordinate to a micrometre of the unit head): the same head under the same face is the same compile.</summary>
        private static string Checksum(Dictionary<string, double[]> marks)
        {
            double sum = 0, weight = 1;
            foreach (KeyValuePair<string, double[]> mark in marks) // js-for-of
            {
                for (int k = 0; k < 3; k++) { sum += Math.Round(mark.Value[k] * 1e6) * weight; weight = weight * 1.618 % 97 + 1; }
            }
            return sum.ToString("R", CultureInfo.InvariantCulture);
        }

        public MadePaint Paint(Color skin, float neutral)
        {
            FaceHeadPaint p = FaceHeadPaint.Of(_face, new double[] { skin.r, skin.g, skin.b }, neutral > 0 ? neutral : FaceMakeupColour.Neutral);
            var paint = new MadePaint
            {
                Strength = (float)p.Strength, Blend = (float)p.Blend, Roughness = (float)p.Roughness, Luster = (float)p.Luster, AgeLines = (float)p.AgeLines,
                ToneScale = (float)p.ToneScale, Makeup = p.Makeup, BlushLift = (float)p.BlushLift,
                Base = V4(p.Base), Face = V4(p.Face), Blush = V4(p.Blush), Shadow = V4(p.Shadow), Shine = V4(p.Shine), Liner = V4(p.Liner), Lip = V4(p.Lip),
            };
            for (int k = 0; k < paint.Colours.Length && k < p.Colours.Length; k++) paint.Colours[k] = new Vector3((float)p.Colours[k][0], (float)p.Colours[k][1], (float)p.Colours[k][2]);
            return paint;
        }

        private static Vector4 V4(double[] v) => new Vector4(v.Length > 0 ? (float)v[0] : 0f, v.Length > 1 ? (float)v[1] : 0f, v.Length > 2 ? (float)v[2] : 0f, v.Length > 3 ? (float)v[3] : 0f);
    }
}
