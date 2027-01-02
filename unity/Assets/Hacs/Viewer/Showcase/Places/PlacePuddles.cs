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
    /// pools. A sheet a couple of centimetres over the terrain; Water.shader cuts it to the noise's shores per pixel, with a rim of wet mud round them.
    /// </summary>
    public static class PlacePuddles
    {
        /// <summary>
        /// The pools' level in the noise, the field's step (m) and the reach about the floor's middle (m). The page fills to ENV.terrain.puddles (0.4, a third of the
        /// ground) but only where its grained, bumped normal is within 0.97 of up, which dries the shallow hollows' rims; a sheet over the terrain's smooth normal
        /// at 0.4 stood half the field under water against the page's scattered pools. 0.3 (a fifth of the ground before the wear) by eye against the page's still.
        /// </summary>
        public const double Level = 0.3, Cell = 0.5, Reach = 110, Over = 0.02;
        /// <summary>The water's depth (m) a unit of the noise's level under the shore (the pools' middles a few centimetres, their rims a film).</summary>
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
        /// landscape's water (<see cref="PlaceLandscapeStage.WaterLook.Pool"/>; the frame mirrored); none where that shader is missing.</para>
        public static GameObject Lay(Terrain terrain, NearMapData near, double wet, double halfX, double halfZ, Transform parent, Func<double, double, bool> skip = null)
        {
            if (wet < 0.3) return null;
            return Sheet(terrain, (x, zUnity) => skip != null && skip(x, zUnity) ? Math.Min(At(near, x, -zUnity), -0.3) : At(near, x, -zUnity), Math.Min(Reach, LandTune.TerrainMapHalf * 0.86), 0, 0, parent);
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
            double dry = Math.Max(LowLeast, LowDry * (1 - wet) / 0.7);
            return Sheet(terrain, (x, zUnity) => low(x, zUnity) is double deep && deep > 0.004 ? (deep - dry) / Deep : -0.6, reach, middleX, middleZ, parent);
        }

        /// <summary>The depth (m) of a low's rim that stays dry on the least wet day that stands pools.</summary>
        public static double LowDry = 0.03;
        /// <summary>And on the wettest: the ground drinks the shallowest of it.</summary>
        public static double LowLeast = 0.012;

        /// <summary>The sheet of water where <paramref name="share"/> (Unity x, z) is positive: its depth there the value times <see cref="Deep"/>.</summary>
        private static GameObject Sheet(Terrain terrain, Func<double, double, double> share, double reach, double middleX, double middleZ, Transform parent)
        {
            int n = (int)(2 * reach / Cell) + 1;
            var value = new double[n * n];
            Vector3 origin = terrain.transform.position;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    double x = middleX - reach + i * Cell, zUnity = middleZ - reach + j * Cell;
                    double v = share(x, zUnity);
                    // (level ground only: the terrain's slope here)
                    Vector3 normal = terrain.terrainData.GetInterpolatedNormal((float)((x - origin.x) / terrain.terrainData.size.x), (float)((zUnity - origin.z) / terrain.terrainData.size.z));
                    if (normal.y < 0.97f) v = Math.Min(v, (normal.y - 0.97) * 10 - 0.01);
                    value[j * n + i] = v;
                }
            // (2027, the storm: the sheet was cut to the shore on the cells' own lines and drew angular paper. It now lies over every cell the water or its wet rim can
            // reach, and the shore is the shader's, read per pixel from the same field smoothed (Water.shader PoolAt))
            double least = -(PlaceLandscapeStage.WaterLook.Pool.Rim + PlaceLandscapeStage.WaterLook.Pool.ShoreNoise) / Deep;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var at = new int[n * n];
            int Corner(int i, int j)
            {
                int k = j * n + i;
                if (at[k] > 0) return at[k] - 1;
                float x = (float)(middleX - reach + i * Cell), z = (float)(middleZ - reach + j * Cell);
                vertices.Add(new Vector3(x, terrain.SampleHeight(new Vector3(x, 0, z)) + origin.y + (float)Over, z));
                at[k] = vertices.Count;
                return vertices.Count - 1;
            }
            // (a cell's reach past itself: the smoothing's and the bend's, a texel each way)
            double Near(int i, int j)
            {
                double most = double.NegativeInfinity;
                for (int b = Math.Max(0, j - 1); b <= Math.Min(n - 1, j + 2); b++)
                    for (int a = Math.Max(0, i - 1); a <= Math.Min(n - 1, i + 2); a++) most = Math.Max(most, value[b * n + a]);
                return most;
            }
            bool water = false;
            for (int j = 0; j < n - 1; j++)
                for (int i = 0; i < n - 1; i++)
                {
                    if (Near(i, j) <= least) continue;
                    water |= value[j * n + i] > 0;
                    int a = Corner(i, j), b = Corner(i + 1, j), c = Corner(i + 1, j + 1), d = Corner(i, j + 1);
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(a); triangles.Add(d); triangles.Add(c);
                }
            if (!water) return null;
            var mesh = new Mesh { name = "Place puddles", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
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
            Material pool = PlaceLandscapeStage.MakeWater(PlaceLandscapeStage.WaterLook.Pool);
            if (pool != null && !pool.HasProperty("_PoolMap")) { UnityEngine.Object.DestroyImmediate(pool); pool = null; }   // (the old water shader: its sheet would be whole cells)
            if (pool != null)
            {
                pool.name = "Place puddles";
                var map = new Texture2D(n, n, TextureFormat.RHalf, false, true) { name = "Place puddles' depth", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var texels = new ushort[n * n];
                for (int k = 0; k < texels.Length; k++) texels[k] = Mathf.FloatToHalf((float)value[k]);
                map.SetPixelData(texels, 0);
                map.Apply(false, true);
                pool.SetTexture("_PoolMap", map);
                pool.SetVector("_PoolBox", new Vector4((float)(middleX - reach - 0.5 * Cell), (float)(middleZ - reach - 0.5 * Cell), (float)(1 / (n * Cell)), n));
                pool.SetFloat("_PoolDeep", (float)Deep);
                renderer.sharedMaterial = pool;
                renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                go.AddComponent<WaterMirror>();
            }
            else
            {
                // (no shader to cut the shore: no pools, never a field of square sheets)
                UnityEngine.Object.DestroyImmediate(mesh);
                UnityEngine.Object.DestroyImmediate(go);
                return null;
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
            if (renderer != null && renderer.sharedMaterial != null)
            {
                Material pool = renderer.sharedMaterial;
                if (pool.HasProperty("_PoolMap") && pool.GetTexture("_PoolMap") is Texture2D map) UnityEngine.Object.DestroyImmediate(map);
                UnityEngine.Object.DestroyImmediate(pool);
            }
            UnityEngine.Object.DestroyImmediate(pools);
        }
    }
}
