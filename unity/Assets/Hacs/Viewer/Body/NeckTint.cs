using System;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// (v13, owner 2026-12-13) A man's own face colour (Guan Yu's red-brown, <see cref="FighterInfo.FaceColor"/>) carried down his neck, so there is no hard line
    /// at the jaw: full at the jaw, faded out at the collar (the highest garment or armour on the neck), or over the top two thirds of the neck where nothing
    /// covers it. The hands and the rest of the body keep his skin tone. Worked in the bind pose: the neck runs from the neck point to the head's centre.
    /// </summary>
    public static class NeckTint
    {
        /// <summary>Where nothing covers the neck, the colour fades over this share of it, from the jaw down.</summary>
        public const double BareShare = 2.0 / 3;
        /// <summary>The jaw's line, this many head radii below the head's centre along the neck.</summary>
        public const double JawBelowCentre = 0.8;
        /// <summary>A garment vertex this close to the neck's line (metres) is a collar.</summary>
        public const double CollarReach = 0.12;
        /// <summary>A collar higher than this share of the neck still leaves the fade this much room.</summary>
        public const double HighestCollar = 0.85;

        /// <summary>
        /// Each vertex's share of the face colour (0 none, 1 all of it) at bind <paramref name="positions"/> (xyz). <paramref name="skin"/>: which vertices are bare skin
        /// (null: all of them, a bare body); a vertex that is not is a garment, and the highest on the neck is the collar.
        /// </summary>
        public static float[] Fade(float[] positions, D3 neck, D3 head, double headRadius, bool[] skin)
        {
            int n = positions.Length / 3;
            var fade = new float[n];
            D3 axis = D3.Sub(head, neck);
            double length = D3.Length(axis);
            if (length < 1e-6) return fade;
            D3 up = D3.Scale(axis, 1 / length);
            double jaw = length - JawBelowCentre * headRadius;
            if (jaw < 0.3 * length) jaw = 0.6 * length;
            double collar = double.NaN;
            if (skin != null)
                for (int v = 0; v < n; v++)
                {
                    if (skin[v]) continue;
                    Along(positions, v, neck, up, out double a, out double radial);
                    if (a > 0 && a < jaw && radial < CollarReach && !(a <= collar)) collar = a;
                }
            double end = double.IsNaN(collar) ? jaw * (1 - BareShare) : Math.Min(collar, jaw * HighestCollar);
            for (int v = 0; v < n; v++)
            {
                if (skin != null && !skin[v]) continue;
                Along(positions, v, neck, up, out double a, out _);
                double t = Math.Min(1, Math.Max(0, (a - end) / (jaw - end)));
                fade[v] = (float)(t * t * (3 - 2 * t));
            }
            return fade;
        }

        private static void Along(float[] positions, int v, D3 neck, D3 up, out double along, out double radial)
        {
            var d = new D3(positions[v * 3] - neck.X, positions[v * 3 + 1] - neck.Y, positions[v * 3 + 2] - neck.Z);
            along = D3.Dot(d, up);
            radial = D3.Length(D3.Sub(d, D3.Scale(up, along)));
        }

        /// <summary>The bare body's vertex tint (times his skin, the material's colour): the face colour over the skin, by <paramref name="fade"/>; null without a face colour.</summary>
        public static float[] Tint(float[] fade, Color32 skin, uint faceColor)
        {
            if (faceColor == 0) return null;
            Color32 face = FaceTint.Tone(skin, faceColor);
            var tint = new float[fade.Length * 3];
            for (int v = 0; v < fade.Length; v++)
            {
                tint[v * 3] = Ratio(face.r, skin.r, fade[v]);
                tint[v * 3 + 1] = Ratio(face.g, skin.g, fade[v]);
                tint[v * 3 + 2] = Ratio(face.b, skin.b, fade[v]);
            }
            return tint;
        }

        /// <summary>The armour's painted vertex colours (rgb floats) taken toward the face colour where they are skin, by <paramref name="fade"/> (in place).</summary>
        public static void Paint(float[] colours, float[] fade, bool[] skinMask, Color32 skin, uint faceColor)
        {
            if (faceColor == 0) return;
            Color32 face = FaceTint.Tone(skin, faceColor);
            for (int v = 0; v < fade.Length; v++)
            {
                if (fade[v] <= 0 || (skinMask != null && !skinMask[v])) continue;
                colours[v * 3] *= Ratio(face.r, skin.r, fade[v]);
                colours[v * 3 + 1] *= Ratio(face.g, skin.g, fade[v]);
                colours[v * 3 + 2] *= Ratio(face.b, skin.b, fade[v]);
            }
        }

        private static float Ratio(byte face, byte skin, float fade) => 1f + (face / (float)Math.Max((byte)1, skin) - 1f) * fade;
    }
}
