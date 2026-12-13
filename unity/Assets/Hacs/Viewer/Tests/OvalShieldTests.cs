using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>Fable review 1, B #1: the late Roman oval is drawn cut to its oval (no square plane behind it), painted with its pale ring and rays.</summary>
    public class OvalShieldTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        private static WeaponMeshFile.Entry Baked()
        {
            WeaponMeshFile file = WeaponMeshFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Weapons", "weaponmeshes.bytes")));
            int at = file.IndexOf(OvalShield.Key, 1);
            Assert.GreaterOrEqual(at, 0, "the baked oval");
            return file.Entries[at];
        }

        [Test]
        public void TheOvalHasNoCornersBeyondItsOutline()
        {
            WeaponMeshFile.Entry baked = Baked();
            OvalShield.Measure(baked, out float height, out float width, out float radius);
            Assert.AreEqual(1.05f, height, 0.02f, "LATE_SHIELDS.oval height");
            Assert.AreEqual(0.8f, width, 0.02f, "LATE_SHIELDS.oval width");
            Assert.AreEqual(1.6f, radius, 0.1f, "SHIELDS.oval curve");
            WeaponMeshFile.Entry drawn = WeaponMeshes.Drawn(baked);
            Assert.AreNotSame(baked, drawn);
            int field = 0, pale = 0;
            float halfW = width / 2, halfH = height / 2;
            for (int v = 0; v < drawn.Vertices; v++)
            {
                byte a = drawn.Rgba[v * 4 + 3];
                if (a == 255) field++;
                if (drawn.Rgba[v * 4] == 0xe2 && drawn.Rgba[v * 4 + 1] == 0xd6 && drawn.Rgba[v * 4 + 2] == 0xb4) pale++;
                // every painted vertex (the field and the device; the rim tube stands a little proud) lies inside the oval
                if (a == 255 || drawn.Rgba[v * 4] == 0xe2)
                {
                    float x = drawn.Positions[v * 3], y = drawn.Positions[v * 3 + 1];
                    // (x is along the dish: its arc length is close to x for this shallow a dish)
                    float across = radius * (float)Math.Asin(Math.Min(1.0, Math.Abs(x) / radius));
                    float e = across / halfW * (across / halfW) + y / halfH * (y / halfH);
                    Assert.LessOrEqual(e, 1.01f, "a painted point outside the oval: a corner of the old square plane");
                }
            }
            Assert.Greater(field, 200, "the field, tinted by the wearer's paint");
            Assert.Greater(pale, 100, "the pale border, ring and rays");
            // the corner of the board's rectangle is empty: no triangle covers (0.9 halfW, 0.9 halfH)
            Assert.IsFalse(Covers(drawn, 0.9f * halfW, 0.9f * halfH), "the corner of the square plane");
            Assert.IsTrue(Covers(drawn, 0.2f * halfW, 0.2f * halfH), "the oval's own face");
            // the baked boss (iron) and rim (rawhide) are kept
            int iron = 0;
            for (int v = 0; v < drawn.Vertices; v++) if (drawn.Rgba[v * 4] == 106 && drawn.Rgba[v * 4 + 1] == 110 && drawn.Rgba[v * 4 + 2] == 118) iron++;
            Assert.Greater(iron, 100, "the boss");
        }

        /// <summary>Whether any triangle of the mesh covers (x, y) seen from the front.</summary>
        private static bool Covers(WeaponMeshFile.Entry e, float x, float y)
        {
            var p = new Vector2(x, y);
            for (int t = 0; t < e.Indices.Length; t += 3)
            {
                Vector2 a = P(e, e.Indices[t]), b = P(e, e.Indices[t + 1]), c = P(e, e.Indices[t + 2]);
                float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
                bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                if (!(neg && pos)) return true;
            }
            return false;
        }

        private static Vector2 P(WeaponMeshFile.Entry e, int v) => new Vector2(e.Positions[v * 3], e.Positions[v * 3 + 1]);
        private static float Cross(Vector2 p, Vector2 a, Vector2 b) => (a.x - p.x) * (b.y - p.y) - (b.x - p.x) * (a.y - p.y);
    }
}
