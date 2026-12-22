using System;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (final) A meadow's flowers in drifts, one field for near and far, a shared piece any green place switches on through its weather's finish
    /// (PlaceWeatherLook.Flowers: clusters of heads a square metre inside a drift; 0 none). The owner's meadow reference has pale drifts of white flowers over the whole
    /// near land; the blades' own petals (PlaceBlades.hlsl) end with the blades at 40 m and stood in a noise of their own. Here: <see cref="Drift"/> says where a
    /// drift lies (Unity x, z); a small picture of it over the near Terrain is a shader global (_HacsFlowerDrift, _HacsFlowerDriftSpan) the blades read for their
    /// petals; and the same field sows low clusters of flower heads over the near Terrain, which read as pale patches from the wide views and as flowers among the
    /// blades near. The clusters are drawn as the pebbles and the landscape's feet are (one buffer of their places, the Forest shader, so the sun, the cloud's
    /// shadow and the haze are the land's), in cells <see cref="Cell"/> m across culled by the view and past <see cref="Reach"/> m; no shadows cast. None on bare
    /// earth or rock (the Terrain's own splat). Unity's Terrain details were tried first and drew nothing from a prototype made at run time. Decoration only: the
    /// sim is never asked.
    /// </summary>
    public sealed class PlaceFlowerDrifts : IDisposable
    {
        /// <summary>A drift's size (m: the broad and the fine noise), the noise's edge (a drift where it passes <see cref="EdgeLow"/>, whole at <see cref="EdgeHigh"/>).</summary>
        public static float Broad = 34f, Fine = 9f, EdgeLow = 0.56f, EdgeHigh = 0.66f;
        /// <summary>How far from the camera a cell of clusters is drawn (m), a cell's side (m), a head's size (m), a cluster's spread (m) and the heads' height over the ground (m, least and most).</summary>
        public static float Reach = 420f, Cell = 64f, Head = 0.085f, Spread = 0.55f, Low = 0.22f, High = 0.5f;
        public static int Heads = 7;
        /// <summary>A petal's albedo against its colour (as the blades' PL_PETAL: white at the sun's full strength went over the bloom's threshold).</summary>
        public static float Petal = 0.5f;
        /// <summary>The drift picture's side (texels over the near Terrain).</summary>
        public const int Texels = 256;

        private static readonly int DriftId = Shader.PropertyToID("_HacsFlowerDrift"), SpanId = Shader.PropertyToID("_HacsFlowerDriftSpan");
        private static Texture2D _picture;

        public int Count { get; private set; }
        public int Triangles { get; private set; }

        private Mesh _mesh;
        private readonly System.Collections.Generic.List<Material> _materials = new System.Collections.Generic.List<Material>();
        private readonly System.Collections.Generic.List<(Material material, Bounds bounds, int count, MaterialPropertyBlock block)> _batches = new System.Collections.Generic.List<(Material, Bounds, int, MaterialPropertyBlock)>();
        private GraphicsBuffer _buffer;

        /// <summary>How much of a drift stands at Unity (<paramref name="x"/>, <paramref name="z"/>): 0 none, 1 its heart. Pure.</summary>
        public static double Drift(double x, double z)
        {
            double n = Hacs.Viewer.Land.EnvNoise.Value(x / Broad + 17.3, z / Broad + 5.1, 91) * 0.62 + Hacs.Viewer.Land.EnvNoise.Value(x / Fine + 3.7, z / Fine + 11.9, 92) * 0.38;
            double t = Math.Min(1, Math.Max(0, (n - EdgeLow) / Math.Max(1e-6, EdgeHigh - EdgeLow)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>No drifts: the blades' flowers stand in their own noise again.</summary>
        public static void Clear() => Shader.SetGlobalVector(SpanId, Vector4.zero);

        /// <summary>
        /// The drifts laid on <paramref name="terrain"/> (the near one) at <paramref name="perSquareMetre"/> clusters inside a drift, in the place's flower colours:
        /// the picture for the blades and the clusters of heads. Null where there is nothing to lay.
        /// </summary>
        public static PlaceFlowerDrifts Lay(Terrain terrain, float perSquareMetre, Color first, Color second, int grassLayer = 0, int dryLayer = 1)
        {
            Clear();
            if (terrain == null || terrain.terrainData == null || perSquareMetre <= 0f) return null;
            TerrainData data = terrain.terrainData;
            Vector3 at = terrain.GetPosition(), size = data.size;
            // the picture for the blades
            if (_picture == null)
                _picture = new Texture2D(Texels, Texels, TextureFormat.R8, false, true) { name = "Flower drifts", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new byte[Texels * Texels];
            for (int j = 0; j < Texels; j++)
                for (int i = 0; i < Texels; i++)
                    pixels[j * Texels + i] = (byte)Math.Round(255 * Drift(at.x + (i + 0.5) / Texels * size.x, at.z + (j + 0.5) / Texels * size.z));
            _picture.SetPixelData(pixels, 0);
            _picture.Apply(false);
            Shader.SetGlobalTexture(DriftId, _picture);
            Shader.SetGlobalVector(SpanId, new Vector4(at.x, at.z, 1f / size.x, 1f / size.z));
            Shader shader = Shader.Find("Hacs/Showcase/Forest");
            if (shader == null || !shader.isSupported) return null;
            var drifts = new PlaceFlowerDrifts(terrain, shader, perSquareMetre, first, second, grassLayer, dryLayer);
            if (drifts.Count > 0) return drifts;
            drifts.Dispose();
            return null;
        }

        private PlaceFlowerDrifts(Terrain terrain, Shader shader, float perSquareMetre, Color first, Color second, int grassLayer, int dryLayer)
        {
            TerrainData data = terrain.terrainData;
            Vector3 at = terrain.GetPosition(), size = data.size;
            _mesh = Cluster();
            foreach (Color colour in new[] { first, second })
            {
                var m = new Material(shader) { name = "Flower drift heads", hideFlags = HideFlags.DontSave, enableInstancing = true };
                Color petal = colour.linear * Petal;
                m.SetColor("_Tint", petal); m.SetColor("_Tint2", petal * 0.9f);
                m.SetFloat("_Foliage", 0f); m.SetFloat("_VertexShade", 1f); m.SetFloat("_Rough", 1f); m.SetFloat("_Cull", 0f);
                _materials.Add(m);
            }
            int alpha = data.alphamapResolution;
            float[,,] splat = data.alphamapLayers > 0 ? data.GetAlphamaps(0, 0, alpha, alpha) : null;
            var chance = new System.Random(9173);
            int cells = Mathf.Max(1, Mathf.CeilToInt(size.x / Cell)), cellsZ = Mathf.Max(1, Mathf.CeilToInt(size.z / Cell));
            // (three in four clusters the first colour (the white), the rest the second)
            var lists = new System.Collections.Generic.List<Matrix4x4>[cells * cellsZ * 2];
            for (double z = at.z + 0.5; z < at.z + size.z; z += 1.0)
                for (double x = at.x + 0.5; x < at.x + size.x; x += 1.0)
                {
                    double want = Drift(x, z) * perSquareMetre, u = chance.NextDouble();
                    if (want <= 0) continue;
                    if (splat != null)
                    {
                        int ai = Mathf.Clamp(Mathf.RoundToInt((float)((x - at.x) / size.x) * (alpha - 1)), 0, alpha - 1), aj = Mathf.Clamp(Mathf.RoundToInt((float)((z - at.z) / size.z) * (alpha - 1)), 0, alpha - 1);
                        float green = (grassLayer < data.alphamapLayers ? splat[aj, ai, grassLayer] : 0f) + (dryLayer < data.alphamapLayers ? splat[aj, ai, dryLayer] : 0f);
                        want *= Mathf.SmoothStep(0.55f, 0.9f, green);
                    }
                    // (a whole count: the fraction is the chance of one more)
                    int n = (int)Math.Floor(want) + (u < want - Math.Floor(want) ? 1 : 0);
                    for (int k = 0; k < n; k++)
                    {
                        float px = (float)(x + chance.NextDouble() - 0.5), pz = (float)(z + chance.NextDouble() - 0.5), s = Mathf.Lerp(0.8f, 1.25f, (float)chance.NextDouble());
                        var p = new Vector3(px, terrain.SampleHeight(new Vector3(px, 0f, pz)) + at.y, pz);
                        int cell = Mathf.Clamp((int)((px - at.x) / Cell), 0, cells - 1) + cells * Mathf.Clamp((int)((pz - at.z) / Cell), 0, cellsZ - 1);
                        int list = cell * 2 + (chance.NextDouble() < 0.75 ? 0 : 1);
                        (lists[list] ?? (lists[list] = new System.Collections.Generic.List<Matrix4x4>())).Add(Matrix4x4.TRS(p, Quaternion.Euler(0f, (float)chance.NextDouble() * 360f, 0f), Vector3.one * s));
                        Count++;
                    }
                }
            if (Count == 0) return;
            var all = new System.Collections.Generic.List<Matrix4x4>(Count);
            for (int k = 0; k < lists.Length; k++)
            {
                if (lists[k] == null) continue;
                var bounds = new Bounds(lists[k][0].GetColumn(3), Vector3.zero);
                foreach (Matrix4x4 m in lists[k]) bounds.Encapsulate(m.GetColumn(3));
                bounds.Expand(2f);
                var block = new MaterialPropertyBlock();
                block.SetInt("_HacsTuftBase", all.Count);
                _batches.Add((_materials[k % 2], bounds, lists[k].Count, block));
                all.AddRange(lists[k]);
            }
            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, all.Count, 64);
            _buffer.SetData(all);
            foreach (var b in _batches) b.block.SetBuffer("_HacsTufts", _buffer);
            Triangles = Count * (int)(_mesh.GetIndexCount(0) / 3);
            Debug.Log("[places] flower drifts: " + Count + " clusters of " + Heads + " heads on " + terrain.name + " (" + Triangles + " triangles, " + _batches.Count + " batches)");
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += Draw;
        }

        private void Draw(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            Vector3 eye = camera.transform.position;
            foreach (var b in _batches)
            {
                if (b.bounds.SqrDistance(eye) > Reach * Reach) continue;
                Graphics.DrawMeshInstancedProcedural(_mesh, 0, b.material, b.bounds, b.count, b.block, UnityEngine.Rendering.ShadowCastingMode.Off, true, 0, camera, UnityEngine.Rendering.LightProbeUsage.Off);
            }
        }

        public void Dispose()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= Draw;
            Clear();
            _buffer?.Release(); _buffer = null;
            foreach (Material m in _materials) if (m != null) UnityEngine.Object.DestroyImmediate(m);
            if (_mesh != null) UnityEngine.Object.DestroyImmediate(_mesh);
            _materials.Clear(); _batches.Clear(); _mesh = null;
        }

        /// <summary>A cluster of flower heads: each a small flat rosette facing up and an upright one across it (so it shows from above and from a man's height), their
        /// normals up, so a head is lit as the ground it stands on.</summary>
        private static Mesh Cluster()
        {
            var random = new System.Random(4217);
            var p = new System.Collections.Generic.List<Vector3>();
            var n = new System.Collections.Generic.List<Vector3>();
            var c = new System.Collections.Generic.List<Color>();
            var t = new System.Collections.Generic.List<int>();
            void Quad(Vector3 o, Vector3 u, Vector3 v)
            {
                int k = p.Count;
                p.Add(o - u - v); p.Add(o + u - v); p.Add(o + u + v); p.Add(o - u + v);
                for (int q = 0; q < 4; q++) { n.Add(Vector3.up); c.Add(Color.white); }
                t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k); t.Add(k + 3); t.Add(k + 2);
            }
            for (int h = 0; h < Heads; h++)
            {
                float ang = (float)random.NextDouble() * Mathf.PI * 2f, far = Mathf.Sqrt((float)random.NextDouble()) * Spread * 0.5f;
                float tall = Mathf.Lerp(Low, High, (float)random.NextDouble()), s = Head * 0.5f * Mathf.Lerp(0.7f, 1.3f, (float)random.NextDouble());
                var o = new Vector3(Mathf.Cos(ang) * far, tall, Mathf.Sin(ang) * far);
                float turn = (float)random.NextDouble() * Mathf.PI;
                var u = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                Quad(o, u * s, Vector3.Cross(Vector3.up, u) * s);
                Quad(o, u * s, Vector3.up * s * 0.8f);
            }
            var mesh = new Mesh { name = "Flower drift cluster", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(p); mesh.SetNormals(n); mesh.SetColors(c); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
