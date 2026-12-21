using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (next20) The pebbles and stones of a dry ground (the weather's finish: PlaceWeatherLook.Pebbles a square metre): the steppe references' gravel lying loose over
    /// the dun earth, a hand's breadth most of them, a few stones the size of a head. Low stones of a few triangles each, made here (an octahedron rounded and knocked
    /// about by a hash), laid on the near ground drawn round the floor's middle, thinning out to <see cref="Reach"/> m, on the Forest shader in the place's rock and
    /// soil colours (warmed as the ground is) over the rock scan's grain; drawn from one buffer of their places (as PlacePlants' tufts), casting no shadow.
    /// Decoration only: the sim is never asked.
    /// </summary>
    public sealed class PlacePebbles : IDisposable
    {
        /// <summary>How far round the floor's middle (m) they lie; the share of them that are stones (larger); a pebble's size (m, least and most) and a stone's.</summary>
        public static float Reach = 48f, StoneShare = 0.1f, PebbleLow = 0.05f, PebbleHigh = 0.15f, StoneLow = 0.2f, StoneHigh = 0.5f;
        public const int Shapes = 4;

        public int Count { get; private set; }

        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Material> _materials = new List<Material>();
        private readonly List<(Mesh mesh, Material material, int first, int count, MaterialPropertyBlock block)> _batches = new List<(Mesh, Material, int, int, MaterialPropertyBlock)>();
        private GraphicsBuffer _buffer;
        private Bounds _bounds;

        /// <summary>The pebbles of <paramref name="key"/> (null where its weather lays none, or the build lacks the shader), on <paramref name="height"/> (Unity x, z).</summary>
        public static PlacePebbles Lay(string key, Func<float, float, float> height, Color rock, Color soil, float perSquareMetre)
        {
            if (perSquareMetre <= 0f || height == null || ShowcaseForest.Load == null) return null;
            Shader shader = Shader.Find("Hacs/Showcase/Forest");
            if (shader == null || !shader.isSupported) return null;
            var p = new PlacePebbles(key, shader, height, rock, soil, perSquareMetre);
            return p.Count > 0 ? p : null;
        }

        private PlacePebbles(string key, Shader shader, Func<float, float, float> height, Color rock, Color soil, float perSquareMetre)
        {
            var random = new System.Random(PlaceLandscape.Hash(key) ^ 0x5eb1e5);
            for (int s = 0; s < Shapes; s++) _meshes.Add(Stone(random));
            Texture grain = ShowcaseForest.Load("Assets/ThirdParty/AmbientCG/Rock030/Rock030_2K-JPG_Color.jpg", typeof(Texture2D)) as Texture;
            // (two materials: the rock's grey and the soil's own colour, each varied a little within, Tint to Tint2)
            foreach (Color colour in new[] { rock, Color.Lerp(rock, soil, 0.6f) })
            {
                var m = new Material(shader) { name = "PlacePebbles " + key, hideFlags = HideFlags.DontSave, enableInstancing = true };
                if (grain != null) m.SetTexture("_BaseMap", grain);
                PlacePlants.Stone(m, colour);
                m.SetColor("_Tint2", m.GetColor("_Tint") * 0.8f);
                m.SetFloat("_Rough", 1f);
                _materials.Add(m);
            }
            // (sown uniformly over the disc, then thinned with distance: all of them within a third of the reach, a quarter at its edge)
            int tries = (int)(perSquareMetre * Mathf.PI * Reach * Reach);
            var lists = new List<Matrix4x4>[Shapes * 2];
            for (int k = 0; k < lists.Length; k++) lists[k] = new List<Matrix4x4>();
            _bounds = new Bounds(Vector3.zero, Vector3.zero);
            for (int i = 0; i < tries; i++)
            {
                double r = Math.Sqrt(random.NextDouble()) * Reach, a = random.NextDouble() * 2 * Math.PI;
                double keep = r < Reach / 3 ? 1 : 1 - 0.75 * (r - Reach / 3) / (Reach * 2 / 3);
                double u = random.NextDouble(), size = random.NextDouble(), turn = random.NextDouble() * 360, tilt = random.NextDouble();
                if (random.NextDouble() > keep) continue;
                bool stone = u < StoneShare;
                // (the sizes skewed small: most pebbles near the least)
                float s = stone ? Mathf.Lerp(StoneLow, StoneHigh, (float)(size * size)) : Mathf.Lerp(PebbleLow, PebbleHigh, (float)(size * size));
                float x = (float)(Math.Cos(a) * r), z = (float)(Math.Sin(a) * r);
                float y = height(x, z) - s * 0.28f;
                var at = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler((float)(tilt - 0.5) * 18f, (float)turn, (float)(size - 0.5) * 14f), new Vector3(s, s * 0.62f, s * (0.8f + 0.4f * (float)tilt)));
                int list = (i % Shapes) * 2 + (u < 0.5 ? 0 : 1);
                lists[list].Add(at);
                _bounds.Encapsulate(new Vector3(x, y, z));
                Count++;
            }
            if (Count == 0) return;
            _bounds.Expand(2f * StoneHigh + 1f);
            var all = new List<Matrix4x4>(Count);
            for (int k = 0; k < lists.Length; k++)
            {
                if (lists[k].Count == 0) continue;
                var block = new MaterialPropertyBlock();
                block.SetInt("_HacsTuftBase", all.Count);
                _batches.Add((_meshes[k / 2], _materials[k % 2], all.Count, lists[k].Count, block));
                all.AddRange(lists[k]);
            }
            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, all.Count, 64);
            _buffer.SetData(all);
            foreach (var b in _batches) b.block.SetBuffer("_HacsTufts", _buffer);
            Debug.Log("[places] " + key + ": " + Count + " pebbles and stones to " + Reach + " m (" + (Count * _meshes[0].GetIndexCount(0) / 3) + " triangles)");
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        private void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            foreach (var b in _batches)
                Graphics.DrawMeshInstancedProcedural(b.mesh, 0, b.material, _bounds, b.count, b.block, ShadowCastingMode.Off, true, 0, camera, LightProbeUsage.Off);
        }

        /// <summary>A stone a unit across: an octahedron cut once (32 faces), its corners pushed out to a ball and knocked about, flat-shaded edges kept soft.</summary>
        internal static Mesh Stone(System.Random random)
        {
            var corners = new List<Vector3> { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[] faces = { 2, 4, 0, 2, 0, 5, 2, 5, 1, 2, 1, 4, 3, 0, 4, 3, 5, 0, 3, 1, 5, 3, 4, 1 };
            var mids = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long k = Math.Min(a, b) * 1000L + Math.Max(a, b);
                if (mids.TryGetValue(k, out int at)) return at;
                corners.Add(((corners[a] + corners[b]) * 0.5f).normalized);
                return mids[k] = corners.Count - 1;
            }
            var tris = new List<int>();
            for (int f = 0; f < faces.Length; f += 3)
            {
                int a = faces[f], b = faces[f + 1], c = faces[f + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                tris.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
            }
            var verts = new Vector3[corners.Count];
            var uv = new Vector2[corners.Count];
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 v = corners[i] * (0.38f + 0.2f * (float)random.NextDouble());
                if (v.y < 0) v.y *= 0.5f;   // (a flat underside: it lies, it does not roll)
                verts[i] = v;
                uv[i] = new Vector2(v.x + v.y * 0.5f + 0.5f, v.z - v.y * 0.5f + 0.5f) * 0.35f;
            }
            var mesh = new Mesh { name = "PlacePebble", hideFlags = HideFlags.DontSave, vertices = verts, uv = uv, triangles = tris.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            _buffer?.Release(); _buffer = null;
            foreach (Material m in _materials) if (m != null) UnityEngine.Object.DestroyImmediate(m);
            foreach (Mesh m in _meshes) if (m != null) UnityEngine.Object.DestroyImmediate(m);
            _materials.Clear(); _meshes.Clear(); _batches.Clear();
        }
    }
}
