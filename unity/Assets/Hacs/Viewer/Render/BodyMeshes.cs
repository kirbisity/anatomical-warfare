using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// A lofted skin (or its far body) as a Unity mesh for <c>Hacs/Skinned</c>: the JS world's points in Unity's axes (z mirrored), and so each
    /// triangle wound the other way (a mirror turns a face inside out: three.js's front, counter-clockwise, is Unity's back); each vertex's four
    /// bones in uv2 and their weights in uv3. Its bounds are the world: the vertices are placed by the bones in the shader, and nothing of a
    /// man drawn is to be culled by where his bind pose stands.
    /// </summary>
    public static class BodyMeshes
    {
        public static Mesh Of(LoftMesh skin, string name) =>
            Make(name, skin.Vertices, skin.Positions, skin.Normals, skin.Indices, skin.SkinIndex, skin.SkinWeight);

        /// <summary>A skin with a colour a vertex over the man's (rgb multiples, may pass 1: an ape's coat, <see cref="ApeBody"/>).</summary>
        public static Mesh Of(LoftMesh skin, string name, float[] tint) =>
            Make(name, skin.Vertices, skin.Positions, skin.Normals, skin.Indices, skin.SkinIndex, skin.SkinWeight, tint);

        public static Mesh Of(FarMesh far, string name) =>
            Make(name, far.Vertices, far.Positions, far.Normals, far.Indices, far.SkinIndex, far.SkinWeight);

        /// <summary>(mac/crowdlooks) A far body with a colour a vertex (linear multiples: a dressed crowd's far body in its clothes).</summary>
        public static Mesh Of(FarMesh far, string name, float[] tint) =>
            Make(name, far.Vertices, far.Positions, far.Normals, far.Indices, far.SkinIndex, far.SkinWeight, tint);

        private static Mesh Make(string name, int vertices, float[] positions, float[] normals, int[] indices, int[] skinIndex, float[] skinWeight, float[] tint = null)
        {
            // (Hacs/Skinned multiplies the man's colour by the vertex colour: white where the skin has none, so the stream is always there)
            var colours = new Color[vertices];
            for (int v = 0; v < vertices; v++) colours[v] = tint != null ? new Color(tint[v * 3], tint[v * 3 + 1], tint[v * 3 + 2], 1) : Color.white;
            var points = new Vector3[vertices];
            var turned = new Vector3[vertices];
            var bones = new List<Vector4>(vertices);
            var weights = new List<Vector4>(vertices);
            for (int v = 0; v < vertices; v++)
            {
                points[v] = new Vector3(positions[v * 3], positions[v * 3 + 1], Hacs.Sim.SimSpace.Z(positions[v * 3 + 2]));
                turned[v] = new Vector3(normals[v * 3], normals[v * 3 + 1], Hacs.Sim.SimSpace.Z(normals[v * 3 + 2]));
                bones.Add(new Vector4(skinIndex[v * 4], skinIndex[v * 4 + 1], skinIndex[v * 4 + 2], skinIndex[v * 4 + 3]));
                weights.Add(new Vector4(skinWeight[v * 4], skinWeight[v * 4 + 1], skinWeight[v * 4 + 2], skinWeight[v * 4 + 3]));
            }
            var triangles = new int[indices.Length];
            for (int t = 0; t < indices.Length; t += 3)
            {
                triangles[t] = indices[t];
                triangles[t + 1] = indices[t + SimDrawn.B];
                triangles[t + 2] = indices[t + SimDrawn.C];
            }
            var mesh = new Mesh { name = name, indexFormat = vertices > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = points;
            mesh.normals = turned;
            mesh.colors = colours;
            mesh.SetUVs(2, bones);
            mesh.SetUVs(3, weights);
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return mesh;
        }

        /// <summary>
        /// (mac/crowdlooks) The streams <c>Hacs/Armour</c> reads beyond a body's (uv1 skin and opening, uv4-6 the cloth's sway), all zeros, for a body mesh
        /// drawn in it: a stream the mesh lacks is fed whatever the GPU's empty stream holds (on Metal not zeros; SplitMeshes, HorseTackRenderer.NoSway).
        /// </summary>
        public static Mesh WithArmourStreams(Mesh mesh)
        {
            int n = mesh.vertexCount;
            mesh.SetUVs(1, new Vector2[n]);
            var none = new Vector4[n];
            mesh.SetUVs(4, new Vector2[n]);
            mesh.SetUVs(5, none);
            mesh.SetUVs(6, none);
            return mesh;
        }
    }
}
