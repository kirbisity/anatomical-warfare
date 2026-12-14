using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// (round 17) A narrow opening of the garment (a neck or arm hole) marks the cloth round its edge, a hand's breadth in, for the showcase's darker
    /// inside; a wide hem (a cape's, a coat's) marks nothing, so a cape seen from behind is as it was.
    /// </summary>
    public class ClothOpeningsTests
    {
        /// <summary>An open tube along y (radius r, height h, rings rows, round points a ring), three floats a point, and its triangles.</summary>
        private static void Tube(float r, float h, int rows, int round, out float[] positions, out int[] indices)
        {
            positions = new float[rows * round * 3];
            for (int row = 0; row < rows; row++)
                for (int k = 0; k < round; k++)
                {
                    float a = k * 2f * UnityEngine.Mathf.PI / round;
                    int v = row * round + k;
                    positions[v * 3] = r * UnityEngine.Mathf.Cos(a);
                    positions[v * 3 + 1] = h * row / (rows - 1);
                    positions[v * 3 + 2] = r * UnityEngine.Mathf.Sin(a);
                }
            var list = new List<int>();
            for (int row = 0; row + 1 < rows; row++)
                for (int k = 0; k < round; k++)
                {
                    int a = row * round + k, b = row * round + (k + 1) % round, c = a + round, d = b + round;
                    list.Add(a); list.Add(b); list.Add(d);
                    list.Add(a); list.Add(d); list.Add(c);
                }
            indices = list.ToArray();
        }

        [Test]
        public void ANarrowHoleMarksTheClothRoundItsEdge_FadingInward()
        {
            // a neck hole: radius 6 cm, 30 cm long, rings every 3 cm
            Tube(0.06f, 0.3f, 11, 16, out float[] positions, out int[] indices);
            int count = positions.Length / 3;
            float[] share = ClothOpenings.Of(positions, count, new List<int[]> { indices }, indices);
            Assert.AreEqual(1f, share[0], 1e-4f, "on the edge");
            Assert.AreEqual(1f, share[10 * 16], 1e-4f, "on the other end's edge");
            Assert.That(share[1 * 16], Is.GreaterThan(0.3f).And.LessThan(1f), "3 cm in: part way");
            Assert.AreEqual(0f, share[5 * 16], "15 cm in: past the reach");
        }

        [Test]
        public void AWideHemMarksNothing()
        {
            // a cape's or a coat's hem: radius 30 cm round the man
            Tube(0.3f, 0.6f, 11, 32, out float[] positions, out int[] indices);
            int count = positions.Length / 3;
            float[] share = ClothOpenings.Of(positions, count, new List<int[]> { indices }, indices);
            foreach (float s in share) Assert.AreEqual(0f, s);
        }

        [Test]
        public void OnlyTheClothIsMarked_AndAWeldedSeamIsNoEdge()
        {
            Tube(0.06f, 0.3f, 11, 16, out float[] positions, out int[] indices);
            int count = positions.Length / 3;
            // the tube's lower half another part (the body), the upper half cloth
            var lower = new List<int>();
            var upper = new List<int>();
            for (int t = 0; t < indices.Length; t += 3)
                (indices[t] < 5 * 16 ? lower : upper).AddRange(new[] { indices[t], indices[t + 1], indices[t + 2] });
            float[] share = ClothOpenings.Of(positions, count, new List<int[]> { lower.ToArray(), upper.ToArray() }, upper.ToArray());
            Assert.AreEqual(0f, share[0], "the body's edge is not cloth");
            Assert.AreEqual(1f, share[10 * 16], 1e-4f, "the cloth's own edge");
            Assert.AreEqual(0f, share[5 * 16], "where the two parts meet is no edge");
        }

        [Test]
        public void TheShareRidesInUv1Y_OnlyOnTheCloth()
        {
            Tube(0.06f, 0.3f, 6, 12, out float[] positions, out int[] indices);
            int count = positions.Length / 3;
            var normals = new float[count * 3];
            var skinIndex = new int[count * 4];
            var skinWeight = new float[count * 4];
            for (int v = 0; v < count; v++) { skinWeight[v * 4] = 1; normals[v * 3] = 1; }
            var colors = new float[count * 3];
            var parts = new SplitParts { Body = new int[0], Steel = new int[0], Cloth = indices, Foil = new int[0], Worn = new int[0], Kinds = new string[0], Tiles = new int[0][] };
            SplitMesh split = SplitMeshes.Build("tube", count, positions, normals, skinIndex, skinWeight, colors, null, parts);
            var uv1 = new List<UnityEngine.Vector2>();
            split.Mesh.GetUVs(1, uv1);
            Assert.AreEqual(1f, uv1[0].y, 1e-4f, "the edge");
            Assert.AreEqual(0f, uv1[0].x, "no skin");
            UnityEngine.Object.DestroyImmediate(split.Mesh);
        }
    }
}
