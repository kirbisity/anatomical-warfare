using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// (round 15, review B#9) The lofted armour's bare skin is marked in uv1.x (1 on a skin vertex, 0 elsewhere), so the showcase shader lights it as
    /// the photo face it meets at the neck; every mesh has the channel (zeros where none is skin), as Metal feeds a missing one whatever it holds.
    /// </summary>
    public class ArmourSkinLightTests
    {
        private static SplitMesh Quad(bool[] skin)
        {
            float[] positions = { 0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0 };
            float[] normals = { 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1 };
            var skinIndex = new int[16];
            var skinWeight = new float[16];
            for (int v = 0; v < 4; v++) skinWeight[v * 4] = 1;
            var colors = new float[12];
            for (int k = 0; k < colors.Length; k++) colors[k] = 0.5f;
            int[] indices = { 0, 1, 2, 0, 2, 3 };
            SplitParts parts = SplitParts.Of(indices, null, new bool[4], skin ?? new bool[4]);
            return SplitMeshes.Build("quad", 4, positions, normals, skinIndex, skinWeight, colors, null, parts, null, null, skin);
        }

        [Test]
        public void SkinVerticesAreMarkedInUv1_TheRestZero()
        {
            SplitMesh split = Quad(new[] { true, true, false, false });
            var uv1 = new List<Vector2>();
            split.Mesh.GetUVs(1, uv1);
            Assert.That(uv1.Count, Is.EqualTo(4));
            Assert.That(uv1[0].x, Is.EqualTo(1f));
            Assert.That(uv1[1].x, Is.EqualTo(1f));
            Assert.That(uv1[2].x, Is.EqualTo(0f));
            Assert.That(uv1[3].x, Is.EqualTo(0f));
        }

        [Test]
        public void AMeshWithNoSkinStillHasTheChannel_AllZero()
        {
            SplitMesh split = Quad(null);
            var uv1 = new List<Vector2>();
            split.Mesh.GetUVs(1, uv1);
            Assert.That(uv1.Count, Is.EqualTo(4));
            foreach (Vector2 uv in uv1) Assert.That(uv, Is.EqualTo(Vector2.zero));
        }
    }
}
