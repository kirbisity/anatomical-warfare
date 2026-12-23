using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>A heavy man's elbows drawn clear of his kit (<see cref="KitRoom"/>), on a skirt of plates round the hips. No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class KitRoomTests
    {
        private static readonly BoneFrame[] Bind = KitBodies.Bind("standard", out _);

        // a round of points a hand's breadth inside the arms, from under the hips to the ribs
        private static KitRoom Room()
        {
            var points = new List<float>();
            for (int h = 0; h <= 60; h++)
                for (int a = 0; a < 72; a++)
                {
                    D3 p = D3.Add(Bind[Rig.Pelvis].Origin, new D3(0.18 * Math.Cos(a * Math.PI / 36), -0.2 + h * 0.01, 0.18 * Math.Sin(a * Math.PI / 36)));
                    points.Add((float)p.X); points.Add((float)p.Y); points.Add((float)p.Z);
                }
            int n = points.Count / 3;
            var kit = new KitFile { Vertices = n, Position = points.ToArray(), BoneIndex = new int[n * 4], Weights = new float[n * 4] };
            for (int v = 0; v < n; v++) kit.Weights[v * 4] = 1;
            return new KitRoom(kit, Bind);
        }

        private static KitWearer Man(double girth)
        {
            var g = new double[Rig.BoneCount];
            for (int b = 0; b < g.Length; b++) g[b] = girth;
            return KitWearer.Fit(Bind, Bind, g, 1);
        }

        private static readonly D3 Shoulder = Bind[Rig.LUpperArm].Origin, Elbow = D3.Add(Shoulder, new D3(-0.0153, -0.3059, 0.0428)), Hand = D3.Add(Shoulder, new D3(0.0547, -0.6242, 0.0747));

        [Test]
        public void AHeavyMansElbowGoesOutAndHisArmKeepsItsLength()
        {
            D3 now = Room().Elbow(Shoulder, Elbow, Hand, Bind[Rig.Pelvis], Man(1.2));
            Assert.That(now.Z - Elbow.Z, Is.GreaterThan(0.012).And.LessThan(KitRoom.Most + 0.005));
            Assert.That(D3.Length(D3.Sub(now, Shoulder)), Is.EqualTo(D3.Length(D3.Sub(Elbow, Shoulder))).Within(1e-9));
            Assert.That(D3.Length(D3.Sub(now, Hand)), Is.EqualTo(D3.Length(D3.Sub(Elbow, Hand))).Within(1e-9));
        }

        [Test]
        public void TheKitsOwnBodyAndAnArmHeldAwayAreLeft()
        {
            Assert.That(Room().Elbow(Shoulder, Elbow, Hand, Bind[Rig.Pelvis], Man(1)), Is.EqualTo(Elbow));
            D3 away = D3.Add(Elbow, new D3(0, 0.1, 0.25)), hand = D3.Add(Hand, new D3(0.2, 0.2, 0.3));
            Assert.That(Room().Elbow(Shoulder, away, hand, Bind[Rig.Pelvis], Man(1.2)), Is.EqualTo(away));
        }

        [Test]
        public void ItComesOnByDegrees()
        {
            KitRoom room = Room();
            double last = 0, most = 0;
            for (int i = 0; i <= 200; i++)
            {
                var off = new D3(0, 0, 0.12 - i * 0.001);
                D3 elbow = D3.Add(Elbow, off), now = room.Elbow(Shoulder, elbow, D3.Add(Hand, off), Bind[Rig.Pelvis], Man(1.2));
                double move = D3.Length(D3.Sub(now, elbow));
                if (i > 0) most = Math.Max(most, Math.Abs(move - last));
                last = move;
            }
            Assert.That(most, Is.LessThan(0.004), "m of elbow for a mm of arm");
        }
    }
}
