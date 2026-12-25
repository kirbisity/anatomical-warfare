using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// (mac/looks-w5) The reins drawn as flat straps in the tail's mesh (<see cref="HorseTackRenderer.LayReins"/>, <see cref="HorseTackRenderer.TailAndReinsMesh"/>):
    /// each rein's two straps (level and upright) follow the hang's rein line (their middles on the line, as drawn: SimSpace), are <see cref="HorseTackRenderer.ReinWidth"/> across and at right angles, and ride
    /// the world bone; the tail's ribbons keep their triangles and their bone.
    /// </summary>
    public class HorseReinStrapTests
    {
        private static float[] Line()
        {
            // two reins of HorseHang.ReinPoints points, written as the hang writes them: each segment's two ends (JS axes)
            int segments = HorseHang.ReinPoints - 1;
            var from = new float[2 * segments * 2 * 3];
            int at = 0;
            for (int side = 0; side < 2; side++)
                for (int k = 0; k < segments; k++)
                    for (int n = 0; n < 2; n++)
                    {
                        float t = (float)(k + n) / segments;
                        from[at++] = 0.4f + 0.9f * t;
                        from[at++] = 1.5f - 0.3f * t * (1 - t);
                        from[at++] = (side == 0 ? 1 : -1) * (0.06f + 0.02f * t);
                    }
            return from;
        }

        [Test]
        public void EachStrapLiesOnItsReinFlatAndAsWideAsAStrap()
        {
            float[] from = Line();
            const int first = 5;
            var to = new Vector3[first + HorseTackRenderer.ReinVertices];
            HorseTackRenderer.LayReins(from, to, first);
            int segments = HorseHang.ReinPoints - 1;
            for (int side = 0; side < 2; side++)
                for (int j = 0; j < HorseHang.ReinPoints; j++)
                {
                    int at = ((side * segments + Mathf.Min(j, segments - 1)) * 2 + (j == segments ? 1 : 0)) * 3;
                    var point = new Vector3(from[at], from[at + 1], SimDrawn.Z(from[at + 2]));
                    int v = first + (side * HorseHang.ReinPoints + j) * 4;
                    Vector3 a = to[v], b = to[v + 1], c = to[v + 2], d = to[v + 3];
                    string at2 = "side " + side + " point " + j;
                    Assert.That(((a + b) * 0.5f - point).magnitude, Is.LessThan(1e-5f), at2 + ": the level strap's middle on the rein");
                    Assert.That(((c + d) * 0.5f - point).magnitude, Is.LessThan(1e-5f), at2 + ": the upright strap's middle on the rein");
                    Assert.That((a - b).magnitude, Is.EqualTo(HorseTackRenderer.ReinWidth).Within(1e-5f), at2 + ": the level strap's width");
                    Assert.That((c - d).magnitude, Is.EqualTo(HorseTackRenderer.ReinWidth).Within(1e-5f), at2 + ": the upright strap's width");
                    Assert.That(Mathf.Abs(a.y - b.y), Is.LessThan(1e-6f), at2 + ": the level strap lies level across");
                    Assert.That(Mathf.Abs(Vector3.Dot((a - b).normalized, (c - d).normalized)), Is.LessThan(1e-4f), at2 + ": the two straps at right angles");
                }
            for (int v = 0; v < first; v++) Assert.AreEqual(Vector3.zero, to[v], "the tail's points are left alone");
        }

        [Test]
        public void TheStrapsRideTheWorldBoneInTheTailsMesh()
        {
            const int tail = 4;
            int[] tailIndices = { 0, 1, 2, 1, 3, 2 };
            var colours = new float[tail * 3];
            var points = new Vector3[tail + HorseTackRenderer.ReinVertices];
            Mesh mesh = HorseTackRenderer.TailAndReinsMesh("test", points, tail, tailIndices, colours);
            try
            {
                Assert.AreEqual(tailIndices.Length + 2 * (HorseHang.ReinPoints - 1) * 12, mesh.triangles.Length, "the tail's triangles and two quads a strap, two straps a rein segment");
                var bones = new System.Collections.Generic.List<Vector4>();
                mesh.GetUVs(2, bones);
                for (int v = 0; v < points.Length; v++)
                    Assert.AreEqual(v < tail ? 0f : HorseTackRenderer.WorldBone, bones[v].x, "vertex " + v + "'s bone");
                int[] triangles = mesh.triangles;
                for (int t = tailIndices.Length; t < triangles.Length; t++) Assert.That(triangles[t], Is.GreaterThanOrEqualTo(tail), "a strap's triangle uses the straps' points");
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        /// <summary>A horse at a gallop and turning, drawn twice between two of the fight's frames (the chain does not step for the second): his tail's root is on his dock all the same.</summary>
        [Test]
        public void TheTailStaysOnTheDockBetweenTheFightsFrames()
        {
            TackModel model = TackFile.FromBytes(Resources.Load<TextAsset>("hacs-horsetack").bytes).Models[0];
            var hang = new HorseHang(model);
            var motion = new HairMotion { Pace = 1, Stream = 0.5 };
            float[] at = null;
            for (int step = 0; step <= 41; step++)
            {
                double t = step / 60.0 + (step == 41 ? 0.008 : 0), yaw = 1.5 * t, x = 9 * t;
                double[] frame = { System.Math.Cos(yaw), 0, -System.Math.Sin(yaw), 0, 0, 1, 0, 0, System.Math.Sin(yaw), 0, System.Math.Cos(yaw), 0, x, 0, 0, 1 };
                hang.UpdateTail(frame, motion, step == 41 ? 0 : 1.0 / 60);
                at = hang.TailPositions;
            }
            var root = new Vector3((float)(model.TailRootX + (HorseBaseData.DockRoot[0] - HorseBaseData.DockEnd[0]) * model.Withers), (float)(model.TailRootY + (HorseBaseData.DockRoot[1] - HorseBaseData.DockEnd[1]) * model.Withers), 0);
            for (int strand = 0; strand < HorseHang.TailStrands; strand++)
            {
                int v = strand * HorseHang.TailPlaces * 6;
                var middle = new Vector3(at[v] + at[v + 3], at[v + 1] + at[v + 4], at[v + 2] + at[v + 5]) * 0.5f;
                Assert.That((middle - root).magnitude, Is.LessThan(0.06f * (float)model.Withers), "lock " + strand);
            }
        }
    }
}
