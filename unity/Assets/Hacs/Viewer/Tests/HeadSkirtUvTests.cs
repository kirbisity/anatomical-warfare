using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// (round 16) A photo head carries its skirt in uv1 (2 + how far down the skirt, the neck's normal), for the showcase's feather of the head into
    /// the neck (HacsUrpForward: _HeadFeather); a painted head's uv1 is all zeros, so nothing of it is feathered.
    /// </summary>
    public class HeadSkirtUvTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        [Test]
        public void PhotoHeadsCarryTheSkirtInUv1_PaintedHeadsZeros()
        {
            RecordedJsFrames source = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", "sarhu60.bytes"));
            var material = new Material(Shader.Find("Hacs/Face")) { enableInstancing = true };
            var bodies = new BodyRenderer(null);
            var heads = new HeadRenderer(material, material) { LazyCrowd = false };
            try
            {
                bodies.Build(source);
                heads.Build(source, bodies);
                int photo = 0, painted = 0;
                var uv1 = new List<Vector4>();
                for (int i = 0; i < source.FighterCount; i++)
                {
                    Mesh mesh = heads.HeadMeshOf(i);
                    if (mesh == null) continue;
                    mesh.GetUVs(1, uv1);
                    Assert.AreEqual(mesh.vertexCount, uv1.Count, "man " + i + ": a uv1 for every vertex");
                    if (heads.HeadPainted(i))
                    {
                        foreach (Vector4 u in uv1) Assert.AreEqual(Vector4.zero, u, "man " + i + ": a painted head's uv1 is zero");
                        painted++;
                        continue;
                    }
                    int set = 0, skirt = 0, above = 0;
                    foreach (Vector4 u in uv1)
                    {
                        if (u == Vector4.zero) continue;
                        set++;
                        Assert.AreEqual(1f, new Vector3(u.y, u.z, u.w).magnitude, 1e-3f, "man " + i + ": the neck's normal is a unit");
                        Assert.LessOrEqual(u.x, 3.0001f, "man " + i + ": no further than the skirt's end");
                        if (u.x >= 2f) skirt++; else above++;
                    }
                    Assert.Greater(skirt, 0, "man " + i + ": the skirt's vertices marked");
                    Assert.Greater(above, 0, "man " + i + ": the rows above the jaw line marked too");
                    photo++;
                }
                Assert.Greater(photo, 0, "photo heads in sarhu60");
                Assert.Greater(painted, 0, "painted heads in sarhu60");
            }
            finally
            {
                heads.Dispose();
                bodies.Dispose();
                Object.DestroyImmediate(material);
            }
        }
    }
}
