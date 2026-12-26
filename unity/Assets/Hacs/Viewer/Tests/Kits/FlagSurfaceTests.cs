using System;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>A flag's drawn pieces cut along the cloth's grid and laid on it (<see cref="FlagSurface"/>). No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class FlagSurfaceTests
    {
        private static float Area(FlagSurface s)
        {
            float area = 0;
            for (int t = 0; t < s.Triangles.Length; t += 3)
            {
                int a = s.Triangles[t], b = s.Triangles[t + 1], c = s.Triangles[t + 2];
                area += ((s.U[b] - s.U[a]) * (s.V[c] - s.V[a]) - (s.U[c] - s.U[a]) * (s.V[b] - s.V[a])) / 2;
            }
            return area;
        }

        [Test]
        public void APieceCutAlongTheGridKeepsItsAreaAndItsWinding()
        {
            var surface = new FlagSurface(9, 6);
            // a slanted four-sided piece, given clockwise; and a triangle given the other way
            surface.Add(new[] { 0.1f, 0.2f, 0.3f, 0.9f, 0.85f, 0.7f, 0.6f, 0.05f }, 1, 0.002f);
            surface.Seal();
            float four = Math.Abs(Area(surface));
            Assert.That(four, Is.EqualTo(0.39375f).Within(1e-4f), "the four-sided piece's area");
            var other = new FlagSurface(9, 6);
            other.Add(new[] { 0.1f, 0.1f, 0.9f, 0.1f, 0.5f, 0.8f }, 1, 0.002f);
            other.Seal();
            Assert.That(Math.Abs(Area(other)), Is.EqualTo(0.28f).Within(1e-4f), "the triangle's area");
            Assert.That(Math.Sign(Area(other)), Is.EqualTo(Math.Sign(Area(surface))), "both wound the one way");
            for (int t = 0; t < surface.Triangles.Length; t += 3)
            {
                int a = surface.Triangles[t], b = surface.Triangles[t + 1], c = surface.Triangles[t + 2];
                float wound = (surface.U[b] - surface.U[a]) * (surface.V[c] - surface.V[a]) - (surface.U[c] - surface.U[a]) * (surface.V[b] - surface.V[a]);
                // (a cut may leave a triangle with no area: three points in a line)
                if (Math.Abs(wound) < 1e-7f) continue;
                Assert.That(Math.Sign(wound), Is.EqualTo(Math.Sign(Area(surface))), "each triangle wound as the whole");
            }
        }

        [Test]
        public void LaidOnAFlatClothEachPointIsWhereItWasPaintedOnItsOwnFace()
        {
            var cloth = new FlagCloth(1.2f, 0.8f, 0, FlagHold.Staff, FlagStuff.Linen, 5, 4, 1);
            // (a rigid frame: the cloth held everywhere would be simplest; laid and not stepped it is flat but for a few millimetres)
            cloth.Lay(new FlagPose { X = 2, Y = 3, Z = 1, DownY = -1, OutX = 1 });
            var surface = new FlagSurface(9, 6);
            surface.Add(new[] { 0.25f, 0.25f, 0.75f, 0.25f, 0.75f, 0.75f, 0.25f, 0.75f }, 7, 0.01f);
            surface.Add(new[] { 0.25f, 0.25f, 0.75f, 0.25f, 0.75f, 0.75f, 0.25f, 0.75f }, 7, -0.01f);
            // a fringe below the cloth
            surface.Add(new[] { 0.4f, 1f, 0.6f, 1f, 0.6f, 1.1f, 0.4f, 1.1f }, 7, 0.01f);
            surface.Seal();
            var places = new float[surface.Count * 3];
            var normals = new float[surface.Count * 3];
            cloth.Renormal();
            surface.Skin(cloth, places, normals);
            for (int p = 0; p < surface.Count; p++)
            {
                Assert.That(places[p * 3], Is.EqualTo(2 + surface.U[p] * 1.2f).Within(0.006f), "along the cloth");
                Assert.That(places[p * 3 + 1], Is.EqualTo(3 - surface.V[p] * 0.8f).Within(0.006f), "down it");
                Assert.That(Math.Abs(places[p * 3 + 2] - 1), Is.EqualTo(0.01f).Within(0.006f), "a hair off its face");
                Assert.That(Math.Sign(places[p * 3 + 2] - 1), Is.EqualTo(Math.Sign(normals[p * 3 + 2])), "on the face it looks from");
            }
            for (int t = 0; t < surface.Triangles.Length; t += 3)
            {
                int a = surface.Triangles[t] * 3, b = surface.Triangles[t + 1] * 3, c = surface.Triangles[t + 2] * 3;
                float z = (places[b] - places[a]) * (places[c + 1] - places[a + 1]) - (places[b + 1] - places[a + 1]) * (places[c] - places[a]);
                if (Math.Abs(z) > 1e-6f) Assert.That(Math.Sign(z), Is.EqualTo(Math.Sign(normals[a + 2])), "each triangle wound the way its face looks");
            }
        }

        [Test]
        public void AFieldKeepsEachFlagItsClothAndMakesTheNearestFinest()
        {
            var kind = new FlagKind { Width = 1.2f, Height = 1.2f, Hold = FlagHold.Staff, Stuff = FlagStuff.Linen, Fine = new FlagSurface(17, 12), Middle = new FlagSurface(9, 6), Coarse = new FlagSurface(5, 4) };
            foreach (FlagSurface surface in new[] { kind.Fine, kind.Middle, kind.Coarse })
            {
                surface.Add(new[] { 0f, 0f, 1f, 0f, 1f, 1f, 0f, 1f }, 1, 0.001f);
                surface.Add(new[] { 0f, 0f, 1f, 0f, 1f, 1f, 0f, 1f }, 1, -0.001f);
                surface.Seal();
            }
            var field = new FlagField();
            var air = new FlagAir { X = 6 };
            FlagField.Flag[] first = null;
            for (int frame = 0; frame < 90; frame++)
            {
                air.Time = frame / 60f;
                field.Begin();
                var now = new FlagField.Flag[5];
                // five bearers in a row, walking; the eye beside the first
                for (int n = 0; n < 5; n++) now[n] = field.Put(3, kind, new FlagPose { X = n * 12f + frame * 0.02f, Y = 3, Z = 0, DownY = -1, OutX = 1 }, 0);
                field.Step(1 / 60f, air, 0, 2, -5, frame % 2 == 0);
                first ??= now;
                for (int n = 0; n < 5; n++) Assert.That(now[n], Is.SameAs(first[n]), "the same flag from frame to frame");
            }
            Assert.That(field.Flags.Count, Is.EqualTo(5));
            Assert.That(first[0].Level, Is.EqualTo(0), "the nearest is finest");
            Assert.That(first[1].Level, Is.EqualTo(0).Or.EqualTo(1));
            Assert.That(first[2].Level, Is.EqualTo(1));
            Assert.That(first[4].Level, Is.EqualTo(2));
            Assert.That(first[0].Places.Length, Is.EqualTo(kind.Fine.Count * 3));
            Assert.That(first[4].Places.Length, Is.EqualTo(kind.Middle.Count * 3));
            // its fly has gone downwind
            float most = 0;
            for (int p = 0; p < first[0].Places.Length; p += 3) most = Math.Max(most, first[0].Places[p] - first[0].Pose.X);
            Assert.That(most, Is.GreaterThan(0.6f), "it flies");
            // a flag no longer named is kept a while, unstepped (its bearer out of view comes back to the same cloth), and then gone
            int gone = 0;
            field.Gone = f => gone++;
            field.Begin();
            field.Put(3, kind, new FlagPose { X = 1.8f, Y = 3, Z = 0, DownY = -1, OutX = 1 }, 0);
            field.Step(1 / 60f, air, 0, 2, -5);
            Assert.That(gone, Is.EqualTo(0));
            Assert.That(field.Flags.Count, Is.EqualTo(5));
            Assert.That(field.Flags[0], Is.SameAs(first[0]));
            for (int n = 0; n < (int)(FlagField.Keep / 0.05f) + 5; n++)
            {
                field.Begin();
                field.Put(3, kind, new FlagPose { X = 1.8f, Y = 3, Z = 0, DownY = -1, OutX = 1 }, 0);
                field.Step(0.05f, air, 0, 2, -5);
            }
            Assert.That(gone, Is.EqualTo(4));
            Assert.That(field.Flags.Count, Is.EqualTo(1));
        }
    }
}
