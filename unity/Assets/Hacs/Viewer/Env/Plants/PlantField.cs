using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Env.Plants
{
    /// <summary>
    /// The grass, trees and rocks of a place on the GPU (slice L3): uploads the arrays <see cref="PlantBuild"/> made as ComputeBuffers and draws them each
    /// frame with <c>Graphics.DrawMeshInstancedProcedural</c> through the Hacs/Grass, Hacs/Crowns, Hacs/Trunks and Hacs/Rocks shaders. All data stays in the JS's
    /// axes; the shaders mirror z on output. The air's uniforms (uEnvTime, uEnvSunDir, ...) are EnvGlobals's.
    /// </summary>
    public sealed class PlantField : IDisposable
    {
        private sealed class Batch
        {
            public Mesh Mesh;
            public Material Material;
            public int Count;
            public int Full;
            public Bounds Bounds;
            public ComputeBuffer[] Buffers;
            public int Ring = -1;
            public float Width;
        }

        private readonly List<Batch> draws = new List<Batch>();
        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        private Texture2D leaves;

        public int InstanceCount
        {
            get { int sum = 0; foreach (Batch d in draws) sum += d.Count; return sum; }
        }

        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, new Vector3(1e5f, 1e5f, 1e5f));

        /// <summary>The GameAssets key of the page's leaf atlas (trees.js envLeafTexture, taken from the page: unity/Tools~/assets/leafatlas.mjs).</summary>
        public const string LeafAtlasKey = "env/leaf-atlas";
        private const string PlaceholderName = "PlantLeafPlaceholder";

        /// <summary>The page's leaf atlas (1536 x 1536, linear, mipmapped), or the placeholder where the asset is missing.</summary>
        public static Texture2D LeafAtlas(out bool placeholder)
        {
            placeholder = !Hacs.Assets.GameAssets.Has(LeafAtlasKey);
            if (!placeholder)
            {
                try { return Hacs.Assets.GameAssets.Texture(LeafAtlasKey); }
                catch (Exception) { placeholder = true; }
            }
            Texture2D stand = PlaceholderAtlas();
            stand.name = PlaceholderName;
            return stand;
        }

        /// <summary>A leaf atlas stand-in: three by three tiles of soft round leaves, white with an alpha that is 1 in the middle of each leaf (the real one is painted by the page: see the L3 report).</summary>
        public static Texture2D PlaceholderAtlas()
        {
            int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color32[size * size];
            int tile = size / (int)PlantTables.Atlas;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = ((x % tile) + 0.5f) / tile * 2 - 1, v = ((y % tile) + 0.5f) / tile * 2 - 1;
                    float d = Mathf.Sqrt(u * u + v * v);
                    byte a = (byte)(Mathf.Clamp01((0.95f - d) * 5f) * 255);
                    pixels[y * size + x] = new Color32(190, 190, 190, a);
                }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }

        /// <summary>The atlas from bytes the page baked (RGBA, size x size, rows from the bottom as three's DataTexture lays them).</summary>
        public static Texture2D AtlasFromBytes(byte[] rgba, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.LoadRawTextureData(rgba);
            tex.Apply(true);
            return tex;
        }

        private ComputeBuffer Upload(float[] data, int stride)
        {
            var buffer = new ComputeBuffer(Math.Max(1, data.Length / stride), stride * sizeof(float));
            buffer.SetData(data);
            return buffer;
        }

        /// <summary>The unit quad of a leaf card, corners (-1, -1)..(1, 1) in xy.</summary>
        public static Mesh CardMesh()
        {
            var mesh = new Mesh { name = "PlantCard" };
            mesh.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0), new Vector3(-1, 1, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.bounds = Everywhere;
            return mesh;
        }

        /// <summary>One blade: aBlade in xy (grass.js envBladeGeometry).</summary>
        public static Mesh BladeMesh(int segments)
        {
            PlantBuild.BladeGeometry(segments, out float[] blade, out int[] index);
            var verts = new Vector3[blade.Length / 2];
            for (int i = 0; i < verts.Length; i++) verts[i] = new Vector3(blade[i * 2], blade[i * 2 + 1], 0);
            var mesh = new Mesh { name = "PlantBlade" };
            mesh.vertices = verts;
            mesh.triangles = index;
            mesh.bounds = Everywhere;
            return mesh;
        }

        public static Mesh TubeMesh(int sides, int rings)
        {
            PlantBuild.TrunkTube(sides, rings, out float[] pos, out int[] idx);
            var verts = new Vector3[pos.Length / 3];
            for (int i = 0; i < verts.Length; i++) verts[i] = new Vector3(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]);
            var mesh = new Mesh { name = "PlantTube", indexFormat = verts.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = verts;
            mesh.triangles = idx;
            mesh.bounds = Everywhere;
            return mesh;
        }

        /// <summary>The rocks' one mesh, positions and normals in the JS's axes (the shader mirrors z).</summary>
        public static Mesh RockMeshOf(RockMesh rocks)
        {
            int n = rocks.Vertices;
            var pos = new Vector3[n];
            var nor = new Vector3[n];
            var tone = new Vector4[n];
            var up = new Vector2[n];
            var tri = new int[n];
            for (int i = 0; i < n; i++)
            {
                pos[i] = new Vector3(rocks.Position[i * 3], rocks.Position[i * 3 + 1], rocks.Position[i * 3 + 2]);
                nor[i] = new Vector3(rocks.Normal[i * 3], rocks.Normal[i * 3 + 1], rocks.Normal[i * 3 + 2]);
                tone[i] = new Vector4(rocks.ARock[i * 4], rocks.ARock[i * 4 + 1], rocks.ARock[i * 4 + 2], rocks.ARock[i * 4 + 3]);
                up[i] = new Vector2(rocks.AUp[i], 0);
                tri[i] = i;
            }
            var mesh = new Mesh { name = "PlantRocks", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = pos;
            mesh.normals = nor;
            mesh.SetUVs(0, new List<Vector4>(tone));
            mesh.SetUVs(1, new List<Vector2>(up));
            mesh.triangles = tri;
            mesh.bounds = Everywhere;
            return mesh;
        }

        private Material Make(string shader)
        {
            Shader found = ShaderLookup.Find(shader);
            if (found == null) throw new InvalidOperationException("Shader " + shader + " is not in the project");
            var material = new Material(found) { hideFlags = HideFlags.HideAndDontSave };
            owned.Add(material);
            return material;
        }

        /// <summary>Build the draws of a place from the planting's output. <paramref name="atlas"/> null takes the placeholder.</summary>
        public void Load(PlantPlace place, List<TreeBand> bands, RockMesh rocks, GrassRing[] grass, Texture2D atlas)
        {
            // (The page's atlas from GameAssets is the project's own asset, not ours to destroy; a placeholder or a texture handed in is.)
            leaves = atlas != null ? atlas : LeafAtlas(out bool placeholder);
            if (atlas != null || leaves.name == PlaceholderName) owned.Add(leaves);
            Mesh card = CardMesh();
            owned.Add(card);
            foreach (TreeBand band in bands)
            {
                Material crowns = Make("Hacs/Crowns");
                var buffers = new[] { Upload(band.ATree, 4), Upload(band.ACard, 4), Upload(band.AShell, 4), Upload(band.ATint, 4) };
                crowns.SetBuffer("bTree", buffers[0]); crowns.SetBuffer("bCard", buffers[1]); crowns.SetBuffer("bShell", buffers[2]); crowns.SetBuffer("bTint", buffers[3]);
                crowns.SetTexture("_Leaves", leaves);
                crowns.SetFloat("uCut", (float)PlantTables.Cut[Math.Min(band.Order, PlantTables.Cut.Length - 1)]);
                draws.Add(new Batch { Mesh = card, Material = crowns, Count = band.Cards, Full = band.Cards, Bounds = Everywhere, Buffers = buffers });
                if (band.Woods > 0)
                {
                    Band spec = PlantTables.Bands[band.Order];
                    Mesh tube = TubeMesh(spec.Sides, spec.Rings);
                    owned.Add(tube);
                    Material trunks = Make("Hacs/Trunks");
                    var wood = new[] { Upload(band.BTree, 4), Upload(band.BFrom, 4), Upload(band.BTo, 4), Upload(band.BBark, 4) };
                    trunks.SetBuffer("bTree", wood[0]); trunks.SetBuffer("bFrom", wood[1]); trunks.SetBuffer("bTo", wood[2]); trunks.SetBuffer("bBark", wood[3]);
                    draws.Add(new Batch { Mesh = tube, Material = trunks, Count = band.Woods, Full = band.Woods, Bounds = Everywhere, Buffers = wood });
                }
            }
            if (rocks != null && rocks.Vertices > 0)
            {
                Mesh mesh = RockMeshOf(rocks);
                owned.Add(mesh);
                draws.Add(new Batch { Mesh = mesh, Material = Make("Hacs/Rocks"), Count = 0, Full = 0, Bounds = Everywhere, Buffers = new ComputeBuffer[0] });
            }
            for (int ring = 0; ring < grass.Length; ring++)
            {
                GrassLayer layer = PlantTables.GrassLayers[ring];
                Mesh blade = BladeMesh(layer.Segments);
                owned.Add(blade);
                Material material = Make("Hacs/Grass");
                ComputeBuffer roots = Upload(grass[ring].Roots, 4);
                material.SetBuffer("bRoot", roots);
                double inner = ring == 0 ? 0 : PlantTables.GrassLayers[ring - 1].Tile * 0.4;
                material.SetVector("uLayer", new Vector4((float)layer.Tile, (float)layer.Width, (float)layer.Tall, (float)inner));
                material.SetVector("uBlades", new Vector4((float)place.GrassLo, (float)place.GrassHi, ring == 0 ? 0 : (float)place.GrassFlowers, Mathf.Min(0.85f, 0.35f + 0.25f * ring)));
                material.SetFloat("uRoot", (float)layer.Root);
                material.SetColor("uGrass", Hex(place.GroundGrass));
                material.SetColor("uDry", Hex(place.GroundDry));
                int[] flowers = place.FlowerColours ?? new int[0];
                int a = flowers.Length > 0 ? flowers[0] : 0xffffff;
                int b = flowers.Length > 1 ? flowers[1] : a;
                material.SetColor("uFlowerA", Hex(a));
                material.SetColor("uFlowerB", Hex(b));
                draws.Add(new Batch { Mesh = blade, Material = material, Count = layer.Count, Full = layer.Count, Bounds = Everywhere, Buffers = new[] { roots }, Ring = ring, Width = (float)layer.Width });
            }
            // (The rocks are one mesh drawn as it stands, with Full 0 and no buffers.)
        }

        private static Color Hex(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1f);

        /// <summary>Draw `share` (0..1) of the two nearest rings' blades and `far` of the others', each widened to cover the same ground (grass.js envGrassQuality).</summary>
        public void GrassQuality(float share, float far)
        {
            foreach (Batch d in draws)
            {
                if (d.Ring < 0) continue;
                float part = d.Ring < 2 ? share : far;
                d.Count = Math.Max(1, (int)Math.Floor(d.Full * part));
                d.Material.SetVector("uLayer", new Vector4((float)PlantTables.GrassLayers[d.Ring].Tile, d.Width / Mathf.Sqrt(part), (float)PlantTables.GrassLayers[d.Ring].Tall, d.Material.GetVector("uLayer").w));
            }
        }

        /// <summary>
        /// The trees and rocks cast the sun's shadow into the scene's shadow map (the grass never does). Off in the parity looks (the page's plants cast none: the near map
        /// carries theirs); the showcase look (slice F1, URP) puts it on for its cascades.
        /// </summary>
        public static bool TreesCast;
        /// <summary>F4: the place's plants are not drawn (the showcase's wood stands real trees and grass in their place: ShowcaseForest).</summary>
        public static bool Hidden;

        /// <summary>Queue every draw for this frame's cameras (call from Update).</summary>
        public void Draw()
        {
            if (Hidden) return;
            foreach (Batch d in draws)
            {
                // (No shadow cast: the page's trees, rocks and grass cast none, the near map carries theirs; the shaders' depth pass still writes the frame's depth.)
                ShadowCastingMode cast = TreesCast && d.Ring < 0 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (d.Full == 0 && d.Buffers.Length == 0) Graphics.DrawMesh(d.Mesh, Matrix4x4.identity, d.Material, 0, null, 0, null, cast, true);
                else Graphics.DrawMeshInstancedProcedural(d.Mesh, 0, d.Material, d.Bounds, d.Count, null, cast, true);
            }
        }

        public void Dispose()
        {
            foreach (Batch d in draws) foreach (ComputeBuffer b in d.Buffers) b.Release();
            draws.Clear();
            foreach (UnityEngine.Object o in owned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            owned.Clear();
        }
    }
}
