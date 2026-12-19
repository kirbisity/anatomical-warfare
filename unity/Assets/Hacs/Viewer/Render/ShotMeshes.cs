using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The arrow and the bowstring as Unity meshes, made once (the page's arrowMesh and the string's line, weaponview.js): both stand along +y from the origin
    /// (an arrow: nock at 0, head at its length; a rod: unit length), in Unity's axes (no mirror: they are not the baked meshes of <see cref="WeaponMeshes"/>).
    /// Drawn two-sided (each face in both windings, the normal the outward one), carrying the albedo in the vertex colour (alpha 0: the side's colour tints none of it)
    /// and smoothness, metalness in uv0, as <see cref="WeaponMeshes.Make"/> does.
    /// </summary>
    public static class ShotMeshes
    {
        public const float ArrowLength = 0.8f;
        private static readonly Color32 Wood = new Color32(0xc8, 0xa8, 0x78, 0), Iron = new Color32(0x3a, 0x3c, 0x40, 0), Fletch = new Color32(0xf0, 0xec, 0xe4, 0), Cord = new Color32(0xe8, 0xe2, 0xd2, 0);

        private sealed class Builder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Color32> Colours = new List<Color32>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();

            /// <summary>A triangle in both windings, each corner with its own outward normal.</summary>
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Color32 colour, float smooth, float metal)
            {
                int at = Vertices.Count;
                Vertices.Add(a); Vertices.Add(b); Vertices.Add(c);
                Normals.Add(na); Normals.Add(nb); Normals.Add(nc);
                for (int k = 0; k < 3; k++) { Colours.Add(colour); Uv.Add(new Vector2(smooth, metal)); }
                Triangles.Add(at); Triangles.Add(at + 1); Triangles.Add(at + 2);
                Triangles.Add(at); Triangles.Add(at + 2); Triangles.Add(at + 1);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Color32 colour, float smooth, float metal)
            {
                Tri(a, b, c, na, nb, nc, colour, smooth, metal);
                Tri(a, c, d, na, nc, nd, colour, smooth, metal);
            }

            /// <summary>A prism of <paramref name="sides"/> sides along +y from <paramref name="y0"/> to <paramref name="y1"/>, its ends narrowing from <paramref name="r0"/> to <paramref name="r1"/> (r1 0: a cone).</summary>
            public void Prism(int sides, float y0, float y1, float r0, float r1, Color32 colour, float smooth, float metal)
            {
                for (int k = 0; k < sides; k++)
                {
                    float a0 = Mathf.PI * 2f * k / sides, a1 = Mathf.PI * 2f * (k + 1) / sides;
                    var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                    var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                    Quad(d0 * r0 + Vector3.up * y0, d1 * r0 + Vector3.up * y0, d1 * r1 + Vector3.up * y1, d0 * r1 + Vector3.up * y1, d0, d1, d1, d0, colour, smooth, metal);
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(Vertices);
                mesh.SetNormals(Normals);
                mesh.SetColors(new List<Color>(LookColor.ToLinear(Colours.ToArray())));
                mesh.SetUVs(0, Uv);
                mesh.SetTriangles(Triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>An arrow of <paramref name="length"/> m: the shaft, the iron head beyond it, three vanes at the nock end (weaponview.js arrowMesh), made a little stouter than the page's (a thin shaft is lost at the camera's distance).</summary>
        public static Mesh Arrow(float length)
        {
            var b = new Builder();
            b.Prism(5, 0f, length, 0.005f, 0.005f, Wood, 0.3f, 0f);
            b.Prism(6, length, length + 0.05f, 0.011f, 0f, Iron, 0.6f, 0.5f);
            for (int k = 0; k < 3; k++)
            {
                float turn = Mathf.PI * 2f * k / 3f;
                var out_ = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn));
                var side = new Vector3(-out_.z, 0, out_.x);
                b.Quad(out_ * 0.004f + Vector3.up * 0.02f, out_ * 0.026f + Vector3.up * 0.02f, out_ * 0.026f + Vector3.up * 0.11f, out_ * 0.004f + Vector3.up * 0.11f, side, side, side, side, Fletch, 0.1f, 0f);
            }
            return b.ToMesh("arrow");
        }

        /// <summary>A rod one metre long from the origin along +y (the bowstring: scale it in y to the length wanted).</summary>
        public static Mesh Rod()
        {
            var b = new Builder();
            b.Prism(4, 0f, 1f, 0.0035f, 0.0035f, Cord, 0.1f, 0f);
            return b.ToMesh("string");
        }
    }
}
