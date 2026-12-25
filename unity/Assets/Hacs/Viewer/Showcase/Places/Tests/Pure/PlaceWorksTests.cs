using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.Engine;
using Hacs.Viewer.Land;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>The battle cards' works (12-22): each drawn where the sim, by its own compiled works, stops a man on it or sinks him in it.</summary>
    public sealed class PlaceWorksTests
    {
        // (a slope under them, as a place's land: the works stand on the ground that is there)
        private static double Ground(double x, double z) => 0.03 * x - 0.02 * z;
        private static readonly Dictionary<string, (double X, double Z)> Floors = new Dictionary<string, (double, double)>
        {
            ["agincourt"] = (50, 11.5), ["pavia"] = (30, 14), ["nagashino"] = (34, 12), ["byeokjegwan"] = (24, 14), ["rhodes"] = (15, 10), ["malta"] = (15, 10), ["cerignola"] = (32, 11), ["qiJiguang"] = (14, 9),
        };

        private static PlaceWorks.Laid Lay(string card, Func<double, double, double> ground = null) => PlaceWorks.Lay(card, Floors[card].X, Floors[card].Z, ground ?? Ground);
        private static IEnumerable<P3> Points(TownMesh m, string surface = null) => m.Parts.Where(p => surface == null || p.Key == surface).SelectMany(p => p.Value.Positions);

        [Test]
        public void EveryWorkOfEveryCardIsDrawnOrSaidWhyNot()
        {
            string[] with = LevelWorks.Of.Where(c => c.Value.Works != null).Select(c => c.Key).ToArray();
            Assert.That(with, Is.EquivalentTo(Floors.Keys), "a card with works this test does not know: give it its floor here");
            foreach (string card in with)
            {
                Works w = LevelWorks.For(card).Works;
                PlaceWorks.Laid laid = Lay(card);
                if (w.Stakes != null) Assert.That(Points(laid.Low, "stakewood"), Is.Not.Empty, card);
                if (w.Ditches != null) { (double near, double far) = PlaceTrench.Range(Floors[card].Z); Assert.That(PlaceTrench.Of(card, near, far), Has.Count.EqualTo(w.Ditches.Count), card); }
                if (w.Breach != null) Assert.That(laid.Tall.Vertices, Is.GreaterThan(0), card);
                foreach (WorksWall wall in w.Walls ?? new List<WorksWall>())
                    if (wall.Kind == "wood") Assert.That(PlaceWorks.Woods(card), Is.Not.Empty, card);
                    else if (wall.Kind == "palisade") Assert.That(Points(laid.Low, "log"), Is.Not.Empty, card);
                    else if (wall.Kind == "earth") Assert.That(Points(laid.Low, "rammedearth"), Is.Not.Empty, card);
                    else Assert.That(wall.Kind == "stone" && w.PlaceDraws == true && w.Breach != null, card + ": a wall of a kind nothing draws: " + wall.Kind);
                foreach (GridWorksSoft s in EnvLie.Compiled(w).Soft)
                    Assert.That(Points(laid.Low, "mire").Any() || Points(laid.Low, "plough").Any() || PlaceWorks.OwnGround(s, Floors[card].X, Floors[card].Z), card + ": its soft ground");
                TestContext.WriteLine(card + ": " + laid.Vertices + " vertices, " + PlaceWorks.Woods(card).Count + " trees and bushes");
                Assert.That(laid.Vertices, Is.LessThan(40000), card);
                foreach (TownMesh m in new[] { laid.Low, laid.Water, laid.Tall })
                    foreach (TownMesh.Part part in m.Parts.Values)
                    {
                        foreach (P3 p in part.Positions) if (double.IsNaN(p.X + p.Y + p.Z)) Assert.Fail(card + ": a point is nowhere");
                        foreach (P3 n in part.Normals) if (!(Math.Abs(n.Length - 1) < 1e-6)) Assert.Fail(card + ": a normal of length " + n.Length);
                    }
            }
            Assert.That(PlaceWorks.Draws(null) || PlaceWorks.Draws("sekigahara"), Is.False);
            Assert.That(Lay("cerignola").Vertices, Is.EqualTo(0), "its ditch is the trench's");
        }

        [Test]
        public void AgincourtsStakesPointWhereTheSimsDo()
        {
            List<GridWorksStake> stakes = EnvLie.Compiled(LevelWorks.For("agincourt").Works).Stakes;
            Assert.That(stakes.Count, Is.EqualTo(24));
            P3[] cut = Points(Lay("agincourt").Low, "cutwood").ToArray(), wood = Points(Lay("agincourt").Low, "stakewood").ToArray();
            foreach (GridWorksStake s in stakes)
            {
                double foot = Ground(s.Foot[0], -s.Foot[1]);
                var tip = new P3(s.Tip[0], foot + s.Tip[1], -s.Tip[2]);
                Assert.That(cut.Min(p => (p - tip).Length), Is.LessThan(0.01), "the point of stake " + s.Id);
                Assert.That(wood.Where(p => (p - new P3(s.Foot[0], foot, -s.Foot[1])).Length < 1.2).Min(p => p.Y), Is.LessThan(foot - 0.2), "stake " + s.Id + " is driven in");
            }
        }

        [Test]
        public void QiJiguangsEarthIsAsThickAndHighAsTheSimsOnTheGroundWithItsGapsOpen()
        {
            List<Wall> walls = EnvLie.Compiled(LevelWorks.For("qiJiguang").Works).Walls;
            Assert.That(walls.Count, Is.EqualTo(3));
            P3[] earth = Points(Lay("qiJiguang").Low, "rammedearth").ToArray(), all = Points(Lay("qiJiguang").Low).ToArray();
            double Off(Wall w, P3 p)
            {
                double t = Math.Max(0, Math.Min(w.Length, (p.X - w.A[0]) * w.U[0] + (-p.Z - w.A[1]) * w.U[1]));
                return Math.Sqrt(Math.Pow(p.X - w.A[0] - w.U[0] * t, 2) + Math.Pow(-p.Z - w.A[1] - w.U[1] * t, 2));
            }
            foreach (Wall w in walls)
            {
                double half = EnvLie.HalfThick(w);
                P3[] own = earth.Where(p => Off(w, p) < 1).ToArray();
                double High(P3 p) => p.Y - Ground(p.X, p.Z);
                Assert.That(own.Max(High), Is.InRange(w.Height - 0.2, w.Height + 0.01), "its top");
                Assert.That(own.Min(High), Is.LessThan(0), "it stands in the ground, not over it");
                // (over the spoil at its foot nothing of the earth is outside what the sim stops men on)
                Assert.That(own.Where(p => High(p) > 0.25).Max(p => Off(w, p)), Is.EqualTo(half).Within(0.03));
            }
            // (nothing stands or lies in the gaps for a squad to walk through)
            foreach (P3 p in all) Assert.That(walls.Min(w => Off(w, p)), Is.LessThan(0.8), "something at " + p.X + ", " + p.Z);
        }

        [Test]
        public void NagashinosFenceStandsWithItsGapsOpen()
        {
            GridWorks works = EnvLie.Compiled(LevelWorks.For("nagashino").Works);
            P3[] logs = Points(Lay("nagashino", (x, z) => 0).Low, "log").Concat(Points(Lay("nagashino", (x, z) => 0).Low, "hessian")).ToArray();
            Assert.That(works.Walls.Count, Is.EqualTo(4), "three gaps make four stretches");
            // (every timber lies along a stretch the sim stands, none reaching more than a hand into a gap)
            foreach (P3 p in logs)
                Assert.That(works.Walls.Any(w => Math.Abs(p.X - w.A[0]) < 0.35 && -p.Z > Math.Min(w.A[1], w.B[1]) - 0.3 && -p.Z < Math.Max(w.A[1], w.B[1]) + 0.3), "a timber in a gap at " + p.X + ", " + p.Z);
            foreach (Wall w in works.Walls)
                for (double t = 0; t <= w.Length; t += 0.25)
                    Assert.That(logs.Any(p => Math.Abs(-p.Z - (w.A[1] + w.U[1] * t)) < 1.3), "the fence is whole");
            Assert.That(Points(Lay("nagashino", (x, z) => 0).Low, "cutwood").Max(p => p.Y), Is.EqualTo(1.5).Within(0.02));
            Assert.That(LevelWorks.For("nagashino").Camps, Is.False);
            Assert.That(LevelWorks.For("sekigahara")?.Camps ?? true, Is.True);
        }

        [Test]
        public void TheStreamLiesInTheSimsSoftGround()
        {
            PlaceWorks.Laid laid = Lay("nagashino");
            P3[] water = Points(laid.Water).Where(p => Math.Abs(p.Z) <= 13).ToArray();
            Assert.That(water.Max(p => p.X), Is.InRange(1.35, 1.65));
            Assert.That(water.Min(p => p.X), Is.InRange(-1.65, -1.35));
            foreach (P3 p in Points(laid.Water)) Assert.That(p.Y - Ground(p.X, p.Z), Is.EqualTo(PlaceWorks.WaterTop).Within(1e-9));
            // (over its bed in the middle, under its banks' tops, which no man trips on)
            double top = Points(laid.Low, "mire").Max(p => p.Y - Ground(p.X, p.Z)), bed = Points(laid.Low, "mire").Where(p => Math.Abs(p.X) < 1.2 && Math.Abs(p.Z) <= 13).Max(p => p.Y - Ground(p.X, p.Z));
            Assert.That(top, Is.InRange(PlaceWorks.WaterTop, 0.05));
            Assert.That(bed, Is.LessThan(PlaceWorks.WaterTop));
            Assert.That(Points(laid.Water).Max(p => p.Z), Is.GreaterThan(24), "it runs on off the field");
        }

        [Test]
        public void ThePaddyIsMudWithWaterInItsHollows()
        {
            PlaceWorks.Laid laid = Lay("byeokjegwan");
            P3[] inside = Points(laid.Low, "mire").Where(p => Math.Abs(p.X) < 14 && Math.Abs(p.Z) < 3).ToArray();   // (well inside its wandering edge)
            double dry = inside.Count(p => p.Y - Ground(p.X, p.Z) > PlaceWorks.MudWater) / (double)inside.Length;
            Assert.That(dry, Is.InRange(0.25, 0.75), "clay and water both show");
            foreach (P3 p in Points(laid.Low, "mire"))
            {
                // (final, all scenes: the edge wanders MudWander in and out of the sim's straight side, so the clay reaches that much further)
                double reach = 0.9 + 1.5 * PlaceWorks.MudWander;
                Assert.That(Math.Abs(p.X) < 18.1 + reach && Math.Abs(p.Z) < 6.1 + reach);
                Assert.That(p.Y - Ground(p.X, p.Z), Is.InRange(-0.08, 0.08));
                if (Math.Abs(p.X) > 17.99 + reach || Math.Abs(p.Z) > 5.99 + reach) Assert.That(p.Y, Is.LessThan(Ground(p.X, p.Z)), "its edge goes under the ground, with no step");
            }
        }

        [TestCase("rhodes")]
        [TestCase("malta")]
        public void TheBreachIsOpenWhereTheSimsIsAndItsEndsStandToTheirHeight(string card)
        {
            Breach b = LevelWorks.For(card).Works.Breach;
            P3[] all = Points(Lay(card, (x, z) => 0).Tall).ToArray();
            Assert.That(all.Any(p => Math.Abs(p.Z) < b.Gap / 2 - 1.7), Is.False, "nothing lies in the middle of the gap");
            foreach (P3 p in all) if (Math.Abs(p.Z) < b.Gap / 2 - 0.4) Assert.That(p.Y, Is.LessThan(1.3), "what is spilt into the gap is rubble, not wall");
            foreach (int side in new[] { -1, 1 })
            {
                P3[] stub = all.Where(p => p.Z * side > b.Gap / 2 + 2 && p.Z * side <= b.Out + PlaceWorks.ToCurtain + 1e-9).ToArray();
                Assert.That(stub.Any(p => Math.Abs(p.Y - b.Height) < 1e-6 && Math.Abs(p.X - b.X) < 1e-6), "its face stands to the sim's height at the sim's line");
                Assert.That(stub.Any(p => Math.Abs(p.Y - b.Height) < 1e-6 && Math.Abs(p.X - (b.X - b.Thick)) < 1e-6), "and its back");
            }
            Assert.That(all.Min(p => p.Z), Is.GreaterThan(-b.Out - 1.5), "the stubs end where the curtain takes them up");
        }

        [Test]
        public void AgincourtsWoodsStandBehindTheirLinesAndPaviasHedgesOnThem()
        {
            List<PlaceScatter.Thing> woods = PlaceWorks.Woods("agincourt");
            Wall[] lines = EnvLie.Compiled(LevelWorks.For("agincourt").Works).Walls.ToArray();
            double Line(double x) { foreach (Wall w in lines) if (w.A[1] > 0 && x >= w.A[0] && x <= w.B[0]) return w.A[1] + w.U[1] / w.U[0] * (x - w.A[0]); return 8.5; }
            foreach (PlaceScatter.Thing t in woods)
            {
                Assert.That(t.Kind == PlaceScatter.Kind.Broad || t.Kind == PlaceScatter.Kind.Shrub, "the meadow's oaks and bushes, no pine");
                if (Math.Abs(t.X) < 49) Assert.That(Math.Abs(t.Z), Is.GreaterThan(Line(t.X) + (t.Kind == PlaceScatter.Kind.Broad ? 0.9 : 0.3)), "a tree on the field at " + t.X + ", " + t.Z);
            }
            foreach (int side in new[] { -1, 1 }) Assert.That(woods.Count(t => t.Kind == PlaceScatter.Kind.Broad && t.Z * side > 0), Is.InRange(60, 140));   // (the second pass: two thin back rows and the ends running out)

            List<PlaceScatter.Thing> hedges = PlaceWorks.Woods("pavia");
            Assert.That(hedges.Select(t => t.Kind).Distinct(), Is.EqualTo(new[] { PlaceScatter.Kind.Shrub }));
            foreach (PlaceScatter.Thing t in hedges)
            {
                Assert.That(t.X, Is.InRange(2.2, 3.6));
                Assert.That(Math.Abs(t.Z), Is.InRange(5.2, 16.4));
                Assert.That(t.Height, Is.InRange(1.6, 2.5));
            }
            Assert.That(PlaceWorks.Woods("nagashino"), Is.Empty);
            Assert.That(PlaceWorks.Woods(null), Is.Empty);
        }

        [Test]
        public void ALensBetweenTwoWoodsStaysOutOfThem()
        {
            Assert.That(PlaceWorks.WoodAt("agincourt"), Is.EqualTo(8.5));
            Assert.That(double.IsInfinity(PlaceWorks.WoodAt("pavia")) && double.IsInfinity(PlaceWorks.WoodAt(null)));
            foreach (double d in new[] { 22.0, 60 })
                foreach (double z in new[] { -6.0, 0, 5 })
                    foreach (double way in new[] { -1.0, 0.2, 1 })
                        foreach (int side in new[] { -1, 1 })
                        {
                            (double x, double wz) = PlaceWorks.BetweenWoods(side, way, z, d, 8.5);
                            Assert.That(x * x + wz * wz, Is.EqualTo(1).Within(1e-9));
                            Assert.That(Math.Sign(x), Is.EqualTo(side));
                            Assert.That(Math.Abs(z + wz * d), Is.LessThanOrEqualTo(7.5 + 1e-9));
                        }
        }

        /// <summary>A battle's wider floor on the subway keeps the platform's edge as far past its side as the duel's; a place with no edge has none.</summary>
        [Test]
        public void TheSubwaysEdgeGoesWithTheFloorsWidth()
        {
            Drop duel = PlaceWorks.DropOf("subway", 1.35), battle = PlaceWorks.DropOf("subway", 3.5);
            Assert.That(duel.At, Is.EqualTo(LevelWorks.For("subway").Drop.At).Within(1e-9));
            Assert.That(battle.At - 3.5, Is.EqualTo(duel.At - 1.35).Within(1e-9));
            Assert.That(battle.To - battle.At, Is.EqualTo(duel.To - duel.At).Within(1e-9), "the track bed as wide");
            Assert.That(battle.Floor, Is.EqualTo(duel.Floor));
            Assert.That(PlaceWorks.DropOf("meadow", 8), Is.Null);
        }

        [TestCase(4.2, 1.35)]
        [TestCase(10, 3.5)]
        public void TheTerrainIsUnderTheSubwaysPitAndWholeUnderTheFight(double halfX, double halfZ)
        {
            Drop drop = PlaceWorks.DropOf("subway", halfZ);
            PlaceRelief.Grid grid = PlaceRelief.NearFor(halfX, halfZ, EnvLie.Margin);
            var h = new double[grid.Samples * grid.Samples];
            Assert.That(PlaceWorks.LowerPast(drop, h, grid), Is.GreaterThan(0));
            Assert.That(PlaceWorks.LowerPast(null, new double[h.Length], grid), Is.EqualTo(0));
            Func<double, double, double> ground = PlaceTrench.On(h, grid);
            for (double z = -drop.At; z > -drop.To; z -= 0.1) Assert.That(ground(0, z), Is.LessThan(drop.Floor - 0.2), "the ground shows over the track bed at " + z);
            for (double z = 2 * grid.Step - drop.At; z <= 10; z += 0.5) Assert.That(ground(0, z), Is.EqualTo(0), "the platform's ground at " + z);
        }
    }
}
