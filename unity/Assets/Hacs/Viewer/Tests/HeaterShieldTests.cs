using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>GV-UNITS F6: the heater (the Templar's) is drawn cut to its outline, white with the red cross pattée, a dark rim, the bare board behind.</summary>
    public class HeaterShieldTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static WeaponMeshFile.Entry Baked()
        {
            WeaponMeshFile file = WeaponMeshFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Weapons", "weaponmeshes.bytes")));
            int at = file.IndexOf(HeaterShield.Key, 1);
            Assert.GreaterOrEqual(at, 0, "the baked heater");
            return file.Entries[at];
        }

        private static bool Is(WeaponMeshFile.Entry e, int v, int rgb) => e.Rgba[v * 4] == (rgb >> 16 & 255) && e.Rgba[v * 4 + 1] == (rgb >> 8 & 255) && e.Rgba[v * 4 + 2] == (rgb & 255);

        [Test]
        public void TheHeaterIsCutToItsOutline_WhiteWithTheRedCross()
        {
            WeaponMeshFile.Entry baked = Baked();
            WeaponMeshFile.Entry drawn = WeaponMeshes.Drawn(baked);
            Assert.AreNotSame(baked, drawn);
            HeaterShield.Measure(baked, out float height, out float radius, out float half);
            Assert.AreEqual(0.8f, height, 0.02f, "SHIELDS.heater height");
            Assert.AreEqual(0.56f, 2 * radius * half, 0.02f, "SHIELDS.heater width");
            Assert.AreEqual(0.75f, radius, 0.05f, "SHIELDS.heater curve");
            int red = 0, white = 0, rim = 0;
            float topWidth = 0, lowWidth = 0, lowest = float.MaxValue;
            for (int v = 0; v < drawn.Vertices; v++)
            {
                if (Is(drawn, v, 0xa2201e)) red++;
                if (Is(drawn, v, 0xece8dc)) white++;
                if (Is(drawn, v, 0x4a3a2a)) rim++;
                Assert.AreEqual(0, drawn.Rgba[v * 4 + 3], "not the side's colour: the Temple's own paint");
                float x = Math.Abs(drawn.Positions[v * 3]), y = drawn.Positions[v * 3 + 1];
                if (y > height * 0.3f) topWidth = Math.Max(topWidth, x);
                if (y < -height * 0.35f) lowWidth = Math.Max(lowWidth, x);
                lowest = Math.Min(lowest, y);
            }
            Assert.Greater(red, 40, "the cross");
            Assert.Greater(white, 100, "the field");
            Assert.Greater(rim, 40, "the rim");
            Assert.Less(lowWidth, topWidth * 0.7f, "it narrows to the point (a heater, not a board)");
            Assert.AreEqual(-height / 2, lowest, 0.01f, "the point at the bottom");
            // every painted triangle faces the front (+z), the cross in front of the field
            for (int t = 0; t < drawn.Indices.Length; t += 3)
            {
                int a = drawn.Indices[t], b = drawn.Indices[t + 1], c = drawn.Indices[t + 2];
                if (!Is(drawn, a, 0xa2201e)) continue;
                var pa = new Vector3(drawn.Positions[a * 3], drawn.Positions[a * 3 + 1], drawn.Positions[a * 3 + 2]);
                var pb = new Vector3(drawn.Positions[b * 3], drawn.Positions[b * 3 + 1], drawn.Positions[b * 3 + 2]);
                var pc = new Vector3(drawn.Positions[c * 3], drawn.Positions[c * 3 + 1], drawn.Positions[c * 3 + 2]);
                Assert.GreaterOrEqual(Vector3.Cross(pb - pa, pc - pa).z, 0f, "a cross triangle facing the front");
            }
            Mesh mesh = WeaponMeshes.Make(drawn);
            Assert.AreEqual(drawn.Vertices, mesh.vertexCount);
            UnityEngine.Object.DestroyImmediate(mesh);
        }
    }
}
