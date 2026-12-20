using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// What the head needs of a made face's sculpt (the face customiser's FaceSculpt, FaceSolver and FaceMakeupColour, in Hacs.Menu.Setup, which the
    /// viewer does not reference: the player plugs a reader in, <see cref="MadeFaces.Reader"/>). The web's buildLatticeHead `sculpt` and skin.js updateSkin.
    /// </summary>
    public interface IMadeFace
    {
        /// <summary>The head's shape key (FaceSculpt.ShapeKey): two faces alike in it have the same head.</summary>
        string ShapeKey { get; }

        /// <summary>Its shares of the base heads (faceBaseWeights), by base id: <see cref="BaseNames"/> and <see cref="BaseWeights"/> side by side.</summary>
        IReadOnlyList<string> BaseNames { get; }
        IReadOnlyList<double> BaseWeights { get; }

        /// <summary>The reference face whose own head it starts from (customHeadMesh: its photo, when it has no hand-set bases), or null.</summary>
        string Residual { get; }

        /// <summary>
        /// The sculpt on a head's points (unit space, x, y, z a point; <paramref name="uvs"/> the atlas's, u v a point): the points it moves to (a new array, or
        /// null where every slider is neutral: the points as they are) and the landmarks as the face leaves them (for the expressions). Any thread.
        /// </summary>
        double[] Sculpt(double[] unit, double[] uvs, out Dictionary<string, double[]> marks);

        /// <summary>The skin's surface and makeup on a cast whose skin is <paramref name="skin"/> (sRGB, 0..1, the tone the cast was dealt); <paramref name="neutral"/> the atlas's neutral.</summary>
        MadePaint Paint(Color skin, float neutral);
    }

    /// <summary>
    /// A made face's paint for the face shader (skin.js updateSkin and photoface.js setPhotoMakeup's uniforms): the surface sliders and the makeup. Colours are
    /// in the atlas's terms (a colour over the skin, scaled so the atlas's neutral is the skin: FaceMakeupColour.Values), sRGB; the head renderer makes them linear.
    /// </summary>
    public sealed class MadePaint
    {
        /// <summary>The colours' order (the shader's _Mk*C): blush, shadow, crease, lip, liner, contour, highlight, pale base.</summary>
        public static readonly string[] ColourNames = { "blush", "shadow", "crease", "lip", "liner", "contour", "highlight", "paleBase" };

        /// <summary>The relief's strength (1 neutral), its blend (-1 the bare relief .. 1 more of the face's own fine relief), the roughness's and the luster's factors, the age lines (0..1).</summary>
        public float Strength = 1, Blend, Roughness = 1, Luster = 1, AgeLines;
        /// <summary>The factor the cast's skin is taken lighter or darker by (the tone slider, held so no channel passes white skin).</summary>
        public float ToneScale = 1;
        /// <summary>Whether a makeup is worn (else the makeup's numbers are all zero and the shader skips it).</summary>
        public bool Makeup;
        public readonly Vector3[] Colours = new Vector3[8];
        /// <summary>cover, finish, pale, under; highlight, contour, brow, lashes; blush, row, out, size; shadow, reach, smoke, lower; shimmer, metal; liner, wing, lower; lip, gloss, gradient, over.</summary>
        public Vector4 Base, Face, Blush, Shadow, Shine, Liner, Lip;
        public float BlushLift;
    }

    /// <summary>The made faces the heads are drawn with: the player's reader (<see cref="Reader"/>), each sculpt's text read once (kept by its text).</summary>
    public static class MadeFaces
    {
        /// <summary>A sculpt's text to its face (null for a text that is no face). Set by the player (Hacs.Player MadeFaceReader); null: made faces draw as their photo face.</summary>
        public static Func<string, IMadeFace> Reader;

        private const int Kept = 32;
        private static readonly Dictionary<string, IMadeFace> Read = new Dictionary<string, IMadeFace>();
        private static readonly object Lock = new object();

        /// <summary>The made face a cast carries (<see cref="FaceCast.Sculpt"/>), or null: none, or no reader. Any thread.</summary>
        public static IMadeFace Of(FaceCast cast)
        {
            string text = cast?.Sculpt;
            Func<string, IMadeFace> reader = Reader;
            if (string.IsNullOrEmpty(text) || reader == null) return null;
            lock (Lock)
            {
                if (Read.TryGetValue(text, out IMadeFace kept)) return kept;
                if (Read.Count >= Kept) Read.Clear();
                IMadeFace made = reader(text);
                Read[text] = made;
                return made;
            }
        }

        /// <summary>The made face's shares over the data's bases (each base by its id; a base the data lacks is dropped), made whole.</summary>
        public static double[] WeightsOver(FaceData data, IMadeFace made)
        {
            var given = new double[data.Bases.Length];
            for (int k = 0; k < made.BaseNames.Count; k++)
            {
                int at = Array.IndexOf(data.Bases, made.BaseNames[k]);
                if (at >= 0) given[at] = made.BaseWeights[k];
            }
            return FaceBases.Whole(data, given);
        }

        /// <summary>
        /// The head's shape for a cast (facebases.js shapeForCast; for a made face customHeadMesh's: its own shares of the bases, its photo's residual, the relief of the
        /// base it is most of). <paramref name="made"/>: the cast's made face, or null.
        /// </summary>
        public static HeadShape ShapeFor(FaceData data, FaceCast cast, bool female, IMadeFace made)
        {
            string id = cast.FaceId ?? data.FaceIds[cast.Face];
            string set = data.FaceSets[cast.Face];
            if (made == null) return FaceBases.ShapeForCast(data, set, id, female);
            double[] weights = WeightsOver(data, made);
            string residual = made.Residual != null && data.HeadCoefficients.ContainsKey(made.Residual) ? made.Residual : null;
            return new HeadShape { Set = set, Weights = weights, Residual = residual, Relief = FaceBases.Leading(data, weights) };
        }
    }
}
