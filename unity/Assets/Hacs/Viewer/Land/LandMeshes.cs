using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Land
{
    /// <summary>
    /// The Unity side of the land: the disc as a Mesh, the near map and its cover as textures, the noise picture. The JS's arrays are right handed; the viewer mirrors z once,
    /// here (each z negated, each triangle wound a, c, b), as BodyMeshes does. The shade and woods of each vertex ride in the second uv set (x, y).
    /// </summary>
    public static class LandMeshes
    {
        /// <summary>envBuildTerrain's disc as a mesh (mirrored in z). 28,161 vertices and 168,192 indices at the page's tuning; 32-bit indices.</summary>
        public static Mesh Disc(DiscData disc)
        {
            int count = disc.Shade.Length;
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var shadeWoods = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                positions[i] = new Vector3(disc.Position[i * 3], disc.Position[i * 3 + 1], -disc.Position[i * 3 + 2]);
                normals[i] = new Vector3(disc.Normal[i * 3], disc.Normal[i * 3 + 1], -disc.Normal[i * 3 + 2]);
                shadeWoods[i] = new Vector2(disc.Shade[i], disc.Woods[i]);
            }
            var triangles = new int[disc.Index.Length];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                triangles[i] = (int)disc.Index[i];
                triangles[i + 1] = (int)disc.Index[i + 2];
                triangles[i + 2] = (int)disc.Index[i + 1];
            }
            var mesh = new Mesh { name = "Land disc", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.uv2 = shadeWoods;
            mesh.triangles = triangles;
            // The disc reaches 9 km and the heights run to a few hundred metres: one box, never culled.
            mesh.bounds = new Bounds(new Vector3(0, 100, 0), new Vector3(2 * (float)LandTune.TerrainReach, 1000, 2 * (float)LandTune.TerrainReach));
            return mesh;
        }

        /// <summary>The near map as the page's half-float texture (r height m, g grass share, b sun share, a bare), clamped and bilinear. The half is Unity's rounding, not three's.</summary>
        public static Texture2D NearMapTexture(NearMapData map)
        {
            var halves = new ushort[map.Values.Length];
            for (int i = 0; i < halves.Length; i++) halves[i] = Mathf.FloatToHalf(map.Values[i]);
            var texture = new Texture2D(map.Size, map.Size, TextureFormat.RGBAHalf, false, true) { name = "uEnvMap", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixelData(halves, 0);
            texture.Apply(false, false);
            return texture;
        }

        /// <summary>The cover as the page's 8-bit texture with its mip chain (a sight line's walk reads it spread over a stretch): r sky seen, g crown shade, b sun past trunks, a trunk height.</summary>
        public static Texture2D CoverTexture(NearMapData map)
        {
            var texture = new Texture2D(map.Fine, map.Fine, TextureFormat.RGBA32, true, true) { name = "uEnvCover", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixelData(map.Cover, 0);
            texture.Apply(true, false);
            return texture;
        }

        /// <summary>The noise picture (envNoiseTexture): repeating, mip-mapped, 8 bits.</summary>
        public static Texture2D NoiseTexture()
        {
            var texture = new Texture2D(EnvNoise.Size, EnvNoise.Size, TextureFormat.RGBA32, true, true) { name = "uEnvNoise", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat };
            texture.SetPixelData(EnvNoise.Bytes(), 0);
            texture.Apply(true, false);
            return texture;
        }
    }
}
