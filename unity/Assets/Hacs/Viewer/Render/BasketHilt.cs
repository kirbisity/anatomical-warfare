using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The basket of a Scots broadsword (kit 1652), set on the arming sword's hilt in the hands of a man of that kit: bars from the cross to the pommel round the back of the hand, a band
    /// across them, open on the inside of the wrist. Drawn only: his hand is covered in the simulation by what his gear says, not by this.
    /// </summary>
    public static class BasketHilt
    {
        public const string Sword = "armingSword";

        /// <summary>Whether a man's sword has it: Dunnottar's soldiers.</summary>
        public static bool Wears(DressInputs dress)
        {
            string kind = dress?.Kind;
            return kind == "scotsBuff" || kind == "scotsPike" || kind == "scotsHarness" || kind == "scotsGarrison";
        }

        // (the hilt as baked: the grip from the cross at 2 cm down to the pommel at -14 cm; the edge to +z)
        private const float Top = 0.018f, Foot = -0.138f, Aside = 0.05f, Ahead = 0.062f, Wide = 0.0085f, Thick = 0.003f;

        /// <summary>A point of the basket: so far round from the edge's side (rad), so far down from the cross (0) to the pommel (1).</summary>
        private static Vector3 At(float round, float down)
        {
            float swell = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.16f, 0.95f, down)), 0.6f);
            return new Vector3(Mathf.Sin(round) * Aside * swell, Mathf.Lerp(Top, Foot, down), Mathf.Cos(round) * Ahead * swell);
        }

        public static Mesh Make()
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            void Bar(System.Func<float, Vector3> line, int steps)
            {
                for (int face = 0; face < 2; face++)
                {
                    int first = points.Count;
                    for (int k = 0; k <= steps; k++)
                    {
                        float t = k / (float)steps;
                        Vector3 at = line(t), way = (line(Mathf.Min(1, t + 0.02f)) - line(Mathf.Max(0, t - 0.02f))).normalized;
                        Vector3 outward = new Vector3(at.x, 0, at.z);
                        outward = (outward - way * Vector3.Dot(outward, way)).normalized;
                        Vector3 across = Vector3.Cross(way, outward).normalized * (Wide / 2), n = face == 0 ? outward : -outward;
                        points.Add(at + across + n * (Thick / 2));
                        points.Add(at - across + n * (Thick / 2));
                        normals.Add(n);
                        normals.Add(n);
                    }
                    for (int k = 0; k < steps; k++)
                    {
                        int i = first + k * 2;
                        Quad(points, normals, triangles, i, i + 1, i + 3, i + 2);
                    }
                }
            }
            for (int bar = -3; bar <= 3; bar++)
            {
                float round = bar * 0.62f;
                Bar(t => At(round, t), 12);
            }
            foreach (float down in new[] { 0.34f, 0.6f })
            {
                float at = down;
                Bar(t => At(Mathf.Lerp(-1.86f, 1.86f, t), at), 20);
            }
            var colours = new Color32[points.Count];
            var finish = new Vector2[points.Count];
            for (int i = 0; i < colours.Length; i++)
            {
                colours[i] = new Color32(96, 98, 102, 0);
                finish[i] = new Vector2(0.45f, 0.85f);
                // (z as drawn, as the weapons' meshes are: WeaponMeshes.Make)
                points[i] = new Vector3(points[i].x, points[i].y, SimDrawn.Z(points[i].z));
                normals[i] = new Vector3(normals[i].x, normals[i].y, SimDrawn.Z(normals[i].z));
            }
            for (int t = 0; t < triangles.Count; t += 3) (triangles[t + 1], triangles[t + 2]) = (triangles[t + SimDrawn.B], triangles[t + SimDrawn.C]);
            var mesh = new Mesh { name = "weapon basket hilt" };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.colors = LookColor.ToLinear(colours);
            mesh.uv = finish;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Two triangles in the page's right-handed axes, wound to face the way their corners do.</summary>
        private static void Quad(List<Vector3> points, List<Vector3> normals, List<int> triangles, int a, int b, int c, int d)
        {
            Vector3 u = points[b] - points[a], v = points[c] - points[a];
            var facing = new Vector3(u.y * v.z - u.z * v.y, u.z * v.x - u.x * v.z, u.x * v.y - u.y * v.x);
            triangles.AddRange(Vector3.Dot(facing, normals[a]) >= 0 ? new[] { a, b, c, a, c, d } : new[] { a, c, b, a, d, c });
        }
    }
}
