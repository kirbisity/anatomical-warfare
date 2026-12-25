using System;
using System.Linq;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>How far a coarse kit's points are from their piece's edge (<see cref="KitEdges"/>), and what the coarse levels have drawn (<see cref="KitZone.Coarse"/>). No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class KitEdgesTests
    {
        // a flat grid of cells `side` m square
        private static KitEdges Grid(int rows, int cols, double side, out float[] points)
        {
            points = new float[rows * cols * 3];
            for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) { points[(r * cols + c) * 3] = (float)(c * side); points[(r * cols + c) * 3 + 1] = (float)(-r * side); }
            var index = new int[(rows - 1) * (cols - 1) * 6];
            int at = 0;
            for (int r = 0; r + 1 < rows; r++)
                for (int c = 0; c + 1 < cols; c++)
                    foreach (int v in new[] { 0, 1, cols, 1, cols + 1, cols }) index[at++] = r * cols + c + v;
            return new KitEdges(points, index, new byte[rows * cols], new byte[rows * cols]);
        }

        [Test]
        public void APointIsAsFarAsItsNearestEdge()
        {
            KitEdges edges = Grid(4, 5, 0.03, out _);
            Assert.That(edges.Distance[0], Is.EqualTo(0));
            Assert.That(edges.Distance[7], Is.EqualTo(0.03f).Within(1e-6));
            Assert.That(edges.Distance.Take(20).Count(d => d > 0), Is.EqualTo(6), "the inner points");
        }

        [Test]
        public void ATriangleAllOnTheEdgeGetsAMiddle()
        {
            KitEdges edges = Grid(4, 5, 0.03, out float[] points);
            Assert.That(edges.Middles.Length / 3, Is.EqualTo(2), "the two corners whose cell is cut across them");
            Assert.That(edges.Distance.Length, Is.EqualTo(22));
            Assert.That(edges.Index.Length, Is.EqualTo((24 + 2 * 2) * 3));
            Assert.That(edges.Distance[20], Is.EqualTo(0.01f).Within(1e-5));
            float[] grown = edges.Grown(points, 3);
            Assert.That(grown[60], Is.EqualTo((points[edges.Middles[0] * 3] + points[edges.Middles[1] * 3] + points[edges.Middles[2] * 3]) / 3).Within(1e-6));
            edges.Grown(new int[80], Enumerable.Range(0, 80).Select(i => i % 4 == 0 ? 1f : 0f).ToArray(), out int[] bones, out float[] weights);
            Assert.That(weights.Skip(80).Take(4).Sum(), Is.EqualTo(1f).Within(1e-6));
            Assert.That(bones.Length, Is.EqualTo(88));
        }

        [Test]
        public void APieceTooNarrowToHaveAnInsideHasNoEdge()
        {
            KitEdges edges = Grid(2, 6, 0.03, out _);
            Assert.That(edges.Distance.All(d => d == KitEdges.Most));
            Assert.That(edges.Middles, Is.Empty);
        }

        [Test]
        public void TheOlderKitsSayWhatIsDrawnByTheirParts()
        {
            Assert.That(KitZone.Coarse("SamuraiTosei", "skirt.front", "cloth").Finish, Is.EqualTo(KitZone.Laced));
            Assert.That(KitZone.Coarse("SamuraiTosei", "lShoulder", "lacquer").Finish, Is.EqualTo(KitZone.LacedWide));
            Assert.That(KitZone.Coarse("SamuraiTosei", "cuirass", "lacquer").Finish, Is.EqualTo(KitZone.Lacquer));
            Assert.That(KitZone.Coarse("NightPatrol", "lShoulder", "lacquer").Finish, Is.EqualTo(KitZone.LacedWide));
            Assert.That(KitZone.Of("NightPatrol", "gilt").R, Is.LessThan(0.02f), "nothing of his is gilt");
            Assert.That(KitZone.Coarse("KnightBascinet", "surcoat", "riveted").Finish, Is.EqualTo(KitZone.Rivets));
            Assert.That(KitZone.Coarse("MingOfficer", "coat", "riveted_boxed").Finish, Is.EqualTo(KitZone.Boxed));
        }
    }
}
