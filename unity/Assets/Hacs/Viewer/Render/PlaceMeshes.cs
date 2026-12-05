using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// Unity meshes for the places (<see cref="PlaceView"/>): built in the JS world's axes (three.js, right handed) and mirrored once at the end
    /// (z negated, each triangle wound the other way), as <see cref="BodyMeshes"/> does. Triangles are wound so that their face looks the way their
    /// vertex normals do, whatever order a shape's grid lists them in.
    /// </summary>
    public sealed class PlaceMeshBuilder
    {
        private readonly List<Vector3> _positions = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _indices = new List<int>();

        public int VertexCount => _positions.Count;

        public int Add(Vector3 position, Vector3 normal, Vector2 uv)
        {
            _positions.Add(position);
            _normals.Add(normal);
            _uvs.Add(uv);
            return _positions.Count - 1;
        }

        /// <summary>A triangle, wound so that it faces where its vertices' normals point.</summary>
        public void Triangle(int a, int b, int c)
        {
            Vector3 n = Vector3.Cross(_positions[b] - _positions[a], _positions[c] - _positions[a]);
            float facing = Vector3.Dot(n, _normals[a] + _normals[b] + _normals[c]);
            _indices.Add(a);
            if (facing >= 0f) { _indices.Add(b); _indices.Add(c); }
            else { _indices.Add(c); _indices.Add(b); }
        }

        /// <summary>A box of size (sx, sy, sz) about the origin, moved by <paramref name="at"/> (position, turn, scale 1). Flat faces. <paramref name="slant"/>: the post's cut top.</summary>
        public void Box(float sx, float sy, float sz, Vector3 position, Quaternion rotation, bool slant = false)
        {
            var size = new Vector3(sx, sy, sz);
            for (int axis = 0; axis < 3; axis++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 n = Axis(axis) * sign, u = Axis((axis + 1) % 3), v = Axis((axis + 2) % 3);
                    if (sign < 0) { Vector3 t = u; u = v; v = t; }
                    var corner = new Vector3[4];
                    corner[0] = (n - u - v) * 0.5f; corner[1] = (n + u - v) * 0.5f; corner[2] = (n + u + v) * 0.5f; corner[3] = (n - u + v) * 0.5f;
                    for (int i = 0; i < 4; i++)
                    {
                        corner[i] = Vector3.Scale(corner[i], size);
                        // (render.js props/rural.js ruralFieldRail :1300: the top cut on the slant, y = 0.6 + x * 0.5)
                        if (slant && corner[i].y > 0.59f) corner[i].y = 0.6f + corner[i].x * 0.5f;
                    }
                    Vector3 face = Vector3.Cross(corner[1] - corner[0], corner[2] - corner[0]).normalized;
                    face = rotation * face;
                    int at = _positions.Count;
                    for (int i = 0; i < 4; i++) Add(position + rotation * corner[i], face, new Vector2(i == 1 || i == 2 ? 1 : 0, i >= 2 ? 1 : 0));
                    Triangle(at, at + 1, at + 2);
                    Triangle(at, at + 2, at + 3);
                }
            }
        }

        /// <summary>
        /// three's ConeGeometry(radius, height, sides) seated at y = 0 (the JS translates it up by half its height), then scaled by
        /// (<paramref name="scale"/>, scale, scale), turned about y, moved: smooth sides, a flat base.
        /// </summary>
        public void Cone(float radius, float height, int sides, float scale, float turn, Vector3 position)
        {
            Quaternion rotation = Quaternion.AngleAxis(turn * Mathf.Rad2Deg, Vector3.up);
            float slope = radius / height;
            int apex0 = _positions.Count;
            var ring = new int[sides + 1];
            var tops = new int[sides + 1];
            for (int i = 0; i <= sides; i++)
            {
                float theta = i * Mathf.PI * 2f / sides;
                float s = Mathf.Sin(theta), c = Mathf.Cos(theta);
                Vector3 n = rotation * new Vector3(s, slope, c).normalized;
                ring[i] = Add(position + rotation * new Vector3(radius * s, 0, radius * c) * scale, n, Vector2.zero);
                tops[i] = Add(position + rotation * new Vector3(0, height, 0) * scale, n, Vector2.zero);
            }
            for (int i = 0; i < sides; i++) Triangle(ring[i], ring[i + 1], tops[i]);
            int centre = Add(position, rotation * Vector3.down, Vector2.zero);
            int[] baseRing = new int[sides + 1];
            for (int i = 0; i <= sides; i++)
            {
                float theta = i * Mathf.PI * 2f / sides;
                baseRing[i] = Add(position + rotation * new Vector3(radius * Mathf.Sin(theta), 0, radius * Mathf.Cos(theta)) * scale, rotation * Vector3.down, Vector2.zero);
            }
            for (int i = 0; i < sides; i++) Triangle(centre, baseRing[i], baseRing[i + 1]);
        }

        /// <summary>
        /// three's DodecahedronGeometry(radius, 0) (PolyhedronGeometry: its twenty vertices on the sphere, thirty-six triangles, flat shaded), the JS's stone:
        /// scaled (1, 0.55, 0.8), raised 0.08, then scaled by <paramref name="scale"/>, turned about y and moved.
        /// </summary>
        public void Stone(float radius, float scale, float turn, Vector3 position)
        {
            Quaternion rotation = Quaternion.AngleAxis(turn * Mathf.Rad2Deg, Vector3.up);
            for (int t = 0; t < DodecahedronIndices.Length; t += 3)
            {
                var p = new Vector3[3];
                for (int k = 0; k < 3; k++)
                {
                    Vector3 v = DodecahedronVertices[DodecahedronIndices[t + k]].normalized * radius;
                    v = Vector3.Scale(v, new Vector3(1f, 0.55f, 0.8f)) + new Vector3(0, 0.08f, 0);
                    p[k] = position + rotation * (v * scale);
                }
                Vector3 n = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
                // (the triangle faces away from the stone's middle)
                Vector3 middle = position + rotation * (new Vector3(0, 0.08f, 0) * scale);
                if (Vector3.Dot(n, (p[0] + p[1] + p[2]) / 3f - middle) < 0f) n = -n;
                int a = Add(p[0], n, Vector2.zero), b = Add(p[1], n, Vector2.zero), c = Add(p[2], n, Vector2.zero);
                Triangle(a, b, c);
            }
        }

        private static readonly float Phi = (1f + Mathf.Sqrt(5f)) / 2f, Inv = 1f / ((1f + Mathf.Sqrt(5f)) / 2f);

        // PolyhedronGeometry's dodecahedron (three.js DodecahedronGeometry): (+-1, +-1, +-1), (0, +-1/phi, +-phi), (+-1/phi, +-phi, 0), (+-phi, 0, +-1/phi)
        private static readonly Vector3[] DodecahedronVertices =
        {
            new Vector3(-1, -1, -1), new Vector3(-1, -1, 1), new Vector3(-1, 1, -1), new Vector3(-1, 1, 1),
            new Vector3(1, -1, -1), new Vector3(1, -1, 1), new Vector3(1, 1, -1), new Vector3(1, 1, 1),
            new Vector3(0, -Inv, -Phi), new Vector3(0, -Inv, Phi), new Vector3(0, Inv, -Phi), new Vector3(0, Inv, Phi),
            new Vector3(-Inv, -Phi, 0), new Vector3(-Inv, Phi, 0), new Vector3(Inv, -Phi, 0), new Vector3(Inv, Phi, 0),
            new Vector3(-Phi, 0, -Inv), new Vector3(Phi, 0, -Inv), new Vector3(-Phi, 0, Inv), new Vector3(Phi, 0, Inv),
        };

        private static readonly int[] DodecahedronIndices =
        {
            3, 11, 7, 3, 7, 15, 3, 15, 13, 7, 19, 17, 7, 17, 6, 7, 6, 15, 17, 4, 8, 17, 8, 10, 17, 10, 6, 8, 0, 16, 8, 16, 2, 8, 2, 10,
            0, 12, 1, 0, 1, 18, 0, 18, 16, 6, 10, 2, 6, 2, 13, 6, 13, 15, 2, 16, 18, 2, 18, 3, 2, 3, 13, 18, 1, 9, 18, 9, 11, 18, 11, 3,
            4, 14, 12, 4, 12, 0, 4, 0, 8, 11, 9, 5, 11, 5, 19, 11, 19, 7, 19, 5, 14, 19, 14, 4, 19, 4, 17, 1, 12, 14, 1, 14, 5, 1, 5, 9,
        };

        private static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        /// <summary>The mesh, in Unity's axes: z negated, each triangle wound the other way.</summary>
        public Mesh ToMesh(string name)
        {
            int n = _positions.Count;
            var positions = new Vector3[n];
            var normals = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                positions[i] = new Vector3(_positions[i].x, _positions[i].y, -_positions[i].z);
                normals[i] = new Vector3(_normals[i].x, _normals[i].y, -_normals[i].z);
            }
            var triangles = new int[_indices.Count];
            for (int t = 0; t < triangles.Length; t += 3)
            {
                triangles[t] = _indices[t];
                triangles[t + 1] = _indices[t + 2];
                triangles[t + 2] = _indices[t + 1];
            }
            var mesh = new Mesh { name = name, indexFormat = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.uv = _uvs.ToArray();
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>The few unit shapes a place is drawn from.</summary>
    public static class PlaceMeshes
    {
        /// <summary>A flat plane in x and z facing up, width by depth, its uv running 0 to <paramref name="repeat"/> (PlaneGeometry laid flat, texture.repeat).</summary>
        public static Mesh Plane(float width, float depth, float repeat)
        {
            var b = new PlaceMeshBuilder();
            float x = width / 2f, z = depth / 2f;
            int a = b.Add(new Vector3(-x, 0, -z), Vector3.up, new Vector2(0, 0));
            int c = b.Add(new Vector3(x, 0, -z), Vector3.up, new Vector2(repeat, 0));
            int d = b.Add(new Vector3(x, 0, z), Vector3.up, new Vector2(repeat, repeat));
            int e = b.Add(new Vector3(-x, 0, z), Vector3.up, new Vector2(0, repeat));
            b.Triangle(a, c, d);
            b.Triangle(a, d, e);
            return b.ToMesh("HacsPlane");
        }

        /// <summary>CircleGeometry(radius, 48) laid flat facing up.</summary>
        public static Mesh Disc(float radius, int sides)
        {
            var b = new PlaceMeshBuilder();
            int centre = b.Add(Vector3.zero, Vector3.up, new Vector2(0.5f, 0.5f));
            var ring = new int[sides + 1];
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                ring[i] = b.Add(new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius), Vector3.up, new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < sides; i++) b.Triangle(centre, ring[i], ring[i + 1]);
            return b.ToMesh("HacsPlaceDisc");
        }

        /// <summary>A cylinder of radius 1 and length 1 along y, centred (smooth sides, flat ends); scaled to a post or a rope.</summary>
        public static Mesh Cylinder(int sides)
        {
            var b = new PlaceMeshBuilder();
            var low = new int[sides + 1];
            var high = new int[sides + 1];
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float s = Mathf.Sin(a), c = Mathf.Cos(a);
                low[i] = b.Add(new Vector3(s, -0.5f, c), new Vector3(s, 0, c), new Vector2((float)i / sides, 0));
                high[i] = b.Add(new Vector3(s, 0.5f, c), new Vector3(s, 0, c), new Vector2((float)i / sides, 1));
            }
            for (int i = 0; i < sides; i++) { b.Triangle(low[i], low[i + 1], high[i]); b.Triangle(low[i + 1], high[i + 1], high[i]); }
            for (int end = 0; end < 2; end++)
            {
                float y = end == 0 ? -0.5f : 0.5f;
                Vector3 n = end == 0 ? Vector3.down : Vector3.up;
                int centre = b.Add(new Vector3(0, y, 0), n, new Vector2(0.5f, 0.5f));
                var rim = new int[sides + 1];
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    rim[i] = b.Add(new Vector3(Mathf.Sin(a), y, Mathf.Cos(a)), n, new Vector2(0.5f, 0.5f));
                }
                for (int i = 0; i < sides; i++) b.Triangle(centre, rim[i], rim[i + 1]);
            }
            return b.ToMesh("HacsPlaceCylinder" + sides);
        }

        /// <summary>A SphereGeometry (PlaceGeometry.Sphere's grid) of the given parameters: a hemisphere's hill, the sky's ball. Smooth normals (position / radius).</summary>
        public static Mesh Sphere(double radius, int w, int h, double thetaLength, string name)
        {
            PlaceGeometry.Sphere(radius, w, h, 0, System.Math.PI * 2, 0, thetaLength, out double[] p, out double[] uv, out int[] idx);
            var b = new PlaceMeshBuilder();
            for (int i = 0; i < p.Length / 3; i++)
            {
                var v = new Vector3((float)p[i * 3], (float)p[i * 3 + 1], (float)p[i * 3 + 2]);
                b.Add(v, v.sqrMagnitude > 1e-12f ? v.normalized : Vector3.up, new Vector2((float)uv[i * 2], (float)uv[i * 2 + 1]));
            }
            for (int t = 0; t < idx.Length; t += 3)
            {
                if (idx[t] == idx[t + 1] || idx[t + 1] == idx[t + 2] || idx[t] == idx[t + 2]) continue;
                b.Triangle(idx[t], idx[t + 1], idx[t + 2]);
            }
            return b.ToMesh(name);
        }

        /// <summary>The litter's tufts (cones) or stones as one mesh: the spots [x, z, scale, turn] of <see cref="PlaceGeometry.Litter"/>, as scatter() places them (render.js :943).</summary>
        public static Mesh Litter(double[] spots, bool stones)
        {
            var b = new PlaceMeshBuilder();
            for (int i = 0; i < spots.Length; i += 4)
            {
                var at = new Vector3((float)spots[i], 0, (float)spots[i + 1]);
                float scale = (float)spots[i + 2], turn = (float)spots[i + 3];
                // fieldLitter: ConeGeometry(0.16, 0.38, 5) raised 0.19 (its base on the ground); DodecahedronGeometry(0.28, 0) scaled (1, 0.55, 0.8), raised 0.08
                if (stones) b.Stone(0.28f, scale, turn, at);
                else b.Cone(0.16f, 0.38f, 5, scale, turn, at);
            }
            return b.ToMesh(stones ? "HacsStones" : "HacsTufts");
        }

        /// <summary>The field's rail as one mesh: each post a box 0.15 by 1.2 by 0.13 with its top cut on the slant, each stick a box (length, 0.1, 0.075) rolled and laid from a to b.</summary>
        public static Mesh Rail(RailPost[] posts, RailStick[] sticks)
        {
            var b = new PlaceMeshBuilder();
            foreach (RailPost post in posts)
            {
                // ruralAt: Euler (tiltX, yaw, tiltZ) in 'YXZ': R = Ry * Rx * Rz
                Quaternion q = Quaternion.AngleAxis((float)post.Yaw * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis((float)post.TiltX * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis((float)post.TiltZ * Mathf.Rad2Deg, Vector3.forward);
                b.Box(0.15f, 1.2f, 0.13f, new Vector3((float)post.X, 0.55f, (float)post.Z), q, true);
            }
            foreach (RailStick stick in sticks)
            {
                var a = new Vector3((float)stick.Ax, (float)stick.Ay, (float)stick.Az);
                var c = new Vector3((float)stick.Bx, (float)stick.By, (float)stick.Bz);
                float length = (c - a).magnitude;
                Quaternion q = Quaternion.FromToRotation(Vector3.right, (c - a).normalized) * Quaternion.AngleAxis((float)stick.Roll * Mathf.Rad2Deg, Vector3.right);
                b.Box(length, 0.1f, 0.075f, (a + c) / 2f, q);
            }
            return b.ToMesh("HacsRail");
        }
    }
}
