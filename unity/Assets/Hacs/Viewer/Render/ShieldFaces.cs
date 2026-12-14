using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// Shield faces the bake could not carry (their painting was a canvas texture: weaponview.js), drawn the Unity way (owner rule D61; Fable review 1, part B):
    /// <list type="bullet">
    /// <item>B #7, the scutum (reference-images armour/roman-armour roman-legionaries-shield-wall-close-02, roman-legionaries-segmented-armour-pair-01):
    /// the legion's wings and thunderbolt in yellow on the red field, laid on the curved board as geometry a hair proud of it (<see cref="ShellDecal"/>),
    /// round the boss: a bolt of three zigzag flashes up and down, a wing out to each side;</item>
    /// <item>B #8, the Ming rattan shield (armour/shields chinese-rattan-shields-tiger-face-front-and-back-01): its face drawn apart in <c>Hacs/PropsCoil</c>,
    /// which draws the coils of rattan round and round from the middle (in its normal and its colour) and the six cane spokes stitched over them.</item>
    /// </list>
    /// In the JS axes, facing +z, as a baked entry is.
    /// </summary>
    public static class ShieldFaces
    {
        public const string Scutum = "scutum", Tengpai = "roundShield";
        public static readonly Color32 ScutumField = new Color32(138, 31, 26, 255), Yellow = new Color32(226, 178, 58, 0);
        /// <summary>The rattan face's baked colour (weaponview.js tengpaiShield: the canvas' ground, #7a5a36).</summary>
        public static readonly Color32 RattanFace = new Color32(122, 90, 54, 0);

        private static bool Is(WeaponMeshFile.Entry e, int v, Color32 c) => e.Rgba[v * 4] == c.r && e.Rgba[v * 4 + 1] == c.g && e.Rgba[v * 4 + 2] == c.b;

        // ---- the scutum's wings and thunderbolt -------------------------------------------------------------------------------------------------------

        /// <summary>The motif's strokes on a grid of the board's width (x across, y up, the boss at the origin; 1 = the board's half width).</summary>
        public static readonly float[][] WingsAndBolt =
        {
            // the bolt: three zigzag flashes up from the boss, three down
            new[] { -0.08f, 0.22f, 0.08f, 0.38f, -0.06f, 0.52f, 0.1f, 0.72f },
            new[] { 0.08f, -0.22f, -0.08f, -0.38f, 0.06f, -0.52f, -0.1f, -0.72f },
            new[] { -0.22f, 0.2f, -0.2f, 0.42f, -0.34f, 0.56f },
            new[] { 0.22f, 0.2f, 0.2f, 0.42f, 0.34f, 0.56f },
            new[] { -0.22f, -0.2f, -0.2f, -0.42f, -0.34f, -0.56f },
            new[] { 0.22f, -0.2f, 0.2f, -0.42f, 0.34f, -0.56f },
            // the wings: a sweep out from the boss each side, three feathers off it
            new[] { 0.26f, 0.02f, 0.5f, 0.1f, 0.74f, 0.26f, 0.86f, 0.46f },
            new[] { 0.5f, 0.1f, 0.58f, -0.06f },
            new[] { 0.64f, 0.18f, 0.74f, 0.0f },
            new[] { 0.76f, 0.3f, 0.86f, 0.14f },
            new[] { -0.26f, 0.02f, -0.5f, 0.1f, -0.74f, 0.26f, -0.86f, 0.46f },
            new[] { -0.5f, 0.1f, -0.58f, -0.06f },
            new[] { -0.64f, 0.18f, -0.74f, 0.0f },
            new[] { -0.76f, 0.3f, -0.86f, 0.14f },
        };

        /// <summary>The scutum with its motif laid on the red field (the entry as baked, the decal's points and triangles added).</summary>
        public static WeaponMeshFile.Entry ScutumWithMotif(WeaponMeshFile.Entry e)
        {
            float half = 0;
            for (int v = 0; v < e.Vertices; v++) half = Math.Max(half, Math.Abs(e.Positions[v * 3]));
            if (half <= 0) return e;
            // the field: the red points, their front (+z)
            var shell = new ShellDecal(e.Positions, e.Indices, v => Is(e, v, ScutumField));
            var mesh = new ShellDecal.Mesh();
            ShellDecal.Projection front = (float a, float b, out Vector3 p, out Vector3 n) => shell.Cast(new Vector3(a, b, 1), Vector3.back, out p, out n);
            float scale = half * 0.92f;
            foreach (float[] s in WingsAndBolt)
            {
                var line = new List<Vector2>();
                for (int k = 0; k + 1 < s.Length; k += 2) line.Add(new Vector2(s[k] * scale, s[k + 1] * scale));
                ShellDecal.Stroke(mesh, front, HelmetLookDress.Dense(line, 0.01f), 0.022f, 0.0015f, Yellow, 0, 0);
            }
            return Join(e, mesh);
        }

        /// <summary>The entry with decal geometry added (its smoothness 0..255 from the decal's roughness, metalness as given).</summary>
        public static WeaponMeshFile.Entry Join(WeaponMeshFile.Entry e, ShellDecal.Mesh mesh)
        {
            int n0 = e.Vertices, n = n0 + mesh.Count;
            var P = new float[n * 3]; Array.Copy(e.Positions, P, n0 * 3);
            var N = new float[n * 3]; Array.Copy(e.Normals, N, n0 * 3);
            var C = new byte[n * 4]; Array.Copy(e.Rgba, C, n0 * 4);
            var S = new byte[n]; Array.Copy(e.Smooth, S, n0);
            var M = new byte[n]; Array.Copy(e.Metal, M, n0);
            for (int i = 0; i < mesh.Count; i++)
            {
                int v = n0 + i;
                P[v * 3] = mesh.Points[i].x; P[v * 3 + 1] = mesh.Points[i].y; P[v * 3 + 2] = mesh.Points[i].z;
                N[v * 3] = mesh.Normals[i].x; N[v * 3 + 1] = mesh.Normals[i].y; N[v * 3 + 2] = mesh.Normals[i].z;
                C[v * 4] = mesh.Colours[i].r; C[v * 4 + 1] = mesh.Colours[i].g; C[v * 4 + 2] = mesh.Colours[i].b; C[v * 4 + 3] = mesh.Colours[i].a;
                S[v] = (byte)Math.Round(255 * (1 - mesh.Rough[i] / 100.0) * 0.5);
                M[v] = mesh.Metal[i];
            }
            var I = new int[e.Indices.Length + mesh.Triangles.Count];
            Array.Copy(e.Indices, I, e.Indices.Length);
            for (int i = 0; i < mesh.Triangles.Count; i++) I[e.Indices.Length + i] = n0 + mesh.Triangles[i];
            return new WeaponMeshFile.Entry
            {
                Key = e.Key, Kind = e.Kind, DefaultTint = e.DefaultTint, Vertices = n,
                Positions = P, Normals = N, Rgba = C, Smooth = S, Metal = M, Indices = I,
            };
        }

        // ---- the rattan face ---------------------------------------------------------------------------------------------------------------------------

        /// <summary>The rattan face alone (null where the entry has none): the points of the face's colour and their triangles.</summary>
        public static WeaponMeshFile.Entry RattanFaceOf(WeaponMeshFile.Entry e) => Pick(e, true);

        /// <summary>The rest: the rim, the boss.</summary>
        public static WeaponMeshFile.Entry RattanRest(WeaponMeshFile.Entry e) => Pick(e, false);

        private static WeaponMeshFile.Entry Pick(WeaponMeshFile.Entry e, bool face)
        {
            var map = new int[e.Vertices];
            int count = 0;
            for (int v = 0; v < e.Vertices; v++) map[v] = Is(e, v, RattanFace) == face ? count++ : -1;
            if (face && count == 0) return null;
            var P = new float[count * 3]; var N = new float[count * 3]; var C = new byte[count * 4]; var S = new byte[count]; var M = new byte[count];
            for (int v = 0; v < e.Vertices; v++)
            {
                int to = map[v];
                if (to < 0) continue;
                Array.Copy(e.Positions, v * 3, P, to * 3, 3);
                Array.Copy(e.Normals, v * 3, N, to * 3, 3);
                Array.Copy(e.Rgba, v * 4, C, to * 4, 4);
                S[to] = e.Smooth[v];
                M[to] = e.Metal[v];
            }
            var I = new List<int>();
            for (int t = 0; t < e.Indices.Length; t += 3)
            {
                int a = map[e.Indices[t]], b = map[e.Indices[t + 1]], c = map[e.Indices[t + 2]];
                if (a < 0 || b < 0 || c < 0) continue;
                I.Add(a); I.Add(b); I.Add(c);
            }
            return new WeaponMeshFile.Entry
            {
                Key = e.Key + (face ? ":rattan" : ""), Kind = e.Kind, DefaultTint = e.DefaultTint, Vertices = count,
                Positions = P, Normals = N, Rgba = C, Smooth = S, Metal = M, Indices = I.ToArray(),
            };
        }
    }
}
