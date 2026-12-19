using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>One drawn part of a split body: which material it wears and which submesh of <see cref="SplitMesh.Mesh"/> it is.</summary>
    public sealed class SplitPart
    {
        public SplitRole Role;
        /// <summary>The armour tile's kind for <see cref="SplitRole.Tile"/> ('plate', 'yokohagi'...), else null.</summary>
        public string Kind;
        public int Submesh;
    }

    /// <summary>A lofted body's split meshes as one Unity mesh: the vertices once, a submesh a part (the page shares one geometry between its meshes alike).</summary>
    public sealed class SplitMesh
    {
        public Mesh Mesh;
        public SplitPart[] Parts;
    }

    /// <summary>
    /// The loft's per-vertex inputs to the cloth's sway (clothsway.js SWAY_DECLARATIONS: `clothSway`, `clothAir`, the sleeve-fall pair `clothFallOff`,
    /// `clothFallWay`, four floats a vertex each), as the finish makes them (<see cref="FitFinal"/>); any may be null (none of it moves).
    /// </summary>
    public sealed class SwayAttributes
    {
        public float[] Sway, Air, FallOff, FallWay;
    }

    /// <summary>
    /// The split of src/render.js skinParts made into a Unity mesh for <c>Hacs/Armour</c>: as <see cref="BodyMeshes"/> makes the plain body's (the JS
    /// world's points with z mirrored, each triangle wound the other way, the four bones in uv2 and their weights in uv3), plus the paint in the vertex
    /// colours, the loft's tile or cloth coordinates in uv0 and tangents made from them (the page's normal maps are read without tangents, by derivatives);
    /// and, given its <see cref="SwayAttributes"/>, the cloth's sway inputs: uv4 (clothSway, clothAir), uv5 clothFallOff and uv6 clothFallWay, their
    /// vectors' z mirrored as the points' are (w as the JS has it: the shader turns the angle packed in clothFallWay.w the mirrored way round).
    /// </summary>
    public static class SplitMeshes
    {
        public static SplitMesh Build(string name, int vertices, float[] positions, float[] normals, int[] skinIndex, float[] skinWeight, float[] colors, float[] uvs, SplitParts parts, SwayAttributes sway = null, float[] occlusion = null, bool[] skin = null)
            => Upload(Prepare(name, vertices, positions, normals, skinIndex, skinWeight, colors, uvs, parts, sway, occlusion, skin, null));

        /// <summary>(mac/crowdlooks) A split mesh's arrays, made by <see cref="Prepare"/> (plain data: any thread) for <see cref="Upload"/> (the main thread's).</summary>
        public sealed class SplitData
        {
            public string Name;
            public int Vertices;
            public Vector3[] Points, Turned;
            public List<Vector4> Bones, Weights;
            public Color[] Paint;
            public Vector2[] Uv0;
            public Vector3[] Bare;
            public Vector4[] Tangents, Loose4, FallOff, FallWay;
            public Vector2[] Loose;
            public List<int[]> Triangles;
            public SplitPart[] Parts;
        }

        /// <summary>(crowd dress) <paramref name="d"/> with its paint made again from <paramref name="colors"/>, as <see cref="Prepare"/> makes it; the rest shared.</summary>
        public static SplitData Repainted(SplitData d, string name, float[] colors, float[] occlusion, Func<float, float> linear)
        {
            var paint = new Color[d.Vertices];
            for (int v = 0; v < d.Vertices; v++)
            {
                float alpha = occlusion != null ? occlusion[v] : 1f;
                paint[v] = linear == null
                    ? LookColor.ToLinear(new Color(colors[v * 3], colors[v * 3 + 1], colors[v * 3 + 2], alpha))
                    : new Color(linear(colors[v * 3]), linear(colors[v * 3 + 1]), linear(colors[v * 3 + 2]), alpha);
            }
            return new SplitData
            {
                Name = name, Vertices = d.Vertices, Points = d.Points, Turned = d.Turned, Bones = d.Bones, Weights = d.Weights, Paint = paint, Uv0 = d.Uv0, Bare = d.Bare,
                Tangents = d.Tangents, Loose4 = d.Loose4, FallOff = d.FallOff, FallWay = d.FallWay, Loose = d.Loose, Triangles = d.Triangles, Parts = d.Parts,
            };
        }

        /// <summary>
        /// Everything of <see cref="Build"/> but the Unity mesh. <paramref name="linear"/>: the sRGB-to-linear curve for the paint (null: LookColor.ToLinear's,
        /// Unity's; a worker thread passes its own, plain C#).
        /// </summary>
        public static SplitData Prepare(string name, int vertices, float[] positions, float[] normals, int[] skinIndex, float[] skinWeight, float[] colors, float[] uvs, SplitParts parts, SwayAttributes sway, float[] occlusion, bool[] skin, Func<float, float> linear)
        {
            var d = new SplitData { Name = name, Vertices = vertices };
            var points = new Vector3[vertices];
            var turned = new Vector3[vertices];
            var bones = new List<Vector4>(vertices);
            var weights = new List<Vector4>(vertices);
            var paint = new Color[vertices];
            var uv0 = uvs != null ? new Vector2[vertices] : null;
            for (int v = 0; v < vertices; v++)
            {
                points[v] = new Vector3(positions[v * 3], positions[v * 3 + 1], -positions[v * 3 + 2]);
                turned[v] = new Vector3(normals[v * 3], normals[v * 3 + 1], -normals[v * 3 + 2]);
                bones.Add(new Vector4(skinIndex[v * 4], skinIndex[v * 4 + 1], skinIndex[v * 4 + 2], skinIndex[v * 4 + 3]));
                weights.Add(new Vector4(skinWeight[v * 4], skinWeight[v * 4 + 1], skinWeight[v * 4 + 2], skinWeight[v * 4 + 3]));
                float alpha = occlusion != null ? occlusion[v] : 1f;
                paint[v] = linear == null
                    ? LookColor.ToLinear(new Color(colors[v * 3], colors[v * 3 + 1], colors[v * 3 + 2], alpha))
                    : new Color(linear(colors[v * 3]), linear(colors[v * 3 + 1]), linear(colors[v * 3 + 2]), alpha);
                if (uv0 != null) uv0[v] = new Vector2(uvs[v * 2], uvs[v * 2 + 1]);
            }
            var lists = new List<int[]>();
            var list = new List<SplitPart>();
            void Add(SplitRole role, string kind, int[] indices)
            {
                if (indices.Length == 0) return;
                list.Add(new SplitPart { Role = role, Kind = kind, Submesh = lists.Count });
                lists.Add(indices);
            }
            Add(SplitRole.Body, null, parts.Body);
            Add(SplitRole.Steel, null, parts.Steel);
            for (int k = 0; k < parts.Kinds.Length; k++) Add(SplitRole.Tile, parts.Kinds[k], parts.Tiles[k]);
            Add(SplitRole.Cloth, null, parts.Cloth);
            Add(SplitRole.Foil, null, parts.Foil);
            Add(SplitRole.Worn, null, parts.Worn);
            d.Points = points;
            d.Turned = turned;
            d.Bones = bones;
            d.Weights = weights;
            d.Paint = paint;
            d.Uv0 = uv0;
            if (uv0 != null) d.Tangents = Tangents(points, turned, uv0, lists);
            // (uv1.x 1 on bare skin, which the showcase shader lights as skin: _SkinInUv1, HacsUrp.hlsl; set on every mesh, zeros where none is skin,
            // for the reason the sway channels are)
            // (round 17: uv1.y how far inside a narrow opening of the garment a cloth point is, ClothOpenings, whose back face the showcase darkens)
            // (12-19: uv1.z how near a point of cloth over plates lies to its tile's own edges, ClothOpenings.EdgeNearness: the plates inside stop
            // short of the hem, the slits and the holes)
            var bare = new Vector3[vertices];
            float[] opening = ClothOpenings.Of(positions, vertices, lists, parts.Cloth);
            float[] edge = null;
            for (int k = 0; k < parts.Kinds.Length; k++)
                if (SplitMaterials.FabricShell(parts.Kinds[k])) edge = ClothOpenings.EdgeNearness(positions, vertices, parts.Tiles[k], edge);
            for (int v = 0; v < vertices; v++) bare[v] = new Vector3(skin != null && skin[v] ? 1f : 0f, opening[v], edge != null ? edge[v] : 0f);
            d.Bare = bare;
            // (every sway channel is set, zeros where the part has none: a channel the mesh lacks is fed whatever the GPU's empty stream holds, on
            // Metal not zeros, and Hacs/Armour's fall would push the vertices off along their normals; see HorseTackRenderer.NoSway)
            var none = new Vector4[vertices];
            if (sway != null)
            {
                var loose = new Vector2[vertices];
                for (int v = 0; v < vertices; v++) loose[v] = new Vector2(sway.Sway != null ? sway.Sway[v] : 0f, sway.Air != null ? sway.Air[v] : 0f);
                d.Loose = loose;
            }
            else d.Loose4 = none;
            if (sway != null && sway.FallOff != null && sway.FallWay != null)
            {
                d.FallOff = Mirrored(sway.FallOff, vertices);
                d.FallWay = Mirrored(sway.FallWay, vertices);
            }
            else
            {
                d.FallOff = none;
                d.FallWay = none;
            }
            var triangles = new List<int[]>(lists.Count);
            foreach (int[] indices in lists)
            {
                var wound = new int[indices.Length];
                for (int t = 0; t < indices.Length; t += 3)
                {
                    wound[t] = indices[t];
                    wound[t + 1] = indices[t + 2];
                    wound[t + 2] = indices[t + 1];
                }
                triangles.Add(wound);
            }
            d.Triangles = triangles;
            d.Parts = list.ToArray();
            return d;
        }

        /// <summary>The Unity mesh of <see cref="Prepare"/>'s arrays (the main thread).</summary>
        public static SplitMesh Upload(SplitData d)
        {
            int vertices = d.Vertices;
            var mesh = new Mesh { name = d.Name, indexFormat = vertices > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = d.Points;
            mesh.normals = d.Turned;
            mesh.colors = d.Paint;
            if (d.Uv0 != null)
            {
                mesh.uv = d.Uv0;
                mesh.tangents = d.Tangents;
            }
            mesh.SetUVs(2, d.Bones);
            mesh.SetUVs(3, d.Weights);
            mesh.SetUVs(1, d.Bare);
            if (d.Loose != null) mesh.SetUVs(4, d.Loose);
            else mesh.SetUVs(4, d.Loose4);
            mesh.SetUVs(5, d.FallOff);
            mesh.SetUVs(6, d.FallWay);
            mesh.subMeshCount = d.Triangles.Count;
            for (int s = 0; s < d.Triangles.Count; s++) mesh.SetTriangles(d.Triangles[s], s, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return new SplitMesh { Mesh = mesh, Parts = d.Parts };
        }

        /// <summary>Four floats a vertex (x, y, z, w) with z mirrored.</summary>
        private static Vector4[] Mirrored(float[] values, int vertices)
        {
            var result = new Vector4[vertices];
            for (int v = 0; v < vertices; v++) result[v] = new Vector4(values[v * 4], values[v * 4 + 1], -values[v * 4 + 2], values[v * 4 + 3]);
            return result;
        }

        /// <summary>Each vertex's tangent from its triangles' uv gradients (summed, made orthogonal to the normal); w is the handedness.</summary>
        public static Vector4[] Tangents(Vector3[] points, Vector3[] normals, Vector2[] uvs, List<int[]> lists)
        {
            var tan = new Vector3[points.Length];
            var bitan = new Vector3[points.Length];
            foreach (int[] indices in lists)
                for (int t = 0; t < indices.Length; t += 3)
                {
                    int a = indices[t], b = indices[t + 1], c = indices[t + 2];
                    Vector3 e1 = points[b] - points[a], e2 = points[c] - points[a];
                    Vector2 d1 = uvs[b] - uvs[a], d2 = uvs[c] - uvs[a];
                    float det = d1.x * d2.y - d2.x * d1.y;
                    if (!(Mathf.Abs(det) > 1e-12f)) continue;
                    Vector3 tu = (e1 * d2.y - e2 * d1.y) / det, tv = (e2 * d1.x - e1 * d2.x) / det;
                    if (float.IsNaN(tu.x + tu.y + tu.z + tv.x + tv.y + tv.z)) continue;
                    tan[a] += tu; tan[b] += tu; tan[c] += tu;
                    bitan[a] += tv; bitan[b] += tv; bitan[c] += tv;
                }
            var result = new Vector4[points.Length];
            for (int v = 0; v < points.Length; v++)
            {
                Vector3 n = normals[v];
                Vector3 t = tan[v] - n * Vector3.Dot(n, tan[v]);
                if (t.sqrMagnitude < 1e-20f) t = Mathf.Abs(n.y) < 0.9f ? Vector3.Cross(n, Vector3.up) : Vector3.Cross(n, Vector3.right);
                t.Normalize();
                // (The mirror in z that the mesh is made in turns the winding; the handedness is measured in the mirrored space itself.)
                float w = Vector3.Dot(Vector3.Cross(n, t), bitan[v]) < 0f ? -1f : 1f;
                result[v] = new Vector4(t.x, t.y, t.z, w);
            }
            return result;
        }
    }
}
