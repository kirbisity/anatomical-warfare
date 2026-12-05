using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>The few meshes every figure is made of (built once, flat shaded by their normals): a tapered limb, a ball, a disc, a box.</summary>
    public static class ViewerMeshes
    {
        /// <summary>A limb of unit length along +y from y=0 (radius 1) to y=1 (radius <see cref="Taper"/>), with a ring of <see cref="Sides"/> sides.</summary>
        public const float Taper = 0.8f;
        public const int Sides = 10;

        public static Mesh Limb()
        {
            var vertices = new Vector3[(Sides + 1) * 2];
            var normals = new Vector3[vertices.Length];
            var triangles = new int[Sides * 6];
            // the side's slope: radius falls Taper..1 over a height of 1
            for (int i = 0; i <= Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                vertices[i] = new Vector3(c, 0, s);
                vertices[Sides + 1 + i] = new Vector3(c * Taper, 1, s * Taper);
                var n = new Vector3(c, 1f - Taper, s).normalized;
                normals[i] = n;
                normals[Sides + 1 + i] = n;
            }
            for (int i = 0; i < Sides; i++)
            {
                int k = i * 6, a = i, b = i + 1, c = Sides + 1 + i, d = Sides + 2 + i;
                triangles[k] = a; triangles[k + 1] = c; triangles[k + 2] = b;
                triangles[k + 3] = b; triangles[k + 4] = c; triangles[k + 5] = d;
            }
            return Make("HacsLimb", vertices, normals, triangles);
        }

        /// <summary>A unit-diameter-1 ball (radius 1): a UV sphere.</summary>
        public static Mesh Ball()
        {
            const int lon = 14, lat = 9;
            var vertices = new Vector3[(lon + 1) * (lat + 1)];
            var triangles = new int[lon * lat * 6];
            for (int y = 0; y <= lat; y++)
            {
                float v = Mathf.PI * y / lat;
                for (int x = 0; x <= lon; x++)
                {
                    float u = Mathf.PI * 2f * x / lon;
                    vertices[y * (lon + 1) + x] = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                }
            }
            int t = 0;
            for (int y = 0; y < lat; y++)
            {
                for (int x = 0; x < lon; x++)
                {
                    int a = y * (lon + 1) + x, b = a + 1, c = a + lon + 1, d = c + 1;
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = c;
                    triangles[t++] = b; triangles[t++] = d; triangles[t++] = c;
                }
            }
            return Make("HacsBall", vertices, (Vector3[])vertices.Clone(), triangles);
        }

        /// <summary>A round slab: radius 1, thickness 1 along z (from -0.5 to 0.5).</summary>
        public static Mesh Disc()
        {
            const int sides = 24;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            for (int face = 0; face < 2; face++)
            {
                float z = face == 0 ? -0.5f : 0.5f;
                int centre = vertices.Count;
                vertices.Add(new Vector3(0, 0, z)); normals.Add(new Vector3(0, 0, face == 0 ? -1 : 1));
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    vertices.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), z)); normals.Add(new Vector3(0, 0, face == 0 ? -1 : 1));
                }
                for (int i = 0; i < sides; i++)
                {
                    if (face == 0) { triangles.Add(centre); triangles.Add(centre + 2 + i); triangles.Add(centre + 1 + i); }
                    else { triangles.Add(centre); triangles.Add(centre + 1 + i); triangles.Add(centre + 2 + i); }
                }
            }
            int rim = vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var n = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                vertices.Add(new Vector3(n.x, n.y, -0.5f)); normals.Add(n);
                vertices.Add(new Vector3(n.x, n.y, 0.5f)); normals.Add(n);
            }
            for (int i = 0; i < sides; i++)
            {
                int a = rim + i * 2, b = a + 1, c = a + 2, d = a + 3;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(c); triangles.Add(d); triangles.Add(b);
            }
            return Make("HacsDisc", vertices.ToArray(), normals.ToArray(), triangles.ToArray());
        }

        /// <summary>A box of side 1 centred on the origin, with flat faces.</summary>
        public static Mesh Box()
        {
            var vertices = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            var axes = new[] { Vector3.right, Vector3.up, Vector3.forward };
            for (int axis = 0; axis < 3; axis++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 n = axes[axis] * sign, u = axes[(axis + 1) % 3], v = axes[(axis + 2) % 3];
                    int at = vertices.Count;
                    vertices.Add((n + -u + -v) * 0.5f); vertices.Add((n + u + -v) * 0.5f); vertices.Add((n + u + v) * 0.5f); vertices.Add((n + -u + v) * 0.5f);
                    for (int i = 0; i < 4; i++) normals.Add(n);
                    bool flip = sign < 0;
                    triangles.Add(at); triangles.Add(at + (flip ? 2 : 1)); triangles.Add(at + (flip ? 1 : 2));
                    triangles.Add(at); triangles.Add(at + (flip ? 3 : 2)); triangles.Add(at + (flip ? 2 : 3));
                }
            }
            return Make("HacsBox", vertices.ToArray(), normals.ToArray(), triangles.ToArray());
        }

        private static Mesh Make(string name, Vector3[] vertices, Vector3[] normals, int[] triangles)
        {
            var mesh = new Mesh { name = name, vertices = vertices, normals = normals, triangles = triangles };
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return mesh;
        }
    }
}
