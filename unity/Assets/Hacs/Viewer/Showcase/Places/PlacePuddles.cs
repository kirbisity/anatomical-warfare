using System;
using System.Collections.Generic;
using Hacs.Viewer.Land;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (next17) The rain standing in the hollows of worn, level ground, as the page's terrain draws it (env/terrain.js: "water stands only in the hollows of worn, level
    /// ground"): where its one smooth noise (a cell 0.9 m, read at xz / 14) is under ENV.terrain.puddles (0.4), on ground worn past half (smoothstep 0.3..0.6 of the
    /// near map's bare share) and level (a normal 0.97 up), within the near map. Agincourt's soaked plough drew a green lawn where the page's is dark mud and sky-white
    /// pools. Drawn as the kit's water is (URP Lit, opaque, smooth): a sheet a couple of centimetres over the terrain, cut to the noise's shores (marching squares).
    /// </summary>
    public static class PlacePuddles
    {
        /// <summary>
        /// The pools' level in the noise, the shores' cell (m) and the reach about the floor's middle (m). The page fills to ENV.terrain.puddles (0.4, a third of the
        /// ground) but only where its grained, bumped normal is within 0.97 of up, which dries the shallow hollows' rims; a sheet over the terrain's smooth normal
        /// at 0.4 stood half the field under water against the page's scattered pools. 0.3 (a fifth of the ground before the wear) by eye against the page's still.
        /// </summary>
        public const double Level = 0.3, Cell = 0.5, Reach = 110, Over = 0.02;
        /// <summary>The water's colour and smoothness (by eye: the plough's brown under a few centimetres, a still surface).</summary>
        public static Color Colour = new Color(0.3f, 0.29f, 0.27f);
        public static float Smooth = 0.93f;
        /// <summary>(live11) The water's mirror at every angle (URP's metallic: its F0 the colour's share): seen down from a man's height or the fixed pose a
        /// dielectric's 2% drew the pools near the eye as black holes, where Agincourt's page and a wet field mirror the grey sky in them. With the colour's grey
        /// 0.3 at 0.55 a quarter of the sky stands in them at any angle, the mud's brown faint under it.</summary>
        public static float Metal = 0.55f;
        /// <summary>(the meadow's variants) The pools drawn as the landscape's water (soft wandering shores, the frame mirrored), and the water's depth (m) a unit
        /// of the noise's level under the shore (the pools' middles a few centimetres, their rims a film).</summary>
        public static bool Soft = true;
        public static double Deep = 0.5;

        /// <summary>The water's share at the source's (x, z), positive inside a pool: the noise under its level, on worn ground, times the weather's wet.</summary>
        public static double At(NearMapData map, double x, double z)
        {
            double hollow = EnvNoise.At(x / 14.0 + 0.71, z / 14.0 + 0.29, 0);
            double worn = PlaceGround.MapAt(map, x, z, 3);
            return Math.Min(Level - hollow, (worn - 0.45) * 0.2);
        }

        /// <summary>Lay the pools on <paramref name="terrain"/> (null where none stand); <paramref name="wet"/> under 0.3 stands none (a damp day's ground holds no pools).</summary>
        /// <para>(the meadow's variants) <paramref name="skip"/>: where (Unity x, z) no pool is laid (a card's own mud, which stands its own: PlaceWorks). Drawn as the
        /// landscape's water (<see cref="PlaceLandscapeStage.WaterLook.Pool"/>: each corner carries its depth, so the shore thins out and wanders; the frame mirrored),
        /// the smooth sheet only where that shader is missing.</para>
        public static GameObject Lay(Terrain terrain, NearMapData map, double wet, double halfX, double halfZ, Transform parent, Func<double, double, bool> skip = null)
        {
            if (wet < 0.3) return null;
            return Sheet(terrain, (x, zUnity) => skip != null && skip(x, zUnity) ? Math.Min(At(map, x, -zUnity), -0.01) : At(map, x, -zUnity), Math.Min(Reach, LandTune.TerrainMapHalf * 0.86), 0, 0, parent);
        }

        /// <summary>
        /// (12-25, the coordinator: rain's pools belong to the shared weather at every place, Dunnottar's road and moor too) The rain standing in a place's own lows,
        /// on any Terrain, the stage's or not: <paramref name="low"/> is the place's map of them, the depth (m) under a low's rim at (Unity x, z), positive inside a
        /// rut or hollow and nothing or less outside. Laid within <paramref name="reach"/> m of (<paramref name="middleX"/>, <paramref name="middleZ"/>), on level
        /// ground only, drawn as every place's pools are. <paramref name="wet"/> is the weather's (PlaceLookApplier.Resolve(place).Data.Wet): under 0.3 none stand,
        /// and a low fills with it, a shallow one last (its rim's <see cref="LowDry"/> m stay dry at 0.3, none at 1). Null: none. Gone with <see cref="Remove"/>.
        /// </summary>
        public static GameObject LayLows(Terrain terrain, Func<double, double, double> low, double wet, double reach, double middleX, double middleZ, Transform parent)
        {
            if (wet < 0.3 || terrain == null || low == null) return null;
            double dry = LowDry * (1 - wet) / 0.7;
            return Sheet(terrain, (x, zUnity) => (low(x, zUnity) - dry) / Deep, reach, middleX, middleZ, parent);
        }

        /// <summary>The depth (m) of a low's rim that stays dry on the least wet day that stands pools.</summary>
        public static double LowDry = 0.03;

        /// <summary>The sheet of water where <paramref name="water"/> (Unity x, z) is positive: its depth there the value times <see cref="Deep"/>.</summary>
        private static GameObject Sheet(Terrain terrain, Func<double, double, double> water, double reach, double middleX, double middleZ, Transform parent)
        {
            int n = (int)(2 * reach / Cell) + 1;
            var value = new double[n * n];
            Vector3 origin = terrain.transform.position;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    double x = middleX - reach + i * Cell, zUnity = middleZ - reach + j * Cell;
                    double v = water(x, zUnity);
                    // (level ground only: the terrain's slope here)
                    Vector3 normal = terrain.terrainData.GetInterpolatedNormal((float)((x - origin.x) / terrain.terrainData.size.x), (float)((zUnity - origin.z) / terrain.terrainData.size.z));
                    if (normal.y < 0.97f) v = Math.Min(v, -0.01);
                    value[j * n + i] = v;
                }
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var corner = new Vector2[4];
            var val = new double[4];
            var poly = new List<Vector2>(8);
            var deep = new List<float>(8);
            var depths = new List<Vector2>();
            for (int j = 0; j < n - 1; j++)
                for (int i = 0; i < n - 1; i++)
                {
                    val[0] = value[j * n + i]; val[1] = value[j * n + i + 1]; val[2] = value[(j + 1) * n + i + 1]; val[3] = value[(j + 1) * n + i];
                    if (val[0] <= 0 && val[1] <= 0 && val[2] <= 0 && val[3] <= 0) continue;
                    float x0 = (float)(middleX - reach + i * Cell), z0 = (float)(middleZ - reach + j * Cell), c = (float)Cell;
                    corner[0] = new Vector2(x0, z0); corner[1] = new Vector2(x0 + c, z0); corner[2] = new Vector2(x0 + c, z0 + c); corner[3] = new Vector2(x0, z0 + c);
                    poly.Clear(); deep.Clear();
                    for (int k = 0; k < 4; k++)
                    {
                        int m = (k + 1) % 4;
                        if (val[k] > 0) { poly.Add(corner[k]); deep.Add((float)(val[k] * Deep)); }
                        if ((val[k] > 0) != (val[m] > 0)) { poly.Add(Vector2.Lerp(corner[k], corner[m], (float)(val[k] / (val[k] - val[m])))); deep.Add(0f); }
                    }
                    if (poly.Count < 3) continue;
                    int first = vertices.Count;
                    for (int k = 0; k < poly.Count; k++)
                    {
                        Vector2 p = poly[k];
                        vertices.Add(new Vector3(p.x, terrain.SampleHeight(new Vector3(p.x, 0, p.y)) + origin.y + (float)Over, p.y));
                        depths.Add(new Vector2(deep[k], 0f));
                    }
                    for (int k = 1; k < poly.Count - 1; k++) { triangles.Add(first); triangles.Add(first + k + 1); triangles.Add(first + k); }
                }
            if (triangles.Count == 0) return null;
            var mesh = new Mesh { name = "Place puddles", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(1, depths);
            mesh.SetTriangles(triangles, 0);
            var normals = new Vector3[vertices.Count];
            for (int k = 0; k < normals.Length; k++) normals[k] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            var go = new GameObject("Place puddles") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbesAndSkybox;
            Material pool = Soft ? PlaceLandscapeStage.MakeWater(PlaceLandscapeStage.WaterLook.Pool) : null;
            Shader lit = pool != null ? null : Shader.Find("Universal Render Pipeline/Lit");
            if (pool != null)
            {
                pool.name = "Place puddles";
                renderer.sharedMaterial = pool;
                renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                go.AddComponent<WaterMirror>();
            }
            else if (lit != null)
            {
                // (muddy water, smooth: by the Fresnel it is the sky's grey-white seen low and the mud's brown seen down into, the page's mirrored pools)
                var water = new Material(lit) { hideFlags = HideFlags.DontSave, name = "Place puddles" };
                water.SetColor("_BaseColor", Colour);
                water.SetFloat("_Smoothness", Smooth);
                water.SetFloat("_Metallic", Metal);
                water.SetFloat("_EnvironmentReflections", 1f);
                renderer.sharedMaterial = water;
            }
            return go;
        }

        /// <summary>The pools and their mesh gone.</summary>
        public static void Remove(GameObject pools)
        {
            if (pools == null) return;
            MeshFilter filter = pools.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null) UnityEngine.Object.DestroyImmediate(filter.sharedMesh);
            MeshRenderer renderer = pools.GetComponent<MeshRenderer>();
            if (renderer != null && renderer.sharedMaterial != null) UnityEngine.Object.DestroyImmediate(renderer.sharedMaterial);
            UnityEngine.Object.DestroyImmediate(pools);
        }
    }
}
