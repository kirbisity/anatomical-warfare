using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Prefs;
using Hacs.Viewer.Land;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>The coastal fort and its variants (12-22): level and clear where the sim fights, the sea in every opening view, within their vertices, under every hour and weather.</summary>
    public sealed class CoastPlaceTests
    {
        private static readonly object[] All =
        {
            new object[] { "hospitallerFort", "malta", 15.0, 10.0 }, new object[] { "hospitallerFort", "rhodes", 15.0, 10.0 }, new object[] { "coastFort", "zeelandia", 15.0, 10.0 },
            new object[] { "coastVillage", null, 12.0, 8.0 }, new object[] { "dunnottar", null, 40.0, 40.0 },
        };

        private static IEnumerable<P3> Points(IEnumerable<TownPlan.Block> blocks) => blocks.SelectMany(b => b.Mesh.Parts.Values).SelectMany(q => q.Positions);

        [Test]
        public void TheCardSaysWhichOrderWallIsStood()
        {
            Assert.That(CoastPlace.For("hospitallerFort", "malta").What, Is.EqualTo(CoastPlace.Plan.Malta));
            Assert.That(CoastPlace.For("hospitallerFort", "rhodes").What, Is.EqualTo(CoastPlace.Plan.Rhodes));
            Assert.That(CoastPlace.For("hospitallerFort", null).What, Is.EqualTo(CoastPlace.Plan.Malta), "the base");
            Assert.That(CoastPlace.For("meadow", "malta"), Is.Null);
        }

        [TestCaseSource(nameof(All))]
        public void TheFloorAndItsMarginAreLevelAndTheSeaLiesBelowThem(string key, string card, double hx, double hz)
        {
            CoastPlace coast = CoastPlace.For(key, card);
            for (double x = -hx - EnvLie.Margin; x <= hx + EnvLie.Margin; x += 1)
                for (double z = -hz - EnvLie.Margin; z <= hz + EnvLie.Margin; z += 1) Assert.That(coast.GroundAt(x, z), Is.EqualTo(0), "the sim's floor at " + x + ", " + z);
            Assert.That(coast.Coast.Sea, Is.LessThan(-1));
            // (along every shore near it the ground crosses the sea's level at the drawn water's edge, and is under it a little way out)
            foreach (double[] p in coast.Coast.Lands[0].Shore.Where(p => Math.Abs(p[0]) < 150 && Math.Abs(p[1]) < 150)) Assert.That(coast.Coast.At(p[0], p[1]), Is.EqualTo(coast.Coast.Sea).Within(0.05).Or.GreaterThan(coast.Coast.Sea));
            Assert.That(coast.Coast.Wet(0, coast.What == CoastPlace.Plan.Dunnottar ? 110 : 80) || coast.What == CoastPlace.Plan.Dunnottar, "the north water");
        }

        [TestCaseSource(nameof(All))]
        public void ItStandsWithinItsVerticesAndOffTheFloor(string key, string card, double hx, double hz)
        {
            List<TownPlan.Block> built = CoastPlace.For(key, card).Build();
            int vertices = built.Sum(b => b.Mesh.Vertices);
            TestContext.WriteLine((card ?? key) + ": " + built.Count + " blocks, " + built.Sum(b => b.Mesh.Parts.Count) + " renderers (" + built.Where(b => b.Cast).Sum(b => b.Mesh.Parts.Count) + " casting), " + vertices + " vertices, " + built.Sum(b => b.Mesh.Triangles) + " triangles");
            Assert.That(vertices, Is.InRange(15000, 450000));
            Assert.That(built.Count, Is.LessThan(120));
            foreach (P3 p in Points(built))
            {
                Assert.That(!double.IsNaN(p.X + p.Y + p.Z));
                if (Math.Abs(p.X) < hx + EnvLie.Margin - 1e-3 && Math.Abs(p.Z) < hz + EnvLie.Margin - 1e-3) Assert.Fail("on the fought ground at " + p.X + ", " + p.Y + ", " + p.Z);
            }
            foreach (P3 n in built.SelectMany(b => b.Mesh.Parts.Values).SelectMany(q => q.Normals)) if (!(Math.Abs(n.Length - 1) < 1e-6)) Assert.Fail("a normal of length " + n.Length);
            Assert.That(Points(CoastPlace.For(key, card).Build()), Is.EqualTo(Points(built)), "the same each time");
        }

        /// <summary>The share (%) of the picture that is sea with nothing before it: the ground marched along each way, and the place's own built blocks left out (the curtain and the ships hide little from these eyes).</summary>
        private static double SeaSeen(CoastPlace coast, (P3 Eye, P3 Aim) view, double fov)
        {
            P3 f = (view.Aim - view.Eye).Unit, r = P3.Cross(P3.Up, f).Unit, u = P3.Cross(f, r);
            double t = Math.Tan(fov * Math.PI / 360);
            int seen = 0;
            const int wide = 64, high = 36;
            for (int i = 0; i < wide; i++)
                for (int j = 0; j < high; j++)
                {
                    P3 d = f + r * (((i + 0.5) / (wide / 2) - 1) * t * 16 / 9) + u * (((j + 0.5) / (high / 2) - 1) * t);
                    if (d.Y >= -1e-4) continue;
                    double end = Math.Min(900, (coast.Coast.Sea - view.Eye.Y) / d.Y);
                    bool clear = true;
                    for (double s = 4; s < end && clear; s += 2 + s * 0.03) clear = coast.GroundAt(view.Eye.X + d.X * s, view.Eye.Z + d.Z * s) < view.Eye.Y + d.Y * s;
                    if (clear) seen++;
                }
            return 100.0 * seen / (wide * high);
        }

        [TestCase("hospitallerFort", "malta")]
        [TestCase("hospitallerFort", "rhodes")]
        [TestCase("coastFort", "zeelandia")]
        [TestCase("coastVillage", null)]
        public void TheOpeningCamerasSeeTheSea(string key, string card)
        {
            CoastPlace coast = CoastPlace.For(key, card);
            Assert.That(WaterView.Has(key));
            // (the player's side holds -x: the garrisons, looking out)
            foreach (double z in new[] { -3.0, 0, 3 }) Assert.That(SeaSeen(coast, WaterView.Opening(key, new P3(-10, 1, z), 1, 0), 40), Is.GreaterThan(5), "behind the general at z " + z);
            Assert.That(SeaSeen(coast, WaterView.Wide(key, new P3(0, 1, 0), 8), WaterView.WideFov), Is.GreaterThan(4), "the wide");
        }

        [TestCase("hospitallerFort", "malta")]
        [TestCase("hospitallerFort", "rhodes")]
        public void NothingTallStandsBetweenTheWideViewAndTheFight(string key, string card)
        {
            // (12-23: the ground before the wall is strewn with the siege's rubble, but low where the wide view (WaterView.Wide, from the south-east over the ditch) looks down at the fight)
            CoastPlace coast = CoastPlace.For(key, card);
            foreach (P3 p in Points(coast.Build()))
                if (p.X > 1 && p.X < 16 && p.Z > -27 && p.Z < -12.5) Assert.That(p.Y, Is.LessThan(Math.Max(0, coast.GroundAt(p.X, p.Z)) + 1.2), "at " + p.X + ", " + p.Z);
        }

        [TestCase("hospitallerFort", "malta")]
        [TestCase("hospitallerFort", "rhodes")]
        public void TheFieldsLieWhereTheCoastsOwnGroundIsLevelAndHeld(string key, string card)
        {
            // (12-23: the terraced farmland stands only where CoastGround is the true ground: level, and wholly within the landscape's held circle, whose hills come back past it)
            CoastPlace coast = CoastPlace.For(key, card);
            P3[] fields = coast.Build().SelectMany(b => b.Mesh.Parts.Where(q => q.Key == "fieldgreen" || q.Key == "fieldbrown")).SelectMany(q => q.Value.Positions).ToArray();
            Assert.That(fields.Length, Is.GreaterThan(20), "a farmland, not a field");
            foreach (P3 p in fields)
            {
                Assert.That(coast.GroundAt(p.X, p.Z), Is.EqualTo(0), "level at " + p.X + ", " + p.Z);
                Assert.That(coast.Held(p.X, p.Z), Is.EqualTo(1).Within(1e-9), "held at " + p.X + ", " + p.Z);
                Assert.That(Math.Sqrt(p.X * p.X + p.Z * p.Z), Is.GreaterThan(100), "far from the fight at " + p.X + ", " + p.Z);
            }
        }

        [Test]
        public void TheCurtainComesDownToTheBreachsStubs()
        {
            foreach (string card in new[] { "malta", "rhodes" })
            {
                Hacs.Sim.Engine.Breach b = LevelWorks.For(card).Works.Breach;
                Assert.That(CoastPlace.Face, Is.EqualTo(b.X));
                Assert.That(CoastPlace.Deep, Is.EqualTo(b.Thick));
                Assert.That(CoastPlace.Open, Is.EqualTo(b.Out + PlaceWorks.ToCurtain));
                P3[] wall = Points(CoastPlace.For("hospitallerFort", card).Build()).Where(p => Math.Abs(p.X - b.X) < 0.01 && Math.Abs(p.Z) < 18).ToArray();
                foreach (int side in new[] { -1, 1 })
                {
                    P3[] end = wall.Where(p => p.Z * side >= CoastPlace.Open - 1e-6 && p.Z * side < CoastPlace.Open + 1).ToArray();   // (the first of the end's four steps, 1.1 m of it)
                    Assert.That(end.Max(p => p.Y), Is.InRange(b.Height, b.Height + 1.2), "the first broken step stands a little over the stub");
                }
            }
        }

        [Test]
        public void EveryHourAndWeatherIsOfferedOnTheCoasts()
        {
            foreach (string key in new[] { "hospitallerFort", "coastFort", "coastVillage" })
            {
                Assert.That(BattleSky.Offers(key) && PlaceHours.Offers(key), key);
                foreach (string hour in BattleSky.Hours) Assert.That(PlaceHours.Compose(key, hour, "clear"), Is.Not.Null, key + " at " + hour);
            }
        }
    }
}
