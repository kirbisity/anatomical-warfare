using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>A close man's mesh, packed (<see cref="SplitMeshes.Pack"/>), says what the plain one says: the same points and triangles, the rest to its small formats' step.</summary>
    public class PackedSplitTests
    {
        private static SplitMeshes.SplitData Data()
        {
            const int n = 600;
            var random = new System.Random(5);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Vector4 V4(float a, float b) => new Vector4(R(a, b), R(a, b), R(a, b), R(a, b));
            var d = new SplitMeshes.SplitData
            {
                Name = "packed", Vertices = n, Points = new Vector3[n], Turned = new Vector3[n], Bones = new List<Vector4>(), Weights = new List<Vector4>(), Paint = new Color[n], Uv0 = new Vector2[n], Bare = new Vector4[n],
                Tangents = new Vector4[n], Loose = new Vector2[n], FallOff = new Vector4[n], FallWay = new Vector4[n], Triangles = new List<int[]>(), Parts = Array.Empty<SplitPart>(),
            };
            for (int v = 0; v < n; v++)
            {
                d.Points[v] = new Vector3(R(-1, 1), R(0, 2), R(-1, 1));
                d.Turned[v] = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)).normalized;
                Vector3 t = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)).normalized;
                d.Tangents[v] = new Vector4(t.x, t.y, t.z, v % 2 == 0 ? 1 : -1);
                d.Bones.Add(new Vector4(v % 40, v % 7, 3, 0));
                d.Weights.Add(new Vector4(0.6f, 0.3f, 0.1f, 0f));
                d.Paint[v] = new Color(R(0, 1), R(0, 0.05f), R(0, 1), 1);
                d.Uv0[v] = new Vector2(R(-30, 30), R(-30, 30));
                d.Bare[v] = new Vector4(v % 2, R(0, 1), R(0, 1), R(0, 1));
                d.Loose[v] = new Vector2(R(0, 1), R(0, 1));
                d.FallOff[v] = V4(-1, 1);
                // (as it is packed: an angle and seven times the points round and the limb's bone)
                d.FallWay[v] = new Vector4(R(-1, 1), R(-1, 1), R(-1, 1), R(-3, 3) + 7 * (36 + 64 * (v % 25)));
            }
            for (int s = 0; s < 3; s++)
            {
                var list = new int[300];
                for (int k = 0; k < list.Length; k++) list[k] = random.Next(n);
                d.Triangles.Add(list);
            }
            return d;
        }

        private static void Near(Mesh a, Mesh b, int channel, float within)
        {
            List<Vector4> x = new List<Vector4>(), y = new List<Vector4>();
            a.GetUVs(channel, x);
            b.GetUVs(channel, y);
            Assert.That(y.Count, Is.EqualTo(x.Count), "uv" + channel);
            for (int v = 0; v < x.Count; v++) Assert.That((x[v] - y[v]).magnitude, Is.LessThanOrEqualTo(within), "uv" + channel + " of " + v);
        }

        [Test]
        public void PackedAsPlain()
        {
            SplitMeshes.SplitData d = Data();
            Mesh plain = SplitMeshes.Upload(d).Mesh;
            SplitMeshes.PackedSplit first = SplitMeshes.Pack(d, null), second = SplitMeshes.Pack(d, first);
            Assert.That(second.Vertices, Is.SameAs(first.Vertices));
            Mesh packed = SplitMeshes.Upload(second, readable: true).Mesh;
            try
            {
                Assert.That(packed.vertices, Is.EqualTo(plain.vertices));
                Assert.That(packed.subMeshCount, Is.EqualTo(3));
                for (int s = 0; s < 3; s++) Assert.That(packed.GetTriangles(s), Is.EqualTo(plain.GetTriangles(s)));
                Assert.That(packed.uv, Is.EqualTo(plain.uv));
                Near(plain, packed, 1, 1e-3f);
                Near(plain, packed, 2, 0f);
                Near(plain, packed, 3, 5e-4f);
                Near(plain, packed, 4, 1e-3f);
                Near(plain, packed, 5, 2e-3f);
                Near(plain, packed, 6, 0f);
                Vector3[] n = plain.normals, m = packed.normals;
                Vector4[] t = plain.tangents, u = packed.tangents;
                Color[] c = plain.colors, e = packed.colors;
                for (int v = 0; v < n.Length; v++)
                {
                    Assert.That((n[v] - m[v]).magnitude, Is.LessThan(1e-3f));
                    Assert.That((t[v] - u[v]).magnitude, Is.LessThan(1.5e-2f));
                    Assert.That(u[v].w, Is.EqualTo(t[v].w));
                    Assert.That(((Vector4)(c[v] - e[v])).magnitude, Is.LessThan(1e-3f));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(plain);
                UnityEngine.Object.DestroyImmediate(packed);
            }
        }
    }
}
