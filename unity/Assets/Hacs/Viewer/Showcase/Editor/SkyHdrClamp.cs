using System;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// The HDR pictures (the skies' .hdr and .exr) held at <see cref="Most"/> on every target, as they are imported.
    /// The Dust family's sky, kloofendal_43d_clear_puresky, has its sun at 117,248, past a half float's 65,504. On the iPhone target the sky is ASTC HDR
    /// (IosTextureImport) and the phone's shaders work in half floats: the reflection probe's take of that sun, and its blur of it, came out infinite and then
    /// NaN, the take left out and the place kept a sky-only ambient (round 14b: 60,000 still went NaN in the blur's sums, 1,000 does not). On the PC the same
    /// sun, blurred into the probe's small level, leaked its light into the ambient the probe gives (mobei's light from above 4.05 against the phone's 3.0),
    /// against ShowcaseDirector.HarmonicsOf's own rule that the sun is the direct light's (its Light). Round 15 (the hub's call): held on every target, so the
    /// probe's ambient is the sky's and the PC and the phone agree; the sun is as white on the screen.
    /// </summary>
    public sealed class SkyHdrClamp : AssetPostprocessor
    {
        /// <summary>The brightest texel kept: far under half's 65,504, so the probe's blur, summing many texels, stays finite on the phone.</summary>
        public const float Most = 1000f;

        private const int Version = 3;
        public override uint GetVersion() => Version;

        /// <summary>The pictures it holds: the HDR files in the Mac's art folders (IosTextureImport.Folders).</summary>
        public static bool Applies(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (!path.EndsWith(".hdr", StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".exr", StringComparison.OrdinalIgnoreCase)) return false;
            foreach (string folder in IosTextureImport.Folders) if (path.StartsWith(folder, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>A texel held within <see cref="Most"/> (a channel past it, or not a number, at <see cref="Most"/>; a negative at 0), its hue kept where it can be.</summary>
        public static Color Held(Color c)
        {
            float r = Finite(c.r) ? c.r : Most, g = Finite(c.g) ? c.g : Most, b = Finite(c.b) ? c.b : Most;
            float top = Mathf.Max(r, Mathf.Max(g, b));
            if (top > Most) { float k = Most / top; r *= k; g *= k; b *= k; }
            return new Color(Mathf.Max(0f, r), Mathf.Max(0f, g), Mathf.Max(0f, b), c.a);
        }

        private static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);

        private void OnPostprocessTexture(Texture2D texture)
        {
            if (!Applies(assetPath)) return;
            int held = 0;
            for (int mip = 0; mip < texture.mipmapCount; mip++)
            {
                Color[] texels = texture.GetPixels(mip);
                bool changed = false;
                for (int i = 0; i < texels.Length; i++)
                {
                    Color c = texels[i];
                    if (Finite(c.r) && Finite(c.g) && Finite(c.b) && c.r <= Most && c.g <= Most && c.b <= Most && c.r >= 0f && c.g >= 0f && c.b >= 0f) continue;
                    texels[i] = Held(c);
                    changed = true;
                    held++;
                }
                if (changed) texture.SetPixels(texels, mip);
            }
            if (held > 0) texture.Apply(false);
        }
    }
}
